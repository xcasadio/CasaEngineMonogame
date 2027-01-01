# ADR-0330: Launch arguments reach the gameplay code through the runtime context

- **Status**: Accepted (D19 amended by [ADR-0400](0400-play-the-open-world-or-the-full-game.md))
- **Date**: 2026-12-22
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D16 to D20, answers O13 and O14 of the author), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`.

## Context

- The launcher reads only its first argument, the project file (`CasaEngine.Launcher/Program.cs`); with no argument it fails on an index exception. It creates `CasaEngineGame` with a runtime context made by `GameSettings.CreateRuntimeContext()`.
- `CasaEngineGame.Initialize` also reads the command line by position, under `#if !FINAL`, a symbol that no project defines: `args[1]` becomes the project file when none is set, and `args[2]` the content folder when `ContentPath` (a public field) is empty. A game argument after the project file would therefore be taken for the content folder.
- The gameplay code is loaded by `AssemblyManager.Load`, called from `ProjectSettingsHelper.Load` and from the script reload of the editor (`EditorScriptReloadCoordinator`). It creates the first `IPlugin` implementation of the assembly and calls `Initialize()`, which has no parameter.
- `EngineRuntimeContext` carries the data of a launch (project settings, project path, caches, factories); `GameSettings` is a set of global statics.

## Decision

- **D16, command line.** `CasaEngine.Launcher <project.json> [game arguments...]`. Everything after the first argument is passed on as is, in order, without interpretation. `--` has no meaning for the engine. With no argument, the launcher logs a clear error, writes it to the error output and exits with code 1.
- **D17, content folder.** The positional reading of `CasaEngineGame` stays for the hosts that do not go through the launcher. The launcher sets `ContentPath` itself to its default value, `AppContext.BaseDirectory/Content`, before `Run`, so a game argument is never taken for a content folder.
- **D18, API (answer O13).**
  - `EngineRuntimeContext.LaunchArguments` (`IReadOnlyList<string>`): empty by default, never `null` (setting `null` throws), a copy of the list it is given, and copied by `Clone`. The launcher fills it before creating the game.
  - `PluginContext`, a sealed class with `LaunchArguments` and `ProjectPath`.
  - `IPluginWithContext : IPlugin`, an optional interface with `Initialize(PluginContext context)`. `AssemblyManager` calls this method instead of `Initialize()` for a plugin that implements it, and `Initialize()` for any other plugin, as before.
  - `AssemblyManager.Load(string fileName, PluginContext context)`, a new overload. `Load(string fileName)` keeps its signature and passes empty arguments with the project path of `EngineEnvironment`. `ProjectSettingsHelper.Load` passes the arguments and the project path of its runtime context.
  - The project scaffolding of the editor writes a plugin that implements `IPluginWithContext`.
- **D19, editor (answer O14).** In the editor, `LaunchArguments` is empty, at project open, in Play and at a script reload. There is no field for Play arguments.
- **D20, no new global.** The arguments do not go into `GameSettings`: they follow the runtime context, like the other data of a launch.

Rejected options:

- **A parameter added to `IPlugin.Initialize`**: it would break every existing plugin.
- **The arguments in `GameSettings`**: a new mutable global, against D20.
- **An option parser in the engine**: the engine does not interpret the arguments of a game.

## Consequences

- A game reads its own options in `Initialize(PluginContext)`, for example a start scene or a debug switch, without the engine knowing them.
- Existing plugins and hosts are unchanged: an `IPlugin` is initialized as before, and a host that relies on the positional reading of `args[2]` keeps it.
- A host other than the launcher that wants to pass game arguments fills `LaunchArguments` itself, and sets `ContentPath` if its command line has more than one argument.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **D19, Play has arguments.** The World Viewport toolbar has a box for the launch arguments of Play, and the game instance receives them ([ADR-0400](0400-play-the-open-world-or-the-full-game.md)). `EngineRuntimeContext.LaunchArguments` and the arguments of a plugin stay empty in the editor.
