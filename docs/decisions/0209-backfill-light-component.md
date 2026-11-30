# ADR-0209: Light component implementation, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/light-component-implementation-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/light-component-implementation-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan introduces an editable and serializable `LightComponent` (Directional, Point, Spot), consumed by the rendering through a collector and a `LightingContext`, and removes the hard-coded lights. LIGHT-001 to LIGHT-010 are done, and an automated smoke was run on "Material system demo"; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: `LightComponent` derives from `SceneComponent` with a public parameter `LightType` (`Directional`, `Point`, `Spot`); authoring component, the rendering handles converted or extracted data.
- **E2**: The `RenderPipeline` never references `LightComponent` (rule 12): it consumes only a rendering abstraction (`IRenderLightSource`, `ILightRuntimeProvider` or `IWorldLightCollector`, names "of the style" proposed by the plan), a collector and a rendering `LightingContext`; `LightComponent` adapts to the abstraction; the collector merges the scene light with the ambient of the environment.
- **E3**: Minimal V1 scope: `LightType Type`, `Color Color`, `float Intensity`, `float Range` (point and spot), spot angles (`InnerAngle` / `OuterAngle` or single angle); the direction comes from the orientation of the `SceneComponent` (no redundant field), position used by point and spot.
- **E4**: Fixed caps on the shader side to avoid allocations and keep a deterministic binding; beyond the cap, clear and documented prioritisation; inactive slots explicitly reset to zero; bounded number of directional, point and spot in `LightingContext`, reusable structures without per-frame allocation.
- **E5**: Serialization through the existing path `CasaEngine.EditorServices.EditorEntityJsonSerializer` and `Load(JObject)`; stable and explicit JSON field names; `SceneComponent` coordinates handled by the existing path.
- **E6**: Editor: auto-discovery of `EntityDetailsPanel` (`Add Component`) and `GenericComponentEditor` first; a specific `LightComponentEditor` only if fields must be hidden or shown according to `LightType` or if the viewport must be refreshed more finely; modifications through the editor history when possible.
- **E7**: Complete removal of the hard-coded lights from the normal runtime path: rig of `EnvironmentLightingResolver`, `DefaultLighting` of `StaticMeshRendererComponent` and `SkinnedMeshRendererComponent`, `MaterialDemo`; the previews and demos that need lighting give themselves a real explicit source.

## Consequences

- The `RenderPipeline` does not reference `LightComponent`; it consumes a rendering abstraction, a collector and a `LightingContext`.
- Hard-coded lights are removed from the normal runtime path, so previews and demos that need lighting declare an explicit light source.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/light-component-implementation-plan.md`.
