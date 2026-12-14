# ADR-0318: Logic steps are drawn interpolated

- **Status**: Accepted
- **Date**: 2026-12-13
- **Source**: this chantier: [render-interpolation-tasks.md](../tasks/render-interpolation-tasks.md), decisions D1 to D7, D10 and D12; the author approved the plan on 2026-12-13 with options (a) for P1 to P6.

## Context

A game may pose its transforms, skinned poses and cameras at fixed logic steps (15 or 30 per second) while the screen shows 60 frames per second or more. The engine then draws the same state for several frames, and the motion looks stepped. The engine has no notion of a previous transform, of an interpolation factor or of a reset (no `PreviousPosition`, `alpha` or `ResetInterpolation` under `CasaEngine/`).

Facts that shape the decision:

- The transform of a scene component lives on its `LocalTransform`. `SceneComponent.WorldMatrixWithScale`, `WorldMatrixNoParentScale` and `WorldMatrixNoScale` are computed at each read from `LocalTransform.LocalMatrixWithScale`/`LocalMatrixNoScale` and the parent chain; `Position`, `Orientation` and `Scale` compose the local values with the parents. `ScreenTexelGrid` reads `LocalTransform.LocalMatrix*` directly. Every draw path therefore reads a `LocalTransform`.
- Nothing writes a scene transform while the game draws, but game and editor code runs inside `CasaEngineGame.Draw`: `GameplayProxy.Draw`, the drawn game components, `AfterRenderPipeline`, the window UI, and in the editor `HostedEditorGameAdapter.DrawHost`.
- Logic reads the same members: particle emission, foot lock and IK, physics bodies, steering, audio poses.
- The camera's view matrix is derived from the camera's `WorldMatrixNoScale` and compared with a stored copy at each read; the `RenderFrame` is built from it before `World.Draw`.
- A skinned mesh's palette is computed in `Update` by `RefreshEvaluatedPose` and read by the renderer at submit time. `SeekAnimation` sets the state time without events; `DriveAnimation` dispatches the events crossed, raises signals and accumulates root motion. No runtime path evaluates a pose without side effects; `AnimationClipSampler.Sample` writes only into the pose it is given.
- A cutscene director on a game-driven clock (ADR-0304) poses a clip at `start + (k + 0.5) / rate × speed`; traces and events depend on that state time.
- A glTF animation's duration is the time of its last key; its `extras` are not read.

Common engines keep logic at a fixed step and draw the state interpolated between the two last steps: Godot's physics interpolation with `reset_physics_interpolation`, Unity's `Rigidbody.interpolation`.

## Decision

- **Clock.** A `RenderInterpolationClock` is validated by its owner: `Commit()` when the owner's state really changed, or `Commit(lateSeconds)` dated `lateSeconds` before the clock's current time. `Alpha` is the time since the last commit over the last measured interval between two commits, clamped to [0, 1]; a nominal step is used before the second commit. A cycle that does not run commits nothing. A commit that comes before the drawing reached the previous step (a shorter interval than the last, as when the rate of the logic rises) draws on from the state drawn at its instant instead of from the previous step, so a change of rate never jumps forward; it catches up the shorter delay within that one interval. A commit that comes late leaves the drawing held at the previous step until it arrives, since nothing is extrapolated. A change of rate therefore shows a one-step transient: accepted, since a game's logic keeps its rate outside a slowdown. The world advances its clocks with its time, time scale included, first in its update, before its gameplay mode, systems and entities can commit; an owner may advance a clock itself. Releasing a clock closes its render scope if it is open. A component that leaves its world (its `Detach`) leaves the clock; a re-parented entity leaves and enters again, so its owner attaches it again.
- **Fixed-step systems give the time of their step.** `CharacterMotionSystem` exposes `CurrentStepLateSeconds` during `BeforeStep`/`AfterStep`: the accumulator left after the step. A game commits with it, so `Alpha` stays exact when the screen rate is not a multiple of the step rate.
- **Render transform.** A root scene component attached to a clock keeps its local transform before and after each commit. While a **render scope** is open, its `LocalTransform` returns their interpolation (lerp of position and scale, slerp of orientation) through `Position`, `Orientation`, `Scale`, `LocalMatrixWithScale` and `LocalMatrixNoScale`; outside the scope, the exact state. Children and child entities follow through the parent chain. The game opens the scope around the whole of `Draw`, before the render frame is built, for the clocks of the drawn world.
- **One step of delay.** The drawn state lags the logic by one step at most. Logic, physics, audio and traces never read an interpolated value.
- **Reset.** `ResetInterpolation()` sets before = after = current state; attaching a component and a character controller's `Teleport` call it.
- **Writes in the scope are a developer error.** In `DEBUG`, any `LocalTransform` write while a scope is open on the same thread throws; the counter is thread-static, so tests running in parallel are not affected. Nothing is checked in `FINAL`.
- **Skinned render pose.** A skinned mesh of an attached entity keeps a pose per commit and draws a render palette blended from the two last ones at `Alpha`. The controller's state (time, events, signals, root motion, pose history, `AnimationTimeSeconds`) is never touched. `SetRenderAnimationTime(seconds)` lets a driver give the time at which the next committed pose is sampled; during a cross-fade or with an animation graph, the logic pose is used. The pose of a step is read once its frame is over (at the first drawing after the commit, or at the next commit), so a commit made before the mesh is updated in the same frame takes the pose of that frame. Morph weights are not blended. Only the clock of the root of the mesh's own entity counts. An enabled layer also falls back to the logic pose for a render time, and the pose post-processing (constraints, foot lock) is not applied to a sampled render pose. A render time is given before the commit of its step and belongs to that step and to the state it was given for; under applied root motion the sampled root stays at its bind, as the logic root does. A render time moves the joints only. Resetting the root of an entity also resets the render pose of its skinned meshes.
- **Directors on a game-driven clock.** The state time stays `start + (k + 0.5) / rate × speed`. The render time is `start + k / rate × speed`, brought into the loop period or clamped to the duration, so the pose drawn at step k is key k. A director takes the clock through `CutsceneDirector.RenderInterpolationClock` and attaches the roots it poses before it first writes them, then detaches them at the first step after the end of its play; the game commits after all the steps of a frame. A gesture of no duration is drawn as a placement.
- **glTF clip duration.** An animation whose `extras` hold `duration_seconds`, not shorter than its last key, takes that duration; without it nothing changes. N keys then loop N − 1 → 0, and a clip played once holds its last key until the end.

## Consequences

- Motion is drawn at the screen rate without changing what the logic sees; traces, events and replays stay identical.
- What runs inside the scope sees the render transform: gameplay proxies' `Draw`, drawn game components, `AfterRenderPipeline`, the window UI and the hosted editor. Code that needs the exact state must read it outside `Draw`.
- A `RenderProjectionComponent` derives its position in `Update` from the exact root; an entity that carries one, on itself or on a child entity, under a space policy that derives or snaps the position is refused when attached. The check runs at attach time only: a projection added later, or a policy or snap changed later, is the developer's responsibility.
- Culling stays on the logic bounding boxes, at most one step away from what is drawn.
- Particles are emitted at the logic position.
- Cost: two transform snapshots per attached root and two poses plus a render palette per attached skinned mesh, all allocated at attach time; one branch in the `LocalTransform` getters.
- An entity without a clock, a clip without `extras` and a director without a clock behave as before.
