# World Message Bus Migration Notes

> **Status:** Partial
> **Verified against:** `eddd3b224`
> **Verification:** code, build, tests
> **Summary:** Describes the world-scoped message bus (`World.MessageBus`, `IWorldMessageBus`): its endpoint registration, its immediate delivery, its deferred queue that nothing empties, and where the code differs from ADR-0245. The usage guide is [ai-decision.md](ai-decision.md).
> **Code:** `CasaEngine/Framework/AI/Messaging/` (`IWorldMessageBus`, `WorldMessageBus`, `IMessageable`, `MessageManagerHandler`), `CasaEngine/Framework/Scene/World/World.cs` (`World.MessageBus`), `CasaEngine/Framework/AI/Pathfinding/PathPlanner.cs` (`PathPlanner`)

The status is `Partial` because the deferred half of the bus is not wired: no code calls `DispatchDueMessages`, so a delayed message is never delivered while the send returns `true`. See [the review](../audits/retrodoc-review-ai-decision.md) (D1).

## Current direction

Gameplay AI messaging goes through a bus scoped to the `World`.

Entry point:

- `World.MessageBus`, an `IWorldMessageBus` property. The `World` constructor creates a `WorldMessageBus`.

The bus provides:

- one bus per world, so several worlds do not share state;
- an explicit simulation time in `CurrentSimulationTime` and `DispatchDueMessages(double)`. In practice `CurrentSimulationTime` stays at 0, because only `Reset` and `DispatchDueMessages` change it and nothing calls `DispatchDueMessages`;
- automatic endpoint registration from `Entity` (and their children): `World` calls `MessageBus.RegisterEntity` when an entity is added, `UnregisterEntity` when it is removed, and `MessageBus.Reset()` when the world is cleared;
- a stable deferred queue: messages are sorted by `DispatchTime`, then by send order.

`RegisterEntity` resolves the endpoint of an entity in this order: the entity itself if it implements `IMessageable`, then a component that implements `IMessageable` (`GetComponent<IMessageable>()`), then its `GameplayProxy` if that implements `IMessageable`. It runs when the entity enters the world only.

`SendMessage(senderId, receiverId, delayTime, type, extraInfo)` delivers at once when `delayTime <= 0` and returns what the endpoint's `HandleMessage` returns, or `false` when the receiver has no endpoint. With a larger delay it queues the message with `DispatchTime = CurrentSimulationTime + delayTime` and returns `true`. `DispatchDueMessages(currentSimulationTime)` sets `CurrentSimulationTime` and delivers the messages that are due. No code of the engine, of the tests or of the RPGDemo sample calls it. A game could call it with its own simulation time; that path has no test.

## Recommended pattern

1. Build AI agents as `Entity` plus `EntityComponent`.
2. Expose message reception through an `IMessageable` component close to the AI logic.
3. Entities are registered in `World.MessageBus` by the world lifecycle (automatic, see above).
4. Deferred messages are delivered only if the game calls `DispatchDueMessages` with its simulation time. The repository has no such caller (`GameplayModeRunner` on the world does not call it).

`FiniteStateMachine<T>` implements `IMessageable` (through `IFiniteStateMachine<T>`); so does `Goal<T>`. The engine has no entity component that wraps a state machine: such a component is for the game to write. The RPGDemo sample calls `StateMachine.HandleMessage` directly and does not register its machines on the bus.

## PathPlanner

`PathPlanner` notifies its owner with `World.MessageBus.SendMessage(...)` (delay 0) when the entity has a world. Without a world it calls `HandleMessage` directly on the entity if it is `IMessageable`, otherwise on its `IMessageable` component.

## Global singleton

The type `MessageManagerRouter` named by ADR-0245 does not exist in the code (`rg MessageManagerRouter` over `*.cs`: no match). A global singleton with the same role does exist: `MessageManagerHandler` (`MessageManagerHandler.Instance`, a static instance, deferred times on `DateTime.Now.Ticks`). It has no caller and no test, and its first `RegisterForMessage` call throws `KeyNotFoundException` (D2, D3 in the review). It is not marked `[Obsolete]`.

## Origin

The earlier text of this note named Buckland as the model of the bus and said his pattern relies on a global singleton dispatcher. No source file in the code names him (`rg -i buckland` over the repository code: no match). ADR-0245 names `WestWorldWithMessaging` as the sample ported. The world-scoped bus differs from a global dispatcher: it is attached to the world, resolves endpoints by entity `Guid`, and is driven by a simulation time passed by the caller rather than the machine clock.

## Differences between the code and ADR-0245

[ADR-0245](../decisions/0245-backfill-world-message-bus-migration.md) has the status `Proposed` and says its content was not checked against the code. Where it differs from the code, this note writes the code:

| ADR-0245 (sentence as written) | Code |
|---|---|
| E3: "empties the queue at each world tick" | Differs. No code calls `DispatchDueMessages`; `World.Update` calls `GameplayModeRunner.Update`, which does not call the bus. The queue is emptied only by `Reset`. |
| E4: "through the existing `IMessageable` or through a `MessageInboxComponent`/`FSMComponent`" | Conforms: reception is through `IMessageable`, on the entity, a component or the `GameplayProxy`. |
| E6: "explicit simulation time (`currentSimulationTime` or tick/second counter of the runner)" | Conforms: the bus takes `currentSimulationTime` from its caller and never reads the machine clock. |
| E9: "bus tickable from a world loop or a deterministic sample loop" | Partly: `DispatchDueMessages` is public on `IWorldMessageBus`, so the bus is tickable, but no loop in the repository calls it. |
| E10: "reception path to `IMessageable` or `FSMComponent`" | Conforms: `WorldMessageBus` resolves the receiver `Guid` to an `IMessageable`. |
| E11: "reception is wired on `FSMComponent` or a dedicated inbox component" | Differs. No `FSMComponent` and no inbox component exists. |
| E12: "`MessageManagerRouter` reduced to a legacy adapter [...] or marked obsolete" | Differs. The router does not exist; `MessageManagerHandler` stays, without `[Obsolete]`. |

Question for the author: only E3 opposes both the code and the earlier text of this note; E6 and E9 agree with them. The earlier text said the caller of `DispatchDueMessages` is "the gameplay runner". Is that `GameplayModeRunner` (it exists, `World.Update` calls its `Update`, and it does not call the bus), or a loop of the game itself? The answer decides who must call `DispatchDueMessages`. The ADR was not modified.

## Validation

Build command:

- `dotnet build CasaEngine/CasaEngine.csproj -c Debug`

Tests that exercise the bus (immediate sends only): `EntityLeavesWorldDetachTests` and `FailedEntryRollbackTests` in `CasaEngine.Tests/Application/`. No test covers a delayed message, `DispatchDueMessages` or `Reset`.

The `CasaEngine.AISamples` project and its `westworld` samples are not in the repository (`fd` finds no such project): no per-sample validation command exists.
