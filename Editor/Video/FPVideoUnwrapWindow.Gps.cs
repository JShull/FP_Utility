// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using UnityEditor;
    using UnityEngine;

    public sealed partial class FPVideoUnwrapWindow
    {
        [SerializeField] private bool gpsExpanded, useBin, embedGps = true, sceneExpanded, framingExpanded, exportExpanded, overview;
        [SerializeField] private string binPath = "", projectFolder = "", datasetFolder = "", viewName = "Bow";
        [SerializeField] private FPVideoGpsOptions gpsOptions = new FPVideoGpsOptions();
        [SerializeField] private FPVideoImageOptions images = new FPVideoImageOptions();
        [SerializeField] private FPVideoGpsScene gpsScene = new FPVideoGpsScene();
        private FPVideoGpsTimeline gps;
        private FPVideoRecordingProject project, pendingProject;
        private FPVideoImageSequenceExport sequence;
        private Task<FPVideoGpsTimeline> gpsJob;
        private CancellationTokenSource gpsCancel;
        private volatile float gpsProgress;
        private int sceneFrame = -1;
        private bool Overview => !settings.Independent && useBin && overview && calibrationView == FPVideoCalibrationView.Composite;
        private bool GpsReady => useBin && gps != null && project != null && project.bin == binPath && project.video == source?.OriginalPath;
        private long ClockMs => cameraMetadata?.CaptureUnixMs > 0 ? cameraMetadata.CaptureUnixMs : source?.Info.CreationUnixMs ?? 0;
        private void ReleaseGps()
        {
            gpsCancel?.Cancel(); gpsCancel?.Dispose(); gpsCancel = null; gpsJob = null;
            sequence?.Dispose(); sequence = null; gps = null; project = null; pendingSave = null; sceneFrame = -1;
            gpsScene?.ClearTrack();
        }
        private void RestoreGps()
        {
            var p = pendingProject; pendingProject = null;
            if (p == null)
            {
                if (!useBin || string.IsNullOrWhiteSpace(projectFolder)) return;
                string path = Path.Combine(projectFolder, "Project.json");
                if (!File.Exists(path)) return;
                try
                {
                    p = FPVideoRecordingProject.Open(path);
                    if (p.video != source.OriginalPath || p.bin != binPath) return;
                    p.gps = JsonUtility.FromJson<FPVideoGpsOptions>(JsonUtility.ToJson(gpsOptions));
                }
                catch (Exception e) { error = e.Message; return; }
            }
            if (p.video != source.OriginalPath) throw new InvalidDataException("The project video does not match the loaded source.");
            StartGps(false, p);
        }
        private void OpenGps()
        {
            string path = EditorUtility.OpenFilePanel("Open recording project", SourceBrowseDirectory(projectFolder), "json");
            if (string.IsNullOrEmpty(path)) return;
            var p = FPVideoRecordingProject.Open(path);
            Undo.RecordObject(this, "Open recording project");
            sourcePath = p.video; binPath = p.bin; projectFolder = Path.GetDirectoryName(path);
            settings = p.settings; gpsOptions = JsonUtility.FromJson<FPVideoGpsOptions>(JsonUtility.ToJson(p.gps)); images = p.images; datasetFolder = p.dataset;
            exportIn = p.start; exportOut = p.end; playhead = p.playhead; viewStart = 0; viewEnd = p.end;
            embedGps = p.embed; includeAudio = p.includeAudio; exportPath = p.mp4 ?? "";
            companionPath = ""; companionLoad = null; companionAudio = null;
            pendingProject = p; reloadRange = false; loadPending = true; overview = false; calibrationView = FPVideoCalibrationView.Composite;
        }
        private void StartGps(bool analyze, FPVideoRecordingProject restore = null)
        {
            var meta = cameraMetadata;
            long epoch = ClockMs;
            if (epoch <= 0) throw new InvalidDataException("Load a video with an embedded UTC clock.");
            if (!File.Exists(binPath) || !string.Equals(Path.GetExtension(binPath), ".bin", StringComparison.OrdinalIgnoreCase))
                throw new FileNotFoundException("Choose an ArduPilot BIN file.");
            if (string.IsNullOrWhiteSpace(projectFolder)) projectFolder = Path.Combine(Path.GetDirectoryName(source.OriginalPath), Path.GetFileNameWithoutExtension(source.OriginalPath) + "_FP");
            string folder = Path.GetFullPath(projectFolder);
            if (string.IsNullOrWhiteSpace(datasetFolder)) datasetFolder = Path.Combine(folder, "Images");
            if (restore == null && File.Exists(Path.Combine(folder, "Project.json")) &&
                !EditorUtility.DisplayDialog("Update recording project", "Replace the generated telemetry, frames, alignment and project settings in " + folder + "?", "Update", "Cancel")) return;
            settings.Validate(); gpsOptions.Validate();
            var info = source.Info;
            var prior = project;
            var p = restore ?? new FPVideoRecordingProject
            {
                start = exportIn,
                end = exportOut,
                playhead = playhead,
                settings = settings.Snapshot(),
                images = JsonUtility.FromJson<FPVideoImageOptions>(JsonUtility.ToJson(images)),
                gps = JsonUtility.FromJson<FPVideoGpsOptions>(JsonUtility.ToJson(gpsOptions)),
                dataset = datasetFolder,
                embed = embedGps,
                includeAudio = includeAudio,
                mp4 = exportPath
            };
            if (restore == null) p.Identify(source.OriginalPath, binPath);
            if (!analyze && restore == null && (prior == null || !prior.Current() || prior.bin != p.bin || prior.video != p.video))
                throw new InvalidOperationException("Source files changed. Analyze the BIN again.");
            binPath = p.bin; projectFolder = folder;
            playing = false; preview?.Pause(); error = null; gpsProgress = 0; sceneFrame = -1; gps = null;
            gpsCancel = new CancellationTokenSource();
            var token = gpsCancel.Token;
            notice = analyze ? "Scanning DataFlash and matching IMUs…" : "Loading GPS cache…";
            gpsJob = Task.Run(() =>
            {
                if (restore != null)
                    return FPVideoGpsTimeline.Build(p.ReadCache(folder), p.alignment, p.gps, info, token);
                var log = analyze ? FPVideoBlueBoatLog.Read(p.bin, epoch, info.Duration, token, x => gpsProgress = x * .65f) :
                    prior.ReadCache(folder);
                gpsProgress = .7f;
                p.alignment = analyze ? FPVideoGpsAlignment.Analyze(log, p.video, meta, token) : prior.alignment;
                gpsProgress = .9f;
                return p.Generate(folder, log, info, token);
            }, token);
            pendingSave = p;
        }
        private FPVideoRecordingProject pendingSave;
        private bool TickGpsJobs()
        {
            if (gpsJob != null)
            {
                if (!gpsJob.IsCompleted) { Repaint(); return true; }
                try
                {
                    gps = gpsJob.GetAwaiter().GetResult(); project = pendingSave;
                    if (JsonUtility.ToJson(gps.options) != JsonUtility.ToJson(gpsOptions))
                    { gps = null; notice = "Options changed during analysis. Regenerate the GPS frames."; return true; }
                    notice = $"Aligned {gps.frames.Length:N0} frames • {projectFolder}";
                }
                catch (OperationCanceledException) { notice = "Analysis cancelled."; }
                catch (Exception e) { error = e.Message; }
                finally { gpsJob = null; gpsCancel.Dispose(); gpsCancel = null; pendingSave = null; Repaint(); }
                return true;
            }
            if (sequence == null) return false;
            try
            {
                sequence.Tick();
                if (sequence.Finished)
                {
                    notice = $"Saved {sequence.Written:N0} records to {sequence.Folder}";
                    sequence.Dispose(); sequence = null;
                }
            }
            catch (Exception e) { error = e.Message; sequence.Dispose(); sequence = null; }
            Repaint(); return true;
        }
        private void DrawGpsProgress()
        {
            if (gpsJob == null && sequence == null) return;
            var rect = GUILayoutUtility.GetRect(100, 20, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(rect, sequence?.Progress ?? gpsProgress, sequence == null ? notice : $"Writing dataset • {sequence.Written:N0} records");
            if (!GUILayout.Button("Cancel operation")) return;
            if (sequence != null) { sequence.Dispose(); sequence = null; notice = "Dataset cancelled."; }
            else gpsCancel?.Cancel();
        }
        private void DrawGps()
        {
            gpsExpanded = EditorGUILayout.Foldout(gpsExpanded, "BlueBoat GPS", true);
            if (!gpsExpanded) return;
            bool enabled = EditorGUILayout.Toggle("Use BlueBoat BIN", useBin);
            if (enabled != useBin) { useBin = enabled; dirty = true; sceneFrame = -1; SceneView.RepaintAll(); }
            if (!useBin) return;
            try
            {
                if (GUILayout.Button("Open recording project…")) { OpenGps(); return; }
                EditorGUI.BeginChangeCheck();
                binPath = EditorGUILayout.TextField("BIN file", binPath);
                if (GUILayout.Button("Browse for BIN…"))
                {
                    string path = EditorUtility.OpenFilePanel("Open BlueBoat log", SourceBrowseDirectory(string.IsNullOrEmpty(binPath) ? sourcePath : binPath), "bin");
                    if (!string.IsNullOrEmpty(path)) { binPath = path; GUI.changed = true; }
                }
                projectFolder = EditorGUILayout.TextField(new GUIContent("Project folder", "Leave empty for a companion folder next to the INSV."), projectFolder);
                if (EditorGUI.EndChangeCheck()) { gps = null; project = null; }
                if (ClockMs <= 0) { EditorGUILayout.HelpBox("Load a recording with an embedded UTC clock first.", MessageType.Info); return; }
                if (!(cameraMetadata?.CaptureUnixMs > 0)) EditorGUILayout.HelpBox("Using the whole-second MP4 creation time. Verify the clock and manual correction.", MessageType.Warning);
                EditorGUILayout.LabelField(DateTimeOffset.FromUnixTimeMilliseconds(ClockMs).ToString("yyyy-MM-dd HH:mm:ss.fff 'UTC'"), EditorStyles.miniLabel);
                var serial = new SerializedObject(this);
                var opt = serial.FindProperty("gpsOptions");
                void Field(string field, string label) => EditorGUILayout.PropertyField(opt.FindPropertyRelative(field), new GUIContent(label));
                EditorGUI.BeginChangeCheck();
                Field("sync", "Synchronization");
                Field("manualMs", "Adjust time (ms)");
                EditorGUILayout.LabelField("Positive values use later boat samples.", EditorStyles.miniLabel);
                if (GUILayout.Button("Reset time adjustment")) { opt.FindPropertyRelative("manualMs").doubleValue = 0; GUI.changed = true; }
                Field("sampling", "GPS sampling");
                Field("autoMount", "Estimate mount");
                Field("offset", "GPS to lens (m)");
                Field("rotation", "Mount trim (°)");
                Field("water", "Water elevation (m)");
                Field("height", "Lens above water (m)");
                Field("tiltHeight", "Apply tilt to height");
                if (EditorGUI.EndChangeCheck()) { serial.ApplyModifiedProperties(); gps = null; SceneView.RepaintAll(); }
                if (project?.alignment != null)
                {
                    var fit = project.alignment; var e = fit.mount.eulerAngles;
                    EditorGUILayout.LabelField($"IMU offset {fit.offset * 1000:+0.00;-0.00;0} ms • match {fit.correlation:P1} • {fit.windows} windows", EditorStyles.wordWrappedMiniLabel);
                    if (GpsReady) EditorGUILayout.LabelField($"Applied at frame 0 {(gps.frames[0].unixMicros - ClockMs * 1000) * .001:+0.00;-0.00;0} ms", EditorStyles.miniLabel);
                    EditorGUILayout.LabelField($"Drift {fit.measuredDrift * Duration * 1000:F2} ms • applied {(gpsOptions.sync == FPVideoSync.ClockIMUAndDrift ? fit.drift * Duration * 1000 : 0):F2} ms", EditorStyles.miniLabel);
                    if (fit.mountValid) EditorGUILayout.LabelField($"Mount XYZ {Mathf.DeltaAngle(0, e.x):F1}°, {Mathf.DeltaAngle(0, e.y):F1}°, {Mathf.DeltaAngle(0, e.z):F1}°", EditorStyles.miniLabel);
                    EditorGUILayout.HelpBox(fit.message, fit.mountValid ? MessageType.Info : MessageType.Warning);
                }
                using (new EditorGUI.DisabledScope(!File.Exists(binPath)))
                    if (GUILayout.Button("Analyze BIN & generate GPS frames")) StartGps(true);
                using (new EditorGUI.DisabledScope(project == null))
                    if (GUILayout.Button("Regenerate from cache & save project")) StartGps(false);
                if (GpsReady) EditorGUILayout.LabelField($"{gps.gpsHz:F1} Hz → {gps.fps:F3} fps • {gps.frames.Length:N0} frames", EditorStyles.miniLabel);
                else if (project != null) EditorGUILayout.HelpBox("Regenerate the timeline after changing GPS options.", MessageType.Warning);
                if (gpsOptions.autoMount && cameraMetadata?.Factory != null && (!settings.useFactoryCalibration || settings.factoryCalibration?.reverseTracks != true))
                    EditorGUILayout.HelpBox("Use X6 factory projection with reversed tracks for the calibrated IMU axes. Verify the bow before exporting.", MessageType.Warning);
                sceneExpanded = EditorGUILayout.Foldout(sceneExpanded, "Scene visualization", true);
                if (sceneExpanded) DrawSceneControls();
                framingExpanded = EditorGUILayout.Foldout(framingExpanded, "Reconstruction views", true);
                if (framingExpanded) DrawFraming();
                exportExpanded = EditorGUILayout.Foldout(exportExpanded, "Reconstruction export", true);
                if (exportExpanded) DrawDataset();
            }
            catch (Exception e) when (!(e is ExitGUIException)) { error = e.Message; }
        }
        private void DrawFraming()
        {
            if (!settings.Independent)
            {
                bool next = EditorGUILayout.Toggle("Aim on panorama", overview);
                if (next != overview) { overview = next; calibrationView = FPVideoCalibrationView.Composite; dirty = true; }
            }
            if (Overview) EditorGUILayout.HelpBox("Click in the panorama to centre the view. Turn this off to preview the exported image.", MessageType.Info);
            if (GUILayout.Button("Perspective • 16:9"))
            {
                Undo.RecordObject(this, "Set perspective view");
                settings.projection = FPVideoProjection.Perspective; settings.width = 1920; settings.height = 1080; dirty = true;
            }
            if (GpsReady && settings.lensMode != FPVideoLensMode.Both && GUILayout.Button("Aim along bow at playhead"))
            {
                Undo.RecordObject(this, "Aim along boat");
                var f = gps.frames[gps.Index(playhead)];
                var correction = settings.stabilizeMotion ? source.Motion.Correction(f.seconds, settings) : Quaternion.identity;
                settings.rotation = (Quaternion.Inverse(f.physical * correction * FPVideoVirtualCamera.Home(settings, settings.lensMode)) * f.attitude).eulerAngles;
                dirty = true;
            }
            viewName = EditorGUILayout.TextField("View name", viewName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(viewName)))
                if (GUILayout.Button("Save current view"))
                {
                    settings.Validate();
                    if (images.views.Exists(v => v.name == viewName.Trim())) throw new ArgumentException("Choose a unique view name.");
                    Undo.RecordObject(this, "Save recording view");
                    images.views.Add(FPVideoVirtualCamera.Capture(viewName.Trim(), settings));
                }
            for (int i = 0; i < images.views.Count; i++)
            {
                using var row = new EditorGUILayout.HorizontalScope();
                var view = images.views[i];
                if (GUILayout.Button(view.name + " • " + (view.lensMode == FPVideoLensMode.Composite ? view.projection.ToString() : view.lensMode.ToString())))
                {
                    Undo.RecordObject(this, "Apply recording view"); view.Apply(settings);
                    calibrationView = FPVideoCalibrationView.Composite; overview = false; dirty = true;
                }
                if (GUILayout.Button("Remove", GUILayout.Width(60)))
                { Undo.RecordObject(this, "Remove recording view"); images.views.RemoveAt(i); break; }
            }
        }
        private void DrawDataset()
        {
            var so = new SerializedObject(this); var opt = so.FindProperty("images");
            void Field(string field, string label) => EditorGUILayout.PropertyField(opt.FindPropertyRelative(field), new GUIContent(label));
            Field("target", "Target"); Field("allViews", "All saved views");
            Field("images", "Image sequence"); Field("interval", "Every N frames"); Field("first", "Skip after In");
            if (images.images)
            {
                Field("format", "File type");
                if (images.format == FPVideoImageFormat.JPEG)
                {
                    EditorGUILayout.IntSlider(opt.FindPropertyRelative("quality"), 1, 100, new GUIContent("JPEG quality"));
                    Field("exif", "Geotag EXIF");
                }
                else EditorGUILayout.HelpBox("PNG uses external pose records.", MessageType.Info);
            }
            Field("csv", "Image CSV"); Field("json", "Image JSON"); Field("poses", "Include poses"); Field("intrinsics", "Camera intrinsics");
            so.ApplyModifiedProperties();
            embedGps = EditorGUILayout.Toggle(new GUIContent("Embed GPS in MP4", "Adds a timed JSON track to the normal MP4 export."), embedGps);
            if (images.target == FPVideoTarget.Meshroom) EditorGUILayout.LabelField("All-perspective sets include CameraInit.sfm.", EditorStyles.wordWrappedMiniLabel);
            if (images.target == FPVideoTarget.GaussianSplatting)
                EditorGUILayout.HelpBox("Splat transforms always include pinhole intrinsics and poses. Use perspective views.", MessageType.Info);
            if (images.target != FPVideoTarget.Generic) EditorGUILayout.LabelField("The selected profile adds its own exchange file.", EditorStyles.wordWrappedMiniLabel);
            datasetFolder = EditorGUILayout.TextField("New dataset folder", datasetFolder);
            if (GUILayout.Button("Choose parent folder…"))
            {
                string parent = EditorUtility.OpenFolderPanel("Dataset parent folder", SourceBrowseDirectory(datasetFolder), "");
                if (!string.IsNullOrEmpty(parent)) datasetFolder = Path.Combine(parent, Path.GetFileNameWithoutExtension(source.OriginalPath) + "_Images");
            }
            if (!GpsReady) return;
            var range = FPVideoUnwrapExport.FrameRange(source.Info, exportIn, exportOut);
            long count = FPVideoImageSequenceExport.Count(range.first + images.first, range.end, images.interval);
            int streams = FPVideoLensFraming.Count(settings.lensMode);
            long pixels = (long)settings.width * settings.height * streams;
            if (images.allViews)
            {
                streams = 0; pixels = 0;
                foreach (var v in images.views)
                {
                    int copies = FPVideoLensFraming.Count(v.lensMode);
                    streams += copies; pixels += (long)v.width * v.height * copies;
                }
            }
            string estimate = images.images ? $" • {count * pixels * 3d / 1e9:F2} GB raw RGB" : " • metadata only";
            EditorGUILayout.LabelField($"{count * streams:N0} records" + estimate, EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUI.DisabledScope(Busy || count == 0 || !source.Ready.IsCompletedSuccessfully || (settings.stabilizeMotion && source.Motion?.Ready != true)))
                if (GUILayout.Button("Export reconstruction dataset", GUILayout.Height(26)))
                {
                    if (!project.Current()) throw new InvalidDataException("Recording changed. Reanalyze before export.");
                    playing = false; preview?.Pause(); error = null;
                    sequence = new FPVideoImageSequenceExport(source, settings, gps, images, exportIn, exportOut, datasetFolder);
                }
        }
        private void DrawGpsReadout()
        {
            if (!GpsReady) return;
            var f = gps.frames[gps.Index(playhead)];
            GUILayout.Label($"#{f.index}  {f.Utc}   {f.cameraLat:F7}, {f.cameraLon:F7}   {f.elevation:F2} m   fix {f.status}   {f.satellites} sats   HDOP {f.hdop:F2}", EditorStyles.wordWrappedMiniLabel);
        }
        private void DrawSceneControls()
        {
            EditorGUI.BeginChangeCheck();
            gpsScene.trajectory = EditorGUILayout.Toggle("Trajectory", gpsScene.trajectory);
            gpsScene.forward = EditorGUILayout.Toggle("Lens forward", gpsScene.forward);
            gpsScene.frustum = EditorGUILayout.Toggle("Selected view", gpsScene.frustum);
            gpsScene.follow = EditorGUILayout.Toggle("Follow boat", gpsScene.follow);
            if (EditorGUI.EndChangeCheck()) { sceneFrame = -1; SceneView.RepaintAll(); }
            using (new EditorGUI.DisabledScope(!GpsReady || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button(gpsScene.Ready ? "Select / update boat proxy" : "Create boat proxy"))
                {
                    if (!gpsScene.Ready) { Undo.RecordObject(this, "Create recording proxy"); gpsScene.Create(); }
                    sceneFrame = -1; UpdateBoat(); Selection.activeTransform = gpsScene.Root;
                }
                if (GUILayout.Button("Use selected recording root"))
                {
                    Undo.RecordObject(this, "Use recording proxy");
                    if (!gpsScene.Bind(Selection.activeTransform)) throw new ArgumentException("Select the existing EditorOnly FP_BlueBoat_Recording root.");
                    sceneFrame = -1; UpdateBoat();
                }
            }
        }
        private void UpdateBoat()
        {
            if (!GpsReady || !gpsScene.Ready || EditorApplication.isPlayingOrWillChangePlaymode ||
                (settings.stabilizeMotion && source.Motion?.Ready != true)) return;
            int index = gps.Index(playhead);
            if (index == sceneFrame && !dirty) return;
            double seconds = gps.frames[index].seconds;
            gpsScene.Move(gps, index, FPVideoVirtualCamera.View(settings, source.Motion, seconds),
                Paired ? FPVideoVirtualCamera.View(settings.ForLens(1), source.Motion, seconds) : (Quaternion?)null);
            sceneFrame = index;
        }
        private void DrawBoatScene(SceneView scene)
        {
            if (GpsReady) gpsScene.Draw(settings);
        }
        private void DrawFootprint(Rect rect)
        {
            if (settings.projection == FPVideoProjection.Equirectangular) return;
            Rect uv = CalibrationUv(imageZoom, imagePan);
            Quaternion q = Quaternion.Euler(settings.rotation);
            Vector2 Point(int i)
            {
                var v = q * FPVideoVirtualCamera.Boundary(settings, i);
                return new Vector2(.5f + Mathf.Atan2(v.x, v.z) / (2 * Mathf.PI), .5f + Mathf.Asin(Mathf.Clamp(v.y, -1, 1)) / Mathf.PI);
            }
            Vector2 Pixel(Vector2 p) => new Vector2((p.x - uv.x) * rect.width / uv.width, (uv.yMax - p.y) * rect.height / uv.height);
            GUI.BeginClip(rect);
            using (new Handles.DrawingScope(PlayheadColor))
            {
                Vector2 prev = Point(0);
                for (int i = 1; i <= 128; i++)
                {
                    var p = Point(i); var a = prev;
                    if (p.x - a.x > .5f) a.x++;
                    if (a.x - p.x > .5f) a.x--;
                    Handles.DrawLine(Pixel(a), Pixel(p), 2);
                    if (a.x != prev.x) Handles.DrawLine(Pixel(prev), Pixel(new Vector2(p.x + prev.x - a.x, p.y)), 2);
                    prev = p;
                }
            }
            GUI.EndClip();
        }
    }
}
