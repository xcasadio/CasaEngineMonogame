# ADR-0167: CasaEngine UI architecture refactor tasks, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/CasaEngine_architecture_refactor_tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/CasaEngine_architecture_refactor_tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan holds eight refactor tasks (CASA-ARCH-001 to 008) coming from the UI architecture audit, to make the engine ready to host MGUI. The summary says all eight tasks are done; the plan does not state a branch or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: CASA-ARCH-001: the concrete UI runtime is no longer chosen hard-coded in `CasaEngineGame`; the factory (`IUIViewRuntimeFactory`) is injected from the composition root, MGUI remaining the default.
- **E2**: CASA-ARCH-002: standard path player → view → `UIView` (`AssignedViewId` of `PlayerController` synchronized, the `UIView` of the view can be retrieved explicitly).
- **E3**: CASA-ARCH-003: single source-of-truth path for keyboard/mouse dispatch per view, runtime and editor, through `InputRouter`; no competing provider-selection logic in the editor.
- **E4**: CASA-ARCH-004: single engine contract for focus, capture and modality (`KeyboardFocusViewId`, `ModalViewId`, `InputCaptureView`), priority rules explicit in the code.
- **E5**: CASA-ARCH-005: world-space UI chain end to end (`WorldUIComponent`: `UIView` rendered into a `RenderTarget2D`, texture displayed in the world, GPU state restored).
- **E6**: CASA-ARCH-006: standard gameplay access to the `UIView` of a given view, player or panel, end of the `FirstOrDefault(v => v.UIView != null)` in the demos.
- **E7**: CASA-ARCH-007: screen navigation (`GameScreenManager`) as a common runtime service, with at least one real case (RPGDemo).
- **E8**: CASA-ARCH-008: explicit services context passed to the factories and critical UI services, to reduce the dependency on engine statics, compatible with the existing code during the transition.

## Consequences

- UI runtime selection, player-to-view assignment, input dispatch, focus/capture/modality and screen navigation each have a single engine path or contract as listed above.
- The services context is introduced alongside the existing statics, which remain compatible during the transition.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/CasaEngine_architecture_refactor_tasks.md`.
