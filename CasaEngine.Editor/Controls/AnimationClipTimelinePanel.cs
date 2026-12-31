#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline;
using System.Linq;
using CasaEngine.Editor.Controls.Timeline.Menu;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The timeline of a <c>.skeletonAnim</c> document (ADR-0550): the duration of the clip, read only, and its events, edited as
/// in the Animation2D timeline (ADR-0557), under the shared playback bar. The preview, the events and the selection belong to
/// <see cref="AnimationClipPreviewPanel"/>; the clipboard belongs to this panel, so an event can be pasted in another clip.
/// </summary>
internal sealed class AnimationClipTimelinePanel : ITimelineContextMenuProvider
{
    private static readonly Guid DurationTrackId = new("6b1f4d9e-7a52-4c38-9f0e-2d8a1c5b7e41");
    private static readonly Guid EventsTrackId = new("c3a9e2f7-5b14-4e6d-8a73-9f2b0d6c1a58");

    private readonly MGDockPanel _root;
    private readonly TimelineTransportBar _bar;
    private readonly MGWindow _window;
    private readonly MGButton _addButton;
    private readonly TimelineSoundButton _soundButton;
    private bool _shownSoundOn;
    private IReadOnlyList<AnimationEventAsset> _clipboard = Array.Empty<AnimationEventAsset>();
    private AnimationClip? _shownClip;
    private IReadOnlyList<AnimationEventAsset>? _shownEvents;
    private IReadOnlyList<int>? _shownSelection;
    private bool _fitPending;

    internal AnimationClipTimelinePanel(MGWindow window)
    {
        _window = window;
        _root = new MGDockPanel(window);
        _bar = new TimelineTransportBar(window);
        _root.TryAddChild(_bar.Element, Dock.Top);

        Timeline = new TimelineControl(window, verticalScroll: true, preciseHitTest: true, trackRowHeight: 25, rulerDragScrub: true,
            keepGrabOffset: true, multiSelect: true)
        {
            CornerHeaderText = "Clip",
            IsFocusable = true,
            InsertOnDoubleClick = true,
            DragTimeLabelEnabled = true,
            CancelDragWithEscape = true,
        };
        Timeline.EditPolicy = new AnimationClipEventEditPolicy(Timeline);
        Timeline.ContextMenuProvider = this;
        Timeline.SelectedItemChanged += _ => PublishSelection();
        Timeline.SelectedItemsChanged += _ => PublishSelection();
        Timeline.InsertRequested += (_, time) => AddEvent(time);
        Timeline.ItemTimeEditCommitted += (item, time) => MoveEvents(new[] { item }, time - item.StartTime);
        Timeline.ItemsMoveCommitted += MoveEvents;
        Timeline.DeleteRequested += item => DeleteEvents(new[] { item });
        Timeline.ItemsDeleteRequested += DeleteEvents;
        Timeline.CopyRequested += CopyEvents;
        Timeline.PasteRequested += (_, time) => PasteEvents(time);
        Timeline.DuplicateRequested += (item, time) =>
        {
            // A drag says where the dragged event goes; Ctrl+D says where the first of the copies goes.
            if (Timeline.IsDraggingItem)
            {
                DuplicateEvents(item, time - item.StartTime);
            }
            else
            {
                DuplicateEvents(item, OnImage(time) - EditedItems(item).Min(edited => edited.StartTime));
            }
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

        _soundButton = new TimelineSoundButton(window, () =>
        {
            Document?.SetSoundOn(!Document.IsSoundOn);
            Timeline.Focus();
            Update();
        });
        _soundButton.Element.IsEnabled = false;
        _bar.AddExtra(_soundButton.Element);

        _addButton = new MGButton(window, _ => AddEvent(Timeline.CurrentTimeSeconds)) { IsEnabled = false };
        _addButton.SetContent(new MGTextBlock(window, "+ Event"));
        _bar.AddExtra(_addButton);
    }

    internal TimelineControl Timeline { get; }

    internal TimelineTransportBar Bar => _bar;

    internal AnimationClipPreviewPanel? Document { get; private set; }

    internal MGButton AddButton => _addButton;

    internal TimelineSoundButton SoundButton => _soundButton;

    internal MGElement CreateContent() => _root;

    internal void SetDocument(AnimationClipPreviewPanel? document)
    {
        if (ReferenceEquals(Document, document))
        {
            return;
        }

        Timeline.Ruler.CancelScrub();
        if (Document != null)
        {
            Document.IsEventDragged = false;
        }

        Document = document;
        Timeline.Transport = document;
        _bar.Transport = document;
        _shownClip = null;
        _shownEvents = null;
        _shownSelection = null;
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
        else if (Document != null && !ReferenceEquals(Document.SelectedEventIds, _shownSelection))
        {
            ShowSelection();
        }

        bool soundOn = Document?.IsSoundOn ?? false;
        if (soundOn != _shownSoundOn)
        {
            _shownSoundOn = soundOn;
            _soundButton.Show(soundOn);
        }

        if (Document != null)
        {
            Document.IsEventDragged = Timeline.IsDraggingItem;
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
            _addButton.IsEnabled = false;
            _soundButton.Element.IsEnabled = false;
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

        model.Tracks.Add(new TimelineTrack { Id = EventsTrackId, Label = "Events" });
        IReadOnlyList<EditableAnimationEvent> events = Document!.EditableEvents;
        for (int index = 0; index < events.Count; index++)
        {
            AnimationEventAsset animationEvent = events[index].Event;
            model.Items.Add(new TimelineItem
            {
                Id = GetItemId(events[index].Id),
                Source = events[index].Id,
                TrackId = EventsTrackId,
                Kind = TimelineItemKind.Instant,
                ItemType = "event",
                StartTime = animationEvent.TimeSeconds,
                DisplayName = animationEvent.EventName,
                ToolTipText = DescribeInstant(events, animationEvent.TimeSeconds),
            });
        }

        Timeline.SetModel(model);
        // Insert and Ctrl+V act on the selected track.
        Timeline.SetSelectedTrackId(EventsTrackId, false);
        _addButton.IsEnabled = true;
        _soundButton.Element.IsEnabled = true;
        ShowSelection();
    }

    // The diamonds of one instant cover each other: the tooltip of any of them names them all.
    private static string DescribeInstant(IReadOnlyList<EditableAnimationEvent> events, float timeSeconds)
    {
        string names = string.Join("\n", events.Where(item => IsSameInstant(item.Event.TimeSeconds, timeSeconds)).Select(item => item.Event.EventName));
        return string.Create(CultureInfo.InvariantCulture, $"{names}\n{timeSeconds:0.###} s");
    }

    private static bool IsSameInstant(float left, float right) => Math.Abs(left - right) < 0.0001f;

    internal static Guid GetItemId(int eventId) => new(eventId, 0x5b14, 0x4e6d, 0x8a, 0x73, 0x9f, 0x2b, 0x0d, 0x6c, 0x1a, 0x59);

    private void ShowSelection()
    {
        _shownSelection = Document?.SelectedEventIds;
        if (Timeline.Model == null || _shownSelection == null)
        {
            return;
        }

        if (_shownSelection.Count > 0)
        {
            Timeline.SetSelectedItemIds(GetItemId(_shownSelection[0]), _shownSelection.Skip(1).Select(GetItemId));
        }
        else
        {
            Timeline.SetSelectedItemId(null, false);
        }
    }

    private void PublishSelection()
    {
        if (Document == null)
        {
            return;
        }

        Document.SelectEvents(Timeline.GetSelectedItems().Select(item => item.Source).OfType<int>().ToArray());
        _shownSelection = Document.SelectedEventIds;
    }

    // The items an action on one item applies to: the whole selection when the item is part of it.
    private IReadOnlyList<TimelineItem> EditedItems(TimelineItem item)
        => Timeline.IsItemSelected(item.Id)
            ? Timeline.GetSelectedItems().Where(selected => selected.Source is int).ToArray()
            : new[] { item };

    private static int[] EventIds(IEnumerable<TimelineItem> items) => items.Select(item => item.Source).OfType<int>().ToArray();

    private IReadOnlyList<AnimationEventAsset> CopiesOf(IEnumerable<TimelineItem> items)
    {
        int[] ids = EventIds(items);
        return Document!.EditableEvents.Where(item => ids.Contains(item.Id)).Select(item => item.Event).ToArray();
    }

    // An event is born on an image; the limits of the clip are those of the edit.
    private static float OnImage(float timeSeconds) => MathF.Round(timeSeconds * 60f) / 60f;

    private void Apply(string label, Func<IReadOnlyList<EditableAnimationEvent>, float, AnimationEventListEdit> edit)
    {
        if (Document == null || _shownClip == null)
        {
            return;
        }

        // A value typed in the Inspector is validated first, so the edit is made on the list that holds it.
        Document.CommitPendingEdit();
        Document.ApplyEventEdit(label, edit(Document.EditableEvents, _shownClip.DurationSeconds));
        Update();
    }

    private void AddEvent(float timeSeconds)
        => Apply("Add event", (events, duration) => AnimationEventListEdits.Add(events, OnImage(timeSeconds), duration));

    private void MoveEvents(IReadOnlyList<TimelineItem> items, float deltaSeconds)
        => Apply("Set event time", (events, duration) => AnimationEventListEdits.Move(events, EventIds(items), deltaSeconds, duration));

    private void DeleteEvents(IReadOnlyList<TimelineItem> items)
        => Apply("Remove event", (events, _) => AnimationEventListEdits.Delete(events, EventIds(items)));

    private void CopyEvents(TimelineItem item)
    {
        if (Document != null)
        {
            _clipboard = CopiesOf(EditedItems(item));
        }
    }

    private void PasteEvents(float timeSeconds)
        => Apply("Add event", (events, duration) => AnimationEventListEdits.Insert(events, _clipboard, OnImage(timeSeconds), duration));

    private void DuplicateEvents(TimelineItem item, float deltaSeconds)
    {
        if (Document == null)
        {
            return;
        }

        IReadOnlyList<AnimationEventAsset> copies = CopiesOf(EditedItems(item));
        if (copies.Count == 0)
        {
            return;
        }

        float earliest = copies.Min(copy => copy.TimeSeconds);
        Apply("Add event", (events, duration) => AnimationEventListEdits.Insert(events, copies, earliest + deltaSeconds, duration));
    }

    /// <summary>The entries of the right-click menu, in their order; a null label is a separator.</summary>
    internal IReadOnlyList<(string? Label, Action? Run)> BuildMenu(TimelineTrack? track, TimelineItem? item, float cursorSeconds)
    {
        var entries = new List<(string?, Action?)>();
        if (Document == null || _shownClip == null || track?.Id != EventsTrackId)
        {
            return entries;
        }

        float playhead = Timeline.CurrentTimeSeconds;
        entries.Add(("Add event at cursor", () => AddEvent(cursorSeconds)));
        entries.Add(("Add event at playhead", () => AddEvent(playhead)));
        if (item?.Source is int)
        {
            string name = item.DisplayName ?? string.Empty;
            float first = item.StartTime;
            entries.Add((null, null));
            entries.Add(($"Copy {name}", () => CopyEvents(item)));
            entries.Add(($"Duplicate {name} at cursor", () => DuplicateEvents(item, OnImage(cursorSeconds) - first)));
            entries.Add(($"Duplicate {name} at playhead", () => DuplicateEvents(item, OnImage(playhead) - first)));
            entries.Add(($"Delete {name}", () => DeleteEvents(EditedItems(item))));

            // Each event of one instant stays within reach.
            TimelineItem[] instant = Timeline.Model!.Items
                .Where(other => other.Source is int && IsSameInstant(other.StartTime, item.StartTime))
                .ToArray();
            if (instant.Length > 1)
            {
                entries.Add((null, null));
                foreach (TimelineItem other in instant)
                {
                    entries.Add(($"Select {other.DisplayName}", () => Timeline.SetSelectedItemId(other.Id, true)));
                }
            }
        }

        if (_clipboard.Count > 0)
        {
            entries.Add((null, null));
            entries.Add(("Paste at cursor", () => PasteEvents(cursorSeconds)));
            entries.Add(("Paste at playhead", () => PasteEvents(playhead)));
        }

        return entries;
    }

    MGContextMenu? ITimelineContextMenuProvider.CreateContextMenu(TimelineControl timeline, TimelineTrack? track, TimelineItem? item, float cursorTime)
    {
        IReadOnlyList<(string? Label, Action? Run)> entries = BuildMenu(track, item, cursorTime);
        if (entries.Count == 0)
        {
            return null;
        }

        var menu = new MGContextMenu(_window, string.Empty);
        foreach ((string? label, Action? run) in entries)
        {
            if (label == null)
            {
                menu.AddSeparator();
            }
            else
            {
                menu.AddButton(FTTokenizer.EscapeMarkdown(label), _ => run!());
            }
        }

        return menu;
    }

    MGContextMenu? ITimelineContextMenuProvider.CreateTrackHeaderContextMenu(TimelineControl timeline, TimelineTrack track) => null;
}
