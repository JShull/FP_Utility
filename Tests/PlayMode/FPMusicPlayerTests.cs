// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Tests
{
    using System.Collections;
    using FuzzPhyte.Utility.Audio;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    public sealed class FPMusicPlayerTests
    {
        private FPMusicComposition music;
        private AudioClip clip;
        private FPMusicPlayer player;

        [SetUp]
        public void Setup()
        {
            clip = AudioClip.Create("Pulse", 12000, 1, 48000, false);
            music = ScriptableObject.CreateInstance<FPMusicComposition>();
            music.Bpm = 240;
            music.BarsPerPhrase = music.Bars = music.BeatsPerBar = 1;
            music.Layers = new[] {
                new FPMusicLayer { Id = "Base", Clip = clip },
                new FPMusicLayer { Id = "Pulse", Clip = clip }
            };
            music.States = new[] {
                new FPMusicState { Id = "Quiet", Gains = new[] { 1f, 0f }, FadeBeats = 0 },
                new FPMusicState { Id = "Full", Gains = new[] { .5f, 1f }, FadeBeats = 0 }
            };
            music.InitialState = "Quiet";
            player = new GameObject("Music test").AddComponent<FPMusicPlayer>();
            if (!Object.FindAnyObjectByType<AudioListener>()) player.gameObject.AddComponent<AudioListener>();
            player.PlayComposition(music);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.Destroy(player.gameObject);
            Object.Destroy(clip);
            Object.Destroy(music);
        }

        [UnityTest]
        public IEnumerator SharedGridKeepsSilentSourceRunningAndLatestStateWins()
        {
            var sources = player.GetComponentsInChildren<AudioSource>();
            Assert.AreEqual(2, sources.Length);
            Assert.AreEqual(0, sources[1].volume);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(AudioSettings.dspTime, Is.GreaterThan(player.Clock.Start), "Audio clock did not advance");
            Assert.IsTrue(sources[0].isPlaying && sources[1].isPlaying);
            Assert.That(Mathf.Abs(sources[0].timeSamples - sources[1].timeSamples), Is.LessThan(1025));
            int changes = 0;
            player.OnStateChanged.AddListener(_ => changes++);
            player.SetState("Quiet");
            player.SetState("Full");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(1, changes);
            Assert.AreEqual("Full", player.CurrentState);
            Assert.AreEqual(1, sources[1].volume);
            player.Stop();
            Assert.IsNull(player.Playing);
            Assert.IsFalse(sources[1].isPlaying);
        }

        [UnityTest]
        public IEnumerator SimplePlayerRemainsIndependent()
        {
            var go = new GameObject("Standalone music");
            var track = ScriptableObject.CreateInstance<FP_MusicTrack>();
            try
            {
                go.SetActive(false);
                var simple = go.AddComponent<FP_MusicManager>();
                simple.SourceA = go.AddComponent<AudioSource>();
                simple.SourceB = go.AddComponent<AudioSource>();
                simple.SourceB.loop = true;
                track.Clip = clip;
                simple.MusicTracks = new System.Collections.Generic.List<FP_MusicTrack> { track };
                go.SetActive(true);
                simple.PlayTrackNoFade(track);
                player.BeginListening();
                yield return new WaitForSecondsRealtime(.35f);
                player.Pause();
                player.Stop();
                Assert.AreSame(clip, simple.CurrentClip);
                Assert.IsTrue(simple.SourceB.isPlaying);
                Assert.AreEqual(simple.DefaultVolume, simple.SourceB.volume);
                Assert.AreSame(simple, FP_MusicManager.Instance);
            }
            finally
            {
                Object.Destroy(go);
                Object.Destroy(track);
            }
        }

        [UnityTest]
        public IEnumerator SectionStartsOnLoopAndRetiresOldVoices()
        {
            var second = Object.Instantiate(music);
            try
            {
                second.InitialState = "Full";
                double start = player.Clock.Start;
                player.QueueNext(second);
                yield return new WaitForSecondsRealtime(.7f);
                Assert.AreSame(second, player.Playing);
                Assert.AreEqual("Full", player.CurrentState);
                Assert.AreEqual(start + .25, player.Clock.Start, .001);
                Assert.AreEqual(2, player.GetComponentsInChildren<AudioSource>().Length);
            }
            finally { Object.Destroy(second); }
        }

        [UnityTest]
        public IEnumerator DialogueEasesDownWhileListeningStillMutesQuickly()
        {
            yield return new WaitForSecondsRealtime(.32f);
            player.BeginDialogue();
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(player.GetEffectiveVolume("Base"), Is.InRange(.35f, .99f));
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(.12f, player.GetEffectiveVolume("Base"), .001f);
            player.EndDialogue();
            yield return new WaitForSecondsRealtime(.7f);
            Assert.AreEqual(1f, player.GetEffectiveVolume("Base"), .001f);
            player.BeginListening();
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(0f, player.GetEffectiveVolume("Base"));
        }

        [UnityTest]
        public IEnumerator ListeningAndDialoguePreserveMilestones()
        {
            music.Layers[1].DialogueLevel = 0;
            player.DuckSeconds = .04f;
            player.ReleaseSeconds = .05f;
            player.BeginDialogue();
            player.SetState("Full");
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual("Full", player.CurrentState);
            Assert.AreEqual(0, player.GetEffectiveVolume("Pulse"));
            Assert.AreEqual(.06f, player.GetEffectiveVolume("Base"), .001f);
            player.BeginListening();
            yield return new WaitForSecondsRealtime(.12f);
            Assert.AreEqual(0, player.GetEffectiveVolume("Base"));
            player.EndDialogue();
            yield return new WaitForSecondsRealtime(.12f);
            Assert.AreEqual(0, player.GetEffectiveVolume("Base"));
            player.EndListening();
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(1, player.GetEffectiveVolume("Pulse"));
            Assert.AreEqual(.5f, player.GetEffectiveVolume("Base"));
        }

        [UnityTest]
        public IEnumerator PauseFreezesRampAndResumeCanRetarget()
        {
            yield return new WaitForSecondsRealtime(.32f);
            player.LayerBoundary = FPMusicBoundary.Immediate;
            player.LayerFadeBeats = 2;
            player.EnableLayer("Pulse");
            yield return new WaitForSecondsRealtime(.15f);
            player.Pause();
            float level = player.GetLayerVolume("Pulse");
            Assert.That(level, Is.InRange(.01f, .99f));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(level, player.GetLayerVolume("Pulse"));
            player.Resume();
            player.DisableLayer("Pulse");
            yield return new WaitForSecondsRealtime(.65f);
            Assert.AreEqual(0, player.GetLayerVolume("Pulse"));
            player.LayerFadeBeats = 0;
            player.SetIntensity(.4f);
            yield return null;
            yield return null;
            Assert.AreEqual(.4f, player.GetLayerVolume("Pulse"), .001f);
        }
    }
}
