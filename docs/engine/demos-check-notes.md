# Demos: what to check by eye

> **Status:** Implemented
> **Verified against:** `225eafe42`; driven camera demo in [T3.1](../tasks/render-commit-reads-tasks.md#phase-3--démo-documentation-et-vérification)
> **Verification:** manual check missing
> **Summary:** What to look at, which keys to press and which harness environment variables to set when judging a `CasaEngine.Demos` demo by eye (cutscenes, environment, skinned mesh, rigid character, texture flipbook and bone attachments, PBR, shadows, colour settings).
> **Code:** `CasaEngine.Demos/Demos/*Demo.cs`, `CasaEngine.Demos/Content/demos-input.buttonsMapping`

Notes for the demos whose result is judged by looking at them. Each demo's controls and the things to look at are also
on its sheet, on the main screen of `CasaEngine.Demos` and in the in-demo help panel (F1): see
[demos-main-menu.md](demos-main-menu.md).

Start a demo directly with `CASAENGINE_START_DEMO=<title>`, from the output folder of `CasaEngine.Demos` (the current folder
must hold `Content/DemosGame.json`; the catalogue of demos and samples is [demos-and-samples.md](demos-and-samples.md)).

## Cutscene MoveTo demo

The red cube leaves the blue marker and reaches the yellow one, driven by the asset
`Content/Cutscenes/move_to_direct.cutscene`.

- Space restarts the cutscene from the start, S stops it, R puts the actor back on the start marker and restarts the cutscene (action `Cutscene.Reset`).
- Check: the cube visibly moves; a manual stop leaves no stale state; the control mode is restored; a restart works.

## Cutscene NavigateTo demo

Same scene, with the asset `Content/Cutscenes/navigate_to_grid.cutscene`. The cube holds a real `NavigationGrid2D` in
its `NavigationAgentComponent`, so the movement goes through the cutscene action `NavigateTo`, the navigation agent
and the `CharacterControllerNavigationDriverComponent`.

- Same keys as the MoveTo demo.
- Check: the cube follows the path; a manual stop works; control returns to the player; a restart leaves nothing
  behind.

## Cutscene roles demo

One asset, built in code, plays on two cubes at once: it declares the role `attacker`, and its `MoveTo` targets `$attacker`.
Each cube is bound to the role by its own play, and each play runs on its own extra director of the world
(`WorldRuntimeSystems.CreateCutsceneDirector`). The red cube is faster than the blue one.

- Same keys as the MoveTo demo; they act on both cubes. R puts both cubes back on their start marker and restarts.
- Check: both cubes walk towards the yellow marker, the red one arrives first (its clock is its own); each cube flashes gold
  when its `Event` action raises `arrived`, then returns to its colour 1.2 s later (`done`); a stop halts both; a restart
  leaves nothing behind.
- The log (`log.txt` in the current folder of the launch, the output folder when started from it) holds one line per event: `[CutsceneRolesDemo] Red: event 'arrived' payload 'gold' at 2,25 s`.

## Cutscene gestures demo

One generic attack, built in code as a cutscene asset, plays on two pairs of skinned actors (an attacker and a target, the same
model asset) at the same time. The asset declares the roles `attacker` and `target` and the play parameter `reach`. The front
pair is played by the world's own director with a reach of 0; the back pair, whose target is bigger, by an extra director
(`WorldRuntimeSystems.CreateCutsceneDirector`) with a reach of 1.5 m. The actors have no dynamic body and no character controller.

- Same keys as the MoveTo demo; they act on both pairs. R puts the actors back on their start pose and restarts. Each pair also
  starts again by itself 1.5 s after its play has completed.
- Check, in each pair: the attacker turns towards its target (0.3 s); it walks up to it with the walk clip, and stops 1 m from
  it in the front pair and 2.5 m from it in the back pair (the visible effect of the `reach` parameter); it plays the run clip once
  as its attack; 0.1 s into the clip, the `hit` event makes the target jump to a held pose (the one frame `TPose` clip,
  started by the demo code); after the run finishes, the attacker steps back 0.8 m and returns to its start position and
  rotation; a stop halts both plays where they are, and a
  restart leaves nothing behind.
- When the attack lands, a click is played on the head of the target (`PlaySound` with `entity`, `bone: "mixamorig:Head"` and
  `follow`, ADR-0317). Its asset, `cutscene_hit_spatial`, is spatial (inverse distance clamped from 2 m) and a listener sits on
  the camera: check that the click of the front pair is louder than the one of the back pair, and that both come slightly from the right
  of the picture, where the targets stand. The PCM `cutscene_hit.wav` is trimmed from `menu_screenclick.wav` and has a 1.5 ms
  fade-in. The model has no attack or hit clip, so `Run` stands for the attack and `TPose` for the reaction. The cue at 0.1 s
  is the most forward (-Z) joint position of either hand or foot over the interpolated clip: the right hand at -0.491 m.
- The on-screen text and the log (`log.txt` in the current folder of the launch) hold one line per event with the clock of its play:
  `[CutsceneGesturesDemo] Front (world director): 'hit' at about 1,0 s, reach 0,0 m`; the events are `arrived`, `hit` and `done`.
  The log also records when `Run` starts and ends and when the recoil starts.

## Cutscene entity presence demo

Two skinned entities, hidden at the start, appear, fade out and come back, driven by one cutscene asset built in code on the
world's director (ADR-0346): `SetVisible` hides both for 0.8 s, then shows them in the same frame; after 1 s a `Parallel` fades
both to 0 over 2 s with `FadeEntity`, 0.5 s later another one fades both back to 1 over 2 s. The left entity uses the defaults
(`Alpha`, `NearestLayer`); the right one `Additive` with `AllLayers`.

- R or Space restarts the play, S stops it where it is, and it starts again by itself 1.5 s after it has completed. A restart puts
  both entities back to their normal look first.
- Check: nothing is drawn for the first 0.8 s; both entities appear in the same frame, already moving (their idle clip runs while
  they are hidden); the left one fades evenly, its body keeping one intensity where an arm crosses it; the right one glows more
  where it covers itself, and its additive fade dims it to nothing; when both are back at 1 they look and cast their shadow as
  before the fade (no lingering transparency). The shadow of an entity goes as soon as its first fade starts and returns at the end.
- The on-screen text shows the events `appeared`, `faded out` and `faded in` with the clock of the play, and the opacity and
  blend mode of both entities; the log holds the same events (`[CutsceneEntityPresenceDemo] 'faded out' at about 3,8 s`).
- Not checked by a launch: the demo is built with the solution; the author's view of it is still to do.

## Cutscene camera follow demo

A skinned model walks six metres away along a line, posed by a director on a game-driven clock at 15 steps per second
(`WorldRuntimeSystems.CreateCutsceneDirector(15)`, advanced by the demo with `CutsceneDirector.Step()`), and the camera plays a
track of offsets from the head bone of the model (`PlayCameraTrack` with `follow` and `bone`, ADR-0347), played by the director of
the world. The track (`Content/Cameras/follow_dolly.cameratrack`) keeps the camera behind the head, in world axes, and dollies it
in and out over 8 s.

- Space restarts the play, S stops it where it is, I (`Ik.Toggle`) turns the render interpolation off and on. The play starts
  again by itself 20 steps after the model has walked its line.
- The demo builds the supported order of the commit (ADR-0350, ADR-0347): the model steps before `World.Update`, the world updates
  the camera entity (which poses the camera from the logic pose of the bone), and the demo commits the clock in
  `Demo.PostUpdate`, after `World.Update`. The bone, the model and the camera are captured by the same commit. The camera root is
  attached to the clock by the demo (a director attaches the models it poses, never a camera).
- Check, interpolation on: the model stays at the same place on the screen and the scenery (pillars, ground) slides past
  smoothly; the camera does not shake against the model while it dollies. Interpolation off (I): the scenery and the model
  move by whole steps, 15 times per second, and the model stays at the same place on the screen (the camera follows the same
  step). A camera that stayed one commit late would shake against the model by up to a step of travel when the frame time
  is irregular; that is the counter-example the tests measure, not what this demo shows.
- The on-screen text gives the logic positions of the bone and of the camera and their difference (the offset of the key,
  in world axes: its z moves from 3.4 to 2.4 and back); the log holds `[CutsceneCameraFollowDemo] 'walked' at step 90 (6,000 s)`
  at each play. Checked on 2026-12-14 by two launches (one of 18 s, one of 17 s, two plays each; screen captures of the
  interpolated view), no warning or error in the log. The smoothness, on and off, is still to be seen by eye.

## Cutscene driven camera demo

Choose it under **Cutscenes**, or launch with `CASAENGINE_START_DEMO="Cutscene driven camera demo"` from `CasaEngine.Demos/`.
The demo runs at 15 logic steps per second and targets 60 drawn frames per second (the HUD shows the measured rate).
Space restarts the current mode, S stops it, and R switches modes and restarts. Completed plays restart after a short pause.
M toggles the camera's render-time track sample and the cyan disk's draw-only binding together (on by default).
I toggles all render interpolation independently, to show the logic steps directly.

- **Driven (default):** the model runs six metres in three seconds, jumps three metres sideways and turns -90 degrees
  with an instant `MoveBy`, then runs four metres in its new direction. One camera plays three named tracks in sequence:
  `driven_side_tracking`, `driven_follow_orbit` (head follow) and `driven_front_hold`. Check the cyan reticle on the head
  in all three views. Watch the follow through the jump at step 45 and the cuts into the second and third pieces at
  steps 31 and 77; no frame should slide from the outgoing view into the new one. Restart with M off to compare the
  earlier camera path while still drawing the interpolated model. The director poses the camera after the model; the
  demo commits that step on their shared clock with synchronous skinned pose capture. Before the third piece, the HUD
  briefly marks the final interval where the track has already ended in logic and reports the distance between the
  drawn eye minus the current key offset and the drawn head. With M on these positions still agree.
- **Standalone (R):** the model runs in place and the camera plays its own `driven_demo_optics` Hermite track independently
  of the director. After step 19 the demo holds one due commit, then advances the autonomous track once and commits the
  caught-up steps at their distinct dates before drawing. The HUD keeps the batch dates and shows its current alpha, drawn
  and logic eye, FOV (degrees), near plane and far plane. With M on the draw uses the dated track interval; with M off the
  catch-up commits capture the same camera pose and the optics read logic. The cyan reticle always marks the drawn head.
- **Foot placement (either mode):** the orange disk stays at the latest logic left-foot XZ in model space. With M on the
  smaller cyan disk's standard skinned submission uses the drawn foot XZ instead; with M off the disks share their logic
  XZ. The HUD shows the drawn joint and the unchanged logic XZ. Their separate heights keep both colors visible when
  they coincide.
- For captures, use `CASAENGINE_DRIVEN_CAMERA_STANDALONE=1` to start in standalone mode or
  `CASAENGINE_DRIVEN_CAMERA_RENDER_SAMPLE=0` to start with both opt-ins off, together with the usual
  `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`. Use a live pass to judge fluidity
  and the cuts; a single image shows only the state at capture.

## Cutscene camera shot demo

Launch it with `CASAENGINE_START_DEMO="Cutscene camera shot demo"`, from `CasaEngine.Demos/`. Two skinned characters (one idle, one
running in place) are framed by `CameraShot` actions (ADR-0355) in one cutscene built in code, played by a director on a
game-driven clock (5 steps per second, advanced by the demo with `CutsceneDirector.Step()`). Shot 1 cuts to the first character
(step 0), shot 2 eases to the second character over 2 s (step 8), shot 3 follows the right hand of the second character with the
focus while the eye moves in a line and reads its anchor once (step 23), and shot 4 is a damped return to a fixed
rest pose (step 43). Its half-life is one step, so the gap to the rest eye halves at every step. The play starts again by itself 20 steps
after it has completed.

- Space restarts the play and alternates clip anchor sampling (not track sampling), S stops it where it is, I (`Ik.Toggle`)
  turns the render interpolation off and on.
- Check: the cut at step 0 is a cut (no slide); the ease starts and ends slowly; in shot 3 the focus follows the swinging hand;
  in shot 4 the on-screen gap to the rest eye halves from step to step (interpolation off, I, shows it step by step) until the camera
  lands on the rest pose. The log holds `[CutsceneCameraShotDemo]` lines for the four shots and `'at rest'`.
- The original demo was seen and accepted by the author on 2026-12-15.

## Visual effect asset demo

Launch it with `CASAENGINE_START_DEMO="Visual effect asset demo"`, from `CasaEngine.Demos/` (ADR-0351, `EffectAssetDemo.cs`). Three
effects are shipped as `Content/Effects/*.vfx` files, read from those files and played by a
director on a game-driven clock of 15 steps per second (`CutsceneDirector.PlayEffect`, advanced by the demo with
`CutsceneDirector.Step()`; the world never advances them). The play starts again by itself 20 steps after it has ended.

- Left, `CharacterFade` ([ADR-0361](../decisions/0361-visual-effects-target-child-entities.md)): the smaller skinned `Companion`
  is a child of the character bound to `$character`. Only the child takes a red tint and fades from opacity 1 to 0 at step 14
  (`bound_meshes` with `child_path`, an `alpha` blend track and `keep_at_end`). The parent stays at opacity 1. The glowing marker uses a mesh anchor with the
  same `child_path`; it travels sideways with the parent and bobs with the child. The demo restores the child's opacity on replay.
- Centre, `ExpandingGlow` (`mesh`): a sphere with vertex colours, additive and without lighting, grows from 0 to 3 times its size
  from step 0 to step 13 (`scale`, multiplied by the play parameter `size`, 1 by default) while `opacity` goes from 1 to 0; 14 steps.
- Right, `ImpactSparks`: a textured box (`mesh`, alpha blend) grows from 0.5 to 1.5 and fades to 0.2 over 14 steps; an impact ring
  (`particles`, 5 images in a flipbook at 7.5 images per second, so images 0, 0, 1, 1, 2, 2, 3, 3, 4, 4 over 10 steps, drawn in front
  of the box by the camera offset `impact_offset`); and, from step 2, sparks (`particles`, 15 per second for 14 steps, so one per step
  from step 2 to step 15, each living 8 steps, flipped in X and in Y with probability 0.5, drawn from the seed 7 passed as the play
  parameter `seed`). The effect lasts 24 steps, until the last spark has died.
- Top, `ProjectileRibbon` ([ADR-0409](../decisions/0409-particle-ribbons-and-stretched-billboards.md)): a small glowing ball (`mesh`)
  crosses the view from left to right along an arc in 16 steps, followed by a ribbon (`trail` in mode `line` with
  `source_element`) that starts on the ball, thins out, jitters, fades from yellow to red and dies out 0.4 s after the ball ended.
- Front, `ArcSmoothing` ([ADR-0418](../decisions/0418-smoothed-trails.md)): two small balls describe half a circle of 1 m of
  radius in six steps of 30 degrees. The line behind the left one is made of straight segments; the one behind the right one has
  `smoothing` and is round, through the same samples.
- Space plays again, S pauses and resumes the clock, R advances it by one step while it is paused.
- Check: the log (`log.txt` in `CasaEngine.Demos/`) and the screen give one line per step. Pause or step through the first 15 steps.
  At steps 0, 7 and 14 the parent and child opacities are `1/1`, `1/0.5` and `1/0`. While visible, the marker has the same world X
  as the child and its Y is 1.65 units higher. The glow scale is `3 * step / 13` and its opacity `1 - step / 13`, ending at 3 and 0 at step 13;
  the impact image is 0, 0, 1, 1, 2, 2, 3, 3, 4, 4 then none; the sparks alive are 1 at step 2, up to 8 from step 9 to step 15, then
  7, 6, 5, 4, 3, 2, 1 and 0 at step 23. Each play after the first ends with the line `same sparks as the first play`: the
  sum of the positions of the sparks at each step is compared with the one recorded in the first play.
- `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=<n>` pauses the clock when the first play reaches step n, so that a capture shows that step
  (`CASAENGINE_CAPTURE_SCREENSHOT_PATH`, `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`).
- Limit: the models, the textures and the two particle systems the effects name are made by the demo and held in the asset manager
  under fixed ids. The `.vfx` files name them but the editor cannot resolve them, so opening these files in the editor lists the
  effect, its elements and its tracks and edits them, but the preview of a mesh or particle element cannot load its asset.
- Preview check with catalogued assets (not the three demo files): choose a stand-in with the named child and play the effect.
  Choose one without that child and check that the preview reports the missing segment rather than playing on the parent.
- Checked on 2026-12-16 with captures at steps 7 and 14 and a complete replay. At step 14 the parent and marker are still visible
  and the child is fully transparent; the second play reports `same sparks as the first play`. Author acceptance is pending.

### Catalogued particle contacts

Set `CASAENGINE_PARTICLE_EVENTS_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy) and launch **Visual effect asset demo** from `CasaEngine.Demos`. This selects `ParticleContacts.vfx` and its dependencies from that folder's catalog instead of generating demo effects in memory.

- Use the same Space / S / R controls. `Soldier_Walk` is sampled at the game clock's step before each `.vfx` update. At step 6 (0.400 s), the hand emits a colored casing and eight sparks. Step 12 (0.800 s) shows the first group of eight age-zero contact sparks at the ground cross; the casing has already bounced onward. Step 18 (1.200 s) shows the second spark group and no casing. The crosses come from newborn contact particles, not from demo physics.
- The three dust takes originate on the same world-Y plane under the sampled hand. The two blue arrows are textured mesh particles: horizontal, stationary and at different seeded yaw angles. The separate star on the right is a legacy billboard. On replay the trace and captured poses repeat.
- Set `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` to `6`, `12`, or `18` for a still. Unset the variable to observe the entire replay and `same trace as the first play` in the log. Unset `CASAENGINE_PARTICLE_EVENTS_SAMPLE` to return to the original demo.
- In the editor, use a copy of the sample and choose `SoldierHierarchy` as the effect's **Preview entity**. Open the casing particle asset and edit **Collision** or **Sub Emitters** using Undo/Redo, then save and reopen the copy. The stand-in preview is not the runtime's animated shot. See the [sample README](../../Projects/SkinnedAnimationSample/README.md#particle-contacts-and-event-bursts-adr-0371).

### Catalogued particle rest speed

Set `CASAENGINE_PARTICLE_REST_SPEED_SAMPLE` to the absolute sample folder or a copy of it and launch **Visual effect asset demo**. This plays `Effects/ParticleRestSpeed.vfx` at 15 steps/s. Leave `CASAENGINE_PARTICLE_SPAWN_FRAME_SAMPLE` unset to select this variant.

- Set `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=8` to hold the first play at the first contact. Both casings are still alive and each emits eight sparks at world Y `0.02`. Press R for step 9: only the right casing (`0.05 m/s`) emits a second burst at its contact point and disappears. The left casing (automatic threshold) stays on the plane. The HUD and `log.txt` count the bursts separately.
- Space restarts, S pauses or resumes, and R advances one step while paused. Unset the pause and sample variables to return to normal. For the authoring steps, see the [sample README](../../Projects/SkinnedAnimationSample/README.md#configurable-particle-rest-speed-adr-0374).

### Catalogued billboard pivots

Set `CASAENGINE_PARTICLE_BILLBOARD_PIVOT_SAMPLE` to the absolute sample folder or a copy of it, and launch **Visual effect asset demo**. `Effects/ParticleBillboardPivot.vfx` draws two identical contacts at 15 steps/s. Set `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=5` to hold the first play at contact. The gold mark is at the center of the left cyan quad, and at the midpoint of the bottom edge on the right. The log records newborn quad and marker positions. Space restarts, S pauses or resumes, and R advances one step while paused. The [sample README](../../Projects/SkinnedAnimationSample/README.md#billboard-render-pivots-adr-0375) describes the same assets in the editor.

### Catalogued particle spawn frames

Set `CASAENGINE_PARTICLE_SPAWN_FRAME_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy). From `CasaEngine.Demos`, launch **Visual effect asset demo**. This selects `Effects/ParticleSpawnFrames.vfx` and its catalogued dependencies and leaves the contacts sample unchanged. The clock is 15 steps per second. Space stops the current effect and starts it again; S pauses/resumes and R steps while paused. `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` can hold the first play at step `6` or `12`.

- At step 0, each group launches along world +X at 2 units/s. At step 4 only the left hand changes pose: at step 6 the followed origins have moved, but all initial velocities still point along +X.
- At step 10 the body turns from +X toward +Z and the separate aim turns from +X toward +Y. The step-12 trace lists the third births: frozen frames still launch along +X, followed body frames along +Z, and the separately bound aim along +Y. Frozen origins stay at the first origin of their group. The first sparks are still visible at step 12 and keep their +X velocities. Compare the `p` and `v` values on screen or in `log.txt`.
- Let two plays finish to compare their traces (`same trace as the first play`). Press Space during playback: the logged active effect count must go from 1 to 0 before the new play. Unset the sample and pause variables to return to normal.
- For the same asset and initial pose in the editor, see the [sample README](../../Projects/SkinnedAnimationSample/README.md#independent-particle-spawn-frames-adr-0373). The editor aliases both roles to one stand-in and does not run the hand/body/aim steps that this demo drives.

### Catalogued bone pose sampling

Set `CASAENGINE_VFX_ANCHOR_STEP_POSE_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy), set `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=0`, and launch **Visual effect asset demo** from `CasaEngine.Demos`. It opens `Effects/AnchorStepPose.vfx` and uses a 15 steps/s clip director that publishes the step-start pose before the effect reads. The walking clip plays at 3× speed to make the hand movement easier to see.

- At step 0, gold markers take the hand pose at clip time zero; cyan markers take the logical pose from the middle of that step. Display offsets separate the markers and keep them clear of the rig; the HUD and log report the actual joint positions without those offsets.
- Press **R** once. The upper pair (fixed) stays where it was born; the lower pair (followed) moves to the two poses of the next step. **S** pauses or resumes, and **Space** restarts. Clear the sample and pause variables to return to the original demo.
- The [sample README](../../Projects/SkinnedAnimationSample/README.md#bone-pose-sampling-adr-0376) describes opening this same asset in the editor. The stand-in displays the logical pose for both colors because it does not drive a clip.

### Catalogued effects on a render clock

Set `CASAENGINE_VFX_RENDER_CLOCK_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy) and launch **Visual effect asset demo** from `CasaEngine.Demos` ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)). It plays `Effects/RenderClockImpact.vfx` on `Entities/RenderClockRig.entity`. The demo attaches the body to a render interpolation clock of 15 steps per second (ADR-0350) and advances that clock itself (`AdvancesWithWorld = false`); the effect director has no clock. Each frame, the demo steps the logic and the effects, then commits.

- The body idles until step 5. At step 5, `Soldier_Run` starts from its first key, far from the idle pose, and the effect starts: a gold box fixed at the left hand (`follow: false`), a red tint flash on the body (`bound_meshes`, `tint_amount` from 0.85 to 0 in 0.4 s), and dust puffs under the left and right foot in turn at 0.2, 0.47, 0.73 and 1.0 s.
- Space replays. S pauses or resumes: paused, the logic stops and the drawing is held at `Alpha` 0.5, or at `CASAENGINE_EFFECT_DEMO_FREEZE_ALPHA` (from 0 up to, but not including, 1), unless it is already past that value. R, while paused, finishes the interval, advances one step, commits and holds again. `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=5` or `6` holds the first play just after commit 5 or 6.
- The screen gives `Alpha` and the drawn step of the body and of the effect. The body is drawn at `step - 1 + Alpha`. The effect has the same value when its elements are on the body's clock, and shows the logic step otherwise.
- Check: held after commit 5, the body is halfway between the idle pose and the first key of the run, and neither the box nor the tint is drawn. Held after commit 6, the box appears at the hand of the step 5 pose and the tint is at full strength. Each play after the first ends with `same trace as the first play` in `log.txt`.
- Before and after: the demo uses only APIs that existed before ADR-0378. Applied to the engine before it, the run held after commit 5 already shows the box and the full tint while the body is still halfway: the effect is drawn one step ahead of its body.
- Checked on 2026-12-20, with captures held at steps 5, 6 and 12 at `Alpha` 0.500, on this engine and on the engine before ADR-0378. Author acceptance is pending.
- The [sample README](../../Projects/SkinnedAnimationSample/README.md#effects-on-a-render-clock-adr-0378) describes opening the same asset in the editor.

### Catalogued trails

Set `CASAENGINE_VFX_TRAIL_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy) and launch **Visual effect asset demo** from `CasaEngine.Demos` ([ADR-0380](../decisions/0380-visual-effect-trail-element.md)). It plays `Effects/HandTrail.vfx` on `Entities/AnchorPoseRig.entity` while a clip director that samples the step-start poses runs `Soldier_Run` in a loop, stepped before the effect at every step. The clock runs at 15 steps per second; set `CASAENGINE_VFX_TRAIL_STEPS_PER_SECOND=30` for 30 (any other value gives 15).

- The left hand draws an additive orange ribbon with `Textures/trail_gradient.texture` stretched along it; the right hand an alpha cyan ribbon whose `age_color` fades to transparent black. Each segment lives 0.4 s after its newer sample, so 6 segments at 15 steps per second and 12 at 30.
- `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=0` holds the first play at step 0: one sample per hand, no segment, nothing drawn. Press R once: one segment per hand. Step 8 at 15 (step 16 at 30, the same time) shows the whole ribbon of 0.4 s. Space replays, S pauses or resumes, R advances one step while paused.
- The screen and `log.txt` give, at each step, the box of the living segments of each trail. The effect lasts 2 s; each play after the first ends with `same trace as the first play`.
- Checked on 2026-12-21 with captures held at steps 0, 1 and 8 at 15 steps per second and at step 16 at 30, and complete replays at both rates. Author acceptance is pending.
- The [sample README](../../Projects/SkinnedAnimationSample/README.md#trails-adr-0380) describes opening the same asset in the editor.

### Mesh motion sample

`Effects/MeshMotion.vfx` of `Projects/SkinnedAnimationSample` ([ADR-0384](../decisions/0384-effect-mesh-rotation-flipbook-and-particle-rows.md)) is checked in the editor preview, at 15 steps per second: a numbered card turned on three axes by a `rotation` track and animated by a mesh `flipbook` of two pages of 4 cells, and particles that play one row each. The [sample README](../../Projects/SkinnedAnimationSample/README.md#mesh-rotation-mesh-flipbooks-and-particle-rows-adr-0384) gives, for steps 0, 1, 2, 3, 4, 8, 9 and 16, the expected angles and the expected cell.

- The card turns 6, 24 and 3 degrees per step about X, Y and Z; it shows cells 1 to 4 twice, then 5 to 8 twice, then 1 again at step 16.
- Each particle keeps its row, discs or squares, for its whole life; the two rows appear among the particles of one play.
- The particles stay over the card at every step: the effect has a draw order of 1 ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).
- Captures of the editor preview at the eight steps were made on 2026-12-22 for the author's acceptance, which is pending.

### Anchor draws sample

`Effects/AnchorDraws.vfx` of `Projects/SkinnedAnimationSample` ([ADR-0385](../decisions/0385-effect-anchors-root-axes-and-bone-walks.md)) is checked in the editor preview with **AnchorPoseRig** as **Preview entity**, at 15 steps per second: an orange bar one metre up and half a metre in front of the root of the soldier, turned with it, and three sparks that draw their bone from the walk `sparks` (law `walk`, steps 1 to 16, over the 49 skin bones). The [sample README](../../Projects/SkinnedAnimationSample/README.md#root-axes-and-bone-walks-adr-0385) gives the bones expected for seeds 1 and 7.

- With the stand-in turned by 90 degrees about Y in a copy of the project, the bar turns with the soldier and stays in front of him; the drawn bones do not change.
- The **Drawn bone** row of each spark shows `(not drawn yet)` before its start (steps 0, 6 and 12), then its bone; the sparks burst on those bones.
- Captures of the editor preview at steps 0, 2, 8 and 14, for the two orientations and the two seeds, were made on 2026-12-22 for the author's acceptance, which is pending.

### Anchor axes and HDR colours sample

`Effects/AnchorAxesHdr.vfx` of `Projects/SkinnedAnimationSample` ([ADR-0396](../decisions/0396-effect-anchor-axes-and-mesh-position-tracks.md), [ADR-0397](../decisions/0397-hdr-colours-for-effect-meshes-and-particles.md)) is checked in the editor preview with **AnchorPoseRig** as **Preview entity** and **Soldier_Run** as **Preview clip**, at 15 steps per second. The [sample README](../../Projects/SkinnedAnimationSample/README.md#anchor-axes-mesh-position-tracks-and-hdr-colours-adr-0362-adr-0363) describes what to look at.

- Two bars centred half a metre from the left hand along −Z: the orange one keeps the axes of the root, the cyan one turns with the hand.
- A box that grows from 0 to 2 m about a pivot raised from 0 to 1 m: at step k its size is k / 15 m and its centre k / 30 m high, its bottom face on the ground.
- Three additive sprays of intensity 1, 2 and 4, and two additive boxes of colour (1, 0.6, 0.25) and twice it: each step of intensity doubles the light until a channel reaches 1 on an 8-bit target. The legacy colour pipeline draws into the target of the view, 8-bit, where the values above 1 are clamped; the linear pipeline keeps them in its HDR target.
- The same sample plays in **Visual effect asset demo** without the editor: set `CASAENGINE_VFX_TRAIL_SAMPLE` to the absolute sample folder and `CASAENGINE_VFX_SAMPLE_EFFECT=AnchorAxesHdr`. The effect plays on **AnchorPoseRig** running **Soldier_Run** at 15 steps per second, and the log gives the position and the scale of each element at each step. `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` holds a step and `CASAENGINE_DEMO_COLOR_PIPELINE` (`Legacy` or `LinearHdr`) chooses the pipeline. `CASAENGINE_EFFECT_DEMO_CAMERA` (six numbers: eye x, y, z, then target x, y, z) frames the camera; it works for every sample of the demo.
- Author acceptance is pending.

### Effect element samples

The effects below, of `Projects/SkinnedAnimationSample`, are written by one script, `Tools/generate-effect-element-samples.py`. Each plays in the editor preview with **AnchorPoseRig** as **Preview entity** and **Soldier_Run** as **Preview clip**, at 15 steps per second, and in **Visual effect asset demo**: set `CASAENGINE_VFX_TRAIL_SAMPLE` to the absolute sample folder and `CASAENGINE_VFX_SAMPLE_EFFECT` to the name of the effect; `CASAENGINE_EFFECT_DEMO_PAUSE_STEP` and `CASAENGINE_EFFECT_DEMO_CAMERA` work as for the sample above. The author accepted LightningStrikes, HandArc and AnchorPath on 2027-01-01; acceptance of the others is pending.

- **BackgroundSky** ([ADR-0415](../decisions/0415-effect-meshes-draw-in-the-background-layer.md)), camera `0,1.2,-4,0,1.1,4`: a dusk sky fades in over the background of the view in 9 steps, then a tunnel of light opens in front of it from step 15 and turns; both stay behind the soldier and the ground, although the wall of the tunnel is nearer than they are. The tunnel fades out by step 54, the sky by step 57.
- **TextureFlow** ([ADR-0414](../decisions/0414-effect-meshes-animate-their-texture-coordinates-and-take-a-run-time-texture.md)), camera `0,1.5,-3.6,0,1.1,0`: two panels beside the soldier whose arrows go up. On the panel at +X they move by the same distance at every step, 4/30 of a tile; on the panel at −X they start still and end twice as fast. Both have gone up by four tiles at the end.
- **MorphShapes** ([ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md)), camera `0,2.2,-4.2,0,0.8,0`: at +X a disc is a star at step 6, held to step 12, a square at step 18, held to step 24, a clover at step 30, held to the end. Around the soldier a grid waves and loops every second without a jump. At −X a crystal stays whole for 12 steps, then its faces fly apart while they turn to a clear orange; the smaller one below, the same model, starts at step 9 and plays twice as fast.
- **CameraFrame** ([ADR-0412](../decisions/0412-effect-elements-face-the-camera-or-sit-in-its-frame.md)), with one view, then with `CASAENGINE_EFFECT_DEMO_SPLIT=1`, which adds a second view whose camera is turned by 110 degrees: in each view the halos of the two hands are round, the one of the left hand turning in the plane of the image, and the green disc above the soldier stays upright. The bright edge of the veil touches the four sides of each view from step 9 to step 21. The emblem at the bottom turns without being skewed, and the blue sparks stay in front of the camera.
- **AnchorPath** ([ADR-0411](../decisions/0411-effect-elements-travel-between-two-anchors.md)), camera `6.5,3,-2,0,1,-1.7`; the demo adds three posts, `$first`, `$second` and `$third`. A dart flies from the left hand to the first post in 18 steps: it points up at the start, level at the top of its arc, down at the arrival. A blue orb sways from the right hand to the second post at 3 m/s, without any sway at both ends, and stays there until step 39. An orange charge grows midway between the two hands, which run. From step 24 a green comet goes in a curve to the centre of the three posts and leaves its particles behind it; the emission stops at the arrival, on step 38, and the last particles fade out by step 46. In the editor, the three posts are one entity: choose a **Preview end entity**.
- **LightningStrikes** ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)), camera `0,4,-14,0,3.5,0`: ten bolts fall around the soldier in under two seconds, one every 0.12 s. Each is drawn from the sky to the ground in 0.2 s, has three branches at most as it grows, carries a shimmer downwards and fades out by 0.6 s. No two bolts are alike, and each play of the demo gives new ones (`random_seed`); the editor preview keeps the same ones until **Seed** changes.
- **HandArc** ([ADR-0416](../decisions/0416-visual-effect-beam-element.md)), camera `0,1.4,-2.2,0,1.1,0`: two electric arcs join the two hands and follow the run. Their ends stay on the hands while the bends move smoothly; the thin arc strays further than the bright one.

### Captured images sample

Set `CASAENGINE_VFX_CAPTURE_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` and launch **Visual effect asset demo** from `CasaEngine.Demos` ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)). Four cutscenes play at once, at 15 steps per second on a render clock. Each plays an effect at step 13 and hides at that step what the effect shows. From left to right:

- **Blue tile, orange tile**: one effect, `CaptureGround.vfx`, on two grounds. Each rises, waves with its own checks, comes down and becomes the tile again at step 49.
- **Entity cut in two**, `CaptureCut.vfx`: the soldier stands, then its picture parts along a slanted line in 8 steps, faster at the start, and vanishes at step 25. The soldier is back at step 37.
- **Group on a surface**, `CaptureGroup.vfx`: two soldiers, one running, one walking, go on moving in a picture that waves. They are back at step 49.

Check that at steps 13, 37 and 49 nothing blinks: neither an empty image, nor the original and its picture together. The picture has no shadow, and the ground gets none from the soldiers while it is raised. The screen and `log.txt` give, at each step, who is shown. `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=<n>` holds the first play at that step, up to 49; the image held is the one the render clock draws at the start of that step, so what changes at step 13 is seen at 14. Space replays, S pauses or resumes, R advances one step while paused.

In the editor, open one of the three effects with **AnchorPoseRig** as **Preview entity**; for `CaptureGround`, choose **Floor** as **Captured stand-in**. Checked on 2026-12-25 with the first play held at steps 13, 14, 20, 26, 32, 37, 38, 48 and 49, and with the second play running. The author accepted it on 2027-01-01.

### Catalogued dissolve

Set `CASAENGINE_VFX_DISSOLVE_SAMPLE` to the absolute folder of `Projects/SkinnedAnimationSample` (or a copy) and launch **Visual effect asset demo** from `CasaEngine.Demos` ([ADR-0386](../decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md)). It plays `Effects/SoldierDissolve.vfx` on three copies of `Entities/SoldierHierarchy.entity` in their bind pose, at 15 steps per second: on the left an opaque soldier, in the centre one in `alpha` at opacity 0.6, on the right one in `additive` with `nearest_layer`.

- Each soldier dissolves from amount 0 to 1 in 14 steps, with an orange edge (1, 0.45, 0.15) 0.08 wide, 8 noise cells and seed 1; the three use the same pattern. The effect keeps its values at the end (`keep_at_end`), so the soldiers stay dissolved until the next play.
- `CASAENGINE_EFFECT_DEMO_PAUSE_STEP=7` holds the first play at step 7, amount 0.5. Space replays, S pauses or resumes, R advances one step while paused.
- `CASAENGINE_VFX_DISSOLVE_AMOUNT=<0 to 1>` does not play the effect: it holds the three soldiers at that amount with the edge, noise size and seed of the effect. Held at 0.5, the image is the one of the play paused at step 7.
- The screen and `log.txt` give, at each step, the amount, edge colour, width, noise size and seed of each soldier. Each play after the first ends with `same trace as the first play`.
- Checked on 2026-12-22 with captures held at 0, 0.25, 0.5, 0.75 and 1 and the first play paused at each step from 0 to 14. Author acceptance is pending.
- The [sample README](../../Projects/SkinnedAnimationSample/README.md#dissolve-adr-0386) describes opening the same asset in the editor.

## Cutscene manual clock demo

The attack of the gestures demo, written again in code with three differences (the turn lasts 0.2 s instead of 0.3 s, the `hit` event and its sound come after the `Run` clip has ended instead of 0.1 s into it, and the hit sound is played on the target with no bone and no follow), played on one pair of skinned actors by a director on a game-driven clock
(ADR-0304): `WorldRuntimeSystems.CreateCutsceneDirector(15)`, advanced by the demo with `CutsceneDirector.Step()` once for each
1/15 s of game time it accumulates. The world never advances that director.

- Space restarts the play; S pauses or resumes the clock; R, while paused, advances it by one step. The play starts again by
  itself 20 steps after it has completed.
- Check: the attacker turns, walks up to the target, attacks, steps back and returns, as in the gestures demo; paused, the
  actors hold their pose, and each R moves them by one step.
- The on-screen text and the log (`log.txt` in the current folder of the launch) hold one line per event
  with its step: `[CutsceneManualClockDemo] 'hit' at step 23 (1,533 s)`. The steps are the same at every play and every launch:
  checked on 2026-12-11, after the parallel branches start on their step (ADR-0306), by two launches of 30 s (seven and
  eight plays), all with `arrived` at step 12, `hit` at 23 and `done` at 35, and no error in the log. Before ADR-0306 they were
  14, 25 and 37: the `Parallel` of the walk started its branches one step late and saw their end one step late.
- Idle loops (ADR-0305): each actor idles through a director of its own, on the same clock, that plays one idle asset; its
  looping clip starts at the phase given to the play by `start_seconds_add` (0 s for the attacker, 0,4 s for the target), so
  the two actors do not move together. Checked on 2026-12-11, before ADR-0306, by one launch of 30 s (`arrived` 14, `hit` 25,
  `done` 37 at each play), then on 2026-12-12 with both ADR-0305 and ADR-0306 by two launches of 30 s (seven and eight plays):
  `arrived` 12, `hit` 23, `done` 35 at each play, no error in the log.
- Render interpolation (ADR-0350): the three directors draw the actors on one `RenderInterpolationClock` of 1/15 s, which
  the demo advances with the time of its frame (not while paused) and commits once per frame after its steps, dated by
  the remainder of its accumulator; a step made while paused is drawn where it lands; `Ik.Toggle` (I) turns the
  interpolation off and on, and the header of the trace says `interpolated` or `by steps`. Restarting resets the
  interpolation of both actors. Checked on 2026-12-13 by one launch of 30 s with the interpolation on (seven plays):
  `arrived` 12, `hit` 23, `done` 35 at each play, no error in the log. Without the key (no input in that launch), the trace
  with the interpolation off is proven by the tests (`ManualClockRenderInterpolationTests`); the smoothness, on and off,
  is still to be seen by eye.

### Placements compensated by a clip

Set `CASAENGINE_PLACEMENT_CUT_SAMPLE=1` to replace the attack by six actors that idle for ten steps, then are placed by a
gesture of no duration and, all but one, play a clip on the same step (`CutsceneManualClockDemo.PlacementCut.cs`). Front
row, left to right:

- compensated: `MoveBy` of 1.2 m toward the camera, then the idle clip with its root joint moved back by 1.2 m on all its
  keys, built in the demo's code: the body stays where it was;
- uncompensated: the same `MoveBy` with the idle clip as it is: the body jumps by 1.2 m;
- turned: `FaceEntity` of no duration toward the centre of the ground, with the idle clip;
- compensated, sync: the first case on a second clock that captures skinned poses synchronously, with its own director.

Back row, between them:

- partial (left): the same `MoveBy` with the idle clip whose root joint is moved back by 0.45 of the move on all its keys:
  cut with the root, the body would still jump by 0.55 of the move;
- no change (right): the same `MoveBy` with no clip on that step: the idle clip goes on.

All actors but the synchronous one are on one director and one clock with deferred capture. The demo advances both clocks by the
time of its frame (`AdvancesWithWorld = false`), steps both directors, then commits each clock after the steps of its
director. The screen gives `Alpha`, the drawn step and, per actor, the mean distance of its drawn joints to where they were
drawn in the last frame before the placement, and the ratio of the mean jump of the joints when the skeleton is cut with
the root to that of the root alone, computed by the demo on the logic pose of the step (`e_cut / e_root` of ADR-0379).

- S holds or resumes: held, the logic stops and the drawing stays at `Alpha` 0.5, or at
  `CASAENGINE_PLACEMENT_CUT_FREEZE_ALPHA` (from 0 up to, but not including, 1). R, while held, finishes the interval,
  advances one step, commits and holds again. Space replays. The play starts again by itself 20 steps after its end.
- `CASAENGINE_PLACEMENT_CUT_PAUSE_AT_PLACEMENT=1` holds the first play just after the commit of the placement (step 10),
  from `Alpha` 0, for a capture (`CASAENGINE_CAPTURE_SCREENSHOT_PATH`, `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=6000`).
- Before the rule of ADR-0379, held at step 10: both compensated actors are drawn 1.2 m ahead at `Alpha` 0 and 0.6 m at
  0.5, like the uncompensated one at the start of the interval; the turned actor has turned at once (0.525 m). Checked on
  2026-12-21 with captures at `Alpha` 0, 0.25 and 0.5.
- With the rule of ADR-0379, held at step 10: both compensated actors stay 0.015 m from where they were at `Alpha` 0, 0.25
  and 0.5 (the difference between the last idle frame and the first key of the shifted clip); the uncompensated actor
  (1.2 m) and the turned actor (0.525 m) are drawn as before. S holds, R advances one step while held, Space replays:
  checked on 2026-12-21 with injected key presses. Replayed while held, the roots are back home but the compensated actors
  keep their shifted clip until the first step of the new play, so they are drawn 1.2 m behind until S resumes.
- Partial and no-change actors added on 2026-12-21, still under the rule of ADR-0379, held at step 10: the partial actor
  (ratio 0.56) is not compensated and is drawn with the new root over the skeleton of the clip before, 1.200 m away at
  `Alpha` 0, 1.067 m at 0.25 and 0.933 m at 0.5; the no-change actor is drawn 1.200 m away over the interval; the other
  four are drawn as above. Captures in `D:/development/r7-runs/placement-clip-cut-20261221/before/` (outside the
  repository).
- With the rule of ADR-0382, held at step 10: the partial actor is drawn 0.667 m away at `Alpha` 0, 0.25 and 0.5 (the
  pose of its step under the new root, from the start of the interval); the uncompensated and turned actors play the idle
  clip again on that step, so they are cut whole too (1.207 m and 0.529 m over the interval); the no-change actor is drawn
  as before (1.200 m); both compensated actors do not change (0.015 m). The no-change actor now stands for the root-only
  recipe of ADR-0379, which the uncompensated and turned actors no longer show. Captures and sheet in
  `D:/development/r7-runs/placement-clip-cut-20261221/` (outside the repository).

## Render interpolation demo

A cube and its camera moved by a logic at 15 steps per second, drawn at the rate of the screen between their two last steps
(ADR-0350): `WorldRuntimeSystems.CreateRenderInterpolationClock(1/15)`, advanced by the demo before the steps of the frame,
each step committed with `RenderInterpolationClock.Commit(lateSeconds)`, the cube and the camera attached with
`SceneComponent.AttachRenderInterpolation`.

- Space turns the interpolation on or off; S teleports the cube half a turn ahead with `ResetInterpolation`; R commits every
  step or one step out of two. The on-screen text gives the step, the mode, `Alpha`, the measured interval and the commits.
- Check: interpolation on, the cube and the camera move smoothly, one step late; off, they jump 15 times per second. A
  teleport shows the cube at once on the other side of its path, with no streak. One step out of two: the interval reads
  about 133 ms and the motion stays smooth. At the switch to one step out of two the drawing holds for one step (the next
  step is late, nothing is extrapolated); back to every step it goes on from where it is drawn, without jumping forward, and catches up for one step at double
  speed. This one-step transient at a change of rate is expected (ADR-0350). The cube passes near the edges of the screen: it does not vanish there (the
  culling stays on the logic boxes).
- Checked by eye on 2026-12-13: smooth motion, teleport without streak, one step out of two with the expected one-step
  transient at the switch, no culling at the screen edges. A launch of 25 s left no error in the log: in `DEBUG`, a
  transform written while the world is drawn would throw.
- M changes the display rate at once (ADR-0349, [display-rate.md](display-rate.md)): fixed step at 60, then 120 per second,
  variable step with vertical sync, without it, without it capped at 75 frames per second, then round again. The on-screen
  text gives the mode and the measured frames per second; the demo puts back the settings it found when it ends.
- Check: in every mode the interpolated cube moves smoothly and the logic stays at 15 steps per second; the measured rate
  follows the mode. With `CASAENGINE_DEMO_DISPLAY_RATE_CYCLE` set to a number of seconds the demo changes mode on its own
  and logs the measured rate of each. Logged on 2026-12-14 on a 100 Hz screen, 3 s per mode: as found 99.9, fixed 60:
  60.0, fixed 120 with vertical sync: 99.9 (drawn at the screen rate, the steps catch up), variable with vertical sync:
  100.4, without: 2198.7, capped at 75: 75.0 frames per second; 45 logic steps every 3 s in each mode, no error. The
  smoothness in each mode is to be seen by eye.
- Bone attachment (ADR-0413): a skinned character stands inside the path of the cube, on the same clock. Its clip "Poses"
  is paused and advanced by one step at each logic step (`SkinnedMeshComponent.AdvanceAnimation`), and it turns on itself
  at each step. A white bar hangs from its right hand through a `BoneAttachmentComponent` on `HandR`; the on-screen text
  gives the status of the attachment.
- Check: interpolation on, the bar stays at the end of the drawn hand at every `Alpha` while the arm moves and the
  character turns; off, the hand and the bar jump together. Two engine captures taken on 2026-12-23 with deferred capture
  (step 45 at `Alpha` 0.116, step 71 at `Alpha` 0.045, status `FollowingBone`) show the bar at the end of the drawn hand;
  they are kept outside the repository. The motion over time is to be seen by eye.

## Environment showcase

One world uses a global environment cubemap for its ambient and specular light while the visible background of the
view is switched independently.

- B switches the background between the cubemap and a plain colour, E cycles the environment cubemap, L turns the
  environment lighting on or off.
- Check: with B the background changes while the reflections and the ambient tint still come from the current
  cubemap; with L the environment contribution changes while the background stays.

Capture used for the check:

```powershell
$env:CASAENGINE_START_DEMO = 'Environment showcase'
$env:CASAENGINE_CAPTURE_SCREENSHOT_PATH = 'artifacts/validation/environment-showcase-demo.png'
$env:CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS = '1500'
dotnet run --project CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-build
```

Run from the repository root, this command stops with a `DirectoryNotFoundException` on `Content\DemosGame.json` (tried on 2026-12-23 at `ccaa3ad81`; D2 of [the review](../audits/retrodoc-review-demos-and-samples.md)): the demos read their project file from the current folder at that commit (they read it from the folder of the executable since the fix of D2). Set the same variables and start `CasaEngine.Demos.exe` from its output folder instead, as [demos-main-menu.md](demos-main-menu.md) does.

## Skinned mesh demo

Animated skinned characters in three pairs (`SkinnedMeshDemo.cs`): a large character in front, with linear blend
skinning, and a small one behind, with dual quaternion skinning. Every 2.5 seconds all of them change animation,
alternating a cross-fade and an inertialized transition.

- Left pair: the front character has a per-component material override, tinted orange
  (`SkinnedMeshComponent.Material`).
- The world turns shadows on (`EnvironmentSettings.Shadows.Enabled`) and the key light casts them. Each pair stands
  on its own ground and sets `CastShadows` and `ReceiveShadows` differently:
  - left: the front character casts, the ground and the back character receive. Its shadow shows on both and follows
    the animation;
  - centre: `ReceiveShadows` is off on the ground and on the back character. No shadow shows on them;
  - right: `CastShadows` is off on the front character. It has no shadow.
- Check: the three pairs differ as described; the shadow of the left pair moves with the character.
- Press `P` (action `SkinnedMesh.Pbr`) to switch every character between Blinn-Phong and the PBR techniques of the
  skinning effect (`SkinnedMeshComponent.PbrMaterial`, ADR-0111); the PBR look has no specular tint and darker lit
  sides than the Blinn-Phong one, and the shadows are unchanged.

Start it with `CASAENGINE_START_DEMO=Skinned mesh demo`; add `CASAENGINE_CAPTURE_SCREENSHOT_PATH` to capture a frame
and exit. Measurement switches (all optional): `CASAENGINE_SKINNED_DEMO_FREEZE=1` pauses every character at the same
instant of its first clip, so two captures of one mode are identical; `CASAENGINE_SKINNED_DEMO_PBR=1` starts in the
PBR mode; `CASAENGINE_SKINNED_DEMO_SHADOWS=0` turns the shadows of the world off. The pixel rectangles and thresholds of
the measurements are the constants of `SkinnedMeshDemo.Measurement`.

## Rigid-part character demo

A character made of seven rigid boxes, with no texture (`RigidCharacterDemo.cs`): each box follows one bone, its colour
comes from its vertices (`COLOR_0`, ADR-0157), and the only lights are one directional light and an ambient light. The
model is `Content/SkinnedMesh/rigid_character.gltf`, a small glTF with its buffer embedded (base64), and its asset
`rigid_character.model`; both are listed in `AssetInfos.json` and `Content.mgcb`. It has two animations: `Sway`, linear,
which the demo loops, and `Poses`, step (ADR-0158), which it plays once.

- Space (or A on a gamepad, action `RigidCharacter.Replay`) plays `Poses` once. The arms jump from pose to pose, the
  head turns, and the whole character jumps in the third pose, with nothing in between. When the animation ends on its
  last pose, `AnimationFinished` sends the character back to `Sway` (ADR-0159).
- The text on screen shows `CurrentAnimationIndex`, `AnimationTimeSeconds`, the number of `AnimationLooped` and
  `AnimationFinished` signals, and the last signal.
- Check: the boxes are coloured and shaded (brighter on the side facing the light, darker at the bottom of each box), and
  none is invisible although none has a texture; `Sway` swings smoothly and loops without a jump; `Poses` holds each
  pose for half a second and ends at two seconds; the loop count goes up once a second during `Sway`.

Start it with `CASAENGINE_START_DEMO=Rigid-part character`.

## Mesh blend modes demo

A grey plane and two discs in front of it (`MeshBlendModesDemo.cs`, ADR-0292), registered last and shown in the Rendering
theme. The model is `Content/SkinnedMesh/blend_discs.gltf`, a small glTF with its buffer embedded (base64), and its asset
`blend_discs.model`; both are listed in `AssetInfos.json` and `Content.mgcb`. The plane is opaque, its `COLOR_0` the
linear value of a display grey of 0.5. The left disc is red, the right one blue; both are `alphaMode: BLEND` with a
base colour alpha of 0.5, and their materials declare `"extras": { "blend_mode": "subtractive" }` and `"additive"`. A
white ambient light alone shades the scene, so each surface shows its vertex colour.

- Check: the plane is (128, 128, 128); the centre of the subtractive disc is (0, 128, 128) (half a red taken away); the
  centre of the additive disc is (128, 128, 255) (half a blue added). A capture of 2026-12-06 read exactly these values.

Start it with `CASAENGINE_START_DEMO=Mesh blend modes`; add `CASAENGINE_CAPTURE_SCREENSHOT_PATH` to capture a frame and
exit.

## Background Layer demo

Start with `CASAENGINE_START_DEMO=Background Layer`. Procedural geometry and particles need no imported assets.
Space toggles Default/Background, I switches one/two groups, and R reverses priorities. Orbit the camera with
Alt and left drag. In Background, the actor and the additive bar, subtractive disc and depth-tested particles
appear over the nearer slab; the actor still hides the effects. With two groups the panel can cover the slab
despite being farther away; with one group the nearer slab wins.

For repeatable captures or measurements, set `CASAENGINE_BACKGROUND_DEMO_MODE` to `default`, `one`, `two`,
or `reverse`, and `CASAENGINE_BACKGROUND_DEMO_VIEW` to `front` or `side`. The defaults are `default` and
`front`. `CASAENGINE_CAPTURE_SCREENSHOT_PATH` captures a frame and exits.

## Static model vertex colours demo

Two copies of an imported static model (`StaticModelVertexColorsDemo.cs`, ADR-0299), shown in the Rendering theme after the
mesh blend modes demo. The source, `Content/StaticModels/painted_tiles.gltf`, was written for this repository: a 2 x 2 grid of
tiles whose nine vertices each carry a `COLOR_0` (top row red, yellow, green; middle magenta, white, cyan; bottom blue,
orange, violet), textured by an 8 x 8 grey checker embedded in the file as a PNG. `painted_tiles.staticModel` and
`painted_tiles-image-0.png` are the unedited output of `EditorAssetImportService.ImportFile` on that file; the demo loads
them by path (they are listed in `Content.mgcb`, not in `AssetInfos.json`) and gives the meshes its own materials: lit
forward on the left, lit PBR on the right, both with the checker as base colour texture. A white ambient light alone
shades the scene.

- Check: the colours blend from vertex to vertex over the checker; the white centre vertex leaves the checker grey and
  white; the two copies look the same. A capture of 2026-12-09 showed this.

Start it with `CASAENGINE_START_DEMO=Static model vertex colours`; add `CASAENGINE_CAPTURE_SCREENSHOT_PATH` to capture a
frame and exit.

## Skinned tint and blend demo

The model of the Mesh blend modes demo (`blend_discs.gltf`, the opaque grey plane and the two blended discs), changed frame by
frame by the game code through the per-component properties of `SkinnedMeshComponent` (`SkinnedTintBlendDemo.cs`, ADR-0295 and
ADR-0296), registered last and shown in the Rendering theme. Same lighting as the Mesh blend modes demo (a white ambient light and
a background of (20, 20, 20)). The plane carries, at run time, a 1 x 1 texture of the texel (128, 255, 128) (the plane has no
texture coordinate, so every pixel reads it), so the plane is its texel times its vertex colour 0.5. The Space key (gamepad A) goes
to the next of six states; the B key (gamepad X) switches the red tint between the tint of the final colour (`TintColor`,
`TintAmount`) and the tint of the base colour (`BaseTintColor`, `BaseTintAmount`); the L key (gamepad Y) switches
`BlendLayering` between all layers and the nearest layer (ADR-0316); a label at the top left names the current state, the current
tint and the current layering. A second, smaller copy of the model (scale 0.5, one unit behind, a blue final tint of 1, `Alpha` at
opacity 1) is shown in state 5 only.

- Check, at the centre of the image (the plane alone, the discs stop 0.3 units from the middle), final colour tint / base colour
  tint: state 1, no effect, (64, 128, 64) in both; state 2, an amount of 0.5 towards red, (159, 64, 32) / (96, 64, 32); state 3, an
  amount of 1, (255, 0, 0) / (128, 0, 0) (the final tint erases the texture, the base tint keeps it: texel times red);
  state 4, `BlendModeOverride` = `Additive` with a red tint that fades from 1 to 0.25 in two seconds and stays there, (132, 116, 68)
  / (100, 116, 68) once settled; state 5, `BlendModeOverride` = `Alpha` at opacity 0.5 with a red tint of 1, over the blue copy,
  (128, 0, 128) / (64, 0, 128); state 6, the entity hidden, (20, 20, 20). They are the values computed from the texel (0.502, 1,
  0.502), the grey 0.5 and a white ambient light. A capture of 2026-12-08 read exactly these values.
- The discs are blended by their asset and keep their mode in every state (ADR-0295): they only take the tint and the opacity, and
  they are drawn over the plane, so their colour includes the plane behind them. Left / right, final colour tint: state 1 (0, 128,
  64) / (64, 128, 191); state 2 (32, 64, 32) / (223, 64, 96); state 3 (128, 0, 0) / (255, 0, 0); state 4 (4, 116, 68) / (164, 116,
  164). Base colour tint: state 1 (0, 128, 64) / (64, 128, 191); state 2 (0, 64, 32) / (160, 64, 96); state 3 (0, 0, 0) / (255, 0,
  0); state 4 (0, 116, 68) / (132, 116, 164). The same capture read these values.
- Blended layers (ADR-0316), state 4 and state 5, where a disc lies in front of the plane: with all layers both blend, with the
  nearest layer only the disc does, and the centre (the plane alone) does not change. Left / right, final colour tint, all layers /
  nearest layer: state 4 (4, 116, 68) / (164, 116, 164) and (0, 20, 20) / (52, 20, 116); state 5 (64, 0, 128) / (192, 0, 128) and
  (0, 0, 255) / (64, 0, 255): the blue copy behind, drawn before the model, stays visible under the disc. Base colour tint, state 5:
  (0, 0, 128) / (128, 0, 128) and (0, 0, 255) / (64, 0, 255). Captures of 2026-12-13 (1024 x 768) read these values at x = 0.38 and
  0.62 of the width, y = 0.37 of the height: inside the front disc and the blue copy, away from the discs of the copy and from the
  region edges, where the value depends on the framing.

Start it with `CASAENGINE_START_DEMO=Skinned tint and blend`; `CASAENGINE_SKINNED_TINT_STATE=<0 to 5>` starts it in a given state
(0 is the first), `CASAENGINE_SKINNED_TINT_BASE=1` starts it with the base colour tint, `CASAENGINE_SKINNED_TINT_LAYERING=1` with
the nearest layer, and `CASAENGINE_CAPTURE_SCREENSHOT_PATH`
with `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=5000` captures the settled frame and exits.

## Texture flipbook and bone attachments demo

Two instances of one character (`TextureFlipbookBoneAttachmentDemo.cs`, theme Animation). The model is
`Content/SkinnedMesh/flipbook_character.gltf`: the boxes, bones and clips of `rigid_character.gltf`, plus texture
coordinates, a 64 x 32 base colour texture embedded in the file (material `Character`), and two joints without vertices,
`HandL` and `HandR`, at the lower end of each arm box. The front of the head reads the 16 x 16 texel region at the top
left of the texture; three faces are stored side by side in the first row (eyes open, half closed, closed); every other
vertex reads a white texel. Its asset is `flipbook_character.model`; both are listed in `AssetInfos.json` and
`Content.mgcb`.

- Each character plays a blink flipbook on the face region (ADR-0450, ADR-0451 and ADR-0425): half closed, closed, half closed, then
  open, held for a wait drawn between 0.8 and 2.5 seconds by the component (seeds 1 and 2). The right character starts
  its flipbook 0.8 seconds later.
- The left character loops `Poses`. Its right hand is a `BoneAttachmentComponent` that follows the position of `HandR`
  only, with a yellow bar under it. Its left hand is an attachment that follows the whole of `HandL`, and a child entity,
  a small copy of the character playing `Sway`, names it with `parent_attachment` (ADR-0426, ADR-0427).
- The left character turns on itself (0.6 radian per second). A third attachment on `HandR` takes its rotation and scale in
  world space (`AbsoluteRotation`, `AbsoluteScale`, ADR-0402), and a child entity names it: its root is a
  `StaticSpriteComponent` (`TileSets\player_100.sprite`, scale 0.025) drawn facing the camera (`FaceCamera`, ADR-0452),
  1.6 units above the hand along the up axis of the world. The yellow bar (position only) stays for comparison.
- Space (or A on a gamepad, action `TextureFlipbook.Toggle`) stops or plays both flipbooks.
- The text on screen shows the frame (0 to 3) and the current wait of each flipbook, and the `Status` of each attachment
  (three lines, the third for the world-space attachment).
- Check: only the face changes, the rest of the character keeps its colours; the two characters blink at different
  moments; the yellow bar hangs straight down at the right hand whatever the pose; the small copy stays at the left hand
  and turns with the arm (upside down when the arm is raised); while the character turns, the sprite stays above the right
  hand, upright, of the same size, and faces the camera; a stopped flipbook keeps its frame on screen.
- Observed on 2026-12-23 (captures at 3 and 6.5 seconds, not kept): the sprite is drawn above the head, upright and facing
  the camera, with the character seen from the side then from behind; the same size in both; the yellow bar still hangs
  down. Accepted by the author from captures on 2026-12-23.
- Capture: `CASAENGINE_START_DEMO="Texture flipbook and bone attachments"`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`,
  `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`; `CASAENGINE_TEXTURE_FLIPBOOK_HOLD_FRAME=<0 to 3>` stops each flipbook the first
  time it shows that frame (1: eyes closed).

## PBR material demo

The reference scene of the `lit-pbr` material (`PbrMaterialDemo.cs`, ADR-0109 to ADR-0112), in the `LinearHdr` colour
pipeline with the `AcesApprox` operator, under a procedural grey studio cube (image-based lighting and sky) and one sun
that casts shadows:

- a 5 x 5 grid of spheres that share ONE `LitPbrMaterial` and one model and differ only by the property block of their
  instance (`MaterialPropertyBlock`, the per-instance override path of the material system): roughness 0.1 to 0.9 along a
  row, metal 0 to 1 down a column;
- the specular probe row in front of the grid: the same material with a black base colour and no metal, so the only light
  on a sphere is the sun lobe (the highlight widens with the roughness);
- a coloured smooth metal sphere (it reflects the studio in its own colour), an emissive sphere (the bloom adds its glow),
  a glass sphere in front of a checkerboard (transparent `lit-pbr`), and the skinned character of `SkinnedMeshDemo` drawn
  by the PBR skinning techniques (direct light and shadows, no image-based lighting, ADR-0111).
- Keys: `I` turns the image-based lighting on or off (off: no reflection and a flat ambient colour; the cube still draws
  the sky), `B` the bloom, `F` FXAA, `O` the ambient occlusion (SSAO), `T` the tonemapping operator, `+` and `-` the exposure.

Start it with `CASAENGINE_START_DEMO=PBR material demo`. Measurement switches (all optional, everything is on by
default): `CASAENGINE_PBR_DEMO_VALIDATION=1` fixes the camera, freezes the skinned animation and ignores the keys, so a
capture needs no key press and two captures are identical; `CASAENGINE_PBR_DEMO_IBL=0` switches the image-based
lighting off; `CASAENGINE_PBR_DEMO_BLOOM=0` the bloom; `CASAENGINE_PBR_DEMO_GLASS=0` and `CASAENGINE_PBR_DEMO_SKINNED=0`
remove the glass sphere and the skinned character; `CASAENGINE_PBR_DEMO_CLEARCOAT=1` adds a row of five red dielectric spheres with `clear_coat` 0, 0.25, 0.5, 0.75 and 1 (`=flat`: the same row at 0, the control); without the variable the row is shown outside the validation configuration (`=0` hides it) and absent in it, so the validation capture is unchanged (ADR-0115). The measurement pixels, segments and thresholds are the constants of
`PbrMaterialDemo.Measurement`; a capture for them runs past frame 600 (`CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=12000`),
when the demo logs the generation counter of the IBL cache. `CASAENGINE_THEN_DEMO=<title>` (and
`CASAENGINE_THEN_DEMO_FRAME`, default 120) makes the game switch to another demo after that many updates of the first
one, to check that leaving a demo leaves nothing behind.

## Camera occluder demo

Launch it with `CASAENGINE_START_DEMO="Camera occluder demo"`, from `CasaEngine.Demos/`. A cutscene camera (near plane 0.1)
rises at x = 0 from under a high beam to above it, 0.15 behind the face of the beam that looks at it, while a `CameraShot`
focus holds the chest of an idle character: a cut to the start eye, a 1 s hold, a linear rise of 4 s, a 1 s hold, then the
play starts again after 1 s. The high beam (magenta, a colour no other surface uses), a low beam beside the path and a ring
between the eye and the character carry a `CameraOccluderComponent` ([camera-occluders.md](camera-occluders.md), ADR-0394);
the high beam has a `camera_radius` of 0.1.

- M (`CameraOccluder.Mode`) cycles the modes: no marker, hidden by boxes, hidden by triangles, dithered by triangles (response
  `Dither`, fade times of 0.5 s set by the demo, longer than the defaults to be seen). B (`CameraOccluder.Debug`) turns
  the debug drawing on and off (`World.DisplayCameraOccluders`). Space restarts the rise.
- Harness variables: `CASAENGINE_CAMERA_OCCLUDER_DEMO_MODE` (`None`, `HideBounds`, `HideTriangles`, `Dither`; `HideTriangles` by default),
  `CASAENGINE_CAMERA_OCCLUDER_DEMO_TIME` (seconds, invariant culture: the cutscene is stepped to that time once and stays
  there, for a capture), `CASAENGINE_CAMERA_OCCLUDER_DEMO_DEBUG=1` (debug drawing on). Captures with
  `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`, without synthetic input.
- The overlay gives the mode, the cutscene time, the eye, its distance to the high beam, the near plane, and the counters of
  the last view (markers tested, triangles tested, markers hidden, markers fading) and the visibility of the high beam for the
  demo camera (`CameraOccluderSystem.GetVisibility`).
- Check (frozen times, measured on 2026-12-23): without marker, at 2.7 s the magenta face covers about 99 % of the picture
  and at 3.3 s the beam stands between the eye and the character (about 75 %). Hidden by triangles, the high beam is not seen
  at 2.4, 2.7 and 3.3 s; with the debug drawing its box is red at 2.4 s (camera volume, with its `camera_radius`) and orange
  at 3.3 s (segment); its shadow, a band on the ground behind the character, stays; the ring stays drawn, since the segment
  passes through its hole; at 4.5 s the beam is back below the eye. Hidden by boxes, the ring gives way too (its box is
  crossed) and keeps its shadow. The low beam, beside the path, is never hidden. The key light casts shadows (they are on in
  this demo).

## Render group tint

Launch it with `CASAENGINE_START_DEMO="Render group tint"`, from `CasaEngine.Demos/`. The root entity of a scenery carries one
`RenderGroupComponent` that names the group `scenery` ([render-groups.md](render-groups.md), ADR-0436). Under it: a textured
ground, a lit pillar, a PBR sphere, an unlit box, a character of the background, and a lamp whose marker has no name. The
character in front is not under the root. Space restarts the cutscene.

- The cutscene, on a game clock of 60 steps per second: 1 s without tint, `TintGroup` to a night colour at 0.85 in 1 s, a hold
  of 1 s, the colour alone to an ember in 1 s, a hold of 0.5 s, then a ramp of the amount to 1 that a ramp to 0 takes over after
  0.5 s. The play starts again 1 s after its end.
- `CASAENGINE_RENDER_GROUP_TINT_DEMO_TIME` (seconds, invariant culture) steps the cutscene to that time once and stays there, for
  a capture with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`.
- Check: the ground, the three shapes and the character behind darken together while the checkerboard stays visible; the lamp and
  the character in front never change; the PBR sphere keeps a highlight, coloured by the tint as far as the sphere is metallic; at 5 s the amount turns back without a jump; the
  picture at the end is the one of the start.

## Screen veils

Launch it with `CASAENGINE_START_DEMO="Screen veils"`, from `CasaEngine.Demos/`. One effect of 6 s with three `screen_veil`
elements ([visual-effects.md](visual-effects.md#screen-veil), ADR-0434) plays over a ground, a pillar, a character and a light
panel of the interface. Space restarts the effect.

- The night (alpha) comes from 0 to 1 s, is held at 0.65 until 5 s and leaves at 6 s. Three additive flashes start at 2, 2.3 and
  2.6 s, one order above it. A red veil above the interface comes at 3.5 s and leaves at 4.5 s.
- `CASAENGINE_SCREEN_VEILS_DEMO_TIME` (seconds, invariant culture) steps the effect to that time once and stays there, for a
  capture with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`.
- Check: the night does not move during the flashes; the panel keeps its colours during both and turns red with the scene at
  3.8 s; the picture after 6 s is the one of the start. The text at the top left is drawn by the demo over everything.

## Translucent meshes among sprites

Launch it with `CASAENGINE_START_DEMO="Translucent meshes among sprites"`, from `CasaEngine.Demos/`. Three translucent blue plates
go back and forth in 4 s through three sprites, in front of a large checkerboard that is one opaque sprite
([render-pipeline.md](render-pipeline.md#visible-lifecycle), ADR-0570, ADR-0571). Below, a smoke goes back and forth through a blended
sprite and another one through a translucent plate (ADR-0590).

- `CASAENGINE_TRANSLUCENT_ORDER_DEMO_TIME` (seconds, invariant culture) freezes the plates at that time, for a capture with
  `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`: 1 is the nearest place, 3 the farthest.
- Check: the plates never disappear over the checkerboard. Left (opaque) and middle (cut-out), the plate is over the sprite at
  1 s; at 3 s it is hidden by the opaque texels and seen around them, through the transparent texels of the character too. Right
  (blended), the blue plate is over the green sprite at 1 s and under it at 3 s: the overlap is bluer, then greener. Below, each
  smoke is over the sprite and the plate at 1 s; at 3 s it is seen through them, tinted green and blue.

## Parallax layers

Launch it with `CASAENGINE_START_DEMO="Parallax layers"`, from `CasaEngine.Demos/`. The camera travels from left to right and back
in 14 s over four [parallax layers](parallax-layers.md) (ADR-0612), a repeated ground and three turning boxes. The camera changes at
each cutscene (9 s): 2D, then perspective with a shifted picture.

- `CASAENGINE_PARALLAX_LAYERS_DEMO_CAMERA` (`2D` or `Perspective`) keeps one camera. A key changes it and another one restarts the
  cutscene (see the sheet of the demo).
- Check: the sky, the hills, the mist, the ground and the bushes cover the whole width at any window size, without a seam. The
  hills move less than the boxes, the bushes more, and the mist does not move. The sky slows down from 3 s to 4.5 s, stays still
  while the perspective camera shakes, and starts again at 6 s, without a jump. During the shake, the sky and the mist shake with
  the boxes. The mist is over the hills and the boxes, the bushes are over the mist.

## Entity transform track

Launch it with `CASAENGINE_START_DEMO="Entity transform track"`, from `CasaEngine.Demos/`. One cutscene with the role `actor`
plays on two characters, a small one that faces the camera and a big one (scale 1.4) that faces the right, each on its own game
clock of 60 steps per second ([AnimateTransform](cutscene_commandes_sequentielles_async_coroutine.md#animatetransform-adr-0437),
ADR-0437). Space restarts it.

- From 0.5 s to 1.5 s a somersault: up with `decelerate`, down with `accelerate`, one turn about the side axis. The play parameter
  `height` is 2.2 m for the small character and 3 m for the big one. Then a squash of 0.8 s with one value per axis, a hold of
  0.4 s, and from 2.7 s a lunge of 1.5 m that is held until 3.7 s and given back at once (`at_end: restore`). The play starts again
  1 s after its end.
- `CASAENGINE_ENTITY_TRANSFORM_TRACK_DEMO_TIME` (seconds, invariant culture) steps the cutscene to that time once and stays there,
  for a capture with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`.
- Check: at 1 s both characters are upside down at their highest, the big one higher; at 1.7 s both are flat and wide; at 3.2 s the
  small one is nearer to the camera and the big one further to the right; at 4 s both are exactly where they started.

## Camera shake

Launch it with `CASAENGINE_START_DEMO="Camera shake"`, from `CasaEngine.Demos/`. A character walks to the right and a `CameraShot`
follows it, on a director of 30 steps per second drawn on a render clock. Space restarts it
([CameraShake](cutscene_commandes_sequentielles_async_coroutine.md#camerashake-adr-0417), ADR-0417).

- From 1 s an impact of 0.9 s that dies out; from 2.5 s a tremor of 3 s that grows then fades, with a cut of the camera at 4 s; from
  6 s a regular vertical swing of 1.5 s. The overlay names the shake and shows the position of the camera next to the eye of the view:
  the first one never holds the shake.
- The key of the second control starts a shake from the game (`CameraShakeSystem.Start`) at any time; it adds up with the others.
- `CASAENGINE_CAMERA_SHAKE_DEMO_TIME` (seconds, invariant culture) steps the cutscene to that time once and stays there, for a
  capture with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`.
- Check: between two shakes the two lines of the overlay are equal and the picture is still; the framing keeps following the
  character during a shake.

## World-attached UI demo

Launch it with `CASAENGINE_START_DEMO="World-attached UI demo"`, from `CasaEngine.Demos/`. Two views side by side show the same
world: the camera of the left view turns round the scene, the one of the right view does not move. Each view has its own screen
(`Content/Screens/world-attached-ui.uiscreen`, ADR-0435, [ui-screens.md](ui-screens.md#elements-attached-to-the-world)). There
is nothing to press.

- "Fixed point" stays on the top of the post in both views.
- "Moving entity" follows the orange box. The box goes round for 6 s, is out of the world for 1.5 s, then a new one comes: the
  label is hidden while there is none. When the box goes out of a view by a side, the label stops 60 pixels from that side.
- "Bone" follows the right hand of the character (`R_Hand`), 24 pixels to its right.
- Every 0.5 s a text starts from the place of the box and rises 60 pixels in 1.2 s. It stays over that place of the world while
  it rises: in the left view it moves with the ground. Three texts are used in turn.
- No label changes size with the distance, trembles, or is late on its target.

## Placed dialogue boxes demo

Launch it with `CASAENGINE_START_DEMO="Placed dialogue boxes demo"`, from `CasaEngine.Demos/`. The boxes are those of
`World.DialogueBoxes` (ADR-0569, [the boxes of a world](dialogue-choices-and-bitmap-fonts.md#14-the-boxes-of-a-world)), placed in a
design resolution of 320 x 224. Their cutscene is `Content/Cutscenes/placed_dialogue.cutscene`.

![Two dialogue boxes at once over the walking character: the clock at the top right, the line of the guide at the bottom left](../images/engine/dialogue-placed-boxes.png)

- At the start, the box at the top right counts down and the one at the bottom left types its line. The arrows or the directional
  pad walk the character meanwhile.
- Enter, Space or A shows the whole line, then goes on. The box of the clock stays, does not move and does not type again.
- The second line shows the clock too: the text after it stays where it is while the digits change.
- B, or Y on the gamepad, blocks the player: the character stops while a box talks and walks again once it is closed. The same key
  frees the player.
- Tab, or X, skips the cutscene: its two boxes close and the question opens in the middle. The end of the cutscene opens it too.
- The question takes the arrows to move between its two answers, so the character does not walk. The second one is marked at the start, with a small yellow square and a lighter background. The mark follows the arrows or the cross, with a click sound each time it moves and none when the question opens, and stays when the mouse moves. The mouse over an answer only lightens it. This look is the button `btnChoice` of `Content/Screens/placed-dialogue-box.xaml` (ADR-0613, [the look of the answers](dialogue-choices-and-bitmap-fonts.md#the-look-of-the-answers)). "Add 30 seconds" raises the clock.
- Tab or X plays the scene again, during the question as well as after its last line.
- `CASAENGINE_PLACED_DIALOGUE_SKIP=<seconds>` skips the cutscene at that time, for a capture of the question without any input.

## Static shadow validation demo

Directional shadows on static meshes, in three columns (normal cast and receive, receiving off, casting off). Its measurement
configuration (`CASAENGINE_SHADOW_DEMO_VALIDATION=1`) reads optional variables for the shadow settings, all listed in
[shadow-settings.md](shadow-settings.md); without them the scene is unchanged. The perspective shadow (ADR-0155) is selected by:

- `CASAENGINE_SHADOW_DEMO_PROJECTION=Perspective` (`Orthographic` by default);
- `CASAENGINE_SHADOW_DEMO_LIGHT_DISTANCE`, `CASAENGINE_SHADOW_DEMO_VIEW_WIDTH`, `CASAENGINE_SHADOW_DEMO_VIEW_HEIGHT`,
  `CASAENGINE_SHADOW_DEMO_NEAR_PLANE` and `CASAENGINE_SHADOW_DEMO_FAR_PLANE`: the perspective parameters (defaults 100, 100,
  100, 1 and 200);
- `CASAENGINE_SHADOW_DEMO_FOCUS=x,y,z`: the point the map is aimed at (the camera when absent); it also moves the
  orthographic map.

Check: with the perspective projection, the shadows of the three columns spread out as they move away from the virtual
light instead of staying parallel. Take one capture in each projection with the same other variables (the ones of the
measurement configuration, for example `CASAENGINE_SHADOW_DEMO_MAX_DISTANCE` at least as large as the fade distance you set).

## Colour settings of the display image

Any demo put in `LinearHdr` (`CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr`) reads three optional harness variables that set the
colour settings of the display image (ADR-0156, [color-pipeline.md](color-pipeline.md)); without them the scene is unchanged:

- `CASAENGINE_DEMO_BRIGHTNESS` (a number, default 1);
- `CASAENGINE_DEMO_CONTRAST` (a number, default 1);
- `CASAENGINE_DEMO_COLOR_OFFSET=r,g,b` (three numbers, default 0,0,0).

Numbers use the invariant culture (a dot). Check, on `Colour pipeline demo` in `LinearHdr`: take one capture with the neutral
values, then one with the values of the original game (`CASAENGINE_DEMO_BRIGHTNESS=0.95`,
`CASAENGINE_DEMO_CONTRAST=1.05`, `CASAENGINE_DEMO_COLOR_OFFSET=0.027,-0.0105,-0.0175`): the second should be a little darker, more
contrasted and pulled towards red. The settings have no effect in `Legacy`.

## Verification note (2026-12-23)

Corrected against the code on this date, at `f041715a5`: the place of `log.txt` (the current folder of the launch: `DemosGame.Initialize` adds `new FileLogger("log.txt")`; seen by running the demos from a copy of their output folder), the folder to start from, and the difference between the gestures demo and the manual clock demo (`CutsceneGesturesDemo.CreateAsset`, `CutsceneManualClockDemo.CreateAsset`). The dated measurements of this page (pixel values, step counts, capture dates) were not measured again, and the keys of the other demos were not read again here.

## Particle modules demo

Launch it with `CASAENGINE_START_DEMO="Particle modules"`, from `CasaEngine.Demos/`. Each state shows one module of the particle
emitters, with effects built in code; Space or A goes to the next state. `CASAENGINE_PARTICLE_MODULES_STATE=<number>` starts it
in one state, for a capture.

- **State 1, subtractive blend (ADR-0438).** Check: on the light background, the round quads on the left and the boxes on the
  right darken what is behind them with a bluish tint, more where several overlap, and fade to nothing at the end of their life.
- **State 2, forces that accelerate (ADR-0439).** Check: on the left the orange sparks appear at rest on a sphere and rush faster
  and faster into its centre; on the right the blue sparks rise and whirl faster and faster around a vertical axis.
- **State 3, forces that move (ADR-0439).** Check: on the left the tilted yellow ring turns without changing its size; in the middle
  the violet shell closes on its centre, slowly then fast, and stays there; on the right the green spiral rises, opens, then closes.
- **State 4, mesh rotation (ADR-0408).** Check: on the left the slabs tumble in the air, turn slower after each bounce and lie
  still at the end; in the middle each dart points where it goes, up then down along the arc, while it spins around its length; on
  the right the blue rings stay parallel to the screen, turn on themselves, slow down and fade as they grow. The three models
  (`Debris`, `Dart`, `Halo`) were written for this repository by a script, with their shading in the vertex colours.
- **State 5, stretched billboards (ADR-0409).** Check: on the left the drops of rain are thin lines along their fall, slightly
  slanted; on the right the lines rush to one point, each along its way, bright at the front and fading at the back.
- **State 6, ribbons (ADR-0409).** Check: on the left each comet has a ribbon that starts on it, narrows and goes from white to a
  dark red, bends at a bounce, and runs out where a comet disappears; on the right a blue band stays vertical as it turns around
  a circle, and gets lower towards its tail.
- **State 7, directional force (ADR-0548).** Both emitters turn, one turn in four seconds. Check: on the left the orange jet sweeps
  around, counterclockwise, and its sparks bend behind it; on the right the blue sparks start from an arc that turns, and
  always leave to the right and slightly up, faster and faster.
- **State 8, smoothed ribbon (ADR-0418).** Check: both sides show the same fast circle with a point every sixth of a turn or so;
  on the left the ribbon has visible corners, on the right it is round, and both end at the same place.
- **State 9, module stack (ADR-0656).** Check: on the left two spirals drawn at the same place differ only by the order of their
  orbit and radial forces, white where they agree, green and pink where they part (the difference is small: a few pixels); in the
  middle a second orbit module winds the yellow spiral tighter; on the right the radial module is switched off and the blue sparks
  rise from their small circle. The same four emitters are in `Projects/SampleProject/Particles/Spiral_ModuleStack.particle`,
  where the last two are switched off so that the emitters do not cover each other.
- **State 10, effect parameters (ADR-0657).** Check: one file on two entities. On the left a sparse blue fountain keeps its own
  density and tint; on the right the orange fountain grows denser and thinner in a 4 s cycle, its density set by the game. The
  effect is `CasaEngine.Demos/Content/Particles/parameter_fountain.particle`.
