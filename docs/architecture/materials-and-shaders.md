# Materials and shaders architecture

> **Status:** Implemented
> **Verified against:** `b254d97dd`; the unlit ids of the skinned effect against `d7474c7ac` with the change of ADR-0607; the failed shader loads against `12d8f9b69` with the change that remembers them; the platform and the ownership of the built-in shader reload against `25a917204` with the change that fixes them (not seen in the running editor); the allocations of the variant lookup against `b8e45e99e` with the change that removes them; the retry of a repaired or added shader against `54022f395` with the change that makes it; the reports of a missing reference and of an unreadable material (D4) against `c1abd55e7` + this change; the live reload of a recompiled project effect against `ed0d5c36c` with the change that makes it (not seen in the running editor); the material graph translation against `2aeb0df4d` with the change that adds it, and its save against `794dcc43b` with the change that adds it; the removal of instanced rendering against `f98e3e462` + this change; the reload of the cached models, the view worlds and the sleeping worlds against `de27566ca` + the change that adds it (tests, not tried in the editor)
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a `.material` file becomes a drawn surface: definitions and assets, the compiler, the caches, the choice of effect and technique, the per-instance block, the hot reload paths and the project effect cache. Lists who owns what, the order of a draw and the defects of the code as it stands.
> **Code:** `CasaEngine/Framework/Materials/`, `CasaEngine/Framework/Rendering/Shaders/`, `CasaEngine/Framework/Rendering/Draw/RenderPass.cs`, `CasaEngine/Framework/Assets/Loaders/`, `CasaEngine.Shaders/`, `CasaEngine.Editor/Runtime/`

The guide for people who make a game is [materials-and-shaders.md](../engine/materials-and-shaders.md). This page is for contributors and describes how the code is built and what to keep when changing it. The rest of the render frame is in [render-pipeline.md](render-pipeline.md).

## Solutions and projects

| Project | Role for this system |
|---|---|
| `CasaEngine` (runtime) | Material definitions, assets, compiler, caches (`Framework/Materials/`), shader selection (`Framework/Rendering/Shaders/`), render pass (`Framework/Rendering/Draw/`), loaders (`Framework/Assets/Loaders/`), the effect sources and their `Content.mgcb` (`Content/Shaders/`). |
| `CasaEngine.Shaders` | `ShaderCompiler` (runs `mgfxc`), `ShaderDependencyIndex`, `ProjectEffectCache` (the `.cfx` file). Referenced by the editor; the runtime reads the `.cfx` file through `CompiledEffectCacheFile` and never compiles. |
| `CasaEngine.Editor` | `EditorShaderSourceHotReloadService`, `EditorProjectEffectService`, `ProjectEffectSet` (`Runtime/`), the material inspector (`Controls/MaterialAssetInspectorPanel.cs`), and the call that reloads on save (`GameEditor.OnEditorAssetSaved`). |
| `CasaEngine.Demos`, `CasaEngine.Tests` | `MaterialDemo`; the tests of the classes below (`CasaEngine.Tests/Rendering/`). |

## Runtime and editor boundary

Everything that loads and draws a material is in `CasaEngine`. The runtime reads `.material` JSON and compiled effects. It never compiles an effect: `EffectLoader` accepts a `.mgfxc` or a `.fx` entry, and for a `.fx` it reads the derived file with `CompiledEffectCacheFile.ReadByteCode`, which throws `InvalidOperationException` when the file is missing or stale.

The editor adds the three things the runtime lacks: the writing of the derived cache, the polling of source changes, and the notification of saved materials. The two sides meet in `CasaEngineGame`, which exposes `ReloadMaterialAsset` and `ReloadBuiltInShader` (`CasaEngine/Framework/Application/CasaEngineGame.cs`) and which the editor calls. `ProjectEffectSet` replaces a loaded project effect through `AssetContentManager.Replace`, a runtime service. No runtime class references an editor class.

## Dependencies

```mermaid
flowchart LR
    Def[MaterialDefinitionRegistry] --> Asset[MaterialAsset]
    Json[.material JSON] -->|MaterialAssetLoader| Asset
    Asset -->|MaterialCompiler.CompileBoth| Comp[CompiledMaterial]
    Asset -->|MaterialCompiler.CompileBoth| RT[MaterialBase runtime]
    Asset --> Holds[texture holds]
    Comp --> MC[MaterialCache]
    RT --> MC
    MC --> Item[RenderItem]
    Item --> Pass[RenderPass.DrawItem]
    Pass --> Sel[RenderShaderSelector]
    Sel --> SVL[ShaderVariantLibrary]
    Sel --> SM[ShaderManager]
    SM --> ACM[AssetContentManager]
    Pass --> Bind[MaterialBase.Bind + MaterialPropertyBlock.Apply]
```

- The material layer depends on the asset layer (`AssetContentManager`, `AssetCatalog`) for textures and effects, not on rendering classes. `MaterialRenderStateResolver` produces state names, and `RenderStateCache` maps names to MonoGame states.
- The shader layer depends on `ShaderFeature` flags and `CompiledMaterial`; it does not read `MaterialAsset`.
- `StaticMeshRendererComponent` and `SkinnedMeshRendererComponent` are the only classes that wire the pieces: each creates its own `ShaderManager`, `ShaderVariantLibrary` and `RenderShaderSelector`.

## Responsibilities

| Type | Responsibility |
|---|---|
| `MaterialDefinition`, `MaterialPropertyDefinition` | Schema of a material type: key, type, default, bounds, aliases, flags, shader capabilities. |
| `MaterialDefinitionRegistry` | Process-wide registry of definitions, runtime factories and override mappers. `Register` adds the three in one call and returns an `IDisposable` that removes them. `BuiltInMaterialDefinitions` registers `lit-diffuse`, `unlit-texture`, `lit-pbr`. |
| `MaterialAsset` | Authored data of a `.material`: values, parent, queue, states (names validated on assignment), shader id. Resolves a value by local, then parent chain (visited set), then default. |
| `MaterialAssetJsonSerializer`, `MaterialValueJsonSerializer` | Read; unknown definition id, key or state name throws. `MaterialAssetLoader` wraps the read: log and null on failure. Writing is `MaterialAssetJsonWriter` and `MaterialValueJsonWriter` in `CasaEngine.EditorServices/Materials/`. |
| `MaterialCompiler` | Resolves every value, acquires textures, picks the features and the effective shader, builds the runtime material and the `CompiledMaterial`. `CompileBoth` (internal) returns the texture holds; the public `Compile` and `CompileRuntimeMaterial` drop them. |
| `MaterialRenderStateResolver` | Queue, transparency, blend and depth names from an asset and its values. |
| `CompiledMaterial` | Immutable snapshot used by the renderer: values, textures, states, features, effective shader id. |
| `MaterialBase` and subclasses | `Bind` pushes parameters, `RequiresMaterialTechniqueSelection` and `SelectTechnique` choose a technique, `ReceiveShadows`, `Id`. |
| `MaterialCache` | Public cache of compiled and runtime materials by asset id, with the texture holds of each. |
| `MaterialAuthoringAssetCache`, `MaterialDependencyIndex` | Internal: authoring assets by id; the parent to children graph used to find the children to invalidate. |
| `MaterialRuntimeResolver` | `TryLoadRuntimeMaterial`: cache, then authoring cache, then compile; logs the exception and returns false. |
| `MaterialPropertyBlock`, `MaterialInstancePropertyBlockMapper` | Per-draw parameter overrides keyed by shader parameter name, and the per-definition mappers that fill them from `MaterialInstanceData`. |
| `EffectiveShaderResolver`, `SkinningModeShaderResolver`, `BuiltInShaderCatalog` | Shader id of a material; skinned id by mode; content names and ids of the built-in effects. |
| `ShaderManager` | Id to `ShaderWrapper` table: acquires a catalogued effect through `AssetContentManager.Acquire<Effect>` and wraps it; built-in wrappers are registered by the renderer. |
| `ShaderVariantLibrary`, `ShaderVariantKey` | Cache of `(base shader id, features)` to a wrapper with its technique applied. |
| `RenderShaderSelector` | Order of resolution of a shader for a draw (below). |
| `RenderFeatureResolver` | Material features, then adjusted to the mesh (tangents, skin, vertex colour). |
| `RenderPass` | Binds everything for one `RenderItem`. |
| `ShaderCompiler`, `ProjectEffectCache`, `ShaderDependencyIndex` | Effect compilation, derived `.cfx` files, include graph. |
| `EditorShaderSourceHotReloadService`, `EditorProjectEffectService`, `ProjectEffectSet` | Editor-side recompilation and replacement. |

## Entry points

- Load: `MaterialAssetLoader.LoadAsset` (asset content manager), `MaterialRuntimeResolver.TryLoadRuntimeMaterial` (runtime), `MaterialCompiler.CompileBoth` (internal) and its public overloads `Compile`, `CompileRuntimeMaterial`.
- Create the runtime context: `CasaEngineGame` builds `EngineRuntimeContext.MaterialCache` and `MaterialAuthoringCache`.
- Draw, static meshes: `RenderPass.DrawItem(...)`, fed by `StaticMeshRendererComponent.AddMesh`.
- Draw, skinned meshes: the draw loop of `SkinnedMeshRendererComponent` (fed by its own `AddMesh`); it does not go through `RenderPass.DrawItem`.
- Reload: `CasaEngineGame.ReloadMaterialAsset(id, asset)`, `CasaEngineGame.ReloadBuiltInShader(contentName, bytecode)`, `ProjectEffectSet.Apply`.
- Extend: `MaterialDefinitionRegistry.Register`, `MaterialInstancePropertyBlockMapper.RegisterOverrideMapper`.

## Lifecycles

- **Definition**: static for the three built-ins; a registered one lives until its `IDisposable` is disposed.
- **Asset**: loaded by `AssetContentManager` as a counted handle (ADR-0037). The authoring cache keeps `MaterialAsset` objects; a save either replaces or invalidates them.
- **Compiled material**: compiled on first request for an asset id, kept in `MaterialCache` until `Invalidate(id)` or `Recompile`. A save of the asset or one of its parents invalidates it.
- **Textures**: a compile acquires one counted handle per texture or cube it names. `CompileBoth` returns them as `TextureHolds`; `MaterialCache` stores them under the asset id and releases them on `Recompile` and `Invalidate`.
- **Effect**: a built-in is loaded once by `Game.Content.Load<Effect>` in `LoadContent`; a catalogued effect is acquired on the first `ShaderManager.GetShader(id)`; a load that fails is logged once and remembered, so the id is not searched again until `Invalidate`, `Clear`, an effect stored under the id (`Replace` after a recompiled project effect) or, for an id that was not catalogued, its arrival in the catalog. A catalogued effect is held for the life of the renderer, and the wrapper takes the new instance up when the effect is replaced (`TakeUpReplacedEffects`, [ADR-0512](../decisions/0512-a-recompiled-project-effect-is-drawn-without-a-restart.md)); a built-in effect is replaced by `TryReloadBuiltInShader` when the editor hot reload delivers new bytecode (`StaticMeshRendererComponent`).
- **Variant**: cached per `ShaderVariantKey` (including a null result) for the life of the library.

## Update and render order

For one `RenderItem` of a static mesh, in `RenderPass.DrawItem`:

1. Resolve the shader (`RenderShaderSelector.Resolve`).
2. Set the vertex and index buffers.
3. `RenderStateCache.Apply`: blend, depth, rasterizer, and `SamplerStates[0]` only.
4. If the material asks for it (`RequiresMaterialTechniqueSelection`), `SelectTechnique` on the wrapper.
5. `ShaderBindCache.BindGlobals`: camera, lights, shadows, environment.
6. `Material.Bind`.
7. `MaterialTime` (the scaled time of the world of the item) and `ReceiveShadows`.
8. `PropertyOverrides.Apply` (the `MaterialPropertyBlock`).
9. For each pass of the technique, `DrawIndexedPrimitives`. For a material with its own effect (`ShaderAssetId` set), `RenderStateCache` keeps the sampling of the sixteen slots before and puts it back after, so that a `sampler_state` of that effect does not stay for the next draw.

The skinned mesh renderer has its own order (`SkinnedMeshRendererComponent`, the method that draws one mesh):

1. Compute the features (`RenderFeatureResolver.ResolveSkinned`), the effective shader (`EffectiveShaderResolver.Resolve` with the skinning mode, or `SkinningModeShaderResolver.ResolveUnlit` for a part marked unlit without a material of the component) and resolve it with `RenderShaderSelector.Resolve`.
2. Compute the coverage of the mesh (`SkinnedMaterialCoverage`), which may override the blend and depth states; the rasterizer comes from the double-sided flag of the mesh (`mesh.IsDoubleSided`), not from the coverage.
3. `RenderStateCache.Apply`, then `SamplerStates[1]` when the effect supports coverage.
4. If the selector did not choose the technique: a `lit-pbr` material forces `RiggedModelDrawPbr` (`RiggedModelDrawPbrDualQuaternion` in dual quaternion mode); a part marked unlit forces `RiggedModelDrawUnlit` (`RiggedModelDrawUnlitDualQuaternion`); the skinning effect itself gets `RiggedModelDraw` (`RiggedModelDrawDualQuaternion`); any other shader goes through `SelectTechnique` of the material.
5. `ShaderBindCache.BindGlobals`, then the PBR bind (`BindPbrMaterial`) or `Material.Bind` with the diffuse textures.
6. Alpha cutoff of the mesh, coverage parameters, `ReceiveShadows`, the tint values, then the bone palette (`Bones` or `BonesDualQuaternion`).
7. Set the buffers and, for each pass of the technique, `DrawIndexedPrimitives`.

A static mesh of a tinted [render group](../engine/render-groups.md) sets the `GroupTint` constant (colour, amount) of `UnlitTexture.fx`, `LitForward.fx` and `LitPbr.fx` around its draw, then puts it back to 0. A skinned mesh composes the tint of its group on the CPU with its own tint values and needs no other constant ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md)).

`RenderShaderSelector.Resolve` order: an empty shader id gives the fallback shader; then the variant library (the technique is then marked as chosen by the selector); then the wrappers registered by the renderer; then `ShaderManager.GetShader`; then the fallback.

In the editor, a save runs outside the frame: `GameEditor.OnEditorAssetSaved` reloads material assets; `ProcessPendingChanges` polls the two shader services each tick.

## Data flows

### Compile

```mermaid
sequenceDiagram
    participant R as Renderer
    participant RR as MaterialRuntimeResolver
    participant MC as MaterialCache
    participant AC as MaterialAuthoringAssetCache
    participant C as MaterialCompiler
    R->>RR: TryLoadRuntimeMaterial(id)
    RR->>MC: cached?
    alt hit
        MC-->>RR: runtime material
    else miss
        RR->>AC: authoring asset
        RR->>C: CompileBoth(asset)
        C-->>RR: CompiledMaterial, runtime, TextureHolds
        RR->>MC: store with holds
    end
    RR-->>R: material
```

`CompileBoth` resolves the property values (local, parents, defaults), acquires the textures through the `AssetContentManager`, resolves the render state (`MaterialRenderStateResolver.Resolve`), computes the features and the effective shader, and asks the registered factory for the runtime material. `ApplyCommonSettings` writes `material.Id = asset.Id`, which is what lets `StaticMeshRendererComponent.ResolveCompiledMaterial` find the compiled snapshot by the id of the runtime material.

### Shader and technique

1. `EffectiveShaderResolver.Resolve`: a non-empty `ShaderAssetId` wins; otherwise `UnlitTexture`, `LitPbr`, the reflective or plain `LitForward`, or the skinned id from `SkinningModeShaderResolver`. A part of a skinned model whose glTF material is marked unlit takes the id of `SkinningModeShaderResolver.ResolveUnlit`, unless the component gives a material ([ADR-0607](../decisions/0607-a-skinned-mesh-honours-the-unlit-material-of-its-file.md)).
2. `ShaderVariantLibrary.Get(key)`: `GetOrResolve` (cache; a key without a shader is not kept, so a repaired effect is found), `ResolveShader` (a variant asset, then `ShaderManager.GetShader(base)`; one warning for each key when none), `ApplyTechnique`. The two delegates are kept in fields and the selected technique name is remembered for each key with the effect it was chosen on, and chosen again when a reload replaced the effect (forgotten by `RegisterVariant`, `RegisterTechniqueAliases` and `InvalidateAll`), so a resolved variant allocates nothing.
3. `ApplyTechnique` builds a canonical name from the features (`CanonicalTechniqueFeatureMask`) and maps it through the alias table of the shader. Fallback order (`BuildTechniqueFallbackCandidates`): exact name, without `VertexColor`, then `Opaque_Textured` (or `Opaque` when the features carry no texture), then `Opaque`. The last steps drop `AlphaTest`, `Transparent` and `Skinned`: an `AlphaTest_Textured` draw on an effect that has no such technique is drawn with `Opaque_Textured`, with no warning (the warning is logged only when no candidate exists). See D20 in [the review](../audits/retrodoc-review-materials-and-shaders.md). Aliases exist only for built-in effects (`BuildLitForwardAliases`, `BuildLitPbrAliases`, `BuildUnlitTextureAliases`, and six builders for the skinned effects).
4. A material may override the choice: `LitDiffuseMaterial` (`LitForward_PixelLighting[_OneLight][_Texture][_NormalMap][_Reflection][_VertexColor]`, `OneLight` when the context has exactly one directional light and no point or spot light), `LitPbrMaterial` (`LitPbr[_NormalMap][_AlphaTest|_Transparent][_VertexColor]`, checked at load by `ValidateLitPbrTechniques`), `UnlitTextureMaterial`.

### Debug views

`DebugView.fx` (static vertices) and the `RiggedModelDebug*` techniques of `skinEffect.fx` (both skinning modes) draw the base colour, the world normal, the distance to the eye or an overdraw step in place of the material shader (ADR-0509). No renderer draws with them yet. The draw site writes every constant, the material ones included (`BaseColor`, `HasBaseColorTexture`, `AlphaCutoff`).

### Reload on save

```mermaid
sequenceDiagram
    participant E as GameEditor
    participant G as CasaEngineGame
    participant D as MaterialDependencyIndex
    participant M as MaterialCache
    E->>G: ReloadMaterialAsset(id, asset)
    G->>D: RefreshMaterialDependency, GetAffectedMaterialAssetIds
    loop each affected id
        G->>M: Invalidate(id)
    end
    G->>G: update or invalidate authoring cache
    G->>G: RefreshLoadedStaticModelMaterials (cached models, current and view worlds)
    G->>G: InvalidateAllViews
```

The index is rebuilt from the `AssetCatalog` plus a read of `parent_material_asset_id` in each file; a file that cannot be read yields no parent. The cached models and the static models of the current world and of the worlds of the views are refreshed; a sleeping world takes the later reloads when it comes back (`CasaEngineGame.RefreshMaterialsReloadedWhileAsleep`). Built-in shader sources: `EditorShaderSourceHotReloadService` watches `CasaEngine/Content/Shaders`, maps includes with `ShaderDependencyIndex`, compiles each affected root of `BuiltInShaderCatalog.RuntimeShaders` (14 entries) with `ShaderCompiler.Compile` on the game thread, and calls `CasaEngineGame.ReloadBuiltInShader`, which builds an `Effect` and hands a clone to the consumer (`TryReloadBuiltInShader`). The consumer disposes only what the engine made: `ShaderWrapper.ReplaceEffect` disposes the previous effect only when an earlier `ReplaceEffect` gave it, and the sky renderer, like the sprite and line renderers, works on its own clone, so the effects of the content manager stay alive. Project effects: `EditorProjectEffectService` compiles on `Task.Run`; `ProjectEffectSet.Apply` loads a copy, `AssetContentManager.Replace`, acquires it as last good, and disposes the previous handle. The flows with their scope limits are in [material-hot-reload-flow.md](../engine/material-hot-reload-flow.md).

## Memory and ownership

- **Textures** are counted handles. The owner of a handle is the `MaterialCache` entry that stores the `TextureHolds`. The convenience overloads `Compile` and `CompileRuntimeMaterial` hand the holds to nobody: every call takes new counts that are never released (D3, [review](../audits/retrodoc-review-materials-and-shaders.md)). `MaterialCache.Invalidate` releases the holds of an asset even if a renderer still draws the material it held (D16, question).
- **Effects**: the static and skinned mesh renderers and the pipeline dispose effects returned by `Game.Content.Load<Effect>`, which belong to the content manager (D5, major, extending the D30 of the sprites review).
- `AssetContentManager.Replace<T>` stores the new asset and does not dispose the old one; the caller (`ProjectEffectSet`) disposes the previous handle itself, and `ShaderManager` moves its own hold at its next use.
- `MaterialCache.Clear()` and `ShaderManager.Clear()`/`Dispose()` have no production caller: the caches live until the process ends. The only caller of `MaterialCache.Clear` is `CasaEngine.Tests/Rendering/MaterialCacheTests.cs:90`; the two production `ShaderManager` constructions are never followed by `Clear` or `Dispose`, so a renderer that runs `LoadContent` again keeps the handles of the previous manager (D18, [review](../audits/retrodoc-review-materials-and-shaders.md)).
- Per draw, `ShaderVariantLibrary` allocates two delegates and technique strings (D1), and `MaterialPropertyBlock` boxes its values (D17).

## Threading

Rendering, the material caches and the shader tables are used from the game thread; the classes read for this document take no lock around them. `EditorProjectEffectService` compiles on a `Task.Run` and hands the result to the game thread through its poll; the built-in shader compile in `EditorShaderSourceHotReloadService` runs on the game thread and blocks it for the time of `mgfxc` (D12, question). Both compile paths of the editor use `DesktopGL` (profile `OpenGL`): `EditorProjectEffectService` builds `ProjectEffectSet` without a platform, and `EditorShaderSourceHotReloadService` compiles the built-in shaders for `DesktopGL` whatever `Content.mgcb` says. Not verified in a running editor.

## Events

There is no event bus in this system. Notifications are direct calls: `GameEditor.OnEditorAssetSaved` for saved assets, polling in `ProcessPendingChanges` for the shader services, `FileSystemWatcher` inside `EditorShaderSourceHotReloadService` (changed paths are queued under a lock in a set and taken by the poll).

## Serialization

`.material` JSON is described in the [guide](../engine/materials-and-shaders.md#the-material-file). Technical points:

- `MaterialAssetJsonSerializer.Load` requires `definition_id` and throws on an unknown key or state name; a property key may be written under a legacy alias that `MaterialPropertyDefinition` lists.
- `MaterialValueJsonWriter` (`CasaEngine.EditorServices`) encodes by property type and `MaterialValueJsonSerializer` reads; the typed form `{ "type", "value" }` is used for instance overrides (`MaterialInstanceDataJsonWriter`, read by `MaterialInstanceDataJsonSerializer`).
- A `StaticModelComponent` has `material_slot_overrides`, read by `MaterialSlotOverrideJsonSerializer` and written by `MaterialSlotOverrideJsonWriter` (`CasaEngine.EditorServices`); the older layout with `property_overrides` directly on the node is still read.
- The compiled effect cache `.cache/effects/<path>.cfx` is not an asset format: magic `CFX1`, version 1, profile as `uint16`, then the SHA-256 of the sources.
- A previous `type`-based material format is still handled by `EditorAssetJsonSerializer` and the runtime `.Load` methods but not by the current loader (D7).

## Asset pipeline

| Asset | Loader | Notes |
|---|---|---|
| `.material` | `MaterialAssetLoader` | Reads a `MaterialAsset`; failure: log and null. |
| `.mgfxc`, `.fx` | `EffectLoader` | A `.fx` is read through its derived `.cfx` (`CompiledEffectCacheFile`). |
| Textures | the texture loaders | Acquired during compile; cube textures through `ResolveTextureCubeResource`. |
| Built-in effects | `Game.Content.Load<Effect>` | Built by `CasaEngine/Content/Content.mgcb` (19 `.fx` entries, `/platform:Windows`, `/profile:Reach`). |

`ShaderCompiler.Compile(sourceFile, defines, TargetPlatform, debugMode)` runs `mgfxc.dll` through `dotnet`, with the profile `DirectX_11` for `Windows` and `OpenGL` for `DesktopGL`, reads the lines that start with `Dependency: ` and throws `InvalidOperationException` when the tool fails. The built-in hot reload compiles for `DesktopGL`, the framework the editor and `CasaEngine` reference. Not verified: a reload in a running editor (manual check missing). Details of the `.cfx` file: [project-effect-cache.md](../engine/project-effect-cache.md). The inventory of the effect files: [effect-file-inventory.md](../engine/effect-file-inventory.md).

## Errors

- A read error on a `.material` is logged by `MaterialAssetLoader` and gives a missing material. One invalid property fails the whole asset (D8).
- `MaterialRuntimeResolver.TryLoadRuntimeMaterial` logs the exception and returns false.
- `MaterialCompiler` throws on a missing required value, a value of the wrong type, an unsupported definition. A parent or a texture that cannot be loaded gives null and one warning per material and missing asset, kept in the compiler instance (`ReportMissingReference`, D4). `MaterialDependencyIndex` and `MaterialAssetInspectorPanel.TryLoadMaterialAsset` warn with the file and the cause when a `.material` cannot be read.
- A shader id absent from the catalog is looked up and logged at every draw (D2, major). A missing technique logs a warning at every draw.
- Compile errors of an effect throw `InvalidOperationException("Compile shader ...")` and are reported by the editor service. The temporary file of the compile is deleted only on the normal path, stdout and stderr are decoded as ASCII (a non-ASCII path in a `Dependency:` line is corrupted), and `ProjectEffectCache.Compile` catches only `InvalidOperationException` (D11).
- `EffectLoader` fails with `InvalidOperationException` when the derived file is absent or stale; the runtime does not try to compile.

## Project material types

A `.matdef` file declares a type without code (ADR-0658, [material-definitions.md](../engine/material-definitions.md)). `MaterialDefinitionRegistry` reads it on demand into a `MaterialDefinition` whose `Project` is set; these types are not indexed by runtime class and are cleared with the asset catalog. The compiler builds a `ParameterMaterial` for all of them, without a registered factory, and the override mapper writes their non-texture values generically. Their surface mode wins in `MaterialRenderStateResolver`. Their values are tolerant at load (ignored with a warning) where built-in types stay strict.

## Material graphs

The translation of a `.materialgraph` file is editor code (`CasaEngine.EditorServices/MaterialGraphs/`, ADR-0659): the runtime sees only its results, a `.fx` and a `.matdef` file. `MaterialGraphValidation` orders the nodes that reach the surface, `MaterialGraphTranslator` writes one variable per node, and `MaterialSurfaceTemplate` puts that code in `UnlitStaticMesh.fxtemplate`. `MaterialGraphBuild` compiles the result (`CasaEngine.EditorServices` references `CasaEngine.Shaders` for that) and `MaterialGraphFiles` writes the three files. Two graphs must never write the same generated files: the Content Browser clears the ids of a copied graph, and `MaterialGraphFiles` refuses the ids another graph of the project names. Raise `MaterialSurfaceTemplate.Version` when a change of the template should regenerate the effects of projects. Keep the output deterministic (order by id, invariant culture, `\n`), copy no free text of a graph outside a comment, and keep the lines of each node under their `[nK]` marker: `NodeAtLine` reads them back. The expected output is in `CasaEngine.Tests/EditorServices/MaterialGraphs/Golden/`. The file format and the nodes: [material-graphs.md](../engine/material-graphs.md).

## Extension points

- A new material type: a `MaterialDefinition`, a subclass of `MaterialBase`, a factory and, if per-instance values are wanted, an override mapper, registered together by `MaterialDefinitionRegistry.Register`. The compiler needs a runtime factory for the id or it throws.
- A new built-in effect: a `.fx` in `Content/Shaders`, an entry in `Content.mgcb`, content name and id in `BuiltInShaderCatalog`, an alias builder in `ShaderVariantLibrary` if the techniques do not use canonical names, and registration in the renderer's `LoadContent`. Naming: [shader-naming-convention.md](../engine/shader-naming-convention.md).
- A project effect: a catalogued `.fx`, referenced by `shader_asset_id`. Its techniques must be named with the canonical names, as no alias map is registered for it.
- A mapped override key: add it to the mapper of the definition; keys that can change the technique or the queue stay out of the block.

## Performance constraints

- `RenderPass.DrawItem`, `RenderShaderSelector.Resolve` and `ShaderVariantLibrary.Get` run per draw item: no allocation, no formatted string, no new delegate. The current code breaks that rule (D1); a change must not add to it.
- `RenderFeatureResolver` reads the vertex declaration per draw for a mesh whose flag is false (D15).
- `RenderStateCache` sets one sampler state (slot 0); materials needing another sampler on another slot do it in their `Bind`. Around the draw of a material with its own effect it saves and restores sixteen slots, in a preallocated array.
- Compile and texture acquisition happen once per asset id, on first use; moving them off the draw path is the reason for `MaterialCache`.
- `LitPbr.fx` uses 15 sampler slots (t0 to t14).
- Not measured: cost of a draw item, cost of the variant resolution.

## Patterns in use

- **Definition plus factory registry**: a data schema and a runtime class are bound by id; the compiler works on any registered definition.
- **Authoring asset and compiled snapshot**: the `MaterialAsset` is mutable and edited; the `CompiledMaterial` is immutable and is what the renderer reads.
- **Cache with explicit invalidation**: no timers; every change goes through `Invalidate` or `Recompile`.
- **Canonical technique names with aliases**: the renderer thinks in features, the effect in its own names. The names are hardcoded in several places (X4 of the review): the library, `LitPbrMaterial`, `LitDiffuseMaterial` and `ValidateLitPbrTechniques`; the tests repeat them.
- **Last good**: a project effect that fails to compile keeps the previous one.
- Duplicates the review lists: two dependency trackers (X3), two registries (X7), the other items X1 to X7 and C1 to C2 in [the review](../audits/retrodoc-review-materials-and-shaders.md).

## Related ADRs

- [ADR-0010](../decisions/0010-shader-naming-convention.md): shader naming convention.
- [ADR-0012](../decisions/0012-materials-shaders-sources-of-truth.md): materials and shaders sources of truth.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles, `Replace`, categories.
- [ADR-0100](../decisions/0100-a-lit-diffuse-material-may-carry-a-detail-texture.md): detail texture of `lit-diffuse`.
- [ADR-0109](../decisions/0109-lit-pbr-is-a-built-in-material-definition-that-names-its-own-technique.md): `lit-pbr` built-in definition.
- [ADR-0111](../decisions/0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md): a skinned mesh with a `lit-pbr` material.
- [ADR-0125](../decisions/0125-the-static-mesh-draw-order-is-fully-deterministic.md): deterministic draw order.
- [ADR-0157](../decisions/0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md): skinned vertex colour.
- [ADR-0297](../decisions/0297-a-project-effect-is-catalogued-as-its-source-and-loaded-from-a-derived-cache.md): project effect and derived cache.
- [ADR-0299](../decisions/0299-a-static-model-keeps-the-vertex-colours-and-embedded-images-of-its-gltf-source.md): static model keeps vertex colours.
- [ADR-0509](../decisions/0509-debug-views-draw-with-a-replacement-shader.md): debug views by replacement shader.
- Guides: [engine](../engine/materials-and-shaders.md), [editor](../editor/materials-and-shaders-editor.md), [tutorial](../tutorials/materials.md).
- Review of the system, with the defects D1 to D20: [retrodoc-review-materials-and-shaders.md](../audits/retrodoc-review-materials-and-shaders.md). Defects not named above: D9 (the inspector edits definition properties only), D10 (unlit fallback to `LitForward` techniques, vertex colours ignored), D13 (`material.get` is registered read-only but opens a panel), D14 (`DebugSolidColor.fx` does not decode colour).
