# Application and game loop

> **Status:** Implemented
> **Verified against:** `1e22b3597`; a world given after a name against `7ce579df5` + this change; draw errors and an unknown world name against `e249e3dc2` + this change; scripts that fail while editing against `4ad79fe46` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a CasaEngine game starts, which project file and settings it reads, what happens in one frame, how a world is loaded, replaced, put to sleep and resumed, which execution policy decides what runs, how the gameplay DLL and its plugin are loaded, and how the log works.
> **Code:** `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine/Framework/Application/GameManager.cs`, `CasaEngine/Framework/Application/GameplayExecutionPolicy.cs`, `CasaEngine/Framework/Application/EngineRuntimeContext.cs`, `CasaEngine/Framework/Application/GameSettings.cs`, `CasaEngine/Framework/Application/LoadTimeDiscard.cs`, `CasaEngine/Framework/Application/ComponentOrder.cs`, `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs`, `CasaEngine/Engine/Plugins/AssemblyManager.cs`, `CasaEngine/Engine/Plugins/IPlugin.cs`, `CasaEngine/Engine/Plugins/ScriptAssemblyHost.cs`, `CasaEngine/Engine/Environment/EngineEnvironment.cs`, `CasaEngine/Core/Logging/`, `CasaEngine.Launcher/Program.cs`

The defects quoted below (D numbers) come from the review [retrodoc-review-application-and-game-loop.md](../audits/retrodoc-review-application-and-game-loop.md). Each one was read again in the code for this document. Nothing is corrected by it. What concerns the game instance and the host was written against `53b16b1e5`; the rest was not read again then. No OpenSpec spec covers this system. How the pieces fit inside is in the architecture document [application-and-game-loop.md](../architecture/application-and-game-loop.md).

## Objective

`CasaEngineGame` is the game class of the engine: a MonoGame `Game` that reads a project file, creates the engine components (rendering, input, physics, audio, overlays), loads the first world and runs it frame after frame. `GameManager` is the object a game uses to change world, to read the current world and to open screens. The settings classes describe the project, the plugin classes load the gameplay DLL, and `Logs` writes the journal.

This document is for the person who makes a game with the engine: how to start one, what the project file says, what one frame does, and how to change world.

## Concepts

| Term | Meaning | Type and file |
|---|---|---|
| Game | The MonoGame `Game` subclass that owns every engine component and the content managers | `CasaEngineGame`, `CasaEngine/Framework/Application/CasaEngineGame.cs` |
| Game manager | The world holder of the game: the current world, the pending world change, the views, the first screen, the time scale | `GameManager`, `CasaEngine/Framework/Application/GameManager.cs` (reached as `CasaEngineGame.GameManager`) |
| Project file | A JSON file (for example `Projects/BufferedResolutionSample/BufferedResolutionSample.json`) that names the first world, the window and the gameplay DLL | `ProjectSettings` and `ProjectSettingsHelper`, `CasaEngine/Framework/Configuration/Project/` |
| Runtime context | The object that carries the project settings, the project folder and the asset lookups for one game; injectable | `EngineRuntimeContext`, `CasaEngine/Framework/Application/EngineRuntimeContext.cs` |
| Global settings | Static holders: the project settings, the assembly manager, the graphics settings, the physics settings and the save games | `GameSettings`, `CasaEngine/Framework/Application/GameSettings.cs` |
| Execution policy | A set of booleans that says what a game runs (scripts, `BeginPlay`, physics, window management, refusal of demo worlds) | `GameplayExecutionPolicy` and `GameplayExecutionPolicies`, `CasaEngine/Framework/Application/GameplayExecutionPolicy.cs` |
| View bootstrapper | The object that builds the views of a world just loaded | `IRuntimeViewBootstrapper`, `DefaultRuntimeViewBootstrapper` |
| Gameplay DLL | The assembly of your scripts, named by `GameplayDllName` | loaded by `AssemblyManager` |
| Plugin | The class of the gameplay DLL that implements `IPlugin`; its `Initialize()` runs once after the DLL loads | `CasaEngine/Engine/Plugins/IPlugin.cs` |
| Project plugin | A folder with a `.casaplugin` manifest, listed by the `Plugins` key of the project; it has a module for the game and, optionally, one for the editor | `PluginManager`, [project-plugins.md](project-plugins.md) |
| Journal | The static log of the engine, with a verbosity and a list of loggers | `Logs`, `CasaEngine/Core/Logging/Logs.cs` |

A world is one `.world` asset. The game has exactly one current world at a time (`GameManager.CurrentWorld`). The world itself is described in [entity-component-lifecycle.md](entity-component-lifecycle.md).

## Features

- Start a game from a project file (`CasaEngineGame` constructor, `Initialize`, `LoadContent`).
- Read the project settings and the `AssetInfos.json` catalog that sits next to the project file (`ProjectSettingsHelper.Load`).
- Open a window with the size, full-screen, vertical sync, title, resizing, fixed step and mouse visibility the project asks for.
- Fit a fixed virtual resolution into the window (`VirtualResolution` key; the modes and their rules are in [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) and the ADR listed under Links).
- Load the first world by name, replace it by name or by a ready-made `World`, and give a sleeping world back (`SetWorldToLoad`, `ResumeWorld`, `RestoreWorld`).
- Raise `WorldLoaded`, `WorldChanged` and `WorldResumed`.
- Open the project's first screen once, after the first world is loaded.
- Scale the world time (`GameManager.TimeScale`).
- Pause, step or slow the simulation apart from `TimeScale` (`CasaEngineGame.SimulationClock`): `Pause`, `Resume`, `RequestSteps`, `Speed` (0.05 to 1), `IsNextFrameHalted`, `IsFrameHalted`, `PausedChanged`.
- Keep the time a world takes to load off the game clock (`LoadTimeDiscard`).
- Choose what runs through five named execution policies.
- Create the game instance of the project, which lives across worlds ([game-instance.md](game-instance.md)).
- Ask for the end of the game with `CasaEngineGame.RequestExit()`, wherever it runs.
- Load the gameplay DLL, create the first `IPlugin` it holds and call `Initialize()`.
- Load the plugins that the project lists, before the gameplay DLL ([project-plugins.md](project-plugins.md)).
- Write a journal to the debug output and to a file, filtered by verbosity.
- Install a window-level UI that belongs to no view (`SetWindowUI`, `ClearWindowUI`).
- Read and apply the display settings (`GetDisplaySettings`, `ApplyDisplaySettings`).

## Prerequisites

- A project file (JSON) with the five keys that are read without a default: `WindowTitle`, `ProjectName`, `FirstScreenName`, `FirstWorldLoaded` and `GameplayDllName` (see Configuration). The keys must be present; their values may be empty strings.
- `AssetInfos.json` in the folder of the project file. If the file is missing, `ProjectSettingsHelper.Load` returns without loading a catalog and without a message.
- A `.world` asset of the catalog named by `FirstWorldLoaded` (the lookup is `AssetCatalog.GetByFileName`).
- A content folder: by default `Content` next to the executable, or the folder given as the second command-line argument (see Visible lifecycle). `CasaEngineGame.Initialize` loads the built-in tonemap, bloom, FXAA, SSAO and image-based-lighting effects from it, and reads `Fonts/LiberationSans-Regular.ttf` in it, the default font of game text.
- If `GameplayDllName` is set: the DLL in the project folder (the path is `EngineEnvironment.ProjectPath` combined with the name).
- If `FirstScreenName` is set: a UI screen asset of that id or name, and a view that hosts a UI when the world is loaded.

## Configuration

### The project file

The reader is `ProjectSettingsHelper.Load`. The writer is `ProjectSettingsJsonWriter.Save`, in `CasaEngine.EditorServices/Configuration/`: a game reads the project file and does not write it ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)). A trimmed example, `Projects/BufferedResolutionSample/BufferedResolutionSample.json`:

```json
{
  "WindowTitle": "Buffered Resolution Sample",
  "ProjectName": "BufferedResolutionSample",
  "FirstScreenName": "Title",
  "AllowUserResizing": true,
  "IsFixedTimeStep": false,
  "IsMouseVisible": true,
  "FirstWorldLoaded": "TitleWorld.world",
  "GameplayDllName": "",
  "ExternalToolsDirectory": "ExternalTools",
  "VirtualResolution": { "Width": 320, "Height": 180, "Mode": "IntegerFit", "ScaleUI": true },
  "DebugIsFullScreen": false,
  "DebugHeight": 540,
  "DebugWidth": 960,
  "VSyncEnabled": true
}
```

| Key | Type | Default (in `ProjectSettings`) | What the game does with it |
|---|---|---|---|
| `WindowTitle` | string | `Game name undefined` | Window title. Required key. |
| `ProjectName` | string | `Project name undefined` | Name of the project. Required key. |
| `FirstScreenName` | string | empty | Id or name of the screen opened once after the first world loads. Empty opens nothing. Required key. |
| `AllowUserResizing` | bool | false | Window can be resized by the user. |
| `IsFixedTimeStep` | bool | false | MonoGame `IsFixedTimeStep`. |
| `IsMouseVisible` | bool | false | MonoGame `IsMouseVisible`. |
| `FirstWorldLoaded` | string | empty | File name of the world loaded first. Required key; an empty value stops the start (see Common errors). |
| `GameplayDllName` | string | empty | File name of the gameplay DLL; empty loads nothing. Required key. |
| `Plugins` | array | empty | The plugins of the project, each with `Path` and `Enabled` ([project-plugins.md](project-plugins.md)). Loaded before the gameplay DLL. Optional. |
| `GameplayCsprojName` | string | empty | Path of the gameplay csproj, used by the editor to rebuild the DLL on Play. Optional. |
| `GameInstanceClass` | string | empty | Full name of the class, from the gameplay DLL or from a plugin, that lives from the start to the end of the game ([game-instance.md](game-instance.md)). Empty creates nothing; a name that is not found stops the start. Optional. |
| `DialogueScreenAsset` | string | empty | Screen asset that replaces the built-in dialogue box. Optional. |
| `UIInputMapping` | string | empty | Buttons mapping asset the UI reads its navigation from. Optional, no editor UI. |
| `ExternalToolsDirectory` | string | `ExternalTools` | Folder of external tools. Optional. |
| `IsAudioMuted` | bool | false | Mutes the master bus. Absent means false. |
| `IsMasterLimiterEnabled` | bool | null (limiter on) | Master limiter. Absent means null. |
| `AudioMixerAsset` | string | empty | Mixer asset id or name. Absent means the default mixer. |
| `AudioBackend` | string | null | `Software` or `MonoGame`, case-insensitive; any other value, or a number, logs a warning and is ignored. The environment variable `CASAENGINE_AUDIO_BACKEND` overrides it (property comment). |
| `VirtualResolution` | object | null | `Width` and `Height` (positive integers), optional `Mode` (`IntegerFit`, `BufferedIntegerFit`, `BufferedFit`, `NativeFit`) and optional boolean `ScaleUI`. A wrong type or an unknown mode throws `InvalidDataException`. Absent means no virtual resolution. `ReadVirtualResolution` reads `Mode` with `(string)declaration["Mode"]` and `Enum.TryParse`; it does not reject a numeric `Mode`, unlike `ReadAudioBackend`, and no test covers it. Whether a numeric value loads without error was not verified ([the review](../audits/retrodoc-review-application-and-game-loop.md), D23). |
| `DebugWidth`, `DebugHeight` | int | 1024, 768 | Back buffer size. |
| `DebugIsFullScreen` | bool | false | Full screen. |
| `VSyncEnabled` | bool | true | Vertical sync. |

A key that is optional and absent takes the default of the table, never the value the previous project left. The player settings file (`CasaEngineGame.LoadDisplaySettings`) is applied after the project file, so its values still win. A required key that is missing throws an exception that does not name the key (D9). `Save` writes `GameplayCsprojName`, `GameInstanceClass`, `Plugins`, `DialogueScreenAsset`, `UIInputMapping`, the audio keys and `VirtualResolution` only when they are set.

The `Debug*` and `VSyncEnabled` keys exist only when the `FINAL` symbol is not defined. No project file of the repository defines `FINAL` (D10, see Limitations).

### Where the settings live

`CasaEngineGame` reads its settings from `RuntimeContext.ProjectSettings`. Without an injected context the game takes `GameSettings.CreateRuntimeContext()`, which carries the static `GameSettings.ProjectSettings`. `GameSettings` also holds `AssemblyManager`, `GraphicsSettings` (sprite batch states, read by `Renderer2DComponent`), `PhysicsEngineSettings` and `SaveGames` (see [save-games.md](save-games.md)).

### The project folder

`EngineEnvironment.ProjectPath` is a static string, set to the current directory at start. `ProjectSettingsHelper.Load` sets it to the folder of the project file, and `AssemblyManager.Load` combines it with the DLL name. `EngineEnvironment.ResolveProjectPath(path)` returns the current directory when the path is null or blank.

### The execution policy

`CasaEngineGame.ExecutionPolicy` (default `GameplayExecutionPolicies.Runtime`) decides what the game runs. The five named policies and the editor use of each:

| Policy | Window and views | Scripts, `BeginPlay`, player controllers | Physics engine | Demo worlds | Used by |
|---|---|---|---|---|---|
| `Runtime` | managed by the game | yes | steps | refused | the standalone game (default) |
| `EditorPreview` | managed by the editor | no | no | loaded | the editor in edit mode (`CasaEngine.Editor/GameEditor.cs`) |
| `EditorSimulation` | managed by the editor | yes | steps | loaded | the editor in Play, open world (`CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs`) |
| `EditorFullGame` | managed by the editor, with the screens and the interface mapping of the game | yes | steps | refused | the editor in Play, full game ([ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md)) |
| `EditorLivePreview` | managed by the editor | no | does not step (the driver of the world steps it) | loaded | a world given it as `World.ExecutionPolicyOverride` |

The full table of booleans, the per-world override and the reasons are in [world-execution-policy.md](world-execution-policy.md). `UseExternalViewManagement` is the boolean that matters most for the loop: when true, the game does not set the window up, does not build views, does not open the first screen and does not request the first world.

## Required components

Not applicable: the system has no entity component. The game components it creates itself (renderers, input, physics, audio, overlays) are listed with their update and draw order in the architecture document.

## Visible lifecycle

### Start

1. The host creates the game: `new CasaEngineGame(projectFileName, runtimeContext: ...)`. The constructor reads no file. It registers a handler for unhandled exceptions, takes the runtime context, builds the `GameManager`, and, without an external graphics device, sets the preferred back buffer from the project settings.
2. `Run()` (MonoGame) calls `Initialize`. It loads the project file and the catalog, applies the window settings, creates the engine components and the render pipeline, loads the built-in effects, registers the asset loaders, applies the project mixer and reads the UI input mapping. The content folder is `ContentPath`, which is the second command-line argument when there is one, otherwise `Content` next to the executable. The first command-line argument is stored but nothing reads it back (D11).
3. `LoadContent` creates the 128x128 orange default texture, calls the virtual `LoadContentPrivate()` (empty, for a subclass), then `GameManager.EndLoadContent()`. When the game manages its own window (not under external view management) and has no current world and no pending one, `EndLoadContent` asks for the world named by `FirstWorldLoaded`. Between the two calls the game creates its game instance, if the project has one, and calls `OnStart`, which may ask for another world ([game-instance.md](game-instance.md)).
4. The first `Update` loads that world (see below). `Draw` clears the screen to black while the game has no view.

### One frame

`CasaEngineGame.Update`, in this order:

1. `LoadTimeDiscard.UpdateStarting()`.
2. The window input is captured for the frame, when the input source captures automatically. `SimulationClock.BeginFrame` then gives the time of the frame: the one of MonoGame while the clock never paused nor slowed.
3. `PreviewUpdate` is raised (the UI hosts refresh their input).
4. Every view's UI runtime is updated, then the window-level UI, then `UpdateWorldUI` runs on each world shown by a view and on the current world.
5. `GameManager.UpdateWorld`: a pending world change is applied (see below), then the world time advances (`TimeScale`), then `World.Update` runs the entities and their scripts (when the policy allows it), then views whose camera went inactive are given another camera.
6. The game components are updated by their `UpdateOrder` (`base.Update`, or the game's own sort when the editor manages the views).
7. `EndUpdate` is raised, then `FrameComputed`.
8. `GameInstance.OnUpdate` is called, when there is a game instance.

While the clock holds the frame (paused, no step), the interfaces of the game views, of the window and of their worlds, the world update and `GameInstance.OnUpdate` are skipped, a world already asked for is still loaded, and the components receive a zero elapsed time. A step runs one update of the fixed physics step, with exactly one physics step when `TimeScale` is 1. A subclass that does work in its own `Update` reads `IsNextFrameHalted` before `base.Update`.

`CasaEngineGame.Draw`:

1. Components whose draw order is below `ComponentDrawOrder.MeshComponent` draw (the debug and GUI-begin components).
2. The virtual-resolution bands are cleared to black first, when they apply. The render pipeline then draws every view (with no view, the screen is cleared to black). Before each view, the physics debug lines (when turned on) and the lens-flare state are prepared.
3. `AfterRenderPipeline` runs (a virtual hook for a subclass), then the components whose draw order is `MeshComponent` or above draw.
4. The window-level UI draws last.

After the frame is presented, `LoadTimeDiscard.FramePresented()` runs.

### Changing world

A request by name (`SetWorldToLoad(string)`) or a `ResumeWorld` does not change the world during the call; the change happens in the next `UpdateWorld`. `SetWorldToLoad(World)` and `RestoreWorld` change `CurrentWorld` during the call (D2, see Limitations).

- `SetWorldToLoad(string worldFileName)` loads the `.world` of that file name. The manager clears the world it replaces and loads the new one from the catalog. It throws when the current world is asleep.
- `SetWorldToLoad(World world)` installs a world you built or loaded. The manager does not clear the world it replaces: you keep it and clear it yourself.
- `ResumeWorld(World world)` gives back a world you put to sleep (`World.Sleep()`), without `LoadContent`, `BeginPlay`, `WorldLoaded` or the first screen. It raises `WorldChanged`, calls `GameInstance.OnWorldResumed`, then raises `WorldResumed`. When the game has asked for another world by the end of `OnWorldResumed`, `WorldResumed` is not raised: this world is already left.
- `RestoreWorld(World world)` reinstalls an already loaded world at once, without loading or `BeginPlay`. The editor uses it after a Play session.

When a pending change starts, the manager frees the assets nobody holds (and logs `World change: <n> unreferenced asset(s) freed.`). For a new world it then puts the world's virtual resolution in force, clears the views, calls `World.LoadContent`, builds the views with the view bootstrapper, assigns views to players, calls `World.BeginPlay`, raises `WorldChanged`, calls `GameInstance.OnWorldLoaded`, raises `WorldLoaded`, opens the first screen (once, on the first world only) and starts the discard of the load time. When the editor manages the views, the clearing of the views, the view bootstrapper, the first screen (except under `EditorFullGame`) and the discard of the load time are skipped; the other steps still run. The views a game made with `GameManager.CreateGameView` are always removed. When the game has asked for another world by the end of `OnWorldLoaded`, `WorldLoaded` is not raised and the first screen does not open for this world: the first screen waits for the next one.

The default bootstrapper builds one view, `Default view`, with the clear colour `CornflowerBlue`, over the first camera found on the entities of the world, or over a default camera when there is none. With a virtual resolution the view is the fitted image, or a render target of the virtual size in a buffered mode.

### Load time

`LoadTimeDiscard` drops the time a world takes to start: the first frame of a world runs at time zero, the second takes at most one normal step, and what the load, the draw and the presentation took is dropped. It is active only in the runtime (not under external view management), so the fade of a first screen is not eaten by the load. The rule behind it is in [ADR-0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md).

### Close

On `UnloadContent` the game clears the current world once (a failure is logged and does not stop the close), before the audio, physics and renderers are released ([ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)). A current world replaced by another `World`, by a resume or by a restore is yours to clear; a request by name clears the current world itself. In the Play mode of the editor, the end of the session clears the ones you left. `GameInstance.OnShutdown` is called just after the current world is cleared.

## C# usage

Namespaces: `CasaEngine.Framework.Application` (`CasaEngineGame`, `GameManager`, `GameSettings`, `GameplayExecutionPolicies`), `CasaEngine.Framework.Configuration.Project` (`ProjectSettings`), `CasaEngine.Engine.Plugins` (`IPlugin`, `AssemblyManager`), `CasaEngine.Core.Logging` (`Logs`).

### Start a game

From `CasaEngine.Launcher/Program.cs`, `Program.Main`:

```csharp
Logs.AddLogger(new DebugLogger());
Logs.AddLogger(new FileLogger(logFile));   // see "The log of the launcher" below
Logs.Verbosity = LogVerbosity.Trace;       // Info in a build without the debug tools

var projectFileName = args[0];

EngineEnvironment.ProjectPath = Path.GetFullPath(Path.GetDirectoryName(projectFileName));
var runtimeContext = GameSettings.CreateRuntimeContext();
runtimeContext.UIViewRuntimeFactory = new MguiViewRuntimeFactory();

using var game = new CasaEngineGame(projectFileName, runtimeContext: runtimeContext);
game.Run();
```

With a `Game/project.json` beside the executable, the launcher opens it instead and gives every argument to the game ([launch-arguments.md](launch-arguments.md)). Otherwise run it with the project file as first argument, and the content folder as an optional second one (the arguments are read from `Environment.GetCommandLineArgs()` in `Initialize`, where index 0 is the executable).

### The log of the launcher

The launcher writes `%LOCALAPPDATA%\<ProjectName>\Logs\log.txt`, beside the save games, and replaces it at each start ([ADR-0601](../decisions/0601-the-launcher-takes-the-project-beside-it-and-logs-in-the-users-folder.md)). A project whose `ProjectName` is missing or cannot name a folder (1 to 64 ASCII letters, digits, spaces, `_` and `-`) logs under `%LOCALAPPDATA%\CasaEngine\Logs`, with a warning that says so. The log of the previous start is kept once, as `log.previous.txt` beside it. A log stops at 10 million characters, with a last line that says so. `CASAENGINE_LOG_FILE` gives the file instead, for tools and trials. The path is written to the debug output at start. A log that cannot be created or written stops nothing: a second copy of a running game runs without a log. A launcher built without the debug tools logs from `Info`, one built with them logs every message.

When the game does not start or stops on an error of its main thread, and when no project is found, the launcher logs it and shows a message box with the log file; the exit code does not change. Set `CASAENGINE_NO_ERROR_DIALOG=1` in any automatic launch (`CASAENGINE_LOG_FILE` and `CASAENGINE_DEBUG_REMOTE=1` silence the box too).

### Build the first world in code

`Projects/SandBoxGame/SandBoxGame.cs` derives from `CasaEngineGame`, overrides `LoadContent`, builds a `World` and hands it over (the body of its `LoadContent`, shortened to show the two calls; in the source `SetWorldToLoad` is at the start of the method and `base.LoadContent()` near its end):

```csharp
var world = new World();
GameManager.SetWorldToLoad(world);   // first: the world must be installed before base.LoadContent()
// ... entities are added to the world
base.LoadContent();                  // GameManager.EndLoadContent runs here
```

The world must be installed before `base.LoadContent()`. `EndLoadContent` asks for `FirstWorldLoaded` only when `CurrentWorld` is null, and the sample relies on `SetWorldToLoad(World)` changing `CurrentWorld` during the call ([the review](../audits/retrodoc-review-application-and-game-loop.md), D2, D24). If `base.LoadContent()` runs first, `EndLoadContent` either throws `FirstWorldLoaded is undefined` or leaves a world name pending, which a world given afterwards cancels.

The sample also calls `world.LoadContent(this)` after `base.LoadContent()` (`SandBoxGame.cs`). The call is redundant: `SetWorldToLoad(World)` marks the world as new, and the manager calls `World.LoadContent` again at the first `UpdateWorld`, so the world is loaded twice ([the review](../audits/retrodoc-review-application-and-game-loop.md), D25).

### Change world by name

From `CasaEngine.Tests/Application/GameManagerWorldLoadTests.cs`, `UpdateWorld_WithWorldPathMissingFromTheCatalog_ThrowsAndNamesThePath` (shortened), which tests the failure of an unknown name:

```csharp
var gameManager = new GameManager(null);
gameManager.SetWorldToLoad(missingWorldPath);
// the next UpdateWorld throws an InvalidOperationException that names the path
gameManager.UpdateWorld(new GameTime());
```

In a running game you call `game.GameManager.SetWorldToLoad("Level2.world")` from gameplay code, or let a screen action or the `ChangeWorld` cutscene action do it.

### Put a world to sleep and resume it

From `CasaEngine.Demos/Demos/WorldResumeDemo.cs`, `Leave`, `Return` and `OnWorldResumed` (shortened and joined):

```csharp
worldA.Sleep();                                   // you own A while B plays
_worldB = CreateWorldB(game);                     // loaded by you, not by name
game.GameManager.SetWorldToLoad(_worldB);
// ... later
_game.GameManager.ResumeWorld(_worldA);           // deferred: A is current at the next update
// in the WorldResumed handler:
_worldB?.Clear();                                 // the manager never clears the world it replaces
```

The sequence and its ownership rules are explained in [entity-component-lifecycle.md](entity-component-lifecycle.md). The screens opened on the views of A are gone with those views: open them again in a `WorldResumed` handler.

### Events

`GameManager.WorldLoaded` (a new world is ready, views built), `GameManager.WorldChanged` (any change, including `RestoreWorld`), `GameManager.WorldResumed`. `CasaEngineGame.PreviewUpdate` and `EndUpdate` bracket `Update`.

### The gameplay plugin

From `Projects/CasaEngine.RPGDemo/Plugin.cs`:

```csharp
public class Plugin : IPlugin
{
    public void Initialize()
    {
    }
}
```

`AssemblyManager.Load` loads the DLL, registers it so that scripts are created by their full type name (see [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)), takes the first type that implements `IPlugin` and calls `Initialize()` once. A second plugin type in the same DLL is not used. When the DLL has none, a warning is logged and the scripts still work.

A project with an enabled entry in `Plugins` goes through `PluginManager` instead: it loads the plugins, then this DLL when there is one, all in one load context. See [project-plugins.md](project-plugins.md).

### The journal

`Logs` writes through the loggers you add (`Logs.AddLogger`). `DebugLogger` writes to the debug output, `FileLogger(fileName)` creates the file and its folder (an existing file is overwritten) and flushes at each line. It never stops the game: a file that cannot be created or written leaves the logger silent, with one message in the debug output. The verbosity is `Logs.Verbosity`, from `Trace` to `Error`, and `None` silences everything; the default is `Debug`. Methods: `WriteTrace`, `WriteDebug`, `WriteInfo`, `WriteWarning`, `WriteError`, `WriteException`. `Logs.Close()` closes every logger (so the file of `FileLogger`) and empties the list of loggers. A game that adds no logger writes nothing.

## Verified examples

| Example | Origin | What was done |
|---|---|---|
| Start a game | `CasaEngine.Launcher/Program.cs` | Read; the project is in `CasaEngine.MonoGame.sln`, which built without error at `8ae432136` (no code changed since); not run |
| Build the first world in code | `Projects/SandBoxGame/SandBoxGame.cs` | Read, not run |
| Change world by name | `CasaEngine.Tests/Application/GameManagerWorldLoadTests.cs` | Run in the test pass below |
| Sleep and resume | `CasaEngine.Demos/Demos/WorldResumeDemo.cs` | Read, not run; tests of the same sequence are in `CasaEngine.Tests/Application/GameManagerResumeWorldTests.cs` and ran |
| Project file | `Projects/BufferedResolutionSample/BufferedResolutionSample.json` | Compared with `ProjectSettingsHelper.Load` |
| Plugin | `Projects/CasaEngine.RPGDemo/Plugin.cs` | Read |

Tests of the system: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Application|FullyQualifiedName~CasaEngine.Tests.Configuration|FullyQualifiedName~CasaEngine.Tests.Log"` gave 541 passed, 0 failed, 0 skipped. No demo and no game was started for this document.

## Editor integration

The editor hosts a game of its own: `HostedEditorGameAdapter` (a `CasaEngineGame`) with the `EditorPreview` policy, and `CasaEngine.Editor/GameEditor.cs` calls its `InitializeHost`, `UpdateHost` and `DrawHost`. In Play the policy becomes `EditorSimulation` or `EditorFullGame`, and `EditorGameHost` is the host of the game (see [../editor/play-in-editor.md](../editor/play-in-editor.md)). The editor sets `GameSettings.AssemblyManager.AssemblyLoader` to a shadow-copy loader so that the gameplay DLL can be rebuilt while the project is open. The hot-reload methods `ReloadMaterialAsset`, `ReloadParticleAsset`, `ReloadSpriteAsset` and `ReloadBuiltInShader` of `CasaEngineGame` have only the editor as caller (D6).

## Constraints

- `Update` and `Draw` run on the game thread. Call `GameManager` and `World` members from there.
- A world change by name or by resume is deferred to the next `UpdateWorld`: do not read the new world right after the call. `SetWorldToLoad(World)` and `RestoreWorld` change `CurrentWorld` during the call (D2, see Limitations).
- `SetWorldToLoad(string)` clears the world it replaces; the world methods that take a `World` do not. The caller owns the world it gave.
- `SetWorldToLoad(string)` throws while the current world is asleep.
- `GameManager.TimeScale` cannot be negative.
- `DisplaySettings` width and height must be positive.
- A virtual resolution cannot be combined with view layout insets.
- The project file keys keep their JSON names and types; `VirtualResolution.ScaleUI` must be a JSON boolean, and the dimensions JSON integers.
- A script type is created by its full name from the registered gameplay assembly; the DLL is looked up in the project folder.
- Add the loggers before the game starts: `Logs` has no default logger.

## Limitations

- **A world given by instance and then replaced by a name is cleared.** `SetWorldToLoad(B)` makes B current at once, so after `SetWorldToLoad("a.world")` the next update clears B like any current world replaced by name, although B was never loaded. In the other order the name is forgotten and only B loads (the last request wins).
- **`SetWorldToLoad(World)` is immediate**: it changes `CurrentWorld` during the call, unlike a request by name and unlike `ResumeWorld`, which are deferred to the next `UpdateWorld`. The new world has not received `LoadContent` when `CurrentWorld` already returns it.
- `SetWorldToLoad(World)` accepts null and fails one frame later with a `NullReferenceException`. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D17.
- `GameManager.EndLoadContent` and `GameManager.UpdateWorld` read `FirstWorldLoaded` and `FirstScreenName` from the static `GameSettings.ProjectSettings`, while the game loads the project into its `RuntimeContext`. They are the same object when the host passes `GameSettings.CreateRuntimeContext()`, as the launcher does. With another `ProjectSettings` in the context, `EndLoadContent` fails with "FirstWorldLoaded is undefined". See [the review](../audits/retrodoc-review-application-and-game-loop.md), D8.
- In a game, `Draw` catches every exception and logs each error once, told apart by type and message; a play session of the editor lets the exception out and stops Play (`GameplayExecutionPolicy.PropagatesDrawExceptions`, ADR-0503). While the editor shows a world without playing it, a script that fails to draw is put aside and the rest of the scene is drawn ([ADR-0516](../decisions/0516-a-script-that-fails-to-draw-is-put-aside-while-the-world-is-edited.md)). `Update` catches nothing.
- A missing required key of the project file throws an exception that does not name the key. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D9.
- The `FINAL` configuration does not compile: `ContentPath` and the `Debug*` and `VSyncEnabled` settings exist only without `FINAL`, and the game reads them without a guard. No project file defines `FINAL`. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D10.
- Public members without a caller in the repository, tests aside: `CasaEngineGame.Arguments`, `FrameComputed`, `LoadDisplaySettings`, `SaveDisplaySettings`, and several `GameExtension` helpers (`RemoveService`, `GetDrawableGameComponent`, `EnableAllGameComponent`, `SetEnableGameComponent`, `SetVisibleAllDrawableGameComponent`, `SetVisibleDrawableGameComponent`). A project outside the repository may use them. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D11.
- The default texture is created with mipmaps but only its first level is filled. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D12.
- The game subscribes to `AppDomain.UnhandledException` in its constructor and never unsubscribes; the handler assumes the exception object is an `Exception`. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D13.
- The default view bootstrapper takes the first camera it finds on the entities of the world without testing that it is active, and does not search child entities. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D22.
- `LoadTimeDiscard` is not applied when a world is resumed with `ResumeWorld`; the time of the resume is played by the loop. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D21.
- The physics debug display is off by default (`PhysicsDebugViewRendererComponent.DisplayPhysics` is false). Turned on, it is prepared before every view.
- `Logs` replaces its list of loggers under a lock and `FileLogger` writes each line under a lock, so threads do not mix their lines in the file. `DebugLogger` and the loggers you write guard themselves.
- A project file name given without a folder: the project folder may come out empty. The review did not check what `Path.GetDirectoryName` returns for such a name, and this document did not either. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D18.
- The hot reload of a material looks at the current world only and at the first `StaticModelComponent` of each entity, where the sprite and particle hot reload cover every world shown by a view. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D7.
- `ProjectSettingsHelper.ReadVirtualResolution` does not reject a numeric `VirtualResolution.Mode`, unlike `ReadAudioBackend`; whether such a value loads without error was not verified. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D23.
- `SandBoxGame` depends on D2: it installs its first world with `SetWorldToLoad(World)` before `base.LoadContent()`, and fixing D2 would break it. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D24.
- `SandBoxGame` loads its world twice: it calls `world.LoadContent(this)` after `base.LoadContent()`, and `GameManager.UpdateWorld` calls `World.LoadContent` again, which has no guard. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D25.
- A project loaded after another one in the same process keeps the previous asset catalog when it has no `AssetInfos.json` (`ProjectSettingsHelper.Load`). A game loads its project once; the editor loads one at each project opening. See [the review](../audits/retrodoc-review-application-and-game-loop.md), D26.
- `AssemblyManager.Load` does not throw when the DLL is missing: it logs an error and returns, and the game starts without scripts.

### Not verified

The behaviour of MonoGame itself was not read: what it does with an exception thrown by `Update`, how `Game.Update` sorts components, what the content of the mipmap levels of the default texture is. Nothing was started: no demo, no game. These points are the reason for `manual check missing` in the header.

## Performance

- `Update` and `Draw` of `CasaEngineGame` reuse their lists of views, worlds and ordered components from one frame to the next.
- A world change calls `AssetContentManager.CollectUnreferenced()` and logs one `Info` line.
- `GameManager` keeps its list of views to rebind between frames (no allocation once it has grown).
- `LoadTimeDiscard` costs nothing after the first two frames of a world.
- The `Logs.Write*` methods take a finished string: a caller that builds it with interpolation pays for it even when the verbosity drops the level.

## Common errors

| Message or symptom | Cause | Site |
|---|---|---|
| `FirstWorldLoaded is undefined` (`InvalidOperationException`) | Empty `FirstWorldLoaded`, under a policy that does not manage views externally, with no current world | `GameManager.EndLoadContent` |
| `World not found in the asset catalog: '<name>'` | `SetWorldToLoad(string)` with a name the catalog does not know; the current world is kept and the name is forgotten | `GameManager.UpdateWorld` |
| `The current world '<name>' is asleep and would be cleared ...` | `SetWorldToLoad(string)` while the current world sleeps | `GameManager.SetWorldToLoad(string)` |
| `The world '<name>' is a demo world (demo_world): the game does not load it ...` | A world flagged `demo_world` requested under `Runtime`; an error is logged when another world is current, an exception is thrown when none is | `GameManager.RefuseDemoWorld` |
| `First screen '<name>' needs an active view that hosts a UI, and there is none.` | `FirstScreenName` is set but no view hosts a UI | `GameManager.OpenFirstScreen` |
| `No buttons mapping asset '<name>' is registered in this project.` (`InvalidOperationException`, at start) | `UIInputMapping` names an asset the catalog does not hold as a buttons mapping; read during `Initialize` | `GameManager.FindButtonsMappingAsset`, called by `CasaEngineGame.LoadUIInputMapping` |
| `ScriptTypeResolutionException` that names `GameInstanceClass`, at start | The class is neither in the gameplay DLL nor in a plugin, or is not a `GameInstance` | `CasaEngineGame.CreateGameInstance` |
| `TimeScale cannot be negative.` | Negative `TimeScale` | `GameManager.TimeScale` |
| `Project setting 'VirtualResolution...` (`InvalidDataException`) | Wrong type, non-positive dimension or unknown mode | `ProjectSettingsHelper.Load` |
| `View layout insets (ADR-0070) cannot be combined with a virtual resolution (ADR-0048) ...` | A virtual resolution and layout insets together | `VirtualResolutionRuntime.ThrowIfLayoutAreaIsNotTheWindow` |
| `Project setting AudioBackend '<value>' is not a known audio backend ...` (warning) | Unknown backend name; the key is ignored | `ProjectSettingsHelper.Load` |
| `Gameplay assembly not found: <path>` (error log) | `GameplayDllName` does not exist in the project folder | `AssemblyManager.Load` |
| `Gameplay assembly '<file>' contains no IPlugin implementation.` (warning) | No `IPlugin` type in the DLL | `AssemblyManager.Load` |
| `A script assembly is already loaded: unload it before loading a new one.` | `ScriptAssemblyHost.Load` called twice without `Unload` | `ScriptAssemblyHost.Load` |
| Nothing in the journal | No logger added, or `Logs.Verbosity` above the level | `Logs` |

## Links

- Architecture: [application-and-game-loop.md](../architecture/application-and-game-loop.md).
- Review: [retrodoc-review-application-and-game-loop.md](../audits/retrodoc-review-application-and-game-loop.md).
- [game-instance.md](game-instance.md): the object of a game that lives across worlds, and what a game uses to run under a host.
- [world-execution-policy.md](world-execution-policy.md): the policy booleans and the per-world override.
- [entity-component-lifecycle.md](entity-component-lifecycle.md): component life cycle, sleep and resume of a world.
- [data-driven-screens.md](data-driven-screens.md): the first screen, `ChangeWorld` and the screen actions.
- [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md): the release of unused assets at a world change.
- [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md): demo worlds.
- [demos-main-menu.md](demos-main-menu.md): the demos application that changes world.
- [save-games.md](save-games.md): `GameSettings.SaveGames`.
- [../editor/play-in-editor.md](../editor/play-in-editor.md): the editor game and Play.
- ADR: [0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md) (asset release at a world change), [0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md) and [0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md) (virtual resolution), [0070](../decisions/0070-view-layout-area-and-window-ui.md) (window UI and layout area), [0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md) (script assembly), [0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md) (load time), [0146](../decisions/0146-a-world-can-run-under-its-own-execution-policy.md) (per-world policy), [0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md) (close), [0260](../decisions/0260-a-view-keeps-an-active-camera.md) (cameras and views), [0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) (sleep and resume), [0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md) (whole window), [0399](../decisions/0399-a-game-instance-lives-across-worlds.md) (game instance), [0400](../decisions/0400-play-the-open-world-or-the-full-game.md) (the two play modes), [0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md) (demo worlds).
