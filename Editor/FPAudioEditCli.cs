// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
// See LICENSE.md.

namespace FuzzPhyte.Utility.Editor
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using FuzzPhyte.Utility.Audio;
    using UnityEditor;
    using UnityEngine;

    /// <summary>Non-interactive Segment and Combine operations on imported audio, on the Editor main thread.</summary>
    public static class FPAudioEditCli
    {
        [Serializable]
        public class Region
        {
            public string action;
            public float start, end;
        }

        [Serializable]
        public class Track
        {
            public string assetPath;
            public float inTime, outTime;
            public float start, gainDb, fadeIn, fadeOut;
        }

        [Serializable]
        public class Request
        {
            public string operation, outputAssetPath;
            public Track[] tracks;
            public Region[] regions;
            public int fadeMs, frequency, channels;
            public bool hardClip;
        }

        [Serializable]
        private class Report
        {
            public string operation, outputAssetPath;
            public int frames, frequency, channels;
            public float seconds, peak;
        }

        public static string Preview(string json) => Run(json, false);
        public static string Export(string json) => Run(json, true);

        private static string Run(string json, bool write)
        {
            Request request = JsonUtility.FromJson<Request>(json);
            if (request == null) throw new ArgumentException("Missing edit request.");
            string path = request.outputAssetPath;
            if (write)
            {
                if (!ValidPath(path) || !path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                    || !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path).Replace('\\','/')))
                    throw new ArgumentException("Choose a new WAV in an existing Assets folder.");
                if (File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path))
                    throw new IOException("Output already exists: " + path);
            }

            AudioClip result = Render(request);
            try
            {
                float[] samples = new float[result.samples * result.channels];
                if (!result.GetData(samples, 0)) throw new IOException("Cannot read rendered samples.");
                float peak = 0;
                foreach (float value in samples)
                {
                    if (!float.IsFinite(value)) throw new InvalidOperationException("Non-finite sample.");
                    peak = Mathf.Max(peak, Mathf.Abs(value));
                }
                if (write)
                {
                    if (peak > 1f) throw new InvalidOperationException("Peak exceeds PCM range. Reduce gain before exporting.");
                    byte[] wav = FP_AudioUtils.ConvertAudioClipToWAV(result);
                    using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        stream.Write(wav, 0, wav.Length);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    if (!AssetDatabase.LoadAssetAtPath<AudioClip>(path))
                        throw new IOException("WAV written but import failed: " + path);
                }
                return JsonUtility.ToJson(new Report {
                    operation=request.operation, outputAssetPath=write ? path : "",
                    frames=result.samples, frequency=result.frequency, channels=result.channels,
                    seconds=result.length, peak=peak
                });
            }
            finally { UnityEngine.Object.DestroyImmediate(result); }
        }

        private static bool ValidPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)
                || path.Contains("\\") || path.Contains(":")) return false;
            foreach (var part in path.Split('/'))
                if (string.IsNullOrWhiteSpace(part) || part == "." || part == "..") return false;
            return true;
        }

        private static void RequireTime(float time)
        {
            if (!float.IsFinite(time) || time < 0f) throw new ArgumentException("Expected finite nonnegative seconds.");
        }

        /// <summary>Returns an in-memory clip owned by the caller. Destroy it after use.</summary>
        public static AudioClip Render(Request request)
        {
            if (request?.tracks == null || request.tracks.Length == 0)
                throw new ArgumentException("Expected at least one track.");
            bool segment = request.operation == "segment";
            if (!segment && request.operation != "combine")
                throw new ArgumentException("Use segment or combine.");
            if (segment && (request.tracks.Length != 1 || request.fadeMs < 0 || request.frequency != 0
                || request.channels != 0 || request.hardClip))
                throw new ArgumentException("Segment accepts one track and preserves the source format.");
            if (!segment && (request.regions?.Length > 0 || request.fadeMs != 0))
                throw new ArgumentException("Use segment to process regions first.");
            var entries = new List<FPAudioCombineTool.CombineEntry>();
            float length = 0;
            foreach (var track in request.tracks)
            {
                if (track == null || !ValidPath(track.assetPath)) throw new ArgumentException("Invalid source asset path.");
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(track.assetPath);
                if (!clip || clip.loadType != AudioClipLoadType.DecompressOnLoad)
                    throw new ArgumentException("Expected Decompress On Load audio: " + track.assetPath);
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                if (clip.loadState != AudioDataLoadState.Loaded)
                    throw new InvalidOperationException($"Clip is {clip.loadState}: {track.assetPath}");
                RequireTime(track.inTime);
                RequireTime(track.outTime);
                float end = track.outTime == 0f ? clip.length : track.outTime;
                if (end > clip.length || Mathf.RoundToInt(end * clip.frequency) <= Mathf.RoundToInt(track.inTime * clip.frequency))
                    throw new ArgumentException("Invalid source range.");
                if (segment)
                {
                    if (track.start != 0 || track.gainDb != 0 || track.fadeIn != 0 || track.fadeOut != 0)
                        throw new ArgumentException("Use combine for placement, gain or track fades.");
                    var edits = new List<FPAudioSegmentTool.EditRegion>();
                    foreach (var r in request.regions ?? Array.Empty<Region>())
                    {
                        if (r == null || (r.action != "cut" && r.action != "mute"))
                            throw new ArgumentException("Expected cut or mute.");
                        RequireTime(r.start);
                        RequireTime(r.end);
                        if (r.start >= r.end || r.end > clip.length || r.start >= end || r.end <= track.inTime)
                            throw new ArgumentException("Edit must overlap the selection and lie within the source.");
                        edits.Add(new FPAudioSegmentTool.EditRegion { start=r.start, end=r.end,
                            action=r.action=="cut" ? FPAudioSegmentTool.EditAction.Cut : FPAudioSegmentTool.EditAction.Mute });
                    }
                    var result = FPAudioSegmentTool.BuildProcessedSegmentClip(clip,track.inTime,end,edits,request.fadeMs);
                    if (!result) throw new InvalidOperationException("No readable frames remain after edits.");
                    return result;
                }

                RequireTime(track.start);
                RequireTime(track.fadeIn);
                RequireTime(track.fadeOut);
                float gain = Mathf.Pow(10f, track.gainDb / 20f);
                if (!float.IsFinite(track.gainDb) || !float.IsFinite(gain)) throw new ArgumentException("Invalid gain.");
                var entry = new FPAudioCombineTool.CombineEntry {
                    clip=clip, inTime=track.inTime, outTime=end, timelineStart=track.start-track.inTime,
                    gain=gain, fadeInEnabled=track.fadeIn>0, fadeInDuration=track.fadeIn,
                    fadeOutEnabled=track.fadeOut>0, fadeOutDuration=track.fadeOut
                };
                entries.Add(entry);
                length = Mathf.Max(length,entry.SegmentTimelineEnd);
            }
            int hz = request.frequency == 0 ? entries[0].clip.frequency : request.frequency;
            int channels = request.channels == 0 ? entries[0].clip.channels : request.channels;
            if (hz < 8000 || hz > 192000 || channels < 1 || channels > 2 ||
                !float.IsFinite(length) || length <= 0 || (double)length * hz * channels > int.MaxValue / sizeof(float))
                throw new ArgumentException("Invalid mix duration or format. Use mono or stereo at 8 to 192 kHz.");
            return FPAudioCombineTool.RenderMix("Combined", entries, 0f, length, hz, channels, !request.hardClip, true);
        }
    }
}
