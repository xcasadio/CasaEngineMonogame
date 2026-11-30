# ADR-0180: Cutscene editor free placement in time, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-placement-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-placement-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-02.md`

## Context

The plan (slice F of the cutscene editor) allowed an action to be placed at a precise instant and moved in time with the mouse on the timeline, thanks to an `At` action added to the `.cutscene` format. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary does not state whether it was merged (the triage report indicates merged into `main` and pushed). Its other decisions are recorded in ADR-0141. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: T1.3: `CutscenePlacement.Resolve(root, action)` and `Resolve(root, element)` (rule of P5), `ConvertDrop(currentSeconds, currentStart, dropInstant)` (P6), `LowestInstant(...)`; `CutsceneTimelineLayout.TryGetContainerStart`; `CutsceneTimelineItem.IsPrimary` (false only for the "more" range of a `Repeat`).
- **E3**: T1.4: placement commands as a single history entry (`EditorCompositeCommand`): `CutscenePlacement.GetPlaceRefusal`, `TryCreatePlace(session, action, seconds, out error)`, `FindTargetParallel(root, selection)`, `GetAddRefusal`, `TryCreateAdd(session, target, type, seconds, out created, out error)`; a `seconds` equal to the current one, a negative time or a non-finite time is refused; a wrapping at 0 s is allowed.
- **E4**: T2.1: `CutsceneAssetInspectorPanel.PlaceActionAt(action, instant)`, `AddActionAt(type, instant)`, `GetPlaceActionRefusal`, `GetAddActionAtRefusal` (with and without a type); the projection is computed with the measured durations of the preview; refusal during a play session and without a history context.
- **E5**: T2.2: `CutsceneTimelineEditPolicy` (`SnapTime` aligns on 1/60 s and clamps to the lowest instant, `CanMoveItem` guard, no stretching and no insertion, snapping of the control enabled); `CutsceneTimelineItemInfo.LowestInstantSeconds`; `CutsceneTimelinePanel.GetDisplayedDuration`; `LastPlaceRefusal` and `LastPlaceRequestSeconds` for the diagnostics; only the elements allowed by P5 are `IsEditable` and `CanMove`, the tracks stay non-editable; no subscriber to the control's delete, duplicate, copy, paste and insert events; generic `Controls/Timeline/` control not modified at this task.
- **E6**: T2.3: `CutsceneActionMenu.CreateAddHere(window, document, instant, onResult)` (returns null if `GetAddActionAtRefusal(instant)` refuses), per-category construction factored into `CreateCatalogueMenu`; a right click in the empty area does not change the selection; the menu of an element is unchanged.
- **E7**: T2.4: `CutsceneEditOperation.TryParseSeconds` (finite number, invariant culture, decimal point; `1,6`, `1.6 s`, `NaN`, `Infinity` refused); `addat` joins `move` and `draghover` in the rule of cutting at the last `:`; a malformed operation or one without a selection is refused by a diagnostics message without stopping the following ones.
- **E8**: T4.1: construction option `keepGrabOffset` (property `KeepGrabOffsetEnabled`, false by default) in the generic `TimelineControl` / `TimelineViewport` control: a move keeps the gap between the press instant and the start of the element (clamped to the element's duration); stretches and markers unchanged; enabled by `CutsceneTimelinePanel`. Replaces the behaviour accepted in P6 (a bar grabbed by the middle that jumps).

## Consequences

- Placement and add operations are single history entries and are refused in the cases listed (equal, negative or non-finite time, play session, no history context).
- The generic timeline control gains the `keepGrabOffset` option, off by default, which replaces the behaviour accepted in P6.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-placement-tasks.md`.
