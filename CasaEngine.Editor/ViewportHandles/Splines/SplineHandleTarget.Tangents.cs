#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// The tangents of the selected point of a Bezier curve.
internal sealed partial class SplineHandleTarget
{
    private static void CollectTangentHandles(
        Spline spline, in Matrix world, bool canMove, ViewportHandleId? selected, List<ViewportHandle> handles)
    {
    }

    private static void CollectTangentLines(Spline spline, in Matrix world, ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
    }

    private static bool TryGetTangentPosition(Spline spline, ViewportHandleId id, out Vector3 position)
    {
        position = default;
        return false;
    }

    private bool MoveTangent(Spline spline, ViewportHandleId id, Vector3 delta) => false;

    private static bool CanAlignTangents(Spline spline, ViewportHandleId? selected, out string reason)
    {
        reason = "Aligning tangents is not available.";
        return false;
    }

    private static void AlignTangents(Spline spline, ViewportHandleId selected)
    {
    }
}
