# Material Hot Reload Flow

> **Status:** Implemented
> **Verified against:** `b254d97dd`; the texture holds of the material preview against `0db646e96` with the change that releases them; the platform and the ownership of the built-in shader reload against `25a917204` with the change that fixes them (not seen in the running editor); the errors in the Logs tab against `d40b934eb` with the change that fixes their review findings, include cycles included (tests, not seen in the running editor); the compiler and the positions it writes against `d545fb0b0` with the change that makes them; the reload of the cached models, the view worlds and the sleeping worlds against `de27566ca` + the change that adds it (tests, not tried in the editor); the reload of the `.matdef` files against `4526ea663` with the change that adds it (tests, not tried in the editor)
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
10. The cached `StaticModel` assets already initialised are refreshed, then every `StaticModelComponent` of the current world and of the worlds of the views is asked to `RefreshResolvedMaterialsDetailed(...)` for the affected material set. A sleeping world does the same when it comes back (`GameManager.RestoreWorld`, `ResumeWorld`), for the materials reloaded since it went to sleep.
11. `StaticModelComponent` and `StaticModel` recompute resolved slot materials and property-block overrides only where needed.
12. All render views are invalidated through `InvalidateAllViews()` so the next frame redraws with the refreshed runtime materials.
13. `MaterialHotReloadMetrics` are emitted to `Logs` (`[MaterialHotReload]`, by `CasaEngineGame`) and to the editor diagnostics buffer (`EditorDiagnosticsBuffer`, by `GameEditor`).

## A project material type changes

A `.matdef` file ([material-definitions.md](material-definitions.md)) is not saved through the editor: `EditorProjectEffectService` watches it with the effect sources.

1. A catalogued `.matdef` that changes on disk, or that is added to the catalog (`EditorAssetCatalogService.AssetAdded`), is handed to `GameEditor` at the next editor frame.
2. `MaterialDefinitionRegistry.ReloadProjectDefinition` reads the file. When it cannot, the error goes to the diagnostics and the **Logs** tab, the last valid type stays, and the steps below are skipped.
3. The Inspector rows of the type are dropped (`MaterialDefinitionEditorRegistry.Forget`).
4. `CasaEngineGame.ReloadMaterialDefinition` takes the materials of the type and those that inherit from them (`MaterialDependencyIndex.GetMaterialAssetIdsOfDefinition`), drops their runtime and authoring cache entries, refreshes the static models and invalidates the views.
5. An open Inspector of one of these materials is read again from disk. With unsaved changes it keeps its copy and rebuilds its rows; the values the new type does not take are dropped, and then its undo history is cleared.

## Preview path in the editor

- `MaterialPreviewViewport` is isolated from the main runtime hot reload loop.
- The preview owns a `MaterialCache` of its own and recompiles the currently edited `MaterialAsset` with `RecompileRuntimeMaterial(...)`, which gives back the texture holds of the previous compile; closing the preview gives back the rest.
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
2. `ShaderDependencyIndex` (`CasaEngine.Shaders`) maps a changed include to the root shaders of `BuiltInShaderCatalog.RuntimeShaders` that depend on it. It reduces `.` and `..` in the paths, so a cycle of includes across folders ends.
3. Each affected root is compiled with `ShaderCompiler.Compile` (wrapper of the `mgfxc` of `CasaEngine.Shaders/mgfxc/`, of the version of MonoGame, [ADR-0522](../decisions/0522-the-embedded-shader-compiler-is-mgfxc-3-8-5-1.md); platform `DesktopGL`, that of the editor). On a compiler error or empty bytecode, a warning goes to the editor diagnostics and the loaded effect is kept.

4. `CasaEngineGame.ReloadBuiltInShader(contentName, byteCode)` builds an `Effect` and hands a clone to the consumer of that content name (mesh renderer, skinned mesh renderer, sprite renderer, render pipeline post-process effects, 3D line renderer), then invalidates all views if at least one consumer accepted it.

**Errors in the Logs tab.** For a built-in shader and for a project effect alike, a failed compilation writes one error in the **Logs** tab with the file, the line and the message (`mgfxc` writes the position as `(line,column)` or `(line,column,line,column)`), and says that the last valid shader stays displayed, or that none is available (a project effect that did not load since the project was opened, even when an earlier session had compiled it). It is written once per save and per message, not once per compilation or per draw. A source that compiles and is loaded again writes one information line; one that compiles but is refused at load does not. The full compiler output stays in the editor diagnostics (`ShaderCompileLog`, `CasaEngine.Editor/Runtime/`).

A project's own effects catalogued as `.fx` source (ADR-0297) follow a third path: `EditorProjectEffectService` (`CasaEngine.Editor/Runtime/`, also created in `PresentLoadedProject` and polled each frame) compiles them into the project's `.cache/effects/`, watches the project's `.fx` and `.fxh` files, follows the effects added to or removed from the catalog, and swaps the shared `Effect` through `AssetContentManager.Replace<Effect>` while holding the last good instance. See [project-effect-cache.md](project-effect-cache.md).

Scope limit: only the shaders of `BuiltInShaderCatalog.RuntimeShaders` are watched and reloaded, and `ReloadBuiltInShader` has consumers only for the content names listed in its `switch`. `TexturedPrimitive.fx`, `DebugSolidColor.fx`, `LegacySkyCube.fx`, `PsxQuad.fx` and `ScreenTexelSprite.fx` are not in that list. Plan of this feature: `docs/tasks/shader-source-hot-reload-tasks.md`.

## Known limits

Defects of the code as it stands, from [the review of the system](../audits/retrodoc-review-materials-and-shaders.md):

- **D6 (question).** A project effect replaced through `AssetContentManager.Replace` does not reach a `ShaderWrapper` that `ShaderManager` already holds for the same id, so a material that names it keeps the old effect until its manager is recreated.
- **D12 (question).** The built-in shader compile runs on the game thread, from `ProcessPendingChanges`: the editor waits for `mgfxc` to finish.
- **D16 (question).** `MaterialCache.Invalidate` releases the texture holds of a material even if a draw still uses the runtime material it built.
- The built-in shaders are compiled for `DesktopGL`, the platform of the editor, whatever `Content.mgcb` says. A reload disposes only what the engine made: the effect a `ShaderWrapper` received from an earlier reload and the own clones of the sky, sprite and line renderers, never an effect of the content manager. The reload was not seen in a running editor.
