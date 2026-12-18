// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Tests
{
    using System;
    using System.Collections.Generic;
    using FuzzPhyte.Utility.Editor.Video;
    using NUnit.Framework;
    using UnityEngine;

    public sealed class FPVideoLensFramingTests
    {
        private static FPVideoUnwrapSettings Lens(FPVideoLensMode mode) => new FPVideoUnwrapSettings
        {
            lensMode = mode, projection = FPVideoProjection.Perspective, width = 1920, height = 1080,
            horizontalFov = 72, rotation = new Vector3(-70, 15, 0)
        };

        [Test]
        public void CameraBAt72FitsTheLeveledPipeSample()
        {
            var s = Lens(FPVideoLensMode.CameraB);
            s.factoryCalibration = FPVideoFactoryCalibration.Parse(FPVideoFactoryCalibrationTests.X6, 4);
            s.useFactoryCalibration = true;
            // Relative IMU correction at 24.96 s expressed in the lens B basis.
            var home = FPVideoVirtualCamera.Home(s, s.lensMode);
            var local = new Quaternion(.2180116f, -.0001056f, -.04483686f, .9749157f);
            var correction = home * local * Quaternion.Inverse(home);
            Assert.That(FPVideoLensFraming.Limit(s, correction), Is.InRange(72f, 99.99f));
            Assert.That(FPVideoLensFraming.Outside(s, s.lensMode, correction), Is.Zero);
            s.horizontalFov = 100;
            Assert.That(FPVideoLensFraming.Outside(s, s.lensMode, correction), Is.InRange(.001f, .005f));
            s.lensMode = FPVideoLensMode.Both;
            Assert.That(FPVideoLensFraming.Outside(s, FPVideoLensMode.CameraA, correction), Is.InRange(.56f, .60f));
            Assert.That(FPVideoLensFraming.FitPitch(s, correction, out float x), Is.True);
            s.rotation.x = x;
            Assert.That(FPVideoLensFraming.Limit(s, correction), Is.GreaterThanOrEqualTo(100));
        }

        [Test]
        public void FitHandlesTiltRollAspectAndImpossibleCenter()
        {
            var s = Lens(FPVideoLensMode.CameraA);
            s.rotation = new Vector3(0, 60, 0);
            Assert.That(FPVideoLensFraming.Limit(s, Quaternion.identity), Is.EqualTo(60).Within(.001));
            s.rotation.z = 90;
            Assert.That(FPVideoLensFraming.Limit(s, Quaternion.identity), Is.GreaterThan(80));
            s.rotation.y = 180;
            Assert.That(FPVideoLensFraming.Limit(s, Quaternion.identity), Is.Zero);
            Assert.That(FPVideoLensFraming.Outside(s, s.lensMode, Quaternion.identity), Is.EqualTo(1));
            s.rotation = Vector3.right * 90;
            Assert.That(FPVideoLensFraming.Outside(s, s.lensMode, Quaternion.identity), Is.EqualTo(.5).Within(.001));
        }

        [Test]
        public void BothRoundTripsAndExpandsIntoDistinctPoses()
        {
            var s = Lens(FPVideoLensMode.Both);
            var saved = JsonUtility.FromJson<FPVideoVirtualCamera>(JsonUtility.ToJson(FPVideoVirtualCamera.Capture("Bow", s)));
            var list = FPVideoVirtualCamera.Expand(new List<FPVideoVirtualCamera> { saved }, s);
            Assert.That(list.Count, Is.EqualTo(2));
            Assert.That(saved.lensMode, Is.EqualTo(FPVideoLensMode.Both));
            Assert.That(list[0].lensMode, Is.EqualTo(FPVideoLensMode.CameraA));
            Assert.That(list[1].lensMode, Is.EqualTo(FPVideoLensMode.CameraB));
            Assert.That(list[1].fx, Is.EqualTo(960 / Math.Tan(Math.PI / 5)).Within(.001));
            var b = new FPVideoUnwrapSettings();
            list[1].Apply(b);
            Assert.That(b.horizontalFov, Is.EqualTo(72));
            var expected = Quaternion.Euler(0, 180, 0) * Quaternion.Euler(s.rotation);
            Assert.That(Quaternion.Angle(FPVideoVirtualCamera.View(b, null, 0), expected), Is.LessThan(.05f));
            Assert.That(Vector3.Distance(b.OutputDirection(Vector2.one * .5f), expected * Vector3.forward), Is.LessThan(.0001));
        }

        [Test]
        public void LegacyDefaultsRemainCompositeAndRejectIncompatibleIndependentSettings()
        {
            var s = new FPVideoUnwrapSettings();
            Assert.That(s.lensMode, Is.EqualTo(FPVideoLensMode.Composite));
            s.lensMode = FPVideoLensMode.CameraA;
            Assert.Throws<ArgumentException>(s.Validate);
            s.projection = FPVideoProjection.Perspective;
            s.sourceProjection = FPVideoSourceProjection.Equirectangular;
            Assert.Throws<ArgumentException>(s.Validate);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RenderNeverBorrowsOppositeLensAndMaskIsPreviewOnly(bool flip)
        {
            var source = new Texture2D(128, 64, TextureFormat.RGBA32, false, true);
            try
            {
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 128; x++)
                        source.SetPixel(x, y, x < 64 ? Color.red : Color.blue);
                source.Apply();
                using var renderer = new FPVideoUnwrapRenderer();
                var s = Lens(FPVideoLensMode.CameraA);
                s.rotation = Vector3.zero;
                s.flipX = flip;
                s.opticalFlow = true;
                s.useDirectionalSeam = true;
                Color Center()
                {
                    renderer.Render(source, s, 96, 54);
                    return FPVideoFarnebackTests.Read(renderer.Output)[27 * 96 + 48];
                }
                Assert.That(Center().r, Is.GreaterThan(.9f));
                s.lensMode = FPVideoLensMode.CameraB;
                Assert.That(Center().b, Is.GreaterThan(.9f));
                Assert.That(renderer.FlowField, Is.Null);
                s.colorTuning = true; s.colorSaturation = 0;
                var gray = Center();
                Assert.That(gray.r, Is.EqualTo(gray.b).Within(.01));
                s.rotation.y = 180;
                Assert.That(Center().maxColorComponent, Is.LessThan(.001));
                renderer.ShowLensMask = true;
                Assert.That(Center().maxColorComponent, Is.GreaterThan(.01));
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
    }
}
