// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Threading;
    using UnityEngine;

    /// <summary>Read self-describing ArduPilot DataFlash messages. Times are seconds relative to the INSV epoch.</summary>
    internal sealed class FPVideoBlueBoatLog
    {
        internal struct Fix
        {
            internal double t, boot, lat, lon, alt;
            internal float accuracy, hdop;
            internal int satellites, status;
        }
        internal struct Sample
        {
            internal double t;
            internal Vector3 v;
            internal Sample(double t, Vector3 v) { this.t = t; this.v = v; }
        }
        internal readonly List<Fix> fixes = new List<Fix>();
        internal readonly List<Sample> attitude = new List<Sample>(), gyro = new List<Sample>();
        internal int total, rejected, skippedBytes;
        internal long epoch;
        internal double duration;

        // GPS seconds at each UTC leap boundary since 1980, inclusive of the new offset.
        private static readonly long[] Leaps = { 46828801,78364802,109900803,173059204,252028805,315187206,
            346723207,393984008,425520009,457056010,504489611,551750412,599184013,820108814,914803215,
            1025136016,1119744017,1167264018 };
        internal static long UnixMs(int week, long ms)
        {
            long gps = week * 604800000L + ms;
            int leap = 0;
            while (leap < Leaps.Length && gps >= Leaps[leap] * 1000) leap++;
            return 315964800000 + gps - 1000 * leap;
        }

        private sealed class Format
        {
            internal int length, instance, time, status, week, ms, lat, lon, alt, satellites, hdop, accuracy, sms, x, y, z;
            internal string name;
            internal Format(byte[] data, int p)
            {
                length = data[p + 4];
                if (length < 3) throw new InvalidDataException("Invalid DataFlash packet length.");
                string Text(int start, int count) => Encoding.ASCII.GetString(data, p + start, count).TrimEnd('\0');
                name = Text(5, 4);
                if (name != "GPS" && name != "GPA" && name != "ATT" && name != "IMU") return;
                var labels = Text(25, 64).Split(',');
                string types = Text(9, 16);
                var offsets = new int[types.Length];
                int end = 3;
                for (int i = 0; i < types.Length; i++)
                {
                    offsets[i] = end;
                    char c = types[i];
                    end += "bBM".Contains(c) ? 1 : "hHcC".Contains(c) ? 2 : "iIfLeEn".Contains(c) ? 4 :
                        "qQd".Contains(c) ? 8 : c == 'N' ? 16 : "Za".Contains(c) ? 64 : throw new InvalidDataException("Unknown " + name + " field type.");
                }
                if (end != length) throw new InvalidDataException("Inconsistent " + name + " format length.");
                int Field(string field, char type, bool optional = false)
                {
                    int i = Array.IndexOf(labels, field);
                    if (i < 0 && optional) return 0;
                    if (i < 0 || i >= types.Length || types[i] != type) throw new InvalidDataException($"Unsupported {name}.{field} format.");
                    return offsets[i];
                }
                time = Field("TimeUS", 'Q');
                instance = Field("I", 'B', true);
                if (name == "GPS")
                {
                    status = Field("Status", 'B'); week = Field("GWk", 'H'); ms = Field("GMS", 'I');
                    lat = Field("Lat", 'L'); lon = Field("Lng", 'L'); alt = Field("Alt", 'e');
                    satellites = Field("NSats", 'B'); hdop = Field("HDop", 'c');
                }
                else if (name == "GPA") { accuracy = Field("HAcc", 'C'); sms = Field("SMS", 'I', true); }
                else if (name == "ATT") { x = Field("Pitch", 'f'); y = Field("Yaw", 'f'); z = Field("Roll", 'f'); }
                else { x = Field("GyrY", 'f'); y = Field("GyrZ", 'f'); z = Field("GyrX", 'f'); }
            }
        }

        internal static FPVideoBlueBoatLog Read(string path, long epoch, double duration, CancellationToken cancel, Action<float> progress = null)
        {
            if (epoch <= 0 || !(duration > 0)) throw new InvalidDataException("A recording with a valid capture clock is required.");
            if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException();
            var log = new FPVideoBlueBoatLog { epoch = epoch, duration = duration };
            var formats = new Format[256];
            byte[] data = new byte[1024 * 1024];
            using var stream = File.OpenRead(path);
            int left = 0;
            while (true)
            {
                cancel.ThrowIfCancellationRequested();
                int n = stream.Read(data, left, data.Length - left), end = left + n, p = 0;
                if (n == 0) { log.skippedBytes += left; break; }
                while (p + 3 <= end)
                {
                    byte id = data[p + 2];
                    if (data[p] != 0xa3 || data[p + 1] != 0x95 || (id != 128 && formats[id] == null))
                    {
                        p++;
                        if (++log.skippedBytes > 65536) throw new InvalidDataException("Unrecognized or corrupt DataFlash stream.");
                        continue;
                    }
                    int size = id == 128 ? 89 : formats[id].length;
                    if (p + size > end) break;
                    if (id == 128) formats[data[p + 3]] = new Format(data, p);
                    else if (formats[id].time != 0) log.Accept(formats[id], data, p);
                    p += size;
                }
                left = end - p;
                Buffer.BlockCopy(data, p, data, 0, left);
                progress?.Invoke((float)stream.Position / stream.Length);
            }
            if (log.fixes.Count < 2) throw new InvalidDataException("No overlapping valid GPS fixes. Check the BIN and the recording clock.");
            log.MapClock(log.attitude);
            log.MapClock(log.gyro);
            return log;
        }

        private double lastUtc = double.NegativeInfinity, lastBoot;
        private long lastFixUs;
        private void Accept(Format f, byte[] b, int p)
        {
            if (f.instance != 0 && b[p + f.instance] != 0) return;
            long us = BitConverter.ToInt64(b, p + f.time);
            double boot = us * 1e-6;
            if (f.name == "GPS")
            {
                total++;
                int week = BitConverter.ToUInt16(b, p + f.week);
                uint ms = BitConverter.ToUInt32(b, p + f.ms);
                var fix = new Fix
                {
                    t = (UnixMs(week, ms) - epoch) * .001,
                    boot = boot,
                    status = b[p + f.status],
                    lat = BitConverter.ToInt32(b, p + f.lat) * 1e-7,
                    lon = BitConverter.ToInt32(b, p + f.lon) * 1e-7,
                    alt = BitConverter.ToInt32(b, p + f.alt) * .01,
                    satellites = b[p + f.satellites],
                    hdop = BitConverter.ToInt16(b, p + f.hdop) * .01f,
                    accuracy = -1
                };
                if (week == 0 || ms >= 604800000 || fix.status < 3 || fix.status > 6 || Math.Abs(fix.lat) > 90 || Math.Abs(fix.lon) > 180)
                { rejected++; return; }
                lastUtc = fix.t; lastBoot = boot;
                if (fix.t < -70 || fix.t > duration + 70) return;
                if (fixes.Count > 0 && (fix.t <= fixes[fixes.Count - 1].t || boot <= fixes[fixes.Count - 1].boot))
                    throw new InvalidDataException("GPS clock reset or duplicate fix near recording.");
                lastFixUs = us;
                fixes.Add(fix);
                return;
            }
            if (f.name == "GPA")
            {
                if (us != lastFixUs || fixes.Count == 0) return;
                var fix = fixes[fixes.Count - 1];
                fix.accuracy = BitConverter.ToUInt16(b, p + f.accuracy) * .01f;
                if (f.sms != 0)
                {
                    double measurementTime = BitConverter.ToUInt32(b, p + f.sms) * .001;
                    if (Math.Abs(boot - measurementTime) < 1) fix.boot = measurementTime;
                }
                fixes[fixes.Count - 1] = fix;
                return;
            }
            double t = lastUtc + boot - lastBoot;
            if (t < -69 || t > duration + 69) return;
            // Forward/right/down axial coordinates to Unity right/up/forward.
            Vector3 v = new Vector3(-BitConverter.ToSingle(b, p + f.x), BitConverter.ToSingle(b, p + f.y), -BitConverter.ToSingle(b, p + f.z));
            if (!(v.sqrMagnitude < 1e6f)) return;
            (f.name == "ATT" ? attitude : gyro).Add(new Sample(boot, v));
        }

        private void MapClock(List<Sample> samples)
        {
            int j = 1;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                while (j < fixes.Count - 1 && s.t > fixes[j].boot) j++;
                var a = fixes[j - 1]; var b = fixes[j];
                if (b.boot <= a.boot || Math.Abs((b.boot - a.boot) - (b.t - a.t)) > .5)
                    throw new InvalidDataException("GPS and onboard clocks disagree.");
                s.t = a.t + (s.t - a.boot) * (b.t - a.t) / (b.boot - a.boot);
                if (i > 0 && s.t < samples[i - 1].t) throw new InvalidDataException("Non-monotonic boat sensor clock.");
                samples[i] = s;
            }
        }
    }
}
