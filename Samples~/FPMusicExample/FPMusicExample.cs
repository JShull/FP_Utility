// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Samples
{
    using FuzzPhyte.Utility.Audio;
    using UnityEngine;

    [RequireComponent(typeof(FPMusicPlayer))]
    public sealed class FPMusicExample : MonoBehaviour
    {
        private FPMusicPlayer player;
        private float intensity = .5f;
        private string requested;

        private void Awake() => player = GetComponent<FPMusicPlayer>();

        private void OnGUI()
        {
            if (!player || !player.Composition) return;
            var music = player.Composition;
            float scale = Mathf.Min(Screen.width / 720f, Screen.height / 480f);
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 680 * scale) / 2,
                (Screen.height - 432 * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(0, 0, 680, 432), GUI.skin.box);
            GUILayout.Space(10);
            GUILayout.Label("  T I D A L   L A N T E R N S       /       120 BPM      •      16 BARS      •      4/4");
            GUILayout.Space(8);
            GUILayout.Label("  Choose a milestone. The mix changes over two beats at the next bar.");
            GUILayout.BeginHorizontal();
            foreach (var state in music.States)
            {
                GUI.backgroundColor = player.CurrentState == state.Id ? Color.cyan : Color.white;
                if (GUILayout.Button(state.Id, GUILayout.Height(36)))
                {
                    if (!player.Playing) player.Play();
                    player.SetState(state.Id);
                    requested = state.Id;
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.Label("  " + (player.IsPaused ? "Paused" : player.Playing ? "Playing" : "Stopped") +
                (requested != null && requested != player.CurrentState ? "     /     Next bar: " + requested : ""));
            foreach (var layer in music.Layers)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("  " + layer.Id, GUILayout.Width(105));
                Rect rect = GUILayoutUtility.GetRect(100, 22, GUILayout.ExpandWidth(true));
                GUI.DrawTexture(rect, Texture2D.grayTexture);
                rect.width *= player.GetLayerVolume(layer.Id);
                GUI.color = new Color(.28f, .89f, .8f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (GUILayout.Button("Add", GUILayout.Width(70))) player.EnableLayer(layer.Id);
                if (GUILayout.Button("Remove", GUILayout.Width(78))) player.DisableLayer(layer.Id);
                GUILayout.EndHorizontal();
                GUILayout.Space(5);
            }
            GUILayout.Space(10);
            GUILayout.Label("  Intensity     /     Drag to override the mix");
            float value = GUILayout.HorizontalSlider(intensity, 0, 1);
            if (value != intensity)
            {
                requested = null;
                intensity = value;
                player.SetIntensity(value);
            }
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restart", GUILayout.Height(32))) { requested = null; player.Play(); }
            if (GUILayout.Button(player.IsPaused ? "Resume" : "Pause", GUILayout.Height(32)))
            {
                if (player.IsPaused) player.Resume();
                else player.Pause();
            }
            if (GUILayout.Button("Stop", GUILayout.Height(32))) { requested = null; player.Stop(); }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
