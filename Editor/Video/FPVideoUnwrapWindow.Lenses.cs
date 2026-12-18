// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using UnityEditor;
    using UnityEngine;

    public sealed partial class FPVideoUnwrapWindow
    {
        private static readonly string[] LensLabels = { "360°", "Camera A", "Camera B", "Both" };
        private FPVideoUnwrapRenderer secondRenderer;
        private string firstCoverage, secondCoverage;
        private bool Paired => settings.lensMode == FPVideoLensMode.Both;

        private void ReleaseRenderers()
        {
            renderer?.Dispose(); renderer = null;
            secondRenderer?.Dispose(); secondRenderer = null;
            firstCoverage = secondCoverage = null;
        }

        private bool DrawLensSelector(SerializedProperty data)
        {
            var mode = data.FindPropertyRelative("lensMode");
            if (data.FindPropertyRelative("sourceProjection").enumValueIndex != (int)FPVideoSourceProjection.DualFisheye)
            {
                mode.enumValueIndex = 0;
                return false;
            }
            EditorGUILayout.LabelField("Lens processing", EditorStyles.miniBoldLabel);
            int next = GUILayout.Toolbar(mode.enumValueIndex, LensLabels);
            if (next != mode.enumValueIndex)
            {
                mode.enumValueIndex = next;
                GUI.changed = true;
                calibrationView = FPVideoCalibrationView.Composite;
                overview = false; imageZoom = 1; imagePan = Vector2.zero;
                if (next != 0)
                {
                    var projection = data.FindPropertyRelative("projection");
                    if (projection.enumValueIndex == (int)FPVideoProjection.Equirectangular &&
                        settings.width == 2048 && settings.height == 1024)
                    {
                        data.FindPropertyRelative("width").intValue = 1920;
                        data.FindPropertyRelative("height").intValue = 1080;
                    }
                    projection.enumValueIndex = (int)FPVideoProjection.Perspective;
                }
            }
            if (next == 0) return false;
            EditorGUILayout.LabelField("180° lens  •  Perspective crop", EditorStyles.miniLabel);
            var fov = data.FindPropertyRelative("horizontalFov");
            EditorGUILayout.Slider(fov, 1, 178.9f, new GUIContent("Horizontal FOV (°)", "Changes the exported crop. Scroll over a lens to zoom."));
            var angles = data.FindPropertyRelative("rotation");
            var local = angles.vector3Value;
            EditorGUI.BeginChangeCheck();
            local.x = EditorGUILayout.Slider("Pitch X (°)", Mathf.DeltaAngle(0, local.x), -90, 90);
            local.y = EditorGUILayout.Slider("Yaw Y (°)", Mathf.DeltaAngle(0, local.y), -180, 180);
            local.z = EditorGUILayout.Slider("Roll Z (°)", Mathf.DeltaAngle(0, local.z), -180, 180);
            if (EditorGUI.EndChangeCheck()) angles.vector3Value = local;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Center")) { angles.vector3Value = Vector3.zero; GUI.changed = true; }
                using (new EditorGUI.DisabledScope(preview?.Texture == null || next != (int)settings.lensMode ||
                    settings.stabilizeMotion && source?.Motion?.Ready != true))
                {
                    if (GUILayout.Button("Fit pitch")) FitLens(angles, fov, true, false);
                    if (GUILayout.Button("Fit FOV")) FitLens(angles, fov, false, false);
                    if (GUILayout.Button(new GUIContent("Fit range", "Use a fixed FOV that fits the selected cameras throughout In to Out.")))
                        FitLens(angles, fov, false, true);
                }
            }
            EditorGUILayout.LabelField("Fit pitch and Fit FOV use the displayed frame. Fit range checks the hemisphere from In to Out. Stripes export as black.", EditorStyles.wordWrappedMiniLabel);
            if (next == (int)FPVideoLensMode.Both)
                EditorGUILayout.LabelField("Both uses the same settings per lens. MP4 and EXR use _A and _B. Image sets use separate views.", EditorStyles.wordWrappedMiniLabel);
            return true;
        }

        private void FitLens(SerializedProperty angles, SerializedProperty fov, bool pitch, bool range)
        {
            try
            {
                settings.Validate();
                Quaternion correction = FPVideoVirtualCamera.Correction(settings, source.Motion, preview.PresentedSeconds);
                if (pitch)
                {
                    if (!FPVideoLensFraming.FitPitch(settings, correction, out float x))
                    { error = "No pitch fits. Reduce FOV or turn closer to the lens center."; return; }
                    var r = angles.vector3Value; r.x = x; angles.vector3Value = r;
                }
                else
                {
                    float limit = range ? FPVideoLensFraming.RangeLimit(settings, source, exportIn, exportOut)
                        : FPVideoLensFraming.Limit(settings, correction);
                    float fit = Mathf.Floor(limit * 10) / 10;
                    if (fit < 1) { error = "The view center leaves a selected lens. Change rotation or reduce the range."; return; }
                    fov.floatValue = fit;
                }
                GUI.changed = true;
                notice = range ? "Fitted one fixed horizontal FOV across the export range." : "Fitted the displayed frame.";
            }
            catch (Exception e) { error = e.Message; }
        }

        private void RenderLensPreview(int width, int height)
        {
            var correction = FPVideoVirtualCamera.Correction(settings, source.Motion, preview.PresentedSeconds);
            string Draw(FPVideoUnwrapRenderer target, int index)
            {
                var s = Paired ? settings.ForLens(index) : settings;
                target.ShowLensMask = true;
                target.SetMotion(source.Motion);
                target.Render(preview.Texture, s, width, height, sourceSeconds: preview.PresentedSeconds, frameSeconds: 1 / source.Info.FrameRate);
                float outside = FPVideoLensFraming.Outside(s, s.lensMode, correction);
                string coverage = outside <= 0 ? "Full coverage" : outside < .001f ? "<0.1% outside" : $"{outside * 100:F1}% outside";
                return $"{LensLabels[(int)s.lensMode]}  •  {s.horizontalFov:0.##}°  •  {coverage}";
            }
            firstCoverage = Draw(renderer, 0);
            if (Paired) secondCoverage = Draw(secondRenderer ??= new FPVideoUnwrapRenderer(), 1);
        }

        private void DrawLensToolbar()
        {
            using var bar = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            using var disabled = new EditorGUI.DisabledScope(Busy);
            GUILayout.Label("Drag to aim  •  Scroll to change export FOV", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (settings.stabilizeMotion)
            {
                bool level = GUILayout.Toggle(settings.levelHorizon, "Level horizon", EditorStyles.toolbarButton);
                if (level != settings.levelHorizon)
                {
                    Undo.RecordObject(this, "Change lens leveling");
                    settings.levelHorizon = level;
                    LensChanged();
                }
            }
            calibrationGrid = GUILayout.Toggle(calibrationGrid, "Grid", EditorStyles.toolbarButton, GUILayout.Width(38));
        }

        private void LensChanged()
        {
            playing = false; preview?.Pause(); error = null; dirty = true; Repaint();
        }

        private void HandleLensNavigation(Rect rect, Event e, int id)
        {
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Pan);
            if (rect.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
            {
                Undo.RecordObject(this, "Zoom lens crop");
                float half = settings.horizontalFov * Mathf.Deg2Rad * .5f;
                settings.horizontalFov = Mathf.Clamp(2 * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(half) * Mathf.Exp(e.delta.y * .08f)), 1, 178.9f);
                LensChanged(); e.Use();
            }
            if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
            { GUIUtility.hotControl = id; e.Use(); }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                Undo.RecordObject(this, "Aim lens crop");
                float k = settings.horizontalFov / Mathf.Max(1, rect.width);
                var v = settings.rotation;
                v.x = Mathf.Clamp(Mathf.DeltaAngle(0, v.x) - e.delta.y * k, -90, 90);
                v.y = Mathf.DeltaAngle(0, v.y - e.delta.x * k);
                settings.rotation = v;
                LensChanged(); e.Use();
            }
            if (e.type == EventType.MouseUp) { GUIUtility.hotControl = 0; e.Use(); }
        }
    }
}
