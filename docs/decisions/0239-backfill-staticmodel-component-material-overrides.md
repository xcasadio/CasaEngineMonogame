# ADR-0239: StaticModelComponent per-slot material overrides, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/staticmodel-component-material-overrides-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/staticmodel-component-material-overrides-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan was about default materials in the asset and per-slot material overrides on the `StaticModelComponent` instance, without mutating the shared asset. Per the summary, the plan declares itself absorbed by the modern materials migration: the need is covered by `material-system-modernization-tasks.md` (T07.01 to T07.04) and the plan remains only a historical breakdown. Its tasks T1 to T9 stayed Todo in this plan, so the decisions below are planned ("would"), not delivered by this plan. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Separation: default materials in the asset (`StaticModel`, `StaticModelMesh`, `SubMesh`), material overrides on the component instance, fine parameter overrides in `PropertyOverrides` (not to replace a whole material).
- **E2**: Resolution order: component override, then the submesh/mesh asset material, then the legacy fallback texture; the renderer consumes the material resolved per instance.
- **E3**: Slots addressed by a stable key: `SlotName` first, `SlotIndex` as a fallback, never `meshIndex` alone.
- **E4**: `StaticModelSubMeshComponent` receives a material resolved at runtime, read-only on the authoring side, and is not the authoring authority point; editing is done from the root component (slot array).
- **E5**: An instance override never mutates the default materials of the shared asset (neither `mesh.MaterialAssetId` nor `mesh.Material`) and does not affect the other instances of the same `StaticModel`.
- **E7**: T1: dedicated serializable structure `MaterialSlotOverride` (`SlotName`, `SlotIndex`, `MaterialAssetId`) and a collection on `StaticModelComponent`, resolution API without breaking compatibility.
- **E8**: T2: stable slot identity persisted in the JSON and filled at import, with `SlotName` distinct from `DisplayName` so that a UI rename does not break the matching.
- **E9**: T3: dedicated resolution layer (`StaticModelMaterialResolver` or an equivalent method), effective material resolved at `InitializeWithWorld()`, on the instance side.
- **E10**: T4: `MaterialBase? materialOverride` (or equivalent) in the flow `StaticModelSubMeshComponent -> StaticMeshRendererComponent -> RenderItem`, existing fallback kept, without additional allocation per frame.
- **E11**: T5: persistence by `EditorEntityJsonSerializer` and the runtime load, compatible with existing entities without an overrides JSON block.
- **E13**: T7: on reimport, rematch by `SlotName` then `SlotIndex`, report orphan overrides, do not lose them if only the order of the meshes changes.
- **E14**: T8: factor the logic into a reusable abstraction (`IMaterialOverrideOwner` or a shared helper), applied to the first useful derivative after `StaticModelComponent` (`SkinnedMeshComponent` cited).

## Consequences

- The plan's tasks T1 to T9 were not executed in this plan; the need is covered by `material-system-modernization-tasks.md` (T07.01 to T07.04), so these decisions are the plan's intended design.
- As planned, a shared `StaticModel` asset would never be mutated by an instance override, and the slots would be addressed by `SlotName`, then `SlotIndex`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/staticmodel-component-material-overrides-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E14 is not done.** There is no shared override abstraction: the logic is specific to the static model (`StaticModelMaterialSlot`, `StaticModelMaterialOverrideResolver`) and `SkinnedMeshComponent` has no override per slot.
- **Matching of the slots** was refined by [ADR-0541](0541-material-overrides-find-their-part-by-name-before-number.md).
