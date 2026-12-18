// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.IO;
    using UnityEngine;

    /// <summary>The hemisphere boundary is a straight line on the perspective image plane.</summary>
    internal static class FPVideoLensFraming
    {
        internal static int Count(FPVideoLensMode mode) => mode == FPVideoLensMode.Both ? 2 : 1;
        internal static FPVideoLensMode Select(FPVideoLensMode mode, int index) =>
            mode != FPVideoLensMode.Both ? mode : index == 0 ? FPVideoLensMode.CameraA : FPVideoLensMode.CameraB;

        internal static string OutputPath(string path, FPVideoLensMode camera)
        {
            string suffix = camera == FPVideoLensMode.CameraA ? "_A" : "_B";
            return Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + suffix + Path.GetExtension(path));
        }

        // Physical optical axis in the stabilized lens basis, before applying the user's rotation.
        internal static Vector3 Axis(FPVideoUnwrapSettings s, FPVideoLensMode lens, Quaternion correction)
        {
            Quaternion home = FPVideoVirtualCamera.Home(s, lens);
            return Quaternion.Inverse(correction * home) * (home * Vector3.forward);
        }

        internal static float MaxFov(Vector3 axis, Vector3 rotation, float aspect)
        {
            var n = Quaternion.Inverse(Quaternion.Euler(rotation)) * axis;
            if (n.z <= 0) return 0;
            float slope = Mathf.Abs(n.x) + Mathf.Abs(n.y) / aspect;
            return Mathf.Min(178.9f, 2 * Mathf.Atan2(n.z, slope) * Mathf.Rad2Deg);
        }

        internal static float Limit(FPVideoUnwrapSettings s, Quaternion correction)
        {
            float aspect = (float)s.width / s.height;
            float limit = MaxFov(Axis(s, Select(s.lensMode, 0), correction), s.rotation, aspect);
            return s.lensMode == FPVideoLensMode.Both
                ? Mathf.Min(limit, MaxFov(Axis(s, FPVideoLensMode.CameraB, correction), s.rotation, aspect)) : limit;
        }

        internal static float RangeLimit(FPVideoUnwrapSettings s, FPVideoNativeSource source, double start, double end)
        {
            var info = source.Info;
            var range = FPVideoUnwrapExport.FrameRange(info, start, end);
            if (!s.stabilizeMotion) return Limit(s, Quaternion.identity);
            float limit = 178.9f;
            for (long i = range.first; i < range.end && limit > 0; i++)
            {
                double seconds = (i == info.MissingFrameIndex ? i - 1 : i) / info.FrameRate;
                limit = Mathf.Min(limit, Limit(s, FPVideoVirtualCamera.Correction(s, source.Motion, seconds)));
            }
            return limit;
        }

        internal static bool FitPitch(FPVideoUnwrapSettings s, Quaternion correction, out float pitch)
        {
            Vector3 a = Axis(s, Select(s.lensMode, 0), correction);
            Vector3 b = Axis(s, FPVideoLensMode.CameraB, correction);
            float aspect = (float)s.width / s.height;
            float best = float.PositiveInfinity;
            pitch = s.rotation.x;
            for (int x = -90; x <= 90; x++)
            {
                float distance = Mathf.Abs(Mathf.DeltaAngle(s.rotation.x, x));
                if (distance >= best) continue;
                var v = new Vector3(x, s.rotation.y, s.rotation.z);
                if (MaxFov(a, v, aspect) < s.horizontalFov ||
                    s.lensMode == FPVideoLensMode.Both && MaxFov(b, v, aspect) < s.horizontalFov) continue;
                best = distance;
                pitch = x;
            }
            return !float.IsPositiveInfinity(best);
        }

        internal static float Outside(FPVideoUnwrapSettings s, FPVideoLensMode lens, Quaternion correction)
        {
            var n = Quaternion.Inverse(Quaternion.Euler(s.rotation)) * Axis(s, lens, correction);
            double t = Math.Tan(s.horizontalFov * Math.PI / 360);
            double x = Math.Abs(n.x) * t, y = Math.Abs(n.y) * t * s.height / s.width;
            // Clip the rectangle against n.x*u + n.y*v + n.z >= 0.
            // The smaller segment is either a corner triangle or a trapezoid.
            double d = Math.Abs(n.z), lo = Math.Min(x, y), hi = Math.Max(x, y);
            double part = d >= hi + lo ? 0 : d <= hi - lo ? .5 * (1 - d / hi)
                : (hi + lo - d) * (hi + lo - d) / (8 * hi * lo);
            return (float)(n.z < 0 ? 1 - part : part);
        }
    }
}
