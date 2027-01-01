# Render interpolation (ADR-0350)

> **Status:** Partial
> **Verified against:** `1a7eb76cf`; the position a drawn camera track is read at (ADR-0393) against `5a4351c74`; bone attachments against `10e1c82d7`; their `Scale` against `551a0447a` with the change of ADR-0547 (tests); held flipbook images against `d3107dd65 with the change add-held-flipbook-image`
> **Verification:** manual check missing
> **Summary:** `RenderInterpolationClock` draws entities between their two last steps. The render scope exposes drawn joints, supports draw-only skinned child placement and can sample a camera track at the presented time.
> **Code:** `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs`, `CasaEngine/Core/Math/LocalTransform.cs` (`LocalTransformRenderState`), `CasaEngine/Core/Math/IRenderScope.cs`, `CasaEngine/Core/Math/TransformWriteGuard.cs`, `SceneComponent.AttachRenderInterpolation`, `WorldRuntimeSystems` (clocks of a world), `CasaEngineGame.Draw` (scope)

A logic that moves its entities at a fixed rate lower than the screen (a step of 1/15 s, a fixed physics step) is drawn
jumping once per step. Attached to a render interpolation clock, its entities are drawn between their state before and
after the last committed step: the motion is smooth at any screen rate, one step late at most. Logic, physics, audio and
traces always read the exact state.

## Clock

```csharp
var clock = world.RuntimeSystems.CreateRenderInterpolationClock(1d / 15d); // nominal step, used until two commits
root.AttachRenderInterpolation(clock);   // the root scene component of a moved entity

// After all writes of each logic step:
clock.Commit();                          // or clock.Commit(lateSeconds) from a fixed-step accumulator

// When the entity leaves the scene or the clock is no longer needed:
world.RuntimeSystems.ReleaseRenderInterpolationClock(clock);
```

- `Alpha` = time since the last commit / last measured interval between two commits, clamped to [0, 1]. A cycle that does
  not run commits nothing: the interval covers it.
- `Commit(lateSeconds)` dates the step `lateSeconds` before the clock's time: give the accumulator left after a fixed step
  (the demo does; `CharacterMotionSystem.CurrentStepLateSeconds` is a later phase of ADR-0350) so the interval stays exact when the screen rate is not a multiple of
  the step rate. Two commits at the same instant keep the state before the first one.
- A commit that comes before the drawing reached the previous step draws on from the state drawn at its instant; a late
  one holds the drawing at the previous step. A change of rate shows a one-step transient; nothing is extrapolated.
- The world advances its clocks first in `World.Update`, with its scaled time: a time scale of 0 freezes `Alpha`. Set
  `AdvancesWithWorld = false` and call `Advance` when the owner runs outside the world's update (a demo, a game loop).
- `IsEnabled = false` draws the last committed state (`Alpha` 1).
- A commit captures the current transform of every attached component: it comes after every write of its step, including the
  writes of a component that follows another one (a camera posed on a bone, a light on a hand). Both are then captured in
  the same step and drawn interpolated together. A follower posed after the commit, in the same frame, is captured one
  step late and drifts from what it follows by up to a step. Follow the logic pose (never the drawn one), and commit after
  the follower is posed: at the end of `World.Update`, the world's gameplay script (`World.GameplayProxy`) runs after the
  entities, their removal and the spatial index; the order of entities among themselves is not guaranteed. Or the owner
  of the steps poses the follower itself before its commit. If the camera opts in to track sampling, the logic follow
  still reads the logic pose; only the draw reads the drawn source.

## Attached components

- Attach the **root** scene component of an entity: children components and child entities follow through their parent.
- Attaching starts without interpolation. `ResetInterpolation()` draws the current state until the next step: call it
  after a teleport. On a camera, or on the root of an entity that carries cameras (in its component list or as scene children,
  not in child entities), it is also a cut of those cameras, with or without a clock: the scenery that gives way to them takes its final visibility at once ([camera-occluders.md](camera-occluders.md), ADR-0394 D11).
- A component that leaves its world (`Detach`) leaves the clock. A re-parented entity leaves and enters its world again
  (ADR-0248), so its root must be attached again; so must an entity whose delete is undone. A component attached to a clock cannot be attached to
  another one.
- An entity carrying a `RenderProjectionComponent` (on itself or a child entity) whose space policy derives or snaps its
  position is refused: the projection places itself in `Update` from the exact root. The check runs at attach time only.

## Render scope

`CasaEngineGame.Draw` opens the render scope of the clocks of the drawn worlds before the render frame is built and closes
it in a `finally`. Inside it, `LocalTransform` getters (`Position`, `Orientation`, `Scale`, `LocalMatrixWithScale`,
`LocalMatrixNoScale`) of attached components return the drawn state, so world matrices, cameras and the screen texel grid
follow. Code that runs in the scope (gameplay proxies' `Draw`, drawn game components, `AfterRenderPipeline`, the window UI)
sees the drawn state; code that needs the exact state reads it outside `Draw`.

In `DEBUG`, a `LocalTransform` write while a scope is open on the same thread throws; `Commit` inside a scope throws.
Releasing a clock while it is drawn closes its scope.

## Skinned poses

A skinned mesh whose entity root is attached draws from the two captured local joint poses. The palette is built in the
render scope; capturing the joints does not advance animation. Morph weights and bounds use the logic pose.

The default is **deferred capture**: the pose of a step is read at the first draw after the commit or at the next commit.
This lets a commit made before the mesh updates take the pose of that frame.

Use **synchronous capture** if the clock owner finalizes the root and skeleton before each commit. Choose it at clock
creation: `world.RuntimeSystems.CreateRenderInterpolationClock(stepSeconds, captureSkinnedPosesSynchronously: true)` or
`new RenderInterpolationClock(stepSeconds, captureSkinnedPosesSynchronously: true)`. It works with either time source.
Write the root and pose, then call `Commit` once for that step, including during catch-up without drawing.

Synchronous attachment and `ResetInterpolation()` seed both snapshots with the current root and pose. Finalize both
before attaching or resetting. If a mesh runtime becomes ready later or is replaced, the first valid pose is a new
placement: the root and the entity's poses are seeded again on the logic side, without inventing earlier joint poses.

`SetRenderAnimationTime(seconds)` asks the capture to sample the current clip instead of copying the logic pose. Give it
before the commit it is for, or before a synchronous reset to use it for that placement only. It is ignored if the
animation state is replaced before capture, during a cross-fade, with a graph or an enabled layer. The sample does not
apply post-processing (constraints, foot lock); under applied root motion the joint stays at its bind transform.

### Placement compensated by the skeleton (ADR-0379, ADR-0382)

A cutscene gesture of no duration on a director with a clock cuts the root of the entity alone. Before that, every skinned
mesh of the entity whose render pose is on the clock notes the placement; at the capture of the step (the commit with
synchronous capture, the first drawing or the next commit with deferred capture) it compares, by the mean distance of its
joints in the space of the root's parent, what was drawn at the commit with the body under the placed root: with the
previous pose (`e_root`) and with the pose of the step (`e_cut`). When `e_root > 1e-4` and `e_cut <= 0.5 * e_root`, the
skeleton, the seven material values and the drawn visibility of the entity are cut with the root: the body is drawn at the
pose of the step over the whole interval (the key when the render time applies, else the logic pose of the step). Otherwise
nothing changes. Without a clock nothing is noted. The public resets (`ResetInterpolation()`, `Teleport`) do not change; a
reset then a gesture in the same step never draws the new root with the former skeleton. A clip that compensates one step
later is not seen, and child entities are not cut with their parent.

When the animation of the mesh changed on the step of the placement (ADR-0382), the body is cut whole as soon as
`e_root > 1e-4`, without measuring `e_cut`: a drawing without interpolation shows the new root and the new pose on the same
image. The render pose reads the pair (`TargetState ?? CurrentState`, `GraphRoot`) of the controller at each commit and
compares it with the one of the commit before: a `Play` (the same clip played again included), a `CrossFade`, a new graph
or a `Stop` count; the end of a cross-fade, a `Seek`, a pause, a speed and a layer do not. Turns count too. With deferred
capture, an animation written after the commit and before the first drawing is seen one step later.

### Read a drawn joint (ADR-0369)

`SkinnedMeshComponent.CurrentModelPose` always returns the logic pose. `TryGetDrawnJoint(index, out Matrix joint)` returns
a model-space transform by value: in the render scope it uses the same joint hierarchy as the skinning palette, before
the inverse bind transform is applied. The same read works before or after the mesh submits its draw. Outside the scope
or without active interpolation it reads the current logic pose, and without a valid pose or joint index it returns `false`.

For a draw-time marker, resolve the joint index from the skeleton once. In `Draw`, compose
`joint * mesh.WorldMatrixWithScale` and project its translation with the active view's camera and viewport. This uses
the full drawn hierarchy; don't interpolate the joint's world positions yourself or mix it with a camera read made in `Update`.

A `BoneAttachmentComponent` is such a reader
([ADR-0413](../decisions/0413-a-bone-attachment-follows-the-drawn-pose-of-its-mesh.md)): inside the render scope of the
clock of its mesh's root it reads its bone with `TryGetDrawnJoint`, so what it holds (child components, a child entity
that names it) is drawn in the drawn hand; outside the scope it reads the logic pose. When no drawn joint can be read in
the scope, it falls back to the logic bone without a warning. See
[skinned-mesh-animation.md](skinned-mesh-animation.md#drawn-bone-with-render-interpolation).

### Place a skinned child from a drawn joint (ADR-0370)

Resolve the joint index on the source's current skeleton. Call `child.BindDrawnJointXZ(source, jointIndex)` once both
components have their place in the scene graph. The source must be the child's direct spatial parent: either its parent
component, or the root of its parent entity if the child is itself an entity root that names no bone attachment (a child
placed by an attachment of the source is refused).

In the draw scope, the child replaces its local X and Z in the submitted matrix with the composed joint's **model-space**
translation. The parent transform is then applied once. The child's own Y, rotation, scale and blend settings are
preserved. This does not move the child in logic, change any transform getter or update its bounds. Culling still uses
the ordinary bounds: the bound joint can put the drawn mesh outside them.

Use `ClearDrawnJointXZ()` to remove the runtime binding. Without active interpolation, or with an unavailable joint or an
invalidated parent or skeleton, the mesh draws at its ordinary placement. Re-resolve and bind after replacing the source
skeleton; the binding does not follow a joint name or serialize with the scene.

### Read a drawn camera track (ADR-0369)

Set `PerspectiveCameraComponent.SampleCameraTrackAtRenderTime = true` on a camera whose root is attached to the clock.
Commit after the track has posed the logic camera. In the render scope, the camera samples the track at the fractional
position between the committed positions instead of blending the two resulting camera poses. The position is a time in
seconds for a track on its own time and a step for a track driven by a director, and the track is sampled by the rule
of that mode, so the drawing at the end of an interval equals the logic pose
([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)). The existing camera getters
give the same pose and optics to a draw-time caller as to the view. See
[camera behaviour components](camera-behaviour-components.md#render-time-track-sampling-adr-0369) for the limits.
For a standalone track that advances once before several commits, align its play to the clock so each commit captures
its own track time rather than repeating the latest logic position.

## Limits

- Culling stays on the logic bounding boxes, at most one step away from what is drawn. Exception: the elements of a visual effect on a clock
  hold the box of their two last steps in the spatial index, which the updates of the world leave alone ([visual effects](visual-effects.md#render-clock-adr-0378)).
- Bone attachments: inside the scope their world matrices, `Position`, `Orientation` and `Scale` give the drawn bone, so a getter
  read in `Draw` (an editor gizmo, for instance) shows the drawn place; code that needs the logic bone reads it outside the
  scope. Bounding boxes used by the spatial index are computed in update, on the logic pose.
- Except for the optics of an opted-in camera track, interpolation applies to transforms: opacity, colours and material
  parameters change at the logic rate. Exception
  ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)): a skinned mesh with a render
  pose draws its opacity, tints, blend override and blend layering, and an entity whose root is attached draws its
  visibility (children, lights, lens flares and view background included), by step with the pose, one step late; a fade
  on the time of the world becomes a staircase at the rate of the clock. `IsVisibleInHierarchy` and `OnVisibilityChanged`
  stay on the logic.
- Visual effects: on a director with a game-driven clock, a `mesh` or `particles` element whose anchor is drawn on a clock
  is drawn on that clock: its root interpolated, its visibility, draw values and particles by step, one step late with the body
  ([ADR-0378](../decisions/0378-visual-effects-drawn-at-the-render-time-of-their-clock.md),
  [visual-effects.md](visual-effects.md#render-clock-adr-0378)).
- Render groups: the tint of a group that belongs to a director with a render clock (`TintGroup`, `group_tint`) is drawn by step,
  with the bodies of the same step ([ADR-0436](../decisions/0436-render-groups-carry-a-tint.md),
  [render-groups.md](render-groups.md)). So is the hide of a group by `SetVisible`, and the visibility of an entity `SetVisible`,
  `ShowSprite` or `HideSprite` names, and the opacity and the blending of a mesh `FadeEntity` fades: they alone are attached, the
  transform and the poses of the entity are not ([ADR-0463](../decisions/0463-a-cutscene-hides-a-render-group-and-shows-it-with-its-step.md)).
- Held flipbook images ([ADR-0648](../decisions/0648-a-texture-flipbook-can-hold-a-named-image.md)): an image held or released
  on a mesh of a director with a render clock, or on a mesh drawn on a clock, is drawn with the step where it changed, with
  the pose and the opacity of that step. The frames of the sequence keep their own time and are not drawn by step.
- Screen veils: the `screen_veil` elements of an effect on a director with a render clock are drawn by step in the same way
  ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md)). A `FadeScreen` is not: it
  is drawn as posed, one step ahead of the interpolated bodies.
- Camera shakes: the offset of a `CameraShake` of a director with a render clock is drawn between its two last steps, on top of the
  interpolated camera; a shake the game starts follows the time of the world and is drawn as computed
  ([ADR-0417](../decisions/0417-camera-shakes-offset-the-view.md),
  [cameras-and-views.md](cameras-and-views.md#camera-shakes-adr-0417)).
- Character motion: commit in `CharacterMotionSystem.AfterStep` with `CurrentStepLateSeconds`, so that steps run late in
  an update are dated at their own time ([walk-mesh.md](walk-mesh.md)); `CharacterControllerComponent.Teleport` resets the
  interpolation of its entity.
- Cutscene directors on a game-driven clock: `CutsceneDirector.RenderInterpolationClock` attaches the entities they pose
  and gives their clips the render time of D5 (pose drawn at step k = key k); the game owns the commit and can capture the
  finished root, skeleton and camera after each step
  ([cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md)).

## Demo

`Render interpolation demo` shows the clock, and a bar held by a bone attachment in the drawn hand of a character animated
on the logic steps. `Cutscene driven camera demo` shows dated standalone catch-up commits,
final-interval driven follow and draw-only child placement (see [demos-check-notes.md](demos-check-notes.md#cutscene-driven-camera-demo)).
