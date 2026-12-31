# Reusable generic base for CasaEngine timelines

> **Status:** Partial
> **Verified against:** `76fcbb6ca`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The generic timeline control (tracks, items with a duration and a kind, edit policy, adapter, renderer, playback hook) used by the Animation2D editor and the Cutscene Timeline panel; the unbuilt parts are in the design notes.
> **Code:** `CasaEngine.Editor/Controls/Timeline/` (`TimelineControl`, `TimelineModel`), `Animation2dTimelineControl`, `CutsceneTimelinePanel`, `Controls/Cutscenes/CutsceneTimelineKeyRequest`

What was planned and the code does not contain (track properties, per-domain adapters, cutscene playback controllers, `Markers` and `Items` snap modes, extraction to MGUI) is in [timeline-generic-design-notes.md](timeline-generic-design-notes.md). Decisions: see [ADR-0014](../decisions/0014-generic-timeline-base-for-the-editor.md) and [ADR-0135](../decisions/0135-the-cutscene-editor-previews-in-an-isolated-world-and-projects-the-tree-on-a-timeline.md) (which replaces decision 2 of ADR-0014). The place of the control in the shell is in [editor-shell.md](../architecture/editor-shell.md); the layout and hit-test internals are in [timeline_control_architecture.md](timeline_control_architecture.md).

## Principle

The same control, `TimelineControl` (namespace `CasaEngine.Editor.Controls.Timeline`, folder `CasaEngine.Editor/Controls/Timeline/`), serves several editors. It is an `internal` class derived from `MGGrid`. It handles two concepts:

```text
Track = a horizontal line of the timeline
Item  = an element placed on a track at a given time
```

The model is not generic in C# (no `TimelineControl<T>`): each item can reference its business object through `object? Source` (tracks have no `Source`), which avoids spreading type parameters through the control.

The consumers with editing or a specific renderer are below; the particle, visual effect and skeletal clip timelines also build a `TimelineControl`.

| Consumer | File | Mode |
|---|---|---|
| Animation2D editor | `Animation2dTimelineControl.cs` (derives from `TimelineControl`), `Animation2dTimelinePanel.cs`, `Animation2dAssetInspectorPanel.cs` | Instant items, editing by events |
| Cutscene Timeline panel | `CutsceneTimelinePanel.cs` builds a `TimelineControl` whose `TransportKeys` it handles (ADR-0550), with `Cutscenes/CutsceneTimelineItemRenderer.cs` and `Cutscenes/CutsceneTimelineEditPolicy.cs` | Projection of the action tree, no `Adapter` (see [cutscene-editor.md](cutscene-editor.md), ADR-0137) |

There is no audio timeline and no gameplay timeline. The real cutscene model is a tree of actions (`CutsceneAsset.RootAction`), not a flat list: the cutscene timeline is a projection of it, never the source of truth.

## Model

File `TimelineModel.cs` (types `public sealed`).

```csharp
public sealed class TimelineModel
{
    public float DurationSeconds { get; set; }                       // 0 by default
    public TimelineTimeUnit TimeUnit { get; set; } = TimelineTimeUnit.Seconds;   // Seconds | Frames
    public float FrameRate { get; set; } = 60f;
    public List<TimelineTrack> Tracks { get; }
    public List<TimelineItem> Items { get; }
}
```

`TimeUnit` and `FrameRate` serve only to display the ruler (`TimelineTickCalculator.FormatTimeLabel`, called by `TimelineRuler`); time is always stored in seconds. No current consumer sets `TimeUnit` to `Frames` (the cutscene panel sets `Seconds` and sets `FrameRate` to `CutsceneTimelineProjection.FramesPerSecond`).

`TimelineTrack`: `Id` (Guid), `Label`, `IsEditable` (true by default). Nothing else.

`TimelineItem`:

| Property | Role |
|---|---|
| `Id`, `TrackId` | Identifier of the item and its owning track |
| `StartTime`, `Duration` | Start and duration, in seconds (`Duration` = 0 by default) |
| `Kind` | `TimelineItemKind`: `Instant` (default), `Duration`, `Range`, `Marker` |
| `ItemType`, `DisplayName`, `ValueText`, `ToolTipText` | Texts (business type, display, secondary text, tooltip) |
| `IsEditable` (true), `CanMove` (true) | Editing and moving allowed |
| `CanChangeTrack` (false) | With `trackChange`, an item that does not move in time (`CanMove` false) changes track by a vertical drag, its time locked (ADR-0314, O4) |
| `CanResizeStart`, `CanResizeEnd` (false) | Resizing allowed on the left / on the right |
| `Source` | Associated business object (the cutscene timeline puts a `CutsceneTimelineItemInfo` there) |

The resize drag is wired in the control. The cutscene timeline enables `CanResizeEnd` on the actions whose duration can be resized (`CutsceneTimelinePanel`, ADR-0280); no consumer enables `CanResizeStart`. Animation2D events are `Instant` with a zero duration.

Public auxiliary types: `TimelineTimeUnit`, `TimelineViewTransform` (`PixelsPerSecond`, `ScrollX`, time/pixel conversions, zoom anchoring), `TimelineHitTestResult` with `TimelineHitTestArea` (`None`, `TrackHeader`, `TrackBody`, `ItemBody`, `ResizeStart`, `ResizeEnd`, `Ruler`, `Playhead`). `TimelineViewState` (zoom, scroll, selection) is `internal`. The hit tests (`TimelineHitTest.HitTestTrack`, `HitTestTrackPrecise`) return only `None`, `TrackBody`, `ItemBody`, `ResizeStart` and `ResizeEnd`.

## Abstractions plugged into the control

Properties of `TimelineControl`: `Adapter`, `EditPolicy`, `ItemRenderer` (default `DefaultTimelineItemRenderer`), `Transport` (`internal`, see [timeline-playback.md](timeline-playback.md)), `SnapSettings` (read-only, `TimelineSnapSettings`), and `ContextMenuProvider` (`internal`).

### `ITimelineAdapter` (`Editing/`)

```csharp
TimelineModel BuildModel();
void MoveItem(Guid itemId, Guid targetTrackId, float newStartTime);
void ResizeItem(Guid itemId, float newStartTime, float newDuration);
void DeleteItem(Guid itemId);
void DuplicateItem(Guid itemId, Guid targetTrackId, float newStartTime);
void InsertItem(Guid trackId, float time);
void RenameTrack(Guid trackId, string newName);
void OnSelectionChanged(Guid? itemId, Guid? trackId);
void OnCurrentTimeChanged(float time);
```

When `Adapter` is not null, the control calls it for: move (`MoveItem`, with the item's source track), resize, delete, duplicate, insert, track rename (`RenameTrack`), and change of the time by a click or drag in the ruler (`OnCurrentTimeChanged`). When `Adapter` is null, it raises public events instead (see below). `BuildModel` and `OnSelectionChanged` are called by no code of the control. Copy and paste always go through the `CopyRequested` and `PasteRequested` events, even with an `Adapter`.

### `ITimelineEditPolicy` (`Editing/`)

`SnapTime(time, TimelineSnapContext)`, `CanMoveItem`, `CanResizeItem`, `CanInsertItem`, `ValidateMove` (returns a `TimelineValidationResult`: `Valid`, `Error(message)`, properties `IsValid` and `Message`).

- During a drag, the control calls `SnapTime` only if `EditPolicy` is not null and `SnapSettings.IsEnabled` is true.
- On release, it calls `CanMoveItem` (or `CanResizeItem` for a resize) then `ValidateMove`; the edit is dropped if either refuses.
- `CanInsertItem` is implemented by both policies but called by no code of the control.
- `TimelineSnapContext`: `Model`, `Track`, `Item`, `SnapSettings`. `TimelineSnapSettings`: `IsEnabled` (true), `Mode` (`TimelineSnapMode`, default `Step`), `Step` (0.1), `FrameRate` (60). `TimelineSnapMode`: `None`, `Step`, `Frame`, `Markers`, `Items`.
- `TimelineSnapContext.Edge` (`TimelineSnapEdge`, `Start` by default): the edge that moves (ADR-0280). During a drag, the control passes `End` to `SnapTime` when the right edge of an item is stretched, and `Start` for a move and for stretching the left edge.
- `Animation2dTimelineEditPolicy` handles `Frame` and `Step`; the Animation2D editor disables snapping (`SnapSettings.IsEnabled = false`).
- `CutsceneTimelineEditPolicy` snaps to the frames of the preview (`CutsceneTimelineProjection.FramesPerSecond`) and also to the start and end of the other items and to the playhead, within 8 pixels (`SnapThresholdPixels`, ADR-0280). It lets an item move only if `CutsceneTimelineItemInfo.CanDrag` is true, allows resizing only the right edge of items with `CanResize`, lets an item with `CanChangeTrack` go to another track at an unchanged time, never allows an insertion (`CanInsertItem` is false) and its `ValidateMove` always returns `Valid`.

### `ITimelineItemRenderer` (`Rendering/`)

`DrawItem(ElementDrawArgs, TimelineRenderContext, TimelineTrack, TimelineItem, RectangleF bounds, TimelineItemVisualState)` and `HitTest(...)`. `TimelineViewport.DrawItems` goes through `Model.Items` and calls the renderer; the bounds of a `Duration` or `Range` item go from its start to its end, those of the other items have a zero width. `ITimelineItemRenderer.HitTest` is implemented by both renderers but called by no code of the control, which uses `TimelineHitTest`.

- `TimelineItemVisualState` (`[Flags]`): `None`, `Selected`, `Hovered`, `Dragging`, `Invalid`, `Disabled`. The viewport sets only `Selected`, `Hovered` and `Dragging`.
- `TimelineRenderContext` (a sealed class): `Model`, `Transform`, `CurrentTime`, `TextEngine`, `Font`, `FontScale`.
- `DefaultTimelineItemRenderer`: a diamond for `Instant`, a block for `Duration`, a range for `Range`, a vertical line for `Marker`. Its `HitTest` tests the rectangle.
- `CutsceneTimelineItemRenderer` (`Controls/Cutscenes/`) replaces the default renderer in the cutscene panel.

### `ITimelineTransport` (`Playback/`)

The preview a timeline drives, read by the playback bar and by the keys: see [timeline-playback.md](timeline-playback.md) and [ADR-0550](../decisions/0550-one-playback-bar-and-one-set-of-keys-for-every-timeline.md).

### `ITimelineContextMenuProvider` (`Menu/`)

`internal` interface: `CreateContextMenu(timeline, track, item, cursorTime)` and `CreateTrackHeaderContextMenu(timeline, track)`. Without a provider, the control builds a default menu (add at the cursor or the playhead, copy, duplicate, delete, paste; track rename). `Animation2dTimelineControl` is its own provider; in the cutscene editor the provider is `CutsceneTimelinePanel`.

## Public events (without `Adapter`)

`PixelsPerSecondChanged(float)`, `SelectedItemChanged(TimelineItem?)`, `SelectedItemsChanged`, `SelectedTrackChanged(TimelineTrack?)`, `TimeScrubbed(float)`, `ItemTimeEditCommitted(TimelineItem, float)`, `ItemResizeCommitted(TimelineItem, float, float)`, `ItemTrackChangeCommitted(item, track, time)`, `ItemsMoveCommitted(items, delta)`, `ItemsDeleteRequested(items)`, `InsertRequested(TimelineTrack, float)`, `DuplicateRequested(TimelineItem, float)`, `DeleteRequested(TimelineItem)`, `CopyRequested(TimelineItem)`, `PasteRequested(TimelineTrack, float)`, `TrackRenameRequested(TimelineTrack, string)`, `TrackLabelEditCommitted(TimelineTrack, string)`.

There is no `ItemEditCommitted` event and no `TimelineItemEdit` type (see the design notes).

## Behaviour of the control

- Areas: corner, ruler (`TimelineRuler`), track headers (`TimelineTrackHeaderPanel`), track area (`TimelineViewport`), horizontal scroll bar (`TimelineHorizontalScrollBar`).
- Zoom: `PixelsPerSecond` starts at 96, bounded by `MinimumPixelsPerSecond` (48) and `MaximumPixelsPerSecond` (288) unless the consumer changes them; the wheel zooms (factor 1.12 per notch) around the mouse position, above the time area and the ruler.
- Control keyboard shortcuts (when it has focus): Ctrl+D duplicates the selected item at the playhead, Ctrl+C copies, Ctrl+V pastes on the selected track, Insert inserts on the selected track, Delete or Backspace deletes the selected item, Escape deselects the item. The operations apply only to `IsEditable` elements (tracks and items). The editor shell reads Ctrl+D, Ctrl+C and Ctrl+V itself too, without asking whether the control handled them (defect [D14](../audits/retrodoc-review-editor-shell.md)); today the doubling has no visible effect: the cutscene timeline does not subscribe to `DuplicateRequested`, `CopyRequested` or `PasteRequested`, and no screen stack is active for Animation2D, whose control subscribes to `CopyRequested` and `PasteRequested` while the shell acts on the last opened screen preview ([D14](../audits/retrodoc-review-editor-shell.md), [D12](../audits/retrodoc-review-editor-shell.md)).
- An item drag (move) is ignored if the item is not editable or if the policy refuses (`CanMoveItem` also tests the track for the Animation2D policy); the time is bounded between 0 and the end of the timeline.
- Inline track rename: `TimelineTrackHeaderPanel` raises `TrackLabelEdited`, which the control routes to `Adapter.RenameTrack` or to `TrackLabelEditCommitted`.

### Construction options

`TimelineControl(window, verticalScroll, preciseHitTest, trackRowHeight, rulerDragScrub, keepGrabOffset, trackChange, multiSelect)`; the `TimelineControl(window)` constructor sets `verticalScroll`, `preciseHitTest`, `rulerDragScrub`, `keepGrabOffset`, `trackChange` and `multiSelect` to false and `trackRowHeight` to 34. The Animation2D timeline uses this constructor. A `trackRowHeight` that is not strictly positive throws `ArgumentOutOfRangeException`.

- **Vertical scroll** (`verticalScroll`, property `VerticalScrollEnabled`): the ruler and the corner stay fixed; the track headers and the track area scroll together in a vertical `MGScrollViewer`, which shows its bar only if the tracks overflow. The control then takes the height its parent gives it, instead of requiring that of its content: the parent must bound it (an `MGDockPanel` whose last child is the control, not a vertical `MGStackPanel`). The wheel over the time area zooms; elsewhere it is handled by the `MGScrollViewer`. API: `EnsureTrackVisible(trackId)`, `ScrollY`, `TrackAreaViewportHeight`, `TrackAreaContentHeight`, `IsVerticalScrollBarVisible`.
- **Precise click** (`preciseHitTest`, `PreciseHitTestEnabled`): under the cursor, an instant element or a marker in range wins over a bar; among bars and ranges, the shortest wins (at equal duration, a `Duration` wins over a `Range`, then the last item). Without the option, the first `Duration` or `Range` item hit on the track is kept; failing that, the nearest instant item within the click radius.
- **Right edge of a bar** (with `preciseHitTest`, ADR-0280): `HitTestTrackPrecise` first returns the stretch by the end (`ResizeEnd`) of the bar that has `CanResizeEnd` and whose end is within one handle width (5 px) of the point, before the body of a neighbouring bar and before a marker; the nearest end wins. A bar must be at least twice the handle width wide. The Animation2D timeline is not affected.
- **Row height** (`trackRowHeight`, property `TrackRowHeight`): 34 px by default; the cutscene panel asks for 23 px (`CompactTrackRowHeight`). `TimelineVerticalScroll.GetOffsetToReveal` takes the same height. `FitTimeToWidth(seconds, marginFraction)` sets the zoom so a duration fits the time area (returns false before the first layout or for a non-positive duration), `ClearSelectedTrack()` removes the selected track.
- **Drag in the ruler** (`rulerDragScrub`, `RulerDragScrubEnabled`): holding the left button in the ruler and moving the mouse moves the playhead continuously; each move that changes the time raises `TimeScrubbed` (or calls `Adapter.OnCurrentTimeChanged`), and the release that ends the drag raises no second notification. Without the option, only a click moves the playhead.
- **Keep the grabbed spot** (`keepGrabOffset`, `KeepGrabOffsetEnabled`): by default, the start of the item goes under the cursor from the first move. With the option, the control remembers, at the start of the drag, the gap between the time of the press point and the start of the item, bounded between 0 and the item duration, and gives the snapping the cursor time minus that gap (not below 0). An instant item has a zero duration: its behaviour does not change; neither do stretches. The cutscene panel enables the option, the Animation2D editor does not.
- **Change track** (`trackChange`, `TrackChangeEnabled`, ADR-0314): while an item is moved, the track under the cursor is highlighted; on release over another track, the control raises `ItemTrackChangeCommitted(item, track, time)`, even at an unchanged time (or calls `Adapter.MoveItem` with the new track). Outside the tracks, or on the starting track, it is an ordinary move in time. The edit policy is checked on the target track. An item with `CanMove` false and `CanChangeTrack` true is dragged only from one track to another: its time does not follow the cursor, and only a release over another track raises the event, at its own time; Ctrl does not duplicate it, and an item of a selected group is not dragged this way.
- **Multiple selection** (`multiSelect`, `MultiSelectEnabled`, ADR-0314): Ctrl+click adds an item to the selection or removes it on release; the last clicked stays `SelectedItemId` and raises `SelectedItemChanged`, and `SelectedItemsChanged` gives all the items. Pressing an item of a group keeps the group; a plain click goes back to one item. Dragging an item of the group raises `ItemsMoveCommitted(items, delta)` with all the selected items (no track change); during the drag, each selected item is drawn shifted by the same delta; Delete raises `ItemsDeleteRequested(items)`. With an adapter, each editable item is moved or deleted. The selection is kept across `SetModel` for the items still present; `SetSelectedItemIds(main, others)` restores it without an event. API: `IsItemSelected`, `GetSelectedItems`, `ToggleItemSelection`. The extra selected ids live in `TimelineViewState.ExtraSelectedItemIds`.
- **Insert on double-click** (`InsertOnDoubleClick`, init property, off by default): a double-click on the empty part of an editable track selects the track and inserts at the cursor time, through `Adapter.InsertItem` or `InsertRequested`. A double-click on an item or on a read-only track inserts nothing.
- **Time label of a drag** (`DragTimeLabelEnabled`, init property, off by default): while an item is moved or resized, the time and the image number (time multiplied by `TimelineModel.FrameRate`, rounded) are shown near the cursor, inside the view; at a resize of the end, the values are those of the end. A drag that only changes the track shows nothing. `DragTimeLabelText` gives the text.

The Cutscene Timeline panel builds its control with `verticalScroll`, `preciseHitTest`, `rulerDragScrub`, `keepGrabOffset`, `trackChange` and `multiSelect` all true and the compact row height. `TimelineControl` hands Left and Right (`MoveLeft` and `MoveRight`), Space, Home and End to `TransportKeys`, or else to `Transport` ([timeline-playback.md](timeline-playback.md)); Escape also cancels a move in progress.

## Animation2D integration

`Animation2dTimelineControl` derives from `TimelineControl` and implements `ITimelineAdapter` and `ITimelineContextMenuProvider`. It receives its data through `SetTimelineData(tracks, items, duration)` (records `Animation2dTimelineTrackData` and `Animation2dTimelineItemData`) and keeps `Guid`-to-index tables to relay the intents through index events (`ItemTimeEdited`, `ItemDeleted`, `ItemDuplicated`, `TrackInsertRequested`, `TrackLabelEdited`, `ScrubRequested`, `ItemSelected`, `TrackSelected`, `ItemCopied`, `ItemPasted`, and the requests to add a property or a track). `ResizeItem` does nothing there (point events). Its selection and clipboard stay wired by events.

## Tests

`CasaEngine.Tests/Editor/`: `TimelineEditingTests` (Animation2D policy, snap, hit test, time format), `TimelineViewTransformTests`, `TimelineVerticalScrollTests`, `TimelinePreciseHitTestTests`, `TimelineRulerDragTests`, `TimelineGrabOffsetTests`, `TimelinePlayheadFollowTests`, `TimelineTimeTextWidthTests`, `TimelineEndGrabTests`, `TimelineMultiSelectTests`, `TimelineTrackChangeTests`, `TimelineTrackHeaderReuseTests`, `TimelineDoubleClickInsertTests`, `TimelineDragLabelTests`, `CutsceneTimelinePanelTests`. The 193 tests of the timeline family selected by name pass.

## Not verified

The exact pixel-by-pixel rendering (shape of the diamond, block and range), the horizontal scroll with the wheel and the real behaviour of the mouse and keyboard in the editor were not run: the code and the test names were read, and the tests were run, but the control was not used in a running editor (`manual check missing`).
