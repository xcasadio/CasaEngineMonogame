# ADR-0184: The edit world sleeps during play

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K8, approved by the author on
  2026-11-23; decision D6, task B7) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L45, L17).
- Renumbered from ADR-0168 on 2026-11-30 when origin/main was merged (its ADR-0168 is another decision)

## Context

Play in the editor keeps the edit world fully alive during the game (L45): its physics bodies, bus endpoints and audio
listener stay registered (two listeners registered at once during play), and stopping the play drops a world a script switched
to without `Clear` (L17). The editor does not dispose the game it hosts (`GameEditor.cs:535-589`, noted in ADR-0178), so
closing the editor clears no world and sends no `OnEndPlay`. The editor sees the engine's `internal` members through
`InternalsVisibleTo` only for `CasaEngine.EditorServices` and the tests, not for `CasaEngine.Editor`. At the close of the
editor outside a play, the play controller has no world to give (it is created on demand, `GameEditor.cs:1316-1321`, and
sets its worlds back to `null` at every stop, `EditorPlaySessionController.cs:81-82`).

## Decision

- **A sleeping state of the world (K8).** An internal "asleep" state of `World`, part of the definition of active
  (ADR-0180: an entity is active only if its world is not asleep). It is reached by the editor through a service of
  `CasaEngine.EditorServices`, next to `EditorWorldPlaySnapshot`: `EditorWorldSleepService.Sleep(World)` and
  `EditorWorldSleepService.Wake(World)`.
- **Sleep and wake.** Putting a world to sleep moves its active components to inactive by the transition of ADR-0180
  (`OnDisable`, children first, no `Detach`, no change of any flag). Waking re-evaluates every component by ADR-0180: an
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
- This completes what task A8 left to B7 (the editor's close; ADR-0178 only clears the world of a game that closes).
- Limits: the service reaches the engine's internal state; `CasaEngine.Editor` itself reaches only what it sees (the build of
  the editor solution proves it).
- Relation to earlier records: extends ADR-0178 and the editor records ADR-0177; the definition of active is ADR-0180.
  Supersedes none.

## Implementation notes (task B7, 2026-11-23)

- **The state.** `World.IsAsleep` (internal, set only by `World.Sleep()` and `World.Wake()`). `Entity.ShouldBeActive()` reads
  it (`WorldPhase == Entered && IsEnabledInHierarchy && World is not { IsAsleep: true }`), so sleeping is one more input of
  the state machine of ADR-0180 and no new code path raises a callback. `Sleep` sets the flag, then calls `RefreshState` on
  every root entity of the world in list order (children first inside each tree); `Wake` clears it, then does the same
  (parent first). Entities still in the queue are not visited: they are inactive, and their entry evaluates them. Both
  tolerate failures: a callback that throws is logged and the others are called, so waking never leaves the edit world half
  active. Both are idempotent.
- **What it is not.** No `Detach`, no change of `IsEnabled` / `IsVisible` / `ToBeRemoved`, no `OnEndPlay` (`HasBegunPlay`
  stays, so waking sends no second `OnBeginPlay`), the phase stays `Entered`. Entities and components added, removed or
  enabled while the world sleeps follow ADR-0180: an entry completes but the entity stays inactive until the wake, an exit
  sends no second `OnDisable` (the entity is already inactive), a component added to an inactive entity gets `OnEnable` at
  the wake. Clearing a sleeping world detaches without a second `OnDisable`; the world proxy end runs once (ADR-0183).
- **Consumers.** `Entity.Update` / `Draw`, `World.Update`, the coroutine manager and `WorldLightCollector` already read
  `IsActiveInWorld`, so a sleeping world is not updated, drawn, lit nor does it advance coroutines. `World.SuspendsViewRebinding`
  is `IsBeingCleared || IsAsleep` (ADR-0185): the cameras disabled by the sleep move no view. The audio listener unregisters
  in `OnDisable`, so only the play world's listener stays during play. Physics bodies leave their world in `OnDisable`
  (ADR-0182); the edit world is not stepped during play, and the editor view follows the current world.
- **The service.** `CasaEngine.EditorServices/PlayMode/EditorWorldSleepService.cs` (public, static): `Sleep(World)`,
  `Wake(World)`, `CloseWorlds(World editWorld, World playWorld)`. `CloseWorlds` clears the play world first, then the edit
  world (once if it is the same), skips a null, logs and goes on when a world fails to clear. It writes one `Info` line per
  cleared world through `Logs`: `CloseWorlds: cleared the play world '<name>'.` or `CloseWorlds: cleared the edit world
  '<name>'.` (`EditorWorldSleepService.ClosedWorldTracePrefix` is the common start). The editor registers an in-memory logger
  (the Logs panel and the remote log reader) and a debug logger; it has no log file.
- **The editor.** `EditorPlaySessionController.StartSession` sleeps the edit world once the play copy exists and before the
  play world replaces it; `StopSession` wakes it in its `finally`, after the play world is cleared and the policy is back to
  the preview one, then restores it as the current world (restoring runs even if waking throws).
  `EditorPlaySessionController.GetWorldsToClose` (static, with the controller or `null`, and an instance overload) returns
  the held edit world and the play world during a play, and `GameManager.CurrentWorld` and no play world otherwise or with no
  controller. `GameEditor.Dispose` calls it, then `CloseWorlds`, then `ReleaseWorlds` on the controller (so a later stop
  finds nothing to wake or restore), right after the editor stops listening to the asset and project events and before it
  releases the UI asset provider and its panels.
- **Tests.** `CasaEngine.Tests/EditorServices/EditorWorldSleepServiceTests.cs` (21), `CasaEngine.Tests/Editor/EditorPlaySessionControllerTests.cs`
  (9), two in `ViewCameraRebindingTests` (the sleep hook; one test that stood for "B7 not yet" rewritten). Counter-checks by
  mutation, each turning tests red: the sleeping state ignored by the activity rule (17), `SuspendsViewRebinding` without the
  sleep (2), no sleep in the controller (2), no wake in the controller (1), a `GetWorldsToClose` that always answers the
  current world (2), edit world cleared before the play world (2), no refresh at the wake (10).
