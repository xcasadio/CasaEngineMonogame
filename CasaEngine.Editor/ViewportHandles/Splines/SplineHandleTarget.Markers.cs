#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// The markers: named positions, attached to no point.
internal sealed partial class SplineHandleTarget
{
    private static void CollectMarkerHandles(Spline spline, in Matrix world, bool canMove, List<ViewportHandle> handles)
    {
    }

    private static bool TryGetMarkerPosition(Spline spline, ViewportHandleId id, out Vector3 position)
    {
        position = default;
        return false;
    }

    private bool MoveMarker(Spline spline, int index, Vector3 delta) => false;

    private static bool CanEditMarker(Spline spline, ViewportHandleId? selected, out string reason)
    {
        reason = "Editing markers is not available.";
        return false;
    }

    private static ViewportHandleId? InsertMarkerAfter(Spline spline, int index) => null;

    private static ViewportHandleId? DeleteMarker(Spline spline, int index) => null;
}
