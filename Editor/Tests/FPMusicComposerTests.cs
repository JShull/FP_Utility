// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Tests
{
    using System;
    using System.IO;
    using FuzzPhyte.Utility.Audio;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using Object = UnityEngine.Object;

    public sealed class FPMusicComposerTests
    {
        private AudioClip clip;
        private FPMusicComposition music;

        [SetUp]
        public void Setup()
        {
            clip = AudioClip.Create("Sustain", 48000, 1, 48000, false);
            music = ScriptableObject.CreateInstance<FPMusicComposition>();
            music.Bars = music.BarsPerPhrase = 1;
            music.BeatsPerBar = 2;
            music.Layers = new[] { new FPMusicLayer { Id = "Pulse", Clip = clip } };
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(clip);
            Object.DestroyImmediate(music);
        }

        [Test]
        public void ClockUsesAbsoluteGridAndStrictNextBeat()
        {
            var clock = new FPMusicClock(music, 3);
            Assert.AreEqual(3, clock.Next(2, FPMusicBoundary.Bar));
            Assert.AreEqual(3.5, clock.Next(3, FPMusicBoundary.Beat));
            Assert.AreEqual(4, clock.Next(3.5, FPMusicBoundary.Beat));
            Assert.AreEqual(3604, clock.Next(3603.9, FPMusicBoundary.Loop));
            Assert.AreEqual(3.4, clock.Next(3.4, FPMusicBoundary.Immediate));
        }

        [Test]
        public void RejectsInvalidGridAndState()
        {
            Assert.True(music.Validate(out _));
            music.Bpm = 121;
            Assert.False(music.Validate(out _));
            music.Bpm = 120;
            music.States = new[] { new FPMusicState { Id = "A", Gains = new[] { float.NaN } } };
            Assert.False(music.Validate(out _));
            music.States[0].Gains = new[] { .5f };
            music.InitialState = "B";
            Assert.False(music.Validate(out _));
            music.InitialState = "A";
            Assert.True(music.Validate(out _));
            music.Layers = new[] { music.Layers[0], music.Layers[0] };
            Assert.False(music.Validate(out string reason));
            StringAssert.Contains("unique", reason);
        }

        [Test]
        public void CommonTrimHasNoWrapAndDetectsOnset()
        {
            clip.SetData(new[] { 1f, .75f, .5f, .25f }, 120);
            FPMusicStemImporter.Analyze(clip, out var wave, out int onset);
            Assert.AreEqual(120, onset);
            Assert.AreEqual(1024, wave.Length);
            CollectionAssert.AreEqual(new[] { 0f, .75f, .5f, 0f }, FPMusicStemImporter.Read(clip, 120, 4, 1));
            Assert.Throws<InvalidDataException>(() => FPMusicStemImporter.Read(clip, 1, clip.samples, 0));
        }

        [Test]
        public void StereoPreviewPreservesFadeAndChannelLayout()
        {
            clip.SetData(new[] { .5f, .5f, .5f, .5f }, 0);
            float[] mix = FPMusicPreview.Render(new[] { clip }, 0, 4, 0, new[] { 1f }, new[] { 0f }, 1, 2);
            CollectionAssert.AreEqual(new[] { .5f, .5f, .5f, .5f, .25f, .25f, 0f, 0f }, mix);
        }

        [Test]
        public void BakingCreatesDistinctPcmAssetsAndRefusesOverwrite()
        {
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder("Assets", "FPMusicTest"));
            try
            {
                string path = folder + "/Test.asset";
                FPMusicComposition Bake() => FPMusicStemImporter.Bake(new[] { clip, clip }, new[] { "A", "B" },
                    120, 1, 1, 160, 40, "source", path);
                var result = Bake();
                Assert.True(result.Validate(out _));
                Assert.AreEqual(24000, result.Layers[0].Clip.samples);
                Assert.AreNotEqual(result.Layers[0].Clip, result.Layers[1].Clip);
                Assert.AreEqual(3, result.States.Length);
                Assert.Throws<IOException>(() => Bake());
                Assert.AreEqual(result, AssetDatabase.LoadAssetAtPath<FPMusicComposition>(path));
                using var preview = new FPMusicPreview();
                preview.Play(new float[24000], 48000, false);
                Assert.True(preview.Active);
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        [Test]
        public void SunoJobIsOfflineAndResumesWithSameKeys()
        {
            var job = FPSunoMusicJob.Prepare("Instrumental texture", 120, 4, 8, "Pad, Bass");
            try
            {
                Assert.AreEqual(job.Handoff(), FPSunoMusicJob.Load(job.jobId).Handoff());
                Assert.AreEqual(2, job.layers.Length);
                Assert.Throws<InvalidDataException>(() => FPSunoMusicJob.Load("../"));
            }
            finally
            {
                File.Delete(Path.Combine(job.Folder, "request.json"));
                Directory.Delete(job.Folder);
            }
        }
    }
}
