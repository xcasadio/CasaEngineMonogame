#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.Cutscenes;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Where a dragged event of a clip may go (ADR-0557): on an image of 1/60 s, attracted by the playhead and the other events
/// within 8 pixels, and never before the first image nor after the end of the clip, the selected events moving as a block.
/// Allocates nothing on the mouse-move path once its list has grown.
/// </summary>
internal sealed class AnimationClipEventEditPolicy : ITimelineEditPolicy
{
    private const float SnapPixels = 8f;
    private const float ImagesPerSecond = 60f;

    private readonly TimelineControl _timeline;
    private readonly List<double> _candidates = new();

    public AnimationClipEventEditPolicy(TimelineControl timeline)
    {
        _timeline = timeline;
    }

    public float SnapTime(float time, TimelineSnapContext context)
    {
        TimelineItem? dragged = context.Item;
        if (dragged?.Source is not int)
        {
            return time;
        }

        bool group = _timeline.IsItemSelected(dragged.Id);
        float earliest = dragged.StartTime;
        float latest = dragged.StartTime;
        _candidates.Clear();
        List<TimelineItem> items = context.Model.Items;
        for (int index = 0; index < items.Count; index++)
        {
            TimelineItem item = items[index];
            if (item.Source is not int || item.Id == dragged.Id)
            {
                continue;
            }

            if (group && _timeline.IsItemSelected(item.Id))
            {
                earliest = MathF.Min(earliest, item.StartTime);
                latest = MathF.Max(latest, item.StartTime);
            }
            else
            {
                _candidates.Add(item.StartTime);
            }
        }

        _candidates.Add(_timeline.CurrentTimeSeconds);

        float duration = context.Model.DurationSeconds;
        float lowestImage = MathF.Min(AnimationEventListEdits.FirstImageSeconds, duration);
        float lowest = lowestImage + (dragged.StartTime - earliest);
        float highest = duration - (latest - dragged.StartTime);

        // The end of the clip is a limit that is reached exactly, even between two images.
        if (time >= highest)
        {
            return highest;
        }

        float snapped = (float)CutsceneTimelineSnap.Snap(time, 0d, CutsceneSnapEdge.Start, _candidates,
            SnapPixels / _timeline.ViewTransform.PixelsPerSecond, ImagesPerSecond, lowestImage);
        return MathF.Max(MathF.Min(snapped, highest), MathF.Min(lowest, highest));
    }

    public bool CanMoveItem(TimelineItem item, TimelineTrack targetTrack, float newStartTime)
        => item.CanMove && targetTrack.IsEditable;

    public bool CanResizeItem(TimelineItem item, float newStartTime, float newDuration) => false;

    public bool CanInsertItem(TimelineTrack track, float time) => track.IsEditable;

    public TimelineValidationResult ValidateMove(
        TimelineModel model,
        TimelineItem item,
        TimelineTrack targetTrack,
        float newStartTime,
        float newDuration)
        => TimelineValidationResult.Valid;
}
