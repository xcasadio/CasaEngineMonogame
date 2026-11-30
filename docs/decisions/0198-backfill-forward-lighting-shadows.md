# ADR-0198: Forward lighting shadows and light binder, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/forward-lighting-shadows-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/forward-lighting-shadows-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan adds `CastShadows` to lights and `CastShadows` / `ReceiveShadows` to rendered components, moves the light binding out of `LightingContext` into `ForwardLightBinder`, produces a directional shadow map and consumes it in the lit shaders. The summary states that its 10 tasks are done, one commit per task, with a demo validated on `SkinnedMeshDemo`; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: `LightComponent.CastShadows` is `false` by default (existing scenes compatible, no surprise GPU cost).
- **E2**: The rendered components (`PrimitiveComponent`, `StaticModelComponent`, `SkinnedMeshComponent`) have `CastShadows = true` and `ReceiveShadows = true` by default, an absent JSON key falling back to `true`; `StaticModelSubMeshComponent` inherits the flags of the parent and does not serialize them.
- **E3**: Effective rule of a draw call: `effectiveCastShadows = component.CastShadows && material.CastShadows`, `effectiveReceiveShadows = component.ReceiveShadows && material.ReceiveShadows`.
- **E4**: V1: 2D shadow map of the directional light first, spot next, point later; the ambient and the environment are not shadowed, only the direct light is attenuated.
- **E5**: `LightingContext` becomes a simple container of visible lights (arrays, counts, ambient, local scoring, add/copy/clear); the GPU binding goes through `ForwardLightBinder` (`CasaEngine.Framework.Rendering.Shaders`, `Bind(ShaderWrapper, LightingContext?, RenderStats?)`) owned by `ShaderBindCache`; `EnvironmentShaderBinder.Bind` stays separate, called after the lights; inactive slots set to zero.
- **E6**: JSON keys `cast_shadows` (light, default `false`) and `cast_shadows` / `receive_shadows` (rendered components, default `true`); field `bool CastShadows` of the structs `DirectionalLight`, `PointLight`, `SpotLight` with optional parameter `castShadows = false`; `Cast Shadows` checkbox in `LightComponentEditor` with undo/redo.
- **E7**: Runtime shadow model in `CasaEngine.Framework.Rendering.Shadows`: `ShadowSettings` (resolution, depth bias, normal bias, max distance, enabled), `ShadowLight`, `ForwardShadowResources`, optional field `RenderContext.Shadows`; V1 directional settings (`Enabled`, `Resolution`, `DepthBias`, `NormalBias`, `MaxDistance`) also exposed in the world settings of the editor and in the scene serialization.
- **E8**: `ShadowPass` (`RenderPassType.ShadowPass`) inserted before `SkyPass` in `ForwardRenderPipeline`, directional lights with `CastShadows`, `RenderItem` with `EffectiveCastShadows`, transparent queues excluded in V1, depth-only shader (`ShadowDepth.fx`), GPU state saved and restored; `LitForward.fx` samples the shadow map for the direct light with a simple bounded PCF, exact fallback without shadow map; `skinEffect.fx` receives the same bindings and a skinned depth-only technique (palettes `Bones` and `BonesDualQuaternion`).
- **E9**: Task 03: propagation of the flags up to the `RenderItem` (`ComponentCastShadows` / `ComponentReceiveShadows` or effective flags, `EffectiveCastShadows`, `EffectiveReceiveShadows`) without changing the visible rendering; `AddMesh(...)` overloads with `castShadows` and `receiveShadows` default `true`.

## Consequences

- Lights do not cast shadows by default, and rendered components cast and receive shadows by default, with an absent JSON key falling back to `true`.
- A draw call casts or receives shadows only if both the component and the material allow it; V1 covers the directional light, with transparent queues excluded.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/forward-lighting-shadows-plan.md`.
