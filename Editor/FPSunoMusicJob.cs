// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor
{
    using System;
    using System.IO;
    using System.Linq;
    using UnityEngine;

    /// <summary>A local handoff to the user's authenticated Suno MCP client. No secrets or network calls.</summary>
    [Serializable]
    internal sealed class FPSunoMusicJob
    {
        public string jobId;
        public string prompt;
        public float bpm;
        public int beatsPerBar;
        public int bars;
        public string[] layers;
        public string Folder => Path.GetFullPath(Path.Combine("UserSettings", "FPMusic", jobId));

        internal static FPSunoMusicJob Prepare(string prompt, float bpm, int beats, int bars, string parts)
        {
            if (string.IsNullOrWhiteSpace(prompt)) throw new ArgumentException("Enter a musical brief.");
            var job = new FPSunoMusicJob
            {
                jobId = Guid.NewGuid().ToString("N"), prompt = prompt.Trim(), bpm = bpm, beatsPerBar = beats,
                bars = bars, layers = parts.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray()
            };
            if (job.layers.Length == 0) throw new ArgumentException("Enter the desired instruments.");
            Directory.CreateDirectory(job.Folder);
            using var file = new StreamWriter(Path.Combine(job.Folder, "request.json"), false);
            file.Write(JsonUtility.ToJson(job, true));
            return job;
        }

        internal string Handoff() =>
            $"Use the official Suno MCP connection for the original Unity instrumental brief in {Folder}/request.json. " +
            "Review this job's existing files and report costs before paid work. Never regenerate on resume. " +
            "After approval generate once, analyze both takes and split the best aligned song once into twelve parts. " +
            $"Use idempotency keys {jobId}-song and {jobId}-split. Record the song and split IDs in this folder as you go. " +
            "If a download requires a credit, get approval first. Save only the usable synchronized WAV stems " +
            "from one split take directly beside request.json, named by instrument. Keep the master elsewhere. " +
            "Preserve timing, report the measured tempo, common downbeat in seconds, key, and suggested whole-bar loop. " +
            "Save those details and source IDs to notes.txt. Do not store credentials or signed URLs.";

        internal static FPSunoMusicJob Load(string id)
        {
            if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid job ID.");
            var job = JsonUtility.FromJson<FPSunoMusicJob>(
                File.ReadAllText(Path.Combine("UserSettings", "FPMusic", id, "request.json")));
            if (job == null || job.jobId != id) throw new InvalidDataException("This request has a different job ID.");
            return job;
        }
    }
}
