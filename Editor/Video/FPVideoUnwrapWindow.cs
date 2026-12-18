// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using System.IO;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Unity.Collections;
    using UnityEditor;
    using UnityEngine;

    public sealed partial class FPVideoUnwrapWindow : EditorWindow
    {
        [SerializeField] private string sourcePath = "";
        [SerializeField] private string exportPath = "";
        [SerializeField] private string exrPath = "";
        [SerializeField] private FPVideoUnwrapSettings settings = new FPVideoUnwrapSettings();
        [SerializeField] private double playhead, exportIn, exportOut, viewStart, viewEnd;
        [SerializeField] private bool includeAudio = true, lensExpanded, sourceVisible = true, colorExpanded;
        [SerializeField] private bool fastAudioTrim = true;
        [SerializeField] private string companionPath = "";
        [SerializeField] private float videoAudioGain = 1, companionAudioGain = 1;
        [SerializeField] private double companionAudioOffset;
        private FPVideoCompanionAudio companionAudio;
        private Task<FPVideoCompanionAudio> companionLoad;
        [SerializeField] private bool motionExpanded;
        [SerializeField] private float previewSplit = .5f;
        [SerializeField] private int previewMaxWidth = 2048;
        [SerializeField] private bool gpuPreview;
        [SerializeField] private FPVideoCalibrationView calibrationView;
        [SerializeField] private float overlayMix = .5f, differenceGain = 4, imageZoom = 1;
        [SerializeField] private Vector2 imagePan;
        [SerializeField] private bool calibrationGrid;
        private Vector2 parameterScroll;
        private FPVideoNativeSource source;
        private FPVideoCameraMetadata cameraMetadata;
        private string metadataNotice;
        private FPVideoUnwrapPreview preview;
        private FPVideoUnwrapRenderer renderer;
        private FPVideoUnwrapExport export;
        private Func<FPVideoUnwrapExport> nextCamera;
        private string savedCameraA;
        [SerializeField] private float overlapMargin = .01f;
        private FPVideoOverlapSampler overlapSampler;
        private FPVideoOverlapAnalysis overlapResult;
        private Texture2D overlapMap;
        private string overlapFingerprint, overlapSource, overlapFailure;
        private bool overlapReverse, overlapPending;
        private float overlapMeasuredMargin;
        private bool playing, dirty = true, loadPending, reloadRange;
        private double playStartTime, playStartOffset;
        private double nextExportRepaint;
        private string error, notice = "Choose an external LRV or MP4 file to begin.";
        private int timelineDrag; // 1 playhead, 2 In, 3 Out, 4 pan
        private double dragStart, dragViewStart, dragViewEnd;
        private Rect timelineRect;
        private bool Busy => (export != null && !export.Finished) || overlapSampler != null || gpsJob!=null || sequence!=null;
        private double Duration => source?.Info.Duration ?? 0;
        private static readonly Color PlayheadColor = new Color(1, .72f, .25f, .95f);
        private static readonly Color InColor = new Color(.25f, .75f, 1, .95f);

        [MenuItem("FuzzPhyte/Utility/Video/FP Video Unwrap", priority = FP_UtilityData.MENU_UTILITY_VIDEO + 2)]
        public static void ShowWindow()
        {
            var window = GetWindow<FPVideoUnwrapWindow>("FP Video Unwrap"); window.minSize = new Vector2(960, 620);
        }
        private void OnEnable()
        {
            minSize = new Vector2(960, 620); settings ??= new FPVideoUnwrapSettings();
            if (settings.videoBitrateMbps == 0) settings.videoBitrateMbps = 40;
            if (settings.motionSmoothingSeconds == 0) settings.motionSmoothingSeconds = .3f;
            if (previewMaxWidth != 1024 && previewMaxWidth != 2048 && previewMaxWidth != 4096 && previewMaxWidth != 8192) previewMaxWidth = 2048;
            loadPending = !string.IsNullOrEmpty(sourcePath) && File.Exists(sourcePath);
            if (!string.IsNullOrEmpty(companionPath) && File.Exists(companionPath)) LoadCompanion(companionPath);
            EditorApplication.update += Tick; Undo.undoRedoPerformed += UndoChanged;
            SceneView.duringSceneGui += DrawBoatScene;
        }
        private void OnDisable()
        {
            EditorApplication.update -= Tick; Undo.undoRedoPerformed -= UndoChanged;
            SceneView.duringSceneGui -= DrawBoatScene;
            nextCamera = null; export?.Dispose(); export = null; ReleaseSource();
            companionAudio = null; companionLoad = null;
        }
        private void UndoChanged()
        {
            if (gps!=null && JsonUtility.ToJson(gpsOptions)!=JsonUtility.ToJson(gps.options)) gps=null;
            dirty = true; playing = false; Repaint();
        }
        private void ReleaseSource()
        {
            ReleaseGps();
            overlapSampler?.Dispose(); overlapSampler=null; overlapResult=null; overlapPending=false; overlapFailure=null;
            if(overlapMap!=null)DestroyImmediate(overlapMap); overlapMap=null;
            cameraMetadata = null; metadataNotice = null;
            playing = false; preview?.Dispose(); preview = null; ReleaseRenderers(); source?.Dispose(); source = null;
        }
        private void LoadSource()
        {
            ReleaseSource(); error = null;
            try
            {
                if (!FPVideoNativeDecoder.Available) throw new NotSupportedException("Native Editor decoder unavailable in this Unity version.");
                source = new FPVideoNativeSource(sourcePath);
                if (string.Equals(Path.GetExtension(sourcePath), ".insv", StringComparison.OrdinalIgnoreCase))
                {
                    try { cameraMetadata = FPVideoCameraMetadata.Read(source.OriginalPath); }
                    catch (Exception e) when (e is IOException || e is ArgumentException || e is OverflowException) { metadataNotice = "Factory metadata unavailable: " + e.Message; }
                }
                if (settings.useFactoryCalibration && (cameraMetadata?.Factory == null || settings.factoryCalibration?.fingerprint != cameraMetadata.Factory.fingerprint))
                    settings.useFactoryCalibration = false;
                if (!settings.useFactoryCalibration || !FPVideoImuMotion.Supported(cameraMetadata)) settings.stabilizeMotion = false;
                if (settings.stabilizeMotion) source.LoadMotion(cameraMetadata);
                if (reloadRange || exportOut <= 0 || exportOut > Duration) { exportIn = playhead = viewStart = 0; exportOut = viewEnd = Duration; }
                reloadRange = false; dirty = true; notice = "Preparing native source…";
                try { RestoreGps(); } catch (Exception e) { error=e.Message; }
            }
            catch (Exception e) { error = e.Message; ReleaseSource(); }
        }
        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            try
            {
                if (companionLoad != null && companionLoad.IsCompleted)
                {
                    var completed = companionLoad; companionLoad = null;
                    try { companionAudio = completed.GetAwaiter().GetResult(); notice = "Companion WAV loaded."; }
                    catch (Exception e) { companionAudio = null; error = "Companion WAV: " + e.Message; }
                    Repaint();
                }
                if (loadPending && !Busy) { loadPending = false; LoadSource(); }
                if (overlapPending && !Busy)
                {
                    overlapPending=false; overlapFailure=null;
                    try
                    {
                        var calibration=settings.factoryCalibration;
                        if(calibration==null || cameraMetadata?.Factory==null || calibration.fingerprint!=cameraMetadata.Factory.fingerprint)
                            throw new InvalidOperationException("Load this recording's embedded factory calibration first.");
                        overlapSampler=new FPVideoOverlapSampler(source,calibration,overlapMargin);
                        overlapFingerprint=calibration.fingerprint;overlapReverse=calibration.reverseTracks;overlapSource=source.OriginalPath;overlapMeasuredMargin=overlapMargin;
                        playing=false;preview?.Pause();
                    }
                    catch(Exception e) { overlapFailure=e.Message; }
                }
                if(overlapSampler!=null)
                {
                    try
                    {
                        overlapSampler.Tick();
                        if(overlapSampler.Finished)
                        {
                            overlapResult=overlapSampler.Result;
                            if(overlapMap!=null)DestroyImmediate(overlapMap);
                            overlapMap=new Texture2D(FPVideoOverlapAnalysis.MapWidth,FPVideoOverlapAnalysis.MapHeight,TextureFormat.RGBA32,false) { hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point };
                            overlapMap.SetPixels32(overlapResult.Map);overlapMap.Apply(false,false);
                            overlapSampler.Dispose();overlapSampler=null;notice="Overlap estimate complete.";
                        }
                        else notice=$"Analyzing lens boundaries • {overlapSampler.Samples}/3 frames";
                    }
                    catch(Exception e) { overlapSampler.Dispose();overlapSampler=null;overlapResult=null;overlapFailure=e.Message; }
                    Repaint();return;
                }
                if (source?.Motion != null && !source.Motion.Ready && source.Motion.Error == null) { source.Motion.Update(); Repaint(); }
                if (TickGpsJobs()) return;
                if (Busy)
                {
                    export.Tick();
                    if (export.Finished)
                    {
                        var next = nextCamera;
                        nextCamera = null;
                        if (!export.Succeeded) error = export.Error;
                        else if (next != null)
                        {
                            savedCameraA = export.OutputPath;
                            export.Dispose(); export = null;
                            export = next();
                            notice = "Saved Camera A. Exporting Camera B…";
                            Repaint(); return;
                        }
                        else
                        {
                            notice = savedCameraA == null ? "Saved " + export.OutputPath + " • SHA-256 " + export.Hash
                                : "Saved " + savedCameraA + " and " + export.OutputPath;
                            AssetDatabase.Refresh();
                        }
                    }
                    if (export.Finished || now >= nextExportRepaint)
                    { if (!export.Finished) notice = export.Status; nextExportRepaint = now + .1; Repaint(); }
                    return;
                }
                if (source == null) return;
                if (settings.stabilizeMotion && source.Motion?.Error != null) { settings.stabilizeMotion = false; error = source.Motion.Error; dirty = true; }
                if (settings.stabilizeMotion && source.Motion?.Ready != true) { notice = source.Motion?.Status ?? "Load IMU motion before stabilizing."; Repaint(); return; }
                if (!source.Ready.IsCompleted) { notice = $"Staging temporary MP4 copy… {source.Progress:P0}"; Repaint(); return; }
                source.Ready.GetAwaiter().GetResult();
                if (preview == null) { preview = new FPVideoUnwrapPreview(source,previewMaxWidth,gpuPreview); renderer = new FPVideoUnwrapRenderer(); notice = "Ready • native Editor decode"; }
                bool wasPlaying = playing;
                if (playing && preview.UsesGpu && preview.Texture == null) { playStartOffset=playhead;playStartTime=now; }
                if (playing) { playhead = Math.Min(exportOut, playStartOffset + now - playStartTime); if (playhead >= exportOut) playing = false; }
                bool changed;
                try
                {
                    changed = preview.Request(Math.Min(playhead, Math.Max(0, Duration - 1 / source.Info.FrameRate)), now, timelineDrag != 0, wasPlaying);
                }
                catch (TimeoutException e) when (preview.UsesGpu)
                {
                    // A failed native seek cannot recover by polling the same players again.
                    preview.Dispose(); preview = null; gpuPreview = false; playing = false;
                    dirty = true; error = null;
                    preview = new FPVideoUnwrapPreview(source, previewMaxWidth);
                    notice = "GPU preview timed out; switched to CPU preview at the current playhead. " + e.Message;
                    Repaint(); return;
                }
                if (changed) dirty = true;
                if (changed && preview.UsesGpu && wasPlaying)
                { playhead=Math.Min(exportOut,preview.PresentedSeconds);playStartOffset=playhead;playStartTime=now; }
                UpdateBoat();
                bool rendered = dirty && preview.Texture != null;
                if (rendered)
                {
                    settings.Validate(); int width = Math.Min(Math.Min(4096, (int)(1024 * (settings.Independent ? 1 : imageZoom))), settings.width); int height = Math.Max(1, (int)Math.Round((double)width * settings.height / settings.width));
                    if (!Paired && secondRenderer != null) { secondRenderer.Dispose(); secondRenderer = null; }
                    if (settings.Independent) RenderLensPreview(width, height);
                    else
                    {
                        renderer.SetMotion(source.Motion);
                        var displayed = settings;
                        if (Overview)
                        {
                            displayed=settings.Snapshot(); displayed.projection=FPVideoProjection.Equirectangular;
                            displayed.rotation=Vector3.zero; displayed.width=width; displayed.height=height=width/2;
                        }
                        renderer.Render(preview.Texture, displayed, width, height,
                            settings.sourceProjection == FPVideoSourceProjection.DualFisheye ? calibrationView : FPVideoCalibrationView.Composite, overlayMix, differenceGain,
                            preview.PresentedSeconds,1 / source.Info.FrameRate);
                    }
                    dirty = false;
                }
                if (changed || rendered || playing || dirty || timelineDrag != 0) Repaint();
            }
            catch (Exception e) { error = e.Message; playing = false; loadPending = false; Repaint(); }
        }
        private void OnGUI()
        {
            HandleShortcuts();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(352), GUILayout.ExpandHeight(true)))
                {
                    parameterScroll = EditorGUILayout.BeginScrollView(parameterScroll);
                    DrawParameters(); EditorGUILayout.EndScrollView(); DrawActions();
                }
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandHeight(true)))
                {
                    DrawTransport(); DrawCalibrationToolbar(); DrawPreviews(); DrawTimeline(); DrawStatus();
                }
            }
            HandleDrop(new Rect(0, 0, position.width, position.height));
        }
        internal static string SourceBrowseDirectory(string path)
        {
            // Unity's Mono Path.GetDirectoryName throws for empty or malformed input.
            if (string.IsNullOrWhiteSpace(path)) return "";
            try
            {
                if (Directory.Exists(path)) return path;
                string directory = Path.GetDirectoryName(path);
                return Directory.Exists(directory) ? directory : "";
            }
            catch (ArgumentException) { return ""; }
            catch (NotSupportedException) { return ""; }
            catch (PathTooLongException) { return ""; }
        }
        private void DrawParameters()
        {
            GUILayout.Label("Source", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(Busy))
            {
                sourcePath = EditorGUILayout.TextField("File", sourcePath);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Browse…"))
                    {
                        string selected = EditorUtility.OpenFilePanel("Open 360 video", SourceBrowseDirectory(sourcePath), "");
                        if (!string.IsNullOrEmpty(selected)) { sourcePath = selected; reloadRange = loadPending = true; }
                    }
                    if (GUILayout.Button("Load / Reload")) { reloadRange = loadPending = true; }
                }
            }
            if (source != null)
            {
                EditorGUILayout.LabelField(Path.GetFileName(source.OriginalPath), EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField($"{source.Info.Width} × {source.Info.Height} • {source.Info.FrameRate:F3} fps • {Duration:F2} s", EditorStyles.miniLabel);
                if (!source.Info.HasAudio) EditorGUILayout.LabelField("No audio track", EditorStyles.miniLabel);
                for (int i = 0; i < source.Info.AudioTracks.Count; i++)
                {
                    var track = source.Info.AudioTracks[i];
                    EditorGUILayout.LabelField($"Audio track {i + 1}: {track.Channels} ch / {track.SampleRate} Hz", EditorStyles.miniLabel);
                }
                using (new EditorGUI.DisabledScope(Busy || !source.Info.HasAudio || !source.Ready.IsCompletedSuccessfully))
                    if (GUILayout.Button("Export audio channels as WAV…")) ExportAudioChannels();
                if (source.SecondDecodePath != null) EditorGUILayout.LabelField($"Two native lens tracks • {source.Info.Width/2} × {source.Info.Height} each",EditorStyles.miniLabel);
            }
            EditorGUI.BeginChangeCheck();
            int nextPreviewWidth=EditorGUILayout.IntPopup(new GUIContent("Preview detail","Decode a smaller preview to reduce CPU conversion and GPU upload cost. Full source restores native pixels. Export always decodes full resolution."),
                previewMaxWidth,new[]{new GUIContent("1024 — fastest"),new GUIContent("2048 — balanced"),new GUIContent("4096 — detailed"),new GUIContent("Full source")},new[]{1024,2048,4096,8192});
            bool nextGpu=EditorGUILayout.Toggle(new GUIContent("GPU texture preview","Experimental Unity VideoPlayer backend. Frames stay in render textures; no managed pixel upload/readback. Native hardware-decoder selection depends on Unity, OS and driver. Export retains the exact Editor decoder."),gpuPreview);
            if (EditorGUI.EndChangeCheck())
            {
                previewMaxWidth=nextPreviewWidth;gpuPreview=nextGpu;playing=false;preview?.Dispose();preview=null;ReleaseRenderers();dirty=true;
            }
            if (gpuPreview) EditorGUILayout.HelpBox("Experimental native GPU textures with matched lens frames and asynchronous seeking. Queues Editor player-loop updates. Export uses the existing full-resolution decoder. Turn this off to return to CPU preview.",MessageType.Info);
            EditorGUILayout.Space(6); GUILayout.Label("Projection", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(Busy))
            {
                var serialized = new SerializedObject(this); serialized.Update();
                var data = serialized.FindProperty("settings");
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(data.FindPropertyRelative("sourceProjection"), new GUIContent("Source layout"));
                if (data.FindPropertyRelative("sourceProjection").enumValueIndex != (int)FPVideoSourceProjection.DualFisheye) data.FindPropertyRelative("useFactoryCalibration").boolValue = false;
                bool independent = DrawLensSelector(data);
                if (!independent) EditorGUILayout.PropertyField(data.FindPropertyRelative("projection"), new GUIContent("Output view"));
                EditorGUILayout.PropertyField(data.FindPropertyRelative("width")); EditorGUILayout.PropertyField(data.FindPropertyRelative("height"));
                EditorGUILayout.PropertyField(data.FindPropertyRelative("videoBitrateMbps"), new GUIContent("Export bitrate (Mbps)"));
                if (!independent)
                {
                    if ((FPVideoProjection)data.FindPropertyRelative("projection").enumValueIndex == FPVideoProjection.Perspective ||
                        (FPVideoProjection)data.FindPropertyRelative("projection").enumValueIndex == FPVideoProjection.EquirectangularCrop)
                        EditorGUILayout.PropertyField(data.FindPropertyRelative("horizontalFov"), new GUIContent("Horizontal FOV"));
                    if ((FPVideoProjection)data.FindPropertyRelative("projection").enumValueIndex == FPVideoProjection.Cylindrical)
                        EditorGUILayout.PropertyField(data.FindPropertyRelative("verticalFov"), new GUIContent("Vertical FOV"));
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("rotation"), new GUIContent("View rotation"));
                }
                EditorGUILayout.PropertyField(data.FindPropertyRelative("flipX")); EditorGUILayout.PropertyField(data.FindPropertyRelative("flipY"));
                colorExpanded = EditorGUILayout.Foldout(colorExpanded,"Color tuning",true);
                if (colorExpanded)
                {
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("colorTuning"),new GUIContent("Apply color tuning"));
                    using (new EditorGUI.DisabledScope(!data.FindPropertyRelative("colorTuning").boolValue))
                    {
                        EditorGUILayout.Slider(data.FindPropertyRelative("colorExposure"),-4,4,new GUIContent("Exposure (stops)"));
                        EditorGUILayout.Slider(data.FindPropertyRelative("colorContrast"),0,2,new GUIContent("Contrast"));
                        EditorGUILayout.Slider(data.FindPropertyRelative("colorSaturation"),0,2,new GUIContent("Saturation"));
                        EditorGUILayout.Slider(data.FindPropertyRelative("colorTemperature"),-1,1,new GUIContent("Temperature","Relative cool/warm RGB balance, not measured Kelvin."));
                        EditorGUILayout.Slider(data.FindPropertyRelative("colorTint"),-1,1,new GUIContent("Tint","Relative green/magenta RGB balance."));
                        var curve=data.FindPropertyRelative("colorCurve");
                        curve.enumValueIndex=EditorGUILayout.Popup("Tone curve",curve.enumValueIndex,
                            new[]{"Neutral","Soft film","Flat Log113 (creative)","Custom gamma","Vivid","Shadow detail","Vivid + shadow detail"});
                        if (curve.enumValueIndex != 0)
                        {
                            EditorGUILayout.Slider(data.FindPropertyRelative("colorCurveStrength"),0,1,new GUIContent("Curve strength"));
                            if (curve.enumValueIndex == (int)FPVideoToneCurve.CustomGamma)
                                EditorGUILayout.Slider(data.FindPropertyRelative("colorGamma"),.5f,2.5f,new GUIContent("Midtone gamma","1 is neutral; above 1 lifts midtones, below 1 darkens them."));
                            EditorGUILayout.HelpBox("Creative output look only. Flat Log113 uses the documented log-base-113 equation; it does not decode Protune/CineStyle or add captured dynamic range.",MessageType.Info);
                            if (curve.enumValueIndex >= (int)FPVideoToneCurve.ShadowDetail)
                                EditorGUILayout.HelpBox("Brightens existing shadow detail while largely retaining highlights and black. It can reveal noise; clipped shadow information cannot be recovered.",MessageType.Info);
                        }
                        if (GUILayout.Button("Reset color tuning"))
                        {
                            data.FindPropertyRelative("colorExposure").floatValue = 0;
                            data.FindPropertyRelative("colorTemperature").floatValue = 0;
                            data.FindPropertyRelative("colorTint").floatValue = 0;
                            data.FindPropertyRelative("colorContrast").floatValue = 1;
                            data.FindPropertyRelative("colorSaturation").floatValue = 1;
                            curve.enumValueIndex = 0;
                            data.FindPropertyRelative("colorCurveStrength").floatValue = 1;
                            data.FindPropertyRelative("colorGamma").floatValue = 1;
                            GUI.changed = true;
                        }
                    }
                    EditorGUILayout.HelpBox("Applied to the framed preview and export. Source and calibration diagnostics stay ungraded. SDR output; no automatic camera Log/HDR conversion. Lens calibration files preserve your current color tuning.",MessageType.Info);
                }
                lensExpanded = EditorGUILayout.Foldout(lensExpanded, "Lens calibration", true);
                if (lensExpanded && settings.sourceProjection == FPVideoSourceProjection.DualFisheye)
                {
                    DrawFactoryCalibration(serialized, data);
                    bool factoryActive = data.FindPropertyRelative("useFactoryCalibration").boolValue;
                    using (new EditorGUI.DisabledScope(factoryActive))
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("calibrationName"), new GUIContent(factoryActive ? "Manual calibration name" : "Calibration name"));
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("lensFov"), new GUIContent(factoryActive ? "Coverage full FOV (°)" : "A / shared full FOV"));
                    if (!independent) EditorGUILayout.PropertyField(data.FindPropertyRelative("blendDegrees"), new GUIContent("Legacy edge feather (°)"));
                    using (new EditorGUI.DisabledScope(factoryActive))
                    {
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("leftCenter"), new GUIContent("Lens A center")); EditorGUILayout.PropertyField(data.FindPropertyRelative("rightCenter"), new GUIContent("Lens B center"));
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("lensRadius"), new GUIContent("A / shared radius"));
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("leftRotation"), new GUIContent("Lens A rotation")); EditorGUILayout.PropertyField(data.FindPropertyRelative("rightRotation"), new GUIContent("Lens B rotation"));
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("independentRightLens"), new GUIContent("Independent lens B"));
                    if (data.FindPropertyRelative("independentRightLens").boolValue)
                    {
                        EditorGUILayout.PropertyField(data.FindPropertyRelative("rightLensFov"), new GUIContent("Lens B full FOV"));
                        EditorGUILayout.PropertyField(data.FindPropertyRelative("rightLensRadius"), new GUIContent("Lens B radius"));
                    }
                    }
                    if (!independent)
                    {
                        EditorGUILayout.Space(4); GUILayout.Label("Seam placement", EditorStyles.boldLabel);
                        EditorGUILayout.PropertyField(data.FindPropertyRelative("useDirectionalSeam"), new GUIContent("Directional seam"));
                        if (data.FindPropertyRelative("useDirectionalSeam").boolValue)
                        {
                            EditorGUILayout.Slider(data.FindPropertyRelative("seamYaw"), -180, 180, new GUIContent("Seam yaw (°)"));
                            EditorGUILayout.Slider(data.FindPropertyRelative("seamWidth"), 0, 60, new GUIContent("Blend width (°)"));
                        }
                        EditorGUILayout.HelpBox("Freeze a frame. Compare Lens A/B, then use Overlap Overlay or Difference to align stationary features. Directional seam controls mixing, not geometry. Close objects can retain parallax after alignment.", MessageType.Info);
                        EditorGUILayout.Space(4); GUILayout.Label("GPU seam flow (experimental)", EditorStyles.boldLabel);
                        using (new EditorGUI.DisabledScope(!FPVideoFarneback.Supported && !data.FindPropertyRelative("opticalFlow").boolValue))
                            EditorGUILayout.PropertyField(data.FindPropertyRelative("opticalFlow"), new GUIContent("Farnebäck correction"));
                        if (data.FindPropertyRelative("opticalFlow").boolValue)
                        {
                            data.FindPropertyRelative("useDirectionalSeam").boolValue = true;
                            var resolution = data.FindPropertyRelative("flowResolution");
                            resolution.intValue = EditorGUILayout.IntPopup("Flow resolution", resolution.intValue, new[] {"128", "256", "512", "1024"}, new[] {128,256,512,1024});
                            EditorGUILayout.IntSlider(data.FindPropertyRelative("flowIterations"),1,8,new GUIContent("Iterations"));
                            EditorGUILayout.Slider(data.FindPropertyRelative("flowMaxWarpDegrees"),.1f,10,new GUIContent("Max warp (°)"));
                            EditorGUILayout.Slider(data.FindPropertyRelative("flowStrength"),0,1,new GUIContent("Warp strength"));
                            EditorGUILayout.Slider(data.FindPropertyRelative("flowMinConfidence"),.05f,.95f,new GUIContent("Min confidence"));
                            EditorGUILayout.PropertyField(data.FindPropertyRelative("flowTemporalSmoothing"),new GUIContent("Temporal smoothing"));
                            if (data.FindPropertyRelative("flowTemporalSmoothing").boolValue)
                            {
                                EditorGUILayout.Slider(data.FindPropertyRelative("flowSmoothingSeconds"),.01f,.5f,new GUIContent("Response time (s)","Higher values steady the seam but increase lag. Start at 0.08 seconds."));
                                EditorGUILayout.Slider(data.FindPropertyRelative("flowTemporalRejectDegrees"),.1f,5,new GUIContent("Motion reset (°)","Reject history when vectors disagree by this angle. Lower values follow motion sooner."));
                            }
                            EditorGUILayout.HelpBox("Reference A stays fixed; uncertain matches retain the ordinary seam blend. Temporal smoothing filters reliable vectors on consecutive frames, resets on seeks and calibration changes, and rejects changing imagery. It can lag moving edges. Inspect a short moving export before a full clip.",MessageType.Warning);
                        }
                        if (!FPVideoFarneback.Supported) EditorGUILayout.HelpBox("This graphics device does not support float32 compute flow. Ordinary stitching remains available.",MessageType.Info);
                    }
                }
                DrawMotionControls(data);
                if (EditorGUI.EndChangeCheck()) { serialized.ApplyModifiedProperties(); dirty = true; error = null; playing = false; preview?.Pause(); if (!settings.useFactoryCalibration || settings.factoryCalibration?.reverseTracks != true) settings.stabilizeMotion = false; if (settings.sourceProjection != FPVideoSourceProjection.DualFisheye) { calibrationView = FPVideoCalibrationView.Composite; settings.opticalFlow = false; settings.stabilizeMotion = false; } }
                else serialized.ApplyModifiedProperties();
                DrawGps();
                if (lensExpanded && settings.sourceProjection == FPVideoSourceProjection.DualFisheye)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Save calibration…")) SaveCalibration();
                        if (GUILayout.Button("Load calibration…")) LoadCalibration();
                    }
                }
                EditorGUILayout.Space(6); GUILayout.Label("Export range", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                double nextIn = EditorGUILayout.DoubleField("In (seconds)", exportIn), nextOut = EditorGUILayout.DoubleField("Out (exclusive)", exportOut);
                if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(this, "Change video export range"); exportIn = nextIn; exportOut = nextOut; error = null; }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("In at playhead")) SetBookend(true);
                    if (GUILayout.Button("Out at playhead")) SetBookend(false);
                }
                if (GUILayout.Button("Full source range")) { Undo.RecordObject(this, "Reset video range"); exportIn = 0; exportOut = Duration; }
                includeAudio = EditorGUILayout.Toggle("Preserve audio", includeAudio);
                using (new EditorGUI.DisabledScope(!includeAudio))
                {
                    EditorGUILayout.Space(4); GUILayout.Label("Audio mix", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(companionPath) ? "No companion WAV" : Path.GetFileName(companionPath), EditorStyles.wordWrappedMiniLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Import companion WAV…"))
                        {
                            string selected = EditorUtility.OpenFilePanel("Import companion audio", SourceBrowseDirectory(sourcePath), "wav");
                            if (!string.IsNullOrEmpty(selected)) { Undo.RecordObject(this, "Import companion audio"); companionPath = selected; LoadCompanion(selected); }
                        }
                        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(companionPath)))
                            if (GUILayout.Button("Clear", GUILayout.Width(50))) { companionPath = ""; companionAudio = null; companionLoad = null; }
                    }
                    if (companionLoad != null) EditorGUILayout.LabelField("Loading companion WAV…", EditorStyles.miniLabel);
                    if (companionAudio != null) EditorGUILayout.LabelField($"{companionAudio.Channels} ch • {companionAudio.SampleRate} Hz • {companionAudio.Duration:F2} s", EditorStyles.miniLabel);
                    EditorGUI.BeginChangeCheck();
                    float vg = EditorGUILayout.Slider(new GUIContent("Video audio gain", "Linear gain; 1 is unchanged."), videoAudioGain, 0, 4);
                    float cg = EditorGUILayout.Slider(new GUIContent("Companion gain", "Linear gain; 1 is unchanged."), companionAudioGain, 0, 4);
                    double offset = EditorGUILayout.DoubleField(new GUIContent("WAV start offset (s)", "Positive values start the companion audio later on the video timeline."), companionAudioOffset);
                    if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(this, "Change audio mix"); videoAudioGain = vg; companionAudioGain = cg; companionAudioOffset = offset; }
                    EditorGUILayout.HelpBox("Mix is applied to MP4 export. Preview is muted; align and audition externally until audio preview is available. Mixed peaks are clipped to ±1.", MessageType.Info);
                    EditorGUI.BeginChangeCheck();
                    bool nextFastAudio = EditorGUILayout.Toggle(new GUIContent("Fast audio trim", "Seek near In and decode five seconds of audio preroll on qualified Windows Unity 6000.6 / 48 kHz sources. Disable to decode audio from the recording start."), fastAudioTrim);
                    if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(this, "Change audio trimming"); fastAudioTrim = nextFastAudio; }
                }
                EditorGUILayout.LabelField($"Video budget ~{FPVideoLensFraming.Count(settings.lensMode) * settings.videoBitrateMbps * Math.Max(0, exportOut - exportIn) / 8000:F2} GB (actual varies)", EditorStyles.miniLabel);
            }
            EditorGUILayout.HelpBox("Geometric lens calibration is required. Seam flow and IMU stabilization are experimental and opt-in. Spherical MP4 tags are not injected.", MessageType.Info);
            if (source != null && !source.Info.CanExportTiming) EditorGUILayout.HelpBox("Unsupported variable frame timing detected. Video export is disabled.", MessageType.Warning);
            else if (source != null && source.Info.MissingFrameIndex >= 0) EditorGUILayout.HelpBox($"A one-frame timing gap at {source.Info.MissingFrameIndex / source.Info.FrameRate:F3} s will be filled by repeating the preceding frame, preserving audio timing.", MessageType.Info);
        }
        private void LoadCompanion(string path)
        {
            companionAudio = null; error = null;
            companionLoad = Task.Run(() => FPVideoCompanionAudio.Read(path));
        }
        private void ExportAudioChannels()
        {
            string folder = EditorUtility.OpenFolderPanel("Export audio channels", SourceBrowseDirectory(source.OriginalPath), "");
            if (string.IsNullOrEmpty(folder)) return;
            ExportAudioChannels(folder);
        }
        private void ExportAudioChannels(string folder)
        {
            var temporary = new List<string>(); var destinations = new List<string>(); var published = new List<string>();
            try
            {
                string name = Path.GetFileNameWithoutExtension(source.OriginalPath);
                for (int t = 0; t < source.Info.AudioTracks.Count; t++)
                {
                    var track = source.Info.AudioTracks[t];
                    if (track.Channels < 1 || track.Channels > 8 || track.SampleRate <= 0) throw new NotSupportedException("Unsupported audio channel layout or sample rate.");
                    for (int c = 0; c < track.Channels; c++)
                    {
                        string path = Path.Combine(folder, $"{name}_track{t + 1}_channel{c + 1}.wav");
                        if (File.Exists(path)) throw new IOException("Audio output already exists: " + path);
                        destinations.Add(path); temporary.Add(path + "." + Guid.NewGuid().ToString("N") + ".partial");
                    }
                }
                int offset = 0;
                for (int t = 0; t < source.Info.AudioTracks.Count; t++)
                {
                    var track = source.Info.AudioTracks[t]; var writers = new List<BinaryWriter>();
                    var buffer = new NativeArray<float>(8192 * track.Channels, Allocator.Persistent);
                    var pump = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                    try
                    {
                        for (int c = 0; c < track.Channels; c++) { var writer = new BinaryWriter(new FileStream(temporary[offset + c], FileMode.CreateNew)); writers.Add(writer); writer.Write(new byte[44]); }
                        using (var decoder = new FPVideoNativeDecoder(source.DecodePath, resizeFrames: false))
                        {
                            bool eof = false; long frames = 0;
                            while (true)
                            {
                                int count = decoder.ReadAudio(buffer, checked((ushort)t));
                                if (count < 0 || count > buffer.Length || count % track.Channels != 0) throw new InvalidDataException("Native decoder returned an invalid audio block.");
                                if (count == 0)
                                {
                                    if (eof) break;
                                    eof = !decoder.Read(pump, out _);
                                    if (EditorUtility.DisplayCancelableProgressBar("Exporting audio", $"Track {t + 1} of {source.Info.AudioTracks.Count}", (float)Math.Min(1, frames / (track.SampleRate * Math.Max(.001, Duration))))) throw new OperationCanceledException();
                                    continue;
                                }
                                for (int i = 0; i < count; i += track.Channels)
                                    for (int c = 0; c < track.Channels; c++) writers[c].Write((short)Math.Round(Math.Max(-1, Math.Min(1, buffer[i + c])) * 32767));
                                frames += count / track.Channels;
                                if (frames > (uint.MaxValue - 36L) / 2) throw new NotSupportedException("Audio exceeds the WAV size limit.");
                            }
                            if (frames == 0) throw new InvalidDataException("The native decoder returned no audio for track " + (t + 1) + ".");
                            foreach (var writer in writers)
                            {
                                writer.BaseStream.Position = 0; writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write((uint)(36 + frames * 2));
                                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                                writer.Write(track.SampleRate); writer.Write(track.SampleRate * 2); writer.Write((short)2); writer.Write((short)16);
                                writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write((uint)(frames * 2));
                            }
                        }
                    }
                    finally { foreach (var writer in writers) writer.Dispose(); buffer.Dispose(); DestroyImmediate(pump); }
                    offset += track.Channels;
                }
                for (int i = 0; i < temporary.Count; i++) { File.Move(temporary[i], destinations[i]); published.Add(destinations[i]); }
                error = null; notice = $"Exported {destinations.Count} mono WAV files to {folder}";
            }
            catch (Exception e)
            {
                foreach (string path in published) if (File.Exists(path)) File.Delete(path);
                if (e is OperationCanceledException) notice = "Audio export cancelled."; else error = e.Message;
            }
            finally { foreach (string path in temporary) if (File.Exists(path)) File.Delete(path); EditorUtility.ClearProgressBar(); }
        }
        private void DrawFactoryCalibration(SerializedObject serialized, SerializedProperty data)
        {
            if (cameraMetadata != null)
            {
                EditorGUILayout.LabelField(cameraMetadata.Camera + " • gamma " + cameraMetadata.Gamma, EditorStyles.miniLabel);
                EditorGUILayout.LabelField(cameraMetadata.HasImu ? "IMU data present" : "No IMU record identified", EditorStyles.miniLabel);
            }
            if (metadataNotice != null) EditorGUILayout.HelpBox(metadataNotice, MessageType.Info);
            if (cameraMetadata?.Factory != null && source?.SecondDecodePath != null)
            {
                var factory = cameraMetadata.Factory;
                var a = factory.lenses[0].values; var b = factory.lenses[1].values;
                double baseline = Math.Sqrt(Math.Pow(a[8] - b[8], 2) + Math.Pow(a[9] - b[9], 2) + Math.Pow(a[10] - b[10], 2));
                EditorGUILayout.LabelField($"Factory v6 • 2 measured lenses • baseline {baseline * 1000:F1} mm", EditorStyles.miniLabel);
                if (GUILayout.Button("Load embedded factory calibration"))
                {
                    serialized.ApplyModifiedProperties(); Undo.RecordObject(this, "Load X6 factory calibration");
                    settings.factoryCalibration = factory.Snapshot(); settings.useFactoryCalibration = true;
                    playing = false; preview?.Pause(); renderer?.ResetTemporal(); dirty = true; error = null;
                    serialized.Update();
                }
            }
            if (settings.factoryCalibration != null && settings.factoryCalibration.packedFlags != 0)
            {
                EditorGUILayout.PropertyField(data.FindPropertyRelative("useFactoryCalibration"), new GUIContent("Factory projection", "Experimental X6 v6 geometry. Turn off to compare with your unchanged manual calibration."));
                if (data.FindPropertyRelative("useFactoryCalibration").boolValue)
                {
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("factoryCalibration").FindPropertyRelative("reverseTracks"), new GUIContent("Reverse lens/track order", "The X6 declares reversed tracks. Override only after comparing the two hemispheres."));
                    EditorGUILayout.HelpBox("Experimental factory geometry at infinity. FOV limits coverage; manual centers, radii and rotations are bypassed. Seam and grade controls remain active. Lens translation is not applied; nearby objects can retain parallax.", MessageType.Info);
                }
            }
            DrawOverlapAnalysis();
        }
        private void DrawOverlapAnalysis()
        {
            EditorGUILayout.Space(4);GUILayout.Label("Recording overlap estimate",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();float margin=EditorGUILayout.Slider(new GUIContent("Boundary safety (% width)","Remove this margin from the detected lens radius. One percent is about 30 pixels on a 3008-pixel source."),overlapMargin*100,0,5)/100;
            if(EditorGUI.EndChangeCheck()) { Undo.RecordObject(this,"Change overlap boundary margin");overlapMargin=margin; }
            bool ready=source!=null && source.SecondDecodePath!=null && source.Ready.IsCompletedSuccessfully && settings.factoryCalibration!=null && cameraMetadata?.Factory!=null && settings.factoryCalibration.fingerprint==cameraMetadata.Factory.fingerprint;
            using(new EditorGUI.DisabledScope(Busy || !ready))
                if(GUILayout.Button("Analyze recording overlap")) { overlapPending=true;overlapResult=null;overlapFailure=null; }
            if(overlapFailure!=null)EditorGUILayout.HelpBox(overlapFailure,MessageType.Warning);
            bool stale=overlapResult!=null && (source?.OriginalPath!=overlapSource || settings.factoryCalibration?.fingerprint!=overlapFingerprint || settings.factoryCalibration?.reverseTracks!=overlapReverse || !Mathf.Approximately(overlapMargin,overlapMeasuredMargin));
            if(stale)EditorGUILayout.HelpBox("Settings changed; analyze again to update this estimate.",MessageType.Warning);
            if(overlapResult==null)return;
            for(int i=0;i<2;i++)
            {
                var b=overlapResult.Boundaries[i];
                EditorGUILayout.LabelField($"Lens {i+1}: radius {b.Radius*100:F2}% • edge fit {b.Residual*100:F2}% • {b.Evidence} rays",EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField($"  Boundary-based FOV: {overlapResult.MinimumFov[i]:F1}–{overlapResult.MaximumFov[i]:F1}° by direction",EditorStyles.miniLabel);
            }
            string bands=overlapResult.EquatorialBands.Count==0 ? "none" : string.Join("° / ",overlapResult.EquatorialBands)+"°";
            EditorGUILayout.LabelField("Equatorial overlap bands: "+bands,EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField($"Both lenses: {overlapResult.OverlapPercent:F1}% of sphere • neither: {overlapResult.MissingPercent:F1}%",EditorStyles.wordWrappedMiniLabel);
            if(overlapMap!=null) { Rect r=GUILayoutUtility.GetAspectRect(2f,GUILayout.ExpandWidth(true));GUI.DrawTexture(r,overlapMap,ScaleMode.StretchToFill,false); }
            EditorGUILayout.LabelField("Cyan: lens 1 • magenta: lens 2 • white: both • black: neither",EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.HelpBox("Exploratory estimate from 3 decoded frames, fitted circular image boundaries and factory projection at infinity. Dark scenes, occlusion, lens guards and image-edge artifacts can bias the result. This is not the camera's proprietary mask or a measured stitching-quality limit. FOV/export settings are unchanged.",MessageType.Info);
        }
        private void DrawMotionControls(SerializedProperty data)
        {
            motionExpanded = EditorGUILayout.Foldout(motionExpanded, "IMU stabilization (experimental)", true);
            if (!motionExpanded) return;
            bool supported = FPVideoImuMotion.Supported(cameraMetadata);
            if (!supported) { EditorGUILayout.HelpBox("Requires an X6 raw-IMU recording with factory calibration, sensor ranges and timing metadata.", MessageType.Info); return; }
            if (source.Motion == null && GUILayout.Button("Load IMU motion")) source.LoadMotion(cameraMetadata);
            if (source.Motion != null) EditorGUILayout.LabelField(source.Motion.Status, EditorStyles.wordWrappedMiniLabel);
            bool projectionReady = data.FindPropertyRelative("useFactoryCalibration").boolValue && data.FindPropertyRelative("factoryCalibration").FindPropertyRelative("reverseTracks").boolValue &&
                data.FindPropertyRelative("sourceProjection").enumValueIndex == (int)FPVideoSourceProjection.DualFisheye;
            using (new EditorGUI.DisabledScope(source.Motion?.Ready != true || !projectionReady))
                EditorGUILayout.PropertyField(data.FindPropertyRelative("stabilizeMotion"), new GUIContent("Stabilize motion"));
            if (!projectionReady) EditorGUILayout.HelpBox("Enable the recording's factory projection and declared reversed track order to stabilize.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!data.FindPropertyRelative("stabilizeMotion").boolValue))
            {
                EditorGUILayout.PropertyField(data.FindPropertyRelative("levelHorizon"), new GUIContent("Level horizon"));
                EditorGUILayout.Slider(data.FindPropertyRelative("motionSmoothingSeconds"), .05f, 3, new GUIContent("Smoothing (s)", "Forward/back quaternion filter in source time. Higher values smooth more motion; seek order does not affect the result."));
                EditorGUILayout.PropertyField(data.FindPropertyRelative("lockDirection"), new GUIContent("Relative direction lock"));
                if (data.FindPropertyRelative("lockDirection").boolValue)
                {
                    EditorGUILayout.PropertyField(data.FindPropertyRelative("motionReferenceSeconds"), new GUIContent("Heading reference (s)"));
                    if (GUILayout.Button("Reference at playhead")) data.FindPropertyRelative("motionReferenceSeconds").doubleValue = playhead;
                }
                EditorGUILayout.Slider(data.FindPropertyRelative("motionOffsetMilliseconds"), -100, 100, new GUIContent("Timing offset (ms)", "Additional offset after the camera's recorded offset. Positive samples later IMU poses. Default 0."));
            }
            EditorGUILayout.HelpBox("Uses gyro with gravity-gated tilt correction. Relative heading can drift; this is not an absolute compass or vendor FlowState reconstruction. Rolling-shutter correction is not applied. Preview and export use the same source-time poses.", MessageType.Info);
        }
        private string ValidationError()
        {
            try
            {
                settings.Validate();
                if (settings.stabilizeMotion && source?.Motion?.Ready != true) return source?.Motion?.Status ?? "Load IMU motion before exporting stabilized video.";
                if (settings.UseFlow && !FPVideoFarneback.Supported) return "Disable seam flow: this graphics device does not support its compute/float32 requirements.";
                if (preview == null || source == null) return "Load a source and wait for its first decoded frame.";
                if (includeAudio && companionLoad != null) return "Wait for the companion WAV to load.";
                if (includeAudio && !string.IsNullOrEmpty(companionPath) && companionAudio == null) return "Load a valid companion WAV or clear it.";
                if (includeAudio && companionAudio != null && (!source.Info.HasAudio || source.Info.AudioChannels > 2 || companionAudio.SampleRate != source.Info.AudioSampleRate)) return "Companion mixing requires mono/stereo video audio and a WAV with the same sample rate.";
                FPVideoUnwrapExport.FrameRange(source.Info, exportIn, exportOut); return null;
            }
            catch (Exception e) { return e.Message; }
        }
        private void DrawActions()
        {
            DrawGpsProgress();
            string validation = ValidationError();
            if (validation != null) EditorGUILayout.HelpBox(validation, MessageType.Warning);
            using (new EditorGUI.DisabledScope(Busy || validation != null))
            {
                EditorGUI.BeginChangeCheck();
                string nextPath = EditorGUILayout.TextField(new GUIContent("Output MP4", "Enter a full output path to export directly. Leave empty to use the Save dialog."), exportPath);
                if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(this, "Change video output path"); exportPath = nextPath; }
                Color previous = GUI.backgroundColor; GUI.backgroundColor = FP_Utility_Editor.OkayColor;
                bool pendingGps = useBin && embedGps && !GpsReady;
                using (new EditorGUI.DisabledScope(pendingGps))
                {
                    if (GUILayout.Button("Export selected range…", GUILayout.Height(30))) StartExport(false);
                    GUI.backgroundColor = previous;
                    if (GUILayout.Button("Export 2-second test at playhead…")) StartExport(true);
                }
                if (pendingGps) EditorGUILayout.HelpBox("Generate GPS frames or disable MP4 GPS embedding.", MessageType.Info);
                EditorGUI.BeginChangeCheck();
                string nextExr = EditorGUILayout.TextField(new GUIContent("Output EXR", "Full path for one processed half-float frame. If empty, a frame filename is derived from Output MP4. Native video decode remains 8-bit."), exrPath);
                if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(this, "Change EXR output path"); exrPath = nextExr; }
                using (new EditorGUI.DisabledScope(preview?.Texture == null || !FPVideoUnwrapRenderer.SupportsHighPrecision))
                    if (GUILayout.Button("Export current frame (16-bit EXR)…")) ExportExrFrame();
            }
            if (overlapSampler!=null && GUILayout.Button("Cancel overlap analysis")) { overlapSampler.Dispose(); overlapSampler=null; notice="Overlap analysis cancelled."; }
            if (export != null && !export.Finished && GUILayout.Button("Cancel export")) {
                nextCamera = null; export.Dispose(); export = null;
                notice = savedCameraA == null ? "Export cancelled. Partial files removed." : "Camera B cancelled. Saved " + savedCameraA;
            }
            using (new EditorGUI.DisabledScope(export == null || !export.Succeeded))
                if (GUILayout.Button("Reveal completed output")) EditorUtility.RevealInFinder(export.OutputPath);
        }
        private void ExportExrFrame()
        {
            playing = false; preview?.Pause(); error = null;
            try
            {
                double seconds = preview.PresentedSeconds;
                string path = exrPath.Trim();
                if (string.IsNullOrEmpty(path) && !string.IsNullOrWhiteSpace(exportPath))
                {
                    long frame = (long)Math.Round(seconds * source.Info.FrameRate);
                    path = Path.Combine(Path.GetDirectoryName(exportPath), Path.GetFileNameWithoutExtension(exportPath) + "_frame" + frame.ToString("D8") + ".exr");
                }
                if (string.IsNullOrEmpty(path)) path = EditorUtility.SaveFilePanel("Export processed EXR frame", Path.GetDirectoryName(source.OriginalPath), "VideoFrame", "exr");
                if (string.IsNullOrEmpty(path)) { notice = "No output selected. Enter a full Output EXR path if the Save dialog is unavailable."; return; }
                EditorUtility.DisplayProgressBar("Export EXR frame", "Decoding the full-resolution displayed source frame and processing in FP16…", .5f);
                if (Paired)
                {
                    var paths = PairPaths(path);
                    FPVideoExrExport.Write(source, settings.ForLens(0), seconds, paths.a);
                    FPVideoExrExport.Write(source, settings.ForLens(1), seconds, paths.b);
                    notice = "Saved " + paths.a + " and " + paths.b;
                }
                else
                {
                    FPVideoExrExport.Write(source, settings, seconds, path);
                    notice = "Saved " + path + " • FP16 linear processing/output; native video decode remains 8-bit.";
                }
            }
            catch (Exception e) { error = e.Message; }
            finally { EditorUtility.ClearProgressBar(); }
        }
        private static (string a, string b) PairPaths(string path)
        {
            string a = FPVideoLensFraming.OutputPath(path, FPVideoLensMode.CameraA);
            string b = FPVideoLensFraming.OutputPath(path, FPVideoLensMode.CameraB);
            foreach (string target in new[] { a, b })
                if (File.Exists(target) || File.Exists(target + ".json"))
                    throw new IOException("Output or report already exists for " + target);
            return (a, b);
        }

        private void StartExport(bool test)
        {
            string path = exportPath.Trim();
            if (string.IsNullOrEmpty(path))
                path = EditorUtility.SaveFilePanel("Export unwrapped MP4", Path.GetDirectoryName(source.OriginalPath), Path.GetFileNameWithoutExtension(source.OriginalPath) + "_" + settings.projection + (test ? "_test" : ""), "mp4");
            if (string.IsNullOrEmpty(path)) { notice = "No output selected. Enter a full Output MP4 path if the Save dialog is unavailable."; return; }
            playing = false; preview?.Pause(); error = null;
            try
            {
                if (!Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path), ".mp4", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Output MP4 must be a full path ending in .mp4.");
                nextCamera = null; savedCameraA = null;
                export?.Dispose();
                double start = test ? Math.Min(playhead, Duration - 1 / source.Info.FrameRate) : exportIn;
                if (useBin && embedGps && (!GpsReady || !project.Current())) throw new InvalidDataException("Regenerate GPS frames before exporting.");
                double end = test ? Math.Min(Duration, start + 2) : exportOut;
                var timeline = useBin && embedGps ? gps : null;
                bool audio = includeAudio, seek = fastAudioTrim;
                var companion = audio ? companionAudio : null;
                float vg = videoAudioGain, cg = companionAudioGain;
                double offset = companionAudioOffset;
                FPVideoUnwrapExport Begin(FPVideoUnwrapSettings s, string output) =>
                    new FPVideoUnwrapExport(source, s, start, end, output, audio, seek, companion, vg, cg, offset, timeline);
                if (Paired)
                {
                    var paths = PairPaths(path);
                    var second = settings.ForLens(1).Snapshot();
                    export = Begin(settings.ForLens(0), paths.a);
                    nextCamera = () => Begin(second, paths.b);
                }
                else export = Begin(settings, path);
            }
            catch (Exception e) { error = e.Message; export = null; }
        }
        private void DrawTransport()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            using (new EditorGUI.DisabledScope(preview == null || Busy))
            {
                if (GUILayout.Button("|◀", EditorStyles.toolbarButton, GUILayout.Width(28))) Seek(exportIn);
                if (GUILayout.Button("◀", EditorStyles.toolbarButton, GUILayout.Width(26))) Step(-1);
                if (GUILayout.Button(playing ? "Pause" : "Play", EditorStyles.toolbarButton, GUILayout.Width(46))) TogglePlay();
                if (GUILayout.Button("▶", EditorStyles.toolbarButton, GUILayout.Width(26))) Step(1);
                EditorGUI.BeginChangeCheck(); double value = EditorGUILayout.DoubleField(playhead, GUILayout.Width(90)); if (EditorGUI.EndChangeCheck()) Seek(value);
                GUILayout.Label("s", GUILayout.Width(12)); GUILayout.FlexibleSpace();
                if (!Paired) sourceVisible = GUILayout.Toggle(sourceVisible, "Source", EditorStyles.toolbarButton);
                if (GUILayout.Button("Calibration", EditorStyles.toolbarButton, GUILayout.Width(72))) lensExpanded = !lensExpanded;
                if (GUILayout.Button("Fit", EditorStyles.toolbarButton, GUILayout.Width(30))) { viewStart = 0; viewEnd = Duration; }
            }
        }
        private void DrawPreviews()
        {
            Rect area = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (Paired)
            {
                float half = (area.width - 6) * .5f;
                DrawImage(new Rect(area.x, area.y, half, area.height), firstCoverage ?? "Camera A", renderer?.Output, true);
                DrawImage(new Rect(area.x + half + 6, area.y, half, area.height), secondCoverage ?? "Camera B", secondRenderer?.Output, true);
            }
            else if (sourceVisible)
            {
                float split = area.width * previewSplit;
                DrawImage(new Rect(area.x, area.y, split - 3, area.height), "Source • dual fisheye / panorama", preview?.Texture);
                DrawImage(new Rect(area.x + split + 3, area.y, area.width - split - 3, area.height), PreviewLabel, renderer?.Output, true);
                Rect divider = new Rect(area.x + split - 3, area.y, 6, area.height); int id = GUIUtility.GetControlID(0x46505644, FocusType.Passive, divider);
                EditorGUIUtility.AddCursorRect(divider, MouseCursor.ResizeHorizontal); var e = Event.current;
                if (e.type == EventType.MouseDown && e.button == 0 && divider.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); }
                if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id) { previewSplit = Mathf.Clamp((e.mousePosition.x - area.x) / area.width, .2f, .8f); Repaint(); e.Use(); }
                if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
            }
            else DrawImage(area, PreviewLabel, renderer?.Output, true);
        }
        private string PreviewLabel => settings.Independent ? firstCoverage ?? LensLabels[(int)settings.lensMode] : Overview ? "Panorama • click to aim the selected camera" : settings.projection + " • " + ObjectNames.NicifyVariableName(calibrationView.ToString()) + " (preview)";
        private void DrawImage(Rect panel, string label, Texture texture, bool calibrationSurface = false)
        {
            GUI.Box(panel, GUIContent.none, EditorStyles.helpBox);
            GUI.Label(new Rect(panel.x + 6, panel.y + 4, panel.width - 12, 20), label, EditorStyles.miniBoldLabel);
            Rect image = new Rect(panel.x + 5, panel.y + 26, panel.width - 10, Mathf.Max(1, panel.height - 32));
            Rect fitted = image;
            if (texture != null)
            {
                float scale = Mathf.Min(image.width / texture.width, image.height / texture.height);
                fitted = new Rect(image.center.x - texture.width * scale * .5f, image.center.y - texture.height * scale * .5f, texture.width * scale, texture.height * scale);
                if (calibrationSurface) HandleImageNavigation(fitted);
            }
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(image, FP_Utility_Editor.UnityEditorDarkGrey);
            if (texture == null) { GUI.Label(image, "Waiting for decoded frame", EditorStyles.centeredGreyMiniLabel); return; }
            if (!calibrationSurface) GUI.DrawTexture(fitted, texture, ScaleMode.StretchToFill, false);
            else
            {
                if (settings.Independent) GUI.DrawTexture(fitted, texture, ScaleMode.StretchToFill, false);
                else GUI.DrawTextureWithTexCoords(fitted, texture, CalibrationUv(imageZoom, imagePan), false);
                if (Overview) DrawFootprint(fitted);
                if (calibrationGrid)
                    for (int i = 1; i < 4; i++)
                    {
                        Color color = new Color(1, 1, 1, i == 2 ? .65f : .25f);
                        EditorGUI.DrawRect(new Rect(fitted.x + fitted.width * i / 4, fitted.y, 1, fitted.height), color);
                        EditorGUI.DrawRect(new Rect(fitted.x, fitted.y + fitted.height * i / 4, fitted.width, 1), color);
                    }
            }
        }
        internal static Rect CalibrationUv(float zoom, Vector2 pan)
        {
            float span = 1 / Mathf.Clamp(zoom, 1, 8), half = span * .5f;
            return new Rect(Mathf.Clamp(.5f + pan.x, half, 1 - half) - half, Mathf.Clamp(.5f + pan.y, half, 1 - half) - half, span, span);
        }
        private void DrawCalibrationToolbar()
        {
            if (settings.Independent) { DrawLensToolbar(); return; }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            using (new EditorGUI.DisabledScope(Busy))
            {
                EditorGUI.BeginChangeCheck();
                using (new EditorGUI.DisabledScope(settings.sourceProjection != FPVideoSourceProjection.DualFisheye))
                    calibrationView = (FPVideoCalibrationView)EditorGUILayout.EnumPopup(calibrationView, EditorStyles.toolbarPopup, GUILayout.Width(150));
                if (calibrationView == FPVideoCalibrationView.OverlapOverlay)
                { GUILayout.Label("A mix", GUILayout.Width(36)); overlayMix = EditorGUILayout.Slider(overlayMix, 0, 1, GUILayout.MaxWidth(160)); }
                else if (calibrationView == FPVideoCalibrationView.Difference)
                { GUILayout.Label("Gain", GUILayout.Width(30)); differenceGain = EditorGUILayout.Slider(differenceGain, 1, 16, GUILayout.MaxWidth(160)); }
                if (EditorGUI.EndChangeCheck()) { dirty = true; playing = false; lensExpanded = true; }
                GUILayout.FlexibleSpace(); calibrationGrid = GUILayout.Toggle(calibrationGrid, "Grid", EditorStyles.toolbarButton, GUILayout.Width(36));
                GUILayout.Label($"{imageZoom:F1}×", GUILayout.Width(34));
                if (GUILayout.Button("Reset zoom", EditorStyles.toolbarButton, GUILayout.Width(76))) { imageZoom = 1; imagePan = Vector2.zero; dirty = true; }
            }
        }
        private void HandleImageNavigation(Rect rect)
        {
            if (Busy) return;
            var e = Event.current; int id = GUIUtility.GetControlID(0x46505649, FocusType.Passive, rect);
            if (settings.Independent) { HandleLensNavigation(rect, e, id); return; }
            if (Overview && e.type==EventType.MouseDown && e.button==0 && rect.Contains(e.mousePosition))
            {
                Rect uv=CalibrationUv(imageZoom,imagePan);
                Undo.RecordObject(this,"Aim reconstruction camera");
                settings.rotation=new Vector3((.5f-uv.yMax+(e.mousePosition.y-rect.y)/rect.height*uv.height)*180,
                    (uv.x+(e.mousePosition.x-rect.x)/rect.width*uv.width-.5f)*360,settings.rotation.z);
                dirty=true; playing=false; e.Use(); Repaint(); return;
            }
            if (rect.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
            {
                Rect before = CalibrationUv(imageZoom, imagePan);
                var pointer = new Vector2((e.mousePosition.x - rect.x) / rect.width, 1 - (e.mousePosition.y - rect.y) / rect.height);
                Vector2 anchor = before.position + Vector2.Scale(pointer, before.size);
                imageZoom = Mathf.Clamp(imageZoom * Mathf.Exp(-e.delta.y * .12f), 1, 8);
                imagePan = anchor - (pointer - Vector2.one * .5f) / imageZoom - Vector2.one * .5f;
                Rect after = CalibrationUv(imageZoom, imagePan); imagePan = after.center - Vector2.one * .5f;
                dirty = true; Repaint(); e.Use();
            }
            if (e.type == EventType.MouseDown && e.button == 2 && rect.Contains(e.mousePosition)) { GUIUtility.hotControl = id; e.Use(); }
            if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                imagePan += new Vector2(-e.delta.x / rect.width, e.delta.y / rect.height) / imageZoom;
                imagePan = CalibrationUv(imageZoom, imagePan).center - Vector2.one * .5f; Repaint(); e.Use();
            }
            if (e.type == EventType.MouseUp && GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; e.Use(); }
        }
        private void SaveCalibration()
        {
            try
            {
                var calibration = FPVideoLensCalibration.Capture(settings);
                string path = EditorUtility.SaveFilePanel("Save lens calibration", Path.GetDirectoryName(Application.dataPath), "VideoLensCalibration", "json");
                if (string.IsNullOrEmpty(path)) return;
                File.WriteAllText(path, JsonUtility.ToJson(calibration, true)); notice = "Calibration saved: " + path;
            }
            catch (Exception e) { error = e.Message; }
        }
        private void LoadCalibration()
        {
            try
            {
                string path = EditorUtility.OpenFilePanel("Load lens calibration", Path.GetDirectoryName(Application.dataPath), "json");
                if (string.IsNullOrEmpty(path)) return;
                var calibration = FPVideoLensCalibration.Parse(File.ReadAllText(path));
                var candidate = settings.Snapshot(); calibration.Apply(candidate);
                Undo.RecordObject(this, "Load video lens calibration"); settings = candidate;
                playing = false; dirty = true; error = null; notice = "Loaded calibration: " + settings.calibrationName;
            }
            catch (Exception e) { error = e.Message; }
        }
        private void DrawTimeline()
        {
            DrawGpsReadout();
            Rect full = GUILayoutUtility.GetRect(100, companionAudio != null ? 126 : 82, GUILayout.ExpandWidth(true)); timelineRect = full;
            double span = Math.Max(.001, viewEnd - viewStart);
            Rect ruler = new Rect(full.x, full.y, full.width, 25), lane = new Rect(full.x, ruler.yMax, full.width, 40);
            FPTimelineViewUtility.DrawRuler(ruler, viewStart, viewEnd);
            EditorGUI.DrawRect(lane, FP_Utility_Editor.UnityEditorDarkGrey);
            float a = FPTimelineViewUtility.TimeToX(lane, exportIn - viewStart, span), b = FPTimelineViewUtility.TimeToX(lane, exportOut - viewStart, span);
            EditorGUI.DrawRect(new Rect(a, lane.y + 5, Mathf.Max(0, b - a), lane.height - 10), new Color(.15f, .5f, .7f, .3f));
            FPTimelineViewUtility.DrawPlayhead(lane, exportIn - viewStart, span, InColor, true);
            FPTimelineViewUtility.DrawPlayhead(lane, exportOut - viewStart, span, FP_Utility_Editor.WarningColor, true);
            float bottom = lane.yMax;
            if (companionAudio != null)
            {
                Rect audioLane = new Rect(full.x, bottom + 2, full.width, 42);
                EditorGUI.DrawRect(audioLane, new Color(.12f, .17f, .18f));
                if (Event.current.type == EventType.Repaint)
                {
                    Handles.color = new Color(.35f, .8f, .7f, .8f);
                    for (int x = 0; x < (int)audioLane.width; x++)
                    {
                        double t = viewStart + x * span / Math.Max(1, audioLane.width) - companionAudioOffset;
                        if (t < 0 || t >= companionAudio.Duration) continue;
                        int bin = Math.Min(companionAudio.MinEnvelope.Length - 1, (int)(t / companionAudio.Duration * companionAudio.MinEnvelope.Length));
                        FPAudioWaveformDrawing.DrawColumn(audioLane, audioLane.x + x, companionAudio.MinEnvelope[bin], companionAudio.MaxEnvelope[bin]);
                    }
                    Handles.color = Color.white;
                }
                GUI.Label(audioLane, "Companion WAV", EditorStyles.miniLabel); bottom = audioLane.yMax;
            }
            FPTimelineViewUtility.DrawPlayhead(new Rect(full.x, full.y, full.width, bottom - full.y), playhead - viewStart, span, PlayheadColor, true);
            GUI.Label(new Rect(full.x, bottom, full.width, 17), "Drag either lane: scrub • I/O: range • Space: play • Wheel: zoom • Middle drag: pan", EditorStyles.miniLabel);
            HandleTimeline(full, lane, span);
        }
        private void HandleTimeline(Rect full, Rect lane, double span)
        {
            var e = Event.current; int id = GUIUtility.GetControlID(0x46505654, FocusType.Passive, full);
            if (Busy || source == null) return;
            if (e.type == EventType.ScrollWheel && full.Contains(e.mousePosition))
            {
                double anchor = viewStart + FPTimelineViewUtility.XToTime(full, e.mousePosition.x, span), ratio = (anchor - viewStart) / span;
                double next = Math.Max(1 / source.Info.FrameRate, Math.Min(Duration, span * Math.Exp(e.delta.y * .12)));
                viewStart = Math.Max(0, Math.Min(Duration - next, anchor - ratio * next)); viewEnd = viewStart + next; Repaint(); e.Use();
            }
            if (e.type == EventType.MouseDown && full.Contains(e.mousePosition) && (e.button == 0 || e.button == 2))
            {
                GUIUtility.hotControl = id; playing = false;
                float xIn = FPTimelineViewUtility.TimeToX(lane, exportIn - viewStart, span), xOut = FPTimelineViewUtility.TimeToX(lane, exportOut - viewStart, span);
                timelineDrag = e.button == 2 ? 4 : lane.Contains(e.mousePosition) && Math.Abs(e.mousePosition.x - xIn) < 7 ? 2 : lane.Contains(e.mousePosition) && Math.Abs(e.mousePosition.x - xOut) < 7 ? 3 : 1;
                Undo.RecordObject(this, timelineDrag == 1 ? "Scrub video" : "Change video timeline");
                dragStart = e.mousePosition.x; dragViewStart = viewStart; dragViewEnd = viewEnd;
                if (timelineDrag == 1) Seek(viewStart + FPTimelineViewUtility.XToTime(full, e.mousePosition.x, span)); e.Use();
            }
            if (e.type == EventType.MouseDrag && GUIUtility.hotControl == id)
            {
                double time = viewStart + FPTimelineViewUtility.XToTime(full, e.mousePosition.x, span);
                if (timelineDrag == 1) Seek(time);
                else if (timelineDrag == 2) exportIn = Math.Min(time, exportOut - 1 / source.Info.FrameRate);
                else if (timelineDrag == 3) exportOut = Math.Max(time, exportIn + 1 / source.Info.FrameRate);
                else if (timelineDrag == 4) { viewStart = Math.Max(0, Math.Min(Duration - (dragViewEnd - dragViewStart), dragViewStart - (e.mousePosition.x - dragStart) / full.width * (dragViewEnd - dragViewStart))); viewEnd = viewStart + dragViewEnd - dragViewStart; }
                error = null; Repaint(); e.Use();
            }
            if ((e.type == EventType.MouseUp || e.type == EventType.Ignore) && GUIUtility.hotControl == id) { timelineDrag = 0; GUIUtility.hotControl = 0; dirty = true; Repaint(); if (e.type == EventType.MouseUp) e.Use(); }
        }
        private void Seek(double seconds) { playing = false; preview?.Pause(); renderer?.ResetTemporal(); dirty = true; playhead = Math.Max(0, Math.Min(Duration, double.IsNaN(seconds) ? 0 : seconds)); Repaint(); }
        private void Step(int frames) { if (source != null) Seek(playhead + frames / source.Info.FrameRate); }
        private void TogglePlay()
        {
            if (playing) { playing = false; preview?.Pause(); return; }
            if (playhead >= exportOut || playhead < exportIn) playhead = exportIn;
            playStartOffset = playhead; playStartTime = EditorApplication.timeSinceStartup; playing = true;
        }
        private void SetBookend(bool start)
        {
            Undo.RecordObject(this, "Set video export bookend"); if (start) exportIn = playhead; else exportOut = playhead; error = null;
        }
        private void HandleShortcuts()
        {
            var e = Event.current; if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || preview == null || Busy || e.control || e.command || e.alt) return;
            if (e.keyCode == KeyCode.Space) TogglePlay(); else if (e.keyCode == KeyCode.LeftArrow) Step(e.shift ? -10 : -1);
            else if (e.keyCode == KeyCode.RightArrow) Step(e.shift ? 10 : 1); else if (e.keyCode == KeyCode.I) SetBookend(true);
            else if (e.keyCode == KeyCode.O) SetBookend(false); else return; e.Use(); Repaint();
        }
        private void DrawStatus()
        {
            GUILayout.Label("Precision: native decode 8-bit • processing " + (renderer?.WorkingPrecision ?? "pending") + " • MP4 8-bit • EXR FP16", EditorStyles.wordWrappedMiniLabel);
            if (overlapSampler != null)
            {
                Rect rect = GUILayoutUtility.GetRect(100, 20, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(rect, overlapSampler.Samples / 4f, $"Analyzing lens boundaries • {overlapSampler.Samples}/3 frames");
            }
            else if (export != null && !export.Finished)
            {
                Rect rect = GUILayoutUtility.GetRect(100, 20, GUILayout.ExpandWidth(true)); EditorGUI.ProgressBar(rect, export.Progress, export.Status);
            }
            if (!settings.Independent && calibrationView >= FPVideoCalibrationView.FlowVectors && !settings.opticalFlow)
                EditorGUILayout.HelpBox("Enable Farnebäck correction to inspect flow diagnostics. Warped Difference uses magenta for rejected overlap matches; inspect Flow Confidence alongside it.",MessageType.Info);
            GUILayout.Label(preview == null ? notice : $"Requested {playhead:F3} s • Displayed {preview.PresentedSeconds:F3} s • {preview.BackendStatus} • {(preview.UsesGpu ? "Submit" : "Decode")} {preview.LastDecodeMilliseconds:F1} ms • {preview.Texture?.width} × {preview.Texture?.height} preview • Preview audio muted", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.HelpBox(error ?? notice, error == null ? MessageType.Info : MessageType.Error);
        }
        private void HandleDrop(Rect rect)
        {
            var e = Event.current; if (Busy || !rect.Contains(e.mousePosition) || (e.type != EventType.DragUpdated && e.type != EventType.DragPerform)) return;
            if (DragAndDrop.paths.Length != 1) return; string path = DragAndDrop.paths[0];
            string ext = Path.GetExtension(path).ToLowerInvariant(); if (ext != ".lrv" && ext != ".insv" && ext != ".mp4" && ext != ".mov") return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform) { DragAndDrop.AcceptDrag(); sourcePath = Path.GetFullPath(path); loadPending = reloadRange = true; }
            e.Use();
        }
    }
}
