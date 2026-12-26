# Project plugins

> **Status:** Implemented
> **Verified against:** `ac43ebc09`
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** How a project splits its code into plugins: the `.casaplugin` manifest, the `Plugins` list of the project, the order of loading, the registration of typed data and asset loaders, the errors, and what to leave out of a shipped game.
> **Code:** `CasaEngine/Engine/Plugins/` (`PluginManager.cs`, `PluginManifestReader.cs`, `PluginLoadPlan.cs`, `PluginAssemblyHost.cs`, `PluginContext.cs`, `PluginRegistrationScope.cs`, `IPluginAssetRegistry.cs`, `HostAssetRegistry.cs`), `Projects/PluginSample/`

## Objective

A project can name one gameplay DLL (`GameplayDllName`, see [scripting-and-coroutines.md](scripting-and-coroutines.md)). A plugin does the same work and adds three things: a project can have several, a plugin can depend on another, and a plugin can have a second module that only the editor loads.

The decision is in [ADR-0406](../decisions/0406-project-plugins-share-one-load-context.md). The editor module is described in [../editor/editor-plugins.md](../editor/editor-plugins.md), and [../tutorials/project-plugin.md](../tutorials/project-plugin.md) builds a plugin step by step.

A project without plugins works as before; nothing has to be converted.

## The files

`Projects/PluginSample` has one plugin, `Spinner`:

```text
Plugins/Spinner/
  Spinner.casaplugin
  Source/Spinner.Runtime/     sources of the game module
  Source/Spinner.Editor/      sources of the editor module
  Binaries/Runtime/           built, not committed
  Binaries/Editor/            built, not committed
```

The project file lists the manifests, relative to its folder:

```json
"Plugins": [
  {
    "Path": "Plugins/Spinner/Spinner.casaplugin"
  }
]
```

`"Enabled": false` on an entry keeps it without loading it. Folders are never searched: a plugin that is not in the list does not exist.

The manifest:

```json
{
  "FormatVersion": 1,
  "Id": "Sample.Spinner",
  "DisplayName": "Spinner",
  "Runtime": {
    "Assembly": "Binaries/Runtime/Spinner.Runtime.dll",
    "Csproj": "Source/Spinner.Runtime/Spinner.Runtime.csproj"
  },
  "Editor": {
    "Assembly": "Binaries/Editor/Spinner.Editor.dll",
    "Csproj": "Source/Spinner.Editor/Spinner.Editor.csproj"
  }
}
```

| Field | Rule |
|---|---|
| `FormatVersion` | `1`. Another version is refused. |
| `Id` | A letter, then letters, digits, `_`, `.` or `-`. Compared without case. Saved layouts refer to it. |
| `DisplayName` | Optional; the id is shown when it is missing. |
| `Dependencies` | Optional list of ids of plugins to load first. |
| `Runtime` | The module loaded by the game and by the editor. |
| `Editor` | The module loaded by the editor only. The game never reads this section. |
| `Assembly` | Relative to the manifest, and inside its folder. The two modules need separate folders. |
| `Csproj` | Optional. The editor builds the module from it; the game ignores it. |

At least one module is required. An unknown field is ignored with a warning.

## The runtime module

The module holds the components, the scripts and the other types of the game. The engine finds them by itself: the sample registers nothing for `SpinnerComponent`.

The module has at most one public class that implements `IPlugin`. It can also implement `IPluginWithContext`, to receive a `PluginContext` instead of the plain call, and `IPluginWithShutdown`. From `Spinner.Runtime/SpinnerPlugin.cs`:

```csharp
public sealed class SpinnerPlugin : IPluginWithContext, IPluginWithShutdown
{
    public void Initialize()
    {
    }

    public void Initialize(PluginContext context) => Logs.WriteInfo("Spinner: runtime module started.");

    public void Shutdown() => Logs.WriteInfo("Spinner: runtime module stopped.");
}
```

| `PluginContext` | Use |
|---|---|
| `PluginId`, `PluginDirectory`, `ProjectPath` | Where the plugin and the project are. |
| `LaunchArguments` | See [launch-arguments.md](launch-arguments.md). |
| `Assets` | Registers typed data schemas and asset loaders, see below. |
| `Registrations` | Takes anything else to undo when the plugin stops, such as an event subscription. |

What goes through `Assets` or `Registrations` is undone by the engine, last added first. `Shutdown` is only for the rest. The game calls it once when it exits, after the game instance ended and before the content is released.

### A component of an entity that shows a static model

An entity that only shows a static model gets no update, so a component added to it would never run. The component asks for updates with `IEntityPolicyDefaultsProvider`. The editor also updates the components of the world being edited: a component that moves its entity must do nothing there, or the editor saves the move. From `Spinner.Runtime/SpinnerComponent.cs`:

```csharp
public override void Update(float elapsedTime)
{
    // The editor also updates the components of the world being edited: turning there would change what it saves.
    if (Owner?.World?.ExecutionPolicy?.UpdateGameplayScripts == false)
    {
        return;
    }

    // From the elapsed time, so the angle after one second does not depend on the frame rate.
    float degrees = DegreesPerSecond * elapsedTime;
    TurnedDegrees += degrees;
    if (Owner?.RootComponent is { } root)
    {
        root.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(degrees)) * root.LocalOrientation;
    }
}

/// <summary>Asks for an update every frame: an entity that only shows a static model gets none.</summary>
public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults) => defaults.Apply(EntityPolicySet.DynamicDefault);
```

### Typed data and asset loaders

`IPluginAssetRegistry` registers a typed data schema (`RegisterTypedDataSchema<T>(schemaId, version)`) or the loader of an asset type of the plugin (`RegisterAssetLoader`). Write one registration function that takes the interface, and call it with `context.Assets`. A schema version or an asset type that already has an owner is refused. When the plugin stops, its schemas and loaders are withdrawn with the assets they had loaded.

An executable that references the module at compile time does not load it as a plugin. It calls the same function with a `HostAssetRegistry` built on its `AssetContentManager`. Use one of the two ways for a given program, never both: the second registration is refused. See "Typed data" in [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md#typed-data).

## Loading

1. All the manifests are read, and the plugins are ordered: dependencies first, then the order of the project.
2. For each plugin, the runtime module is loaded and its `IPlugin` is initialized.
3. The DLL of `GameplayDllName`, when there is one, is loaded last. It may use the types of the plugins; a plugin cannot use its types.
4. The asset catalog and the first world are loaded.

All the modules of a project share one load context, so a type of one plugin is the same type for the others. An assembly the application already has, such as `CasaEngine.dll`, is never loaded a second time from the folder of a plugin. A private dependency that several plugins bring is loaded once: the first version loaded serves them all. A module that needs a newer version than that one is refused, with both versions in the message; an older need is accepted.

The stop follows the reverse order.

## Building a module

The project of a module references the engine with `Private="false"`, so that only the module goes to `Binaries`. In a game, the editor writes the path of the engine assemblies in `CasaEngine.EnginePath.props`, beside the csproj; do not commit this file. `Spinner.Runtime.csproj` shows both cases: the engine from its sources (this repository) and from its assemblies (a game).

## Shipping a game

The engine has no packaging tool. The copy of the project that you ship leaves out, for each plugin:

- `Binaries/Editor/`
- `Source/`

The manifest stays as it is: the game never reads its `Editor` section and logs nothing about it. A copy of the sample without these two folders ran in the launcher without a warning, and `PluginSampleTests` loads the same copy.

A runtime module must not reference an editor assembly (`CasaEngine.EditorServices`, `CasaEngine.Editor.Extensibility`), which the game does not have. The editor checks this when it loads the module, not when it builds it, and refuses to load it.

## Errors

Each failure is logged at once, and the next plugins are still tried. After the last one, the game stops with a `PluginLoadException` that holds all the failures; the editor opens the project, so that it can be repaired. A plugin whose dependency failed is not loaded.

| Message | Cause |
|---|---|
| `Plugin manifest not found: '<path>'.` | The `Path` of the project entry is wrong. |
| `Plugin manifest '<path>', field '<field>': ...` | The field breaks a rule of the table above. |
| `assembly not found: '<path>'.` | The module is not built. `Binaries` is not committed: build it first. |
| `dependency cycle A -> B -> A.` | Two plugins depend on each other. |
| `its dependency '<id>' ...` | The dependency is missing, disabled or failed. |
| `'<module>' references '<module>' of plugin '<id>', which is not in its Dependencies.` | Add the id to `Dependencies`. |
| `'<module>' references the gameplay assembly '<assembly>', which is loaded after the plugins.` | A plugin cannot use the types of the gameplay assembly: move them to a plugin. |
| `'<module>' has several implementations of IPlugin` | Keep one. |
| `Gameplay assembly not found: <path>` | The file of `GameplayDllName` is missing. With plugins too, this is only logged: it is not a failure, and the game starts without it. |
| Warning `the component name '<name>' is already taken` | Two component classes have the same short name. The first is kept. |

## Known limits

- One plugin cannot be reloaded alone: the editor reloads all of them together.
- The game never unloads a plugin before it exits.
- A class of a private dependency of a plugin is never found as a component: only the classes of the modules are.
- Nothing downloads a plugin, checks its version or isolates it: a plugin runs with the rights of the game.

## Verified examples

| Example | What was done |
|---|---|
| `Projects/PluginSample` | Run in the launcher, complete and as a shipped copy; run in the editor |
| `CasaEngine.Tests/Plugins/PluginSampleTests.cs` | The shipped copy loads without a warning; same angle after one second at 30 and 60 updates per second |
| `CasaEngine.Tests/Plugins/` | Manifest, order, failures, load context, registrations |
