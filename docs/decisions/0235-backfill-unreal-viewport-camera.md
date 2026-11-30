# ADR-0235: Unreal-style viewport camera controls, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-14)
- **Source**: `docs/tasks/archive/unreal-viewport-camera-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/unreal-viewport-camera-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan gave the editor 3D viewport and the demos' `ScriptArcBallCamera` the controls of the Unreal perspective viewport, through shared navigation logic. All tasks (T0.1, T0.2, T1.1 to T1.3, T2.1, T3.1, T3.2) are done: pure class `ViewportCameraNavigation` in `CasaEngine/Framework/Scene/Cameras/`, delegation by `EditorViewportCameraController` and `ScriptArcBallCamera`, selection on button release and gizmo modes on W/E/R in the editor. The summary does not state a merge (the triage report says: not merged, not pushed). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: T0.2: constant not given by P4, Z/C speed = π/4 rad/s (`FieldOfViewRate`); Alt + right drag: the zoom follows `dx - dy`; gesture state machine chosen at press; signature `Update(ref ViewportCameraState, in ViewportNavigationInput)`; inputs and result as `struct`.
- **E2**: T1.1: the editor controller captures the view on any button, returns `null` without free movement (`allowFreeCameraMovement` false), no mouse delta at the very first call; F calls `FocusEntity` on the selected entity, nothing without a selection; rule "Ctrl held = no keyboard flight" kept.
- **E3**: T2.1: in `ScriptArcBallCamera`, `ResolveUiOwnership` is kept (mouse ignored if the UI holds it, at the start of the gesture only); new property `FocusPoint` (P3) copied by `Clone`; no unit test of the script (its `Update` reads the game's `InputComponent`).

## Consequences

- The navigation logic is shared by the editor viewport controller and `ScriptArcBallCamera` through `ViewportCameraNavigation`.
- `ScriptArcBallCamera` has no unit test, because its `Update` reads the game's `InputComponent`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/unreal-viewport-camera-tasks.md`.
