// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor
{
    using System;
    using System.IO;
    using System.Reflection;
    using FuzzPhyte.Utility.Audio;
    using UnityEditor;
    using UnityEngine;

    /// <summary>Offline stereo audition. A rendered transition uses the same target gains and beat grid as the player.</summary>
    internal sealed class FPMusicPreview : IDisposable
    {
        private static readonly Type AudioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        private static MethodInfo Method(string name, params Type[] args) => AudioUtil?.GetMethod(name,
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, args, null);
        private static readonly MethodInfo PlayClip = Method("PlayPreviewClip", typeof(AudioClip), typeof(int), typeof(bool));
        private static readonly MethodInfo StopClip = Method("StopPreviewClip", typeof(AudioClip));
        private static readonly MethodInfo IsPlaying = Method("IsPreviewClipPlaying");
        private static readonly MethodInfo StopAll = Method("StopAllPreviewClips");
        private static readonly MethodInfo Position = Method("GetPreviewClipSamplePosition");
        private string path;
        private AudioClip clip;
        private double started;
        private bool loop;
        public bool Active => clip != null;
        public float Progress
        {
            get
            {
                if (!clip) return 0;
                if (Position?.Invoke(null, null) is int sample && sample >= 0)
                    return (float)sample / clip.samples;
                float elapsed = (float)(EditorApplication.timeSinceStartup - started) / clip.length;
                return loop ? Mathf.Repeat(elapsed, 1) : Mathf.Clamp01(elapsed);
            }
        }

        internal static float[] Render(AudioClip[] clips, int start, int length, int edge,
            float[] levels, float[] target, int change, int fade)
        {
            var mix = new float[checked(length * 2)];
            for (int i = 0; i < clips.Length; i++)
            {
                var source = clips[i];
                if (source.channels > 2 || source.frequency != clips[0].frequency)
                    throw new InvalidDataException("Preview requires mono or stereo stems at one sample rate.");
                var data = FPMusicStemImporter.Read(source, start, length, edge);
                for (int frame = 0; frame < length; frame++)
                {
                    float gain = levels[i];
                    if (target != null && frame >= change)
                        gain = Mathf.Lerp(gain, target[i], fade == 0 ? 1 : (frame - change) / (float)fade);
                    int sample = frame * source.channels;
                    mix[2 * frame] += data[sample] * gain;
                    mix[2 * frame + 1] += data[sample + source.channels - 1] * gain;
                }
            }
            float peak = 1;
            foreach (float value in mix) peak = Mathf.Max(peak, Mathf.Abs(value));
            if (peak > 1)
                for (int i = 0; i < mix.Length; i++) mix[i] /= peak;
            return mix;
        }

        internal void Play(float[] mix, int rate, bool repeat)
        {
            Dispose();
            if (PlayClip == null || (StopClip == null && StopAll == null))
                throw new NotSupportedException("This Editor has no compatible AudioUtil preview API.");
            if (IsPlaying?.Invoke(null, null) is true)
                throw new InvalidOperationException("Stop the other Editor preview before auditioning this mix.");
            path = AssetDatabase.GenerateUniqueAssetPath("Assets/FPMusicPreview-" + Guid.NewGuid().ToString("N") + ".wav");
            try
            {
                FPMusicStemImporter.Write(path, mix, 2, rate);
                clip = FPMusicStemImporter.Import(path);
                PlayClip.Invoke(null, new object[] { clip, 0, repeat });
                started = EditorApplication.timeSinceStartup;
                loop = repeat;
            }
            catch { Dispose(); throw; }
        }

        internal void Poll()
        {
            if (Active && EditorApplication.timeSinceStartup > started + .3 &&
                (IsPlaying?.Invoke(null, null) is false || (!loop && EditorApplication.timeSinceStartup - started > clip.length + .2)))
                Dispose();
        }

        public void Dispose()
        {
            if (clip)
            {
                if (StopClip != null) StopClip.Invoke(null, new object[] { clip });
                else StopAll?.Invoke(null, null);
            }
            if (!string.IsNullOrEmpty(path)) AssetDatabase.DeleteAsset(path);
            path = null;
            clip = null;
        }
    }
}
