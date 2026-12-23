# Specification — Coroutine system for CasaEngine

> **Status:** Partial
> **Verified against:** `82f80707d`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** World-scoped coroutine system (IEnumerator based, Unity-like) with wait instructions, nesting, handles, ownership, debug API and per-coroutine exception isolation. Planned extensions are in the design notes.
> **Code:** `CasaEngine/Framework/Scripting/Coroutines/` (`CoroutineManager`, `CoroutineHandle`, `ICoroutineInstruction`), `WorldRuntimeSystems`, `Entity`, `EntityComponent`

How to use coroutines from a script is in [scripting-and-coroutines.md](scripting-and-coroutines.md); the internals of the manager are in [the architecture page](../architecture/scripting-and-coroutines.md). This page is the detailed reference of the coroutine system.

The proposals that are not implemented (`LateUpdate`, `FixedUpdate` and `EndOfFrame` phases, owner policies, more wait instructions, an editor window, a layer of sequential commands, optimizations) are in [coroutines_specifications-design-notes.md](coroutines_specifications-design-notes.md). The decisions are in [ADR-0021](../decisions/0021-coroutines-v1.md).

## Principle

A coroutine is a C# method that returns `IEnumerator`. It runs up to a `yield return`, then the engine resumes it later, depending on the value yielded. It lets you write a sequence over time without state, timer or boolean in `Update`.

```csharp
IEnumerator IntroSequence()
{
    playerInput.Enabled = false;

    yield return MoveEntityTo(npc, targetPosition, 1.5f);
    yield return new WaitForSeconds(0.5f);

    dialogueBox.Show("Welcome!");
    yield return new WaitUntil(() => dialogueBox.IsClosed);

    playerInput.Enabled = true;
}
```

`MoveEntityTo` and `dialogueBox` are examples of writing, not engine types; the snippet is not compiled. A playable demonstration exists: `CoroutineDemo` (`CasaEngine.Demos/Demos/CoroutineDemo.cs`, Gameplay theme of `DemosGame`).

## Scope: one manager per World

Each `World` owns its `CoroutineManager`: `World.CoroutineManager` is `RuntimeSystems.CoroutineManager` (`WorldRuntimeSystems`), also exposed by `GameplayContext.CoroutineManager`. `ManagerId` is unique per instance (a static counter, incremented atomically). There is no global, UI or editor manager.

`WorldRuntimeSystems.Update(FrameTime)` calls `CoroutineManager.Update(new CoroutineUpdateContext(frameTime))` first, then `CutsceneDirector.AdvancePlayClock`, then `CharacterMotion.Update`: a coroutine that issues a motion request sees it taken into account in the same frame. `World.Update(float)` converts the elapsed time with `FrameTime.FromElapsedTime` (scale 1, frame index = the update counter of the world plus one) and calls `World.Update(FrameTime)`. `WorldRuntimeSystems.Clear()` stops all coroutines.

Only one phase exists: `Update`.

## Time

`FrameTime` (`CasaEngine/Core/Time/FrameTime.cs`) holds `DeltaTime`, `UnscaledDeltaTime`, `TotalTime`, `UnscaledTotalTime`, `TimeScale`, `FrameIndex`. `CoroutineUpdateContext` takes `DeltaTime`, `UnscaledDeltaTime`, `TimeScale` and `FrameIndex` from it (a constructor from the four values, or from a `FrameTime`).

A pause is represented by `TimeScale = 0`: `DeltaTime` is then zero, so `WaitForSeconds` does not progress; `WaitForSecondsRealtime` (which reads `UnscaledDeltaTime`) and `WaitForFrames` go on as long as `World.Update` is called.

## API

`ICoroutineManager` (implemented by `CoroutineManager`):

| Member | Role |
|---|---|
| `StartCoroutine(IEnumerator)` / `(…, object owner)` / `(…, object owner, string name)` | starts a coroutine and returns a `CoroutineHandle`. A null `routine` throws `ArgumentNullException`. The coroutine is queued and joins the active list at the next `Update`; its first run is in that `Update` |
| `StopCoroutine(handle)` | marks the coroutine as stopped; a stale handle is ignored |
| `StopAllCoroutines()` | stops all the coroutines of the manager |
| `StopAllCoroutines(object owner)` | stops those whose `Owner` is the same reference (a null `owner` throws `ArgumentNullException`) |
| `IsRunning(handle)` | true if the handle names a coroutine that is neither stopped nor completed |
| `SetCoroutineName(handle, name)` | names an existing coroutine |
| `GetActiveCoroutines()` | list of `CoroutineDebugInfo` |
| `Update(CoroutineUpdateContext)` | advances all the active coroutines |

`CoroutineManager` adds `ManagerId` and `ThrowCoroutineExceptionsInDebug` (outside the interface).

### `CoroutineHandle`

A `readonly` struct with `ManagerId`, `Slot`, `Generation`, `IsValid` (`ManagerId != 0`, `Slot >= 0`, `Generation > 0`), the value `CoroutineHandle.Invalid`, equality and the `==`/`!=` operators. Coroutines live in reused slots; each start gets a unique generation (a counter that goes back to 1 before `int.MaxValue`), so a stale handle never names a new coroutine.

### Instructions

A `yield return` accepts:

| Value yielded | Effect |
|---|---|
| `null` | resumes on the next frame (`FrameIndex + 1`) |
| `ICoroutineInstruction` | resumes when `IsCompleted(context)` returns true, tested at each `Update` |
| `IEnumerator` | nested coroutine: pushed on the stack of the coroutine; the parent resumes when it has finished |
| `CoroutineHandle` | waits for the end of the targeted coroutine |
| any other type | `InvalidOperationException` ("Unsupported coroutine yield type"), handled as a coroutine exception |

Instructions provided, all `sealed` in `CasaEngine.Framework.Scripting.Coroutines`:

| Type | Behaviour |
|---|---|
| `WaitForSeconds(float duration)` | subtracts `DeltaTime` from a rest kept in `double` (ADR-0392); done when the rest is ≤ 1e-6; exposes `Duration`, `RemainingTime` (rounded to `float`) |
| `WaitForSecondsRealtime(float duration)` | same with `UnscaledDeltaTime`, the rest kept in `float` |
| `WaitForFrames(int frameCount)` | counts down at each `Update`; done when the rest is ≤ 0; exposes `FrameCount`, `RemainingFrames` |
| `WaitUntil(Func<bool>)` | done when the predicate returns true; a null predicate throws `ArgumentNullException` |
| `WaitWhile(Func<bool>)` | done when the predicate returns false |

`WaitForFrames` counts world updates, not elapsed time: it decrements once per call to `IsCompleted`, which the manager makes once per `Update`, whatever the frame duration or the time scale.

The instructions hold their own state (the remaining time or count), and nothing resets it: an instance cannot be used for a second wait, not even one after the other. A kept instance, yielded again after its first wait ended, completes at its first check (D5). Create a new instruction for each wait. See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).

`yield return CoroutineHandle`: a finished or stopped handle resumes immediately; an invalid handle, or one of another `CoroutineManager`, produces a warning (`Logs.WriteWarning`) and the coroutine resumes, or an `InvalidOperationException` if `ThrowCoroutineExceptionsInDebug` is true; a handle that names the current coroutine always throws `InvalidOperationException`.

A coroutine ends when its enumerator stack is empty. Each finished enumerator is disposed when it ends; the enumerators that remain (those of a stopped coroutine) are disposed when its slot is released: that happens during an `Update` of the manager (the one that sees the coroutine completed or stopped, or the one that takes a queued coroutine that was stopped before it started), not at the moment of `StopCoroutine` or `StopAllCoroutines`. A coroutine stopped when no `Update` of that manager follows is never disposed, so the `finally` blocks of its iterators do not run (D1). This is the case of the coroutines of a world that the editor clears to reload the scripts. The previous text of this page said the enumerators were disposed "at the stop"; the code does not do that. See [the review](../audits/retrodoc-review-scripting-and-coroutines.md).

## Owner

The owner is any `object`; `StopAllCoroutines(owner)` compares by reference. The helpers:

- `Entity.StartCoroutine(routine)` / `(routine, name)`, `StopCoroutine`, `StopAllCoroutines()` (public): owner = the entity; the start throws `InvalidOperationException` if the entity is not in a `World`.
- `EntityComponent.StartCoroutine(routine)` / `(routine, name)`, `StopCoroutine`, `StopAllCoroutines()` (protected): owner = the component; no start outside an entity that is in a `World`.

Automatic stop:

- `Entity.Destroy()` calls `StopAllOwnedCoroutines()`: coroutines of the entity, of its components (root, list, children of a `SceneComponent`) and of its child entities.
- `World` calls `StopAllOwnedCoroutines()` when the entity is effectively removed.
- `EntityComponent.Detach()` stops the coroutines of the component.
- `WorldRuntimeSystems.Clear()` stops everything.

Disabling an owner (`IsEnabled`, `Enabled`) does not stop its coroutines. A coroutine whose owner is an entity or a component that is not active in its world (not entered, leaving, disabled in the hierarchy, or in a world that sleeps) waits: the manager neither advances nor stops it, and its instruction is not checked, so a wait does not count down meanwhile ([ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md); `CoroutineManager.IsOwnerInactive`). Its debug state is `Waiting`. An owner that is not an entity or a component (null, a director, the world) is never suspended.

## Errors

An exception thrown in `MoveNext` or by an instruction: the coroutine is marked faulted (`Fault`) and stopped, the exception is wrapped with the name, the owner and the handle (`Coroutine '<name>' failed. Owner: … Handle: …`) and written by `Logs.WriteException`; the other coroutines go on. If `ThrowCoroutineExceptionsInDebug` is true, the manager cleans its lists, then rethrows the original exception after it handled the faulty coroutine.

A loop without `yield` in a coroutine blocks the thread in `MoveNext()`: the manager cannot prevent it.

## Debug

`GetActiveCoroutines()` returns one `CoroutineDebugInfo` per coroutine that is neither stopped nor completed: `Id` (= `Handle.Slot`), `Handle`, `Name`, `OwnerName` (`ObjectBase.Name` or `ToString()`), `CurrentInstruction` (the type name of the instruction, `CoroutineHandle`, `NextFrame`, or the type of the last value yielded), `IsPaused` (true in the `Waiting` state), `RemainingTime` (filled for `WaitForSeconds` and `WaitForSecondsRealtime`), `State` (`Running`, `Waiting`, `Stopped`, `Completed`, `Faulted`). A coroutine still in the start queue is listed too. Each call allocates a new list.

The only consumer in the editor is the cutscene details panel (`CutsceneDetailsPanel`, line "Coroutines": the number of active coroutines, through `CutsceneDebugSnapshot`). There is no dedicated window (see the design notes).

## Serialization

The internal state of the coroutines is not serialized: a runtime coroutine is not saved. The sequences that can be saved and edited are carried by the cutscenes ([cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md)), which run on top of the coroutines.

## Usage rules

- Put a `yield` in every long loop; do no blocking computation in a coroutine; do not use it as a thread.
- Do not start a coroutine every frame without control: each call allocates an enumerator.
- Tie a coroutine to an owner when it depends on an object.
- `WaitForSeconds` is limited by the frame granularity (it resumes at the first frame after the expiry).
- `WaitUntil` takes a delegate: create it once rather than at each wait (see `CoroutineDemo`).

## Limitations

- Disposal of the enumerators of a stopped coroutine is delayed to the next `Update` and may never happen (D1, above).
- A wait instruction instance is single use (D5, above).
- Only the `Update` phase exists; the other phases are in the design notes.
- Coroutines are not saved and no editor window lists them.
- Not verified: the yellow, green and grey states of `CoroutineDemo` (only the blue, moving state was seen in a capture).

## Tests

`CasaEngine.Tests/Scripting/Coroutines/`: `CoroutineManagerCoreTests` (natural end, `yield return null`, stop, stale handle on a reused slot, stop by owner), `CoroutineManagerInstructionTests` (the five instructions, nesting, waiting for a handle, finished or invalid handle, self-wait), `CoroutineManagerDebugTests` (debug info, name, isolated exception, strict mode, `Entity` and component helpers), `CoroutineWorldOwnershipTests` (`World.Clear`, `Entity.Destroy`, `Detach`). Run on 2026-12-23: the namespace `CasaEngine.Tests.Scripting` passed (125 tests passed in the run that also covered the scaffolder and the Script row tests).
