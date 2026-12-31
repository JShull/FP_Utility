// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Samples.TellVRMusic
{
    using System;
    using FuzzPhyte.Utility.Audio;
    using UnityEngine;

    /// <summary>Sample event adapter. One director owns the score, never character or radio audio.</summary>
    [RequireComponent(typeof(FPMusicPlayer))]
    public sealed class TellVRMusicDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class Cue
        {
            public string Scene;
            public string Setting;
            public FPMusicComposition Score;
            public string Opening;
            public string Milestone;
            [TextArea] public string Trigger;
        }

        public Cue[] Cues = Array.Empty<Cue>();
        public bool UseSceneName;
        public int Selected { get; private set; } = -1;
        public FPMusicPlayer Player { get; private set; }
        public string VariationLayer { get; private set; }
        public float VariationLevel { get; private set; }

        private void Awake() => Player = GetComponent<FPMusicPlayer>();

#if UNITY_EDITOR
        [ContextMenu("Keep only this scene's cue")]
        private void KeepSceneCue()
        {
            if (Application.isPlaying || UnityEditor.EditorUtility.IsPersistent(this)) return;
            var cue = Array.Find(Cues, item => item.Scene == gameObject.scene.name);
            if (cue == null)
            {
                Debug.LogWarning("No exact scene ID match. The cue list is unchanged.", this);
                return;
            }
            UnityEditor.Undo.RecordObject(this, "Keep scene music cue");
            Cues = new[] { cue };
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        private void Start()
        {
            if (UseSceneName && Selected < 0) BeginScene(gameObject.scene.name);
        }

        public void BeginScene(string sceneId)
        {
            int index = Array.FindIndex(Cues, c => c != null && c.Scene == sceneId);
            if (index < 0)
            {
                Debug.LogWarning($"No TellVR score assigned for '{sceneId}'.", this);
                StopScore();
                return;
            }
            SelectCue(index);
        }

        public void SelectCue(int index)
        {
            if (index < 0 || index >= Cues.Length) return;
            Cue cue = Cues[index];
            if (cue == null || !cue.Score) return;
            if (!Player) Player = GetComponent<FPMusicPlayer>();
            if (Selected >= 0 && Selected != index)
            {
                Player.EndDialogue();
                Player.EndListening();
            }
            if (Player.Playing != cue.Score) Player.PlayComposition(cue.Score);
            if (Player.Playing != cue.Score) return;
            Selected = index;
            VariationLayer = cue.Score.FindLayer("Accordion") >= 0 ? "Accordion" :
                cue.Score.FindLayer("Spanish Guitar") >= 0 ? "Spanish Guitar" : null;
            SetState(cue.Opening);
        }

        /// <summary>Keep the chosen amount across cue changes, including a switch of instrument.</summary>
        public void SetVariation(float level)
        {
            if (!float.IsFinite(level)) return;
            VariationLevel = Mathf.Clamp01(level);
            if (Player && VariationLayer != null) Player.SetLayerVolume(VariationLayer, VariationLevel);
        }

        public void SetState(string id)
        {
            Player.SetState(id);
            // Presets include every stem. Override just the extra part on the player's beat grid.
            if (VariationLayer != null) Player.SetLayerVolume(VariationLayer, VariationLevel);
        }

        public void Milestone()
        {
            if (Selected >= 0 && !string.IsNullOrEmpty(Cues[Selected].Milestone))
                SetState(Cues[Selected].Milestone);
        }

        public void ReturnToOpening()
        {
            if (Selected >= 0) SetState(Cues[Selected].Opening);
        }

        // Route the four fair activities independently. Only a real last launch calls Finale.
        public void FairMap() => SetState("Explore");
        public void Carriage() => SetState("Motion");
        public void CountCoins() => SetState("Focus");
        public void Finale() => SetState("Celebrate");

        public void StopScore()
        {
            if (Player)
            {
                Player.Stop();
                Player.EndListening();
                Player.EndDialogue();
            }
            Selected = -1;
            VariationLevel = 0;
            VariationLayer = null;
        }
    }
}
