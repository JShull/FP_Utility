// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using UnityEngine;
    using Sample = FPVideoBlueBoatLog.Sample;

    [Serializable]
    internal sealed class FPVideoGpsAlignment
    {
        public double offset, correlation, drift, measuredDrift, mountScore;
        public int windows;
        public Quaternion mount = Quaternion.identity;
        public bool matched, mountValid;
        public string message;

        // Compare angular speeds, invariant to camera mount. Average over 50 ms on a common 100 Hz clock.
        private static Vector3[] Filter(List<Sample> input, double start, int n)
        {
            var result = new Vector3[n];
            int left = 0, right = 0;
            Vector3 sum = default;
            for (int i = 0; i < n; i++)
            {
                double t = start + i * .01;
                while (right < input.Count && input[right].t < t + .025) sum += input[right++].v;
                while (left < right && input[left].t < t - .025) sum -= input[left++].v;
                if (right > left && input[right - 1].t - input[left].t > .025) result[i] = sum / (right - left);
            }
            return result;
        }

        internal static FPVideoGpsAlignment Analyze(FPVideoBlueBoatLog log, string path, FPVideoCameraMetadata meta, CancellationToken token)
        {
            if (!FPVideoImuMotion.Supported(meta) || log.gyro.Count < 100)
                return new FPVideoGpsAlignment { message = "No supported pair of IMUs. Using clocks and manual mount." };
            var bytes = FPVideoInstaMetadata.Read(path).ReadRecord(path, 3, 128 * 1024 * 1024);
            if (bytes == null || bytes.Length % 20 != 0) throw new InvalidDataException("Invalid camera motion record.");
            var camera = new List<Sample>(bytes.Length / 20);
            float scale = meta.GyroRangeDps * Mathf.Deg2Rad / 32768;
            int Count(int p) => BitConverter.ToUInt16(bytes, p) - 32768;
            for (int i = 0; i < bytes.Length; i += 20)
            {
                double t = (BitConverter.ToInt64(bytes, i) - (long)meta.FirstFrameTimestamp) * 1e-6 - meta.GyroTimestamp * .001;
                if (i != 0 && t <= camera[camera.Count - 1].t) throw new InvalidDataException("Camera IMU clock reset.");
                camera.Add(new Sample(t, new Vector3(-Count(i + 18), Count(i + 14), -Count(i + 16)) * scale));
            }
            return Match(camera, log.gyro, log.duration, token);
        }

        private const int Radius = 1000;
        internal static FPVideoGpsAlignment Match(List<Sample> camera, List<Sample> boat, double duration, CancellationToken token)
        {
            var result = new FPVideoGpsAlignment { message = "Insufficient shared motion. Using clock alignment and manual mount." };
            int n = checked((int)(duration * 100));
            if (n < 400) return result;
            Vector3[] a = Filter(camera, 0, n), b = Filter(boat, -10, n + 2 * Radius);
            var x = Array.ConvertAll(a, v => (double)v.magnitude);
            var y = Array.ConvertAll(b, v => (double)v.magnitude);
            var peaks = new List<(double t, double shift, double score)>();
            int length = Math.Min(n, 2500);
            for (int start = 0; start + length <= n; start += length)
            {
                token.ThrowIfCancellationRequested();
                double sx = 0, xx = 0;
                for (int i = start; i < start + length; i++) { sx += x[i]; xx += x[i] * x[i]; }
                xx -= sx * sx / length;
                if (xx < length * .000025) continue;
                double Score(int delay)
                {
                    double sy = 0, yy = 0, xy = 0;
                    for (int i = start; i < start + length; i++)
                    {
                        double v = y[i + Radius + delay];
                        sy += v; yy += v * v; xy += v * x[i];
                    }
                    return (xy - sx * sy / length) / Math.Sqrt(xx * Math.Max(1e-12, yy - sy * sy / length));
                }
                int best = 0;
                double peak = -1, other = -1;
                for (int d = -Radius; d <= Radius; d += 2)
                {
                    double score = Score(d);
                    if (score > peak) { peak = score; best = d; }
                }
                if (peak < .65 || Math.Abs(best) >= Radius - 1) continue;
                for (int d = -Radius; d <= Radius; d += 5)
                    if (Math.Abs(d - best) > 30) other = Math.Max(other, Score(d));
                if (peak - other < .06) continue;
                if (Score(best - 1) > peak) best--;
                else if (Score(best + 1) > peak) best++;
                double l = Score(best - 1), r = Score(best + 1);
                peak = Score(best);
                double delta = .5 * (r - l) / Math.Max(1e-9, 2 * peak - l - r);
                peaks.Add(((start + .5 * length) * .01, (best + delta) * .01, peak));
            }
            if (peaks.Count == 0) return result;
            peaks.Sort((p, q) => p.shift.CompareTo(q.shift));
            double median = peaks[peaks.Count / 2].shift;
            peaks.RemoveAll(p => Math.Abs(p.shift - median) > .15);
            if (peaks.Count * 2 <= n / length) return result;
            double meanT = 0, meanD = 0;
            result.windows = peaks.Count;
            foreach (var p in peaks) { meanT += p.t; meanD += p.shift; result.correlation += p.score; }
            meanT /= peaks.Count; meanD /= peaks.Count; result.correlation /= peaks.Count;
            double tt = 0, td = 0, residual = 0;
            foreach (var p in peaks) { tt += (p.t - meanT) * (p.t - meanT); td += (p.t - meanT) * (p.shift - meanD); }
            double slope = tt > 0 ? td / tt : 0;
            foreach (var p in peaks) residual += Math.Pow(p.shift - meanD - slope * (p.t - meanT), 2);
            result.measuredDrift = slope;
            // Only apply a significant trend exceeding 10 ms over the clip and supported by several windows.
            if (peaks.Count >= 4 && Math.Abs(slope) * duration > .01 && Math.Abs(slope) < .001 &&
                slope * slope * tt > 9 * residual / (peaks.Count - 2)) result.drift = slope;
            result.offset = meanD - result.drift * meanT;
            result.matched = true;
            result.FitMount(a, b);
            result.message = result.mountValid ? "Motion matched. Verify forward against the bow." : "Timing matched. Rotation underconstrained, using manual mount.";
            return result;
        }

        // Fit a proper rotation to centered angular velocities. Torque iteration on the 3x3 cross covariance.
        private void FitMount(Vector3[] camera, Vector3[] boat)
        {
            Vector3 sumA = default, sumB = default, c0 = default, c1 = default, c2 = default;
            double aa = 0, bb = 0;
            int count = 0;
            for (int i = 0; i < camera.Length; i++)
            {
                double k = Radius + i * (1 + drift) + offset * 100;
                int j = (int)Math.Floor(k);
                if (j < 0 || j + 1 >= boat.Length) continue;
                var a = camera[i]; var b = Vector3.Lerp(boat[j], boat[j + 1], (float)(k - j));
                if (a.sqrMagnitude == 0 || b.sqrMagnitude == 0) continue;
                sumA += a; sumB += b; aa += a.sqrMagnitude; bb += b.sqrMagnitude;
                c0 += a.x * b; c1 += a.y * b; c2 += a.z * b; count++;
            }
            if (count < 200) return;
            c0 -= sumA.x / count * sumB; c1 -= sumA.y / count * sumB; c2 -= sumA.z / count * sumB;
            aa -= sumA.sqrMagnitude / count; bb -= sumB.sqrMagnitude / count;
            double norm = Math.Sqrt(Math.Max(0, aa * bb));
            if (norm < 1e-6 || Vector3.Cross(c0, c1).magnitude + Vector3.Cross(c1, c2).magnitude + Vector3.Cross(c2, c0).magnitude < .025 * norm * norm) return;
            foreach (var seed in new[] { Quaternion.identity, Quaternion.Euler(0, 180, 0), Quaternion.Euler(180, 0, 0), Quaternion.Euler(0, 0, 180) })
            {
                Quaternion q = seed;
                for (int i = 0; i < 160; i++)
                {
                    var w = (Vector3.Cross(q * Vector3.right, c0) + Vector3.Cross(q * Vector3.up, c1) + Vector3.Cross(q * Vector3.forward, c2)) / (float)norm;
                    if (w.sqrMagnitude < 1e-12f) break;
                    q = (Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg, w.normalized) * q).normalized;
                }
                double score = (Vector3.Dot(q * Vector3.right, c0) + Vector3.Dot(q * Vector3.up, c1) + Vector3.Dot(q * Vector3.forward, c2)) / norm;
                if (score > mountScore) { mountScore = score; mount = q; }
            }
            mountValid = mountScore > .8;
        }
    }
}
