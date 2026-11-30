# ADR-0177: Coroutines V1 implementation, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/coroutines-v1-implementation-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/coroutines-v1-implementation-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan covers the implementation of the CasaEngine coroutines V1 (`FrameTime`, `CoroutineManager`, wait instructions, `World` integration, helpers and debug API). The summary says its 7 tasks are done; no branch or merge is stated. Its other decisions are carried by ADR-0021. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E10**: Adaptations to the existing code: real path `CasaEngine/Framework/Scripting/Coroutines` (no separate `CasaEngine.Framework` project), components = `EntityComponent`, `World.Update(float)` kept.

## Consequences

- The coroutines code lives under `CasaEngine/Framework/Scripting/Coroutines`, and the `World.Update(float)` signature is kept.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/coroutines-v1-implementation-plan.md`.
