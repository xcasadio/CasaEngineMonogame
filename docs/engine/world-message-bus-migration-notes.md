# World Message Bus Migration Notes

> **Status:** Implemented
> **Verified against:** `5cabd000f`; the delayed delivery against `6fe08b99a` + this change
> **Verification:** code, build, tests
> **Summary:** Describes the world-scoped message bus (`World.MessageBus`, `IWorldMessageBus`): its endpoint registration, its immediate delivery, its deferred queue that the world empties, and where the code differs from ADR-0245. The usage guide is [ai-decision.md](ai-decision.md).
> **Code:** `CasaEngine/Framework/AI/Messaging/` (`IWorldMessageBus`, `WorldMessageBus`, `IMessageable`), `CasaEngine/Framework/Scene/World/World.cs` (`World.MessageBus`)

Delayed messages are delivered by the world ([ADR-0482](../decisions/0482-the-world-delivers-the-delayed-messages-of-its-bus.md)).

## Current direction

Gameplay AI messaging goes through a bus scoped to the `World`.

Entry point:

- `World.MessageBus`, an `IWorldMessageBus` property. The `World` constructor creates a `WorldMessageBus`.

The bus provides:

- one bus per world, so several worlds do not share state;
- an explicit simulation time in `CurrentSimulationTime` and `DispatchDueMessages(double)`. `World.UpdateBody` calls `DispatchDueMessages(ScaledTime)` at each update, and `Reset(ScaledTime)` when it is cleared;
- automatic endpoint registration from `Entity` (and their children): `World` calls `MessageBus.RegisterEntity` when an entity is added, `UnregisterEntity` when it is removed, and `MessageBus.Reset()` when the world is cleared;
- a stable deferred queue: messages are sorted by `DispatchTime`, then by send order.

`RegisterEntity` resolves the endpoint of an entity in this order: the entity itself if it implements `IMessageable`, then a component that implements `IMessageable` (`GetComponent<IMessageable>()`), then its `GameplayProxy` if that implements `IMessageable`. It runs when the entity enters the world only.

`SendMessage(senderId, receiverId, delayTime, type, extraInfo)` delivers at once when `delayTime <= 0` and returns what the endpoint's `HandleMessage` returns, or `false` when the receiver has no endpoint. With a larger delay it queues the message with `DispatchTime = CurrentSimulationTime + delayTime` and returns `true`. `DispatchDueMessages(currentSimulationTime)` sets `CurrentSimulationTime` and delivers the messages that are due. The world calls it at each update, on its scaled time.

## Recommended pattern

1. Build AI agents as `Entity` plus `EntityComponent`.
2. Expose message reception through an `IMessageable` component close to the AI logic.
3. Entities are registered in `World.MessageBus` by the world lifecycle (automatic, see above).
4. The world delivers the delayed messages; a game does not call `DispatchDueMessages` itself.

`FiniteStateMachine<T>` implements `IMessageable` (through `IFiniteStateMachine<T>`). The engine has no entity component that wraps a state machine: such a component is for the game to write. The RPGDemo sample calls `StateMachine.HandleMessage` directly and does not register its machines on the bus.

## Global singleton

The type `MessageManagerRouter` named by ADR-0245 does not exist in the code (`rg MessageManagerRouter` over `*.cs`: no match). `MessageManagerHandler`, a global singleton with the same role, is deleted ([ADR-0465](../decisions/0465-remove-the-ai-code-nobody-calls.md)).

## Origin

The earlier text of this note named Buckland as the model of the bus and said his pattern relies on a global singleton dispatcher. No source file in the code names him (`rg -i buckland` over the repository code: no match). ADR-0245 names `WestWorldWithMessaging` as the sample ported. The world-scoped bus differs from a global dispatcher: it is attached to the world, resolves endpoints by entity `Guid`, and is driven by a simulation time passed by the caller rather than the machine clock.

## Differences between the code and ADR-0245

[ADR-0245](../decisions/0245-backfill-world-message-bus-migration.md) has the status `Proposed` and says its content was not checked against the code. Where it differs from the code, this note writes the code:

| ADR-0245 (sentence as written) | Code |
|---|---|
| E3: "empties the queue at each world tick" | Conforms: `World.UpdateBody` calls `DispatchDueMessages(ScaledTime)` (ADR-0482). |
| E4: "through the existing `IMessageable` or through a `MessageInboxComponent`/`FSMComponent`" | Conforms: reception is through `IMessageable`, on the entity, a component or the `GameplayProxy`. |
| E6: "explicit simulation time (`currentSimulationTime` or tick/second counter of the runner)" | Conforms: the bus takes `currentSimulationTime` from its caller and never reads the machine clock. |
| E9: "bus tickable from a world loop or a deterministic sample loop" | Conforms: the world loop calls `DispatchDueMessages` (ADR-0482). |
| E10: "reception path to `IMessageable` or `FSMComponent`" | Conforms: `WorldMessageBus` resolves the receiver `Guid` to an `IMessageable`. |
| E11: "reception is wired on `FSMComponent` or a dedicated inbox component" | Differs. No `FSMComponent` and no inbox component exists. |
| E12: "`MessageManagerRouter` reduced to a legacy adapter [...] or marked obsolete" | Differs. The router does not exist, and `MessageManagerHandler`, the legacy singleton with the same role, is deleted without an `[Obsolete]` step (ADR-0465). |

## Validation

Build command:

- `dotnet build CasaEngine/CasaEngine.csproj -c Debug`

Tests that exercise the bus: `EntityLeavesWorldDetachTests` and `FailedEntryRollbackTests` in `CasaEngine.Tests/Application/`. `WorldDelayedMessageTests` in `CasaEngine.Tests/Scene/` covers delayed messages, the pause, a clear and a send from a receiver.

The `CasaEngine.AISamples` project and its `westworld` samples are not in the repository (`fd` finds no such project): no per-sample validation command exists.
