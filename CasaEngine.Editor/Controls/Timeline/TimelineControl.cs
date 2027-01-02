#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Input.Keyboard;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.Editor.Controls.Timeline.Rendering;
using CasaEngine.Editor.Controls.Timeline.Menu;
using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls.Timeline;

internal class TimelineControl : MGGrid
{
    private readonly RowDefinition _scrollBarRow;
    private readonly ColumnDefinition _trackColumn;
    private readonly MGGrid _timelineGrid;
    private readonly TimelineCornerHeader _cornerHeader;
    private readonly TimelineRuler _ruler;
    private readonly TimelineTrackHeaderPanel _trackHeaderPanel;
    private readonly TimelineViewport _viewport;
    private readonly TimelineHorizontalScrollBar _horizontalScrollBar;
    private readonly MGScrollViewer? _scrollViewer;
    private readonly ColumnDefinition? _contentTrackColumn;
    private int _lastScrollBarWidth;
    private TimelineModel? _model;
    private float _currentTimeSeconds;
    private bool _suppressScrollBarCallback;
    private int _lastViewportWidth = -1;
    private float _lastPixelsPerSecond = float.NaN;
    private float _lastTimelineEndSeconds = float.NaN;

    /// <summary>True when the ruler stays fixed while track headers and the track area scroll vertically together.</summary>
    public bool VerticalScrollEnabled { get; }

    /// <summary>True when a click picks the most specific item under the cursor instead of the first one found.</summary>
    public bool PreciseHitTestEnabled { get; }

    internal TimelineRuler Ruler => _ruler;

    internal bool PlayheadEnabled { get; init; } = true;

    internal bool PreserveRequestedEditBounds { get; init; }

    internal bool CancelDragWithEscape { get; init; }

    /// <summary>True when a double-click on the empty part of an editable track asks to insert an item there; off by default.</summary>
    internal bool InsertOnDoubleClick { get; init; }

    /// <summary>True when the time and image number of a dragged item are shown near the cursor; off by default.</summary>
    internal bool DragTimeLabelEnabled { get; init; }

    /// <summary>The text shown near the cursor during a drag, or null when none is shown.</summary>
    internal string? DragTimeLabelText => _viewport.DragTimeLabelText;

    internal void CancelPointerEdit() => _viewport.CancelPointerEdit();

    /// <summary>True while an item is being dragged, the release included: a duplicate asked then is the one of the drag.</summary>
    internal bool IsDraggingItem => _viewport.IsDraggingItem;

    /// <summary>True when holding the left button down in the ruler and moving the mouse scrubs the playhead continuously; otherwise only a click does.</summary>
    public bool RulerDragScrubEnabled { get; }

    /// <summary>True when dragging an item in time keeps the distance between the cursor and the start of the item that it had when the item was grabbed
    /// (between 0 and its duration); otherwise the start of the item goes under the cursor.</summary>
    public bool KeepGrabOffsetEnabled { get; }

    /// <summary>
    /// True when an item dragged in time may also be dropped on another track: the track under the cursor is highlighted during the
    /// drag, and a release on another track raises <see cref="ItemTrackChangeCommitted"/> (or moves the item through the adapter),
    /// even at an unchanged time; otherwise a drag changes only the time. An item that does not move in time but has
    /// <see cref="TimelineItem.CanChangeTrack"/> is dragged to another track with its time locked. Off by default.
    /// </summary>
    public bool TrackChangeEnabled { get; }

    /// <summary>
    /// True when Ctrl+click adds an item to the selection or takes it out (the last clicked is <see cref="SelectedItemId"/>); a drag of a
    /// selected item then raises <see cref="ItemsMoveCommitted"/> for all of them, and Delete <see cref="ItemsDeleteRequested"/>. Off by default.
    /// </summary>
    public bool MultiSelectEnabled { get; }

    /// <summary>Height of one track row in pixels; <see cref="TimelineControlMetrics.TrackRowHeight"/> unless a compact height was requested.</summary>
    public int TrackRowHeight { get; }

    public TimelineViewState ViewState { get; } = new();

    public TimelineViewTransform ViewTransform { get; } = new();

    public ITimelineEditPolicy? EditPolicy { get; set; }

    public ITimelineAdapter? Adapter { get; set; }

    public ITimelineItemRenderer ItemRenderer { get; set; } = new DefaultTimelineItemRenderer();

    internal ITimelineContextMenuProvider? ContextMenuProvider { get; set; }

    /// <summary>The preview the keys of the timeline drive (ADR-0550): Space, Home, End, Left, Right, and Escape during a move.</summary>
    internal ITimelineTransport? Transport { get; set; }

    /// <summary>
    /// Takes over the keys of the transport: it receives Space, Home, End, Left or Right and whether Alt is down, and returns
    /// true when the key is taken. Without it, the keys go to <see cref="Transport"/>.
    /// </summary>
    internal Func<Keys, bool, bool>? TransportKeys { get; set; }

    public TimelineSnapSettings SnapSettings { get; } = new();

    public TimelineModel? Model => _model;

    public float CurrentTimeSeconds => _currentTimeSeconds;

    public float MinimumPixelsPerSecond { get; set; } = 48f;

    public float MaximumPixelsPerSecond { get; set; } = 288f;

    public float PixelsPerSecond
    {
        get => ViewState.PixelsPerSecond;
        set => SetPixelsPerSecond(value);
    }

    public string CornerHeaderText
    {
        get => _cornerHeader.Text;
        set => _cornerHeader.Text = value ?? string.Empty;
    }

    public string TrackHeaderText
    {
        get => _trackHeaderPanel.Text;
        set => _trackHeaderPanel.Text = value ?? string.Empty;
    }

    public event Action<float>? PixelsPerSecondChanged;

    public event Action<TimelineItem?>? SelectedItemChanged;

    public event Action<TimelineTrack?>? SelectedTrackChanged;

    public event Action<float>? TimeScrubbed;

    public event Action<TimelineItem, float>? ItemTimeEditCommitted;

    /// <summary>An item dropped on another track, with <see cref="TrackChangeEnabled"/>: the item, the target track and the start time.</summary>
    public event Action<TimelineItem, TimelineTrack, float>? ItemTrackChangeCommitted;

    /// <summary>The selected items changed, with <see cref="MultiSelectEnabled"/>: all of them, the last clicked first.</summary>
    public event Action<IReadOnlyList<TimelineItem>>? SelectedItemsChanged;

    /// <summary>Several selected items dragged in time together, with <see cref="MultiSelectEnabled"/>: the items and the offset in seconds.</summary>
    public event Action<IReadOnlyList<TimelineItem>, float>? ItemsMoveCommitted;

    /// <summary>Delete with several selected items, with <see cref="MultiSelectEnabled"/>: the items, the last clicked first.</summary>
    public event Action<IReadOnlyList<TimelineItem>>? ItemsDeleteRequested;

    public event Action<TimelineItem, float, float>? ItemResizeCommitted;

    public event Action<TimelineTrack, float>? InsertRequested;

    public event Action<TimelineItem, float>? DuplicateRequested;

    public event Action<TimelineItem>? DeleteRequested;

    public event Action<TimelineItem>? CopyRequested;

    public event Action<TimelineTrack, float>? PasteRequested;

    public event Action<TimelineTrack, string>? TrackRenameRequested;

    public event Action<TimelineTrack, string>? TrackLabelEditCommitted;

    public TimelineControl(MGWindow window)
        : this(window, verticalScroll: false, preciseHitTest: false)
    {
    }

    /// <param name="verticalScroll">Scrolls the track headers and the track area vertically under a fixed ruler, and takes the height
    /// given by the parent instead of the height of the content.</param>
    /// <param name="preciseHitTest">Makes a click pick a marker before a bar and the shortest bar first.</param>
    /// <param name="trackRowHeight">Height of a track row in pixels; the default keeps the height of every existing timeline.</param>
    /// <param name="rulerDragScrub">Makes dragging in the ruler scrub the playhead continuously instead of only a click; off by default.</param>
    /// <param name="keepGrabOffset">Makes a dragged item keep the place where it was grabbed instead of jumping so that its start is under the cursor; off by default.</param>
    /// <param name="multiSelect">Lets Ctrl+click select several items, moved and deleted together (<see cref="MultiSelectEnabled"/>); off by default.</param>
    /// <param name="trackChange">Lets a dragged item be dropped on another track (<see cref="TrackChangeEnabled"/>); off by default.</param>
    public TimelineControl(MGWindow window, bool verticalScroll, bool preciseHitTest, int trackRowHeight = TimelineControlMetrics.TrackRowHeight, bool rulerDragScrub = false, bool keepGrabOffset = false, bool trackChange = false, bool multiSelect = false)
        : base(window)
    {
        if (trackRowHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trackRowHeight), "The track row height must be positive.");
        }

        VerticalScrollEnabled = verticalScroll;
        PreciseHitTestEnabled = preciseHitTest;
        RulerDragScrubEnabled = rulerDragScrub;
        KeepGrabOffsetEnabled = keepGrabOffset;
        TrackChangeEnabled = trackChange;
        MultiSelectEnabled = multiSelect;
        TrackRowHeight = trackRowHeight;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        ColumnSpacing = 0;
        RowSpacing = 0;

        AddColumn(GridLength.CreateWeightedLength(1));
        AddRow(verticalScroll ? GridLength.CreateWeightedLength(1) : GridLength.Auto);
        _scrollBarRow = AddRow(GridLength.CreatePixelLength(0));

        _timelineGrid = new MGGrid(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            ColumnSpacing = 1,
            RowSpacing = 1,
            GridLineMargin = 0,
            GridLinesVisibility = GridLinesVisibility.InnerHorizontal | GridLinesVisibility.InnerVertical,
            HorizontalGridLineBrush = new MGSolidFillBrush(CasaEngine.Editor.Styling.EditorThemePalette.PreviewSurfaceBorder),
            VerticalGridLineBrush = new MGSolidFillBrush(CasaEngine.Editor.Styling.EditorThemePalette.PreviewSurfaceBorder),
        };
        _trackColumn = _timelineGrid.AddColumn(GridLength.CreatePixelLength(TimelineControlMetrics.TrackColumnWidth));
        _timelineGrid.AddColumn(GridLength.CreateWeightedLength(1));
        _timelineGrid.AddRow(GridLength.Auto);
        _timelineGrid.AddRow(verticalScroll ? GridLength.CreateWeightedLength(1) : GridLength.Auto);

        _cornerHeader = new TimelineCornerHeader(window);
        _ruler = new TimelineRuler(window, this);
    _trackHeaderPanel = new TimelineTrackHeaderPanel(window, this);
        _trackHeaderPanel.TrackLabelEdited += (lane, label) =>
        {
            if (Adapter != null)
            {
                Adapter.RenameTrack(lane.Id, label);
            }
            else
            {
                TrackLabelEditCommitted?.Invoke(lane, label);
            }
        };
        _viewport = new TimelineViewport(window, this);
        _horizontalScrollBar = new TimelineHorizontalScrollBar(window);
        _horizontalScrollBar.ValueChangedNonAlloc += OnHorizontalScrollBarValueChanged;

        _timelineGrid.TryAddChild(0, 0, _cornerHeader);
        _timelineGrid.TryAddChild(0, 1, _ruler);
        if (verticalScroll)
        {
            MGGrid contentGrid = new(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Top,
                ColumnSpacing = 1,
                RowSpacing = 0,
                GridLineMargin = 0,
                GridLinesVisibility = GridLinesVisibility.InnerVertical,
                VerticalGridLineBrush = new MGSolidFillBrush(CasaEngine.Editor.Styling.EditorThemePalette.PreviewSurfaceBorder),
            };
            _contentTrackColumn = contentGrid.AddColumn(GridLength.CreatePixelLength(TimelineControlMetrics.TrackColumnWidth));
            contentGrid.AddColumn(GridLength.CreateWeightedLength(1));
            contentGrid.AddRow(GridLength.Auto);
            contentGrid.TryAddChild(0, 0, _trackHeaderPanel);
            contentGrid.TryAddChild(0, 1, _viewport);

            _scrollViewer = new MGScrollViewer(window, ScrollBarVisibility.Auto, ScrollBarVisibility.Disabled)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            _scrollViewer.SetContent(contentGrid);
            _timelineGrid.TryAddChild(1, 0, new GridSpan(1, 2), _scrollViewer);
        }
        else
        {
            _timelineGrid.TryAddChild(1, 0, _trackHeaderPanel);
            _timelineGrid.TryAddChild(1, 1, _viewport);
        }

        TryAddChild(0, 0, _timelineGrid);
        TryAddChild(1, 0, _horizontalScrollBar);

        ViewState.PixelsPerSecond = 96f;
        SyncTransformFromViewState();
        UpdateHorizontalScrollBarState();

        KeyboardHandler.Pressed += OnKeyboardPressed;
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        UpdateTrackColumnWidth();
        UpdateRulerScrollBarMargin();

        int viewportWidth = (int)MathF.Round(_viewport.GetVisibleTimeAreaWidth());
        float timelineEndSeconds = GetTimelineEndSeconds();
        if (viewportWidth == _lastViewportWidth
            && Math.Abs(_lastPixelsPerSecond - ViewState.PixelsPerSecond) < TimelineControlMetrics.Epsilon
            && Math.Abs(_lastTimelineEndSeconds - timelineEndSeconds) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        _lastViewportWidth = viewportWidth;
        _lastPixelsPerSecond = ViewState.PixelsPerSecond;
        _lastTimelineEndSeconds = timelineEndSeconds;
        UpdateHorizontalScrollBarState();
    }

    public void SetModel(TimelineModel? model)
    {
        _model = model;
        _viewport.ClearHover();

        if (_model == null)
        {
            _currentTimeSeconds = 0f;
            ViewState.SelectedItemId = null;
            ViewState.ExtraSelectedItemIds.Clear();
            ViewState.SelectedTrackId = null;
        }
        else
        {
            _currentTimeSeconds = Math.Clamp(_currentTimeSeconds, 0f, GetTimelineEndSeconds());
            TimelineItem? selectedEvent = GetSelectedItem();
            if (ViewState.SelectedItemId.HasValue && selectedEvent == null)
            {
                ViewState.SelectedItemId = null;
            }

            ViewState.ExtraSelectedItemIds.RemoveAll(id => FindItem(id) == null);
            if (ViewState.SelectedItemId == null)
            {
                ViewState.ExtraSelectedItemIds.Clear();
            }

            if (selectedEvent != null)
            {
                ViewState.SelectedTrackId = selectedEvent.TrackId;
            }
            else if (_model.Tracks.Count > 0 && (!ViewState.SelectedTrackId.HasValue || GetTrack(ViewState.SelectedTrackId.Value) == null))
            {
                ViewState.SelectedTrackId = _model.Tracks[0].Id;
            }
            else if (_model.Tracks.Count == 0)
            {
                ViewState.SelectedTrackId = null;
            }
        }

        _trackHeaderPanel.RefreshRows();
        UpdateTrackColumnWidth();
        ClampScrollToViewport();
        UpdateHorizontalScrollBarState();
        InvalidateViewPresentation();
    }

    /// <summary>
    /// Takes into account new times of the items of the current model (start, duration, total duration) when its tracks and
    /// items are the same: the current time stays in the timeline, the scroll and the scroll bar follow the new duration and
    /// the view is drawn again. The track headers and the selection are kept; a new structure goes through <see cref="SetModel"/>.
    /// </summary>
    public void NotifyItemTimesChanged()
    {
        if (_model == null)
        {
            return;
        }

        _currentTimeSeconds = Math.Clamp(_currentTimeSeconds, 0f, GetTimelineEndSeconds());
        ClampScrollToViewport();
        UpdateHorizontalScrollBarState();
        InvalidateViewPresentation();
    }

    /// <summary>The header column that shows a row per track (tests).</summary>
    internal TimelineTrackHeaderPanel TrackHeaderPanel => _trackHeaderPanel;

    /// <summary>Width of the time area in pixels, 0 before the first layout.</summary>
    public float VisibleTimeAreaWidth => _viewport.GetVisibleTimeAreaWidth();

    /// <summary>
    /// Sets the horizontal zoom so that <paramref name="seconds"/> plus a margin fill the time area, within the zoom limits, and
    /// scrolls to the start. Does nothing, and returns false, before the first layout or for a duration that is not positive.
    /// </summary>
    /// <param name="seconds">The time to fit.</param>
    /// <param name="marginFraction">The room kept free after it, as a fraction of <paramref name="seconds"/>.</param>
    public bool FitTimeToWidth(float seconds, float marginFraction)
    {
        float width = _viewport.GetVisibleTimeAreaWidth();
        if (width <= 0f || seconds <= 0f)
        {
            return false;
        }

        ViewState.ScrollX = 0f;
        SyncTransformFromViewState();
        SetPixelsPerSecond(width / (seconds * (1f + Math.Max(0f, marginFraction))));
        ClampScrollToViewport();
        UpdateHorizontalScrollBarState();
        InvalidateViewPresentation();
        return true;
    }

    /// <summary>Clears the selected track, so that no track looks selected; a click on a track or an item selects one again.</summary>
    public void ClearSelectedTrack()
    {
        if (!ViewState.SelectedTrackId.HasValue)
        {
            return;
        }

        ViewState.SelectedTrackId = null;
        _trackHeaderPanel.RefreshSelection();
        InvalidateViewPresentation();
    }

    /// <summary>Vertical scroll offset of the track area in pixels; 0 without the vertical scroll option.</summary>
    public float ScrollY => _scrollViewer?.VerticalOffset ?? 0f;

    /// <summary>Visible height of the track area; 0 without the vertical scroll option.</summary>
    public int TrackAreaViewportHeight => _scrollViewer?.ContentViewport.Height ?? 0;

    /// <summary>Height of the track area content, headers included; 0 without the vertical scroll option.</summary>
    public int TrackAreaContentHeight => _scrollViewer?.Content?.AllocatedBounds.Height ?? 0;

    /// <summary>True when the vertical scroll bar is currently shown.</summary>
    public bool IsVerticalScrollBarVisible => _scrollViewer?.VSBBounds.HasValue ?? false;

    /// <summary>Scrolls vertically the minimum needed to bring a track into view. Does nothing without the vertical scroll option.</summary>
    public void EnsureTrackVisible(Guid trackId)
    {
        if (_scrollViewer == null)
        {
            return;
        }

        int trackIndex = GetTrackIndex(trackId);
        if (trackIndex < 0)
        {
            return;
        }

        float offset = TimelineVerticalScroll.GetOffsetToReveal(
            trackIndex,
            _scrollViewer.VerticalOffset,
            _scrollViewer.ContentViewport.Height,
            TrackRowHeight);
        if (Math.Abs(offset - _scrollViewer.VerticalOffset) >= TimelineControlMetrics.Epsilon)
        {
            _scrollViewer.VerticalOffset = offset;
        }
    }

    public void SetCurrentTimeSeconds(float currentTimeSeconds)
    {
        SetCurrentTimeSeconds(currentTimeSeconds, notify: false);
    }

    public void SetCurrentTimeSeconds(float currentTimeSeconds, bool notify)
    {
        float actualTime = Math.Clamp(currentTimeSeconds, 0f, GetTimelineEndSeconds());
        if (Math.Abs(_currentTimeSeconds - actualTime) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        _currentTimeSeconds = actualTime;
        InvalidateViewPresentation();
        if (notify)
        {
            NotifyTimeScrubbed(actualTime);
        }
    }

    /// <summary>Fait defiler horizontalement le minimum necessaire pour que <paramref name="timeSeconds"/>
    /// reste visible dans la zone temporelle (utilise pour que la vue suive la tete de lecture).</summary>
    public void EnsureTimeVisible(float timeSeconds)
    {
        float viewportWidth = _viewport.GetVisibleTimeAreaWidth();
        if (viewportWidth <= 0f)
        {
            return;
        }

        float timelineEndSeconds = GetTimelineEndSeconds();
        float contentX = ViewTransform.TimeToContentX(Math.Clamp(timeSeconds, 0f, timelineEndSeconds));
        float margin = Math.Min(TimelineControlMetrics.PlayheadFollowMargin, viewportWidth * 0.5f);
        float desiredScrollX = ViewState.ScrollX;

        if (contentX < ViewState.ScrollX + margin)
        {
            desiredScrollX = contentX - margin;
        }
        else if (contentX > ViewState.ScrollX + viewportWidth - margin)
        {
            desiredScrollX = contentX - viewportWidth + margin;
        }

        desiredScrollX = ViewTransform.ClampScrollX(desiredScrollX, timelineEndSeconds, viewportWidth);
        if (Math.Abs(ViewState.ScrollX - desiredScrollX) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        ViewState.ScrollX = desiredScrollX;
        SyncTransformFromViewState();
        UpdateHorizontalScrollBarState();
        InvalidateViewPresentation();
    }

    public void SetSelectedItemId(Guid? selectedEventId)
    {
        SetSelectedItemId(selectedEventId, true);
    }

    public void SetSelectedItemId(Guid? selectedEventId, bool notify)
    {
        Guid? actualSelectedEventId = selectedEventId;
        TimelineItem? selectedEvent = null;
        if (actualSelectedEventId.HasValue)
        {
            selectedEvent = FindItem(actualSelectedEventId.Value);
            if (selectedEvent == null)
            {
                actualSelectedEventId = null;
            }
        }

        // One item selected this way: the other items of a multiple selection are left.
        bool hadExtras = ViewState.ExtraSelectedItemIds.Count > 0;
        ViewState.ExtraSelectedItemIds.Clear();
        if (ViewState.SelectedItemId == actualSelectedEventId)
        {
            if (selectedEvent != null && ViewState.SelectedTrackId != selectedEvent.TrackId)
            {
                SetSelectedTrackId(selectedEvent.TrackId, notify);
            }

            if (hadExtras)
            {
                InvalidateViewPresentation();
                if (notify)
                {
                    SelectedItemsChanged?.Invoke(GetSelectedItems());
                }
            }

            return;
        }

        ViewState.SelectedItemId = actualSelectedEventId;
        if (selectedEvent != null)
        {
            SetSelectedTrackId(selectedEvent.TrackId, notify);
        }

        InvalidateViewPresentation();
        if (notify)
        {
            SelectedItemChanged?.Invoke(selectedEvent);
            if (MultiSelectEnabled)
            {
                SelectedItemsChanged?.Invoke(GetSelectedItems());
            }
        }
    }

    /// <summary>True when the item is selected: the last clicked one or, with <see cref="MultiSelectEnabled"/>, one of the others.</summary>
    public bool IsItemSelected(Guid itemId)
    {
        return ViewState.SelectedItemId == itemId || ViewState.ExtraSelectedItemIds.Contains(itemId);
    }

    /// <summary>The selected items of the model: the last clicked first, then the others in the order they were added.</summary>
    public IReadOnlyList<TimelineItem> GetSelectedItems()
    {
        var items = new List<TimelineItem>(1 + ViewState.ExtraSelectedItemIds.Count);
        if (GetSelectedItem() is { } primary)
        {
            items.Add(primary);
        }

        for (int index = 0; index < ViewState.ExtraSelectedItemIds.Count; index++)
        {
            if (FindItem(ViewState.ExtraSelectedItemIds[index]) is { } item)
            {
                items.Add(item);
            }
        }

        return items;
    }

    /// <summary>
    /// Ctrl+click (<see cref="MultiSelectEnabled"/>): a selected item leaves the selection, another one joins it and becomes the last
    /// clicked. Without the option, the item becomes the only selected one.
    /// </summary>
    public void ToggleItemSelection(Guid itemId, bool notify)
    {
        if (!MultiSelectEnabled)
        {
            SetSelectedItemId(itemId, notify);
            return;
        }

        TimelineItem? item = FindItem(itemId);
        if (item == null)
        {
            return;
        }

        var extras = ViewState.ExtraSelectedItemIds;
        if (ViewState.SelectedItemId == itemId)
        {
            // The last clicked leaves: the last one added before it takes its place.
            ViewState.SelectedItemId = null;
            if (extras.Count > 0)
            {
                ViewState.SelectedItemId = extras[^1];
                extras.RemoveAt(extras.Count - 1);
            }
        }
        else if (!extras.Remove(itemId))
        {
            if (ViewState.SelectedItemId is { } previous)
            {
                extras.Add(previous);
            }

            ViewState.SelectedItemId = itemId;
        }

        InvalidateViewPresentation();
        if (notify)
        {
            SelectedItemChanged?.Invoke(GetSelectedItem());
            SelectedItemsChanged?.Invoke(GetSelectedItems());
        }
    }

    /// <summary>
    /// Selects these items, <paramref name="primaryId"/> as the last clicked (with <see cref="MultiSelectEnabled"/>; without it, only
    /// <paramref name="primaryId"/>). Ids that the model does not hold are left out. Raises no event: for an owner that restores its
    /// selection after a rebuild.
    /// </summary>
    public void SetSelectedItemIds(Guid? primaryId, IEnumerable<Guid> otherIds)
    {
        ArgumentNullException.ThrowIfNull(otherIds);
        SetSelectedItemId(primaryId, false);
        if (!MultiSelectEnabled || ViewState.SelectedItemId == null)
        {
            return;
        }

        foreach (Guid id in otherIds)
        {
            if (id != ViewState.SelectedItemId && !ViewState.ExtraSelectedItemIds.Contains(id) && FindItem(id) != null)
            {
                ViewState.ExtraSelectedItemIds.Add(id);
            }
        }

        InvalidateViewPresentation();
    }

    public void SetSelectedTrackId(Guid? selectedLaneId)
    {
        SetSelectedTrackId(selectedLaneId, true);
    }

    public void SetSelectedTrackId(Guid? selectedLaneId, bool notify)
    {
        Guid? actualSelectedLaneId = selectedLaneId;
        if (_model == null || _model.Tracks.Count == 0)
        {
            actualSelectedLaneId = null;
        }
        else
        {
            if (actualSelectedLaneId.HasValue && GetTrack(actualSelectedLaneId.Value) == null)
            {
                actualSelectedLaneId = null;
            }

            actualSelectedLaneId ??= _model.Tracks[0].Id;
        }

        if (ViewState.SelectedTrackId == actualSelectedLaneId)
        {
            return;
        }

        ViewState.SelectedTrackId = actualSelectedLaneId;
        _trackHeaderPanel.RefreshSelection();
        InvalidateViewPresentation();
        if (notify)
        {
            SelectedTrackChanged?.Invoke(GetSelectedTrack());
        }
    }

    internal float GetTimelineEndSeconds()
    {
        float timelineEndSeconds = Math.Max(0f, _currentTimeSeconds);
        if (_model != null)
        {
            timelineEndSeconds = Math.Max(timelineEndSeconds, Math.Max(0f, _model.DurationSeconds));
            for (var index = 0; index < _model.Items.Count; index++)
            {
                timelineEndSeconds = Math.Max(timelineEndSeconds, _model.Items[index].StartTime);
            }
        }

        float viewportWidth = _viewport.GetVisibleTimeAreaWidth();
        if (viewportWidth > 0f)
        {
            float visibleEndSeconds = ViewTransform.ViewportXToTime(viewportWidth);
            timelineEndSeconds = Math.Max(timelineEndSeconds, visibleEndSeconds);
        }

        return timelineEndSeconds > 0f ? timelineEndSeconds : 1f;
    }

    internal void NotifyTimeScrubbed(float timeSeconds)
    {
        if (Adapter != null)
        {
            Adapter.OnCurrentTimeChanged(timeSeconds);
        }
        else
        {
            TimeScrubbed?.Invoke(timeSeconds);
        }
    }

    protected void NotifyDuplicateRequested(TimelineItem timelineEvent, float timeSeconds)
    {
        float actualTime = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (Adapter != null)
        {
            Adapter.DuplicateItem(timelineEvent.Id, timelineEvent.TrackId, actualTime);
        }
        else
        {
            DuplicateRequested?.Invoke(timelineEvent, actualTime);
        }
    }

    protected void NotifyDeleteRequested(TimelineItem timelineEvent)
    {
        if (Adapter != null)
        {
            Adapter.DeleteItem(timelineEvent.Id);
        }
        else
        {
            DeleteRequested?.Invoke(timelineEvent);
        }
    }

    protected void NotifyCopyRequested(TimelineItem timelineEvent)
    {
        CopyRequested?.Invoke(timelineEvent);
    }

    protected void NotifyPasteRequested(TimelineTrack lane, float timeSeconds)
    {
        PasteRequested?.Invoke(lane, Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds()));
    }

    internal int GetTrackCount()
    {
        return _model?.Tracks.Count > 0 ? _model.Tracks.Count : 1;
    }

    internal Rectangle GetTrackBounds(Rectangle layoutBounds, int laneIndex)
    {
        Rectangle contentBounds = GetTrackContentBounds(layoutBounds);
        int actualLaneIndex = Math.Clamp(laneIndex, 0, GetTrackCount() - 1);
        int top = contentBounds.Top + (actualLaneIndex * TrackRowHeight);
        return new Rectangle(layoutBounds.Left, top, Math.Max(1, layoutBounds.Width), TrackRowHeight);
    }

    internal TimelineTrack? GetTrackAtY(Rectangle layoutBounds, int y)
    {
        if (_model == null || _model.Tracks.Count == 0)
        {
            return null;
        }

        Rectangle contentBounds = GetTrackContentBounds(layoutBounds);
        if (y < contentBounds.Top || y >= contentBounds.Bottom)
        {
            return null;
        }

        int laneIndex = Math.Clamp((y - contentBounds.Top) / TrackRowHeight, 0, _model.Tracks.Count - 1);
        return _model.Tracks[laneIndex];
    }

    /// <summary>The track whose row holds <paramref name="y"/>, or null above the first row or below the last one (no clamping).</summary>
    internal TimelineTrack? GetTrackUnderY(Rectangle layoutBounds, int y)
    {
        if (_model == null || _model.Tracks.Count == 0)
        {
            return null;
        }

        Rectangle contentBounds = GetTrackContentBounds(layoutBounds);
        int offset = y - contentBounds.Top;
        if (offset < 0 || y >= contentBounds.Bottom)
        {
            return null;
        }

        int laneIndex = offset / TrackRowHeight;
        return laneIndex < _model.Tracks.Count ? _model.Tracks[laneIndex] : null;
    }

    internal int GetTrackIndex(Guid laneId)
    {
        if (_model == null)
        {
            return -1;
        }

        for (var index = 0; index < _model.Tracks.Count; index++)
        {
            if (_model.Tracks[index].Id == laneId)
            {
                return index;
            }
        }

        return -1;
    }

    internal TimelineTrack? GetTrack(Guid laneId)
    {
        if (_model == null)
        {
            return null;
        }

        for (var index = 0; index < _model.Tracks.Count; index++)
        {
            if (_model.Tracks[index].Id == laneId)
            {
                return _model.Tracks[index];
            }
        }

        return null;
    }

    internal TimelineTrack? GetSelectedTrack()
    {
        if (_model == null || _model.Tracks.Count == 0)
        {
            return null;
        }

        if (ViewState.SelectedTrackId.HasValue)
        {
            TimelineTrack? lane = GetTrack(ViewState.SelectedTrackId.Value);
            if (lane != null)
            {
                return lane;
            }
        }

        return _model.Tracks.Count > 0 ? _model.Tracks[0] : null;
    }

    internal float SnapTime(float time, TimelineItem? item, TimelineSnapEdge edge = TimelineSnapEdge.Start)
    {
        if (_model == null || EditPolicy == null || !SnapSettings.IsEnabled)
        {
            return time;
        }

        TimelineSnapContext context = new()
        {
            Model = _model,
            Track = item != null ? GetTrack(item.TrackId) : null,
            Item = item,
            SnapSettings = SnapSettings,
            Edge = edge,
        };
        return EditPolicy.SnapTime(time, context);
    }

    internal void CommitDraggedItemTime(Guid eventId, float timeSeconds)
    {
        TimelineItem? timelineEvent = FindItem(eventId);
        if (timelineEvent == null || !timelineEvent.IsEditable)
        {
            return;
        }

        float actualTime = PreserveRequestedEditBounds ? timeSeconds : Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (PreserveRequestedEditBounds
            ? actualTime == timelineEvent.StartTime
            : Math.Abs(actualTime - timelineEvent.StartTime) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        if (!IsEditAllowed(timelineEvent, actualTime, timelineEvent.Duration, isResize: false))
        {
            return;
        }

        if (Adapter != null)
        {
            Adapter.MoveItem(timelineEvent.Id, timelineEvent.TrackId, actualTime);
        }
        else
        {
            ItemTimeEditCommitted?.Invoke(timelineEvent, actualTime);
        }
    }

    /// <summary>
    /// Commits a move: with <see cref="TrackChangeEnabled"/> and a target track other than the item's, a track change, validated
    /// against the target track and committed even at an unchanged time; otherwise a change of time on the item's own track.
    /// </summary>
    internal void CommitDraggedItem(Guid itemId, float timeSeconds, Guid? targetTrackId)
    {
        TimelineItem? item = FindItem(itemId);
        TimelineTrack? target = TrackChangeEnabled && targetTrackId is { } trackId && item != null && trackId != item.TrackId
            ? GetTrack(trackId)
            : null;
        if (target == null)
        {
            CommitDraggedItemTime(itemId, timeSeconds);
            return;
        }

        if (!item!.IsEditable)
        {
            return;
        }

        float actualTime = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (!IsEditAllowed(item, actualTime, item.Duration, isResize: false, target))
        {
            return;
        }

        if (Adapter != null)
        {
            Adapter.MoveItem(item.Id, target.Id, actualTime);
        }
        else
        {
            ItemTrackChangeCommitted?.Invoke(item, target, actualTime);
        }
    }

    /// <summary>
    /// Commits the move of a group (<see cref="MultiSelectEnabled"/>): the dragged item moved to <paramref name="timeSeconds"/>, every
    /// selected item moves by the same offset. No track change with several items. An unchanged time commits nothing.
    /// </summary>
    internal void CommitDraggedItems(Guid itemId, float timeSeconds)
    {
        TimelineItem? dragged = FindItem(itemId);
        if (dragged == null || !dragged.IsEditable)
        {
            return;
        }

        float offset = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds()) - dragged.StartTime;
        if (Math.Abs(offset) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        // The owner gets every selected item, so that it can name the one that cannot move; an adapter moves the editable ones.
        var selected = GetSelectedItems();
        if (Adapter != null)
        {
            foreach (var item in selected.Where(item => item.IsEditable))
            {
                Adapter.MoveItem(item.Id, item.TrackId, Math.Max(0f, item.StartTime + offset));
            }
        }
        else
        {
            ItemsMoveCommitted?.Invoke(selected, offset);
        }
    }

    /// <summary>True when a drag of <paramref name="itemId"/> moves a group: several items are selected and it is one of them.</summary>
    internal bool MovesGroup(Guid itemId)
    {
        return MultiSelectEnabled && ViewState.ExtraSelectedItemIds.Count > 0 && IsItemSelected(itemId) && FindItem(itemId) is not { MovesAlone: true };
    }

    internal void CommitDraggedItemResize(Guid itemId, float newStartTime, float newDuration)
    {
        TimelineItem? item = FindItem(itemId);
        if (item == null || !item.IsEditable)
        {
            return;
        }

        float actualStart = PreserveRequestedEditBounds ? newStartTime : Math.Clamp(newStartTime, 0f, GetTimelineEndSeconds());
        float actualDuration = PreserveRequestedEditBounds ? newDuration : Math.Max(0f, newDuration);
        bool unchanged = PreserveRequestedEditBounds
            ? actualStart == item.StartTime && actualDuration == item.Duration
            : Math.Abs(actualStart - item.StartTime) < TimelineControlMetrics.Epsilon
                && Math.Abs(actualDuration - item.Duration) < TimelineControlMetrics.Epsilon;
        if (unchanged)
        {
            return;
        }

        if (!IsEditAllowed(item, actualStart, actualDuration, isResize: true))
        {
            return;
        }

        if (Adapter != null)
        {
            Adapter.ResizeItem(item.Id, actualStart, actualDuration);
        }
        else
        {
            ItemResizeCommitted?.Invoke(item, actualStart, actualDuration);
        }
    }

    private bool IsEditAllowed(TimelineItem item, float newStartTime, float newDuration, bool isResize, TimelineTrack? targetTrack = null)
    {
        if (EditPolicy == null || _model == null)
        {
            return true;
        }

        TimelineTrack? track = targetTrack ?? GetTrack(item.TrackId);
        if (track == null)
        {
            return true;
        }

        if (isResize)
        {
            if (!EditPolicy.CanResizeItem(item, newStartTime, newDuration))
            {
                return false;
            }
        }
        else if (!EditPolicy.CanMoveItem(item, track, newStartTime))
        {
            return false;
        }

        return EditPolicy.ValidateMove(_model, item, track, newStartTime, newDuration).IsValid;
    }

    internal void DuplicateDraggedItem(Guid eventId, float timeSeconds)
    {
        TimelineItem? timelineEvent = FindItem(eventId);
        if (timelineEvent == null || !timelineEvent.IsEditable)
        {
            return;
        }

        float actualTime = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (Adapter != null)
        {
            Adapter.DuplicateItem(timelineEvent.Id, timelineEvent.TrackId, actualTime);
        }
        else
        {
            DuplicateRequested?.Invoke(timelineEvent, actualTime);
        }
    }

    internal bool TryInsertAtSelectedTrack(float timeSeconds)
    {
        TimelineTrack? lane = GetSelectedTrack();
        if (lane == null || !lane.IsEditable)
        {
            return false;
        }

        float actualTime = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (Adapter != null)
        {
            Adapter.InsertItem(lane.Id, actualTime);
        }
        else
        {
            InsertRequested?.Invoke(lane, actualTime);
        }

        return true;
    }

    internal bool TryDuplicateSelectedItem(float timeSeconds)
    {
        TimelineItem? selectedEvent = GetSelectedItem();
        if (selectedEvent == null || !selectedEvent.IsEditable)
        {
            return false;
        }

        float actualTime = Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds());
        if (Adapter != null)
        {
            Adapter.DuplicateItem(selectedEvent.Id, selectedEvent.TrackId, actualTime);
        }
        else
        {
            DuplicateRequested?.Invoke(selectedEvent, actualTime);
        }

        return true;
    }

    internal bool TryDeleteSelectedItem()
    {
        if (MultiSelectEnabled && ViewState.ExtraSelectedItemIds.Count > 0)
        {
            var selected = GetSelectedItems().Where(item => item.IsEditable).ToList();
            if (selected.Count == 0)
            {
                return false;
            }

            if (Adapter != null)
            {
                foreach (var item in selected)
                {
                    Adapter.DeleteItem(item.Id);
                }
            }
            else
            {
                ItemsDeleteRequested?.Invoke(selected);
            }

            return true;
        }

        TimelineItem? selectedEvent = GetSelectedItem();
        if (selectedEvent == null || !selectedEvent.IsEditable)
        {
            return false;
        }

        if (Adapter != null)
        {
            Adapter.DeleteItem(selectedEvent.Id);
        }
        else
        {
            DeleteRequested?.Invoke(selectedEvent);
        }

        return true;
    }

    internal bool TryCopySelectedItem()
    {
        TimelineItem? selectedEvent = GetSelectedItem();
        if (selectedEvent == null || !selectedEvent.IsEditable)
        {
            return false;
        }

        CopyRequested?.Invoke(selectedEvent);
        return true;
    }

    internal bool TryPasteToSelectedTrack(float timeSeconds)
    {
        TimelineTrack? lane = GetSelectedTrack();
        if (lane == null || !lane.IsEditable)
        {
            return false;
        }

        PasteRequested?.Invoke(lane, Math.Clamp(timeSeconds, 0f, GetTimelineEndSeconds()));
        return true;
    }

    internal MGContextMenu? CreateContextMenu(TimelineTrack? lane, TimelineItem? timelineEvent, float cursorTimeSeconds)
    {
        if (ContextMenuProvider != null)
        {
            return ContextMenuProvider.CreateContextMenu(this, lane, timelineEvent, cursorTimeSeconds);
        }

        return BuildDefaultContextMenu(lane, timelineEvent, cursorTimeSeconds);
    }

    private MGContextMenu? BuildDefaultContextMenu(TimelineTrack? lane, TimelineItem? timelineEvent, float cursorTimeSeconds)
    {
        if (ParentWindow == null)
        {
            return null;
        }

        MGContextMenu menu = new(ParentWindow, string.Empty);
        float actualCursorTime = Math.Clamp(cursorTimeSeconds, 0f, GetTimelineEndSeconds());

        if (lane != null && lane.IsEditable)
        {
            string laneLabel = string.IsNullOrWhiteSpace(lane.Label) ? "lane" : lane.Label;
            menu.AddButton($"Add on {FTTokenizer.EscapeMarkdown(laneLabel)} at cursor", _ => InsertRequested?.Invoke(lane, actualCursorTime));
            menu.AddButton($"Add on {FTTokenizer.EscapeMarkdown(laneLabel)} at playhead", _ => InsertRequested?.Invoke(lane, CurrentTimeSeconds));
        }

        if (timelineEvent != null && timelineEvent.IsEditable)
        {
            if (menu.Items.Count > 0)
            {
                menu.AddSeparator();
            }

            string itemLabel = string.IsNullOrWhiteSpace(timelineEvent.ItemType) ? "item" : timelineEvent.ItemType;
            menu.AddButton($"Copy {FTTokenizer.EscapeMarkdown(itemLabel)}", _ => CopyRequested?.Invoke(timelineEvent));
            menu.AddButton($"Duplicate {FTTokenizer.EscapeMarkdown(itemLabel)} at cursor", _ => DuplicateRequested?.Invoke(timelineEvent, actualCursorTime));
            menu.AddButton($"Duplicate {FTTokenizer.EscapeMarkdown(itemLabel)} at playhead", _ => DuplicateRequested?.Invoke(timelineEvent, CurrentTimeSeconds));
            menu.AddButton($"Delete {FTTokenizer.EscapeMarkdown(itemLabel)}", _ => DeleteRequested?.Invoke(timelineEvent));
        }

        if (lane != null && lane.IsEditable)
        {
            if (menu.Items.Count > 0)
            {
                menu.AddSeparator();
            }

            menu.AddButton($"Paste on {FTTokenizer.EscapeMarkdown(lane.Label)} at cursor", _ => PasteRequested?.Invoke(lane, actualCursorTime));
            menu.AddButton($"Paste on {FTTokenizer.EscapeMarkdown(lane.Label)} at playhead", _ => PasteRequested?.Invoke(lane, CurrentTimeSeconds));
        }

        return menu.Items.Count > 0 ? menu : null;
    }

    internal MGContextMenu? CreateTrackHeaderContextMenu(TimelineTrack lane)
    {
        if (ContextMenuProvider != null)
        {
            return ContextMenuProvider.CreateTrackHeaderContextMenu(this, lane);
        }

        return BuildDefaultTrackHeaderContextMenu(lane);
    }

    private MGContextMenu? BuildDefaultTrackHeaderContextMenu(TimelineTrack lane)
    {
        if (ParentWindow == null)
        {
            return null;
        }

        MGContextMenu menu = new(ParentWindow, string.Empty);
        if (lane.IsEditable)
        {
            menu.AddButton("Rename track", _ => TrackRenameRequested?.Invoke(lane, lane.Label));
            menu.AddButton("Paste on track at playhead", _ => PasteRequested?.Invoke(lane, CurrentTimeSeconds));
        }

        return menu.Items.Count > 0 ? menu : null;
    }

    internal void ApplyMouseWheelZoom(float wheelSteps, float anchorViewportX)
    {
        if (Math.Abs(wheelSteps) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        float actualAnchorViewportX = Math.Max(0f, anchorViewportX);
        float anchorTimeSeconds = ViewTransform.ViewportXToTime(actualAnchorViewportX);
        float desiredPixelsPerSecond = ViewState.PixelsPerSecond * MathF.Pow(TimelineControlMetrics.MouseWheelZoomMultiplier, wheelSteps);
        SetPixelsPerSecond(desiredPixelsPerSecond, actualAnchorViewportX, anchorTimeSeconds);
    }

    internal void InvalidateViewPresentation()
    {
        ArrangeChanged(this, true);
    }

    private void SetPixelsPerSecond(float desiredPixelsPerSecond)
    {
        SetPixelsPerSecond(desiredPixelsPerSecond, null, null);
    }

    private void SetPixelsPerSecond(float desiredPixelsPerSecond, float? anchorViewportX, float? anchorTimeSeconds)
    {
        float actualPixelsPerSecond = Math.Clamp(desiredPixelsPerSecond, MinimumPixelsPerSecond, MaximumPixelsPerSecond);
        if (Math.Abs(ViewState.PixelsPerSecond - actualPixelsPerSecond) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        ViewState.PixelsPerSecond = actualPixelsPerSecond;
        if (anchorViewportX.HasValue && anchorTimeSeconds.HasValue)
        {
            ViewState.ScrollX = ViewTransform.GetScrollXForAnchor(anchorTimeSeconds.Value, anchorViewportX.Value, actualPixelsPerSecond);
        }

        SyncTransformFromViewState();
        ClampScrollToViewport();
        UpdateHorizontalScrollBarState();
        InvalidateViewPresentation();
        PixelsPerSecondChanged?.Invoke(actualPixelsPerSecond);
    }

    private TimelineItem? GetSelectedItem()
    {
        if (!ViewState.SelectedItemId.HasValue)
        {
            return null;
        }

        return FindItem(ViewState.SelectedItemId.Value);
    }

    private bool ContainsItem(Guid eventId)
    {
        return FindItem(eventId) != null;
    }

    internal TimelineItem? FindItem(Guid eventId)
    {
        if (_model == null)
        {
            return null;
        }

        for (var index = 0; index < _model.Items.Count; index++)
        {
            if (_model.Items[index].Id == eventId)
            {
                return _model.Items[index];
            }
        }

        return null;
    }

    private Rectangle GetTrackContentBounds(Rectangle layoutBounds)
    {
        int top = layoutBounds.Top + TimelineControlMetrics.ViewportVerticalPadding;
        int height = Math.Max(1, GetTrackCount() * TrackRowHeight);
        return new Rectangle(layoutBounds.Left, top, Math.Max(1, layoutBounds.Width), height);
    }

    private void ClampScrollToViewport()
    {
        ViewState.ScrollX = ViewTransform.ClampScrollX(ViewState.ScrollX, GetTimelineEndSeconds(), _viewport.GetVisibleTimeAreaWidth());
        SyncTransformFromViewState();
    }

    private void SyncTransformFromViewState()
    {
        ViewTransform.PixelsPerSecond = ViewState.PixelsPerSecond;
        ViewTransform.ScrollX = ViewState.ScrollX;
    }

    private void UpdateHorizontalScrollBarState()
    {
        float viewportWidth = _viewport.GetVisibleTimeAreaWidth();
        float maxScrollX = ViewTransform.GetMaxScrollX(GetTimelineEndSeconds(), viewportWidth);
        float clampedScrollX = ViewTransform.ClampScrollX(ViewState.ScrollX, GetTimelineEndSeconds(), viewportWidth);
        bool hasHorizontalScroll = maxScrollX > TimelineControlMetrics.Epsilon;

        if (Math.Abs(ViewState.ScrollX - clampedScrollX) >= TimelineControlMetrics.Epsilon)
        {
            ViewState.ScrollX = clampedScrollX;
            SyncTransformFromViewState();
        }

        _suppressScrollBarCallback = true;
        _horizontalScrollBar.SetRange(0f, Math.Max(0f, maxScrollX));
        _horizontalScrollBar.Value = clampedScrollX;
        _horizontalScrollBar.IsEnabled = hasHorizontalScroll;
        _horizontalScrollBar.Visibility = hasHorizontalScroll ? Visibility.Visible : Visibility.Collapsed;
        _suppressScrollBarCallback = false;

        int rowHeight = hasHorizontalScroll ? TimelineControlMetrics.ScrollBarRowHeight : 0;
        if (!_scrollBarRow.Length.IsPixelLength || _scrollBarRow.Length.Pixels != rowHeight)
        {
            _scrollBarRow.Length = GridLength.CreatePixelLength(rowHeight);
        }
    }

    private void UpdateTrackColumnWidth()
    {
        float desiredWidth = _trackHeaderPanel.GetDesiredColumnWidth();
        int width = (int)MathF.Ceiling(Math.Max(TimelineControlMetrics.TrackColumnWidth, desiredWidth));
        if (_trackColumn.Length.IsPixelLength && _trackColumn.Length.Pixels == width)
        {
            return;
        }

        _trackColumn.Length = GridLength.CreatePixelLength(width);
        if (_contentTrackColumn != null)
        {
            _contentTrackColumn.Length = GridLength.CreatePixelLength(width);
        }
    }

    /// <summary>Keeps the time scale of the fixed ruler aligned with the track area when the vertical scroll bar takes some width.</summary>
    private void UpdateRulerScrollBarMargin()
    {
        if (_scrollViewer == null)
        {
            return;
        }

        int width = _scrollViewer.VSBBounds?.Width ?? 0;
        if (width == _lastScrollBarWidth)
        {
            return;
        }

        _lastScrollBarWidth = width;
        _ruler.Margin = new MonoGame.Extended.Thickness(0, 0, width, 0);
    }

    private void OnHorizontalScrollBarValueChanged(object? sender, (float PreviousValue, float NewValue) e)
    {
        if (_suppressScrollBarCallback)
        {
            return;
        }

        float actualScrollX = ViewTransform.ClampScrollX(e.NewValue, GetTimelineEndSeconds(), _viewport.GetVisibleTimeAreaWidth());
        if (Math.Abs(ViewState.ScrollX - actualScrollX) < TimelineControlMetrics.Epsilon)
        {
            return;
        }

        ViewState.ScrollX = actualScrollX;
        SyncTransformFromViewState();
        InvalidateViewPresentation();
    }

    private void OnKeyboardPressed(object? sender, BaseKeyPressedEventArgs e)
    {
        if (e.IsHandled)
        {
            return;
        }

        bool controlDown = KeyboardHandler.Tracker.IsControlDown;
        bool transportKey = !controlDown && e.Key is Keys.Space or Keys.Home or Keys.End;
        if (transportKey ? !HandleTransportKey(e.Key) : !HandleShortcut(e.Key, controlDown))
        {
            return;
        }

        e.SetHandledBy(this, false);
    }

    // The arrows reach an element as navigation actions that MGUI takes before any key event: they are treated here so that the
    // focus stays on the timeline and does not go to a neighbour.
    public override bool TryHandleNavigationAction(UINavigationAction action)
    {
        return action switch
        {
            UINavigationAction.MoveLeft => HandleTransportKey(Keys.Left),
            UINavigationAction.MoveRight => HandleTransportKey(Keys.Right),
            _ => false,
        };
    }

    // A key of the transport is taken whether the preview accepts the request or not: the timeline keeps the focus.
    private bool HandleTransportKey(Keys key)
    {
        if (TransportKeys is { } keys)
        {
            return keys(key, KeyboardHandler.Tracker.IsAltDown);
        }

        if (Transport is not { } transport)
        {
            return false;
        }

        if (transport.UnavailableReason == null)
        {
            switch (key)
            {
                case Keys.Space:
                    TimelineTransportCommands.PlayPause(transport);
                    break;
                case Keys.Home:
                    transport.GoToStart();
                    break;
                case Keys.End:
                    TimelineTransportCommands.GoToEnd(transport);
                    break;
                case Keys.Left:
                    transport.StepFrame(-1);
                    break;
                case Keys.Right:
                    transport.StepFrame(1);
                    break;
            }
        }

        return true;
    }

    private bool HandleShortcut(Keys key, bool controlDown)
    {
        if (controlDown && key == Keys.D)
        {
            return TryDuplicateSelectedItem(CurrentTimeSeconds);
        }

        if (controlDown && key == Keys.C)
        {
            return TryCopySelectedItem();
        }

        if (controlDown && key == Keys.V)
        {
            return TryPasteToSelectedTrack(CurrentTimeSeconds);
        }

        switch (key)
        {
            case Keys.Insert:
                return TryInsertAtSelectedTrack(CurrentTimeSeconds);

            case Keys.Delete:
            case Keys.Back:
                return TryDeleteSelectedItem();

            case Keys.Escape:
                if (CancelDragWithEscape && _viewport.CancelPointerEdit())
                {
                    return true;
                }

                if (Transport is { Status: TimelineTransportStatus.Seeking } seeking)
                {
                    seeking.CancelSeek();
                    return true;
                }

                if (ViewState.SelectedItemId.HasValue)
                {
                    SetSelectedItemId(null, true);
                    return true;
                }

                return false;

            default:
                return false;
        }
    }
}