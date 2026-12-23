# SkinnedAnimationSample

An editor sample with a rigged character and its animation clips, to see a `.skeletonAnim` document in the standard viewport (ADR-0307), and a cutscene with roles previewed in a demo world (ADR-0313). It has no gameplay DLL and no screen: it is meant to be opened in the editor. The Launcher starts it on `DefaultWorld.world`.

## Content

- `Models/Soldier.glb`: a rigged soldier with four clips (`Idle`, `Run`, `TPose`, `Walk`), a copy of `CasaEngine.Demos/Content/SkinnedMesh/Soldier.glb`.
- `Models/Soldier.skeleton`, `Models/Soldier.model` and `Models/Soldier_<clip>.skeletonAnim`: the assets the editor import writes for that file (`EditorAssetImportService.ImportFile`, ADR-0298), one clip asset per animation.
- `Models/Soldier_Walk.skeletonAnim` carries two footsteps (ADR-0362): `FootstepLeft` at 0.3 s on `mixamorig:LeftFoot` and `FootstepRight` at 0.833 s on `mixamorig:RightFoot`, both in the group `feet`, each playing `Audio/Footstep.sound`. The times are the heel strikes read from the clip: the frames where each foot comes down to its lowest height.
- `Audio/Footstep.sound`: a spatial sound with two audio files, `footstep_a.wav` and `footstep_b.wav`, a pitch range of ±0.12 octave and a volume range of 0.75 to 1. The two files were synthesized for the repository (a short low thump with a scuff of filtered noise, mono, 44.1 kHz).
- `Models/Soldier_GltfClips.model`: a model that only references `Soldier.glb`, so it shows the clips of the glTF (`Idle`, `Run`, `TPose`, `Walk`), and adds the same two footsteps to its clip `Walk` with the key `animation_events` (ADR-0363). It shares the geometry with `Soldier.model`, and the clips of a geometry are shared by its models: it is not used in the worlds of the sample, where `Soldier.model` would replace its clips.
- `DefaultWorld.world`: one entity, `Soldier`, whose `SkinnedMeshComponent` shows `Soldier.model` in its bind pose. The editor automation needs a world with an entity.
- `DemoWorld.world`: a demo world (`"demo_world": true`, typed in the file: the editor has no field for it). It holds a camera, two soldiers, `Hero` and `Enemy`, a directional light, and the entity `Bindings`, whose `CutsceneBindingComponent` binds the roles of `Approach` (`self` to `Hero`, `target` to `Enemy`) and its play parameter `reach` (0.5). The game refuses to load it; the editor opens and plays it.
- `Cutscenes/Approach.cutscene`: a cutscene with two roles, `self` and `target`: `self` turns to `target`, walks to it (`MoveRelative` with `stop_distance_add: "reach"`), an `Event` named `contact` marks the arrival, `target` plays `Soldier_Run`, then `self` walks back to where it started (`RestoreTransform`) and idles. A clip is named after its clip asset (`Soldier_Walk`), not after the animation of the source file.

## Open

From the repository root, after building `CasaEngine.Editor.MonoGame.sln`:

```bash
CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SkinnedAnimationSample/SkinnedAnimationSample.json --open-asset Models/Soldier_Walk.skeletonAnim
```

Or open the project in the editor and double-click a `.skeletonAnim` file in `Models` in the Content Browser.

The cutscene, played in its preview:

```bash
CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SkinnedAnimationSample/SkinnedAnimationSample.json --open-asset Cutscenes/Approach.cutscene --cutscene-preview-play
```

## What to check

- The soldier plays the clip in the standard viewport, framed when the tab opens; the editor camera orbits, pans and zooms during playback.
- The toolbar above the view has Pause, `Mode: Clip` / `Mode: Blend` and Reset. Blend mixes the clip with the default clip of the model, `Soldier_Idle`; for `Soldier_Idle` itself, with the first other clip of the model.
- The Inspector shows the source, Loop, Apply Root Motion, Speed, Blend Weight, the status and the duration and time of the clip.

### The footsteps (ADR-0362)

- The `.skeletonAnim` document of `Soldier_Walk` lists its two events in the Events category of the Inspector, with their sound, bone and group. The document plays no event sound: its world runs under the editor preview policy.
- To hear them, play the cutscene preview (command above): `Hero` walks to `Enemy` and back on `Soldier_Walk`. Listen for one soft, low step at each heel strike, left then right, about two steps a second, and none while `Hero` stands or idles. Two steps in a row do not sound exactly alike (two files, a pitch and a volume range). A step never overlaps the previous one of the same soldier (group `feet`).

### The cutscene preview (ADR-0313)

- The preview world is `DemoWorld.world`, offered first because it binds `Approach`. The status line reads `Bindings: 'Bindings'.`, and the play is not `Invalid`: the roles and `reach` come from the binding.
- The preview opens in 3D (`View: 3D`), framed on `Hero` and `Enemy`. `View: 2D` switches to the front camera; the choice is remembered for the cutscene.
- `World camera` shows the play through the camera `Camera` of the world, at its 16:9 aspect.
- Select the entity `Bindings` of `DemoWorld.world`: the Inspector shows the cutscene, one list per role with the entities of the world, and `reach`. Bind `target` to `Hero`, or `self` to `<none>`, then play the preview again: the status line names the role.
- In a copy of `SkinnedAnimationSample.json` whose `FirstWorldLoaded` is `DemoWorld.world`, the Launcher stops with an `InvalidOperationException` that names the world: the game does not load a demo world.

### The rows of the timeline (ADR-0314)

- The Cutscene Timeline has a `Flow` row with the marker `contact`, then one row per role: `self → Hero` and `target → Enemy` once the preview world `DemoWorld.world` is loaded (`self` and `target` before). The clips are labelled by their clip (`Soldier_Run`); the tooltip gives the summary of the action.
- The bar of `Soldier_Run` has its clip length; stretching its right edge writes the `speed` of the clip. Dragging the bar of the first `Soldier_Walk` to the `target` row gives that clip to `$target` (wrapped in an `At` at the instant of the drop); Undo gives it back.
- Ctrl+click on two bars selects both; a drag moves them together when neither start depends on the other, and Delete removes both in one history entry.
- A right click in the empty space of the `target` row, with the `Parallel` selected, offers `Add here`: a `PlayClip` added there targets `$target`.
