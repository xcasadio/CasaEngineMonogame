# World, entities and components architecture

> **Status:** Implemented
> **Verified against:** `81ab6c5be`; the shadow caster query of the draw against `6f76fd28f`; the named reads of world files against `19c4742bc` + this change; the view frustum against `ace2470cd` + this change; the writers reading private state through `internal` members against `161dcbefc` + this change (tests); the warning of the old `updates_enabled` key against `e0e2d1ec8` + this change (tests); the text of the `updates_enabled` warning against `5d37d7f79` + this change (tests); position and scale under a bone attachment against `551a0447a` + this change (tests); the re-indexing of moved entities against `05d9ed2a9` + this change (tests, editor); the entities without finite bounds against `d66ecb7d7` + this change (tests); the flat spatial index against `911b1e7cf` + this change (tests); the removal of the octree against `b37ef66b1` + this change (build, tests); the player controllers of a cleared world against `942d3bf26` + this change (tests); the policy cache and child components against `f4b1d5862` + this change (tests); the child entities in the stored box against `fa1fa337a` + this change (tests); which entity a change of bounds queues against `f2d00d581` + this change (tests)
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a `World` holds, enters, updates, draws and releases its entities: the types and their duties, the entry and exit paths, the update and draw order, the spatial index, the transform computation, the state machine of an entity and its components, ownership, the serialization of `.world` and `.entity`, and the defects and duplicates the review found.
> **Code:** `CasaEngine/Framework/Scene/World/` (`World.cs`, `WorldSpatialServices.cs`, `IWorldSpatialIndex3D.cs`, `FlatWorldSpatialIndex.cs`, `WorldRuntimeSystems.cs`, `IWorldSystem.cs`, `DemoWorldFlag.cs`, `WorldVirtualResolutionReader.cs`), `CasaEngine/Framework/Scene/Entities/` (`Entity.cs`, `EntityPolicies.cs`, `EntityPolicyResolver.cs`, `EntityPolicyState.cs`, `EntityReference.cs`), `CasaEngine/Framework/Scene/Entities/Components/` (`EntityComponent.cs`, `SceneComponent.cs`, `TransformComponent.cs`, `UnresolvedComponent.cs`, `PlayerStartComponent.cs`, `ChildActorComponent.cs`, `IComponentDrawable.cs`, `IEntityExtentSource.cs`), `CasaEngine/Framework/Scene/Transform/ITransformableObject.cs`, `CasaEngine/Core/Math/LocalTransform.cs`, `CasaEngine/Framework/Gameplay/`, `CasaEngine/Framework/Assets/ElementFactory.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`

This document describes the world, scene, entity and component system (S02 of the retrodocumentation audit) as the code stands. How to use it is in the engine guide [world-and-entities.md](../engine/world-and-entities.md); the callback contract of the component life cycle is in [entity-component-lifecycle.md](../engine/entity-component-lifecycle.md); the editor of `.entity` assets is in [world-and-entities-editor.md](../editor/world-and-entities-editor.md). The defects and duplicates quoted (D, X and C numbers) come from the review [retrodoc-review-world-and-entities.md](../audits/retrodoc-review-world-and-entities.md); each was checked again against the code for this document, and nothing is corrected by it. No OpenSpec spec covers this system.

Out of scope, only named: the cameras (`Scene/Cameras/`), the character motion system (`Scene/CharacterMotion/`), the solid registry, ground regions and segment triggers that a world carries (`Scene/Solids/`, `Scene/Regions/`, `Scene/WalkMeshes/`), and the components of other systems (models, sprites, physics, audio, particles, video, cutscenes).

## Solutions and projects

| Project | What it holds for this system |
|---|---|
| `CasaEngine` (`CasaEngine/CasaEngine.csproj`, in both solutions) | Everything in the `Code` line except the serializer: `Framework/Scene/` (95 files, of which the cameras and the character motion belong to other systems), `Framework/Gameplay/` (21 files), `ElementFactory`, `LocalTransform`. |
| `CasaEngine.EditorServices` | `EditorEntityJsonSerializer` (writes `.world`, `.entity`, components), `EditorWorldEditingService` (calls the internal immediate add and remove of the world), `EditorWorldSleepService`, `PlayMode/EditorWorldPlaySnapshot`. |
| `CasaEngine.Editor` | Panels that edit the world and entity assets (`WorldViewportPanel`, `EntitiesPanel`, `EntityDetailsPanel`, `EntityAssetEditorPanel`, `EntityAssetHierarchyPanel`, in `CasaEngine.Editor/Controls/`). |
| `CasaEngine.Demos`, `Projects/CasaEngine.RPGDemo` | Examples that build entities in code. |
| `CasaEngine.Tests` | Tests: `CasaEngine.Tests/Scene/`, `CasaEngine.Tests/Gameplay/`, and `CasaEngine.Tests/Application/` for the life cycle. |

`CasaEngine.MonoGame.sln` contains `CasaEngine`, `CasaEngine.Demos`, `CasaEngine.RPGDemo`, the launcher and two sample projects. `CasaEngine.Editor.MonoGame.sln` contains `CasaEngine`, `CasaEngine.EditorServices`, `CasaEngine.Editor`, the shader and compiler projects and the remote-control tools.

## Runtime and editor boundary

The runtime loads, enters, updates, draws and releases entities. It never writes an asset (`AGENTS.md` section 9.9). The tooling writes them.

| Side | What it does |
|---|---|
| Runtime (`CasaEngine`) | `World.Load`, `Entity.Load`, `SceneComponent.Load`, `EntityReference.Load`, `ElementFactory.LoadComponent`; the whole life cycle. |
| Tooling (`CasaEngine.EditorServices`) | `EditorEntityJsonSerializer.SaveWorld`, `SaveEntity`, `SaveComponent`; the editing service that adds and removes entities in the edit world; the sleep service. |
| Editor (`CasaEngine.Editor`) | The panels and the history. |

Crossings of the line, as the code has them:

- `CasaEngine` exposes its internals to `CasaEngine.EditorServices`, `CasaEngine.Tests` and `CasaEngine.AposShapes` (`InternalsVisibleTo.*.cs`). `World.AddEntityReferenceImmediate` and `World.RemoveEntityImmediate` are `internal` and are called by `EditorWorldEditingService`.
- `EditorEntityJsonSerializer` reads the entity list through the `internal` property `World.EntityReferences`.
- `SceneComponent` implements `ITransformableObject`, an interface the runtime owns so that the editor gizmo can adapt it without referring to the gizmo project.
- Runtime code does not refer to editor types.

## Dependencies

`World` uses (from its `using` list and its members): logging and serialization (`Logs`, `JsonHelper`, `ElementFactory`), the asset system (`AssetContentManager`, `AssetCatalog`, `AssetHandle<T>`), the physics system (`IPhysicsWorld`, `PhysicsSystemComponent.GetOrCreateContext`), the message bus (`IWorldMessageBus`, `WorldMessageBus`), the coroutine manager, the cutscene director, the character motion system, the steering index and neighbourhood service, the gameplay mode, `RenderFrame` and the render views (`ViewManager`, `RenderView`), world UI (`WorldUIComponent`), tile map surfaces (`TileMapSurfaceComponent`), the view background renderer (`ViewBackgroundRendererComponent`) and the audio service (`StopVoicesOwnedBy`).

What uses the system, found with `rg`; the absence of a caller in a search is not a proof:

| Caller | Path | Entry used |
|---|---|---|
| `GameManager` | `CasaEngine/Framework/Application/GameManager.cs` | `LoadContent`, `BeginPlay`, `Update(FrameTime)`, `Clear`, `Wake` through `ResumeWorld`, camera rebinding events |
| `DefaultViewPipeline` | `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs` | `view.World.Draw(in frame)` |
| `RenderPipeline` | `CasaEngine/Framework/Rendering/RenderPipeline.cs` | `DrawWorldUIToTextures`, `DrawTileMapSurfacesToTextures` |
| `AssetLoaderRegistry` | `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs` | registers `AssetLoader<Entity>` and `AssetLoader<World>` |
| Editor services | `CasaEngine.EditorServices/EditorWorldEditingService.cs`, `EditorWorldSleepService.cs`, `PlayMode/EditorWorldPlaySnapshot.cs` | immediate add and remove, `Sleep`/`Wake`, `new World()` for the play copy |
| Systems that read entities | `CharacterMotionSystem`, the steering indexes, `WorldLightCollector` | active state, entity walks |

## Responsibilities

| Type | Path | Duty |
|---|---|---|
| `World` | `CasaEngine/Framework/Scene/World/World.cs` | Entity list and queue, entry and exit paths, update and draw, load and clear, begin play, sleep, player controllers, execution policy, gameplay mode and world script. |
| `WorldSpatialServices` | `Scene/World/WorldSpatialServices.cs` | Holds `WorldIndex` (`IWorldSpatialIndex3D`), `SteeringIndex`, `NeighborhoodService`; `CreateDefault` builds a `FlatWorldSpatialIndex`. |
| `FlatWorldSpatialIndex` | `Scene/World/FlatWorldSpatialIndex.cs` | Flat arrays of box centres and half sizes, tested eight at a time; each entity keeps its place, so nothing is searched and entities that stay never change order. Takes finite boxes only ([ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)). |
| `WorldRuntimeSystems` | `Scene/World/WorldRuntimeSystems.cs` | Owns `CoroutineManager`, `CharacterMotionSystem`, the world `CutsceneDirector` and the extra directors; `Update` and `Clear` them in a fixed order. |
| `Entity` | `Scene/Entities/Entity.cs` | Component and child lists, the state machine (phase, inherited flags, active, begun play), update and draw of its tree, bounds, clone, load. |
| `EntityPolicyState`, `EntityPolicyResolver`, `EntityPolicySet` | `Scene/Entities/EntityPolicy*.cs`, `EntityPolicies.cs` | The four policies of an entity, their defaults per component, the per-frame resolution. |
| `EntityReference` | `Scene/Entities/EntityReference.cs` | One entry of `entity_references`: asset id or inline node, name, initial transform, the loaded `Entity`. |
| `EntityComponent` | `Scene/Entities/Components/EntityComponent.cs` | Base of components: `Owner`, activity flag and callbacks, entry mark, coroutines. |
| `SceneComponent` | `Scene/Entities/Components/SceneComponent.cs` | Local transform, parent and children, world matrices and properties, bounds, dirty flag, tree activation. |
| `TransformComponent` | `Scene/Entities/Components/TransformComponent.cs` | Inert root; its bounds are the union of the drawable descendants. |
| `UnresolvedComponent` | `Scene/Entities/Components/UnresolvedComponent.cs` | Keeps the JSON node of an unknown type. |
| `PlayerStartComponent` | `Scene/Entities/Components/PlayerStartComponent.cs` | Marks a player start; a static entity by default; drawn as nothing. |
| `ChildActorComponent` | `Scene/Entities/Components/ChildActorComponent.cs` | Unfinished (see [Errors](#errors)). |
| `IComponentDrawable`, `IBoundingBoxable`, `IEntityExtentSource` | `Scene/Entities/Components/`, `Scene/Entities/IBoundingBoxable.cs` | Contracts for bounds and extents. |
| `LocalTransform` | `CasaEngine/Core/Math/LocalTransform.cs` | Position, orientation, scale, lazily built matrices, change events. |
| `GameplayModeRunner`, `GameplayMode`, `GameplayEventBus`, `Controller`, `PlayerController`, `AIController`, `PlayerStartupSettings`, `GameplayModeAsset` | `CasaEngine/Framework/Gameplay/` | Gameplay rules of a world and possession; details in [gameplay-mode.md](../engine/gameplay-mode.md) and [gameplay-possession.md](../engine/gameplay-possession.md). |
| `ElementFactory` | `CasaEngine/Framework/Assets/ElementFactory.cs` | Creates components by simple name and script objects by full name; keeps unknown components. |

## Entry points

- Loading a world: `AssetLoaderRegistry.RegisterLoaders` registers `AssetLoader<World>` and `AssetLoader<Entity>`. `GameManager.UpdateWorld` takes a copy with `AssetContentManager.LoadCopy<World>`, then calls `World.LoadContent(CasaEngineGame)` and `World.BeginPlay()`.
- A world made by code: `new World()` or `new World(Func<World, WorldSpatialServices>)` to supply the spatial services. The demos use the world the demos application gives them (`game.GameManager.CurrentWorld`).
- Adding an entity: `World.AddEntity(entity)` (queue), `World.SpawnEntity<T>`, `Entity.AddChild` (child entity), `SceneComponent.AddChildComponent`, `Entity.AddComponent`, `Entity.RootComponent = ...`.
- Editor immediate paths: `World.AddEntityReferenceImmediate`, `World.RemoveEntityImmediate` (`internal`).
- Per frame: `World.Update(FrameTime)` or `World.Update(float)` from `GameManager.UpdateWorld`; `World.Draw(in RenderFrame)` and `World.Draw(in RenderFrame, bool drawHiddenEntities)` from the view pipeline.

## Lifecycles

### The world

```mermaid
flowchart TD
    A["GameManager.UpdateWorld: world to load"] --> B["old world: Clear()"]
    B --> C["LoadCopy of the .world: World.Load(JObject)"]
    C --> D["World.LoadContent(game)"]
    D --> D1["physics context, LoadPlayerStartupSettings"]
    D1 --> D2["entity references: EntityReference.Load, AddEntity"]
    D2 --> D3["InternalAddEntities"]
    D3 --> D4["InitializePlayerControllers (policy)"]
    D4 --> D5["CreateGameplayProxy; proxy Initialize and InitializeWithWorld (policy)"]
    D5 --> D6["InternalAddEntities again"]
    D6 --> E["views bootstrapped"]
    E --> F["World.BeginPlay (policy): gameplay mode asset, HasBegunPlay, proxy and entities OnBeginPlay, startup cutscene"]
    F --> G["WorldLoaded"]
    G --> H["World.Update every frame"]
    H --> I["World.Clear"]
```

Steps D4 and D5 run only when the execution policy of the world allows them (`InitializePlayerControllers`, `InitializeGameplayOnLoad`); `BeginPlay` returns at once when `RunBeginPlay` is false. A `TODO` remains on the second `InternalAddEntities` in `LoadContent`; the review explains why the second call exists (entities created by the world script) and leaves the question to the author.

`World.ClearCore` order: end of play for the world proxy (once) and for each begun entity; `HasBegunPlay = false`; `GameplayModeRunner.Stop()`; `RuntimeSystems.Clear()`; stop the voices owned by the world; dispose the world UI components and tile map surfaces; `ClearEntities(true)`; drop the collision field, the obstacle probe, the segment triggers and the ground regions; dispose the physics context; release the player startup settings.

### An entity

An entity has a phase (`EntityWorldPhase`: `OutsideWorld`, `Entering`, `Entered`, `Leaving`), two inherited flags and an active flag (`IsActiveInWorld`). `RefreshState` is the single place that brings them up to date; `CompleteEntry` (end of an entry) and `BeginLeaving` (start of an exit) are the two phase entry points. The comment block above `Entity.CompleteEntry` describes the design.

Entry, the same steps in each path (see [Patterns in use](#patterns-in-use) for the three versions):

1. `AttachDetachedComponents`: attach again the components that lost their owner.
2. `Initialize`: root, list components, child entities, then the gameplay proxy is created if needed and initialized.
3. `InitializeWithWorld(world)`: phase `Entering`, a new `EntryToken`, then root, list components (each once per entry, through `InitializeWithWorldOnce`), child entities, proxy.
4. Registration: `MessageBus.RegisterEntity`, spatial index `Add` (not for a child), `_entities.Add`, `SubscribeEntityTree` (child added and removed events).
5. `EntityAdded` for the entity and its children.
6. `CompleteEntry`: phase `Entered` for the tree, then `RefreshState`: if enabled in the hierarchy and the world is awake, the entity becomes active, its components get `OnEnable` (root tree first, then the list), the proxy gets `OnBeginPlay` if the world has begun, then the children.

A failure of any step rolls back (`RollBackFailedEntry`, [ADR-0251](../decisions/0251-a-failed-entry-leaves-the-world-as-it-was.md)): `BeginLeaving`, unregister, remove from index and list, stop coroutines, `EntityRemoved` if the added event had started, tolerant detach.

Exit, a set of steps whose order and presence vary by path (X2: `ClearEntitiesCore` raises no `EntityRemoved`, and `OnEntityChildRemoved` does not touch the list or the index): `Destroy()` or the removal call, `BeginLeaving` (end of play, phase `Leaving`, deactivation with `OnDisable`, children first), unregister from the bus, unsubscribe, remove from the list and the index, `EntityRemoved`, and `DetachComponentsOfDiscardedEntity` (root, list, child entities, each once). Component `Detach` stops the coroutines of the component and clears `Owner`.

### A component

`Attach(entity)` sets `Owner` and clears the entry mark; a scene component also attaches its children and marks its box dirty. `Initialize` runs once. `InitializeWithWorld` runs once per entry. `SetActiveInWorld` is the only place that flips `IsActiveInWorld` and raises `OnEnable` or `OnDisable`, so the two alternate. `NotifyVisibilityChanged` is the only place that raises `OnVisibilityChanged`. `Detach` clears `Owner`.

## Update and render order

> **Order fixed by code:** the order of the world update is the order of the statements of `World.Update`; the order of the entities is the order of `World.Entities` (insertion order). Nothing sorts entities.

```mermaid
flowchart TD
    U0["UpdateSequence++"] --> U1["GameplayModeRunner.Update"]
    U1 --> U2["InternalAddEntities: enter the queued entities"]
    U2 --> U3["steering index and neighbourhood service: prepare"]
    U3 --> U4["RuntimeSystems.Update: coroutines, cutscene play clocks, CharacterMotion.Update"]
    U4 --> U5["for each entity: removal check, or policies then Entity.Update"]
    U5 --> U6["remove the destroyed entities and detach them"]
    U6 --> U7["remove the destroyed child entities from their parents"]
    U7 --> U8["move the queued entities in the spatial index"]
    U8 --> U9["PolicyDiagnostics, invalidate on-demand views"]
    U9 --> U10["world GameplayProxy.Update (policy)"]
```

`Entity.Update` (skipped when the entity is not `IsActiveInWorld`): the root component tree (`SceneComponent.Update`: base update, refresh of the cached world matrix, then the children); the components of the list in order, except those that implement `IWorldSystemDrivenComponent` while the entity has a world (the runtime systems drive them); then each active child entity whose `TickPolicy` resolves to "update this frame"; then the entity script when the execution policy updates scripts. A child entity is therefore updated only when its parent is.

An entity with `TickPolicy.Never` is not updated; one with `Conditional` is updated when a request is pending or a component or the script says so. The index is not maintained in that loop: a `SceneComponent` whose `IsBoundingBoxDirty` becomes true (or that is attached while marked) queues the entity whose box covers it: the first one, up from its owner through the parents, that a world lists (`Entity.FindBoundsOwner`; `World.QueueSpatialRefresh`, once however often it is marked). An entity that no world lists is never queued. After the loop, the world moves each queued entity whose box is still marked (`IsBoundingBoxDirty`, or a marked descendant outside physics) and whose bounds are not held, and clears the marks (also of a queued entity whose box it does not read), whatever its `SpatialPolicy` ([ADR-0572](../decisions/0572-an-entity-is-reindexed-when-its-bounds-change-whatever-its-policy.md)). A motionless entity is not visited. A mark set after that point (camera shots, world script) is taken at the next update.

The index only receives finite boxes. When a box counted by `Entity.GetBoundingBox`, or a held box, has a `NaN` component, or an infinite one in a box that is not inverted, the world takes the entity out of the index, keeps it in `_unboundedEntities`, warns once, and puts it back when its bounds are finite again ([ADR-0573](../decisions/0573-an-entity-without-finite-bounds-is-kept-out-of-the-index-and-drawn-in-every-view.md)).

Draw. `RenderPipeline.Render` first runs `World.DrawWorldUIToTextures` and `World.DrawTileMapSurfacesToTextures` for each distinct world of the views; these draw to textures before the view loop and are outside the order below. For each view, `DefaultViewPipeline.RenderSceneCore` calls `World.Draw`:

1. `SubmitViewBackground`: the first registered view background (`VideoSpriteComponent`) that is visible and has a picture.
2. The world's view `BoundingFrustum` (one object, reused) takes `frame.ViewProjection`, then `WorldIndex.Query(frustum, _entitiesVisible)`.
3. For each returned entity that has a root component: `Entity.Draw(0f, drawHiddenEntities)`. The elapsed time passed to components is always 0 (D10). The entities posed in a view and those without finite bounds are then drawn, without any test.
4. `Entity.Draw`: skipped when not active, or not visible in the hierarchy unless `drawHiddenEntities`; root tree (`SceneComponent.Draw`, which only goes down into the children when a derived class calls `base.Draw`), components of the list that are `PrimitiveComponent`, child entities, then the entity script `Draw()`.
   Then `SubmitOffScreenShadowCasters`: if the view has a shadow light, a second index query with the volume of its shadow map (widened with `DepthWarp.GetCullingBounds` while the depth warp is active), and `Entity.SubmitShadowCasters` on the entities that the first query did not return ([ADR-0429](../decisions/0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md), [render-pipeline.md](render-pipeline.md)).
5. Optionally `WorldIndex.DebugDraw` when `DisplaySpacePartitioning` is set.
6. The renderers are flushed afterwards by the view pipeline (outside this system).

Paths that draw or flush outside this order: the world UI and tile map surface passes above; `World.SetCurrentRenderFrame` lets an off-screen pass install its own frame for the components during the draw. Child entities are not in the index: they are drawn only through their parent, whose stored box includes theirs.

The update order of the entities that have scene components is parent before children in activation, children before parent in deactivation ([entity-component-lifecycle.md](../engine/entity-component-lifecycle.md)). The update order inside `WorldRuntimeSystems.Update` has a stated reason in a code comment: coroutines run first because they issue the motion requests that the character motion consumes, so a request made on frame N takes effect on frame N.

## Data flows

```mermaid
flowchart LR
    F[".world file"] --> L1["AssetLoader&lt;World&gt;: JsonHelper.ParseObject, World.Load"]
    L1 --> R["EntityReference.Load per item"]
    R -->|"asset_id empty"| E1["new Entity, Entity.Load(inline node)"]
    R -->|"asset_id set"| E2["LoadCopy of the .entity, Clone, name and initial transform"]
    E1 --> C["ElementFactory.LoadComponent: type by simple name, Load, SerializedProperties.Load"]
    E2 --> C
    C --> Q["World.AddEntity: queue"]
    Q --> I["InternalAddEntities: entry path"]
    I --> S["spatial index + _entities + message bus"]
    S --> Up["World.Update"]
    S --> Dr["World.Draw: frustum query, Entity.Draw"]
```

Transform. A scene component stores a `LocalTransform` (position, orientation quaternion, scale). The matrix `scale * rotation * translation` is built lazily (`LocalTransform.UpdateMatrix`). `SceneComponent.WorldMatrixWithScale` multiplies the local matrix by the matrix of its one spatial parent (`SpatialParent`: the parent component, else the bone attachment the entity names, else the root component of the parent entity, [ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)); it is recomputed on each read, not cached. `SceneComponent.Update` keeps `_lastWorldMatrix` and marks the box dirty when the matrix differs. `SceneComponent.Position` is, under a spatial parent, the translation of `WorldMatrixWithScale`, and its setter goes through the inverse of the matrix of the parent (`ParentFrameWithScale`, which `BoneAttachmentComponent` overrides to add its bone). `Orientation` composes the quaternions in the order of the matrices and `Scale` is the local scale times the stretch of each axis of the component by the parent matrices, with the sign of the product of the parent scales on that axis, so it gives the drawn lengths; a sheared shape has no exact scale (X7). When the chain holds a bone attachment, that stretch is measured on `ParentFrameWithScale` and the signs come from `SpriteCollisionHelper.GetParentMirrorSigns`; an attachment with `AbsoluteScale` returns its `LocalScale` ([ADR-0547](../decisions/0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md)). The physics bodies take `PhysicsWorldMatrix`: the rotation of `WorldMatrixNoScale` at `Position` ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)). `PhysicsBaseComponent.Update` also writes the transform of its parent component, in world coordinates ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)).

Bounds. `Entity.GetBoundingBox` is the union of the root component box and of the boxes of the scene components of the list, each extended by the boxes of its descendants that draw (physics components and what hangs under them are skipped, [ADR-0152](../decisions/0152-the-bounds-of-an-entity-include-its-children.md)); an entity component that implements `IEntityExtentSource` adds its extent, and when nothing of the entity draws the extent alone is the box ([ADR-0274](../decisions/0274-the-bounds-of-an-entity-count-the-extent-of-its-walk-mesh.md)). An invalid box (maximum below minimum on an axis, or a NaN) becomes `new BoundingBox()`, an empty box at the origin. `TransformComponent.GetBoundingBox` and `SceneComponent.ExpandByDrawableDescendants` are two copies of the same walk (X6). What the index stores for a root entity is the internal `Entity.GetVisibilityBounds`: the same box, joined with those of the child entities that draw or have an extent, at any depth ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)).

Policies. `EntityPolicyResolver.ResolveRuntimePolicies(entity)` runs for every entity every frame in `World.Update`, plus for every active child entity inside `Entity.Update`. It reads the cached configured set (`EntityPolicyState.GetConfiguredPolicySet`, recomputed when a policy, the component list, the root or the children of a component changed) and answers: update this frame, invalidate on-demand views. `Entity.AddComponent`, `RemoveComponent`, `RootComponent` and `SceneComponent.AddChildComponent`, `RemoveChildComponent` invalidate the cache.

## Memory and ownership

| Object | Owner | Created | Released |
|---|---|---|---|
| `World` | The game: `GameManager` for the world it loads by name; the caller for a world installed with `SetWorldToLoad(World)`, a world put to sleep, or an editor copy ([entity-component-lifecycle.md](../engine/entity-component-lifecycle.md), section 10) | `AssetContentManager.LoadCopy<World>`, `new World()` | `World.Clear()` |
| Entities | The world (entity list, or queue until entry); a parent entity for its children | `EntityReference.Load`, `SpawnEntity`, code | `ClearEntitiesCore`, removal in `Update`, `RemoveEntityImmediate`, `RemoveChild` |
| Components | Their entity (root, list, scene children) | Load, `Clone`, code | `Detach` by `DetachComponentsOfDiscardedEntity` |
| `ListingWorld` of an entity | Set by `AddEntity` and the entry paths, cleared by `ReleaseListing` | | |
| Player startup settings | The world, through an `AssetHandle<PlayerStartupSettings>` acquired in `LoadPlayerStartupSettings` | `Acquire` | `ReleasePlayerStartupSettings` (in `Clear` and before each reload) |
| Gameplay mode | The runner of the world | `StartGameplayModeAsset` acquires the asset, creates the mode, then releases the handle | `GameplayModeRunner.Stop()` |
| Arrays of the spatial index | `FlatWorldSpatialIndex`: they double when they are full | | a place left by a removal is taken again |
| `PhysicsWorld` | The physics system: `GetOrCreateContext(world)` | `LoadContent` | `ReleaseContext` in `ClearCore` |

Buffers that are kept and reused: `_entitiesVisible` (capacity 1000, cleared after each draw), `_destroyedChildEntities` (kept and cleared), `_warnedPolicyEntities`, `_observedEntities`. Allocations per frame are listed in [Performance constraints](#performance-constraints).

A copy made by `Entity.Clone()` (`new Entity(this)`) gets a new id, clones the root, the list and the children, copies the policies, the proxy and its stored state, and also copies the `World` and the `Parent` references of the original without adding the copy to that parent's children (D24: `world.AddEntity(child.Clone())` is accepted, the copy becomes a root entity whose `Parent` is not null, its matrices and inherited flags follow that parent, and `Destroy` goes through the parent's world callback; `World.ThrowIfChildEntity` refuses only an entity that is in the `ChildList` of its parent; no caller in the repository adds such a copy to a world list; see [the review](../audits/retrodoc-review-world-and-entities.md), D24). `SpawnEntity<T>` and `EntityReference.Load` call `LoadCopy<Entity>(id).Clone()`: two copies per instantiation, the first thrown away (X1). A component `Clone` keeps its name (`CloneWithName`) and gets a new id.

`World.PlayerControllers` is filled in `CreateLocalPlayerController` and by `AddPlayerController`. `Clear` empties it, and `Load` removes the controllers whose pawn is in the content it replaces.

## Threading

No threading found in `World`, `Entity`, the components, the spatial index or `Framework/Gameplay`. The only synchronization primitive is `Interlocked.Increment` on the static counter of entry tokens (`Entity.s_entryTokenCounter`). The editor and the demos call the world from the game thread. `ElementFactory` copies its caches into locals because an assembly-load event can reset them from another thread (comments in the source).

## Events

| Event | Declared in | Raised by | Subscribers found |
|---|---|---|---|
| `World.EntityAdded`, `EntityRemoved` | `World` | the entry and exit paths, once per entity of a tree | editor panels (`EntitiesPanel`, `WorldViewportPanel`) |
| `World.EntitiesClear`, `EntitiesCleared` | `World` | `ClearEntitiesCore` | editor panels |
| `World.CameraDeactivated` (`internal`) | `World` | `NotifyCameraDeactivated`, from `CameraComponent.OnDisable` | `GameManager` (view rebinding) |
| `Entity.ChildAdded`, `ChildRemoved` | `Entity` | `AddChild`, `RemoveChild` | the world (`SubscribeEntityTree`: `OnEntityChildAdded`, `OnEntityChildRemoved`); the editor |
| `Entity.ComponentAdded`, `ComponentRemoved`, `NameChanged` | `Entity` | `AddComponent`, `RemoveComponent`, root change, name set | editor panels |
| `GameplayEventBus.Publish(IGameplayEvent)` | `Framework/Gameplay/GameplayEventBus.cs` | gameplay code | listeners registered by objectives |
| `IWorldMessageBus` | `Framework/AI/Messaging/` | `SendMessage` | endpoints registered per entity (`RegisterEntity`); named only |

Subscribers outside this system were found by `rg` on the event names (`CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `EntitiesPanel.cs`); the list is not exhaustive. A handler that throws during an entry triggers the rollback of that entry.

## Serialization

Format and keys of `.world`, `.entity` and component nodes are in the engine guide, section [Configuration](../engine/world-and-entities.md#configuration), which is the single place for them. Notes that belong here:

- Readers: `World.Load`, `EntityReference.Load`, `Entity.Load`, `SceneComponent.Load`, `PlayerStartComponent.Load`, `PlayerStartupSettings.Load`, `GameplayModeAsset.Load`. Writers: `EditorEntityJsonSerializer` and `EditorAssetJsonSerializer` (`CasaEngine.EditorServices`).
- `ObjectBase.Load` reads `id` and `name`; after loading an asset, `AssetContentManager` overwrites `Name` with the catalog name and sets `AssetId` and `FileName`.
- The writer picks a component writer by a `switch` on the runtime type of the component (`SaveComponentCore`), falling back to the scene component writer; it also writes `[SerializedProperty]` properties. `ShouldSaveComponent` skips a component whose type has `[Browsable(false)]`.
- Compatibility keys that are read and no longer written: `coordinates`, `initial_coordinates`, `game_mode_asset_id`, `hud_classClass`, `updates_enabled`. The editor writes `root_component` as the string `"null"` for an entity without a root. Reading `updates_enabled` writes one warning per entity that has it, which gives the old value and the setting that keeps it ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)).
- Nothing is written for child entities (D18). A disabled entity is written with `is_enabled: false`, and in its reference when it is placed from an asset ([ADR-0583](../decisions/0583-a-disabled-entity-is-saved-as-disabled.md)). No version number is written in a `.world` or `.entity`. See [the review](../audits/retrodoc-review-world-and-entities.md), D18.
- A `.world` written by the editor does not contain the collision field, obstacle probe, segment triggers, ground regions, solids or execution policy override (not serialized, per the comments on the members).

## Asset pipeline

- Catalog: `AssetCatalog` gives `AssetInfo` (id, name, file name) for each `.world` and `.entity`.
- Load: `AssetContentManager.LoadCopy<T>(id)` calls `LoadNew<T>`, which resolves the path, calls the `AssetLoader<T>` (`File.ReadAllText`, `JsonHelper.ParseObject`, `new T()`, `Load`) and sets `AssetId`, `Name` and `FileName`. Entities and worlds are read as copies that the caller owns (ADR-0037); `Acquire<T>` gives a counted handle on a shared instance, used for the player startup settings and the gameplay mode asset.
- Resolution of the content of a component (models, sprites, materials) is the work of each component, not of this system.

## Errors

- A load failure inside `AssetLoader<T>` is logged with the file name and turned into an `InvalidOperationException` by the manager (`IAssetLoader can't load <path>`). The identifiers and the keys of the world, entity, scene component, entity reference and player startup settings readers are read by name (`JsonHelper.ReadRequired`, `ReadOptional`, `ReadOptionalText`, `ReadOptionalList`, ADR-0500): refused only when nothing can stand for them, else default and a warning. A scene component learns the entity name of its warnings from `Entity.LoadingEntity`, set while the entity reads its components. Other keys still give a null reference or a Newtonsoft exception without the key name (D5). The checks that name the world or the entity and the key are `DemoWorldFlag.Read`, `WorldVirtualResolutionReader` and `is_visible` in `Entity.Load`.
- Script type names that do not resolve: `ScriptTypeResolutionException`, completed with the file name by `World.InternalAddEntities` for an inline entity; tolerated (logged, object created without script) in the editor preview.
- Entry failures: rollback and log (ADR-0251). Exit: `OnDisable` and `OnEndPlay` exceptions are logged and the exit continues (ADR-0257, ADR-0258); `Detach` exceptions are not tolerated except in a rollback, so a `Detach` that throws stops `ClearEntitiesCore` and the steps that follow it in `Clear` (D14).
- Misuse of the hierarchy: `AddChild`, `RemoveChild`, `AddChildComponent` and `RemoveChildComponent` check only the double listing (ADR-0076); a node with two parents, a cycle or a removal of a non-child is accepted, and `RemoveChild` of a non-child still raises `ChildRemoved` (D7).
- `ChildActorComponent` holds an `Actor` that nothing sets: its box is empty (D17). `SpawnEntity<T>(Guid)` casts the clone to `T` (D17).
- The cleanup of the editor panel after a failed open (`EntityAssetEditorPanel.TryLoadAsset` swallows exceptions, a panel stays registered when its tab could not be created) is in the editor guide (D6, D20).

See [the review](../audits/retrodoc-review-world-and-entities.md), D5, D7, D8, D14, D17.

## Extension points

- Spatial index: `new World(Func<World, WorldSpatialServices>)` accepts another `WorldSpatialServices`, built on any `IWorldSpatialIndex3D`; the repository has `FlatWorldSpatialIndex`, which the default services build.
- Runtime systems: `IWorldSystem` (`Update(FrameTime)`, `Clear()`); `CharacterMotionSystem` is the only implementation found. `WorldRuntimeSystems` creates its systems in its constructor; there is no registration call.
- A new component: derive from `EntityComponent` or `SceneComponent`, give it a public parameterless constructor, a `Clone`, and `[SerializedProperty]` properties ([component-persistence.md](../engine/component-persistence.md)); register with a system in `OnEnable`. Override `Draw` and `Update` and call `base` to keep children working.
- Entity policy: implement `IEntityPolicyDefaultsProvider` on a component to set the defaults of its entity, `IConditionalEntityUpdateSource` on a component or the script to request conditional updates, `IEntityExtentSource` to add an extent to the bounds, `IWorldSystemDrivenComponent` to have a system drive the update instead of `Entity.Update`.
- Scripts: `GameplayProxy` for an entity or a world, `GameplayMode` and `GameplayObjective` for rules, `PlayerController` subclasses by name in the player startup settings; all by full name from a registered script assembly (`ElementFactory.RegisterScriptAssembly`).
- Editor writing: add a case to `SaveComponentCore` for a component with type-specific keys, or use `[SerializedProperty]`.

## Performance constraints

Rules of `AGENTS.md` section 9.3 and where this system follows or breaks them:

- `World.Update` creates `var toRemove = new List<Entity>()` each frame (D4).
- The boxes are checked only for the queued entities, with index loops; the queue allocates nothing once it has its size.
- `World.Update` also allocates a list copy in `InternalAddEntities` when the queue is not empty (an entry frame only).
- `EntityPolicyDiagnosticsBuilder` is a struct and does not allocate; `RefreshState`, `SetActiveTree` and the activation loops use index loops and allocate nothing, as the comment of `RefreshState` states.
- A query of the spatial index reads every entity of the world, eight at a time: its cost grows with their number, whatever the view shows. `Move` and `Remove` search nothing.
- `SceneComponent.WorldMatrixWithScale` and its two siblings are recomputed on each read, up the parent chain, with no cache.
- The spatial index allocates only when its arrays grow.
- `ResolveRuntimePolicies` is called for every entity and every active child each frame; it allocates nothing.

See [the review](../audits/retrodoc-review-world-and-entities.md), D4 (D9 is gone with the octree).

## Patterns in use

- State machine: `EntityWorldPhase` and `IsActiveInWorld` on an entity, `IsActiveInWorld` on a component; one function (`RefreshState`, `SetActiveInWorld`) owns each transition.
- Deferred add and remove: `World.AddEntity` queues; removal marks `ToBeRemoved` and the world removes during the next update; destroyed child entities are queued in `_destroyedChildEntities`.
- Composite: `SceneComponent` and its `Children`, with parent-before-children and children-before-parent walks.
- Strategy by interface: `IWorldSpatialIndex3D`, `IEntityPolicyDefaultsProvider`, `IConditionalEntityUpdateSource`, `IEntityExtentSource`.
- Pooling: the places of the spatial index are reused.
- Null object and tolerance scopes: `ScriptTypeResolutionTolerance` opened by `OpenScriptTypeResolutionTolerance`.
- Prototype: `Clone` with copy constructors.

Duplicates listed by the review, stated as facts:

- X1: `LoadCopy<Entity>(id).Clone()` is written in `World.SpawnEntity<T>` (twice), `EntityReference.Load(AssetContentManager)` and `EntityReference.CreateFromAssetInfo`: the copy is cloned and discarded.
- X2: the entry sequence exists in `InternalAddEntities`, `AddEntityReferenceImmediate` and `OnEntityChildAdded`; the exit sequence in the `toRemove` loop of `Update`, `ClearEntitiesCore`, `RemoveEntityImmediate`, `OnEntityChildRemoved` and `RollBackFailedEntry`, with different orders and differences (`ClearEntitiesCore` raises no `EntityRemoved`; the child entry does not index the child, as ADR-0152 states).
- X3: `SegmentTriggerSystem` and `GroundRegionSystem` (character systems, named only) share an event mechanism and a binary search written twice, and `IsFinite(Vector3)` appears in `GroundRegionSystem` and in `SolidRegistry`.
- X4: `EntityPolicySet.DynamicTransformAnimated` and `DynamicGeometryAnimated` hold the same four values (used by `CharacterControllerComponent` and `SkinnedMeshComponent`).
- X5: `Entity._componentsForUpdate` is written together with `_components` and holds the same elements in the same order.
- X6: the walk over the drawable descendants for the bounds, in `TransformComponent` and in `SceneComponent.ExpandByDrawableDescendants`.
- X7: two computations of the world pose in `SceneComponent` that do not give the same result (the matrix against the three numbers of `Scale`, which cannot describe a shear).
- Candidates, not established (C1 to C3): `World.Solids` and `World.MovementObstacleProbe`; `GameplayModeRunner` and the world `GameplayProxy`; the hierarchy panel of the entity asset editor and that of the world editor.

See [the review](../audits/retrodoc-review-world-and-entities.md), X1 to X7 and C1 to C3.

## Related ADRs

- [ADR-0024](../decisions/0024-gameplaymode-v1.md): gameplay mode.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles; worlds and entities are copies.
- [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md): script objects by full name.
- [ADR-0076](../decisions/0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md): an entity lives in a list or under a parent.
- [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md): the world inspector edits the game mode.
- [ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md), [ADR-0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md): world virtual resolution.
- [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md): startup cutscene.
- [ADR-0118](../decisions/0118-serialized-properties-of-game-components.md), [ADR-0119](../decisions/0119-unresolved-components-are-kept.md): component persistence.
- [ADR-0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md): execution policy per world.
- [ADR-0152](../decisions/0152-the-bounds-of-an-entity-include-its-children.md), [ADR-0274](../decisions/0274-the-bounds-of-an-entity-count-the-extent-of-its-walk-mesh.md), [ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md): bounds of an entity.
- [ADR-0248](../decisions/0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) to [ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md): the entry, exit and activation contract.
- [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md): sleep and resume.
- [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md): demo worlds.
