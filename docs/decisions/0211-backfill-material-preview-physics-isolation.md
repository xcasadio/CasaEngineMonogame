# ADR-0211: Physics isolation of the material preview world, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/material-preview-physics-isolation-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/material-preview-physics-isolation-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan isolates the physics (and its debug draw) of each editor world so that the main world and the material preview no longer share the same `DynamicsWorld`. The summary states that its four tasks are done, with an automated smoke giving `Physics isolated from main world: True` for `MaterialPreviewWorld`; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: The physics context is attached to the world: `IPhysicsWorldContext` and `PhysicsWorldContext` carry a `PhysicsEngine` dedicated to each world; `World.LoadContent()` allocates its context through `PhysicsEngineComponent`, `World.Clear()` releases it after the teardown of the entities; `PhysicsEngineComponent` becomes a registry of contexts per world with legacy compatibility on the current world; the runtime consumers (`PhysicsBaseComponent`, 2D sprites, tilemap, navigation) resolve the physics from `world.PhysicsWorldContext` and no longer from `world.Game.GetGameComponent<PhysicsEngineComponent>()`. Consequence: the main world, the material preview world and the fallback editor preview world have distinct physics backends.
- **E2**: Physics debug is drawn per view: `PhysicsDebugViewRendererComponent` no longer injects its lines in a global `Draw()` phase; `RenderPipeline` exposes a `BeforeViewRender` hook run in the pass of the current view, wired by `CasaEngineGame` to `PhysicsDebugViewRendererComponent.RenderForView(view)`, which adds the lines of the `DynamicsWorld` of the view's world to the `Line3dRendererComponent` queue before the flush of this view.

## Consequences

- Each world has its own `PhysicsEngine` through `IPhysicsWorldContext` / `PhysicsWorldContext`, allocated in `World.LoadContent()` and released in `World.Clear()`.
- Physics debug lines of a view come from the world of that view, added through the `RenderPipeline` `BeforeViewRender` hook.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/material-preview-physics-isolation-plan.md`.
