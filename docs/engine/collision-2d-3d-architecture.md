# 2D / 2.5D / 3D collision architecture

> **Status:** Partial
> **Verified against:** `cd06e20b1`; the unknown profile of a sprite volume against `f70755045` + this change; the saved component settings against `221e27347` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** One 3D physics simulation (bepuphysics2 behind `IPhysicsWorld`) serves 2D, 2.5D and 3D games; dimensionality is a world policy (`SimulationSpacePolicy`). Covers fixtures, collision profiles, animated fixtures, collision fields and their limits; unbuilt proposals are in the design notes.
> **Code:** `CasaEngine/Engine/Physics/`, `CasaEngine/Framework/Physics/`, `CasaEngine/Framework/Application/Components/Physics/IPhysicsWorld.cs`, `CollisionComponent`, `SimulationSpacePolicy`, `ColliderFixture`, `ICollisionField`

This document describes the collision architecture of CasaEngine, which covers pure 2D games, top-down or isometric 2.5D games and 3D games in one design. It answers the question "does a 2D game need 3D shapes?" by restating it: **the dimensionality of a game is a world configuration, not an architecture**.

Usage of the system is in [physics-and-collision.md](physics-and-collision.md) (engine guide) and its internals in [the architecture document](../architecture/physics-and-collision.md). Section 2 below, the comparison with other engines, is design rationale taken as it was written: it is not checked against any code, which is why `Verification` carries `manual check missing`.

Proposals that were not built (world presets, a simulation space policy interface, disc and hull lowering, hints for the field and the mover) are in [collision-2d-3d-architecture-design-notes.md](collision-2d-3d-architecture-design-notes.md).

Decisions: see [ADR-0003](../decisions/0003-single-3d-simulation.md) to [ADR-0009](../decisions/0009-bepu-backend-replaces-bullet.md). Compatibility posture ([ADR-0008](../decisions/0008-compatibility-posture-replace-not-duplicate.md)): replace, do not duplicate; there is no second, inherited collision path.

## Central rule

> One physics simulation, in 3D, for every game. The "2D" of a game is a world policy (simulation plane, lowering of the authoring shapes, simulation to render mapping), never a second physics stack, and never a hidden assumption in components or assets.

It mirrors the rendering projection rule ([rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md)): "a tilemap is not put in 2D, an orthographic camera is assigned to the view". On the physics side: **a "2D collision" is not created, a space policy is assigned to the world.**

---

## 1. What the code contains

### Backend

The backend is bepuphysics2 (`BepuPhysicsEngine`, `CasaEngine/Framework/Physics/Bepu/`), behind the interface
[IPhysicsWorld](../../CasaEngine/Framework/Application/Components/Physics/IPhysicsWorld.cs),
implemented by `PhysicsWorld`. Consequences, checked in the code:

- Bepu has no shape scale: the local scale is baked into the dimensions and, for a compound, into the offsets of the children at creation (`BepuShapeCache.ComputeDimensions`).
- A sensor is not a body flag but a decision taken in the narrow-phase callback: `BepuNarrowPhaseCallbacks.ComputeMaterial` returns `false` (no constraint) when one of the two collidables is a sensor (`IsSensor`); the contact is still recorded in the `ContactBuffer`, so the `OnHit`/`OnHitEnded` events are raised.
- Channel filtering is per collidable (body or static) in `AllowContactGeneration(CollidableReference, CollidableReference, ...)`; the per-child overload for compounds always answers `true`.
- Contacts carry the child index of both sides of a pair, compounds included (`ConfigureContactManifold(..., childIndexA, childIndexB, ...)`, `BepuBodyBackend.ResolveFixtureTag`). Sweeps do not: `ISweepHitHandler.AllowTest(collidable, childIndex)` receives an index but `OnHit` does not report it, so `HitResult.Tag` stays `null` for a compound hit by a sweep (test `ShapeSweep_ReportsNoTag_WhenItHitsACompoundBody`).
- `PhysicsDefinition.LinearFactor` is applied by cancelling the velocity in `BepuPoseIntegratorCallbacks.IntegrateVelocity`, and the engine clamps the locked axes again after each step (`BepuPhysicsEngine.EnforceLinearLocks`).
- `PhysicsDefinition` has a single `SleepThreshold` (default `0.64`, negative = never sleeps) and the constant `SleepDelaySeconds` (2 s). `PhysicsDefinition.Load` tolerates a node without `physics_type` (the current type is kept).
- Debug draw: `BepuPhysicsDebugRenderer` (Bepu has no native debug draw), shown by `PhysicsDebugViewRendererComponent` (`DisplayPhysics`, `false` by default).

### Shape vocabulary

- [Shape3d](../../CasaEngine/Engine/Geometry/Shape3d.cs) (`Box`, `Capsule`, `Cylinder`, `Sphere`, `Cone`, `Shape3dCompound`) is the single public vocabulary of volumes; it carries no pose. `IPhysicsWorld` consumes it directly. The backend lowers only box, sphere, capsule and cylinder (`BepuShapeCache`).
- [Shape2d](../../CasaEngine/Engine/Geometry/Shape2d.cs) (`ShapeRectangle`, `ShapeCircle`, `ShapePolygone`, `ShapeLine`, `Shape2dCompound`) is the 2D authoring vocabulary, without a pose. The pose lives on
  [Collision2d](../../CasaEngine/Framework/Assets/Sprites/Collision2d.cs) (`LocalPosition`, `Rotation`, `ProfileName`, `Tag`, `Shape`), the authoring attachment shared by sprites (`SpriteData`) and tiles (`TileData.CollisionShape`).
- Sweeps take either a `Shape3d` plus a scale, or a
  [PhysicsQueryShape](../../CasaEngine/Engine/Physics/PhysicsQueryShape.cs) handle created by `IPhysicsWorld.CreateQueryShape` and released (`Dispose`) by its caller.

### Fixtures

[ColliderFixture](../../CasaEngine/Engine/Physics/ColliderFixture.cs) is the fixture: `Shape` (`Shape3d`), `LocalPosition`, `LocalRotation`, `ProfileName` (empty = inherits the profile of the component's `PhysicsDefinition`) and `Tag`. JSON keys: `shape`, `local_position`, `local_rotation`, `collision_profile`, `tag`.

[CollisionComponent](../../CasaEngine/Framework/Scene/Entities/Components/CollisionComponent.cs) holds a `Fixtures` list, serialized in a `fixtures` array on the component node. It is the only entity collision component that creates bodies from fixtures (a subclass of `PhysicsBaseComponent`).

Body creation rules (`PhysicsBaseComponent.CreatePhysicsObject`, `BuildFixtureGroups`):

- fixtures are grouped by resolved profile, in their original order: a component creates **one body per profile**, because filtering is per collidable and not per compound child;
- a `Dynamic` component accepts a single profile only (`InvalidOperationException` otherwise);
- by `PhysicsType`: `Static` creates a static body, `Kinetic` a ghost, `Dynamic` a rigid body; a single fixture with an identity pose is created without a compound.

The only `Dynamic` body writes the transform of the parent back (`PhysicsBaseComponent.Update`); `Static` and `Kinetic` are driven by gameplay (`Kinetic` reads the scene transform again, `SyncTransformFromScene`). The write-back places the parent so that the component takes the pose of the body, whatever the parents of the entity ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)).

### Channels, responses, named profiles

[CollisionProfiles.cs](../../CasaEngine/Engine/Physics/CollisionProfiles.cs):
`CollisionResponse` (`Ignore`, `Overlap`, `Block`), `CollisionProfile` (name, channel, response to each of the 32 channels, `DebugColor`), `CollisionProfileTable` (channel and profile table, resolved once into `ResolvedCollisionProfile`: `GroupBit`, `BroadphaseMask`, `BlockMask`, `OverlapMask`) and the constants `CollisionChannels`, `CollisionProfileIds`, `CollisionProfileNames`, `ChannelMask`.

- Reserved profiles (`PhysicsEngineSettings.CreateDefaultCollisionProfiles`): `WorldStatic` (channel 0, blocks everything except `WorldStatic`), `WorldDynamic` (1) and `Pawn` (2) (block everything), `Trigger` (3), `AttackVolume` (4, red debug colour) and `DamageableVolume` (5, green debug colour), the last three in `Overlap` on every channel. There are 6 reserved channels (`ReservedCount`), the maximum is 32.
- A profile that blocks nothing is a sensor (`ResolvedCollisionProfile.IsSensor`).
- Assets and components reference a profile **by name** (key `collision_profile`); the name is resolved to an index when the body is created, and the runtime only handles indices and masks. A component without a `ProfileName` takes the reserved profile of its `PhysicsType` (`Static` gives `WorldStatic`, `Kinetic` gives `Pawn`, otherwise `WorldDynamic`, `CollisionProfileTable.ResolveProfileId`).
- The table lives in `PhysicsEngineSettings.CollisionProfiles`, created in code in `GameSettings.PhysicsEngineSettings` (static). No loading of the table from a project file exists: a project adds its channels and profiles in code.
- Sweeps filter by `channelMask` (default `ChannelMask.All`, so they also hit static bodies) and hit triggers only with `hitTriggers`.
- A sprite volume names a profile (`Collision2d.ProfileName`, empty = `Trigger`); the debug colour comes from the resolved profile (`SpriteCollisionHelper.GetDebugColor`: an empty or unknown name = `Trigger`, then the profile colour, green by default).
- `CharacterControllerSettings.ProfileName` (default `Pawn`, key `collision_profile`) gives the mask of the mover's sweeps (`GetSweepChannelMask` = `BlockMask` of the profile).

### Simulation space policy

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the original engine keeps its positions in 16.16 fixed point and truncates them to the pixel grid only at render time, which `SnapRenderPosition` of the `TopDownElevation` policy reproduces by taking the floor of X and the ceiling of the inverted Y). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S05.

[SimulationSpacePolicy](../../CasaEngine/Engine/Physics/SimulationSpacePolicy.cs) is a base class with four subclasses, named by `SimulationSpacePolicyNames`:

| Policy | `Up` | Default constraints | Render (`DeriveRenderPosition`) |
|---|---|---|---|
| `Identity3dSimulationSpacePolicy` (default) | `Vector3.Up` | none | identity |
| `Planar2dSimulationSpacePolicy` | `Vector3.Up` | `LinearFactor = (1,1,0)`, `AngularFactor = (0,0,1)` | identity |
| `TopDownElevationSimulationSpacePolicy` | `Vector3.UnitZ` | none | `(X, -(Y - Z), 0)` |
| `Identity3dZUpSimulationSpacePolicy` (`identity_3d_z_up`) | `Vector3.UnitZ` | none | identity, and no pixel snap |

For `TopDownElevation`, X is east, Y is the depth on the ground and Z is the elevation.

Members of `SimulationSpacePolicy`: `Name`, `ExtrusionDepth` (default `1`), `Up`, `Lower(Shape2d)`, `ApplyDefaultConstraints(PhysicsDefinition)`, `DeriveRenderPosition`, `SnapRenderPosition` and `CreateByName` (an unknown name throws `ArgumentException`).

- `Lower`: `ShapeRectangle` gives `Box(Width, Height, ExtrusionDepth)`; `ShapeCircle` gives `Sphere(Radius)`; a line, a polygon and a compound throw `NotSupportedException`.
- `SnapRenderPosition` rounds the render position to the pixel grid (floor on every axis; `TopDownElevation` takes the ceiling of Y, to follow the axis it inverts; `Identity3dZUp` does not snap).
- `Planar2d.ApplyDefaultConstraints`: a factor left at `Vector3.One` is an unexpressed factor, which the world fills in; any other value is an authoring override kept as is. Limits: a body deliberately left unconstrained in a planar world cannot be expressed; and the constraints are written into the `PhysicsDefinition` of the component, so an entity moved from a `Planar2d` world to an `Identity3d` world keeps its locked factors.

A world names its policy: `World.SpacePolicyName` (key `space_policy`, empty = policy of `GameSettings.PhysicsEngineSettings.SpacePolicy`, `Identity3d` by default). It is resolved in `PhysicsSystemComponent.GetOrCreateContext` and carried by `PhysicsWorld.SpacePolicy` / `IPhysicsWorld.SpacePolicy`. `SpriteCollisionHelper` lowers through the world; `PhysicsBaseComponent` applies the world's constraints to its `PhysicsDefinition` before creating the body.

### Logical pose and render pose

Physics bodies read the logical pose of the entity (the rotation of `WorldMatrixNoScale`, at `Position`, [ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)), never a projected render pose. Under a non-identity policy, pure visuals attach under a
[RenderProjectionComponent](../../CasaEngine/Framework/Scene/Entities/Components/RenderProjectionComponent.cs)
which places itself every frame at `DeriveRenderPosition` of the logical position of the entity root (translation only, inert under an identity policy). Constraints:

- it must be a descendant of the entity root, not the root itself;
- `SnapToPixel` (default `false`, saved as `snap_to_pixel`) rounds the render position through `SnapRenderPosition`;
- each real position change calls `Owner.RootComponent.MarkBoundingBoxDirty()` (`SceneComponent`), because the spatial index of the world inspects only the root and the entity-level components;
- it implements `IEntityPolicyDefaultsProvider` and contributes `EntityPolicySet.DynamicDefault`: a projected entity is therefore not resolved as `StaticMaterialAnimated`;
- an `AnimatedSpriteComponent` can live under it (its collision bodies stay in the logical space: on the root when the policy renders in another space); a `StaticSpriteComponent` with authored `Collision2d` volumes cannot, because it computes the pose of its volumes from its own world transform.

[TransformComponent](../../CasaEngine/Framework/Scene/Entities/Components/TransformComponent.cs) is a concrete inert root, without state or visual of its own, that can carry a pure logical pose. Its `GetBoundingBox` returns the union of the boxes of its drawable descendants, recursively, excluding `PhysicsBaseComponent` (they live in the physics world, not in render space); without a drawable descendant it keeps the inherited box.

Demo: `TopDownElevationDemo` (`CasaEngine.Demos/Demos/TopDownElevationDemo.cs`, `TopDownElevation` policy on the world). `Collision2dBasicDemo` shows the 2D case with a `CollisionComponent` whose `LinearFactor`/`AngularFactor` are set by hand.

### Sprite volumes

[SpriteCollisionHelper](../../CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs) creates the bodies of the `Collision2d` volumes: shape lowered by the world policy, ghost created on the profile of the volume (an unknown name: a warning and the `Trigger` profile). `UpdateBodyTransformation` places the volume from the authored top-left corner; it handles rectangle and circle (the circle is placed by its radius) and throws `NotSupportedException` for any other type. For a static sprite, with or without a spatial parent, the centre of a volume follows the matrix the sprite is drawn with and the body takes its rotation, without scale ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). `StaticSpriteComponent` carries its `Collision2d` volumes. Tiles (`TileMapComponent`) create one static body per tile, each backed by a `TileCollisionManager` (`ICollideableComponent`); the tile `TileCollisionType` and its key `collision_type` are a concept distinct from profiles.

### Animated fixtures

An animation 2D asset carries an optional `collision_keyframes` list (sorted at load, `Animation2dData`) of `ColliderFixture` sets with the same schema as above, with `time_seconds`. It enters `GetDurationSeconds`, is copied into the composition snapshot and is sampled as a `Step` by `Animation2dCompositionSampler` (`CurrentCollisionKeyframeIndex`, `-1` before the first keyframe, updated in `Update`, `Seek` and on loop).

`AnimatedSpriteComponent` (opt-in `CreatePhysicsForEachFrame`, `true` by default) creates the bodies of a set the first time it is active (one ghost per resolved profile, a fixture without a profile being a `Trigger`), keeps them in a cache by (sampler, keyframe index, mirror of the drawn scale on X and Y) and only removes and adds them again when the keyframe or the mirror changes, without allocation in the steady state. While the root scale is zero on an axis no body is built; a mirror reverses the offset and turn of the fixtures, and under a mirroring parent the volumes of the root turn as the drawn matrix does ([ADR-0458](../decisions/0458-bodies-and-images-under-a-mirror-or-no-size.md)). On the root component they take its pose. Under the root they are placed where the component is drawn, at its `Position` without any rotation (its image does not turn with it), without the move of a `RenderProjectionComponent`; under a projection whose policy renders elsewhere, or outside the tree of the root component, they are on the root. Their size and the offset of their centres follow the `LocalScale` of the root without its sign, not the scale of the component; the volumes of a turned root sprite turn although its image does not ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). A disabled owner has no active body; disabling and `Detach` destroy the cached bodies.

- Authoring rule: `Step` sampling returns nothing active before the first keyframe, including right after a loop; a volume alive from the start of the loop needs a keyframe at `t = 0`.
- An animated sprite does not consume `SpriteData.CollisionShapes`: the timeline replaces them.
- `ContactPoint.ColliderA`/`ColliderB` are `ICollideableComponent` (not `PhysicsBaseComponent`), so that the contacts of a body carried by a non-physics component (the animated sprite) report a contact point.
- Limit: the editor has no timeline UI for these keyframes; `EditorAssetJsonSerializer` only serializes them.

### Events and fixture identity

[Collision](../../CasaEngine/Framework/Physics/Collision.cs) identifies a pair of components.
[ContactPoint](../../CasaEngine/Framework/Physics/ContactPoint.cs) carries `FixtureTagA`/`FixtureTagB`, obtained through `IPhysicsWorld.GetContactPoints(Collision)`. [HitResult](../../CasaEngine/Framework/Physics/HitResult.cs) carries `Tag`, filled only for a single-fixture body (see the sweep limit above).

### Collision fields

The second family of colliders (ADR-0006): dense environment data queried analytically, never baked into bodies.

```csharp
public interface ICollisionField
{
    bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample);

    // Default implementation: the mask is opaque to the engine; the default ignores it and
    // forwards to the method above.
    bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, uint walkabilityMask, out GroundSample sample)
        => TrySampleGround(worldPosition, maxDropDistance, out sample);
}
```

`GroundSample`: `HasGround`, `GroundHeight` (measured along the up axis of the field), `Normal`, `IsWalkable`, `SurfaceTag` (and `TriangleId`).

- Axis contract: up = the elevation axis declared by the field, which must match the `SimulationSpacePolicy` of the world; the two other axes are horizontal. The caller picks the sampling position and owns any foot/centre offset.
- Acceptance interval: `delta = height of the sampling point - height of the cell`; ground is found iff `0 <= delta <= maxDropDistance`. `delta == 0` is ground, ground strictly above is not (no upward tolerance). A non-walkable cell in the interval still reports `HasGround = true` with `IsWalkable = false`.
- [HeightGridCollisionField](../../CasaEngine/Engine/Physics/HeightGridCollisionField.cs): a regular grid on the two horizontal axes, all of whose data (heights, walkability, surface tags) is supplied by the caller. The optional parameter `Vector3? up` is `null` by default (`Vector3.Up`, horizontal axes X and Z); with `up = Vector3.UnitZ` (`TopDownElevation`) the horizontal axes are X and Y and the height is read and returned on Z. Any value other than `±UnitX`/`±UnitY`/`±UnitZ` throws `ArgumentException`. Each sample reports `Up` as its normal (no per-cell slope normal). The constructor accepts a negative axis but the height is read without its sign, so the answers are wrong for it ([D1](../audits/retrodoc-review-physics-and-collision.md) of the review; only tests build this field).
- A world holds at most one field: `World.CollisionField`, nullable, not serialized. `World.Clear()` resets it to `null`; `World.ClearEntities()` leaves it alone, so that loading a world does not drop a field set by code.
- Tile data carries no per-cell ground height: a field coming from tiles cannot be derived, all the data of a field comes from the caller. `TileCollisionManager` stays an `ICollideableComponent` per tile body, not an `ICollisionField` implementation.

The first consumer is `CharacterControllerComponent` (see [character-controller-features.md](character-controller-features.md)). When `World.CollisionField` is installed, it replaces the snap sweep for the ground (`UpdateGround`) and filters the horizontal move axis by axis (h1 then h2, `MoveWithCollisions`) against `IsWalkable`/`GroundHeight`, under a basis `(up, h1, h2)` derived from `SimulationSpacePolicy.Up`.

**A blocked step advances to contact** ([ADR-0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md)): on the field, a blocked axis is not rejected as a whole. The mover advances to the farthest unblocked position, by a bisection of `ContactBisectionIterations` (24) iterations on the root position, after a one-ULP pre-test (`AdvanceBlockedAxisToContact`). The h1 then h2 order is kept, the next axis starting from the advanced position. `H1Curtailed`/`H2Curtailed` mean "the requested step was shortened on that axis", whether or not it stays zero. There is no sliding along a wall when a single corner touches.

**Dynamic obstacles on the field** ([ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md)): the field knows only the terrain; the obstacles a game moves itself (characters, doors, crates) go through an optional probe
[IMovementObstacleProbe](../../CasaEngine/Framework/Physics/IMovementObstacleProbe.cs), installed on `World.MovementObstacleProbe` (not serialized, same life rules as `CollisionField`). The field stage of the mover queries it before the field, with the candidate root, at each trial of the same bisection: exact contact, advance per axis, no sliding. The contact report publishes per axis the obstacle of the last blocked trial (`H1Obstacle`/`H2Obstacle`). Only the field stage is filtered (neither the rigid sweep nor the stair step consults the probe), only the arrival point of each trial is tested, and the probe draws its obstacles in the physics debug view (`DrawDebug`).

---

## 2. What modern engines do

> Taken as written; not checked against code (see the introduction).

| Engine | Model | Keep | Avoid |
|---|---|---|---|
| Unity | Two parallel stacks (PhysX 3D / Box2D 2D), layer matrix | The simplicity of the layer x layer matrix | The full 2D/3D fork: doubled API, orphaned 2.5D |
| Unreal | One 3D sim; channels + responses (`Ignore`/`Overlap`/`Block`) + **named profiles**; body = aggregate of posed shapes | The most complete semantic model; named profiles = stable serialization and central editing | The full response matrix can be oversized |
| Godot | Separate 2D/3D servers; bodies + `CollisionShape` nodes (shape resource + pose); asymmetric `layer`/`mask` | The separation of **shape resource / attachment node**; layer (what I am) vs mask (what I scan) | Yet another 2D/3D fork |
| Stride | Shape descriptors (list to compound); groups + flags | The direct ancestor of the CasaEngine code: its *descriptors* layer is the link the fixture fills here | - |
| Box2D | body / **fixture** (shape + material + filter + sensor) | The fixture concept | - |
| Genre engines (CrossCode, classic ARPGs) | Logical space `(x, ground_y, z_elevation)` different from screen space; terrain = tile heightfield queried analytically; entities = AABB | Simulation different from render as first-class data; **volumes / fields** separation | Freezing the projection in gameplay |
| Fighting games (frame data) | Typed boxes keyframed on the animation; pure overlap, outside the solver; per-box attribution | Fixture timelines; box identity in the event | Running hitboxes through the solver |

Three cross-cutting lessons:

1. **They all converge on shape / fixture / body / world.** CasaEngine has the four layers: `Shape3d`, `ColliderFixture`, `PhysicsBody` and `IPhysicsWorld`.
2. **The 2D/3D fork is the costliest historical mistake** (Unity still pays for it). A single simulation plus plane constraints is the modern path, and the choice of CasaEngine, which has one backend, bepuphysics2.
3. **Collision semantics must be named project data** (channels, profiles), not backend enums nor scattered booleans.

---

## 3. The decisions

### D1 - One simulation, in 3D; dimensionality is a policy

The engine never creates a second "2D" stack. A 2D game uses the 3D simulation with a plane lock; a 2.5D game adds a space mapping; a 3D game is the identity case. The cost of 3D for a 2D game is marginal: same broadphase, trivial box-box narrow phase. The levers are `LinearFactor = (1,1,0)` + `AngularFactor = (0,0,1)`, which `Planar2d` provides by default.

### D2 - Four layers: Shape, Fixture, Body, World

```text
Shape    pure geometry, immutable, shareable, WITHOUT a pose      Shape3d
Fixture  shape + local pose + semantics (profile, tag)            ColliderFixture
Body     movement type + simulation pose + N fixtures             PhysicsBody (one body per profile, see section 1)
World    broadphase, dispatch, queries, events, policies          IPhysicsWorld / PhysicsWorld / BepuPhysicsEngine
```

- `Shape3d` is the single public vocabulary of volumes; no shape carries a pose.
- `Shape2d` stays the 2D authoring vocabulary and is lowered to `Shape3d` by the world's space policy (`SimulationSpacePolicy.Lower`, extrusion depth `ExtrusionDepth`).
- `Collision2d` is the 2D authoring fixture: pure shape + pose + profile + tag.
- The backend filters per collidable (body or static) through `AllowContactGeneration`, not per compound child; the runtime therefore groups fixtures by profile, and an entity that carries both a hurtbox and an attack hitbox owns several bodies. This is a backend implementation detail, not part of the data model.

### D3 - Channels, responses, named profiles

The Unreal model reduced to the essentials; reserved types and values are described in section 1. Backend mapping: channel to group bit; broadphase mask = channels whose response is not `Ignore` (`CollisionProfileTable.Resolve`). A profile that blocks nothing is a sensor: `ComputeMaterial` emits no constraint, the body keeps its contacts and events. `Attack`/`Defense` are the `AttackVolume`/`DamageableVolume` channels + a fixture `Tag`; debug colours come from the profile.

### D4 - The simulation space is a world policy

The physics counterpart of the render rule. A world declares its policy (`space_policy`); components and assets know nothing about it. Under a non-identity policy, **the physics body reads the logical pose, never a projected render pose**: the entity owns a canonical logical pose, and the projected visuals are attached under a `RenderProjectionComponent`. Visual sorting belongs to the work item [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md): the policy provides the elevation, it does not sort.

### D5 - Two families of colliders: volumes and fields

```text
Volumes   discrete fixtures in the broadphase            entities, props, triggers, hitboxes
Fields    dense environment data, queried                tile heightfield, walkability,
          analytically, NEVER baked into bodies          slopes, walls
```

Tile games resolve movement against a grid by an O(1) lookup, not against thousands of static boxes; slopes and step-up are not geometry, they are rules. See "Collision fields" in section 1 for the shipped API, the mover and its obstacles.

### D6 - Fixtures are animatable by the timeline

An animation asset carries a **timeline of fixture sets** (`Step` keyframes, emitted on change: the "constant hitbox" case costs a single keyframe). `AnimatedSpriteComponent` swaps the active set on a keyframe change: bodies prebuilt and cached per set, grouped by profile, zero allocation in the steady state. Contacts carry the `Tag` of the fixture in contact (`ContactPoint.FixtureTagA`/`FixtureTagB`): gameplay attributes "the sword hit the head", not "entity A hit entity B". This path is the only one: there is no more collision by sprite id.

---

## 4. Limits and points of attention

- `PhysicsEngineSettings` (`Flags`, `Gravity`, `MaxSubSteps`, `FixedTimeStep`, `SpacePolicy`, `CollisionProfiles`) is global (`GameSettings.PhysicsEngineSettings`, static); only the space policy is chosen per world. `Gravity` is `(0, -9.87, 0)` by default ([D8](../audits/retrodoc-review-physics-and-collision.md) of the review notes that the design notes write -9.81 and other settings use 9.81). `PhysicsEngineFlags.CollisionsOnly` exists in the enum but is read by no engine code; only `ContinuousCollisionDetection` is (`BepuPhysicsEngine`).
- The lowering of a circle gives a sphere of the same radius (thickness `2r`); that of a rectangle gives a box of depth `ExtrusionDepth` (default `1`): two 2D colliders of one scene do not have the same thickness.
- A sweep does not fill `HitResult.Tag` for a compound it hits (see section 1).
- A 2D component created by hand under an `Identity3d` world must set `LinearFactor` and `AngularFactor` itself.
- Tile bodies are static bodies per tile; a dense terrain is a field, not volumes, but no field is derived from tiles.

## 5. Performance constraints

```text
- bodies prebuilt and cached per fixture set; the swap allocates nothing;
- no compound rebuild per frame: swap prepared bodies, do not rebuild;
- ProfileName resolved to an index when the body is created; never a string lookup in Update;
- the event pools of BepuPhysicsEngine (stacks of collision and contact lists) are reused;
- stable fixture iteration order (ordered lists): determinism of the fixed step preserved;
- fields (ICollisionField) are O(1) lookups without allocation.
```

## What not to do

```text
- Do not create a second "2D" physics stack: doubled API, orphaned 2.5D (the Unity pitfall).
- Do not put space or projection logic in components or assets (mirror of the render rule).
- Do not give Shape3d a pose: the pose belongs to the fixture.
- Do not expose backend (Bepu) types in the gameplay APIs.
- Do not keep a legacy double path.
- Do not encode gameplay semantics in booleans or colours: channels, profiles, tags.
- Do not tie the physics pose to the render pose under a non-identity policy.
- Do not bake a dense terrain into static bodies: it is a field, not volumes.
- Do not resolve hitboxes in the solver: overlap + events, nothing else.
- Do not attribute hits without a stable fixture identity.
```

## See also

- [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) - the twin rule on the render side: the display space is decided by the camera.
- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) - 2D visual sorting; consumes the elevation, does not simulate it; already separates collision from visual order.
- [character-controller-features.md](character-controller-features.md) - the consumer of the queries, fields and sweeps described here.
- [physics-and-collision.md](physics-and-collision.md) and [the architecture document](../architecture/physics-and-collision.md) - usage and internals of the system.
