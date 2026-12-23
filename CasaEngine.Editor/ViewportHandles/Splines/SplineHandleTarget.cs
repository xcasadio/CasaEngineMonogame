#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Splines;

/// <summary>
/// The handles of the curve of a <see cref="SplineComponent"/>. It edits the curve of the <c>.spline</c> asset, which every
/// component that places it shares. A curve set by code (<see cref="SplineComponent.RuntimeSpline"/>) is shown and cannot be
/// edited, since nothing would save it.
/// </summary>
internal sealed partial class SplineHandleTarget : IViewportHandleTarget
{
    public const string PointKind = "point";
    public const string TangentInKind = "tangent_in";
    public const string TangentOutKind = "tangent_out";
    public const string MarkerKind = "marker";

    public const string ToggleClosedId = "toggle_closed";
    public const string AlignTangentsId = "align_tangents";

    private const int MaxStepsPerSegment = 16;
    private const int MaxLines = 8192;

    private static readonly ViewportHandleAction[] SplineActions =
    [
        new(ViewportHandleAction.InsertAfterId, "Insert After"),
        new(ViewportHandleAction.DeleteId, "Delete"),
        new(ToggleClosedId, "Open or Close Spline"),
        new(AlignTangentsId, "Align Tangents"),
    ];

    private readonly SplineComponent _component;
    private ViewportSharedAsset? _sharedAsset;

    // Set between BeginEdit and EndEdit. The start of the moved item is read by the first move, from the untouched curve.
    private SplineEditSession? _editSession;
    private Matrix _worldToLocal;
    private bool _hasMoveStart;
    private SplinePoint _startPoint;

    public SplineHandleTarget(SplineComponent component)
    {
        _component = component;
    }

    public EntityComponent Component => _component;

    public long Version => _component.Revision;

    public IReadOnlyList<ViewportHandleAction> Actions => SplineActions;

    public ViewportSharedAsset? SharedAsset
    {
        get
        {
            if (!CanEdit(out _))
            {
                return null;
            }

            if (_sharedAsset == null || _sharedAsset.AssetId != _component.SplineAssetId
                || !ReferenceEquals(((SplineAsset)_sharedAsset.Asset).Spline, _component.Spline))
            {
                _sharedAsset = CreateSharedAsset();
            }

            return _sharedAsset;
        }
    }

    /// <summary>False when the curve can only be shown; <paramref name="reason"/> tells the user why.</summary>
    public bool CanEdit(out string reason)
    {
        if (_component.Spline == null)
        {
            reason = "The component has no spline.";
            return false;
        }

        if (_component.RuntimeSpline != null)
        {
            reason = "The spline is set by code and is not saved.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        if (_component.Spline is not { } spline)
        {
            return;
        }

        Matrix world = _component.WorldMatrixWithScale;
        bool canMove = CanMove(world);
        for (int index = 0; index < spline.PointCount; index++)
        {
            handles.Add(new ViewportHandle(
                new ViewportHandleId(PointKind, index), Vector3.Transform(spline.GetPoint(index).Position, world), ViewportHandleStyle.Primary, canMove));
        }

        CollectTangentHandles(spline, world, canMove, selected, handles);
        CollectMarkerHandles(spline, world, canMove, handles);
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
        if (_component.Spline is not { SegmentCount: > 0 } spline)
        {
            return;
        }

        Matrix world = _component.WorldMatrixWithScale;
        int steps = Math.Clamp(MaxLines / spline.SegmentCount, 1, MaxStepsPerSegment);
        for (int segment = 0; segment < spline.SegmentCount; segment++)
        {
            Vector3 start = Vector3.Transform(spline.EvaluatePosition(segment, 0f), world);
            for (int step = 0; step < steps; step++)
            {
                float from = step / (float)steps;
                float to = (step + 1) / (float)steps;
                Vector3 end = Vector3.Transform(spline.EvaluatePosition(segment, to), world);
                var style = IsInAnyRange(spline, segment, from, to) ? ViewportHandleLineStyle.Highlight : ViewportHandleLineStyle.Normal;
                lines.Add(new ViewportHandleLine(start, end, style));
                start = end;
            }
        }

        CollectTangentLines(spline, world, selected, lines);
    }

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        handle = default;
        if (_component.Spline is not { } spline || id.Index < 0)
        {
            return false;
        }

        Vector3 position;
        var style = ViewportHandleStyle.Primary;
        switch (id.Kind)
        {
            case PointKind when id.Index < spline.PointCount:
                position = spline.GetPoint(id.Index).Position;
                break;
            case TangentInKind or TangentOutKind when TryGetTangentPosition(spline, id, out position):
            case MarkerKind when TryGetMarkerPosition(spline, id, out position):
                style = ViewportHandleStyle.Secondary;
                break;
            default:
                return false;
        }

        Matrix world = _component.WorldMatrixWithScale;
        handle = new ViewportHandle(id, Vector3.Transform(position, world), style, CanMove(world));
        return true;
    }

    public string Describe(ViewportHandleId id) => id.Kind switch
    {
        PointKind => $"Point {id.Index}",
        TangentInKind => $"Tangent In {id.Index}",
        TangentOutKind => $"Tangent Out {id.Index}",
        MarkerKind => $"Marker {id.Index}",
        _ => $"{id.Kind} {id.Index}",
    };

    public IViewportHandleState CaptureState() => new SplineHandleState(RequireSpline());

    public void BeginEdit()
    {
        Spline spline = RequireSpline();
        _hasMoveStart = false;
        _worldToLocal = TryInvert(_component.WorldMatrixWithScale, out Matrix inverse) ? inverse : Matrix.Identity;
        _editSession = spline.BeginEdit();
    }

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        if (_editSession is not { } session || !TryGetHandle(id, out ViewportHandle handle) || !handle.CanMove)
        {
            return false;
        }

        Vector3 delta = Vector3.TransformNormal(totalWorldDelta, _worldToLocal);
        Spline spline = session.Spline;
        bool moved = id.Kind switch
        {
            PointKind => MovePoint(spline, id.Index, delta),
            MarkerKind => MoveMarker(spline, id.Index, delta),
            _ => MoveTangent(spline, id, delta),
        };
        _hasMoveStart |= moved;
        return moved;
    }

    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
        // The session holds its curve: it ends well even when the component has left its world.
        SplineEditSession? session = _editSession;
        _editSession = null;
        if (outcome == ViewportHandleEditOutcome.Committed)
        {
            session?.Commit();
        }
        else
        {
            session?.Cancel();
        }
    }

    public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason)
    {
        if (!CanEdit(out reason))
        {
            return false;
        }

        Spline spline = _component.Spline;
        bool isMarker = selected?.Kind == MarkerKind;
        switch (actionId)
        {
            case ViewportHandleAction.InsertAfterId:
                return isMarker ? CanEditMarker(spline, selected, out reason) : CanInsertPoint(spline, selected, out reason);
            case ViewportHandleAction.DeleteId:
                return isMarker ? CanEditMarker(spline, selected, out reason) : CanDeletePoint(spline, selected, out reason);
            case ToggleClosedId:
                return CanToggleClosed(spline, out reason);
            case AlignTangentsId:
                return CanAlignTangents(spline, selected, out reason);
            default:
                reason = $"A spline has no action '{actionId}'.";
                return false;
        }
    }

    public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection)
    {
        newSelection = selected;
        if (_editSession is not { } session || !CanExecute(actionId, selected, out _))
        {
            return false;
        }

        Spline spline = session.Spline;
        bool isMarker = selected?.Kind == MarkerKind;
        switch (actionId)
        {
            case ViewportHandleAction.InsertAfterId:
                newSelection = isMarker ? InsertMarkerAfter(spline, selected!.Value.Index) : InsertPointAfter(spline, selected!.Value.Index);
                return true;
            case ViewportHandleAction.DeleteId:
                newSelection = isMarker ? DeleteMarker(spline, selected!.Value.Index) : DeletePoint(spline, selected!.Value.Index);
                return true;
            case ToggleClosedId:
                spline.Closed = !spline.Closed;
                return true;
            default:
                AlignTangents(spline, selected!.Value);
                return true;
        }
    }

    public void Dispose()
    {
        // An edit left open would refuse every later one on the shared curve.
        EndEdit(ViewportHandleEditOutcome.Cancelled);
    }

    private Spline RequireSpline() => _component.Spline ?? throw new InvalidOperationException("The component has no spline.");

    private bool MovePoint(Spline spline, int index, Vector3 delta)
    {
        if (!_hasMoveStart)
        {
            _startPoint = spline.GetPoint(index);
        }

        Vector3 position = Offset(_startPoint.Position, delta);
        if (!IsFinite(position))
        {
            return false;
        }

        spline.SetPointPosition(index, position);
        return true;
    }

    private bool CanMove(in Matrix world) => CanEdit(out _) && TryInvert(world, out _);

    private ViewportSharedAsset CreateSharedAsset()
    {
        var assets = _component.Owner?.World?.Game?.AssetContentManager
            ?? throw new InvalidOperationException("The spline component is not in a world that has assets.");
        Guid assetId = _component.SplineAssetId;
        using var handle = assets.Acquire<SplineAsset>(assetId);
        SplineAsset asset = handle.Asset;
        if (!ReferenceEquals(asset.Spline, _component.Spline))
        {
            throw new InvalidOperationException($"The spline asset '{asset.Name}' was replaced: open the world again to edit it.");
        }

        return new ViewportSharedAsset(assetId, asset.Name, asset, () => assets.Acquire<SplineAsset>(assetId));
    }

    // A range shorter than one line still colours the line that holds its start.
    private static bool IsInAnyRange(Spline spline, int segment, float from, float to)
    {
        var middle = new SplineLocation(segment, (from + to) * 0.5f);
        for (int index = 0; index < spline.RangeCount; index++)
        {
            SplineLocation start = spline.GetRange(index).Start;
            if (spline.IsInRange(index, middle)
                || (start.Segment == segment && start.T >= from && start.T < to && spline.IsInRange(index, start)))
            {
                return true;
            }
        }

        return false;
    }

    // An axis that does not move keeps its bits: -0 + 0 would give 0.
    private static Vector3 Offset(Vector3 start, Vector3 delta) => new(
        delta.X == 0f ? start.X : start.X + delta.X,
        delta.Y == 0f ? start.Y : start.Y + delta.Y,
        delta.Z == 0f ? start.Z : start.Z + delta.Z);

    private static bool TryInvert(in Matrix matrix, out Matrix inverse)
    {
        float determinant = matrix.Determinant();
        if (determinant == 0f || !float.IsFinite(determinant))
        {
            inverse = default;
            return false;
        }

        inverse = Matrix.Invert(matrix);
        return IsFinite(inverse.Right) && IsFinite(inverse.Up) && IsFinite(inverse.Backward);
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
