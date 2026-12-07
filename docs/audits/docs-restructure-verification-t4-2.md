# Documentation restructure: verification against the code, t4-2

Verified against `5dce7cc7`. All 14 documents of the section were processed; none is left unfinished.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| materials-workflow.md | Implemented | most pipeline claims | 5 | 0 | 0 |
| materials-sources-of-truth.md | Implemented | type map | 6 | 0 | 0 |
| material-hot-reload-flow.md | Implemented | material path | 4 | 0 | 0 |
| shader-naming-convention.md | Implemented | categories | 3 | 0 | 0 |
| effect-file-inventory.md | Implemented | techniques, includes | 8 | 0 | 0 |
| light-component.md | Implemented | authoring, flags | 5 | 0 | 0 |
| environment-system-v1.md | Implemented | resolver, binder | rewritten sections | 0 | 0 |
| lit-ambient-and-ambient-source.md | Implemented | formula, source | 2 | 0 | 0 |
| lit-detail-texture.md | Implemented | formula, keys | 1 | 0 | 0 |
| shadow-settings.md | Implemented | keys, defaults, math | 3 | 0 | 0 |
| texture-mipmaps.md | Implemented | all | 0 | 0 | 0 |
| color-pipeline.md | Implemented | settings, order, decode map | 0 | 0 | 2 (timings) |
| pbr-rendering.md | Implemented | keys, IBL constants | 4 | 0 | 2 (timings, test host) |
| render-stats-demo-workflow.md | Implemented | demos, overlay | 3 | 0 | 0 |

No design-notes file was created: nothing described in these documents is absent from the code (the "limits" that listed planned work were stale and are corrected below).

## materials-workflow.md

- Corrected: demo check "key `L` varies the light count from 1 to the forward cap" -> key `T` (action `Material.Tint`) cycles the sphere tints; `MaterialDemo` has no light-count control (`CasaEngine.Demos/Demos/MaterialDemo.cs`, `demos-input.buttonsMapping`).
- Corrected: per-instance overrides list gained `unlit-texture` conditions (`CanApplyUnlitAlphaOverride`), the `lit-pbr` overrides and the per-definition registration (`MaterialInstancePropertyBlockMapper.RegisterOverrideMapper`).
- Corrected: "extensible toward a finer culling strategy later" removed (future claim, no code).
- Corrected: "Legacy retire" wording turned into present state; `BasicEffect` has no reference in the engine, editor or demos code.
- History removed: "Etat final", "maintenant", "ne ... plus" narrative wording.

## materials-sources-of-truth.md

- Corrected: "Static registry; not extensible yet" -> `MaterialDefinitionRegistry.Register(...)` exists (optional runtime factory and override mapper).
- Corrected: lookup "by id/runtime/legacy type" -> by id or runtime type (`TryGetById`, `TryGetByRuntimeType`).
- Corrected: `CompiledMaterial.ShaderContentName` does not exist -> `CompiledMaterial.EffectiveShader` (`EffectiveShaderReference`).
- Corrected: `CompiledMaterial.Textures` "partial for reflection" -> Texture2D map with a null entry for the cube; the cube is in `TextureBindings` (kind `TextureCube`), only for `LitDiffuseMaterial` (`MaterialCompiler.BuildCompiledTextureBindings`).
- Corrected: draw-list sentence: `StaticMeshRendererComponent.ResolveCompiledMaterial` looks the compiled material up in `MaterialCache` (null when none).
- Corrected: `MaterialBase.GetFeatures()` documented as a compatibility wrapper (code comment in `MaterialBase`).
- History removed: "since 2026-09", "Status check on 2026-09-06".

## material-hot-reload-flow.md

- Corrected: "Current gap: shader source refresh ... no hot reload path" -> exists: `EditorShaderSourceHotReloadService` (watcher on `CasaEngine/Content/Shaders`, `ShaderDependencyIndex`, `ShaderCompiler.Compile`, `CasaEngineGame.ReloadBuiltInShader`); section rewritten, with the scope limit (`BuiltInShaderCatalog.RuntimeShaders`).
- Corrected: `MaterialInspectorPanel` -> `EditorAssetSaveSource.MaterialInspectorPanel` / `MaterialAssetInspectorPanel`.
- Corrected: `OnEditorAssetSaved` is not a `.material`-only filter; it first routes sprite, particle and audio mixer saves.
- Corrected: metrics are logged by `CasaEngineGame` (`Logs`) and `GameEditor` (`EditorDiagnosticsBuffer`).

## shader-naming-convention.md

- Corrected: "Applied decisions" (history) -> "Current state" listing the names of `Content.mgcb`; `skinEffect.fx` noted as the lower-case exception; legacy row states that `axisComponent.fx` / `simple.fx` are not in `CasaEngine/Content/Content.mgcb`.
- History removed: renamed / removed / introduced narrative.

## effect-file-inventory.md

- Corrected: `LitPbr.fx` "drawn by no material until the `lit-pbr` material of phase 4" -> drawn by `lit-pbr`; "9 textures" -> 15 texture slots (`LitPbr.fx` lines 75-89).
- Corrected: missing effects added: `ShadowDepth.fx`, `SkyCubemap.fx`, `LegacySkyCube.fx` (no C# consumer), `PsxQuad.fx` (`SpriteRendererComponent.PsxQuadContentName`).
- Corrected: `IblConvolution.fx` techniques `Irradiance`, `PrefilterGgx`, `SampleCubeLevel`.
- Corrected: `TexturedPrimitive.fx` consumers add `ParticleRendererComponent`; debug consumers renamed (`GridComponent`, `AxisComponent`, `TransformGizmoComponent`, light and particle wire overlay renderers).
- Corrected: `Macros.fxh` include list extended (`SkyCubemap`, `LegacySkyCube`, `IblConvolution`, `SceneDepth`, `ShadowDepth`).
- Corrected: "`skinEffect.fx` is still isolated from the main material/shader policy" -> it goes through `ShaderManager`, `ShaderVariantLibrary` aliases and `EffectiveShaderResolver` (`SkinnedMeshRendererComponent.MountShaders`).
- Corrected: note on which effects are outside `BuiltInShaderCatalog.RuntimeShaders`.
- History removed: "now", "is now the shared replacement", "no longer have ... have been removed".

## light-component.md

- Corrected: "point and spot shadows to do" -> `CastShadows` is carried by `PointLight` / `SpotLight` but `ShadowPass` renders only the first shadow-casting directional light (`FindShadowCastingDirectionalLightIndex`).
- Corrected: world panel listing -> `EntityDetailsPanel` section "Directional Shadows (V1)" (more rows than five).
- Corrected: defaults and clamps added (`Range` 10, cones 20 and 35, outer cone bounded to 89, intensity 0 or range 0 not added); JSON keys listed (`LightComponent.Load`).
- Corrected: V1 wording; transparent-queue casters skipped (`ShadowPass`).
- Removed: an empty "Smoke shadows visible :" heading.

## environment-system-v1.md

- Corrected (sections rewritten): the "out of scope in V1" list (no HDR panorama, no probes, no procedural sky, no atmosphere, no IBL) is contradicted by `EnvironmentType` (`PanoramaHdr`, `Procedural`, `PhysicalAtmosphere`), `PanoramaEnvironmentGenerator`, `ReflectionProbe` / `World.ReflectionProbes`, `IblCubeGenerator`; the `ENV-022..026` tasks are marked done in `docs/tasks/sky-environment-implementation-plan.md`. The document now lists the serialized keys (`WorldEnvironmentSettings.Save`) and the remaining `lit-diffuse` limits (`Lighting.fxh`).
- Corrected: fallback "legacy" described precisely (`LegacyClearColor`, `LegacyAmbientColor`); previews list extended (model, particle, clip, entity previews use `PreviewEnvironmentFactory.CreateNeutralPreview`).
- Corrected: demo title `Environment showcase` and actions `Environment.Background/Cubemap/Lighting` (keys B, E, L in `demos-input.buttonsMapping`).
- History removed: reference to `editor-material-preview-smoke.txt` (a 2026-04-05 diagnostic capture), "Since V1" section merged into the limits section, "maintenant".

## lit-ambient-and-ambient-source.md

- Corrected: `UseFlatAmbientSource` is also declared in `LitPbr.fx`.
- History removed: "Before ADR-0098 the ambient term was multiplied twice" paragraph (reduced to the current rule), "existing worlds keep their exact format".

## lit-detail-texture.md

- Corrected: "an asset that has neither loads exactly as before" -> defaults; pointer to the `lit-pbr` detail keys (`BuiltInMaterialDefinitions` line 275).

## shadow-settings.md

- Corrected: editor section is "Directional Shadows (V1)" in `EntityDetailsPanel`, which has rows for mode, colour, filter, fade and depth range; only the perspective settings have none.
- Corrected: always-written keys listed (`enabled`, `resolution`, `depth_bias`, `normal_bias`, `max_distance`) next to the optional ones (`ShadowSettings.Save`).
- History removed: "checked on the demo images byte for byte" (twice), "former 4-tap", "earlier versions".

## texture-mipmaps.md

- Confirmed: `MipmapChain` members, `Texture.GenerateMipmaps`, `generate_mipmaps` read in `Texture.Load` and written only when true (`EditorAssetJsonSerializer`), `InvalidOperationException`, demo check variable.
- History removed: "nothing changes for a project that does not set it", "loads as before".

## color-pipeline.md

- Confirmed: every default and key of `ColorPipelineSettings` (modes, tonemapper, exposure, bloom, SSAO, brightness, contrast, offset), the editor rows (no row for the three image settings), `RenderHdrView` order, decode map (`ColorSpace.Decode` callers), demo variables, open points.
- History removed: "bit-identical to an engine without the colour pipeline", "so existing worlds keep their format".
- Unverified: the `+0.12 ms / +5 %` `Legacy` cost and the FXAA / SSAO / clear-coat timings; they are one-off measurements and no code settles them (marked in the document).

## pbr-rendering.md

- Corrected: open finding "a compiled material with a normal texture on a mesh without tangents is not caught" -> `RenderFeatureResolver.ResolveForMesh` applies `AdjustToMesh` to `CompiledMaterial.Features` too, so it is caught (`RenderFeatureResolver.cs` lines 85-88). Removed.
- Corrected: "a reloaded `color_pipeline` writes all its fields as soon as one differs" -> only `brightness`, `contrast`, `color_offset` are conditional (`ColorPipelineSettings.Save`); the sentence now covers only the JSON `null` case.
- Removed: the finding about ADR renumbering remarks (not a statement about code), the `LitPbr.xnb` size "before the coat" (history; the built file is 2 067 323 bytes today).
- Confirmed: the 18 keys and defaults, the six per-instance overrides, IBL sizes (32, 512 x 1536, 64 x 64), sampler budget, `feature/skinned-pbr` branch exists, glTF import through the API only.
- Unverified: all timings of the Cost section; the test-host abort/hang report (open point O14).
- History removed: "as before" wordings, "only imports made after this rule are affected", "existing conversions are not migrated".

## render-stats-demo-workflow.md

- Corrected: overlay lines listed with their `RenderStats` fields and the `Cam:` line; reset by `RenderPipeline` via `RenderStats.Reset`; `Draws` / `Tex` descriptions (`DrawCalls` counted in passes, `TextureBinds` also by the particle renderer); the instanced-path claim removed (not settled by the code read).
- Confirmed: demo titles, window title, `ViewManagerSandbox` keys (Tab, Back, F5, F6..F9, Space).

## Decisions without ADR

None found. Passages removed were behavioural history (renames, "before / after", measurements) and the stale "limits" lists; the decisions they mention (ADR-0098..0101, 0102, 0105..0117, 0124..0127, 0154..0157, 0163, 0164, 0010, 0012) are recorded in `docs/decisions`. The per-definition override-mapper registration (`MaterialInstancePropertyBlockMapper.RegisterOverrideMapper`, `MaterialDefinitionRegistry.Register`) is documented as current behaviour; I did not search the ADRs for a dedicated decision on it.

## Index lines

- [materials-workflow.md](../engine/materials-workflow.md) — How a .material asset becomes a drawn material: compilation, render state, shader resolution, overrides, hot reload and the MaterialDemo check.
- [materials-sources-of-truth.md](../engine/materials-sources-of-truth.md) — Which type is the authoritative source for each piece of material and shader information, and the overlaps that remain.
- [material-hot-reload-flow.md](../engine/material-hot-reload-flow.md) — Path of a saved .material to the refreshed runtime views, the isolated preview, and the separate shader source hot reload.
- [shader-naming-convention.md](../engine/shader-naming-convention.md) — Naming rules for engine shaders and includes, and the names used by the shipping content list.
- [effect-file-inventory.md](../engine/effect-file-inventory.md) — Inventory of the engine .fx effects and .fxh includes: consumers, role, techniques and refactor risk.
- [light-component.md](../engine/light-component.md) — LightComponent authoring (directional, point, spot), shadow flags and the single directional shadow map.
- [environment-system-v1.md](../engine/environment-system-v1.md) — Per-world environment settings, per-view resolution and override, shader bindings, editor authoring and the showcase demo.
- [lit-ambient-and-ambient-source.md](../engine/lit-ambient-and-ambient-source.md) — Ambient term of the lit diffuse formula and the world-wide AmbientSource switch (Auto or Flat).
- [lit-detail-texture.md](../engine/lit-detail-texture.md) — Optional tiled detail texture of LitDiffuseMaterial: formula, keys, limits and demo measurement.
- [shadow-settings.md](../engine/shadow-settings.md) — ShadowSettings keys, defaults and effects of the directional shadow map, and how the lit shaders apply it.
- [texture-mipmaps.md](../engine/texture-mipmaps.md) — CPU mipmap chain built by Texture2DLoader and the generate_mipmaps field of a .texture asset.
- [color-pipeline.md](../engine/color-pipeline.md) — Per-world Legacy or LinearHdr colour pipeline: settings, frame order, tonemapping, bloom, FXAA, SSAO, decoding rules and limits.
- [pbr-rendering.md](../engine/pbr-rendering.md) — The lit-pbr material, IBL, reflection probes, skinned PBR, transparency, glTF import and limits.
- [render-stats-demo-workflow.md](../engine/render-stats-demo-workflow.md) — Manual checklist validating per-view RenderStats in DebugOverlay with SplitScreenDemo and ViewManagerSandbox.
