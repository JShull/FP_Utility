// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using UnityEngine;

    /// <summary>ISO BMFF timed JSON (meta/mett). Append only to the encoder's unpublished, unfragmented MP4.</summary>
    internal sealed class FPVideoGpsMetadata
    {
        internal readonly FPVideoGpsTimeline data;
        private readonly FPVideoImuMotion motion;
        private readonly FPVideoUnwrapSettings settings;
        private readonly List<Quaternion> poses = new List<Quaternion>();
        private readonly long first;
        private readonly string lens;
        internal FPVideoGpsMetadata(FPVideoGpsTimeline data, FPVideoUnwrapSettings settings, FPVideoImuMotion motion, long first)
        {
            this.data = data; this.settings = settings; this.motion = motion; this.first = first;
            lens = JsonUtility.ToJson(FPVideoVirtualCamera.Capture("MP4", settings));
        }
        internal void Add(long index, double pts)
        {
            if (index != first + poses.Count) throw new InvalidDataException("Out of sequence GPS sample.");
            poses.Add((data.frames[index].physical * FPVideoVirtualCamera.View(settings, motion, pts)).normalized);
        }
        private static uint Read(byte[] b, int p) => ((uint)b[p] << 24) | ((uint)b[p + 1] << 16) | ((uint)b[p + 2] << 8) | b[p + 3];
        private static void Set(byte[] b, int p, uint n)
        { b[p] = (byte)(n >> 24); b[p + 1] = (byte)(n >> 16); b[p + 2] = (byte)(n >> 8); b[p + 3] = (byte)n; }
        private static void U32(Stream s, uint n)
        { s.WriteByte((byte)(n >> 24)); s.WriteByte((byte)(n >> 16)); s.WriteByte((byte)(n >> 8)); s.WriteByte((byte)n); }
        private static void Ascii(Stream s, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            s.Write(bytes, 0, bytes.Length);
        }

        internal void Embed(string path)
        {
            var info = FPVideoIsoMediaInfo.Read(path);
            if (info.FrameCount != poses.Count || Math.Abs(info.FrameRate - data.fps) > .001)
                throw new InvalidDataException("MP4 frame count or rate disagrees with GPS samples.");
            using var file = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using var reader = new BinaryReader(file);
            long movie = -1;
            byte[] moov = null;
            while (file.Position < file.Length)
            {
                long start = file.Position;
                byte[] head = reader.ReadBytes(8);
                if (head.Length != 8) throw new InvalidDataException("Truncated MP4.");
                long size = Read(head, 0);
                string type = Encoding.ASCII.GetString(head, 4, 4);
                if (size == 1)
                {
                    byte[] ext = reader.ReadBytes(8);
                    size = ((long)Read(ext, 0) << 32) | Read(ext, 4);
                }
                if (size < 8 || size > file.Length - start || type == "moof") throw new InvalidDataException("Unsupported MP4 layout for timed GPS.");
                if (type == "moov")
                {
                    if (movie >= 0 || size > 128 * 1024 * 1024 || file.Position != start + 8) throw new InvalidDataException("Unsupported movie index.");
                    movie = start; moov = reader.ReadBytes((int)size - 8);
                }
                file.Position = start + size;
            }
            if (moov == null) throw new InvalidDataException("Missing movie index.");
            int nextId = -1;
            uint id = 1, scale = 0;
            for (int p = 0; p < moov.Length;)
            {
                int len = checked((int)Read(moov, p));
                if (len < 8 || len > moov.Length - p) throw new InvalidDataException("Invalid movie index.");
                string type = Encoding.ASCII.GetString(moov, p + 4, 4);
                if (type == "mvhd")
                {
                    nextId = p + len - 4; scale = Read(moov, p + (moov[p + 8] == 1 ? 28 : 20));
                }
                if (type == "trak")
                {
                    if (Encoding.ASCII.GetString(moov, p + 12, 4) != "tkhd") throw new InvalidDataException("Unexpected MP4 track structure.");
                    id = Math.Max(id, checked(Read(moov, p + (moov[p + 16] == 1 ? 36 : 28)) + 1));
                }
                p += len;
            }
            if (nextId < 0 || scale == 0) throw new InvalidDataException("Missing movie clock.");
            Set(moov, nextId, checked(id + 1));
            long mdat = file.Length;
            file.Position = mdat;
            U32(file, 0); Ascii(file, "mdat");
            long offset = file.Position;
            var sizes = new uint[poses.Count];
            for (int i = 0; i < poses.Count; i++)
            {
                var f = data.frames[first + i]; var q = poses[i];
                string sample = FormattableString.Invariant($"{{\"sourceFrame\":{f.index},\"utc\":\"{f.Utc}\",\"latitude\":{f.cameraLat:R},\"longitude\":{f.cameraLon:R},\"elevationM\":{f.elevation:R},\"accuracyM\":{f.accuracy:R},\"rotationEUN\":[{q.x:R},{q.y:R},{q.z:R},{q.w:R}],\"camera\":{lens}}}");
                var bytes = Encoding.UTF8.GetBytes(sample);
                sizes[i] = (uint)bytes.Length;
                file.Write(bytes, 0, bytes.Length);
            }
            long end = file.Position;
            file.Position = mdat; U32(file, checked((uint)(end - mdat))); file.Position = end;
            byte[] track = Track(id, scale, info, sizes, offset);
            U32(file, checked((uint)(8 + moov.Length + track.Length))); Ascii(file, "moov");
            file.Write(moov, 0, moov.Length); file.Write(track, 0, track.Length);
            // Keep all original audio/video byte offsets unchanged.
            file.Position = movie + 4; Ascii(file, "free");
        }

        private static byte[] Track(uint id, uint scale, FPVideoIsoMediaInfo info, uint[] sizes, long offset)
        {
            using var s = new MemoryStream();
            void N(uint value) => U32(s, value);
            void Box(string type, Action body)
            {
                long pos = s.Position; N(0); Ascii(s, type); body();
                long end = s.Position; s.Position = pos; N(checked((uint)(end - pos))); s.Position = end;
            }
            uint count = (uint)sizes.Length;
            Box("trak", () =>
            {
                Box("tkhd", () =>
                {
                    N(3); N(0); N(0); N(id); N(0); N(checked((uint)Math.Round((double)scale * count / info.TimeScale * info.FrameDelta)));
                    N(0); N(0); N(0); N(0);
                    N(65536); N(0); N(0); N(0); N(65536); N(0); N(0); N(0); N(0x40000000); N(0); N(0);
                });
                Box("mdia", () =>
                {
                    Box("mdhd", () => { N(0); N(0); N(0); N(info.TimeScale); N(checked(info.FrameDelta * count)); N(0x55c40000); });
                    Box("hdlr", () => { N(0); N(0); Ascii(s, "meta"); N(0); N(0); N(0); Ascii(s, "FP GPS\0"); });
                    Box("minf", () =>
                    {
                        Box("nmhd", () => N(0));
                        Box("dinf", () => Box("dref", () => { N(0); N(1); Box("url ", () => N(1)); }));
                        Box("stbl", () =>
                        {
                            Box("stsd", () => { N(0); N(1); Box("mett", () => { N(0); N(1); Ascii(s, "\0application/json\0"); }); });
                            Box("stts", () => { N(0); N(1); N(count); N(info.FrameDelta); });
                            Box("stsc", () => { N(0); N(1); N(1); N(count); N(1); });
                            Box("stsz", () => { N(0); N(0); N(count); foreach (uint size in sizes) N(size); });
                            Box("co64", () => { N(0); N(1); N((uint)(offset >> 32)); N((uint)offset); });
                        });
                    });
                });
            });
            return s.ToArray();
        }
    }
}
