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

    internal enum FPSurfaceBrush { SmartFill, Triangle }
    internal enum FPSurfaceAction { Add, Remove, Mask, Unmask }

    internal sealed class FPMeshSurfaceSelection
    {
        // Nonnegative values identify the original pick for planar mapping.
        private const int Unselected = -1;
        private const int Masked = -2;
        private readonly Dictionary<int, int> selected = new();
        private readonly HashSet<int> mask = new();
        private readonly FPMeshSurfaceFill fill;
        private readonly Stack<Stroke> history = new();
        private Stroke current;

        private sealed class Stroke
        {
            public FPSurfaceBrush Brush;
            public FPSurfaceAction Action;
            public readonly List<int> Seeds = new();
            public readonly Dictionary<int, int> Before = new();
        }

        internal FPMeshSurfaceSelection(FPMeshSurfaceFill fill) => this.fill = fill;
        internal IReadOnlyDictionary<int, int> Selected => selected;
        internal IReadOnlyCollection<int> Mask => mask;
        internal bool CanUndo => history.Count > 0;

        internal void BeginStroke(FPSurfaceBrush brush, FPSurfaceAction action)
        {
            current = new Stroke { Brush = brush, Action = action };
        }

        internal void Dab(int seed, float angle)
        {
            if (seed < 0 || current.Before.ContainsKey(seed)) return;
            int count = current.Before.Count;
            Apply(current, seed, angle);
            if (current.Before.Count == count) return;
            if (count == 0) history.Push(current);
            current.Seeds.Add(seed);
        }

        private void Apply(Stroke stroke, int seed, float angle)
        {
            if (stroke.Brush == FPSurfaceBrush.Triangle)
            {
                Edit(stroke, seed, seed);
                return;
            }

            bool respectMask = stroke.Action == FPSurfaceAction.Add || stroke.Action == FPSurfaceAction.Remove;
            foreach (int face in fill.Select(seed, angle, respectMask ? mask : null))
                Edit(stroke, face, seed);
        }

        private void Edit(Stroke stroke, int face, int seed)
        {
            int before = selected.TryGetValue(face, out int projection) ? projection :
                mask.Contains(face) ? Masked : Unselected;
            int after = stroke.Action switch
            {
                FPSurfaceAction.Add when before == Unselected => seed,
                FPSurfaceAction.Remove when before >= 0 => Unselected,
                FPSurfaceAction.Mask => Masked,
                FPSurfaceAction.Unmask when before == Masked => Unselected,
                _ => before
            };
            if (before == after) return;
            stroke.Before.Add(face, before);
            Set(face, after);
        }

        private void Set(int face, int value)
        {
            if (value >= 0) selected[face] = value;
            else selected.Remove(face);
            if (value == Masked) mask.Add(face);
            else mask.Remove(face);
        }

        internal void Clear(bool clearMask)
        {
            BeginStroke(FPSurfaceBrush.Triangle, clearMask ? FPSurfaceAction.Unmask : FPSurfaceAction.Remove);
            var faces = clearMask ? new List<int>(mask) : new List<int>(selected.Keys);
            foreach (int face in faces) Edit(current, face, face);
            if (faces.Count > 0) history.Push(current);
        }

        internal void UndoStroke()
        {
            if (!CanUndo) return;
            foreach (var pair in history.Pop().Before) Set(pair.Key, pair.Value);
            current = null;
        }

        internal void AdjustLastFill(float angle)
        {
            if (!CanUndo || history.Peek().Brush != FPSurfaceBrush.SmartFill) return;
            Stroke stroke = history.Peek();
            foreach (var pair in stroke.Before) Set(pair.Key, pair.Value);
            stroke.Before.Clear();
            foreach (int seed in stroke.Seeds) Apply(stroke, seed, angle);
        }
    }
}
