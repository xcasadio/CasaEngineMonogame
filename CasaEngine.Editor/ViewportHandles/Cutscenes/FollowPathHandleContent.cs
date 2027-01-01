#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Cutscenes;

/// <summary>
/// The points of one <c>FollowPath</c> in the preview of its cutscene (ADR-0638). It keeps a draft copy: a drag moves the draft,
/// so the drawn path follows the pointer while the asset and the preview do not change; the release writes the draft into the
/// action. <see cref="Reload"/> reads the action again after a change of the document.
/// </summary>
internal sealed class FollowPathHandleContent : ICutsceneMovementContent
{
    public const string PointKind = "point";

    /// <summary>The most time marks of one path; past it the interval doubles.</summary>
    public const int MaxMarks = 200;

    public const double MarkSeconds = 0.1;

    private readonly CutsceneEditSession _session;
    private readonly FollowPathCutsceneActionData _action;
    private List<FollowPathPoint> _draft = [];
    private Vector3 _startPosition;
    private bool _isDrawable;
    private bool _isEditing;
    private long _version;
    private int _movedIndex = -1;

    public FollowPathHandleContent(CutsceneEditSession session, FollowPathCutsceneActionData action)
    {
        _session = session;
        _action = action;
        Reload();
    }

    public FollowPathCutsceneActionData Action => _action;

    CutsceneActionData ICutsceneMovementContent.Action => _action;

    public CutsceneMovementKeyKind KeyKind => CutsceneMovementKeyKind.Point;

    /// <summary>The draft as a path, which the drawn lines and marks follow.</summary>
    public CutscenePath Path { get; } = new();

    public long Version => _version;

    public ViewportSharedAsset? SharedAsset => null;

    public IReadOnlyList<ViewportHandleAction> Actions => Array.Empty<ViewportHandleAction>();

    public static ViewportHandleId Point(int index) => new(PointKind, index);

    public void Reload()
    {
        if (_isEditing)
        {
            return;
        }

        _draft = FollowPathEditing.Copy(_action.Points);
        // A point without a time or a position has no place: nothing is drawn until the file is corrected.
        _isDrawable = _draft.Count > 0;
        for (int index = 0; index < _draft.Count; index++)
        {
            _isDrawable &= _draft[index].Time.HasValue && _draft[index].Position.HasValue;
        }

        Redraw();
    }

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        if (!_isDrawable)
        {
            return;
        }

        bool canMove = FollowPathEditing.GetEditRefusal(_action) == null;
        for (int index = 0; index < _draft.Count; index++)
        {
            handles.Add(new ViewportHandle(Point(index), _draft[index].Position!.Value, ViewportHandleStyle.Primary, canMove));
        }
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
        if (!_isDrawable)
        {
            return;
        }

        for (int index = 1; index < _draft.Count; index++)
        {
            lines.Add(new ViewportHandleLine(_draft[index - 1].Position!.Value, _draft[index].Position!.Value, ViewportHandleLineStyle.Normal));
        }
    }

    /// <summary>The places of the entity at regular times: close marks are a slow part, spread ones a fast part.</summary>
    public void CollectMarks(List<Vector3> marks)
    {
        if (!_isDrawable)
        {
            return;
        }

        double duration = Path.EndSeconds - Path.StartSeconds;
        double interval = MarkSeconds;
        while (duration / interval > MaxMarks)
        {
            interval *= 2d;
        }

        // Counted, not summed: a sum of steps drifts.
        for (int step = 1; step * interval < duration - interval * 0.5; step++)
        {
            marks.Add(Path.PositionAt(Path.StartSeconds + step * interval));
        }
    }

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        if (!_isDrawable || id.Kind != PointKind || id.Index < 0 || id.Index >= _draft.Count)
        {
            handle = default;
            return false;
        }

        handle = new ViewportHandle(id, _draft[id.Index].Position!.Value, ViewportHandleStyle.Primary, FollowPathEditing.GetEditRefusal(_action) == null);
        return true;
    }

    public string Describe(ViewportHandleId id) => $"point {id.Index + 1} of FollowPath";

    public IViewportHandleState CaptureState() => FollowPathPointsState.Capture(_session, _action);

    public void BeginEdit() => _isEditing = true;

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        if (!_isEditing || !TryGetHandle(id, out var handle) || !handle.CanMove)
        {
            return false;
        }

        if (_movedIndex != id.Index)
        {
            _movedIndex = id.Index;
            _startPosition = handle.WorldPosition;
        }

        Vector3 position = _startPosition + totalWorldDelta;
        // Only a component that moved is rounded, as for a typed one: the two others keep the value of the file.
        _draft[id.Index].Position = new Vector3(
            totalWorldDelta.X == 0f ? _startPosition.X : MathF.Round(position.X, 4),
            totalWorldDelta.Y == 0f ? _startPosition.Y : MathF.Round(position.Y, 4),
            totalWorldDelta.Z == 0f ? _startPosition.Z : MathF.Round(position.Z, 4));
        Redraw();
        return true;
    }

    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
        _isEditing = false;
        _movedIndex = -1;
        if (outcome == ViewportHandleEditOutcome.Committed)
        {
            FollowPathPointsState.Write(_session, _action, _draft);
        }

        Reload();
    }

    public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason)
    {
        reason = $"unknown action '{actionId}'";
        return false;
    }

    public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection)
    {
        newSelection = selected;
        return false;
    }

    public void Dispose()
    {
    }

    private void Redraw()
    {
        if (_isDrawable)
        {
            Path.SetPoints(_draft);
        }

        _version++;
    }
}
