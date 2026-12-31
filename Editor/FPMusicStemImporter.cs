// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor
{
    using System;
    using System.IO;
    using System.Linq;
    using FuzzPhyte.Utility.Audio;
    using UnityEditor;
    using UnityEngine;
    using Object = UnityEngine.Object;

    internal static class FPMusicStemImporter
    {
        internal static AudioClip Import(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            FPAudioCombineTool.ConfigurePreviewImporter(path);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (!clip) throw new InvalidDataException("Could not read " + path);
            return clip;
        }

        internal static AudioClip[] ImportFolder(string source, string destination)
        {
            string[] files = Directory.GetFiles(source).Where(p =>
                Path.GetExtension(p).Equals(".wav", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
            if (files.Length == 0) throw new InvalidDataException("No WAV files found in that folder.");
            return files.Select(file =>
            {
                string path = AssetDatabase.GenerateUniqueAssetPath(destination + "/" + Path.GetFileName(file));
                File.Copy(file, path, false);
                return Import(path);
            }).ToArray();
        }

        internal static int Frames(float bpm, int beats, int bars, int rate)
        {
            if (!float.IsFinite(bpm) || bpm <= 0 || beats < 1 || bars < 1 || rate < 1)
                throw new ArgumentException("Use positive BPM, beats, bars and sample rate.");
            int frames = checked((int)Math.Round(60d * beats * bars * rate / bpm));
            if (frames < 1) throw new ArgumentException("The selected loop is empty.");
            return frames;
        }

        internal static float[] Read(AudioClip clip, int start, int length, int edge)
        {
            if (start < 0 || length <= 0 || length > clip.samples - start || edge < 0 || edge > length / 2)
                throw new InvalidDataException("Loop or edge fade exceeds " + clip.name);
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad)
                throw new InvalidDataException("Use Decompress On Load for " + clip.name);
            var data = new float[checked(length * clip.channels)];
            if (!clip.GetData(data, start)) throw new InvalidDataException("Cannot read " + clip.name);
            for (int frame = 0; frame < edge; frame++)
            {
                float gain = (float)frame / edge;
                for (int c = 0; c < clip.channels; c++)
                {
                    data[frame * clip.channels + c] *= gain;
                    data[(length - 1 - frame) * clip.channels + c] *= gain;
                }
            }
            return data;
        }

        internal static void Write(string path, float[] data, int channels, int rate)
        {
            var clip = AudioClip.Create("Music export", data.Length / channels, channels, rate, false);
            try
            {
                if (!clip.SetData(data, 0)) throw new InvalidDataException("Cannot prepare WAV samples.");
                var bytes = FP_AudioUtils.ConvertAudioClipToWAV(clip);
                using var stream = new FileStream(path, FileMode.CreateNew);
                stream.Write(bytes, 0, bytes.Length);
            }
            finally { Object.DestroyImmediate(clip); }
        }

        internal static void Analyze(AudioClip clip, out Vector2[] envelope, out int firstSound)
        {
            envelope = new Vector2[Math.Min(1024, clip.samples)];
            firstSound = -1;
            int block = Math.Min(4096, clip.samples);
            var buffer = new float[block * clip.channels];
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad)
                throw new InvalidDataException("Use Decompress On Load for " + clip.name);
            for (int frame = 0; frame < clip.samples; frame += block)
            {
                if (!clip.GetData(buffer, frame)) throw new InvalidDataException("Cannot read " + clip.name);
                int count = Math.Min(block, clip.samples - frame) * clip.channels;
                for (int i = 0; i < count; i++)
                {
                    int sample = frame + i / clip.channels;
                    if (firstSound < 0 && Mathf.Abs(buffer[i]) > .001f) firstSound = sample;
                    int bin = (int)((long)sample * envelope.Length / clip.samples);
                    envelope[bin].x = Mathf.Min(envelope[bin].x, buffer[i]);
                    envelope[bin].y = Mathf.Max(envelope[bin].y, buffer[i]);
                }
            }
        }

        internal static FPMusicComposition Bake(AudioClip[] stems, string[] ids, float bpm, int beats, int bars,
            int start, int edge, string notes, string assetPath)
        {
            if (stems.Length == 0 || stems.Any(c => !c) || stems.Length != ids.Length ||
                ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Length)
                throw new ArgumentException("Assign clips and unique layer IDs.");
            int rate = stems[0].frequency;
            int frames = Frames(bpm, beats, bars, rate);
            if (stems.Any(c => c.frequency != rate || c.samples != stems[0].samples))
                throw new InvalidDataException("Use aligned stems with matching sample rates and frame counts.");
            if (start < 0 || frames > stems[0].samples - start || edge < 0 || edge > frames / 2)
                throw new InvalidDataException("The loop or fade exceeds the common clip length.");
            if (!assetPath.StartsWith("Assets/", StringComparison.Ordinal) || File.Exists(assetPath) ||
                !AssetDatabase.IsValidFolder(Path.GetDirectoryName(assetPath).Replace('\\','/')))
                throw new IOException("Choose a new composition path inside an existing Assets folder.");

            string directory = Path.GetDirectoryName(assetPath).Replace('\\','/');
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(directory,
                Path.GetFileNameWithoutExtension(assetPath) + " Stems"));
            if (string.IsNullOrEmpty(folder)) throw new IOException("Could not create a new stem folder.");
            var music = ScriptableObject.CreateInstance<FPMusicComposition>();
            try
            {
                music.UniqueID = Guid.NewGuid().ToString();
                music.Bpm = bpm;
                music.BeatsPerBar = beats;
                music.Bars = bars;
                music.BarsPerPhrase = bars % 4 == 0 ? 4 : 1;
                music.SourceNotes = notes;
                music.Layers = new FPMusicLayer[stems.Length];
                for (int i = 0; i < stems.Length; i++)
                {
                    var clip = stems[i];
                    string path = $"{folder}/{i + 1:00} {clip.name}.wav";
                    Write(path, Read(clip, start, frames, edge), clip.channels, rate);
                    float threshold = .75f * i / stems.Length;
                    music.Layers[i] = new FPMusicLayer
                    {
                        Id = ids[i], Clip = Import(path),
                        Intensity = AnimationCurve.EaseInOut(threshold, 0, threshold + .25f, 1)
                    };
                }
                music.States = new[] { Preset("Arrival", 1), Preset("Explore", (stems.Length + 1) / 2),
                    Preset("Discovery", stems.Length) };
                music.InitialState = music.States[0].Id;
                if (!music.Validate(out string reason)) throw new InvalidDataException(reason);
                AssetDatabase.CreateAsset(music, assetPath);
                AssetDatabase.SaveAssetIfDirty(music);
                return music;
            }
            catch
            {
                if (!AssetDatabase.Contains(music))
                {
                    Object.DestroyImmediate(music);
                    AssetDatabase.DeleteAsset(folder);
                }
                throw;
            }

            FPMusicState Preset(string name, int count) => new FPMusicState
            {
                Id = name,
                Gains = Enumerable.Range(0, stems.Length).Select(i => i < count ? .75f : 0f).ToArray()
            };
        }
    }
}
