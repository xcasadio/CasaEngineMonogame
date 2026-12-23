# Character motion architecture

> **Status:** Implemented
> **Verified against:** `bb78b7d43`; the flying mode (ADR-0402) against `60094b11c`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How character motion is built: the `CharacterControllerComponent` and its partial classes, the `CharacterMotionSystem` that steps every controller of a world, the commands and the authority that arbitrate them, `MoveTo` requests, external moves, and the segment, region and solid services the step feeds or reads.
> **Code:** `CasaEngine/Framework/Scene/CharacterMotion/` (`CharacterMotionSystem`, `CharacterMotionCommand`, `CharacterMotionAuthority`, `ICharacterMotionService`, `ICharacterMotionHandle`, `CharacterMoveToOptions`, `CharacterExternalMove`, `JumpMove`, `LadderMove`), `CasaEngine/Framework/Scene/Entities/Components/CharacterController*.cs` (`CharacterControllerComponent`, `.WalkMesh.cs`, `.Regions.cs`, `CharacterControllerSettings`, `CharacterControllerContactReport`, `CharacterControllerStateSnapshot`), `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs`, `CasaEngine/Framework/Scene/Regions/GroundRegionSystem.cs`, `CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`

This page explains the inside. The usage is in [the engine guide](../engine/character-motion.md).

## Solutions and projects

| Project | Holds | Solution |
|---|---|---|
| `CasaEngine/CasaEngine.csproj` | all the code of the system: the motion system, the controller and its bridges, the solids, regions and segments, the world that owns them | `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.EditorServices/CasaEngine.EditorServices.csproj` | `EditorEntityJsonSerializer.SaveCharacterControllerComponent`, the save of the component | `CasaEngine.Editor.MonoGame.sln` |
| `Projects/CasaEngine.WalkMeshSample/CasaEngine.WalkMeshSample.csproj` | `WalkMeshSampleScript`, the gameplay script of the sample; references `CasaEngine` | `CasaEngine.MonoGame.sln` |
| `CasaEngine.Tests/CasaEngine.Tests.csproj` | `CharacterMotion/` (6 files) and `Physics/CharacterController*Tests.cs` | built and run on its own (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`); no `CasaEngine.Tests` entry was found in either `.sln` |

## Runtime and editor boundary

Everything that moves a character is runtime code in `CasaEngine`. The editor side has two pieces: the write of the component into a world file (`EditorEntityJsonSerializer.SaveCharacterControllerComponent`, which writes the keys `CharacterControllerSettings.Load` reads, plus `control_mode` and `movement_mode`), and its Inspector section (`CharacterControllerComponentEditor`, which validates a copy of the settings before it replaces them). There is no panel or gizmo for the system. The debug draw of the mesh, solids, segments and regions is a runtime component of the physics debug view (`PhysicsDebugViewRendererComponent`), not editor code.

## Dependencies

```mermaid
flowchart LR
    World[World] --> RS[WorldRuntimeSystems]
    RS --> CMS[CharacterMotionSystem]
    World --> ST[SegmentTriggerSystem]
    World --> GR[GroundRegionSystem]
    World --> SR[SolidRegistry]
    CMS -->|updates| CC[CharacterControllerComponent]
    CMS -->|evaluates| ST
    CMS -->|evaluates| GR
    CMS --> DR[drivers and bridges]
    CC -->|reads| CF[ICollisionField / TriangleMeshCollisionField]
    CC -->|sweeps| PW[IPhysicsWorld]
    CC -->|asks| OP[IMovementObstacleProbe]
    CC -->|asks| SR
    CC -->|drives| EM[CharacterExternalMove: JumpMove, LadderMove]
```

- **What the system depends on:** `World` (owner of the system and of the three services), `Entity` and `SceneComponent` (the root position), `ICollisionField` and its implementation `TriangleMeshCollisionField` with `TriangleMeshLocator` (`CasaEngine/Engine/Physics/`, S05), `IPhysicsWorld` (sweeps, footprint mode), `IMovementObstacleProbe`, `SimulationSpacePolicy` (up axis).
- **What depends on it:** the cutscene MoveTo action (`CutsceneActionCoroutineFactory.TryStartMoveTo` calls `world.RuntimeSystems.CharacterMotion.MoveTo`), the navigation driver and the steering bridge (`CasaEngine/Framework/AI/Navigation/`, they submit commands), `Controller.Possess` (sets the control mode), the root motion bridge, `SolidRegistry.TryFindInteractionTarget` (reads `CurrentHeading`), `Projects/CasaEngine.WalkMeshSample`, and the demos `TriangleCollisionFieldDemo`, `PlayerInputDemo`, `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`.
- **Graph limits.** CodeGraph (`codegraph_explore` on `CharacterMotionSystem`, `MoveTo`, `ICharacterMotionService`) found the interface to implementation link and the cutscene caller, but it listed only 5 callers of `CharacterMotionSystem` (in `World.cs`, `WorldRuntimeSystems.cs` and the system itself) and attached a character class of the RPG demo to the name by a text match. The caller lists above come from `rg` over the repository, which does not see callers outside it (the parent repository of a port).

## Responsibilities

| Type | Owns |
|---|---|
| `CharacterMotionSystem` (`IWorldSystem`, `ICharacterMotionService`) | the step: the fixed-step clock, the registered components, the `MoveTo` requests, the per-step commands, the order of the sequence, the call of the segment and region evaluation |
| `CharacterControllerComponent` | one character: intent, control mode, velocity, ground state, timers; resolves a step in one of three field move modes, or flies; the contact report |
| `CharacterControllerComponent.WalkMesh.cs` | the heading mode: triangle acquisition, `TryWalkStep` with its probes, the external move hook, the segment-step data |
| `CharacterControllerComponent.Flying.cs` | the flying mode (`MovementMode`, ADR-0402): mode changes, three-dimensional intent and dash, exact integration, its own sweep loop |
| `CharacterControllerComponent.Regions.cs` | the region membership lists the region system keeps on the controller |
| `CharacterControllerSettings` | the serializable settings, their load and `Validate` |
| `CharacterMotionCommand`, `CharacterMotionAuthority` | one intent a driver proposes for one controller, with its priority |
| `CharacterMotionSystem.CharacterMoveToRequest` (private) | one `MoveTo`: remembers the previous control mode, counts the timeout, builds a command per step |
| `CharacterExternalMove`, `JumpMove`, `LadderMove` | a displacement that writes the position itself, one step at a time; the set is closed (internal constructor) |
| `SolidRegistry`, `SolidCylinderComponent` | the solids the heading step is blocked by; the `Pushed` event; the interaction target query |
| `SegmentTriggerSystem` | the segments and points of the world, the step-by-step evaluation, the events |
| `GroundRegionSystem` | the polygons of the world, the membership evaluation, the events |
| bridges and drivers (`CharacterControllerAnimationBridgeComponent`, `CharacterControllerRootMotionBridgeComponent`, `CharacterControllerMoveToDriverComponent`, and in `AI/Navigation` the navigation driver and steering bridge) | turn another system's output into commands or into calls on the controller |
| `CharacterControllerRagdollBridgeComponent` | the ragdoll switch; not driven by the system |

## Entry points

- **Creation.** A controller is built by the world loader from the JSON of a component: `CharacterControllerComponent.Load` reads `settings` (through `CharacterControllerSettings.Load`), `control_mode` and `movement_mode`. In code: `new CharacterControllerComponent()`, then `Settings = ...`, `entity.AddComponent`, `world.AddEntity`.
- **Registration.** `OnEnable` of each driven component calls `Owner.World.CharacterMotion.Register(this)`; `OnDisable` calls `Unregister(this)` (ADR-0257). The registry is a `switch` on the component type in `CharacterMotionSystem.RegisterComponent`.
- **Running.** `World.Update` calls `WorldRuntimeSystems.Update`, which calls `CharacterMotion.Update(FrameTime)`.
- **Asking for motion.** `SetMoveIntent` and the other commands on the controller; `CharacterMotionSystem.MoveTo`; `CharacterControllerComponent.BeginExternalMove`.

## Lifecycles

- **System.** Built with the world (`WorldRuntimeSystems` constructor). `Clear()` cancels every request, zeroes the fixed-step accumulator, empties every list and the command table. `World.Clear` calls it before the entities leave, so the components then withdraw from an empty system.
- **Controller.** Built, loaded, added to an entity, attached. `OnEnable` registers it. Each step: `Update`. `OnDisable` withdraws it and empties its region memberships at once, without an event (`CharacterMotionSystem.UnregisterComponent`); a controller enabled again gets `Entered` again at its next evaluation. `Detach` drops the external move and disposes the sweep shape.
- **Heading state.** The current triangle is unknown at the start (-1). The first heading `Update` acquires it (`AcquireWalkMeshTriangle`): the requested triangle of a `Teleport`, or the plane at or below the root minus `GroundOffset`. Placing the character (`Teleport`, `RestoreStateSnapshot`) forgets the triangle and cancels an external move, then acquires it again at once if a field is installed. If the field of the world changes, the triangle is reset.
- **`MoveTo` request.** `Begin` (remembers the control mode, sets the request's mode) → one `TryBuildCommand` per step → `Complete` on arrival, timeout, cancellation, loss of the root or of the followed entity (it stops the controller and restores the mode) → removed from the list at the end of the step.
- **External move.** `BeginExternalMove` validates and calls `StartMove` once → `Step` at each heading update → `IsCompleted` → the controller drops the reference. A move is used once.

## Update and render order

> **PSX imitation:** this feature reproduces the logic clock of the original game (Alundra): ticks accumulated from real time, run whole, with a cap per frame. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

The order is fixed in code, in `WorldRuntimeSystems.Update` and `CharacterMotionSystem.RunStep`. For the frame (`World.Update`, also see [application-and-game-loop.md](application-and-game-loop.md)):

1. `GameplayModeRunner.Update`; new entities added.
2. `RuntimeSystems.Update`: the coroutine manager and the cutscene clocks first (so that a request they issue is taken at this very step), then `CharacterMotion.Update(frameTime)`.
3. The entities update. A component that is an `IWorldSystemDrivenComponent` is skipped by `Entity.Update` when the entity has a world.
4. The gameplay script (`GameplayProxy.Update`) when the execution policy allows it: an intent it sets is read at the next step.

`CharacterMotionSystem.Update` does nothing if the frame time is 0 or less. With `FixedTimeStep` 0, it runs one step with the whole frame time. With a positive `FixedTimeStep`, it adds the frame time to an accumulator, runs a step of exactly `FixedTimeStep` while the accumulator holds one and fewer than `MaxStepsPerFrame` steps ran, and resets the accumulator to 0 when the cap was reached (the unrun time is dropped).

One step (`RunStep`):

```mermaid
flowchart TD
    A[BeforeStep] --> B[clear the command table]
    B --> C[navigation agents, steering agents, steering physics bridges]
    C --> D[MoveTo requests build commands]
    D --> E[legacy MoveTo drivers, navigation drivers, steering bridges build commands]
    E --> F[root motion bridges: call Move on the controller]
    F --> G[apply the winning command of each controller]
    G --> H[every controller Update]
    H --> I[SegmentTriggers.Evaluate]
    I --> J[GroundRegions.Evaluate]
    J --> K[animation bridges Update]
    K --> L[remove finished MoveTo requests]
    L --> M[AfterStep]
```

Within a step, the controllers update in registration order (the order their components became active). Commands are arbitrated at `Submit`: a command replaces the stored one only if its authority is strictly higher, so on a tie the first submitted stays; `ApplyCommands` then iterates the table (`Dictionary`, no defined order across controllers, which is harmless because each command touches its own controller).

Paths that act outside this order: a script or a handler calling `SetMoveIntent`, `Teleport`, `BeginExternalMove`, `Move` or `MoveTo` at any moment (they change state at once; the effect on the position comes at the next step), and the handlers of the segment and region events, which run inside steps I and J after all events of the evaluation were computed. The system draws nothing: the debug drawing of the mesh, the solids, the segments and the regions is done by `PhysicsDebugViewRendererComponent.RenderForView`, in the render pass of the physics debug view.

`BeforeStep` runs for every step before any motion and `AfterStep` after the whole step; the argument is the step duration. Raising them allocates nothing.

## Data flows

An intent reaches the position through these stages:

```mermaid
flowchart LR
    S[script / player input] -->|SetMoveIntent| IN[_moveIntent, source]
    MT[MoveTo request] -->|command, Cutscene authority| CMD[command table]
    DRV[drivers, bridges] -->|command| CMD
    CMD -->|ApplyCommands: SetControlMode + SetMoveIntent| IN
    IN --> UP[controller Update]
    UP -->|footprint / triangle mover| MWC[MoveWithCollisions]
    UP -->|heading| TWS[TryWalkStep]
    UP -->|external move active| EXT[move.Step]
    MWC --> POS[root position]
    TWS --> POS
    EXT --> POS
    POS --> CR[LastContact, velocity, ground info]
    POS --> SEG[segments, regions]
```

- **Intent mapping.** `(x, y)` maps to `h1 * x - h2 * y`, where `(h1, h2)` are the two horizontal axes in X, Y, Z order without the up axis. In heading mode, up, `h1` and `h2` come from the field (`GetMotionAxes`); in the other modes from the space policy.
- **Heading step** (`UpdateOnWalkMesh`): validate the settings; clear the touched-entity list; limit the passes to 2 if a no-slide segment was touched at the last evaluation; run the active external move if any, else acquire the triangle if missing; from the intent, compute the heading (`GetHeadingOfDirection`, plus `InputHeadingOffset` for a `Player` source); the speed rises from the horizontal speed of the last velocity to the target at `Acceleration` (a lower target is taken at once); the step length is the speed times the step, if above `MinMoveDistance`; `TryWalkStep` multiplies it per axis by the slope factor of the current triangle (`SlopeMode`), then, per pass, takes three probes (heading plus and minus `ProbeAngle`, and ahead) with `ProbeAt`: each does `locator.TryWalk` from the current triangle to the probe point (a failure is a wall), asks the game probe, then `SolidRegistry.Touches`. A pass with no wall and no obstacle ends with a `TryWalk` to the candidate point: the target and its triangle. Otherwise the heading turns by `DeflectStep` away from the touched side, or the step is refused. The root gets the target plus `GroundOffset` along up. The report, velocity (the applied displacement over the step), `MovementState = Grounded` and the ground info are written, then `Pushed` is raised on the solids touched if `RaisesPushOnContact`.

### The field stage of a footprint step

> **PSX imitation:** this feature reproduces behaviours of the original game (Alundra): the far edge of a collision box exclusive by one 16.16 fixed-point unit, and a blocked step that advances to the contact, testing an entity before the terrain cell. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S06.

In the footprint and triangle mover modes, `MoveWithCollisions` first calls `ResolveHorizontalDisplacementAgainstField`: per axis (h1, then h2), `IsCandidateBlocked` asks the obstacle probe with the candidate root, then the field at the four corners of the footprint (`CharacterFootprint.GetCorners`, whose far corners are decremented by one ULP). A blocked axis goes to `AdvanceBlockedAxisToContact`: a one-ULP pre-probe, 24 bisection iterations on the position of the root, then a final check that steps back up to four ULPs. The sweep stage follows (up to 3 iterations, step offset, slide). In triangle mover mode the field moves the circle once instead of the corner test.

### The flying step

`Update` calls `UpdateFlying` before it picks a field move mode, so a flying character reads neither the field nor the triangle, and `ResolveHeadingField` returns null while it flies. The step is:

1. Start a requested dash. A running dash covers `direction * DashSpeed * min(step, time left)`; when it ends inside the step, the velocity is limited to `FlyingDashExitSpeed` and the cooldown loses the rest of the step.
2. `IntegrateFlight` moves the rest of the step: constant acceleration in a straight line to the velocity of the intent, then that velocity. The result does not depend on how the time is split.
3. `MoveFlying` resolves the displacement: the obstacle probe through `ResolveHorizontalDisplacementAgainstField` with a null field, then `SweepAndSlide`.

`SweepAndSlide` runs up to 3 sweeps, like `MoveWithCollisions`, but is a separate loop because games rely on the exact results of the other one. It differs in four ways:

- each sweep looks one contact margin (`SkinWidth`, or a small minimum) beyond the displacement, so a contact is seen at every step that pushes;
- no displacement is dropped (`MinMoveDistance` is not read);
- the rest of the displacement and the velocity are clipped against all the surfaces touched in the step: along one plane, else along the edge of two, else zero. The velocity is not recomputed from the displacement;
- positions are rounded, so a long flight along a volume can end touching it, and a sweep that starts touching gives no normal. `SweepFromBesideContact` then looks for a free place at the smallest margin along the six axis directions. That margin grows with the coordinates.

## Memory and ownership

- The system owns its lists of registered components, its list of requests and its command table (`Dictionary<CharacterControllerComponent, CharacterMotionCommand>`, cleared at each step); components do not own the system.
- The controller owns `_walkMeshObstacles` (capacity 8, cleared at each heading step), `SegmentTouches` and `SegmentTouchesNext` (capacity 4, swapped by the segment system), `GroundRegionMemberships` and `GroundRegionMembershipsNext` (capacity 4, swapped by the region system), and its sweep shape (`PhysicsQueryShape`, created lazily from the physics world, disposed when the size changes and at `Detach`).
- `CharacterControllerContactReport` is a `readonly struct` replaced wholesale. Its `WalkMeshObstacles` is the controller's own `_walkMeshObstacles` list, seen as a read-only list: a struct kept across a heading step sees the list change. `WithoutWalkMeshObstacles` drops it for a clone.
- A `MoveTo` allocates one `CharacterMoveToRequest`; it is removed from the list when finished, and the handle the caller keeps stays valid.
- `JumpMove` and `LadderMove` are plain objects the caller allocates; the controller keeps one reference while active.
- The segment and region systems keep `_pendingEvents` (capacity 16) and call `EventRaised` from it after the whole evaluation; events are structs.

## Threading

No threading found: a search of `CasaEngine/Framework/Scene/CharacterMotion`, `Solids`, `Regions`, `WalkMeshes` and `CharacterController*.cs` for `Task`, `lock`, `Thread`, `Interlocked`, `Parallel` and `async` returned nothing. All of it runs on the update thread of the world.

## Events

| Event | Declared on | Raised | Subscribers in the repository |
|---|---|---|---|
| `BeforeStep`, `AfterStep` | `CharacterMotionSystem` | once per step | tests and `FlyingCharacterDemo` |
| `JumpStarted`, `Landed`, `GroundChanged` | `CharacterControllerComponent` | in the footprint and triangle mover paths (`MarkJumpStarted`, `SetGroundInfo`); `SetGroundInfo` is also called in the heading path, so `Landed` and `GroundChanged` fire there too when the ground info changes; a take-off from the ground (`SetMovementMode`) raises `GroundChanged` | tests only (`CharacterControllerComponentTests`) |
| `SegmentTriggerSystem.EventRaised` | `World.SegmentTriggers` | after the evaluation of all controllers | `WalkMeshSampleScript` |
| `GroundRegionSystem.EventRaised` | `World.GroundRegions` | after the evaluation | `TriangleCollisionFieldDemo` (logs), tests |
| `SolidCylinderComponent.Pushed` | each solid | after the move, once per touched solid | `WalkMeshSampleScript` |

## Serialization

- Component JSON: `type` `CharacterControllerComponent`, `settings` (object, every key optional), `control_mode` (name), `movement_mode` (name, written only when it is not `Walking`). Written by `EditorEntityJsonSerializer.SaveCharacterControllerComponent`, read by `CharacterControllerComponent.Load` and `CharacterControllerSettings.Load`. The key list is in [the engine guide](../engine/character-motion.md#configuration). A sample: the controllers of `Projects/WalkMeshSample/WalkMeshWorld.world`.
- `SolidCylinderComponent`: `radius`, `half_height`, `is_solid`, `is_interactive` (`[SerializedProperty]`).
- World: `character_motion_fixed_step`, written only when positive.
- `CharacterControllerStateSnapshot` has `Save()` and `Load(JObject)` with its own key set (`position`, `control_mode`, `current_triangle_id`, `current_heading`, ...). Only `CharacterControllerRagdollBridgeComponent` uses the snapshot in the repository. It does not hold the active external move, which `RestoreStateSnapshot` cancels. The snapshot reads its enums with `Enum.Parse`, which throws on an unknown name; the settings enums have the weaker check of D6 ([the review](../audits/retrodoc-review-character-motion.md)).
- The segment, region and solid registries are not serialized; `World.Clear` empties them.
- No format version of its own. No spec describes these formats.

## Asset pipeline

Not applicable: the system loads no asset of its own. The `.collisionMesh` it walks is loaded by `CollisionMeshComponent` ([walk-mesh.md](../engine/walk-mesh.md#the-component)).

## Errors

- Programmer errors throw: `Settings.Validate` (`InvalidOperationException`), `CharacterMoveToOptions.Validate` (`ArgumentOutOfRangeException`), `MoveTo` without a controller or a root (`InvalidOperationException`), `BeginExternalMove` preconditions, `CharacterExternalMove.StartMove` twice, `Teleport` with an unknown triangle, `JumpMove` and `LadderMove` constructors, `SolidCylinderComponent.InitializeWithWorld` with an invalid shape.
- Data errors: `field_move_mode` unknown → `InvalidOperationException` at load. `slope_mode` unknown → the `ArgumentException` of `Enum.Parse`; a number is accepted without a check (D6).
- Silent behaviours: no step runs when `MaxStepsPerFrame <= 0` or `FixedTimeStep` is `NaN` (D5); a heading controller with no triangle under it stays in place with ground info `None` and state `Falling`; a `HeadingDeflect` controller with no triangle field in the world takes the footprint path; a segment or region evaluation skips a controller that ran no step (segments) or has no root (regions).
- Nothing throws or logs per frame in the step. `Settings.Validate()` runs at each `Update`, `Move` and heading step and throws only when the settings are invalid.

## Extension points

- `IMovementObstacleProbe` (`World.MovementObstacleProbe`): the game's own obstacle rule, asked in both the footprint field stage and the heading probes.
- `ICollisionField` (`World.CollisionField`): the ground and wall source of the footprint mode; `ITriangleFieldMover` for the triangle mover mode.
- `ICharacterMotionService`: a game can implement or wrap it; the system is the only implementation in the repository. It has no follow-entity method (D8).
- A new driver or bridge: build a `CharacterMotionCommand` with an authority and call it from `TryBuildMotionCommand`; to have the system run it, a component must be added to `CharacterMotionSystem.RegisterComponent`, `UnregisterComponent`, a list and a `RunStep` loop. There is no registry open to a game: that `switch` is closed.
- `CharacterExternalMove` cannot be derived outside the assembly (internal constructor and abstract members): a new kind of move means a new class in `CasaEngine`.
- Events and hooks listed above: `BeforeStep`, `AfterStep`, the segment and region events, `Pushed`.

## Performance constraints

- The step is a hot path (AGENTS.md section 9.3): loops are `for` over reused lists; the footprint field stage keeps its four corners in a `stackalloc` span; events are structs; `BeforeStep` and `AfterStep` allocate nothing. `CharacterMotionSystem.ApplyCommands` uses `foreach` on a `Dictionary`, whose struct enumerator does not allocate.
- Tests measure the heading step: `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` and `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`. The second reads `GC.GetAllocatedBytesForCurrentThread()` raw, not through `AllocationWindow`, and the plans of the repository describe it as failing in the full suite and passing alone. The review read the whole path and found no allocation in it; it did not run the test and leaves the cause open, noting the background-GC effect that `AllocationWindow` documents ([the review](../audits/retrodoc-review-character-motion.md#test-en-échec-de-la-référence)). In the run for this page the filtered set containing it passed (363 tests); the full suite was not run, so the failure was not reproduced.
- `Settings.Validate()` is called at each step; its only call outside the project's own code is `Enum.IsDefined` on `FieldMoveMode`, whose allocation behaviour the review could not prove from the repository.
- A heading step costs up to `MaxPasses * 3` locator walks, each followed by an obstacle query and a scan of all solids (`SolidRegistry.Touches` is linear). The region system costs one pass over all regions per controller.
- The `MoveTo` request, `JumpMove` and `LadderMove` allocate once per use.
- Under a fixed step, the whole sequence repeats up to `MaxStepsPerFrame` times per frame. The class comment of `RunStep` records that the steering index and the physics bodies are updated once per frame, not per step, so sub-steps see them up to one step stale.

## Patterns in use

- **System with registered components** (ADR-0256, ADR-0257): `CharacterMotionSystem` lists and drives exactly the active components that registered in `OnEnable`.
- **Command arbitration by authority**: `CharacterMotionCommand` and `Submit`.
- **Handle for a long request**: `ICharacterMotionHandle`, with `Owner` for group cancellation.
- **Closed hierarchy of moves**: `CharacterExternalMove` and its two sealed subclasses.
- **Partial class by mode**: `CharacterControllerComponent` is split into the common and footprint part, the heading part, the region part and the flying part.
- **Double buffering of memberships**: `GroundRegionSystem.EvaluateController` and `SegmentTriggerSystem.EvaluateController` keep a previous and a next list per controller, merge by order, compute every event first and raise them after. The two evaluations have the same shape (C1 of [the review](../audits/retrodoc-review-character-motion.md), a candidate duplicate of form).
- **Two implementations of "move to a point"** (X1 of [the review](../audits/retrodoc-review-character-motion.md)): `CharacterMotionSystem.CharacterMoveToRequest` and `CharacterControllerMoveToDriverComponent` repeat the same bookkeeping (remembered control mode, elapsed time against a timeout, squared distance against `Math.Max(StoppingDistance, CompletionEpsilon)`, a `Cutscene` command, `Stop()` then restore at the end), with a constant `CompletionEpsilon = 0.0001f` in each. They differ: the request takes the axes of the controller, can follow an entity, has `ArrivalRadius` and the walk mesh final jump; the driver fixes the plane to X and Z (D2) and is called by `UpdateLegacyMoveToDrivers` only. The driver is named "legacy" by the system and is hidden from the editor.
- **Duplicate of role, not of code** (answered in the review): `CharacterMotionSystem` computes no displacement; it calls `CharacterControllerComponent.Update`.
- `Move` does not test the heading mode (D1): after a `Move` in that mode the root can leave the current triangle without `_currentTriangleId` changing. The root motion bridge is the only caller in the repository.
- `FixedTimeStep` and `MaxStepsPerFrame` are plain properties with no check (D5); `Deceleration` is not read in the heading path (D7).
- Items of the review kept on the controller side: D2 (the horizontal plane fixed to X and Z in the legacy driver, `RequestDash` and `CharacterControllerLocomotionAnimationData`), D3 (overlapping requests restore the wrong control mode), D4 (`AdvanceBlockedAxisToContact` can return an untested advance after four failed one-ULP step backs), D6 (enums read as numbers), D8 (the interface lacks the follow overload).

## Related ADRs

- [ADR-0025](../decisions/0025-kinematic-character-controller-v1.md): the kinematic controller.
- [ADR-0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md): a blocked field step advances to the contact.
- [ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md): the obstacle probe in the field stage.
- [ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md): the triangle mover mode.
- [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md) and [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): active components only, registration in `OnEnable` and `OnDisable`.
- [ADR-0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md): the heading walk at the fixed step of the world, and `MoveTo` on the controller's axes.
- [ADR-0269](../decisions/0269-solid-cylinders-block-characters-on-a-walk-mesh-and-tell-who-to-talk-to.md): solids, push, interaction target.
- [ADR-0270](../decisions/0270-trigger-segments-raise-touch-cross-and-facing-events-for-walking-characters.md): trigger segment events.
- [ADR-0271](../decisions/0271-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md): jump and ladder moves.
- [ADR-0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md): the mode is a setting.
- [ADR-0285](../decisions/0285-ground-regions-are-polygons-a-game-adds-to-the-world-at-run-time.md) and [ADR-0286](../decisions/0286-ground-regions-raise-enter-inside-and-exit-events-for-characters.md): ground regions and their events.
