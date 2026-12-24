# A project plugin

> **Status:** Implemented
> **Verified against:** `ac43ebc09`
> **Verification:** code, build, editor, demo, manual check missing
> **Summary:** Create a plugin with a game module and an editor module in a copy of EmptyProject, build it in the editor, use its component, change its code and reload it, then make the copy of the project that ships.
> **Code:** `Projects/EmptyProject/`, `Projects/PluginSample/`, `CasaEngine/Engine/Plugins/`, `CasaEngine.Editor.Extensibility/`

## Final objective

An arrow goes up and down when you press Play. Its component comes from your plugin, and so do the two fields of its details. A copy of the project without the editor module and without the sources runs in the launcher.

## Difficulty

Intermediate, about 30 minutes. You write C#.

## Prerequisites

- The editor and the launcher built: `dotnet build CasaEngine.Editor.MonoGame.sln`, then `dotnet build CasaEngine.MonoGame.sln`.
- [first-world-in-the-editor.md](first-world-in-the-editor.md), to know how to add an entity and a component.

The reference is [project-plugins.md](../engine/project-plugins.md) and [editor-plugins.md](../editor/editor-plugins.md). `Projects/PluginSample` is a finished example with a panel and a command.

## Starting project or scene

Work on a copy of `Projects/EmptyProject`, outside the repository:

```text
cp -r Projects/EmptyProject "$TEMP/BobProject"
```

## Ordered steps

1. **Create the files.** In the copy, make this tree:

```text
Plugins/Bob/
  Bob.casaplugin
  Source/Bob.Runtime/Bob.Runtime.csproj
  Source/Bob.Runtime/BobPlugin.cs
  Source/Bob.Runtime/BobComponent.cs
  Source/Bob.Editor/Bob.Editor.csproj
  Source/Bob.Editor/BobEditorPlugin.cs
```

2. **Write the manifest**, `Bob.casaplugin`:

```json
{
  "FormatVersion": 1,
  "Id": "Tutorial.Bob",
  "DisplayName": "Bob",
  "Runtime": {
    "Assembly": "Binaries/Runtime/Bob.Runtime.dll",
    "Csproj": "Source/Bob.Runtime/Bob.Runtime.csproj"
  },
  "Editor": {
    "Assembly": "Binaries/Editor/Bob.Editor.dll",
    "Csproj": "Source/Bob.Editor/Bob.Editor.csproj"
  }
}
```

3. **List the plugin** in `empty.json`, the project file:

```json
"Plugins": [
  { "Path": "Plugins/Bob/Bob.casaplugin" }
]
```

4. **Write the game module.** `Bob.Runtime.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="CasaEngine.EnginePath.props" Condition="Exists('CasaEngine.EnginePath.props')" />

  <PropertyGroup>
    <TargetFramework>net9.0-windows</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>Bob</RootNamespace>
    <OutputPath>..\..\Binaries\Runtime\</OutputPath>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
  </PropertyGroup>

  <ItemGroup>
    <Reference Include="CasaEngine" HintPath="$(CasaEnginePath)\CasaEngine.dll" Private="false" />
    <Reference Include="MonoGame.Framework" HintPath="$(CasaEnginePath)\MonoGame.Framework.dll" Private="false" />
  </ItemGroup>
</Project>
```

`Private="false"` keeps the engine out of the folder of the plugin. `BobPlugin.cs`:

```csharp
using CasaEngine.Engine.Plugins;

namespace Bob;

/// <summary>The entry point of the runtime module. The engine finds the component by itself: there is nothing to register.</summary>
public sealed class BobPlugin : IPlugin
{
    public void Initialize()
    {
    }
}
```

`BobComponent.cs`:

```csharp
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace Bob;

/// <summary>Moves its entity up and down.</summary>
public class BobComponent : EntityComponent, IEntityPolicyDefaultsProvider
{
    private float _elapsed;
    private float _offset;

    public BobComponent()
    {
    }

    private BobComponent(BobComponent other)
        : base(other)
    {
        Height = other.Height;
        Period = other.Period;
    }

    /// <summary>The highest point above the start.</summary>
    [SerializedProperty("height")]
    public float Height { get; set; } = 1f;

    /// <summary>The time of one move up and down, in seconds.</summary>
    [SerializedProperty("period")]
    public float Period { get; set; } = 2f;

    public override void Update(float elapsedTime)
    {
        // The editor also updates the components of the world being edited: moving there would change what it saves.
        if (Owner?.World?.ExecutionPolicy?.UpdateGameplayScripts == false || Period <= 0f || Owner?.RootComponent is not { } root)
        {
            return;
        }

        _elapsed += elapsedTime;
        float offset = Height * 0.5f * (1f - MathF.Cos(MathHelper.TwoPi * _elapsed / Period));
        root.LocalPosition += Vector3.UnitY * (offset - _offset);
        _offset = offset;
    }

    /// <summary>Asks for an update every frame: an entity that only shows a static model gets none.</summary>
    public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults) => defaults.Apply(EntityPolicySet.DynamicDefault);

    public override EntityComponent Clone() => new BobComponent(this);
}
```

5. **Write the editor module.** `Bob.Editor.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="CasaEngine.EnginePath.props" Condition="Exists('CasaEngine.EnginePath.props')" />

  <PropertyGroup>
    <TargetFramework>net9.0-windows</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>Bob.Editor</RootNamespace>
    <OutputPath>..\..\Binaries\Editor\</OutputPath>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\Bob.Runtime\Bob.Runtime.csproj" Private="false" />
    <Reference Include="CasaEngine" HintPath="$(CasaEnginePath)\CasaEngine.dll" Private="false" />
    <Reference Include="CasaEngine.EditorServices" HintPath="$(CasaEnginePath)\CasaEngine.EditorServices.dll" Private="false" />
    <Reference Include="CasaEngine.Editor.Extensibility" HintPath="$(CasaEnginePath)\CasaEngine.Editor.Extensibility.dll" Private="false" />
    <Reference Include="MGUI.Core" HintPath="$(CasaEnginePath)\MGUI.Core.dll" Private="false" />
    <Reference Include="MGUI.Shared" HintPath="$(CasaEnginePath)\MGUI.Shared.dll" Private="false" />
    <Reference Include="MonoGame.Framework" HintPath="$(CasaEnginePath)\MonoGame.Framework.dll" Private="false" />
  </ItemGroup>
</Project>
```

`BobEditorPlugin.cs`:

```csharp
using CasaEngine.Editor.Extensibility;
using MGUI.Core.UI.Inspector;

namespace Bob.Editor;

/// <summary>What the plugin adds to the editor. The editor removes it when the plugin stops.</summary>
public sealed class BobEditorPlugin : IEditorPlugin
{
    public void Activate(IEditorPluginContext context)
        => context.ComponentEditors.Register(typeof(BobComponent), () => new BobComponentEditor());

    public void Deactivate()
    {
    }
}

/// <summary>Shows the period as a number of moves per minute. Each change can be undone.</summary>
public sealed class BobComponentEditor : IComponentEditor
{
    public void Build(InspectorBuilder builder, IComponentEditorContext context)
    {
        var bob = (BobComponent)context.Component;
        var category = builder.Category("Bob");
        category.Property("Height", context.CreateProperty("Height", () => bob.Height, value => bob.Height = value));
        category.Property("Per minute", context.CreateProperty(
            "Per minute", () => 60f / bob.Period, value => bob.Period = 60f / MathF.Max(value, 1f)));
    }
}
```

6. **Open the project and build.** Start `CasaEngine.Editor.exe --project "<copy>/empty.json"`. The Logs panel says that the assembly of the plugin is not found, because it is not built yet. The editor has also written `CasaEngine.EnginePath.props` beside each csproj: it holds the folder of the engine on this machine, so do not commit it. Choose `File` > `Build Scripts`. The log ends with `Plugins reloaded.`
7. **Use the component.** Add an entity `Crate`, add the component `Arrow`, then the component `BobComponent`. Select `BobComponent`: the details show the category `Bob` with `Height` and `Per minute`, which come from `BobComponentEditor`. Save with `File` > `Save`.

   ![The details of BobComponent](../images/tutorials/project-plugin-details.png)

8. **Play.** The arrow goes up and down. The world has no camera and no light, so the default camera sees it from behind, as a dark disc. Stop: it is back at its place, because Play runs on a copy of the world.
9. **Change the code.** In `BobEditorPlugin.cs`, replace `builder.Category("Bob")` with `builder.Category("Up and down")`, and save the file. Press Play: the editor sees that a source is newer, builds, reloads the plugins and then plays. Stop and select `BobComponent` again: the category has its new name. A few frames after the reload the log normally says `Plugin context unloaded.`; a warning that the old code stays in memory is explained in the [known limits](../editor/editor-plugins.md#known-limits).
10. **Make the copy that ships.** Copy the project folder, then remove from the copy:

```text
.casaeditor/
Plugins/Bob/Source/
Plugins/Bob/Binaries/Editor/
```

11. **Run it**: `CasaEngine.Launcher.exe "<shipped copy>/empty.json"`. The game starts and its log has no warning about the missing editor module.

## Expected result

The dark disc moves up and down about once every two seconds, in the editor during Play and in the launcher. The details of the component show the fields of your editor module.

## How to check

| Check | Expected |
|---|---|
| Logs panel after step 6 | `Plugin loaded: Tutorial.Bob`, then `Plugins reloaded.` |
| `Plugins/Bob/Binaries/Runtime` | `Bob.Runtime.dll`, its `.pdb` and `.deps.json`, and no engine assembly |
| `log.txt` in the folder the launcher is started from, after step 11 | `Plugin loaded: Tutorial.Bob`, and no line about the editor module |

If the build says that `CasaEngine` is not found, the project was not opened in the editor since the csproj files were added: open it once, then build.

## Replay

Replayed once from start to end on 2026-12-23, on a copy of `Projects/EmptyProject`. A script outside the repository drove the editor: the remote commands `entity.create`, `component.add`, `selection.set`, `play.start`, `play.stop` and `project.save` for steps 7 to 9, and a trial plugin that pressed `Build Scripts`. No click was made with the mouse. The position of the entity after Play was the one before it. The shipped copy ran in the launcher; two captures of its window show the disc at two heights, and its log had no line about the editor module.
