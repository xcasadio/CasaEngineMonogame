# ADR-0310: Cutscenes are previewed in demo worlds that bind their roles

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: `docs/tasks/cutscene-demo-worlds-tasks.md` (decisions D1 to D7, choices P1 to P6 approved by the author on 2026-12-12)

## Context

Verified on `main` at `1ee655585`:

- A cutscene may declare roles (ADR-0302); `CutsceneDirector.Play(asset, roles, parameters)` binds each role to an `Entity` and gives the play parameters (`CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:212`). A role or a read parameter that is not given makes the play `Invalid`.
- The editor preview plays a copy of the cutscene with no role and no parameter (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:535`), so a cutscene with roles cannot be previewed.
- The preview viewport is a front 2D view (`CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs:1199`), although `WorldViewportPanel` has the orbit camera of the editor (ADR-0307 asks for perspective on 3D content). The view through a camera of the world exists in the main viewport only (ADR-0276).
- The preview world is chosen by `CutscenePreviewWorldResolver` (ADR-0135); nothing marks a world as made for the editor only, and the game loads any world of the project through `GameManager`.
- Other engines keep the bindings out of the sequence asset: Unity binds the tracks of a timeline to scene objects on its `PlayableDirector` (https://docs.unity3d.com/ScriptReference/Playables.PlayableDirector.SetGenericBinding.html), Unreal overrides the bindings of a level sequence on its `ALevelSequenceActor` (https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/LevelSequence/ALevelSequenceActor).

## Decision

- **Demo world.** A `.world` may carry `"demo_world": true`, written only when true. A demo world is opened, edited, reloaded and played in the editor like any world. Only the game, under the execution policy `GameplayExecutionPolicies.Runtime`, refuses it: a load by name reads that key before the current world is cleared, and a refused world, by name or given ready-made, is not installed; an error names it and the current world stays. When there is no current world (the project's first world is a demo world), the refusal is an `InvalidOperationException` that names the world.
- **Binding component.** `CutsceneBindingComponent` ("Cutscene Binding"), one per bound cutscene, on an entity of the demo world: the cutscene id, a map from role to entity name, a map from parameter name to value. It is editor data: the game never reads it to play anything, and the `.cutscene` keeps no trace of the binding.
- **Preview.** The preview offers first the world remembered for the cutscene, then the demo worlds that bind it, then the former order. When its world binds the cutscene, the preview plays it with those roles and parameters; two bindings of the same cutscene use the first in entity order, named in the status line; a bound entity name missing from the world makes the play `Invalid`, with a message that names the role and the entity.
- **View.** A 2D / 3D toggle in the transport bar, remembered per cutscene in `.casaeditor/cutscene-preview.editor.json`; 3D by default when the world binds the cutscene, 2D otherwise. In 3D the editor orbit camera frames the bound entities, and a button shows the preview through the camera of the world. Entities the cutscene does not play keep their original pose.
- Bindings are edited in the Inspector of the component.

## Consequences

- A cutscene with roles can be looked at, scrubbed and stepped in the editor without game code.
- A demo world ships with the project files but cannot be reached by the game; a project whose first world is a demo world fails at startup with a named error.
- A load by name under the game policy reads the key of the world file once more before the load.
- Play parameters in the binding are an engine extension with no direct equivalent in the two engines cited.
- Deferred: a timeline row per role, an idle clip for the entities not played, playing a cutscene in the game from its binding component, a preview on the game-driven clock (ADR-0304).
