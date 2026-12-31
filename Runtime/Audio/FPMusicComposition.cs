// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Audio
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Audio;

    public enum FPMusicBoundary { Immediate, Beat, Bar, Phrase, Loop }

    [Serializable]
    public sealed class FPMusicLayer
    {
        public string Id;
        public AudioClip Clip;
        public AudioMixerGroup Output;
        [Range(0, 1)] public float Level = 1;
        [Tooltip("Fraction of this layer retained during dialogue. Use zero for percussion or leads.")]
        [Range(0, 1)] public float DialogueLevel = .12f;
        public AnimationCurve Intensity = AnimationCurve.Linear(0, 0, 1, 1);
    }

    [Serializable]
    public sealed class FPMusicState
    {
        public string Id;
        [Tooltip("Absolute gains in composition layer order.")] public float[] Gains = Array.Empty<float>();
        public FPMusicBoundary Boundary = FPMusicBoundary.Bar;
        [Min(0)] public float FadeBeats = 2;
    }

    [CreateAssetMenu(menuName = "FuzzPhyte/Audio/Music Composition", fileName = "Music Composition")]
    public sealed class FPMusicComposition : FP_Data
    {
        [Min(1)] public float Bpm = 120;
        [Min(1)] public int BeatsPerBar = 4;
        [Min(1)] public int Bars = 16;
        [Min(1)] public int BarsPerPhrase = 4;
        public string MusicalKey;
        public EmotionalState Mood;
        [TextArea] public string SourceNotes;
        public FPMusicLayer[] Layers = Array.Empty<FPMusicLayer>();
        public FPMusicState[] States = Array.Empty<FPMusicState>();
        public string InitialState;

        public int FindState(string id) => Array.FindIndex(States, state => state.Id == id);
        public int FindLayer(string id) => Array.FindIndex(Layers, layer => layer.Id == id);

        public bool Validate(out string issue)
        {
            issue = "Use a positive tempo, meter and loop length. Phrases must divide the loop.";
            if (!float.IsFinite(Bpm) || Bpm <= 0 || BeatsPerBar <= 0 || Bars <= 0 ||
                BarsPerPhrase <= 0 || Bars % BarsPerPhrase != 0) return false;
            issue = "Assign at least one stem.";
            if (Layers == null || Layers.Length == 0) return false;
            var ids = new HashSet<string>();
            foreach (var layer in Layers)
            {
                issue = "Each layer needs a unique ID, a clip, an intensity curve and a level from 0 to 1.";
                if (layer == null || string.IsNullOrWhiteSpace(layer.Id) || !ids.Add(layer.Id) ||
                    !layer.Clip || layer.Intensity == null || !ValidGain(layer.Level) || !ValidGain(layer.DialogueLevel)) return false;
                issue = "All stems must have the same sample rate and frame count.";
                if (layer.Clip.frequency != Layers[0].Clip.frequency || layer.Clip.samples != Layers[0].Clip.samples)
                    return false;
            }
            issue = "The audio length does not match the musical grid. Bake a shared loop or fit BPM.";
            var first = Layers[0].Clip;
            if (Math.Abs(first.samples - 60d * BeatsPerBar * Bars * first.frequency / Bpm) > 1) return false;
            ids.Clear();
            issue = "States need unique IDs, nonnegative fades and one gain (0 to 1) per layer.";
            if (States == null) return false;
            foreach (var state in States)
            {
                if (state == null || string.IsNullOrWhiteSpace(state.Id) || !ids.Add(state.Id) ||
                    !float.IsFinite(state.FadeBeats) || state.FadeBeats < 0 || state.Gains == null ||
                    state.Gains.Length != Layers.Length || !Array.TrueForAll(state.Gains, ValidGain)) return false;
            }
            issue = "Initial state is missing.";
            if (!string.IsNullOrEmpty(InitialState) && !ids.Contains(InitialState)) return false;
            issue = null;
            return true;
        }

        private static bool ValidGain(float value) => value >= 0 && value <= 1;
    }

    /// <summary>Derive the grid from the baked loop so rounding cannot accumulate across repeats.</summary>
    public readonly struct FPMusicClock
    {
        public readonly double Start, Beat, Loop;
        private readonly double bar, phrase;

        public FPMusicClock(FPMusicComposition music, double start)
        {
            Start = start;
            var clip = music.Layers[0].Clip;
            Loop = (double)clip.samples / clip.frequency;
            bar = Loop / music.Bars;
            phrase = bar * music.BarsPerPhrase;
            Beat = bar / music.BeatsPerBar;
        }

        public double Next(double now, FPMusicBoundary boundary)
        {
            double interval = boundary switch
            {
                FPMusicBoundary.Beat => Beat,
                FPMusicBoundary.Bar => bar,
                FPMusicBoundary.Phrase => phrase,
                FPMusicBoundary.Loop => Loop,
                _ => 0
            };
            if (now < Start) return Start;
            return interval == 0 ? now : Start + (Math.Floor((now - Start) / interval) + 1) * interval;
        }
    }
}
