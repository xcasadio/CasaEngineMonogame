#nullable enable
using System;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using static CasaEngine.Core.Math.Extensions.MathUtils;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// Insert, delete, open and close. The spline itself accepts any number of points; the minimums are a rule of this tool, so that
// a curve never loses its last segment by a key press.
internal sealed partial class SplineHandleTarget
{
    private const int MinOpenPoints = 2;
    private const int MinClosedPoints = 3;

    private static bool CanInsertPoint(Spline spline, ViewportHandleId? selected, out string reason)
        => IsSelectedPoint(spline, selected, out reason);

    private static bool CanDeletePoint(Spline spline, ViewportHandleId? selected, out string reason)
    {
        if (!IsSelectedPoint(spline, selected, out reason))
        {
            return false;
        }

        int minimum = spline.Closed ? MinClosedPoints : MinOpenPoints;
        if (spline.PointCount <= minimum)
        {
            reason = spline.Closed ? "A closed spline needs three points." : "A spline needs two points.";
            return false;
        }

        return true;
    }

    private static bool CanToggleClosed(Spline spline, out string reason)
    {
        if (!spline.Closed && spline.PointCount < MinClosedPoints)
        {
            reason = "A closed spline needs three points.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static ViewportHandleId? InsertPointAfter(Spline spline, int index)
    {
        if (index < spline.SegmentCount)
        {
            return new ViewportHandleId(PointKind, spline.SplitSegment(index, 0.5f));
        }

        // After the end of an open curve, by the same step as the last segment.
        Vector3 end = spline.GetPoint(index).Position;
        Vector3 step = index > 0 ? end - spline.GetPoint(index - 1).Position : Vector3.UnitX;
        if (!IsFinite(end + step))
        {
            step = Vector3.Zero;
        }

        Vector3 tangent = spline.Interpolation == SplineInterpolation.Bezier ? step / 3f : Vector3.Zero;
        spline.AddPoint(new SplinePoint(end + step, Vector3.Zero - tangent, tangent));
        return new ViewportHandleId(PointKind, spline.PointCount - 1);
    }

    private static ViewportHandleId? DeletePoint(Spline spline, int index)
    {
        spline.RemovePoint(index);
        return new ViewportHandleId(PointKind, Math.Max(index - 1, 0));
    }

    private static bool IsSelectedPoint(Spline spline, ViewportHandleId? selected, out string reason)
    {
        if (selected is not { Kind: PointKind } id || (uint)id.Index >= (uint)spline.PointCount)
        {
            reason = "Select a point or a marker first.";
            return false;
        }

        reason = string.Empty;
        return true;
    }
}
