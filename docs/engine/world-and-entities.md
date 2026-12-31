# World, entities and components

> **Status:** Implemented
> **Verified against:** `81ab6c5be`; the named reads of world files against `19c4742bc` + this change; the `components` key against `2c0093922` + this change; the warning of the old `updates_enabled` key against `e0e2d1ec8` + this change (tests); the text of the `updates_enabled` warning against `5d37d7f79` + this change (tests); position and scale under a bone attachment against `551a0447a` + this change (tests); the re-indexing of moved entities against `05d9ed2a9` + this change (tests, editor); entities without finite bounds against `d66ecb7d7` + this change (tests); the flat spatial index against `911b1e7cf` + this change (tests); child entities and visibility against `fa1fa337a` + this change (tests); an entity added twice or to two worlds against `f2d00d581` + this change (tests); the disabled state of an entity against `cc11d9b38` + this change (tests); the modes of a reloaded world against `c9f67b176` + this change (tests); the controllers of a cleared world against `942d3bf26` + this change (tests)
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a game is built from a `World`, its entities and their components: what each one is, how entities and components are placed in a hierarchy, the update and draw policies of an entity, the `.world` and `.entity` keys, the gameplay mode and player start, and the limits of the transform properties.
> **Code:** `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/Entities/EntityPolicies.cs`, `EntityPolicyResolver.cs`, `EntityPolicyState.cs`, `EntityReference.cs`, `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs`, `SceneComponent.cs`, `TransformComponent.cs`, `UnresolvedComponent.cs`, `PlayerStartComponent.cs`, `ChildActorComponent.cs`, `CasaEngine/Core/Math/LocalTransform.cs`, `CasaEngine/Framework/Gameplay/`

No OpenSpec spec describes this system. The rules below come from the code and from the ADR linked in [Links](#links). The defects quoted come from the review [retrodoc-review-world-and-entities.md](../audits/retrodoc-review-world-and-entities.md) (D numbers); each was checked again against the code for this document, and nothing is corrected by it.

Out of scope, only named: the cameras (`CameraComponent` and derived, see [camera-behaviour-components.md](camera-behaviour-components.md)), the physics and collision components (`PhysicsBaseComponent`, `CollisionComponent`, `SolidCylinderComponent`), the character controller and walk meshes (see [character-controller-features.md](character-controller-features.md), [walk-mesh.md](walk-mesh.md)), and the components that draw or play something (models, sprites, tile maps, particles, sound, video). `ArrowComponent` belongs with the models.

## Objective

A game is a `World` that holds entities. An entity has a name, an optional root component that carries its place, a list of other components, child entities and an optional script. The components do the work: draw, collide, move, play a sound. The world updates and draws the entities, keeps them in a spatial index so that only the visible ones are drawn, and runs the systems that need a world (coroutines, cutscenes, character motion, the gameplay mode).

## Concepts

| Term | Type and path | What it is |
|---|---|---|
| World | `World` in `CasaEngine/Framework/Scene/World/World.cs` | The `.world` asset once loaded. Holds the entity list, the physics world, the spatial index, the runtime systems and the gameplay mode. |
| Entity | `Entity` in `CasaEngine/Framework/Scene/Entities/Entity.cs` | A named container: `RootComponent`, `Components`, `Children`, `Parent`, `IsEnabled`, `IsVisible`, a gameplay proxy (script). It has no transform of its own. |
| Entity component | `EntityComponent` in `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs` | Behaviour with no place in the world: inventory, movement logic, attribute management. Has an `Owner`. |
| Scene component | `SceneComponent` in `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` | An entity component with a `LocalTransform`, a bounding box and child scene components. The root component of an entity is a scene component. |
| Transform component | `TransformComponent` in `CasaEngine/Framework/Scene/Entities/Components/TransformComponent.cs` | A scene component with no state and no visual: the root of an entity that only carries a pose. |
| Local transform | `LocalTransform` in `CasaEngine/Core/Math/LocalTransform.cs` | `Position`, `Orientation` (quaternion) and `Scale` relative to the parent, and the matrices built from them. |
| Entity reference | `EntityReference` in `CasaEngine/Framework/Scene/Entities/EntityReference.cs` | One line of the `entity_references` of a `.world`: either a copy of an `.entity` asset with a name and an initial transform, or an inline entity. |

Two trees exist side by side:

- The entity tree: `Entity.Children` and `Entity.Parent`. An entity lives either in the entity list of a world or under a parent entity, never in both ([ADR-0076](../decisions/0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md)): `World.AddEntity` throws for a child entity and `Entity.AddChild` throws for an entity that is in a world list.
- The component tree of an entity: the `RootComponent`, its `Children` and theirs. An entity component that is not a scene component sits in `Entity.Components`, next to the root, with no children.

A scene component added under another one (`SceneComponent.AddChildComponent`) gets the same `Owner` as its parent.

### Local and world values

A scene component stores a local transform (`LocalPosition`, `LocalOrientation`, `LocalScale`, or `LocalTransform`). The world matrices (`WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale`) multiply the local matrix by the matrix of its parent component, or, without one, by that of the root component of the parent entity if the entity has a parent, or of the bone attachment the entity names with `parent_attachment`. A bone attachment also puts its bone between the two ([bone attachments](skinned-mesh-animation.md#bone-attachments)). `Position`, `Orientation`, `Scale`, `Forward` and `Up` are the "world" properties that gameplay code usually reads and writes; their limits are in [Limitations](#limitations).

For a root component of an entity that has no parent entity, the local and the world values are the same.

### Policies of an entity

Four enums in `CasaEngine/Framework/Scene/Entities/EntityPolicies.cs` tell the world how to treat an entity. The values are held by `EntityPolicyState` (`Entity.Policies`) and resolved by `EntityPolicyResolver`.

| Policy | Values | What the world does with it |
|---|---|---|
| `TickPolicy` | `Never`, `Conditional`, `EveryFrame` | Whether `World.Update` calls `Entity.Update`. `Conditional` updates the entity only when an update was requested (`Entity.RequestConditionalUpdate`, cleared after the update) or when one of its components or its proxy answers true (`IConditionalEntityUpdateSource`). |
| `SpatialPolicy` | `StaticIndex`, `DynamicIndex` | A hint: it does not decide anything about the spatial index. The world moves every entity whose bounds change, whatever its value ([ADR-0572](../decisions/0572-an-entity-is-reindexed-when-its-bounds-change-whatever-its-policy.md)). Its value enters the check of suspect combinations, the diagnostics counters and the debug overlay. The editor does not offer to set it. |
| `RenderDynamicPolicy` | `Static`, `MaterialAnimated`, `GeometryAnimated` | Any value other than `Static` makes the world invalidate the views of this world that use the on-demand update mode (`ViewUpdateMode.OnDemand`). |
| `Mobility` | `Static`, `Movable` | No behaviour of its own: it enters the check of suspect combinations, the diagnostics counters (`World.PolicyDiagnostics`) and the debug overlay. |

`Entity.PolicySourceMode` chooses where the values come from:

- `EngineDefault` (the default): the engine computes them from the components. The root component, the components of the list and the scene components under them each set a set of defaults, and the sets are merged (any `Movable` wins, the larger `TickPolicy` and `RenderDynamicPolicy` win, any `DynamicIndex` wins). With no matching component the entity gets `EntityPolicySet.DynamicDefault`: `Movable`, `EveryFrame`, `DynamicIndex`, `Static`.
- `Explicit`: the four values written on the entity are used (`ApplyExplicitPolicies`, or the properties of `Entity.Policies`).

Defaults set by components (`EntityPolicyResolver`, private method `AccumulateDefaults`):

| Component | Defaults |
|---|---|
| `StaticModelComponent`, `PlayerStartComponent` | `StaticDecoration`: `Static`, `Never`, `StaticIndex`, `Static` |
| `AnimatedSpriteComponent`, `TileMapComponent` | `StaticMaterialAnimated`: `Static`, `Conditional`, `StaticIndex`, `MaterialAnimated` |
| `SkinnedMeshComponent` | `DynamicGeometryAnimated`: `Movable`, `EveryFrame`, `DynamicIndex`, `GeometryAnimated` |
| `PhysicsBaseComponent` and derived, `SteeringAgentComponent`, `SteeringPhysicsBridgeComponent`, `StaticSpriteComponent` | `DynamicDefault` |
| Components that implement `IEntityPolicyDefaultsProvider` (`CharacterControllerComponent`, `AudioListenerComponent`, `RenderProjectionComponent`) | what they declare |

The values computed this way are cached. The cache is invalidated when a policy, the root component or the component list changes (`Entity.AddComponent`, `RemoveComponent`, `RootComponent`), but not when a scene component is added to or removed from a component tree that is already there, although the descendants count in the defaults: in `EngineDefault` mode such a change keeps the previous policies. For example, a `SkinnedMeshComponent` added under a `StaticModelComponent` root after the first resolution leaves the entity in `Never` and `StaticIndex` (D23). See [the review](../audits/retrodoc-review-world-and-entities.md), D23.

The consequence for a gameplay author: an entity whose root is a `StaticModelComponent` is, by default, never updated. A script that moves it has nothing to declare: its new place is in the spatial index after the next update of the world.

A legacy key, `updates_enabled`, is still read: it replaces the `TickPolicy` of the resolved set by `EveryFrame` or `Never`. `Entity.UpdatesEnabled` is `[Obsolete]`. An entity that has it writes one warning at load, with the old value. The editor drops the key at the next save and in the Play copy: to keep the value, set **Policy Source** to `Explicit` and **Tick Policy** to `Never` (for `false`) or `EveryFrame` (for `true`). `Explicit` also puts in force the stored Mobility, Spatial Policy (which only counts in the diagnostics) and Render Policy of the entity instead of the engine defaults of its components. In the editor the old value keeps winning until the world is saved and loaded again ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)).

The world logs a warning once per entity for three suspect combinations (`EntityPolicyResolver.GetSuspectCombinationReason`): `Static` mobility with `DynamicIndex`, `Never` tick with `DynamicIndex`, `Never` tick with `GeometryAnimated`.

### Enabled, visible, active

- `Entity.IsEnabled` and `Entity.IsVisible` are flags of one entity. `IsEnabledInHierarchy` and `IsVisibleInHierarchy` also take the parent entities into account.
- `Entity.IsActiveInWorld` is true while the entity has finished entering a world, is not leaving it, is enabled in its hierarchy and its world is not asleep (`World.IsAsleep`). Only an active entity is updated and drawn. An invisible entity is active but not drawn.
- The same state applies to each component (`EntityComponent.IsActiveInWorld`), with `OnEnable` and `OnDisable` as the paired callbacks. The callbacks, their order and the failure rules are in [entity-component-lifecycle.md](entity-component-lifecycle.md).

### Gameplay mode and player start

- A `GameplayMode` (`CasaEngine/Framework/Gameplay/GameplayMode.cs`) holds the rules of a world: result, pause, restart, objectives. `GameplayModeRunner` (`World.GameplayModeRunner`) runs the active mode and is updated first by `World.Update`. A mode starts from code with `World.SetGameplayMode(mode)`, or at `BeginPlay` from the `gameplay_mode_asset_id` of the world. `World.GameplayEvents` is the `GameplayEventBus` that objectives listen to. Types, phases and objectives are in [gameplay-mode.md](gameplay-mode.md).
- The player startup settings (`PlayerStartupSettings`, a `.gameMode` asset named by `player_startup_settings_asset_id`) hold the default pawn asset, the player controller class and the HUD class. They are separate from the gameplay mode.
- `PlayerStartComponent` (`CasaEngine/Framework/Scene/Entities/Components/PlayerStartComponent.cs`, displayed as "Player Start") is a scene component that marks where a player begins. Its `PlayerIndex` is saved as `player_index`. It draws nothing and, as an engine default, makes the entity static (`StaticDecoration`). When the execution policy runs player controllers and the settings name a default pawn, `World.LoadContent` spawns one pawn per distinct player index found on the entities of the world (index `One` when there is none), creates a `PlayerController`, possesses the pawn, and copies the local transform of the matching start to the root of the pawn. Possession, local multi-player and their limits are in [gameplay-possession.md](gameplay-possession.md).

## Features

- A `World` that loads from a `.world`, enters its entities, updates and draws them, and clears them ([Visible lifecycle](#visible-lifecycle)).
- Entities made of a root component, a component list, child entities and a script (`GameplayProxy`, named only here).
- Scene components with a local transform and a tree of children; clone of an entity and of its components (`Entity.Clone`, `EntityComponent.Clone`).
- Entity policies for update and spatial indexing, with engine defaults per component.
- Spatial index: `World.QueryEntities(BoundingBox, List<Entity>, filter)` returns the root entities whose box meets a box. The same index is queried with the camera frustum at draw time.
- Spawn from an asset at run time: `World.SpawnEntity<T>(Guid)` and `SpawnEntity<T>(string)`.
- Removal: `Entity.Destroy()` or `World.RemoveEntity(entity)`; the world takes the entity out at its next update.
- Begin and end of play for entities and the world, startup cutscene, execution policy per world (see [world-execution-policy.md](world-execution-policy.md)).
- A gameplay mode with a result, a pause, objectives and an event bus; the player startup settings, `PlayerStartComponent`, and the possession of an entity by a controller (see [Gameplay mode and player start](#gameplay-mode-and-player-start)).
- Component data saved as keys (`type`, `local_transform`, `children_component`) and as `[SerializedProperty]` properties (see [component-persistence.md](component-persistence.md)); an unknown component type is kept as `UnresolvedComponent`.
- World and entity sleep: `World.Sleep()` and `World.Wake()` (see [entity-component-lifecycle.md](entity-component-lifecycle.md)).

## Prerequisites

- A loaded asset catalog (`AssetCatalog`) for `.world` and `.entity` assets; `World.LoadContent(CasaEngineGame)` is called by the game manager, with `GameManager.UpdateWorld` (`CasaEngine/Framework/Application/GameManager.cs`).
- Component types are found by their simple class name, case-insensitively, in the loaded assemblies and the registered script assemblies (`ElementFactory.FindTypeByName`, private). The `type` key of a component node holds that name. Script objects (gameplay proxy, player controller, gameplay mode) are found by exact full name in the script assemblies only ([ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)).
- A world needs a camera to be seen; the demos add one as an entity (`CasaEngine.Demos/Demos/HelloWorldDemo.cs`, `CreateCamera`).

## Configuration

### `.world`

Read by `World.Load`; written by `EditorEntityJsonSerializer.SaveWorld` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`).

| Key | Type | Notes |
|---|---|---|
| `id`, `name` | Guid, string | `ObjectBase.Load`. |
| `entity_references` | array | Absent: no entity, with a warning; another shape than a list is refused. Each item: `asset_id`; when it is the empty Guid, an inline `entity` object; otherwise `name` and `initial_local_transform` (the older key `initial_coordinates` is also read). |
| `script_class_name` | string or null | Full name of the world script class; null: none. Absent: none, with a warning. |
| `script` | object | Optional. State of the world script: the script receives a copy, and the editor keeps the keys it does not write ([scripts](scripting-and-coroutines.md#what-the-editor-saves-of-the-state)). |
| `space_policy` | string | Optional. Name of the simulation space policy; empty means the project default. |
| `character_motion_fixed_step` | float | Optional. Written only when positive; negative values are clamped to 0. |
| `player_startup_settings_asset_id` | Guid | Optional. The `.gameMode` asset. The older key `game_mode_asset_id` is also read; the new key wins when both exist. The editor writes only the new one. |
| `gameplay_mode_asset_id` | Guid | Optional. The `.gameplayMode` asset started at `BeginPlay`. |
| `startup_cutscene_asset_id` | Guid | Optional. Written only when set. Absent means none, also on a reload ([ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md)). |
| `demo_world` | bool | Optional. Written only when true. Any other value fails at load, naming the world ([ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md)). |
| `environment` | object | Optional. Environment settings (named only). |
| `virtual_resolution` | object | Optional. `width`, `height`, `mode`; or `{ "mode": "Window" }` ([ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md), [ADR-0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md)). |

Smallest world, as shipped in `Projects/EmptyProject/DefaultWorld.world`:

```json
{
  "id": "0b0811b7-6891-4492-a69c-3c0019a8ad54",
  "name": "DefaultWorld",
  "entity_references": [],
  "script_class_name": null,
  "game_mode_asset_id": "00000000-0000-0000-0000-000000000000"
}
```

The collision field, the obstacle probe, the segment triggers, the ground regions and the solids of a world are not serialized: they come from code or from components (`World` documents each).

### `.entity` (and the inline `entity` of a world)

Read by `Entity.Load`; written by `EditorEntityJsonSerializer.SaveEntity`.

| Key | Type | Notes |
|---|---|---|
| `id`, `name` | Guid, string | |
| `policy_source`, `mobility`, `tick_policy`, `spatial_policy`, `render_dynamic_policy` | enum names | Optional on load, case-insensitive. Always written. |
| `updates_enabled` | bool | Legacy, read only (see [Policies of an entity](#policies-of-an-entity)). |
| `is_visible` | bool | Optional; written only when false. A value that is not a boolean throws `InvalidDataException` naming the entity. |
| `is_enabled` | bool | Optional; written only when false, with the same error. For an entity placed from an asset, the key is in its reference of `entity_references`, which decides: without it the instance is enabled ([ADR-0583](../decisions/0583-a-disabled-entity-is-saved-as-disabled.md)). |
| `script_class_name`, `script` | string, object | Absent `script_class_name`: no script, with a warning. |
| `root_component` | object or the string `"null"` | The editor writes the string `"null"` for no root. Absent: no root, with a warning. |
| `components` | array | The components of the list. Absent or null: none, with a warning. Another shape is refused, naming the entity. |

No code reads or writes a `flow_graph` key, which older files such as `Projects/SampleProject/Entities/Box.entity` still contain; the editor does not write it back. Saving an entity removes the key from the file (D21). See [the review](../audits/retrodoc-review-world-and-entities.md), D21.

### Component node

| Key | Notes |
|---|---|
| `id`, `name`, `type` | `type` is the simple class name. |
| `local_transform` | `position`, `scale` (`x`, `y`, `z`) and `rotation` (`x`, `y`, `z`, `w`). The older key `coordinates` is read first when present. The editor writes `local_transform`. |
| `children_component` | Array of component nodes (scene components only). |

Properties marked `[SerializedProperty]` and the type-specific keys follow ([component-persistence.md](component-persistence.md)). Samples: `Projects/SampleProject/Entities/Box.entity` (a model root with a collision child), `Projects/RPGDemo/DefaultWorld.world` (inline entities, a player start).

## Required components

- The root component carries the place of the entity. An entity with no `RootComponent` can be updated but is not drawn by the world, whatever its list holds (`World.Draw` skips it).
- A root that only marks a place can be a `TransformComponent`; the comment of that class gives the case of a gameplay world whose root carries a logical pose while a child carries the visuals.
- `PlayerStartComponent`: see [Gameplay mode and player start](#gameplay-mode-and-player-start).
- `UnresolvedComponent` stands for a node whose `type` no assembly declares. It keeps its transform, keeps its children in the stored node and is written back unchanged ([component-persistence.md](component-persistence.md), [ADR-0119](../decisions/0119-unresolved-components-are-kept.md)).
- `ChildActorComponent` exists but cannot hold an entity (see [Limitations](#limitations)); do not use it.
- A component that is not a `SceneComponent` goes in `Entity.Components`. A scene component put there is updated but not drawn unless it is a `PrimitiveComponent` (D10).

## Visible lifecycle

1. Creation. A world loads from its asset: `GameManager` clears the previous world, loads a copy of the `.world`, calls `World.LoadContent(game)` (physics context, player startup settings, entities of `entity_references`, player controllers, world script), builds the views, then `World.BeginPlay()`. `WorldLoaded` is raised after that.
2. Entry. `World.AddEntity(entity)` only queues the entity. The entity enters when the world drains its queue: during `LoadContent`, and at the start of each `World.Update`. After `AddEntity`, the entity is not yet in `World.Entities`. An entity is listed once: adding again to the same world an entity it lists or has queued does nothing but log a warning, and adding it to a world while another one still lists it throws ([ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)). A world removes an entity during its next update: a world that is asleep or replaced keeps its entities until it is cleared.
3. Update. Each frame `GameManager.UpdateWorld` calls `World.Update(FrameTime)`: gameplay mode, queue of new entities, coroutines, cutscene clocks and character motion, then each active entity according to its `TickPolicy`, then the removals, then the world script.
4. Draw. For each view, `World.Draw` queries the spatial index with the view frustum and draws the active, visible root entities that have a root component; child entities are drawn by their parent. The order inside an entity is: root component tree, the primitive components of the list, child entities, the entity script.
5. Removal. `Entity.Destroy()` stops the entity's coroutines, ends its play, disables and hides it. The world takes it out during its next update (a child entity: when it is removed from its parent) and detaches its components.
6. Clear. `World.Clear()` ends the play, stops the gameplay mode and the runtime systems, empties the entity list and releases the physics context.

The cascade of callbacks (`OnEnable`, `OnBeginPlay`, `OnDisable`, `Detach`), the order for parents and children, and the rules when a callback throws are in [entity-component-lifecycle.md](entity-component-lifecycle.md). The internal order is in the [architecture document](../architecture/world-and-entities.md#update-and-render-order).

## C# usage

The namespaces are `CasaEngine.Framework.Scene.World` (`World`), `CasaEngine.Framework.Scene.Entities` (`Entity`, the policy enums) and `CasaEngine.Framework.Scene.Entities.Components` (components).

Create an entity with a root component and add it to the world, from `CasaEngine.Demos/Demos/HelloWorldDemo.cs` (`Initialize`):

```csharp
var cubeEntity = new Entity { Name = "cube" };
_cube = new StaticModelComponent { StaticModel = cubeModel };
cubeEntity.RootComponent = _cube;
_cube.Position = new Vector3(0f, 1f, 0f);
_cube.Scale = new Vector3(2f);

world.AddEntity(cubeEntity);
```

Move it every frame, from `CasaEngine.Demos/Demos/MovingAnEntityDemo.cs` (`Update`): read the position, add `direction * speed * elapsedSeconds`, write it back.

```csharp
Vector3 position = _cube.Position + direction * speed * elapsedSeconds;
// ... clamp ...
_cube.Position = position;
_cube.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, System.MathF.Atan2(-direction.X, -direction.Z));
```

In that demo the root of the entity is a `StaticModelComponent` and the file declares no policy: the entity is not updated, and writing its position is enough for the spatial index to follow it.

Spawn an entity from an asset and place it before it enters, from `Projects/CasaEngine.RPGDemo/Scripts/ScriptEnemySpawner.cs` (`OnBeginPlay`):

```csharp
var spawnEntity = world.SpawnEntity<Entity>(Guid.Parse("afd86c38-7a42-40e6-92b8-58b0d2def9d7"));

spawnEntity.RootComponent.LocalTransform.Position = Owner.RootComponent.Position;
spawnEntity.RootComponent.LocalTransform.Orientation = Owner.RootComponent.Orientation;
```

Build a hierarchy of components. This follows `CasaEngine.Tests/Application/ComponentEntryOnceTests.cs` (`SceneChildAddedOnAnEntityOfTheWorld_IsInitializedAndEnteredOnce_AndItsChildToo`), where `root`, `child` and `grandChild` are scene components:

```csharp
child.AddChildComponent(grandChild);
root.AddChildComponent(child);
```

A child component added to a component whose entity is already initialized is initialized, and entered with the world, by the call itself ([ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md)).

Build a hierarchy of entities: create the child without adding it to a world, then `parent.AddChild(child)`; the world enters a child added to one of its entities. See `CasaEngine.Tests/Application/ComponentVisibilityNotificationTests.cs` (`TheCachesFollowAddChildAndRemoveChild_OutsideAndInsideAWorld`) for the calls, and the comment in `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayer.cs` (`OnBeginPlay`) for the rule.

Find a component: `entity.GetComponent<T>()` returns the first match in the root tree (depth first), then in the list; `GetRequiredComponent<T>()` throws `InvalidOperationException` when none is found.

Remove: `entity.Destroy()` (or `world.RemoveEntity(entity)`, which calls it). The entity is gone after the next `World.Update`.

## Verified examples

- The four demo excerpts above come from files of `CasaEngine.Demos` and `Projects/CasaEngine.RPGDemo`, which are part of `CasaEngine.MonoGame.sln` and were compiled by the build of that solution (see Verification below). They were not run for this document.
- The hierarchy snippets come from tests that were run (see below).
- Tests run: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build` with a filter on the namespaces `CasaEngine.Tests.Scene` and `CasaEngine.Tests.Gameplay` plus the classes `ComponentActivityLifecycleTests`, `PlayBeginEndPairingTests`, `InactiveComponentUpdateDrawTests`, `EntityComponentLifecycleApiTests`, `GameManagerResumeWorldTests`, `ComponentVisibilityNotificationTests`, `ExitToleratesThrowingOnDisableTests`, `ComponentEntryOnceTests` and `EntityLeavesWorldDetachTests`: 973 passed, 0 failed.
- The world values under rotated and scaled parents are tested in `CasaEngine.Tests/Scene/SceneComponentWorldPoseTests.cs` and `CasaEngine.Tests/Physics/ScaledParentCollisionTests.cs`.

## Editor integration

- The world is edited in `WorldViewportPanel`, `EntitiesPanel` and `EntityDetailsPanel` (`CasaEngine.Editor/Controls/`); an `.entity` asset opens in its own panel (`EntityAssetEditorPanel`, `EntityAssetHierarchyPanel` in `CasaEngine.Editor/Controls/`), opened by `GameEditor.TryOpenEntityAsset`.
- The editor writes the files with `EditorEntityJsonSerializer` in `CasaEngine.EditorServices`; the runtime never writes assets.
- The remote-control commands `entity_asset.create`, `entity_asset.get`, `entity_asset.set_property`, `entity_asset.add_component`, `entity_asset.remove_component` and `entity_asset.save` act on an entity asset (`CasaEngine.Editor/Remote/EditorRemoteEntityAssetCommands.cs`).
- The labels, panels and steps are in the editor guide [world-and-entities-editor.md](../editor/world-and-entities-editor.md).

## Constraints

- The world, its entities and their components are used from the game thread. No threading code was found in `World`, `Entity` or `SceneComponent` (see the [architecture document](../architecture/world-and-entities.md#threading)).
- Units and axes are those of the transform you write; the engine fixes none for a world (`TransformComponent` quotes one convention: X east, Y depth, Z elevation, for a top-down simulation space).
- An entity lives either in a world list or under a parent, never both (ADR-0076, enforced by an exception).
- Policies are read each frame, not at entry: changing them takes effect at the next update.
- The world follows a change of bounds through the mark of the component (`IsBoundingBoxDirty`, set by the transform and by `MarkBoundingBoxDirty`). A component whose box changes without a mark keeps its old box in the index.
- An entity whose bounds are not finite (a position, scale or size that is `NaN` or infinite) is kept out of the spatial index and drawn in every view until its bounds are finite again. A warning names it once, and `World.QueryEntities` does not return it ([ADR-0573](../decisions/0573-an-entity-without-finite-bounds-is-kept-out-of-the-index-and-drawn-in-every-view.md)).
- Script classes are named by full name, exact case; component classes by simple name. Two types with the same simple name in the loaded assemblies are not told apart: the first found wins (`BuildTypeCache` groups every type, not only the components). When the winner is not a component, the node becomes an `UnresolvedComponent`. See [the assets review](../audits/retrodoc-review-assets.md), D4.
- A component must tolerate `InitializeWithWorld` being called again ([ADR-0250](../decisions/0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md)); it registers with a system in `OnEnable` and withdraws in `OnDisable`.
- `World.ExecutionPolicyOverride` can be set only before `LoadContent` ([world-execution-policy.md](world-execution-policy.md)).
- A child entity is not in the spatial index and is drawn by its parent. It is drawn when the box the index stores for the root entity meets the frustum. That box covers the root entity and its child entities at any depth ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)); a child that draws nothing and has no extent is not counted. `Entity.GetBoundingBox` is narrower: it covers the root component, the components of the list and their descendants that draw, never the child entities ([ADR-0152](../decisions/0152-the-bounds-of-an-entity-include-its-children.md)).

## Limitations

- **Transform properties.** `Position`, `Orientation`, `Forward` and `Up` compose like the matrices: `Position` is where the component is drawn, the scale of the parents included, and a write changes nothing when the matrix of the parent has a determinant under 1e-12 in absolute value (a zero scale, or a very small one). `Scale` is the size the component is drawn with: per axis, the local scale times the stretch of that axis by the parents, with the sign of the product of the parent scales on the axis of the same name, and writing it reads back. The sign does not change when a component turns; under a turned child of a mirror, the axis that carries the minus is not always the one that looks flipped. An axis the parents crush to nothing is not written. A child turned under a parent with a non-uniform scale can have its axes sheared, so three numbers do not describe the whole shape; the matrix does. Under a bone attachment the bone counts in all of them, for its size and not for its sign in `Scale`, and an attachment that takes its scale or its rotation in world space cuts the parents above it out ([ADR-0547](../decisions/0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md)). The physics bodies are where the component is drawn but keep the size set on their own component, and a sound under a scaled parent is heard at the unscaled place ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- **Physics writing a transform.** `PhysicsBaseComponent.Update` turns and moves the parent component of a dynamic body so that the body's component is where the body is, under any parent entity ([ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md)).
- **Drawing children.** `Entity.Draw` draws the root component, whose `SceneComponent.Draw` goes down into the children, and among the components of the list only `PrimitiveComponent`. A `Draw` override that does not call `base.Draw` hides its whole subtree, without an error; `Update` has the same rule. A scene component that is not a primitive and sits in the list is never drawn. See [the review](../audits/retrodoc-review-world-and-entities.md), D10, and [the sprites review](../audits/retrodoc-review-sprites.md), D26.
- **Child entity visibility.** A root entity and its child entities are culled together, by one box. A child in view draws the whole tree, and a group spread across a level is drawn from most places ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)).
- **Policy cache.** Adding or removing a scene component under a component already in the entity does not invalidate the cached policies (D23); see [Policies of an entity](#policies-of-an-entity). See [the review](../audits/retrodoc-review-world-and-entities.md), D23.
- **Hierarchy calls.** `Entity.AddChild`, `RemoveChild`, `SceneComponent.AddChildComponent` and `RemoveChildComponent` do not refuse a cycle, a node that already has another parent, or the removal of a node that is not a child; `RemoveChild` raises `ChildRemoved` even then, and the world takes the entity out. `SceneComponent.Parent` and `Children` are public and can be edited without `Attach`. See [the review](../audits/retrodoc-review-world-and-entities.md), D7.
- **Component lookup.** `GetComponent<T>` searches the root tree and then the list, but not the children of a scene component of the list (D11). See [the review](../audits/retrodoc-review-world-and-entities.md).
- **Saved data.** A missing `id`, `asset_id` or inline `entity` refuses the file with the key and the object; `entity_references`, `script_class_name`, `root_component`, `components`, `local_transform`, `children_component`, an entity reference's `name` and `initial_local_transform`, and the player startup settings keys take their default with a warning that names the key and the object (ADR-0500). Other keys, such as the `type` of the loaders, are read as before, and `player_index` is cast without a range check (D5). See [the review](../audits/retrodoc-review-world-and-entities.md).
- **Reload of a world.** `World.Load` empties the player startup settings id and the gameplay mode id that the new document does not write, but keeps the fixed step of the character motion of the previous one when the new document has no `character_motion_fixed_step`, because that absence keeps a value set by code ([ADR-0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md)). See [the review](../audits/retrodoc-review-world-and-entities.md).
- **Player controllers.** `World.Clear` removes the player controllers, and a `World.Load` over a loaded world removes those whose pawn is in the replaced content.
- **Leaving.** A `Detach` that throws stops `World.Clear` before the entity list, the solids, the spatial index and the bus are emptied, and before the physics context is released (D14). See [the review](../audits/retrodoc-review-world-and-entities.md).
- **Dead or partial code.** `ChildActorComponent` has no way to receive an entity: its private `Actor` is written only by the copy constructor, so it is always null and its box is empty. `SpawnEntity<T>(Guid)` casts the result of `Entity.Clone()` to `T`, which fails for any subclass of `Entity` that does not override `Clone`; `SpawnEntity<T>(string)` ignores `T` and returns `Entity` (D17). See [the review](../audits/retrodoc-review-world-and-entities.md).
- **Gameplay mode.** `GameplayModeRunner.Restart` does not reset the objectives, so the next update can end in success at once; a mode ended by `GameplayResult.Cancelled` is not stopped, and an objective mode keeps its listeners on the bus (D15). `PlayerStartupSettings.AIControllerClass` defaults to the short name `AIController`, and the runtime reads neither `AIControllerClass` nor `HUDClass` (D16). See [the review](../audits/retrodoc-review-world-and-entities.md) and [gameplay-mode.md](gameplay-mode.md).
- **Not verified.** The editor flows in the editor guide were not replayed for this document.

## Performance

- `World.Update` allocates every frame: a `List<Entity>` for the removals (D4). See [the review](../audits/retrodoc-review-world-and-entities.md). `AGENTS.md` section 9.3 forbids these in hot paths.
- `SceneComponent.WorldMatrixWithScale` is not cached: each read multiplies the local matrices up the parent chain, and `SceneComponent.Update` reads it once per frame, and a second time when the matrix changed. Keep component trees shallow when many entities move.
- `TickPolicy` is the lever that the user controls: `TickPolicy.Never` removes an entity from the update. An entity that does not move is not visited by the spatial index upkeep, whatever its policies; a moved one is moved in the index once per update.
- The spatial index is a flat array of boxes ([ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)): a search reads every entity of the world, and moving one searches nothing.
- `World.DisplaySpacePartitioning` draws the box the spatial index keeps for each entity; it is a debug option.
- `Entity.GetComponent<T>` walks the trees; keep the result in a field instead of calling it each frame.
- `World.QueryEntities` fills a list you give it: reuse the list.

## Common errors

- `InvalidOperationException` from `World.AddEntity(entity)`: the entity is a child of another entity (message names both and says to call `RemoveChild` first).
- `InvalidOperationException` from `World.AddEntity(entity)`: the entity is still in the entity list of another world (message names both). Remove it there and let that world update, or clear that world, before adding it.
- A warning "is already in the entity list of world": the same entity was added twice to one world, for example `SpawnEntity`, which adds, followed by `AddEntity`. The second addition is ignored.
- `InvalidOperationException` from `Entity.AddChild(child)`: the child is already in the entity list of a world, or was queued with `World.AddEntity` or `SpawnEntity` (message says to create the child without adding it to a world).
- `InvalidOperationException` from `entity.StartCoroutine(...)` on an entity with no world, and from `GetRequiredComponent<T>()` when the component is missing.
- `InvalidOperationException` from setting `World.ExecutionPolicyOverride` after `LoadContent`.
- `ScriptTypeResolutionException` when a script class name is empty, not found, ambiguous or not of the right base type; in the editor preview it is logged and the object is created without its script.
- `InvalidDataException` when `is_visible` or `is_enabled` is not a boolean; `InvalidOperationException` when `demo_world` is not a boolean.
- An unknown component `type` is not an error: it is logged (`Unknown component type ...`) and the node becomes an `UnresolvedComponent`.
- A `.world` or `.entity` file that fails to load: `AssetLoader<T>.LoadAsset` logs `Can't load asset <path>` with the original exception and returns null, then `AssetContentManager` throws `InvalidOperationException` (`IAssetLoader can't load <path>`). A missing identifier names its key and its object; some other missing keys still give a null reference or a Newtonsoft exception that does not name the key (D5).
- A `SpawnEntity` result is not in `World.Entities` until the next update.

## Links

- Architecture: [world-and-entities.md](../architecture/world-and-entities.md) (internal order, ownership, spatial index, serialization).
- Editor guide: [world-and-entities-editor.md](../editor/world-and-entities-editor.md).
- Tutorial: [first-scene-in-code.md](../tutorials/first-scene-in-code.md).
- Pages of the system: [entity-component-lifecycle.md](entity-component-lifecycle.md), [world-execution-policy.md](world-execution-policy.md), [component-persistence.md](component-persistence.md), [gameplay-mode.md](gameplay-mode.md) and its [design notes](gameplay-mode-design-notes.md), [gameplay-possession.md](gameplay-possession.md).
- Neighbouring systems: [camera-behaviour-components.md](camera-behaviour-components.md), [character-controller-features.md](character-controller-features.md), [walk-mesh.md](walk-mesh.md), [ground-regions.md](ground-regions.md), [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md), [sprites.md](sprites.md), [demos-main-menu.md](demos-main-menu.md).
- Review: [retrodoc-review-world-and-entities.md](../audits/retrodoc-review-world-and-entities.md), [retrodoc-review-sprites.md](../audits/retrodoc-review-sprites.md) (D26, D34).
- ADR: [0024](../decisions/0024-gameplaymode-v1.md) (gameplay mode), [0037](../decisions/0037-counted-handles-replace-load-and-categories.md) (asset handles), [0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md), [0076](../decisions/0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md), [0118](../decisions/0118-serialized-properties-of-game-components.md), [0119](../decisions/0119-unresolved-components-are-kept.md), [0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md), [0152](../decisions/0152-the-bounds-of-an-entity-include-its-children.md), [0248](../decisions/0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) to [0260](../decisions/0260-a-view-keeps-an-active-camera.md) (life cycle), [0274](../decisions/0274-the-bounds-of-an-entity-count-the-extent-of-its-walk-mesh.md), [0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md), [0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md) (child entities and visibility).
