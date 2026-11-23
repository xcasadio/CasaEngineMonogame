# ADR-0167: Play begins and ends once per entity, the world's end always runs

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K7, approved by the author on
  2026-11-23; decisions D6 and D7, task B6) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L21, L27).

## Context

`GameplayProxy.OnBeginPlay` and `OnEndPlay` are not paired (L21):

- Begin runs only from `World.BeginPlay`, for the world's proxy and the root entities listed at that moment, and only when
  the execution policy has `RunBeginPlay`. End runs only from `World.Clear`, for every listed root, unconditionally.
- So an entity added after the start of the game, a child entity or an entity of an editor preview (`RunBeginPlay` false)
  gets `OnEndPlay` without `OnBeginPlay` or neither; a removed or destroyed entity gets no `OnEndPlay`. A second `Clear` of
  a world sends the world proxy's `OnEndPlay` again (noted in ADR-0162).
- Alundra's world proxy releases in `OnEndPlay` what it took outside `OnBeginPlay`, so the end of a world that never began
  must still run (decision D7).

## Decision

- **Begin.** The proxy of an entity receives `OnBeginPlay` when the entity becomes active (ADR-0164) in a world whose game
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
  unchanged), Alundra (`WorldProxy.OnEndPlay` still called at the clear; its `EntityScriptProxy` are empty; flagged),
  RacingGame (no proxy).
- Expected logs: `RemoveEntity` then `World.Update`: `OnEndPlay`, `OnDisable`, then at the removal `Detach`; `Destroy` of a
  child then `World.Update`: the same; `Clear`: the world proxy's `OnEndPlay`, then by entity `OnEndPlay`, `OnDisable`,
  `Detach`; `Destroy` then `ReActivate` before the removal: `OnEndPlay`, `OnDisable`, then `OnEnable`, `OnBeginPlay`.
- Relation to earlier records: extends ADR-0162 (the second `OnEndPlay` of the world proxy on a double `Clear`, noted there)
  and ADR-0157 (exits); the order with `OnDisable` follows ADR-0164. Supersedes none.
