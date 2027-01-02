# Scripts and coroutines architecture

> **Status:** Implemented
> **Verified against:** `82f80707d`; the errors of a project creation against `e249e3dc2 + this change`; the removal of the dynamic script compiler against `a06f65a39 + this change`; the report of a `dotnet` that cannot be started against `da266817b + this change`; the removal of the old builds and copies against `0dfff40df + this change`; the rebuild after an added, renamed or removed source against `2020d9962 + this change`; the stop of a coroutine against `e1ad8234f` + this change (tests); the bounded wait for the last output of a build against `bc8294f92` + this change (tests); the three steps of a rebuild, the turn of a project and the date of a built assembly against `6f5d62029` + this change (tests)

> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How the gameplay scripts are made, loaded and run: the `GameplayProxy` of a world or an entity, its creation by full name through `ElementFactory`, its saved state, the world-owned `CoroutineManager`, the assembly host and the editor services that build, copy and reload the gameplay assembly, and the scaffolder that generates the gameplay project.
> **Code:** `CasaEngine/Framework/Scripting/` (`GameplayProxy.cs`, `IGameplayProxy.cs`, `Coroutines/`; `ScriptArcBallCamera.cs` is a camera behaviour, see [cameras-and-views.md](cameras-and-views.md)), `CasaEngine/Engine/Plugins/` (`AssemblyManager.cs`, `ScriptAssemblyHost.cs`, `IPlugin.cs`), `CasaEngine/Framework/Assets/` (`ElementFactory.cs`, `ScriptTypeResolutionException.cs`, `ScriptTypeResolutionTolerance.cs`), `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/World/` (`World.cs`, `WorldRuntimeSystems.cs`), `CasaEngine.EditorServices/Scripting/`, `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs`, `CasaEngine.EditorServices/EditorProjectAuthoringService.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs`, `CasaEngine.Editor/GameEditor.cs`

This document describes the system S07 of the retrodocumentation audit as the code stands. How to write a script is in [../engine/scripting-and-coroutines.md](../engine/scripting-and-coroutines.md); the editor commands are in [../editor/scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md). The loading of the gameplay assembly at start-up is described once, in [application-and-game-loop.md](application-and-game-loop.md); this page covers only what the scripts add to it. The defects and duplicates quoted (D, X and C numbers) come from [the review](../audits/retrodoc-review-scripting-and-coroutines.md); each was read again in the code for this document, and nothing is corrected by it. No OpenSpec spec covers this system. Seen in the editor (2026-12-23, a copy of `Projects/WalkMeshSample`): the project opened, its gameplay assembly loaded, and the Script row of the Inspector showed for the entity `player` ([editor guide](../editor/scripting-and-coroutines-editor.md#screenshots)). Everything else here, the build and reload sequence included, comes from the code and the tests.

## Solutions and projects

| Project | What it holds for this system |
|---|---|
| `CasaEngine` (`CasaEngine/CasaEngine.csproj`, in both solutions) | `Framework/Scripting/` (`GameplayProxy`, `IGameplayProxy`, 12 files of `Coroutines/`), `Engine/Plugins/` (`AssemblyManager`, `ScriptAssemblyHost`, `IPlugin`), the script registry of `ElementFactory`, the callers in `Entity` and `World`. |
| `CasaEngine.EditorServices` (`CasaEngine.Editor.MonoGame.sln`) | `Scripting/` (build service, reload coordinator, assembly service, `ScriptBuildResult`), `Scaffolding/EditorGameplayProjectScaffolder.cs`, `EditorProjectAuthoringService`, `EditorEntityJsonSerializer` (writes the `script` node), `PlayMode/EditorWorldPlaySnapshot`. |
| `CasaEngine.Editor` (`CasaEngine.Editor.MonoGame.sln`) | `GameEditor` (menu, rebuild, Play), `EntityDetailsPanel` and `ScriptValueEditor` (the Script row), `ProjectLauncherWindow` (New Project). |
| `CasaEngine.Tests` | `CasaEngine.Tests/Scripting/` (17 files, 4 of them in `Coroutines/`), `CasaEngine.Tests/EditorServices/EditorGameplayProjectScaffolderTests.cs`, `CasaEngine.Tests/Editor/EntityDetailsScriptRowTests.cs`. |
| `Projects/CasaEngine.*` | Gameplay projects of the samples (RPGDemo, WalkMeshSample, PerspectiveCameraSample), each with a `Plugin : IPlugin`. |

## Runtime and editor boundary

| Side | What it does |
|---|---|
| Runtime (`CasaEngine`) | Loads the gameplay DLL (`AssemblyManager.Load`), registers it as a script source (`ElementFactory.RegisterScriptAssembly`), creates a `GameplayProxy` from a name, calls it, reads its state (`Load`), runs the coroutines. |
| Editor tooling (`CasaEngine.EditorServices`, `CasaEngine.Editor`) | Generates the gameplay project, runs `dotnet build`, copies the result to the canonical DLL, loads it through a shadow copy in a collectible context, replaces the world, and **writes** the `script` node of a world or entity file (`EditorEntityJsonSerializer`). |

The rule of `AGENTS.md` section 9.9 holds: the runtime reads the script keys and never writes an asset. Two points to know:

- `ScriptAssemblyHost` (the collectible load context) is in the runtime project, but the only type that uses it is the editor's `EditorScriptAssemblyService`. The runtime default is `Assembly.LoadFile`: a game never unloads its gameplay assembly.
- The editor makes the switch at construction: `GameEditor` sets `GameSettings.AssemblyManager.AssemblyLoader` to `EditorScriptAssemblyService.LoadShadowCopy`, so any `AssemblyManager.Load`, including the one a project open triggers, goes through the shadow copy.

## Dependencies

```mermaid
flowchart LR
    Editor["CasaEngine.Editor: GameEditor, Script row"] --> Services["CasaEngine.EditorServices: build, reload, scaffolder"]
    Services --> Engine["CasaEngine: GameplayProxy, coroutines, AssemblyManager, ElementFactory"]
    Services -->|"dotnet build, out of process"| Csproj["Gameplay csproj of the project"]
    Csproj -->|"HintPath, CasaEngine.dll of the editor install"| Engine
```

What depends on the scripts: `Entity` and `World` (they own the proxy field and call it), `BepuPhysicsEngine` (calls `OnHit` and `OnHitEnded`), `WorldMessageBus` (reads a proxy as `IMessageable`), `EntityPolicyResolver` (reads a proxy as `IConditionalEntityUpdateSource`), `CutsceneDirector` and `CutsceneActionCoroutineFactory` (cutscenes run as coroutines; they are another system). What the scripts depend on: `ObjectBase`, `Entity`, `World`, `Collision`, `FrameTime` (for the coroutine context), `Logs`.

The graph of this section comes from the project files and from `rg` on the callers; CodeGraph and Serena were not used, so a caller reached only by reflection or by a project outside the two solutions is not listed. The gameplay C# project of a user references `CasaEngine.dll`, `MonoGame.Framework.dll` and `Newtonsoft.Json.dll` by `HintPath` with `Private` false (`EditorGameplayProjectScaffolder.BuildCsproj`); a sample of the repository references the `CasaEngine` project instead.

## Responsibilities

| Type | Duty |
|---|---|
| `GameplayProxy` (`Framework/Scripting/GameplayProxy.cs`) | Abstract base of a script: `Owner`, the callbacks, `Load` and `Save` of the state, `Clone`. Derives from `ObjectBase`. Holds the internal `EndPlaySent` mark of a world script. |
| `IGameplayProxy` | The interface the entity and the editor serializer see. |
| `Entity`, `World` | Own one proxy each (`GameplayProxy`, `GameplayProxyClassName`, the pending `_gameplayProxyState`); create it; call it. |
| `ElementFactory` (`Framework/Assets/ElementFactory.cs`) | Registry of script assemblies; `CreateScriptObject<T>`, `TryResolveScriptType`, `GetScriptTypeNames`; builds the index by full name. |
| `ScriptTypeResolutionException`, `ScriptTypeResolutionTolerance` | The error of a name that does not resolve; the scope in which the editor preview logs it instead of throwing. |
| `AssemblyManager`, `IPlugin` | Loads the gameplay DLL through a replaceable loader, finds the first `IPlugin`, calls `Initialize()`. |
| `ScriptAssemblyHost` | A collectible `AssemblyLoadContext` for one script assembly; unload and collection check. |
| `CoroutineManager` | Slots, start queue, active list, update, stop, debug listing, per world. |
| `CoroutineInstance` (internal) | State of one coroutine: stack of enumerators, current yield or instruction, waited handle, resume frame, stop and fault flags. |
| `CoroutineHandle`, `CoroutineUpdateContext`, `CoroutineDebugInfo`, `ICoroutineInstruction`, the five `Wait*` types | Public values and instructions. |
| `EditorScriptBuildService` | `dotnet build` of the gameplay project out of process; error extraction; result. |
| `EditorScriptReloadCoordinator` | Orders build, world teardown callback, canonical DLL copy and load; the out-of-date test. |
| `EditorScriptAssemblyService` | Shadow copy and load through `ScriptAssemblyHost`; registration with `ElementFactory`. |
| `EditorGameplayProjectScaffolder` | Generates the gameplay project and the engine path props. |
| `GameEditor` (`RebuildScriptsNow`, `PrepareWorldsForScriptReload`, `MustBuildScriptsBeforePlay`, and `GameEditor.ScriptBuilds.cs`) | The editor side of the reload: menu handler, world capture and swap, Play precondition. |

## Entry points

- Project open: `ProjectSettingsHelper.Load` calls `GameSettings.AssemblyManager.Load(GameplayDllName)` when the name is not blank.
- Script creation: `World.CreateGameplayProxy` (the world), and `Entity.InitializePrivate` (an entity), both call `ElementFactory.CreateScriptObject<GameplayProxy>(name, "script_class_name", owner)`. By code, an entity takes a ready instance through `Entity.SetGameplayProxy(IGameplayProxy)`, which does not go through `ElementFactory` (see Lifecycles); `World` has no equivalent.
- Coroutines: `Entity.StartCoroutine`, the protected `EntityComponent.StartCoroutine`, and `World.CoroutineManager.StartCoroutine`; the update is `WorldRuntimeSystems.Update`.
- Editor: `File > Build Scripts` calls `GameEditor.RebuildScriptsNow`; Play calls `GameEditor.StartPlayMode`, which asks `ScriptBuildSession` for a build when `MustBuildScriptsBeforePlay`; New Project ends in `EditorProjectAuthoringService.CreateProject`, which calls `EditorGameplayProjectScaffolder.Scaffold` and then `EditorScriptReloadCoordinator.TryBuildCanonicalDll`.
- Editor, project with plugins: both paths build with `PluginReloadWork`, the steps of `EditorPluginReloadCoordinator`; the sequence below is then not used.

## Lifecycles

### A gameplay proxy

```mermaid
sequenceDiagram
    participant Data as ".world / .entity file"
    participant Owner as "Entity or World"
    participant EF as ElementFactory
    participant P as GameplayProxy
    Data->>Owner: Load: script_class_name, script node kept as pending state
    Owner->>EF: CreateScriptObject by full name
    EF-->>Owner: new proxy (Activator.CreateInstance)
    Owner->>P: Load(pending state)
    Owner->>P: Initialize(owner) / Initialize(null)
    Owner->>P: InitializeWithWorld(world)
    Owner->>P: OnBeginPlay(world), when the game has begun
    loop each world update
        Owner->>P: Update(elapsedTime)
    end
    Owner->>P: OnEndPlay(world)
```

- **Name and state are read, the proxy is created later.** `Entity.Load` and `World.Load` store `script_class_name` and the `script` node (`_gameplayProxyState`) without creating anything.
- **Entity.** `Entity.InitializePrivate` creates the proxy when it has a class name and either has no proxy or has one of another type (compared by `FullName`, ordinal); a proxy that already exists, for example a clone, is kept. It calls `Load` with the pending state on a proxy it created, then `Initialize(this)` on any proxy. `InitializeWithWorld` of the entity calls the proxy's `InitializeWithWorld` last, after the components and the child entities.
- **World.** `World.LoadContent` calls `CreateGameplayProxy` (create, then `Load` of the state), then, when `InitializeGameplayOnLoad` is set, `Initialize(null)` and `InitializeWithWorld(this)`, then adds the entities the proxy may have created. Creation and these two calls run inside a `ScriptTypeResolutionTolerance` scope when the world has a game and its policy says not to throw.
- **Begin and end of play.** `World.BeginPlay` calls the world proxy's `OnBeginPlay`, then `BeginPlayActiveTree` of every entity; `Entity` raises `OnBeginPlay` once per begun play and `OnEndPlay` once per `OnBeginPlay` (`HasBegunPlay`); the world proxy's `OnEndPlay` is sent at the first `World.Clear` after its creation, guarded by `EndPlaySent`, which lives on the proxy because `LoadContent` recreates it.
- **Set by code.** `Entity.SetGameplayProxy` throws on null, stores the instance, sets `GameplayProxyClassName` to `proxy.GetType().FullName` and, when the entity is already initialized, calls `proxy.Initialize(this)` at once. A later `InitializePrivate` finds a proxy whose full name matches the class name and keeps it: no creation through `ElementFactory`, and no `Load` of the pending `script` state, which `InitializePrivate` applies only to a proxy it creates. The engine-owned camera script is attached this way ([ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md); `CasaEngine.Demos/Demo.cs`, `CasaEngine.Demos/Demos/HelloWorldDemo.cs`).
- **Disposal.** A proxy has no `Dispose`. It is released when its entity or world is released; the editor reload relies on that to let the old assembly be collected.
- **Copy.** `Entity(Entity)` copies the class name, `GameplayProxy.Clone()` and the pending state.

### A coroutine

```mermaid
stateDiagram-v2
    [*] --> Pending: StartCoroutine, slot taken, queued
    Pending --> Active: next Update, AddPendingCoroutines
    Active --> Waiting: yield, instruction or handle or next frame
    Waiting --> Active: instruction done, handle ended, frame reached
    Active --> Completed: stack empty
    Active --> Stopped: StopCoroutine, owner stop, fault
    Completed --> Released: RemoveCompletedAndStoppedCoroutines
    Stopped --> Released: same, at the next Update (enumerators already disposed)
    Released --> [*]: slot freed, enumerators disposed
```

`StartCoroutine` takes a slot (reused from a free stack or appended), builds a `CoroutineInstance` with a new generation, and queues the slot. `Update` first moves the queued slots to the active list, then visits the active coroutines that existed when it began, once each (a coroutine started during the update waits for the next one). A visit checks, in order: the current instruction, the awaited handle, the resume frame; then it calls `MoveNext` on the top enumerator and handles the yielded value (null: resume at `FrameIndex + 1`; an `IEnumerator`: pushed; an `ICoroutineInstruction`: stored; a `CoroutineHandle`: awaited when still running; anything else: `InvalidOperationException`). At the end of the update, completed and stopped instances leave the active list and their slot is released: `CoroutineInstance.Dispose` disposes the remaining enumerators, the slot returns to the free stack.

`StopCoroutine` and `StopAllCoroutines` set `IsStopped` and dispose the enumerators of the stopped instances at once (`CoroutineInstance.Dispose`, which logs what a `finally` block throws), except the instance being run (`IsExecuting`), which is disposed when `UpdateCoroutine` returns; the loop stops after a `MoveNext` that stopped its coroutine. The slot is still released by the next `Update` that reaches `RemoveCompletedAndStoppedCoroutines` or `AddPendingCoroutines` ([ADR-0586](../decisions/0586-a-stopped-coroutine-releases-at-once.md)). Because the blocks run during the stop, `CutsceneDirector.StopOwnedWork` finishes its screen fades and cancels its navigation agents before it stops its coroutines, whose blocks forget them.

### The gameplay assembly in the editor

```mermaid
sequenceDiagram
    participant Menu as "File > Build Scripts / Play"
    participant GE as GameEditor
    participant RC as EditorScriptReloadCoordinator
    participant BS as EditorScriptBuildService
    participant AM as AssemblyManager
    participant AS as EditorScriptAssemblyService
    participant Host as ScriptAssemblyHost
    Menu->>GE: RebuildScriptsNow
    GE->>RC: TryRebuildAndReload(PrepareWorldsForScriptReload)
    RC->>BS: Build(csproj, .casaeditor/script-build)
    BS-->>RC: ScriptBuildResult, dll in a timestamped folder
    RC->>GE: prepareWorldsForReload: capture world, clear history, clear world, set a rebuilt world
    RC->>RC: RefreshCanonicalGameplayDll, copy dll and pdb to GameplayDllName
    RC->>AM: Load(built dll)
    AM->>AS: AssemblyLoader = LoadShadowCopy
    AS->>AS: Unload previous: unregister, host unload, collect
    AS->>Host: Load(shadow copy in temp)
    AS->>AS: ElementFactory.RegisterScriptAssembly
    AM->>AM: first IPlugin: Initialize
```

Details that the diagram cannot carry:

- `EditorScriptBuildService.Build` runs `dotnet build "<csproj>" -c Debug -o "<folder>" --nologo -v q` (with `%` and `;` of the folder escaped for MSBuild) with the project folder as working directory, starts it through `ProcessStarter.Shared` (ADR-0636: 30 s at most for Windows to create the process, cancellable; a start given up fails the build with `dotnet could not be started: <cause>`), reads standard output and error as UTF-8, which `dotnet` writes when redirected, asynchronously into one buffer, waits for the exit for at most `timeoutMilliseconds` (180 000 by default; on a timeout it kills the process tree), then waits at most 5 s for the end of both outputs, which a process started by the build may keep open (a warning is logged and what was received is used), then keeps the lines that contain `: error ` or start with `error `. A non-zero exit code with no such line becomes `dotnet build exited with code <n>.` followed by the first ten non empty lines, those of the error output before those of the standard output, whatever order they arrived in; a missing expected DLL becomes an error too, and so does a `dotnet` that cannot be started (`dotnet could not be started: <cause>`). The output folder is `<project>/.casaeditor/script-build/<yyyyMMdd-HHmmss-fff>-<id>/`, one per build: the date of its start, then eight hexadecimal characters, drawn again when a folder already has them. A build that ends without its DLL (failed, cancelled, interrupted by an exception) deletes its folder, as far as no file in it is in use. After a successful build, `EditorScriptReloadCoordinator` deletes the older ones, except the one of the loaded assembly (ADR-0578).
- A rebuild has three steps. `PrepareBuild` reads the open project into a `ScriptBuildRequest`, on the thread of the editor. `Compile` may run on another thread: it reads only the request and writes only its build folder. `Load`, back on the thread of the editor, writes the source list, deletes the old builds, replaces the worlds, copies the canonical DLL and loads it. `TryRebuildAndReload` runs the three in a row. `BackgroundScriptBuild` runs a compilation away from the caller, gives its result once, or never when it is abandoned; an abandoned compilation runs to its end. The plugins have the same steps: `PrepareReload`, `Compile`, `Load` of `EditorPluginReloadCoordinator`.
- Builds of one csproj run one after the other (`ProjectBuildTurn`), since they share its `obj` folder: a lock within the editor, and `obj/<name>.csproj.casaeditor-build`, which names the running `dotnet` so that another editor, or the next one after a closing, waits for it. The wait is bounded by the time limit of a build.
- The built assembly, and the one MSBuild wrote in `obj`, are dated at the start of the build: a source saved while the compiler ran is newer, so it is seen as changed and compiled again. A publication does neither of these two things.
- Limit: once the editor is closed, nothing watches a compiler it left running: one that hangs stays until it is ended by hand, and the next build of the project fails after the time limit, naming the wait.
- `TryRebuildAndReload` returns false only for a failed build; the preparation callback and the load are not protected (D3). If the load throws, the world has been replaced and the old assembly unloaded.
- `PrepareWorldsForScriptReload` takes the current world of the `GameManager`; with none it returns. It serializes the world (`EditorWorldPlaySnapshot.Capture`, which is `EditorEntityJsonSerializer.SaveWorld`, with the `script` nodes), empties the world history, calls `world.Clear()` and sets a new world built from the capture to load (`SetWorldToLoad`). `RebuildScriptsNow` then updates the new world once so that it is materialized.
- `EditorScriptAssemblyService.LoadShadowCopy` unloads the previous assembly first (`ElementFactory.UnregisterScriptAssembly`, which also drops the cached types, then `ScriptAssemblyHost.Unload`, up to twenty forced collections; a warning is logged when the context stays alive), copies the DLL, its `.pdb` and its `.deps.json` into `<temp>/casaeditor-scripts/<guid>/<guid>/`, loads the copy and registers it. The first folder is an `EditorScratchFolder` of this editor: a later editor deletes it once nobody holds its marker. The copies without marker, from older versions, are deleted after seven days (ADR-0578). `AssemblyManager.Load` does not register the assembly itself when the loader is not its default one.
- The out-of-date test (`AreScriptsOutOfDate`, `HaveSourcesChanged`) compares the date of the `.csproj` and of every `*.cs` under its folder (outside `bin` and `obj`) with the date of the source DLL of the loaded copy, and the sorted list of those files with the one read when the DLL was loaded, from `.casaeditor/script-build/<name>.sources.txt` (listed before the build, written after it succeeds, with the date of the DLL it describes as its first line). A DLL without list for its date is out of date. It does not see a file outside that folder (ADR-0578).
- The canonical DLL is copied twice for the RPGDemo sample: by `RefreshCanonicalGameplayDll` and by its own `PostBuild` target (X3). `RefreshCanonicalGameplayDll` copies the DLL and the `.pdb` only (C2 for the duplicate of copy code with `EditorScriptAssemblyService.CopySiblingIfExists`, which also copies `.deps.json`).

With plugins, `EditorPluginReloadCoordinator.TryReload` does the work ([ADR-0406](../decisions/0406-project-plugins-share-one-load-context.md)):

1. Every unsaved check is read; any name refuses the reload before the build.
2. `EditorPluginBuildService.Build` builds all the modules; one failure stops here and changes nothing.
3. The editor captures the world, closes it and stops the editor modules, then `PluginManager.Unload` stops the runtime modules and unloads their context.
4. The built modules are installed in `Binaries`, `PluginManager.Load` loads them, and the editor starts the editor modules and opens the captured world again, also when a plugin failed.

## Update and render order

World update, from `World.Update(FrameTime)`: `GameplayModeRunner.Update`; add pending entities; `RuntimeSystems.Update`, which runs `CoroutineManager.Update`, then the cutscene play clock, then the extra cutscene directors on their clock, then `CharacterMotion.Update`; then the entities, each `Entity.Update` running its root component, its components, its child entities and last its proxy (when `ExecutionPolicy.UpdateGameplayScripts`); the removal of destroyed entities; and the world proxy's `Update` (same policy flag). The order is fixed by the code of those methods, and the comment of `WorldRuntimeSystems.Update` states the reason for the first position: a coroutine that issues a character motion request is taken into account in the same frame.

Consequences: a coroutine started by a proxy in `Update` runs for the first time in the next world update; entity scripts are updated in the order of the entity list of the world.

Draw: `Entity.Draw` draws the root component, the components that are primitives, the child entities, then calls the proxy's `Draw`; an entity that is not active in the world, or hidden (unless the view draws hidden entities), is not drawn, and neither is its script. The world proxy is not drawn: `World` never calls `GameplayProxy.Draw` (D12). The same holds for `OnHit` and `OnHitEnded`, which `BepuPhysicsEngine` calls for entity proxies only: a script set on a world never receives `Draw`, `OnHit` or `OnHitEnded`, although the abstract base class makes it implement them. See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).

Nothing draws or flushes outside this order for this system.

## Data flows

- **Name to object.** A `.world` or `.entity` file gives `script_class_name`; `ElementFactory.GetScriptTypeIndex` indexes the public, top-level, concrete, non-generic classes with a parameterless constructor of the registered script assemblies by `FullName`; a name present twice is recorded as ambiguous; `TryResolveScriptTypeCore` checks the base type; `CreateScriptObject` calls `Activator.CreateInstance`. A failed resolution produces a `ScriptTypeResolutionException`, which is thrown or, with the tolerance open, logged with the world's file name and returns null.
- **State.** Read: `Entity.Load`/`World.Load` keep `element["script"]` with the class name read beside it (`GameplayProxyStateClassName`); after the creation, `GameplayProxy.Load` receives a deep copy when the class is still that one. The loaded node is never changed, so an entity and its copies share it. Written: `EditorEntityJsonSerializer.AddGameplayProxyState` calls `proxy.Save` when the proxy is of the chosen class, then adds the loaded keys that are missing; without such a proxy it copies the loaded node. A state loaded for another class is neither given nor written ([ADR-0543](../decisions/0543-a-script-keeps-the-saved-state-it-does-not-write.md)).
- **Time to coroutine.** `GameManager` builds a `FrameTime` (delta, unscaled delta, time scale, frame index); `World.Update(FrameTime)` passes it to `WorldRuntimeSystems.Update`, which builds a `CoroutineUpdateContext` from it. `World.Update(float)` builds a `FrameTime` with scale 1 and the world's own update counter as the frame index.
- **Build to scripts.** csproj, to `dotnet build`, to a timestamped folder, to the canonical DLL and to a shadow copy, to a collectible context, to the registry of `ElementFactory`.

## Memory and ownership

- A proxy is owned by its entity or world; `Entity.GameplayProxy` and `World.GameplayProxy` have private setters. A world's proxy is recreated by `LoadContent`.
- `ElementFactory` pins each registered script assembly in a static list until `UnregisterScriptAssembly`, and caches the script type index and the component type maps; unregistering drops both, so that the collectible context can be collected.
- A `CoroutineManager` owns its instances in a slot list; it reuses slots through a stack of free slots, and keeps the enumerators alive while the coroutine is on its stack. A `CoroutineHandle` is a value (manager id, slot, generation) and holds nothing; the generation counter wraps back to 1 before `int.MaxValue`.
- `EditorScriptAssemblyService` keeps one static `ScriptAssemblyHost`, hence at most one loaded script assembly; `ScriptAssemblyHost.Load` throws if one is already loaded.
- `ScriptAssemblyHost.Unload` returns false, with a warning, when the context is still alive after the collections; the comment of `ScriptAssemblyHost.Unload` names a live proxy instance, a cached `Type` or an event subscription as the possible causes, which the editor tries to prevent by clearing the world and the history first.
- The copies belong to the editor process that made them; the build folders belong to the project, and the next successful build removes the older ones (ADR-0578).

## Threading

Coroutines, proxies and the editor reload run on the thread of the frame: no thread, task or lock is used in `CoroutineManager`, `GameplayProxy` or `EditorScriptAssemblyService`. The compile step of a rebuild runs on a pool thread (`BackgroundScriptBuild`); `ScriptBuildSession`, polled by `GameEditor.Update`, loads its result on the thread of the frame, and holds the Play that waits for it (ADR-0620). The plugins are built the same way (`PluginReloadWork`). The synchronous path that remains is the creation of a project. `CoroutineManager` takes its id with `Interlocked.Increment`, because the counter is static. `EditorScriptBuildService.Build` starts a process and receives its output on the process's own callbacks (the two `DataReceived` handlers append to one `StringBuilder` under a lock), then the caller waits for the exit and, for at most 5 s more, for the readers to finish; the build is therefore synchronous for the caller (D2, with the unverified question of the MGUI callback thread). `ElementFactory` copies its cache fields to locals because the `AssemblyLoad` event handler may invalidate them while another thread resolves a type.

## Events

- `AppDomain.AssemblyLoad` is subscribed once by `ElementFactory` (static constructor) and drops the component caches at every load; the script index follows only the registered script assemblies.
- A proxy reacts through its callbacks (`OnBeginPlay`, `OnEndPlay`, `OnHit`, `OnHitEnded`); `BepuPhysicsEngine` calls the last two for entity proxies when `RaiseGameplayNotifications` is true.
- `WorldMessageBus` resolves a proxy as `IMessageable` as a last resort (after the entity and its components).
- The editor listens to the project events `ProjectLoaded` and `ProjectClosed` of `EditorProjectAuthoringService`; none concerns the scripts specifically.
- `CoroutineManager` raises no event.

## Serialization

| What | Format | Writer | Reader |
|---|---|---|---|
| Script name | `script_class_name`, string or null, in the `.world` root and in each entity node | `EditorEntityJsonSerializer.SaveWorld`, `SaveEntity` | `World.Load`, `Entity.Load` |
| Script state | `script`, a JSON object, same places; `id` and `name` from `GameplayProxy.Save`, then the keys of the script, then the loaded keys it did not write | `AddGameplayProxyState` | `GameplayProxy.Load` (base: reads `id` and `name` only when both exist, D8) |
| Project settings | `GameplayDllName`, `GameplayCsprojName` | `ProjectSettingsHelper` | `ProjectSettingsHelper.Load` |
| Engine path | `CasaEngine.EnginePath.props` (MSBuild), property `CasaEnginePath`, overridden by the environment variable `CASAENGINE_PATH` | `EditorGameplayProjectScaffolder.EnsureEnginePathProps` | MSBuild; `ExtractHardCodedEnginePath` re-reads it to check the folder |

There is no version key for the `script` node: its keys are those of the script, and the loader of a class that changed its keys is the class itself. The pending state of an entity that was never initialized is written back unchanged. Coroutine state is not serialized.

## Asset pipeline

The gameplay assembly is not catalogued: it is named by project settings, not by `AssetInfos.json`. The pipeline is: gameplay project sources, `dotnet build` (the editor, or the author), the DLL named by `GameplayDllName` at the project root, `AssemblyManager.Load`. The editor keeps the canonical DLL up to date after each build. The scaffolder generates the project: `<Id>.Gameplay.csproj` (net9.0-windows, x64, a class library, `Reference` entries for `CasaEngine`, `MonoGame.Framework` and `Newtonsoft.Json` with `Private` false, and a target that fails with an error message when `CasaEnginePath` is empty), `.gitignore`, `GamePlugin.cs`, `Scripts/SampleProxy.cs`, `<name>.sln`, and the props file. A project that already has its csproj is not regenerated, except for the props file.

## Errors

- A name that does not resolve: `ScriptTypeResolutionException`, thrown in a game, logged as a warning in the editor preview (the owner keeps no script).
- A coroutine failure: the exception is stored in `Fault`, the instance stopped, the exception logged by `Logs.WriteException` with a message naming the coroutine, owner and handle; the other coroutines go on. With `ThrowCoroutineExceptionsInDebug`, the manager cleans its lists and rethrows (in the same-update mode, with `ExceptionDispatchInfo`). An invalid or foreign handle is a logged warning, or an exception in that mode. Waiting for one's own handle always throws. The handling is written twice in `CoroutineManager` (X2).
- The build: an unreadable result is returned as errors and logged with `[Scripts]`; a missing csproj gives `Gameplay csproj not found`; a `dotnet` that cannot be started is returned as an error too.
- The load: `AssemblyManager.Load` returns when the file is missing, logging an error (an information line in the editor while the scripts were never built, [loop page](application-and-game-loop.md)), logs a warning when no `IPlugin` is found, and does not catch exceptions of `GetTypes`, `Activator.CreateInstance` and `Initialize` (same as in the loop page).
- The scaffold: `CreateProject` catches an exception of the first build and logs a warning. Any other exception of the creation, the scaffold included, goes to the caller in every configuration; `GameEditor.QueueProjectCreate` catches it to show the message box `Failed to create project:` and reopen the launcher.
- `CreateProject` first refuses, with an `InvalidOperationException` and before closing anything, a folder that already holds `AssetInfos.json`, `DefaultWorld.world` or `<Name>.json` (`FindExistingProjectFile`, also read by the launcher and by `GameEditor.QueueProjectCreate`). It then clears the project catalogue (`ClearProject`), writes an empty `DefaultWorld.world` (`EditorWorldWriter.SaveWorld`), then writes the project file and the catalogue (`SaveProject`, `EditorAssetCatalogService.Save`).
- Hot paths do not log or throw per frame, except a coroutine that fails, once.

## Extension points

- A script: derive from `GameplayProxy` in the gameplay assembly; implement `IMessageable` to receive world messages, or `IConditionalEntityUpdateSource` to take part in conditional updates (both resolved with `as` on the proxy).
- A plugin: the first `IPlugin` of the assembly runs `Initialize()` once at load, the only global registration hook of a gameplay assembly.
- A project plugin: a runtime module and an editor module ([project-plugins.md](../engine/project-plugins.md), [editor-plugins.md](../editor/editor-plugins.md)).
- A wait instruction: implement `ICoroutineInstruction.IsCompleted(CoroutineUpdateContext)`; the manager accepts any implementation (the five built-in types are `sealed`, but the interface is public).
- A loader: replace `AssemblyManager.AssemblyLoader` (the editor does).
- A script source of the editor: anything that registers an assembly with `ElementFactory.RegisterScriptAssembly`.
- Not extension points: the same-update coroutine mode (`RunsStartedCoroutinesInSameUpdate` is internal and set by the cutscene director only).

## Performance constraints

- The coroutine update visits every active coroutine each world update, once; instruction checks are virtual calls. It follows the hot-path rules of `AGENTS.md` section 9.3 in its own code (index loops, preallocated lists, slot reuse, no LINQ), except `StartCoroutine` (allocates an instance and a stack), `GetActiveCoroutines` (allocates a list) and the debug text built when an exception occurs. `IsOwnerInactive` is two type tests and a boolean read.
- A proxy's `Update` and `Draw` run inside `Entity.Update` and `Entity.Draw`; a proxy that allocates costs every frame, and nothing in the engine prevents it.
- `ElementFactory` builds its script index lazily and again after each registration change; building uses reflection over `GetTypes()`. This happens at load and reload, not per frame. `CreateScriptObject` uses `Activator.CreateInstance`.
- The out-of-date test enumerates every `*.cs` of the project tree each time Play starts; it is cheap for small projects and linear in the file count.
- The first build of a new project blocks the frame for its whole duration (D2).

## Patterns in use

- **Registry by name**: `ElementFactory` script index by full name (ADR-0075).
- **Template method**: `GameplayProxy` fixes the shape and the entity or world calls the callbacks; `Load` and `Save` are virtual with a base that writes `id` and `name`.
- **Slot map with generation**: `CoroutineManager` and `CoroutineHandle` (the same idea as a generational index).
- **Strategy by delegate**: `AssemblyManager.AssemblyLoader`.
- **Scoped tolerance**: `ScriptTypeResolutionTolerance.Open` (a counter and a fallback file name, disposed with `using`).
- **Out-of-process build**: `EditorScriptBuildService` (a process, a timestamped output folder), so that the loaded DLL never blocks the next build.
- **Shadow copy and collectible context**: `EditorScriptAssemblyService` with `ScriptAssemblyHost`.
- **Duplicates the review lists, as facts.** Two pairs of instructions with the same body (`WaitForSeconds`/`WaitForSecondsRealtime`, `WaitUntil`/`WaitWhile`, X1); the exception handling written twice in `CoroutineManager` (X2); the canonical DLL copied by the editor and by the `PostBuild` target of RPGDemo (X3); the DLL copy with its sibling files written twice (C2). See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).

## Related ADRs

- [ADR-0021](../decisions/0021-coroutines-v1.md): the first version of the coroutine system.
- [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md): script objects by full name from the registered gameplay assemblies.
- [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md): cutscenes count frames (the use of `WaitForFrames`).
- [ADR-0255](../decisions/0255-the-component-life-cycle-contract.md), [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md), [ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md): activity and begin and end of play, which also decide when coroutines wait and when `OnBeginPlay` and `OnEndPlay` run.
- [ADR-0520](../decisions/0520-the-unused-dynamic-script-compiler-is-removed.md): the dynamic script compiler that nothing called is removed.
- [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) and [ADR-0306](../decisions/0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md): the game-driven clock of cutscene directors, which runs a `CoroutineManager` in the same-update mode.
