#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Cutscenes;

/// <summary>
/// The keys of the position track of one <c>AnimateTransform</c> in the preview of its cutscene (ADR-0638). Their places come
/// from the start pose the preview measured: without one (<see cref="SetFrame"/> with null) nothing is drawn. As
/// <see cref="FollowPathHandleContent"/>, a drag moves a draft and the release writes the action.
/// </summary>
internal sealed class AnimateTransformHandleContent : ICutsceneMovementContent
{
    // Steps of a segment that a smooth curve or bounds can bend; any other segment is a straight line, whatever its curve.
    private const int BentSegmentSteps = 16;

    // A conversion through a turned or scaled parent leaves noise on the components a drag does not move.
    private const float MovedThreshold = 0.00005f;

    private readonly AnimateTransformCutsceneActionData _action;
    private readonly List<VisualEffectPropertyTrack> _draft = [];
    private AnimateTransformFrame? _frame;
    private Vector3 _startValue;
    private bool _isEditing;
    private long _version;
    private int _movedIndex = -1;

    public AnimateTransformHandleContent(AnimateTransformCutsceneActionData action)
    {
        _action = action;
        Reload();
    }

    public CutsceneActionData Action => _action;

    public CutsceneMovementKeyKind KeyKind => CutsceneMovementKeyKind.Position;

    public long Version => _version;

    public ViewportSharedAsset? SharedAsset => null;

    public IReadOnlyList<ViewportHandleAction> Actions => Array.Empty<ViewportHandleAction>();

    /// <summary>True once a start pose is known.</summary>
    public bool HasFrame => _frame != null;

    /// <summary>
    /// Why the keys cannot be dragged, or null. A bound or a multiplier has no inverse, and malformed tracks are corrected
    /// elsewhere.
    /// </summary>
    public string? MoveRefusal
    {
        get
        {
            if (EffectTrackEditing.Find(_draft, VisualEffectProperty.Position) is { } track
                && (track.ScaleByParameter != null || track.Min.HasValue || track.Max.HasValue))
            {
                return "These positions are bounded or multiplied: edit them in the Inspector.";
            }

            foreach (string key in _action.FormatErrors.Keys)
            {
                if (SetCutsceneActionTracksCommand.IsOfTheTracks(key))
                {
                    return _action.FormatErrors[key];
                }
            }

            return null;
        }
    }

    public void SetFrame(AnimateTransformFrame? frame)
    {
        if (_frame != frame)
        {
            _frame = frame;
            _version++;
        }
    }

    public void Reload()
    {
        if (_isEditing)
        {
            return;
        }

        _draft.Clear();
        _draft.AddRange(_action.Tracks);
        _version++;
    }

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        if (!TryGetTrack(out EffectTrack? track, out AnimateTransformFrame frame))
        {
            return;
        }

        bool canMove = MoveRefusal == null;
        for (int index = 0; index < track!.KeyCount; index++)
        {
            handles.Add(new ViewportHandle(FollowPathHandleContent.Point(index), PositionAt(track, frame, track.Keys[index].Time), ViewportHandleStyle.Primary, canMove));
        }
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
        if (!TryGetTrack(out EffectTrack? track, out AnimateTransformFrame frame))
        {
            return;
        }

        int steps = track!.Min.HasValue || track.Max.HasValue || HasSmoothCurve(track) ? BentSegmentSteps : 1;
        for (int index = 1; index < track.KeyCount; index++)
        {
            double from = track.Keys[index - 1].Time;
            double span = track.Keys[index].Time - from;
            Vector3 start = PositionAt(track, frame, from);
            for (int step = 1; step <= steps; step++)
            {
                Vector3 end = PositionAt(track, frame, from + span * step / steps);
                lines.Add(new ViewportHandleLine(start, end, ViewportHandleLineStyle.Normal));
                start = end;
            }
        }
    }

    public void CollectMarks(List<Vector3> marks)
    {
        if (!TryGetTrack(out EffectTrack? track, out AnimateTransformFrame frame))
        {
            return;
        }

        double first = track!.Keys[0].Time;
        double duration = track.LastKeyTime - first;
        double interval = FollowPathHandleContent.MarkSeconds;
        while (duration / interval > FollowPathHandleContent.MaxMarks)
        {
            interval *= 2d;
        }

        for (int step = 1; step * interval < duration - interval * 0.5; step++)
        {
            marks.Add(PositionAt(track, frame, first + step * interval));
        }
    }

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        if (!TryGetTrack(out EffectTrack? track, out AnimateTransformFrame frame)
            || id.Kind != FollowPathHandleContent.PointKind || id.Index < 0 || id.Index >= track!.KeyCount)
        {
            handle = default;
            return false;
        }

        handle = new ViewportHandle(id, PositionAt(track, frame, track.Keys[id.Index].Time), ViewportHandleStyle.Primary, MoveRefusal == null);
        return true;
    }

    public string Describe(ViewportHandleId id) => $"position key {id.Index + 1} of AnimateTransform";

    public IViewportHandleState CaptureState() => AnimateTransformTracksState.Capture(_action);

    public void BeginEdit() => _isEditing = true;

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        if (!_isEditing || !TryGetHandle(id, out var handle) || !handle.CanMove || _frame is not { } frame)
        {
            return false;
        }

        if (_movedIndex != id.Index)
        {
            _movedIndex = id.Index;
            Vector4 value = EffectTrackEditing.Find(_draft, VisualEffectProperty.Position)!.Keys[id.Index].Value;
            _startValue = new Vector3(value.X, value.Y, value.Z);
        }

        Vector3 delta = frame.ToOffsetDelta(totalWorldDelta);
        var moved = new Vector3(Move(_startValue.X, delta.X), Move(_startValue.Y, delta.Y), Move(_startValue.Z, delta.Z));
        if (!EffectTrackEditing.TrySetKeyValue(_draft, VisualEffectProperty.Position, id.Index, new Vector4(moved, 0f), out _))
        {
            return false;
        }

        _version++;
        return true;
    }

    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
        bool moved = _movedIndex >= 0;
        _isEditing = false;
        _movedIndex = -1;
        if (outcome == ViewportHandleEditOutcome.Committed && moved)
        {
            AnimateTransformTracksState.Write(_action, _draft);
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

    private static bool HasSmoothCurve(EffectTrack track)
    {
        if (track.Interpolation == EffectTrackInterpolation.Smooth)
        {
            return true;
        }

        for (int index = 0; index < track.KeyCount; index++)
        {
            if (track.Keys[index].Interpolation == EffectTrackInterpolation.Smooth)
            {
                return true;
            }
        }

        return false;
    }

    // Only a component that moved is rounded, as for a typed one: the two others keep the value of the file.
    private static float Move(float value, float delta)
        => MathF.Abs(delta) < MovedThreshold ? value : MathF.Round(value + delta, 4);

    private Vector3 PositionAt(EffectTrack track, AnimateTransformFrame frame, double seconds)
        => frame.ToWorld(track.EvaluateVector3(seconds, frame.Pose.PositionMultiplier));

    private bool TryGetTrack(out EffectTrack? track, out AnimateTransformFrame frame)
    {
        track = EffectTrackEditing.Find(_draft, VisualEffectProperty.Position);
        frame = _frame.GetValueOrDefault();
        return _frame != null && track is { KeyCount: > 0 };
    }
}
