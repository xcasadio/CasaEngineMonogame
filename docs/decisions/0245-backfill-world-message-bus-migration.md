# ADR-0245: World-scoped message bus migration, decisions of the plan (backfill)

- **Status**: Accepted (temporary legacy router superseded in part by ADR-0465: the legacy message code is deleted)
- **Date**: 2026-11-30 (backfill; plan dated 2026-03-23, the only date written in the plan, state observed that day)
- **Source**: `docs/tasks/archive/world-message-bus-migration-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/world-message-bus-migration-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan replaced `MessageManagerRouter` (global singleton, system clock) by a `WorldMessageBus` scoped to the world and driven by simulation time, and ported `WestWorldWithMessaging` onto it. All nine tasks (MSG-001 to MSG-009) are done: world-scoped bus under `CasaEngine/Framework/AI/Messaging/`, deferred queue driven by simulation time with a stable order, entity endpoints addressed by `Guid`, `MessageManagerRouter` reduced to a legacy or obsolete adapter, `WestWorldWithMessaging` ported into `CasaEngine.AISamples`. The summary does not state a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Goal: take `MessageManagerRouter` (global static singleton, `DateTime.Now.Ticks`, incomplete immediate routing and effective dispatch, ill-suited to a multi-instance world and to a deterministic simulation) out of the entry point of the shared AI messaging, in favor of a `WorldMessageBus` scoped to the world, driver of the simulation time, usable to migrate `WestWorldWithMessaging` into `CasaEngine.AISamples`.
- **E3**: Target architecture 1: a `WorldMessageBus` owned by the world or by a runtime service attached to the world; it registers the endpoints of the world, accepts immediate and deferred messages, orders the dispatches according to the simulation time, empties the queue at each world tick, never depends on `DateTime.Now`.
- **E4**: Target architecture 2: the entities or their components expose reception, through the existing `IMessageable` or through a `MessageInboxComponent`/`FSMComponent` that delegates to the FSM.
- **E5**: Target architecture 3: `MessageManagerRouter` is no longer the recommended entry point; the target gameplay depends on `WorldMessageBus` (or an equivalent world-scoped abstraction), not on a shared static singleton.
- **E6**: Target architecture 4: the bus is driven by an explicit simulation time (`currentSimulationTime` or tick/second counter of the runner), not by the machine clock.
- **E8**: MSG-002: runtime contract of one bus per world (`WorldMessageBus` or `IWorldMessageBus`), runtime message model driven by the simulation time, modern API separate from the legacy router, without `DateTime.Now`.
- **E9**: MSG-003: queue of immediate and deferred messages ordered on an explicit simulation time, stable dispatch order, bus tickable from a world loop or a deterministic sample loop.
- **E10**: MSG-004: the world resolves `EntityId` to an endpoint; an entity of the world receives a message addressed by its `Guid`; reception path to `IMessageable` or `FSMComponent`; no legacy global `EntityManager`.
- **E11**: MSG-005: reception is wired on `FSMComponent` or a dedicated inbox component; the `HandleMessage` logic stays on the states side; the states do not read a global queue; transport / AI logic separation.
- **E12**: MSG-006: `MessageManagerRouter` reduced to a legacy adapter (removal of its `NotImplementedException` if a transitional adapter is needed) or marked obsolete with redirection of the remaining calls; no more recommendation to use it in new code; the symbol may remain temporarily for compatibility.

## Consequences

- The message bus is scoped to a world and driven by an explicit simulation time, never by `DateTime.Now`; new gameplay code depends on `WorldMessageBus` and not on the static `MessageManagerRouter`.
- `MessageManagerRouter` may remain temporarily as a legacy adapter or obsolete symbol for compatibility.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/world-message-bus-migration-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E11, reception.** There is no `FSMComponent` and no inbox component. `WorldMessageBus` delivers to an `IMessageable`: the entity, one of its components or its `GameplayProxy`; the game wires its own state machine.
