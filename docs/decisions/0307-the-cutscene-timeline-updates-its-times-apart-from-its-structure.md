# ADR-0307: The cutscene timeline updates its times apart from its structure

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: `docs/tasks/cutscene-timeline-performance-tasks.md` (decisions D1 to D5, approved by the author on 2026-12-12)

## Context

While the editor plays a cutscene preview, `CutscenePlayTimings` raises its version each time an action ends with a measured duration, and `CutsceneTimelinePanel.Update` rebuilt the whole timeline model on each new version: projection, new tracks and items, placement rules, label room, then `TimelineControl.SetModel`, which recreated every row of the track header.

On a cutscene of 1367 items, measured with the editor performance probe (`CASA_EDITOR_PERF_PROBE`) during an automated preview play (`--cutscene-preview-play`), one rebuild took 105 ms on average and up to 157 ms. Actions that end together gave one rebuild per action on consecutive frames, so the editor froze for 300 to 500 ms every few seconds. The scroll that follows the playhead cost 0.03 ms. Two pairwise computations explained half of the cost: `CutscenePlacement.Resolve` searched each parent from the root (`CutsceneActionTree.TryFindParent`), and the label room compared every pair of items. The recreation of the header rows explained the other half.

A measure changes only times: the start and duration of items, the room of their labels, the total duration. The tracks, the items, their actions and placement rules stay the same unless the projection moves an item to another row, sub-row or shape. Engine editors keep a model and recompute what a change touches instead of rebuilding it.

## Decision

- **Structure and times are separate.** The structure of the timeline model is its tracks, its items (identity, track, kind, label, editability, drag and resize abilities) and the placement rule of each item. Its times are the start, duration and tooltip of each item, the projected item and the lowest drag instant kept in `CutsceneTimelineItemInfo`, the room of each label and the total duration.
- **One function writes the times.** `CutsceneTimelinePanel.ApplyTimes` writes the times from a projection. A full rebuild builds the structure, then calls it; a measure calls it alone.
- **A measure updates only the times when the structure is the same.** On a new timings version the panel projects again. When the projection gives the same rows and, item by item in the same order, the same action, role, shape, row, sub-row, label and primary state, it writes the times into the current model and calls `TimelineControl.NotifyItemTimesChanged`. Otherwise it rebuilds. A change of the document always rebuilds.
- **No pairwise computation.** Placement rules read parents from a `CutsceneActionParentIndex` built once per rebuild; the label room sorts the items of each track by start (`CutsceneTimelineLabelRoom`).
- **Track headers are kept while the tracks are the same.** The panel keeps its `TimelineTrack` objects while the rows (label, sub-row count) are the same, and `TimelineTrackHeaderPanel.RefreshRows` keeps its rows while the tracks are the same objects with the same labels and edit state.

## Consequences

- On the same cutscene, a measure now costs 3.2 to 4.7 ms, most of it the projection, and the rebuild itself costs about 5 ms instead of 105 ms.
- A new time-dependent field of an item must be written by `ApplyTimes`, not by the structure pass, or a measure would leave it stale. The tests compare a times-only update with a rebuild from the same projection.
- `CutsceneTimelineItemInfo` is no longer immutable: its times change in place. Cached label widths stay valid because the label is part of the structure.
- The projection is still made in full on each measure. Making it incremental is not needed at the measured cost and is left out.
