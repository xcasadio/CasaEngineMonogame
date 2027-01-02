# Material Workflow

> **Status:** Implemented
> **Verified against:** `5dce7cc7`; the static models refreshed on a material reload against `5d1ae2f63` + this change (tests, not tried in the editor); the cached models, the worlds of the views and the sleeping worlds against `de27566ca` + the changes that add them (tests, not tried in the editor)
> **Verification:** manual check missing
> **Summary:** How a `.material` asset becomes a drawn material: authoring types, compilation, render-state and shader resolution, per-object overrides, hot reload, and the `MaterialDemo` check.
> **Code:** `CasaEngine/Framework/Materials/`, `CasaEngine/Framework/Rendering/Shaders/`, `CasaEngine/Framework/Rendering/Draw/`, `CasaEngine.Demos/Demos/MaterialDemo.cs`

This document describes the material workflow of CasaEngineMonogame, from the authoring asset to the draw. The entry point of the system is [materials-and-shaders.md](materials-and-shaders.md); the internal view is in the [architecture document](../architecture/materials-and-shaders.md).

## Principles

- The authoring source of truth is `MaterialAsset` plus `MaterialDefinition`; the loader of the runtime reads only this format. The previous `type`-based material format is neither written nor read (ADR-0527): such a file is refused with a message that names it, and `EditorAssetWriterService.SaveAsset` refuses `LitDiffuseMaterial` and `UnlitTextureMaterial` (D7 and X2 of [the review of the system](../audits/retrodoc-review-materials-and-shaders.md)).
- `CompiledMaterial` is the compiled representation shared by the cache, the runtime inspection and the draw path (render states, features and effective shader through `RenderItem.CompiledMaterial`). The binding of parameters at draw time stays with `MaterialBase` (see [materials-sources-of-truth.md](materials-sources-of-truth.md)).
- The CasaEngine runtime renderers do not instantiate `Microsoft.Xna.Framework.Graphics.BasicEffect` (no reference in the code); debug and tooling needs go through explicit CasaEngine effects.
- The forward pipeline has a fixed ceiling of 8 directional lights, with `ActiveDirectionalLightCount` selecting the active ones, compatible with MonoGame and `mgfxc`.
- The active utility shaders are kept apart from the material architecture and documented separately in the effect inventory and the naming convention.

## Pipeline pieces

- `MaterialDefinition` / `MaterialPropertyDefinition`
  - define the schema of a material type: keys, types, default values, editor metadata and flags.
- `MaterialAsset`
  - the editable `.material` asset.
  - stores `DefinitionId`, the inheritance (`ParentMaterialAssetId`), the persisted values and the render-state hints (`Queue`, blend, depth, rasterizer, sampler, transparency).
- `CompiledMaterial`
  - a compiled runtime snapshot holding the effective shader, the material features, the compiled values, the resolved textures and the ready-to-use GPU states.
  - useful for the cache, the inspection and the hot reload.
- `MaterialBase` and its derived classes (`LitDiffuseMaterial`, `UnlitTextureMaterial`, `LitPbrMaterial`)
  - runtime objects bound by the renderer.
  - they push the shader parameters in `Bind(...)` and, when needed, choose a technique in `SelectTechnique(...)`.
- `MaterialInstanceData`
  - authoring overrides per object or per slot.
  - stores typed `MaterialValue` entries without duplicating the material asset.
- `MaterialPropertyBlock`
  - runtime overrides applied just before the draw.
  - reserved for local changes that must not reconfigure the pipeline.

## Authoring to render flow

1. A `MaterialAsset` is loaded from the content system.
2. `MaterialCompiler` resolves:
   - the definition,
   - the local values plus the parent inheritance,
   - the textures,
   - the compiled non-texture values.
3. `MaterialRenderStateResolver` centralises the translation from authoring to runtime states:
   - queue (opaque, alpha-test, transparent),
   - blend state,
   - depth state,
   - transparency derived from the properties (`alpha`, tint alpha, diffuse alpha, and so on).
4. `MaterialCompiler` produces:
   - a `CompiledMaterial`,
   - a concrete runtime `MaterialBase`.
5. `MaterialRuntimeResolver` loads the runtime material through `MaterialCache` when one is available.
6. At draw time:
   - `RenderFeatureResolver` combines the structure of the material with the capabilities of the mesh,
   - `EffectiveShaderResolver` chooses the effective shader,
   - `ShaderVariantLibrary` routes to the canonical permutation,
   - the canonical policy explicitly covers the stable draw-path dimensions (`BasColorTexture`, `AlphaTest`, `Transparent`, `Skinned`, `VertexColor`),
   - the material-specific variants (`NormalMap`, `Reflection`, the `OneLight` specialisation) stay under the explicit control of the material when they are not shared by every shader family,
   - the renderer applies the render states,
   - `MaterialBase.Bind(...)` pushes the parameters,
   - the `MaterialPropertyBlock` is applied last, for the per-instance overrides.

## Project material types

A project declares its own material types in `.matdef` files: settings with their defaults, the surface they describe and the effect that draws them, without C# code. A `.material` of such a type is compiled like the others, into a `ParameterMaterial` that pushes the settings to the effect by name. The guide is [material-definitions.md](material-definitions.md).

`Projects/MaterialGraphSample` is the example: one type, an effect written by hand and three materials. On 2027-01-02, on a copy, it was opened in the editor and published: the published game shows the three materials and ships the compiled effect, not its source.

## Draw order

`StaticMeshRendererComponent.Flush` sorts its items by a 64-bit `SortKey` (queue, then shader, material and mesh for the opaque and alpha-test queues; queue, then reversed distance, shader, material and mesh for the transparent ones), then by `RenderItem.SubmissionIndex`, the rank in which the item was added (ADR-0125). The order is therefore fully determined by what is submitted and in which order: the sort is not stable, but equal keys cannot tie. The material and mesh parts of the key are ids given by order of first appearance in the frame (`RenderItemOrder`), not identity hashes or the random `MaterialBase.Id` of a generated material, so two runs that submit the same things in the same order draw in the same order.

### Background mesh layer

On a Static Model or Skinned Mesh component, open **Properties > Rendering** in the Inspector. **Render Layer** switches between **Default** and **Background** immediately, without reimporting the model. **Background Priority** is a signed 32-bit integer used only in **Background**; higher priorities draw later. Both fields support undo and redo. Generated static submeshes follow their owner rather than exposing separate settings, and neither shared models nor materials are modified.

In `.world` and `.entity` files, an omitted `render_layer` means `Default`. If supplied, it must be `"default"` or `"background"`. The editor writes `"render_layer": "background"` for the opt-in and adds `background_priority` only when it is nonzero; an omitted priority is `0`.

Each background priority group keeps its own depth for opaque and cutout geometry. The renderer resets depth between groups and before normal geometry, preserving colour and stencil. A view must have a depth attachment and must not require preserving its previous depth. Background meshes do not contribute to scene depth or dynamic shadows. Depth-tested effects, including projected subtractive discs, still test foreground depth but no longer test against the background floor.

The editor's 3D grid draws over background meshes, but nearer `Default` opaque meshes still hide it. The 2D grid is unchanged. Viewport picking still uses the nearest eligible bounding box on the CPU: a nearer backdrop can win a click even where an actor appears in front of it. Select the actor in the hierarchy when the backdrop overlaps it. See [ADR-0367](../decisions/0367-background-mesh-render-layer.md).

## Per-object overrides

- `StaticModelComponent` persists the `MaterialSlotOverride` entries per slot.
- A slot override can:
  - replace the material asset of the slot,
  - add a `MaterialInstanceData` for local variations.
- `StaticModelMaterialResolver` and `StaticModelComponent` resolve these overrides into:
  - one runtime material per slot,
  - one `MaterialPropertyBlock` per slot.
- `MaterialInstancePropertyBlockMapper` maps only the safe overrides:
  - `diffuse_color`, `specular_color`, `specular_power` for `lit-diffuse`,
  - `tint_color` and `alpha` for `unlit-texture`, when the unlit path allows it (`alpha` is applied only if `CanApplyUnlitAlphaOverride` accepts it),
  - `base_color`, `metallic`, `roughness`, `emissive_color`, `clear_coat`, `clear_coat_roughness` for `lit-pbr`.
  - The mappers are registered by definition id (`RegisterOverrideMapper`); a definition without a mapper produces no override.
- Important rule:
  - a per-instance override must not mutate the defaults of the asset, nor implicitly change the queue, the blend state or the shader permutation of the source material.

## Editor, preview and hot reload

- `MaterialAssetInspectorPanel` builds the property UI from `MaterialDefinitionEditorRegistry`.
- `MaterialPreviewViewport` compiles the current `MaterialAsset` directly with `MaterialCompiler` and shows it on a sphere. The class defines a cube and a plane too (`PreviewPrimitiveKind`, `GetOrCreateMesh`), but `_activeShape` is set to the sphere and nothing changes it, so the cube and the plane are never shown (D23, [the review of the system](../audits/retrodoc-review-materials-and-shaders.md)).
- In the main runtime, `CasaEngineGame.ReloadMaterialAsset(Guid)` does four things:
  - updates `MaterialDependencyIndex`, then computes the set of affected material assets (the modified asset and the children that inherit from it),
  - invalidates `MaterialCache` for every affected material,
  - updates or invalidates `MaterialAuthoringAssetCache` to keep a consistent authoring source during the refresh,
  - calls `RefreshResolvedMaterialsDetailed(...)` first on every cached `StaticModel` already initialised (one that no world shows yet would otherwise keep the old material when placed), then on every `StaticModelComponent` of the current world and of the worlds of the views (the worlds `ReloadModelAssets` reaches), each once: those of the child entities, those attached under one another and those beside the root of an entity included, each with its own overrides, then invalidates every `RenderView` to force a redraw. A world asleep at that moment (the edit world during Play) takes the materials reloaded since it went to sleep when `GameManager.RestoreWorld` or `ResumeWorld` gives it back, before it is drawn.
- Practical consequence:
  - the editor preview is isolated and immediate,
  - the runtime views go through the cache, the refresh of the loaded models and the set of affected materials rather than a fragile ad hoc path.

The step-by-step flow and its known limits are in [material-hot-reload-flow.md](material-hot-reload-flow.md).

## Pipeline compatibility notes

- Transparency:
  - the queue drives the opaque / transparent routing.
  - the properties flagged `AffectsTransparency` can switch the material to the transparent pipeline automatically when the asset stays on the defaults.
- Alpha test:
  - `alpha_cutoff` is an explicit material property.
  - the clipping is active only when the material is routed to `RenderQueue.AlphaTest`.
- Normal map:
  - the presence of a normal map in the material is not enough.
  - the mesh must provide a tangent-compatible layout for `RenderFeatureResolver` to keep `ShaderFeature.NormalMap`.
  - this rule lives in `RenderFeatureResolver.AdjustToMesh`, used for a compiled material (from `CompiledMaterial.Features`) as for a material built in code; `RenderItem.Features` carries the result.
- Reflection (`lit-diffuse`):
  - `reflection_texture` (a `.dds` cubemap) or `use_scene_reflection_cube` (the specular cubemap of the world environment) select the `*_Reflection` techniques of `LitForward.fx`.
  - `reflection_add_amount` (1), `reflection_multiply_base` (1) and `reflection_multiply_factor` (0) set the amount of reflection added and multiplied; these defaults are the runtime ones, so a `.material` that does not write them keeps its rendering.
- Forward lighting:
  - `LightingContext` exposes a fixed ceiling of 8 directional lights to stay compatible with MonoGame and `mgfxc`.
  - `ActiveDirectionalLightCount` drives the active subset without reconfiguring the shaders or the materials (`LightingContext.ClampActiveDirectionalLightCount`, `ForwardLightBinder`).
- No legacy path:
  - the runtime has no former `Material` type and no legacy compatibility adapter. The previous `type`-based format is not read: `MaterialAssetJsonSerializer.Load` refuses it (D7 and X2 of [the review of the system](../audits/retrodoc-review-materials-and-shaders.md)).
  - the runtime and debug utilities do not use the MonoGame `BasicEffect`; they go through `DebugPrimitiveColor.fx`, `DebugSolidColor.fx`, `SpriteBatch.fx` or `TexturedPrimitive.fx` as needed.
  - `TexturedPrimitive.fx` covers the `VertexPositionColorTexture` case (position, vertex colour and texture) that the other utilities did not handle.

## Reference manual check

This procedure was not run for this version of the document (manual check missing).

Minimal build:

```powershell
dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore
dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-restore
```

Run `MaterialDemo` directly:

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Material system demo'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Points to check in `MaterialDemo`:

1. The spheres share the same base material and change tint through the `MaterialPropertyBlock`.
2. The `AlphaTest` panel is built with a `lit-diffuse` asset in the `AlphaTest` queue, `alpha_cutoff` 0.5 and a generated cut-out texture (`MaterialDemo`, `alphaTestAsset`, `CreateAlphaCutoutTexture`), so the code intends a cut-out silhouette. On the capture of the [tutorial](../tutorials/materials.md) the disc was not visible (D24, [the review of the system](../audits/retrodoc-review-materials-and-shaders.md)); this point was not confirmed by a run.
3. The `Glass` cube is built with an `UnlitTextureMaterial` (`Alpha` 0.55, `IsTransparent`, `Queue` `Transparent`, `AlphaBlend`), so the code intends a translucent cube. It was not visible on the same capture (D24); this point was not confirmed by a run.
4. The `NormalMapBox` shows a different light response from the plain albedo checker.
5. The `T` key (action `Material.Tint`, `demos-input.buttonsMapping`) cycles the per-instance tints of the spheres.

Optional cleanup:

```powershell
Remove-Item Env:CASAENGINE_START_DEMO
```

## lit-pbr material

The `lit-pbr` material (`LitPbrMaterial`, ADR-0109) complements `lit-diffuse` without replacing it: same `MaterialAsset` to `MaterialCompiler` to `CompiledMaterial` chain, but the `LitPbr` family resolves the `LitPbr` shader and the material names its own technique (`LitPbr[_NormalMap][_AlphaTest|_Transparent]`). Eighteen keys (two of them the clear coat, ADR-0115, two the detail texture, ADR-0117, one the shadowed emissive, ADR-0126, one the flat ambient of the material, ADR-0154), six per-instance overrides (`base_color`, `metallic`, `roughness`, `emissive_color`, `clear_coat`, `clear_coat_roughness`), glTF import as `lit-pbr` on request through the API (ADR-0112). Details, IBL and limits: [pbr-rendering.md](pbr-rendering.md).

## Related documents

- [effect-file-inventory.md](effect-file-inventory.md) for the effect to consumers map and the split between material and debug shaders.
- [shader-naming-convention.md](shader-naming-convention.md) for the naming convention applied to the active and archived shaders.
- `docs/tasks/shader-source-hot-reload-tasks.md` for the backlog of the `.fx` / `.fxh` source hot reload.
- [pbr-rendering.md](pbr-rendering.md) for PBR rendering (`lit-pbr`, IBL, bloom, limits).
- [material-depth-bias.md](material-depth-bias.md) for the depth bias of a material (`depth_bias`, `slope_scale_depth_bias`, ADR-0329).
