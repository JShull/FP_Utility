// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using UnityEngine;

    /// <summary>WGS84 ECEF differences in a fixed local East/Up/North basis, metres.</summary>
    internal readonly struct FPVideoGeoMath
    {
        private const double A = 6378137, E2 = 6.6943799901413165e-3, Rad = Math.PI / 180;
        private readonly double x, y, z, sl, cl, sp, cp;
        internal FPVideoGeoMath(double lat, double lon, double altitude)
        {
            sl = Math.Sin(lon * Rad); cl = Math.Cos(lon * Rad); sp = Math.Sin(lat * Rad); cp = Math.Cos(lat * Rad);
            Ecef(lat, lon, altitude, out x, out y, out z);
        }
        private static void Ecef(double lat, double lon, double alt, out double x, out double y, out double z)
        {
            double s = Math.Sin(lat * Rad), n = A / Math.Sqrt(1 - E2 * s * s), r = (n + alt) * Math.Cos(lat * Rad);
            x = r * Math.Cos(lon * Rad); y = r * Math.Sin(lon * Rad); z = (n * (1 - E2) + alt) * s;
        }
        internal Vector3 Local(double lat, double lon, double altitude)
        {
            Ecef(lat, lon, altitude, out double u, out double v, out double w);
            u -= x; v -= y; w -= z;
            double radial = cl * u + sl * v;
            return new Vector3((float)(cl * v - sl * u), (float)(cp * radial + sp * w), (float)(cp * w - sp * radial));
        }
        internal void Offset(Vector3 local, out double lat, out double lon)
        {
            double radial = cp * local.y - sp * local.z;
            double u = x + cl * radial - sl * local.x, v = y + sl * radial + cl * local.x, w = z + sp * local.y + cp * local.z;
            double r = Math.Sqrt(u * u + v * v), p = Math.Atan2(w, r * (1 - E2));
            for (int i = 0; i < 5; i++)
            {
                double s = Math.Sin(p);
                p = Math.Atan2(w + E2 * A * s / Math.Sqrt(1 - E2 * s * s), r);
            }
            lat = p / Rad; lon = Math.Atan2(v, u) / Rad;
        }
        internal static double Longitude(double degrees) => degrees - 360 * Math.Floor((degrees + 180) / 360);
    }
}
