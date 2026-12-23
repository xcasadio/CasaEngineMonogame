# Coroutines — design notes

> **Status:** Design only
> **Verified against:** `82f80707d`
> **Verification:** code
> **Summary:** Coroutine features proposed in the original specification and not built: extra update phases, owner policies, more wait instructions, an editor debug window, a sequence-command layer, performance options.
> **Code:** none (see [coroutines_specifications.md](coroutines_specifications.md) for what exists)

Text moved unchanged in substance from `coroutines_specifications.md`. Nothing here exists in the code (`rg` for `CoroutineUpdatePhase`, `CoroutineOwnerPolicy`, `ISequenceCommand`, `SequenceContext`, `WaitForAnimation`, `WaitForEvent`, `WaitForEndOfFrame`, `WaitForFixedUpdate`, `WaitForLateUpdate` finds no match in the C# files of the repository, outside an unrelated test name in `MGUI/`). The built equivalent of the sequence layer is the cutscene system, see [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md).

## Execution phases (V2)

For V1, a single phase is enough:

```text
Update
```

For a V2, the system could handle several phases:

```csharp
public enum CoroutineUpdatePhase
{
    Update,
    LateUpdate,
    FixedUpdate,
    EndOfFrame
}
```

Future instructions:

```csharp
yield return new WaitForFixedUpdate();
yield return new WaitForLateUpdate();
yield return new WaitForEndOfFrame();
```

---

## Owner policy

Actual state: a disabled owner does not stop its coroutines (they wait while the owner is not active in its world, see [coroutines_specifications.md](coroutines_specifications.md#owner)); destruction, `Detach()` and removal from the world stop them. The table below is the original recommendation, not implemented beyond that behaviour.

The engine must define clearly what happens to the coroutines when the state of their owner changes.

V1 recommendation:

| Owner event | Recommended behaviour |
|---|---|
| Component disabled | Configurable option |
| GameObject disabled | Automatic stop by default |
| Scene unloaded | Automatic stop |
| Object destroyed | Automatic stop |
| World change | Automatic stop except global coroutines |

Possible option:

```csharp
public enum CoroutineOwnerPolicy
{
    StopWhenOwnerDisabled,
    ContinueWhenOwnerDisabled,
    StopWhenOwnerDestroyed
}
```

For V1, one can start with:

```text
StopWhenOwnerDestroyed
```

and add the other policies later.

## Wait instructions to plan

## 4.2 Useful for V2

```text
WaitForAnimation
WaitForTween
WaitForDialogueClosed
WaitForSceneLoaded
WaitForAssetLoaded
WaitForInput
WaitForEvent
WaitForEndOfFrame
WaitForFixedUpdate
WaitForLateUpdate
```

---

## 4.3 Advanced V3

```text
WaitForTask
WaitForJob
WaitForSignal
WaitForTimelineMarker
WaitForNetworkResponse
WaitForPhysicsStep
WaitForRenderFence
```

## Editor window Debug > Coroutines

In the CasaEngine editor, plan a window:

```text
Debug > Coroutines
```

Information to display:

| Column | Description |
|---|---|
| Id | internal identifier |
| Name | name of the coroutine |
| Owner | owner object or component |
| Current Yield | instruction being waited on |
| Remaining Time | remaining time if known |
| State | Running / Waiting / Stopped / Completed |
| Started At | start frame or time |

Useful actions:

- stop a coroutine;
- stop all the coroutines of an object;
- filter by scene;
- filter by owner;
- show the global coroutines;
- show the coroutines that have been blocked for too long.

## Serialization: recommended alternative

For the sequences that must be saved, use an explicit script system.

Example:

```json
{
  "actions": [
    { "type": "MoveEntity", "entity": "npc_01", "target": [10, 0, 4], "duration": 1.5 },
    { "type": "Wait", "duration": 0.5 },
    { "type": "Dialogue", "textId": "intro_hello" }
  ],
  "currentActionIndex": 1,
  "elapsedInCurrentAction": 0.3
}
```

The coroutine can be used to run this script, but the state that can be saved must belong to the script system, not to the `IEnumerator`.

## Extension towards a sequential command system

Later, the coroutines can serve as the base of a higher-level system:

```csharp
public interface ISequenceCommand
{
    IEnumerator Execute(SequenceContext context);
}
```

Examples of commands:

```text
MoveEntityCommand
PlayAnimationCommand
WaitCommand
ShowDialogueCommand
SetCameraTargetCommand
FadeScreenCommand
EnableInputCommand
LoadSceneCommand
```

Example:

```csharp
public sealed class WaitCommand : ISequenceCommand
{
    public float Duration { get; set; }

    public IEnumerator Execute(SequenceContext context)
    {
        yield return new WaitForSeconds(Duration);
    }
}
```

This would give CasaEngine:

- a simple runtime;
- an editable representation;
- clean serialization;
- a display of the actions in the editor;
- a base for cutscenes and scripted events.

## Possible optimizations (V2/V3)

For a V2/V3:

- pool some instructions;
- avoid lambdas in critical paths;
- use structs for some instructions;
- create reusable instructions (the single-use limit of the current instructions, D5 of [the review](../audits/retrodoc-review-scripting-and-coroutines.md), is a related point);
- add counters of active coroutines;
- profile the allocations;
- limit the coroutines per owner if needed.
