// Copyright (c) 2026 John B. Shull. See LICENSE.md.
namespace FuzzPhyte.Utility.Editor.Video
{
    using System;
    using UnityEditor;
    using UnityEngine;

    /// <summary>Only ordinary transforms persist. All drawing and movement belong to the editor window.</summary>
    [Serializable]
    internal sealed class FPVideoGpsScene
    {
        [SerializeField] private Transform root, boat, antenna, mount, camera, viewer;
        public bool trajectory = true, forward = true, frustum = true, follow;
        [NonSerialized] private Vector3[] track;
        [NonSerialized] private FPVideoGpsTimeline timeline;
        [NonSerialized] private int index;
        [NonSerialized] private Quaternion? secondView;
        internal Transform Root => root;
        internal void ClearTrack()
        {
            timeline = null; track = null;
            SceneView.RepaintAll();
        }
        internal bool Ready => root && boat && antenna && mount && camera && viewer && root.gameObject.scene.isLoaded;
        internal bool Bind(Transform recording)
        {
            if (!recording || !recording.gameObject.scene.isLoaded || !recording.CompareTag("EditorOnly")) return false;
            var body = recording.Find("BlueBoat");
            if (!body || !body.Find("Model") || !body.Find("GPS_Antenna") || !body.Find("CameraMount/Insta360/VirtualCamera")) return false;
            root = recording; boat = body; antenna = boat.Find("GPS_Antenna"); mount = boat.Find("CameraMount");
            camera = mount.Find("Insta360"); viewer = camera.Find("VirtualCamera");
            timeline = null;
            return true;
        }
        internal void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Transform Node(string name, Transform parent)
            {
                var node = new GameObject(name);
                node.transform.SetParent(parent, false);
                return node.transform;
            }
            root = Node("FP_BlueBoat_Recording", null);
            root.gameObject.tag = "EditorOnly";
            Node("GeographicOrigin", root); Node("Trajectory", root);
            boat = Node("BlueBoat", root); Node("Model", boat);
            antenna = Node("GPS_Antenna", boat); mount = Node("CameraMount", boat);
            camera = Node("Insta360", mount); viewer = Node("VirtualCamera", camera);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create BlueBoat recording proxy");
            timeline = null;
        }
        internal void Move(FPVideoGpsTimeline data, int frame, Quaternion view, Quaternion? other = null)
        {
            if (!Ready || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (data != timeline)
            {
                timeline = data; track = Array.ConvertAll(data.frames, f => f.boat);
            }
            index = frame;
            var f = data.frames[frame];
            boat.SetLocalPositionAndRotation(f.boat, f.attitude);
            antenna.localPosition = Vector3.up * (data.options.height - data.options.offset.y);
            mount.SetLocalPositionAndRotation(Quaternion.Inverse(f.attitude) * (f.camera - f.boat), Quaternion.Inverse(f.attitude) * f.physical);
            viewer.localRotation = view;
            secondView = other;
            if (follow && SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.pivot = boat.position;
            SceneView.RepaintAll();
        }
        internal void Draw(FPVideoUnwrapSettings settings)
        {
            if (!Ready || timeline == null || EditorApplication.isPlayingOrWillChangePlaymode || Event.current.type != EventType.Repaint) return;
            if (trajectory)
            {
                using var path = new Handles.DrawingScope(root.localToWorldMatrix);
                // Bound Scene repaint work even when multiple frames share one fix.
                int step = Math.Max(1, track.Length / 2500);
                for (int j = 0; j < track.Length - 1;)
                {
                    int next = Math.Min(j + step, track.Length - 1);
                    if (j < index && next > index) next = index;
                    Handles.color = j < index ? Color.cyan : new Color(.9f, .75f, .35f);
                    Handles.DrawLine(track[j], track[next], 2);
                    j = next;
                }
            }
            using (new Handles.DrawingScope(Color.cyan, boat.localToWorldMatrix))
            {
                Handles.DrawWireCube(new Vector3(-.35f, 0, 0), new Vector3(.18f, .18f, 1.3f));
                Handles.DrawWireCube(new Vector3(.35f, 0, 0), new Vector3(.18f, .18f, 1.3f));
                Handles.ArrowHandleCap(0, Vector3.zero, Quaternion.identity, 1.2f, EventType.Repaint);
            }
            using (new Handles.DrawingScope(Color.green))
            {
                Handles.SphereHandleCap(0, antenna.position, Quaternion.identity, .12f, EventType.Repaint);
                Handles.DrawLine(antenna.position, camera.position);
            }
            if (forward)
            {
                using var lens = new Handles.DrawingScope(Color.yellow, camera.localToWorldMatrix);
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, .3f);
                Handles.ArrowHandleCap(0, Vector3.zero, Quaternion.identity, 1, EventType.Repaint);
            }
            if (!frustum) return;
            DrawView(settings, viewer.localToWorldMatrix, Color.white);
            if (settings.lensMode == FPVideoLensMode.Both && secondView.HasValue)
                DrawView(settings, camera.localToWorldMatrix * Matrix4x4.Rotate(secondView.Value), Color.cyan);
        }
        private static void DrawView(FPVideoUnwrapSettings settings, Matrix4x4 matrix, Color tint)
        {
            using var frame = new Handles.DrawingScope(tint, matrix);
            Handles.ArrowHandleCap(0, Vector3.zero, Quaternion.identity, 1.6f, EventType.Repaint);
            if (settings.projection == FPVideoProjection.Equirectangular)
            {
                Handles.DrawWireDisc(Vector3.zero, Vector3.up, 1);
                Handles.DrawWireDisc(Vector3.zero, Vector3.right, 1);
                return;
            }
            Vector3 prev = FPVideoVirtualCamera.Boundary(settings, 0) * 2;
            for (int i = 1; i <= 128; i++)
            {
                Vector3 p = FPVideoVirtualCamera.Boundary(settings, i) * 2;
                Handles.DrawLine(prev, p);
                if (i % 32 == 0) Handles.DrawLine(Vector3.zero, p);
                prev = p;
            }
        }
    }
}
