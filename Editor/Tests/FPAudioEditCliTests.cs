// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
// See LICENSE.md.

namespace FuzzPhyte.Utility.Editor.Tests
{
    using System;
    using System.IO;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;
    using FuzzPhyte.Utility.Audio;
    using static FuzzPhyte.Utility.Editor.FPAudioEditCli;

    [TestFixture]
    public class FPAudioEditCliTests
    {
        private string folder, input, output;
        private const int Hz = 16000;

        [OneTimeSetUp]
        public void CreateFixture()
        {
            folder = "Assets/FPTestAudio" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            input = folder + "/source.wav";
            output = folder + "/mixed.wav";
            var clip = AudioClip.Create("source", Hz, 1, Hz, false);
            try
            {
                var samples = new float[Hz];
                for (int i=0; i<Hz; i++) samples[i] = i < Hz/2 ? 0.25f : 0.75f;
                Assert.IsTrue(clip.SetData(samples,0));
                File.WriteAllBytes(input, FP_AudioUtils.ConvertAudioClipToWAV(clip));
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
            AssetDatabase.ImportAsset(input, ImportAssetOptions.ForceSynchronousImport);
            var importer = (AudioImporter)AssetImporter.GetAtPath(input);
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        [OneTimeTearDown]
        public void RemoveFixture()
        {
            if (!string.IsNullOrEmpty(folder)) AssetDatabase.DeleteAsset(folder);
        }

        private Request Segment(params Region[] regions) => new Request {
            operation="segment", tracks=new[]{new Track {assetPath=input}}, regions=regions
        };

        private static float[] Samples(Request r, int frames, int channels=1)
        {
            var result = Render(r);
            try
            {
                Assert.AreEqual(frames,result.samples);
                Assert.AreEqual(channels,result.channels);
                var samples = new float[frames * channels];
                Assert.IsTrue(result.GetData(samples,0));
                return samples;
            }
            finally { UnityEngine.Object.DestroyImmediate(result); }
        }

        [Test]
        public void MutePreservesTimeAndUsesSourceCoordinates()
        {
            var r=Segment(new Region {action="mute",start=.375f,end=.625f});
            r.tracks[0].inTime=.25f;
            r.tracks[0].outTime=.75f;
            float[] s=Samples(r,Hz/2);
            Assert.That(s[0],Is.EqualTo(.25f).Within(.002f));
            Assert.AreEqual(0f,s[Hz/4]);
            Assert.That(s[s.Length-1],Is.EqualTo(.75f).Within(.002f));
        }

        [Test]
        public void OverlappingCutsCrossfadeOnceAndDoNotPadTail()
        {
            var r=Segment(new Region {action="cut",start=.25f,end=.5f},
                          new Region {action="cut",start=.375f,end=.75f});
            r.fadeMs=10;
            float[] s=Samples(r,Hz/2-160);
            Assert.That(s[Hz/4-80],Is.EqualTo(.5f).Within(.002f));
            Assert.That(s[s.Length-1],Is.EqualTo(.75f).Within(.002f));
        }

        [Test]
        public void MixUsesSelectionStartGapGainFadesAndStereo()
        {
            var r=new Request {operation="combine",channels=2,frequency=8000,tracks=new[]{
                new Track {assetPath=input, inTime=.5f, start=.25f, fadeIn=.125f,fadeOut=.125f,gainDb=-6.0206f}
            }};
            float[] s=Samples(r,6000,2);
            Assert.AreEqual(0,s[3000]);
            Assert.That(s[5000],Is.EqualTo(.1875f).Within(.002f));
            Assert.That(s[8001],Is.EqualTo(.375f).Within(.002f));
            Assert.That(s[11000],Is.EqualTo(.1875f).Within(.002f));
        }

        [Test]
        public void MixNormalizesOnlyWhenClipping()
        {
            var r = new Request {operation="combine",tracks=new[]{new Track{assetPath=input},new Track{assetPath=input}}};
            float[] s=Samples(r,Hz);
            Assert.That(s[10],Is.EqualTo(1f/3).Within(.002f));
            Assert.That(s[Hz-1],Is.EqualTo(1f).Within(.002f));
            r.hardClip=true;
            Assert.That(Samples(r,Hz)[10],Is.EqualTo(.5f).Within(.002f));
        }

        [Test]
        public void PreviewDoesNotWriteAndExportNeverOverwrites()
        {
            var r=Segment();
            r.outputAssetPath=output;
            var json=JsonUtility.ToJson(r);
            Assert.That(Preview(json),Does.Contain("\"frames\":16000"));
            Assert.IsFalse(File.Exists(output));
            Export(json);
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<AudioClip>(output));
            byte[] before=File.ReadAllBytes(output);
            Assert.Throws<IOException>(()=>Export(json));
            CollectionAssert.AreEqual(before,File.ReadAllBytes(output));
        }

        [Test]
        public void RejectsEmptyOutputBadActionsAndOutsidePaths()
        {
            Assert.Throws<InvalidOperationException>(()=>Render(Segment(new Region{action="cut",end=1})));
            Assert.Throws<ArgumentException>(()=>Render(Segment(new Region{action="unknown",end=1})));
            var r=Segment();
            r.outputAssetPath="Assets/../escaped.wav";
            Assert.Throws<ArgumentException>(()=>Export(JsonUtility.ToJson(r)));
            r.tracks[0].inTime=2;
            Assert.Throws<ArgumentException>(()=>Render(r));
        }
    }
}
