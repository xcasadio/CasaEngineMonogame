# SkinnedAnimationSample

An editor sample with a rigged character and its animation clips, to see a `.skeletonAnim` document in the standard viewport (ADR-0307), and a cutscene with roles previewed in a demo world (ADR-0313). It has no gameplay DLL and no screen: it is meant to be opened in the editor. The Launcher starts it on `DefaultWorld.world`.

## Content

- `Models/Soldier.glb`: a rigged soldier with four clips (`Idle`, `Run`, `TPose`, `Walk`), a copy of `CasaEngine.Demos/Content/SkinnedMesh/Soldier.glb`.
- `Models/Soldier.skeleton`, `Models/Soldier.model` and `Models/Soldier_<clip>.skeletonAnim`: the assets the editor import writes for that file (`EditorAssetImportService.ImportFile`, ADR-0298), one clip asset per animation.
- `Models/Soldier_Walk.skeletonAnim` carries two footsteps (ADR-0444): `FootstepLeft` at 0.3 s on `mixamorig:LeftFoot` and `FootstepRight` at 0.833 s on `mixamorig:RightFoot`, both in the group `feet`, each playing `Audio/Footstep.sound`, or `Audio/FootstepWood.sound` on a ground tagged `wood` (`surfaces`, ADR-0545). The times are the heel strikes read from the clip: the frames where each foot comes down to its lowest height.
- `Audio/Footstep.sound`: a spatial sound with two audio files, `footstep_a.wav` and `footstep_b.wav`, a pitch range of ±0.12 octave and a volume range of 0.75 to 1. The two files were synthesized for the repository (a short low thump with a scuff of filtered noise, mono, 44.1 kHz).
- `Audio/FootstepWood.sound` and `Audio/footstep_wood.wav`: the step on wood, a spatial sound with the same ranges. The file was synthesized for the repository (a short hollow knock of two damped tones and a click of noise, mono, 44.1 kHz).
- `Meshes/DemoGround.collisionMesh`: the ground of `DemoWorld.world`, a Y-up walk mesh of four triangles from (-4, -2) to (4, 2) in (x, z), tagged `wood` for x below -0.8 and `grass` above (ADR-0546), so that each walk of `Hero` in `Approach` has a step on each. It was written by a script to the version 2 layout of `CollisionTriangleMeshFormat`; `ObjCollisionMeshImporter` gives the same tags from `usemtl wood` and `usemtl grass`.
- `Models/Soldier_GltfClips.model`: a model that only references `Soldier.glb`, so it shows the clips of the glTF (`Idle`, `Run`, `TPose`, `Walk`), and adds the same two footsteps, with their `surfaces`, to its clip `Walk` with the key `animation_events` (ADR-0445). It shares the geometry with `Soldier.model`, and the clips of a geometry are shared by its models: it is not used in the worlds of the sample, where `Soldier.model` would replace its clips.
- `DefaultWorld.world`: one entity, `Soldier`, whose `SkinnedMeshComponent` shows `Soldier.model` in its bind pose. The editor automation needs a world with an entity.
- The walk mesh draws nothing: in `DemoWorld.world` the entities `GroundWood` and `GroundGrass` show its two surfaces, as flat boxes (`Models/GroundBox.staticModel`, `Models/ground_wood.material`, `Models/ground_grass.material` and their textures in `Textures/`) whose top is at y = 0. They have no collision.
- `DemoWorld.world`: a demo world (`"demo_world": true`, typed in the file: the editor has no field for it). It holds a camera, two soldiers, `Hero` and `Enemy`, a directional light, the entity `Ground`, whose `CollisionMeshComponent` installs `DemoGround` as the walk mesh of the world, and the entity `Bindings`, whose `CutsceneBindingComponent` binds the roles of `Approach` (`self` to `Hero`, `target` to `Enemy`) and its play parameter `reach` (0.5). Behind them stand the attach point rig `AttachPointRig` and the entity `AttachPointBindings`, which binds the role of `AttachPoints`. The game refuses to load it; the editor opens and plays it.
- `Cutscenes/Approach.cutscene`: a cutscene with two roles, `self` and `target`: `self` turns to `target`, walks to it (`MoveRelative` with `stop_distance_add: "reach"`), an `Event` named `contact` marks the arrival, `target` plays `Soldier_Run`, then `self` walks back to where it started (`RestoreTransform`) and idles. A clip is named after its clip asset (`Soldier_Walk`), not after the animation of the source file.
- `Entities/SoldierHierarchy.entity` and `Effects/SoldierFade.vfx`: a nested `Rig/Soldier` stand-in and an effect that fades only the soldier.
- `Effects/SoldierDissolve.vfx`: an effect that dissolves the soldier of `SoldierHierarchy` from amount 0 to 1 in 14 steps at 15 steps per second, with an orange edge, and keeps it dissolved at the end (version 8, ADR-0386).
- `Effects/HandSparkPreview.vfx`: a box that grows from zero on the soldier's left hand and an independent particle element. The box is copied from `Projects/SampleProject/Entities/Box.staticModel`.
- `Effects/ParticleContacts.vfx`: a casing emitted from the posed left hand, with sparks at birth and at both ground contacts; the second contact ends the casing. Three laterally distinct dust takes project the hand onto the ground. Two stationary horizontal mesh strips show different seeded yaw angles; a star uses the legacy billboard path.
- `Effects/ParticleRestSpeed.vfx`: two identical weak bounces with automatic rest on the left and an explicit 0.05 m/s threshold on the right.
- `Effects/ParticleSpawnFrames.vfx` and `Particles/SpawnFrameSpark.particle`: three bursts per element with independent follow settings for the hand origin and the initial velocity axes.
- `Effects/AnchorStepPose.vfx` and `Entities/AnchorPoseRig.entity`: four markers on the same hand, comparing fixed and followed anchors with logical and step-start poses. The stand-in reuses the catalogued rigged model, with its skinned mesh at the root so a `PlayClip` action can drive it in the demo.
- `Effects/RenderClockImpact.vfx` and `Entities/RenderClockRig.entity`: an impact fixed at the left hand, a tint flash on the body and dust puffs under both feet in turn, for a body the host draws on a render clock. The stand-in is a copy of `AnchorPoseRig`, with its skinned mesh at the root.
- `Effects/HandTrail.vfx`, `Textures/trail_gradient.texture` and its PNG: two `trail` elements on the hands of `AnchorPoseRig`, an additive ribbon with the gradient texture stretched along it on the left hand and an alpha ribbon whose age colour fades to transparent black on the right hand. The gradient (white, alpha falling along u and softened at both edges in v) was made for this repository and is distributed under its MIT license.
- `Particles/PreviewSparks.particle`: a warm burst and a trailing cool emitter, each with a lifetime gradient. They share the catalogued `soft_particle.texture` and its PNG, copied from `Projects/SampleProject/Textures`.
- `Cutscenes/UnboundPreview.cutscene`: a one-second sequence with a midpoint event, no roles, and no demo or startup world association. Use `Approach.cutscene` as the linked control.
- `Models/AttachPoints/attach-point-rig.gltf` and `AttachPointRig.model`: a two-bone column, `root` and `arm`, whose glTF holds an empty node, `tip_socket`, under `arm`, offset to the side and turned by 45 degrees: an attach point (ADR-0381). Its clip `Swing` turns the arm. The model has no separate skeleton: its clips are those of the glTF. `Entities/AttachPointRig.entity` is the stand-in for the effect preview.
- `Effects/AttachPointSpark.vfx`: a box marker and the `PreviewSparks` particles, both anchored on `$target` at `tip_socket` with the rotation of the node.
- `Effects/MeshMotion.vfx`, `Models/MeshMotion/numbered-card.*`, `Textures/MeshMotion/row-strip.*` and `Particles/MeshMotionRows.particle`: a square card of 1 m whose UV cover one cell of an atlas of 4 × 2 numbered cells (1 to 4 warm, 5 to 8 cold), turned on three axes by a `rotation` track and animated by a mesh `flipbook` of two pages of 4 cells (ADR-0384), and particles that play one row each of a 4 × 2 sheet, orange discs or cyan squares, drawn at birth. The **Draw order** 1 of the effect keeps the particles over the card (ADR-0590).
- `Effects/AnchorDraws.vfx`: on `$actor` without a bone, an orange bar one metre up and half a metre in front of the root, turned with it (`inherit_bone_rotation` and `offset_in_bone_space` on the root, ADR-0385), and three `PreviewSparks` elements, at 0, 0.4 and 0.8 s, whose bones are drawn by the bone walk `sparks` (law `walk`, steps 1 to 16, over the skin bones).
- `Models/SkinWalk/skin-walk-rig.gltf` and `SkinWalkRig.model`: a column of three bones, `lower`, `middle` and `upper`, and beside it an orange prop skinned rigidly to the joint `prop`. That joint is in the skin, and its node declares `extras.attach_point: true`: it is an attach point, not a skeleton bone (ADR-0395). `Entities/SkinWalkRig.entity` is the stand-in for the effect preview.
- `Effects/SkinWalkSparks.vfx`: on `$actor`, three `PreviewSparks` elements, at 0, 0.4 and 0.8 s, whose bones are drawn by a bone walk of law `uniform` over the skin: the column, never the prop.
- `Effects/AnchorAxesHdr.vfx` and `Particles/AnchorAxesHdrSparks.particle`: on `$actor`, two bars centred half a metre from the left hand along −Z, one in the axes of the root (`axes: root`, orange) and one in the axes of the hand (cyan); a box that grows from 0 to 2 about a pivot raised from 0 to 1 m by a `position` track; three additive sprays whose intensity is 1, 2 and 4 (colour keys of intensity 2 in the `.particle`, `color` tracks 0.5, 1 and 2 on the elements); two additive boxes of colour (1, 0.6, 0.25) and twice it. The boxes use `Models/AnchorAxesHdr/white-box.staticModel`, the geometry of `Entities/Box.staticModel` with a white image of the sample (`Textures/AnchorAxesHdr/white-box.png`); `Entities/Box.staticModel` has no texture and draws with the magenta missing material in an effect. The sprays use `Textures/soft_particle.texture`.
- `Effects/BackgroundSky.vfx`, `Models/EffectElements/sky-dome.staticModel` and `tunnel.staticModel`: around `$actor`, a sky and a turning tunnel in the background layer, priorities 0 and 1, that fade in and out behind the soldier (ADR-0415).
- `Effects/TextureFlow.vfx` and `Models/EffectElements/flow-panel.staticModel`: two panels of 1 × 2 m beside `$actor` whose arrows flow upwards by a `uv_offset` track, four tiles in two seconds, at a constant speed on one and faster and faster on the other (ADR-0414).
- `Effects/MorphShapes.vfx` and `Models/EffectElements/changing-shape`, `waving-grid` and `bursting-crystal` (`.gltf` and `.staticModel`): meshes that play the morph targets of their glTF (ADR-0410): a disc that becomes a star, a square and a clover and holds, a grid with a travelling wave that loops, and two crystals of one model that burst at different times and speeds while their vertex colours go from ice blue to a clear orange.
- `Effects/CameraFrame.vfx`, `Models/EffectElements/halo.staticModel` and `veil.staticModel`, and `Particles/CameraFrameSparks.particle`: a halo on each hand and an upright disc turned to the camera of each view, and, in the frame of that camera, a full veil with a bright edge, an emblem sized by the height of the view and sparks (ADR-0412).
- `Effects/AnchorPath.vfx`, `Models/EffectElements/dart.staticModel` and `Particles/AnchorPathComet.particle`: a dart that flies in an arc from the left hand to `$first`, an orb that sways from the right hand to `$second`, a charge kept midway between the two hands, and a comet that flies to the centre of `$first`, `$second` and `$third`, where its last particles fade out (ADR-0411).
- `Effects/LightningStrikes.vfx`: ten `beam` elements of fixed places around the origin, bolts with branches drawn from the sky to the ground by a `visible_length` track, with a texture that slides downwards; `random_seed` gives new shapes at each play. `Effects/HandArc.vfx`: two `beam` elements between the hands of `$actor`, whose bends move smoothly. Both use `Textures/EffectElements/bolt` (ADR-0416).
- `Effects/CaptureGround.vfx`, `CaptureCut.vfx` and `CaptureGroup.vfx`, each with a cutscene of the same name in `Cutscenes`, and `Models/EffectElements/cut-left.staticModel` and `cut-right.staticModel`: images of the scene shown on meshes (ADR-0568): the ground bound to `$ground`, taken from above, on the grid that waves; `$target`, taken by the camera of the view, on two halves that slide apart; the render group `party`, taken again at every render on a transparent background, on the same grid. Each cutscene waits 0.8 s, plays the effect and hides the original at the same step, then shows it again.
- `Cutscenes/AttachPoints.cutscene` and `Audio/AttachPointBip.sound`: with its role `target` bound to the `AttachPointRig` entity of `DemoWorld.world` by the entity `AttachPointBindings`, the camera looks at `tip_socket`, the arm swings, the effect plays on the socket and a short spatial beep starts there and follows it. The beep is a synthesized tone.
- `Cutscenes/ApproachCamera.cutscene`: a camera shot whose eye follows the role `subject` with an offset and whose focus follows its bone `mixamorig:Head`, then a four-second wait. It does not move `subject` itself. The entity `CameraBindings` of `DemoWorld.world` binds `subject` to `Hero` and plays `Approach` as a companion from 0 s (ADR-0383), so the preview shows the camera following the hero that `Approach` moves.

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

### The footsteps (ADR-0444)

- The `.skeletonAnim` document of `Soldier_Walk` lists its two events in the Events category of the Inspector, with their sound, bone and group, and the sound on wood on a line under each. The document plays no event sound: its world runs under the editor preview policy.
- To hear them, open `Cutscenes/Approach.cutscene`, turn on the `Sound: off` button of the transport bar (or add `--cutscene-preview-sound --keep-open` to the command above), keep the speed at x1 and press Play: `Hero` walks to `Enemy` and back on `Soldier_Walk`. With the button off, during a seek or at another speed, the steps are silent, like the sounds of the cutscene. Listen for one step at each heel strike, left then right, about two steps a second, and none once `Hero` idles. The steps follow the timeline: `Hero` turns until 0.3 s, walks from x = -2 to x = 0.5 until 1.5 s (the move is linear), stands beside `Enemy` while `Enemy` plays `Soldier_Run` until 2.2 s, walks back until 3.4 s, then idles. `Soldier_Walk` keeps looping while `Hero` stands, and is started again from 0 for the walk back. The entity `Ground` is `wood` for x below -0.8 and `grass` above, which no entry of the events names. So, on the way out, the step at about 0.6 s (x about -1.4) is the hollow knock of `FootstepWood.sound` and the step at about 1.1 s (x about -0.3) the soft, low thump of the default `Footstep.sound`; the two steps at about 1.6 s and 2.2 s, played while `Hero` stands at x = 0.5, are thumps; on the way back, the step at about 2.5 s (x about -0.1) is a thump and the step at about 3.0 s (x about -1.2) a knock (ADR-0545). These times are computed from the clip, the cutscene and the code, not measured. `Hero` has no character controller: the ground is sampled from the walk mesh under its root. Two steps in a row do not sound exactly alike (two files, a pitch and a volume range). A step never overlaps the previous one of the same soldier (group `feet`).

### The cutscene preview (ADR-0313)

- Keep **Preview world** on **Automatic**: it chooses `DemoWorld.world` because it binds `Approach`. The status line reads `Bindings: 'Bindings'.`, and the play is not `Invalid`: the roles and `reach` come from the binding.
- The preview opens in 3D (`View: 3D`), framed on `Hero` and `Enemy`. `View: 2D` switches to the front camera; the choice is remembered for the cutscene.
- `World camera` shows the play through the camera `Camera` of the world, at its 16:9 aspect.
- Select the entity `Bindings` of `DemoWorld.world`: the Inspector shows the cutscene, one list per role with the entities of the world, and `reach`. Bind `target` to `Hero`, or `self` to `<none>`, then play the preview again: the status line names the role.
- In a copy of `SkinnedAnimationSample.json` whose `FirstWorldLoaded` is `DemoWorld.world`, the Launcher stops with an `InvalidOperationException` that names the world: the game does not load a demo world.

### Companion cutscenes (ADR-0383)

```bash
CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SkinnedAnimationSample/SkinnedAnimationSample.json --open-asset Cutscenes/ApproachCamera.cutscene --cutscene-preview-play
```

- The status line reads `Bindings: 'CameraBindings'. Companions: 'Approach' from 0 s, Playing.`; the state becomes `Completed` when `Approach` ends, before the camera cutscene does.
- Turn `World camera` on: `Hero` walks to `Enemy` and back while the camera follows its head. Clicking the ruler or pressing Home in the timeline replays `Approach` with the opened cutscene.
- Select the entity `CameraBindings`: the Inspector lists the companion under **Companions**, with its cutscene and its start. A start of -1 s plays `Approach` one second ahead: at 0 s the hero is already walking.
- The preview runs on the clock of the editor world; it is not meant to match the game frame by frame.

### The rows of the timeline (ADR-0314)

- The Cutscene Timeline has a `Flow` row with the marker `contact`, then one row per role: `self → Hero` and `target → Enemy` once the preview world `DemoWorld.world` is loaded (`self` and `target` before). The clips are labelled by their clip (`Soldier_Run`); the tooltip gives the summary of the action.
- The bar of `Soldier_Run` has its clip length; stretching its right edge writes the `speed` of the clip. Dragging the bar of the first `Soldier_Walk` to the `target` row gives that clip to `$target` (wrapped in an `At` at the instant of the drop); Undo gives it back.
- Ctrl+click on two bars selects both; a drag moves them together when neither start depends on the other, and Delete removes both in one history entry.
- A right click in the empty space of the `target` row, with the `Parallel` selected, offers `Add here`: a `PlayClip` added there targets `$target`.

### A saved hierarchy in the effect preview (ADR-0363)

Work in a copy of the sample. Open `Entities/SoldierHierarchy.entity`, expand `Rig`, select `Soldier`, move it with the gizmo, save, close and reopen: the hierarchy and local transform remain. Open `Effects/SoldierFade.vfx`, select `SoldierHierarchy` as **Preview entity** and play: the soldier at its edited position fades. Restart rebuilds the preview from the saved entity. Select a different `.entity` without `Rig/Soldier` to check the missing-child diagnostic, then select `SoldierHierarchy` again. Finally run **Visual effect asset demo** as described in `docs/engine/demos-check-notes.md`.

The sample's `bound_meshes` element uses only an opacity ramp. It needs no explicit `blend` track: below full opacity the effect blends the soldier's opaque primitives with alpha by default. An explicit track is only needed to choose another mode or to blend even at full opacity.

### Effects workspace acceptance (ADR-0364, S1)

1. In a copy of the sample, open `Effects/HandSparkPreview.vfx` without a **Preview entity**. Both the viewport and Problems should report the neutral hand marker and show a framed, paused visible effect. The independent sparks must still play. Select `SoldierHierarchy`: the marker should move to the left hand and the diagnostic should disappear. Set the bone or the last segment of the child path to a missing name, check the degraded preview and its reason, then restore `mixamorig:LeftHand` and `Rig/Soldier`. Open `SoldierFade.vfx` without a stand-in to check the blocked state, then select the saved hierarchy. Orbit or zoom, advance a frame and check that the camera stays put; **Frame effect** should recenter it.
2. Open `Particles/PreviewSparks.particle`: the first visible particles should already be framed and paused. Try Play, Pause, Stop, Restart and Frame effect. After Stop, scroll the Inspector with the pointer over a curve key's numeric field: the list scrolls without editing the value or starting playback. In a copy, set **Start Delay** (seconds, below **Duration**) to `3.5` in both emitter groups, save and reload. Check the message about no visible particles within the opening preview and the fallback framing; Play should then show particles after the delay. Restore both values. Temporarily remove the particle image, check that the preview reports the missing texture, then restore the file and press Restart without reopening the editor.
3. Open `Cutscenes/UnboundPreview.cutscene` in **Automatic**. Check the empty neutral viewport, Play and scrub the timeline in both directions. Select a world manually, close and reopen the tab and check that the choice persists. Choose **Automatic** and check that the neutral world returns. Finally open `Approach.cutscene` in **Automatic** and check that it still uses `DemoWorld.world`.

### Effects hierarchy (ADR-0364, S2)

In **Hierarchy**, select **Independent sparks** in `HandSparkPreview.vfx` or the second emitter in `PreviewSparks.particle`. The Inspector opens and scrolls to the corresponding group. Switch between the two document tabs: each retains its own selection. In a copy of the effect, move a selected element up or down and undo the move; the selection follows the element rather than its row number. Selecting a row does not modify the asset.

1. In **Effect Timeline**, drag the `scale` key from 0.35 to 1 s, edit its value in the Inspector, then Undo and Redo. Try Play → Pause → Step and scrub backward and forward to a named step; compare the preview at equal steps with the same stand-in.
2. In **Particle Timeline**, drag a warm burst to another point inside the bar, select it, edit its counts in the Inspector, and Undo and Redo. Drag the right edge to extend a cycle. Shortening it past a burst is refused. In a second copy, keep the same emitter names and select a different row; switch tabs to check selection and history isolation.
3. Use Play → Pause → Step, then scrub backward and forward to the same step; compare the image and alive count. For a boundary check on a copy, set a looping emitter's delay to 0 s, duration to 0.5 s, and rate to zero. Use a burst at 0 s with count 1 and one at 0.5 s with count 2; they fire at steps 29 and 30 with counts 2 and 1 respectively. Right-click the emitter and choose **Open Size Curve in Inspector (0–1)**: its key times are fractions of particle lifetime, not seconds. Switch back to **Cutscene Timeline** and **Animation Timeline** and check they still use their own transport and history.

### Effects System Overview (ADR-0364, S3)

Open `Effects/HandSparkPreview.vfx`. The **System Overview** next to **Preview** shows the effect and its two elements. Select a node, **Anchor**, the `PreviewSparks.particle` reference, or **Tracks** to find that group in the Inspector. Select `scale` or one of its keys in **Effect Timeline** to highlight the **Tracks** row again. The particle reference names a separate document: open it from the Content Browser to edit its emitters.

Middle-drag the graph to pan, roll the wheel to zoom around the pointer, and use **Frame** or press **F** with the graph focused to fit the composition. Drag the divider to give either pane more room. Open `Effects/SoldierFade.vfx` and switch between the two tabs: each graph keeps its own framing and selection, and Preview still has its own camera and playback controls. Graph navigation and selection do not modify the asset.

Open `Particles/PreviewSparks.particle`. The two emitter nodes show Emission, Shape, Initialization, Simulation, Rendering and Curves. Select **Emission** on **Cool trailing sparks**, scrub to about 0.6 s, and set **Rate** to 0 in the Inspector. The cool sparks should disappear; Undo should restore them without moving the playhead. Select a burst in **Particle Timeline** to highlight its emitter's Emission row. Curves still use normalized lifetime in the Inspector, not the timeline's seconds ruler.

### Particle contacts and event bursts (ADR-0371)

In a copy of the project, open `Effects/ParticleContacts.vfx` and choose `SoldierHierarchy` as **Preview entity**. Select **Anchor** on a dust element, and inspect its **Project to world Y** option. Open `Particles/CasingContacts.particle` to edit the casing's **Collision** and **Sub Emitters** rows. Change restitution or Child Count and use Undo/Redo, then save, close and reopen. A target in `Local` space or a broken target identifier is reported in Problems. The preview stand-in is used to inspect the pose and binding; the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-particle-contacts) plays `Soldier_Walk` before the anchors take their poses.

The casing prism, the arrow strip and its embedded texture, and the analytical star and dust masks were made for this repository and are distributed under its MIT license. To regenerate from the repository root with Python 3:

1. Run `python Tools/generate-particle-events-sample.py <scratch-folder>` to generate the sources.
2. In your working copy of the sample, set the existing `Models/ParticleEvents` folder aside and create an empty `Models/ParticleEvents` folder. Import `casing.gltf` and `direction-strip.gltf` from the scratch folder into the empty folder using the Content Browser. The normal static-model importer copies the sources and writes the models, materials and the strip's extracted image and texture. Import into the empty folder so the editor does not rename either file to avoid a collision.
3. Close the editor for this project; run `python Tools/generate-particle-events-sample.py <sample-copy> --finalize`. This assigns stable catalog IDs, updates the references emitted by the importer together, and writes the particle assets, masks, descriptors and effect. Reopen the project to reload its catalog.

### Configurable particle rest speed (ADR-0374)

1. Open `Effects/ParticleRestSpeed.vfx` in the editor. No preview entity is required. The 15 steps/s preview opens paused on the two births at step 6. Use **Step** to reach 8: both casings spawn eight sparks. At step 9, the left casing stays on the plane; the right emits eight more sparks and ends. The [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-particle-rest-speed) labels the sides and logs each contact.
2. In a copy of the project, open `Particles/WeakBounceExplicit.particle`. In **Collision**, check **Override Rest Speed** and **Rest Speed (m/s)** (0.05). Try zero, Undo/Redo, then save, close and reopen: zero remains an explicit threshold. Turn the override off, save and reopen: it remains off, the speed input is hidden, and the asset no longer needs v4. Restore the original 0.05 before comparing the sides again.

### Billboard render pivots (ADR-0375)

Open `Effects/ParticleBillboardPivot.vfx`. At 15 steps/s, click **Restart** and then **Step** until step 5: the gold contact marker is central on the left cyan quad and centered on the bottom edge on the right. **Frame effect** should include both quads. Each quad and its marker are spawned at the same simulated contact.

Open `Particles/BillboardPivotBottom.particle` and select **Contact quad → Rendering → Billboard Pivot (size fractions)**. After resetting `(0, -0.5)` to `(0, 0)`, the gold marker returns to the center of the quad on replay. Undo, redo, save and reload; after resetting and saving, the file uses v3 again and omits the pivot. Restore `(0, -0.5)` before running the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-billboard-pivots).

### Independent particle spawn frames (ADR-0373)

1. In a copy of this sample, open `Effects/ParticleSpawnFrames.vfx` and choose `SoldierHierarchy` as **Preview entity**. Keep the preview at 15 steps/s. The two roles map to one stand-in: **Problems** reports this limit and the preview is degraded but playable. Check births at steps 0, 6 and 12 with Play, Pause and Step; Stop removes the effect and Restart returns to step zero. The editor starts in the same bind pose as the demo; it does not drive the demo's hand and body turns.
2. Select a particle element and compare **Anchor** with **Initial Velocity Frame**. Change the latter's **Follow** or set its **Bone** to `mixamorig:LeftHand` with **Child path** `Rig/Soldier`. This must not change the anchor. Undo and redo, save, then close and reopen the asset. A missing frame bone must block preview and identify the element and source. Restore the original values before running the demo.
3. Run the [catalogued demo](../../docs/engine/demos-check-notes.md#catalogued-particle-spawn-frames) to see the four follow combinations under independent hand and body poses and the separately bound aim. The editor preview cannot show that second entity's independent motion.

### Bone pose sampling (ADR-0376)

1. In a copy of the project, open `Effects/AnchorStepPose.vfx` in the Content Browser. Under **Preview**, choose **AnchorPoseRig** as **Preview entity** to bind `$actor`. Set **Steps per second** to **15** and use **Play** or **Step**. All four markers are playable, but **Problems** reports that **Step start** uses the current logical pose because the stand-in has no driven clip. Changing cadence does not produce that clip sample.
   Then choose **Soldier_Walk** as **Preview clip** and set **Clip speed** to **3**, as the demo does. The notice disappears and **Problems** reports a ready preview. The preview restarts at step 0, still paused. Use **Step**: at each step the two step-start markers (gold) take the hand at the start of the step and the logical ones (cyan) the middle of the step, so each pair separates; the fixed pair stays where the hand was at its birth, the followed pair moves with the hand. **Restart** and seeking in the Effect Timeline show the same positions at the same step. Setting **Steps per second** to **0** keeps the clip moving but brings the notice back. Choosing another **Preview entity** keeps the chosen clip, and an entity that does not have it shows it marked **(missing)**. `SoldierHierarchy` carries its skinned mesh on the child entity `Rig/Soldier`, not on itself, and the preview, like `PlayClip`, does not find it: **Problems** then reports "Preview clip 'Soldier_Walk': preview entity 'SoldierHierarchy' has no skinned mesh; the effect plays without the clip.", the bone anchors of this effect fail as well, and the preview is **Blocked**. No entity of this sample shows **(missing)** with a playable preview. None of these settings mark the effect modified or are saved.
2. Under **Anchor** on **Fixed / step start**, change **Bone pose sample** from **Step start** to **Current logical pose**, then Undo and Redo. Resetting the row has the same effect as selecting **Current logical pose**. Clear **Bone**, or change **Place on** to **Position**, then Undo once: both the binding and its pose selection are restored.
3. Save, close, and reopen with at least one marker still on **Step start**: it retains the selection and the file uses v4. Set both gold markers to **Current logical pose**, save and reopen: the file uses v1 without `bone_pose_sample`, and the step-start preview notice disappears. Restore both selections before running the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-bone-pose-sampling).

### Effects on a render clock (ADR-0378)

1. In a copy of the project, open `Effects/RenderClockImpact.vfx`. Under **Preview**, choose **RenderClockRig** as **Preview entity**, set **Steps per second** to **15**, then choose **Soldier_Run** as **Preview clip** with **Clip speed** **1**. **Problems** reports a ready preview. Use **Play** or **Step**: at step 0 the box appears at the left hand and the body takes the red tint, which fades by step 6; the dust puffs appear under one foot, then the other.
2. The editor preview has no render clock: its elements are drawn at their logic state, as before ADR-0378. The demo shows the difference between drawing at the render time of the body's clock and drawing at the logic step; see the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-effects-on-a-render-clock).

### Trails (ADR-0380)

1. In a copy of the project, open `Effects/HandTrail.vfx`. Without a **Preview entity** the preview is blocked: a trail follows a bone and has no neutral placement. Under **Preview**, choose **AnchorPoseRig** as **Preview entity**, set **Steps per second** to **15**, then choose **Soldier_Run** as **Preview clip** with **Clip loop** on. Use **Play** or **Step**: at step 0 nothing is drawn, from step 1 a ribbon follows each hand, orange and additive on the left, cyan and fading on the right. **Restart** and seeking in the Effect Timeline show the same ribbon at the same step; **Frame effect** frames the ribbons.
2. Select **Ribbon** on a trail and change **Segment lifetime (s)**, or **Appearance** and change **UV mode** or **Blend**, then Undo and Redo. A tip equal to the base, or the `subtractive` blend, is refused with its reason and adds no history entry. In **Tracks**, only `color`, `opacity`, `blend` and `visible` can be added.
3. Save, close and reopen: the file stays at version 5. See the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-trails) for the same asset at 15 and 30 steps per second.

### Dissolve (ADR-0386)

1. In a copy of the project, open `Effects/SoldierDissolve.vfx`. Under **Preview**, choose **SoldierHierarchy** as **Preview entity** and keep **Steps per second** at **15**. The preview plays to the end and stops on a soldier fully dissolved (the effect keeps its values), so it reports no visible effect. Press **Restart**: paused, it shows step 0 and the whole soldier. Press **Step** seven times: at step 7 (amount 0.5) more than half of the soldier is gone, with an orange band on every eroded edge.
2. Select the element **Dissolve soldier**: **Binding** shows **Dissolve noise cells** (8). In **Tracks**, a key of `dissolve_edge_color` has, besides the colour, a **Color (r, g, b)** row that accepts components above 1. Edit them, then Undo and Redo.
3. Save, close and reopen: the file stays at version 8. See the [runtime demo](../../docs/engine/demos-check-notes.md#catalogued-dissolve) for the same asset on three blend modes.

### Attach points and the joint picker (ADR-0381)

1. Open `DemoWorld.world` and turn on **Joints** in the toolbar of the World Viewport: the bones of each skinned model are blue segments from their parent, the points, such as `tip_socket` and the mesh node `body`, are three short yellow axes. The rig's glTF has a single top-level node, so the reader adds no root of its own. The setting is saved, and the cutscene and effect previews, which have no toolbar, follow it.
2. Open `Cutscenes/AttachPoints.cutscene`; the preview takes `DemoWorld.world`.
3. Select the `PlaySound` action. Its **Bone** row is a list: `(none)`, the joints of the rig, `tip_socket (point)` selected. The socket is drawn as a larger magenta cross, even with **Joints** off. Choosing another joint writes its name alone; `(none)` removes the key. A name the rig lacks stays, marked `(missing)`.
4. Play: the arm swings, the box and the sparks follow the socket, and the beep starts at the socket and follows it.
5. Open `Effects/AttachPointSpark.vfx` and choose **AttachPointRig** as **Preview entity** and **Swing** as **Preview clip**. Select an element: its **Anchor** **Bone** row lists the joints of the stand-in, and the cited joint is highlighted.
6. Without a pose to read, the **Bone** rows stay text fields: in a copy of the project, remove the binding from `AttachPointBindings`, or open the cutscene with no preview world.

The rig, its clip and the beep were made for this repository and are distributed under its MIT license. To regenerate them, from the repository root with Python 3: `python Tools/generate-attach-points-sample.py Projects/SkinnedAnimationSample`. Identifiers are derived from the file paths; running the script again rewrites the same files, catalog entries and demo world entities.

### Mesh rotation, mesh flipbooks and particle rows (ADR-0384)

1. Open `Effects/MeshMotion.vfx`. Under **Preview**, keep **Steps per second** at **15** and use **Restart**, then **Step**. The card, 1.2 m above the origin, turns 6, 24 and 3 degrees per step about X, Y and Z (90, 360 and 45 degrees per second), composed Ry · Rx · Rz: Z first, then X, then Y. It shows one cell per step: cells 1 to 4 twice (steps 0 to 7), then 5 to 8 twice (steps 8 to 15), then 1 again at step 16. Below it, each particle plays the 4 cells of one row, discs or squares, drawn at its birth. The particles stay over the card at every step; with a **Draw order** of 0 it covers some of them until step 24, and they all jump in front at step 25, when the farthest of them dies.

   | Step | Angles X, Y, Z (degrees) | Cell shown |
   |---|---|---|
   | 0 | 0, 0, 0 | 1 |
   | 1 | 6, 24, 3 | 2 |
   | 2 | 12, 48, 6 | 3 |
   | 3 | 18, 72, 9 | 4 |
   | 4 | 24, 96, 12 | 1 |
   | 8 | 48, 192, 24 | 5 |
   | 9 | 54, 216, 27 | 6 |
   | 16 | 96, 384, 48 | 1 |

2. Select the card element. **Tracks** holds the `rotation` track, keys in degrees; the **Flipbook** group edits its grid, its pages, its images per second and its start image. A page that does not divide the cells, or zero images per second, is refused with its reason and adds no history entry.
3. Open `Particles/MeshMotionRows.particle`: **Rendering** shows **Flipbook Animation** Single Row and **Flipbook Row Mode** Random. Save, close and reopen either file: the effect stays at version 16 and the particles at version 6.

The card, its atlas and the particle sheet were made for this repository and are distributed under its MIT license. To regenerate them, from the repository root with Python 3: `python Tools/generate-mesh-motion-sample.py Projects/SkinnedAnimationSample`. Identifiers are derived from the file paths; running the script again rewrites the same files and catalog entries.

### Root axes and bone walks (ADR-0385)

1. Open `Effects/AnchorDraws.vfx`. Under **Preview**, choose **AnchorPoseRig** as **Preview entity** and keep **Steps per second** at **15**. The orange bar stands one metre up and half a metre in front of the soldier's root, along the root's +Z.
2. Type `Drawn` in the Inspector search: each spark shows **Drawn bone**, `(not drawn yet)` until its start (steps 0, 6 and 12), then the bone it drew. Use **Restart**, then **Step**: the sparks burst on those bones. Select a spark: the 49 skin bones, the candidates of the walk, are highlighted.

   | Seed | Spark 1 (step 0) | Spark 2 (step 6) | Spark 3 (step 12) |
   |---|---|---|---|
   | 1 (saved) | rank 9, `mixamorig:LeftHand` | rank 25, `mixamorig:RightForeArm` | rank 41, `mixamorig:LeftUpLeg` |
   | 7 | rank 15, `mixamorig:LeftHandMiddle1` | rank 25, `mixamorig:RightForeArm` | rank 35, `mixamorig:RightHandMiddle3` |

   The walk starts at rank 0 and adds a step drawn in [1, 16] at each spark, modulo 49; rank r is the bone of palette r + 1. `VisualEffectBoneWalkTests.AnchorDrawsSample_DrawsTheBonesItsReadmeLists` pins this table.
3. Set **Seed** to 7 under **Effect**: the preview replays and the sparks draw the second row of the table. Undo restores seed 1.
4. In a copy of the project, turn `Entities/AnchorPoseRig.entity` by 90 degrees about Y (`"rotation": { "x": 0, "y": 0.70710677, "z": 0, "w": 0.70710677 }`) and open the effect again: the bar turns with the soldier and stays in front of him; the drawn bones are the same.
5. Under **Bone walks**, try a `step_max` below `step_min`, or **Remove** while the sparks cite the walk: both are refused with their reason, and the effect does not change.

### A bone walk that leaves out a declared attach point (ADR-0395)

1. Open `Effects/SkinWalkSparks.vfx`. Under **Preview**, choose **SkinWalkRig** as **Preview entity** and keep **Steps per second** at **15**.
2. Select a spark: `lower`, `middle` and `upper`, the candidates of the walk, are highlighted; the orange prop is not. In the **Bone** list of an anchor whose **Bone source** is **Bone**, the prop reads `prop (point)`.
3. Use **Restart**, then **Step**: the sparks burst on the column.

   | Seed | Spark 1 (step 0) | Spark 2 (step 6) | Spark 3 (step 12) |
   |---|---|---|---|
   | 1 (saved) | `middle` | `middle` | `upper` |
   | 5 | `middle` | `lower` | `upper` |

   Without the declaration both seeds would draw `lower`, `prop`, `prop`. `VisualEffectRuntimeTests.SkinWalkSample_NeverDrawsTheDeclaredAttachPoint` pins both cases.

The rig and the effect were made for this repository and are distributed under its MIT license. To regenerate them, from the repository root with Python 3: `python Tools/generate-skin-walk-sample.py Projects/SkinnedAnimationSample`. Identifiers are derived from the file paths; running the script again rewrites the same files and catalog entries.

### Anchor axes, mesh position tracks and HDR colours (ADR-0396, ADR-0397)

1. Open `Effects/AnchorAxesHdr.vfx`. Under **Preview**, choose **AnchorPoseRig** as **Preview entity**, keep **Steps per second** at **15**, then choose **Soldier_Run** as **Preview clip** with **Clip loop** on. Use **Restart**, then **Step**.
2. The two bars, half a metre long, are centred half a metre from the left hand along −Z. The orange one (**Axes** `Root`) keeps the direction of the soldier's root while the hand swings; the cyan one (**Axes** `Bone`) turns with the hand. Select **Bar in root axes**: its **Anchor** shows **Axes** `Root` next to **Inherit rotation (bone or root)** and **Offset in bone or root axes**.
3. Left of the soldier, the box grows from nothing to 2 m in 2 s while its centre, the pivot of the `position` track, rises from the ground to 1 m: its bottom face stays on the ground. At step k (15 steps per second) its size is k / 15 m and its centre k / 30 m high. Its **Tracks** show **position** with keys labelled **Pivot (m)**.
4. Right of the soldier, at 1.2 m, the three sprays have the same particles with intensities 1, 2 and 4: each gives twice the light of the one before, until a channel reaches 1 on an 8-bit target. Below them, the second additive box is twice as bright as the first. In the legacy colour pipeline the view draws into an 8-bit target, so a channel above 1 is clamped there; with the linear pipeline the values above 1 reach the HDR target.
5. Select a `color` key of a spray or of an additive box: the HDR picker shows the value with its intensity, and a value above 1 is kept. Open `Particles/AnchorAxesHdrSparks.particle`: under **Curves**, the colour keys of **Color Lifetime** show their colour (96, 64, 24) times their intensity 2, about (0.75, 0.5, 0.19).
6. Save, close and reopen both files: the effect stays at version 10, the particle effect at version 7.

The files are written by `Tools/generate-anchor-axes-hdr-sample.py`: from the repository root, `python Tools/generate-anchor-axes-hdr-sample.py Projects/SkinnedAnimationSample`. Identifiers are derived from the file paths; running the script again rewrites the same files and catalog entries.
