# ADR-0183: CasaEngine material architecture refactor, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/casaengine-material-architecture-refactor-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/casaengine-material-architecture-refactor-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan is an exploratory refactor of the material architecture (capability contract, extensible definition registry, stable runtime descriptor), declared archived because largely delivered by other plans. Its 18 tasks (T01.01 to T04.05, four phases) remained not done in this plan; according to its header, an important part is delivered by `material-shader-deep-audit-tasks.md` and `material-system-modernization-tasks.md`, without saying task by task what is delivered. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: Architecture objective: replace type checks by a contract of material capabilities and semantics, make the material definition registry extensible, introduce a stable runtime descriptor between authoring and the draw path, keeping compatibility with the current pipeline during the migration.
- **E4**: No brutal API break: adapters, fallbacks or compatibility paths; the new abstractions are neutral with respect to any consuming project and encode no content-specific index or heuristic.
- **E6**: Order in four phases: 1 capability and semantics contract, 2 progressive replacement of the type checks in the renderer (`RenderFeatureResolver`, `EffectiveShaderResolver`, technique policy on the shader side), 3 extensible registry (`MaterialCompiler` pluggable per definition, editor consuming the registry), 4 stable runtime descriptor (produced by `MaterialCompiler`, consumed by the resolvers and the static draw path).

## Consequences

- Material capabilities and semantics, not type checks, are the intended basis of renderer decisions, with compatibility paths kept during the migration.
- The new abstractions must not carry content hints specific to a consuming project.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/casaengine-material-architecture-refactor-tasks.md`.
