#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using static CasaEngine.Core.Math.Extensions.MathUtils;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// The tangents of the selected point of a Bezier curve. Two tangents opposed when a drag starts stay opposed; two broken ones
// move alone until the "align" action joins them again.
internal sealed partial class SplineHandleTarget
{
    private const double OpposedToleranceRadians = 0.1 * Math.PI / 180.0;

    private static void CollectTangentHandles(
        Spline spline, in Matrix world, bool canMove, ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        if (GetTangentPoint(spline, selected) is not { } index)
        {
            return;
        }

        SplinePoint point = spline.GetPoint(index);
        handles.Add(new ViewportHandle(
            new ViewportHandleId(TangentInKind, index), Vector3.Transform(point.Position + point.TangentIn, world), ViewportHandleStyle.Secondary, canMove));
        handles.Add(new ViewportHandle(
            new ViewportHandleId(TangentOutKind, index), Vector3.Transform(point.Position + point.TangentOut, world), ViewportHandleStyle.Secondary, canMove));
    }

    private static void CollectTangentLines(Spline spline, in Matrix world, ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
        if (GetTangentPoint(spline, selected) is not { } index)
        {
            return;
        }

        SplinePoint point = spline.GetPoint(index);
        Vector3 center = Vector3.Transform(point.Position, world);
        lines.Add(new ViewportHandleLine(center, Vector3.Transform(point.Position + point.TangentIn, world), ViewportHandleLineStyle.Guide));
        lines.Add(new ViewportHandleLine(center, Vector3.Transform(point.Position + point.TangentOut, world), ViewportHandleLineStyle.Guide));
    }

    private static bool TryGetTangentPosition(Spline spline, ViewportHandleId id, out Vector3 position)
    {
        if (GetTangentPoint(spline, id) is not { } index)
        {
            position = default;
            return false;
        }

        SplinePoint point = spline.GetPoint(index);
        position = point.Position + (id.Kind == TangentInKind ? point.TangentIn : point.TangentOut);
        return true;
    }

    private bool MoveTangent(Spline spline, ViewportHandleId id, Vector3 delta)
    {
        if (!_hasMoveStart)
        {
            _startPoint = spline.GetPoint(id.Index);
        }

        bool isIn = id.Kind == TangentInKind;
        Vector3 dragged = Offset(isIn ? _startPoint.TangentIn : _startPoint.TangentOut, delta);
        Vector3 other = isIn ? _startPoint.TangentOut : _startPoint.TangentIn;
        if (delta != Vector3.Zero && AreOpposed(_startPoint.TangentIn, _startPoint.TangentOut))
        {
            other = Opposite(dragged, other.Length(), other);
        }

        if (!IsFinite(dragged) || !IsFinite(other))
        {
            return false;
        }

        spline.SetPoint(id.Index, WithTangents(_startPoint, isIn, dragged, other));
        return true;
    }

    private static bool CanAlignTangents(Spline spline, ViewportHandleId? selected, out string reason)
    {
        if (spline.Interpolation != SplineInterpolation.Bezier)
        {
            reason = "Only a Bezier spline has tangents.";
            return false;
        }

        if (GetTangentPoint(spline, selected) is not { } index)
        {
            reason = "Select a point or a tangent first.";
            return false;
        }

        SplinePoint point = spline.GetPoint(index);
        if (point.TangentIn == Vector3.Zero && point.TangentOut == Vector3.Zero)
        {
            reason = "Both tangents of the point are zero.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    // The selected tangent keeps its place, the outgoing one when the point is selected; the other turns and keeps its length. A
    // zero tangent has no direction to give: the other one leads, and it takes the opposite of it.
    private static void AlignTangents(Spline spline, ViewportHandleId selected)
    {
        SplinePoint point = spline.GetPoint(selected.Index);
        bool isIn = selected.Kind == TangentInKind;
        if ((isIn ? point.TangentIn : point.TangentOut) == Vector3.Zero)
        {
            isIn = !isIn;
        }

        Vector3 leader = isIn ? point.TangentIn : point.TangentOut;
        Vector3 other = isIn ? point.TangentOut : point.TangentIn;
        float length = other == Vector3.Zero ? leader.Length() : other.Length();
        spline.SetPoint(selected.Index, WithTangents(point, isIn, leader, Opposite(leader, length, other)));
    }

    // The point whose tangents are shown: the selected one, or the one of the selected tangent.
    private static int? GetTangentPoint(Spline spline, ViewportHandleId? selected)
        => spline.Interpolation == SplineInterpolation.Bezier
           && selected is { Kind: PointKind or TangentInKind or TangentOutKind } id
           && (uint)id.Index < (uint)spline.PointCount
            ? id.Index
            : null;

    private static SplinePoint WithTangents(in SplinePoint point, bool isIn, Vector3 side, Vector3 other)
        => isIn ? point with { TangentIn = side, TangentOut = other } : point with { TangentIn = other, TangentOut = side };

    private static Vector3 Opposite(Vector3 direction, float length, Vector3 fallback)
    {
        float directionLength = direction.Length();
        return directionLength > 0f && float.IsFinite(directionLength) ? direction * (-length / directionLength) : fallback;
    }

    // In double: near 180 degrees, the dot product of floats alone cannot tell a tenth of a degree.
    private static bool AreOpposed(Vector3 left, Vector3 right)
    {
        if (left == Vector3.Zero || right == Vector3.Zero)
        {
            return false;
        }

        double x = (double)left.Y * right.Z - (double)left.Z * right.Y;
        double y = (double)left.Z * right.X - (double)left.X * right.Z;
        double z = (double)left.X * right.Y - (double)left.Y * right.X;
        double dot = (double)left.X * right.X + (double)left.Y * right.Y + (double)left.Z * right.Z;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), -dot) <= OpposedToleranceRadians;
    }
}
