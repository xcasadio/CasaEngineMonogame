# Scripts and coroutines

> **Status:** Implemented
> **Verified against:** `82f80707d`; the saved state of a script against `79c51372d` + this change (tests); the stop of a coroutine against `e1ad8234f` + this change (tests); a reused `WaitForSeconds` against `e02906814` + this change (tests)
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** How to write gameplay code for a CasaEngine game: a script is a `GameplayProxy` class in the project's gameplay assembly, named by its full name in a world or entity file; its callbacks, its serialized state, and the coroutines (`IEnumerator` sequences with wait instructions) that run it across frames. The detail of the coroutine system is in the linked page.
> **Code:** `CasaEngine/Framework/Scripting/` (`GameplayProxy.cs`, `IGameplayProxy.cs`, `Coroutines/`), `CasaEngine/Engine/Plugins/` (`IPlugin.cs`, `AssemblyManager.cs`), `CasaEngine/Framework/Assets/ElementFactory.cs`, `CasaEngine/Framework/Assets/ScriptTypeResolutionException.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`

## Objective

A script is the C# code that makes a world or an entity do something that data cannot: read the keyboard, drive a character, start a sequence. It lives in the gameplay assembly of the project (a DLL built from the project's own C# project), not in the engine. The world file or the entity file names the script class; the engine creates the object and calls it at fixed points of the life of the world.

A script that has to wait (one second, a key press, the end of another sequence) is written as a coroutine: one C# method that reads from top to bottom and gives control back to the engine with `yield return`.

The project has no OpenSpec spec for this system. The architecture is in [../architecture/scripting-and-coroutines.md](../architecture/scripting-and-coroutines.md), the use of the editor in [../editor/scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md).

## Concepts

- **Gameplay assembly.** The DLL named by the project setting `GameplayDllName`. The engine loads it when the project opens and creates the first class that implements `IPlugin` (`CasaEngine/Engine/Plugins/IPlugin.cs`), calling its `Initialize()` once. How the DLL is found, loaded and kept is described in [application-and-game-loop.md](application-and-game-loop.md) and [the architecture page of the loop](../architecture/application-and-game-loop.md); this page does not repeat it.
- **Project plugin.** The scripts and the components of a game can also be in the runtime module of one or several plugins, listed by the project ([project-plugins.md](project-plugins.md)). They are found by name in the same way.
- **`GameplayProxy`** (`CasaEngine/Framework/Scripting/GameplayProxy.cs`). The abstract base class of a script. A script derives from it and implements `InitializeWithWorld`, `Update`, `Draw`, `OnHit`, `OnHitEnded`, `OnBeginPlay`, `OnEndPlay` and `Clone`. It derives from `ObjectBase`, so it has an `Id` and a `Name`, and implements `IGameplayProxy`.
- **Script name.** The text written in the data under `script_class_name`: the full name of the class, namespace included, with the exact case. The engine looks it up in the registered gameplay assemblies only (never in the engine, never by short name; [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md)). A class is a script candidate when it is public, top-level, concrete, not generic, has a public parameterless constructor and derives from `GameplayProxy` (`ElementFactory.IsInstantiableScriptType` and `ElementFactory.GetScriptTypeNames`). An entity script can also be attached from code, without a name lookup, with `Entity.SetGameplayProxy` (see [Attach a script from code](#attach-a-script-from-code)); a world has no such method.
- **Owner.** A script on an entity gets that entity as `Owner` (a protected property of `GameplayProxy`). A script on a world has no owner (`Owner` is null): it receives the world in its callbacks.
- **Script state.** An optional JSON object, the `script` node, that the script writes in `Save` and reads in `Load`.
- **Coroutine.** A method that returns `IEnumerator`. The engine runs it up to a `yield return` and resumes it later, depending on the value yielded.
- **`CoroutineManager`** (`CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs`). One per world (`World.CoroutineManager`). It starts, advances and stops the coroutines of its world, once per world update.
- **`CoroutineHandle`.** A small value that names one running coroutine; it stays safe to use after the coroutine ended.
- **Wait instruction.** An `ICoroutineInstruction`: an object the coroutine yields to say when to come back. The engine provides `WaitForSeconds`, `WaitForSecondsRealtime`, `WaitForFrames`, `WaitUntil` and `WaitWhile`.
- **Coroutine owner.** Any object given when the coroutine starts; the coroutines of an owner are stopped together, and the entities and components stop theirs when they leave the world.

## Features

- Attach one script to a world and one to each entity, by name, in the data. An entity also accepts a script instance set from code (`Entity.SetGameplayProxy`).
- Per-script callbacks: world entry (`InitializeWithWorld`), begin and end of play, one `Update` per world update, one `Draw` per drawn frame (entity scripts), collision begin and end (entity scripts).
- Script state saved with the world or entity file, and kept across editor rebuilds of the gameplay assembly.
- Coroutines started on an entity, on an entity component, or directly on the world manager, with the five wait instructions, nested coroutines, waiting for another coroutine by its handle, owners, names, and a per-coroutine exception isolation.
- A list of the active coroutines for debugging (`GetActiveCoroutines`).
- Two optional interfaces an entity script may implement to take part in other systems: `IMessageable` (`CasaEngine/Framework/AI/Messaging/IMessageable.cs`), used by the world message bus when the entity itself and its components do not answer, and `IConditionalEntityUpdateSource` (`CasaEngine/Framework/Scene/Entities/EntityPolicies.cs`), asked when the update policy of the entity is conditional.

## Prerequisites

- A project whose settings name a gameplay assembly (`GameplayDllName`) that exists in the project folder. The assembly references `CasaEngine.dll` (and MonoGame) and contains the script classes.
- To let the editor build the assembly: `GameplayCsprojName`, the path of the C# project relative to the project folder. A project created by the editor gets both settings and a ready C# project ([../editor/scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md)).
- A world file or entity file whose `script_class_name` names a class of that assembly.
- For coroutines: a world. `Entity.StartCoroutine` throws when the entity is not in a world, and a component needs an entity that is in a world.

## Configuration

### Project settings

Reader: `ProjectSettingsHelper.Load`; the settings are properties of `ProjectSettings` (`CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`). Example: `Projects/RPGDemo/RPGDemo.json`.

| Key | Meaning |
|---|---|
| `GameplayDllName` | File name of the gameplay assembly, relative to the project folder. When blank, no assembly is loaded. |
| `GameplayCsprojName` | Optional. Path of the C# project of the scripts, relative to the project folder (`../CasaEngine.RPGDemo/CasaEngine.RPGDemo.csproj` in the RPGDemo project file). Written only when not blank. The editor builds from it. |

### Script keys of a world or entity file

Readers: `World.Load` and `Entity.Load`; writer: `EditorEntityJsonSerializer` (`SaveWorld`, `SaveEntity`). Example: `Projects/WalkMeshSample/WalkMeshWorld.world` names `CasaEngine.WalkMeshSample.WalkMeshSampleScript` as the script of the world (the sample README says so as well).

| Key | Type | Meaning |
|---|---|---|
| `script_class_name` | string or null | Full name of the script class. A null or blank value means no script. |
| `script` | object | State of the script. `GameplayProxy.Load` receives a copy of it right after the object is created, when `script_class_name` is the class the file was loaded with. The editor writes what `GameplayProxy.Save` gives, completed by the loaded keys it did not write (see [What the editor saves](#what-the-editor-saves-of-the-state)). |

The base `Save` writes `id` and `name`; the base `Load` reads them. A script that has state adds its own keys after calling the base method. The shape written by a script with three members, from `StatefulEntityScriptStub.Save` in `CasaEngine.Tests/Scripting/GameplayProxyStateSerializationTests.cs`:

```json
{ "id": "<guid>", "name": "HeroScript", "hit_points": 42, "label": "hero", "target_id": "<guid>" }
```

## Required components

None. A script is not a component: it is a field of the entity (`Entity.GameplayProxy`) or of the world (`World.GameplayProxy`), next to its components. It looks up the components it needs itself, for example `Owner.GetComponent<PerspectiveCameraComponent>()` in `PictureOffsetKeys` (`Projects/CasaEngine.PerspectiveCameraSample/`).

## Visible lifecycle

What a script sees, in order. The detail is in [the architecture page](../architecture/scripting-and-coroutines.md#lifecycles); the callbacks of begin and end of play are specified by [ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md) and in [entity-component-lifecycle.md](entity-component-lifecycle.md).

1. **Creation.** When the entity (or the world) initializes, the engine creates the script from `script_class_name`, then gives it its state through `Load` when a `script` node was read.
2. **`Initialize(owner)`.** The entity script gets its `Owner`; `InitializePrivate` runs (override it to look up components). The world script gets a null owner.
3. **`InitializeWithWorld(world)`.** Called once the entity (after its components and child entities) or the world is in the world. A world script may add entities here.
4. **`OnBeginPlay(world)`.** Called when the game begins for the owner. A world script receives it at `World.BeginPlay`; an entity script when the entity is active in a world whose game has begun, after the `OnEnable` of its components. An exception raised here reaches whoever activated the entity.
5. **`Update(elapsedTime)`.** Once per world update, after the coroutines of the world have run, when the execution policy of the world updates scripts. An entity script is updated after the components and child entities of its entity; the world script is updated last.
6. **`Draw()`.** Entity scripts only: after the components and child entities of an entity that is active and visible.
7. **`OnHit(collision)` and `OnHitEnded(collision)`.** Entity scripts only, from the physics engine, when the execution policy lets gameplay notifications through.
8. **`OnEndPlay(world)`.** Once per `OnBeginPlay`, when the entity is destroyed, leaves the world or the world is cleared. For the world script: once, at the first `World.Clear` after its creation. An exception raised here is logged and the exit goes on.

Which of these run in the editor and which in a game is decided by the execution policy of the world ([world-execution-policy.md](world-execution-policy.md), and the policy section of [application-and-game-loop.md](application-and-game-loop.md)): the editor preview creates scripts and calls `InitializeWithWorld`, but never `Update` and never `OnBeginPlay` (its policy has `RunBeginPlay` and `UpdateGameplayScripts` false; a world script still receives `OnEndPlay` at its first `Clear`), while Play runs the whole sequence.

## C# usage

Namespaces: `CasaEngine.Framework.Scripting` (`GameplayProxy`, `IGameplayProxy`), `CasaEngine.Framework.Scripting.Coroutines` (the coroutine types), `CasaEngine.Engine.Plugins` (`IPlugin`).

### A script

The editor writes this class when it creates a project (`EditorGameplayProjectScaffolder.BuildSampleProxy`), with the project name `MyProject`. All the callbacks are empty; `Clone` returns a new instance:

```csharp
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scene.World;

namespace MyProject.Gameplay.Scripts;

public class SampleProxy : GameplayProxy
{
    public override void InitializeWithWorld(World world) { }
    public override void Update(float elapsedTime) { }
    public override void Draw() { }
    public override void OnHit(Collision collision) { }
    public override void OnHitEnded(Collision collision) { }
    public override void OnBeginPlay(World world) { }
    public override void OnEndPlay(World world) { }
    public override IGameplayProxy Clone() { return new SampleProxy(); }
}
```

(The generated file lays each method out on several lines; the code is the same.) The test `Scaffold_WithRealEngineInstallation_ProducesACsprojThatCompiles` in `CasaEngine.Tests/EditorServices/EditorGameplayProjectScaffolderTests.cs` builds the generated project, so this class compiles. The script is attached to an entity by `script_class_name` = `MyProject.Gameplay.Scripts.SampleProxy`.

### Attach a script from code

`Entity.SetGameplayProxy(IGameplayProxy proxy)` (`CasaEngine/Framework/Scene/Entities/Entity.cs`) sets the script of an entity from code, as the demos do for the engine-owned camera script (`CasaEngine.Demos/Demos/HelloWorldDemo.cs`, `Projects/SandBoxGame/SandBoxGame.cs`):

```csharp
cameraEntity.SetGameplayProxy(new ScriptArcBallCamera());
```

The method throws `ArgumentNullException` for a null proxy and looks up no name. It records the full name of the proxy type as the class name of the entity, so that `Entity.InitializePrivate` keeps this instance instead of creating one. When the entity is already initialized, it calls `Initialize(this)` on the proxy at once. The `script` state read from a file is not given to a proxy set this way: `Load` is called only on a proxy that the engine creates by name. The tests `SetGameplayProxy_KeepsTheInstanceAndRecordsItsFullName`, `SetGameplayProxy_SurvivesInitializeWithoutAnyRegisteredScriptAssembly` and `SetGameplayProxy_RejectsNull` (`CasaEngine.Tests/Scripting/EngineOwnedScriptObjectsTests.cs`) cover the null check, the recorded full name and the kept instance.

### A script with state

From `StatefulEntityScriptStub` (`CasaEngine.Tests/Scripting/GameplayProxyStateSerializationTests.cs`): the overrides call the base method, and `Clone` copies the state.

```csharp
public override void Load(JObject element)
{
    base.Load(element);
    HitPoints = element["hit_points"]?.GetInt32() ?? 0;
}

public override void Save(JObject element)
{
    base.Save(element);
    element.Add("hit_points", HitPoints);
}

public override IGameplayProxy Clone() => new StatefulEntityScriptStub(this);
```

`Clone` is used when an entity is copied (`Entity(Entity)` calls `GameplayProxy.Clone()`); the members of the script are not copied for you.

### What the editor saves of the state

The editor writes the output of `Save`, then adds each key of the loaded state that `Save` did not write, nested objects included ([ADR-0543](../decisions/0543-a-script-keeps-the-saved-state-it-does-not-write.md)). A script that only reads its data therefore needs no `Save`. The copy of an entity, the Play copy and a code reload follow the same rule. Tests: `ScriptStateKeptOnSaveTests`.

| Case | Result |
|---|---|
| `Save` writes a key | The value of the script is saved. |
| `Save` does not write a key it was given | The loaded value stays in the file, even when the script leaves the key out on purpose. Always write an optional key, with its default value when there is nothing to save. A warning names the class and the key, once per session. |
| The script removes an entry from a dictionary saved as an object | The entry comes back with the loaded value: nothing tells it from a key that is not written. Save a list when entries can be removed. |
| `Save` writes a list whose elements lack a key they had | The key is not kept: a list belongs to the script. A warning names it, for example `slots[].note`, only when none of the written elements has it: a key lost in some of the elements is not reported. |
| The key has a new name in the code | Both names stay in the file. Read the new name first, then remove the old key from the file. |
| Another class is chosen | The new script gets no state, and the old state is not saved. |
| The class is not found | The whole state is kept. |
| `Save` throws | The save is refused with a message that names the script and its owner. |

A renamed key, read by its new name first:

```csharp
Gold = (int?)(element["gold"] ?? element["coins"]) ?? 0;
```

### A coroutine

`CoroutineDemo` (`CasaEngine.Demos/Demos/CoroutineDemo.cs`) shows the four usual yields in one method. `Patrol` and `MoveTo` are its iterators; the lines below are from them, with the loop bodies cut:

```csharp
_patrol = world.CoroutineManager.StartCoroutine(Patrol(), this, "CoroutineDemo.Patrol");

yield return MoveTo(target, MoveSeconds);          // nested coroutine
yield return new WaitForSeconds(PauseSeconds);     // game time
yield return new WaitUntil(_continueWasRequested); // a Func<bool> created once
yield return null;                                 // next update
```

The demo starts its coroutine on the world manager. A script on an entity starts one with `Owner.StartCoroutine(routine)` (public method of `Entity`, owner = the entity); a script on a world uses the `world` it received. Neither call has a compiled example in the repository: a script that starts a coroutine is described here from the code of `Entity.StartCoroutine`, and is not compiled.

### What a coroutine may yield

| Yield | The coroutine resumes |
|---|---|
| `null` | at the next world update |
| `new WaitForSeconds(s)` | when `s` seconds of game time have passed (time scale applies; it does not advance at scale 0) |
| `new WaitForSecondsRealtime(s)` | after `s` seconds of unscaled time |
| `new WaitForFrames(n)` | at the n-th update after the one that yielded it |
| `new WaitUntil(Func<bool>)` / `new WaitWhile(Func<bool>)` | when the predicate returns true / false, tested once per update |
| another `IEnumerator` | when that nested coroutine has finished |
| a `CoroutineHandle` | when the coroutine it names has finished or stopped (immediately if it already has) |
| anything else | never: the coroutine fails with `InvalidOperationException` |

An instruction counts world updates, not elapsed time, for `WaitForFrames`: the number of updates it waits does not depend on the frame duration. The rules for handles, owners, errors and the debug listing are in [coroutines_specifications.md](coroutines_specifications.md); they are not repeated here.

## Verified examples

- **`CoroutineDemo`** (`CasaEngine.Demos/Demos/CoroutineDemo.cs`, title `Coroutine demo`): run on 2026-12-23 with `CASAENGINE_START_DEMO="Coroutine demo"` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH`; the capture shows the cube blue, the colour the demo gives to the moving state ([screenshot](../images/engine/scripting-and-coroutines-coroutine-demo.png)). Only that state was captured: the yellow, green and grey states were not seen, and the keys of the demo were not pressed.
- **Tests**, run with `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Scripting|FullyQualifiedName~EditorGameplayProjectScaffolderTests|FullyQualifiedName~EntityDetailsScriptRowTests"`: 125 passed, 0 failed. They cover the coroutine manager (`CasaEngine.Tests/Scripting/Coroutines/`), the creation of scripts by full name (`ScriptCreationByFullNameTests`, `ScriptTypeResolutionTests`), the state round trip (`GameplayProxyStateSerializationTests`), the loading and unloading of the assembly and the editor build and reload services (`ScriptAssemblyHostTests`, `EditorScript*Tests`).
- **A script in a sample project.** The editor opened a copy of `Projects/WalkMeshSample` on 2026-12-23: it loaded its gameplay assembly and showed the Script row of the entity `player` ([editor guide](../editor/scripting-and-coroutines-editor.md#screenshots)). The sample was not played.

## Editor integration

The Script row of the Inspector assigns a script to the selected entity or world; File > Build Scripts and Play build and reload the gameplay assembly and the plugins of the project. All of it, with the real labels, is in [../editor/scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md).

## Constraints

- The script class must be public, top-level, concrete, non-generic, with a public parameterless constructor, and derive from `GameplayProxy`; any other class is not listed by the editor and is refused by the engine with a message that names the reason.
- The name is exact: full name, namespace included, same case. A short name does not resolve.
- A state belongs to the class that saved it. When a script class is renamed in the code, change `script_class_name` in the files too: choosing the new name in the Inspector starts without the state.
- Overrides of `Load` and `Save` call the base method. A `script` node that lacks `id` or `name` does not set the id and the name of the script (see the limitations).
- Coroutines run on the thread of the world update, between the world systems and the entities. Code in a coroutine must not block: a loop without `yield` blocks the whole frame.
- A coroutine that waits must hold its instruction for one wait only (see the limitations).
- The coroutines of an entity or component that is not active in its world are not advanced, and their waits do not count down; they are not stopped.
- A world script's `Draw`, `OnHit` and `OnHitEnded` are never called by the engine (D12, see the limitations).

## Limitations

- **Stopping a coroutine runs its `finally` blocks during the call** ([ADR-0586](../decisions/0586-a-stopped-coroutine-releases-at-once.md)), the nested enumerator first, even when no update follows. A coroutine that stops itself runs them when it next gives the manager back, in the same update, and goes no further. A `finally` block that throws is logged and does not keep the others from running. A `finally` block reads the world as it is at the stop.
- **Reusing a wait instruction.** A `WaitForSeconds` that has ended and is yielded again waits its whole duration again ([ADR-0586](../decisions/0586-a-stopped-coroutine-releases-at-once.md)). Two coroutines that wait on one instance at the same time count it down together and end too early: give each its own. A wait left before its end (its coroutine stopped) keeps what was left. `WaitForSecondsRealtime` and `WaitForFrames` cannot be used twice: an instance yielded again after its first wait completes at its first check (D5). See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).
- `GameplayProxy.Load` does not read the id and the name of a `script` node that lacks `id` or `name`, and writes no message; the other keys of an overriding class are read as usual (D8, a question for the author: the code comment says it is on purpose). See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).
- The script of a world is created, initialized, updated, begun and ended, but its `Draw`, `OnHit` and `OnHitEnded` are never called: the only `GameplayProxy.Draw` call is in `Entity.Draw`, and the physics engine notifies entity scripts only (D12). A script class set on a world must still implement these three abstract methods. See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).
- Only the `Update` phase exists: no late update, fixed update or end-of-frame coroutine ([coroutines_specifications.md](coroutines_specifications.md), and the design notes for what was proposed).
- Coroutine state is not saved: a running coroutine does not survive a save or a script reload.
- Not verified: the behaviour of a script in a game run (no gameplay project of the repository was played); the keys of `CoroutineDemo` and its yellow, green and grey states.

## Performance

- `Update` and `Draw` of a script run every frame for every entity that has one: keep them free of allocations, LINQ and string formatting, as the rules of `AGENTS.md` section 9.3 require for the engine; the engine does not check script code.
- Each `StartCoroutine` allocates a coroutine instance and an enumerator. Do not start one per frame without a reason.
- Each wait instruction is a new object; `WaitUntil` and `WaitWhile` take a delegate. Create the delegate once and keep it (`CoroutineDemo` does: `_continueWasRequested`).
- Every active coroutine is visited once per world update, and its instruction is tested once per update, so a long list of waiting coroutines costs a visit each frame.
- `GetActiveCoroutines()` allocates a new list at each call: use it for debugging, not every frame.

## Common errors

- **A script name that does not resolve.** `ScriptTypeResolutionException` (`CasaEngine/Framework/Assets/ScriptTypeResolutionException.cs`): the message gives the key, the value, the file, the assemblies searched and a hint (`Did you mean '...'?` for a case difference or a short name). It is thrown in a game; in the editor preview the world logs it as a warning and keeps the entity or the world without its script. Causes the code recognises: no gameplay assembly registered, ambiguous name (two assemblies define it), a type that is not a `GameplayProxy`, a class that is not public, top-level, concrete, non-generic with a public parameterless constructor.
- **A coroutine started from an entity outside a world.** `InvalidOperationException`: `Entity '<name>' is not attached to a World.` (or `Component '<name>' is not attached to an Entity in a World.` for a component).
- **A null routine, predicate or owner.** `ArgumentNullException` from `StartCoroutine`, `WaitUntil`, `WaitWhile` and `StopAllCoroutines(object)`.
- **An unsupported yield.** `InvalidOperationException` (`Unsupported coroutine yield type: <type>`) inside the coroutine: the coroutine is stopped and the exception is logged with its name, owner and handle; the other coroutines go on.
- **A coroutine that waits for itself.** `InvalidOperationException` (`A coroutine cannot wait for its own handle.`).
- **A wait that never ends.** `WaitForSeconds` does not advance at time scale 0, and a `WaitUntil` whose predicate never becomes true waits for ever; `CoroutineManager.GetActiveCoroutines()` shows the instruction a coroutine waits on.
- **A wait that does not wait.** A cached `WaitForSecondsRealtime` or `WaitForFrames` yielded a second time (see the limitations).

## Links

- [coroutines_specifications.md](coroutines_specifications.md): the coroutine system in detail (handles, owners, errors, debug listing, tests).
- [coroutines_specifications-design-notes.md](coroutines_specifications-design-notes.md): coroutine features proposed and not built.
- [../editor/scripting-and-coroutines-editor.md](../editor/scripting-and-coroutines-editor.md): the editor side.
- [../architecture/scripting-and-coroutines.md](../architecture/scripting-and-coroutines.md): the internals.
- [../editor/gameplay-csproj-scaffolding.md](../editor/gameplay-csproj-scaffolding.md): the C# project the editor generates for the scripts.
- [application-and-game-loop.md](application-and-game-loop.md): loading of the gameplay assembly and the execution policy.
- [entity-component-lifecycle.md](entity-component-lifecycle.md): callbacks of components, begin and end of play.
- [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md): cutscenes, which run on top of the coroutines.
- ADR: [ADR-0021](../decisions/0021-coroutines-v1.md) coroutines, [ADR-0075](../decisions/0075-script-objects-by-full-name-from-the-gameplay-assembly.md) scripts by full name, [ADR-0255](../decisions/0255-the-component-life-cycle-contract.md), [ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md) and [ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md) life cycle.
