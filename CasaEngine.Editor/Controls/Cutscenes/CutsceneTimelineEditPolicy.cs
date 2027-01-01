#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.EditorServices.Cutscenes;

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>
/// The edit policy of the cutscene timeline (ADR-0141, ADR-0280): an item that can be dragged in time moves along the frames of
/// the preview (1/60 s) and never below the time where the delay of its At would be 0; the right edge of a bar that declares a
/// duration is resized along the frames, at least one frame after its start; nothing else can be edited, so there is no insertion.
/// While a drag goes on the edge that moves also snaps to the start and the end of the other items and to the playhead, within
/// <see cref="SnapThresholdPixels"/> (P6 to P8). The generic control only calls <see cref="SnapTime"/> while a drag goes on, and <see cref="CanMoveItem"/> or
/// <see cref="CanResizeItem"/> when it is released.
/// </summary>
internal sealed class CutsceneTimelineEditPolicy : ITimelineEditPolicy
{
    private const float FramesPerSecond = (float)CutscenePlacement.FramesPerSecond;

    /// <summary>How far, in pixels at the current zoom, a dragged edge is from a candidate to snap to it.</summary>
    internal const float SnapThresholdPixels = 8f;

    // The panel that gives the candidates, the playhead and the zoom of the snapping (ADR-0280, P6 and P8). Without it, or while the
    // zoom is unknown, the policy only aligns on the frames. The list is reused between calls: the mouse-move path allocates nothing.
    private readonly List<double> _candidates = [];

    internal CutsceneTimelinePanel? Owner { get; init; }

    public float SnapTime(float time, TimelineSnapContext context)
    {
        // A key moves along the frames counted from the start of its action, between its neighbours (ADR-0638).
        if (context.Item?.Source is CutsceneTimelineKeyInfo key)
        {
            float actionStart = (float)key.Key.ActionStartSeconds;
            float onFrame = actionStart + (MathF.Round((time - actionStart) * FramesPerSecond) / FramesPerSecond);
            return Math.Clamp(onFrame, key.LowestSeconds, key.HighestSeconds);
        }

        if (context.Item?.Source is not CutsceneTimelineItemInfo info)
        {
            return time;
        }

        if (context.Edge == TimelineSnapEdge.End && info.CanResize)
        {
            // The end snaps to a neighbour, then the duration, not the absolute end, is aligned on the frames: it is what is
            // written, at least one frame. The alignment has the last word, so the end may stay half a frame from the neighbour.
            float start = context.Item.StartTime;
            if (TryCollectCandidates(context.Item, info, CutsceneSnapEdge.End, out double thresholdSeconds))
            {
                time = (float)CutsceneTimelineSnap.Snap(time, 0d, CutsceneSnapEdge.End, _candidates, thresholdSeconds, 0d, start + (1d / FramesPerSecond));
            }

            float frames = MathF.Max(1f, MathF.Round((time - start) * FramesPerSecond));
            return start + (frames / FramesPerSecond);
        }

        if (!info.CanDrag)
        {
            return time;
        }

        if (TryCollectCandidates(context.Item, info, CutsceneSnapEdge.Start, out double moveThresholdSeconds))
        {
            // A move compares the start and the end of the item with the candidates, aligns on the frames and stops at the lowest instant.
            return (float)CutsceneTimelineSnap.Snap(time, context.Item.Duration, CutsceneSnapEdge.Start, _candidates, moveThresholdSeconds, FramesPerSecond, info.LowestInstantSeconds);
        }

        float aligned = MathF.Round(time * FramesPerSecond) / FramesPerSecond;
        return MathF.Max(aligned, info.LowestInstantSeconds);
    }

    private bool TryCollectCandidates(TimelineItem item, CutsceneTimelineItemInfo info, CutsceneSnapEdge edge, out double thresholdSeconds)
    {
        thresholdSeconds = 0d;
        return Owner != null && Owner.TryCollectSnapCandidates(item, info, edge, _candidates, out thresholdSeconds);
    }

    // The tracks of the cutscene timeline are not editable (nothing is inserted on them): only the item says whether it moves.
    // ADR-0314 (O4): an item that no drag places in time may still change track, at its own time.
    public bool CanMoveItem(TimelineItem item, TimelineTrack targetTrack, float newStartTime)
    {
        if (item.Source is CutsceneTimelineKeyInfo)
        {
            return item.CanMove;
        }

        if (!item.IsEditable || item.Source is not CutsceneTimelineItemInfo info)
        {
            return false;
        }

        if (item.CanMove && info.CanDrag)
        {
            return true;
        }

        return item.CanChangeTrack && targetTrack.Id != item.TrackId && newStartTime == item.StartTime;
    }

    // Only the right edge of the bar of an action that declares a duration is resized (the other edge never is).
    public bool CanResizeItem(TimelineItem item, float newStartTime, float newDuration)
    {
        return item.IsEditable && item.CanResizeEnd && item.Source is CutsceneTimelineItemInfo { CanResize: true };
    }

    public bool CanInsertItem(TimelineTrack track, float time)
    {
        return false;
    }

    public TimelineValidationResult ValidateMove(
        TimelineModel model,
        TimelineItem item,
        TimelineTrack targetTrack,
        float newStartTime,
        float newDuration)
    {
        return TimelineValidationResult.Valid;
    }
}
