# ADR-0234: Screen effect drawn above the UI, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-19 to 2026-09-20)
- **Source**: `docs/tasks/archive/screen-effect-above-ui-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/screen-effect-above-ui-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan gave the full-viewport screen effect (fade, tint) an `AboveUI` layer drawn after the MGUI interface composition, without changing the default behavior (`BelowUI`), so that the interface darkens with the scene during a fade (a need of a consuming project). All six tasks are done; the summary does not state a merge (O6 says "merged here"). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E4**: Shape of the registration on `RenderView`: a small preallocated list (`List<IPostUIOverlay>`, capacity 4, created at the first registration) rather than a single slot; `PostUIOverlays` returns `Array.Empty<IPostUIOverlay>()` as long as nothing is registered (no allocation).
- **E5**: O4: `AboveUI` registers on `GameManager.ViewManager.ActiveView`, the only view the component already read (camera); the registration is removed when the layer goes back to `BelowUI` or when the effect is no longer `Active`.

## Consequences

- The `AboveUI` overlay is registered on the active view only, and unregistered when the layer returns to `BelowUI` or the effect is no longer `Active`.
- With nothing registered, `PostUIOverlays` allocates nothing.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/screen-effect-above-ui-tasks.md`.
