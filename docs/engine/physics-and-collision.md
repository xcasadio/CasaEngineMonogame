# Physics and collision

> **Status:** Implemented
> **Verified against:** `cd06e20b1`; the negative up axis of the height grid against `bf3293920` + this change; the unknown profile of a sprite volume against `f70755045` + this change; the zero mass warning and the mass given by the editor and the names in the component errors against `e249e3dc2 + this change`; the pose written after the physics step against `b2e46af06` + this change; the saved component settings against `221e27347` + this change; the refused compound shape (ADR-0534) against `0b85ce53d` + this change; the cylinder length, the refused cone and the table of shapes against `4ef14f30f` + this change (tests); the mass kept by a static body against `cc11d9b38` + this change (tests); Simulate Physics changed in play against `3e11f7322` + this change (tests); the four steps per frame and their contacts, and the point of a sweep that starts in contact, against `c8eb3e76f + this change` (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a game gives an entity a physics body (static, kinetic or dynamic), shapes it with collider fixtures, filters it with collision channels and profiles, reads its contacts and sweeps, picks the simulation space of a world, and shows the result with the physics debug view.
> **Code:** `CasaEngine/Engine/Physics/` (`PhysicsDefinition`, `PhysicsType`, `ColliderFixture`, `CollisionProfiles.cs`, `SimulationSpacePolicy.cs`, `PhysicsEngineSettings`, `PhysicsQueryShape`), `CasaEngine/Framework/Physics/` (`Collision`, `ContactPoint`, `HitResult`), `CasaEngine/Framework/Application/Components/Physics/` (`IPhysicsWorld`, `PhysicsWorld`, `PhysicsSystemComponent`, `PhysicsDebugViewRendererComponent`), `CasaEngine/Framework/Scene/Entities/Components/` (`PhysicsBaseComponent`, `CollisionComponent`)

CasaEngine runs one 3D physics simulation (bepuphysics2) for every game: a 2D game is a 3D simulation whose bodies are locked to a plane. A body is not created by hand in a normal game. A `CollisionComponent` holds the shapes, a `PhysicsDefinition` holds the physical parameters, and the component creates and destroys its bodies when the entity becomes active or inactive. How the backend works inside is in [the architecture document](../architecture/physics-and-collision.md). The design reasons behind the single simulation, the channels and the fixtures are in [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md).

The character controller, the walk meshes, the solids and the ground regions are another system (character motion). This page names them only where they meet physics.

## Objective

Give entities solid, trigger and moving collision volumes, make them push each other or only report an overlap, answer queries about the world (sweeps), and let a script react to contacts. The decisions are recorded in [ADR-0003](../decisions/0003-single-3d-simulation.md) (one 3D simulation), [ADR-0005](../decisions/0005-collision-channels-profiles.md) (channels and profiles), [ADR-0006](../decisions/0006-collision-volumes-vs-fields.md) (volumes and fields) and [ADR-0009](../decisions/0009-bepu-backend-replaces-bullet.md) (bepuphysics2). No OpenSpec spec covers this system.

## Concepts

- **Shape** (`Shape3d`, `CasaEngine/Engine/Geometry/`): a volume without a pose. The backend lowers `Box` (`Size`), `Sphere` (`Radius`), `Capsule` and `Cylinder` (`Radius`, `Length`). `Cone` and `Shape3dCompound` exist as types but cannot become a body (see Limitations).
- **Fixture** (`ColliderFixture`): a shape, a local position and rotation, an optional collision profile name and an optional `Tag`. JSON keys: `shape`, `local_position`, `local_rotation`, `collision_profile`, `tag`.
- **Physics definition** (`PhysicsDefinition`): the physical parameters of a component: `PhysicsType`, `Mass`, `Friction`, `Restitution`, `LinearDamping`, `AngularDamping`, `LinearFactor`, `AngularFactor`, `SleepThreshold`, `ApplyGravity`, `DebugColor`, `ProfileName`.
- **Physics type** (`PhysicsType`): `Static`, `Kinetic` or `Dynamic`. A new component is `Static`.
  - `Static`: a body that never moves by itself.
  - `Kinetic`: a ghost, a sensor body that follows the scene transform of the component and is never pushed.
  - `Dynamic`: a rigid body the simulation moves; it writes its pose back into the scene.
- **Collision channel and profile** (`CollisionProfileTable`, `CollisionProfile`): a profile has a name, one channel (what the object is) and one response per channel (`Ignore`, `Overlap`, `Block`). A project has at most 32 channels. The engine reserves six channels and six profiles with the same names: `WorldStatic`, `WorldDynamic`, `Pawn`, `Trigger`, `AttackVolume`, `DamageableVolume`.
- **Body** (`PhysicsBody`): the handle of one body in the physics world, with its resolved profile, pose and velocity. One component owns one body per collision profile its fixtures use (`PhysicsBaseComponent.Bodies`).
- **Simulation space policy** (`SimulationSpacePolicy`): a world setting that says which axis is up, how 2D shapes become 3D shapes, which axes a body is locked to by default, and how a simulated position maps to a rendered position.
- **Collision field** (`ICollisionField`): dense environment data (height grid, triangle mesh) sampled analytically. It is not a body and never enters the physics world. A height grid accepts a negative up axis (`-Vector3.UnitY`, or `-X`, `-Z`): heights and `GroundSample.GroundHeight` are then measured along that axis, so a positive cell height raises the ground toward its negative side, as for a triangle mesh. Pages: [triangle-collision-field.md](triangle-collision-field.md) and [walk-mesh.md](walk-mesh.md).

## Features

- Three body types, built from a list of fixtures, with the pose read from the component (the rotation of `WorldMatrixNoScale`, at `Position`: where the component is drawn, the scale of its parents included, [ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)) and the scale taken from the component's own `LocalScale`, which the parents do not change.
- Collision profiles: the six reserved profiles, and any profile a project adds in code. The default profile of a component comes from its `PhysicsType`.
- Contact events: `OnHit` and `OnHitEnded` on the gameplay proxy of both entities, the list `PhysicsBaseComponent.Collisions`, and the contact points of a pair with the fixture tags (`IPhysicsWorld.GetContactPoints`).
- Shape sweeps (`IPhysicsWorld.ShapeSweep`, `ShapeSweepPenetrating`) with a channel mask, an option to hit triggers and an entity to ignore.
- Dynamic bodies: mass, friction, damping, gravity switch, sleeping, axis locks (`LinearFactor`, `AngularFactor`), continuous collision detection (an engine flag, on by default), impulses and velocity.
- Four simulation space policies: `Identity3d`, `Planar2d`, `TopDownElevation`, `Identity3dZUp`.
- Animated collision volumes of 2D sprites (`collision_keyframes` of an animation asset) and authored volumes of static sprites; see [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md) and [sprites.md](sprites.md).
- The physics debug view: wireframes, contact ticks and the collision fields, drawn by `PhysicsDebugViewRendererComponent`.

### Collision profiles

The reserved profiles are built by `PhysicsEngineSettings.CreateDefaultCollisionProfiles`:

| Profile | Channel | Responses | Debug colour |
|---|---|---|---|
| `WorldStatic` | 0 | `Block` on every channel except `WorldStatic` (`Ignore`) | none |
| `WorldDynamic` | 1 | `Block` on every channel | none |
| `Pawn` | 2 | `Block` on every channel | none |
| `Trigger` | 3 | `Overlap` on every channel | none |
| `AttackVolume` | 4 | `Overlap` on every channel | red |
| `DamageableVolume` | 5 | `Overlap` on every channel | green |

- A profile that blocks no channel is a sensor (`ResolvedCollisionProfile.IsSensor`): it reports overlaps and pushes nothing.
- A component without a profile name takes the profile of its type: `Static` gives `WorldStatic`, `Kinetic` gives `Pawn`, `Dynamic` gives `WorldDynamic` (`CollisionProfileTable.ResolveProfileId`). A fixture without a profile name uses the profile of its component. A `Kinetic` component is a ghost, so it never pushes anything whatever its profile blocks.
- The table is `GameSettings.PhysicsEngineSettings.CollisionProfiles`. No file of a project defines channels or profiles: a game adds them in code (`AddChannel`, `AddProfile`). Nothing outside the tests does it in this repository.

### Simulation spaces

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the original engine keeps its positions in 16.16 fixed point and truncates them to the pixel grid only at render time, which `TopDownElevationSimulationSpacePolicy.SnapRenderPosition` reproduces by taking the floor of X and the ceiling of the inverted Y). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S05.

A world names its policy in the `space_policy` key of the `.world` file (`World.SpacePolicyName`, empty means the project default, `Identity3d`). The name must be set before the world is loaded into a game.

| Policy (`SimulationSpacePolicyNames`) | `Up` | Default constraints | Render position |
|---|---|---|---|
| `Identity3d` (`Identity3dSimulationSpacePolicy`) | `Vector3.Up` | none | same as simulation |
| `Planar2d` | `Vector3.Up` | `LinearFactor` (1,1,0) and `AngularFactor` (0,0,1) when left at (1,1,1) | same as simulation |
| `TopDownElevation` | `Vector3.UnitZ` | none | (X, -(Y - Z), 0) |
| `Identity3dZUp` (`identity_3d_z_up`) | `Vector3.UnitZ` | none | same as simulation, no pixel snap |

A 2D shape (`Shape2d`) authored on a sprite becomes a `Box` (rectangle, depth `ExtrusionDepth`, 1 by default) or a `Sphere` (circle) through `SimulationSpacePolicy.Lower`. A line, a polygon or a compound throws `NotSupportedException`.

### Which shapes are saved and simulated

| Shape | Written in | Saved | Simulated by the physics |
|---|---|---|---|
| `Box` | fixture (entity, world, animation) | yes: `w`, `h`, `l` | yes |
| `Sphere` | fixture | yes: `radius` | yes |
| `Capsule` | fixture | yes: `radius`, `length` | yes |
| `Cylinder` | fixture | yes: `radius`, `length` | yes |
| `Cone` | fixture | refused at save and at load | no |
| `Shape3dCompound` | fixture | refused at save and at load | no |
| `ShapeRectangle` | sprite, tile set | yes: `w`, `h` | yes, as a `Box` |
| `ShapeCircle` | sprite, tile set | yes: `radius` | yes, as a `Sphere` |
| `ShapeLine` | sprite, tile set | yes: `start`, `end` | no (`NotSupportedException`) |
| `ShapePolygone` | sprite, tile set | yes: `isABox`, `points` | no (`NotSupportedException`) |
| `Shape2dCompound` | sprite, tile set | refused at save and at load | no |

See [ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md). The `Cone` shape of a particle emitter is another type and is not concerned.

`SnapRenderPosition` is used by `RenderProjectionComponent` when its `SnapToPixel` is on. The policy is chosen once per world; the other policies floor all three axes (`Identity3dZUp` does not snap).

### Physics debug view

`PhysicsDebugViewRendererComponent` (a game component, `CasaEngineGame.PhysicsDebugViewRendererComponent`) draws, for each view and before the view is rendered, the bodies of the physics world of the view, the contacts of the last step, and the collision field, trigger segments and ground regions of the world. Its `DisplayPhysics` switch, off by default, turns it on and off (also the `physics.debug_draw` [debug tool](debug-tools.md); the editor turns it on for the edited world); the draw mode is `PhysicsDebugDrawModes.MaxDebugDrawMode`, wireframes and contact points (the box outlines of `DrawAabb` are not in it). Colours (`BepuPhysicsDebugRenderer.ResolveColor`): the colour given when the body is created first (`PhysicsDefinition.DebugColor` for a `Static` or `Dynamic` component; a `Kinetic` component creates its ghost without a colour, so its `DebugColor` has no effect, D19 of [the review](../audits/retrodoc-review-physics-and-collision.md); a sprite volume gets the colour of its profile, or green, from `SpriteCollisionHelper`), then the colour of the profile, then blue for a sensor or kinematic body, grey for a static or sleeping body, green for an awake dynamic body; contacts are yellow. The lines go through `Line3dRendererComponent`.

## Prerequisites

- A world loaded into a `CasaEngineGame`: the physics world of a world is created by `World.LoadContent(CasaEngineGame)`, from `PhysicsSystemComponent`. A world that has no game has no `PhysicsWorld`.
- An entity that carries a `CollisionComponent` with at least one fixture. A component without fixture creates no body and no error.
- The entity must be active in its world: the bodies are created in `OnEnable` and destroyed in `OnDisable` ([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md)).
- A project that needs its own channels or profiles adds them to `GameSettings.PhysicsEngineSettings.CollisionProfiles` before any body is created, because a profile name is resolved when the body is created.

## Configuration

### Component keys

A `CollisionComponent` is serialized as a `SceneComponent` node plus a `physics_definition` object and a `fixtures` array. Example, from `Projects/SampleProject/Entities/Box.entity` (read only, not launched):

```json
"physics_definition": {
  "physics_type": "Dynamic",
  "angular_damping": 0.0,
  "angular_factor": { "x": 1.0, "y": 1.0, "z": 1.0 },
  "friction": 0.5,
  "linear_damping": 0.0,
  "linear_factor": { "x": 1.0, "y": 1.0, "z": 1.0 },
  "mass": 10.0,
  "restitution": 0.0,
  "apply_gravity": true,
  "debug_color": "null"
},
"fixtures": [
  {
    "shape": { "shape_type": "Box", "w": 1.0, "h": 1.0, "l": 1.0 },
    "local_position": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "local_rotation": { "x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0 },
    "collision_profile": null,
    "tag": null
  }
]
```

(The shape node also carries `id` and `name`; they are left out here.) The keys come from `PhysicsDefinition.Load`, `ColliderFixture.Load` and `CollisionComponent.Load`; the writer is `EditorEntityJsonSerializer` (`SavePhysicsDefinition`). `sleep_threshold` is read and written too. A missing key keeps the current value, except `collision_profile` (the `ProfileName` of `physics_definition`): `PhysicsDefinition.Load` reads it without a default, so a missing key sets the name to null; a missing `physics_definition` node is an `InvalidDataException` that names the entity and the component).

### Defaults of `PhysicsDefinition`

`PhysicsType` `Static`, `Mass` 0, `Friction` 0.5, `Restitution` 0, `LinearDamping` 0, `AngularDamping` 0, `LinearFactor` and `AngularFactor` (1,1,1), `SleepThreshold` 0.64 (a negative value means the body never sleeps), `ApplyGravity` true, `DebugColor` none, `ProfileName` empty.

### Engine settings

`GameSettings.PhysicsEngineSettings` (`PhysicsEngineSettings`) is one static object for the whole game, read when a `PhysicsWorld` is created:

| Member | Default | Effect |
|---|---|---|
| `Gravity` | (0, -9.87, 0) | world gravity, read once |
| `FixedTimeStep` | 1/60 s | length of one simulation step |
| `MaxSubSteps` | 4 | most steps run by one update; 0 runs one step of the whole elapsed time |
| `Flags` | `ContinuousCollisionDetection` | continuous detection of dynamic bodies |
| `SpacePolicy` | `Identity3d` | policy of a world that names none |
| `CollisionProfiles` | the six reserved profiles | channel and profile table |

`PhysicsEngineFlags.CollisionsOnly` and `MultiThreaded` have no reader in the engine.

## Required components

- `CollisionComponent` (`[DisplayName("Collision")]`) is the only physics component of an entity. It derives from `PhysicsBaseComponent` (`SceneComponent`), which owns the bodies.
- It can be the root component of an entity, or a child of a visual component (a `StaticModelComponent` in both demos). Only a `Dynamic` component with a parent moves anything: it writes its pose into its **parent** (see Constraints).
- `CollisionMeshComponent`, `SolidCylinderComponent` and the character controller belong to the walk mesh and character systems. A `CollisionMeshComponent` installs a triangle field and never creates a body.

## Visible lifecycle

1. The entity enters an active world: `InitializeWithWorld` applies the world's default constraints (`Planar2d`) to the component's `PhysicsDefinition`, then the bodies are created when the component is active (`OnEnable`).
2. Every frame, `World.Update` runs the entities (a `Kinetic` component copies its scene pose to its ghost, a `Dynamic` component copies its body pose to its parent), then `PhysicsSystemComponent.Update` steps each world once with the elapsed time multiplied by the game time scale. A zero time scale does not step. After the step, the pose of each dynamic body that moved is copied to its parent again, and what hangs under it follows, so the drawn frame shows the body where the step left it ([ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md)). A script reads, during the update, the pose of the previous step; a camera that follows the entity is applied again on the new pose.
3. After the steps of the frame, the contacts of all of them, kept together, are compared with the previous frame: new pairs raise `OnHit`, pairs that ended raise `OnHitEnded`, on the gameplay proxy of both entities.
4. A disabled or detached component destroys its bodies and ends its collisions (`OnHitEnded` is raised for them). Enabling it again builds new bodies.
5. When the world is cleared, its physics world is disposed.

## C# usage

The snippets come from `CasaEngine.Demos/Demos/Collision3dBasicDemo.cs` and `Collision2dBasicDemo.cs`. Namespaces: `CasaEngine.Engine.Geometry`, `CasaEngine.Engine.Physics`, `CasaEngine.Framework.Physics`, `CasaEngine.Framework.Scene.Entities.Components`.

A static ground (`Collision3dBasicDemo.CreateGround`):

```csharp
var body = new CollisionComponent();
body.Fixtures.Add(new ColliderFixture(new Box()));
entity.AddComponent(body);
body.PhysicsDefinition.PhysicsType = PhysicsType.Static;
body.LocalScale = new Vector3(50, 1, 50);
body.PhysicsDefinition.Mass = 0.0f;
```

A dynamic box under a mesh (`CreateBoxStack`): the body moves its parent, the mesh.

```csharp
var body = new CollisionComponent();
body.Fixtures.Add(new ColliderFixture(new Box()));
mesh.AddChildComponent(body);
body.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
body.PhysicsDefinition.Mass = mass;
```

Moving a dynamic body by hand, then giving it a velocity (`ThrowBall`):

```csharp
ball.Position = _camera!.Position + direction * 2f;
body.SyncTransformFromScene();
body.Velocity = direction * BallSpeed;
```

A 2D body (`Collision2dBasicDemo.KeepInPlane`, called on every body) and a trigger volume (`CreateTriggerZone`):

```csharp
body.PhysicsDefinition.LinearFactor = new Vector3(1, 1, 0);
body.PhysicsDefinition.AngularFactor = new Vector3(0, 0, 1);

_triggerZone.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
_triggerZone.PhysicsDefinition.ProfileName = CollisionProfileNames.Trigger;
// read each frame:
_lampMaterial.DiffuseColor = _triggerZone.Collisions.Count > 0 ? LampOn : LampOff;
```

A sweep (`Collision3dBasicDemo.ProbeFromCamera`). The query shape is created once and disposed by its owner:

```csharp
_probeShape ??= world.PhysicsWorld.CreateQueryShape(new Sphere { Radius = 0.05f }, Vector3.One);
if (!world.PhysicsWorld.ShapeSweep(_probeShape, Matrix.CreateTranslation(from), Matrix.CreateTranslation(to), out HitResult hit))
{
    return;
}
// then read hit.Point, hit.Normal, hit.HitFraction, hit.Collider (a PhysicsBaseComponent), hit.Tag
```

Contact events in a script (`Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs`, `OnHit`):

```csharp
public override void OnHit(Collision collision)
{
    var otherEntity = collision.ColliderA.Owner == Owner ? collision.ColliderB.Owner : collision.ColliderA.Owner;
    ...
}
```

A world's simulation space (`TopDownElevationDemo`): `_world.SpacePolicyName = SimulationSpacePolicyNames.TopDownElevation;`.

## Verified examples

- `Collision3dBasicDemo` and `Collision2dBasicDemo` (`CasaEngine.Demos`) were launched on 2026-12-23 from the built `CasaEngine.Demos.exe`, with `CASAENGINE_START_DEMO` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH`; each ran until its screenshot was written and exited with code 0. The two screenshots below come from those runs. The snippets above are read from the demo sources, not retyped.
- Tests of the system, run with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` on the classes of `CasaEngine.Tests.Physics` that cover bodies, profiles, policies, sweeps, debug draw and fields: 220 passed, 0 failed; then the ground region and triangle mesh classes: 96 passed, 0 failed. The character controller tests of the same namespace were not run.
- Not run: `TopDownElevationDemo`, `TriangleCollisionFieldDemo`, the samples of `Projects/`.

![Collision 3D basic demo: a pile of boxes with green wireframes, and a yellow sweep marker](../images/engine/physics-and-collision-3d-demo.png)

The 3D demo, 4 seconds after its start: dynamic boxes fallen from a stack on a checker ground. Each box has its collider drawn in green; the yellow cross and normal in the middle of the picture is the answer of the camera sweep.

![Collision 2D basic demo: boxes and discs on a ground, a blue trigger frame and a lit green lamp](../images/engine/physics-and-collision-2d-demo.png)

The 2D demo, 5 seconds after its start: boxes and discs in a plane, the blue wireframe of the trigger zone on the right (a `Kinetic` sensor, drawn in blue), and the green lamp above it, lit because a box is inside the zone.

## Editor integration

A physics component is edited by `PhysicsComponentEditor` (`CasaEngine.Editor/Controls/ComponentEditors/`), registered for `PhysicsBaseComponent`. The Inspector shows a "Physics" category (Simulate Physics, Physics Type, Mass, Friction, Restitution, Sleep Threshold, Apply Gravity, Debug Color; switching Physics Type to `Dynamic` while Mass is 0 sets Mass to 1 in the same history entry, a loaded file is not changed), a "Collision Fixtures" category with one group per fixture (shape and its dimensions, Local Position, Local Rotation, Collision Profile, Tag) and a "Properties" section. The code adds no Inspector row for `LinearFactor`, `AngularFactor`, the two dampings or the component-level profile name: they are set in the file or in code. No editor guide page covers this Inspector today; none is linked. This section is read from `PhysicsComponentEditor`: the editor was not opened for this page, and the screenshot of this Inspector (the Physics and Collision Fixtures categories of a `CollisionComponent`) is still to take by hand.

The editor serializes the component through `EditorEntityJsonSerializer`. The editor execution policies (`GameplayExecutionPolicies.EditorPreview`, `EditorLivePreview`) have `UpdatePhysicsEngine` false, so the game's physics component does not step a world they run; `EditorLivePreview` also has `RaiseGameplayNotifications` false, so no `OnHit` reaches game code there.

## Constraints

- **Who drives the transform.** `Static`: the gameplay. Under the game's `Runtime` policy a static body does not follow its component: after moving the entity, call `SyncTransformFromScene()`. Under the editor policies (`UseExternalViewManagement`, including the editor's Play mode) the component also updates its bodies when its local position or orientation changes. `Kinetic`: the scene; the ghost copies the scene pose every update. `Dynamic`: the simulation; every update the body poses the **parent** component, in world coordinates ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md); the local transform is written as is only when the component has no offset and the parent has nothing above it), never the component itself, and does nothing when the component has no parent. Two-way sync is not offered. In the editor preview the bodies also follow when a parent moves ([ADR-0442](../decisions/0442-the-editor-preview-tells-descendants-that-a-parent-moved.md)); the bodies of a `TileMapComponent` and of an `AnimatedSpriteComponent` do not.
- A `Dynamic` component must have a single collision profile among its fixtures (`InvalidOperationException` otherwise). A `Static` or `Kinetic` component creates one body per profile.
- A `Dynamic` body needs a non-zero `Mass`: the mobility of the body comes from the mass, not from `PhysicsType` (see Limitations).
- The shape scale is read from the component's `LocalScale` when the bodies are built and cannot change afterwards without rebuilding the bodies (`DisablePhysics()` then a new activation).
- A component takes the size of its `LocalScale` without its sign; a negative axis mirrors the offset and turn of its fixtures when the bodies are built. While the scale is zero on an axis no body is built, and `Update` builds them once the three axes are not zero ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)). The shapes of `IPhysicsWorld` itself still require a strictly positive scale (`ArgumentException`).
- Under a mirroring parent, the body of a collision component is where its drawn matrix puts its fixtures: offset and turn are mirrored by the parents too ([ADR-0461](../decisions/0461-a-mirroring-parent-mirrors-collision-fixtures.md)).
- A mirror set on an animated sprite while one of its volumes is in contact replaces the body: the contact ends and starts again. So does a parent mirrored in play over a static or kinetic collision component with an offset or turned fixture: a reference kept to its old body is then stale. The sweep of the character controller reads no fixture offset: it sweeps the shape at the position of the root, mirrored or not; only the footprint it tests against the collision field takes the offset, mirrored as the body is ([ADR-0461](../decisions/0461-a-mirroring-parent-mirrors-collision-fixtures.md)).
- A fixture added or replaced in play is only taken when the body of the component is built again.
- Units are the world units of the scene; gravity is (0, -9.87, 0) by default.
- One update runs at most `MaxSubSteps` steps (4 by default, so the bodies keep their speed down to 15 frames per second); the time of the steps beyond that is dropped (`BepuPhysicsEngine.Update`, [ADR-0587](../decisions/0587-physics-catches-up-to-four-steps-in-a-slow-frame.md)). The simulation steps in the game update, and no thread dispatcher is given to the backend.
- A world's `SpacePolicyName` is read once, when its physics world is created.
- The channel mask of a sweep defaults to all channels; a sweep skips sensors (triggers, every `Kinetic` body) unless `hitTriggers` is true.

## Limitations

- Behaviours below come from [the review](../audits/retrodoc-review-physics-and-collision.md) (D numbers) and from the code. Nothing is corrected by this document.
- **Dynamic without mass is static (D2).** `BepuPhysicsEngine.CreateRigidBody` makes the body dynamic only when `Mass` is not 0. A `Dynamic` component with a zero mass gets a static body and writes one warning that names the entity and the component; its `Velocity` write and `ApplyImpulse` are then lost. A negative mass is not rejected.
- **Unknown profile name throws for a component (D27 of [the sprite review](../audits/retrodoc-review-sprites.md); [the physics review](../audits/retrodoc-review-physics-and-collision.md) adds the component and fixture callers).** A profile name that is not in the table throws `InvalidOperationException` ("Unknown collision profile") from `CollisionProfileTable.GetProfileId` for a component (`PhysicsDefinition.ProfileName`, `ColliderFixture.ProfileName`). A sprite volume does not throw: its body takes the `Trigger` profile and a warning names the unknown profile when the body is built.
- **A dynamic body drives the parent of its component.** `Update` turns and moves the parent so that the component is where the body is drawn, with its local offset kept, under any parent entity ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)). The scales are not written. A dynamic component with no parent component moves nothing, and moving the parent entity does not move a child whose body is dynamic.
- **Teleporting a dynamic body** takes `SyncTransformFromScene` after moving the entity: a position written without it is overwritten after the step. The audio listener and emitters, world-space particles, visual effects and held cutscene sounds on a dynamic entity stay one step behind it. So does a camera a script poses from it: use `Follow2dCameraComponent`, a following camera track or shot, or attach the camera to the entity.
- **Definition rewritten at run time (D4).** `Planar2d` rewrites the factors of a component's `PhysicsDefinition`, and the editor serializer writes them back. `Mass` is not rewritten: `PhysicsWorld.AddStaticObject` builds the body from a massless copy, so a body made static keeps its authored mass.
- **`SimulatePhysics` is followed in play** ([ADR-0585](../decisions/0585-bodies-follow-changes-made-in-play.md)). Turning it off removes the bodies and turning it on creates them, while the component is active; a change made during a physics step (a contact callback) is applied at the end of that step. A new dynamic body takes the velocity written to the component while it had none. `DisablePhysics()` removes the bodies and the next `OnEnable` rebuilds them. It is saved (`simulate_physics`, a missing key keeps `true`) and copied by the copy constructor. `CharacterControllerRagdollBridgeComponent.EnterRagdoll` sets it to `true` on its bodies, which creates them, and nothing sets it back.
- **`Restitution` is stored but not used (D12).** The Bepu backend does not read it.
- **`Kinetic` bodies are invisible to default sweeps (D6).** A ghost is a sensor; a sweep with `hitTriggers` false (the default) never reports it.
- **Overlap and block are not a pair rule (D18 of [the review](../audits/retrodoc-review-physics-and-collision.md)).** The narrow phase reads only the channel bit, the not-ignored mask and the sensor flag of a body (`BepuCollidableData`); `ResolvedCollisionProfile.BlockMask` is read only to decide `IsSensor` and by the character controller's sweep mask, and `OverlapMask` is not read. Two non-sensor bodies that do not ignore each other's channel push each other even where one of the two answers `Overlap`.
- **Bounding box (D16).** `CollisionComponent.ComputeBoundingBox` starts from an empty box at the origin, so a volume that is off the origin gives a box that reaches the origin.
- **`NotImplementedException` members.** `PhysicsDebugDrawComponent.Draw3dText` and `ReportErrorWarning` throw (D13); the engine never calls them. There is no ray cast method: use `ShapeSweep` with a small shape for a ray test (the 3D demo does).
- **Sweeps.** A sweep reports the tag of the fixture only for a body with a single fixture (`HitResult.Tag` is null for a compound body). For a sweep that starts in contact, the point of `ShapeSweep` and of `ShapeSweepPenetrating` is the start position of the sweep, and the normal is zero.
- **Cone and compound shapes cannot be bodies.** `BepuShapeCache` accepts only box, sphere, capsule and cylinder; a `Cone` or a `Shape3dCompound` made by code throws `ArgumentOutOfRangeException` when a body is built. A body with several volumes uses several fixtures. Both are also refused at the save of an entity, a world or an animation, and at the load ([ADR-0534](../decisions/0534-every-collision-shape-is-saved-or-refused.md)).
- **`ContactPoint` hashing (D15)** is not consistent with its equality.
- **Gravity (D8).** The default is -9.87, while the character settings and the particle emitter use 9.81 and [collision-2d-3d-architecture-design-notes.md](collision-2d-3d-architecture-design-notes.md) writes -9.81 in a proposed preset.
- The dead code (D17) has no effect: `EventCollisionArgs`, `PhysicsBaseComponent.ReCreatePhysicsObject`, `PhysicsEngineFlags.CollisionsOnly`.
- **Sprite volume matrix (D5).** The public world-axis overload of `SpriteCollisionHelper.UpdateBodyTransformation` passes the backend a matrix that carries the scale, where `BepuConversions` expects one without. No engine component calls it since ADR-0432. Turned and scaled together, the body gets a wrong orientation: at 45° and a scale of 3 it reads back turned by about 92° and stretched. The effect on contacts was not measured ([D5 of the review](../audits/retrodoc-review-physics-and-collision.md)).
- Not verified: `TopDownElevationDemo`, `TriangleCollisionFieldDemo`.

## Performance

- The simulation is single-threaded and runs in the game update. Cost grows with the number of bodies and contacts.
- Shapes are cached by type and final dimensions and shared between bodies (`BepuShapeCache`), so a tile map or a stack of equal boxes does not create one shape per body.
- Create a `PhysicsQueryShape` once and reuse it; each `ShapeSweep(Shape3d, ...)` overload creates and disposes one. The sweep handlers are per-thread statics reused between calls.
- A profile name is resolved to an index when a body is built: build bodies at load time, not in `Update`.
- A dynamic body with a locked linear axis (`LinearFactor` with a zero) is re-clamped after every step.
- The debug view walks every body and every contact each frame and for each view. Leave `DisplayPhysics` off in a shipped game.

## Common errors

- A dynamic component with mass 0: the body is static and ignores velocity and impulses.
- A dynamic component at the root of an entity: nothing moves the entity (see Limitations).
- A profile name with a typo in a component or a fixture: `InvalidOperationException: Unknown collision profile '<name>'` when the body is built. In a sprite volume: a warning and a `Trigger` body.
- A dynamic component whose fixtures name two different profiles: `InvalidOperationException` ("must use a single collision profile"), naming the entity and the component.
- A fixture with no shape: `InvalidOperationException` ("has no shape"), naming the entity and the component.
- A cone or compound shape: at save, `InvalidOperationException` that names the entity or the asset; at load, `InvalidDataException`; made by code, `ArgumentOutOfRangeException` ("This kind of shape cannot be lowered to a Bepu shape").
- A world with a space policy name that is not one of the four: `ArgumentException` listing the known names, when the world is loaded.
- A 2D sprite volume that is a line or a polygon: `NotSupportedException`.
- Moving the entity of a static or dynamic body and expecting the body to follow: call `SyncTransformFromScene()`.

The `physics.debug_mode` tool of the debug tools chooses what the view draws in a running game ([debug-tools.md](debug-tools.md#debug-drawings-of-the-engine)).

## Links

- Architecture: [physics-and-collision.md](../architecture/physics-and-collision.md).
- Design reasons, animated fixtures, collision fields, mover and probe: [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md); proposals not built: [collision-2d-3d-architecture-design-notes.md](collision-2d-3d-architecture-design-notes.md).
- Triangle fields and walking: [triangle-collision-field.md](triangle-collision-field.md), [walk-mesh.md](walk-mesh.md), [ground-regions.md](ground-regions.md), [character-controller-features.md](character-controller-features.md).
- Sprites and tiles that create bodies: [sprites.md](sprites.md), [static-sprite-component.md](static-sprite-component.md).
- Review: [retrodoc-review-physics-and-collision.md](../audits/retrodoc-review-physics-and-collision.md).
- ADR: [0003](../decisions/0003-single-3d-simulation.md), [0005](../decisions/0005-collision-channels-profiles.md), [0006](../decisions/0006-collision-volumes-vs-fields.md), [0007](../decisions/0007-fixtures-animated-by-timeline.md), [0009](../decisions/0009-bepu-backend-replaces-bullet.md), [0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md), [0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md), [0257](../decisions/0257-components-register-in-onenable-and-ondisable.md).
