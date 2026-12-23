#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// Insert, delete, open and close.
internal sealed partial class SplineHandleTarget
{
    private static bool CanInsertPoint(Spline spline, ViewportHandleId? selected, out string reason)
    {
        reason = "Inserting a point is not available.";
        return false;
    }

    private static bool CanDeletePoint(Spline spline, ViewportHandleId? selected, out string reason)
    {
        reason = "Deleting a point is not available.";
        return false;
    }

    private static bool CanToggleClosed(Spline spline, out string reason)
    {
        reason = "Opening or closing the spline is not available.";
        return false;
    }

    private static ViewportHandleId? InsertPointAfter(Spline spline, int index) => null;

    private static ViewportHandleId? DeletePoint(Spline spline, int index) => null;
}
