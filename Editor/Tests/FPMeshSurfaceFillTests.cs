// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md.


namespace FuzzPhyte.Utility.Editor.Tests
{
    using System.Collections.Generic;
    using FuzzPhyte.Utility.Editor.MeshTools;
    using NUnit.Framework;
    using UnityEngine;

    public class FPMeshSurfaceFillTests
    {
        private Mesh source, painted;
        private Material original, paint;

        [SetUp]
        public void Setup()
        {
            source = new Mesh();
            source.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up,
                Vector3.right, Vector3.one - Vector3.forward, Vector3.up, Vector3.forward };
            source.triangles = new[] { 0,1,2, 3,4,5, 0,6,1 };
            source.uv = new Vector2[7];
            source.uv2 = new[] { Vector2.one, Vector2.right, Vector2.up, Vector2.zero,
                Vector2.one, Vector2.right, Vector2.up };
            source.RecalculateNormals();
            original = new Material(Shader.Find("Hidden/InternalErrorShader"));
            paint = new Material(original);
        }

        [TearDown]
        public void Cleanup()
        {
            Object.DestroyImmediate(source);
            Object.DestroyImmediate(painted);
            Object.DestroyImmediate(original);
            Object.DestroyImmediate(paint);
        }

        [Test]
        public void FillCrossesExactSeamsButStopsAtCorners()
        {
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            int hit = fill.Pick(new Ray(new Vector3(.2f,.2f,2), Vector3.back));
            Assert.AreEqual(0, hit);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, fill.Select(hit, 5));
            var slots = new List<Material> { original };
            painted = fill.Paint(hit, 5, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { original, paint }, slots);
            CollectionAssert.AreEqual(new[] { 0,6,1 }, painted.GetTriangles(0));
            Assert.AreEqual(6, painted.GetTriangles(1).Length);
            Assert.AreEqual(1, source.subMeshCount);
            CollectionAssert.AreEqual(source.uv, painted.uv);
        }

        [Test]
        public void OppositeWallSidesPickIndependently()
        {
            source.Clear();
            source.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up,
                Vector3.forward, Vector3.forward + Vector3.right, Vector3.forward + Vector3.up };
            source.triangles = new[] { 0,2,1, 3,4,5 };
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            Assert.AreEqual(1, fill.Pick(new Ray(new Vector3(.2f,.2f,2), Vector3.back)));
            Assert.AreEqual(0, fill.Pick(new Ray(new Vector3(.2f,.2f,-2), Vector3.forward)));
        }

        [Test]
        public void ProjectionSplitsOnlyBoundaryAndKeepsLightmap()
        {
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.Scale(Vector3.one * 4));
            painted = fill.Paint(0, 5, paint, new List<Material> { original }, true, 2);
            Assert.AreEqual(9, painted.vertexCount);
            int corner = painted.GetTriangles(1)[1];
            Assert.AreEqual(new Vector2(2,0), painted.uv[corner]);
            Assert.AreEqual(Vector2.zero, painted.uv[1]);
            Assert.AreEqual(source.uv2[1], painted.uv2[corner]);
            Assert.AreEqual(7, source.vertexCount);
        }

        [Test]
        public void StopsAtSubmeshAndMergesIntoExistingSlot()
        {
            source.subMeshCount = 2;
            source.SetTriangles(new[] { 0,1,2 }, 0);
            source.SetTriangles(new[] { 3,4,5, 0,6,1 }, 1);
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            Assert.AreEqual(1, fill.Select(0, 5).Count);
            var slots = new List<Material> { original, paint };
            painted = fill.Paint(0, 5, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { paint }, slots);
            Assert.AreEqual(1, painted.subMeshCount);
            Assert.AreEqual(9, painted.triangles.Length);
        }
    }
}
