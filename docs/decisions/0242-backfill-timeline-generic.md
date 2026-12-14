# ADR-0242: Generic timeline Track/Item base, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/timeline-generic-agent-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/timeline-generic-agent-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan evolved `TimelineControl` (point events) toward a reusable generic `Track`/`Item` base, validated by the Animation2D editor alone. All tasks (1.1 to 1.3, 2.1 to 2.5, 3.1 to 3.3, 4.1, 4.2, 5.1, 5.2) are done: public `TimelineModel`/`TimelineTrack`/`TimelineItem` model, per-kind rendering, zone hit testing, move and resize of items with a duration, and the abstractions `ITimelineEditPolicy`, `ITimelineAdapter`, `ITimelineItemRenderer`, `ITimelineContextMenuProvider`, `ITimelinePlaybackController`, `TimelineTimeUnit`. The summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E6**: `TimelineEditOperation` (cited in the vision but never defined) is abandoned.
- **E8**: No viewport performance regression: no child control per item, no LINQ in rendering or hit testing, no allocation per frame, no drawing outside the visible area.
- **E9**: T1.1: renames `TimelineLane` to `TimelineTrack`, `TimelineEvent` to `TimelineItem`, `Lanes` to `Tracks`, `LaneId` to `TrackId`, `TimeSeconds` to `StartTime`, `EventType` to `ItemType`; `Id`, `Label`, `IsEditable`, `ValueText`, `ToolTipText` kept, no new field.
- **E10**: T1.2: events, methods `GetLane*`/`FindEvent`/`SetSelected*`/`CommitDraggedEventTime`/`DuplicateDraggedEvent`, `HitTestNearestEvent` and `TimelineViewState` aligned on `Item`/`Track`; already generic events kept with payloads typed `TimelineItem`/`TimelineTrack`.
- **E11**: T1.3: Animation2D records and ten events renamed; deliberately not renamed: the inspector internal display domain (`TimelineDisplayLane`, `_selectedLaneIndex`, `SelectEvent`/`SelectLane`) and above all `EditorHistorySnapshot.SelectedLaneIndex`, which is serialized (renaming it would break the compatibility of history snapshots).
- **E12**: T2.1: `Duration` (0 by default), `TimelineItemKind` (default `Instant`), `DisplayName`, `CanMove = true`, `CanResizeStart = false`, `CanResizeEnd = false`, `object? Source`; Animation2D items stay `Instant`, `Duration = 0`, without visual change.
- **E13**: T2.2: `DrawEvents` becomes `DrawItems`, with dispatch by `Kind`; `Instant` keeps exactly the current diamond; filtering outside the visible area and zero allocation kept.
- **E14**: T2.3: hit testing by zones (`TimelineHitTestResult`, `TimelineHitTestArea`); `Instant` as `ItemBody` with the current tolerance; `Duration` as `ItemBody` in the center and `ResizeStart`/`ResizeEnd` at the edges.
- **E15**: T2.4: move shifts `StartTime` (`Instant` items keep the current behavior), left resize changes `StartTime` and `Duration`, right resize changes `Duration`; minimal duration, clamp within `[0, end of timeline]`, flags `CanMove`/`CanResizeStart`/`CanResizeEnd` respected; fine validation and snap delegated to the phase 3 policy, minimal inline guards here.
- **E16**: T3.1: optional edit policy (`TimelineControl.EditPolicy`), current behavior without a policy; `Animation2dTimelineEditPolicy` (frame/step snap) wired but `SnapSettings.IsEnabled = false`, so no snap by default and identical drag values.
- **E17**: T3.2 (locked decision): the adapter replaces the event wiring; move, resize, delete, duplicate, insert, track rename and current time go through `ITimelineAdapter` when an adapter is present, with a fallback on the public events if `Adapter == null`; `Animation2dTimelineControl` implements `ITimelineAdapter` (explicit implementation, `Adapter = this`); selection and clipboard stay on events, `OnSelectionChanged` exists but is not called for Animation2D.
- **E18**: T4.1: item drawing extracted behind `ITimelineItemRenderer`; `DefaultTimelineItemRenderer` reproduces the current visual; `TimelineControl.ItemRenderer` optional, the viewport delegates.
- **E19**: T4.2: menus by composition (`ITimelineContextMenuProvider`, internal); `CreateContextMenu`/`CreateTrackHeaderContextMenu` are no longer virtual and route to the provider, otherwise to a generic menu by events; `Animation2dTimelineControl` plugs in as the provider (`ContextMenuProvider = this`, instead of the envisaged `Animation2dTimelineContextMenuProvider`); the subclass remains.
- **E20**: T5.1: `ITimelinePlaybackController` and `Animation2dTimelinePlaybackController` (wrapper on `_previewTimeSeconds` and `SeekPreviewTime`); the Animation2D preview stays driven by the sprite component, so the controller `Update` is a no-op and `UpdatePlayback` is not called in the Animation2D loop (no double driving); no cutscene controller.
- **E21**: T5.2: `TimelineTimeUnit { Seconds, Frames }`, `TimelineModel.TimeUnit` (default `Seconds`) and `FrameRate` (default 60); the ruler formats its labels with `TimelineTickCalculator.FormatTimeLabel`, the tick step stays based on seconds, internal storage in seconds unchanged; Animation2D does not opt for `Frames`.

## Consequences

- `EditorHistorySnapshot.SelectedLaneIndex` keeps its name, because it is serialized and a rename would break the compatibility of history snapshots.
- Animation2D keeps its current behavior: `Instant` items, snap disabled by default, no switch to `Frames`, preview driven by the sprite component.
- Timeline behavior is composed through optional collaborators (`EditPolicy`, `Adapter`, `ItemRenderer`, `ContextMenuProvider`), with a fallback to the previous behavior when absent.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/timeline-generic-agent-plan.md`.
