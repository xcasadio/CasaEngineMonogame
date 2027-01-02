# Materials and shaders

> **Status:** Implemented
> **Verified against:** `b254d97dd`; the failed shader loads against `12d8f9b69` with the change that remembers them; the texture holds of the material preview against `0db646e96` with the change that releases them; the retry of a repaired or added shader against `54022f395` with the change that makes it; the reports of a missing reference and of an unreadable material (D4) against `c1abd55e7` + this change; the live reload of a recompiled project effect against `ed0d5c36c` with the change that makes it (not seen in the running editor); the removal of instanced rendering against `f98e3e462` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** Entry point of the material and shader system for a game developer: the three built-in material definitions, the `.material` asset and its keys, parent inheritance, queues and render states, shader and technique selection, per-instance and per-slot overrides, project effects, hot reload, limits and common errors. It links the detailed pages instead of repeating them.
> **Code:** `CasaEngine/Framework/Materials/`, `CasaEngine/Framework/Rendering/Shaders/`, `CasaEngine/Framework/Assets/Loaders/MaterialAssetLoader.cs`, `EffectLoader.cs`, `CasaEngine.Shaders/`, `CasaEngine/Content/Shaders/`, `CasaEngine.Demos/Demos/MaterialDemo.cs`

## Objective

A material says how a surface looks: its colours and textures, its render queue, its blend, depth, rasterizer and sampler states, and which effect draws it. A game stores a material as a `.material` asset, gives it to a model, and the engine compiles it into a runtime material and picks the effect technique at draw time.

This page is the entry point. The detailed pages are listed in [Links](#links): the PBR material in [pbr-rendering.md](pbr-rendering.md), the detail texture in [lit-detail-texture.md](lit-detail-texture.md), the effect files in [effect-file-inventory.md](effect-file-inventory.md), project effects in [project-effect-cache.md](project-effect-cache.md). The way the pieces work together inside the engine is in the [architecture document](../architecture/materials-and-shaders.md). No OpenSpec spec covers the system.

## Concepts

- **Material definition** (`MaterialDefinition`, `CasaEngine/Framework/Materials/Definitions/`): the schema of a material type. It has an id, a runtime class and a list of property definitions (key, type, default, bounds, legacy aliases, flags). Three are built in (`BuiltInMaterialDefinitions`): `lit-diffuse` (`LitDiffuseMaterial`), `unlit-texture` (`UnlitTextureMaterial`) and `lit-pbr` (`LitPbrMaterial`). `MaterialDefinitionRegistry.Register` adds more. A project can also declare types without code in `.matdef` files ([material-definitions.md](material-definitions.md)).
- **Material asset** (`MaterialAsset`, `.material`): the authored data. It names a definition, holds the property values it sets, an optional parent, the queue, the shadow flags, the shader id and the four render state names.
- **Runtime material** (`MaterialBase` and its subclasses): the object a renderer binds. It pushes parameters to the effect (`Bind`) and may choose a technique (`SelectTechnique`).
- **Compiled material** (`CompiledMaterial`): a read-only snapshot of the resolved values, textures, render states, features and effective shader of one asset. `MaterialCompiler` produces it together with the runtime material.
- **Render queue** (`RenderQueue`): `Opaque` 2000, `AlphaTest` 2500, `Transparent` 3000, `Overlay` 4000. Lower values draw first.
- **Effect and technique**: a shader is a MonoGame `Effect` (`.fx` source built to bytecode). A technique is one named entry of the effect. The engine picks the technique from the draw features.
- **Shader feature** (`ShaderFeature`): flags of a draw: `BasColorTexture`, `VertexColor`, `AlphaTest`, `Skinned`, `NormalMap`, `Emissive`, `Transparent`, `Reflection`.
- **Per-instance override**: a `MaterialInstanceData` (authored) maps to a `MaterialPropertyBlock` (runtime) that rewrites a few shader parameters for one draw without touching the asset.

## Features

- Three built-in material types with the keys listed in [Configuration](#configuration).
- A tint common to all the models of a render group, on top of any built-in material ([render-groups.md](render-groups.md)).
- Property inheritance from a parent `.material` (values only, not queue or states).
- Automatic transparent queue, blend and depth defaults from the material values.
- Built-in effects chosen from the material type, or a project effect chosen by `shader_asset_id`.
- Technique choice by feature flags, with a documented fallback order.
- Per-instance overrides of colour, specular, metallic, roughness, emissive and clear coat values.
- Material replacement per model slot, with optional instance values.
- Project effects kept as `.fx` source and loaded from a derived cache ([project-effect-cache.md](project-effect-cache.md)).
- Hot reload of `.material` saves and of built-in shader sources in the editor ([material-hot-reload-flow.md](material-hot-reload-flow.md)).

## Prerequisites

- The material is a catalogued asset of type `material`, with the extension `.material` (`MaterialAssetLoader.IsFileSupported`). The textures it names are catalogued assets of their own.
- A project that runs materials needs the built-in effects built from `CasaEngine/Content/Content.mgcb`: `StaticMeshRendererComponent.LoadContent` loads `LitForward`, `UnlitTexture`, `LitPbr`, `ShadowDepth`, `SkyCubemap` and `SceneDepth` through `Game.Content`.
- A custom effect (`shader_asset_id`) is a catalogued asset of type `fx` or `mgfxc`. A `.fx` source needs its derived `.cfx` file: see [project-effect-cache.md](project-effect-cache.md).
- A normal map needs a mesh with tangents; vertex colours come from the mesh.

## Configuration

### The `.material` file

Written by the editor (`MaterialAssetJsonWriter.Save`, `CasaEngine.EditorServices`), read by `MaterialAssetJsonSerializer.Load`. A real file: `CasaEngine.Demos/Content/Materials/pbr-sample.material`.

| Key | Meaning | Default when absent |
|---|---|---|
| `id`, `name` | Asset identity. | |
| `definition_id` | `lit-diffuse`, `unlit-texture`, `lit-pbr`, or a registered definition. Required: loading throws without it. | |
| `parent_material_asset_id` | Parent material for property inheritance. Written only when set. | none |
| `shader_asset_id` | Effect asset that draws the material. The empty GUID selects the built-in effect of the type. | empty GUID |
| `is_transparent` | Forces the transparent queue. | false |
| `queue` | `Opaque`, `AlphaTest`, `Transparent` or `Overlay`, case-insensitive. An unreadable value gives `Opaque`. | `Opaque` |
| `cast_shadows`, `receive_shadows` | Shadow flags. | true |
| `blend_state` | `Opaque`, `AlphaBlend`, `Additive`, `NonPremultiplied`. | `Opaque` |
| `depth_stencil_state` | `Default`, `None`, `Read`. | `Default` |
| `rasterizer_state` | `CullNone`, `CullClockwise`, `CullCounterClockwise`. | `CullCounterClockwise` |
| `sampler_state` | `LinearClamp`, `LinearWrap`, `PointClamp`, `PointWrap`, `AnisotropicClamp`, `AnisotropicWrap`. | `AnisotropicClamp` |
| `properties` | Object of the values the asset sets, by key. A key not set takes the parent value, then the definition default. | `{}` |

State names are checked when the asset is read: an unknown name throws (`MaterialAsset.NormalizeStateName`, an `ArgumentException` that lists the allowed values).

Property values are encoded by type (written by `MaterialValueJsonWriter` of `CasaEngine.EditorServices`, read by `MaterialValueJsonSerializer`): a float or integer is a number, a boolean is `true` or `false`, a colour is `{ "r", "g", "b", "a" }` with bytes from 0 to 255, a vector is `{ "x", "y" }`, `{ "x", "y", "z" }` or `{ "x", "y", "z", "w" }`, a texture is a GUID string (or `null`), an enum or a string is a string. A key is read by its name or by one of its legacy aliases. A key that the definition does not have throws.

### `lit-diffuse` keys

Source: `BuiltInMaterialDefinitions.CreateLitDiffuseDefinition`.

| Key (legacy aliases) | Type, default | Meaning |
|---|---|---|
| `base_color_texture` (`BasColor_asset_id`, `albedo_asset_id`) | texture, none | Base colour. |
| `normal_texture` (`normal_map_asset_id`, `texture_normal_asset_id`) | texture, none | Tangent-space normal map. Used only together with a base colour texture. |
| `reflection_texture` (`texture_reflection_asset_id`) | cube texture (`dds`), none | Reflection cube of the material. |
| `diffuse_color` | colour, white | Diffuse tint; an alpha below 255 makes the material transparent. |
| `alpha_cutoff` | float 0 to 1, 0.5 | Cut-out threshold, read in the `AlphaTest` queue only. |
| `ambient_color`, `emissive_color` | vector3, zero | Per-material ambient and emitted colour. With a zero `ambient_color` neither the ambient of the world nor [the one of the model](light-component.md#the-ambient-of-a-model) shows. |
| `specular_color`, `specular_power` | vector3 0.5; float 0 to 128, 16 | Specular highlight. |
| `detail_texture` (`texture_detail_asset_id`), `detail_tiling` | texture, none; float at least 0, 1 | Detail texture: see [lit-detail-texture.md](lit-detail-texture.md). |
| `use_scene_reflection_cube` | boolean, false | Reflects the specular cube of the world environment when no reflection texture is set. |
| `reflection_add_amount`, `reflection_multiply_base`, `reflection_multiply_factor` | float 0 to 2; 1, 1, 0 | Dose of the reflection added to and multiplied into the lit colour. |

### `unlit-texture` keys

Source: `CreateUnlitTextureDefinition`.

| Key (legacy aliases) | Type, default | Meaning |
|---|---|---|
| `base_color_texture` (`BasColor_asset_id`) | texture, none | Displayed texture. |
| `tint_color` | colour, white | Multiplied into the texture. |
| `alpha` | float 0 to 1, 1 | Overall opacity. |
| `alpha_cutoff` | float 0 to 1, 0.5 | Cut-out threshold, `AlphaTest` queue only. |

### `lit-pbr` keys

Eighteen keys, listed with their units in [pbr-rendering.md](pbr-rendering.md#the-lit-pbr-material). `lit-pbr` names its own technique and has its own effect, `LitPbr.fx`.

### Queue, transparency and states

`MaterialRenderStateResolver.Resolve` fixes the runtime state from the asset and its values:

- A material in the `AlphaTest` queue is not transparent and keeps the blend and depth names of the asset.
- Otherwise the material is transparent when `is_transparent` is true, the queue is `Transparent` or above, the blend state is anything but `Opaque`, or a property flagged as affecting transparency is below opaque: a float under 0.999, a colour with an alpha under 255 (`diffuse_color`, `tint_color`, `base_color`), a vector4 with `w` under 0.999 (the `alpha` key of `unlit-texture` is such a float).
- A transparent material is moved to the `Transparent` queue if it was lower. A blend state left at `Opaque` becomes `AlphaBlend`. A queue of `Transparent` or above with the depth state `Default` becomes `Read` (depth test, no depth write).

### Parent inheritance

`parent_material_asset_id` makes a material read the property values it does not set from its parent, then the grandparent, then the definition default. A cycle is cut by a visited set. Only the property values are inherited: queue, transparency flag, shadow flags, shader id and the four states are always the ones of the asset itself (`MaterialCompiler.ApplyCommonSettings`).

## Required components

A material draws only through a model component:

- `StaticModelComponent` (and the static model it names) draws static meshes with the materials of the model slots. Its `material_slot_overrides` array replaces the material of a slot and may add instance values (below).
- `SkinnedMeshComponent` draws skinned meshes; a lit-pbr material is given through its `PbrMaterial` property ([pbr-rendering.md](pbr-rendering.md#skinned-meshes)).

The world needs a renderer for the draw: `StaticMeshRendererComponent` and `SkinnedMeshRendererComponent` are created by `CasaEngineGame`. The pipeline that orders the passes is described in [render-pipeline.md](render-pipeline.md).

## Visible lifecycle

1. A model slot names a material asset. The asset content manager loads the `.material` (`MaterialAssetLoader`) as a `MaterialAsset`. A read error is logged and the material is missing.
2. The first request of that material compiles it: values are resolved, the textures it names are acquired, the runtime material and the `CompiledMaterial` are built and kept in the `MaterialCache` under the asset id (`MaterialRuntimeResolver.TryLoadRuntimeMaterial`).
3. Each frame, the mesh renderer queues one draw item per sub-mesh. The item carries the material, its compiled snapshot, the effective shader id and the features of the mesh.
4. At draw time the renderer resolves the effect, selects the technique, applies the render states, binds the material values, then applies the per-instance overrides last.
5. In the editor, saving a `.material` invalidates the cached compilation of the asset and of every child, refreshes the loaded static models and redraws the views ([material-hot-reload-flow.md](material-hot-reload-flow.md)).

## C# usage

Build an asset and a runtime material in code (`CasaEngine.Demos/Demos/MaterialDemo.cs`, `Initialize`; the `using` lines of the demo apply):

```csharp
var materialCompiler = new MaterialCompiler();

var sphereMaterialAsset = new MaterialAsset("lit-diffuse") { Name = "LitSphereBase" };
sphereMaterialAsset.SetPropertyValue("diffuse_color", MaterialValue.FromColor(Color.White));
sphereMaterialAsset.SetPropertyValue("specular_power", MaterialValue.FromFloat(64f));
var sphereMat = (LitDiffuseMaterial)materialCompiler.CompileRuntimeMaterial(sphereMaterialAsset, game.AssetContentManager);
```

Set a queue on the asset (`MaterialDemo`, the alpha-test panel): `new MaterialAsset("lit-diffuse") { Queue = RenderQueue.AlphaTest }`.

A runtime material can also be built without an asset (`MaterialDemo`, `LitGround`): `new LitDiffuseMaterial { DiffuseColor = ..., SpecularPower = 8.0f }`.

Override a value for one object (`MaterialDemo.ApplyTints`), then give the block to the object (`SpawnSphereWithPropertyBlock` sets `StaticModelSubMeshComponent.PropertyOverrides`):

```csharp
_sphereInstanceDataA.SetPropertyOverride("diffuse_color", MaterialValue.FromColor(a));
MaterialInstancePropertyBlockMapper.Apply(_propBlockA, _sphereMaterialAsset, _sphereInstanceDataA);
```

Register a definition of your own (`CasaEngine.Tests/Rendering/MaterialDefinitionRegistryTests.cs`, `Register_AddsDefinitionAndAssociatedServices_AndRemovesThemOnDispose`): build a `MaterialDefinition` with a runtime class that derives from `MaterialBase`, then call `MaterialDefinitionRegistry.Register(definition, runtimeMaterialFactory, overrideMapper)`. The returned `IDisposable` removes the definition, the factory and the mapper.

### Per-slot overrides in a world file

`StaticModelComponent` reads `material_slot_overrides` (`StaticModelComponent.Load`). Each entry is read by `MaterialSlotOverrideJsonSerializer`:

```json
{
  "slot_name": "body",
  "slot_index": 0,
  "material_asset_id": "5b0c5e0e-3a6e-4d0b-9d52-7a1f0c9e2b41",
  "material_instance": {
    "property_overrides": {
      "diffuse_color": { "type": "Color", "value": { "r": 40, "g": 90, "b": 220, "a": 255 } }
    }
  }
}
```

The shape comes from the serializer; the values are an example, not a file of the repository (not run). An entry with neither a material nor instance values is dropped on load. The slot is matched by name and index (`StaticModelMaterialSlots`, S13 territory).

### Which values an instance may override

`MaterialInstancePropertyBlockMapper` maps only the values that cannot change the queue, the blend state or the technique:

| Definition | Mapped overrides |
|---|---|
| `lit-diffuse` | `diffuse_color`, `specular_color`, `specular_power` |
| `unlit-texture` | `tint_color`, `alpha` (`alpha` only when the asset is transparent, in the `Transparent` queue, has a blend state other than `Opaque`, or has an `alpha` under 0.999) |
| `lit-pbr` | `base_color`, `metallic`, `roughness`, `emissive_color`, `clear_coat`, `clear_coat_roughness` |

A definition with no mapper produces an empty block (`RegisterOverrideMapper` adds one). An override of any other key is stored in the instance data but never reaches the shader. A `lit-pbr` `base_color` override replaces the whole colour, alpha included; the transparency of the draw stays the one of the material.

## Verified examples

- `MaterialDemo` (`CasaEngine.Demos/Demos/MaterialDemo.cs`, title `Material system demo`, action `Material.Tint` on the key `T` in `CasaEngine.Demos/Content/demos-input.buttonsMapping`): the examples above come from it. The demo was **not run** for this document; the code was read and the demo project is part of the built solution.
- `CasaEngine.Demos/Content/Materials/pbr-sample.material` is read by `LitPbrSampleMaterialTests` (see [Tests](#links)).
- Tests run for this document: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` on the material, shader, variant, project effect and resolver test classes: 306 passed, 0 failed (commit `b254d97dd`, no code change since the build: `git diff 8ae432136 HEAD` outside the documents is empty). The class list is in the verification traces of the task.

## Editor integration

The editor opens a `.material` in a material inspector panel (`MaterialAssetInspectorPanel`, labelled `Material Inspector`) with a preview viewport, edits the properties of the definition, and saves through the normal asset writer. A save triggers the hot reload of the runtime views. The editor guide is [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md).

`.material` files come from the import of a model (`EditorAssetImportService`, template `LitDiffuse` by default or `LitPbr` through `EditorAssetImportOptions.MaterialTemplate`) or from the remote command `material.create`. No Content Browser command that creates a `.material` was found in the editor code.

## Constraints

- A definition id is case-insensitive and must exist when the asset is read.
- Colours of `lit-pbr` are display colours decoded once per pixel in the `LinearHdr` pipeline; see [color-pipeline.md](color-pipeline.md).
- The forward lighting has a fixed ceiling of 8 directional lights; `ActiveDirectionalLightCount` selects the active subset (`LightingContext`, `ForwardLightBinder`).
- The draw order of static meshes is fully determined by what is submitted and in which order ([ADR-0125](../decisions/0125-the-static-mesh-draw-order-is-fully-deterministic.md)).
- Reflection (`lit-diffuse`): `reflection_texture` or `use_scene_reflection_cube` turn on the `Reflection` feature and select the `*_Reflection` techniques of `LitForward.fx`.
- Tinting a shared material per object is done with an override, not by editing the shared asset.
- Each renderer owns its own shader tables: a material shader id registered in the static mesh renderer is not known to the skinned mesh renderer.

### Technique selection

For a draw, the engine computes the features from the compiled material (`ResolveMaterialFeatures`) and the mesh (`RenderFeatureResolver.AdjustToMesh`): `NormalMap` is dropped when the mesh has no tangents or is skinned; `Skinned` and `VertexColor` are added when the draw requires them. Then:

1. `EffectiveShaderResolver` gives the shader id: the `shader_asset_id` when set; otherwise `UnlitTexture` for the unlit family, `LitPbr` for lit-pbr, `LitForward` for lit-diffuse (the same effect, under another id, when the material reflects); a skinned draw takes the `skinEffect` techniques (linear blend or dual quaternion, Blinn-Phong or PBR).
2. `ShaderVariantLibrary` turns the features into a canonical name: `Opaque`, `Opaque_Textured`, `AlphaTest`, `AlphaTest_Textured`, `Transparent`, `Transparent_Textured`, `Skinned`, `Skinned_Textured`, each with the optional suffix `_VertexColor`. The built-in effects have an alias table from these names to their real technique names. An effect without aliases must define techniques with the canonical names.
3. If the exact name is missing, the library tries, in order: without `VertexColor`, then `Opaque_Textured` or `Opaque`, whatever the queue (`ShaderVariantLibrary.BuildTechniqueFallbackCandidates`). The last step drops `AlphaTest`, `Transparent` and `Skinned` with no warning (D20, question; see [the review](../audits/retrodoc-review-materials-and-shaders.md)). When no candidate exists it logs a warning and keeps the current technique.
4. The material may then choose its own technique: `LitDiffuseMaterial` for a normal map, a reflection or a one-light scene (`LitForward_PixelLighting_*` names), `LitPbrMaterial` for a normal map or transparency (`LitPbr[_NormalMap][_AlphaTest|_Transparent]`), `UnlitTextureMaterial` (`Unlit_Textured` or `Unlit_Colored`, or the `LitForward*` names when the effect lacks them).

[effect-file-inventory.md](effect-file-inventory.md) lists the built-in effects and the techniques of the effects that have a technique table there (it is not a complete list of technique names).

## Limitations

- **A missing technique is reported once.** A variant whose effect has none of the expected techniques logs one warning (`ShaderVariantLibrary`), and again after the effect is replaced. A shader that cannot be loaded (for example a `shader_asset_id` that is not in the catalog) is searched and reported once by `ShaderManager`, which keeps the fallback shader until `Invalidate` or `Clear` forgets the id, the effect is replaced (a repaired project effect is taken up without a restart) or, for an id that was not catalogued, it is added to the catalog. See [D2 of the review](../audits/retrodoc-review-materials-and-shaders.md).
- **Textures acquired by the convenience compile overloads are never given back.** `MaterialCompiler.Compile` and `CompileRuntimeMaterial` (and so `MaterialRuntimeResolver` without a cache) discard the texture holds: every compilation takes one more counted handle on each texture. The editor preview compiles through a `MaterialCache` and gives them back. See [D3](../audits/retrodoc-review-materials-and-shaders.md).
- **A missing parent or texture is reported once.** A parent that cannot be loaded, or a texture or cubemap that cannot be acquired, is replaced by null (the material then has defaults or no texture); `MaterialCompiler` logs one warning per material and missing asset, with the name of the material, the role, the id and the cause, however often it compiles. A new compiler (another `MaterialCache`) reports it again. The editor says the file and the cause when it cannot read a `.material`. See [D4](../audits/retrodoc-review-materials-and-shaders.md).
- **A recompiled project effect is drawn from the next frame** by the materials that name it, in editing and in Play: `ShaderManager` takes the new instance up into the same wrapper ([ADR-0512](../decisions/0512-a-recompiled-project-effect-is-drawn-without-a-restart.md)). The reload was not seen in a running editor. See D6 of the review.
- **The previous `type`-based material format is neither written nor read** ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)). `MaterialAssetJsonSerializer.Load` refuses such a file with a message that names it. Four property flags (`SupportsOverrides`, `AffectsShaderCompilation`, `AffectsRenderState`, `Hidden`) are declared but never read. See [D7](../audits/retrodoc-review-materials-and-shaders.md).
- **One invalid property makes the whole material unreadable.** An unknown key or an out-of-range value throws in the read loop; the loader logs and returns null. NaN passes the bound checks. Enum options compare without case in the runtime and with case in the remote command. See [D8](../audits/retrodoc-review-materials-and-shaders.md).
- **The inspector edits the definition properties only.** Queue, blend, depth, rasterizer and sampler states, shadow flags, `shader_asset_id` and the parent are edited in the JSON by hand. See [D9](../audits/retrodoc-review-materials-and-shaders.md).
- **An unlit material draws without the vertex colours of the mesh and may fall back to `LitForward` techniques.** `UnlitTexture.fx` has no `_VertexColor` technique, and `UnlitTextureMaterial.GetFallbackTechniqueName` names `LitForward_Texture` or `LitForward`. Open question for the author. See [D10](../audits/retrodoc-review-materials-and-shaders.md).
- **`DebugSolidColor.fx` does not decode its colour in the linear pipeline.** See [D14](../audits/retrodoc-review-materials-and-shaders.md) (open question).
- **The inspector of a material is not tested by a demo run here.** The editor was not opened for this document: the editor behaviour above comes from reading the code. A built-in effect is compiled for `DesktopGL` at hot reload, like the project effects; the reload was not seen in a running editor (manual check missing).
- No spec, demo or test covers `Overlay` queue behaviour beyond the sort order; none was found.

## Performance

- Resolution of the shader variant runs at every draw (`RenderPass.DrawItem` calls `RenderShaderSelector.Resolve`): the library creates two delegates per call and the technique name is built by string concatenation for vertex-colour meshes and composed names. Not measured. See [D1](../audits/retrodoc-review-materials-and-shaders.md).
- The vertex declaration of a mesh whose flag is false is read at every draw by `RenderFeatureResolver.HasVertexColor` and `HasTangents` ([D15](../audits/retrodoc-review-materials-and-shaders.md)).
- `MaterialPropertyBlock` keeps its values in a `Dictionary<string, object>`: each `SetFloat`, `SetVector3` or `SetColor` boxes the value, and `Apply` looks parameters up by name ([D17](../audits/retrodoc-review-materials-and-shaders.md)). Prefer keeping a block and rewriting it only when a value changes, as `MaterialDemo` does (`ApplyTints` runs at start and when the `Material.Tint` action fires).
- Materials that share a shader and a material id sort together; the sort key is built from the queue, the shader and the material ([materials-workflow.md](materials-workflow.md#draw-order)).
- The cost of the PBR options (bloom, IBL, SSAO, FXAA) is in [pbr-rendering.md](pbr-rendering.md#cost); the figures there are one-off measurements.

## Common errors

| Symptom | Cause in the code |
|---|---|
| The material is missing and the log shows `[MaterialAssetLoader] Cannot load material asset '<file>'` | The JSON has no `definition_id`, an unknown definition, an unknown property key, a value out of bounds, or an unknown state name. `MaterialAssetLoader.LoadAsset` catches and logs. |
| `Material asset '<name>' is missing the required property '<key>'` | `MaterialCompiler.BuildEffectiveValues`: a property with no value, no parent value and no default. |
| `Material compiler does not support material definition '<id>' yet.` | A registered definition without a runtime factory (`NotSupportedException`). |
| `Material value for '<key>' is not a texture asset id` (or a colour, float...) | The value type differs from the definition type (`InvalidOperationException`). |
| The mesh draws without its normal map | The mesh has no tangents, or a `lit-diffuse` material has a normal map without a base texture. |
| `Material '<name>': the texture '<key>' <id> cannot be loaded: <cause>` (or `the parent material <id>`) | The asset could not be loaded; the material is compiled without it ([D4](../audits/retrodoc-review-materials-and-shaders.md)). |
| A log line per frame about a technique or a shader | `ShaderWrapper.SelectTechnique` found no technique; or the shader id is not in the catalog ([D2](../audits/retrodoc-review-materials-and-shaders.md)). |
| A project `.fx` effect refuses to load | No derived `.cfx`, a stale one or another profile: the message names the source and says to open the project in the editor ([project-effect-cache.md](project-effect-cache.md)). |
| A per-instance override has no effect | The key is not one of the mapped overrides (table above), or the definition has no mapper. |

## Links

- Architecture: [materials-and-shaders (architecture)](../architecture/materials-and-shaders.md).
- Editor guide: [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md). Tutorial: [materials.md](../tutorials/materials.md).
- Rendering around it: [render-pipeline.md](render-pipeline.md) (passes and ordering), [environment-and-sky.md](environment-and-sky.md) (environment cube and IBL source), [color-pipeline.md](color-pipeline.md), [shadow-settings.md](shadow-settings.md), [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md), [texture-mipmaps.md](texture-mipmaps.md).
- Detailed pages of the system: [materials-workflow.md](materials-workflow.md), [materials-sources-of-truth.md](materials-sources-of-truth.md), [material-hot-reload-flow.md](material-hot-reload-flow.md), [pbr-rendering.md](pbr-rendering.md), [lit-detail-texture.md](lit-detail-texture.md), [effect-file-inventory.md](effect-file-inventory.md), [shader-naming-convention.md](shader-naming-convention.md), [project-effect-cache.md](project-effect-cache.md).
- Review: [retrodoc-review-materials-and-shaders.md](../audits/retrodoc-review-materials-and-shaders.md).
- ADR: [ADR-0010](../decisions/0010-shader-naming-convention.md), [ADR-0012](../decisions/0012-materials-shaders-sources-of-truth.md), [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md), [ADR-0100](../decisions/0100-a-lit-diffuse-material-may-carry-a-detail-texture.md), [ADR-0109](../decisions/0109-lit-pbr-is-a-built-in-material-definition-that-names-its-own-technique.md), [ADR-0297](../decisions/0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md), [ADR-0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md).
- Tests: `CasaEngine.Tests/Rendering/` (`MaterialCompilerTests`, `MaterialCacheTests`, `MaterialAssetJsonSerializerTests`, `MaterialDefinitionRegistryTests`, `MaterialInstancePropertyBlockMapperTests`, `ShaderVariantLibraryTests`, `ShaderTechniqueCoverageTests`, `ProjectEffectCacheTests`, `LitPbrSampleMaterialTests`) and `CasaEngine.Tests/Assets/EffectSourceLoaderTests.cs`.
