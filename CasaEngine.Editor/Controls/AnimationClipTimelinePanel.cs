#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The timeline of a <c>.skeletonAnim</c> document (ADR-0550): the duration of the clip and its events, read only, under the
/// shared playback bar. The preview belongs to <see cref="AnimationClipPreviewPanel"/>.
/// </summary>
internal sealed class AnimationClipTimelinePanel
{
    private static readonly Guid DurationTrackId = new("6b1f4d9e-7a52-4c38-9f0e-2d8a1c5b7e41");
    private static readonly Guid EventsTrackId = new("c3a9e2f7-5b14-4e6d-8a73-9f2b0d6c1a58");

    private readonly MGDockPanel _root;
    private readonly TimelineTransportBar _bar;
    private AnimationClip? _shownClip;
    private IReadOnlyList<AnimationEventAsset>? _shownEvents;
    private bool _fitPending;

    internal AnimationClipTimelinePanel(MGWindow window)
    {
        _root = new MGDockPanel(window);
        _bar = new TimelineTransportBar(window);
        _root.TryAddChild(_bar.Element, Dock.Top);

        Timeline = new TimelineControl(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: 25, rulerDragScrub: true)
        {
            CornerHeaderText = "Clip",
            IsFocusable = true,
        };
        Timeline.TimeScrubbed += seconds =>
        {
            if (Document is ITimelineTransport { UnavailableReason: null } transport)
            {
                transport.SeekTo(seconds);
                Update();
            }
        };
        _root.TryAddChild(Timeline, Dock.Left);
        _bar.Timeline = Timeline;
    }

    internal TimelineControl Timeline { get; }

    internal TimelineTransportBar Bar => _bar;

    internal AnimationClipPreviewPanel? Document { get; private set; }

    internal MGElement CreateContent() => _root;

    internal void SetDocument(AnimationClipPreviewPanel? document)
    {
        if (ReferenceEquals(Document, document))
        {
            return;
        }

        Timeline.Ruler.CancelScrub();
        Document = document;
        Timeline.Transport = document;
        _bar.Transport = document;
        _shownClip = null;
        _shownEvents = null;
        _fitPending = document != null;
        Rebuild();
        Update();
    }

    /// <summary>Called once per frame: rebuilds only when the clip of the document changed, then moves the playhead.</summary>
    internal void Update()
    {
        if (Document != null
            && (!ReferenceEquals(Document.PreviewClip, _shownClip) || !ReferenceEquals(Document.ClipEvents, _shownEvents)))
        {
            Rebuild();
        }

        _bar.Update();
        if (Document == null || Timeline.Model == null)
        {
            return;
        }

        Timeline.SetCurrentTimeSeconds((float)((ITimelineTransport)Document).TimeSeconds);
        if (_fitPending && Timeline.VisibleTimeAreaWidth > 0f && Timeline.FitTimeToWidth(Timeline.Model.DurationSeconds, 0.05f))
        {
            _fitPending = false;
        }
    }

    private void Rebuild()
    {
        _shownClip = Document?.PreviewClip;
        _shownEvents = Document?.ClipEvents;
        if (_shownClip == null)
        {
            Timeline.SetModel(null);
            return;
        }

        float duration = _shownClip.DurationSeconds;
        var model = new TimelineModel { DurationSeconds = duration, TimeUnit = TimelineTimeUnit.Seconds, FrameRate = 60f };
        model.Tracks.Add(new TimelineTrack { Id = DurationTrackId, Label = "Duration", IsEditable = false });
        model.Items.Add(new TimelineItem
        {
            TrackId = DurationTrackId,
            Kind = TimelineItemKind.Range,
            Duration = duration,
            DisplayName = _shownClip.Name,
            ToolTipText = string.Create(CultureInfo.InvariantCulture, $"{_shownClip.Name}\n{duration:0.###} s"),
            IsEditable = false,
            CanMove = false,
        });

        if (_shownEvents is { Count: > 0 })
        {
            model.Tracks.Add(new TimelineTrack { Id = EventsTrackId, Label = "Events", IsEditable = false });
            for (int index = 0; index < _shownEvents.Count; index++)
            {
                AnimationEventAsset animationEvent = _shownEvents[index];
                model.Items.Add(new TimelineItem
                {
                    TrackId = EventsTrackId,
                    Kind = TimelineItemKind.Instant,
                    StartTime = animationEvent.TimeSeconds,
                    DisplayName = animationEvent.EventName,
                    ToolTipText = string.Create(CultureInfo.InvariantCulture, $"{animationEvent.EventName}\n{animationEvent.TimeSeconds:0.###} s"),
                    IsEditable = false,
                    CanMove = false,
                });
            }
        }

        Timeline.SetModel(model);
    }
}
