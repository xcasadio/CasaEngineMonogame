# Physics and collision architecture

> **Status:** Implemented
> **Verified against:** `cd06e20b1`; the negative up axis of the height grid against `bf3293920` + this change; the unknown profile of a sprite volume against `f70755045` + this change; the zero mass warning and the names in the component errors against `e249e3dc2 + this change`; the pose written after the physics step against `b2e46af06` + this change; the saved component settings against `221e27347` + this change; Simulate Physics changed in play against `3e11f7322` + this change (tests); the four steps per frame and their contacts, and the point of a sweep that starts in contact, against `c8eb3e76f + this change` (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the physics system is built: `IPhysicsWorld` and the bepuphysics2 backend behind it, the fixed step and the contact bookkeeping, who drives the transforms, how a component owns and releases its bodies, the collision profiles and fields, and the defects the review found.
> **Code:** `CasaEngine/Engine/Physics/`, `CasaEngine/Framework/Physics/`, `CasaEngine/Framework/Physics/Bepu/` (`BepuPhysicsEngine`, `BepuBodyBackend`, `BepuNarrowPhaseCallbacks`, `BepuPoseIntegratorCallbacks`, `BepuShapeCache`, `BepuPhysicsDebugRenderer`), `CasaEngine/Framework/Application/Components/Physics/` (`IPhysicsWorld`, `PhysicsWorld`, `PhysicsSystemComponent`, `PhysicsDebugViewRendererComponent`, `PhysicsDebugDrawComponent`), `CasaEngine/Framework/Scene/Entities/Components/` (`PhysicsBaseComponent`, `CollisionComponent`, `SpriteCollisionHelper`)

This document describes the physics and collision system (S05 of the retrodocumentation audit) as the code stands. The usage is in [the engine guide](../engine/physics-and-collision.md); the design reasons are in [collision-2d-3d-architecture.md](../engine/collision-2d-3d-architecture.md). The character controller, the walk meshes, the solids and the ground regions are the character motion system and are named here only where they call physics. The defects quoted come from [the review](../audits/retrodoc-review-physics-and-collision.md) (D, P, X and C numbers); nothing is corrected by this document.

## Solutions and projects

`CasaEngine/CasaEngine.csproj` holds the whole runtime side and references the `BepuPhysics` package (`PackageReference`). It is part of both solutions, `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln`.

| Project | What it holds for physics |
|---|---|
| `CasaEngine` | `Engine/Physics/` (definitions, fixtures, profiles, policies, collision fields, the `PhysicsBody` handle), `Framework/Physics/` (events and results), `Framework/Physics/Bepu/` (the backend), `Framework/Application/Components/Physics/` (the world, its system and the debug view), the physics components of `Framework/Scene/Entities/Components/` |
| `CasaEngine.EditorServices` | The writer of the component keys: `EditorEntityJsonSerializer.SavePhysicsBaseComponent`, `SavePhysicsDefinition` |
| `CasaEngine.Editor` | `PhysicsComponentEditor` (Inspector), `PreviewWorldDriver` (steps a preview world's physics when its options say so) |
| `CasaEngine.Demos` | `Collision3dBasicDemo`, `Collision2dBasicDemo`, `TopDownElevationDemo`, `TriangleCollisionFieldDemo` |
| `CasaEngine.Tests` | `Physics/` (54 files in the namespace `CasaEngine.Tests.Physics`, the character controller tests included) and `EditorServices/Physics/` (3 files) |

## Runtime and editor boundary

Bodies exist only at run time: the editor holds components and their `PhysicsDefinition` as data, and writes them (`EditorEntityJsonSerializer`); a body is built by the runtime component when the component is active in a world with a physics context. The editor never touches a Bepu type: `IPhysicsWorld` and `PhysicsBody` are the only surface it sees.

The editor chooses whether physics runs through `GameplayExecutionPolicy` (`CasaEngine/Framework/Application/GameplayExecutionPolicy.cs`):

| Policy | `UpdatePhysicsComponents` | `UpdatePhysicsEngine` | `UseExternalViewManagement` |
|---|---|---|---|
| `Runtime` | true | true | false |
| `EditorPreview` | false | false | true |
| `EditorLivePreview` | true | false | true |
| `EditorSimulation` (editor Play mode) | true | true | true |

`EditorLivePreview` also sets `RaiseGameplayNotifications` to false, and a driver that steps the world itself (`PreviewWorldDriverOptions.StepPhysics`) calls `World.PhysicsWorld.Update`. The component reads `UseExternalViewManagement` to subscribe to its local transform events (see Update and render order). `World.ExecutionPolicy` can be null for a world with neither an override nor a game; `PhysicsBaseComponent.InitializeWithWorld` and `Update` dereference it without a test (D9).

## Dependencies

- `Engine/Physics` depends on `Engine/Geometry` (`Shape3d`, `Shape2d`) and MonoGame math. It has no reference to Bepu.
- The only code that uses Bepu types is `Framework/Physics/Bepu/`, plus `PhysicsWorld`, which creates the `BepuPhysicsEngine` (the only reference outside the folder, tests aside). `BepuPhysicsEngine` is a public sealed class; its simulation, collidable data and body handles are `internal`.
- The backend interfaces `IPhysicsBodyBackend` (`Engine/Physics/PhysicsBody.cs`) and `IPhysicsQueryShapeBackend` (`PhysicsQueryShape.cs`) are `internal`, and so are the constructors of `PhysicsBody` and `PhysicsQueryShape`: a second backend would have to live in the `CasaEngine` assembly.
- `Framework/Physics` depends on `Framework/Scene/Entities/Components`: `HitResult.Collider` is a `PhysicsBaseComponent` and `Collision` holds `ICollideableComponent`. The result types are therefore not separable from the scene.
- Users of `IPhysicsWorld` (by search of the identifier): `World`, `PhysicsBaseComponent`, `StaticSpriteComponent`, `AnimatedSpriteComponent`, `TileMapComponent`, `SpriteCollisionHelper`, `RenderProjectionComponent`, `CollisionMeshComponent`, `CharacterControllerComponent`, `CutsceneActionCoroutineFactory`, and `PreviewWorldDriver` and `MaterialPreviewViewport` in the editor. This list comes from a text search, not from a graph.

```mermaid
flowchart TD
    Comp["PhysicsBaseComponent / CollisionComponent"] -->|"IPhysicsWorld"| PW["PhysicsWorld (relay)"]
    Sprites["Static/Animated sprite, TileMap, SpriteCollisionHelper"] -->|"IPhysicsWorld"| PW
    CC["CharacterControllerComponent (sweeps)"] -->|"IPhysicsWorld"| PW
    PW --> BE["BepuPhysicsEngine"]
    BE --> BB["BepuBodyBackend (one per PhysicsBody)"]
    BE --> SC["BepuShapeCache"]
    BE --> NP["BepuNarrowPhaseCallbacks"]
    BE --> PI["BepuPoseIntegratorCallbacks"]
    BE --> DR["BepuPhysicsDebugRenderer"]
    Sys["PhysicsSystemComponent"] -->|"creates and releases"| PW
    World["World"] -->|"GetOrCreateContext / ReleaseContext"| Sys
```

## Responsibilities

| Type | Duty |
|---|---|
| `PhysicsDefinition` | Physical parameters of a component; read by the backend when a body is created |
| `ColliderFixture` | One shape with a local pose, a profile name and a tag |
| `CollisionProfileTable`, `CollisionProfile`, `ResolvedCollisionProfile` | Channels and profiles; a profile is lowered once to bit masks (`GroupBit`, `BroadphaseMask`, `BlockMask`, `OverlapMask`) |
| `SimulationSpacePolicy` and its four subclasses | Up axis, 2D lowering, default constraints, render mapping |
| `PhysicsEngineSettings` | Gravity, step, flags, default policy, profile table; one static instance in `GameSettings.PhysicsEngineSettings` |
| `PhysicsBody` | Public handle of a body; delegates to its internal `IPhysicsBodyBackend` |
| `IPhysicsWorld` | The interface the game code sees: create, add and remove bodies, sweeps, contacts, debug draw |
| `PhysicsWorld` | Implements `IPhysicsWorld` by relaying to `BepuPhysicsEngine`, one member to one member (C2); adds the policy, the external-view flag, `AddStaticObject` (which sets `Mass` to 0) and the three-call `Update` |
| `PhysicsSystemComponent` | A `GameComponent`: owns the `World` to `PhysicsWorld` dictionary, creates the context of a world, resolves its policy and steps each world |
| `BepuPhysicsEngine` | The simulation: bodies, shape cache, steps, contact bookkeeping, sweeps |
| `BepuBodyBackend` | Description of one body, kept whether or not it is inserted; owns the handle and the pose |
| `BepuNarrowPhaseCallbacks` | Pair filtering, contact material, contact recording |
| `BepuPoseIntegratorCallbacks` | Gravity, damping and linear axis locks per body |
| `BepuShapeCache` | Lowers `Shape3d` to Bepu shapes, with the scale baked in, shared by reference count |
| `PhysicsBaseComponent` | Scene component that owns its bodies and the rules of who drives the transform |
| `CollisionComponent` | Gives `PhysicsBaseComponent` a list of fixtures |
| `PhysicsDebugViewRendererComponent`, `PhysicsDebugDrawComponent` | Draw the debug view through `Line3dRendererComponent` |
| `ICollisionField` family | The second collider family: analytic fields, never bodies ([ADR-0006](../decisions/0006-collision-volumes-vs-fields.md)); see [triangle-collision-field.md](../engine/triangle-collision-field.md) |

### Simulation space policies

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the original engine keeps its positions in 16.16 fixed point and truncates them to the pixel grid only at render time, which `TopDownElevationSimulationSpacePolicy.SnapRenderPosition` reproduces by taking the floor of X and the ceiling of the inverted Y). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S05.

`SimulationSpacePolicy` has four subclasses, named by `SimulationSpacePolicyNames`: `Identity3dSimulationSpacePolicy`, `Planar2dSimulationSpacePolicy`, `TopDownElevationSimulationSpacePolicy` and `Identity3dZUpSimulationSpacePolicy`. Their effects (up axis, default constraints, render position) are tabulated in [the engine guide](../engine/physics-and-collision.md). The backend itself has no notion of 2D: `Planar2d` works through `PhysicsDefinition.LinearFactor`, which the integrator callbacks and the post-step clamp apply, and `AngularFactor`, which is baked once into the inverse inertia of a dynamic body at creation. The mapping to a render position is used only by `RenderProjectionComponent`, `CollisionMeshComponent` (to compute a render extent) and the editor's `ViewportUpAxisResolver`; the bodies always read the logical pose.

## Entry points

- A world is given its physics context when it loads into a game: `World.LoadContent(CasaEngineGame)` calls `InitializePhysicsWorldContext`, which asks `PhysicsSystemComponent.GetOrCreateContext(world)`. The context is built with the world's `UseExternalViewManagement` and the policy resolved by `ResolveSpacePolicy` (the world's `SpacePolicyName`, else `GameSettings.PhysicsEngineSettings.SpacePolicy`; an unknown name throws `ArgumentException` from `SimulationSpacePolicy.CreateByName`).
- `CasaEngineGame` creates `PhysicsSystemComponent` and `PhysicsDebugViewRendererComponent` and calls `PhysicsDebugViewRendererComponent.RenderForView(view)` in the render pipeline's `BeforeViewRender` hook.
- A component reaches the world through `World.PhysicsWorld` in `PhysicsBaseComponent.InitializeWithWorld`.
- `PhysicsEngineSettings` is read in the `PhysicsWorld` constructor (`new BepuPhysicsEngine(GameSettings.PhysicsEngineSettings)`): gravity, `FixedTimeStep`, `MaxSubSteps`, `Flags` and the profile table.

## Lifecycles

**Physics context of a world.** Created by `GetOrCreateContext` (cached per world in `PhysicsSystemComponent`); released by `World.DisposePhysicsWorldContext` (called from `InitializePhysicsWorldContext` and from the world clean-up), which calls `ReleaseContext` and sets `World.PhysicsWorld` to null. `PhysicsSystemComponent.Update` also calls `GetOrCreateContext` for every world of the views, so a world that was cleared but is still shown by a view gets an orphan context that the world never sees (D10).

**Component and bodies** (`PhysicsBaseComponent`, [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md), [ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md)):

1. `InitializeWithWorld`: destroys any previous bodies, drops the transform handlers, stores `PhysicsWorld`, subscribes to the local transform events when `UseExternalViewManagement`, applies `SpacePolicy.ApplyDefaultConstraints(PhysicsDefinition)`, and builds the bodies when the component is already active.
2. `OnEnable`: `CreatePhysicsObject`. It does nothing without a world, with `SimulatePhysics` false, when not active, when bodies exist, or without fixtures.
3. `CreatePhysicsObject`: `BuildFixtureGroups` splits the fixtures per resolved profile (a fixture without a name takes the component's profile); a `Dynamic` component with more than one group throws; then `CreateBody` per group calls `AddStaticObject`, `AddGhostObject` or `AddRigidBody` of the world depending on `PhysicsType`, passing the component's `LocalScale` without its sign and `PhysicsWorldMatrix`, the rotation of `WorldMatrixNoScale` at `Position` ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). A negative axis, of the component or of a spatial parent, mirrors the pose of each fixture (`ColliderFixture.Mirrored`); under a mirroring parent the body takes the axes of the drawn matrix with those mirrors taken back (`PhysicsBaseComponent.GetBodyWorldMatrix`), a dynamic body is turned by the mirrored rotations of the chain (`SpriteCollisionHelper.GetMirroredOrientation`) and writes its parent the exact inverse, and a static or kinetic one is built again when the mirrors of its parents change ([ADR-0461](../decisions/0461-a-mirroring-parent-mirrors-collision-fixtures.md)), and a scale of zero on an axis builds no body until `Update` finds the three axes not zero ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)). A single fixture with an identity pose becomes a single shape with its tag; otherwise the fixtures become a Bepu compound. A velocity written to a dynamic component before its body exists is applied to the new body.
4. `OnDisable`, `Detach`, `DisablePhysics()` and a repeated `InitializeWithWorld`: `DestroyPhysicsObject`: for each body `RemoveRigidBody` or `RemoveCollisionObject`, then `PhysicsBody.Dispose`; then `ClearCollisionDataFrom(this)`, which ends the component's collisions with `OnHitEnded`.
5. Setting `SimulatePhysics` calls `CreatePhysicsObject` or `DestroyPhysicsObject` at once. While `PhysicsWorld.IsStepping`, the component adds itself to `PhysicsWorld.Stepped` for one call and does it there ([ADR-0585](../decisions/0585-bodies-follow-changes-made-in-play.md)).

**Body backend** (`BepuBodyBackend`): created by the engine with a description (shape index, pose, profile, mobility, tags, damping, factors); inserted into the simulation by `InsertIntoSimulation` (static into `Statics`, others into `Bodies`) and registered in the engine's handle tables; removed by `RemoveFromSimulation`, which remembers the last pose; `Dispose` removes it and releases its shape.

Mobility rules, as the code has them:

| Created by | Bepu mobility | Sensor | Notes |
|---|---|---|---|
| `AddGhostObject` (`Kinetic` component, sprite volumes) | `Kinematic` | always | gravity off, never sleeps |
| `AddRigidBody` with `Mass` 0 (`Static` component, and a `Dynamic` one with zero mass, D2) | `Static` | if the profile blocks nothing | |
| `AddRigidBody` with `Mass` not 0 | `Dynamic` | if the profile blocks nothing | inertia from the shape, axis rows zeroed by `AngularFactor`; continuity from the engine flag; sleep from `SleepThreshold` over 2 seconds of steps |

## Update and render order

Per frame (`CasaEngineGame.Update`):

1. `GameManager.UpdateWorld` updates the worlds and their entities, before any game component. `PhysicsBaseComponent.Update`: a `Kinetic` component calls `SyncTransformFromScene`; a `Dynamic` one with a parent poses `Parent` so that the component takes the pose of its body, in world coordinates (`Parent.Orientation`, `Parent.Position`), writing `Parent.LocalTransform` directly only when the component has no offset and `Parent` has no spatial parent ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)); a `Static` one does nothing. When `UpdatePhysicsComponents` is false it only re-applies its transform if `UseExternalViewManagement` and its bounding box is dirty.
2. `PhysicsSystemComponent.Update` (`UpdateOrder = ComponentUpdateOrder.Physics`): returns when the game policy's `UpdatePhysicsEngine` is false; otherwise computes `elapsed = seconds * GameManager.TimeScale`, returns if it is not positive, gathers the worlds of all views plus the current world, skips a world whose own policy has `UpdatePhysicsEngine` false, and calls `PhysicsWorld.Update(elapsed)` (or `Step` on a single step) for each. `PhysicsWorld` then calls `World.ApplySteppedBodyPoses` ([ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md)), for the game and for a preview that steps its physics world itself: the dynamic components updated in the frame write their pose, parents first, what hangs under them derives its values again (matrices, bounds, render projection, kinetic and sprite volumes), the spatial index follows, and a follow camera whose own target moved redoes its step of the frame. The frame drawn is the one of this step.
3. `PhysicsWorld.Update` runs three calls in order: `BepuPhysicsEngine.Update` (the steps), `UpdateContacts` (diff of the contacts), `SendEvents` (the callbacks).
4. `PhysicsDebugViewRendererComponent` has `UpdateOrder` and `DrawOrder` slots (`DebugPhysics`), but it has no `Update` and its `Draw` is empty; the drawing is done from the render pipeline.

Step (`BepuPhysicsEngine.Update`): `MaxSubSteps` 0 runs one `Simulation.Timestep` of the whole elapsed time. Otherwise the time is accumulated, the whole steps of `FixedTimeStep` are counted, the accumulator keeps the remainder, and at most `MaxSubSteps` steps run (4 by default; the others are dropped, [ADR-0587](../decisions/0587-physics-catches-up-to-four-steps-in-a-slow-frame.md)). The contact buffer is cleared once, before the steps, so it holds the contacts of all of them; after each step `EnforceLinearLocks` clamps the bodies that lock a linear axis. A frame that runs no step keeps the contact records of the last steps and `UpdateContacts` reads them again.

Render: `RenderPipeline.BeforeViewRender` calls `PhysicsDebugViewRendererComponent.RenderForView(view)`. That is an immediate path outside the pipeline order: it queues lines into `Line3dRendererComponent` before the view is rendered, and the line renderer flushes with the view (it is in the pipeline's list of flushable renderers, after the particle renderer). The debug view is drawn for every view whose world has a physics world, when `DisplayPhysics` is true. It is false by default; the editor sets it after `InitializeHost`, and the `physics.debug_draw` debug tool writes it ([debug-tools.md](debug-tools.md)).

Transform synchronization, summarised (the rule the review of AGENTS.md section 9.6 asks for):

| Type | Who writes the pose | When |
|---|---|---|
| `Static` | gameplay, through `SyncTransformFromScene` | on demand; with `UseExternalViewManagement` also on local position or orientation events |
| `Kinetic` | the scene to the ghost | each `Update` |
| `Dynamic` | the simulation to the **parent component**, in world coordinates | in `Update` and after the step, only when the body, the component or its mirrors changed since the last write ([ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md)), only with a parent: the parent is turned then moved so that the component, with its local offset, takes the pose of the body ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)); the scales are not written |
| `Kinetic` with a velocity | `AdvanceKinematic(elapsedTime)`, called by a caller (`SteeringPhysicsBridgeComponent`) | adds `velocity * elapsedTime` to the parent's local position, in the parent's local frame |

What a script reads of a dynamic entity during the update of the world is the pose of the last step (N-1), whether it runs before or after the physics component; before ADR-0499 one that ran before read N-2. A position a script writes without `SyncTransformFromScene` is overwritten, at the latest after the step of the same frame. The audio listener, sound emitters, world-space particles and anchored visual effects read their place during the update and stay one step behind a dynamic entity (table in the ADR).

Writing a body's pose (`BepuBodyBackend.WorldTransform` setter) stores the pose, wakes a dynamic body and, for a static, changes the pose but not the broadphase bounds: `RefreshBodyAabb` does that, and the component calls it after `ApplyPhysicsWorldTransform`.

## Data flows

```mermaid
flowchart LR
    F["ColliderFixture list + PhysicsDefinition"] --> G["BuildFixtureGroups (per profile)"]
    G --> B["IPhysicsWorld.Add*(shape, scale, pose, profile id)"]
    B --> C["BepuShapeCache.GetOrAdd (scale baked in)"]
    C --> S["Bepu Simulation: bodies, statics"]
    S -->|"Timestep"| N["BepuNarrowPhaseCallbacks: filter, material, record"]
    N --> R["ContactBuffer records"]
    R -->|"UpdateContacts"| D["Collision set diff"]
    D -->|"SendEvents"| E["Collisions list + OnHit / OnHitEnded"]
    R -->|"LatestContactPointsFor"| P["ContactPoint with fixture tags"]
```

- **Pair filter** (`BepuNarrowPhaseCallbacks.AllowContactGeneration`): both bodies must have the other's group bit in their `BroadphaseMask` (a response other than `Ignore`). The check is per collidable; the per-child overload for compounds always answers `true`, which is why a component creates one body per profile.
- **Contact material** (`ComputeMaterial`): friction is the product of the two bodies' frictions, multiplied by the number of contacts of a convex manifold (`FrictionCoefficient *= manifold.Count`), recovery velocity 2, spring (30, 1); no constraint is created when either body is a sensor or when neither is dynamic. Contacts are recorded in both cases, so sensors raise events. `PhysicsDefinition.Restitution` is not read (D12).
- **Masks read by the backend:** `GroupBit`, `BroadphaseMask` and `IsSensor` (a profile with an empty `BlockMask`) go into `BepuCollidableData`. `OverlapMask` is read by nobody (D18 of [the review](../audits/retrodoc-review-physics-and-collision.md): a non-sensor profile that answers `Overlap` to a channel still pushes bodies of that channel) and `BlockMask` only by `IsSensor` and by `CharacterControllerSettings.GetSweepChannelMask`.
- **Contact recording:** records carry both backends, both child indices (`-1` for a non-compound side), the position of A, the offset, the normal and the depth.
- **Events** (`UpdateContacts`, `SendEvents`): a record counts when its depth is at least `-0.02` (`ContactTolerance`), both user objects are `ICollideableComponent`, both bodies are in the simulation, and the two components differ. Collisions are compared as unordered pairs (`Collision.Equals`). New pairs are added to each component's `Collisions` set and call `OnHit` of both owners' `GameplayProxy`; pairs that disappeared call `OnHitEnded` and are removed. The two callbacks are skipped when `RaiseGameplayNotifications` is false for the entity's world; the `Collisions` sets are updated either way.
- **Queries:** a sweep runs `Simulation.Sweep` for the query shape (box, sphere, capsule or cylinder only), with the handler `ClosestSweepHitHandler` or `AllHitsSweepHitHandler`. `AllowSweepTest` skips sensors unless `hitTriggers`, skips the ignored component, and requires the body's group bit in the channel mask. Hits carry the component and the fixture tag for a single-fixture body.
- **Debug:** `BepuPhysicsDebugRenderer.Draw` walks `Bodies.Sets` and `Statics` and draws each shape, and the records of the contact buffer, onto an `IPhysicsDebugDrawer`.

## Memory and ownership

- `PhysicsSystemComponent` owns the contexts (`Dictionary<World, PhysicsWorld>`), disposes them in `ReleaseContext` and `Dispose`. `PhysicsWorld` owns one `BepuPhysicsEngine`, which owns the `BufferPool`, the `Simulation`, the shape cache and the contact buffer, and disposes them (`Simulation.Dispose`, `BufferPool.Clear`).
- A `PhysicsBaseComponent` owns its `_bodies` and disposes them in `DestroyPhysicsObject`. A body disposed after its engine was disposed removes nothing (`BepuBodyBackend.RemoveFromSimulation` checks `IsDisposed`).
- `BepuShapeCache` shares one Bepu shape between all bodies with the same type and cooked dimensions, with a reference count; the last release removes the shape. A compound is removed with `Shapes.RemoveAndDispose` and its children are released one by one.
- A `PhysicsQueryShape` is owned by its creator, who disposes it; the `Shape3d` overloads of `ShapeSweep` create and dispose one per call.
- Pooling: the contact-point sets (`_contactsPool`) and the pending removal lists (`_pendingRemovalPool`) are reused; the two sweep handlers are `[ThreadStatic]` struct instances reused between calls. The creation of a body allocates arrays (tags, local transforms, compound children) and the creation of a dynamic compound allocates the mass array; these happen at load time, not per frame.
- `AddStaticObject` builds the body from a massless copy of the `PhysicsDefinition` it receives, so the component keeps its authored mass; `Planar2d` writes the component's factors; the editor serializer writes the same object (D4).

## Threading

No thread dispatcher is given to the Bepu simulation (`Simulation.Timestep(dt)`), and `BepuContactBuffer` is documented as mono-thread (worker 0). The only thread-related declaration is `[ThreadStatic]` on the two sweep handler fields. No lock is used by the physics code; `PhysicsBaseComponent._lock` is a re-entry guard of the unused `ReCreatePhysicsObject`, not a thread lock (D17). `PhysicsEngineFlags.MultiThreaded` is reserved and read by nobody.

## Events

- `OnHit(Collision)` and `OnHitEnded(Collision)` on the entity's `GameplayProxy` are the only game-facing events, raised in `SendEvents` and in `ClearCollisionDataOf` (when a component is removed, its collisions end at once and `EndedFromComponentRemoval` stops a second notification in the same frame).
- A handler may remove bodies: `UpdateContacts` skips records whose body is no longer in the simulation, and `ClearCollisionDataOf` uses a pooled list when it is re-entered.
- `PhysicsBaseComponent` subscribes to `LocalTransform.PositionChanged` and `OrientationChanged` when `UseExternalViewManagement`; it unsubscribes in `InitializeWithWorld` and `Detach`.
- `PhysicsBaseComponent.Collisions` is the pull side: a set kept up to date whether or not a proxy is called.

## Serialization

- Component: `physics_definition` and `fixtures` (keys in the engine guide), read by `PhysicsBaseComponent.Load`, `PhysicsDefinition.Load`, `CollisionComponent.Load` and `ColliderFixture.Load`; written by `EditorEntityJsonSerializer`. `PhysicsDefinition.Load` keeps the current value of a missing key and reads `physics_type` as optional, except `collision_profile`, whose absence sets `ProfileName` to null.
- `SimulatePhysics` is saved as `simulate_physics` (`[SerializedProperty]`, [ADR-0118](../decisions/0118-serialized-properties-of-game-components.md)); a file without the key keeps `true`.
- World: `space_policy` (`World.SpacePolicyName`).
- Animation asset: `collision_keyframes` with `time_seconds`, sorted at load (`Animation2dData`).
- Binary `.collisionMesh`: [triangle-collision-field.md](../engine/triangle-collision-field.md) and [walk-mesh.md](../engine/walk-mesh.md).
- The collision profile table is not serialized: it is built in code (`PhysicsEngineSettings`).
- There is no format version for the component keys; adding a key is compatible because every key is optional (a missing `collision_profile` clears the profile name).

## Asset pipeline

Bodies have no asset of their own. The collision assets are the `.collisionMesh` triangle meshes, read by `CollisionTriangleMeshLoader` (registered in `AssetLoaderRegistry`) and installed as `World.CollisionField` by `CollisionMeshComponent`, and the `collision_keyframes` of animation assets and `Collision2d` volumes of sprites, which become ghost bodies in `AnimatedSpriteComponent` and `StaticSpriteComponent` through `IPhysicsWorld`. `SpriteCollisionHelper` lowers a `Collision2d` with the world policy and resolves its profile (an empty name is `Trigger`). Its public world-axis placement passes the backend a matrix that carries the scale, where `BepuConversions` expects one without; `StaticSpriteComponent` no longer calls it (ADR-0432). Turned and scaled together, the body gets a wrong orientation (at 45° and a scale of 3 it reads back turned by about 92° and stretched); the effect on contacts was not measured (D5 of [the review](../audits/retrodoc-review-physics-and-collision.md)). A `Kinetic` component creates its ghost without a debug colour, so its `PhysicsDefinition.DebugColor` has no effect (D19).

## Errors

The backend does not catch exceptions. What the code throws:

- `PhysicsBaseComponent`: `InvalidOperationException` for a dynamic component with several profiles and for a fixture without a shape, both naming the entity and the component. A missing `physics_definition` throws `InvalidDataException` naming the component; `Entity.Load` adds the entity name to the `InvalidDataException` of a component.
- `CollisionProfileTable.GetProfileId`: `InvalidOperationException` "Unknown collision profile '<name>'" (D27 of [the sprite review](../audits/retrodoc-review-sprites.md); the physics review lists the component, fixture and `GetResolved(string)` callers). `BuildFixtureGroups` resolves every profile before the first body of the component is built, so no partial set of bodies stays. A sprite volume takes another path (`SpriteCollisionHelper.CreateCollisionBody`): an unknown name logs a warning and gives a `Trigger` body; the groups already built stay in `_fixtureGroups` until the next build or `DestroyPhysicsObject`.
- `BepuShapeCache.ComputeDimensions`: `ArgumentOutOfRangeException` for a shape that is not box, sphere, capsule or cylinder; `ArgumentException` for a scale that is not strictly positive. `BepuPhysicsEngine.BuildFixtureShape`: `ArgumentException` for an empty fixture list.
- `SimulationSpacePolicy.CreateByName`: `ArgumentException` for an unknown name; `Lower`: `NotSupportedException` for a 2D shape that is not a rectangle or a circle.
- `BepuPhysicsEngine.GetBackend`: `InvalidOperationException` for a body of another backend.
- Silent cases: a dynamic component with zero mass becomes a static body (D2; `PhysicsBaseComponent` warns once per component when it builds its bodies); `LinearVelocity` and `ApplyImpulse` do nothing on a body that is not a dynamic one in the simulation; `PhysicsDebugViewRendererComponent` returns without drawing when the view's world has no physics world.
- `NotImplementedException`: `PhysicsDebugDrawComponent.Draw3dText`, `ReportErrorWarning` (D13). The two ray casts of `IPhysicsWorld`, which threw it too, are removed ([ADR-0465](../decisions/0465-remove-the-ai-code-nobody-calls.md)).
- Nothing in the runtime path logs per frame; the backend logs nothing.

## Extension points

- `IPhysicsWorld` is the stable interface; `PhysicsWorld` is its only implementation. Its backend interfaces are internal.
- `SimulationSpacePolicy`: a subclass overrides `Name`, `Up`, `Lower`, `ApplyDefaultConstraints`, `DeriveRenderPosition` and `SnapRenderPosition`; `CreateByName` has a `switch` that must get a new case for the policy to be selectable from a world file.
- `CollisionProfileTable`: `AddChannel` and `AddProfile` (up to 32 channels), before any body uses the table.
- `PhysicsBaseComponent`: abstract `GetFixtures()` and `ComputeBoundingBox()` define a new physics component.
- `ICollideableComponent`: the contract of anything that owns a body (tile collision managers and sprites implement it without being a `PhysicsBaseComponent`).
- `ICollisionField`, `ITriangleFieldMover` and `IMovementObstacleProbe` (`World.CollisionField`, `World.MovementObstacleProbe`, [ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md)).
- `IPhysicsDebugDrawer`: `PhysicsDebugDrawComponent` is the one implementation, drawing through `Line3dRendererComponent`.

## Performance constraints

AGENTS.md section 9.3 lists the hot paths and the forbidden constructs. As the code stands (read, not measured):

- Followed: `PhysicsBaseComponent.Update` and the creation loops use `for` loops; fixture groups reuse their lists (`Clear()`); the contact buffer and event lists are retained; the debug renderer works from precomputed circle tables and its comments state that drawing does not allocate; the debug view and the collision fields draw without allocation (their comments).
- Not followed or not checked: `PhysicsSystemComponent` uses `List.Contains` per world per frame (small lists); `BepuPhysicsEngine` iterates `HashSet<Collision>` with `foreach` (struct enumerators); the `Shape3d` overloads of the sweep allocate a `PhysicsQueryShape` per call; `LatestContactPointsFor` rebuilds a set per pair per frame when asked; the debug view is drawn once per view and per frame.
- The backend uses a pooled, shared shape cache to avoid one Bepu shape per body (tile maps).
- The cost of a frame depends on `MaxSubSteps` (4 by default) and `FixedTimeStep`: with 300 awake boxes on a floor, 1.4 ms for one step and 4.4 ms for four (Release).

## Patterns in use

- **Relay / facade:** `PhysicsWorld` forwards each member to `BepuPhysicsEngine`; the only code of its own is `AddStaticObject` and `Update` (C2 of the review, kept as the backend boundary the repository rules ask for).
- **Handle and backend:** `PhysicsBody` and `PhysicsQueryShape` wrap an internal backend interface.
- **Policy object:** `SimulationSpacePolicy` with a name registry.
- **Reference-counted cache:** `BepuShapeCache`.
- **Struct callbacks:** `BepuNarrowPhaseCallbacks`, `BepuPoseIntegratorCallbacks` and the sweep handlers are structs that Bepu calls.
- **Descriptor kept outside the simulation:** `BepuBodyBackend` holds a body description and an optional handle, so a body can be removed and added again (ghosts of the animated sprite).
- **Duplicates the review lists (facts):** the reading of a vector component by axis index is written twice (`CollisionTriangleMesh.Component`, `HeightGridCollisionField.Component`), while the choice of the up axis is `CollisionTriangleMesh.AxisIndexOf` for all (X1); the 12 edges of a box are drawn by two functions (X2); `ContactTolerance` is defined in the engine and in the debug renderer (X3); the two sweep handlers build the same `HitResult` and report a different point for a contact at t = 0 (X4, D14); `AddCollisionObject`, `AddRigidBody(PhysicsBody)` and their removals do the same thing (X5); the two triangle walks `TriangleMeshCollisionField.Move` and `TriangleMeshLocator.TryWalk` follow a point over the same mesh with different stop rules (C1). All are in [the review](../audits/retrodoc-review-physics-and-collision.md).
- Dead code (D17), the `ContactPoint` hash that depends on the order of its colliders (D15), the box of `CollisionComponent` that always contains the origin (D16) and the sweep that skips kinematic bodies (D6) are in the same review.

## Related ADRs

- [ADR-0003](../decisions/0003-single-3d-simulation.md): one 3D simulation, the space as a world policy.
- [ADR-0004](../decisions/0004-collision-layers.md): collision layers.
- [ADR-0005](../decisions/0005-collision-channels-profiles.md): channels and profiles.
- [ADR-0006](../decisions/0006-collision-volumes-vs-fields.md): volumes and fields are two families.
- [ADR-0007](../decisions/0007-fixtures-animated-by-timeline.md): fixtures animated by a timeline.
- [ADR-0008](../decisions/0008-compatibility-posture-replace-not-duplicate.md): replace, do not duplicate.
- [ADR-0009](../decisions/0009-bepu-backend-replaces-bullet.md): bepuphysics2 replaces Bullet.
- [ADR-0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md) and [ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md): field step and obstacle probe.
- [ADR-0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md): execution policy of a world.
- [ADR-0165](../decisions/0165-a-triangle-mesh-collision-field-is-an-analytic-field-with-neighbours.md) and [ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md): the triangle field.
- [ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md) and [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): component entry and registration.
