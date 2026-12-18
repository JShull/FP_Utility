// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.IO;
    using System.Threading;
    using FuzzPhyte.Utility.Video;
    using UnityEngine;

    [Serializable]
    internal sealed class FPVideoRecordingProject
    {
        public int version = 1;
        public string video, bin, cacheHash, dataset;
        public long videoSize, videoTicks, binSize, binTicks;
        public FPVideoUnwrapSettings settings;
        public FPVideoImageOptions images;
        public FPVideoGpsOptions gps;
        public FPVideoGpsAlignment alignment;
        public double start, end, playhead;
        public bool embed, includeAudio;
        public string mp4;
        internal void Identify(string source, string log)
        {
            var a = new FileInfo(source); var b = new FileInfo(log);
            video = a.FullName; bin = b.FullName; videoSize = a.Length; videoTicks = a.LastWriteTimeUtc.Ticks;
            binSize = b.Length; binTicks = b.LastWriteTimeUtc.Ticks;
        }
        internal bool Current()
        {
            var a = new FileInfo(video); var b = new FileInfo(bin);
            return a.Exists && b.Exists && a.Length == videoSize && b.Length == binSize &&
                a.LastWriteTimeUtc.Ticks == videoTicks && b.LastWriteTimeUtc.Ticks == binTicks;
        }
        internal static FPVideoRecordingProject Open(string path)
        {
            if (new FileInfo(path).Length > 4194304) throw new InvalidDataException("Project exceeds the size limit.");
            var p = JsonUtility.FromJson<FPVideoRecordingProject>(File.ReadAllText(path));
            if (p == null || p.version != 1 || p.gps == null || p.settings == null || p.images?.views == null || p.alignment == null ||
                !Path.IsPathRooted(p.video) || !Path.IsPathRooted(p.bin) || !p.Current())
                throw new InvalidDataException("Invalid project or changed recording. Reanalyze the original files.");
            p.settings.Validate(); p.gps.Validate();
            if (!(p.start >= 0 && p.end > p.start && p.playhead >= 0 && Math.Abs(p.alignment.offset) <= 10.2 &&
                Math.Abs(p.alignment.drift) <= .001 && (!p.alignment.mountValid ||
                    Math.Abs(Quaternion.Dot(p.alignment.mount, p.alignment.mount) - 1) < .001)))
                throw new InvalidDataException("Invalid project time or alignment.");
            return p;
        }

        // Retain only fixes and the clock-mapped attitude needed to resample. A mount or offset edit needs no new BIN scan.
        private static void WriteCache(string path, FPVideoBlueBoatLog log)
        {
            using var w = new BinaryWriter(File.Create(path));
            w.Write(0x46504731); w.Write(log.epoch); w.Write(log.duration);
            w.Write(log.total); w.Write(log.rejected); w.Write(log.skippedBytes);
            w.Write(log.fixes.Count);
            foreach (var f in log.fixes)
            {
                w.Write(f.t); w.Write(f.lat); w.Write(f.lon); w.Write(f.alt);
                w.Write(f.status); w.Write(f.satellites); w.Write(f.hdop); w.Write(f.accuracy);
            }
            w.Write(log.attitude.Count);
            foreach (var s in log.attitude) { w.Write(s.t); w.Write(s.v.x); w.Write(s.v.y); w.Write(s.v.z); }
        }
        internal FPVideoBlueBoatLog ReadCache(string folder)
        {
            string path = Path.Combine(folder, "Telemetry.bin");
            if (!Current() || string.IsNullOrEmpty(cacheHash) || FPVideoHashUtility.ComputeSHA256(path) != cacheHash)
                throw new InvalidDataException("Recording or GPS cache changed. Reanalyze the BIN.");
            using var r = new BinaryReader(File.OpenRead(path));
            if (r.ReadInt32() != 0x46504731) throw new InvalidDataException("Unknown telemetry cache version.");
            var log = new FPVideoBlueBoatLog { epoch = r.ReadInt64(), duration = r.ReadDouble(), total = r.ReadInt32(), rejected = r.ReadInt32(), skippedBytes = r.ReadInt32() };
            int count = r.ReadInt32();
            if (count < 2 || count > 5000000) throw new InvalidDataException("Invalid fix count.");
            for (int i = 0; i < count; i++) log.fixes.Add(new FPVideoBlueBoatLog.Fix
            {
                t = r.ReadDouble(),
                lat = r.ReadDouble(),
                lon = r.ReadDouble(),
                alt = r.ReadDouble(),
                status = r.ReadInt32(),
                satellites = r.ReadInt32(),
                hdop = r.ReadSingle(),
                accuracy = r.ReadSingle()
            });
            count = r.ReadInt32();
            if (count < 2 || count > 20000000) throw new InvalidDataException("Invalid attitude count.");
            for (int i = 0; i < count; i++) log.attitude.Add(new FPVideoBlueBoatLog.Sample(r.ReadDouble(), new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())));
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected trailing telemetry.");
            return log;
        }
        internal FPVideoGpsTimeline Generate(string folder, FPVideoBlueBoatLog log, FPVideoIsoMediaInfo info, CancellationToken cancel)
        {
            FPVideoUnwrapExport.FrameRange(info, start, end);
            if (!(playhead >= 0 && playhead <= info.Duration + .000001)) throw new InvalidDataException("Playhead outside recording.");
            folder = Path.GetFullPath(folder);
            var project = Path.Combine(folder, "Project.json");
            if (Directory.Exists(folder))
            {
                if (!File.Exists(project)) throw new IOException("Choose a new folder or an existing FP recording project.");
                var owner = Open(project);
                if (owner.video != video || owner.bin != bin) throw new IOException("This project belongs to another recording.");
            }
            string temp = folder + "." + Guid.NewGuid().ToString("N") + ".partial";
            Directory.CreateDirectory(temp);
            try
            {
                var path = Path.Combine(temp, "Telemetry.bin");
                WriteCache(path, log);
                cacheHash = FPVideoHashUtility.ComputeSHA256(path);
                var data = FPVideoGpsTimeline.Build(ReadCache(temp), alignment, gps, info, cancel);
                data.WriteCsv(Path.Combine(temp, "Frames.csv"), cancel);
                File.WriteAllText(Path.Combine(temp, "Alignment.json"), JsonUtility.ToJson(alignment, true));
                File.WriteAllText(Path.Combine(temp, "Project.json"), JsonUtility.ToJson(this, true));
                cancel.ThrowIfCancellationRequested();
                if (!Directory.Exists(folder)) Directory.Move(temp, folder);
                else
                {
                    foreach (string name in new[] { "Telemetry.bin", "Frames.csv", "Alignment.json", "Project.json" })
                    {
                        string dest = Path.Combine(folder, name), src = Path.Combine(temp, name);
                        if (File.Exists(dest)) File.Replace(src, dest, null);
                        else File.Move(src, dest);
                    }
                }
                return data;
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }
    }
}
