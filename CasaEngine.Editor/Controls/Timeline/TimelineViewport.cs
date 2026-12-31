#nullable enable

using System;
using System.Globalization;
using CasaEngine.Editor.Controls.Timeline.Editing;
using CasaEngine.Editor.Styling;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Core.UI;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using CasaEngine.Editor.Controls.Timeline.Rendering;
using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls.Timeline;

internal sealed class TimelineViewport : MGElement
{
    private readonly TimelineControl _owner;
    private readonly MGToolTip _itemToolTip;
    private TimelineItem? _hoveredItem;
    private TimelineItem? _pressedItem;
    private TimelineHitTestArea _pressedArea = TimelineHitTestArea.None;
    private TimelineRenderContext? _renderContext;
    private TimelineItem? _draggedItem;
    private DragMode _dragMode = DragMode.None;
    private float _dragStartTime;

    // The track under the cursor during a move, when the control lets an item change track (TrackChangeEnabled); else null.
    private Guid? _dragTargetTrackId;
    private float _dragDuration;
    private float _dragGrabOffset;
    private bool _ignoreNextRelease;

    // The time label of a drag (DragTimeLabelEnabled): the cursor in layout space, and the size of the last measured text.
    private readonly TimelineDragLabel _dragLabel = new();
    private Point? _dragCursor;
    private string? _measuredLabel;
    private Point _measuredLabelSize;

    private enum DragMode
    {
        None,
        Move,
        ResizeStart,
        ResizeEnd,

        // A drag to another track with the time locked (TimelineItem.CanChangeTrack).
        ChangeTrack
    }

    public TimelineViewport(MGWindow window, TimelineControl owner)
        : base(window, MGElementType.Misc)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;

        _itemToolTip = new MGToolTip(window, this, 0, 0)
        {
            ShowDelayOverride = TimeSpan.Zero,
        };

        MouseHandler.DragStartCondition = DragStartCondition.MouseMovedAfterPress;
        MouseHandler.LMBPressedInside += OnLeftMousePressedInside;
        MouseHandler.LMBReleasedInside += OnLeftMouseReleasedInside;
        MouseHandler.LMBDoubleClickedInside += OnLeftMouseDoubleClickedInside;
        MouseHandler.RMBReleasedInside += OnRightMouseReleasedInside;
        MouseHandler.DragStart += OnDragStart;
        MouseHandler.Dragged += OnDragged;
        MouseHandler.DragEnd += OnDragEnd;
        MouseHandler.MovedInside += OnMouseMovedInside;
        MouseHandler.Exited += OnMouseExited;
        MouseHandler.Scrolled += OnScrolled;
    }

    public override Thickness MeasureSelfOverride(Size availableSize, out Thickness sharedSize)
    {
        sharedSize = new Thickness(0);
        int desiredHeight = (TimelineControlMetrics.ViewportVerticalPadding * 2) + (_owner.GetTrackCount() * _owner.TrackRowHeight);
        return new Thickness(availableSize.Width, desiredHeight, 0, 0);
    }

    public float GetVisibleTimeAreaWidth()
    {
        return Math.Max(0f, LayoutBounds.Width - TimelineControlMetrics.TimeAreaPaddingLeft - TimelineControlMetrics.TimeAreaPaddingRight);
    }

    public override void DrawSelf(ElementDrawArgs DA, Rectangle layoutBounds)
    {
        if (layoutBounds.Width <= 0 || layoutBounds.Height <= 0)
        {
            return;
        }

        Vector2 origin = DA.Offset.ToVector2();
        DA.Context.FillRectangle(origin, new RectangleF(layoutBounds.X, layoutBounds.Y, layoutBounds.Width, layoutBounds.Height), EditorThemePalette.PreviewSurfaceBackground * DA.Opacity);

        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        DrawLaneBackgrounds(DA, origin, layoutBounds);

        Color borderColor = EditorThemePalette.PreviewSurfaceBorder * DA.Opacity;
        Color gridColor = borderColor * 0.65f;

        float timelineEndSeconds = _owner.GetTimelineEndSeconds();
        float majorTickStep = TimelineTickCalculator.GetMajorTickStepSeconds(_owner.ViewTransform.PixelsPerSecond, TimelineControlMetrics.MajorTickTargetPixels);
        float minorTickStep = TimelineTickCalculator.GetMinorTickStepSeconds(majorTickStep);
        float contentLeft = timeAreaBounds.Left;
        int startIndex = (int)MathF.Floor(Math.Max(0f, _owner.ViewTransform.ViewportXToTime(-TimelineControlMetrics.TimeAreaPaddingLeft)) / minorTickStep);
        int endIndex = (int)MathF.Ceiling(Math.Max(0f, _owner.ViewTransform.ViewportXToTime(timeAreaBounds.Width + TimelineControlMetrics.TimeAreaPaddingRight)) / minorTickStep) + 1;
        for (var index = startIndex; index <= endIndex; index++)
        {
            float timeSeconds = index * minorTickStep;
            if (timeSeconds < 0f)
            {
                continue;
            }

            if (timeSeconds > timelineEndSeconds + TimelineControlMetrics.Epsilon)
            {
                break;
            }

            // Up to the edges of the view, padding included: what scrolls in shows as soon as it enters the view.
            float x = contentLeft + _owner.ViewTransform.TimeToViewportX(timeSeconds);
            if (x < layoutBounds.Left - TimelineControlMetrics.Epsilon || x > layoutBounds.Right + TimelineControlMetrics.Epsilon)
            {
                continue;
            }

            bool isMajor = IsMajorTick(timeSeconds, majorTickStep);
            DA.Context.StrokeLineSegment(origin, new Vector2(x, timeAreaBounds.Top), new Vector2(x, timeAreaBounds.Bottom), isMajor ? gridColor : gridColor * 0.5f, 1f);
        }

        if (_owner.PlayheadEnabled)
        {
            DrawPlayhead(DA, origin, layoutBounds, timeAreaBounds);
        }
        DrawItems(DA, layoutBounds, timeAreaBounds);
        DrawDragLabel(DA, origin, layoutBounds);
    }

    internal bool IsDraggingItem => _draggedItem != null;

    internal string? DragTimeLabelText
    {
        get
        {
            if (!_owner.DragTimeLabelEnabled || _draggedItem == null || _dragCursor == null || _dragMode == DragMode.ChangeTrack)
            {
                return null;
            }

            float time = _dragMode == DragMode.ResizeEnd ? _dragStartTime + _dragDuration : _dragStartTime;
            return _dragLabel.Get(time, _owner.Model?.FrameRate ?? 60f);
        }
    }

    private void DrawDragLabel(ElementDrawArgs DA, Vector2 origin, Rectangle layoutBounds)
    {
        string? label = DragTimeLabelText;
        if (label == null || !TryResolveFont(out ITextMeasurementEngine textEngine, out ResolvedFont font, out float scale))
        {
            return;
        }

        if (!ReferenceEquals(label, _measuredLabel))
        {
            Vector2 textSize = textEngine.MeasureText(font, label);
            _measuredLabel = label;
            _measuredLabelSize = new Point((int)MathF.Ceiling(textSize.X) + 8, (int)MathF.Ceiling(Math.Max(textSize.Y, font.LineHeight)) + 2);
        }

        Rectangle box = TimelineDragLabel.Place(_dragCursor!.Value, _measuredLabelSize, layoutBounds);
        DA.Context.FillRectangle(origin, new RectangleF(box.X, box.Y, box.Width, box.Height), EditorThemePalette.PreviewSurfaceBorder * DA.Opacity);
        Vector2 drawPosition = new Vector2(box.X + 4, box.Y + 1) + (font.DrawOrigin * scale) + origin;
        DA.DT.DrawTextViaEngine(font, label, drawPosition, Color.White * DA.Opacity, font.DrawOrigin, scale);
    }

    private void OnLeftMouseDoubleClickedInside(object? sender, BaseMouseClickedEventArgs e)
    {
        if (!_owner.InsertOnDoubleClick || _owner.Model == null || _draggedItem != null)
        {
            return;
        }

        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        Rectangle layoutBounds = GetInputBounds();
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        if (!timeAreaBounds.Contains(layoutPosition))
        {
            return;
        }

        TimelineTrack? lane = _owner.GetTrackUnderY(layoutBounds, layoutPosition.Y);
        if (lane == null || !lane.IsEditable || HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane).Item != null)
        {
            return;
        }

        _owner.SetSelectedTrackId(lane.Id, true);
        if (_owner.TryInsertAtSelectedTrack(GetTimeAtPosition(layoutPosition.X, timeAreaBounds.Left)))
        {
            e.SetHandledBy(this, false);
        }
    }

    private void DrawLaneBackgrounds(ElementDrawArgs DA, Vector2 origin, Rectangle layoutBounds)
    {
        if (_owner.Model == null || _owner.Model.Tracks.Count == 0)
        {
            return;
        }

        for (var laneIndex = 0; laneIndex < _owner.Model.Tracks.Count; laneIndex++)
        {
            TimelineTrack lane = _owner.Model.Tracks[laneIndex];
            Rectangle laneBounds = _owner.GetTrackBounds(layoutBounds, laneIndex);
            bool isSelected = _owner.ViewState.SelectedTrackId == lane.Id;
            Color laneColor = _draggedItem != null && _dragTargetTrackId == lane.Id && lane.Id != _draggedItem.TrackId
                ? EditorThemePalette.AccentSelection * (0.35f * DA.Opacity)
                : isSelected
                ? EditorThemePalette.AccentSelection * (0.18f * DA.Opacity)
                : (laneIndex % 2 == 0 ? Color.Transparent : Color.Black * (0.08f * DA.Opacity));

            if (laneColor.A > 0)
            {
                DA.Context.FillRectangle(origin, new RectangleF(laneBounds.X, laneBounds.Y, laneBounds.Width, laneBounds.Height), laneColor);
            }

            if (laneIndex > 0)
            {
                DA.Context.StrokeLineSegment(origin, new Vector2(laneBounds.Left, laneBounds.Top), new Vector2(laneBounds.Right, laneBounds.Top), EditorThemePalette.PreviewSurfaceBorder * DA.Opacity, 1f);
            }
        }
    }

    private void DrawPlayhead(ElementDrawArgs DA, Vector2 origin, Rectangle layoutBounds, Rectangle timeAreaBounds)
    {
        float x = timeAreaBounds.Left + _owner.ViewTransform.TimeToViewportX(_owner.CurrentTimeSeconds);
        if (x < timeAreaBounds.Left - TimelineControlMetrics.Epsilon || x > timeAreaBounds.Right + TimelineControlMetrics.Epsilon)
        {
            return;
        }

        Color playheadColor = EditorThemePalette.InlineRenameBorder * DA.Opacity;
        DA.Context.StrokeLineSegment(origin, new Vector2(x, layoutBounds.Top), new Vector2(x, layoutBounds.Bottom), playheadColor, 1.5f);
    }

    private void DrawItems(ElementDrawArgs DA, Rectangle layoutBounds, Rectangle timeAreaBounds)
    {
        if (_owner.Model == null)
        {
            return;
        }

        ITimelineItemRenderer renderer = _owner.ItemRenderer;
        float itemHalfSize = Math.Min(TimelineControlMetrics.ItemHalfSize, Math.Max(3f, (timeAreaBounds.Height * 0.5f) - 1f));
        TryResolveFont(out ITextMeasurementEngine textEngine, out ResolvedFont font, out float fontScale);
        TimelineRenderContext context = _renderContext = TimelineRenderContext.Refresh(_renderContext, _owner.Model,
            _owner.ViewTransform, _owner.CurrentTimeSeconds, textEngine, font, fontScale);

        for (var index = 0; index < _owner.Model.Items.Count; index++)
        {
            TimelineItem item = _owner.Model.Items[index];
            int trackIndex = _owner.GetTrackIndex(item.TrackId);
            if (trackIndex < 0)
            {
                continue;
            }

            TimelineTrack track = _owner.Model.Tracks[trackIndex];
            Rectangle trackBounds = _owner.GetTrackBounds(layoutBounds, trackIndex);
            float renderedStart = GetRenderedItemTime(item);
            float startX = timeAreaBounds.Left + _owner.ViewTransform.TimeToViewportX(renderedStart);

            RectangleF bounds;
            if (item.Kind == TimelineItemKind.Duration || item.Kind == TimelineItemKind.Range)
            {
                float endX = timeAreaBounds.Left + _owner.ViewTransform.TimeToViewportX(renderedStart + Math.Max(0f, GetRenderedItemDuration(item)));
                // An item is skipped only when it is wholly out of the view: one that scrolls in is drawn as soon as it enters,
                // cut by the edge of the view (ClipToBounds), not only once it reaches the time area inside the padding.
                if (endX < layoutBounds.Left - TimelineControlMetrics.Epsilon || startX > layoutBounds.Right + TimelineControlMetrics.Epsilon)
                {
                    continue;
                }

                bounds = new RectangleF(startX, trackBounds.Top, Math.Max(0f, endX - startX), trackBounds.Height);
            }
            else
            {
                if (startX < layoutBounds.Left - itemHalfSize || startX > layoutBounds.Right + itemHalfSize)
                {
                    continue;
                }

                bounds = new RectangleF(startX, trackBounds.Top, 0f, trackBounds.Height);
            }

            renderer.DrawItem(DA, context, track, item, bounds, GetVisualState(item));
        }
    }

    private TimelineItemVisualState GetVisualState(TimelineItem item)
    {
        TimelineItemVisualState state = TimelineItemVisualState.None;
        if (_owner.IsItemSelected(item.Id))
        {
            state |= TimelineItemVisualState.Selected;
        }

        if (_hoveredItem?.Id == item.Id)
        {
            state |= TimelineItemVisualState.Hovered;
        }

        if (_draggedItem != null && (_draggedItem.Id == item.Id || IsGroupDragMember(item)))
        {
            state |= TimelineItemVisualState.Dragging;
        }

        return state;
    }

    private bool TryResolveFont(out ITextMeasurementEngine textEngine, out ResolvedFont font, out float scale)
    {
        textEngine = GetTextEngine();
        font = textEngine.ResolveFont(new FontSpec(ParentWindow.Desktop.DefaultFontFamily, TimelineControlMetrics.LabelFontSize, CustomFontStyles.Normal));
        scale = font.ExactScale;
        return font.IsAvailable;
    }

    private void OnLeftMouseReleasedInside(object? sender, BaseMouseReleasedEventArgs e)
    {
        if (_owner.Model == null)
        {
            return;
        }

        if (_draggedItem != null)
        {
            e.SetHandledBy(this, false);
            return;
        }

        if (_ignoreNextRelease)
        {
            _ignoreNextRelease = false;
            return;
        }

        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        Rectangle layoutBounds = GetInputBounds();
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        if (!timeAreaBounds.Contains(layoutPosition))
        {
            return;
        }

        TimelineTrack? lane = _owner.GetTrackAtY(layoutBounds, layoutPosition.Y);
        if (lane != null)
        {
            _owner.SetSelectedTrackId(lane.Id, true);
        }

        TimelineItem? hitEvent = lane != null ? HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane).Item : null;
        if (hitEvent != null && _owner.MultiSelectEnabled && _owner.KeyboardHandler.Tracker.IsControlDown)
        {
            _owner.ToggleItemSelection(hitEvent.Id, true);
        }
        else
        {
            _owner.SetSelectedItemId(hitEvent?.Id, true);
        }

        if (hitEvent == null && _owner.PlayheadEnabled)
        {
            float timeSeconds = GetTimeAtPosition(layoutPosition.X, timeAreaBounds.Left);
            _owner.SetCurrentTimeSeconds(timeSeconds, notify: false);
            _owner.NotifyTimeScrubbed(timeSeconds);
        }

        _pressedItem = null;
        e.SetHandledBy(this, false);
    }

    private void OnLeftMousePressedInside(object? sender, BaseMousePressedEventArgs e)
    {
        if (_owner.Model == null)
        {
            return;
        }

        Rectangle layoutBounds = GetInputBounds();
        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        if (!timeAreaBounds.Contains(layoutPosition))
        {
            return;
        }

        _owner.Focus(KeyboardFocusSource.Pointer);

        TimelineTrack? lane = _owner.GetTrackAtY(layoutBounds, layoutPosition.Y);
        if (lane != null)
        {
            _owner.SetSelectedTrackId(lane.Id, true);
        }

        TimelineHitTestResult pressed = lane != null
            ? HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane)
            : new TimelineHitTestResult { Area = TimelineHitTestArea.None };
        _pressedItem = pressed.Item;
        _pressedArea = pressed.Area;

        // With several items selectable, Ctrl+click changes the selection on release, and a press on an item of a group keeps the
        // group so that a drag moves it all; a click without a drag then leaves that item alone selected, on release.
        bool toggles = _owner.MultiSelectEnabled && _owner.KeyboardHandler.Tracker.IsControlDown;
        if (_pressedItem != null)
        {
            if (!toggles && !_owner.MovesGroup(_pressedItem.Id))
            {
                _owner.SetSelectedItemId(_pressedItem.Id, true);
            }
        }
        else if (!toggles)
        {
            _owner.SetSelectedItemId(null, true);
        }

        e.SetHandledBy(this, false);
    }

    private void OnRightMouseReleasedInside(object? sender, BaseMouseReleasedEventArgs e)
    {
        if (_owner.Model == null)
        {
            return;
        }

        Rectangle layoutBounds = GetInputBounds();
        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        if (!timeAreaBounds.Contains(layoutPosition))
        {
            return;
        }

        _owner.Focus(KeyboardFocusSource.Pointer);

        TimelineTrack? lane = _owner.GetTrackAtY(layoutBounds, layoutPosition.Y);
        if (lane == null)
        {
            return;
        }

        TimelineItem? hitEvent = HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane).Item;
        _owner.SetSelectedTrackId(lane.Id, true);
        _owner.SetSelectedItemId(hitEvent?.Id, true);

        float timeSeconds = GetTimeAtPosition(layoutPosition.X, timeAreaBounds.Left);
        MGContextMenu? menu = _owner.CreateContextMenu(lane, hitEvent, timeSeconds);
        if (menu != null && menu.TryOpenContextMenu(e.Position))
        {
            e.SetHandledBy(menu, false);
        }
    }

    private void OnDragStart(object? sender, BaseMouseDragStartEventArgs e)
    {
        if (_owner.Model == null || !e.IsLMB || e.Condition != DragStartCondition.MouseMovedAfterPress)
        {
            return;
        }

        if (_pressedItem == null || !_pressedItem.IsEditable)
        {
            return;
        }

        DragMode mode = _pressedArea switch
        {
            TimelineHitTestArea.ResizeStart when _pressedItem.CanResizeStart => DragMode.ResizeStart,
            TimelineHitTestArea.ResizeEnd when _pressedItem.CanResizeEnd => DragMode.ResizeEnd,
            _ when _pressedItem.CanMove => DragMode.Move,
            _ when _pressedItem.CanChangeTrack && _owner.TrackChangeEnabled && !_owner.MovesGroup(_pressedItem.Id) => DragMode.ChangeTrack,
            _ => DragMode.None,
        };

        if (mode == DragMode.None)
        {
            return;
        }

        _draggedItem = _pressedItem;
        _dragMode = mode;
        _dragStartTime = _pressedItem.StartTime;
        _dragTargetTrackId = null;
        _dragDuration = _pressedItem.Duration;
        _dragGrabOffset = 0f;
        _dragCursor = null;
        if (mode == DragMode.Move && _owner.KeepGrabOffsetEnabled)
        {
            // The event carries the position of the press, not the one the drag started to move at.
            Rectangle layoutBounds = GetInputBounds();
            Point pressLayoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
            Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
            float pressTime = GetTimeAtPosition(Math.Max(pressLayoutPosition.X, timeAreaBounds.Left), timeAreaBounds.Left);
            _dragGrabOffset = Math.Clamp(pressTime - _pressedItem.StartTime, 0f, Math.Max(0f, _pressedItem.Duration));
        }

        _owner.Focus(KeyboardFocusSource.Pointer);
        e.SetHandledBy(this, false);
    }

    private void OnDragged(object? sender, BaseMouseDraggedEventArgs e)
    {
        if (_draggedItem == null || !e.IsLMB)
        {
            return;
        }

        Rectangle layoutBounds = GetInputBounds();
        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        _dragCursor = layoutPosition;
        float x = _owner.PreserveRequestedEditBounds ? layoutPosition.X : Math.Max(layoutPosition.X, timeAreaBounds.Left);
        float rawTime = GetTimeAtPosition(x, timeAreaBounds.Left);
        if (_dragGrabOffset > 0f)
        {
            // Only a move can have a grab offset: the item follows the cursor from where it was grabbed.
            rawTime = Math.Max(0f, rawTime - _dragGrabOffset);
        }

        float cursorTime = _owner.SnapTime(
            rawTime,
            _draggedItem,
            _dragMode == DragMode.ResizeEnd ? TimelineSnapEdge.End : TimelineSnapEdge.Start);

        switch (_dragMode)
        {
            case DragMode.ResizeStart:
            {
                float fixedEnd = _draggedItem.StartTime + _draggedItem.Duration;
                float newStart = _owner.PreserveRequestedEditBounds
                    ? cursorTime
                    : Math.Clamp(cursorTime, 0f, fixedEnd - TimelineControlMetrics.MinimumItemDurationSeconds);
                _dragStartTime = newStart;
                _dragDuration = fixedEnd - newStart;
                break;
            }

            case DragMode.ResizeEnd:
            {
                float newEnd = _owner.PreserveRequestedEditBounds
                    ? cursorTime
                    : Math.Max(cursorTime, _draggedItem.StartTime + TimelineControlMetrics.MinimumItemDurationSeconds);
                _dragStartTime = _draggedItem.StartTime;
                _dragDuration = newEnd - _draggedItem.StartTime;
                break;
            }

            case DragMode.ChangeTrack:
            {
                // The time stays: only the track under the cursor follows.
                _dragStartTime = _draggedItem.StartTime;
                _dragDuration = _draggedItem.Duration;
                _dragTargetTrackId = _owner.GetTrackUnderY(layoutBounds, layoutPosition.Y)?.Id;
                break;
            }

            default:
            {
                _dragStartTime = cursorTime;
                _dragDuration = _draggedItem.Duration;
                _dragTargetTrackId = _owner.TrackChangeEnabled && _dragMode == DragMode.Move && !_owner.MovesGroup(_draggedItem.Id)
                    ? _owner.GetTrackUnderY(layoutBounds, layoutPosition.Y)?.Id
                    : null;
                break;
            }
        }

        _owner.InvalidateViewPresentation();
    }

    private void OnDragEnd(object? sender, BaseMouseDragEndEventArgs e)
    {
        if (_draggedItem == null || !e.IsLMB)
        {
            return;
        }

        bool controlDown = _owner.KeyboardHandler.Tracker.IsControlDown;
        if (_dragMode == DragMode.ResizeStart || _dragMode == DragMode.ResizeEnd)
        {
            _owner.CommitDraggedItemResize(_draggedItem.Id, _dragStartTime, _dragDuration);
        }
        else if (_dragMode == DragMode.ChangeTrack)
        {
            // Only a release on another track commits, at the time of the item; no duplicate.
            if (_dragTargetTrackId is { } targetTrackId && targetTrackId != _draggedItem.TrackId)
            {
                _owner.CommitDraggedItem(_draggedItem.Id, _draggedItem.StartTime, targetTrackId);
            }
        }
        else if (controlDown)
        {
            _owner.DuplicateDraggedItem(_draggedItem.Id, _dragStartTime);
        }
        else
        {
            if (_owner.MovesGroup(_draggedItem.Id))
            {
                _owner.CommitDraggedItems(_draggedItem.Id, _dragStartTime);
            }
            else
            {
                _owner.CommitDraggedItem(_draggedItem.Id, _dragStartTime, _dragTargetTrackId);
            }
        }

        CancelPointerEdit();
    }

    internal bool CancelPointerEdit()
    {
        if (_draggedItem == null && _pressedItem == null)
        {
            return false;
        }

        _draggedItem = null;
        _pressedItem = null;
        _dragMode = DragMode.None;
        _dragGrabOffset = 0f;
        _dragTargetTrackId = null;
        _dragCursor = null;
        _ignoreNextRelease = true;
        _owner.InvalidateViewPresentation();
        return true;
    }

    private void OnMouseMovedInside(object? sender, BaseMouseMovedEventArgs e)
    {
        if (_owner.Model == null || _draggedItem != null)
        {
            return;
        }

        Point layoutPosition = ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.CurrentPosition);
        Rectangle layoutBounds = GetInputBounds();
        Rectangle timeAreaBounds = GetTimeAreaBounds(layoutBounds);
        TimelineTrack? lane = timeAreaBounds.Contains(layoutPosition)
            ? _owner.GetTrackAtY(layoutBounds, layoutPosition.Y)
            : null;
        TimelineItem? hitEvent = lane != null
            ? HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane).Item
            : null;

        if (ReferenceEquals(hitEvent, _hoveredItem) || (hitEvent != null && _hoveredItem?.Id == hitEvent.Id))
        {
            return;
        }

        _hoveredItem = hitEvent;
        RefreshToolTip();
        _owner.InvalidateViewPresentation();
    }

    private void OnMouseExited(object? sender, BaseMouseMovedEventArgs e)
    {
        if (_hoveredItem == null || _draggedItem != null)
        {
            return;
        }

        ClearHover();
        _owner.InvalidateViewPresentation();
    }

    internal void ClearHover()
    {
        _hoveredItem = null;
        RefreshToolTip();
    }

    private void OnScrolled(object? sender, BaseMouseScrolledEventArgs e)
    {
        if (_owner.Model == null || e.ScrollWheelDelta == 0)
        {
            return;
        }

        Rectangle bounds = GetInputBounds();
        Point position = _owner.VerticalScrollEnabled
            ? ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position)
            : e.Position;
        if (!bounds.Contains(position))
        {
            return;
        }

        int timeAreaLeft = bounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft;
        int timeAreaRight = bounds.Right - TimelineControlMetrics.TimeAreaPaddingRight;
        if (position.X < timeAreaLeft || position.X > timeAreaRight)
        {
            return;
        }

        float wheelSteps = e.ScrollWheelDelta / 120.0f;
        float anchorViewportX = Math.Clamp(position.X - timeAreaLeft, 0f, GetVisibleTimeAreaWidth());
        _owner.ApplyMouseWheelZoom(wheelSteps, anchorViewportX);
        e.SetHandledBy(this);
    }

    /// <summary>Bounds in layout space used by input. With vertical scrolling the unclipped layout bounds are the only ones that
    /// stay consistent with the track rows once the content is scrolled.</summary>
    private Rectangle GetInputBounds()
    {
        if (_owner.VerticalScrollEnabled)
        {
            return LayoutBounds;
        }

        return !ActualLayoutBounds.IsEmpty ? ActualLayoutBounds : LayoutBounds;
    }

    private TimelineHitTestResult HitTestAt(Point layoutPosition, Rectangle layoutBounds, Rectangle timeAreaBounds, TimelineTrack track)
    {
        int trackIndex = _owner.Model != null ? _owner.GetTrackIndex(track.Id) : -1;
        if (trackIndex < 0)
        {
            return new TimelineHitTestResult { Track = track, Area = TimelineHitTestArea.TrackBody };
        }

        Rectangle trackBounds = _owner.GetTrackBounds(layoutBounds, trackIndex);
        if (_owner.PreciseHitTestEnabled)
        {
            return TimelineHitTest.HitTestTrackPrecise(
                _owner.Model!.Items,
                _owner.ViewTransform,
                timeAreaBounds.Left,
                track,
                trackBounds,
                TimelineControlMetrics.ItemHitRadius,
                TimelineControlMetrics.ResizeHandleWidth,
                layoutPosition);
        }

        return TimelineHitTest.HitTestTrack(
            _owner.Model!.Items,
            _owner.ViewTransform,
            timeAreaBounds.Left,
            track,
            trackBounds,
            TimelineControlMetrics.ItemHitRadius,
            TimelineControlMetrics.ResizeHandleWidth,
            layoutPosition);
    }

    private void RefreshToolTip()
    {
        if (_hoveredItem == null)
        {
            ToolTip = null;
            return;
        }

        string toolTipText = string.IsNullOrWhiteSpace(_hoveredItem.ToolTipText)
            ? BuildDefaultToolTipText(_hoveredItem)
            : _hoveredItem.ToolTipText;
        _itemToolTip.SetContent(FTTokenizer.EscapeMarkdown(toolTipText), null, 12);
        _itemToolTip.ApplySizeToContent(SizeToContent.WidthAndHeight, 40, 24, 520, 360, false);
        ToolTip = _itemToolTip;
    }

    private string BuildDefaultToolTipText(TimelineItem timelineEvent)
    {
        TimelineTrack? lane = _owner.GetTrack(timelineEvent.TrackId);
        string laneLabel = string.IsNullOrWhiteSpace(lane?.Label) ? string.Empty : $"Track: {lane.Label}\n";
        return $"{laneLabel}Type: {timelineEvent.ItemType}\nTime: {GetRenderedItemTime(timelineEvent).ToString("0.###", CultureInfo.InvariantCulture)} s";
    }

    private float GetRenderedItemTime(TimelineItem item)
    {
        if (_draggedItem != null && _draggedItem.Id == item.Id)
        {
            return _dragStartTime;
        }

        if (IsGroupDragMember(item))
        {
            // The other selected items follow the dragged one by the same offset, as the release will move them.
            return MathF.Max(0f, item.StartTime + (_dragStartTime - _draggedItem!.StartTime));
        }

        return item.StartTime;
    }

    // An item that a group move carries along with the dragged item (MultiSelectEnabled): selected, not the dragged one.
    private bool IsGroupDragMember(TimelineItem item)
    {
        return _draggedItem != null
            && _dragMode == DragMode.Move
            && _draggedItem.Id != item.Id
            && _owner.MovesGroup(_draggedItem.Id)
            && _owner.IsItemSelected(item.Id);
    }

    private float GetRenderedItemDuration(TimelineItem item)
    {
        if (_draggedItem != null && _draggedItem.Id == item.Id)
        {
            return _dragDuration;
        }

        return item.Duration;
    }

    private float GetTimeAtPosition(float x, float contentLeft)
    {
        float viewportX = x - contentLeft;
        float contentX = viewportX + _owner.ViewTransform.ScrollX;
        return _owner.PreserveRequestedEditBounds && contentX < 0f
            ? -_owner.ViewTransform.ContentXToTime(-contentX)
            : _owner.ViewTransform.ViewportXToTime(viewportX);
    }

    private static bool IsMajorTick(float timeSeconds, float majorTickStep)
    {
        if (majorTickStep <= 0f)
        {
            return false;
        }

        float ratio = timeSeconds / majorTickStep;
        return Math.Abs(ratio - MathF.Round(ratio)) < 0.01f;
    }

    private static Rectangle GetTimeAreaBounds(Rectangle layoutBounds)
    {
        int width = Math.Max(1, layoutBounds.Width - TimelineControlMetrics.TimeAreaPaddingLeft - TimelineControlMetrics.TimeAreaPaddingRight);
        return new Rectangle(
            layoutBounds.Left + TimelineControlMetrics.TimeAreaPaddingLeft,
            layoutBounds.Top,
            width,
            Math.Max(1, layoutBounds.Height));
    }
}