# Character Controller - CasaEngine

> **Status:** Partial
> **Verified against:** `bb78b7d43`; the flying mode (ADR-0418) against `60094b11c`
> **Verification:** code, tests
> **Summary:** `CharacterControllerComponent` is the kinematic character mover (intent commands, sweep and slide, ground, slope, step, dash, coyote time, jump buffer, optional collision field and obstacle probe) with its companion components; crouch, network prediction and a dedicated debug draw are not built, and ladders exist only as a `LadderMove` in the heading mode.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/CharacterController*.cs`, `CasaEngine/Framework/Physics/IMovementObstacleProbe.cs`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`

Original decisions: [ADR-0025](../decisions/0025-kinematic-character-controller-v1.md), [ADR-0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md), [ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md). What is not built: [character-controller-features-design-notes.md](character-controller-features-design-notes.md). The whole system (modes, `MoveTo`, heading mode, solids) is introduced in [character-motion.md](character-motion.md); this page describes the footprint and sweep path in detail. A character that flies does not use this path: see [Flying mode](character-motion.md#flying-mode).

## Principle

> **PSX imitation:** this feature reproduces the logic clock of the original game (Alundra): ticks accumulated from real time, with a cap per frame (`FixedTimeStep`, `MaxStepsPerFrame`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

The controller is a kinematic gameplay controller: it is not driven by physical forces. It computes a desired displacement, queries the physics with shape sweeps, resolves the collisions and writes the final position on the `RootComponent` of the entity. It reads no keyboard, mouse, gamepad, AI or cutscene: those systems produce intents (the public commands below) and the controller resolves them.

`CharacterControllerComponent` derives from `EntityComponent` (no transform of its own) and implements `IEntityPolicyDefaultsProvider` and `IWorldSystemDrivenComponent`. The latter means that `Entity.Update` does not call it itself when the entity has a world: `CharacterMotionSystem` (a world system) updates it, in `UpdateControllers`, after the navigation agents, the steering agents, the MoveTo drivers, the navigation drivers, the steering bridges, the root motion bridges and `ApplyCommands`, and before the animation bridges; the trigger segments and the ground regions are evaluated right after the controllers. `CharacterMotionSystem.FixedTimeStep` (0 by default = variable step) optionally enables a fixed-step mode (`MaxStepsPerFrame`, 4 by default; the remainder is dropped when the cap is reached).

Dependencies checked by `ValidateDependencies()`: an `Owner`, its `RootComponent`, a `CollisionComponent` with a `Box` or `Capsule` fixture (the capsule wins if both exist, `TryFindCharacterFixture`), an `Owner.World` and `World.PhysicsWorld` (`IPhysicsWorld`). Without these collision dependencies, `MoveWithCollisions` applies the displacement as is. In the heading mode of `field_move_mode`, none of this applies: see [character-motion.md](character-motion.md).

## Types

| Type | Role |
|---|---|
| `CharacterControllerSettings` | Serializable settings (JSON key `settings` of the component); `Validate()` throws `InvalidOperationException`. |
| `CharacterControlMode` | `Player`, `AI`, `Script`, `Cutscene`, `Disabled` (JSON key `control_mode`). |
| `CharacterMovementMode` | `Walking`, `Flying` (JSON key `movement_mode`). |
| `CharacterMovementState` | `Disabled`, `Grounded`, `Falling`, `Jumping`, `Sliding`, `Flying`. |
| `CharacterControllerGroundInfo` | Resolved ground state: `IsGrounded`, normal, collider, slope angle. |
| `CharacterControllerDebugSnapshot` | Debug data that can be read (`DebugSnapshot`). |
| `CharacterControllerContactReport` | Contact report (`LastContact`): displacement requested and applied along up, h1, h2, `H1Curtailed`, `H2Curtailed`, `SweepHit`, `H1Obstacle`, `H2Obstacle`, `WalkMeshObstacles` (heading mode), `ContactNormal` (flying mode), and the ground half (state, normal, surface tag, collider). |
| `CharacterControllerInputSnapshot`, `CharacterControllerStateSnapshot` | Capture and restore of the intent and of the state (`CaptureInputSnapshot`, `ApplyInputSnapshot`, `CaptureStateSnapshot`, `RestoreStateSnapshot`). |

### Settings (`CharacterControllerSettings`)

> **PSX imitation:** this feature reproduces the polarity of the walkability mask of the field of the original game (Alundra): a class bit set in `WalkabilityMask` makes a cell non-walkable. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

| Setting (JSON key) | Default | Role |
| --- | --- | --- |
| `Radius` (`radius`) | 0.35 | Capsule radius. |
| `Height` (`height`) | 1.8 | Total capsule height. |
| `SkinWidth` (`skin_width`) | 0.03 | Safety margin that limits jitter. |
| `MaxHorizontalSpeed` (`max_horizontal_speed`) | 5 | Maximum horizontal speed. |
| `Acceleration` (`acceleration`) | 30 | Speed at which the velocity converges towards the move intent. |
| `Deceleration` (`deceleration`) | 35 | Slowing down without input (footprint path only). |
| `Gravity` (`gravity`) | 9.81 | Gravity applied by the controller. |
| `JumpSpeed` (`jump_speed`) | 5 | Initial vertical speed of the jump. |
| `CoyoteTimeSeconds` (`coyote_time_seconds`) | 0 | Jump window kept after leaving the ground. Zero disables the assist. |
| `JumpBufferSeconds` (`jump_buffer_seconds`) | 0 | How long a jump request is remembered before landing. Zero disables the buffer. |
| `DashSpeed` (`dash_speed`) | 0 | Horizontal speed imposed during a dash. Zero disables the dash. |
| `DashDurationSeconds` (`dash_duration_seconds`) | 0 | Duration of a dash. |
| `DashCooldownSeconds` (`dash_cooldown_seconds`) | 0 | Delay before a dash can start again. |
| `MaxSlopeAngle` (`max_slope_angle`) | 45 | Maximum angle considered walkable; must be in [0, 90). |
| `GroundSnapDistance` (`ground_snap_distance`) | 0.15 | Maximum distance of re-attachment to the ground. |
| `StepHeight` (`step_height`) | 0 | Maximum height of a step that can be climbed on the ground. Zero disables the step offset. |
| `ProfileName` (`collision_profile`) | `CollisionProfileNames.Pawn` | Collision profile of the character. Its blocked channels give the mask of the sweeps through `GetSweepChannelMask()` (resolved once per profile name). |
| `HitTriggers` (`hit_triggers`) | false | Whether triggers are included in the queries. |
| `WalkabilityMask` (`walkability_mask`) | 0 | Opaque walkability mask passed to the ground probe of the field (`ICollisionField`); 0 blocks nothing, a class bit present in the mask makes the cell non-walkable. |
| `MaxFallSpeed` (`max_fall_speed`) | 0 | Terminal fall speed; 0 leaves the fall unbounded. |
| `MinMoveDistance` (`min_move_distance`) | 0.001 | A requested displacement of a length equal or lower (same unit as the position) is dropped instead of applied. `0` applies every non-zero displacement (for an owner that advances by steps of one fixed unit); a zero displacement is still dropped. Cannot be negative. |
| `FieldMoveMode` (`field_move_mode`, text) | `Footprint` | Move mode against `World.CollisionField`. `Footprint`: the four corners of the footprint. `TriangleMover`: a circle of radius `Radius` moved by the stateful query of a triangle field (`ITriangleFieldMover`), ground sampled at the centre; falls back to `Footprint` if the field does not offer that query or does not have the same up axis ([ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md)). `HeadingDeflect`: the heading and deflection mode (the heading is an angle, a step is deflected by three probes, the foot rests on the plane of the triangle under the centre, a fixed step); it reads the eleven `Heading mode only` settings (`GroundOffset`, `SlopeMode`, `ProbeAngle`, `DeflectStep`, `MaxPasses`, `ObstacleContactStops`, `FrontWallDeflects`, `OrientToHeading`, `InputHeadingOffset`, `RaisesPushOnContact`, `RaisesSegmentEvents`), the segment event, the solids and `BeginExternalMove`; falls back to `Footprint` without a `TriangleMeshCollisionField` in the world ([ADR-0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md), [walk-mesh.md](walk-mesh.md)). `Validate()` refuses a value outside the enum. |
| `RaisesRegionEvents` (`raises_region_events`) | false | Evaluate the ground regions of the world for this controller, in any mode ([ground-regions.md](ground-regions.md)). |
| `MaxFlyingSpeed`, `FlyingAcceleration`, `FlyingDeceleration`, `FlyingDashExitSpeed` | 5, 30, 35, 0 | Flying mode only: see [character-motion.md](character-motion.md#configuration). |

`Validate()` also requires `Height >= 2 * Radius`, `0 <= SkinWidth < Radius`, non-negative speeds, accelerations, gravity, jump, jump and dash timings, `GroundSnapDistance`, `StepHeight`, `MaxFallSpeed` and `MinMoveDistance`, non-negative `ProbeAngle` and `DeflectStep`, `MaxPasses` of at least 1, and a non-empty profile name. The keys of the heading mode are listed with their defaults in [character-motion.md](character-motion.md#configuration).

There is no `LayerMask`: filtering goes through the channels of the collision profile.

## Public commands

> **PSX imitation:** this feature reproduces a behaviour of the original game (Alundra): a vertical displacement declared by the script once per logic tick and latched between frames (`SetExternalVerticalDisplacement`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

| Command | Role |
|---|---|
| `SetMoveIntent(Vector2 direction)` | Horizontal intent, normalized if its length exceeds 1; reset to zero if the mode is `Disabled`. An overload takes a `MoveIntentSource`. |
| `SetMoveIntent(Vector3 direction)` | Same intent as a direction of the world. Only the flying mode uses its vertical part. An overload takes a `MoveIntentSource`. |
| `SetMovementMode(CharacterMovementMode mode)` | Switches between walking and [flying](character-motion.md#flying-mode). |
| `RequestJump()` | Requests a jump for the next possible resolution (remembered for `JumpBufferSeconds`). Ignored while flying. |
| `RequestDash(Vector2 direction)` | Requests a horizontal dash and returns `true` if it is accepted; falls back to the current intent, then to the velocity, if the direction is zero. In flight, a non-zero direction gives a horizontal dash and the fallback keeps its three dimensions; `RequestDash(Vector3)` dashes in any direction ([Flying mode](character-motion.md#flying-mode)). Refused if the dash is disabled (`DashSpeed` or `DashDurationSeconds` is zero), running, cooling down, in `Disabled` mode or without a direction. |
| `RequestDash(Vector3 direction)`, `CancelDash()` | Dash in a direction of the world, and its early end (flying mode only). |
| `Stop()` | Cancels intent, jump, dash, timers, velocity, last displacements and contact report. |
| `Move(Vector3 requestedDisplacement)` | Moves the character through the collision solver and returns the displacement actually applied; used by the root motion bridge. |
| `Teleport(Vector3 position)` | Places the root without a sweep, then calls `Stop()`. An overload takes a triangle index (heading mode). |
| `SetControlMode(CharacterControlMode mode)` | Changes the source allowed to command the character; `Disabled` calls `Stop()` and sets the state to `Disabled`. |
| `SetVerticalVelocity(float)` | Replaces the vertical component (along up) of the velocity without touching the horizontal ones; no effect in `Disabled` mode. |
| `SetExternalVerticalDisplacement(float)` + `IsVerticalOwnedExternally` | When `IsVerticalOwnedExternally` is true, the vertical component of the displacement is no longer integrated by `Update`; the declared vertical displacement is latched until the next call (`Stop`, the copy constructor and `RestoreStateSnapshot` reset it to 0). |

Events: `JumpStarted`, `Landed`, `GroundChanged`.

Readable data: `MovementState`, `Velocity`, `IsGrounded`, `GroundNormal`, `GroundCollider`, `GroundVelocity`, `GroundSlopeAngle`, `LastCollisionHit`, `LastRequestedDisplacement`, `LastActualDisplacement`, `LastContact`, `MoveIntent`, `WorldMoveIntent`, `DebugSnapshot`, `ControlMode`, `MovementMode`, and the remaining timers `JumpBufferRemainingSeconds`, `CoyoteTimeRemainingSeconds`, `DashRemainingSeconds`, `DashCooldownRemainingSeconds` (`IsDashing`).

## `Update` pipeline (footprint and triangle mover modes)

In the heading mode (`field_move_mode` `HeadingDeflect` with a `TriangleMeshCollisionField` in the world), `Update` runs the walk of the walk mesh instead of the steps below ([walk-mesh.md](walk-mesh.md#the-heading-mode)).

1. Does nothing if `elapsedTime <= 0`, in `Disabled` mode (the state becomes `Disabled`) or without a `RootComponent`.
2. Resolves the up axis (`World.PhysicsWorld.SpacePolicy.Up`, `Vector3.Up` without a world; `Vector3.UnitZ` under the `TopDownElevation` policy) and the two horizontal axes h1, h2 (X, Y, Z order without the up axis). All motion computations use this basis.
3. Updates the timers (coyote, buffer, dash, cooldown), starts a requested dash.
4. Computes the horizontal velocity (acceleration or deceleration towards the intent, or the dash speed), then the vertical velocity (gravity, jump).
5. Inherited displacement from the linear velocity of the ground (`GroundVelocity`, except for a requested jump), then displacement of `velocity * elapsedTime` (its up component is excluded if `IsVerticalOwnedExternally`), each through `MoveWithCollisions`.
6. `MoveWithCollisions`: field/probe stage (see below), then up to 3 shape-sweep iterations (`MaxSweepIterations`): no hit, advance; hit, try a step offset (`TryStepMove`, if `StepHeight > 0` and on the ground), otherwise advance to the hit minus `SkinWidth` and project the rest on the collision plane (slide).
7. The velocity becomes the applied displacement divided by `elapsedTime`, then `UpdateGround` resolves the ground (a short downward sweep of `GroundSnapDistance`, `MaxSlopeAngle` limit, snap to the ground; or a field sample), publishes `GroundInfo`, `MovementState` and the events.

The sweep shape of a capsule is the capsule shrunk by `SkinWidth` (radius `Radius - SkinWidth`, cylinder length `Height - 2 * Radius`, floors at `0.001`); that of a box is the box of the fixture shrunk by `SkinWidth` per face. Sweeps go through `IPhysicsWorld.ShapeSweep` with the channel mask of the profile, `HitTriggers` and the collision component of the character as the exclusion. `IPhysicsWorld` also exposes `ShapeSweepPenetrating` (multi-hit), `WorldRayCast` and `NearBodyWorldRayCast`; the controller uses only `ShapeSweep`.

## Collision field (`World.CollisionField`)

> **PSX imitation:** this feature reproduces behaviours of the original game (Alundra): a blocked step that advances to the contact, testing an entity before the terrain cell. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

When `World.CollisionField` (`ICollisionField`, not serialized) is installed, it replaces the snap sweep in `UpdateGround` and filters the horizontal displacement: the basis `(up, h1, h2)` comes from the simulation space policy, and the foot and the horizontal half-extent are resolved from the fixture (`ResolveFootprint`, Box or Capsule). Consumer contract: [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md).

An axis is blocked when a corner of the footprint, at the candidate position, has no ground, a non-walkable ground or a ground higher than foot + `StepHeight`. The axes are resolved one after the other (h1 then h2).

**Contact on the field (ADR-0045).** A blocked step on one axis advances up to the contact (bisection on the position of the root, `ContactBisectionIterations` = 24, no margin on the grid) instead of being rejected whole, for `Move` as for the two displacements of `Update`. The contact is exact to one ULP (or to 1e-3 px, the threshold of the rigid sweep). `H1Curtailed` / `H2Curtailed` mean "step shortened on this axis" even when the remaining displacement is not zero, and the velocity of `Update` keeps the partial value at the frame of the contact. There is no sliding along walls when a single corner touches. These indicators are reliable only on the field/probe path: they are `false` when neither field nor probe is installed (the sweep-only path reports `SweepHit`).

**Dynamic obstacles (ADR-0047).** A game can install on `World.MovementObstacleProbe` an `IMovementObstacleProbe` probe (`CasaEngine.Framework.Physics`): `TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)` returns true when an obstacle blocks the candidate root (`obstacle` is non-null exactly in that case). The rule of what is an obstacle belongs to the game; the engine has no registry. Contract: O(number of obstacles), no allocation, callable several times per entity and per frame, modifies nothing, throws no exception on every frame; it is consulted only in the field stage, for a non-zero axis, and never returns the mover itself. In that stage, each attempt (whole step, one-ULP pre-probe, bisection, final check) asks the probe first with the candidate root, then the field if installed: without a field only the probe blocks; without a probe the behaviour is bit-for-bit identical. The contact is exact, by the same bisection, and the advance stays per axis (h1 then h2), with no sliding along an obstacle. `CharacterControllerContactReport.H1Obstacle` / `H2Obstacle` give, per axis, the obstacle of the last blocked attempt (the closest to the contact); they are null when the axis is not shortened or when the field blocked last, and are cleared with the displacement half of the report. In `Update`, which resolves two displacements (inherited from the ground, then velocity), the obstacle of an axis is the one of the velocity call if it shortened that axis, otherwise the one of the ground call. Cost per non-zero axis: 1 probe call when the axis is free, 2 when the mover pushes an established contact, 26 to 30 (27 counted in the code: the whole step, the pre-probe, 24 bisection tests and the final check) at the single frame where the contact is established. Trace: under `DisplayPhysics`, the physics debug view calls `DrawDebug` of the probe (coordinates of the simulation space of the world), and `PhysicsDebugDrawerExtensions.DrawAabb` draws a box.

Limits of the probe: it filters only the field stage (the rigid sweep and the stair step that follow do not consult it); only the arrival point of each attempt is tested, so an obstacle thinner than the step can be crossed; a mover that overlaps an obstacle gets out only with a step that leaves the whole overlap; each mover sees the obstacles in their state at the moment of its own call, so the result follows the deterministic order in which the movers move (and, under a fixed step, each sub-step sees the state of its moment).

## Companion components

All under `CasaEngine/Framework/Scene/Entities/Components/` unless noted. The animation and root motion bridges and the MoveTo driver are `IWorldSystemDrivenComponent` (updated by `CharacterMotionSystem`), not the ragdoll bridge:

- `CharacterControllerAnimationBridgeComponent`: turns the state of the controller into `CharacterControllerLocomotionAnimationData` for the animation. The engine has no `AnimatorComponent` and no `SetFloat` / `SetBool` API: a bridge or the game translates this data to `SkinnedMeshComponent` / `AnimationController`.
- `CharacterControllerRootMotionBridgeComponent`: a root motion delta (`SkinnedMeshComponent.ConsumeRootMotionDelta()`, `RootMotionMode`) is not applied directly to the transform: it goes through `Move`, so through the same collision solver as gameplay motion.
- `CharacterControllerRagdollBridgeComponent`: ragdoll transition (`RegisterRagdollBody`, `IsRagdollActive`; saves the controller state on entry, `SyncRootFromReferenceBodyOnExit` and `RestoreVelocityFromReferenceBodyOnExit` govern the exit).
- `CharacterControllerMoveToDriverComponent`: driver for a move to a point (the older form of `CharacterMotionSystem.MoveTo`, hidden from the editor).
- `CharacterControllerNavigationDriverComponent` and `CharacterControllerSteeringBridgeComponent` (`CasaEngine/Framework/AI/Navigation/`): drive the controller from `NavigationAgentComponent` and the steering.

## Possession and cutscenes

`Controller.Possess(entity)` captures the `ControlMode` of the component and applies `Player` (`PlayerController`) or `AI` (`AIController`), then restores the captured mode at `UnPossess`: see [gameplay-possession.md](gameplay-possession.md). A cutscene takes authority (`Cutscene`), sends intents or teleports the character through the public API, then gives authority back. `CutsceneActionCoroutineFactory` provides the MoveTo actions (resolved by the motion service and the `CharacterControllerComponent`) and the NavigateTo actions (resolved by `NavigationAgentComponent` and `CharacterControllerNavigationDriverComponent`).

## Limits

- No dedicated initial depenetration in the controller: a mover that starts already in collision is not recovered (`ShapeSweepPenetrating` exists on `IPhysicsWorld` but the controller does not use it).
- Moving platforms: only the linear velocity of the ground is inherited; rotation and attachment are not followed.
- No debug draw specific to the controller: the data is exposed (`DebugSnapshot`, `LastContact`) for the inspector, the tests or a future overlay. `PhysicsDebugViewRendererComponent` draws the physics of the Bepu backend and the obstacle probe, not the controller.
- The solver tests use a controlled `IPhysicsWorld` to check the ground, wall and slope cases (`CasaEngine.Tests/Physics/CharacterController*Tests.cs`); the native physics tests cover the public convex sweeps separately.
- Engine constraint: no LINQ, no closures and no avoidable allocation in `Update` or in the motion resolution.
- Defects of the review that touch this page: `Move` ignores the heading mode, and `AdvanceBlockedAxisToContact` can return an advance that was not tested (D1, D4); see [the review](../audits/retrodoc-review-character-motion.md) and the list in [character-motion.md](character-motion.md#limitations).
