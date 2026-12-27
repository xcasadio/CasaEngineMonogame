# ADR-0527: The runtime loads project data and the editor saves it

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/separate-saving-from-runtime/` (design D1 and D5, answer Q9), approved by the author on 2026-12-26; audit `docs/audits/runtime-save-load-separation-audit.md` (`6f651b9ff`), approved on 2026-12-25

## Context

ADR-0233 removed every authoring `Save(JObject)` from `CasaEngine`. The audit found that such functions came back for materials, particles, visual effects, cutscenes, dialogues, animation, environment and morphs, that the runtime writes the project file, and that no test reported it. ADR-0044 described the player's save game as the one runtime write path, although the log and the player's display settings are written too.

## Decision

`CasaEngine` loads assets, worlds, entities and the project file, and offers no function that saves them: neither a write to disk nor a function that fills a document in memory. Saving belongs to the editor and the tooling (`CasaEngine.EditorServices`, `CasaEngine.Editor`). Converting an older document while loading it is loading.

The only writes allowed in the runtime are these six:

1. The player's save game (`Framework/SaveGames`, ADR-0044).
2. The log (`FileLogger`).
3. The player's display settings (`DisplaySettingsPersistence`), which do not touch the project file.
4. Debug exports, under three conditions: diagnostic data only, a folder outside the project, and absent from a build without the debug tools.
5. The state a script gives to the editor (`IGameplayProxy.Save`, `GameplayProxy.Save`): only the script knows its state.
6. The snapshots of the character controller (`CharacterControllerInputSnapshot.Save`, `CharacterControllerStateSnapshot.Save`): run time state for replay and tests, kept in memory.

A test (`CasaEngine.Tests/Architecture/RuntimeWriteRuleTests.cs`) reads the compiled runtime and fails when it gains a finding that is neither one of these exceptions nor a listed deviation still to remove: a function named `Save`, `Write`, `Serialize` or `ToJson` that takes or returns a JSON token, any other function that puts something into a JSON token, or a call that writes a file. A line names the method with its parameter types, so an overload of a listed function is a new finding. The list of deviations only shrinks.

Filling a JSON document in memory is loading, not saving, when it converts an older document or keeps what was read; such functions are listed in the test with that reason.

No `[Obsolete]` forwarder is left behind a moved writer: the runtime does not reference `CasaEngine.EditorServices`.

This record supersedes ADR-0233 and completes ADR-0044.

## Consequences

- A published game built on the runtime alone cannot write project data through the engine.
- Moving a writer or removing a member breaks the tools that call it. The author accepts it. A caller that does not reference `CasaEngine.EditorServices` must add that reference: the tests of the FF7 project do not reference it.
- A write to disk is seen when it goes through `File`, `Directory`, a `StreamWriter`, a `FileStream`, an XML writer given a path or `ZipFile`; a memory mapped file, or another library that writes to a path by itself, is not seen. A writer given a stream that is already open, and a serializer that only returns text, are not seen either.
- A second write of the same kind in a listed method is not a new finding. A method that only reads asks for `FileAccess.Read`, so a write added to it is seen.
- The test reads the runtime as the test build compiles it: a write compiled only in another configuration is not seen.
- The deviations that exist at this date are removed by the tasks of the change named above.

## Removed public members

- `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel` (`CasaEngine.EditorServices`): nothing called it, and nothing loaded the document it wrote.
- The writing and the reading of the old `LitDiffuseMaterial` and `UnlitTextureMaterial` documents (the author's answer of 2026-12-26): `EditorAssetWriterService.SaveAsset` refuses these two types with a message, `TrySerializeAsset` returns `false`, and the `Load` methods of the two classes are removed, with `MaterialBase.Load` and the `ISerializable` interface of `MaterialBase`, which only served them. A file of that format (`type`, no `definition_id`) is refused by the editor and the game with a message that names it. The two classes stay: code builds them.
- `StaticSpriteComponent.SpriteEffect` (`CasaEngine`): it had no effect on screen and no file kept it. A script that sets it no longer compiles; a sprite is mirrored by a negative scale. The setting of the animated sprite component stays.

## Moved writers

| Former name | New name |
|---|---|
| `CasaEngine.Framework.Configuration.Project.ProjectSettingsHelper.Save` | `CasaEngine.EditorServices.Configuration.ProjectSettingsJsonWriter.Save` |
| `CasaEngine.Framework.Materials.Serialization.MaterialAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Materials.MaterialAssetJsonWriter.Save` |
| `CasaEngine.Framework.Materials.Serialization.MaterialInstanceDataJsonSerializer.Save` | `CasaEngine.EditorServices.Materials.MaterialInstanceDataJsonWriter.Save` |
| `CasaEngine.Framework.Materials.Serialization.MaterialSlotOverrideJsonSerializer.Save` | `CasaEngine.EditorServices.Materials.MaterialSlotOverrideJsonWriter.Save` |
| `CasaEngine.Framework.Materials.Serialization.MaterialValueJsonSerializer.Save`, `SaveTyped` | `CasaEngine.EditorServices.Materials.MaterialValueJsonWriter.Save`, `SaveTyped` |
| `CasaEngine.Framework.Assets.Animations.AnimationClipAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.AnimationClipAssetJsonWriter.Save` |
| `CasaEngine.Framework.Assets.Animations.AnimationEventAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.AnimationEventAssetJsonWriter.Save` |
| `CasaEngine.Framework.Assets.Animations.SkeletonAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.SkeletonAssetJsonWriter.Save` |
| `CasaEngine.Framework.Assets.Animations.SkinnedMeshAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.SkinnedMeshAssetJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Models.StaticMorphJsonSerializer.SaveMesh`, `SaveNode`, `SaveClips` | `CasaEngine.EditorServices.StaticModels.StaticMorphJsonWriter.SaveMesh`, `SaveNode`, `SaveClips` |
| `CasaEngine.Framework.Scene.Entities.Components.SkinnedMeshTextureFlipbookJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.SkinnedMeshTextureFlipbookJsonWriter.Save` |
| `CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Effects.VisualEffectAssetJsonWriter.Save` |
| `CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Cutscenes.CutsceneAssetJsonWriter.Save` |
| `CasaEngine.Framework.Dialogue.Serialization.DialogueAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Dialogue.DialogueAssetJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.WorldEnvironmentSettings.Save` | `CasaEngine.EditorServices.Rendering.WorldEnvironmentJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.FogSettings.Save` | `CasaEngine.EditorServices.Rendering.WorldEnvironmentJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.DepthWarpSettings.Save` | `CasaEngine.EditorServices.Rendering.WorldEnvironmentJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.ColorPipelineSettings.Save` | `CasaEngine.EditorServices.Rendering.WorldEnvironmentJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Shadows.ShadowSettings.Save` | `CasaEngine.EditorServices.Rendering.WorldEnvironmentJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.ProceduralSkySettingsJsonSerializer.Save` | `CasaEngine.EditorServices.Rendering.ProceduralSkySettingsJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.PhysicalAtmosphereSettingsJsonSerializer.Save` | `CasaEngine.EditorServices.Rendering.PhysicalAtmosphereSettingsJsonWriter.Save` |
| `CasaEngine.Framework.Rendering.Environment.EnvironmentAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Rendering.EnvironmentAssetJsonWriter.Save` |
| `CasaEngine.Framework.Assets.Animations.RetargetProfileAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Animations.RetargetProfileAssetJsonWriter.Save` |
| `CasaEngine.Framework.Particles.Serialization.ParticleEffectAssetJsonSerializer.Save` | `CasaEngine.EditorServices.Particles.ParticleEffectAssetJsonWriter.Save` |
