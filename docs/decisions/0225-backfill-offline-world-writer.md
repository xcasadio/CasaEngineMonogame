# ADR-0225: Writing a world from uninitialized entities, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18 (plan, T0 to T2); ADR accepted and `main` advanced on 2026-11-19)
- **Source**: `docs/tasks/archive/offline-world-writer-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/offline-world-writer-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan gives `CasaEngine.EditorServices` a public way to write a `.world` file from a world and a list of entities built in code, without initializing them or adding them to the world. It is done: the public overload `EditorWorldWriter.SaveWorld(World world, IReadOnlyList<Entity> entities)` exists, the independent check is CONFIRMED, and `main` was advanced and pushed on 2026-11-19 with the integration of `origin/main`. Other decisions of the plan are recorded in ADR-0144. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E5**: T1: `EditorEntityJsonSerializer.GetEntityReferences` goes from `private` to `public` (internal to the assembly) so that the P2 guard and the P3 test read the references of the world.

## Consequences

- `EditorEntityJsonSerializer.GetEntityReferences` is no longer private (E5).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/offline-world-writer-tasks.md`.
