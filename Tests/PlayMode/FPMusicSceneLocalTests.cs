// Copyright (c) 2026 John B. Shull. See LICENSE.md.
#if UNITY_EDITOR
namespace FuzzPhyte.Utility.Tests
{
    using System.Collections;
    using System.Linq;
    using FuzzPhyte.Utility.Audio;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    public sealed class FPMusicSceneLocalTests
    {
        private static string Sample(string guid, string name)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) Assert.Ignore($"Import the {name} sample to run this integration test.");
            return path;
        }

        [UnityTest]
        public IEnumerator TellVRRehearsal()
        {
            var scene = EditorSceneManager.LoadSceneInPlayMode(Sample("d5b13ba2966a4de4abe0b6d7162b4058", "TellVR Music"),
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return new WaitForSecondsRealtime(.6f);
            var player = scene.GetRootGameObjects().Select(go => go.GetComponent<FPMusicPlayer>()).First(p => p);
            Assert.AreEqual("FR Home", player.Playing.name);
            var director = player.GetComponent("TellVRMusicDirector");
            var begin = director.GetType().GetMethod("BeginScene");
            var variation = director.GetType().GetMethod("SetVariation");
            var cues = (System.Array)director.GetType().GetField("Cues").GetValue(director);
            var scores = cues.Cast<object>().Select(c => (FPMusicComposition)c.GetType().GetField("Score").GetValue(c))
                .Distinct().ToArray();
            Assert.AreEqual(6, scores.Length);
            foreach (var score in scores)
            {
                Assert.IsTrue(score.Validate(out string issue), issue);
                int part = score.FindLayer(score.name.StartsWith("FR") ? "Accordion" : "Spanish Guitar");
                Assert.GreaterOrEqual(part, 0, score.name);
                Assert.AreEqual(0, score.Layers[part].DialogueLevel);
                Assert.AreEqual(965026, score.Layers[part].Clip.samples);
                Assert.IsTrue(score.States.All(state => state.Gains[part] == 0), score.name);
            }
            Assert.AreEqual(0, player.GetLayerVolume("Accordion"));
            float keys = player.GetLayerVolume("Keyboard");
            variation.Invoke(director, new object[] { .7f });
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(.7f, player.GetLayerVolume("Accordion"), .001f);
            Assert.AreEqual(keys, player.GetLayerVolume("Keyboard"), .001f);
            begin.Invoke(director, new object[] { "S1S6_Kitchen" });
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual("ES Home", player.Playing.name);
            Assert.AreEqual(.7f, player.GetLayerVolume("Spanish Guitar"), .001f);
            player.BeginDialogue();
            director.GetType().GetMethod("Milestone").Invoke(director, null);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.AreEqual("Focus", player.CurrentState);
            Assert.AreEqual(0,player.GetEffectiveVolume("Guitar"));
            Assert.AreEqual(0, player.GetEffectiveVolume("Spanish Guitar"));
            player.BeginListening();
            player.EndDialogue();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(player.GetComponentsInChildren<AudioSource>().All(s => s.volume == 0));
            player.EndListening();
            yield return new WaitForSecondsRealtime(.75f);
            Assert.Greater(player.GetEffectiveVolume("Guitar"),.05f);
            Assert.AreEqual(.7f * player.MasterLevel, player.GetEffectiveVolume("Spanish Guitar"), .001f);
            begin.Invoke(director, new object[] { "S4S4_Activities" });
            director.GetType().GetMethod("Finale").Invoke(director, null);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual("Celebrate", player.CurrentState);
            Assert.AreEqual(.7f, player.GetLayerVolume("Spanish Guitar"), .001f);
            variation.Invoke(director, new object[] { 0f });
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.AreEqual(0, player.GetLayerVolume("Spanish Guitar"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest]
        public IEnumerator FourLiveStemsAcrossLoop()
        {
            var scene = EditorSceneManager.LoadSceneInPlayMode(Sample("52c5b83acbccd78499bca1834c00642e", "FP Music Example"),
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return new WaitForSecondsRealtime(.6f);
            var player = scene.GetRootGameObjects().Select(go => go.GetComponent<FPMusicPlayer>()).First(p => p);
            Assert.AreEqual("Arrival", player.CurrentState);
            Assert.AreEqual(4, player.Playing.Layers.Length);
            Assert.AreEqual(32, player.Clock.Loop);
            int count = 0;
            player.OnLoop.AddListener(() => count++);
            player.SetState("Explore");
            yield return new WaitForSecondsRealtime(3.5f);
            Assert.AreEqual("Explore", player.CurrentState);
            player.SetState("Discovery");
            yield return new WaitForSecondsRealtime(3.5f);
            Assert.AreEqual(.87f, player.GetLayerVolume("Drums"), .001f);
            player.DisableLayer("Bass");
            yield return new WaitForSecondsRealtime(.9f);
            Assert.AreEqual(0, player.GetLayerVolume("Bass"));
            player.EnableLayer("Bass");
            yield return new WaitForSecondsRealtime(25);
            Assert.AreEqual(1, count);
            var sources = player.GetComponentsInChildren<AudioSource>();
            Assert.AreEqual(4, sources.Length);
            Assert.IsTrue(sources.All(s => s.isPlaying));
            var samples = sources.Select(s => s.timeSamples).ToArray();
            Debug.Log("Sample positions " + string.Join(",", samples));
            Assert.LessOrEqual(samples.Max() - samples.Min(), 1024);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
