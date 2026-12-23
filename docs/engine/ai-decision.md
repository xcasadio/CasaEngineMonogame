# AI: decision and learning

> **Status:** Partial
> **Verified against:** `eddd3b224`
> **Verification:** code, build, tests
> **Summary:** What the engine offers for AI decisions: the world message bus (immediate delivery only in practice), the finite state machine used by the RPGDemo sample, the message types, and the list of AI code that has no caller and no test.
> **Code:** `CasaEngine/Framework/AI/Messaging/` (`WorldMessageBus`, `IWorldMessageBus`, `IMessageable`, `Message`, `MessageType`), `CasaEngine/Framework/AI/StateMachines/` (`FiniteStateMachine<T>`, `IFiniteStateMachine<T>`, `IState<T>`), `CasaEngine/Framework/Scene/World/World.cs` (`World.MessageBus`), `CasaEngine/Framework/AI/AIException.cs` (`AiException`)

**Deferred messages are never delivered.** `WorldMessageBus.SendMessage` with a delay above zero queues the message and returns `true`, but no code in the repository calls `WorldMessageBus.DispatchDueMessages`, so the queue is only emptied by `Reset`. `CurrentSimulationTime` also stays at 0 for the whole life of a world. See [the review](../audits/retrodoc-review-ai-decision.md) (D1).

None of `CasaEngine/Framework/AI/Algorithms/` has a caller or a test, and the review found defects that make several parts fail. Read [Code without a caller](#code-without-a-caller) before using any of it.

## Objective

Give gameplay code two things: a way to send a `Message` to an entity of a world by its `Guid`, and a finite state machine that reacts to `Update` and to messages. The bus is scoped to a world (`World.MessageBus`). The state machine is a plain class that a game owns itself. The engine has no entity component that wraps a state machine, and no editor tool for either.

## Concepts

- **`Message`** (`Messaging/Message.cs`): sender `Guid`, receiver `Guid`, an `int` type, a dispatch time, and an `object` extra info. Its constructor throws `AiException` for an empty sender or receiver `Guid` and for a negative dispatch time.
- **`MessageType`** (`Messaging/MessageType.cs`): `DefaultMessage`, `PathReady`, `PathNotAvailable`, `AnimationChanged`, `Hit`, `HitSomeone`. The type travels as an `int`, so a game can send any other number. The engine uses `PathReady` and `PathNotAvailable` (`Pathfinding/PathPlanner.cs`, see [navigation-engine-features.md](navigation-engine-features.md)). `AnimationChanged` and `Hit` are used by the RPGDemo sample. `DefaultMessage` and `HitSomeone` have no use in any `*.cs` file.
- **`IMessageable`** (`Messaging/IMessageable.cs`): one method, `bool HandleMessage(Message message)`. An endpoint of the bus is an `IMessageable`.
- **Endpoint**: the `IMessageable` that the bus registered for an entity `Id`.
- **`IState<T>`** (`StateMachines/IState.cs`): `Name`, `Enter`, `Exit`, `Update(T, float)` and `HandleMessage(T, Message)`. `T` is the owner passed to the machine.
- **`FiniteStateMachine<T>`** (`StateMachines/FiniteStateMachine.cs`): holds a current state, a previous state and a global state. It implements `IFiniteStateMachine<T>`, which extends `IMessageable`. The one-argument constructor (used by RPGDemo, `Controllers/Controller.cs`) sets the three states to `DefaultIdleState<T>` (`StateMachines/DefaultIdleState.cs`), an empty state: it is the current state until the first `Transition`.

## Features

- World-scoped message bus, created by the `World` constructor (`World.MessageBus`, type `IWorldMessageBus`).
- Automatic endpoint registration: the world calls `RegisterEntity` when an entity (and its children) enters, `UnregisterEntity` when it leaves, and `Reset` when the world is cleared (`World.cs`).
- Immediate delivery with `SendMessage` and a delay of 0 or less.
- Finite state machine with a global state, a current state, `Transition`, `RevertStateChange`, `IsInState` and `HandleMessage`.

## Prerequisites

- A `World` (the bus exists as soon as the world does).
- An entity that is an `IMessageable`, or has a component that is, or whose `GameplayProxy` is: the bus finds the endpoint in that order (`WorldMessageBus.TryResolveEndpoint`).
- For a state machine: a game-side owner type `T` and one class per state that implements `IState<T>`.

## Configuration

Not applicable: neither the bus nor the state machine reads a serialized key or an asset. `FiniteStateMachine<T>` carries `[Serializable]`, but no engine code serializes it.

## Required components

Not applicable: no component is required. An entity receives bus messages through one of three things, resolved once when the entity enters the world: the entity itself implementing `IMessageable`, an `IMessageable` component (`GetComponent<IMessageable>()`), or an `IMessageable` `GameplayProxy`. The first match wins and only one endpoint is kept per entity. A child entity is registered under its own `Id`.

## Visible lifecycle

1. The `World` constructor creates a `WorldMessageBus` (`World.cs`).
2. When an entity enters the world, `RegisterEntity` runs for it and its children. An entity with no `IMessageable` gets no endpoint, and one added later does not get one either (D5 in the review).
3. `SendMessage` with a delay of 0 or less builds a `Message` and passes it to the endpoint at once. It returns the endpoint's own `HandleMessage` result, or `false` when no endpoint is registered for the receiver `Guid`.
4. `SendMessage` with a delay above 0 queues the message with `DispatchTime = CurrentSimulationTime + delayTime`, ordered by dispatch time and then by send order, and returns `true`. Nothing delivers it (see the notice above).
5. When an entity leaves the world, `UnregisterEntity` removes its endpoint and its children's. Messages already queued for it stay in the queue.
6. When the world is cleared, `Reset` empties the endpoints and the queue and sets the simulation time back to 0. It is called from `World.ClearEntitiesCore`.

The state machine runs only when the game calls it: `Update(elapsedTime)` calls the global state then the current state. `Transition(newState)` calls `Exit` on the current state, keeps it as the previous state, then calls `Enter` on the new one. `HandleMessage` asks the current state first, then the global state, and returns `true` as soon as one of them handles the message.

## C# usage

Namespaces: `CasaEngine.Framework.AI.Messaging` and `CasaEngine.Framework.AI.StateMachines`. `Message` is also a global alias in `CasaEngine/GlobalUsings.cs`.

### Sending a message through the bus

From `CasaEngine.Tests/Application/EntityLeavesWorldDetachTests.cs` (`RemoveChild_OfAnEntityOfTheWorld_...`), where the target entity has a component that implements `IMessageable`:

```csharp
Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
```

The arguments are the sender `Guid`, the receiver `Guid`, the delay, the `int` type and the extra info. `PathPlanner.NotifyOwner` sends the same way, from the owner to itself: `ownerEntity.World.MessageBus.SendMessage(ownerEntity.Id, ownerEntity.Id, 0.0, messageType, null)`.

### Owning a state machine

From `Projects/CasaEngine.RPGDemo/Controllers/Controller.cs` and `EnemyController.cs` (read, not run):

```csharp
_fsm = new FiniteStateMachine<Controller>(this);          // Controller constructor
...
StateMachine.GlobalState = new EnemyGlobalState();         // EnemyController.InitializePrivate
AddState((int)EnemyControllerState.Idle, new EnemyIdleState());
StateMachine.Transition(GetState((int)EnemyControllerState.Idle));
...
_fsm.Update(elapsedTime);                                  // Controller.Update, called by the script's Update
```

A state, from `Projects/CasaEngine.RPGDemo/Controllers/EnemyState/EnemyGlobalState.cs` (`HandleMessage`):

```csharp
public virtual bool HandleMessage(Controller controller, Message message)
{
    if (message.Type == (int)MessageType.Hit)
    {
        if (controller.StateMachine.CurrentState != controller.GetState((int)EnemyControllerState.Hit))
        {
            controller.StateMachine.Transition(controller.GetState((int)EnemyControllerState.Hit));
            return true;
        }
    }

    return false;
}
```

The sample sends messages to the machine directly, without the bus: `Character.cs` calls `opponentScriptCharacter.Controller.StateMachine.HandleMessage(new Message(Owner.Id, opponentGamePlayComponent.Id, (int)MessageType.Hit, 0, null))`. `ScriptPlayer` and `ScriptEnemy` are `GameplayProxy` classes that do not implement `IMessageable`, so the bus does not register them.

## Verified examples

- Bus delivery: `EntityLeavesWorldDetachTests` and `FailedEntryRollbackTests` (`CasaEngine.Tests/Application/`) send immediate messages through `World.MessageBus` and check the result. They ran: 51 tests in these two classes and `CollectionBehaviorTests` passed, 0 failed (command in the verification trace). They do not send a delayed message and do not call `Reset` directly.
- State machine: the RPGDemo sample code above was read and is compiled with the solution. The sample was not run, and no test covers `FiniteStateMachine<T>`.
- No demo in `CasaEngine.Demos` uses this system (`rg` for `FiniteStateMachine`, `MessageBus`, `IMessageable` and `HandleMessage` in `CasaEngine.Demos`: no match).

## Editor integration

Not applicable: no editor panel, inspector or asset type exposes the bus, the state machine or the algorithms (`rg` on the main type names in `CasaEngine.Editor` and `CasaEngine.EditorServices`: no match).

## Constraints

- Receiver and sender `Guid` must not be empty: `new Message(...)` throws `AiException`, and so does `SendMessage`. A negative simulation time (`Reset(-1)`) makes every later send throw ([D21](../audits/retrodoc-review-ai-decision.md)).
- `RegisterEndpoint` throws `ArgumentException` for an empty receiver `Guid` and `ArgumentNullException` for a null endpoint.
- The bus does not use threads or locks. Call it from the update thread.
- Delay is in the unit the caller uses for simulation time; the bus never reads the machine clock.

## Limitations

- **Deferred messages are never delivered** (D1). `DispatchDueMessages`, `CurrentSimulationTime` and `PendingMessagesCount` have no caller. A game could call `World.MessageBus.DispatchDueMessages(time)` itself, but no test checks it. [ADR-0245](../decisions/0245-backfill-world-message-bus-migration.md) (status `Proposed`) states that the bus empties its queue at each world tick; the code does not. See [the migration notes](world-message-bus-migration-notes.md).
- A message to a receiver with no endpoint is dropped without a log. An immediate send returns `false`; a queued message would be removed from the queue and lost (D4).
- Endpoints are resolved only when an entity enters the world (D5).
- `SendMessage` allocates a `Message` each call, and a queued one a second object; removing the head of the queue is O(n) (D6).
- `FiniteStateMachine<T>`: the three-argument constructor and the `CurrentState` and `GlobalState` setters change state without calling `Exit` or `Enter`, so a global state set that way never gets `Enter`. `Transition` builds a log string on each call, and `Transition(null)` throws `NullReferenceException` (D8).
- `Message.NoSenderId` is `-1` while ids are `Guid`: there is no way to send a message without a sender (D7).
- `MessageType` mixes engine values (`PathReady`, `PathNotAvailable`) with values used only by the sample (`AnimationChanged`, `Hit`) and values with no use (`DefaultMessage`, `HitSomeone`).
- `Reset` runs from `World.ClearEntities`, which `World.Clear` (through its private `ClearCore`) and `World.Load(JObject)` call; no other caller exists in `CasaEngine`, `CasaEngine.Editor` or `CasaEngine.EditorServices`. It does not run when an entity is only removed.

### Code without a caller

Nothing below has a caller in the repository outside this list and its tests (`rg` over all `*.cs` files): `MessageManagerHandler`, which has no caller, calls `ScheduledMessageQueue`; `ScheduledMessageQueue` uses `MessageComparer`; `CollectionBehaviorTests` calls both. Several rows carry blocking defects in the review: those rows are not usable as they stand. This guide gives no usage for them.

| Code | Evidence | Review defects |
|---|---|---|
| `MessageManagerHandler`, `IMessageManager`, `MessageHandlerDelegate` | no caller, no test; a global singleton on the machine clock | D2 (major), D3 (blocking: first registration throws `KeyNotFoundException`) |
| `ScheduledMessageQueue`, `MessageComparer` | tests only (`CollectionBehaviorTests`); the queue is used only by `MessageManagerHandler` | none of their own; see the duplicates X1, X2 and C1 |
| `Algorithms/BehaviourTree/` | no caller, no test | D9, D10 (both blocking), D11 |
| `Algorithms/EvolutionaryComputing/` | no caller, no test | D12, D13 (both blocking), D14 |
| `Algorithms/FuzzyLogic/` | no caller, no test | D20 |
| `Algorithms/Goals/` | no caller, no test | none of their own |
| `Algorithms/NeuralNets/` | no caller, no test | D15, D16 (both blocking), D17 |
| `Algorithms/Probability/Bayesian` | no caller, no test | D19 |
| `Algorithms/ReinforcementLearning/QLearning/` | no caller, no test | D18 (blocking) |

All defects are in [the review](../audits/retrodoc-review-ai-decision.md). A sentence from it that matters here: all eight blocking defects (D3, D9, D10, D12, D13, D15, D16, D18) are in code that nothing calls.

Provenance: the fuzzy logic files carry C++ comments (for example `//FuzzyRule& operator=(const FuzzyRule&);` in `FuzzyLogic/FuzzyRule.cs`), which shows a port from C++. No file names its source.

## Performance

- The bus is not a hot-path object: `PathPlanner` sends once per finished search, not once per frame.
- Immediate sends allocate a `Message` per call (D6). Do not send per frame per entity without measuring.
- `FiniteStateMachine<T>.Update` allocates nothing by itself; `Transition` formats a string (D8).

## Common errors

- Expecting a delayed message to arrive: it never does, and the send still returns `true`.
- Sending to an entity that has no `IMessageable` endpoint or has left the world: the send returns `false`, no log.
- Using `Guid.Empty` as sender: `AiException`.
- Assuming the global state's `Enter` ran after `GlobalState = ...`: it does not.

## Links

- [World message bus migration notes](world-message-bus-migration-notes.md): endpoint resolution rules and open questions about ADR-0245.
- [Navigation engine features](navigation-engine-features.md): `PathPlanner`, the engine's own sender of bus messages.
- [World and entities](world-and-entities.md)
- [ADR-0245](../decisions/0245-backfill-world-message-bus-migration.md)
- [Review of S26](../audits/retrodoc-review-ai-decision.md)
