# ADR-0465: Remove the AI code nobody calls

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-remove-unused-ai-code/`, approved by the author on 2026-12-25

## Context

`CasaEngine/Framework/AI/` held two generations of code. The older one (graphs, graph search, first steering behaviours, decision and learning algorithms, global message router) had no caller in the engine, the editor, the demos, the sample projects or the tests, and no data file named one of its types. The known consumer projects were read, all branches included, without finding a use. Reviews had found seventeen blocking or major defects in it, some of which fail on the first call. A project unknown to the author could use it: this cannot be checked.

## Decision

- The older code is deleted: 105 files, all under `CasaEngine/Framework/AI/`. It is not repaired and it gets no `[Obsolete]` step.
- These namespaces are removed, all under `CasaEngine.Framework.AI`:
  - `Algorithms.BehaviourTree`, `Algorithms.EvolutionaryComputing` and its `Crossover`, `Mutation`, `Replacement`, `Scaling` and `Selection` namespaces;
  - `Algorithms.FuzzyLogic`, `Algorithms.Goals`, `Algorithms.NeuralNets.FeedForward`, `Algorithms.NeuralNets.HopField`, `Algorithms.Probability`, `Algorithms.ReinforcementLearning.QLearning`;
  - `Graphs`, `Pathfinding`, `Navigation.SteeringsBehaviors`.
- These types of kept namespaces are removed too: `Messaging.IMessageManager`, `Messaging.MessageHandlerDelegate`, `Messaging.MessageManagerHandler`, `Navigation.MovingObject`, `Navigation.NavigationEdge`.
- `WorldRayCast` and `NearBodyWorldRayCast` are removed from `IPhysicsWorld`, `PhysicsWorld` and `BepuPhysicsEngine`. They were never implemented (they threw `NotImplementedException`) and their only caller was `MovingObject`. No call was found in the engine, the editor, the demos, the tests, the tooling or the known consumer projects, all branches included. The author decided this on 2026-12-25, after the rest of the record.
- Kept, because they are used: `StateMachines`, `Message`, `MessageType` (values unchanged), `IMessageable`, `WorldMessageBus`, `IWorldMessageBus`, `AiException`, the navigation grid, `GridPathfinder2D`, the navigation agent and driver, the steering components.
- Kept, without a caller and without a blocking defect: the fourteen `*SteeringBehaviorRuntime` classes, `NavigationDebugDraw3D`, `ScheduledMessageQueue`, `MessageComparer`.

This supersedes the clause of [ADR-0023](0023-navigation-v1-on-tilemap-grids.md) that left `PathPlanner<T>` to be repaired and `AStarSearch` usable as a building block, and it ends the tolerance of [ADR-0245](0245-backfill-world-message-bus-migration.md) for a temporary legacy router.

## Consequences

- **Breaking change of the public API.** A project that uses one of these types or ray casts, or that implements `IPhysicsWorld` with explicit implementations of them, no longer compiles. No user is known.
- The engine offers no behaviour tree, fuzzy logic, goals, neural network, evolutionary algorithm, reinforcement learning or search on a general graph. A new one is a new chantier.
- `ElementFactory` finds a type by its simple name, so the name `Edge` is no longer taken (`Node` is still the name of another type of the editor).
- A ray test is a `ShapeSweep` with a small shape.
- No asset format changes.
- The code stays in the history. Commit `56f758009` is the last state of `main` that holds it:

```sh
git show 56f758009:CasaEngine/Framework/AI/Pathfinding/AStarSearch.cs
git checkout 56f758009 -- CasaEngine/Framework/AI/Algorithms
```
