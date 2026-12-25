// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md.


namespace FuzzPhyte.Utility.Editor.MeshTools
{
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class FPMeshSurfacePainterWindow : EditorWindow
    {
        [SerializeField] private MeshFilter target;
        [SerializeField] private Material material;
        [SerializeField] private float angle = 5;
        [SerializeField] private bool planar;
        [SerializeField] private float tile = 1;
        [SerializeField] private FPSurfaceBrush brush;
        [SerializeField] private FPSurfaceAction action;
        private Mesh source;
        private Matrix4x4 matrix;
        private Hash128 sourceHash;
        private FPMeshSurfaceFill fill;
        private FPMeshSurfaceSelection selection;
        private int strokeControl;
        private FPSurfaceAction strokeAction;
        private GUIContent[] brushes, actions;
        private Vector2 scroll;
        private string error;
        private readonly Vector3[] triangle = new Vector3[3];

        [MenuItem("FuzzPhyte/Utility/Mesh/Mesh Surface Painter", priority = FP_UtilityData.MENU_UTILITY_MESH + 7)]
        private static void Open()
        {
            var window = GetWindow<FPMeshSurfacePainterWindow>("Mesh Surface Painter");
            window.minSize = new Vector2(360, 390);
            if (window.fill == null) window.UseSelection();
        }

        private void UseSelection()
        {
            target = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<MeshFilter>() : null;
            ResetSelection();
        }

        private void OnEnable()
        {
            brushes = new[]
            {
                new GUIContent(" Smart Fill", EditorGUIUtility.FindTexture("Grid.FillTool"), "Fill connected faces within the angle tolerance"),
                new GUIContent(" Triangle", EditorGUIUtility.FindTexture("Grid.PaintTool"), "Brush individual triangles")
            };
            actions = new[]
            {
                new GUIContent(" Add", EditorGUIUtility.FindTexture("Toolbar Plus"), "Add to the material group"),
                new GUIContent(" Remove", EditorGUIUtility.FindTexture("Toolbar Minus"), "Remove from the group"),
                new GUIContent(" Mask", EditorGUIUtility.FindTexture("LockIcon-On"), "Exclude faces and block Smart Fill"),
                new GUIContent(" Unmask", EditorGUIUtility.FindTexture("LockIcon"), "Allow faces to be selected again")
            };
            SceneView.beforeSceneGui += HandleStroke;
            SceneView.duringSceneGui += DuringScene;
            Undo.undoRedoPerformed += ResetSelection;
            EditorApplication.projectChanged += CheckSource;
        }

        private void OnDisable()
        {
            SceneView.beforeSceneGui -= HandleStroke;
            SceneView.duringSceneGui -= DuringScene;
            Undo.undoRedoPerformed -= ResetSelection;
            EditorApplication.projectChanged -= CheckSource;
            ResetSelection();
        }

        private void ResetSelection()
        {
            ReleaseStroke();
            fill = null;
            selection = null;
            source = null;
            error = null;
            RefreshViews();
        }

        private void RefreshViews()
        {
            Repaint();
            SceneView.RepaintAll();
        }

        private void StartPainting()
        {
            source = target.sharedMesh;
            sourceHash = SourceHash();
            matrix = target.transform.localToWorldMatrix;
            fill = new FPMeshSurfaceFill(source, matrix);
            selection = new FPMeshSurfaceSelection(fill);
            error = null;
            RefreshViews();
        }

        private Hash128 SourceHash()
        {
            string path = AssetDatabase.GetAssetPath(source);
            return string.IsNullOrEmpty(path) ? default : AssetDatabase.GetAssetDependencyHash(path);
        }

        private void CheckSource()
        {
            // Creating a material mid-session must not discard the painted faces.
            if (fill != null && (Stale || sourceHash != SourceHash())) ResetSelection();
        }

        private string ValidateTarget()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Use the painter in Edit Mode.";
            if (!target || EditorUtility.IsPersistent(target) || !target.sharedMesh ||
                !target.TryGetComponent(out MeshRenderer renderer))
                return "Choose a scene object with a MeshFilter and MeshRenderer.";
            if (!renderer.enabled || !target.gameObject.activeInHierarchy)
                return "Enable the target and its MeshRenderer to paint.";
            Mesh mesh = target.sharedMesh;
            if (!mesh.isReadable) return "Enable Read/Write in the model import settings.";
            if (mesh.blendShapeCount > 0 || mesh.HasVertexAttribute(VertexAttribute.BlendWeight) ||
                renderer.additionalVertexStreams) return "Choose a static mesh without additional vertex streams.";
            if (mesh.subMeshCount == 0 || renderer.sharedMaterials.Length != mesh.subMeshCount)
                return "Provide one renderer material slot for each submesh.";
            for (int s = 0; s < mesh.subMeshCount; s++)
                if (mesh.GetTopology(s) != MeshTopology.Triangles) return "Only triangle meshes are supported.";
            return null;
        }

        private bool Stale => fill != null && (!target || !source || target.sharedMesh != source ||
            target.transform.localToWorldMatrix != matrix);

        private void OnGUI()
        {
            if (Stale) ResetSelection();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField(fill == null ? "Mesh Surface Painter" : "Painting • Target locked", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUI.DisabledScope(fill != null))
                {
                    EditorGUI.BeginChangeCheck();
                    target = (MeshFilter)EditorGUILayout.ObjectField("Target", target, typeof(MeshFilter), true);
                    if (EditorGUI.EndChangeCheck()) ResetSelection();
                    if (GUILayout.Button("Use Selection")) UseSelection();
                }
                material = (Material)EditorGUILayout.ObjectField("Material", material, typeof(Material), false);
                planar = EditorGUILayout.Toggle("Planar UVs", planar);
                if (planar) tile = EditorGUILayout.FloatField("Units per tile", tile);
            }
            FPMeshPreviewEditorUtility.DrawSectionDivider();
            EditorGUI.BeginChangeCheck();
            brush = (FPSurfaceBrush)GUILayout.Toolbar((int)brush, brushes, GUILayout.Height(26));
            action = (FPSurfaceAction)GUILayout.Toolbar((int)action, actions, GUILayout.Height(26));
            if (EditorGUI.EndChangeCheck()) SceneView.RepaintAll();
            using (new EditorGUI.DisabledScope(brush != FPSurfaceBrush.SmartFill))
            {
                EditorGUI.BeginChangeCheck();
                angle = EditorGUILayout.Slider("Angle tolerance (°)", angle, 0, 45);
                if (EditorGUI.EndChangeCheck())
                {
                    selection?.AdjustLastFill(angle);
                    RefreshViews();
                }
            }
            int count = selection?.Selected.Count ?? 0;
            int masked = selection?.Mask.Count ?? 0;
            EditorGUILayout.LabelField($"{count:N0} selected (cyan)     {masked:N0} masked (orange)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(selection?.CanUndo != true))
                    if (GUILayout.Button("Undo Stroke")) { selection.UndoStroke(); RefreshViews(); }
                using (new EditorGUI.DisabledScope(count == 0))
                    if (GUILayout.Button("Clear Selection")) { selection.Clear(false); RefreshViews(); }
                using (new EditorGUI.DisabledScope(masked == 0))
                    if (GUILayout.Button("Clear Mask")) { selection.Clear(true); RefreshViews(); }
            }
            string warning = ValidateTarget();
            EditorGUILayout.HelpBox(warning ?? (fill == null ? "Start painting to lock the target. Choose a material before saving." :
                "Click or drag on the target. T switches tools. Shift reverses the action. Esc discards the group."),
                warning == null ? MessageType.Info : MessageType.Warning);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            EditorGUILayout.EndScrollView();
            using (new EditorGUI.DisabledScope(fill == null && warning != null))
            {
                if (GUILayout.Button(fill == null ? "Start Painting" : "Cancel Painting", GUILayout.Height(26)))
                {
                    if (fill == null) StartPainting();
                    else ResetSelection();
                }
            }
            using (new EditorGUI.DisabledScope(warning != null || fill == null || count == 0 || !material ||
                (planar && (!(tile > 0) || float.IsInfinity(tile)))))
            {
                Color previous = GUI.backgroundColor;
                GUI.backgroundColor = FP_Utility_Editor.OkayColor;
                bool save = GUILayout.Button("Save Mesh As and Apply", GUILayout.Height(30));
                GUI.backgroundColor = previous;
                if (save) Save();
            }
        }

        private void ReleaseStroke()
        {
            if (strokeControl != 0 && GUIUtility.hotControl == strokeControl) GUIUtility.hotControl = 0;
            strokeControl = 0;
        }

        private FPSurfaceAction ActiveAction(bool shift)
        {
            if (strokeControl != 0) return strokeAction;
            if (!shift) return action;
            return action switch
            {
                FPSurfaceAction.Add => FPSurfaceAction.Remove,
                FPSurfaceAction.Remove => FPSurfaceAction.Add,
                FPSurfaceAction.Mask => FPSurfaceAction.Unmask,
                _ => FPSurfaceAction.Mask
            };
        }

        // Capture even misses before Unity and the collapsed-header mesh picker handle the click.
        private void HandleStroke(SceneView view)
        {
            if (fill == null) return;
            if (Stale || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ResetSelection();
                return;
            }
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                ResetSelection();
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.T && e.modifiers == EventModifiers.None && strokeControl == 0)
            {
                brush = brush == FPSurfaceBrush.SmartFill ? FPSurfaceBrush.Triangle : FPSurfaceBrush.SmartFill;
                RefreshViews();
                e.Use();
                return;
            }
            if (e.keyCode == KeyCode.LeftShift || e.keyCode == KeyCode.RightShift) view.Repaint();
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout && !e.alt) HandleUtility.AddDefaultControl(id);
            if (e.type == EventType.Ignore || e.type == EventType.MouseLeaveWindow)
            {
                ReleaseStroke();
                return;
            }
            if (e.button != 0) return;
            if (e.type == EventType.MouseDown && !e.alt && GUIUtility.hotControl == 0)
            {
                strokeAction = ActiveAction(e.shift);
                selection.BeginStroke(brush, strokeAction);
                GUIUtility.hotControl = strokeControl = id;
            }
            else if (strokeControl == 0 || GUIUtility.hotControl != strokeControl) return;
            else if (e.type == EventType.MouseUp)
            {
                ReleaseStroke();
                e.Use();
                RefreshViews();
                return;
            }
            else if (e.type != EventType.MouseDrag) return;

            // The mesh ray alone would also hit the target through other scene objects.
            if (!e.alt && HandleUtility.PickGameObject(e.mousePosition, false) == target.gameObject)
            {
                int face = fill.Pick(HandleUtility.GUIPointToWorldRay(e.mousePosition));
                selection.Dab(face, angle);
                RefreshViews();
            }
            e.Use();
        }

        private void DuringScene(SceneView view)
        {
            if (selection == null || Event.current.type != EventType.Repaint) return;
            var depth = Handles.zTest;
            try
            {
                Handles.zTest = CompareFunction.LessEqual;
                DrawFaces(selection.Selected.Keys, FP_Utility_Editor.TextActiveColor);
                DrawFaces(selection.Mask, FP_Utility_Editor.WarningColor);
            }
            finally { Handles.zTest = depth; }

            Handles.BeginGUI();
            GUIContent tool = brushes[(int)brush];
            GUIContent mode = actions[(int)ActiveAction(Event.current.shift)];
            var rect = new Rect(60, 12, 244, 66);
            GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
            GUI.Label(new Rect(rect.x + 8, rect.y + 2, 228, 20), target.name, EditorStyles.boldLabel);
            GUI.Label(new Rect(rect.x + 8, rect.y + 22, 110, 20), tool, EditorStyles.boldLabel);
            GUI.Label(new Rect(rect.x + 126, rect.y + 22, 110, 20), mode, EditorStyles.boldLabel);
            GUI.Label(new Rect(rect.x + 8, rect.y + 42, 228, 20), $"{selection.Selected.Count:N0} selected  •  {selection.Mask.Count:N0} masked");
            Handles.EndGUI();
        }

        private void DrawFaces(IEnumerable<int> faces, Color color)
        {
            color.a = 0.55f;
            using (new Handles.DrawingScope(color))
            {
                foreach (int face in faces)
                {
                    for (int k = 0; k < 3; k++) triangle[k] = fill.Point(face, k);
                    Handles.DrawAAConvexPolygon(triangle);
                }
            }
        }

        private void Save()
        {
            string path = EditorUtility.SaveFilePanelInProject("Save painted mesh", source.name + "_Painted",
                "asset", "Choose a new mesh asset.");
            if (string.IsNullOrEmpty(path)) return;
            if (System.IO.File.Exists(path) || AssetDatabase.LoadMainAssetAtPath(path))
            {
                error = "Choose a new filename to preserve existing assets.";
                return;
            }
            Mesh copy = null;
            try
            {
                var renderer = target.GetComponent<MeshRenderer>();
                var materials = new List<Material>(renderer.sharedMaterials);
                copy = fill.Paint(selection.Selected, material, materials, planar, tile);
                copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(copy, path);
                if (!AssetDatabase.Contains(copy)) throw new System.IO.IOException("Unable to save mesh.");
                Undo.RecordObjects(new Object[] { target, renderer }, "Paint Mesh Surface");
                target.sharedMesh = copy;
                renderer.sharedMaterials = materials.ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(target);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                ResetSelection();
            }
            catch (System.Exception exception)
            {
                if (copy && !AssetDatabase.Contains(copy)) DestroyImmediate(copy);
                error = exception.Message;
            }
        }
    }
}
