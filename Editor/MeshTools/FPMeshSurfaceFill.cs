// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md.


[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("com.fuzzphyte.utility.editor.tests")]

namespace FuzzPhyte.Utility.Editor.MeshTools
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed class FPMeshSurfaceFill
    {
        private readonly Mesh source;
        private readonly Vector3[] points;
        private readonly int[] indices;
        private readonly int[] slots;
        private readonly Vector3[] normals;
        private readonly int[] welded;
        private readonly Dictionary<(int, int), List<int>> edges = new();

        internal FPMeshSurfaceFill(Mesh mesh, Matrix4x4 transform)
        {
            source = mesh;
            points = mesh.vertices;
            welded = new int[points.Length];
            var positions = new Dictionary<Vector3, int>();
            for (int i = 0; i < points.Length; i++)
            {
                // Match exact CAD seam positions for adjacency only. Never weld the output.
                if (!positions.TryGetValue(points[i], out int id))
                    positions.Add(points[i], id = i);
                welded[i] = id;
                points[i] = transform.MultiplyPoint3x4(points[i]);
            }

            indices = mesh.triangles;
            slots = new int[indices.Length / 3];
            normals = new Vector3[slots.Length];
            int face = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int end = face + (int)mesh.GetIndexCount(s) / 3;
                for (; face < end; face++)
                {
                    slots[face] = s;
                    Vector3 a = Point(face, 0);
                    Vector3 cross = Vector3.Cross(Point(face, 1) - a, Point(face, 2) - a);
                    float length = cross.magnitude;
                    if (length == 0) continue;
                    normals[face] = cross / length;
                    for (int k = 0; k < 3; k++)
                    {
                        var edge = Edge(face, k);
                        if (!edges.TryGetValue(edge, out var list))
                            edges.Add(edge, list = new List<int>(2));
                        list.Add(face);
                    }
                }
            }
        }

        private (int, int) Edge(int face, int k)
        {
            int a = welded[indices[3 * face + k]];
            int b = welded[indices[3 * face + (k + 1) % 3]];
            return a < b ? (a, b) : (b, a);
        }

        internal Vector3 Point(int face, int k) => points[indices[3 * face + k]];

        internal int Pick(Ray ray)
        {
            int hit = -1;
            float nearest = float.PositiveInfinity;
            for (int f = 0; f < slots.Length; f++)
            {
                Vector3 n = normals[f];
                float d = Vector3.Dot(ray.direction, n);
                if (Mathf.Abs(d) < 1e-7f) continue;
                Vector3 a = Point(f, 0);
                float t = Vector3.Dot(a - ray.origin, n) / d;
                if (t < 0 || t >= nearest) continue;
                Vector3 b = Point(f, 1), c = Point(f, 2), p = ray.GetPoint(t);
                if (Vector3.Dot(Vector3.Cross(b - a, p - a), n) < 0 ||
                    Vector3.Dot(Vector3.Cross(c - b, p - b), n) < 0 ||
                    Vector3.Dot(Vector3.Cross(a - c, p - c), n) < 0) continue;
                hit = f;
                nearest = t;
            }
            return hit;
        }

        internal HashSet<int> Select(int seed, float degrees, HashSet<int> blocked = null)
        {
            if (blocked != null && blocked.Contains(seed)) return new HashSet<int>();
            var result = new HashSet<int> { seed };
            var pending = new Stack<int>();
            pending.Push(seed);
            float threshold = Mathf.Cos(degrees * Mathf.Deg2Rad);
            while (pending.Count > 0)
            {
                int f = pending.Pop();
                for (int k = 0; k < 3; k++)
                {
                    foreach (int next in edges[Edge(f, k)])
                    {
                        // Compare to the original face so a fillet cannot walk around a corner.
                        if (slots[next] == slots[seed] && (blocked == null || !blocked.Contains(next)) &&
                            Vector3.Dot(normals[next], normals[seed]) >= threshold - 1e-6f &&
                            result.Add(next)) pending.Push(next);
                    }
                }
            }
            return result;
        }

        internal Mesh Paint(IReadOnlyDictionary<int, int> selected, Material paint, List<Material> materials,
            bool planar, float tileSize)
        {
            if (selected.Count == 0) throw new ArgumentException("Select at least one triangle.");
            var output = UnityEngine.Object.Instantiate(source);
            try
            {
                output.name = source.name;
                int to = materials.IndexOf(paint);
                if (to < 0)
                {
                    // Reuse a fully painted slot before adding a new material.
                    var counts = new int[materials.Count];
                    foreach (int face in selected.Keys) counts[slots[face]]++;
                    for (int s = 0; s < counts.Length; s++)
                    {
                        if (counts[s] == 0 || counts[s] != source.GetIndexCount(s) / 3) continue;
                        to = s;
                        break;
                    }
                    if (to < 0)
                    {
                        to = materials.Count;
                        materials.Add(paint);
                    }
                    else materials[to] = paint;
                }

                int[] triangles = (int[])indices.Clone();
                if (planar) Project(output, triangles, selected, tileSize);
                var groups = new List<int>[materials.Count];
                for (int s = 0; s < groups.Length; s++) groups[s] = new List<int>();
                for (int f = 0; f < slots.Length; f++)
                {
                    var group = groups[selected.ContainsKey(f) ? to : slots[f]];
                    for (int k = 0; k < 3; k++) group.Add(triangles[3 * f + k]);
                }
                // Keep pre-existing empty slots. Only retire submeshes emptied by this paint.
                for (int s = source.subMeshCount - 1; s >= 0; s--)
                {
                    if (groups[s].Count != 0 || source.GetIndexCount(s) == 0) continue;
                    materials.RemoveAt(s);
                    UnityEditor.ArrayUtility.RemoveAt(ref groups, s);
                }
                output.subMeshCount = groups.Length;
                for (int s = 0; s < groups.Length; s++) output.SetTriangles(groups[s], s);
                if (planar && output.HasVertexAttribute(VertexAttribute.Normal))
                    output.RecalculateTangents();
                return output;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(output);
                throw;
            }
        }

        private void Project(Mesh mesh, int[] triangles, IReadOnlyDictionary<int, int> selected, float tile)
        {
            var used = new HashSet<int>();
            for (int i = 0; i < indices.Length; i++)
                if (!selected.ContainsKey(i / 3)) used.Add(indices[i]);

            var copies = new List<int>();
            // Shared corners need a separate UV for each projection plane.
            var mapped = new Dictionary<(int vertex, Vector3 normal), int>();
            for (int f = 0; f < slots.Length; f++)
            {
                if (!selected.TryGetValue(f, out int seed)) continue;
                for (int i = 3 * f; i < 3 * f + 3; i++)
                {
                    int v = indices[i];
                    var key = (v, normals[seed]);
                    if (!mapped.TryGetValue(key, out int dest))
                    {
                        dest = v;
                        if (!used.Add(v))
                        {
                            dest = points.Length + copies.Count;
                            copies.Add(v);
                        }
                        mapped.Add(key, dest);
                    }
                    triangles[i] = dest;
                }
            }

            if (points.Length + copies.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = Extend(source.vertices, copies);
            if (source.HasVertexAttribute(VertexAttribute.Normal)) mesh.normals = Extend(source.normals, copies);
            if (source.HasVertexAttribute(VertexAttribute.Color)) mesh.colors = Extend(source.colors, copies);
            for (int channel = 0; channel < 8; channel++)
            {
                var attribute = (VertexAttribute)((int)VertexAttribute.TexCoord0 + channel);
                if (channel != 0 && !source.HasVertexAttribute(attribute)) continue;
                var uv = new List<Vector4>();
                source.GetUVs(channel, uv);
                if (uv.Count == 0) uv.AddRange(new Vector4[points.Length]);
                foreach (int index in copies) uv.Add(uv[index]);
                if (channel == 0)
                {
                    foreach (var pair in mapped)
                    {
                        Vector3 n = pair.Key.normal;
                        Vector3 u = Vector3.Cross(Mathf.Abs(n.y) > 0.99f ? Vector3.forward : Vector3.up, n).normalized;
                        Vector3 vAxis = Vector3.Cross(n, u);
                        Vector3 p = points[pair.Key.vertex] / tile;
                        Vector4 value = uv[pair.Value];
                        value.x = Vector3.Dot(p, u);
                        value.y = Vector3.Dot(p, vAxis);
                        uv[pair.Value] = value;
                    }
                }
                int size = source.HasVertexAttribute(attribute) ? source.GetVertexAttributeDimension(attribute) : 2;
                if (size == 4) mesh.SetUVs(channel, uv);
                else if (size == 3) mesh.SetUVs(channel, uv.ConvertAll(x => (Vector3)x));
                else mesh.SetUVs(channel, uv.ConvertAll(x => (Vector2)x));
            }
        }

        private static T[] Extend<T>(T[] values, List<int> copies)
        {
            int start = values.Length;
            Array.Resize(ref values, start + copies.Count);
            for (int i = 0; i < copies.Count; i++) values[start + i] = values[copies[i]];
            return values;
        }
    }
}
