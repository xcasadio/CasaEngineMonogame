# Timeline control architecture

> **Status:** Partial
> **Verified against:** `76fcbb6ca`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How `TimelineControl` is built: its sub-controls and grid layout, view state and time/screen transform, ruler ticks, item drawing, hit testing, selection, scroll and zoom; ideas not built are in the design notes.
> **Code:** `CasaEngine.Editor/Controls/Timeline/` (`TimelineControl`, `TimelineRuler`, `TimelineViewport`, `TimelineTrackHeaderPanel`, `TimelineViewTransform`)

The ideas not built (header buttons, mute/lock/visibility, drag guides, `ViewChanged`, vertical zoom) are in [timeline_control_architecture-design-notes.md](timeline_control_architecture-design-notes.md). The design notes also list multiple selection as unbuilt; the code has it (see Hit test and selection below). The model (tracks, items, `Kind`), the plugged-in abstractions (adapter, policy, renderer, playback) and the construction options are in [timeline-generic.md](timeline-generic.md). The place of the control in the editor shell is in [editor-shell.md](../architecture/editor-shell.md).

## Goal

`TimelineControl` displays, navigates and scrubs a timeline based on time in seconds. It contains no inspection logic: the selected element is exposed through events and the inspection surface, outside the control, connects to them (in the Animation2D editor, `Animation2dAssetInspectorPanel` through `Animation2dTimelineControl`).

## Structure

`TimelineControl` is an `internal` `MGGrid` that composes specialised sub-controls and shares the model, the view state and the transform between them:

```text
TimelineControl
 ├─ CornerHeader               (TimelineCornerHeader)
 ├─ TimelineRuler
 ├─ TrackHeaderPanel           (TimelineTrackHeaderPanel)
 ├─ TimelineViewport
 └─ HorizontalScrollBar        (TimelineHorizontalScrollBar, an MGSlider)
```

| Class | Role |
|---|---|
| `TimelineControl` | Root control: holds `Model`, `ViewState`, `ViewTransform`, the selection, the public events, the consumers (`Adapter`, `EditPolicy`, `ItemRenderer`, `SnapSettings`, `Transport`); synchronises the ruler, the viewport and the scroll bar; keyboard routing, including the keys of the transport ([timeline-playback.md](timeline-playback.md), ADR-0550) (see `timeline-generic.md`). |
| `TimelineCornerHeader` | Top-left cell: a text (`Tracks` by default; property `CornerHeaderText`). |
| `TimelineRuler` | Draws the major and minor ticks, the labels, the playhead; click (and, with the option, drag) to move the playhead; wheel zoom. |
| `TimelineTrackHeaderPanel` | One row per track: label, selection, inline rename (event `TrackLabelEdited`). With no track, a row shows the text `TrackHeaderText`. |
| `TimelineViewport` | Draws the background, the rows, the time grid, the playhead and the items; hit test; click selection; item drag; tooltip of the hovered item; wheel zoom. |
| `TimelineViewState` (`internal`) | Zoom (`PixelsPerSecond`), scroll (`ScrollX`), `SelectedItemId`, `SelectedTrackId`, and `ExtraSelectedItemIds` for the multiple selection. No business data. |
| `TimelineViewTransform` | Time/pixel conversions, shared by the ruler, the viewport, the drawing and the hit test. |
| `TimelineTickCalculator` | Choice of the tick step and label format. |
| `TimelineHitTest` | Pure hit tests on the item list of a track. |

The viewport draws its items itself: there is no child control per item.

## Layout

`TimelineControl` has one column and two rows: the inner grid then the horizontal scroll bar.

```text
TimelineControl (MGGrid: 1 column, 2 rows)
 ├─ row 0: inner grid
 │    column 0: width in pixels = max(120, width wanted by the track labels)
 │    column 1: time area (weight 1)
 │    (0,0) CornerHeader   (0,1) TimelineRuler
 │    (1,0) TrackHeaderPanel   (1,1) TimelineViewport
 └─ row 1: HorizontalScrollBar (height 0, then 16 px when scrolling exists)
```

- The scroll bar is an `MGSlider` placed in row 1 of the control, across its whole width (not only under the time area); it is visible only if the content overflows the time area (`maxScrollX > 0`). Moving it updates `ViewState.ScrollX`.
- The layout and the margins (`TimeAreaPaddingLeft` 8, `TimeAreaPaddingRight` 12, `ViewportVerticalPadding` 6, track row 34 px by default) are in `TimelineControlMetrics`.
- With the vertical scroll option, the headers and the viewport are placed in a vertical `MGScrollViewer` under the ruler (see `timeline-generic.md`).
- The track column does not scroll horizontally: only the viewport (and the ruler) follow `ScrollX`.

## View state and transform

`TimelineViewState`: `PixelsPerSecond` (96 at the start), `ScrollX`, `SelectedItemId`, `SelectedTrackId`, `ExtraSelectedItemIds`. The model (`TimelineModel`) holds no zoom, no scroll and no selection. The selection is stored by identifier, not by reference to the visual control.

`TimelineViewTransform` (public): `PixelsPerSecond`, `ScrollX`, `TimeToContentX`, `ContentXToTime`, `TimeToViewportX` (= time × pixels/s − `ScrollX`), `ViewportXToTime`, `GetContentWidth`, `GetScrollXForAnchor`, `GetMaxScrollX`, `ClampScrollX`. The control copies its `ViewState` into `ViewTransform` (`SyncTransformFromViewState`); the ruler and the viewport use the same `ViewTransform` instance, which keeps the labels, the grid, the items and the hit test aligned.

## End of timeline and horizontal scroll

`GetTimelineEndSeconds()` is the greatest of: the current time, `Model.DurationSeconds`, the `StartTime` of each item, and the time visible at the right of the time area; 1 s if it is zero. The content width is that time times `PixelsPerSecond`; the maximum scroll is the content width minus the visible width, and `ScrollX` is bounded between 0 and that maximum (`ClampScrollX`).

## Zoom

The zoom changes `PixelsPerSecond`, bounded by `MinimumPixelsPerSecond` (48) and `MaximumPixelsPerSecond` (288), properties the consumer can change (the Animation2D editor sets them to 0.5 and 5 times 96). The wheel (above the time area of the viewport and above the ruler) multiplies by 1.12 per notch of 120; the zoom is centred on the mouse position: the time under the mouse is kept (`GetScrollXForAnchor`) then `ScrollX` is bounded. `PixelsPerSecondChanged` signals the change.

## Time ruler

- Major step: the first candidate of `0.1 / 0.25 / 0.5 / 1 / 2 / 5 / 10 / 15 / 30 / 60` seconds whose spacing in pixels reaches 64 (`MajorTickTargetPixels`); 60 s if none fits. Minor step: a fifth of the major step, at least 0.02 s.
- The ticks are drawn up to the end of the timeline; only the major ticks have labels, and they carry no unit (the time in seconds with at most two decimals or, if `Model.TimeUnit` is `Frames`, the frame number rounded from `Model.FrameRate`).
- The vertical grid of the viewport follows the same steps (major ones more marked).

## Item drawing

`TimelineViewport.DrawItems` goes through `Model.Items`, skips the items with no track or outside the visible area, computes the bounds (zero width for an instant item, from start to end for `Duration` and `Range`) and delegates the drawing to `ItemRenderer` (see `timeline-generic.md`). The default renderer draws a diamond of half-size 7 px (`ItemHalfSize`) for an instant item. The visual state passed to the renderer says selected, hovered, dragged. During a drag, the drawn position is that of the drag in progress, not that of the model. The track rows are alternating backgrounds, the selected track is tinted; the playhead is a vertical line.

## Hit test and selection

- Hit test: `TimelineHitTest.HitTestTrack` (or `HitTestTrackPrecise` with the option) on the track under the cursor. An instant item is hit within a radius of 14 px (`ItemHitRadius`) around its time (distance to the row centre), not in a fixed square; a `Duration` or `Range` item is hit on its bar widened by 5 px on each side (`ResizeHandleWidth`) and within the row (2 px vertical margin). The first `Duration` or `Range` item hit wins; failing that, the nearest instant item (see `timeline-generic.md` for the precise mode).
- On release of the left button in the time area (outside a drag), the viewport selects the track under the cursor and the item hit; with no item hit, it also moves the playhead to the click time (`TimeScrubbed` or `Adapter.OnCurrentTimeChanged`, with no item selection notification).
- Selection API: `SetSelectedItemId(id, notify)`, `SetSelectedTrackId(id, notify)`, events `SelectedItemChanged(TimelineItem?)` and `SelectedTrackChanged(TimelineTrack?)`. Selecting an item also selects its track. Without the `multiSelect` option there is one selected item and one selected track; with it, `ExtraSelectedItemIds` holds the other items and `SelectedItemsChanged` reports them (see `timeline-generic.md`, ADR-0314). There is no public `SelectedEvent` property: the identifier is in `ViewState`.
- A hover updates the hovered item and its tooltip (`TimelineItem.ToolTipText`).
- With `InsertOnDoubleClick`, `TimelineViewport` handles `LMBDoubleClickedInside`: on the empty part of an editable track it asks for an insertion at the cursor (see `timeline-generic.md`). The first click of the double-click still selects and moves the playhead.

## Time label of a drag

With `DragTimeLabelEnabled`, `TimelineViewport` draws a label after the items: `TimelineDragLabel` (`Rendering/`) keeps the text while the shown milliseconds and image number stay the same, so an unchanged value allocates nothing, and places the label above and to the right of the cursor, on the other side or clamped at the edges of the view. The text is measured only when it changes.

## Integration with an inspection surface

The control exposes `SelectedItemChanged` and `SelectedTrackChanged`; the parent connects its own inspection logic. In the Animation2D editor, `Animation2dTimelineControl` translates these events into indexes (`ItemSelected`, `TrackSelected`) for `Animation2dAssetInspectorPanel`, which edits the properties.

## Performance

The drawing is concentrated in `TimelineRuler` and `TimelineViewport`: no child control per item, items outside the area skipped, time/pixel conversions centralised in `TimelineViewTransform`, ticks limited to the visible area.

The drawing and hover code was read for allocations (not measured). What the code allocates:

- `TimelineViewport.DrawItems` creates a `TimelineRenderContext` at each draw and resolves the font at each draw ([D24](../audits/retrodoc-review-editor-shell.md)).
- `TimelineRuler.DrawSelf` formats a string for each visible major tick at each draw (`TimelineTickCalculator.FormatTimeLabel`), with no cache ([D19](../audits/retrodoc-review-editor-shell.md)).
- `TimelineViewport.OnMouseMovedInside` creates a `TimelineHitTestResult` at each pointer move over a track, outside a drag; the tooltip string is built only when the hovered item changes ([D25](../audits/retrodoc-review-editor-shell.md)).

No other allocation was seen in these paths. The MGUI drawing calls (`StrokeLineSegment`, `FillRectangle`, `MeasureText`, `ResolveFont`) were not read, so their own cost is not known, and the timeline was not profiled in a running editor (`manual check missing`).

## Tests

`CasaEngine.Tests/Editor/`: `TimelineViewTransformTests`, `TimelineEditingTests` (hit test, time format), `TimelinePreciseHitTestTests`, `TimelineVerticalScrollTests`, `TimelineRulerDragTests`, `TimelineGrabOffsetTests`, `TimelinePlayheadFollowTests`, `TimelineTimeTextWidthTests`, `TimelineEndGrabTests`, `TimelineMultiSelectTests`, `TimelineTrackChangeTests`, `TimelineTrackHeaderReuseTests`, `TimelineDoubleClickInsertTests`, `TimelineDragLabelTests`.
