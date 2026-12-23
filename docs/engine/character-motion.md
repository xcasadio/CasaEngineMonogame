# Character motion

> **Status:** Implemented
> **Verified against:** `bb78b7d43`; the flying mode (ADR-0402) against `60094b11c`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a game moves a character: the `CharacterControllerComponent`, its three field move modes (footprint, triangle mover, and the heading mode on a walk mesh), the flying mode, steps, jumps, `MoveTo`, solids and push, ground regions and the settings that tune them. The page also names what is not covered or not verified.
> **Code:** `CasaEngine/Framework/Scene/CharacterMotion/` (`CharacterMotionSystem`, `ICharacterMotionService`, `ICharacterMotionHandle`, `CharacterMoveToOptions`, `CharacterMotionCommand`, `CharacterMotionAuthority`, `CharacterExternalMove`, `JumpMove`, `LadderMove`), `CasaEngine/Framework/Scene/Entities/Components/CharacterController*.cs`, `CasaEngine/Framework/Scene/Entities/Components/SolidCylinderComponent.cs`, `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs`, `CasaEngine/Framework/Scene/Regions/`, `CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs`

## Objective

A character in CasaEngine does not move by itself and is not driven by forces. Your game (a script, a cutscene, an AI) says where it wants to go; the **controller** resolves that wish against the ground and the walls and writes the position of the entity. This page is the entry point of the system: it tells which piece does what, which mode to choose and how to ask for a movement.

Other pages go deeper, and this one links them instead of repeating them:

- the footprint and sweep mode (gravity, jump, dash, step offset, obstacle probe): [character-controller-features.md](character-controller-features.md);
- the walk mesh asset, the locator, the segment events, the jump and ladder moves: [walk-mesh.md](walk-mesh.md);
- ground regions and the interaction target by facing: [ground-regions.md](ground-regions.md);
- the triangle field itself: [triangle-collision-field.md](triangle-collision-field.md);
- how the pieces work inside: [../architecture/character-motion.md](../architecture/character-motion.md).

No OpenSpec spec covers this system (none in `openspec/specs/` is named after it), so no requirement is linked.

## Concepts

### Controller and motion system

- `CharacterControllerComponent` (`CasaEngine/Framework/Scene/Entities/Components/`) is an `EntityComponent`. It reads an **intent**, resolves it and writes the position of the root component of its entity.
- `CharacterMotionSystem` (`CasaEngine/Framework/Scene/CharacterMotion/`) is the world system that updates every active controller, in a fixed order, once per **step**. Each world has one: `World.CharacterMotion`. A controller is driven by it only while the component is active; `Entity.Update` does not update it when the entity is in a world.
- A game gives intents directly (`SetMoveIntent`), or asks the system for a `MoveTo`, or hands the position to a jump or a ladder.

### Intent

The intent is a `Vector2` of length at most 1 (a longer one is normalized). Its length is the fraction of `MaxHorizontalSpeed` the character aims at. The intent maps onto the two horizontal axes of the controller as `h1 * x - h2 * y`: with Z up, `x` goes along +X and `y` goes along **minus** Y. `SetMoveIntent(direction, source)` also records where the intent comes from (`MoveIntentSource.Player` or `Other`); only a `Player` intent is turned by `InputHeadingOffset`.

### Control mode and authority

`ControlMode` (`Player`, `AI`, `Script`, `Cutscene`, `Disabled`; JSON `control_mode`) tells which source may command the character. `Disabled` stops the controller and ignores intents and jumps. When several sources command one controller during the same step, the system keeps the command of the highest `CharacterMotionAuthority`: `Steering` 50, `Navigation` 60, `Player` 80, `Script` 90, `Cutscene` 100. On a tie the first command submitted wins. A `MoveTo` request and the legacy driver submit `Cutscene`; no code of the repository submits `Player` or `Script`.

### Field move modes

`CharacterControllerSettings.FieldMoveMode` (JSON `field_move_mode`) picks how the controller moves against `World.CollisionField` ([ADR-0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md)):

| Mode | The character is | Needs | Falls back to |
|---|---|---|---|
| `Footprint` (default) | a box or capsule fixture, tested at the four corners of its footprint, with gravity, jump, dash and step offset | a `CollisionComponent` with a box or capsule fixture, and a physics world; a field and a probe are optional | none |
| `TriangleMover` | a circle of radius `Radius` that the triangle field slides along its walls; the ground is sampled under the centre | the same as `Footprint`, and a field that offers `ITriangleFieldMover` with the same up axis ([ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md)) | `Footprint` |
| `HeadingDeflect` | a point on a triangle of a walk mesh, walking along a heading that three probes deflect away from walls; no gravity | a `TriangleMeshCollisionField` as `World.CollisionField` (installed by a `CollisionMeshComponent`); no `CollisionComponent` | `Footprint` |

These modes say how a character **walks**. `CharacterControllerComponent.MovementMode` (`Walking` by default, or `Flying`) says whether it walks at all: see [Flying mode](#flying-mode).

### Heading, triangle and step (heading mode)

- **Triangle.** The controller keeps the index of the triangle it stands on (`CurrentTriangleId`, -1 when there is none or in another mode).
- **Heading.** An angle in radians (`CurrentHeading`), zero on the first horizontal axis of the mesh, whose sense follows the winding of the mesh. The conversions are `TriangleMeshCollisionField.GetHeadingDirection` and `GetHeadingOfDirection`.
- **Step.** One update of the controller. The step length is the speed times the duration of the step, shortened by the slope; the speed rises towards `intent length * MaxHorizontalSpeed` at `Acceleration`.
- **Deflection.** Up to `MaxPasses` passes turn the heading by `DeflectStep` away from a wall or an obstacle seen by a probe at `heading ± ProbeAngle` or straight ahead; if no pass is free, the step is **refused** and the character does not move. The deflection lasts one step.

The full rules of the heading mode are in [walk-mesh.md](walk-mesh.md#the-heading-mode).

## Features

### Footprint mode

> **PSX imitation:** this feature reproduces behaviours of the original game (Alundra): a collision box whose far edge is exclusive by one 16.16 fixed-point unit, and a blocked step that advances to the contact, testing an entity before the terrain cell. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

The default mode. The controller applies gravity, jumps (`RequestJump`, with optional coyote time and jump buffer), dashes (`RequestDash`), steps over a ledge up to `StepHeight`, snaps to the ground, and sweeps its fixture with `IPhysicsWorld.ShapeSweep`. With a `World.CollisionField` installed, it also tests the four corners of its footprint against the field, axis by axis; a blocked step advances up to the contact instead of being rejected. A game can install a `World.MovementObstacleProbe` (`IMovementObstacleProbe`) that blocks the step before the field is asked. The whole mode is described in [character-controller-features.md](character-controller-features.md).

### Triangle mover mode

The field moves the character as a circle and slides it along its walls; the ground is read under the centre. The setting is `field_move_mode: "TriangleMover"`. The obstacle probe is still asked first, axis by axis. See [triangle-collision-field.md](triangle-collision-field.md) and ADR-0168.

### Heading mode on a walk mesh

The mode of `Projects/WalkMeshSample`. The root rests on the plane of the triangle under the centre, plus `GroundOffset`; there is no gravity, no footprint and no `CollisionComponent`. In this mode:

- `RequestJump` and `RequestDash` have no effect: the step does not read them. The jump of this mode is a `JumpMove`. `RequestDash` still returns `true` for a configured dash that never starts, and the requests stay armed (D9, see [the review](../audits/retrodoc-review-character-motion.md)).
- `Teleport(position, triangleIndex)` places the character on a given triangle; `Teleport(position)` makes the controller look the triangle up.
- `OrientToHeading` writes the orientation of the entity from the heading.
- `LastContact.WalkMeshObstacles` lists the entities touched during the step, in the order of the first contact.
- A step reports its result in `LastRequestedDisplacement`, `LastActualDisplacement` and `LastContact` (`H1Curtailed`, `H2Curtailed` are true when the step was refused or shortened).

### Flying mode

A flying character moves in three dimensions, without gravity nor ground ([ADR-0402](../decisions/0402-a-character-flies-by-a-movement-mode.md)). It suits flight, swimming, weightlessness or a drone. The mode is a state of the component, not a setting: change it with `SetMovementMode(CharacterMovementMode.Flying)`, or start in it with `"movement_mode": "Flying"`, next to `control_mode`. The field move mode is kept for the return to the ground.

- **Mode changes** keep the position, the velocity, the control mode and the intent. They cancel a pending jump, a dash and a `JumpMove` or `LadderMove`. Back in `Walking`, the character falls until it finds the ground; in the heading mode it is put at once on the triangle below, however far, so land close to the ground.
- **Intent.** `SetMoveIntent(Vector3)` takes a direction of the world, of length 1 at most (a longer one is normalized), and `WorldMoveIntent` reads it back. The `Vector2` overload gives a horizontal flight, so `MoveTo`, navigation and cutscenes work, at a constant height. In `Walking`, only the horizontal part counts.
- **Speed.** The velocity goes in a straight line to the intent times `MaxFlyingSpeed`, at `FlyingAcceleration`. Without intent the character brakes at `FlyingDeceleration`, then hovers. For an immediate stop, call `Stop()`: it clears the velocity, the intent, the dash and its cooldown, and the character keeps flying.
- **Dash.** `RequestDash(Vector3)` moves the character at `DashSpeed` for `DashDurationSeconds` in any direction, then waits for `DashCooldownSeconds`: the dash settings of the walk. Only the direction of the vector counts; a zero vector means the intent, then the velocity. The direction is fixed until the end, whatever the intent does. At the end, the speed is limited to `FlyingDashExitSpeed`: 0 stops the character, a high value keeps the momentum. `CancelDash()` ends the dash early in the same way, for example against a wall. In `Walking`, `RequestDash(Vector3)` uses the horizontal part and `CancelDash()` returns false.
- **What does not apply:** gravity, the fall speed limit, jumps (`RequestJump` is ignored), the ground snap, the step height, moving platforms, and `IsVerticalOwnedExternally`. `IsGrounded` is false and `MovementState` is `Flying`.

**Collisions.** The volumes that the collision profile blocks stop the character in every direction, floors and ceilings included, and it slides along them. It never crosses a thin wall, even during a dash. The velocity loses its part directed into each surface, so a character that pushes against a wall has a zero velocity.

- `World.MovementObstacleProbe` is asked as in the footprint mode, on the two horizontal axes.
- `World.CollisionField` is ignored: it only knows the height of a ground. The log says it once per controller. A world whose ground is only a field needs volumes for its flying characters.
- The tested volume keeps the orientation it has when walking, whatever the rotation of the entity. To lean a body, turn its model.
- The character stops within `SkinWidth` of the surface. Far from the origin the distance grows with the rounding of the positions: it passes the default `SkinWidth` from about 8,000 units, and reaches 0.25 at 65,536.
- Between two walls, `SweepHit` is given at every update that pushes, but after an oblique impact the second wall can be missed for a few updates: `ContactNormal` is then the normal of the other one.
- The obstacle probe sees the requested displacement, not what a slide adds: a character that slides down a slope can be carried into an obstacle that only the probe knows.
- Change the mode in `BeforeStep` or between two updates. From a handler of `Landed`, `GroundChanged` or `JumpStarted`, the change is kept, but `MovementState` may be wrong until the next update.

**Knowing that a movement is blocked.** After each update, `LastContact.SweepHit` says whether a volume was touched and `LastContact.ContactNormal` gives its normal, the one most opposed to the requested displacement when there are several. The normal is zero for a character placed well inside a volume: it cannot move, and there is no way out to compute. A character that pushes gets its contact at every update. The engine does not decide what "blocked" means: a usual rule is a contact, and little velocity left in the wanted direction. A knockback may stop at the first contact, a dash may accept to slide. The obstacles of the game probe are in `H1Obstacle` and `H2Obstacle`, without a normal.

**Saved states.** `CaptureStateSnapshot` and `CaptureInputSnapshot` hold the movement mode (state only) and the three-dimensional intent and dash; the state also holds the normal of the last contact in flight. A snapshot saved before the flying mode existed loads as `Walking`.

**Landing** is a decision of the game: read a contact whose normal points up, then call `SetMovementMode(CharacterMovementMode.Walking)`.

**Update rate.** An update integrates the motion exactly: with constant orders and nothing in the way, the character is at the same place at 30, 60 or 144 updates per second. Orders that change all the time, such as a curve around a target, are different: they change once per update, so the path depends on the rate. Set `World.CharacterMotion.FixedTimeStep` (or `character_motion_fixed_step` in the world file) and give the orders in `BeforeStep`; the path is then identical at every frame rate. This setting changes the step of every character of the world. To draw the movement smoothly between two steps, use the render interpolation ([ADR-0350](../decisions/0350-logic-steps-are-drawn-interpolated.md)). The walking modes do not have the exact integration.

A fast curve is an intent that turns at each step, with a high `MaxFlyingSpeed` and a high `FlyingAcceleration`.

### Moves handed to a script: jump and ladder

`controller.BeginExternalMove(move)` (heading mode only) hands the position to a `JumpMove` (an arc to a target triangle, in a fixed number of steps) or a `LadderMove` (a climb along a segment, driven by the intent). While it runs, the controller applies no gravity, looks up no ground, tests no wall and evaluates no segment event. `CancelExternalMove()` ends it. `ExternalMove` is the active move, or null. Rules and examples: [walk-mesh.md](walk-mesh.md#jump-and-ladder).

### MoveTo

`world.CharacterMotion.MoveTo(entity, destination, options, owner)` walks an entity to a point; `MoveTo(entity, targetEntity, options, owner)` follows an entity whose position is read again at each step. Both return an `ICharacterMotionHandle` (`IsActive`, `HasCompleted`, `HasReachedDestination`, `HasTimedOut`, `Cancel()`).

| `CharacterMoveToOptions` member | Default (`CharacterMoveToOptions.Default`) | Effect |
|---|---|---|
| `StoppingDistance` | 0.1 | The request arrives when the horizontal distance to the destination is at most this (or 0.0001, whichever is larger) |
| `TimeoutSeconds` | 0 | 0 means no timeout; otherwise the request ends with `HasTimedOut` |
| `ControlMode` | `Cutscene` | Mode set on the controller while the request runs |
| `ArrivalRadius` | 0 | When above 0, replaces `StoppingDistance`; the radius of the `SolidCylinderComponent` of a followed entity is added |
| `JumpToTargetWithinStep` | false | Heading mode: when the target is less than one step away, walks the mesh straight to it and arrives; refused if a wall is met |

- The distance and the direction use the two horizontal axes of the controller, so `MoveTo` works with Y up and with Z up. The height difference is ignored.
- The intent is the horizontal vector to the destination, normalized above length 1: inside one unit of the target the character slows down. With `JumpToTargetWithinStep` the intent is always of full length.
- The request sets the control mode when it starts and gives the previous one back when it ends. It stops the controller when it ends. It does not drive a controller that is not active in the world: it waits, and its timeout keeps counting.
- A request ends without arrival when the entity or the followed entity has no root component. There is no path finding: the character walks straight and slides along walls. For paths, see the navigation drivers (S25, not covered here).
- `owner` is any object. `CancelOwner(owner)` cancels all its requests; `HasRequestsFor(owner)` tells whether it has an active one. `Cancel(handle)` does the same for one request.

The cutscene action `MoveTo` calls the same method with `ControlMode = Cutscene` (`CutsceneActionCoroutineFactory.TryStartMoveTo`).

### Solids, push and interaction

`SolidCylinderComponent` (JSON `radius`, `half_height`, `is_solid`, `is_interactive`) puts an entity in `World.Solids`. A controller in heading mode is blocked by the solids at each probe, and, with `raises_push_on_contact`, raises `SolidCylinderComponent.Pushed(solid, pusher)` once per step on each solid it touched. `World.Solids.TryFindInteractionTarget(...)` finds the interactive entity in front of a character. The rules are in [walk-mesh.md](walk-mesh.md#solids-and-who-to-talk-to) and [ground-regions.md](ground-regions.md#interaction-target-by-facing).

### Trigger segments and ground regions

Once per step, after all the controllers moved, the system evaluates the trigger segments of the world (`World.SegmentTriggers`, for controllers with `raises_segment_events`, heading mode only) then its ground regions (`World.GroundRegions`, for controllers with `raises_region_events`, any mode). See [walk-mesh.md](walk-mesh.md#segment-events) and [ground-regions.md](ground-regions.md).

### Vertical motion owned by the caller

> **PSX imitation:** this feature reproduces a behaviour of the original game (Alundra): a vertical displacement declared by the script once per logic tick and latched between frames. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

Footprint and triangle mover modes only. With `IsVerticalOwnedExternally` true, the controller applies no gravity and integrates no vertical velocity; the owner declares the vertical displacement with `SetExternalVerticalDisplacement(float)`. The value stays in force, frame after frame, until the next call (`Stop`, `Teleport`, the copy constructor and `RestoreStateSnapshot` reset it to 0). `SetVerticalVelocity(float)` sets the vertical component of the velocity without touching the horizontal ones.

### Fixed step

> **PSX imitation:** this feature reproduces the logic clock of the original game (Alundra): ticks accumulated from real time, with a cap per frame. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

`CharacterMotionSystem.FixedTimeStep` is 0 by default: one step is one whole frame. With a positive value, the system accumulates the elapsed time and runs as many whole steps of that duration as it holds, up to `MaxStepsPerFrame` (4 by default). When that cap is reached the rest of the accumulator is dropped. In a world file the value is the key `character_motion_fixed_step` (seconds, read as `max(0, value)`). `BeforeStep` and `AfterStep` (`Action<float>`, the duration of the step) run once per step: `BeforeStep` first, `AfterStep` last. `BeforeStep` is the place for a script that must act before the movement.

### Companion components

- `CharacterControllerAnimationBridgeComponent`: each step, builds `CharacterControllerLocomotionAnimationData` from the controller (`LocomotionData`) for the animation side. `IsFlying`, `IsDashing`, `Speed` and `VerticalSpeed` describe a flight; while flying, `MoveDirection` has three dimensions and `NormalizedSpeed` is the speed over `MaxFlyingSpeed`.
- `CharacterControllerRootMotionBridgeComponent`: applies the root motion delta of an animated mesh through `Move`, so it goes through the collision solver (see the limitation D1 below for the heading mode).
- `CharacterControllerRagdollBridgeComponent`: `EnterRagdoll` / exit transition; it is not driven by the system, you call it.
- `CharacterControllerMoveToDriverComponent`: an older driver of the same job as `MoveTo`; hidden from the editor (`[Browsable(false)]`). Prefer `MoveTo`.
- The navigation driver and the steering bridge (`CasaEngine/Framework/AI/Navigation/`) belong to the navigation system.

## Prerequisites

- The entity is in a world and active; its `RootComponent` exists. The controller registers with the motion system when the component becomes active.
- Footprint and triangle mover modes: a `CollisionComponent` with a box or capsule fixture on the entity and a physics world (`ValidateDependencies` lists these). Without them, a requested displacement is applied as is.
- Heading mode: a `CollisionMeshComponent` that installs a `TriangleMeshCollisionField` in the world (see [walk-mesh.md](walk-mesh.md#the-component)), and a root placed on the mesh (see Constraints).
- A world that uses the heading mode also sets its simulation space (the sample uses `identity_3d_z_up`) to match the up axis of the mesh.

## Configuration

A controller is a component of an entity in a `.world` file. The player of `Projects/WalkMeshSample/WalkMeshWorld.world`:

```json
{
  "type": "CharacterControllerComponent",
  "settings": {
    "radius": 0.3, "height": 0.8, "skin_width": 0.02,
    "max_horizontal_speed": 4.0, "acceleration": 1000.0, "deceleration": 1000.0, "gravity": 0.0,
    "field_move_mode": "HeadingDeflect",
    "ground_offset": 0.4, "slope_mode": "PerAxis", "orient_to_heading": true,
    "raises_push_on_contact": true, "raises_segment_events": true
  }
}
```

(The component carries an `id` and a `name` too; they are left out here.) Every key of `settings` is optional and keeps its default when absent; `control_mode` (a sibling of `settings`) defaults to `Player`. `CharacterControllerSettings.Load` and `Validate` throw an `InvalidOperationException` on an invalid value, except `slope_mode`, which `Enum.Parse` reads and which throws an `ArgumentException` when the name is unknown (D6).

The keys common to all modes (`radius`, `height`, `max_horizontal_speed`, `gravity`, `jump_speed`, `step_height`, ...) are in the table of [character-controller-features.md](character-controller-features.md#settings-charactercontrollersettings). The keys below are those of the heading mode and of the events (the property is `CharacterControllerSettings.<PascalCase>`):

| Key | Default | Role |
|---|---|---|
| `ground_offset` | 0 | Distance, along up, between the plane under the centre and the root |
| `slope_mode` | `None` | `None`, `Uniform` or `PerAxis`: how the slope shortens a step |
| `probe_angle` | 45 degrees (radians in the file) | Angle between the heading and each side probe |
| `deflect_step` | 11.25 degrees (radians) | Turn at each deflection pass |
| `max_passes` | 16 | Passes before a step is refused; at least 1 |
| `obstacle_contact_stops` | false | An obstacle refuses the step instead of deflecting it |
| `front_wall_deflects` | true | A wall or obstacle straight ahead turns the heading |
| `orient_to_heading` | false | Write the entity orientation from the heading |
| `input_heading_offset` | 0 | Angle (radians) added to the heading of a `Player` intent |
| `raises_push_on_contact` | false | Raise `Pushed` on the solids touched in a step |
| `raises_segment_events` | false | Evaluate the trigger segments for this controller |
| `raises_region_events` | false | Evaluate the ground regions for this controller (any mode) |
| `field_move_mode` | `Footprint` | `Footprint`, `TriangleMover` or `HeadingDeflect` (text; a number or an unknown name is refused) |

The flying mode reads four more keys of `settings`, and `movement_mode`, a sibling of `settings` like `control_mode` (`Walking` by default, or `Flying`):

| Key | Default | Role |
|---|---|---|
| `max_flying_speed` | 5 | Maximum speed, in any direction |
| `flying_acceleration` | 30 | Acceleration towards the velocity of the intent; 0 leaves the velocity as it is |
| `flying_deceleration` | 35 | Braking without intent; 0 leaves the velocity as it is |
| `flying_dash_exit_speed` | 0 | Highest speed kept when a dash ends in flight |

A negative or non-finite value and an unknown mode are refused at load. The editor writes these five keys only when they differ from their defaults, so saving an older world does not add them.

World keys: `character_motion_fixed_step` (seconds, written only when above 0), `space_policy`. `SolidCylinderComponent` keys: `radius` (0.5), `half_height` (1), `is_solid` (true), `is_interactive` (false).

### Walkability mask

> **PSX imitation:** this feature reproduces the polarity of the walkability mask of the field of the original game (Alundra): a class bit set in the mask makes a cell non-walkable. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

`walkability_mask` (default 0) is an opaque mask passed to the ground probe of the field (`ICollisionField.TrySampleGround`). With 0 nothing is blocked; a class bit set in the mask makes a cell of that class non-walkable. The heading mode does not read it.

## Required components

| Component | Role | Needed by |
|---|---|---|
| a root `SceneComponent` (for example `StaticModelComponent`) | holds the position the controller writes | every mode |
| `CharacterControllerComponent` | the controller | every mode |
| `CollisionComponent` (box or capsule fixture) | the fixture swept and footprinted | `Footprint`, `TriangleMover` |
| `CollisionMeshComponent` (on another entity) | installs the walk mesh as `World.CollisionField` | `HeadingDeflect` |
| `SolidCylinderComponent` | blocks other characters, can be pushed or talked to | optional, heading mode |
| animation, root motion, ragdoll bridges | link to the animation system | optional |

In `Projects/WalkMeshSample` each character is one entity with a model root, a `CharacterControllerComponent` and a `SolidCylinderComponent`, and one entity `field` carries the `CollisionMeshComponent`.

## Visible lifecycle

1. The world loads; each component that becomes active registers with `World.CharacterMotion`.
2. Every frame the world updates its runtime systems (coroutines and cutscene clocks, then `CharacterMotion`), then its entities, then the gameplay script. An intent a script sets during its update is therefore used at the next step.
3. In heading mode, the first step looks the triangle up (or takes the one given to `Teleport`) and puts the root on its plane. A root placed too low finds no triangle and does not move (see Constraints).
4. Each step, in this order: `BeforeStep`; navigation and steering agents; `MoveTo` requests; drivers and bridges build commands; the highest-authority command per controller is applied; every controller updates; segments, then regions, are evaluated; animation bridges update; finished `MoveTo` requests are removed; `AfterStep`. The system's internal details are in [the architecture document](../architecture/character-motion.md#update-and-render-order).
5. A deactivated entity leaves the system; its `MoveTo` requests wait and end when the controller leaves the world.

## C# usage

Namespaces: `CasaEngine.Framework.Scene.CharacterMotion`, `CasaEngine.Framework.Scene.Entities.Components`. The snippets come from `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs` (`UpdatePlayer`, `UpdatePatrol`, `UpdateFollower`, `TryJump`, `TryClimb`), built into the gameplay DLL of the sample.

Give an intent each frame (the camera looks toward +y, so up is minus y):

```csharp
var intent = new Vector2((right ? 1f : 0f) - (left ? 1f : 0f), (down ? 1f : 0f) - (up ? 1f : 0f));
_playerController.SetMoveIntent(intent, MoveIntentSource.Player);
```

Walk to a point, and follow an entity until it is within an arrival radius:

```csharp
var options = CharacterMoveToOptions.Default;
options.StoppingDistance = 0.15f;
options.TimeoutSeconds = WalkTimeout;
_patrolWalk = _world.CharacterMotion.MoveTo(_patrol, _waypoints[_patrolIndex], options, this);

var followOptions = CharacterMoveToOptions.Default;
followOptions.ArrivalRadius = 1f;
followOptions.TimeoutSeconds = WalkTimeout;
_followerWalk = _world.CharacterMotion.MoveTo(_follower, _player, followOptions, this);
```

(The sample reuses the name `options` for the second call; the second variable is renamed here for the page.) Poll `handle.IsActive` to know when a request is over, and `HasReachedDestination` or `HasTimedOut` to know how it ended.

Start a jump and a ladder (heading mode):

```csharp
_playerController.BeginExternalMove(new JumpMove(root, target, ground.TriangleId, JumpSteps, JumpHeight));
_playerController.BeginExternalMove(new LadderMove(bottom, bottomGround.TriangleId, top, topGround.TriangleId, LadderIntentAxis.ForwardBackward, LadderSpeed));
```

Set the fixed step and hook the steps (from `CasaEngine.Tests/CharacterMotion/CharacterMotionWalkMeshTests.cs`, `StepHooks_RunOncePerFixedStep_BeforeAndAfterTheMovement`):

```csharp
rig.World.CharacterMotion.FixedTimeStep = 0.1f;
rig.World.CharacterMotion.BeforeStep += dt => log.Add(Format("B", dt));
rig.World.CharacterMotion.AfterStep += dt => log.Add(Format("A", dt));
```

Fly (from `CasaEngine.Demos/Demos/FlyingCharacterDemo.cs`): change the mode, dash, and stop at once:

```csharp
_controller.SetMovementMode(flies ? CharacterMovementMode.Walking : CharacterMovementMode.Flying);
_controller.RequestDash(_heldDirection);
_controller.Stop();
```

Fly a fast curve around an axis, with orders given at each fixed step (same file, `Initialize`, `GiveOrders` and `CurveDirection`; `MaxFlyingSpeed` is 14 and `FlyingAcceleration` 120):

```csharp
_world.CharacterMotion.FixedTimeStep = StepSeconds;
_world.CharacterMotion.BeforeStep += OnBeforeStep;

// In OnBeforeStep, through GiveOrders:
_controller.SetMoveIntent(CurveDirection(_character.RootComponent.Position, _heldDirection.Y));

// CurveDirection: along the circle, corrected toward it.
Vector3 tangent = Vector3.Cross(Vector3.Up, outward);
float correction = MathHelper.Clamp((CurveRadius - distance) * CurveCorrection, -1f, 1f);
return Vector3.Normalize(tangent + outward * correction + Vector3.Up * vertical);
```

A circle of radius `r` at speed `v` needs an acceleration of `v * v / r` at least: below that, the character drifts outward.

Build a controller by code (the test helpers `CreateWalkMeshRig` and `CreateRig` of `CasaEngine.Tests/CharacterMotion/CharacterMotionWalkMeshTests.cs`; `TestSceneComponent` is a test class):

```csharp
var entity = new Entity { RootComponent = new TestSceneComponent() };
var controller = new CharacterControllerComponent();
var settings = controller.Settings;
settings.MaxHorizontalSpeed = speed;
settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
controller.Settings = settings;
entity.AddComponent(controller);
world.AddEntity(entity);
controller.Teleport(position, triangleId);
```

(Excerpt: the helper also sets `Acceleration`, `Deceleration` and `Gravity`; `Settings` returns the live object, and assigning it back validates and copies it.)

## Verified examples

- Flying mode: `CasaEngine.Tests/Physics/CharacterFlyingSettingsTests.cs` and `CharacterControllerFlying*Tests.cs`, with the real physics backend, at 30, 60 and 144 updates per second.
- `FlyingCharacterDemo`, started with `CASAENGINE_START_DEMO="Flying character"` and `CASAENGINE_FLYING_DEMO_AUTOPILOT=1`, which plays a fixed sequence and logs the end of each phase: two runs gave the same values. The character stops under the ceiling with the contact normal (0, -1, 0), and after 4 seconds of curve at speed 14 it is 4.02 from the pillar axis, for a radius of 4. Two captures were read. The keys and the game pad were not tried.
- `Projects/WalkMeshSample`, run on a temporary copy with `CasaEngine.Launcher.exe`: the window opened, the log reported 64 triangles, 4 waypoints and the player on triangle 0, the patrol (blue) walked on the plateau between two captures, and editing the player's `ground_offset` and root height raised the yellow box. This is replayed in [the tutorial](../tutorials/character-on-a-walk-mesh.md). The keyboard-driven moves (walk, jump, ladder, gate, talk) were **not** run: the replay cannot press keys.
- Tests: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.CharacterMotion|FullyQualifiedName~CharacterController|FullyQualifiedName~WalkMeshSample|FullyQualifiedName~CharacterFieldMoveMode"` ran 363 tests, 363 passed. They cover the system in `CasaEngine.Tests/CharacterMotion/` (fixed step, walk mesh requests, external moves, solids, ground regions, segments) and the controller in `CasaEngine.Tests/Physics/CharacterController*Tests.cs`; `WalkMeshSampleDataTests` drives the moves the sample's script asks for.
- The footprint and triangle mover modes were exercised by those tests only. `CasaEngine.Demos` (`TriangleCollisionFieldDemo`, `PlayerInputDemo`) was launched once after the flying mode was added: no error, and the automatic walk of the first one climbed the ramp and crossed both regions. `CutsceneMoveToDemo` was not launched by hand.

## Editor integration

The Inspector shows the movement mode, the control mode and every setting of the component; a value that could not be loaded again is refused ([the Inspector section](../editor/world-and-entities-editor.md#character-controller)). `EditorEntityJsonSerializer.SaveCharacterControllerComponent` writes the same keys as `CharacterControllerSettings.Load`, plus `control_mode` and `movement_mode`. The system has no other editor tool.

## Constraints

- **Root height in heading mode.** The controller looks the triangle up at the point `root - GroundOffset` (plus a margin of 0.001 above it) and accepts a plane at or below it. A root whose plane is above that point finds no triangle. With `ground_offset` 1.4 and the root left at height 0.4 on a floor at 0, the character stays where the file puts it. Set the root height to plane plus `ground_offset` in the world file, or place the character with `Teleport(position, triangleIndex)`.
- **Up axis.** In heading mode the controller uses the axes of the mesh. In the other modes it uses the up axis of the simulation space policy of the world (`Vector3.Up` without a world or a physics world; `Z` for the `TopDownElevation` and `identity_3d_z_up` policies), and the two other axes in X, Y, Z order as horizontal axes.
- **Settings are validated.** A radius at or below 0, a height under twice the radius, a skin width outside `[0, Radius)`, negative speeds or timings, a slope angle outside `[0, 90)`, `max_passes` below 1 and an undefined `field_move_mode` throw an `InvalidOperationException` (at load and when `Settings` is assigned).
- **`Move` bypasses the heading mode** (see D1 below).
- **Flying volume.** A capsule is always long on the world Y axis, even in a world whose up axis is Z, and the sweep starts from the root without the local offset of the fixture (as in the footprint mode). A box suits a long body or a Z-up world better.
- **Minimum move.** (Walking modes; the flying mode moves every displacement.) A requested displacement of length `MinMoveDistance` (0.001) or less is dropped. In heading mode a step shorter than that is not walked. Set `min_move_distance` to 0 to apply every non-zero displacement.
- **`LastContact.WalkMeshObstacles` is the list the controller reuses.** It is cleared at the start of the next heading step. Copy it if you keep it past the step.
- **One field per world** (`World.CollisionField`): a world has either one walk mesh or none.
- **Solids and segments in the other modes.** Segment events and solid blocking apply only in heading mode; ground regions apply in every mode ([ground-regions.md](ground-regions.md#limits)).
- **A `MoveTo` on a controller with `ControlMode` `Disabled`** gives the controller the request's control mode, and gives `Disabled` back at the end.

## Limitations

- Crouch, prone, full moving platforms (only the linear speed of the ground is inherited), network prediction and replay are not built; initial depenetration (a character placed inside a volume stays there, flying or not) and a debug draw dedicated to the controller are not built either ([design notes](character-controller-features-design-notes.md)). In heading mode, jumps and ladders exist only as a `JumpMove` and a `LadderMove`; no other traversal move is built.
- The `Player` and `Script` authority values have no producer in the repository.
- `ICharacterMotionService` has no method to follow an entity: the overload `MoveTo(Entity, Entity, ...)` is on the concrete `CharacterMotionSystem` only (D8). See [the review](../audits/retrodoc-review-character-motion.md).
- Defects of [the review](../audits/retrodoc-review-character-motion.md) that touch a behaviour described here:
  - **D1 (question).** `Move` does not test the heading mode: it calls the collision resolution of the footprint path and, without collision dependencies, adds the displacement as is. After a `Move` in heading mode (for example by the root motion bridge) the root moved while `CurrentTriangleId` did not, and the next step walks from a point that may be outside that triangle.
  - **D2 (minor).** The horizontal plane is fixed to X and Z (Y up) in `CharacterControllerMoveToDriverComponent.TryBuildMotionCommand`, in `RequestDash` (fallback from the velocity) and in `CharacterControllerLocomotionAnimationData` (`From`, `ResolveMoveDirection`). `CharacterMotionSystem.MoveTo` uses the axes of the controller and is not concerned.
  - **D3 (minor).** Two overlapping requests on one controller (or two calls of `CharacterControllerMoveToDriverComponent.MoveTo`) make the second one remember the mode the first one set: the controller ends in that mode, not in the one it had before the first request.
  - **D4 (minor).** In the footprint mode, `AdvanceBlockedAxisToContact` can return an advance that no test validated, if the four one-ULP steps back all stay blocked (the documentation of the method says the returned amount is exactly the tested one).
  - **D5 (minor).** `FixedTimeStep` and `MaxStepsPerFrame` are not validated: `MaxStepsPerFrame <= 0` or a `NaN` `FixedTimeStep` makes no step run, without any error.
  - **D6 (minor).** `slope_mode` (and the enums of `CharacterControllerStateSnapshot.Load`) are read with `Enum.Parse`, which accepts a number: an undefined `SlopeMode` behaves like `None`, and `Validate` does not check it. `field_move_mode` does refuse a number.
  - **D7 (question).** In heading mode a speed that must drop is reached at once: `Deceleration` is read only by the footprint path. After a refused step the velocity is 0 and the speed rebuilds at `Acceleration`.
  - **D10 (question).** A heading-mode controller that finds no triangle under its foot (a root lower than the plane plus `GroundOffset` minus 0.001) stays still with a zero velocity and the state `Falling`, with no gravity and no log; the search is repeated at each step (`CharacterControllerComponent.UpdateOnWalkMesh`, `AcquireWalkMeshTriangle`).
- Duplicate of the review (X1): `MoveTo` exists twice, as `CharacterMotionSystem.CharacterMoveToRequest` and as `CharacterControllerMoveToDriverComponent`; the driver is the older one (details in [the architecture document](../architecture/character-motion.md#patterns-in-use)).
- Not verified by running: the keyboard path of the sample (walk, jump, ladder, gate, talk), the footprint and triangle mover modes in a demo, the segment and region events in a running game, the editor. The code was read for all of them and the tests above cover them.

## Performance

- The heading step is written to allocate nothing: it reuses a list for touched entities, uses `stackalloc` for the axes and tests by value. The tests `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` and `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` measure it. The second one is known to fail in the full test suite and to pass alone; the review gives its reading ([the review](../audits/retrodoc-review-character-motion.md#test-en-échec-de-la-référence)). In the run of this page the filtered set passed, with that test inside; the full suite was not run.
- Cost of a heading step: up to `MaxPasses` passes (16 by default), three probes per pass, each a walk on the triangle mesh, a call to the game's obstacle probe and a scan of every solid. Keep `max_passes` and the number of solids modest.
- Each controller costs one pass over all trigger segments, and one over all ground regions, per step ([ground-regions.md](ground-regions.md#limits)).
- `MoveTo` allocates one request object per call, not per frame.
- With a fixed step, every step runs the whole sequence: up to `MaxStepsPerFrame` times per frame.
- The cost of the footprint field stage (a blocked axis costs 26 to 30 probe calls at the step it is established) is in [character-controller-features.md](character-controller-features.md#collision-field-worldcollisionfield).

## Common errors

- **`InvalidOperationException: MoveTo target entity '<name>' has no CharacterControllerComponent.`** (or `has no root component`): `MoveTo` needs both. The followed entity needs a root too.
- **`ArgumentOutOfRangeException`** from `CharacterMoveToOptions.Validate` (negative `StoppingDistance`, `TimeoutSeconds` or `ArrivalRadius`).
- **`InvalidOperationException` from `BeginExternalMove`**: the controller flies, is not in heading mode with a triangle field, has no root, already has a move, or the move was already used. An `ArgumentException` says the move names a triangle the mesh does not have; `JumpMove` and `LadderMove` constructors reject non-finite points, a `stepCount` below 1, a negative `height`, a `speed` at or below 0 and equal ends.
- **`ArgumentException` from `Teleport(position, triangleId)`** when the index is not a triangle of the mesh.
- **A heading-mode controller that does not move on a mesh**: the root is too low (see Constraints). The engine writes no message for it (D10, see [the review](../audits/retrodoc-review-character-motion.md)); in `Projects/WalkMeshSample`, the log shows no "on triangle" line.
- **A controller in `HeadingDeflect` mode in a world without a triangle field** silently runs the footprint path. Without a `CollisionComponent` that path adds the displacement as is, and gravity applies unless `gravity` is 0.
- **`InvalidOperationException: Character controller field move mode '<value>' is unknown.`**: `field_move_mode` must be the exact name (any case), not a number.
- **A script that sets an intent after the step** sees it applied one step late, because the gameplay script runs after the world's runtime systems; `BeforeStep` runs before the movement.

## Links

- Tutorial: [character-on-a-walk-mesh.md](../tutorials/character-on-a-walk-mesh.md) (the sample on a copy, a character raised by its settings).
- Architecture: [../architecture/character-motion.md](../architecture/character-motion.md).
- Pages of the system: [character-controller-features.md](character-controller-features.md), [character-controller-features-design-notes.md](character-controller-features-design-notes.md), [walk-mesh.md](walk-mesh.md), [ground-regions.md](ground-regions.md), [triangle-collision-field.md](triangle-collision-field.md), [gameplay-possession.md](gameplay-possession.md) (a controller that possesses a pawn sets its control mode).
- Physics in general: [physics-and-collision.md](physics-and-collision.md).
- Review: [retrodoc-review-character-motion.md](../audits/retrodoc-review-character-motion.md).
- ADR: [0025](../decisions/0025-kinematic-character-controller-v1.md) (the controller), [0402](../decisions/0402-a-character-flies-by-a-movement-mode.md) (the flying mode), [0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md), [0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md), [0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md), [0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md), [0257](../decisions/0257-components-register-in-onenable-and-ondisable.md), [0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md), [0269](../decisions/0269-solid-cylinders-block-characters-on-a-walk-mesh-and-tell-who-to-talk-to.md), [0270](../decisions/0270-trigger-segments-raise-touch-cross-and-facing-events-for-walking-characters.md), [0271](../decisions/0271-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md), [0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md), [0285](../decisions/0285-ground-regions-are-polygons-a-game-adds-to-the-world-at-run-time.md), [0286](../decisions/0286-ground-regions-raise-enter-inside-and-exit-events-for-characters.md).
