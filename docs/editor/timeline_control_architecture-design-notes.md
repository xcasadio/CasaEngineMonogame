# Timeline control architecture: design notes

> **Status:** Design only
> **Verified against:** `0d0ff91b6`
> **Verification:** code
> **Summary:** Ideas for the timeline control that the code does not contain: header action buttons, per-track mute, lock and visibility, a vertical hover guide and drag guides, a `ViewChanged` event, vertical zoom, multiple selection, typed tracks and dirty flags.
> **Code:** none; the built control is in `CasaEngine.Editor/Controls/Timeline/`

> **Reading note:** the body below is kept as written and two passages are contradicted by the code today. Line 35 says that multiple selection is not built: `TimelineViewState.ExtraSelectedItemIds` exists (`CasaEngine.Editor/Controls/Timeline/TimelineViewState.cs:15`) and the Cutscene timeline is built with `multiSelect: true` (`CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineControl.cs:42`). Line 40 says that no consumer enables resizing: `CutsceneTimelinePanel` sets `CanResizeEnd = canResize` (`CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs:1217`).

The actual state of the control is described in [timeline_control_architecture.md](timeline_control_architecture.md). Each point below was searched for in `CasaEngine.Editor/Controls/Timeline/` and does not exist there (reading of the files in the folder).

## Top-left corner

The `CornerHeader` only shows text today (`Tracks` by default, `CornerHeaderText` to change it). It could later host global buttons: add a track, hide all tracks, lock all tracks, open a configuration menu.

## Track headers

The `TrackHeaderPanel` shows the name of each track, the selection and the inline renaming. It could also show: the track type icon, a mute button, a lock button, a visibility button. `TimelineTrack` only has `Id`, `Label` and `IsEditable` (see [timeline-generic-design-notes.md](timeline-generic-design-notes.md)).

## Viewport overlays

The viewport draws the background, the rows, the grid, the playhead and the items (with the selected, hovered and dragged states). It could also draw, as a specialized canvas rather than with a global overlay placed above the control (a global overlay complicates clipping, local coordinate computation, horizontal scrolling, synchronization with the ruler, hit testing and future interactions):

- a vertical line under the mouse;
- drag guides.

## View event

`TimelineControl` could expose a `ViewChanged` event "if needed" (zoom or scroll change). Only `PixelsPerSecondChanged` exists.

## Envisioned evolutions

- Vertical zoom.
- Multiple selection (the selection is a single item and a single track).
- Typed tracks: audio, hitbox, particle, gameplay.
- Undo/redo handled by the control (the Animation2D undo is handled by the panel that owns the document, not by the control).
- Dirty flags in the layout if it becomes more complex.
- Animation preview driven by the control (the Animation2D preview is driven by its panel, the control only reads the current time).
- For items with a duration: resizing enabled by a consumer (`CanResizeStart` / `CanResizeEnd`, no current consumer).
