# CasaEngine overview

> **Status:** Implemented
> **Verified against:** `f041715a5`
> **Verification:** code, build, tests, demo, editor
> **Summary:** The first page for someone who wants to make a game with CasaEngine: what the repository holds, what to install, the build and test commands, how to start the demos, a sample project and the editor, and a map from each system to its engine guide, editor guide and tutorial.
> **Code:** `Directory.Build.props`, `.gitmodules`, `CasaEngine.MonoGame.sln`, `CasaEngine.Editor.MonoGame.sln`, `CasaEngine/CasaEngine.csproj`, `CasaEngine.Demos/Program.cs`, `CasaEngine.Demos/DemosGame.cs`, `CasaEngine.Launcher/Program.cs`, `CasaEngine.Editor/EditorAutomationOptions.cs`

This page is a map. It states what the repository contains and links the guide that describes each part; it does not repeat the guides. Read [core-concepts.md](core-concepts.md) next for the words of the engine.

## Objective

CasaEngine is a game engine written in C# on MonoGame, with a runtime and an editor (`AGENTS.md`, section 1). It is not a generic application framework: it is built to make games. The runtime, the demos, the launcher, the editor and the tests target `net9.0-windows` (`DotNetVersion` is `9.0` and `WindowsTargetFramework` is `net$(DotNetVersion)-windows` in `Directory.Build.props`). The compilers, the shaders project and the remote-control tools target `net9.0` (`BaseTargetFramework`).

For a game maker, the repository holds:

| Part | Folder | What it is |
|---|---|---|
| Runtime | `CasaEngine/` | The engine library a game references. |
| Editor | `CasaEngine.Editor/` | The editor application. It builds with its services (`CasaEngine.EditorServices/`) in `CasaEngine.Editor.MonoGame.sln`. |
| Demos | `CasaEngine.Demos/` | One application with 46 small demos behind a main screen (`AddDemo` is called 46 times in `DemosGame.LoadContentPrivate`, and the title of the main screen reads `CasaEngine demos (46)`). |
| Launcher | `CasaEngine.Launcher/` | A game host: it takes a project file and runs that project (`Program.Main`). |
| Sample projects | `Projects/` | Project folders (a JSON project file, `AssetInfos.json`, worlds and assets) that the launcher runs and the editor opens, and four code projects: three gameplay DLLs (`CasaEngine.RPGDemo`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`) and the `SandBoxGame` executable. |
| Tests | `CasaEngine.Tests/` | The test project. |

The engine covers these areas. Each line links its guide.

- 3D rendering: [render-pipeline.md](render-pipeline.md), [materials-and-shaders.md](materials-and-shaders.md), [models.md](models.md), [environment-and-sky.md](environment-and-sky.md), [cameras-and-views.md](cameras-and-views.md).
- 2D rendering: [sprites.md](sprites.md), [tilemaps.md](tilemaps.md), [backdrop-layers-and-screen-effects.md](backdrop-layers-and-screen-effects.md), [particles.md](particles.md).
- Animation: [skeletal-animation.md](skeletal-animation.md) for 3D, [animation2d.md](animation2d.md) for 2D.
- Physics and character motion: [physics-and-collision.md](physics-and-collision.md) (bepuphysics2: `CasaEngine.csproj` references `BepuPhysics`, `Directory.Packages.props` pins 2.5.0-beta.29), [character-motion.md](character-motion.md).
- Audio and video: [audio.md](audio.md), [video-guide.md](video-guide.md).
- User interface: [ui-screens.md](ui-screens.md), screens built on MGUI.
- Cutscenes and dialogue: [cutscenes.md](cutscenes.md), [dialogue-and-fonts.md](dialogue-and-fonts.md).
- Navigation and decision: [ai-navigation.md](ai-navigation.md), [ai-decision.md](ai-decision.md).
- Scripts and coroutines: [scripting-and-coroutines.md](scripting-and-coroutines.md).
- Saving the player's progress: [save-games.md](save-games.md).
- Keeping the options of the player: [user-settings.md](user-settings.md).

The status of a guide (`Implemented` or `Partial`) is on its first lines. A `Partial` guide says what is missing.

## Prerequisites and build

- **.NET SDK 9.** `Directory.Build.props` sets `DotNetVersion` to `9.0`. There is no `global.json` in the repository, so no SDK version is pinned. The applications target Windows (`net9.0-windows`). `README.md` names Visual Studio 2022 and .NET 9 for Windows.
- **Git submodules.** `.gitmodules` declares `MGUI` (branch `develop`) and `NvgSharp` (branch `master`). After a clone, from the repository root:

  ```text
  git submodule update --init --recursive
  ```

- **Build commands**, from the repository root:

  ```text
  dotnet build CasaEngine.MonoGame.sln
  dotnet build CasaEngine.Editor.MonoGame.sln
  ```

  The first builds the engine, the demos, the launcher and four code projects of `Projects/`: three gameplay DLL projects (`CasaEngine.RPGDemo`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.WalkMeshSample`) and the `SandBoxGame` executable. The second builds the editor, its services, the compilers, the shaders, `GizmoTool` and the remote-control tools (`casa-editor` and its MCP server).

- **Tests**, from the repository root:

  ```text
  dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj
  ```

After a Debug build the executables are:

| Application | Path |
|---|---|
| Demos | `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` |
| Launcher | `CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe` |
| Editor | `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe` |

## Start a demo

`DemosGame` builds the path of its project file from the current folder: `Path.Combine(Environment.CurrentDirectory, "Content", "DemosGame.json")`. The build copies `Content\DemosGame.json` next to the executable. Start the demos with the current folder set to the output folder:

```text
cd CasaEngine.Demos/bin/Debug/net9.0-windows
./CasaEngine.Demos.exe
```

The log is written to `log.txt` in the current folder (`new FileLogger("log.txt")` in `DemosGame.Initialize`). Started from another folder, the demos stop with a `DirectoryNotFoundException` on `Content\DemosGame.json` (defect D2 of [the review](../audits/retrodoc-review-demos-and-samples.md); tried for [demos-and-samples.md](demos-and-samples.md)).

The application opens on its main screen: a tree of themes and demos on the left, the sheet of the selected demo on the right, and the Launch and Quit buttons at the bottom. It opens on the first demo, `Hello world`. Enter or a double click launches a demo; Esc returns to the main screen. The keys, the themes and the environment variables that start a given demo directly are in [demos-main-menu.md](demos-main-menu.md). What to look at in each demo is in [demos-check-notes.md](demos-check-notes.md) and the catalogue [demos-and-samples.md](demos-and-samples.md).

## Run a sample project

The launcher takes the path of a project file as its first argument and runs that project (`CasaEngine.Launcher/Program.cs`: `var projectFileName = args[0];`). Fifteen of the seventeen sample READMEs give this command, from the repository root (the READMEs of `SkinnedAnimationSample` and `SourceEffectSample` do not; `EmptyProject` and `RPGDemo` have no README). For `Projects/PerspectiveCameraSample`:

```text
dotnet run --project CasaEngine.Launcher -- Projects/PerspectiveCameraSample/PerspectiveCameraSample.json
```

This command needs `dotnet build CasaEngine.MonoGame.sln` done first, because the sample has gameplay code: `Projects/PerspectiveCameraSample/PerspectiveCameraSample.json` names `CasaEngine.PerspectiveCameraSample.dll` in `GameplayDllName`. `OrientedSpriteSample` (the same DLL), `WalkMeshSample` (`CasaEngine.WalkMeshSample.dll`) and `RPGDemo` (`CasaEngine.RPGDemo.dll`) are in the same case; the other project files leave `GameplayDllName` empty.

The launcher executable started without an argument stops with an `IndexOutOfRangeException` and no usage message (defect D1 of [the review](../audits/retrodoc-review-demos-and-samples.md)). `dotnet run --project CasaEngine.Launcher` without `--` was not tried: `CasaEngine.Launcher/Properties/launchSettings.json` declares a profile whose arguments name the RPGDemo project file. The game writes `log.txt` in the current folder.

## Open a project in the editor

Start `CasaEngine.Editor.exe` with no option and it shows the project launcher window. To open a project at once, give it the project file:

```text
CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/EmptyProject/empty.json
```

`--project` is read in `EditorAutomationOptions`. The other start-up options, and the menus, panels and shortcuts of the editor, are in [editor-shell.md](../editor/editor-shell.md). To try the editor without risk to the samples, work on a copy of a sample folder: saving in the editor writes into the folder of the open project.

## Map of the guides

Each row is a system with at least one engine guide, editor guide or tutorial. A dash means the system has no document of that kind. The state of every system is in [documentation-coverage.md](../documentation-coverage.md).

| System | Engine guide | Editor guide | Tutorial |
|---|---|---|---|
| Application and game loop | [application-and-game-loop.md](application-and-game-loop.md) | — | — |
| World, entities and components | [world-and-entities.md](world-and-entities.md), [entity-component-lifecycle.md](entity-component-lifecycle.md) | [world-and-entities-editor.md](../editor/world-and-entities-editor.md) | [first-scene-in-code.md](../tutorials/first-scene-in-code.md) |
| Cameras and views | [cameras-and-views.md](cameras-and-views.md) | — | — |
| Input | [input.md](input.md), [player-input.md](player-input.md) | — | — |
| Physics and collision | [physics-and-collision.md](physics-and-collision.md) | — | — |
| Character motion | [character-motion.md](character-motion.md), [walk-mesh.md](walk-mesh.md) | — | [character-on-a-walk-mesh.md](../tutorials/character-on-a-walk-mesh.md) |
| Scripting and coroutines | [scripting-and-coroutines.md](scripting-and-coroutines.md) | [scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md) | — |
| Save games | [save-games.md](save-games.md) | — | [save-game.md](../tutorials/save-game.md) |
| Player settings | [user-settings.md](user-settings.md) | — | — |
| Assets | [assets.md](assets.md) | [assets-editor.md](../editor/assets-editor.md) | — |
| 3D render pipeline | [render-pipeline.md](render-pipeline.md) | — | — |
| Environment and sky | [environment-and-sky.md](environment-and-sky.md) | — | — |
| Materials and shaders | [materials-and-shaders.md](materials-and-shaders.md) | [materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md) | [materials.md](../tutorials/materials.md) |
| 3D models | [models.md](models.md) | [models-editor.md](../editor/models-editor.md) | — |
| Skeletal animation | [skeletal-animation.md](skeletal-animation.md) | [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md) | [skinned-character.md](../tutorials/skinned-character.md) |
| Sprites | [sprites.md](sprites.md) | [sprites-editor.md](../editor/sprites-editor.md) | [sprites.md](../tutorials/sprites.md) |
| 2D animation | [animation2d.md](animation2d.md) | [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md) | [animation2d.md](../tutorials/animation2d.md) |
| Tile maps | [tilemaps.md](tilemaps.md) | [tilemaps-editor.md](../editor/tilemaps-editor.md) | [tile-map.md](../tutorials/tile-map.md) |
| Backdrop layers and screen effects | [backdrop-layers-and-screen-effects.md](backdrop-layers-and-screen-effects.md) | — | — |
| Particles | [particles.md](particles.md) | [particles-editor.md](../editor/particles-editor.md) | [particles.md](../tutorials/particles.md) |
| Audio | [audio.md](audio.md) | [audio-editor.md](../editor/audio-editor.md) | [sound-and-mixer.md](../tutorials/sound-and-mixer.md) |
| Video | [video-guide.md](video-guide.md) | — | — |
| Cutscenes | [cutscenes.md](cutscenes.md) | [cutscene-editor.md](../editor/cutscene-editor.md) | [cutscene.md](../tutorials/cutscene.md) |
| Dialogue and bitmap fonts | [dialogue-and-fonts.md](dialogue-and-fonts.md) | — | — |
| UI screens | [ui-screens.md](ui-screens.md) | [ui-screens-editor.md](../editor/ui-screens-editor.md) | [ui-screen.md](../tutorials/ui-screen.md) |
| AI: navigation and steering | [ai-navigation.md](ai-navigation.md) | — | — |
| AI: decision and learning | [ai-decision.md](ai-decision.md) | — | — |
| Editor shell | — | [editor-shell.md](../editor/editor-shell.md) | — |
| World editing | — | [world-editing.md](../editor/world-editing.md) | [first-world-in-the-editor.md](../tutorials/first-world-in-the-editor.md) |
| Play in editor | — | [play-in-editor.md](../editor/play-in-editor.md) | — |
| Content Browser | — | [content-browser.md](../editor/content-browser.md) | — |
| Remote control and automation | — | [editor-remote-control.md](../editor/editor-remote-control.md) | — |
| Demos and sample projects | [demos-main-menu.md](demos-main-menu.md), [demos-and-samples.md](demos-and-samples.md) | — | — |

The folders also hold pages that are not in this map because they describe one feature of a system (for example `light-component.md` or `shadow-settings.md`): each guide of the table links its own. The full lists are in [README.md](README.md), [../editor/README.md](../editor/README.md) and [../tutorials/README.md](../tutorials/README.md).

## Limitations

- This page is a map, not a specification. A statement here that differs from a linked guide is a defect of this page.
- The demos were started once for this page, from a temporary copy of the Debug output, with the current folder set to that copy: the main screen opened on `Hello world` and the run ended through the screenshot variables, which close the application after the capture.
- The commands of this page were replayed once on 2026-12-23 at `f041715a5`, with the .NET SDK 11.0.100, on already built solutions (incremental builds). `git submodule update --init --recursive` changed nothing. `dotnet build CasaEngine.MonoGame.sln` succeeded with no error. `dotnet build CasaEngine.Editor.MonoGame.sln` first failed with `MSB3021` because a running `casa-editor-mcp` server locked its own files in `Tools/CasaEngine.Editor.Mcp/bin`; it succeeded with no error once the locked files were renamed. Stop that server before building, or expect this error.
- `dotnet test` ran 12 080 tests: 12 079 passed and 1 failed, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (it expects 0 allocated bytes and measures 240). The same test fails in the reference of [retrodoc-audit.md](../audits/retrodoc-audit.md), section 2: the command exits with code 1 at this commit.
- The launcher command opened the window of `PerspectiveCameraSample`, and the editor command opened `EmptyProject`, each from a temporary copy of the project folder; each window was closed after about 20 seconds, and nothing was played or checked inside them. The other sample projects were not started for this page.
- No SDK version is pinned: a .NET SDK 9 is what the project properties ask for; the minimum feature band was not checked.

## Where to go next

- [core-concepts.md](core-concepts.md): project, world, entity, component, asset and the update and draw loop.
- [first-world-in-the-editor.md](../tutorials/first-world-in-the-editor.md): make a world in the editor and save it.
- [first-scene-in-code.md](../tutorials/first-scene-in-code.md): the same result from C#, on the `Hello world` demo.
- [overview.md](../architecture/overview.md): how the engine is built, for someone who wants to contribute.

## Links

- Index of the engine guides: [README.md](README.md).
- Coverage tracker: [documentation-coverage.md](../documentation-coverage.md).
- Review of the demos and samples: [retrodoc-review-demos-and-samples.md](../audits/retrodoc-review-demos-and-samples.md).
