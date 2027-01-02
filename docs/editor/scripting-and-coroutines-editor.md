# Scripts editor

> **Status:** Implemented
> **Verified against:** `82f80707d`; the errors of a project creation against `e249e3dc2 + this change`; the report of a `dotnet` that cannot be started against `da266817b + this change`; the removal of the old builds and copies against `0dfff40df + this change`; the rebuild after an added, renamed or removed source against `2020d9962 + this change`; the English texts of a new project against `16a193154 + this change`; the escaping of the engine path against `9d964da6a + this change`; the build of the scripts in the background against `1379e5f8c` (tests; in the editor, by remote control: Play during a slowed build with an entity moved meanwhile, a compile error, a Play withdrawn by `play.stop`, the editor closed during a build and reopened)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How the editor handles the gameplay scripts of a project: the C# gameplay project that New Project generates, the File > Build Scripts command and the rebuild that Play runs, what happens to the open world when the scripts are reloaded, and the Script row of the Inspector that assigns a script to a world or an entity.
> **Code:** `CasaEngine.Editor/GameEditor.cs` (`BuildMenuBar`, `RebuildScriptsNow`, `MustBuildScriptsBeforePlay` and `GameEditor.ScriptBuilds.cs`, `PrepareWorldsForScriptReload`, `StartPlayMode`), `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Inspector/ScriptValueEditor.cs`, `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs`, `CasaEngine.EditorServices/Scripting/` (`EditorScriptBuildService`, `EditorScriptReloadCoordinator`, `EditorScriptAssemblyService`, `ScriptBuildResult`), `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs`, `CasaEngine.EditorServices/EditorProjectAuthoringService.cs`

The editor does not edit C# code: you write the scripts in your own C# editor, on the project the editor generated. What the editor does is build that project, load the result, and let you assign a script class to a world or an entity. The language side (what a script is, its callbacks, coroutines) is in [../engine/scripting-and-coroutines.md](../engine/scripting-and-coroutines.md).

The editor builds the project with `dotnet build` in the background: you go on working, the World Viewport says `Building scripts...`, and a failed build is reported in the Logs panel.

## Objective

- Get a C# project for the gameplay of a project, ready to build, at the moment the project is created.
- Compile that project from the editor, and see the new scripts without restarting it.
- Choose, for the world or for an entity, the script class it runs.

## Prerequisites

- An open project. A project made with New Project has a gameplay C# project; an older project has one only if its project file sets `GameplayCsprojName`.
- The .NET SDK: the build starts the program `dotnet` (`EditorScriptBuildService.Build`), so `dotnet` must be found on the machine.
- The C# project finds `CasaEngine.dll` through the file `CasaEngine.EnginePath.props` in its folder, which the editor writes (see Actions). A build outside the editor needs that file, or the environment variable `CASAENGINE_PATH`.
- Play mode stopped: Build Scripts is refused while a play session runs (see Actions).

## Access

| What | How |
|---|---|
| Create a project with a gameplay C# project | `File` > `New Project` (opens the project launcher) > in the launcher `New Project` > `Name:`, `Path:`, `Create` |
| Build the scripts and reload them | `File` > `Build Scripts` |
| Build before Play, if the sources changed | Play: the Play toggle button of the World Viewport toolbar (a triangle icon), or the key F5 |
| Assign a script | Select an entity in the Hierarchy, or the world at the top of the Hierarchy; the `Script` category of the Inspector |

`File` > `Open Project` also opens the project launcher. Opening a project loads its gameplay assembly, if `GameplayDllName` is set; the Logs panel then says `Script assembly loaded: ...` with a path in the temporary folder of the machine (see Saving).

## Interface

The Inspector panel, on the right of the editor, shows the details of the selected world or entity. Its `Script` category is the first block of the details of an entity, above the `Entity` category (the capture below). The only thing in it is the row `Script`: a drop-down list. A second element appears at its right (an alert icon, or the text `!` when the icon is not available) when the name set on the world or entity does not resolve, and the explanation is written in a note under the row.

The Logs panel (the tab `Logs` in the bottom area, next to Content Browser) receives the lines of the build and the reload.

The Content Browser lists the `.cs` files of the project with the type label `Script` and a code-file icon (`ContentItemType.Script`); it has no script-specific action; the generic file actions of its context menu apply.

## Panels

- **Inspector** (the title of the panel is `Inspector`): the `Script` row, as above. When nothing is selected the panel shows a hint that begins `Select an entity or the world to ...`; the end of the text was cut by the width of the panel in the capture.
- **Logs** (`panel_output`; the title is `Logs`): where a build says what it did and what failed. The lines used by the scripts are listed in Actions.
- **World Viewport**: its toolbar holds the Play toggle button, the entry point of the build before Play.
- **Project launcher**: a window opened by `New Project` and `Open Project`, with a form `Name:` / `Path:` for a new project.

## Actions

- **New Project.** In the launcher, `Name:` (the field starts with `MyProject`), `Path:` (the field starts with your Documents folder, with a `…` button that opens a folder browser), `Cancel` and `Create`. `Create` asks for a name and a path (`Please enter a project name and path.` otherwise), creates the folder if it does not exist, adds the project to the recent list and creates the project. The project files go directly in the `Path` folder, not in a sub-folder named after the project. Creating the project writes:
  - `<Name>.json`, `DefaultWorld.world` and `AssetInfos.json` at the root of the folder;
  - `<Name>.sln` at the root, and a `Gameplay/` folder with `<Id>.Gameplay.csproj`, `.gitignore`, `GamePlugin.cs`, `Scripts/SampleProxy.cs` and `CasaEngine.EnginePath.props` (`<Id>` is the name with every character that is not a letter, a digit or `_` replaced by `_`; a name that begins with a digit gets a `_` in front, an empty one becomes `Game`);
  - the project settings `GameplayCsprojName` (`Gameplay/<Id>.Gameplay.csproj`) and `GameplayDllName` (`<Id>.Gameplay.dll`), then a first build whose result is copied to `<Id>.Gameplay.dll` at the root of the project folder. If that first build fails, the Logs panel says `Initial gameplay build failed for project '<Name>'; the project remains usable, Play will retry the build.`
  
  If the gameplay C# project already exists, the files of `Gameplay/` and the `.sln` are not rewritten; only `CasaEngine.EnginePath.props` is written again, when it is missing or when the engine folder it names no longer contains `CasaEngine.dll`. The editor also does that check each time it opens a project whose settings name a gameplay C# project. A folder that already holds `AssetInfos.json`, `DefaultWorld.world` or `<Name>.json` is refused with a message, the launcher staying open and no file being changed; a folder that holds only a project of another name is accepted. Outside the Debug configuration, an exception raised during the creation is swallowed and nothing is logged (D13, see the limitations).
- **A project with plugins.** When the project lists enabled plugins, `Build Scripts` and Play build and reload the plugins and the gameplay project together, with other rules than the steps below: see [editor-plugins.md](editor-plugins.md#build-and-reload).
- **File > Build Scripts.**
  1. Refused with the warning `Stop the play session before rebuilding the gameplay scripts.` while Play runs.
  2. Without `GameplayCsprojName`: the warning `No gameplay csproj is configured (GameplayCsprojName); nothing to build.` and nothing else.
  3. Otherwise `dotnet build` runs on the gameplay C# project, in the Debug configuration, into `<project>/.casaeditor/script-build/<date-time>-<id>/`. The Logs panel shows `Building gameplay scripts: <csproj>`. The build is stopped after 180 seconds (`Gameplay scripts build timed out after 180s.`). A project under a folder whose name holds `%` followed by two hexadecimal digits is refused with a message: MSBuild cannot build it. When `dotnet` cannot be started, for example because it is not on the `PATH` or because Windows did not finish creating the process in 30 seconds, the Logs panel says `dotnet could not be started:` followed by the cause, the previously loaded assembly stays in use and Play does not start.
  4. On errors, each MSBuild error line is written in the Logs panel prefixed with `[Scripts]`, and the previously loaded assembly stays in use. A failure without error line, for example when no installed .NET SDK fits the project, gives `dotnet build exited with code <n>.` followed by ten lines `dotnet` wrote, those of its error output first.
  5. The build runs in the background: the world can be edited meanwhile, and `Building scripts...` shows on the second row of the World Viewport toolbar. A second `Build Scripts` only logs `The gameplay scripts are already being built.`. The result is loaded once no mouse button is held, no edit is in progress and no text box has the keyboard; until then the toolbar says `Scripts built: loaded when the edit ends`. Opening or closing a project abandons the build: its result is never loaded.
  6. On success: the open world, as it is then, is captured in memory, the undo history of the world is emptied, the world is cleared and replaced by a copy rebuilt from the capture, the new assembly is copied to `<GameplayDllName>` at the project root (with its `.pdb`), the previous assembly is unloaded, and the new one is loaded (`Gameplay scripts reloaded.`). The two Inspectors refresh their Script row.
- **Play after a script change.** Starting Play (the Play button or F5) first compares the project's C# files (`*.cs` outside `bin` and `obj`, and the `.csproj` file) with the loaded assembly; if one is newer, if a `.cs` file was added, renamed or removed since that assembly was built (the list of its sources is kept in `.casaeditor/script-build/`), or if no assembly is loaded while a gameplay C# project is set, it logs `Gameplay scripts changed: rebuilding before play...` and runs the same build as Build Scripts. The Play button stays checked while it waits, and Play starts by itself once the build is loaded, with the world as it is then; if a source changed during the build, it is built again first. Clicking Play again, or F5, or Stop, takes the request back (`Play request withdrawn: the scripts are still built and loaded.`). When the build fails, Play does not start (`Play mode canceled: the gameplay code or the world is not ready.`).
- **Choose a script** (the `Script` row). Open the drop-down and click a class; see Editable properties.

## Editable properties

| Label | Applies to | Values | Default |
|---|---|---|---|
| `Script` | the selected world or the selected entity | the full names of the script classes of the loaded gameplay assembly, sorted, plus the current name when it is not among them | empty |

- The list is made of the classes that derive from `GameplayProxy`, are public, top-level, concrete, non generic and have a public parameterless constructor. It is built again each time the row is shown, so a reload is taken into account.
- The list has no empty entry: once a script is set, the row cannot be put back to empty. An empty name shows an empty drop-down; the editor never picks the first class for you.
- A name set in the data but that does not resolve stays in the list and shows the alert element and the note. The note gives the value, the file, the assemblies searched and a hint, as the engine message does ([../engine/scripting-and-coroutines.md](../engine/scripting-and-coroutines.md#common-errors)).
- The row is refused while the editor history is suspended, that is, during a play session.

## Workflow

1. `File` > `New Project`, `Name:` and `Path:`, `Create`. Wait for the first build to finish; the Logs panel tells whether it worked.
2. Open `<Name>.sln` (at the root of the project folder) in your C# editor. Edit `Gameplay/Scripts/SampleProxy.cs` or add a class that derives from `GameplayProxy`.
3. In the editor, `File` > `Build Scripts` (or Play, which builds if a file changed). Look at the Logs panel.
4. Select the world, or an entity, and choose the class in the `Script` row of the Inspector.
5. Save the project (`File` > `Save`) to write the script name in the world file.
6. Play. The script runs.

Steps 1 to 4 were checked in the code. In the running editor, only the opening of a project that has a gameplay assembly and the display of the `Script` row of an entity were seen; the Build Scripts command, the creation of a project and the choice of a class were not run (see the limitations).

## Shortcuts

- `F5` starts Play (`Shift+F5` stops it): `GameEditor`, `Keys.F5`. Starting Play builds the scripts when they are out of date.
- No shortcut is bound to Build Scripts.

## Saving

- Build Scripts does not save the project or the world.
- It writes, in the project folder: `.casaeditor/script-build/<date-time>-<id>/` (the full build output) and, at the root, the file named by `GameplayDllName` and its `.pdb`, overwritten at each successful build, so that the next session and a game that runs without the editor use the new scripts. The editor loads a copy, not this file: a copy of the DLL, its `.pdb` and its `.deps.json` goes to a new folder under the temporary folder of the machine (`casaeditor-scripts/<guid>/<guid>`, one first folder per editor), so the built file is never locked.
- Each successful build also writes the list of the sources to `.casaeditor/script-build/<assembly name>.sources.txt`, with the date of the assembly it describes; nothing is added beside the DLL, which the game ships with. A DLL that has no list for its date, built by an older version of the editor, by an IDE or copied from another machine, is built once more at the next Play.
- A build that fails or is cancelled leaves no build folder, unless a file in it is still in use. After a successful build, the editor deletes the older build folders: at most two stay, the new one and the one of the loaded assembly. A file in use stays (the rest of its folder is deleted), and so do a folder that is not named by a build and the folder of a build that still runs.
- The copies of an editor stay until it ends. They are deleted when a later editor first loads scripts; the copies of an editor still open are left. A copy made by an older version of the editor is deleted once it is more than seven days old.
- The script chosen in the Script row is part of the world or entity and is written by `File` > `Save` with the rest of the world (`script_class_name`, and the `script` node when the script has state).
- A key of the state that the script does not write in `Save` stays in the file, and the Logs panel names it once per session. A key inside a list element is not kept, and is named only when no element has it any more ([what the editor saves](../engine/scripting-and-coroutines.md#what-the-editor-saves-of-the-state)).
- When the `Save` of a script throws, the save is refused, the file does not change and the message names the script.
- A reload serializes the world into memory and builds a new world from it, so changes not yet saved are kept in that new world. Whether the editor still shows that world as modified after a reload was not checked.

## Undo and redo

- Build Scripts and the reload are not undoable. A successful reload empties the undo history of the world: earlier edits of the world cannot be undone afterwards.
- Choosing another class drops the saved state of the previous one at the next save. Undo brings the state back, until the scripts are reloaded.
- Choosing a script is undoable: the history entry is `Change Entity Script` for an entity and `Change World Script` for a world. Undo puts the previous name back and refreshes the row.

## Limitations

- The load of the built scripts, and the first build of a new project, still run while the window waits. A project with plugins builds its modules the same way: see [editor-plugins.md](editor-plugins.md#build-and-reload).
- The undo history of the world is emptied when the scripts are loaded, which may be a while after the click.
- The load waits while a mouse button is held, a value is being dragged, or a text field is being typed in (the Arguments field of Play excepted): the World Viewport then says `Scripts built: loaded when the edit ends`.
- A source that changes during a build that Play waits for is built once more, once only: if the sources still look changed after that second build, as with a file dated in the future, Play starts with what was just built and the Logs panel warns.
- Two editors open on the same project that start a build at nearly the same moment may both build into its `obj` folder, and one build can then fail: build again. Within one editor the builds of a project run one after the other.
- Closing the editor stops the `dotnet` it started. A process that `dotnet` had started itself, and everything when the editor is killed rather than closed, goes on: one that hangs stays until it is ended by hand.
- A failure after the world was cleared leaves the editor without a script assembly: only a failed build is handled. When the load of the new assembly fails after the world was cleared, the old assembly is already unloaded and the new one is not registered; and the File > Build Scripts handler has no `try`, so such an exception reaches the menu callback (D3; what MGUI does with it was not verified). See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).
- The test that decides if the scripts are out of date looks only at the folder of the `.csproj`: a change in a project that the C# project references (the engine, for the RPGDemo project), or in a source outside that folder, does not trigger a rebuild at Play.
- A project that cannot be created shows the message `Failed to create project:` with the cause and reopens the launcher, in every configuration. A failed first build only logs a warning.
- Only the C# file `Scripts/SampleProxy.cs` is generated (besides `GamePlugin.cs`). There is no command in the editor to create another script class, and no command to open the C# project in an IDE.
- `File` > `Build Scripts` is listed even when the project has no gameplay C# project; it only logs the warning above.
- The projects of `Projects/` build their scripts from sources of the repository that need the engine projects (`ProjectReference`), so a copy of such a sample made outside the repository cannot run Build Scripts as it is: its C# project must first reference the engine assemblies by path.
- Checked in the open editor on 2026-12-26, by remote control, on a copy of `Projects/WalkMeshSample` whose scripts read a key without writing it: the world, an entity, its copy and an entity asset keep the key when saved, a second save gives the same file, and Play after a change of the script rebuilds, reloads and starts with the same state. The two warnings of the kept keys appear once.
- Checked in the open editor on 2027-01-01, by remote control, on a copy of a new project whose build was slowed on purpose: the window keeps drawing and an entity can be moved during the build, and Play takes the moved world; a compile error is listed in the Logs panel and Play does not start; `play.stop` during the build withdraws the request, and the scripts are still loaded when the build ends; after the editor is closed during a build, a Play asked right after reopening starts (at that time the compiler was left to end by itself; since then closing stops it). Checked the same day with `input.replay`: `F5` from the Arguments field builds and starts Play; a click on Play during Build Scripts makes Play wait for that build, and a source dated in the future is built once more, then Play starts with a warning; opening another project during a build leaves its result unloaded; closing the editor during a build stops the compiler it started. Clicking the Play button a second time during a build was not tried in the editor (`play.stop` only).
- Not verified in the editor: the File menu itself (opened), Build Scripts from the menu, the refusal shown when a `Save` throws, New Project, the choice of a class in the list, the warning element.

## Screenshots

[scripting-and-coroutines-entity-script-row.png](../images/editor/scripting-and-coroutines-entity-script-row.png): the whole editor window (1600 x 900) on a copy of `Projects/WalkMeshSample`, with the entity `player` selected. The Inspector shows the component tree of the entity (Static Model, Sub Mesh [Root], Character controller, Solid Cylinder) and, below, the details: a `Script` category with one row `Script` and an empty drop-down (this entity has no script), then the `Entity` category. The panel is narrow: its header text reads `Entit` and the value of the `Policy Source` drop-down is cut.

![The Inspector with the Script row of an entity](../images/editor/scripting-and-coroutines-entity-script-row.png)

[scripting-and-coroutines-building-scripts.png](../images/editor/scripting-and-coroutines-building-scripts.png): the editor (1600 x 900) after a Play asked with a changed script. The Play button is checked, the World Viewport toolbar reads `Building scripts...`, and the Logs panel shows the build that started. The entity `Marker` is selected and stays editable.

![The editor while it builds the scripts](../images/editor/scripting-and-coroutines-building-scripts.png)

Not taken (manual captures to do): the File menu opened on `Build Scripts`; the Script row of the world with a class chosen; the alert element and its note for a name that does not resolve; the Logs panel after a Build Scripts.

## Links

- [../engine/scripting-and-coroutines.md](../engine/scripting-and-coroutines.md): the engine guide (script, callbacks, coroutines).
- [../architecture/scripting-and-coroutines.md](../architecture/scripting-and-coroutines.md): build service, reload, assembly host, state.
- [gameplay-csproj-scaffolding.md](gameplay-csproj-scaffolding.md): the generated C# project in detail.
- [play-in-editor.md](play-in-editor.md): the Play mode that runs the scripts.
- [editor-history.md](editor-history.md): the editor history.
- [editor-inspector.md](editor-inspector.md): the Inspector.
- [editor-remote-control.md](editor-remote-control.md): driving the editor from outside (no command builds the scripts; `play.start` builds them if needed).
- [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md): scripts by full name.
