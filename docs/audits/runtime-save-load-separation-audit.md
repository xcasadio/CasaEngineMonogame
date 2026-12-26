# Loading in the runtime, saving in the editor: audit

- Date: 2026-12-25
- Commit read: `6f651b9ff` (`integration/audit-majors`); debug branch read at `6b1370aab` (`feat/debug-measurements`)
- Rule audited: `CasaEngine` loads and never saves; only the editor saves (`AGENTS.md` §9.9). One written exception: the player's save games (ADR-0044).
- Method: text search over every project, semantic references (Serena) for `IGameplayProxy.Save` and `ProjectSettingsHelper.Save`, and a key by key comparison of each writer with its loader. CodeGraph has no index in this worktree.
- Limits: no build, no test and no editor run. "No test found" means not found by search. What is deduced and not read is marked *(hypothesis)*.

## 1. Summary

- **On disk, the runtime is almost clean.** One deviation writes a project file: `ProjectSettingsHelper.Save`. The other runtime writes are save games, the log and the player's display settings.
- **In memory, the rule is broken widely.** ADR-0233 E1 removed every authoring `Save(JObject)` from `CasaEngine`; they have come back for materials, particles, visual effects, cutscenes, dialogues, animation, environment and morphs. They write no file, but the runtime knows how to write these formats. ADR-0233 is still `Proposed`.
- **One interface imposes saving**: `IGameplayProxy.Save(JObject)`.
- **Settings are lost when saving**, which matters more to a user than where the code lives: seven component settings can be edited in the inspector and are never written, the most serious being `SimulatePhysics`.
- **In the editor**, four places write assets outside `EditorServices`, and four formats have several writers.
- There is no `#if EDITOR` in the code. `ISerializable` only requires `Load(JObject)`, as it should.

| Class | Count | Identifiers |
|---|---|---|
| Runtime deviation, to move | 9 | R1–R9 |
| To decide | 1 | R10 |
| Data lost or asymmetric | 8 | S1–S8 |
| Editor deviation | 8 | E1–E8 |
| Dead code or dead setting | 5 | D1–D5 |
| Missing test or writer | 3 | T1–T3 |
| Legitimate runtime write | 3 | L1–L3 (section 3) |

## 2. Deviations, by gravity

### High

| Id | Fact | Evidence |
|---|---|---|
| S1 | `PhysicsBaseComponent.SimulatePhysics` (default `true`) is shown in the inspector, decides whether a body is created, and is neither written nor read. Setting it to `false`, saving and reloading gives `true` back. | `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:62`, `:422`; `CasaEngine.Editor/Controls/ComponentEditors/PhysicsComponentEditor.cs:46` |
| S2 | Six more settings are lost the same way: `AnimatedSpriteComponent.CreatePhysicsForEachFrame` (default `true`), `RenderProjectionComponent.SnapToPixel`, `CharacterControllerRootMotionBridgeComponent.ForceApplyRootMotionMode` (default `true`) and `ApplyRotation`, `CharacterControllerRagdollBridgeComponent.SyncRootFromReferenceBodyOnExit` (default `true`) and `RestoreVelocityFromReferenceBodyOnExit`. All are public, writable and not hidden, so the generic section of the inspector accepts them. | `AnimatedSpriteComponent.cs:105`, `RenderProjectionComponent.cs:52`, `CharacterControllerRootMotionBridgeComponent.cs:14,20`, `CharacterControllerRagdollBridgeComponent.cs:17,19`; filter `CasaEngine.Editor/Runtime/EditorPropertyRules.cs` |
| R1 | The runtime writes the project file: directory creation, then `File.WriteAllText`. Its only production caller is the editor. | `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs:190-304`; caller `CasaEngine.EditorServices/EditorProjectAuthoringService.cs:220` |
| R2 | The script interface imposes `void Save(JObject)`. The editor is the only caller. Two scripts of the ff9 game override it. | `CasaEngine/Framework/Scripting/IGameplayProxy.cs:24`, `GameplayProxy.cs:73`; caller `EditorEntityJsonSerializer.AddGameplayProxyState` |

### Medium

R3 to R9 are asset writers that live in the runtime and only fill a `JObject`. Paths are under `CasaEngine/Framework/`.

| Id | Writers | Real callers |
|---|---|---|
| R3 | `Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:21,24`; `Effects/Serialization/VisualEffectAssetJsonSerializer.cs:33`; `Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:15` | `EditorAssetJsonSerializer` and editor services; also editor panels for particles and cutscenes, and `EffectAssetDemo.cs:1072` for effects |
| R4 | `Materials/Serialization/`: `MaterialAssetJsonSerializer.cs:8`, `MaterialValueJsonSerializer.cs:9,30`, `MaterialInstanceDataJsonSerializer.cs:7`, `MaterialSlotOverrideJsonSerializer.cs:8` | `EditorAssetJsonSerializer`, `EditorEntityJsonSerializer`, `MaterialAssetInspectorPanel`, `EditorRemoteMaterialCommands` |
| R5 | `Assets/Animations/`: `AnimationClipAsset.cs:78`, `SkeletonAsset.cs:38`, `SkinnedMeshAsset.cs:46`, `AnimationEventAssetJsonSerializer.cs:15`, `AnimationAuthoringJsonSerialization.cs:10-62` | `EditorAssetJsonSerializer` |
| R6 | `Rendering/Environment/`: `WorldEnvironmentSettings.cs:159`, `FogSettings.cs:148`, `DepthWarpSettings.cs:70`, `ColorPipelineSettings.cs:228`, `ProceduralSkySettingsJsonSerializer.cs:8`, `PhysicalAtmosphereSettingsJsonSerializer.cs:9`; `Rendering/Shadows/ShadowSettings.cs:235` | `EditorEntityJsonSerializer` (world); the asset cooker of RacingGame |
| R7 | `Rendering/Models/StaticMorphJsonSerializer.cs:24,59,70`; `Scene/Entities/Components/SkinnedMeshTextureFlipbookJsonSerializer.cs:64` | `EditorAssetJsonSerializer`, `EditorEntityJsonSerializer` |
| R8 | `Dialogue/Serialization/DialogueAssetJsonSerializer.cs:9` | Tests here; both Alundra converters. Not dead. |
| R9 | `Rendering/Environment/EnvironmentAssetJsonSerializer.cs:9`; `Assets/Animations/RetargetProfileAsset.cs:45` | Tests only |

| Id | Fact | Evidence |
|---|---|---|
| S3 | `lane_id` of a 2D animation track is read, never written by the disk writer: a lane that differs from its target part is lost. The undo history of the panel adds it back by hand, so undo and disk disagree. Already known, author question open. | `Animation2dTrackData.cs:57`; `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs:3384-3401` |
| S4 | `updates_enabled` of an entity is read, never written. Opening and saving an old entity drops its value. Documented as legacy read only, but without a warning or a conversion at save time. | `CasaEngine/Framework/Scene/Entities/Entity.cs:1606` |
| E1 | `.cameratrack` files are written by a remote command in `CasaEngine.Editor` with `File.WriteAllText`, without the common service. | `CasaEngine.Editor/Remote/EditorRemoteCameraTrackCommands.cs:103` |
| E2 | `.uiscreen` has three writers: `EditorAssetJsonSerializer.SaveUIScreenAsset` (no production caller found), the preview panel through `UIScreenWorldAttachmentFileWriter`, and the restoration from the trash. The last two write bytes from `CasaEngine.Editor`. | `UIScreenPreviewPanel.cs:467`; `ContentBrowser/Services/RestoredScreenReferences.cs:126` |
| E3 | `.material` has three paths: `SaveAsset`, a document built by the inspector, and a remote creation that writes the file itself, so no `AssetSaved` event is raised. | `MaterialAssetInspectorPanel.cs:725`; `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:55-57` |
| E4 | `EditorAssetWriterService` truncates the file and then writes it, and so does the catalogue. A crash in between leaves a damaged asset. Save games already go through a temporary file. | `EditorAssetWriterService.cs:72`; `EditorAssetCatalogService.cs:115`; model in `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs:187-224` |
| E5 | Writers read private runtime fields by name. After a rename, the lookup returns null and data could be written empty without a compile error. `InternalsVisibleTo` already exists for this assembly. | `EditorAssetJsonSerializer.cs:35` (`_texture2dAssetId`); `EditorEntityJsonSerializer.cs:24-25` (`_entityReferences`, `_spriteData`) |
| T1 | No round trip through the editor writer found for `TileMapData` and `TileSetData`. | `EditorAssetJsonSerializer.cs:569,607` |

### Low

| Id | Fact | Evidence |
|---|---|---|
| R10 | To decide: `Save()` on the character controller snapshots. It is state for replay or tests, not an asset. Tests are the only callers. | `CharacterControllerInputSnapshot.cs:13`, `CharacterControllerStateSnapshot.cs:31` |
| E6 | `.texture` has two writers. The import builds its own document and omits `generate_mipmaps`. | `EditorAssetImportService.cs:1159`, against `SaveTexture` |
| E7 | About 20 places of the editor read the file, parse it and call `asset.Load`. The parsing itself is the runtime's, so formats do not diverge; the file, key and catalogue checks are repeated. | Section 5 |
| E8 | `AssetPreviewReader` reads several formats with its own JSON code for previews. A format change must be made there too. | `CasaEngine.EditorServices/AssetPreview/AssetPreviewReader.cs` |
| S5 | `schema_version` is written and never read for particles, visual effects and dialogues, which read `version`. | Serializers of R3 and R8 |
| S6 | The legacy material documents read keys that their writers omit: `alpha_cutoff` (shared base) and `use_scene_reflection_cube` (lit diffuse). Latent: these writers have no production caller (D3). | `MaterialBase.cs:344`, `LitDiffuseMaterial.cs:213` |
| S7 | `cast_shadows` and `receive_shadows` are not written for `StaticModelSubMeshComponent`; the code states the case cannot be reached today. | `EditorEntityJsonSerializer` |
| S8 | `OrbitCameraComponent.UpAxis` is not saved. Its comment says so: intended, listed for completeness. | `OrbitCameraComponent` |
| D1 | `MaterialBase.SaveRenderStates`: private, never called. | `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:490` |
| D2 | `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel`: never called. | `EditorAssetWriterService.cs:80` |
| D3 | `SaveLitDiffuseMaterial` and `SaveUnlitTextureMaterial`: no production caller found. | `EditorAssetJsonSerializer.cs:1351,1388` |
| D4 | `StaticSpriteComponent.SpriteEffect`: shown in the inspector, but neither drawn nor saved. | `StaticSpriteComponent.cs:119`, the only use |
| D5 | `view_distance` of a camera is written and read, then always replaced by the depth range of the viewport. | `CameraComponent.cs:260-262` |
| T2 | No round trip of their own fields found for the light, particle system, player start and root motion or ragdoll bridge components. | Search in `CasaEngine.Tests` |
| T3 | `GameplayModeAsset` has a loader and no writer anywhere, although worlds use it. | `CasaEngine/Framework/Gameplay/GameplayModeAsset.cs:25`; `World.cs:1211` |

## 3. Every write of the runtime

| Id | Where | What | Who calls it | Class |
|---|---|---|---|---|
| L1 | `Framework/SaveGames/` | Player's save games | Games | Legitimate, ADR-0044 |
| L2 | `Core/Logging/FileLogger.cs:15` | Log file | Launcher, demos, RacingGame, CasaEngineMotion | Legitimate, not named in the rule |
| L3 | `Framework/Application/DisplaySettingsPersistence.cs:31-55` | Player's display settings | `CasaEngineGame.SaveDisplaySettings` (`:487`), used by RacingGame | Legitimate, not named in the rule |
| R1 | `Framework/Configuration/Project/ProjectSettingsHelper.cs:190-304` | Project file | Editor, tests, Alundra converters | Deviation, to move |

- In memory only, no file: WAV bytes in the MonoGame audio backend, typed data schemas, and the first update probe, which writes a log line.
- Migrations of cutscenes, camera tracks and audio mixers change a `JObject` in memory while loading. This is loading, not saving.
- The effect cache is only read by the runtime. `CasaEngine.Shaders`, which the runtime does not reference, writes it (ADR-0297): conforming.
- MGUI has two diagnostic probes that write a file, and returns the dock layout as a string that the editor writes.
- The demos write captures and reports. `EffectAssetDemo.cs:1064-1073` writes effect assets into its own project folder with the runtime writer, so moving R3 requires changing it.

**Conforming model to follow**: audio mixer, spline, camera track, collision mesh and typed data. The runtime holds the keys and the loader; the writer is in `EditorServices`.

## 4. Formats: who loads, who saves

Loaders are registered in `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs:44-83`. Unless stated, saving starts in `EditorAssetWriterService`; "Writer code" says where the fields are written.

### Assets

| Format | Writer code | Symmetric | Round trip test |
|---|---|---|---|
| World | EditorServices; environment in the runtime (R6) | Yes; old keys migrated | Yes |
| Entity | EditorServices; script in the runtime (R2) | No: S4 | Yes |
| Animation 2D | EditorServices | No: S3 | Yes |
| Sprite | EditorServices | Yes | Partial (PSX transparency) |
| Tile map, tile set | EditorServices | Yes | **None found** (T1) |
| Texture | EditorServices, two writers (E6) | Yes, except the import | Yes |
| Material | Runtime (R4), three paths (E3) | Yes | Yes |
| Lit diffuse, unlit texture (legacy) | EditorServices (D3) | No: S6 | Lit diffuse only, partial |
| Static model | EditorServices; morphs in the runtime (R7) | Yes | Yes |
| Skeleton, clip, skinned mesh | Runtime (R5) | Yes; `rigged_model_asset_id` is a legacy read | Yes |
| Retarget profile | Runtime (R9), no editor path | Yes | Yes |
| Particle effect | Runtime (R3) | Yes, except S5 | Yes |
| Visual effect | Runtime (R3) | Yes, except S5 | Yes |
| Cutscene | Runtime (R3) | Yes | Yes |
| Dialogue | Runtime (R8), no editor path | Yes, except S5 | Yes |
| Environment asset | Runtime (R9), no editor path | Yes | Partial |
| Sound | EditorServices | Yes | Yes |
| Audio mixer | EditorServices | Yes | Yes |
| Spline | EditorServices | Yes | Yes |
| Camera track | EditorServices, upgrade only (E1) | Yes | Yes |
| Collision mesh | EditorServices | Not compared field by field | Yes |
| Typed data | EditorServices (ADR-0388) | Not compared field by field | Yes |
| UI screen | EditorServices, three writers (E2) | Yes | Yes |
| Buttons mapping | EditorServices | Yes | Yes |
| Player startup settings | EditorServices | Yes; `hud_classClass` is a legacy read (ADR-0077) | Yes |
| Gameplay mode | **None** (T3) | Not applicable | None |
| MDEC video, bitmap font | None: imported content | Not applicable | Not applicable |
| Asset catalogue | EditorServices, own file writing | Not compared field by field | Yes |
| Project settings | Runtime (R1) | Yes | Yes |
| Display settings | Runtime (L3) | Yes | Yes |

### Components

Written by `EditorEntityJsonSerializer`, read by the `Load` of each component. Settings marked `[SerializedProperty]` use one declaration for both sides (ADR-0118), so they are symmetric by construction.

| Component | Symmetric | Round trip test |
|---|---|---|
| Physics components (shared base) | **No: S1**; `PhysicsDefinition` is symmetric | Definition only |
| Animated sprite | **No: S2** | Partial: transform and corner tracks |
| Render projection | **No: S2** | Transform only |
| Root motion bridge, ragdoll bridge | **No: S2** | None found |
| Static sprite | Yes, except the dead setting D4 | Yes |
| Video sprite, lens flare | Yes | Yes |
| Static model | Yes | Yes (render layer) |
| Static model sub mesh | S7 | None found |
| Skinned mesh | Yes; tints and dissolve are run time visuals | Yes |
| Light | Yes | None found for all its fields |
| Particle system | Yes | None found |
| Tile map | Yes | Yes (sorted overlay) |
| Cameras (perspective, 2D, follow, orbit) | Yes, except D5 and S8 | Yes |
| Character controller, depth sorting | Yes | Yes |
| Navigation agent, steering agent | Yes (ADR-0491) | Yes |
| Sound emitter, cutscene binding | Yes | Yes |
| Player start | Yes | Only its transform found |
| Bone attachment, camera occluder and target, camera track, collision mesh, render group, solid cylinder, spline | By construction | Yes |
| Steering bridge | By construction | Yes, with navigation |
| Audio listener, arrow, child actor, move-to driver, animation bridge | No settings of their own | Not needed |
| Unknown component | Kept as read (ADR-0119) | Yes |

## 5. Repeated loading in the editor (E7)

All of these call the `Load` of the runtime after reading the file themselves:

- `GameEditor.cs:8095` (screen), `:8130` (material), `:8172` (animation clip).
- Panels: `Animation2dAssetInspectorPanel:599`, `AnimationClipPreviewPanel:1073`, `AudioMixerPanel:183`, `CutsceneAssetInspectorPanel:2599`, `EntityAssetEditorPanel:265`, `MaterialAssetInspectorPanel:633,947`, `ParticleAssetInspectorPanel:492`, `SoundAssetInspectorPanel:139`, `SpriteAssetInspectorPanel:305`, `TileMapEditorPanel:431`, `UIScreenPreviewPanel:1418`, `VisualEffectAssetInspectorPanel:243`.
- Others: `ParticleSceneThumbnailRenderer:325`, `StaticModelAssetDocument:41`, `TextureAssetDocument:57`, `UIScreenEditorSession:190`.

An editor panel has a good reason not to use the shared content cache: it edits its own copy. The useful fix is one helper in `EditorServices` that reads a fresh copy, not a switch to `AssetContentManager`.

Preferences, layout, view state, recent projects, probes and thumbnails are state of the editor, not assets. Writing them from `CasaEngine.Editor` is correct.

`AGENTS.md` §9.9 allows asset saving in both `EditorServices` and `CasaEngine.Editor`; the path rule `.claude/rules/editor-mgui.md` puts it in `EditorServices` only. E1 to E3 are deviations from the stricter text.

## 6. Games

Read only, under `D:/development/repo`. Each game pins the engine as a submodule: a move breaks nothing until that submodule is updated.

| Game | Uses | Broken by |
|---|---|---|
| RacingGame | `SaveDisplaySettings`, `FileLogger` | Nothing proposed |
| RacingGame, asset cooker | Environment `Save` (`WorldVerifier.cs:139`); already references `EditorServices` | Move of R6 |
| ff9 | Two scripts override `GameplayProxy.Save` (`WorldMapWorldScript.cs:84`, `FieldWorldScript.cs:152`) | Removal of R2 |
| Alundra converters (two) | `DialogueAssetJsonSerializer.Save`, `ProjectSettingsHelper.Save`; already reference `EditorServices` | Moves of R1 and R8 |
| ff7, Alundra game | Save games | Nothing proposed |
| CasaEngineMotion | `FileLogger` | Nothing proposed |
| Alundra Remake, AlundraToolkit, FightingGame3D, vehicle-physics, psx-project, alundra-datas-analyser, PrimalCore, dbz-legends-decomp | No match | Nothing |

## 7. Debug branch

`feat/debug-measurements` is not merged into the commit audited.

| Write | Where | Advice |
|---|---|---|
| `perf.export`: measures in CSV and JSON | Runtime, `DebugTools/Internal/MeasurementTools.Comparison.cs:248-269` | Legitimate, as a debug tool |
| Captures and reports | `CasaEngine.Remote`, a separate project (ADR-0504) | Legitimate, outside the runtime |

`perf.export` writes to a temporary folder, never over an existing file, and never an asset or a project file. The project file removes `DebugTools/Internal` from the build when `CasaEngineDebugTools` is not `true`. A debug write should meet these three conditions: diagnostic data only, a folder outside the project, absent from the published build. Moving `perf.export` to `CasaEngine.Remote` is possible but not needed.

## 8. Proposed lots

Cost: S is one small commit, M a few commits, L a work of its own with a plan. Each lot can be done alone.

| Lot | Content | Cost | Risk |
|---|---|---|---|
| 1. Lost settings | S1, S2: `[SerializedProperty]` or explicit keys, with a round trip for each. Absent key means today's default. | S | Low: added keys. Files gain fields when saved. |
| 2. Dead code | D1, D2; then D3 (removes S6), D4 and D5 if the author agrees | S | Low; D4 removes a public property, D5 a file key |
| 3. Written rule | Name the exceptions (L2, L3, debug tools) in `AGENTS.md` §9.9 and in an ADR; accept ADR-0233 | S | None |
| 4. Project file | R1 to `EditorServices` | S–M | About 57 test calls in 18 files; both Alundra converters |
| 5. Small writers | R4 to R9, one family per commit | M | Public API moves: RacingGame cooker, Alundra converters |
| 6. Large writers | R3: particles, then effects, then cutscenes. Loader and writer share private helpers and keys. | L | Medium: large files; the effect demo must change |
| 7. Script state | R2, after the answer to question 2 | M | Breaks ff9 if `Save` is removed |
| 8. Editor writes | E1 to E3 and E6 through one service; atomic write (E4); remove the reflection (E5) | M | Medium: file watchers and `AssetSaved` see different events |
| 9. Old keys | S3, S4 after question 4; S5 | S | Changes file content |
| 10. Tests | T1, T2, and a guard test that fails when `CasaEngine` gains a `Save(JObject)` or a file write outside a named list | S | None. The list shrinks with lots 4 to 7. |

Suggested order: 1, 3, 10, 2, 4, 5, 8, 9, 7, 6. Lot 1 stops a loss of data. The guard of lot 10 stops the regression seen since ADR-0233. E7 and E8 can wait for a change in the same files.

A moved writer cannot leave an `[Obsolete]` forwarder in the runtime, since `CasaEngine` cannot reference `EditorServices`. Lots 4 to 6 are therefore real API breaks for the tools listed in section 6.

## 9. Questions for the author

1. **Does the rule cover writers that only fill a `JObject`, or only disk writes?** Advice: both, as ADR-0233 E1 says. If only disk writes count, R3 to R9 are no longer deviations and lots 5 and 6 disappear.
2. **What replaces `GameplayProxy.Save`?** The script is game code and only it knows its state. Advice: keep it for now as a named exception, prefer `[SerializedProperty]` for simple values, and revisit it when ff9 no longer needs the override.
3. **Name the log, the player's display settings and the debug exports as exceptions?** Advice: yes, with the three conditions of section 7 for debug tools.
4. **Old keys `lane_id` and `updates_enabled`: write them, or convert them?** Advice: write `lane_id` when it differs from the target part; for `updates_enabled`, warn at load time and keep it read only.
5. **Character controller snapshots (R10): keep `Save`?** Advice: keep it. It is run time state, not an asset.
6. **Accept the API breaks for the RacingGame cooker and the Alundra converters?** Advice: yes, fixed when each game updates its submodule. The tools concerned already reference `EditorServices`.
7. **`GameplayModeAsset`: add an editor writer?** A world loads this asset (`World.cs:1211`) and the inspector lets the user choose one (`EntityDetailsPanel.cs:1046`), but no code can create the file. Advice: yes if new games should use it; otherwise document that the file is written by hand.
