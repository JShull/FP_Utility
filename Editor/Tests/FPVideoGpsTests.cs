// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Tests
{
    using System;
    using System.IO;
    using System.Threading;
    using FuzzPhyte.Utility.Editor.Video;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class FPVideoGpsTests
    {
        [Test]
        public void GpsWeekUsesLeapSecondsAndNearestTiesSelectEarlier()
        {
            Assert.That(FPVideoBlueBoatLog.UnixMs(2448, 407828755), Is.EqualTo(1796923010755L));
            var a = new FPVideoBlueBoatLog.Fix { t = 0, lat = 10, lon = 179.99 };
            var b = new FPVideoBlueBoatLog.Fix { t = .1, lat = 11, lon = -179.99 };
            Assert.That(FPVideoGpsTimeline.Position(a, b, .05, FPVideoSampling.Nearest).lat, Is.EqualTo(10));
            var f = FPVideoGpsTimeline.Position(a, b, .05, FPVideoSampling.Interpolated);
            Assert.That(f.lat, Is.EqualTo(10.5));
            Assert.That(Math.Abs(f.lon), Is.EqualTo(180).Within(1e-8));
            b.t = 1;
            Assert.Throws<InvalidDataException>(() => FPVideoGpsTimeline.Position(a, b, .05, FPVideoSampling.Nearest));
        }
        [Test]
        public void LocalCoordinatesRoundTrip()
        {
            var geo = new FPVideoGeoMath(36.977, -76.299, 2);
            var delta = new Vector3(-50, 4, 100);
            geo.Offset(delta, out double lat, out double lon);
            Assert.That(Vector3.Distance(geo.Local(lat, lon, 6), delta), Is.LessThan(.002));
        }
        [Test]
        public void SphericalCropHasLinearAnglesAndPoseUsesView()
        {
            var s = new FPVideoUnwrapSettings { projection = FPVideoProjection.EquirectangularCrop, horizontalFov = 120, rotation = new Vector3(0, 90, 0) };
            var q = FPVideoVirtualCamera.View(s, null, 0);
            Assert.That(Vector3.Angle(q * Vector3.forward, Vector3.right), Is.LessThan(.01));
            Assert.That(Vector3.Angle(s.OutputDirection(new Vector2(.75f, .5f)), Vector3.right), Is.EqualTo(30).Within(.001));
            Assert.That(FPVideoImageSequenceExport.Count(0, 13712, 10), Is.EqualTo(1372));
        }

        private static FPVideoGpsTimeline Synthetic(int frames = 25)
        {
            var log = new FPVideoBlueBoatLog { epoch = 1796923010755L, duration = frames / 25d };
            for (int i = 0; i <= frames; i++)
            {
                log.fixes.Add(new FPVideoBlueBoatLog.Fix { t = i / 25d, lat = 36 + i * 1e-6, lon = -76, alt = i - 10, status = 4 });
                log.attitude.Add(new FPVideoBlueBoatLog.Sample(i / 25d, new Vector3(0, i % 2 == 0 ? 359 : 1, 0)));
            }
            return FPVideoGpsTimeline.Build(log, new FPVideoGpsAlignment(), new FPVideoGpsOptions
            {
                water = -3,
                height = 2,
                offset = new Vector3(1, 2, 3),
                manualMs = 20
            }, new FPVideoIsoMediaInfo
            {
                TimeScale = 25,
                FrameDelta = 1,
                FrameCount = frames
            }, default);
        }
        [Test]
        public void CameraLeverAndFixedWaterUseAttitudeWithoutAltitudeNoise()
        {
            var timeline = Synthetic();
            var a = timeline.frames[0]; var b = timeline.frames[24];
            Assert.AreNotEqual(a.rawAltitude, b.rawAltitude);
            Assert.That(a.elevation, Is.EqualTo(-1).Within(.00001));
            Assert.That(b.elevation, Is.EqualTo(-1).Within(.00001));
            Assert.That(a.unixMicros, Is.EqualTo(1796923010775000L));
            Assert.Less(Vector3.Distance(a.camera, new Vector3(1, 2, 3)), .0001f);
            Assert.Greater(a.cameraLat, a.latitude); Assert.Greater(a.cameraLon, a.longitude);
            Assert.That(timeline.Index(.999), Is.EqualTo(24));
        }
        [Test]
        public void ProxyScrubsInBothDirectionsAndKeepsModelChild()
        {
            var scene = new FPVideoGpsScene();
            var data = Synthetic();
            try
            {
                scene.Create();
                var reconnected = new FPVideoGpsScene();
                Assert.IsTrue(reconnected.Bind(scene.Root));
                Assert.IsFalse(reconnected.Bind(scene.Root.Find("BlueBoat/Model")));
                scene = reconnected;
                var model = scene.Root.Find("BlueBoat/Model");
                var child = new GameObject("User model").transform;
                child.SetParent(model, false);
                var camera = scene.Root.Find("BlueBoat/CameraMount/Insta360/VirtualCamera");
                foreach (int i in new[] { 0, 23, 10, 5, 0 })
                {
                    var q = Quaternion.Euler(10, i, 0);
                    scene.Move(data, i, q);
                    Assert.That(Vector3.Distance(camera.position, data.frames[i].camera), Is.LessThan(.0001));
                    Assert.That(Quaternion.Angle(camera.rotation, data.frames[i].physical * q), Is.LessThan(.05));
                    Assert.AreEqual(model, child.parent);
                }
            }
            finally { if (scene.Root) UnityEngine.Object.DestroyImmediate(scene.Root.gameObject); }
        }
        [Test]
        public void MatchRejectsNoMotionAndRecoversKnownDriftAndMount()
        {
            var a = new System.Collections.Generic.List<FPVideoBlueBoatLog.Sample>();
            var b = new System.Collections.Generic.List<FPVideoBlueBoatLog.Sample>();
            Assert.IsFalse(FPVideoGpsAlignment.Match(a, b, 10, default).matched);
            var mount = Quaternion.Euler(25, -20, 10);
            var random = new System.Random(25);
            for (int i = 0; i < 25000; i++)
            {
                double t = i * .005;
                Vector3 v = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f);
                a.Add(new FPVideoBlueBoatLog.Sample(t, v));
                b.Add(new FPVideoBlueBoatLog.Sample(t * 1.0004 + .16, mount * v));
            }
            var fit = FPVideoGpsAlignment.Match(a, b, 125, default);
            Assert.IsTrue(fit.matched, fit.message);
            Assert.That(fit.offset, Is.EqualTo(.16).Within(.008));
            Assert.That(fit.drift, Is.EqualTo(.0004).Within(.00008));
            Assert.Less(Quaternion.Angle(fit.mount, mount), 2);
        }
        [Test]
        public void DataFlashSkipsBadFixAndHonorsEmbeddedFieldOrder()
        {
            string path = Path.GetTempFileName();
            try
            {
                using (var w = new BinaryWriter(File.Create(path)))
                {
                    void Header(byte id) => w.Write(new byte[] { 0xa3, 0x95, id });
                    void Text(string s, int n) => w.Write(System.Text.Encoding.ASCII.GetBytes(s.PadRight(n, '\0')));
                    Header(128); w.Write((byte)49); w.Write((byte)33);
                    Text("GPS", 4); Text("QBIHBLLec", 16); Text("TimeUS,Status,GMS,GWk,NSats,Lng,Lat,Alt,HDop", 64);
                    for (int i = 0; i < 3; i++)
                    {
                        Header(49); w.Write(1000000L + i * 100000L); w.Write((byte)(i == 0 ? 1 : 4)); w.Write(407828755 + i * 100);
                        w.Write((ushort)2448); w.Write((byte)15); w.Write(-762000000); w.Write(369000000); w.Write(-200); w.Write((short)85);
                    }
                    w.Write((byte)0xa3);
                }
                var log = FPVideoBlueBoatLog.Read(path, 1796923010755, 1, default);
                Assert.AreEqual(1, log.skippedBytes);
                Assert.AreEqual(1, log.rejected);
                Assert.AreEqual(2, log.fixes.Count);
                Assert.That(log.fixes[0].lon, Is.EqualTo(-76.2).Within(.000001));
                Assert.That(log.fixes[1].t, Is.EqualTo(.2).Within(.000001));
                Assert.Throws<OperationCanceledException>(() => FPVideoBlueBoatLog.Read(path, 1796923010755, 1, new CancellationToken(true)));
                File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
                Assert.Throws<InvalidDataException>(() => FPVideoBlueBoatLog.Read(path, 1796923010755, 1, default));
            }
            finally { File.Delete(path); }
        }
        [Test]
        public void SampledImagesMatchSequentialDecodeAndCarryGps()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var path = Path.Combine(root, "test.mp4");
                FPVideoUnwrapTests.CreateFixture(path);
                using var source = new FPVideoNativeSource(path);
                var settings = new FPVideoUnwrapSettings { sourceProjection = FPVideoSourceProjection.Equirectangular, width = 320, height = 160 };
                foreach (int step in new[] { 1, 5 })
                {
                    var opt = new FPVideoImageOptions { interval = step };
                    using var job = new FPVideoImageSequenceExport(source, settings, Synthetic(), opt, 0, 1, Path.Combine(root, step.ToString()));
                    while (!job.Finished) job.Tick();
                    Assert.AreEqual(25 / step, job.Written);
                }
                foreach (var file in Directory.GetFiles(Path.Combine(root, "5"), "*.jpg"))
                {
                    var bytes = File.ReadAllBytes(file);
                    Assert.AreEqual(225, bytes[3]);
                    CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(root, "1", Path.GetFileName(file))), bytes);
                }
                Assert.Throws<IOException>(() => new FPVideoImageSequenceExport(source, settings, Synthetic(), new FPVideoImageOptions(), 0, 1, Path.Combine(root, "1")));
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public void TrimmedMp4HasTimedJsonAndPreservesNativePlayback()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var texture = new Texture2D(320, 160, TextureFormat.RGBA32, false);
            try
            {
                string path = Path.Combine(root, "input.mp4"), output = Path.Combine(root, "output.mp4");
                FPVideoUnwrapTests.CreateFixture(path);
                using var source = new FPVideoNativeSource(path);
                var settings = new FPVideoUnwrapSettings { sourceProjection = FPVideoSourceProjection.Equirectangular, width = 320, height = 160 };
                using var movie = new FPVideoUnwrapExport(source, settings, .2, .6, output, true, timeline: Synthetic());
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (!movie.Finished && timer.Elapsed.TotalSeconds < 20) { movie.Tick(); Thread.Sleep(1); }
                Assert.IsTrue(movie.Succeeded, movie.Error);
                var info = FPVideoIsoMediaInfo.Read(output);
                Assert.AreEqual(10, info.FrameCount); Assert.IsTrue(info.HasAudio);
                byte[] bytes = File.ReadAllBytes(output);
                var text = System.Text.Encoding.ASCII.GetString(bytes);
                Assert.That(text, Does.Contain("mett"));
                int last = text.LastIndexOf("co64", StringComparison.Ordinal);
                int sizes = text.LastIndexOf("stsz", StringComparison.Ordinal);
                int U32(int p) => bytes[p] << 24 | bytes[p + 1] << 16 | bytes[p + 2] << 8 | bytes[p + 3];
                Assert.AreEqual(10, U32(sizes + 12));
                int cursor = U32(last + 16);
                using var decoder = new FPVideoNativeDecoder(output);
                for (int i = 0; i < 10; i++)
                {
                    int size = U32(sizes + 16 + i * 4);
                    var sample = System.Text.Encoding.UTF8.GetString(bytes, cursor, size);
                    Assert.That(sample, Does.Contain("\"sourceFrame\":" + (i + 5) + ","));
                    Assert.That(sample, Does.Contain("\"elevationM\":-1"));
                    cursor += size;
                    Assert.IsTrue(decoder.Read(texture, out double pts));
                    Assert.That(pts, Is.EqualTo(i / 25d).Within(.001));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); Directory.Delete(root, true); }
        }

        // Opt-in recording smoke test. Call from the connected Editor with external source paths and a fresh output folder.
        internal static string VerifyRecording(string video, string bin, string folder)
        {
            if (Directory.Exists(folder)) throw new IOException("Choose a new test directory.");
            Directory.CreateDirectory(folder);
            var meta = FPVideoCameraMetadata.Read(video);
            using var source = new FPVideoNativeSource(video);
            var info = source.Info;
            var log = FPVideoBlueBoatLog.Read(bin, meta.CaptureUnixMs, info.Duration, default);
            var fit = FPVideoGpsAlignment.Analyze(log, video, meta, default);
            var s = new FPVideoUnwrapSettings
            {
                projection = FPVideoProjection.Perspective,
                width = 1920,
                height = 1080,
                horizontalFov = 100,
                useFactoryCalibration = true,
                factoryCalibration = meta.Factory
            };
            var project = new FPVideoRecordingProject
            {
                alignment = fit,
                gps = new FPVideoGpsOptions { sampling = FPVideoSampling.Interpolated },
                settings = s,
                images = new FPVideoImageOptions(),
                start = 0,
                end = info.Duration,
                embed = true
            };
            project.Identify(video, bin);
            var directory = Path.Combine(folder, "Project");
            var timeline = System.Threading.Tasks.Task.Run(() => project.Generate(directory, log, info, default)).GetAwaiter().GetResult();
            var reloaded = FPVideoRecordingProject.Open(Path.Combine(directory, "Project.json"));
            var restored = FPVideoGpsTimeline.Build(reloaded.ReadCache(directory), reloaded.alignment, reloaded.gps, info, default);
            Assert.AreEqual(timeline.frames[100].cameraLon, restored.frames[100].cameraLon, 1e-9);
            Assert.AreEqual(timeline.frames[100].unixMicros, restored.frames[100].unixMicros);
            Assert.IsTrue(fit.mountValid);
            Assert.AreEqual(info.TimelineFrameCount, timeline.frames.Length);
            source.Ready.GetAwaiter().GetResult();
            var images = new FPVideoImageOptions { allViews = true };
            images.views.Add(FPVideoVirtualCamera.Capture("Lens", s));
            s.rotation = Quaternion.Inverse(fit.mount).eulerAngles;
            images.views.Add(FPVideoVirtualCamera.Capture("Bow", s));
            s.projection = FPVideoProjection.EquirectangularCrop;
            images.views.Add(FPVideoVirtualCamera.Capture("Crop", s));
            s.projection = FPVideoProjection.Perspective; s.width = 960; s.height = 720;
            s.rotation = (Quaternion.Inverse(fit.mount) * Quaternion.Euler(70, 0, 0)).eulerAngles;
            images.views.Add(FPVideoVirtualCamera.Capture("Hull", s));
            using (var export = new FPVideoImageSequenceExport(source, s, timeline, images, 0, 21 / info.FrameRate, Path.Combine(folder, "Images")))
            {
                while (!export.Finished) export.Tick();
                Assert.AreEqual(12, export.Written);
            }
            source.LoadMotion(meta);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!source.Motion.Ready && source.Motion.Error == null && timer.Elapsed.TotalSeconds < 30)
            { source.Motion.Update(); Thread.Sleep(1); }
            Assert.IsTrue(source.Motion.Ready, source.Motion.Error);
            s.projection = FPVideoProjection.Perspective;
            s.stabilizeMotion = true; s.rotation = new Vector3(0, 10, 0); s.width = 1280; s.height = 720;
            string mp4 = Path.Combine(folder, "Timed.mp4");
            using (var movie = new FPVideoUnwrapExport(source, s, 1, 1.4, mp4, true, timeline: timeline))
            {
                while (!movie.Finished && timer.Elapsed.TotalSeconds < 75) { movie.Tick(); Thread.Sleep(1); }
                Assert.IsTrue(movie.Succeeded, movie.Error);
                var output = FPVideoIsoMediaInfo.Read(mp4);
                Assert.AreEqual(20, output.FrameCount);
                Assert.That(output.HasAudio);
            }
            foreach (FPVideoTarget target in Enum.GetValues(typeof(FPVideoTarget)))
            {
                var o = new FPVideoImageOptions { target = target, images = target == FPVideoTarget.GaussianSplatting || target == FPVideoTarget.Meshroom };
                using var export = new FPVideoImageSequenceExport(source, s, restored, o, 1, 1.4, Path.Combine(folder, target.ToString()));
                while (!export.Finished) export.Tick();
                Assert.AreEqual(2, export.Written);
            }
            var cancelDir = Path.Combine(folder, "Cancel");
            using (var cancelled = new FPVideoImageSequenceExport(source, s, restored, new FPVideoImageOptions(), 0, 1, cancelDir)) cancelled.Tick();
            Assert.IsFalse(Directory.Exists(cancelDir));
            Assert.IsEmpty(Directory.GetDirectories(folder, "*.partial"));
            return folder + " " + timeline.frames.Length + " frames, " + log.total + " fixes, " + fit.offset + " s, " + fit.mount.eulerAngles;
        }
    }
}
