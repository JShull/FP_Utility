// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using FuzzPhyte.Utility.Audio;
    using UnityEditor;
    using UnityEngine;

    public sealed class FPMusicComposerWindow : EditorWindow
    {
        [Serializable]
        private sealed class Row
        {
            public AudioClip Clip;
            public string Id;
            public float Gain = .75f;
            public bool Mute, Solo;
            [NonSerialized] public Vector2[] Wave;
            [NonSerialized] public int Onset;
        }

        [SerializeField] private List<Row> rows = new();
        [SerializeField] private FPMusicComposition music;
        [SerializeField] private float bpm = 120, startSeconds, edgeMs = 3;
        [SerializeField] private int beats = 4, bars = 16, tab, from, to;
        [SerializeField] private string style = "Calm instrumental exploration, evolving into discovery";
        [SerializeField] private string parts = "Synth, Bass, Keyboard, Drums";
        [SerializeField] private string prompt, jobId, notes, newState = "New milestone";
        [SerializeField] private bool repeat = true;
        private static readonly string[] Tabs = { "Suno brief", "Stems & loop", "Layer mixer", "Milestones" };
        private readonly FPMusicPreview preview = new();
        private Vector2 left, right;
        private string status;
        private bool error;

        [MenuItem("FuzzPhyte/Utility/Audio/Music Composer", priority = FP_UtilityData.MENU_UTILITY_AUDIO + 4)]
        public static void Open()
        {
            var window = GetWindow<FPMusicComposerWindow>("Music Composer");
            if (Selection.activeObject is FPMusicComposition selected) window.LoadMusic(selected);
            window.Show();
        }

        private void OnEnable()
        {
            minSize = new Vector2(830, 470);
            Undo.undoRedoPerformed += Invalidate;
            EditorApplication.playModeStateChanged += ModeChanged;
        }

        private void ModeChanged(PlayModeStateChange _) => preview.Dispose();

        private void Invalidate()
        {
            preview.Dispose();
            foreach (var row in rows) row.Wave = null;
            Repaint();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Invalidate;
            EditorApplication.playModeStateChanged -= ModeChanged;
            preview.Dispose();
        }

        private void Update()
        {
            if (!preview.Active) return;
            preview.Poll();
            Repaint();
        }

        private void Run(Action action)
        {
            try
            {
                error = false;
                status = null;
                action();
                Repaint();
            }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { status = e.GetBaseException().Message; error = true; }
        }

        private static bool ActionButton(string label, Color color)
        {
            Color old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            bool pressed = GUILayout.Button(label, GUILayout.Height(24));
            GUI.backgroundColor = old;
            return pressed;
        }

        private void OnGUI()
        {
            tab = GUILayout.Toolbar(tab, Tabs, GUILayout.Height(25));
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(264)))
                {
                    left = EditorGUILayout.BeginScrollView(left);
                    Sidebar();
                    EditorGUILayout.EndScrollView();
                }
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    right = EditorGUILayout.BeginScrollView(right);
                    if (tab == 0) Brief();
                    else if (tab == 3) States();
                    else Lanes();
                    EditorGUILayout.EndScrollView();
                }
            }
            EditorGUILayout.HelpBox(status ?? "Ready. Load a composition or add aligned stems to begin.",
                error ? MessageType.Error : MessageType.Info);
        }

        private void Sidebar()
        {
            GUILayout.Label("Composition", EditorStyles.boldLabel);
            var selected = (FPMusicComposition)EditorGUILayout.ObjectField(music, typeof(FPMusicComposition), false);
            if (selected != music) Run(() => LoadMusic(selected));
            using (new EditorGUI.DisabledScope(!music))
            {
                if (GUILayout.Button("Reload composition")) Run(() => LoadMusic(music));
                if (GUILayout.Button("Add player to scene")) Run(() =>
                {
                    if (!music.Validate(out string issue)) throw new InvalidDataException(issue);
                    var go = new GameObject(music.name);
                    var player = go.AddComponent<FPMusicPlayer>();
                    player.Composition = music;
                    Undo.RegisterCreatedObjectUndo(go, "Create music player");
                    Selection.activeGameObject = go;
                });
            }
            FPMeshPreviewEditorUtility.DrawSectionDivider();
            GUILayout.Label("Loop grid", EditorStyles.boldLabel);
            float width = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 118;
            bpm = EditorGUILayout.FloatField("BPM", bpm);
            beats = EditorGUILayout.IntField("Beats per bar", beats);
            bars = EditorGUILayout.IntField("Bars", bars);
            startSeconds = EditorGUILayout.FloatField("Start (seconds)", startSeconds);
            edgeMs = EditorGUILayout.FloatField("Edge fade (ms)", edgeMs);
            EditorGUIUtility.labelWidth = width;
            if (bpm > 0) GUILayout.Label($"Duration    {60d * beats * bars / bpm:0.###} s");
            bool ready = rows.Count > 0 && rows.All(r => r.Clip);
            using (new EditorGUI.DisabledScope(!ready))
            {
                if (GUILayout.Button("Fit BPM to remaining audio")) Run(() =>
                {
                    double remaining = (double)rows[0].Clip.samples / rows[0].Clip.frequency - startSeconds;
                    if (remaining <= 0) throw new ArgumentException("Start must be within the file.");
                    bpm = (float)(60d * bars * beats / remaining);
                });
                FPMeshPreviewEditorUtility.DrawSectionDivider();
                GUILayout.Label("Audition", EditorStyles.boldLabel);
                repeat = EditorGUILayout.ToggleLeft("Loop preview", repeat);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                    if (ActionButton("Play current mix", FP_Utility_Editor.TextActiveColor)) Run(() => Listen(null));
            }
            using (new EditorGUI.DisabledScope(!preview.Active))
                if (GUILayout.Button("Stop preview")) preview.Dispose();
            EditorGUILayout.HelpBox("Preview renders the current controls. Play again after changing the mix.", MessageType.None);
            FPMeshPreviewEditorUtility.DrawSectionDivider();
            using (new EditorGUI.DisabledScope(!ready))
                if (ActionButton("Bake new composition…", FP_Utility_Editor.OkayColor)) Run(Bake);
            GUILayout.Label("Source notes", EditorStyles.boldLabel);
            notes = EditorGUILayout.TextArea(notes, GUILayout.MinHeight(54));
        }

        private void Brief()
        {
            GUILayout.Label("Original instrumental", EditorStyles.boldLabel);
            style = EditorGUILayout.TextArea(style, GUILayout.MinHeight(56));
            parts = EditorGUILayout.TextField("Instruments", parts);
            if (GUILayout.Button("Build editable prompt"))
                prompt = $"{style}. Original instrumental, fixed {bpm} BPM, {beats} beats per bar. " +
                    $"A repeating {bars}-bar loop with cleanly separated {parts}. " +
                    "All layers from the first downbeat. Steady pulse, no intro, no vocals, no final fade.";
            prompt = EditorGUILayout.TextArea(prompt, EditorStyles.textArea, GUILayout.MinHeight(85));
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(prompt)))
            {
                if (GUILayout.Button("Copy prompt")) EditorGUIUtility.systemCopyBuffer = prompt;
                if (GUILayout.Button("Open Suno")) Application.OpenURL("https://suno.com/create");
                FPMeshPreviewEditorUtility.DrawSectionDivider();
                GUILayout.Label("Suno MCP via Codex", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Prepare locally, then paste the request into your connected Codex chat. " +
                    "Review costs there. Return here to import the downloaded WAVs. Unity never receives account credentials.", MessageType.Info);
                if (ActionButton("Prepare job and copy request", FP_Utility_Editor.OkayColor)) Run(() =>
                {
                    FPMusicStemImporter.Frames(bpm, beats, bars, 48000);
                    var job = FPSunoMusicJob.Prepare(prompt, bpm, beats, bars, parts);
                    jobId = job.jobId;
                    EditorGUIUtility.systemCopyBuffer = job.Handoff();
                    status = "Request copied. Local folder: " + job.Folder;
                });
            }
            jobId = EditorGUILayout.TextField("Saved job ID", jobId);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(jobId)))
            {
                if (GUILayout.Button("Copy saved request")) Run(() =>
                    EditorGUIUtility.systemCopyBuffer = FPSunoMusicJob.Load(jobId).Handoff());
                if (GUILayout.Button("Import job WAVs…")) Run(() =>
                {
                    var job = FPSunoMusicJob.Load(jobId);
                    if (!ImportFolder(job.Folder)) return;
                    bpm = job.bpm;
                    bars = job.bars;
                    beats = job.beatsPerBar;
                    string file = Path.Combine(job.Folder, "notes.txt");
                    notes = job.prompt + "\n" + (File.Exists(file) ? File.ReadAllText(file) : job.jobId);
                });
            }
        }

        private bool ImportFolder(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            if (!Directory.EnumerateFiles(source).Any(f => Path.GetExtension(f).Equals(".wav", StringComparison.OrdinalIgnoreCase)))
                throw new IOException("No WAVs in this folder yet.");
            string target = EditorUtility.OpenFolderPanel("Copy WAVs into an Assets folder", Application.dataPath, "");
            if (string.IsNullOrEmpty(target)) return false;
            target = FileUtil.GetProjectRelativePath(target);
            if (!(target == "Assets" || target.StartsWith("Assets/", StringComparison.Ordinal)) || !AssetDatabase.IsValidFolder(target))
                throw new IOException("Select an existing folder in Assets.");
            Add(FPMusicStemImporter.ImportFolder(source, target));
            return true;
        }

        private void Add(IEnumerable<AudioClip> clips)
        {
            Undo.RecordObject(this, "Add music stems");
            foreach (var clip in clips)
                if (clip && !rows.Any(r => r.Clip == clip)) rows.Add(new Row { Clip = clip, Id = clip.name });
            tab = 1;
            status = "Inspect the common downbeat and loop range, then analyze waveforms.";
        }

        private void LoadMusic(FPMusicComposition value)
        {
            preview.Dispose();
            if (!value) { music = null; return; }
            if (!value.Validate(out string issue)) throw new InvalidDataException(issue);
            Undo.RecordObject(this, "Load composition");
            music = value;
            bpm = value.Bpm;
            bars = value.Bars;
            beats = value.BeatsPerBar;
            notes = value.SourceNotes;
            startSeconds = edgeMs = 0;
            rows = value.Layers.Select(l => new Row { Clip = l.Clip, Id = l.Id, Gain = l.Level }).ToList();
            from = Math.Max(0, value.FindState(value.InitialState));
            to = Math.Min(from + 1, value.States.Length - 1);
            if (value.States.Length > 0) Apply(value.States[from]);
            tab = 2;
        }

        private void Lanes()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add selected clips")) Run(() => Add(Selection.GetFiltered<AudioClip>(SelectionMode.DeepAssets)));
                if (GUILayout.Button("Import WAV folder…")) Run(() =>
                    ImportFolder(EditorUtility.OpenFolderPanel("Source WAVs", "", "")));
                if (GUILayout.Button("Analyze waveforms")) Run(() =>
                {
                    foreach (var r in rows)
                        if (r.Clip) FPMusicStemImporter.Analyze(r.Clip, out r.Wave, out r.Onset);
                });
            }
            var drop = GUILayoutUtility.GetRect(10, 32, GUILayout.ExpandWidth(true));
            GUI.Box(drop, "Drop AudioClips or project folders here");
            var ev = Event.current;
            if (drop.Contains(ev.mousePosition) && (ev.type == EventType.DragUpdated || ev.type == EventType.DragPerform))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (ev.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    Add(DragAndDrop.objectReferences.OfType<AudioClip>());
                    foreach (string path in DragAndDrop.paths.Where(AssetDatabase.IsValidFolder))
                        Add(AssetDatabase.FindAssets("t:AudioClip", new[] { path })
                            .Select(guid => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid))));
                }
                ev.Use();
            }
            if (rows.Count == 0) return;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var clip = (AudioClip)EditorGUILayout.ObjectField(row.Clip, typeof(AudioClip), false);
                        string id = EditorGUILayout.TextField(row.Id, GUILayout.Width(135));
                        if (clip != row.Clip || row.Id != id)
                        {
                            Undo.RecordObject(this, "Edit stem");
                            row.Clip = clip;
                            row.Id = id;
                            row.Wave = null;
                        }
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("Up", GUILayout.Width(40)))
                            {
                                Undo.RecordObject(this, "Move stem");
                                (rows[i - 1], rows[i]) = (rows[i], rows[i - 1]);
                            }
                        if (GUILayout.Button("Remove", GUILayout.Width(70)))
                        {
                            Undo.RecordObject(this, "Remove stem");
                            rows.RemoveAt(i);
                            GUIUtility.ExitGUI();
                        }
                    }
                    if (!row.Clip) continue;
                    string onset = row.Wave == null ? "" : row.Onset < 0 ? "   •   below -60 dB" :
                        $"   •   onset {row.Onset / (double)row.Clip.frequency:0.000} s";
                    GUILayout.Label($"{row.Clip.frequency} Hz   •   {row.Clip.samples:N0} frames{onset}", EditorStyles.miniLabel);
                    if (row.Wave != null) Waveform(row);
                    if (tab != 2) continue;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        bool mute = GUILayout.Toggle(row.Mute, "Mute", "Button", GUILayout.Width(58));
                        bool solo = GUILayout.Toggle(row.Solo, "Solo", "Button", GUILayout.Width(58));
                        float level = EditorGUILayout.Slider(row.Gain, 0, 1);
                        if (level != row.Gain || mute != row.Mute || solo != row.Solo)
                        {
                            Undo.RecordObject(this, "Mix layer");
                            row.Gain = level;
                            row.Mute = mute;
                            row.Solo = solo;
                        }
                    }
                }
            }
            if (tab == 2 && Matches()) Capture();
        }

        private void Waveform(Row row)
        {
            Rect rect = GUILayoutUtility.GetRect(20, 58, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                Undo.RecordObject(this, "Set loop start");
                startSeconds = (Event.current.mousePosition.x - rect.x) / rect.width * row.Clip.length;
                Event.current.Use();
            }
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(rect, FP_Utility_Editor.UnityEditorDarkGrey);
            float x = rect.x + rect.width * startSeconds / row.Clip.length;
            float w = bpm > 0 ? rect.width * (60f * beats * bars / bpm) / row.Clip.length : 0;
            float a = Mathf.Clamp(x, rect.x, rect.xMax);
            float b = Mathf.Clamp(x + w, a, rect.xMax);
            EditorGUI.DrawRect(new Rect(a, rect.y, b - a, rect.height), new Color(.05f, .4f, .65f, .3f));
            for (int i = 0; i <= Mathf.Min(256, bars) && bars > 0; i++)
            {
                float barX = x + w * i / bars;
                if (barX >= rect.x && barX < rect.xMax)
                    EditorGUI.DrawRect(new Rect(barX, rect.y, 1, rect.height), new Color(1, 1, 1, .22f));
            }
            var old = Handles.color;
            Handles.color = FP_Utility_Editor.TextActiveColor;
            for (int i = 0; i < row.Wave.Length; i++)
                FPAudioWaveformDrawing.DrawColumn(rect, rect.x + rect.width * i / row.Wave.Length, row.Wave[i].x, row.Wave[i].y);
            Handles.color = old;
            float playhead = preview.Active ? x + w * preview.Progress : x;
            if (playhead >= rect.x && playhead < rect.xMax)
                EditorGUI.DrawRect(new Rect(playhead, rect.y, 2, rect.height), FP_Utility_Editor.WarningColor);
        }

        private bool Matches() => music && music.Validate(out _) && rows.Count == music.Layers.Length &&
            rows.Select((row, i) => row.Id == music.Layers[i].Id && row.Clip == music.Layers[i].Clip).All(v => v);

        private float[] Mix()
        {
            bool solo = rows.Any(row => row.Solo);
            return rows.Select(row => row.Mute || (solo && !row.Solo) ? 0 : row.Gain).ToArray();
        }

        private void Capture()
        {
            newState = EditorGUILayout.TextField("Milestone name", newState);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newState) || music.FindState(newState.Trim()) >= 0))
                if (ActionButton("Save mix as milestone", FP_Utility_Editor.OkayColor))
                {
                    Undo.RecordObject(music, "Add milestone");
                    Array.Resize(ref music.States, music.States.Length + 1);
                    music.States[^1] = new FPMusicState { Id = newState.Trim(), Gains = Mix() };
                    EditorUtility.SetDirty(music);
                    to = music.States.Length - 1;
                    tab = 3;
                }
        }

        private void Apply(FPMusicState state)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Gain = state.Gains[i];
                rows[i].Solo = rows[i].Mute = false;
            }
        }

        private void States()
        {
            if (!Matches())
            {
                EditorGUILayout.HelpBox("Bake or reload a composition to edit milestones.", MessageType.Info);
                return;
            }
            string[] names = music.States.Select(s => s.Id).ToArray();
            if (names.Length == 0) { Capture(); return; }
            from = EditorGUILayout.Popup("From", Mathf.Clamp(from, 0, names.Length - 1), names);
            to = EditorGUILayout.Popup("To", Mathf.Clamp(to, 0, names.Length - 1), names);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                if (GUILayout.Button("Audition transition")) Run(() => Listen(music.States[to]));
            EditorGUILayout.HelpBox("Edits below change the composition. Use Layer mixer to capture a new milestone.", MessageType.None);
            foreach (var state in music.States)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(state.Id, EditorStyles.boldLabel);
                        if (GUILayout.Button("Load mix"))
                        {
                            Undo.RecordObject(this, "Load mix");
                            Apply(state);
                            tab = 2;
                        }
                        using (new EditorGUI.DisabledScope(music.InitialState == state.Id))
                            if (GUILayout.Button("Set initial"))
                            {
                                Undo.RecordObject(music, "Set initial state");
                                music.InitialState = state.Id;
                                EditorUtility.SetDirty(music);
                            }
                    }
                    var boundary = (FPMusicBoundary)EditorGUILayout.EnumPopup("Change on", state.Boundary);
                    float duration = EditorGUILayout.Slider("Fade (beats)", state.FadeBeats, 0, 32);
                    if (state.Boundary != boundary || state.FadeBeats != duration)
                    {
                        Undo.RecordObject(music, "Edit transition");
                        state.Boundary = boundary;
                        state.FadeBeats = duration;
                        EditorUtility.SetDirty(music);
                    }
                    for (int i = 0; i < rows.Count; i++)
                    {
                        float value = EditorGUILayout.Slider(rows[i].Id, state.Gains[i], 0, 1);
                        if (value == state.Gains[i]) continue;
                        Undo.RecordObject(music, "Edit milestone level");
                        state.Gains[i] = value;
                        EditorUtility.SetDirty(music);
                    }
                }
            }
        }

        private void Listen(FPMusicState target)
        {
            AudioClip[] clips = rows.Select(r => r.Clip).ToArray();
            int rate = clips[0].frequency;
            int length = FPMusicStemImporter.Frames(bpm, beats, bars, rate);
            int start = Mathf.RoundToInt(startSeconds * rate);
            int edge = Mathf.RoundToInt(edgeMs * rate / 1000);
            if (start < 0 || length > clips[0].samples - start) throw new ArgumentException("Loop exceeds audio.");
            if (target == null)
            {
                preview.Play(FPMusicPreview.Render(clips, start, length, edge, Mix(), null, 0, 0), rate, repeat);
                return;
            }
            var clock = new FPMusicClock(music, 0);
            int change = (int)Math.Round(clock.Next(clock.Beat * .5, target.Boundary) * rate);
            int fade = (int)Math.Round(target.FadeBeats * clock.Beat * rate);
            int frames = clips[0].samples;
            var source = music.States[from].Gains;
            float[] first = FPMusicPreview.Render(clips, 0, frames, 0, source, target.Gains, change, fade);
            if (change + fade >= frames)
            {
                float[] second = FPMusicPreview.Render(clips, 0, frames, 0, source, target.Gains, change - frames, fade);
                first = first.Concat(second).ToArray();
            }
            preview.Play(first, rate, false);
        }

        private void Bake()
        {
            string path = EditorUtility.SaveFilePanelInProject("New composition", "Music Composition", "asset", "Save as a new asset");
            if (string.IsNullOrEmpty(path)) return;
            int rate = rows[0].Clip.frequency;
            var result = FPMusicStemImporter.Bake(rows.Select(r => r.Clip).ToArray(), rows.Select(r => r.Id.Trim()).ToArray(),
                bpm, beats, bars, Mathf.RoundToInt(startSeconds * rate), Mathf.RoundToInt(edgeMs * rate / 1000), notes, path);
            LoadMusic(result);
            Selection.activeObject = result;
            EditorGUIUtility.PingObject(result);
            status = "Created " + path + " and aligned PCM loops. Original files are unchanged.";
        }
    }
}
