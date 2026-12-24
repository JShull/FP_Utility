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
        private Mesh source;
        private Matrix4x4 matrix;
        private FPMeshSurfaceFill fill;
        private HashSet<int> faces;
        private int seed = -1;
        private bool picking;
        private string error;
        private readonly Vector3[] triangle = new Vector3[3];

        [MenuItem("FuzzPhyte/Utility/Mesh/Mesh Surface Painter", priority = FP_UtilityData.MENU_UTILITY_MESH + 7)]
        private static void Open()
        {
            var window = GetWindow<FPMeshSurfacePainterWindow>("Mesh Surface Painter");
            window.minSize = new Vector2(340, 320);
            window.UseSelection();
        }

        private void UseSelection()
        {
            target = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<MeshFilter>() : null;
            ResetSelection();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += DuringScene;
            Undo.undoRedoPerformed += ResetSelection;
            EditorApplication.projectChanged += ResetSelection;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DuringScene;
            Undo.undoRedoPerformed -= ResetSelection;
            EditorApplication.projectChanged -= ResetSelection;
            SceneView.RepaintAll();
        }

        private void ResetSelection()
        {
            picking = false;
            fill = null;
            faces = null;
            seed = -1;
            error = null;
            Repaint();
            SceneView.RepaintAll();
        }

        private string ValidateTarget()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Use the painter in Edit Mode.";
            if (!target || EditorUtility.IsPersistent(target) || !target.sharedMesh ||
                !target.TryGetComponent(out MeshRenderer renderer))
                return "Choose a scene object with a MeshFilter and MeshRenderer.";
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

        private bool Stale => fill != null && (!target || target.sharedMesh != source ||
            target.transform.localToWorldMatrix != matrix);

        private void OnGUI()
        {
            if (Stale) ResetSelection();
            EditorGUILayout.LabelField("Smart Fill", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUI.BeginChangeCheck();
                target = (MeshFilter)EditorGUILayout.ObjectField("Target", target, typeof(MeshFilter), true);
                if (EditorGUI.EndChangeCheck()) ResetSelection();
                if (GUILayout.Button("Use Selection")) UseSelection();
                material = (Material)EditorGUILayout.ObjectField("Material", material, typeof(Material), false);
                EditorGUI.BeginChangeCheck();
                angle = EditorGUILayout.Slider("Angle tolerance (°)", angle, 0, 45);
                if (EditorGUI.EndChangeCheck() && seed >= 0)
                {
                    faces = fill.Select(seed, angle);
                    SceneView.RepaintAll();
                }
                planar = EditorGUILayout.Toggle("Planar UVs", planar);
                if (planar) tile = EditorGUILayout.FloatField("Units per tile", tile);
            }
            FPMeshPreviewEditorUtility.DrawSectionDivider();
            string warning = ValidateTarget();
            EditorGUILayout.HelpBox(warning ?? (picking ? "Click a surface in the Scene view. Esc cancels." :
                faces != null ? $"{faces.Count} triangles selected. Save to assign the copy to this object." :
                "Pick a surface on the target. Fill stops at sharp edges and submesh boundaries."), MessageType.Info);
            using (new EditorGUI.DisabledScope(warning != null))
            {
                if (GUILayout.Button(picking ? "Cancel" : "Pick Surface", GUILayout.Height(26)))
                {
                    if (picking) ResetSelection();
                    else
                    {
                        ResetSelection();
                        source = target.sharedMesh;
                        matrix = target.transform.localToWorldMatrix;
                        fill = new FPMeshSurfaceFill(source, matrix);
                        picking = true;
                        SceneView.RepaintAll();
                    }
                }
                using (new EditorGUI.DisabledScope(faces == null || !material ||
                    (planar && (!(tile > 0) || float.IsInfinity(tile)))))
                {
                    Color previous = GUI.backgroundColor;
                    GUI.backgroundColor = FP_Utility_Editor.OkayColor;
                    bool save = GUILayout.Button("Save Mesh As and Apply", GUILayout.Height(30));
                    GUI.backgroundColor = previous;
                    if (save) Save();
                }
            }
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
        }

        private void DuringScene(SceneView view)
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
            if (picking && !e.alt)
            {
                int id = GUIUtility.GetControlID(FocusType.Passive);
                if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
                if (e.type == EventType.MouseDown && e.button == 0 && HandleUtility.nearestControl == id)
                {
                    seed = fill.Pick(HandleUtility.GUIPointToWorldRay(e.mousePosition));
                    if (seed >= 0)
                    {
                        faces = fill.Select(seed, angle);
                        picking = false;
                        Repaint();
                        SceneView.RepaintAll();
                    }
                    e.Use();
                }
            }
            if (faces == null || e.type != EventType.Repaint) return;
            var depth = Handles.zTest;
            Handles.zTest = CompareFunction.LessEqual;
            using (new Handles.DrawingScope(new Color(0, 0.8f, 1, 0.55f)))
            {
                foreach (int face in faces)
                {
                    for (int k = 0; k < 3; k++) triangle[k] = fill.Point(face, k);
                    Handles.DrawAAConvexPolygon(triangle);
                }
            }
            Handles.zTest = depth;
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
                copy = fill.Paint(seed, angle, material, materials, planar, tile);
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
