// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Samples.TellVRMusic
{
    using System;
    using UnityEngine;

    /// <summary>Desktop audition controls for the sample scene only. The director prefab has no GUI.</summary>
    public sealed class TellVRMusicExample : MonoBehaviour
    {
        public TellVRMusicDirector Director;
        private int route;
        private Vector2 scroll;
        private GUIStyle heading, copy, small;
        private static readonly string[] Routes = { "Anna   /   French", "Alex   /   Spanish", "Practice" };
        private static readonly Color Accent = new(.38f, .91f, .78f);
        private static readonly Color Gold = new(1f, .76f, .48f);

        private void Start() => Director.SelectCue(0);

        private static bool Button(string label, bool active = false, int height = 32)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = active ? Accent : Color.white;
            bool clicked = GUILayout.Button(label, GUILayout.Height(height));
            GUI.backgroundColor = old;
            return clicked;
        }

        private void OnGUI()
        {
            if (!Director || !Director.Player || Director.Cues.Length == 0) return;
            heading ??= new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            copy ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 13, normal = { textColor = Accent } };
            var player = Director.Player;
            int selected = Math.Max(0, Director.Selected);
            var cue = Director.Cues[selected];
            float scale = Mathf.Min(Screen.width / 940f, Screen.height / 590f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 900 * scale) * .5f, (Screen.height - 560 * scale) * .5f),
                Quaternion.identity, new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(0, 0, 900, 560));
            GUILayout.Label("TellVR     /     Music rehearsal", heading);
            GUILayout.Space(10);
            int next = GUILayout.Toolbar(route, Routes, GUILayout.Height(35));
            if (next != route)
            {
                route = next;
                scroll = Vector2.zero;
                Director.SelectCue(Array.FindIndex(Director.Cues, c => Route(c.Scene) == route));
                selected = Director.Selected;
                cue = Director.Cues[selected];
            }
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(305), GUILayout.Height(450));
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(440));
            for (int i = 0; i < Director.Cues.Length; i++)
            {
                var item = Director.Cues[i];
                if (Route(item.Scene) == route && Button(item.Setting, Director.Selected == i, 29))
                    Director.SelectCue(i);
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.Space(14);
            GUILayout.BeginVertical(GUILayout.Width(565));
            GUILayout.Label(cue.Scene + "     /     " + cue.Score.name, small);
            GUILayout.Label(cue.Setting, heading);
            GUILayout.Label(cue.Trigger, copy, GUILayout.Height(48));
            GUILayout.BeginHorizontal();
            if (Button("Opening", player.CurrentState == cue.Opening)) Director.SelectCue(selected);
            if (!string.IsNullOrEmpty(cue.Milestone) && Button("Milestone   /   " + cue.Milestone, player.CurrentState == cue.Milestone))
                Director.Milestone();
            GUILayout.EndHorizontal();
            if (cue.Scene == "S4S4_Activities")
            {
                GUILayout.BeginHorizontal();
                if (Button("Map")) Director.FairMap();
                if (Button("Carriage")) Director.Carriage();
                if (Button("Coins")) Director.CountCoins();
                if (Button("Last firework")) Director.Finale();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (Button(player.DialogueActive ? "End dialogue" : "Begin dialogue", player.DialogueActive))
                player.SetDialogueActive(!player.DialogueActive);
            if (Button(player.ListeningActive ? "End listening" : "Listen   /   mute score", player.ListeningActive))
                player.SetListeningActive(!player.ListeningActive);
            if (Button(player.IsPaused ? "Resume" : "Pause"))
            {
                if (player.IsPaused) player.Resume();
                else player.Pause();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            GUILayout.Label((player.CurrentState ?? "Opening") + "     /     " +
                (player.ListeningActive ? "Score muted" : player.DialogueActive ? "Dialogue space" : "Instrumental"), small);
            foreach (var layer in cue.Score.Layers)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(layer.Id, GUILayout.Width(112));
                var rect = GUILayoutUtility.GetRect(100, 18, GUILayout.ExpandWidth(true));
                GUI.color = new Color(.23f, .32f, .37f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                rect.width *= player.GetEffectiveVolume(layer.Id);
                GUI.color = player.DialogueActive ? Gold : Accent;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (layer.Id == Director.VariationLayer)
                {
                    float level = Director.VariationLevel;
                    if (Button("Original", level == 0, 24)) Director.SetVariation(0);
                    if (Button("Subtle", Mathf.Approximately(level, .3f), 24)) Director.SetVariation(.3f);
                    if (Button("Featured", Mathf.Approximately(level, .7f), 24)) Director.SetVariation(.7f);
                }
                else
                {
                    if (GUILayout.Button("+", GUILayout.Width(34))) player.EnableLayer(layer.Id);
                    if (GUILayout.Button("−", GUILayout.Width(34))) player.DisableLayer(layer.Id);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (Director.VariationLayer != null)
            {
                GUILayout.BeginVertical(GUILayout.Width(270));
                float level = Director.VariationLevel;
                GUILayout.Label($"{Director.VariationLayer}   {level:P0}", small);
                float adjusted = GUILayout.HorizontalSlider(level, 0f, 1f);
                if (!Mathf.Approximately(adjusted, level)) Director.SetVariation(adjusted);
                GUILayout.EndVertical();
                GUILayout.Space(14);
            }
            GUILayout.BeginVertical();
            GUILayout.Label("Music level", small);
            player.MasterLevel = GUILayout.HorizontalSlider(player.MasterLevel, 0f, 1f);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private static int Route(string scene) => scene == "F1M1S0_Setup" || scene == "frenchHouse" ? 2 :
            scene.StartsWith("S", StringComparison.Ordinal) ? 1 : 0;
    }
}
