# ADR-0258: Play begins and ends once per entity, the world's end always runs

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K7, approved by the author on
  2026-11-23; decisions D6 and D7, task B6) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L21, L27).
- Renumbered from ADR-0167 on 2026-11-30 when origin/main was merged (its ADR-0167 is another decision)

## Context

`GameplayProxy.OnBeginPlay` and `OnEndPlay` are not paired (L21):

- Begin runs only from `World.BeginPlay`, for the world's proxy and the root entities listed at that moment, and only when
  the execution policy has `RunBeginPlay`. End runs only from `World.Clear`, for every listed root, unconditionally.
- So an entity added after the start of the game, a child entity or an entity of an editor preview (`RunBeginPlay` false)
  gets `OnEndPlay` without `OnBeginPlay` or neither; a removed or destroyed entity gets no `OnEndPlay`. A second `Clear` of
  a world sends the world proxy's `OnEndPlay` again (noted in ADR-0253).
- A consuming project's world proxy releases in `OnEndPlay` what it took outside `OnBeginPlay`, so the end of a world that never began
  must still run (decision D7).

## Decision

- **Begin.** The proxy of an entity receives `OnBeginPlay` when the entity becomes active (ADR-0255) in a world whose game
  has begun (`World.BeginPlay` ran with `RunBeginPlay`): an entity present at the start, an entity added during the game, a
  child entity, and an entity that was disabled at the start, at its first activation. It comes after the `OnEnable` of the
  entity's components.
- **End.** The proxy receives `OnEndPlay` once, only after an `OnBeginPlay`. The state "begun" is held by the entity and is
  lowered when `OnEndPlay` is sent: an entity re-activated (`ReActivate`, undo in the editor) in a world whose game has begun
  receives `OnBeginPlay` again at its activation. A disable is not an end of play.
- **`Destroy` starts the end of play.** `OnEndPlay` is sent in `Destroy`, before the cascade of `OnDisable` that `Destroy`
  starts; the removal that follows (`World.Update`, `RemoveDestroyedChildEntities`) does not send it a second time. Every
  exit that destroys (`RemoveEntity`, `Destroy` of a child, `RemoveEntityImmediate`, the editor's `LeaveWorld`,
  `ClearEntities` and `Clear`) goes through it.
- **Exit without destruction.** An entity that leaves without being destroyed (removal of a child by `RemoveChild`, rollback
  of a failed entry) receives `OnEndPlay` at its exit, before the `OnDisable` of its components that are still active. An
  entity that is already inactive when it leaves receives it at its exit, after the `OnDisable` it already got.
- **The world's end always runs (D7).** The world's proxy receives `OnEndPlay` at the first `Clear` after its creation, even
  without a begin, before the ends of the entities. The "end sent" mark is carried by the proxy, which `LoadContent`
  recreates, so a second `Clear` does not call it again and a reloaded world sends it once more with its new proxy.

## Consequences

- Wired by B6; B1 only records the contract. Until then nothing changes.
- Behaviour changes once wired: an entity added during the game, or a child, receives `OnBeginPlay`; an entity disabled at
  the start receives it at its first activation; an entity that exits receives `OnEndPlay`; an entity that never began (an
  editor preview, an entry after a `Clear`) no longer receives `OnEndPlay`; the world's proxy gets its end once per proxy.
  Games touched: RPGDemo (`ScriptEnemySpawner` spawns enemies whose `OnBeginPlay` is empty; the sword's proxy, a child, now
  gets both calls, empty, the begin at its first exit from storage; `ScriptWorld` and `ScriptTitleScreenWorld`: end once,
  unchanged), the consuming project (`WorldProxy.OnEndPlay` still called at the clear; its `EntityScriptProxy` are empty; flagged),
  RacingGame (no proxy).
- Expected logs: `RemoveEntity` then `World.Update`: `OnEndPlay`, `OnDisable`, then at the removal `Detach`; `Destroy` of a
  child then `World.Update`: the same; `Clear`: the world proxy's `OnEndPlay`, then by entity `OnEndPlay`, `OnDisable`,
  `Detach`; `Destroy` then `ReActivate` before the removal: `OnEndPlay`, `OnDisable`, then `OnEnable`, `OnBeginPlay`.
- Relation to earlier records: extends ADR-0253 (the second `OnEndPlay` of the world proxy on a double `Clear`, noted there)
  and ADR-0248 (exits); the order with `OnDisable` follows ADR-0255. Supersedes none.

## Implementation notes (task B6)

Precisions the implementation made, none of which changes a rule above:

- **State.** `Entity.HasBegunPlay` (internal) is raised when `OnBeginPlay` is about to be sent and lowered when `OnEndPlay` is
  sent; it is held whether or not the entity has a proxy, and a clone starts without it. `World.HasBegunPlay` (internal) is
  raised by `World.BeginPlay` when the policy has `RunBeginPlay`, after the gameplay mode asset has started, and lowered by
  `Clear`; a world that never began (an editor preview) never raises it, so none of its entities begins or ends.
- **Where the begin is raised.** In `Entity.RefreshState`, at the activation transition, after the `OnEnable` of the
  components and before the children are refreshed (so parent first). `World.BeginPlay` covers the entities that are already
  active: for each root, `Entity.BeginPlayActiveTree` begins the active entities of the tree, parent first, and leaves an
  inactive entity and its children out (they begin at their first activation). An entity that begins during the loop
  (`OnBeginPlay` of a script that adds a child, or a queued entity) is not begun twice: the state is checked first.
- **Where the end is raised.** `Entity.EndPlayTree` sends it to the begun entities of a tree, children before their parent
  and the last child first (the order of the `OnDisable` cascade). `Entity.Destroy` calls it before disabling, and
  `Entity.BeginLeaving` calls it before the phase becomes `leaving`, so every path out of a world goes through one of the two
  (`RemoveEntity`, a child's `Destroy`, `RemoveEntityImmediate`, the editor's `LeaveWorld`, `ClearEntities`, `RemoveChild`,
  the rollback of a failed entry). The second one finds the state lowered and sends nothing. A disabled entity that is
  removed gets its end at `Destroy` or at its exit, after the `OnDisable` it already received.
- **`Clear` ends early.** `World.Clear` sends the end of the entities itself, right after the world proxy's and before the
  game mode, the runtime systems, the voices and the tile surfaces are torn down (as the former loop did), so a script can
  still use them in `OnEndPlay`; the `Destroy` that `ClearEntities` runs later finds the state lowered. With several entities
  the ends therefore come first, in list order, then each entity's `OnDisable` and `Detach`; per entity, the end still comes
  before its own `OnDisable`.
- **The world proxy.** `GameplayProxy.EndPlaySent` (internal) is the mark. `Clear` sets it before the call, so a proxy whose
  end throws is not called again; `World.BeginPlay` lowers it, so a proxy that is begun again after a `Clear` can be ended
  again. `LoadContent` creates a new proxy, hence a fresh mark. The world proxy's `OnBeginPlay` stays at `World.BeginPlay`.
- **Exceptions.** An exit never fails because of `OnEndPlay` (same rule as `OnDisable`, ADR-0257): the exception is logged
  and the exit goes on; that includes the world proxy's end in `Clear`, which used to abort the clear. A begin is not an
  exit: `OnBeginPlay` goes up to whoever activated the entity, as `OnEnable` does. A failed entry is rolled back (ADR-0251)
  and, since the state was raised before the call, the rollback ends the play it started. A toggle of `IsEnabled` or a
  `ReActivate` throws after the children are refreshed, the entity staying begun. `World.BeginPlay` tries every entity, then
  throws the first exception and does not start the startup cutscene.
- **Games.** RPGDemo: `ScriptPlayer.OnBeginPlay` still runs once (the player is active at the begin); the sword it adds as a
  child is active when `AddChild` returns, so its proxy gets `OnBeginPlay` there, before the script disables the sword, not at
  a later first exit from storage as the consequences above guessed; `ScriptEnemySpawner` enemies get their empty
  `OnBeginPlay`. The consuming project, RacingGame, the demos, `ScriptArcBallCamera` and `PictureOffsetKeys`: unchanged (empty bodies, or no
  proxy). `ScriptEnemySpawner.Clone` returns a `ScriptWorld` (existing, not touched).
- **Tests.** `CasaEngine.Tests/Application/PlayBeginEndPairingTests.cs` (35 tests): the journals of every path listed in the
  task, the exception rules. Counter-checks by mutation, each turning tests red: no end in `Destroy`, no end in
  `BeginLeaving`, no begin at the activation, no world proxy mark, the state not lowered at the end, no reset of the world's
  state at `Clear`, no world gate on the begin, the old begin loop of `World.BeginPlay`.
