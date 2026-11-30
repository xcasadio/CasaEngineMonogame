# ADR-0174: CasaEngine folder hierarchy refactor, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/casaengine-folder-hierarchy-refactor-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/casaengine-folder-hierarchy-refactor-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan is a refactor backlog (HIER-001 to HIER-011) derived from the hierarchy audit: layer violations, folder and namespace names, folders too flat or too thin. The summary says HIER-001 to HIER-011 are done; the split by assemblies is evaluated but not executed. Other decisions of the plan are carried by ADR-0028 and ADR-0029. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E4**: HIER-002: the `Packing` tests leave `CasaEngine/Core/Packing` for `CasaEngine.Tests/Packing`, the old `CasaEngineCommon.Packing` namespaces removed.
- **E11**: HIER-009: non-core AI modules grouped under `AI/Algorithms`, `Reinforcement Learning` renamed `ReinforcementLearning`; `Messaging`, `Navigation`, `Pathfinding`, `StateMachines` stay on the runtime side.

## Consequences

- The `Packing` tests live in `CasaEngine.Tests/Packing`, and the `CasaEngineCommon.Packing` namespaces no longer exist.
- Non-core AI modules sit under `AI/Algorithms`, while `Messaging`, `Navigation`, `Pathfinding` and `StateMachines` remain runtime.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/casaengine-folder-hierarchy-refactor-tasks.md`.
