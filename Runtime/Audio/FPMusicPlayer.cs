// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Audio
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Audio;
    using UnityEngine.Events;

    /// <summary>All stems run continuously on one DSP grid, including silent layers.</summary>
    [AddComponentMenu("FuzzPhyte/Audio/Music Player")]
    public sealed class FPMusicPlayer : MonoBehaviour
    {
        public FPMusicComposition Composition;
        public bool PlayOnStart = true;
        public AudioMixerGroup Output;
        public FPMusicBoundary LayerBoundary = FPMusicBoundary.Beat;
        [Min(0)] public float LayerFadeBeats = 1;
        [Range(0, 1)] public float MasterLevel = 1;
        [Tooltip("Seconds to ease the score down to each layer's Dialogue Level.")]
        [Min(0)] public float DuckSeconds = .45f;
        [Tooltip("Seconds to silence the score for listening tasks, independent of dialogue.")]
        [Min(0)] public float ListeningMuteSeconds = .08f;
        [Min(0)] public float ReleaseSeconds = .6f;
        public bool DialogueActive { get; private set; }
        public bool ListeningActive { get; private set; }
        public UnityEvent<string> OnStateChanged = new();
        public UnityEvent OnLoop = new();

        public FPMusicComposition Playing { get; private set; }
        public string CurrentState { get; private set; }
        public bool IsPaused { get; private set; }
        public FPMusicClock Clock { get; private set; }

        private const double Lead = 0.2;
        private GameObject bank;
        private Voice[] voices;
        private Voice[] incoming;
        private FPMusicComposition queued;
        private double switchAt;
        private readonly List<AudioSource> accents = new();
        private string nextState;
        private double stateTime, pausedAt, offset;
        private long loop;
        private float dialogueProgress, silence;
        private float DialogueMix => Mathf.SmoothStep(0f, 1f, dialogueProgress);
        private double lastMix;
        private double Now => IsPaused ? pausedAt : AudioSettings.dspTime - offset;

        private sealed class Voice
        {
            public AudioSource Source;
            public float Level;
            private float start, target, pendingTarget;
            private double at, duration, pendingAt, pendingDuration;
            private bool pending;

            public void Queue(float gain, double time, double seconds)
            {
                pending = true;
                pendingAt = time;
                pendingTarget = gain;
                pendingDuration = seconds;
            }

            private float Value(double time) => duration <= 0 ? target :
                Mathf.Lerp(start, target, (float)((time - at) / duration));

            public void Tick(double time, float master)
            {
                if (pending && time >= pendingAt)
                {
                    start = Value(pendingAt);
                    target = pendingTarget;
                    at = pendingAt;
                    duration = pendingDuration;
                    pending = false;
                }
                Level = Value(time);
                Source.volume = master * Level;
            }
        }

        private void Start()
        {
            if (PlayOnStart && !Playing && Composition) Play();
        }

        private void OnDisable()
        {
            Stop();
            DialogueActive = ListeningActive = false;
        }

        public void Play() => PlayComposition(Composition);

        private bool Ready(FPMusicComposition music)
        {
            if (!isActiveAndEnabled || !music) return false;
            if (!music.Validate(out string issue))
            {
                Debug.LogError(issue, this);
                return false;
            }
            foreach (var layer in music.Layers)
            {
                if (layer.Clip.loadState == AudioDataLoadState.Loaded) continue;
                layer.Clip.LoadAudioData();
                if (layer.Clip.loadState == AudioDataLoadState.Loaded) continue;
                Debug.LogWarning($"Preload stem '{layer.Id}' before starting the composition.", this);
                return false;
            }
            return true;
        }

        public void PlayComposition(FPMusicComposition music)
        {
            if (!Ready(music)) return;
            Stop();
            Playing = music;
            bank = new GameObject("Music voices");
            bank.transform.SetParent(transform, false);
            lastMix = Now;
            dialogueProgress = DialogueActive ? 1 : 0;
            silence = ListeningActive ? 1 : 0;
            voices = CreateVoices(music);
            Clock = new FPMusicClock(music, AudioSettings.dspTime + Lead);
            foreach (var voice in voices) voice.Source.PlayScheduled(Clock.Start);
            AnnounceStart();
        }

        private Voice[] CreateVoices(FPMusicComposition music)
        {
            var result = new Voice[music.Layers.Length];
            int initial = music.FindState(music.InitialState);
            for (int i = 0; i < result.Length; i++)
            {
                var layer = music.Layers[i];
                var voice = new Voice { Source = CreateSource(layer.Clip, layer.Output, true) };
                voice.Queue(initial < 0 ? layer.Level : music.States[initial].Gains[i], 0, 0);
                voice.Tick(0, LayerMaster(layer));
                result[i] = voice;
            }
            return result;
        }

        private void AnnounceStart()
        {
            CurrentState = string.IsNullOrEmpty(Playing.InitialState) ? null : Playing.InitialState;
            if (CurrentState != null) OnStateChanged?.Invoke(CurrentState);
        }

        /// <summary>Sequence another section at the next schedulable loop boundary.</summary>
        public void QueueNext(FPMusicComposition music)
        {
            if (!Playing) { PlayComposition(music); return; }
            if (!Ready(music) || IsPaused) return;
            if (incoming != null)
            {
                foreach (var voice in incoming)
                {
                    voice.Source.Stop();
                    Destroy(voice.Source);
                }
            }
            queued = music;
            incoming = CreateVoices(music);
            switchAt = Clock.Next(Math.Max(Clock.Start, Now + Lead), FPMusicBoundary.Loop);
            ScheduleSwitch();
        }

        private void ScheduleSwitch()
        {
            foreach (var voice in voices) voice.Source.SetScheduledEndTime(switchAt + offset);
            foreach (var voice in incoming) voice.Source.PlayScheduled(switchAt + offset);
        }

        private AudioSource CreateSource(AudioClip clip, AudioMixerGroup group, bool repeat)
        {
            var source = bank.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = repeat;
            source.clip = clip;
            source.outputAudioMixerGroup = group ? group : Output;
            return source;
        }

        public void SetState(string id)
        {
            if (!Playing) return;
            int index = Playing.FindState(id);
            if (index < 0)
            {
                Debug.LogWarning($"Unknown music state '{id}'.", this);
                return;
            }
            var state = Playing.States[index];
            nextState = id;
            stateTime = Clock.Next(Now, state.Boundary);
            for (int i = 0; i < voices.Length; i++)
                voices[i].Queue(state.Gains[i], stateTime, state.FadeBeats * Clock.Beat);
        }

        public void EnableLayer(string id)
        {
            if (!Playing) return;
            int index = Playing.FindLayer(id);
            if (index >= 0) SetLayerVolume(id, Playing.Layers[index].Level);
        }

        public void DisableLayer(string id) => SetLayerVolume(id, 0);

        public void SetLayerVolume(string id, float gain)
        {
            if (!Playing || !float.IsFinite(gain)) return;
            int index = Playing.FindLayer(id);
            if (index < 0) return;
            voices[index].Queue(Mathf.Clamp01(gain), Clock.Next(Now, LayerBoundary), LayerFadeBeats * Clock.Beat);
        }

        // Speech and listening tasks overlay the live arrangement. Neither replaces pending milestones.
        public void SetDialogueActive(bool active) => DialogueActive = active;
        public void BeginDialogue() => SetDialogueActive(true);
        public void EndDialogue() => SetDialogueActive(false);
        public void SetListeningActive(bool active) => ListeningActive = active;
        public void BeginListening() => SetListeningActive(true);
        public void EndListening() => SetListeningActive(false);

        private float LayerMaster(FPMusicLayer layer) => MasterLevel * (1 - silence) *
            Mathf.Lerp(1, layer.DialogueLevel, DialogueMix);

        private float Approach(float current, bool active, float attack, float delta)
        {
            float seconds = active ? attack : ReleaseSeconds;
            float target = active ? 1 : 0;
            return seconds <= 0 ? target : Mathf.MoveTowards(current, target, delta / seconds);
        }

        public float GetLayerVolume(string id)
        {
            int index = Playing ? Playing.FindLayer(id) : -1;
            return index < 0 ? 0 : voices[index].Level;
        }

        public float GetEffectiveVolume(string id)
        {
            int index = Playing ? Playing.FindLayer(id) : -1;
            return index < 0 ? 0 : voices[index].Source.volume;
        }

        public void SetIntensity(float intensity)
        {
            if (!Playing || !float.IsFinite(intensity)) return;
            nextState = null;
            CurrentState = null;
            double boundary = Clock.Next(Now, LayerBoundary);
            for (int i = 0; i < voices.Length; i++)
            {
                var layer = Playing.Layers[i];
                float value = Mathf.Clamp01(layer.Intensity.Evaluate(Mathf.Clamp01(intensity)));
                voices[i].Queue(layer.Level * value, boundary, LayerFadeBeats * Clock.Beat);
            }
        }

        public void PlayStinger(AudioClip clip)
        {
            if (!Playing || IsPaused || !clip || DialogueActive || ListeningActive) return;
            var source = CreateSource(clip, Output, false);
            source.volume = MasterLevel;
            source.PlayScheduled(Clock.Next(Now + Lead, LayerBoundary) + offset);
            accents.Add(source);
        }

        private void Update()
        {
            if (!Playing || IsPaused) return;
            double time = Now;
            float delta = (float)Math.Max(0, time - lastMix);
            lastMix = time;
            dialogueProgress = Approach(dialogueProgress, DialogueActive, DuckSeconds, delta);
            silence = Approach(silence, ListeningActive, ListeningMuteSeconds, delta);
            if (incoming != null)
            {
                for (int i = 0; i < incoming.Length; i++) incoming[i].Tick(time, LayerMaster(queued.Layers[i]));
                if (time >= switchAt)
                {
                    foreach (var voice in voices) Destroy(voice.Source);
                    Playing = queued;
                    voices = incoming;
                    incoming = null;
                    queued = null;
                    nextState = null;
                    loop = 0;
                    Clock = new FPMusicClock(Playing, switchAt);
                    AnnounceStart();
                    if (!Playing) return;
                }
            }
            for (int i = 0; i < voices.Length; i++) voices[i].Tick(time, LayerMaster(Playing.Layers[i]));
            if (time < Clock.Start) return;
            for (int i = accents.Count - 1; i >= 0; i--)
            {
                accents[i].volume = MasterLevel * (1 - silence) * (1 - DialogueMix);
                if (accents[i].isPlaying) continue;
                Destroy(accents[i]);
                accents.RemoveAt(i);
            }
            if (nextState != null && time >= stateTime)
            {
                CurrentState = nextState;
                nextState = null;
                OnStateChanged?.Invoke(CurrentState);
                if (!Playing) return;
            }
            long count = (long)((time - Clock.Start) / Clock.Loop);
            if (count <= loop) return;
            loop = count;
            OnLoop?.Invoke();
        }

        public void Pause()
        {
            if (!Playing || IsPaused) return;
            pausedAt = Now;
            IsPaused = true;
            if (incoming != null)
                foreach (var voice in incoming) voice.Source.Stop();
            foreach (var voice in voices)
            {
                if (pausedAt < Clock.Start) voice.Source.Stop();
                else voice.Source.Pause();
            }
            foreach (var source in accents) source.Pause();
        }

        public void Resume()
        {
            if (!Playing || !IsPaused) return;
            offset = AudioSettings.dspTime - pausedAt;
            IsPaused = false;
            foreach (var voice in voices)
            {
                if (pausedAt < Clock.Start) voice.Source.PlayScheduled(Clock.Start + offset);
                else voice.Source.UnPause();
            }
            if (incoming != null) ScheduleSwitch();
            foreach (var source in accents) source.UnPause();
        }

        public void Stop()
        {
            if (bank)
            {
                bank.SetActive(false);
                Destroy(bank);
            }
            accents.Clear();
            bank = null;
            Playing = null;
            voices = null;
            queued = null;
            incoming = null;
            nextState = CurrentState = null;
            IsPaused = false;
            offset = 0;
            loop = 0;
        }
    }
}
