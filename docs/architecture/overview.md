# Architecture overview

> **Status:** Implemented
> **Verified against:** `ccaa3ad81`; the compiler and shader projects against `a06f65a39 + this change`; the project list, the counts per solution and the references against `6a07f335b`
> **Verification:** code, build
> **Summary:** The entry page of the architecture documents: what the two solutions and the git submodules contain, how the projects reference each other, where the runtime and the editor meet, and the 35 systems with the documents that describe each.
> **Code:** `CasaEngine.MonoGame.sln`, `CasaEngine.Editor.MonoGame.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.gitmodules`, every `.csproj` named below, `CasaEngine/InternalsVisibleTo.*.cs`, `CasaEngine.Editor/InternalsVisibleTo.*.cs`, `CasaEngine.EditorServices/InternalsVisibleTo.*.cs`, `CasaEngine.Shaders/InternalsVisibleTo.Tests.cs`, the `AssemblyInfo.cs` files of `MGUI.Core`, `MGUI.Shared`, `MGUI.MonoGame.Integration` and `NvgSharp`, `CasaEngine.Editor/Program.cs`, `CasaEngine.Launcher/Program.cs`, `CasaEngine.Demos/Program.cs`, `Projects/SandBoxGame/Program.cs`, `Tools/CasaEngine.Editor.Cli/Program.cs`, `Tools/CasaEngine.Editor.Mcp/Program.cs`

This page tells a contributor or an AI agent where things are and which architecture document to open. It does not repeat what the system documents say. The words of the engine (project, world, entity, component, asset) are in [core concepts](../engine/core-concepts.md).

## Solutions and projects

Two solutions hold the code, both at the repository root. `CasaEngine.Tests` and `CasaEngine.AposShapes` are in neither. The projects of this repository take their target from `Directory.Build.props`: `DotNetVersion` is 9.0, so a project is `net9.0` (`BaseTargetFramework`) or `net9.0-windows` (`WindowsTargetFramework`). `Directory.Packages.props` turns on central package versions (`ManagePackageVersionsCentrally`).

- `CasaEngine.MonoGame.sln` (14 projects): the runtime, the demos, the launcher, the sample games, the game module of a sample plugin and the MGUI projects the runtime needs.
- `CasaEngine.Editor.MonoGame.sln` (19 projects): the runtime again, the editor, its services, its plugin contract, the two modules of a sample plugin, the dialogue compiler, the shader tool, the gizmo, the remote-control tools, the MGUI projects and two NvgSharp projects.

The build and test commands are in [AGENTS.md](../../AGENTS.md) section 6.

### Projects of this repository

| Project | Output | Target | What it is | Solution |
|---|---|---|---|---|
| `CasaEngine/CasaEngine.csproj` | Library | `net9.0-windows` | The runtime: `Core/`, `Engine/`, `Framework/` and `Content/` (shaders and fonts). Assembly name `CasaEngine`. | both |
| `CasaEngine.EditorServices/CasaEngine.EditorServices.csproj` | Library | `net9.0-windows` | The editor logic without UI: static services such as `EditorAssetWriterService`, `EditorAssetImportService`, `EditorAssetCatalogService`, `EditorWorldWriter`, `EditorWorldEditingService` and `EditorProjectSession`. | editor |
| `CasaEngine.Editor/CasaEngine.Editor.csproj` | WinExe | `net9.0-windows` | The editor application. `Program.Main` creates `GameEditor`. | editor |
| `CasaEngine.Editor.Extensibility/CasaEngine.Editor.Extensibility.csproj` | Library | `net9.0-windows` | The contract of an editor plugin: `IEditorPlugin`, `IEditorPluginContext` and the registries of asset types, component editors, menus, panels and viewport handles ([ADR-0407](../decisions/0407-editor-plugins-use-a-separate-contract.md)). | editor |
| `CasaEngine.Shaders/CasaEngine.Shaders.csproj` | not declared | `net9.0` | Shader compilation (`ShaderCompiler`, `ProjectEffectCache`). | editor |
| `CasaEngine.Compiler/CasaEngine.Compiler.csproj` | not declared | `net9.0` | The Yarn dialogue compiler (`YarnDialogueCompiler`). | editor |
| `GizmoTool/GizmoTools.csproj` | Library | `net9.0-windows` | The transform gizmo (`Gizmo`, `GizmoMode`, `ITransformable`). | editor |
| `Tools/CasaEngine.Editor.Remote.Protocol/CasaEngine.Editor.Remote.Protocol.csproj` | Library | `net9.0` | The wire protocol of the remote control (`RemoteEditorClient`, `RemoteProtocol` and the other message types of `RemoteMessages.cs`, `RemoteMessageCodec`, `RemoteDiscovery`). | editor |
| `CasaEngine.Remote/CasaEngine.Remote.csproj` | Library | `net9.0-windows` | The remote server and the commands shared by the editor and a running game (`RemoteAccess`, `RemoteDebugCommands`; [ADR-0504](../decisions/0504-one-remote-server-shared-by-the-editor-and-a-game.md)). | both |
| `Tools/CasaEngine.Editor.Cli/CasaEngine.Editor.Cli.csproj` | Exe | `net9.0` | The `casa-editor` command line (`CliApp.RunAsync`). | editor |
| `Tools/CasaEngine.Editor.Mcp/CasaEngine.Editor.Mcp.csproj` | Exe | `net9.0` | The `casa-editor-mcp` MCP server on stdio. | editor |
| `CasaEngine.Launcher/CasaEngine.Launcher.csproj` | WinExe | `net9.0-windows` | Runs a project: `Main` reads the project file from `args[0]` and runs a `CasaEngineGame`. | engine |
| `CasaEngine.Demos/CasaEngine.Demos.csproj` | WinExe | `net9.0-windows` | The demo application (`DemosGame`, a `CasaEngineGame`). | engine |
| `Projects/SandBoxGame/SandBoxGame.csproj` | WinExe | `net9.0-windows` | A sample game (`SandBoxGame`, a `CasaEngineGame`). | engine |
| `Projects/CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` | Library | `net9.0-windows` | Gameplay assembly of the RPG demo (a `Plugin : IPlugin`, game modes, controllers). | engine |
| `Projects/CasaEngine.PerspectiveCameraSample/CasaEngine.PerspectiveCameraSample.csproj` | Library | `net9.0-windows` | Gameplay assembly of a camera sample (a `Plugin : IPlugin`, `PictureOffsetKeys`). | engine |
| `Projects/CasaEngine.WalkMeshSample/CasaEngine.WalkMeshSample.csproj` | Library | `net9.0-windows` | Gameplay assembly of the walk mesh sample (a `Plugin : IPlugin`, `WalkMeshSampleScript`). | engine |
| `Projects/CasaEngine.GameInstanceSample/CasaEngine.GameInstanceSample.csproj` | Library | `net9.0-windows` | Gameplay assembly of the game instance sample (a `Plugin : IPlugin`, `SampleGameInstance`, menu, options and status screens). | engine |
| `Projects/PluginSample/Plugins/Spinner/Source/Spinner.Runtime/Spinner.Runtime.csproj` | not declared | `net9.0-windows` | Game module of the sample plugin `Spinner` (`SpinnerComponent`, `SpinnerPlugin`). | both |
| `Projects/PluginSample/Plugins/Spinner/Source/Spinner.Editor/Spinner.Editor.csproj` | not declared | `net9.0-windows` | Editor module of the same plugin (component editor, panel, menu command). | editor |
| `CasaEngine.Tests/CasaEngine.Tests.csproj` | not declared | `net9.0-windows` | The xunit test project. | none |
| `CasaEngine.AposShapes/CasaEngine.AposShapes.csproj` | not declared | `net9.0-windows` | One source file, `CasaAposShapeRenderer2D`, on the `Apos.Shapes` package. | none |

"Not declared" means the `.csproj` has no `OutputType` element. `Projects/` holds 27 folders; only six contain a `.csproj`: the five sample games and gameplay libraries above, and `PluginSample` for its plugin. The others are game projects made of data. The demos and samples are the subject of system S33.

Three facts about unused or unreachable projects, seen in the project files:

- `CasaEngine.AposShapes` is in no solution and no project references it. `CasaEngine` allows it to see its internals (`InternalsVisibleTo.AposShapes.cs`).
- In this repository, `CasaEngine.Compiler` is referenced only by `CasaEngine.Tests`. It is kept for the game converters outside the repository that compile Yarn ([ADR-0520](../decisions/0520-the-unused-dynamic-script-compiler-is-removed.md)).
- `CasaEngine.Tests` is built by `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`, not through a solution.

### The git submodules

`.gitmodules` declares two submodules, each a separate repository (`xcasadio/MGUI`, branch `develop`; `xcasadio/NvgSharp`, branch `master`). A change inside one follows the rules of that repository, is committed there, and then the reference is updated here ([AGENTS.md](../../AGENTS.md) section 1).

- **`MGUI/`** is the UI framework of MonoGame used by the runtime and the editor. It carries its own rule files: `MGUI/CLAUDE.md`, `MGUI/.github/copilot-instructions.md` and `MGUI/.github/agents/`. Both CasaEngine solutions build five of its projects: `MGUI.Core`, `MGUI.Shared`, `MGUI.FontStashSharp` (referenced directly) and `MGUI.MonoGame.Integration`, `MGUI.Rendering.Abstractions` (reached through the first three). Its other projects (`MGUI.Editor`, `MGUI.Editor.Host`, `MGUI.MiniGame`, `MGUI.MonoGame.LegacyRenderer`, `MGUI.Samples`, `MGUI.Tests`) are in neither CasaEngine solution and no CasaEngine project references them. One link is not a `ProjectReference`: `CasaEngine.Tests` compiles two sources of `MGUI.Tests` as linked files (`MGUI/MGUI.Tests/Rendering/PolygonCorpus.cs` and `PrimitiveBatchProbe.cs`), so a change to those files can break the compilation of `CasaEngine.Tests`.
- **`NvgSharp/`** is a 2D vector graphics library (its `README.md`). Only the editor solution builds two of its projects: `NvgSharp/src/XNA/NvgSharp.MonoGame.csproj` (it compiles the sources of `NvgSharp/src/NvgSharp/` as linked files) and `NvgSharp/src/NvgSharp.Text/NvgSharp.Text.MonoGame.csproj` (it references the first). Only `CasaEngine.Editor` references them. No `AGENTS.md` or `CLAUDE.md` was found in `NvgSharp/`.

## Runtime and editor boundary

[AGENTS.md](../../AGENTS.md) section 9.9 sets the rule: the runtime does not depend on the editor UI, no editor feature leaks into the runtime, and saving or exporting assets belongs to the editor and the tooling (`CasaEngine.EditorServices`, `CasaEngine.Editor`). The runtime offers no function that saves project data, to disk or into a document; six writes are allowed, named by [ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md): the player's save game ([ADR-0044](../decisions/0044-runtime-save-games.md)), the log, the player's display settings, debug exports, the state a script gives to the editor, and the in-memory snapshots of the character controller. The code still holds deviations from this rule, listed below, which the change `separate-saving-from-runtime` removes.

What the project files and the sources show:

- The dependency points one way: `CasaEngine.Editor` references `CasaEngine.EditorServices` and `CasaEngine`, and `CasaEngine.EditorServices` references `CasaEngine`. `CasaEngine.csproj` references only `MGUI.FontStashSharp`, `MGUI.Core` and `MGUI.Shared`.
- No `using` and no project reference of `CasaEngine` names the editor (the only mentions are the `InternalsVisibleTo` file below and a doc comment of `SerializedProperties`). `rg -n -i "EditorServices|CasaEngine\.Editor" CasaEngine --glob "*.csproj"` finds nothing, no `.cs` file of `CasaEngine` has a `using CasaEngine.Editor` or `using CasaEngine.EditorServices`, and no `#if EDITOR` directive is left in it.
- The runtime loads assets: `AssetCatalog`, `AssetContentManager`, `AssetLoaderRegistry` and the `Load` readers are in `CasaEngine/Framework/Assets/` and `CasaEngine/Core/Serialization/`. The editor writes them: file writers, the catalog writer and the importer are in `CasaEngine.EditorServices/` ([assets architecture](assets.md)).
- Runtime code that writes files, seen with `rg` on `File.Write*`, `StreamWriter` and `FileMode.Create*`: the log (`FileLogger`), `DisplaySettingsPersistence.Save`, `ProjectSettingsHelper.Save` (called by `EditorProjectAuthoringService` in production code) and the save-game storage (`SaveGameFileStorage`, `JsonSaveGameArchive`).
- Some runtime types have `Save` methods that fill a `JObject`, for example `MaterialAssetJsonSerializer.Save` and `CutsceneAssetJsonSerializer.Save`: 16 files of `CasaEngine` declare a `static void Save(` or `static JObject Save(` method. Fourteen of them build the JSON, and writing the file stays in `CasaEngine.EditorServices`; the other two are `DisplaySettingsPersistence` and `ProjectSettingsHelper`, listed in the previous point, which call `File.WriteAllText` themselves. The doc comment of `SerializedProperties` says that writing belongs to the tooling.

### InternalsVisibleTo

| Assembly | Lets see its internals | File |
|---|---|---|
| `CasaEngine` | `CasaEngine.EditorServices`, `CasaEngine.Remote`, `CasaEngine.Tests`, `CasaEngine.AposShapes` | `CasaEngine/InternalsVisibleTo.EditorServices.cs`, `InternalsVisibleTo.Remote.cs`, `InternalsVisibleTo.Tests.cs`, `InternalsVisibleTo.AposShapes.cs` |
| `CasaEngine.Remote` | `CasaEngine.Editor`, `CasaEngine.Tests` | `CasaEngine.Remote/InternalsVisibleTo.cs` |
| `CasaEngine.EditorServices` | `CasaEngine.Editor`, `CasaEngine.Tests` | `CasaEngine.EditorServices/InternalsVisibleTo.Editor.cs`, `InternalsVisibleTo.Tests.cs` |
| `CasaEngine.Editor` | `CasaEngine.Tests`, `CasaEngine.SimpleEditor` | `CasaEngine.Editor/InternalsVisibleTo.Tests.cs`, `InternalsVisibleTo.SimpleEditor.cs` |
| `CasaEngine.Shaders` | `CasaEngine.Tests` | `CasaEngine.Shaders/InternalsVisibleTo.Tests.cs` |
| `MGUI.Core` | `MGUI.Tests`, `CasaEngine.Tests` | `MGUI/MGUI.Core/Properties/AssemblyInfo.cs` |
| `MGUI.Shared` | `MGUI.Tests`, `CasaEngine.Tests` | `MGUI/MGUI.Shared/Properties/AssemblyInfo.cs` |
| `MGUI.MonoGame.Integration` | `MGUI.MonoGame.LegacyRenderer`, `MGUI.Tests` | `MGUI/MGUI.MonoGame.Integration/Properties/AssemblyInfo.cs` |
| `NvgSharp.MonoGame` | `NvgSharp.Text.MonoGame` (under `#if MONOGAME`, which the project defines) | `NvgSharp/src/NvgSharp/AssemblyInfo.cs`, compiled into the project by `NvgSharp/src/XNA/NvgSharp.MonoGame.csproj` |

`CasaEngine` shows its internals to `CasaEngine.EditorServices` but not to `CasaEngine.Editor`: the editor reaches the runtime through public members, or through a service of `CasaEngine.EditorServices`. No project named `CasaEngine.SimpleEditor` exists in the repository (`fd -i SimpleEditor` finds only the file above). See [D26 of the editor shell review](../audits/retrodoc-review-editor-shell.md).

### Known exceptions

The reviews record places where the line is not where the rule puts it. They are facts of the code; the page links them instead of repeating them.

- Editor code in a runtime namespace: five files of `CasaEngine.Editor/Runtime/DebugTools/` (`TransformGizmoComponent`, `GizmoTransformableAdapter`, `GridComponent`, `GridPlacement`, `AxisComponent`) declare `CasaEngine.Framework.Application.Components.DebugTools`, and `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs` declares `CasaEngine.Framework.Rendering`. The world editing review names the first ([section 5](../audits/retrodoc-review-world-editing.md)).
- Editor features housed in the runtime: the hot reload of materials, particles, sprites and built-in shaders in `CasaEngineGame` that only the editor calls (D6 of [the application review](../audits/retrodoc-review-application-and-game-loop.md)); `CutsceneBindingComponent`, editor data kept as a runtime component (D11 of [the cutscenes review](../audits/retrodoc-review-cutscenes.md), decided by [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md)); the JSON writing of cutscene and dialogue assets (D14 of the same review, D4 of [the dialogue review](../audits/retrodoc-review-dialogue-and-fonts.md)); `MaterialDependencyIndex` and `MaterialAuthoringAssetCache`, used only by the editor hot reload ([the materials review](../audits/retrodoc-review-materials-and-shaders.md)).
- A stale comment on this boundary: the summary of `EditorWorldSleepService` says the world sleep state is internal to the engine, while it is public (D12 of [the play in editor review](../audits/retrodoc-review-play-in-editor-guide.md), [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md)).

## Dependencies

Each arrow is a `ProjectReference` found in the `.csproj` of the project the arrow leaves. The diagram leaves out `CasaEngine.Tests`, whose references are in the table.

```mermaid
flowchart LR
  subgraph Apps["Applications and sample games"]
    Editor[CasaEngine.Editor]
    Launcher[CasaEngine.Launcher]
    Demos[CasaEngine.Demos]
    SandBox[SandBoxGame]
    Cli["Editor.Cli (casa-editor)"]
    Mcp["Editor.Mcp (casa-editor-mcp)"]
  end
  subgraph Plugins["Gameplay libraries"]
    RPG[CasaEngine.RPGDemo]
    Persp[PerspectiveCameraSample]
    Walk[WalkMeshSample]
    GameInst[GameInstanceSample]
    SpinR[Spinner.Runtime]
  end
  subgraph Tooling["Editor side"]
    Services[CasaEngine.EditorServices]
    Shaders[CasaEngine.Shaders]
    Gizmo[GizmoTools]
    Proto[Editor.Remote.Protocol]
    Remote[CasaEngine.Remote]
    Comp[CasaEngine.Compiler]
    Ext[CasaEngine.Editor.Extensibility]
    SpinE[Spinner.Editor]
  end
  Apos[CasaEngine.AposShapes]
  Engine[CasaEngine]
  subgraph MGUI["MGUI submodule"]
    MCore[MGUI.Core]
    MShared[MGUI.Shared]
    MFont[MGUI.FontStashSharp]
    MInt[MGUI.MonoGame.Integration]
    MAbs[MGUI.Rendering.Abstractions]
  end
  subgraph Nvg["NvgSharp submodule"]
    NMono[NvgSharp.MonoGame]
    NText[NvgSharp.Text.MonoGame]
  end
  Editor --> Engine
  Editor --> Services
  Editor --> Ext
  Editor --> Shaders
  Editor --> Gizmo
  Editor --> Proto
  Editor --> Remote
  Remote --> Proto
  Remote --> Engine
  Editor --> MCore
  Editor --> MFont
  Editor --> MShared
  Editor --> NMono
  Editor --> NText
  Services --> Engine
  Services --> MCore
  Services --> MShared
  Launcher --> Engine
  Launcher --> Remote
  Demos --> Engine
  SandBox --> Engine
  RPG --> Engine
  Persp --> Engine
  Walk --> Engine
  GameInst --> Engine
  SpinR --> Engine
  Ext --> Engine
  Ext --> Services
  Ext --> MCore
  SpinE --> SpinR
  SpinE --> Engine
  SpinE --> Services
  SpinE --> Ext
  SpinE --> MCore
  SpinE --> MShared
  Apos --> Engine
  Cli --> Proto
  Mcp --> Proto
  Engine --> MFont
  Engine --> MCore
  Engine --> MShared
  MCore --> MInt
  MCore --> MAbs
  MCore --> MShared
  MShared --> MAbs
  MInt --> MAbs
  MInt --> MShared
  MFont --> MAbs
  MFont --> MInt
  MFont --> MShared
  NText --> NMono
```

### References by project

| Project | `ProjectReference` entries |
|---|---|
| `CasaEngine` | `MGUI.FontStashSharp`, `MGUI.Core`, `MGUI.Shared` |
| `CasaEngine.EditorServices` | `CasaEngine`, `MGUI.Core`, `MGUI.Shared` |
| `CasaEngine.Editor.Extensibility` | `CasaEngine`, `CasaEngine.EditorServices`, `MGUI.Core` |
| `CasaEngine.Editor` | `CasaEngine`, `CasaEngine.EditorServices`, `CasaEngine.Editor.Extensibility`, `CasaEngine.Shaders`, `GizmoTools`, `MGUI.Core`, `MGUI.FontStashSharp`, `MGUI.Shared`, `NvgSharp.MonoGame`, `NvgSharp.Text.MonoGame`, `CasaEngine.Editor.Remote.Protocol`, `CasaEngine.Remote` |
| `CasaEngine.Remote` | `CasaEngine`, `CasaEngine.Editor.Remote.Protocol` |
| `CasaEngine.Launcher` | `CasaEngine`; `CasaEngine.Remote` when `CasaEngineDebugTools` is `true` |
| `CasaEngine.Demos`, `SandBoxGame`, `CasaEngine.RPGDemo`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`, `CasaEngine.GameInstanceSample`, `CasaEngine.AposShapes` | `CasaEngine` |
| `Spinner.Runtime` | `CasaEngine` |
| `Spinner.Editor` | `Spinner.Runtime`, `CasaEngine`, `CasaEngine.EditorServices`, `CasaEngine.Editor.Extensibility`, `MGUI.Core`, `MGUI.Shared` |
| `CasaEngine.Editor.Cli`, `CasaEngine.Editor.Mcp` | `CasaEngine.Editor.Remote.Protocol` |
| `CasaEngine.Tests` | `CasaEngine.Compiler`, `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.Editor.Extensibility`, `CasaEngine.EditorServices`, `CasaEngine.Shaders`, `CasaEngine.Editor.Remote.Protocol`, `CasaEngine.Remote`, `CasaEngine.Editor.Cli`, `CasaEngine.Editor.Mcp`, `CasaEngine.RPGDemo`, `CasaEngine.GameInstanceSample`, `Spinner.Editor` (built only, `ReferenceOutputAssembly` false); plus linked sources (`Compile Include`) of `CasaEngine.Demos` and `MGUI.Tests`, not project references |
| `CasaEngine.Compiler`, `CasaEngine.Shaders`, `GizmoTools`, `CasaEngine.Editor.Remote.Protocol` | none |
| `MGUI.Core` | `MGUI.MonoGame.Integration`, `MGUI.Rendering.Abstractions`, `MGUI.Shared` |
| `MGUI.Shared` | `MGUI.Rendering.Abstractions` |
| `MGUI.MonoGame.Integration` | `MGUI.Rendering.Abstractions`, `MGUI.Shared` |
| `MGUI.FontStashSharp` | `MGUI.Rendering.Abstractions`, `MGUI.MonoGame.Integration`, `MGUI.Shared` |
| `NvgSharp.Text.MonoGame` | `NvgSharp.MonoGame` |

`MGUI.Rendering.Abstractions` and `NvgSharp.MonoGame` list no `ProjectReference` to another project of these two solutions.

### What no project references

`CasaEngine.Launcher`, `CasaEngine.Demos`, `SandBoxGame`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`, `CasaEngine.AposShapes` and `CasaEngine.Tests` are referenced by no project. `CasaEngine.Demos` is still tied to `CasaEngine.Tests` by linked sources, not by a `ProjectReference`: the test project compiles ten of its `.cs` files (the main menu screen, the demo help overlay and text helpers such as `DemoControl`, `DemoCameraFraming`, `DemoSheetText`, `DemoBindingText`, `AnimationHudText`, `AudioHudText`) and links two XAML files of `CasaEngine.Demos/Content/Screens/` (`main-menu.xaml`, `demo-help.xaml`) into its output. `CasaEngine.Editor`, `CasaEngine.Editor.Cli`, `CasaEngine.Editor.Mcp`, `CasaEngine.RPGDemo`, `CasaEngine.GameInstanceSample` and `Spinner.Editor` are referenced by `CasaEngine.Tests` only. No project reference joins the editor to the gameplay libraries of `Projects/`: each gameplay library holds a `Plugin : IPlugin` (`Spinner.Runtime` a `SpinnerPlugin : IPluginWithContext`), and `IPlugin`, `AssemblyManager` and `ScriptAssemblyHost` are in `CasaEngine/Engine/Plugins/`. How a gameplay DLL is loaded is in [the application architecture](application-and-game-loop.md).

## Responsibilities

The 34 systems of the retrodocumentation (S01 to S34), the splines added later (S35), and where each one is documented. A document is in one folder only: an architecture page here, a guide for someone who makes a game in [`docs/engine/`](../engine/README.md), a guide for someone who uses the editor in [`docs/editor/`](../editor/README.md). `n/a` means the coverage tracker records no document of that kind for the system. S27 and S34 were reviewed only for duplicates and imitations and have no guide.

The code column gives the main folders. A path that starts with a project name (`CasaEngine.Editor/`, `CasaEngine.EditorServices/`, `CasaEngine.Shaders/`, `CasaEngine.Compiler/`, `CasaEngine.AposShapes/`, `CasaEngine.Demos/`, `CasaEngine.Launcher/`, `GizmoTool/`, `Projects/`, `Tools/`) is relative to the repository root; any other path is relative to `CasaEngine/`. The source of the folders is the system sheets of [the systems inventory](../audits/retrodoc-audit-systems.md), checked against the directory listing.

| Id | System | Main code | Architecture | Engine guide | Editor guide | Review |
|---|---|---|---|---|---|---|
| S01 | Application and game loop | `Framework/Application/`, `Framework/Configuration/`, `Engine/Environment/`, `Engine/Plugins/`, `Core/Logging/` | [application-and-game-loop](application-and-game-loop.md) | [application-and-game-loop](../engine/application-and-game-loop.md) | n/a | [review](../audits/retrodoc-review-application-and-game-loop.md) |
| S02 | World, scene, entities and components | `Framework/Scene/`, `Framework/Gameplay/` | [world-and-entities](world-and-entities.md) | [world-and-entities](../engine/world-and-entities.md) | [world-and-entities-editor](../editor/world-and-entities-editor.md) | [review](../audits/retrodoc-review-world-and-entities.md) |
| S03 | Cameras and views | `Framework/Scene/Cameras/`, `Framework/Rendering/` (root files) | [cameras-and-views](cameras-and-views.md) | [cameras-and-views](../engine/cameras-and-views.md) | n/a | [review](../audits/retrodoc-review-cameras-and-views.md) |
| S04 | Input | `Engine/Input/`, `Framework/Input/` | [input](input.md) | [input](../engine/input.md) | n/a | [review](../audits/retrodoc-review-input.md) |
| S05 | Physics and collision | `Engine/Physics/`, `Framework/Physics/`, `Framework/Application/Components/Physics/` | [physics-and-collision](physics-and-collision.md) | [physics-and-collision](../engine/physics-and-collision.md) | n/a | [review](../audits/retrodoc-review-physics-and-collision.md) |
| S06 | Character motion | `Framework/Scene/CharacterMotion/` | [character-motion](character-motion.md) | [character-motion](../engine/character-motion.md) | n/a | [review](../audits/retrodoc-review-character-motion.md) |
| S07 | Scripting and coroutines | `Framework/Scripting/`, `CasaEngine.EditorServices/Scripting/`, `CasaEngine.EditorServices/Scaffolding/` | [scripting-and-coroutines](scripting-and-coroutines.md) | [scripting-and-coroutines](../engine/scripting-and-coroutines.md) | [scripting-and-coroutines-editor](../editor/scripting-and-coroutines-editor.md) | [review](../audits/retrodoc-review-scripting-and-coroutines.md) |
| S08 | Save games | `Framework/SaveGames/` | n/a | [save-games](../engine/save-games.md) | n/a | [review](../audits/retrodoc-review-save-games-guide.md) |
| S09 | Assets: catalog, loading, serialization | `Framework/Assets/`, `Core/Serialization/`, `CasaEngine.EditorServices/` (import, catalog) | [assets](assets.md) | [assets](../engine/assets.md) | [assets-editor](../editor/assets-editor.md) | [review](../audits/retrodoc-review-assets.md) |
| S10 | 3D render pipeline | `Framework/Rendering/` with `Draw/`, `PostProcess/`, `Shadows/` | [render-pipeline](render-pipeline.md) | [render-pipeline](../engine/render-pipeline.md) | n/a | [review](../audits/retrodoc-review-render-pipeline.md) |
| S11 | Environment, sky and lens flare | `Framework/Rendering/Environment/` | [environment-and-sky](environment-and-sky.md) | [environment-and-sky](../engine/environment-and-sky.md) | n/a | [review](../audits/retrodoc-review-environment-and-sky.md) |
| S12 | Materials and shaders | `Framework/Materials/`, `Framework/Rendering/Shaders/`, `CasaEngine.Shaders/`, `Content/Shaders/` | [materials-and-shaders](materials-and-shaders.md) | [materials-and-shaders](../engine/materials-and-shaders.md) | [materials-and-shaders-editor](../editor/materials-and-shaders-editor.md) | [review](../audits/retrodoc-review-materials-and-shaders.md) |
| S13 | Static and skinned 3D models | `Framework/Rendering/Models/`, `Framework/Assets/Loaders/`, `CasaEngine.EditorServices/Import/` | [models](models.md) | [models](../engine/models.md) | [models-editor](../editor/models-editor.md) | [review](../audits/retrodoc-review-models.md) |
| S14 | Skeletal animation | `Framework/Animations/`, `Framework/Assets/Animations/` | [skeletal-animation](skeletal-animation.md) | [skeletal-animation](../engine/skeletal-animation.md) | [skeletal-animation-editor](../editor/skeletal-animation-editor.md) | [review](../audits/retrodoc-review-skeletal-animation.md) |
| S15 | Sprites | `Framework/Assets/Sprites/`, `Framework/Rendering/Depth/`, `Framework/Rendering/Draw2D/` | [sprites](sprites.md) | [sprites](../engine/sprites.md) | [sprites-editor](../editor/sprites-editor.md) | [review](../audits/retrodoc-review-sprites.md) |
| S16 | 2D animation | `Framework/Assets/Animations/` (`Animation2d*` files) | [animation2d](animation2d.md) | [animation2d](../engine/animation2d.md) | [animation2d_editor_casaengine](../editor/animation2d_editor_casaengine.md) | [review](../audits/retrodoc-review-animation2d.md) |
| S17 | Tile maps | `Framework/Assets/TileMap/`, `CasaEngine.EditorServices/Tiled/` | [tilemaps](tilemaps.md) | [tilemaps](../engine/tilemaps.md) | [tilemaps-editor](../editor/tilemaps-editor.md) | [review](../audits/retrodoc-review-tilemaps.md) |
| S18 | 2D backdrop layers and screen effects | `Framework/Rendering/` with `ScrollingLayers/`, `CellularLayers/`, `EffectQuads/`, `ScreenEffects/`, `ScreenFeedback/`, `FrozenFrames/` | [backdrop-layers-and-screen-effects](backdrop-layers-and-screen-effects.md) | [backdrop-layers-and-screen-effects](../engine/backdrop-layers-and-screen-effects.md) | n/a | [review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md) |
| S19 | Particles | `Framework/Particles/` | [particles](particles.md) | [particles](../engine/particles.md) | [particles-editor](../editor/particles-editor.md) | [review](../audits/retrodoc-review-particles.md) |
| S20 | Audio | `Framework/Audio/` | [audio](audio.md) | [audio](../engine/audio.md) | [audio-editor](../editor/audio-editor.md) | [review](../audits/retrodoc-review-audio.md) |
| S21 | MDEC video | `Framework/Video/` | [video-guide](video-guide.md) | [video-guide](../engine/video-guide.md) | n/a | [review](../audits/retrodoc-review-video-guide.md) |
| S22 | Cutscenes | `Framework/Cutscenes/` | [cutscenes](cutscenes.md) | [cutscenes](../engine/cutscenes.md) | [cutscene-editor](../editor/cutscene-editor.md) | [review](../audits/retrodoc-review-cutscenes.md) |
| S23 | Dialogue and bitmap fonts | `Framework/Dialogue/`, `Framework/Assets/Fonts/`, `CasaEngine.Compiler/Dialogue/` | [dialogue-and-fonts](dialogue-and-fonts.md) | [dialogue-and-fonts](../engine/dialogue-and-fonts.md) | n/a | [review](../audits/retrodoc-review-dialogue-and-fonts.md) |
| S24 | UI screens | `Framework/UI/`, `CasaEngine.AposShapes/` | [ui-screens](ui-screens.md) | [ui-screens](../engine/ui-screens.md) | [ui-screens-editor](../editor/ui-screens-editor.md) | [review](../audits/retrodoc-review-ui-screens.md) |
| S25 | AI: navigation and steering | `Framework/AI/Navigation/` | [ai-navigation](ai-navigation.md) | [ai-navigation](../engine/ai-navigation.md) | n/a | [review](../audits/retrodoc-review-ai-navigation.md) |
| S26 | AI: decision and learning | `Framework/AI/Messaging/`, `Framework/AI/StateMachines/` | n/a | [ai-decision](../engine/ai-decision.md) | n/a | [review](../audits/retrodoc-review-ai-decision.md) |
| S27 | Core utilities | `Core/Collections/`, `Core/Packing/`, `Core/Math/`, `Core/Design/`, `Core/Inspection/`, `Core/Randomization/`, `Core/Text/`, `Core/Time/`, `Engine/Geometry/`, `Engine/Primitives/`, `Framework/Common/`, `Framework/Debug/` | n/a | n/a | n/a | [review](../audits/retrodoc-review-core-utilities.md) |
| S28 | Editor shell | `CasaEngine.Editor/` (`GameEditor.cs`, menus, log, preferences, layouts, launcher, history) | [editor-shell](editor-shell.md) | n/a | [editor-shell](../editor/editor-shell.md) | [review](../audits/retrodoc-review-editor-shell.md) |
| S29 | World editing | `CasaEngine.Editor/Controls/`, `CasaEngine.Editor/Runtime/`, `GizmoTool/` | [world-editing](world-editing.md) | n/a | [world-editing](../editor/world-editing.md) | [review](../audits/retrodoc-review-world-editing.md) |
| S30 | Play in editor | `CasaEngine.Editor/PlayMode/` | [play-in-editor-guide](play-in-editor-guide.md) | n/a | [play-in-editor](../editor/play-in-editor.md) | [review](../audits/retrodoc-review-play-in-editor-guide.md) |
| S31 | Content Browser | `CasaEngine.Editor/ContentBrowser/`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` | n/a | n/a | [content-browser](../editor/content-browser.md) | [review](../audits/retrodoc-review-content-browser.md) |
| S32 | Remote control and automation | `CasaEngine.Remote/`, `CasaEngine.Editor/Remote/`, `Tools/CasaEngine.Editor.*`, `Tools/automation-smokes.sh` | [remote-control-and-automation](remote-control-and-automation.md) | n/a | [editor-remote-control](../editor/editor-remote-control.md) | [review](../audits/retrodoc-review-remote-control-and-automation.md) |
| S33 | Demos and sample projects | `CasaEngine.Demos/`, `Projects/`, `CasaEngine.Launcher/` | n/a | [demos-and-samples](../engine/demos-and-samples.md) | n/a | [review](../audits/retrodoc-review-demos-and-samples.md) |
| S34 | Repository tooling | `Tools/check_docs.py`, `Tools/migrate-sprite-collisions-to-keyframes.py` | n/a | n/a | n/a | [review](../audits/retrodoc-review-repo-tooling.md) |
| S35 | Splines | `Framework/Splines/` | [splines](splines.md) | [splines](../engine/splines.md) | n/a | n/a |

The older reference pages of a system stay in `docs/engine/` and `docs/editor/`; the full list per system is in [the coverage tracker](../documentation-coverage.md) (section "Existing documents by system"). The step-by-step tutorials are in [the tutorials index](../tutorials/README.md). For what the repository holds and how to build and start it, read [the engine overview](../engine/overview.md); for the words of the engine read [core concepts](../engine/core-concepts.md); the one-line list of the architecture documents is [the architecture index](README.md); the reasons behind a choice are in [the decisions (ADR)](../decisions/README.md).

The top-level folders of the runtime project, for orientation: `CasaEngine/Core/` (`Collections`, `Design`, `Inspection`, `Logging`, `Math`, `Packing`, `Randomization`, `Serialization`, `Text`, `Time`), `CasaEngine/Engine/` (`Environment`, `Geometry`, `Input`, `Physics`, `Plugins`, `Primitives`) and `CasaEngine/Framework/` (`AI`, `Animations`, `Application`, `Assets`, `Audio`, `Common`, `Configuration`, `Cutscenes`, `Debug`, `Dialogue`, `Gameplay`, `Input`, `Materials`, `Particles`, `Physics`, `Rendering`, `SaveGames`, `Scene`, `Scripting`, `UI`, `Video`).

## Entry points

Six projects have a program entry.

| Executable | Entry code | What starts |
|---|---|---|
| `CasaEngine.Editor` | `CasaEngine.Editor/Program.cs`, `Main(string[] args)` | `EditorAutomationOptions.Parse(args)`, then `GameEditor.Run()`. Any exception that escapes `GameEditor.Run()` is written to a diagnostics file (`editor-automation-error.txt` in the current folder by default) and rethrown. |
| `CasaEngine.Launcher` | `CasaEngine.Launcher/Program.cs`, `Main(string[] args)` | Sets `EngineEnvironment.ProjectPath` from `args[0]`, builds the runtime context with `MguiViewRuntimeFactory`, runs a `CasaEngineGame`. |
| `CasaEngine.Demos` | `CasaEngine.Demos/Program.cs` | `DemosGame.Run()`. |
| `SandBoxGame` | `Projects/SandBoxGame/Program.cs` | `SandBoxGame.SandBoxGame.Run()`. |
| `casa-editor` | `Tools/CasaEngine.Editor.Cli/Program.cs` | `CliApp.RunAsync(args, ...)`. |
| `casa-editor-mcp` | `Tools/CasaEngine.Editor.Mcp/Program.cs` | An MCP server on stdio; `--pid <editor process id>` selects the editor. |

`CasaEngineGame` (`CasaEngine/Framework/Application/CasaEngineGame.cs`) derives from the MonoGame `Game`; `DemosGame` and `SandBoxGame` derive from it. `GameEditor` (`CasaEngine.Editor/GameEditor.cs`) also derives from `Game`, and does not derive from `CasaEngineGame`; it hosts `HostedEditorGameAdapter`, an internal `CasaEngineGame` subclass (`CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs`, see [the application architecture](application-and-game-loop.md)). The frame order of the runtime is in [the application and game loop architecture](application-and-game-loop.md); the editor frame is in [the editor shell architecture](editor-shell.md); the two command-line tools are in [the remote control architecture](remote-control-and-automation.md). Read [the application and game loop architecture](application-and-game-loop.md) first for the runtime. The state of every system's documents, with its known limits, is in [the documentation coverage](../documentation-coverage.md); the rules for contributors and agents, including the build, the tests and the runtime and editor separation (sections 6 and 9.9), are in [AGENTS.md](../../AGENTS.md).

## Lifecycles

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Update and render order

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Data flows

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Memory and ownership

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Threading

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Events

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Serialization

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Asset pipeline

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Errors

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Extension points

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Performance constraints

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Patterns in use

Not applicable: this page maps the projects, not one system; see the architecture page of each system in the [Responsibilities](#responsibilities) map.

## Related ADRs

- [ADR-0389](../decisions/0389-documentation-categories-verification-line-and-coverage-tracker.md): the four documentation categories, the `Verification` line and the coverage tracker.
- [ADR-0173](../decisions/0173-documentation-layout.md): one index per folder, finished plans kept as summaries.
- [ADR-0044](../decisions/0044-runtime-save-games.md): the save game, a runtime write path.
- [ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md): the runtime loads and the editor saves; the allowed runtime writes.
- [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md): the remote control that the `casa-editor` and `casa-editor-mcp` projects serve.
- [ADR-0178](../decisions/0178-backfill-architecture-editor-refacto.md) and [ADR-0181](../decisions/0181-backfill-audit-verify-editor-ingame-separation.md): backfilled decisions of the plans on separating the runtime from the editor authoring code.
- [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) and [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md): two decisions cited in the known exceptions above.
