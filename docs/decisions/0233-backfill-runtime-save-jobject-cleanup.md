# ADR-0233: Runtime Save(JObject) cleanup, decisions of the plan (backfill)

- **Status**: Superseded by ADR-0527
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/runtime-save-jobject-cleanup-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/runtime-save-jobject-cleanup-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan removed from `CasaEngine` the last authoring `Save(JObject)` methods, kept editor serialization in `CasaEngine.EditorServices` and left runtime loading intact. All six tasks are done and `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug` succeeded; the summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Remove from `CasaEngine` every authoring `Save(JObject)` method (base types and leaves of the runtime); the serialization of edited data stays in `CasaEngine.EditorServices`.
- **E2**: The runtime serialization contract requires only `Load(JObject)` for the loaders and the factories (task 2, confirmed).
- **E3**: The last asset catalog serialization carried by the runtime (`AssetInfo.Save`) is moved into `CasaEngine.EditorServices`.

## Consequences

- The runtime in `CasaEngine` keeps only `Load(JObject)` for loaders and factories; authoring saves belong to `CasaEngine.EditorServices`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/runtime-save-jobject-cleanup-plan.md`.
