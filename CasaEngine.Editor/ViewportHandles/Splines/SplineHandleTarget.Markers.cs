#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using static CasaEngine.Core.Math.Extensions.MathUtils;

namespace CasaEngine.Editor.ViewportHandles.Splines;

// The markers: named positions, attached to no point. Their order has a meaning for the game, so it is kept.
internal sealed partial class SplineHandleTarget
{
    private SplineMarker _startMarker;

    private static void CollectMarkerHandles(Spline spline, in Matrix world, bool canMove, List<ViewportHandle> handles)
    {
        for (int index = 0; index < spline.MarkerCount; index++)
        {
            handles.Add(new ViewportHandle(
                new ViewportHandleId(MarkerKind, index), Vector3.Transform(spline.GetMarker(index).Position, world), ViewportHandleStyle.Secondary, canMove));
        }
    }

    private static bool TryGetMarkerPosition(Spline spline, ViewportHandleId id, out Vector3 position)
    {
        if ((uint)id.Index >= (uint)spline.MarkerCount)
        {
            position = default;
            return false;
        }

        position = spline.GetMarker(id.Index).Position;
        return true;
    }

    private bool MoveMarker(Spline spline, int index, Vector3 delta)
    {
        if (!_hasMoveStart)
        {
            _startMarker = spline.GetMarker(index);
        }

        Vector3 position = Offset(_startMarker.Position, delta);
        if (!IsFinite(position))
        {
            return false;
        }

        spline.SetMarker(index, _startMarker with { Position = position });
        return true;
    }

    private static bool CanEditMarker(Spline spline, ViewportHandleId? selected, out string reason)
    {
        if (selected is not { } id || (uint)id.Index >= (uint)spline.MarkerCount)
        {
            reason = "Select a marker first.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    // A copy of the marker, halfway to the next one. After the last one, it goes on by the same step as before it.
    private static ViewportHandleId? InsertMarkerAfter(Spline spline, int index)
    {
        SplineMarker marker = spline.GetMarker(index);
        Vector3 position;
        if (index + 1 < spline.MarkerCount)
        {
            position = marker.Position * 0.5f + spline.GetMarker(index + 1).Position * 0.5f;
        }
        else
        {
            position = marker.Position + (index > 0 ? marker.Position - spline.GetMarker(index - 1).Position : Vector3.UnitX);
        }

        int last = spline.MarkerCount;
        spline.AddMarker(spline.GetMarker(last - 1));
        for (int place = last - 1; place > index + 1; place--)
        {
            spline.SetMarker(place, spline.GetMarker(place - 1));
        }

        spline.SetMarker(index + 1, marker with { Position = IsFinite(position) ? position : marker.Position });
        return new ViewportHandleId(MarkerKind, index + 1);
    }

    private static ViewportHandleId? DeleteMarker(Spline spline, int index)
    {
        spline.RemoveMarkerAt(index);
        return spline.MarkerCount == 0 ? null : new ViewportHandleId(MarkerKind, Math.Max(index - 1, 0));
    }
}
