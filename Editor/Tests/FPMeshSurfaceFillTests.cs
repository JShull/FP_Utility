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
            painted = fill.Paint(PickSurface(fill, hit).Selected, paint, slots, false, 1);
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
            painted = fill.Paint(PickSurface(fill, 0).Selected, paint, new List<Material> { original }, true, 2);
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
            painted = fill.Paint(PickSurface(fill, 0).Selected, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { paint }, slots);
            Assert.AreEqual(1, painted.subMeshCount);
            Assert.AreEqual(9, painted.triangles.Length);
        }

        private static FPMeshSurfaceSelection PickSurface(FPMeshSurfaceFill fill, int face)
        {
            var selection = new FPMeshSurfaceSelection(fill);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Add);
            selection.Dab(face, 5);
            return selection;
        }

        [Test]
        public void SmartDragThenTriangleRemovalPaintsExactlyTheRemainingFaces()
        {
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            selection.Dab(2, 5);
            selection.Dab(-1, 5);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Remove);
            selection.Dab(0, 5);
            selection.Dab(0, 5);
            selection.AdjustLastFill(45);
            var slots = new List<Material> { original };
            painted = fill.Paint(selection.Selected, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { 0,1,2 }, painted.GetTriangles(0));
            CollectionAssert.AreEqual(new[] { 3,4,5, 0,6,1 }, painted.GetTriangles(1));
            selection.UndoStroke();
            Assert.AreEqual(3, selection.Selected.Count);
            selection.UndoStroke();
            Assert.IsEmpty(selection.Selected);
        }

        [Test]
        public void MaskCutsFillAndSurvivesToolChangesUntilUnmasked()
        {
            source.triangles = new[] { 0,1,2, 1,4,2, 4,1,6 };
            var vertices = source.vertices;
            vertices[6] = Vector3.right * 2;
            source.vertices = vertices;
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            Assert.AreEqual(3, selection.Selected.Count);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Mask);
            selection.Dab(1, 5);
            CollectionAssert.AreEquivalent(new[] { 0, 2 }, selection.Selected.Keys);
            selection.Clear(false);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Add);
            selection.Dab(0, 5);
            selection.Dab(1, 5);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Add);
            selection.Dab(1, 5);
            CollectionAssert.AreEqual(new[] { 0 }, selection.Selected.Keys);
            CollectionAssert.AreEqual(new[] { 1 }, selection.Mask);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Unmask);
            selection.Dab(1, 5);
            Assert.IsEmpty(selection.Mask);
            Assert.AreEqual(1, selection.Selected.Count);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Add);
            selection.Dab(0, 5);
            Assert.AreEqual(3, selection.Selected.Count);
        }

        [Test]
        public void AngleReplaysOnlyLastFillAndPreservesEarlierTriangle()
        {
            var vertices = source.vertices;
            vertices[4].z = 0.2f;
            source.vertices = vertices;
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = new FPMeshSurfaceSelection(fill);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Add);
            selection.Dab(2, 5);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Add);
            selection.Dab(0, 5);
            CollectionAssert.AreEquivalent(new[] { 0, 2 }, selection.Selected.Keys);
            selection.AdjustLastFill(30);
            Assert.AreEqual(3, selection.Selected.Count);
            selection.AdjustLastFill(0);
            CollectionAssert.AreEquivalent(new[] { 0, 2 }, selection.Selected.Keys);
        }

        [Test]
        public void SurfaceMaskClearAndUndoRestorePreviousGroup()
        {
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Mask);
            selection.Dab(1, 5);
            Assert.IsEmpty(selection.Selected);
            selection.Clear(true);
            Assert.IsEmpty(selection.Mask);
            selection.UndoStroke();
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, selection.Mask);
            selection.UndoStroke();
            Assert.IsEmpty(selection.Mask);
            CollectionAssert.AreEquivalent(new[] { 0, 1 }, selection.Selected.Keys);
        }

        [Test]
        public void MultipleSlotsMergeIntoOneMaterialWithoutChangingUntouchedFaces()
        {
            source.subMeshCount = 3;
            source.SetTriangles(new[] { 0,1,2 }, 0);
            source.SetTriangles(new[] { 3,4,5 }, 1);
            source.SetTriangles(new[] { 0,6,1 }, 2);
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            selection.BeginStroke(FPSurfaceBrush.SmartFill, FPSurfaceAction.Add);
            selection.Dab(2, 5);
            var slots = new List<Material> { original, original, original };
            painted = fill.Paint(selection.Selected, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { paint, original }, slots);
            CollectionAssert.AreEqual(new[] { 0,1,2, 0,6,1 }, painted.GetTriangles(0));
            CollectionAssert.AreEqual(new[] { 3,4,5 }, painted.GetTriangles(1));
            Assert.AreEqual(3, source.subMeshCount);
        }

        [Test]
        public void MaskedTriangleKeepsOriginalSlotWhenPaintingAcrossPartialSubmeshes()
        {
            source.subMeshCount = 2;
            source.SetTriangles(new[] { 0,1,2, 3,4,5 }, 0);
            source.SetTriangles(new[] { 0,6,1, 0,2,6 }, 1);
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Mask);
            selection.Dab(1, 5);
            selection.BeginStroke(FPSurfaceBrush.Triangle, FPSurfaceAction.Add);
            selection.Dab(2, 5);
            var slots = new List<Material> { original, null };
            painted = fill.Paint(selection.Selected, paint, slots, false, 1);
            CollectionAssert.AreEqual(new[] { original, null, paint }, slots);
            CollectionAssert.AreEqual(new[] { 3,4,5 }, painted.GetTriangles(0));
            CollectionAssert.AreEqual(new[] { 0,2,6 }, painted.GetTriangles(1));
            CollectionAssert.AreEqual(new[] { 0,1,2, 0,6,1 }, painted.GetTriangles(2));
        }

        [Test]
        public void PerpendicularSelectionsGetSeparateNondegenerateProjectionPlanes()
        {
            var fill = new FPMeshSurfaceFill(source, Matrix4x4.identity);
            var selection = PickSurface(fill, 0);
            selection.Dab(2, 5);
            painted = fill.Paint(selection.Selected, paint, new List<Material> { original }, true, 1);
            Assert.AreEqual(1, painted.subMeshCount);
            Assert.AreEqual(9, painted.vertexCount);
            var indices = painted.triangles;
            var uv = painted.uv;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = uv[indices[i]];
                var b = uv[indices[i + 1]];
                var c = uv[indices[i + 2]];
                Assert.AreEqual(1, Vector3.Cross(b - a, c - a).magnitude, 0.001f);
            }
        }
    }
}
