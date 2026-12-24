# Game instance

> **Status:** Implemented
> **Verified against:** `53b16b1e5`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** The object of a game that lives from its start to its end, across worlds: how a project declares it, when the engine calls it, and how it uses the views, the player controllers, the screens, the display settings and the exit request.
> **Code:** `CasaEngine/Framework/Application/GameInstance.cs`, `GameInstanceContext.cs`, `GameStartMode.cs`, `IGameHost.cs`, `GameSession.cs`, `CasaEngineGame.cs`, `GameManager.cs`, `CasaEngine/Framework/UI/GameScreenManager.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `Projects/CasaEngine.GameInstanceSample/`

## Objective

A world and its scripts end when the world is replaced. A `GameInstance` does not: the engine creates one object per session, and the game keeps there what must outlive a world (the session, the options, the name of the player, a shared pipeline). It replaces two habits: static fields, and a subclass of `CasaEngineGame` with its own executable.

The decision is in [ADR-0399](../decisions/0399-a-game-instance-lives-across-worlds.md). The game loop around it is in [application-and-game-loop.md](application-and-game-loop.md).

The launcher, a game executable and the Play mode of the editor all create it. In the editor, `StartMode` tells whether the open world or the full game is played ([play-in-editor.md](../editor/play-in-editor.md), [ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md)).

## Declaring it

Derive a public class from `GameInstance`, with a constructor without parameters, in the gameplay DLL. Name it in the project file, by its full name:

```json
"GameplayDllName": "CasaEngine.GameInstanceSample.dll",
"GameInstanceClass": "CasaEngine.GameInstanceSample.SampleGameInstance"
```

- The name is resolved like the other script objects ([ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)). A name that is not found stops the start with a `ScriptTypeResolutionException` that names the project file.
- Without the key there is no object, and the game runs as it did before.
- An executable or a test can give the object itself with `EngineRuntimeContext.GameInstanceFactory`, which comes before the key. A factory that returns null throws an `InvalidOperationException`.

## Life cycle

| Call | When | What is ready |
| --- | --- | --- |
| `OnStart(GameInstanceContext)` | Once, at the end of `LoadContent`, before the first world is requested | The services of the game. No world and no view. |
| `OnWorldLoaded(World)` | For each world that loaded, the first included, just before `GameManager.WorldLoaded` | The world has begun play, and the views show it. The first screen of the project is not open yet. |
| `OnWorldResumed(World)` | When a sleeping world is given back by `GameManager.ResumeWorld`, just before `GameManager.WorldResumed` | The world is awake, and new views show it. |
| `OnUpdate(FrameTime)` | Once per update, last: after the world, the components and the interface | Everything. Still called when `TimeScale` is zero. |
| `OnShutdown()` | Once, after the current world is cleared and before the services are released | The services. The current world is already cleared. |

`GameInstance.Game` is set before `OnStart`. Any code of the game reads the object with `CasaEngineGame.GameInstance`.

`OnStart` receives a `GameInstanceContext`: `Game`, `LaunchArguments` ([launch-arguments.md](launch-arguments.md)), `ProjectPath`, `StartMode` (`FullGame` or `OpenWorld`) and `IsInEditor`. With the launcher the mode is always `FullGame` and `IsInEditor` is false.

A world asked for in `OnStart` with `GameManager.SetWorldToLoad` replaces the `FirstWorldLoaded` of the project. From `Projects/CasaEngine.GameInstanceSample/SampleGameInstance.cs`:

```csharp
protected override void OnStart(GameInstanceContext context)
{
    // The world open in the editor is played alone, without the menu.
    _opensMenu = context.StartMode == GameStartMode.FullGame;

    var screens = Game.GameManager.ScreenManager;
    screens.RegisterFactory(MenuState, () => new MenuScreen(
        onPlay: screens.ClearState,
        onOptions: () => screens.TransitionTo(OptionsState),
        onQuit: Game.RequestExit));
    screens.RegisterFactory(OptionsState, () => new OptionsScreen(
        PlayerDisplayName,
        Game.GetDisplaySettings(),
        onNameChanged: Rename,
        onDisplayChanged: settings => Game.ApplyDisplaySettings(settings, persistToProjectSettings: false),
        onBack: () => screens.TransitionTo(MenuState)));

    if (_opensMenu && FindWorldArgument(context.LaunchArguments) is { } world)
    {
        Game.GameManager.SetWorldToLoad(world + ".world");
    }
}
```

A world asked for in `OnWorldLoaded` or `OnWorldResumed` replaces the one just given: its event is not raised, the first screen waits for the world that stays, and a loaded world that is replaced gets no update.

### Errors

- An exception in `OnStart` stops the start: `OnShutdown` is called, then the exception goes up. `OnShutdown` must therefore accept an object that is only partly started.
- An exception in `OnShutdown` is logged, and the close goes on.
- With the launcher, any other exception that leaves an update, or the load of the first world, ends the game: the current world is cleared, `OnShutdown` is called once, and the exception goes up unchanged. Under a host the exception goes up, and the host ends the session.

## Views

`GameManager.GameViews` is the list of the views that show the game: every view when the game owns its window. Each world gives views with their default look, so a game sets its pipeline, its clear color or its debug overlay in `OnWorldLoaded`, and in `OnWorldResumed` if it puts worlds to sleep.

`GameManager.CreateGameView(ViewDefinition)` adds a view (a second scene, a part of the screen). The engine removes it at the next world, loaded or resumed. See [cameras-and-views.md](cameras-and-views.md).

## Player controllers

`World.AddPlayerController` adds a controller made by the game: it receives the input of its player and, when the world is the current one, a view. The game possesses the pawn itself. See [gameplay-possession.md](gameplay-possession.md). From `OnWorldLoaded` of the sample:

```csharp
foreach (var view in Game.GameManager.GameViews)
{
    view.Pipeline = _sky;
}

_controller = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One } };
world.AddPlayerController(_controller);
if (FindEntity(world, PlayerName) is { } pawn)
{
    _controller.Possess(pawn);
}
```

## Screens

`GameManager.ScreenManager` holds named states: `RegisterFactory(state, factory)` in `OnStart`, then `TransitionTo(state)` and `ClearState()`. A transition without target views opens its screen in every view of `GameViews`. `UnregisterFactory` removes one state.

The interface of a view goes with the view: after a world change no screen of the previous world is open, `CurrentState` is null, the factories stay, and a status screen is pushed again in `OnWorldLoaded`.

A screen that leaves the stack gives the keyboard back: to the element of a remaining screen that had the focus when it was pushed, or to the game when there was none. While an element of the interface has the focus, `PlayerInput` reads no key.

## Window, display settings and exit

A game does not test where it runs. These members of `CasaEngineGame` read the host when there is one, and the window of the game otherwise:

| Member | Without a host | Under a host |
| --- | --- | --- |
| `RequestExit()` | Closes the game (`Game.Exit`) | Asks the host to end the session, after the current update |
| `HostWindow`, `IsGameActive`, `GameScreenBounds` | The window of the game, its focus, its whole surface | The window of the host, its focus, the rectangle of the game in it |
| `ApplyDisplaySettings` | Changes the device; writes the project settings when asked | Keeps the values and logs one line; the window, the device and the project do not change |
| `GetDisplaySettings`, `SaveDisplaySettings` | The real settings | The values kept, those of the project at first |

Call `RequestExit()`, not `Game.Exit()`. The `quit` action of a data-driven screen uses it.

## Shutdown

With the launcher, `UnloadContent` clears the current world, then calls `OnShutdown`, then releases the services. The object releases what it holds, including a world it put to sleep: the engine clears only the current one ([ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md)).

```csharp
protected override void OnShutdown()
{
    // The engine clears the world, the screens and the views. The start may have failed: nothing here needs it.
    _controller = null;
    _status = null;
    _sky?.Dispose();
    _sky = null;
    Logs.WriteInfo($"Sample: shut down after {EnteredWorlds} worlds.");
}
```

Under a host the process goes on. The end of the session (`GameSession`, internal) clears the world, closes the screens of the views of the game, calls `OnShutdown`, then gives the services back: the views of the game, the states of the screen manager, the window interface, the screen effect, the frozen frame, the screen transition, the scrolling and cellular layers, the effect quads, the screen feedback, the time scale, the volumes and the mouse cursor. The worlds the game replaced and did not clear are cleared after `OnShutdown`, and the vibration of the pads and the music of `MediaPlayer` stop. Each step runs even when another one failed. The mutes of the buses (the Editor bus excepted), of `MediaPlayer` and of the project are given back too ([ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md)).

## Static fields

Keep the state of a session in the game instance or in a world, never in a static field. With the launcher the process ends with the game and a static field looks harmless. Under a host it survives, and the next session finds the old values. The engine resets nothing in a gameplay assembly. A static field may hold a cache of data that never changes.

## Sample

`Projects/GameInstanceSample` (data) and `Projects/CasaEngine.GameInstanceSample` (code) show the whole: two worlds, a menu, options, a sky pipeline on the views, a controller made by code, and a count of the worlds entered that survives the changes.

```text
dotnet run --project CasaEngine.Launcher -- Projects/GameInstanceSample/GameInstanceSample.json
dotnet run --project CasaEngine.Launcher -- Projects/GameInstanceSample/GameInstanceSample.json --world BlueWorld
```

Build `CasaEngine.MonoGame.sln` first: the DLL is not versioned.

What was run: the sample with the launcher (the menu shows, `--world BlueWorld` starts in the blue world), and with a copy of the launcher that receives scripted mouse and keyboard input (play, move, change world twice, options, quit). On 2026-12-24 an agent played it in the editor with the same kind of scripted input: both modes, two sessions in a row with an unsaved world, the menu with the mouse and the keyboard, a name typed in the options, a window size, pause and Quit. Nobody has tried it with a real mouse and keyboard. Tests: `CasaEngine.Tests/Application/GameInstance*Tests.cs`.

## Limits

- There is no call before a world is unloaded: `OnEndPlay` of its scripts covers it. There is no draw call either.
- There is one game instance per session. A plugin that needs its own object keeps it itself.
- `GameManager.UpdateWorld` reads `FirstWorldLoaded` and `FirstScreenName` from the static `GameSettings`, but `GameInstanceClass` is read from the `RuntimeContext`. They agree when the context comes from `GameSettings.CreateRuntimeContext()`, as in the launcher.
