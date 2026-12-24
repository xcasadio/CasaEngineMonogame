# ADR-0179: Reference-counted resources and bitmap fonts, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-21)
- **Source**: `docs/tasks/archive/asset-handles-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/asset-handles-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan covers counted resource handles with deferred release, bitmap `.fnt` fonts as resources and a game font registry, following a defect found in play by a consuming project (font `font3` lost after a map change). All tasks are done; the plan was not merged at closing, the merge being left to the author. Other decisions of the plan are recorded in ADR-0036. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P3**: `CollectUnreferenced()` loops until a fixed point (a dependency released by a freed resource is freed in the same call) and returns the number of freed resources.
- **P4**: The collection at the start of a world change covers `SetWorldToLoad(string)` and `SetWorldToLoad(World)`, never `RestoreWorld`.
- **P5**: The registry pushes into a newly attached text engine only the fonts that are held; a pending font that is taken again is pushed again into the attached engines; a collected font is removed from them.
- **P7**: `RemoveStaticFont` prevents future resolutions but does not touch an `MGTextBlock` that has already resolved the font; contract: whoever displays a font holds it.
- **E1**: T2.1: `Acquire<Entity>` throws an exception (an entity is instantiated at each use); a pinned entry without lease removed by `Unload` also loses its name entries.
- **E2**: T2.2: the collection condition is `HasPendingWorldLoad` (existing); an internal constructor of `GameManager` receives the resource manager to make it testable without `CasaEngineGame`.

## Consequences

- Fonts are kept alive only by whoever displays them; removing a static font does not update text blocks that already resolved it.
- Resource collection is tied to world changes through `SetWorldToLoad`, and not to `RestoreWorld`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/asset-handles-tasks.md`.
