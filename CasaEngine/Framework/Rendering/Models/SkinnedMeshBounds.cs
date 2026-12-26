using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The bounds of a skinned mesh in its current pose. Each mesh keeps one box per skinning palette slot, around the
/// bind-space vertices that slot weighs (plus the farthest reach of the mesh morph targets); a pose moves each box by its
/// palette matrix. Linear blend skinning puts a vertex inside the union of these moved boxes, so the result encloses the
/// drawn mesh; dual quaternion skinning stays close to it.
/// </summary>
internal static class SkinnedMeshBounds
{
    /// <summary>The palette index of the box that holds the vertices no slot weighs: it is moved by the mesh world only.</summary>
    internal const int UnweightedPaletteIndex = -1;

    internal readonly struct JointBox
    {
        public JointBox(int paletteIndex, BoundingBox box)
        {
            PaletteIndex = paletteIndex;
            Box = box;
        }

        public int PaletteIndex { get; }

        public BoundingBox Box { get; }
    }

    /// <summary>
    /// Builds the boxes of each mesh of <paramref name="meshes"/>, indexed like it; a mesh without vertices gets null.
    /// Vertex positions are those the skinning shader reads, offset by the sum of the positive, then of the negative,
    /// moves of the morph targets of the mesh (a target holds absolute positions: its move is target minus vertex, as
    /// <see cref="MorphVertexApplicator"/> applies it), so any target weight in [0, 1] stays inside.
    /// </summary>
    internal static JointBox[][] Build(RiggedModel.RiggedModelMesh[] meshes, IReadOnlyList<MorphTarget> morphTargets, int paletteLength)
    {
        ArgumentNullException.ThrowIfNull(meshes);
        ArgumentNullException.ThrowIfNull(morphTargets);

        var result = new JointBox[meshes.Length][];
        var slotBoxes = new BoundingBox[paletteLength + 1];
        var slotUsed = new bool[paletteLength + 1];

        for (var meshIndex = 0; meshIndex < meshes.Length; meshIndex++)
        {
            var vertices = meshes[meshIndex]?.Vertices;
            if (vertices == null || vertices.Length == 0)
            {
                continue;
            }

            Array.Clear(slotUsed);
            for (var vertexIndex = 0; vertexIndex < vertices.Length; vertexIndex++)
            {
                ref readonly var vertex = ref vertices[vertexIndex];
                GetMorphReach(morphTargets, meshIndex, vertexIndex, vertex.Position, out var negativeReach, out var positiveReach);
                var low = vertex.Position + negativeReach;
                var high = vertex.Position + positiveReach;

                var weighted = false;
                weighted |= AddToSlot(slotBoxes, slotUsed, paletteLength, vertex.BlendIndices.X, vertex.BlendWeights.X, low, high);
                weighted |= AddToSlot(slotBoxes, slotUsed, paletteLength, vertex.BlendIndices.Y, vertex.BlendWeights.Y, low, high);
                weighted |= AddToSlot(slotBoxes, slotUsed, paletteLength, vertex.BlendIndices.Z, vertex.BlendWeights.Z, low, high);
                weighted |= AddToSlot(slotBoxes, slotUsed, paletteLength, vertex.BlendIndices.W, vertex.BlendWeights.W, low, high);
                if (!weighted)
                {
                    AddPoints(slotBoxes, slotUsed, paletteLength, low, high);
                }
            }

            var count = 0;
            for (var slot = 0; slot < slotUsed.Length; slot++)
            {
                if (slotUsed[slot])
                {
                    count++;
                }
            }

            var boxes = new JointBox[count];
            var boxIndex = 0;
            for (var slot = 0; slot < slotUsed.Length; slot++)
            {
                if (slotUsed[slot])
                {
                    boxes[boxIndex++] = new JointBox(slot == paletteLength ? UnweightedPaletteIndex : slot, slotBoxes[slot]);
                }
            }

            result[meshIndex] = boxes;
        }

        return result;
    }

    /// <summary>
    /// Expands <paramref name="bounds"/> by the boxes of one mesh moved by the <paramref name="palette"/> of the pose, then by
    /// <paramref name="meshWorld"/> (the order of the skinning shader: bone, then world).
    /// </summary>
    internal static void Expand(JointBox[] boxes, Matrix[] palette, Matrix meshWorld, ref BoundingBox bounds, ref bool hasBounds)
    {
        for (var boxIndex = 0; boxIndex < boxes.Length; boxIndex++)
        {
            var paletteIndex = boxes[boxIndex].PaletteIndex;
            var transform = paletteIndex >= 0 && palette != null && paletteIndex < palette.Length
                ? palette[paletteIndex] * meshWorld
                : meshWorld;
            var moved = boxes[boxIndex].Box.Transform(transform);

            if (!hasBounds)
            {
                bounds = moved;
                hasBounds = true;
            }
            else
            {
                bounds.ExpandBy(moved);
            }
        }
    }

    /// <summary>
    /// Lowers <paramref name="nearest"/> to the distance at which <paramref name="ray"/> meets a box of one mesh in its pose,
    /// moved as <see cref="Expand"/> moves them. A box that holds the origin of the ray is left out. Finer than the bounds of
    /// the whole mesh, for a pick in an editor.
    /// </summary>
    internal static void Intersect(JointBox[] boxes, Matrix[] palette, Matrix meshWorld, in Ray ray, ref float nearest)
    {
        for (var boxIndex = 0; boxIndex < boxes.Length; boxIndex++)
        {
            var paletteIndex = boxes[boxIndex].PaletteIndex;
            var transform = paletteIndex >= 0 && palette != null && paletteIndex < palette.Length
                ? palette[paletteIndex] * meshWorld
                : meshWorld;
            var moved = boxes[boxIndex].Box.Transform(transform);
            if (moved.Contains(ray.Position) == ContainmentType.Disjoint && ray.Intersects(moved) is { } distance && distance < nearest)
            {
                nearest = distance;
            }
        }
    }

    private static bool AddToSlot(BoundingBox[] slotBoxes, bool[] slotUsed, int paletteLength, float index, float weight, Vector3 low, Vector3 high)
    {
        if (!(weight > 0f))
        {
            return false;
        }

        var slot = (int)index;
        if (slot < 0 || slot >= paletteLength)
        {
            return false;
        }

        AddPoints(slotBoxes, slotUsed, slot, low, high);
        return true;
    }

    private static void AddPoints(BoundingBox[] slotBoxes, bool[] slotUsed, int slot, Vector3 low, Vector3 high)
    {
        if (!slotUsed[slot])
        {
            slotBoxes[slot] = new BoundingBox(Vector3.Min(low, high), Vector3.Max(low, high));
            slotUsed[slot] = true;
            return;
        }

        slotBoxes[slot].Min = Vector3.Min(slotBoxes[slot].Min, Vector3.Min(low, high));
        slotBoxes[slot].Max = Vector3.Max(slotBoxes[slot].Max, Vector3.Max(low, high));
    }

    private static void GetMorphReach(IReadOnlyList<MorphTarget> morphTargets, int meshIndex, int vertexIndex, Vector3 position, out Vector3 negativeReach, out Vector3 positiveReach)
    {
        negativeReach = Vector3.Zero;
        positiveReach = Vector3.Zero;
        for (var targetIndex = 0; targetIndex < morphTargets.Count; targetIndex++)
        {
            var target = morphTargets[targetIndex];
            if (target.MeshIndex != meshIndex || target.Positions == null || vertexIndex >= target.Positions.Count)
            {
                continue;
            }

            var delta = target.Positions[vertexIndex] - position;
            negativeReach += Vector3.Min(delta, Vector3.Zero);
            positiveReach += Vector3.Max(delta, Vector3.Zero);
        }
    }
}
