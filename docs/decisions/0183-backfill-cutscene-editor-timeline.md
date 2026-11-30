# ADR-0183: Cutscene editor read-only timeline, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-timeline-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-timeline-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-03.md`

## Context

The plan (slice C of the cutscene editor) delivered a read-only timeline showing a cutscene over time (computed from the tree), with a playhead following the preview and a selection shared with the tree. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary says it was not merged at the date of the verified state (2026-11-18) and that the triage report indicates merged into `main` and pushed. Its other decisions are recorded in ADR-0137. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: Other APIs introduced (exact names): `CutsceneTimelineProjection.Build(root, timings)` (optional `IReadOnlyDictionary<CutsceneActionData, double>` dictionary), `MapPlayTime`, `UsesMeasuredDuration`, `CutsceneTimelineLayout` (`LoopStartSeconds`, `LoopEndSeconds`), `CutsceneActionTree.MapByShape`, `CutscenePlayTimings` (`Begin`, `OnStarted`, `OnEnded`, `SetEffectDuration`, `Clear`, `Version`), `CutscenePreviewSession` (`ElapsedSeconds`, `ElapsedFrames`, `Timings`, `TimingsVersion`, `ClearTimings()`), `TimelineControl(window, verticalScroll, preciseHitTest)` with `trackRowHeight` (34 by default), `EnsureTrackVisible`, `ScrollY`, `TrackAreaViewportHeight`, `TrackAreaContentHeight`, `IsVerticalScrollBarVisible`, `FitTimeToWidth`, `CutsceneTimelinePanel`, `CutsceneTimelineItemRenderer`, `EditorPanelIds.CutsceneTimeline`, alias `cutscenetimeline` of `--activate-panel`, optional parameter `scrollWheelValue` of the bench `ContentBrowserViewTestHarness.AdvanceFrame`.
- **E3**: T1.1: clock advanced by `frameTime.DeltaTime` (same delta as the coroutines); notifications guarded by `IsPlayAborted` and the `Playing` state; an exception from a subscriber is logged without interrupting playback, as for `Ended`.
- **E4**: T1.2, detail choices: a marker stays on sub-row 0; a `Repeat` range without a count is drawn "Repeat ×?" like one round; only an endless loop reached by a chain of `Sequence` from the root fixes the bounds of the round; actions placed after it are drawn at the end of the round; `loop.cutscene` gives 8 s → 2.4 s.
- **E5**: T1.3: `MapByShape` returns `null` when the shapes differ (no `Try` variant); `OnEnded` ignores `MoveSprite` and `TintSprite`, their duration comes from `SetEffectDuration`; zero bytes allocated in `OnStarted` and `OnEnded`.
- **E6**: T2.1: the precise click test takes the marker whose centre is within 14 px, even above a bar; at equal duration a `Duration` bar goes before a `Range` range, then the element latest in the list; with scrolling, the input test of the tracks area reads `LayoutBounds` instead of `ActualLayoutBounds`; the ruler receives a right margin equal to the bar width.
- **E7**: T2.2: subscription to the notifications in `TryLoadWorld` (each `Play` and `SetWorld`), unsubscription in `DetachDirector`; effect duration of a `MoveSprite` recorded in `Tick` when `IsMoving` goes false; the document calls `ClearTimings()` in `RaiseDocumentChanged` before restarting a playback; no test added (the session requires a `HostedEditorGameAdapter`, absent from the bench).
- **E8**: T2.3: a sub-row becomes a track of the control (label on the first one only); the playhead equals `MapPlayTime(time)` during a playback and 0 otherwise; rendering label rules (full, type only, truncated type; no label for a marker on a bar).
- **E9**: Corrections of 2026-11-18 after the captures: zoom fitted to the projection plus a 4 % margin (`FitTimeToWidth`, refitted as long as the user has not zoomed); track of the selection brought into view by `Update` two frames after the selection; play time moved into the document's transport bar (at most ten times per second); track height of 23 px for the cutscene timeline; `CutscenePlayTimings.Version` changes only for the durations used by the projection; no highlighted track without a selection.

## Consequences

- The names of the timeline projection, layout, play-timings and session APIs listed in E2 are fixed.
- Measured durations come from the play notifications (`OnStarted`, `OnEnded`, `SetEffectDuration`) and `MapByShape` returns `null` when the shapes differ.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-timeline-tasks.md`.
