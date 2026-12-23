# Animation Blend Demo

> **Status:** Implemented
> **Verified against:** `de39d5746`
> **Verification:** code, build, demo
> **Summary:** The `Animation blend demo` of `CasaEngine.Demos`: seven pages that show the animation runtime (blend tree, blend spaces, cross-fades, layers, additive, root motion) on the `kid_idle`, `kid_walk` and `kid_run` clips.
> **Code:** `CasaEngine.Demos/Demos/AnimationBlendDemo.cs`, `AnimationBlendDemo.Hud.cs`, `AnimationHudText.cs`, `CasaEngine.Demos/Content/demos-input.buttonsMapping`

Objective: demonstrate the animation runtime with a page-by-page showcase over the `kid_idle`, `kid_walk` and `kid_run` clips plus a few procedural helper clips.

Pages (enum `DemoMode`, cycled in this order; the demo starts on `Blend space 1D` unless `CASAENGINE_ANIMATION_BLEND_MODE` names another `DemoMode` value):
1. `Linear blend tree`
2. `Blend space 1D`
3. `Blend space 2D`
4. `Cross-fade playback`
5. `Advanced cross-fade playback` (easing and root-velocity preservation)
6. `Upper-body override layer`
7. `Additive + root motion`

Controls. Each control is an input action of `CasaEngine.Demos/Content/demos-input.buttonsMapping`; the keys below are the defaults. Letter keys are key positions on a US QWERTY keyboard (ADR-0096: `W` `A` `Q` are `Z` `Q` `A` on AZERTY), and the text overlay names the keys of the active layout.
- `Tab` (`Blend.NextPage`, gamepad right shoulder): next page. `Shift + Tab`: previous page; the gamepad left shoulder is `Blend.PreviousPage`.
- `Backspace` (`Blend.Reset`): put the character back at the origin, with identity orientation, and clear the root-motion trail.
- Locomotion pages (linear blend tree, blend space 1D, upper-body, additive): `W` walks, `Shift + W` runs. The `Up` arrow (`Move.Up`) also walks.
- `Blend space 2D`: `W`, `A`, `D` or the arrows explore the directions; `S` or `Down` brings the parameter back to `Y = 0`.
- `Cross-fade` and `Advanced cross-fade`: `1`, `2`, `3` (or the numpad) cross-fade to idle, walk, run. On the advanced page, `E` (`Blend.Easing`) cycles the easing and `R` (`Blend.KeepVelocity`) toggles the root-velocity preservation.
- `Upper-body override`: `Space` (`Blend.Action`) triggers the masked upper-body action over locomotion, `Q` / `E` lower or raise the layer weight.
- `Additive + root motion`: `Space` triggers a root-motion burst, `R` (`Blend.RootMotion`) toggles observe-only versus apply-to-entity, `W` / `Shift + W` still drive the base locomotion graph.
- `Esc` or the gamepad Back button: back to the demos main screen (see [demos-main-menu.md](demos-main-menu.md)).

How to launch:
- Open `CasaEngine.Demos` and launch `Animation blend demo` from the main screen (theme `Animation`).
- Or, from the `CasaEngine.Demos` directory, start `CasaEngine.Demos` with `CASAENGINE_START_DEMO="Animation blend demo"`.
- Other environment variables read by the demo: `CASAENGINE_ANIMATION_BLEND_MODE` (a `DemoMode` name, case-insensitive), `CASAENGINE_ANIMATION_BLEND_SPACE_2D_X` and `CASAENGINE_ANIMATION_BLEND_SPACE_2D_Y` (initial 2D parameter, clamped to [-1, 1]).

Implementation notes:
- The demo loads `SkinnedMesh\kid_idle.glb`, `kid_walk.glb` and `kid_run.glb` as `RiggedModel`.
- The displayed mesh keeps the idle geometry and material setup; the walk and run clips are rebound onto the idle runtime skeleton (`RebindClip`) before the blend graphs are built.
- The 2D page uses four samples: idle at (0, 0), walk at (0, 1), and two procedural strafe clips (`CreateDirectionalStrafeClip`) at (-1, 0) and (1, 0), because the content set does not ship dedicated strafe clips.
- The layered, additive and root-motion pages add small procedural clips (upper-body action, additive breathing, root-motion burst) on top of the authored locomotion set, to exercise masked override playback, additive blending and root-motion extraction; the upper-body clip also carries an animation event, which never fires (D26).
- In apply mode (`RootMotionMode.Apply`), `AnimationController` removes the sampled root transform from the output pose (`RemoveRootMotionFromOutputPose`), and the demo applies the consumed delta to the entity, so the movement is not doubled.

Limits (from [the review of the system](../audits/retrodoc-review-skeletal-animation.md)):
- The upper-body, additive and root-motion pages set a layer while a blend space plays as a graph. A graph does not advance its layers (D1), so the layer clip stays at its first pose; the effect was not looked at in the running demo.
- The only clip event of the demo (`UpperBody/Peak`) is carried by the upper-body action clip, which is played as a layer, and the events of a layer clip never fire (D26); no clip event is dispatched either while a graph plays (D3). The "Animation event" message therefore cannot appear.
- The demo was launched and captured on its default page (see the screenshot in [skeletal-animation.md](skeletal-animation.md#verified-examples)); the keys and pages above were checked against the code, not by pressing them.

System guide: [skeletal-animation.md](skeletal-animation.md). `SkeletalAnimationBlendingDemo` (the foot-lock demo, see [animation-foot-lock.md](animation-foot-lock.md)) also names this page as its documentation (`DocumentationPath`), but the page describes `AnimationBlendDemo` only.
