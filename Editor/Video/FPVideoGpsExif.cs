// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using UnityEngine;

    /// <summary>APP1 for newly encoded Unity JPEGs. TIFF offsets are relative to the II header.</summary>
    internal static class FPVideoGpsExif
    {
        internal static void Write(Stream output, byte[] jpeg, FPVideoGpsFrame f, Quaternion pose, FPVideoVirtualCamera camera)
        {
            if (jpeg.Length < 4 || jpeg[0] != 255 || jpeg[1] != 216) throw new InvalidDataException("Expected a JPEG.");
            using var data = new MemoryStream();
            using var w = new BinaryWriter(data);
            var utc = DateTimeOffset.FromUnixTimeSeconds(0).AddTicks(f.unixMicros * 10).UtcDateTime;
            const int main = 8, exif = main + 6 + 12 * 4;
            int count = camera.fx > 0 ? 6 : 5, gps = exif + 6 + 12 * count;
            int payload = gps + 6 + 12 * 12;
            int cursor = payload;
            void Entry(int tag, int type, int n, uint value)
            {
                w.Write((ushort)tag); w.Write((ushort)type); w.Write(n); w.Write(value);
            }
            void Extra(int tag, int type, int n, Action write)
            {
                Entry(tag, type, n, (uint)cursor);
                long pos = data.Position;
                data.Position = cursor; write();
                cursor = ((int)data.Position + 1) & ~1;
                data.Position = pos;
            }
            void Text(int tag, string s) => Extra(tag, 2, s.Length + 1, () => w.Write(Encoding.ASCII.GetBytes(s + "\0")));
            void Rational(double v, uint d = 1) { w.Write(checked((uint)Math.Round(v * d))); w.Write(d); }
            void Coordinate(int tag, double v)
            {
                double degrees = Math.Floor(v), minutes = Math.Floor((v - degrees) * 60);
                Extra(tag, 5, 3, () => { Rational(degrees); Rational(minutes); Rational(((v - degrees) * 60 - minutes) * 60, 10000000); });
            }
            w.Write((ushort)0x4949); w.Write((ushort)42); w.Write(main);
            w.Write((ushort)4);
            Entry(0x112, 3, 1, 1); Text(0x131, "FP Video Unwrap");
            Entry(0x8769, 4, 1, exif); Entry(0x8825, 4, 1, (uint)gps); w.Write(0);
            w.Write((ushort)count);
            Text(0x9003, utc.ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture));
            Text(0x9011, "+00:00"); Text(0x9291, utc.ToString("ffffff", CultureInfo.InvariantCulture));
            Entry(0xa002, 4, 1, (uint)camera.width); Entry(0xa003, 4, 1, (uint)camera.height);
            if (camera.fx > 0) Entry(0xa405, 3, 1, (uint)Math.Max(1, Math.Round(camera.fx * 36 / camera.width)));
            w.Write(0);
            w.Write((ushort)12);
            Entry(0, 1, 4, 0x00000302);
            Entry(1, 2, 2, f.cameraLat < 0 ? 'S' : 'N'); Coordinate(2, Math.Abs(f.cameraLat));
            Entry(3, 2, 2, f.cameraLon < 0 ? 'W' : 'E'); Coordinate(4, Math.Abs(f.cameraLon));
            Entry(5, 1, 1, f.elevation < 0 ? 1u : 0u); Extra(6, 5, 1, () => Rational(Math.Abs(f.elevation), 1000));
            Extra(7, 5, 3, () => { Rational(utc.Hour); Rational(utc.Minute); Rational(utc.Second + (utc.Ticks % 10000000) / 1e7, 1000000); });
            var forward = pose * Vector3.forward;
            double heading = (Math.Atan2(forward.x, forward.z) * 180 / Math.PI + 360) % 360;
            Entry(16, 2, 2, 'T'); Extra(17, 5, 1, () => Rational(heading, 100000));
            Text(18, "WGS-84"); Text(29, utc.ToString("yyyy:MM:dd", CultureInfo.InvariantCulture)); w.Write(0);
            if (data.Position != payload) throw new InvalidDataException("Invalid EXIF directory size.");
            int size = checked((int)data.Length + 8);
            output.Write(jpeg, 0, 2);
            output.Write(new byte[] { 255, 225, (byte)(size >> 8), (byte)size, 69, 120, 105, 102, 0, 0 }, 0, 10);
            data.WriteTo(output);
            output.Write(jpeg, 2, jpeg.Length - 2);
        }
    }
}
