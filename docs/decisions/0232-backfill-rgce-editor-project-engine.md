# ADR-0232: RacingGame project loading and editing in the editor, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-10-08)
- **Source**: `docs/tasks/archive/rgce-editor-project-engine-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/rgce-editor-project-engine-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan is slice S2 of the RacingGame program `rgce-editor-project-tasks.md`: fix in CasaEngine the gaps that block loading and editing the `RacingGameCasaEngine/Content` project in the editor (saving game components, unknown types, asset documents, `lit-diffuse` reflection, automation). All nine tasks T1 to T9 are done; the summary does not state a merge (the triage report says not merged). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P3**: The "Add Component" list is recomputed each time the box opens from `ElementFactory.GetDerivedTypesFrom<EntityComponent>()` (same assemblies as loading), current filters: public parameterless constructor, `[Browsable]`, `[DisplayName]`.
- **P4**: `lit-diffuse` reflection: `reflection_add_amount` (1), `reflection_multiply_base` (1), `reflection_multiply_factor` (0), `use_scene_reflection_cube` (false) at the runtime default values, an existing `.material` keeps its rendering, the compiler copies them.
- **P5**: Automation: warnings and errors of the editor log in the diagnostics (section `Logs:`); exit code 1 if an asset does not open, if a `--play-smoke` check fails or on failure; `--automation-timeout <s>` (300 by default when automation is active) writes the diagnostics then exits with code 2.
- **E4**: `lit-diffuse`: the four properties in the `Lighting` group, `use_scene_reflection_cube` with `AffectsShaderCompilation`, the three floats from 0 to 2 with a step of 0.01; `ElementFactory.BuildDerivedTypes` ignores the types that do not load from an assembly (`ReflectionTypeLoadException`).

## Consequences

- An existing `.material` keeps its rendering because the four reflection properties take the runtime default values.
- The "Add Component" list uses the same assemblies as loading and a fixed set of filters.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/rgce-editor-project-engine-tasks.md`.
