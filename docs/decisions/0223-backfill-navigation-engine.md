# ADR-0223: Navigation engine V1 on tilemap grids, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/navigation-engine-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/navigation-engine-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan covers the V1 navigation core on tilemap grids: primitives, grid, A* pathfinder, integration with the character controller driver, debug draw. Tasks T0 to T6 are done; the final validation is 95 targeted tests without failure and a successful build of `CasaEngine.MonoGame.sln`. The summary states no period, branch or merge; ADR-0023 (written afterwards) carries other choices of the plan. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E5**: T3: `GridPathfinder2D` supports 4 and 8 directions according to `NavigationQuery`, forbids diagonal corner cutting, takes cell costs into account, returns `false` if the start or the goal is invalid or unreachable (ADR-0023 only requires the matching tests).
- **E6**: T4: the V1 component or system computes a path and sends it to `CharacterControllerNavigationDriverComponent.SetPath(...)`; no `MoveTo` on `CharacterControllerComponent`, no `CharacterControlMode.Navigation`; `CharacterControllerSteeringBridgeComponent` stays for the existing local steering.
- **E8**: T5: fix the clamp of `Line3dRendererComponent` if needed, so as not to draw more lines than uploaded.

## Consequences

- Path following in V1 goes through `CharacterControllerNavigationDriverComponent.SetPath(...)`, with no `MoveTo` and no `CharacterControlMode.Navigation`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/navigation-engine-tasks.md`.
