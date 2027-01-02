# Tutorials (`docs/tutorials/`)

One line per tutorial. A tutorial walks a new user through one result, step by step, on a demo of `CasaEngine.Demos` or on a copy of a sample of `Projects/`: goal, difficulty, prerequisites, starting project, ordered steps, expected result and how to check it. It starts with a header block (`Status`, `Verified against`, `Verification`, `Summary`, `Code`) and only uses features that the code contains (ADR-0173, ADR-0389).

The guides are in [../engine/README.md](../engine/README.md) and [../editor/README.md](../editor/README.md). The planned tutorials and their state are in [../documentation-coverage.md](../documentation-coverage.md).

## Tutorials

- [material-graph.md](material-graph.md) — Implemented. Build an animated shield as a material graph on a copy of `Projects/MaterialGraphSample`, correct an error, undo, make three materials of it and publish.
- [sprites.md](sprites.md): show a sprite, set its draw order and its blend mode, on a copy of `Projects/SpriteDrawOrderSample`.
- [save-game.md](save-game.md) — Save the cube position in the Save game demo, load it back, restart, and delete the slot.
- [first-scene-in-code.md](first-scene-in-code.md) — Run the Hello world demo and read `HelloWorldDemo.cs`: a world, a cube entity with a material, a light entity, a camera entity and a spinning component.
- [character-on-a-walk-mesh.md](character-on-a-walk-mesh.md) — Implemented. Run WalkMeshSample from a temporary copy, read the log, raise the player and learn why its root height and ground_offset change together.
- [skinned-character.md](skinned-character.md) — Implemented. Copy `Projects/SkinnedAnimationSample`, see the soldier and its `.glb`, `.model`, `.skeleton` and `.skeletonAnim` assets in the editor, play a clip in the clip preview, then run the sample in the Launcher.
- [animation2d.md](animation2d.md) — Partial. Copy `Projects/SpriteCutsceneSample`, open its `OrbPulse.anim2d` in the editor, read the preview, the Inspector and the timeline, then change the animation type and the time of the last keyframe.
- [materials.md](materials.md) — Implemented. Run the `MaterialDemo` from a temporary copy of the demos, capture its ring of 13 objects and tie each object to the lines that build its material.
- [tile-map.md](tile-map.md) — Implemented. Run the Tile map demo from a temporary copy of the demos output, read its map file and the code that loads it.
- [particles.md](particles.md) — Implemented. Run the particle demo, then create, edit, save and place a fire effect in the editor.
- [sound-and-mixer.md](sound-and-mixer.md) — Implemented. Run the Audio demo from a copy of its output, play effects, a loop and music, move the Master, Sfx and Music buses, switch the effects on and start the spatial loop.
- [cutscene.md](cutscene.md) — Implemented. Open, edit, preview and save a cutscene in the editor on SpriteCutsceneSample.
- [ui-screen.md](ui-screen.md) — Implemented. Open the Main Menu screen of SampleProject, add and edit a text block, undo, save, and read the written XAML.
- [first-world-in-the-editor.md](first-world-in-the-editor.md) — Implemented. Copy EmptyProject, add and rename an entity, add a visible component, move it, undo, save and read the world file.
- [project-plugin.md](project-plugin.md) — Implemented. Create a plugin with a game module and an editor module in a copy of EmptyProject, build and reload it in the editor, then ship the copy.
