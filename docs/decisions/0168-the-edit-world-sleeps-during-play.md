# ADR-0168: The edit world sleeps during play

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K8, approved by the author on
  2026-11-23; decision D6, task B7) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L45, L17).

## Context

Play in the editor keeps the edit world fully alive during the game (L45): its physics bodies, bus endpoints and audio
listener stay registered (two listeners registered at once during play), and stopping the play drops a world a script switched
to without `Clear` (L17). The editor does not dispose the game it hosts (`GameEditor.cs:535-589`, noted in ADR-0162), so
closing the editor clears no world and sends no `OnEndPlay`. The editor sees the engine's `internal` members through
`InternalsVisibleTo` only for `CasaEngine.EditorServices` and the tests, not for `CasaEngine.Editor`. At the close of the
editor outside a play, the play controller has no world to give (it is created on demand, `GameEditor.cs:1316-1321`, and
sets its worlds back to `null` at every stop, `EditorPlaySessionController.cs:81-82`).

## Decision

- **A sleeping state of the world (K8).** An internal "asleep" state of `World`, part of the definition of active
  (ADR-0164: an entity is active only if its world is not asleep). It is reached by the editor through a service of
  `CasaEngine.EditorServices`, next to `EditorWorldPlaySnapshot`: `EditorWorldSleepService.Sleep(World)` and
  `EditorWorldSleepService.Wake(World)`.
- **Sleep and wake.** Putting a world to sleep moves its active components to inactive by the transition of ADR-0164
  (`OnDisable`, children first, no `Detach`, no change of any flag). Waking re-evaluates every component by ADR-0164: an
  entity that was disabled during the sleep gets nothing. Clearing a sleeping world detaches without a second `OnDisable`.
- **The play controller.** `EditorPlaySessionController` puts the edit world to sleep when the play starts and wakes it when
  play ends.
- **Closing the editor.** The sequence "clear the play world if it runs by `World.Clear()`, then the edit world" is the
  method `EditorWorldSleepService.CloseWorlds(World editWorld, World playWorld)`, which needs no GPU and writes one trace
  line per cleared world (the name of the world). Which worlds to clear is an internal method testable without a GPU,
  `EditorPlaySessionController.GetWorldsToClose(GameManager gameManager)` (static if the controller was never created):
  during the play, the edit world held by the controller and the play world; outside a play or without a controller,
  `GameManager.CurrentWorld` as the edit world and no play world. `GameEditor.Dispose` calls that choice, then
  `CloseWorlds`, before it releases its panels.

## Consequences

- Wired by B7; B1 records the contract. Until then nothing changes.
- Behaviour changes once wired: during the play, the listener, the voices and the registrations of the edit world are
  withdrawn and come back at the end of play; closing the editor detaches the components of its worlds and sends the end
  of the world proxy. Games touched: none (editor only).
- This completes what task A8 left to B7 (the editor's close; ADR-0162 only clears the world of a game that closes).
- Limits: the service reaches the engine's internal state; `CasaEngine.Editor` itself reaches only what it sees (the build of
  the editor solution proves it).
- Relation to earlier records: extends ADR-0162 and the editor records ADR-0161; the definition of active is ADR-0164.
  Supersedes none.
