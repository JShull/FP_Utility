// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.IO;
    using System.Threading;
    using UnityEngine;
    using Fix = FPVideoBlueBoatLog.Fix;

    internal enum FPVideoSync { Clock, ClockAndIMU, ClockIMUAndDrift }
    internal enum FPVideoSampling { Nearest, Interpolated }

    [Serializable]
    internal sealed class FPVideoGpsOptions
    {
        public FPVideoSync sync = FPVideoSync.ClockIMUAndDrift;
        public FPVideoSampling sampling;
        public double manualMs, water;
        public float height;
        public bool autoMount = true, tiltHeight = true;
        public Vector3 offset, rotation;
        internal void Validate()
        {
            if (!(Math.Abs(manualMs) <= 60000 && Math.Abs(water) < 20000 && Math.Abs(height) < 1000 &&
                offset.sqrMagnitude < 1e6 && rotation.sqrMagnitude < 1e9) || !Enum.IsDefined(typeof(FPVideoSync), sync) ||
                !Enum.IsDefined(typeof(FPVideoSampling), sampling)) throw new ArgumentException("Check GPS settings. Manual correction is limited to ±60 seconds.");
        }
    }

    [Serializable]
    internal struct FPVideoGpsFrame
    {
        public int index, status, satellites;
        public double seconds, sampleTime, latitude, longitude, rawAltitude, cameraLat, cameraLon, elevation;
        public long unixMicros;
        public float accuracy, hdop;
        public Vector3 boat, camera;
        public Quaternion attitude, physical;
        internal string Utc => DateTimeOffset.FromUnixTimeSeconds(0).AddTicks(unixMicros * 10).UtcDateTime.ToString("O");
    }

    internal sealed class FPVideoGpsTimeline
    {
        internal FPVideoGpsFrame[] frames;
        internal FPVideoGpsAlignment alignment;
        internal FPVideoGpsOptions options;
        internal double fps, gpsHz;
        internal int Index(double seconds) => Math.Clamp((int)Math.Floor(seconds * fps + 1e-6), 0, frames.Length - 1);
        internal static Fix Position(Fix a, Fix b, double t, FPVideoSampling sampling)
        {
            if (!(t >= a.t - 1e-7 && t <= b.t + 1e-7 && b.t > a.t && b.t - a.t <= .5))
                throw new InvalidDataException($"Missing GPS coverage at {t:F3} s. Check alignment and fixes.");
            var fix = t - a.t <= b.t - t + 1e-9 ? a : b;
            if (sampling == FPVideoSampling.Interpolated)
            {
                double u = (t - a.t) / (b.t - a.t);
                fix.lat = a.lat + u * (b.lat - a.lat);
                fix.lon = FPVideoGeoMath.Longitude(a.lon + u * FPVideoGeoMath.Longitude(b.lon - a.lon));
                fix.alt = a.alt + u * (b.alt - a.alt);
                fix.t = t;
            }
            return fix;
        }

        // ArduPilot uses intrinsic yaw, pitch, roll. Unity Euler applies Z, X, Y in the fixed frame.
        internal static FPVideoGpsTimeline Build(FPVideoBlueBoatLog log, FPVideoGpsAlignment fit, FPVideoGpsOptions opt,
            FPVideoIsoMediaInfo info, CancellationToken token)
        {
            opt.Validate();
            if (log.attitude.Count < 2 || log.fixes.Count < 2) throw new InvalidDataException("GPS and ATT records are required for camera poses.");
            if (!info.CanExportTiming || info.TimelineFrameCount < 1 || info.TimelineFrameCount > 5000000 || !(info.FrameRate > 0))
                throw new InvalidDataException("Unsupported GPS timeline length or variable frame rate.");
            var data = new FPVideoGpsTimeline
            {
                alignment = fit,
                options = opt,
                fps = info.FrameRate,
                frames = new FPVideoGpsFrame[info.TimelineFrameCount],
                gpsHz = (log.fixes.Count - 1) / (log.fixes[log.fixes.Count - 1].t - log.fixes[0].t)
            };
            double slope = opt.sync == FPVideoSync.ClockIMUAndDrift ? fit.drift : 0;
            double shift = opt.manualMs * .001 + (opt.sync == FPVideoSync.Clock ? 0 : fit.offset + (fit.drift - slope) * log.duration * .5);
            Quaternion mount = (opt.autoMount && fit.mountValid ? fit.mount : Quaternion.identity) * Quaternion.Euler(opt.rotation);
            int j = 1, k = 1;
            FPVideoGeoMath origin = default;
            for (int i = 0; i < data.frames.Length; i++)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                double seconds = i / data.fps, t = seconds * (1 + slope) + shift;
                while (j < log.fixes.Count - 1 && log.fixes[j].t < t) j++;
                var f = Position(log.fixes[j - 1], log.fixes[j], t, opt.sampling);
                while (k < log.attitude.Count - 1 && log.attitude[k].t < t) k++;
                var a = log.attitude[k - 1]; var b = log.attitude[k];
                if (a.t > t || b.t < t || b.t - a.t > .25 || b.t <= a.t) throw new InvalidDataException($"Boat attitude gap at {t:F3} s.");
                Quaternion attitude = Quaternion.Slerp(Quaternion.Euler(a.v), Quaternion.Euler(b.v), (float)((t - a.t) / (b.t - a.t)));
                if (i == 0) origin = new FPVideoGeoMath(f.lat, f.lon, opt.water);
                Vector3 boat = origin.Local(f.lat, f.lon, opt.water);
                boat.y = 0;
                // Height is above water when level. Offset is antenna-to-lens, including its vertical component.
                Vector3 lever = attitude * opt.offset;
                lever.y = opt.height + (opt.tiltHeight ? lever.y - opt.offset.y : 0);
                var local = new FPVideoGeoMath(f.lat, f.lon, opt.water);
                local.Offset(lever, out double lat, out double lon);
                data.frames[i] = new FPVideoGpsFrame
                {
                    index = i,
                    seconds = seconds,
                    sampleTime = f.t,
                    unixMicros = log.epoch * 1000 + (long)Math.Round(t * 1e6),
                    latitude = f.lat,
                    longitude = f.lon,
                    rawAltitude = f.alt,
                    status = f.status,
                    satellites = f.satellites,
                    accuracy = f.accuracy,
                    hdop = f.hdop,
                    cameraLat = lat,
                    cameraLon = lon,
                    elevation = opt.water + lever.y,
                    boat = boat,
                    camera = boat + lever,
                    attitude = attitude,
                    physical = attitude * mount
                };
            }
            return data;
        }
        internal void WriteCsv(string path, CancellationToken token)
        {
            using var writer = new StreamWriter(path);
            writer.WriteLine("frame,source_s,utc,fix_s,lat,lon,raw_alt_m,fix,satellites,hdop,hacc_m,camera_lat,camera_lon,elevation_m,east_m,up_m,north_m,boat_qx,boat_qy,boat_qz,boat_qw,camera_qx,camera_qy,camera_qz,camera_qw");
            foreach (var f in frames)
            {
                token.ThrowIfCancellationRequested();
                var a = f.attitude; var q = f.physical;
                writer.WriteLine(FormattableString.Invariant($"{f.index},{f.seconds:R},{f.Utc},{f.sampleTime:R},{f.latitude:R},{f.longitude:R},{f.rawAltitude:R},{f.status},{f.satellites},{f.hdop:R},{f.accuracy:R},{f.cameraLat:R},{f.cameraLon:R},{f.elevation:R},{f.camera.x:R},{f.camera.y:R},{f.camera.z:R},{a.x:R},{a.y:R},{a.z:R},{a.w:R},{q.x:R},{q.y:R},{q.z:R},{q.w:R}"));
            }
        }
    }
}
