// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using UnityEngine;

    /// <summary>One native decode pass for all views. Publish a new directory only after every selected frame is written.</summary>
    internal sealed class FPVideoImageSequenceExport : IDisposable
    {
        private readonly FPVideoNativeSource source;
        private readonly FPVideoGpsTimeline data;
        private readonly FPVideoImageOptions options;
        private readonly FPVideoUnwrapSettings[] settings;
        private readonly FPVideoVirtualCamera[] views;
        private readonly string folder, staging;
        private readonly long start, end;
        private long frame;
        private FPVideoNativeDecoder decoder;
        private FPVideoUnwrapRenderer renderer;
        private Texture2D input, output, scratch;
        private StreamWriter csv, json, profile, meshroom;
        private bool disposed;
        private int written;
        internal int Written => written;
        internal bool Finished { get; private set; }
        internal float Progress => (float)(frame - start) / (end - start);
        internal string Folder => folder;

        internal static long Count(long first, long end, int interval) => interval <= 0 || end <= first ? 0 : 1 + (end - first - 1) / interval;

        internal FPVideoImageSequenceExport(FPVideoNativeSource source, FPVideoUnwrapSettings current, FPVideoGpsTimeline data,
            FPVideoImageOptions options, double from, double to, string folder)
        {
            this.source = source; this.data = data;
            this.options = options = JsonUtility.FromJson<FPVideoImageOptions>(JsonUtility.ToJson(options));
            var range = FPVideoUnwrapExport.FrameRange(source.Info, from, to);
            start = frame = range.first + options.first; end = range.end;
            if (options.first < 0 || start >= end || options.interval < 1 || options.quality < 1 || options.quality > 100)
                throw new ArgumentException("Check first frame offset, interval and JPEG quality.");
            if (!options.images && !options.csv && !options.json) throw new ArgumentException("Choose an image or metadata output.");
            if (data == null || data.frames.Length != source.Info.TimelineFrameCount || data.fps != source.Info.FrameRate)
                throw new InvalidOperationException("Generate GPS data for this source first.");
            if (!source.Ready.IsCompletedSuccessfully || (current.stabilizeMotion && source.Motion?.Ready != true))
                throw new InvalidOperationException("Wait for the source and IMU to load.");
            var selected = options.allViews ? options.views : new List<FPVideoVirtualCamera> { FPVideoVirtualCamera.Capture("View", current) };
            if (selected == null || selected.Count == 0) throw new ArgumentException("Save at least one camera view.");
            selected = FPVideoVirtualCamera.Expand(selected, current);
            views = new FPVideoVirtualCamera[selected.Count]; settings = new FPVideoUnwrapSettings[selected.Count];
            for (int i = 0; i < views.Length; i++)
            {
                var s = settings[i] = current.Snapshot();
                selected[i].Apply(s); s.Validate();
                if (options.target == FPVideoTarget.GaussianSplatting && s.projection != FPVideoProjection.Perspective)
                    throw new ArgumentException("Use perspective views for pinhole splat transforms.");
                views[i] = FPVideoVirtualCamera.Capture(selected[i].name, s);
            }
            if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) throw new ArgumentException("Enter a full path for a new dataset directory.");
            this.folder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Directory.Exists(this.folder) || File.Exists(this.folder)) throw new IOException("Dataset already exists. Choose a new folder name.");
            staging = this.folder + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                Directory.CreateDirectory(staging);
                if (options.images)
                {
                    decoder = new FPVideoNativeDecoder(source.DecodePath, source.SecondDecodePath);
                    decoder.Seek((start == source.Info.MissingFrameIndex ? start - 1 : start) / data.fps);
                    input = Texture(source.Info.Width, source.Info.Height);
                    scratch = Texture(2, 2);
                    renderer = new FPVideoUnwrapRenderer(); renderer.SetMotion(source.Motion);
                }
                if (options.csv)
                {
                    csv = Writer("Images.csv");
                    csv.WriteLine("file,source_frame,source_s,utc,longitude,latitude,elevation_m,hacc_m" + (options.poses ? ",east_m,up_m,north_m,qx,qy,qz,qw" : ""));
                }
                if (options.json) { json = Writer("Images.json"); json.WriteLine("["); }
                if (options.intrinsics) for (int i = 0; i < views.Length; i++)
                    File.WriteAllText(Path.Combine(staging, $"Camera_{i:D2}.json"), JsonUtility.ToJson(views[i], true));
                switch (options.target)
                {
                    case FPVideoTarget.Meshroom:
                        profile = Writer("CameraInit.csv"); profile.WriteLine("file,width,height,projection,focal_px,cx,cy,horizontal_fov_deg");
                        if (Array.TrueForAll(views, v => v.projection == FPVideoProjection.Perspective)) BeginMeshroom();
                        break;
                    case FPVideoTarget.RealityCaptureRealityScan: profile = Writer("FlightLog.csv"); break;
                    case FPVideoTarget.ITwinCapture: profile = Writer("PhotoPositions.txt"); break;
                    case FPVideoTarget.ArcGISDrone2Map:
                        profile = Writer("GPS.csv"); profile.WriteLine("ImageName,Latitude,Longitude,Altitude"); break;
                    case FPVideoTarget.Cesium: profile = Writer("Cameras.geojson"); profile.WriteLine("{\"type\":\"FeatureCollection\",\"features\":["); break;
                    case FPVideoTarget.GaussianSplatting:
                        profile = Writer("transforms.json"); profile.WriteLine("{\"camera_model\":\"OPENCV\",\"frames\":["); break;
                }
                File.WriteAllText(Path.Combine(staging, "Recording.json"), JsonUtility.ToJson(new Report
                {
                    video = source.OriginalPath,
                    frameRate = data.fps,
                    first = start,
                    endExclusive = end,
                    options = options,
                    alignment = data.alignment,
                    gps = data.options,
                    settings = settings,
                    originLat = data.frames[0].latitude,
                    originLon = data.frames[0].longitude
                }, true));
            }
            catch { Dispose(); throw; }
        }
        [Serializable]
        private sealed class Report
        {
            public string video;
            public double frameRate, originLat, originLon;
            public long first, endExclusive;
            public FPVideoImageOptions options;
            public FPVideoGpsAlignment alignment;
            public FPVideoGpsOptions gps;
            public FPVideoUnwrapSettings[] settings;
        }
        private StreamWriter Writer(string name) => new StreamWriter(Path.Combine(staging, name));
        // AliceVision SfM 1.2.1 specifies focal lengths in pixels and principal point relative to the image centre.
        private void BeginMeshroom()
        {
            meshroom = Writer("CameraInit.sfm");
            meshroom.WriteLine("{\"version\":[1,2,1],\"intrinsics\":[");
            for (int i = 0; i < views.Length; i++)
            {
                var v = views[i];
                if (i > 0) meshroom.WriteLine(",");
                meshroom.Write(FormattableString.Invariant($"{{\"intrinsicId\":{i},\"width\":{v.width},\"height\":{v.height},\"serialNumber\":\"FP{i}\",\"type\":\"pinhole\","));
                meshroom.Write(FormattableString.Invariant($"\"pxFocalLength\":[{v.fx:R},{v.fy:R}],\"pxInitialFocalLength\":{v.fx:R},\"principalPoint\":[0,0],\"distortionParams\":[],\"locked\":false}}"));
            }
            meshroom.WriteLine("],\"views\":[");
        }
        private static Texture2D Texture(int width, int height) => new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };

        internal void Tick()
        {
            if (Finished || disposed) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                long expected = frame == source.Info.MissingFrameIndex ? frame - 1 : frame;
                double seconds = expected / data.fps;
                bool selected = (frame - start) % options.interval == 0;
                if (decoder != null && (expected == frame || frame == start))
                {
                    bool keep = selected || (frame + 1 == source.Info.MissingFrameIndex && (frame + 1 - start) % options.interval == 0);
                    if (!(keep ? decoder.Read(input, out double pts) : decoder.Skip(scratch, out pts))) throw new EndOfStreamException("Unexpected end of image sequence.");
                    if (frame == start && pts + 1e-6 < seconds) continue;
                    if (!(Math.Abs(pts - seconds) <= .5 / data.fps + .00001)) throw new InvalidDataException($"Unexpected image timestamp {pts:F6} at frame {frame}.");
                    seconds = pts;
                }
                if (selected)
                    for (int i = 0; i < views.Length; i++) Write(i, seconds);
                frame += decoder == null ? options.interval : 1;
            } while (frame < end && clock.ElapsedMilliseconds < 12);
            if (frame < end) return;
            json?.WriteLine("]");
            meshroom?.WriteLine("]}");
            if (options.target == FPVideoTarget.GaussianSplatting || options.target == FPVideoTarget.Cesium) profile.WriteLine("]}");
            Release();
            Directory.Move(staging, folder);
            Finished = true;
        }

        private void Write(int i, double seconds)
        {
            var s = settings[i]; var camera = views[i]; var f = data.frames[frame];
            var q = (f.physical * FPVideoVirtualCamera.View(s, source.Motion, seconds)).normalized;
            bool jpeg = options.format == FPVideoImageFormat.JPEG;
            string name = $"V{i:D2}_F{frame:D8}." + (jpeg ? "jpg" : "png");
            if (options.images)
            {
                if (output == null || output.width != s.width || output.height != s.height)
                {
                    if (output != null) UnityEngine.Object.DestroyImmediate(output);
                    output = Texture(s.width, s.height);
                }
                renderer.Render(input, s, s.width, s.height, sourceSeconds: seconds, frameSeconds: 1 / data.fps);
                renderer.ReadBack(output, false);
                var bytes = jpeg ? output.EncodeToJPG(options.quality) : output.EncodeToPNG();
                using var file = File.Create(Path.Combine(staging, name));
                if (jpeg && options.exif) FPVideoGpsExif.Write(file, bytes, f, q, camera);
                else file.Write(bytes, 0, bytes.Length);
            }
            string position = FormattableString.Invariant($"{f.cameraLon:R},{f.cameraLat:R},{f.elevation:R}");
            csv?.WriteLine(FormattableString.Invariant($"{name},{frame},{f.seconds:R},{f.Utc},{position},{f.accuracy:R}") +
                (options.poses ? FormattableString.Invariant($",{f.camera.x:R},{f.camera.y:R},{f.camera.z:R},{q.x:R},{q.y:R},{q.z:R},{q.w:R}") : ""));
            string separator = written == 0 ? "" : ",";
            if (json != null)
            {
                string extra = options.poses ? ",\"rotation\":" + JsonUtility.ToJson(q) + ",\"position\":" + JsonUtility.ToJson(f.camera) : "";
                json.WriteLine(separator + "{\"file\":\"" + name + "\",\"utc\":\"" + f.Utc + "\",\"frame\":" + frame + ",\"lonLatHeight\":[" + position + "]" + extra + "}");
            }
            switch (options.target)
            {
                case FPVideoTarget.Meshroom:
                    if (meshroom != null)
                    {
                        string path = Path.Combine(folder, name).Replace('\\', '/').Replace("\"", "\\\"");
                        meshroom.WriteLine(separator + FormattableString.Invariant($"{{\"viewId\":{written},\"poseId\":{written},\"intrinsicId\":{i},\"path\":\"{path}\",\"width\":{s.width},\"height\":{s.height},\"metadata\":{{}}}}"));
                    }
                    profile.WriteLine(FormattableString.Invariant($"{name},{s.width},{s.height},{s.projection},{camera.fx:R},{camera.cx},{camera.cy},{camera.horizontalFov:R}")); break;
                case FPVideoTarget.RealityCaptureRealityScan: profile.WriteLine(name + "," + position); break;
                case FPVideoTarget.ITwinCapture: profile.WriteLine(name + "\t" + position.Replace(',', '\t')); break;
                case FPVideoTarget.ArcGISDrone2Map: profile.WriteLine(FormattableString.Invariant($"{name},{f.cameraLat:R},{f.cameraLon:R},{f.elevation:R}")); break;
                case FPVideoTarget.Cesium:
                    profile.WriteLine(separator + "{\"type\":\"Feature\",\"properties\":{\"file\":\"" + name + "\"},\"geometry\":{\"type\":\"Point\",\"coordinates\":[" + position + "]}}"); break;
                case FPVideoTarget.GaussianSplatting:
                    // World ENU, camera right/up/back (OpenGL). Columns are basis vectors and camera centre.
                    var r = q * Vector3.right; var u = q * Vector3.up; var b = q * Vector3.back; var p = f.camera;
                    profile.Write(separator + "{\"file_path\":\"" + name + "\",");
                    profile.Write(FormattableString.Invariant($"\"w\":{s.width},\"h\":{s.height},\"fl_x\":{camera.fx:R},\"fl_y\":{camera.fy:R},\"cx\":{camera.cx},\"cy\":{camera.cy},"));
                    profile.WriteLine(FormattableString.Invariant($"\"transform_matrix\":[[{r.x:R},{u.x:R},{b.x:R},{p.x:R}],[{r.z:R},{u.z:R},{b.z:R},{p.z:R}],[{r.y:R},{u.y:R},{b.y:R},{p.y:R}],[0,0,0,1]]}}")); break;
            }
            written++;
        }
        private void Release()
        {
            csv?.Dispose(); json?.Dispose(); profile?.Dispose(); meshroom?.Dispose(); decoder?.Dispose(); decoder = null;
            renderer?.Dispose(); renderer = null;
            if (input != null) UnityEngine.Object.DestroyImmediate(input);
            if (scratch != null) UnityEngine.Object.DestroyImmediate(scratch);
            if (output != null) UnityEngine.Object.DestroyImmediate(output);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { Release(); }
            finally { if (!Finished && Directory.Exists(staging)) Directory.Delete(staging, true); }
        }
    }
}
