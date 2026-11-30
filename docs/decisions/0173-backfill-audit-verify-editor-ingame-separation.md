# ADR-0173: Editor and runtime separation audit, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/audit-verify-editor-ingame-separation.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/audit-verify-editor-ingame-separation.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan is an audit, without refactor, of the separation between editor code and runtime code (`#if EDITOR` usages, dependencies, asset pipeline, services), to produce an action list executable by another agent. It is a specification of 14 tasks without a status per task; its deliverable is the report `editor-runtime-separation-audit-report.md`. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: Definition of the right separation: on the runtime side, asset loading, world execution, rendering, gameplay, runtime UI, runtime loading/serialization; on the editor side, authoring, saving, import/reimport, inspectors, gizmos, viewport tools, panels, metadata, undo/redo, commands, base asset tools; prefer separate projects/assemblies, interfaces, services, null objects, explicit editor implementations; avoid the editor in runtime classes, `#if EDITOR` everywhere, classes mixing load/save/edit, runtime references to the editor.
- **E5**: Pragmatic and incremental target architecture, without a rewrite: runtime/editor separation, shared projects, responsibilities moved to editor assemblies, service interfaces, remaining `#if` acceptable, separate composition roots.

## Consequences

- The audit judges the code against this definition of the runtime and editor responsibilities.
- The target architecture is incremental and excludes a rewrite.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/audit-verify-editor-ingame-separation.md`.
