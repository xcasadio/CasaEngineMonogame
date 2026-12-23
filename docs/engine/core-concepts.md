# Core concepts

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, build, tests
> **Summary:** The words of the engine for someone who makes a game with it: project, world, entity, component, asset, and the update and draw loop. Each concept says what it is, which type carries it, how it is born and dies, where it is registered, and which guide details it.
> **Code:** `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine/Framework/Application/GameManager.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`, `CasaEngine/Framework/Assets/AssetCatalog.cs`, `CasaEngine/Framework/Assets/AssetContentManager.cs`, `CasaEngine/Framework/Assets/AssetHandle.cs`, `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs`

This page is the entry point to the engine guides. It summarises; each fact is detailed in one guide, which the page links. Nothing here is a reference of every type.

## Objective

A game made with CasaEngine is a MonoGame `Game` (`CasaEngineGame`) that reads a project, loads one world at a time, and runs that world every frame. The world holds entities; an entity holds components; components read assets and do the work. Read this page first, then follow the links of [Where to go next](#where-to-go-next).

## The concepts at a glance

| Concept | Type that carries it | Born | Dies | Registered in |
|---|---|---|---|---|
| Project | `ProjectSettings` and the catalog `AssetCatalog` | `ProjectSettingsHelper.Load`, called by `CasaEngineGame.Initialize` | Replaced by the next `Load`; lives for the process | `RuntimeContext.ProjectSettings` (the static `GameSettings.ProjectSettings` by default), static `AssetCatalog` |
| World | `World` | `new World()`, or `AssetContentManager.LoadCopy<World>` from a `.world` | `World.Clear()` | `GameManager.CurrentWorld` |
| Entity | `Entity` | `new Entity()`, a `.world` reference, or `World.SpawnEntity` | `Entity.Destroy()`, then the next `World.Update` takes it out | `World.Entities` (after the world enters it) or `Entity.Children` |
| Component | `EntityComponent`, `SceneComponent` | `new` and `Entity.RootComponent` or `Entity.AddComponent`, or the `components` of a `.entity` | Removed with its entity, replaced as the root, `Entity.RemoveComponent` or `SceneComponent.RemoveChildComponent` | `Entity.RootComponent`, `Entity.Components`, `SceneComponent.Children` |
| Asset | `AssetInfo` entry, loaded object, `AssetHandle<T>` | `AssetContentManager.Acquire<T>(id)` | Freed by `CollectUnreferenced` when nobody holds it | `AssetCatalog` (by id, name, file name), `AssetContentManager` cache (by id) |
| Frame | `CasaEngineGame.Update` and `Draw` | Each MonoGame frame | Game close | MonoGame calls the two overrides |

## Project

**What it is.** A folder of asset files with a JSON project file and, next to it, the catalog `AssetInfos.json`. The project file names the window title, the first world, the first screen and the gameplay DLL (`ProjectSettings`, `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`).

**How it is born.** `CasaEngineGame.Initialize` calls `ProjectSettingsHelper.Load(projectFileName, RuntimeContext)`. That call parses the file into the settings, sets `EngineEnvironment.ProjectPath` to the folder of the file, loads the gameplay DLL when `GameplayDllName` is set, then loads the catalog `AssetInfos.json` from the same folder (`AssetCatalog.Load`); a missing catalog file is skipped without a message.

**Where it lives.** The settings are on the `EngineRuntimeContext` of the game; without an injected context, the static `GameSettings.ProjectSettings`. The catalog is the static `AssetCatalog`.

**How it ends.** Nothing closes it: the next `Load` writes the settings into the same instance, and `AssetCatalog.Load` empties the catalog first. Two cases keep the previous project: an optional key absent from the project file (for example `AllowUserResizing`, `IsFixedTimeStep`, `IsMouseVisible`, `ExternalToolsDirectory`, and the debug window keys) keeps its previous value, and a project folder without `AssetInfos.json` leaves the previous catalog in place (review defect D26 of [the review](../audits/retrodoc-review-application-and-game-loop.md)). Only a program that loads a second project, such as the editor, sees this.

Guide: [application-and-game-loop.md](application-and-game-loop.md) (every key of the project file, the project folder, the gameplay DLL and its plugin).

## World

**What it is.** The `.world` asset once loaded: the entity list, the physics context, the spatial index used to draw only what a camera sees, the runtime systems (coroutines, cutscenes) and the gameplay mode (`World`, `CasaEngine/Framework/Scene/World/World.cs`). The game has one current world at a time.

**How it is born.** Two ways. By name: `GameManager.SetWorldToLoad("Level.world")` asks for it, and the next `GameManager.UpdateWorld` loads a copy of the asset (`AssetContentManager.LoadCopy<World>`). By instance: `new World()` handed to `GameManager.SetWorldToLoad(World)`. In both cases `UpdateWorld` then calls `World.LoadContent(game)`, builds the views, calls `World.BeginPlay()` and raises `WorldLoaded`. The first world is the project's `FirstWorldLoaded`, requested by `GameManager.EndLoadContent`.

**How it dies.** `World.Clear()`. The rule depends on how the current world is replaced. A request by name (`SetWorldToLoad(string)`) makes the manager clear the current world, whatever way that world was installed. A current world replaced by another `World` instance, by a resume or by a restore is yours to clear. The engine also clears the current world when the game closes.

**Where it is registered.** `GameManager.CurrentWorld`. Each `RenderView` of the `ViewManager` also names the world it shows.

Guides: [application-and-game-loop.md](application-and-game-loop.md) (loading, replacing, sleeping and resuming a world), [world-and-entities.md](world-and-entities.md) (the world itself), [world-execution-policy.md](world-execution-policy.md) (what a world runs).

Known limit: asking for a world by name and then by instance mishandles the pending request (review defect D1), and `SetWorldToLoad(World)` changes `CurrentWorld` during the call (D2); see [the review](../audits/retrodoc-review-application-and-game-loop.md).

## Entity

**What it is.** A named container with an optional root component that carries its place, a list of other components, child entities and an optional script (`Entity`, `CasaEngine/Framework/Scene/Entities/Entity.cs`). An entity has no transform of its own: the root component has it. Everything in a scene is an entity, including the camera and the lights.

**How it is born.** `new Entity { Name = "cube" }`, a reference of a `.world` (`entity_references`, resolved by `World.LoadContent`), or `World.SpawnEntity<T>(id)`. `World.AddEntity(entity)` only queues it; the entity enters the world, is initialised and gets indexed when the world drains its queue, during `LoadContent` and at the start of each `World.Update`. An entity lives either in the entity list of a world or under a parent entity, never in both ([ADR-0076](../decisions/0076-an-entity-lives-in-a-world-list-or-under-a-parent-never-both.md)).

**How it dies.** `Entity.Destroy()` (or `World.RemoveEntity`) ends its play, disables and hides it and marks it for removal; the world takes it out during its next `Update`.

**Where it is registered.** `World.Entities` for a root entity, `Entity.Children` under a parent. A world also holds a spatial index of the root entities, which `World.Draw` queries with the camera frustum.

Guides: [world-and-entities.md](world-and-entities.md) (hierarchy, policies, `.world` and `.entity` keys), [entity-component-lifecycle.md](entity-component-lifecycle.md) (entry, activation, exit).

Known limit: a saved entity loses its child entities and its enabled flag (review defect D18 of [the review](../audits/retrodoc-review-world-and-entities.md)).

## Component

**What it is.** The unit of behaviour of an entity. Two base classes:

- `EntityComponent` (`CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs`): behaviour with no place in the world, with an `Owner` (the entity) and an `IsActiveInWorld` state.
- `SceneComponent` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`): an `EntityComponent` with a `LocalTransform` and child scene components. The root component of an entity is a scene component. Models, sprites, cameras, lights and tile maps are scene components.

**How it is born.** `new` on a component class, then `entity.RootComponent = component` (the root), `entity.AddComponent(component)` (the list) or `parent.AddChildComponent(child)` (a child of a scene component). From a file, the `type` key of a component node names the class by its short name.

**How it dies.** With its entity, when it is replaced as the root, or when you remove it: `entity.RemoveComponent(component)` for a component of the list, `parent.RemoveChildComponent(child)` for a child scene component. The engine calls `OnDisable` then `Detach`; a component registers with a system in `OnEnable` and withdraws in `OnDisable`.

**Where it is registered.** `Entity.RootComponent`, `Entity.Components`, and `SceneComponent.Children`.

Guides: [world-and-entities.md](world-and-entities.md) (component kinds and transforms), [entity-component-lifecycle.md](entity-component-lifecycle.md) (callbacks and their order), [component-persistence.md](component-persistence.md) (how a component is read from a file).

Known limit: the world properties `Position`, `Orientation` and `Scale` of a scene component are exact only for a root component of a root entity, or under a parent with no rotation and unit scale (review defects D1 to D3 of [the review](../audits/retrodoc-review-world-and-entities.md)).

## Asset

**What it is.** A file of the project folder that the catalog lists. The catalog gives it an id (a `Guid`), a name, a file name relative to the project and a type label (`AssetInfo`, `CasaEngine/Framework/Assets/AssetInfo.cs`). Asset files point to each other by id.

**How it is born.** `AssetContentManager.Acquire<T>(id)` looks the id up in the catalog, picks the loader by the C# type `T`, reads the file once and returns an `AssetHandle<T>`. Every holder of an id shares one instance. `LoadCopy<T>(id)` reads a private copy instead; the engine uses it for worlds and entities.

**How it dies.** Disposing a handle gives the hold back; an asset nobody holds stays in memory until `CollectUnreferenced`, which `GameManager.UpdateWorld` calls when a world change starts.

**Where it is registered.** The catalog is the static `AssetCatalog` (indexes by id, by name, by file name). The loaded instances and their hold counts are in the `AssetContentManager` that `CasaEngineGame` creates and exposes as `AssetContentManager`.

Guides: [assets.md](assets.md) (catalog, loaders, JSON conventions, errors), [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md) (counted handles and release).

Known limit: the catalog does not keep names unique, and a lookup by name can then return another asset or none (review defect D2 of [the review](../audits/retrodoc-review-assets.md)).

## Update and draw loop

**What it is.** MonoGame calls `CasaEngineGame.Update(GameTime)` then `CasaEngineGame.Draw(GameTime)` each frame.

`Update`: refresh the window input, update the UI of every view and of the window, then `GameManager.UpdateWorld`, then the engine game components in `UpdateOrder`. `GameManager.UpdateWorld` first applies a pending world change (see [World](#world)), then advances the world time (scaled by `GameManager.TimeScale`) and calls `World.Update(FrameTime)`. `World.Update` runs the gameplay mode, enters the queued entities, updates each active entity according to its tick policy, takes out the destroyed ones, and runs the world script.

`Draw`: draw the components ordered before the mesh renderer, render every view through the render pipeline, then draw the remaining components and the window-level UI. For each view the pipeline calls `World.Draw`, which queries the spatial index with the camera frustum and has each visible entity draw its components. A component's `Draw` queues its geometry in a renderer component (meshes, sprites, particles, lines); the pipeline then flushes the renderers for that view.

**Where it is registered.** The two overrides of `CasaEngineGame`; the engine components (renderers, input, physics, audio) are created in `CasaEngineGame.Initialize` and sorted by update and draw order.

Guides: [application-and-game-loop.md](application-and-game-loop.md) (one frame, step by step), [render-pipeline.md](render-pipeline.md) (what a view draws and in which order).

Known limit: `Update` and `Draw` of the game and of the world allocate every frame (review defect D4 of [the application review](../audits/retrodoc-review-application-and-game-loop.md) and of [the world review](../audits/retrodoc-review-world-and-entities.md)).

## How they fit together

From launch to the first drawn frame:

```mermaid
flowchart TD
    A["new CasaEngineGame(projectFile); Run()"] --> B["Initialize: ProjectSettingsHelper.Load\n(settings, then AssetCatalog)"]
    B --> C["Initialize: engine components,\nrender pipeline, asset loaders"]
    C --> D["LoadContent: GameManager.EndLoadContent\nasks for FirstWorldLoaded"]
    D --> E["Update: GameManager.UpdateWorld\nLoadCopy of the .world, World.LoadContent"]
    E --> F["entities and components built;\nviews built; World.BeginPlay; WorldLoaded"]
    F --> G["World.Update(FrameTime)"]
    G --> H["Draw: RenderPipeline.Render per view,\nWorld.Draw, renderers flush"]
    H --> G
```

1. The host creates the game and calls `Run()`. The constructor reads no file.
2. `Initialize` loads the project settings and the catalog, creates the engine components and the render pipeline, and registers the asset loaders.
3. `LoadContent` ends with `GameManager.EndLoadContent`, which asks for the world named by `FirstWorldLoaded` when there is no current world.
4. The first `Update` reaches `GameManager.UpdateWorld`. It loads a copy of the world asset; `World.LoadContent` reads the entity references (an `.entity` asset is read with `AssetContentManager.LoadCopy<Entity>`; an inline entity is read from the `.world` itself), and each component acquires the assets it needs.
5. The default view bootstrapper builds one view over the first camera component found on the entities of the world, or over a default camera.
6. `World.BeginPlay` runs, `WorldLoaded` is raised, and the first screen opens when the project names one.
7. The same `Update` goes on to `World.Update`; the following `Draw` renders the view and draws the world for the first time.

Details and the failure cases of each step are in [application-and-game-loop.md](application-and-game-loop.md).

## C# usage

A world, an entity and a component, as the demos application writes them. The world is made and installed in `DemosGame.EnterMainScreen` (`CasaEngine.Demos/DemosGame.cs`); the entity and its component are the ones of `HelloWorldDemo.Initialize` (`CasaEngine.Demos/Demos/HelloWorldDemo.cs`). The two sources are joined here; `cubeModel` is the mesh the demo builds with `StaticModel.CreateFromPrimitive(new BoxPrimitive())`. Both files are part of `CasaEngine.MonoGame.sln`, which built without error.

```csharp
var world = new World();
GameManager.SetWorldToLoad(world);          // installed at once; loaded at the next UpdateWorld

var cubeEntity = new Entity { Name = "cube" };
var cube = new StaticModelComponent { StaticModel = cubeModel };
cubeEntity.RootComponent = cube;            // the root component carries the place of the entity
cube.Position = new Vector3(0f, 1f, 0f);
cube.Scale = new Vector3(2f);

world.AddEntity(cubeEntity);                // queued: the entity enters at the next update
```

The same excerpt in the demo is read step by step in the tutorial [first-scene-in-code.md](../tutorials/first-scene-in-code.md). The snippet above was not run on its own: it is two excerpts of compiled files, joined for this page.

## Limitations

- This page is a map, not a specification. A statement here that differs from a linked guide is a defect of this page.
- The known limits are given above, each with its review identifier, and detailed in the guide of the system.
- No demo or game was started for this page.

## Where to go next

| You want | Engine guide | Editor guide | Architecture | Tutorial |
|---|---|---|---|---|
| Start a game, project file, one frame, change world | [application-and-game-loop.md](application-and-game-loop.md) | [play-in-editor.md](../editor/play-in-editor.md) | [application-and-game-loop.md](../architecture/application-and-game-loop.md) | [first-scene-in-code.md](../tutorials/first-scene-in-code.md) |
| Worlds, entities, components | [world-and-entities.md](world-and-entities.md), [entity-component-lifecycle.md](entity-component-lifecycle.md) | [world-and-entities-editor.md](../editor/world-and-entities-editor.md) | [world-and-entities.md](../architecture/world-and-entities.md) | [first-scene-in-code.md](../tutorials/first-scene-in-code.md) |
| Assets and the catalog | [assets.md](assets.md), [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md) | [assets-editor.md](../editor/assets-editor.md) | [assets.md](../architecture/assets.md) | See the [tutorials index](../tutorials/README.md) |
| Drawing: cameras, views, materials | [render-pipeline.md](render-pipeline.md), [cameras-and-views.md](cameras-and-views.md) | [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md) | [render-pipeline.md](../architecture/render-pipeline.md) | [materials.md](../tutorials/materials.md) |
| Input | [input.md](input.md) | Not applicable here | [input.md](../architecture/input.md) | See the [tutorials index](../tutorials/README.md) |
| Physics and collision | [physics-and-collision.md](physics-and-collision.md) | Not applicable here | [physics-and-collision.md](../architecture/physics-and-collision.md) | [character-on-a-walk-mesh.md](../tutorials/character-on-a-walk-mesh.md) |
| Scripts and coroutines | [scripting-and-coroutines.md](scripting-and-coroutines.md) | [scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md) | [scripting-and-coroutines.md](../architecture/scripting-and-coroutines.md) | See the [tutorials index](../tutorials/README.md) |
| User interface screens | [ui-screens.md](ui-screens.md) | [ui-screens-editor.md](../editor/ui-screens-editor.md) | [ui-screens.md](../architecture/ui-screens.md) | [ui-screen.md](../tutorials/ui-screen.md) |
| Saving the player's progress | [save-games.md](save-games.md) | Not applicable here | Not applicable here | [save-game.md](../tutorials/save-game.md) |
| Keeping the options of the player | [user-settings.md](user-settings.md) | Not applicable here | Not applicable here | — |

## Links

- Reviews: [retrodoc-review-application-and-game-loop.md](../audits/retrodoc-review-application-and-game-loop.md), [retrodoc-review-world-and-entities.md](../audits/retrodoc-review-world-and-entities.md), [retrodoc-review-assets.md](../audits/retrodoc-review-assets.md).
- Index of the engine guides: [README.md](README.md).
