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
            begin.Invoke(director, new object[] { "S1S6_Kitchen" });
            yield return new WaitForSecondsRealtime(.45f);
            Assert.AreEqual("ES Home", player.Playing.name);
            player.BeginDialogue();
            director.GetType().GetMethod("Milestone").Invoke(director, null);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.AreEqual("Focus", player.CurrentState);
            Assert.AreEqual(0,player.GetEffectiveVolume("Guitar"));
            player.BeginListening();
            player.EndDialogue();
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsTrue(player.GetComponentsInChildren<AudioSource>().All(s => s.volume == 0));
            player.EndListening();
            yield return new WaitForSecondsRealtime(.75f);
            Assert.Greater(player.GetEffectiveVolume("Guitar"),.05f);
            begin.Invoke(director, new object[] { "S4S4_Activities" });
            director.GetType().GetMethod("Finale").Invoke(director, null);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.AreEqual("Celebrate", player.CurrentState);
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
