# Launch arguments

> **Status:** Implemented
> **Verified against:** `fba57e09d`
> **Verification:** manual check missing
> **Summary:** The arguments that follow the project file on the command line of the launcher reach the gameplay code, uninterpreted, through `EngineRuntimeContext.LaunchArguments` and the optional `IPluginWithContext` interface.
> **Code:** `CasaEngine.Launcher/Program.cs`, `EngineRuntimeContext`, `GameInstanceContext`, `PluginContext`, `IPluginWithContext`, `AssemblyManager`, `ProjectSettingsHelper`, `CasaEngineGame.ResolveContentPath`

The launcher passes everything after the project file to the gameplay code of the project, as is and in order ([ADR-0330](../decisions/0330-launch-arguments-reach-the-gameplay-code.md)). The engine reads none of these arguments: a game decides what they mean, for example a start scene or a debug switch.

## Command line

```text
CasaEngine.Launcher <project.json> [game arguments...]
```

- The first argument is the project file. Without it, the launcher writes `No project file given. Usage: ...` to the log and to the error output, and exits with code 1.
- Every following argument goes to `EngineRuntimeContext.LaunchArguments` before the game is created. `--` has no meaning for the engine: it is passed on like the others.
- The launcher sets `CasaEngineGame.ContentPath` to `AppContext.BaseDirectory/Content` before `Run`. Without that, the positional reading of `CasaEngineGame.Initialize`, which takes the command line argument at index 2 as the content folder when `ContentPath` is empty, would take the first game argument for it. That reading stays for the hosts that do not set `ContentPath` (`CasaEngineGame.ResolveContentPath`).

## Reading the arguments in the gameplay code

A plugin that implements `IPluginWithContext` receives a `PluginContext` instead of the call to `Initialize()`:

```csharp
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Plugins;

public class GamePlugin : IPluginWithContext
{
    public void Initialize()
    {
    }

    public void Initialize(PluginContext context)
    {
        // context.LaunchArguments: IReadOnlyList<string>, empty when no argument was given.
        // context.ProjectPath: the folder of the project file.
        // context.Assets: where the plugin declares its data types, see below.
        Logs.WriteInfo($"Launch arguments: {string.Join(" ", context.LaunchArguments)}");
    }
}
```

- `AssemblyManager.Load(string fileName, PluginContext context)` creates the first `IPlugin` implementation of the gameplay assembly. It calls `Initialize(PluginContext)` for a plugin that implements `IPluginWithContext`, and `Initialize()` for any other plugin, as before.
- `ProjectSettingsHelper.Load` passes the arguments and the project path of its runtime context. `AssemblyManager.Load(string fileName)` passes empty arguments with the project path of `EngineEnvironment`.
- `PluginContext.Assets` is described in [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md#typed-data) ([ADR-0406](../decisions/0406-project-plugins-share-one-load-context.md)).
- `EngineRuntimeContext.LaunchArguments` is empty by default and never `null`. Setting it refuses `null` and a `null` element, and keeps a read-only copy of the list; `Clone` copies it.
- The sample `Projects/CasaEngine.RPGDemo/Plugin.cs` writes its arguments to the log: `CasaEngine.Launcher Projects/RPGDemo/RPGDemo.json --foo bar` logs `[RPGDemo] Launch arguments (2): --foo bar`.
- The gameplay project that the editor generates (`EditorGameplayProjectScaffolder`) starts with a `GamePlugin` that implements `IPluginWithContext` ([gameplay-csproj-scaffolding.md](../editor/gameplay-csproj-scaffolding.md)).

A game instance receives the same list in `GameInstanceContext.LaunchArguments`, in `OnStart`, where it can still choose the first world. `Projects/CasaEngine.GameInstanceSample/SampleGameInstance.cs` reads `--world <name>` this way ([game-instance.md](game-instance.md)).

## In the editor

The arguments are empty in the editor: when it opens a project, in Play, and when it reloads the gameplay scripts (`EditorScriptReloadCoordinator` calls `AssemblyManager.Load(string)`). The editor has no field for Play arguments. The editor services can already read and write them (`EditorPlayOptionsStore`, file `.casaeditor/play.editor.json`), but nothing uses that file yet.

## Limits

- The engine parses no option: a game that wants `--name value` pairs reads them itself.
- The arguments do not go into `GameSettings`. A host other than the launcher that wants to pass game arguments fills `EngineRuntimeContext.LaunchArguments` itself, and sets `ContentPath` if its command line has more than one argument.
