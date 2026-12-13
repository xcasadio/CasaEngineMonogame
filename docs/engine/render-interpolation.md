# Render interpolation (ADR-0318)

> **Status:** Partial
> **Verified against:** `22a5a1c59`
> **Summary:** `RenderInterpolationClock` lets a logic that poses its entities at steps be drawn between its two last steps at the screen rate, one step late; the document covers the clock, attaching a component, the render scope, the write guard and the limits. Skinned poses, step systems, manual-clock directors and continuous camera tracks are later phases of ADR-0318.
> **Code:** `CasaEngine/Framework/Scene/Interpolation/RenderInterpolationClock.cs`, `CasaEngine/Core/Math/LocalTransform.cs` (`LocalTransformRenderState`), `CasaEngine/Core/Math/IRenderScope.cs`, `CasaEngine/Core/Math/TransformWriteGuard.cs`, `SceneComponent.AttachRenderInterpolation`, `WorldRuntimeSystems` (clocks of a world), `CasaEngineGame.Draw` (scope)

A logic that moves its entities at a fixed rate lower than the screen (a step of 1/15 s, a fixed physics step) is drawn
jumping once per step. Attached to a render interpolation clock, its entities are drawn between their state before and
after the last committed step: the motion is smooth at any screen rate, one step late at most. Logic, physics, audio and
traces always read the exact state.

## Clock

```csharp
var clock = world.RuntimeSystems.CreateRenderInterpolationClock(1d / 15d); // nominal step, used until two commits
root.AttachRenderInterpolation(clock);   // the root scene component of a moved entity

// In the logic, each time the state really changed:
clock.Commit();                          // or clock.Commit(lateSeconds) from a fixed-step accumulator

// When the entity leaves the scene or the clock is no longer needed:
world.RuntimeSystems.ReleaseRenderInterpolationClock(clock);
```

- `Alpha` = time since the last commit / last measured interval between two commits, clamped to [0, 1]. A cycle that does
  not run commits nothing: the interval covers it.
- `Commit(lateSeconds)` dates the step `lateSeconds` before the clock's time: give the accumulator left after a fixed step
  (the demo does; `CharacterMotionSystem.CurrentStepLateSeconds` is a later phase of ADR-0318) so the interval stays exact when the screen rate is not a multiple of
  the step rate. Two commits at the same instant keep the state before the first one.
- A commit that comes before the drawing reached the previous step draws on from the state drawn at its instant; a late
  one holds the drawing at the previous step. A change of rate shows a one-step transient; nothing is extrapolated.
- The world advances its clocks first in `World.Update`, with its scaled time: a time scale of 0 freezes `Alpha`. Set
  `AdvancesWithWorld = false` and call `Advance` when the owner runs outside the world's update (a demo, a game loop).
- `IsEnabled = false` draws the last committed state (`Alpha` 1).
- A commit captures the current state of every attached component: it comes after every write of its step, including the
  writes of a component that follows another one (a camera posed on a bone, a light on a hand). Both are then captured in
  the same step and drawn interpolated together. A follower posed after the commit, in the same frame, is captured one
  step late and drifts from what it follows by up to a step. Follow the logic pose (never the drawn one), and commit after
  the follower is posed: at the end of `World.Update`, the world's gameplay script (`World.GameplayProxy`) runs after the
  entities, their removal and the spatial index; the order of entities among themselves is not guaranteed. Or the owner
  of the steps poses the follower itself before its commit.

## Attached components

- Attach the **root** scene component of an entity: children components and child entities follow through their parent.
- Attaching starts without interpolation. `ResetInterpolation()` draws the current state until the next step: call it
  after a teleport.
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

## Limits

- Culling stays on the logic bounding boxes, at most one step away from what is drawn.
- Only transforms are interpolated: opacity, colours and material parameters change at the logic rate.
- Skinned meshes: a `SkinnedMeshComponent` whose entity root is attached draws a palette blended between the poses of its
  two last steps; the animation state is never changed. The pose of a step is read once its frame is over (first drawing
  after the commit, or next commit). Morph weights are not blended. Bounds stay on the logic palette.
  `SetRenderAnimationTime(seconds)` gives the time at which the next captured step samples the clip of the current state
  (looped or clamped as it plays), for a driver whose logic time is not the time to draw. Call it before the commit of the
  step it is for. Ignored once the current state is replaced, during a cross-fade, with an animation graph or an enabled
  layer. Joints only, without post-processing (constraints, foot lock); under applied root motion the root stays at its
  bind. `ResetInterpolation` on the entity root also resets the skeletons of the entity.
- Character motion: commit in `CharacterMotionSystem.AfterStep` with `CurrentStepLateSeconds`, so that steps run late in
  an update are dated at their own time ([walk-mesh.md](walk-mesh.md)); `CharacterControllerComponent.Teleport` resets the
  interpolation of its entity.
- Cutscene directors on a game-driven clock: `CutsceneDirector.RenderInterpolationClock` attaches the entities they pose
  and gives their clips the render time of D5 (pose drawn at step k = key k); the game commits after all the steps of a
  frame ([cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md)).

## Demo

`Render interpolation demo` of `CasaEngine.Demos` (see [demos-check-notes.md](demos-check-notes.md)).
