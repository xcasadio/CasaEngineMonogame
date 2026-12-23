# Material Hot Reload Flow

> **Status:** Implemented
> **Verified against:** `b254d97dd`
> **Verification:** code, build, tests, manual check missing
> **Summary:** End-to-end path of a saved `.material` from the editor save event to the refreshed runtime views, the isolated preview path, and the separate shader source (`.fx` / `.fxh`) hot reload.
> **Code:** `CasaEngine.Editor/GameEditor.cs`, `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs`, `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs`

Current end-to-end hot reload path for material authoring changes.

## Runtime hot reload path

1. A `.material` file is saved through `EditorAssetWriterService`.
2. `EditorAssetWriterService.AssetSaved` publishes `EditorAssetSavedEventArgs` with relative path, full path, asset id, and save source.
3. `CasaEngine.Editor.GameEditor.OnEditorAssetSaved(...)` routes sprite, particle and audio mixer saves to their own handlers and ignores every other extension except `.material`.
4. The editor tries to recover the saved `MaterialAsset` instance directly when the save source is `EditorAssetSaveSource.MaterialInspectorPanel` (the panel is `MaterialAssetInspectorPanel`).
5. Matching material inspector panels are refreshed from disk when the save did not originate from that panel itself.
6. `GameEditor` resolves the material asset id and forwards the reload request to `_editorRuntime.ReloadMaterialAsset(...)`.
7. `CasaEngineGame.ReloadMaterialAsset(...)` refreshes the dependency graph through `MaterialDependencyIndex` and collects all affected material ids.
8. Each affected material id invalidates the runtime `MaterialCache` entry.
9. The authoring cache is updated in place when the saved `MaterialAsset` instance is already available; otherwise `MaterialAuthoringAssetCache` is invalidated for the root asset.
10. Every `StaticModelComponent` of the current world is asked to `RefreshResolvedMaterialsDetailed(...)` for the affected material set.
11. `StaticModelComponent` and `StaticModel` recompute resolved slot materials and property-block overrides only where needed.
12. All render views are invalidated through `InvalidateAllViews()` so the next frame redraws with the refreshed runtime materials.
13. `MaterialHotReloadMetrics` are emitted to `Logs` (`[MaterialHotReload]`, by `CasaEngineGame`) and to the editor diagnostics buffer (`EditorDiagnosticsBuffer`, by `GameEditor`).

## Preview path in the editor

- `MaterialPreviewViewport` is isolated from the main runtime hot reload loop.
- The preview owns a local `MaterialCompiler` instance and recompiles the currently edited `MaterialAsset` directly with `CompileRuntimeMaterial(...)`.
- After compilation, the preview reapplies the runtime material to its preview meshes and invalidates only the preview render view.
- Practical consequence: preview feedback is immediate even before the saved asset propagates through the runtime caches.

## Key integration points

| Stage | Main code |
| --- | --- |
| Save event emission | `CasaEngine.EditorServices/EditorAssetWriterService.cs` |
| Editor event handling | `CasaEngine.Editor/GameEditor.cs` |
| Runtime cache invalidation | `CasaEngine/Framework/Application/CasaEngineGame.cs` |
| Static model refresh | `CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs` |
| Preview recompilation | `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs` |

## Invariants not to break

- Saving one material must invalidate all dependent child materials through `MaterialDependencyIndex`.
- Runtime refresh must touch both the runtime material cache and the authoring material cache when appropriate.
- Loaded static models must recalculate slot overrides without requiring a project reload.
- Render views must be invalidated after refresh so the new material state is visible without manual intervention.
- The editor preview must stay isolated: it should not depend on the runtime cache invalidation path to show the newly edited values.

## Shader source refresh

Shader sources have their own path, separate from the material one:

1. `EditorShaderSourceHotReloadService` (created in `GameEditor.PresentLoadedProject`, polled each editor frame through `ProcessPendingChanges()`) watches `CasaEngine/Content/Shaders` with a `FileSystemWatcher` and queues `.fx` and `.fxh` changes. It is disabled, with a diagnostics line, when `CasaEngine/Content` cannot be found from the executable folder upwards.
2. `ShaderDependencyIndex` (`CasaEngine.Shaders`) maps a changed include to the root shaders of `BuiltInShaderCatalog.RuntimeShaders` that depend on it.
3. Each affected root is compiled with `ShaderCompiler.Compile` (`mgfxc` wrapper, platform read from `Content.mgcb`). On a compiler error or empty bytecode, a warning is logged and the loaded effect is kept.
4. `CasaEngineGame.ReloadBuiltInShader(contentName, byteCode)` builds an `Effect` and hands a clone to the consumer of that content name (mesh renderer, skinned mesh renderer, sprite renderer, render pipeline post-process effects, 3D line renderer), then invalidates all views if at least one consumer accepted it.

A project's own effects catalogued as `.fx` source (ADR-0297) follow a third path: `EditorProjectEffectService` (`CasaEngine.Editor/Runtime/`, also created in `PresentLoadedProject` and polled each frame) compiles them into the project's `.cache/effects/`, watches the project's `.fx` and `.fxh` files, and swaps the shared `Effect` through `AssetContentManager.Replace<Effect>` while holding the last good instance. See [project-effect-cache.md](project-effect-cache.md).

Scope limit: only the shaders of `BuiltInShaderCatalog.RuntimeShaders` are watched and reloaded, and `ReloadBuiltInShader` has consumers only for the content names listed in its `switch`. `TexturedPrimitive.fx`, `DebugSolidColor.fx`, `LegacySkyCube.fx`, `PsxQuad.fx` and `ScreenTexelSprite.fx` are not in that list. Plan of this feature: `docs/tasks/shader-source-hot-reload-tasks.md`.

## Known limits

Defects of the code as it stands, from [the review of the system](../audits/retrodoc-review-materials-and-shaders.md):

- **D3.** The editor preview recompiles with `MaterialCompiler.CompileRuntimeMaterial`, which discards the texture holds: each preview compile takes counted texture handles that nothing releases.
- **D6 (question).** A project effect replaced through `AssetContentManager.Replace` does not reach a `ShaderWrapper` that `ShaderManager` already holds for the same id, so a material that names it keeps the old effect until its manager is recreated.
- **D12 (question).** The built-in shader compile runs on the game thread, from `ProcessPendingChanges`: the editor waits for `mgfxc` to finish.
- **D16 (question).** `MaterialCache.Invalidate` releases the texture holds of a material even if a draw still uses the runtime material it built.
- **D19 (question), partly not verified.** The built-in shader compile takes its platform from `/platform:Windows` in `Content.mgcb` (`EditorShaderSourceHotReloadService.ResolveTargetPlatform`), so `ShaderCompiler.Compile` runs `mgfxc` with `/Profile:DirectX_11` and `CasaEngineGame.ReloadBuiltInShader` builds `new Effect(GraphicsDevice, bytecode)`, while the editor references `MonoGame.Framework.DesktopGL`; the project effects take `DesktopGL` (profile `OpenGL`) from `ProjectEffectSet` and `EffectLoader` requires `DesktopGLProfile` (D19, [review](../audits/retrodoc-review-materials-and-shaders.md)). Not verified: whether MonoGame DesktopGL accepts that DirectX_11 bytecode; if it refuses, the exception is caught and the editor logs `Shader hot reload failed` (manual check missing).
