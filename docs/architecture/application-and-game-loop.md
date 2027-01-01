# Application and game loop architecture

> **Status:** Implemented
> **Verified against:** `1e22b3597`; a world given after a name against `7ce579df5` + this change; draw errors, an unknown world name and the lists of the loops against `e249e3dc2` + this change; the remote access of the launcher against `ff657028c` + this change; the isolation of a failing script while editing against `4ad79fe46` + this change; the missing keys of a project file against `3dadfc2d5` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How `CasaEngineGame` and `GameManager` build and run a game: the projects that hold them, who owns what, the start sequence, the order of update and draw, the deferred world change, the execution policy, the load-time discard, the loading of the gameplay assembly, the journal, and the defects the review found.
> **Code:** `CasaEngine/Framework/Application/` (root: `CasaEngineGame.cs`, `GameManager.cs`, `ComponentOrder.cs`, `GameplayExecutionPolicy.cs`, `EngineRuntimeContext.cs`, `GameSettings.cs`, `LoadTimeDiscard.cs`, `DefaultRuntimeViewBootstrapper.cs`, `IRuntimeViewBootstrapper.cs`, `ActiveCameraSearch.cs`, `VirtualResolutionRuntime.cs`, `WorldVirtualResolutionState.cs`, `DisplaySettings.cs`, `DisplaySettingsPersistence.cs`, `GraphicsSettings.cs`, `ScreenGameServices.cs`, `GameExtension.cs`, `*HotReloadMetrics.cs`), `CasaEngine/Framework/Application/Components/Physics/`, `CasaEngine/Framework/Application/Components/AudioSystemComponent.cs`, `CasaEngine/Framework/Configuration/`, `CasaEngine/Engine/Environment/EngineEnvironment.cs`, `CasaEngine/Engine/Plugins/`, `CasaEngine/Core/Logging/`, `CasaEngine.Launcher/Program.cs`, `CasaEngine.Remote/GameRemoteHost.cs`, `CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs`

This document describes system S01 of the retrodocumentation audit as the code stands. The usage side is in the engine guide [application-and-game-loop.md](../engine/application-and-game-loop.md). The defects quoted (D, X and C numbers) come from the review [retrodoc-review-application-and-game-loop.md](../audits/retrodoc-review-application-and-game-loop.md); each was read again in the code for this document, and nothing is corrected by it. What concerns the game instance and the host was written against `53b16b1e5`; the rest was not read again then. No OpenSpec spec covers this system.

Out of scope, only named where they meet the loop: the draw components of `Application/Components/` (sprites, meshes, particles, lens flare, line 3D, 2D renderer, screen effect, scrolling and cellular layers, effect quads, frozen frame, screen feedback), which belong to other systems; the render pipeline (`RenderPipeline`); the world and entity classes; the view manager. The physics folder `Application/Components/Physics/` and `AudioSystemComponent` are listed here because they sit in the folder; the review suggests they belong to the physics and audio systems ([review](../audits/retrodoc-review-application-and-game-loop.md), section 5).

## Solutions and projects

| Project | Role for this system | In which solution |
|---|---|---|
| `CasaEngine/CasaEngine.csproj` | Everything in the Code line except the launcher and the editor adapter. A library (`net9.0-windows`, see `Directory.Build.props`) that references MonoGame DesktopGL, BepuPhysics, Newtonsoft.Json and the MGUI projects. | both `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.Launcher/CasaEngine.Launcher.csproj` | `Program.Main`: adds the loggers, sets the project folder, creates the game, opens the remote access when `CASAENGINE_DEBUG_REMOTE` is 1 (only in a build with the debug tools, which is when it references `CasaEngine.Remote`), runs it. | `CasaEngine.MonoGame.sln` |
| `CasaEngine.Demos/` | `DemosGame` derives from `CasaEngineGame`. | `CasaEngine.MonoGame.sln` |
| `Projects/SandBoxGame/SandBoxGame.csproj` | A game class derived from `CasaEngineGame`. | `CasaEngine.MonoGame.sln` |
| `CasaEngine.Editor/` | `HostedEditorGameAdapter` derives from `CasaEngineGame` and exposes `InitializeHost`, `LoadContentHost`, `UpdateHost` and `DrawHost`. | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.EditorServices/` | `EditorScriptAssemblyService` (shadow-copy loader built on `ScriptAssemblyHost`), `EditorScriptReloadCoordinator`. | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.Tests/CasaEngine.Tests.csproj` | Tests of the system in `Application/`, `Configuration/` and `Log/` (namespaces `CasaEngine.Tests.Application`, `.Configuration`, `.Log`). The project is not part of either solution file. | neither |

## Runtime and editor boundary

The game class, the manager and the plugin loaders are runtime code. The editor reuses the same `CasaEngineGame` instead of a second implementation: `HostedEditorGameAdapter` calls the protected `Initialize`, `LoadContent`, `Update` and `Draw`, and sets `ExecutionPolicy` to `EditorPreview`. `GameplayExecutionPolicy.UseExternalViewManagement` is the switch the code tests: when true, `CasaEngineGame` and `GameManager` leave the window, the views, the first world, the first screen and the load-time discard to the editor.

Three editor-only concerns live in the runtime project:

- the hot-reload methods `ReloadMaterialAsset`, `ReloadParticleAsset`, `ReloadSpriteAsset` and `ReloadBuiltInShader` of `CasaEngineGame` (about 500 lines, `*HotReloadMetrics` records), whose only callers are `CasaEngine.Editor/GameEditor.cs` and `CasaEngine.EditorServices/` ([D6](../audits/retrodoc-review-application-and-game-loop.md); `AGENTS.md` section 9.9 asks that no editor feature leak into the runtime);
- `RestoreWorld`, whose comment says the editor uses it after a Play session;
- the three editor policies of `GameplayExecutionPolicies`.

The editor sets `GameSettings.AssemblyManager.AssemblyLoader` to `EditorScriptAssemblyService.LoadShadowCopy` (`GameEditor.cs`); the runtime default is `Assembly.LoadFile`.

## Dependencies

Read from the `using` lines and the project references; CodeGraph and Serena were not used for this document.

```mermaid
flowchart LR
    Launcher["CasaEngine.Launcher"] --> Game["CasaEngineGame"]
    Demos["DemosGame, SandBoxGame"] --> Game
    Editor["HostedEditorGameAdapter"] --> Game
    Game --> GM["GameManager"]
    Game --> Settings["GameSettings, ProjectSettings"]
    Game --> Ctx["EngineRuntimeContext"]
    Game --> Comps["Game components"]
    Game --> Pipe["RenderPipeline"]
    GM --> World["World"]
    GM --> Views["ViewManager"]
    GM --> Catalog["AssetCatalog"]
    Settings --> AM["AssemblyManager"]
    AM --> IPlugin["IPlugin"]
    Comps --> Phys["PhysicsSystemComponent"]
    Comps --> Audio["AudioSystemComponent"]
```

What the system depends on: MonoGame (`Game`, `GameComponent`, `GraphicsDeviceManager`), `AssetContentManager`, `AssetCatalog`, `ElementFactory` (script registration), `World`, `ViewManager`, `RenderPipeline`, the UI runtime factory (`MguiViewRuntimeFactory` by default), `InputComponent`, `AudioService`, `BepuPhysicsEngine` (through `PhysicsWorld`), `Newtonsoft.Json`. What depends on it: the launcher, `CasaEngine.Demos`, the samples, the editor, and every component that reads `GameSettings`, `Logs` or `EngineEnvironment`. The graph tools were not consulted, so absence of a dependency here is not a finding.

## Responsibilities

| Type | File | Duty |
|---|---|---|
| `CasaEngineGame` | `Application/CasaEngineGame.cs` | Creates the engine components and the render pipeline, runs the frame, handles resizes and display settings, owns the asset content manager, the default texture and the window-level UI, hosts the hot-reload methods. |
| `GameManager` | `Application/GameManager.cs` | Holds the current world and the pending world change, applies it in `UpdateWorld`, advances the world time, rebinds views of inactive cameras, opens the first screen, builds the context of data-driven screens, assigns views to players. |
| `GameplayExecutionPolicy`, `GameplayExecutionPolicies` | `Application/GameplayExecutionPolicy.cs` | The booleans and the five named policies. |
| `GameInstance`, `GameInstanceContext`, `GameStartMode` | `Application/` | The object of a game that lives across worlds, what its start receives, and the two ways to start. |
| `IGameHost` | `Application/IGameHost.cs` | What owns the window when the game does not: window, focus, rectangle, main view, binding of a world, exit request. |
| `GameSession` | `Application/GameSession.cs` | Internal. A session under a host: what it found at its start, and the independent logged steps that give it back. |
| `EngineRuntimeContext` | `Application/EngineRuntimeContext.cs` | Project settings, project path, asset lookups, render-target pool, material cache, UI factories and window input source of one game; `Clone`, `FromGlobals`. |
| `GameSettings`, `EngineEnvironment` | `Application/GameSettings.cs`, `Engine/Environment/EngineEnvironment.cs` | Static holders (global state the architecture already uses). |
| `ProjectSettings`, `ProjectSettingsHelper`, `VirtualResolutionSettings` | `Framework/Configuration/Project/` | The settings object and the JSON reader; the writer is `ProjectSettingsJsonWriter`, in `CasaEngine.EditorServices/Configuration/` ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)). |
| `LoadTimeDiscard` | `Application/LoadTimeDiscard.cs` | Counts two frames after a world is ready and resets MonoGame's elapsed time. Knows no MonoGame type; driven by the game. |
| `DefaultRuntimeViewBootstrapper`, `VirtualResolutionRuntime`, `WorldVirtualResolutionState`, `ActiveCameraSearch` | `Application/` | Builds the default view, applies the virtual resolution to views and cameras, composes the resolution in force, finds an active camera. |
| `DisplaySettings`, `DisplaySettingsPersistence` | `Application/` | A validated value (width and height above zero) and its JSON file. |
| `AssemblyManager`, `ScriptAssemblyHost`, `IPlugin` | `Engine/Plugins/` | Loads the gameplay DLL and starts its plugin; hosts an assembly in a collectible load context. |
| `PluginManager`, `PluginLoadPlan`, `PluginAssemblyHost`, `PluginAssetRegistrations` | `Engine/Plugins/` | Reads the manifests of the project, orders them, loads their runtime modules in one load context, applies and withdraws what they register. |
| `Logs`, `ILogger`, `FileLogger`, `DebugLogger`, `LogVerbosity` | `Core/Logging/` | The static journal. |
| `PhysicsSystemComponent`, `PhysicsWorld`, `IPhysicsWorld`, `PhysicsDebugViewRendererComponent`, `PhysicsDebugDrawComponent` | `Application/Components/Physics/` | One physics context per world, stepped from the loop; debug lines. |
| `AudioSystemComponent` | `Application/Components/AudioSystemComponent.cs` | Owns the audio backend lifetime and forwards `Update` to `AudioService`. |
| `GameExtension` | `Application/GameExtension.cs` | Extension methods on MonoGame's `Game` (services and components). |

## Entry points

- `CasaEngine.Launcher/Program.cs`, `Program.Main`: `LauncherCommandLine.Resolve` (`Game/project.json` beside the executable, else the first argument, ADR-0601), `Logs.AddLogger` for `DebugLogger` and for a `FileLogger` on the file `LauncherLogFile.Resolve` gives (the user's folder of the game, or `CASAENGINE_LOG_FILE`; `ProjectSettingsHelper.ReadProjectName` reads the name before anything is loaded, ADR-0601), `Logs.Verbosity = Trace` (`Info` without the debug tools), `EngineEnvironment.ProjectPath`, `GameSettings.CreateRuntimeContext()`, `new CasaEngineGame(projectFileName, runtimeContext: ...)`, `Run()`.
- `CasaEngineGame(string projectFileName, IGraphicsDeviceService graphicsDeviceService, EngineRuntimeContext runtimeContext)`: creates its own `GraphicsDeviceManager` unless a device service is given (the hosted case).
- `Initialize()` loads the project file when the name is not blank (`ProjectSettingsHelper.Load`).
- `LoadContent()` ends with `GameManager.EndLoadContent()`, which requests `FirstWorldLoaded`.
- World requests: `GameManager.SetWorldToLoad(string)`, `SetWorldToLoad(World)`, `ResumeWorld`, `RestoreWorld`; also `RequestWorldFromCutscene` (the `ChangeWorld` cutscene action) and the `ChangeWorld` delegate of `CreateScreenActionContext`.
- Plugin: `AssemblyManager.Load(fileName)`, called by `ProjectSettingsHelper.Load` when `GameplayDllName` is not blank, and by `EditorScriptReloadCoordinator` on a rebuild.
- Project plugins: when the project has an enabled entry in `Plugins`, `ProjectSettingsHelper.Load` calls `PluginManager.Load` instead, which also loads the DLL of `GameplayDllName`, last ([ADR-0406](../decisions/0406-project-plugins-share-one-load-context.md)).

## Lifecycles

### The game

```mermaid
sequenceDiagram
    participant Host as Host
    participant G as CasaEngineGame
    participant PS as ProjectSettingsHelper
    participant GM as GameManager
    Host->>G: new CasaEngineGame(projectFile, context)
    Note over G: handler on AppDomain.UnhandledException, GameManager, preferred back buffer
    Host->>G: Run (or InitializeHost)
    G->>PS: Load(projectFile, context)
    PS->>PS: AssemblyManager.Load (plugin), AssetCatalog.Load
    G->>G: window settings, components, RenderPipeline, loaders
    G->>G: LoadContent: default texture, LoadContentPrivate
    G->>G: StartGameInstance (OnStart may ask for a world)
    G->>GM: EndLoadContent
    GM->>GM: SetWorldToLoad(FirstWorldLoaded), unless a world is current or pending
    loop every frame
        G->>GM: UpdateWorld (applies the pending world)
    end
    G->>G: UnloadContent: CurrentWorld.Clear, then GameInstance.OnShutdown
    G->>G: Dispose: RenderPipeline.Dispose, components
```

Creation: the constructor reads no file; it takes `RuntimeContext` (the argument, or `GameSettings.CreateRuntimeContext()`), makes sure the context has a `MaterialCache` and a `MaterialAuthoringAssetCache`, builds `LoadTimeDiscard(ResetElapsedTime)` and `GameManager(this)`, sets `RuntimeViewBootstrapper` to `DefaultRuntimeViewBootstrapper.Instance`, and configures the `GraphicsDeviceManager` from `RuntimeContext.ProjectSettings` (or subscribes to `DeviceReset` of the given device).

Initialisation (`Initialize`), in the order of the code:

1. `OpenGlSeamlessCubeMaps.Enable()`.
2. `ProjectSettingsHelper.Load` when a project file name was given.
3. Unless `UseExternalViewManagement`, the back buffer settings from the project and `ApplyChanges()`.
4. The game components are created. Each adds itself to `Game.Components` in its constructor (checked in `PhysicsSystemComponent` and `AudioSystemComponent`): `Line3dRendererComponent`, `Renderer2DComponent`, `SpriteRendererComponent`, `ParticleRendererComponent`, `LensFlareRendererComponent`, `InputComponent`, `ViewBackgroundRendererComponent`, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent`, `PhysicsSystemComponent`, `PhysicsDebugViewRendererComponent`, `AudioSystemComponent`, `ScreenEffectComponent`, `ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent`; then `FontSystem` and `UIFontRegistry`.
5. The `RenderPipeline` gets eight flushable renderers in this order: view background, static mesh, skinned mesh, sprite, particle, line 3D, lens flare, 2D renderer. `BeforeViewRender` calls `PhysicsDebugViewRendererComponent.RenderForView` and `LensFlareRendererComponent.BeginView`. Retention and screen feedback come from `FrozenFrameComponent` and `ScreenFeedbackComponent`.
6. The `RenderTargetPool` is created and shared; `ViewManager.ViewAdded` and `ViewRemoved` are wired to create and dispose each view's UI runtime; `InputComponent.InputRouter` and the window input source (wrapped in a `FrameCachedWindowInputSource`) are set.
7. The content path is resolved (`Environment.GetCommandLineArgs()`, index 2, else `Content` next to the executable, in the non-`FINAL` build), `AssetContentManager` and MonoGame's `Content` are pointed at it, and the five built-in effects (tonemap, bloom, FXAA, SSAO, image-based-lighting convolution) are loaded into the pipeline.
8. Unless external view management: window title, user resizing, `ClientSizeChanged` handler, fixed step, mouse visibility.
9. `AssetLoaderRegistry.RegisterLoaders`, `AudioSystemComponent.ApplyProjectMixerAsset`, `UIInputMapping` (a copy loaded by `LoadUIInputMapping`, null under external view management), the default font bytes (`Fonts/LiberationSans-Regular.ttf` of the content folder), the `DebugOverlay`, and `base.Initialize()`.

Disposal: `UnloadContent` clears `GameManager.CurrentWorld` once and logs a failure ([ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)). `Dispose(bool)` disposes the render pipeline, then the free targets of the `RenderTargetPool` (ADR-0244), then MonoGame disposes the components. A hosted editor game never goes through `UnloadContent` (the comment says the editor clears its worlds itself). The `UnhandledException` handler is never removed ([D13](../audits/retrodoc-review-application-and-game-loop.md)).

### The world change

State of `GameManager`: `_currentWorld`, `_worldToLoad` (a file name), `_isNewWorld` (a world installed and not yet loaded), `_worldToResume`, `_firstScreenOpened`, `_scaledTotalTime`, `_frameIndex`. The code comment says at most one of the name, the new world and the resume is pending, and the last request wins ([D2](../audits/retrodoc-review-application-and-game-loop.md) shows where it does not hold).

`UpdateWorld(gameTime)`:

1. If a change is pending (`HasPendingWorldLoad`): `AssetContentManager.CollectUnreferenced()`, then one `Info` line.
2. If `_worldToResume` is set: `ResumePendingWorld` → `ApplyWorldResume` (`SetCurrentWorld`, put the virtual resolution in force, `World.Wake()`, `World.OnScreenResized`, rebuild the views, assign players, `WorldChanged`, `GameInstance.OnWorldResumed`, `WorldResumed`).
3. If `_worldToLoad` is set: look it up with `AssetCatalog.GetByFileName`; under a policy that refuses demo worlds, read the `demo_world` key without loading the file (`IsDemoWorldFile`) and refuse; otherwise, for an unknown name, forget it and throw with the current world untouched; else clear the current world, `AssetContentManager.LoadCopy<World>`, `SetCurrentWorld`.
4. If `_isNewWorld`: `UseWorldVirtualResolution`, `ViewManager.Clear()`, `World.LoadContent(game)` (which creates the physics context through `PhysicsSystemComponent.GetOrCreateContext`), the view bootstrapper, `SyncPlayerViewAssignments`, `World.BeginPlay()`, `WorldChanged`, `GameInstance.OnWorldLoaded`, `WorldLoaded`, `OpenFirstScreen`, `DiscardLoadTime`. `WorldChanged` and `WorldLoaded` are raised under every policy. Under external view management four steps are skipped: `ViewManager.Clear()`, the view bootstrapper, `OpenFirstScreen` and `DiscardLoadTime`.
5. Unless `SimulationClock.IsFrameHalted`, which ends the method here (paused: the world asked for is loaded, the entities added during its load enter it, its time does not move). The time: `_scaledTotalTime += unscaledElapsed * TimeScale`, `_frameIndex++`, `FrameTime` built by `GameTimeHelper.CreateFrameTime`, then `CurrentWorld?.Update(frameTime)`.
6. `RebindViewsOfInactiveCameras()`.

`SetCurrentWorld` swaps the `CameraDeactivated` subscription and empties the list of views to rebind. The cameras rule is [ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md); the sleep and resume rules are [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) and are explained in [entity-component-lifecycle.md](../engine/entity-component-lifecycle.md).

`SetWorldToLoad(World)` calls `SetCurrentWorld` during the call, so `CurrentWorld` already returns the new world, which has not received `LoadContent` ([D2](../audits/retrodoc-review-application-and-game-loop.md)); the next `CasaEngineGame.Update` calls `UpdateWorldUI` on it before `UpdateWorld` loads it. It accepts null ([D17](../audits/retrodoc-review-application-and-game-loop.md)).

### Load time

`LoadTimeDiscard` has a counter of two frames. `WorldReady()` sets it to two and resets the elapsed time. `UpdateStarting()` (first call of `Update`) resets again while the counter is still two. `FramePresented()` (called from `EndDraw`) decrements the counter and resets. The class comment gives the reason (MonoGame replays the load time as catch-up updates) and notes that MonoGame runs one `Update` before its loop starts, which is why the first world needs `UpdateStarting`. `GameManager.DiscardLoadTime` calls `WorldReady()` only when `UseExternalViewManagement` is false. `ApplyWorldResume` does not call it ([D21](../audits/retrodoc-review-application-and-game-loop.md)). The decision is [ADR-0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md).

### The gameplay assembly

`AssemblyManager.Load(fileName)` combines `EngineEnvironment.ProjectPath` with the name; when the file is missing it returns after one log line: an error, or an information line when `IsAwaitingFirstBuild` says the file is only waiting for its first build. The runtime leaves that delegate null; the editor sets it to `EditorScriptReloadCoordinator.IsAwaitingFirstBuild`, true for a project with a gameplay csproj and no build folder yet (`.casaeditor/script-build` or `plugin-build`). `PluginManager` has the same rule, for the gameplay assembly and for the plugin modules that have a csproj. Otherwise it calls `AssemblyLoader(fullPath)` (default `Assembly.LoadFile`), replaces its previous registration and registers the new assembly with `ElementFactory.RegisterScriptAssembly` (default loader only), searches the assembly's types for the first one assignable to `IPlugin`, creates it with `Activator.CreateInstance` and calls `Initialize()`. With a loader supplied by the caller, the manager registers nothing and keeps no reference: the loader registers and unregisters itself ([ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)).

`ScriptAssemblyHost.Load` creates a collectible `AssemblyLoadContext` named `Scripts:<file>`; any assembly name already loaded in the default context resolves there (so engine types keep one identity), others resolve through an `AssemblyDependencyResolver` next to the DLL. A second `Load` without `Unload` throws. `Unload()` drops the context, then runs up to twenty forced blocking collections and waits for finalizers; it returns false and logs a warning when the context is still alive.

## Update and render order

The order of the component lists is fixed by two enums, `ComponentUpdateOrder` and `ComponentDrawOrder`, in `Application/ComponentOrder.cs`. The values added after the first version are appended at the end, and their comments say it is to keep existing values stable.

`ComponentUpdateOrder`, by value: `DebugManager` 0, `Input` 1, `GUI` 2, `Manipulator` 3, `ScreenManagerComponent` 4, `ScreenLogComponent` 5, `Renderer2dComponent` 6, `Renderer3dComponent` 7, `Line3dComponent` 8, `MeshComponent` 9, `SkinnedMeshComponent` 10, `ParticleComponent` 11, `Physics` 12, `DebugPhysics` 13, `Default` 14, `CasaEngineEditor` 15, `Audio` 16, `ScreenEffects` 17, `ScrollingLayers` 18, `CellularLayers` 19, `EffectQuads` 20, `FrozenFrames` 21, `ScreenFeedback` 22.

`ComponentDrawOrder`: `DebugManager` 0, `GUIBegin` 1, `MeshComponent` 2, `SkinnedMeshComponent` 3, `Renderer2dComponent` 4, `Renderer3dComponent` 5, `Line3dComponent` 6, `ParticleComponent` 7, `DebugPhysics` 8, `Manipulator` 9, `GUI` 10, `ScreenLogComponent` 11.

Which component takes which value (set in each constructor):

| Component | Update order | Draw order |
|---|---|---|
| `InputComponent` | `Input` | not set |
| `Renderer2DComponent`, `LensFlareRendererComponent` | `Renderer2dComponent` | `Renderer2dComponent` |
| `Line3dRendererComponent`, `SpriteRendererComponent` | `Line3dComponent` | `Line3dComponent` |
| `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent` | `MeshComponent` | `MeshComponent` |
| `ParticleRendererComponent` | `ParticleComponent` | `ParticleComponent` |
| `PhysicsSystemComponent` | `Physics` | not a drawable |
| `PhysicsDebugViewRendererComponent` | `DebugPhysics` | `DebugPhysics` |
| `AudioSystemComponent` | `Audio` | not a drawable |
| `ScreenEffectComponent`, `ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent` | `ScreenEffects`, `ScrollingLayers`, `CellularLayers`, `EffectQuads`, `FrozenFrames`, `ScreenFeedback` | not drawables |
| `ViewBackgroundRendererComponent` | not set (MonoGame default) | not set (MonoGame default) |
| editor `AxisComponent` | `Manipulator` | `Manipulator` |

### Update

```mermaid
flowchart TD
    R["Remote commands, when the launcher opened the access"] --> A["LoadTimeDiscard.UpdateStarting"]
    A --> B["Window input capture"]
    B --> K["SimulationClock.BeginFrame"]
    K --> C["PreviewUpdate"]
    C --> D["UI runtime of every view"]
    D --> E["Window-level UI"]
    E --> F["UpdateWorldUI on each shown world and the current world"]
    F --> G["GameManager.UpdateWorld"]
    G --> H["Game components by UpdateOrder"]
    H --> I["EndUpdate, FrameComputed"]
    I --> J["GameInstance.OnUpdate"]
```

Step G runs before every game component, so the gameplay scripts of the world run before the physics component, the audio and the overlays; the comments of `ComponentOrder.cs` rely on it ("`GameManager.UpdateWorld` runs before every GameComponent's Update"). Step H is `base.Update(gameTime)` of MonoGame in the standalone game, and the game's own filter and sort (`IUpdateable { Enabled: true }`, `OrderBy(UpdateOrder)`) when `UseExternalViewManagement` is true. How MonoGame sorts in `base.Update` was not read for this document (C1).

`SimulationClock` ([ADR-0486](../decisions/0486-simulation-clock-apart-from-time-scale.md), `Application/SimulationClock.cs`) replaces the `GameTime` of the update: the object of MonoGame while it never paused nor slowed, else its own reused object (real time × speed, zero while paused, the fixed physics step rounded up to the tick for a step). Its total goes on without a jump. While the frame is halted, steps D, E, F, the world update of G and J are skipped for the game (the views of the editor keep their interface, at the real time); the components receive the zero time. `PhysicsSystemComponent` calls `PhysicsWorld.Step` for a step at a time scale of 1: a `GameTime` step, counted in ticks, is not exactly `FixedTimeStep` and the accumulator would keep a remainder. The camera occluders of `Draw` advance by the simulated time since the last draw. The reset of `LoadTimeDiscard` also zeroes the time the clock gave to the frame.

### Draw

```mermaid
flowchart TD
    P1["Phase 1: visible drawables with DrawOrder below MeshComponent"] --> P2["Phase 2: RenderPipeline.Render for every view, or Clear black when no view"]
    P2 --> AF["AfterRenderPipeline hook"]
    AF --> P3["Phase 3: drawables with DrawOrder from MeshComponent"]
    P3 --> W["Window-level UI on its own surface"]
```

`Draw` never calls `base.Draw`; it sorts the visible `IDrawable` components itself and splits them around `ComponentDrawOrder.MeshComponent` (C1). Inside phase 2 the pipeline flushes the eight renderers in the order given under Lifecycles; the pipeline itself is another system. The `Draw` of `Renderer2DComponent`, which is a fallback, and of `LensFlareRendererComponent` and `PhysicsDebugViewRendererComponent` runs in phase 3, after the pipeline: the comment of the 2D renderer says the pipeline calls `Flush` directly and `Draw` only drains what is left. Other paths that draw outside this order: the window-level UI (guarded by `GraphicsStateGuard`, which restores the state), the physics debug lines (submitted to `Line3dRendererComponent` in `BeforeViewRender`, so before the view flush), and `ClearVirtualResolutionBands`, which clears the whole back buffer before the views when a virtual resolution leaves bands.

### A session under a host

`BeginGameSession(IGameHost)`, `StartGameInstance` and `EndGameSession` are internal and serve a host that owns the window. The first records what the game may change (volumes, mouse cursor), sets `GameManager.Host` and reads the interface mapping when the policy has `HostsGameUI`. While a host is set, `GameManager` calls `IGameHost.BindWorld` where it would bootstrap a view, `GameViews` holds the main view of the host and the views of `CreateGameView`, and `ApplyDisplaySettings` only keeps the values. `EndGameSession` clears the current world, shuts the game instance down, detaches the world, removes the views of the game and resets the services, each step in its own `try`. The Play mode of the editor calls them through `EditorGameSessionService`, with `EditorGameHost` as host ([play-in-editor-guide.md](play-in-editor-guide.md)).

## Data flows

| Flow | Steps |
|---|---|
| Project file to settings | `Initialize` → `ProjectSettingsHelper.Load(fileName, context)` → `context.ProjectSettings` fields; `EngineEnvironment.ProjectPath` and `context.ProjectPath` ← folder of the file → `AssemblyManager.Load` → `AssetCatalog.Load(AssetInfos.json)` |
| Settings to window | `RuntimeContext.ProjectSettings` → `GraphicsDeviceManager` (size, full screen, vertical sync), `Window.Title`, `AllowUserResizing`, `IsFixedTimeStep`, `IsMouseVisible` (not under external view management) |
| World name to world | `SetWorldToLoad(name)` → `_worldToLoad` → `UpdateWorld` → `AssetCatalog.GetByFileName` → `AssetContentManager.LoadCopy<World>(id)` → `SetCurrentWorld` → `World.LoadContent` |
| World to views | `World` → `UseWorldVirtualResolution` → `IRuntimeViewBootstrapper.BootstrapViews` → `ViewManager.CreateView` → `ViewAdded` → `UIViewRuntimeFactory.Create` (the view's UI runtime) |
| Time | MonoGame `GameTime` → `GameTimeHelper.ConvertElapsedTimeToSeconds` × `TimeScale` → `_scaledTotalTime` → `FrameTime` (with `_frameIndex`) → `World.Update`; physics reads `TimeScale` itself and steps each world with `elapsed × TimeScale` |
| Journal | `Logs.Write*` → verbosity filter → each `ILogger` |

## Memory and ownership

- **The game** owns `AssetContentManager`, `FontSystem`, `UIFonts`, the render pipeline (disposed in `Dispose(bool)`), the `RenderTargetPool`, the default texture (an `AssetHandle<Texture>` held for the game's whole life), the `UIInputMapping` copy, and the game components (disposed by MonoGame with the game).
- **Context**: `EngineRuntimeContext` is shared by reference; `RuntimeContext.MaterialCache`, `MaterialAuthoringCache`, `RenderTargetPool` and `WindowInputSource` are written into it by the game. `Clone` copies the references.
- **Worlds**: the manager clears the current world, whatever its origin, only when a request by name replaces it (`UpdateWorld`). `SetWorldToLoad(World)`, `ResumeWorld` and `RestoreWorld` never clear the world they replace, including a world loaded by name; the caller clears it. A world given to `SetWorldToLoad(World)` stays the caller's; under a host, the end of the session clears the ones nobody cleared. `ResumeWorld` requires the caller to keep the sleeping world. At close the engine clears the current world, once ([ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)). A world given to `SetWorldToLoad(World)` and replaced by a name before the next update is current by then, so it is cleared like any other.
- **Views and their UI**: created and disposed with the view (`OnViewAddedCreateUIRuntime`, `OnViewRemovedDisposeUIRuntime`); the presenter and render target of a buffered default view go with the view (`VirtualResolutionRuntime.ReleaseOwnedPresentation`).
- **Window-level UI**: owned by the caller; the game never disposes it.
- **Physics contexts**: `PhysicsSystemComponent` holds a `PhysicsWorld` per world in a dictionary, created by `GetOrCreateContext`, released by `ReleaseContext` (called by `World.Clear`) or at `Dispose`. In `Update` it calls `GetOrCreateContext` for the world of each view and the current world, so a cleared world still referenced gets a new context that nothing releases before the next `ReleaseContext` or `Dispose` ([D14](../audits/retrodoc-review-application-and-game-loop.md)). `PhysicsDebugViewRendererComponent` keeps two per-view dictionaries that are never emptied ([D15](../audits/retrodoc-review-application-and-game-loop.md)).
- **Buffers reused**: `GameManager._viewsToRebind`, `PhysicsSystemComponent._worldsToUpdate`, the composed resolution of `WorldVirtualResolutionState` (built once per world load).
- **Script assembly**: `AssemblyManager` keeps a reference to the assembly it registered itself (default loader); `ScriptAssemblyHost` holds the context and the assembly until `Unload`.
- **Static state**: `GameSettings`, `EngineEnvironment.ProjectPath`, `Logs` (loggers list and verbosity), `AssetCatalog`. They are shared by every game instance of the process.

## Threading

No thread, task, `async` or lock is used in `GameManager`, `CasaEngineGame`, the settings or the plugin classes. The frame runs on the thread that MonoGame calls `Update` and `Draw` from. `AppDomain.UnhandledException` can be raised from any thread, and its handler writes to `Logs`. `Logs` replaces its array of loggers under a lock, and `FileLogger` writes each line under a lock of its own; the review did not look for journal writes from other threads. `ScriptAssemblyHost.Unload` blocks the caller while it collects. Five renderer components of `Application/Components/` use `lock (this)`; they belong to other systems and were not read for this document.

## Events

| Event | Declared in | Raised | Subscribers seen |
|---|---|---|---|
| `PreviewUpdate`, `EndUpdate` | `CasaEngineGame` (`IObservableUpdate`) | start and end of `Update` | `ViewRenderHost` (both), `CasaGameRenderHost` and `CasaDesktopRuntime` (both), `ContentBrowserPanel` (`EndUpdate`) |
| `FrameComputed` | `CasaEngineGame` | end of `Update` | none in the repository ([D11](../audits/retrodoc-review-application-and-game-loop.md)) |
| `WorldLoaded` | `GameManager` | end of the load of a new world | `DemosGame`, `GameEditor` (`OnAutomationWorldLoaded`) |
| `WorldChanged` | `GameManager` | new world loaded, resumed or restored | none found by the searches made |
| `WorldResumed` | `GameManager` | end of `ApplyWorldResume` | `WorldResumeDemo`, `DemosGame` |
| `ViewManager.ViewAdded`, `ViewRemoved` | `ViewManager` | view creation and removal | `CasaEngineGame` (UI runtime), `GameManager` (player assignments) |
| `World.CameraDeactivated` | `World` | a camera stops being active | `GameManager.OnCameraDeactivated` |
| `DeviceReset` | MonoGame | device reset | `CasaEngineGame.OnDeviceReset` → `OnScreenResized` |
| `Window.ClientSizeChanged` | MonoGame | user resize | `CasaEngineGame.OnWindowClientSizeChanged` (not under external view management) |
| `AppDomain.UnhandledException` | .NET | an unhandled exception | `CasaEngineGame.HandleUnhandledExceptions` |

`GameManager` subscribes to the camera event only for the current world and moves the subscription in `SetCurrentWorld`; it reads the views only when a camera goes inactive, never per frame (comment of `OnCameraDeactivated`).

## Serialization

- **Project file**: JSON, read with `JsonHelper.ParseObject` in `ProjectSettingsHelper.Load`, written by `ProjectSettingsJsonWriter.Save` of `CasaEngine.EditorServices`. The keys are in the engine guide. There is no version key. A missing required key (`WindowTitle`, `ProjectName`, `FirstScreenName`, `FirstWorldLoaded`, `GameplayDllName`) throws an `InvalidDataException` that names the file and the key (`ReadRequiredText`); `VirtualResolution` is validated with contextual `InvalidDataException` messages (except perhaps a numeric `Mode`, [D23](../audits/retrodoc-review-application-and-game-loop.md)); `AudioBackend` falls back to null with a warning. The writer writes an optional key only when it is set.
- **Display settings file**: `DisplaySettingsPersistence.Load/Save`, JSON with `Width`, `Height`, `IsFullScreen`, `IsVSyncEnabled`. `Load` returns the fallback when the file is missing, and on any exception logs it and returns the fallback. No caller outside `CasaEngineGame` ([D11](../audits/retrodoc-review-application-and-game-loop.md)).
- **Debug keys** exist only without `FINAL`, which no project defines and which does not compile ([D10](../audits/retrodoc-review-application-and-game-loop.md)).
- **World**: the manager reads only the top-level `demo_world` key through `DemoWorldFlag.ReadFromFile`; the world format itself is another system.

## Asset pipeline

The catalog (`AssetInfos.json`) is loaded by `ProjectSettingsHelper.Load`. Worlds are fetched with `AssetCatalog.GetByFileName` and `AssetContentManager.LoadCopy<World>(id)`. `AssetLoaderRegistry.RegisterLoaders(AssetContentManager)` is called in `Initialize` after the content folder is set. Built-in effects come from MonoGame's `Content` manager (`Content.Load<Effect>`) with names from `BuiltInShaderCatalog`. The default texture is registered once with `AssetContentManager.Register`. Screens, sounds, fonts, buttons mappings and cutscenes asked by name or id are checked against the catalog type by `GameManager.FindSoundAsset`, `FindFontAsset`, `FindButtonsMappingAsset`, `FindCutsceneAsset` and `IsScreenAsset`/`IsWorldAsset` before any loader reads them. At every world change `CollectUnreferenced` frees the assets nobody holds ([ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md)).

## Errors

- Programming errors throw: `ArgumentNullException` (`ResumeWorld`, `RestoreWorld`, `SetWindowUI`, the bootstrapper), `ArgumentOutOfRangeException` (`TimeScale`, `DisplaySettings`), `InvalidOperationException` (`SetWorldToLoad(string)` on a sleeping world, `ScriptAssemblyHost.Load` twice, layout insets with a virtual resolution).
- Data errors name the item: unknown world (`World not found in the asset catalog: '<name>'`), asset of the wrong type (`FindSoundAsset`, `FindFontAsset`, ...), first screen without a UI view, `FirstWorldLoaded` empty, `VirtualResolution` fields.
- A refused demo world logs an error and keeps the current world, or throws when there is none.
- `IsDemoWorldFile` swallows `IOException` and `UnauthorizedAccessException` without a log and gives false; the load that follows reports the problem.
- Failures that are logged and swallowed: close of the current world (`UnloadContent`), `DisplaySettingsPersistence.Load`, a missing gameplay DLL, an unknown `AudioBackend`, a script context that stays alive after `Unload`.
- `Update` catches nothing: an exception leaves the loop. An unknown world name is forgotten before its exception, so it is thrown once. `Draw` lets an exception out under `PropagatesDrawExceptions` (the two Play policies), after the render scopes are closed; otherwise it catches it and writes each (type, message) once, at most 32 remembered (`LogDrawErrorOnce`, ADR-0503). Whether `RenderPipeline.Render` restores the device state after an exception was not read. One case never reaches it: while a world is edited, `Entity` catches the draw of its own script (ADR-0516, `ScriptDrawState`).
- `HandleUnhandledExceptions` casts `ExceptionObject as Exception` and logs it; a non-`Exception` object raises a `NullReferenceException` inside the handler ([D13](../audits/retrodoc-review-application-and-game-loop.md)).
- `AssemblyManager.Load` does not catch `GetTypes()`, `Activator.CreateInstance` or `Initialize()`; their exceptions reach the caller (`ProjectSettingsHelper.Load`, hence `Initialize`).
- `PhysicsDebugDrawComponent.Draw3dText` and `ReportErrorWarning` throw `NotImplementedException` ([D16](../audits/retrodoc-review-application-and-game-loop.md)).
- `CreateDefaultTexture` creates mipmaps and fills level 0 only ([D12](../audits/retrodoc-review-application-and-game-loop.md)).

## Extension points

- **Subclass `CasaEngineGame`** (the demos, `SandBoxGame`, the editor adapter do): override `Initialize`, `LoadContent`, `Update`, `Draw` (protected), or the empty virtual hooks `LoadContentPrivate()`, `OnViewsResized(int, int)` and `AfterRenderPipeline(GameTime)`.
- **`GameInstance`**: named by the project key `GameInstanceClass`, or given by `EngineRuntimeContext.GameInstanceFactory` ([game-instance.md](../engine/game-instance.md)). It needs no executable of its own, unlike a subclass.
- **`GameplayExecutionPolicy`**: `CasaEngineGame.ExecutionPolicy` is settable; a world can carry its own override ([world-execution-policy.md](../engine/world-execution-policy.md)).
- **`EngineRuntimeContext`**: injected through the constructor; its asset lookups, UI factory, composition service and window input source are settable.
- **`IRuntimeViewBootstrapper`**: the interface is public, but `CasaEngineGame.RuntimeViewBootstrapper` is a get-only property assigned `DefaultRuntimeViewBootstrapper.Instance` in the constructor, and the code has no setter or constructor parameter for another one. The interface is therefore not an extension point today (a fact seen in the code, not a review finding).
- **`AssemblyManager.AssemblyLoader`**: a `Func<string, Assembly>`; the editor replaces it.
- **`IPlugin`**: one class of the gameplay DLL; the first one found is used.
- **`.casaplugin`**: a plugin listed by the project, with `IPluginWithContext`, `IPluginWithShutdown` and `IPluginAssetRegistry` ([project-plugins.md](../engine/project-plugins.md)).
- **`ILogger`** and `Logs.AddLogger`.
- **Game components**: add one to `Game.Components` and give it an `UpdateOrder` or `DrawOrder` from the enums; a new enum value goes at the end to keep existing values stable. A component that implements `IGameComponentResizable` receives `OnScreenResized`.
- **Window-level UI**: `SetWindowUI`, `ClearWindowUI`.

## Performance constraints

- `CasaEngineGame.Update` and `Draw` walk lists kept from one frame to the next: the snapshot of the views, the worlds that have a UI, and the updateables and drawables ordered by a stable insertion sort (`CollectUpdateables`, `CollectDrawables`), so equal orders keep the order of registration. After the first pass the ordering allocates nothing (test `GameComponentOrderTests`); the rest of the two methods was not measured.
- What follows the rule: `RebindViewsOfInactiveCameras` reads a count when nothing is marked; `ActiveCameraSearch` allocates nothing; the virtual resolution is composed once per world load; `PhysicsSystemComponent` reuses `_worldsToUpdate`, though its `Contains` is linear and `GetOrCreateContext` is a dictionary lookup per world per frame.
- `OnScreenResized` allocates a list per call; it runs on resizes, not per frame.
- `Logs.Write*` takes a built string: interpolation at the call site costs even when the verbosity drops the level. `Update` and `Draw` record their cost in `DebugOverlay` through `Stopwatch.GetTimestamp`, in a `finally`.
- A world change is the expensive moment: `CollectUnreferenced`, `LoadCopy`, `LoadContent`, views, then the load-time discard hides it from the game clock.
- When `DisplayPhysics` is true, the physics debug display prepares lines before every view; it is false by default.

## Patterns in use

- **Composition root**: `CasaEngineGame.Initialize` builds the components and wires them.
- **Deferred request**: world changes are stored in `_worldToLoad`, `_isNewWorld` and `_worldToResume` and applied at one point of the frame (`UpdateWorld`).
- **Policy object**: `GameplayExecutionPolicy` with four named instances; the loop tests `UseExternalViewManagement`.
- **Injection by delegate or interface**: `AssemblyManager.AssemblyLoader`, `EngineRuntimeContext` lookups, `IRuntimeViewBootstrapper` (not injectable, see above), and internal methods that take their game-dependent inputs as parameters because `_game` is null in tests (`OpenFirstScreen`, `ApplyWorldResume`, `DiscardLoadTime`, `ScreenGameServices`, the second `BootstrapViews`).
- **Static singletons**: `GameSettings`, `EngineEnvironment`, `Logs`, `DefaultRuntimeViewBootstrapper.Instance`.
- **Observer**: the events listed above.
- **Component order by enum**: `ComponentUpdateOrder` and `ComponentDrawOrder`.
- **Duplicates listed by the review**, stated as facts:
  - the hot-reload traversal is written twice, plus a narrower third version for materials (`RefreshLoadedSprites`, `RefreshLoadedParticleSystems`, `RefreshLoadedStaticModelMaterials`) ([X1](../audits/retrodoc-review-application-and-game-loop.md));
  - two ways to find a camera of a world, the bootstrapper and `ActiveCameraSearch` ([X2](../audits/retrodoc-review-application-and-game-loop.md), D22);
  - `FileLogger` and `DebugLogger` repeat the same five prefixes and `Write*` methods ([X3](../audits/retrodoc-review-application-and-game-loop.md));
  - the copy of the four display settings is written three times in `CasaEngineGame` ([X4](../audits/retrodoc-review-application-and-game-loop.md));
  - `GetGameComponent<T>` and `GetDrawableGameComponent<T>` ([X5](../audits/retrodoc-review-application-and-game-loop.md));
  - `CasaEngineGame` redoes the update and draw ordering of MonoGame by hand in two places ([C1](../audits/retrodoc-review-application-and-game-loop.md), candidate).
- **Settings read in two places**: `GameManager` reads `GameSettings.ProjectSettings` while the game loads into `RuntimeContext.ProjectSettings` ([D8](../audits/retrodoc-review-application-and-game-loop.md)).

## Related ADRs

- [ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md): reference-counted handles; unused assets freed at a world change.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): the default texture held by the game.
- [ADR-0044](../decisions/0044-runtime-save-games.md): `GameSettings.SaveGames`.
- [ADR-0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md), [ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md), [ADR-0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md): virtual resolution, world resolution, whole window.
- [ADR-0054](../decisions/0054-mgui-clip-rectangles-are-local-to-the-view.md): the device scissor reset on a window resize.
- [ADR-0070](../decisions/0070-view-layout-area-and-window-ui.md): layout area and window-level UI.
- [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md): scripts from the gameplay assembly; who registers it.
- [ADR-0078](../decisions/0078-ui-screens-declare-commands-in-data.md) and [ADR-0079](../decisions/0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md): the first screen and the screen action context built by `GameManager`.
- [ADR-0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md): the load-time discard.
- [ADR-0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md): per-world execution policy.
- [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md): the current world is cleared at close.
- [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md), [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md): sleep and resume.
- [ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md): views follow an active camera.
- [ADR-0399](../decisions/0399-a-game-instance-lives-across-worlds.md): the game instance and the host.
- [ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md): the two play modes.
- [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md): the game refuses demo worlds.
