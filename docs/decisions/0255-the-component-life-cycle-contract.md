# ADR-0255: The component life cycle contract

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposals K1, K2 and K3,
  approved by the author on 2026-11-23; decisions D3 and D5) and the audit `ai-agent/audits/analysis-component-lifecycle.md`
  (L9, L10, L11, L24, L27, L37, L38).
- Renumbered from ADR-0164 on 2026-11-30 when origin/main was merged (its ADR-0164 is another decision)

## Context

The audit found a set of callbacks (`Attach`, `Initialize`, `InitializeWithWorld`, `OnEnabledValueChange`, `Detach`) but no
contract:

- Only scene components receive `OnEnabledValueChange`; a component that is not a scene component is never told that its
  entity is disabled (L9).
- A parent disable is not inherited: the child keeps `IsEnabled == true`, and components that react read their own entity,
  so a child's physics or sprite collisions are re-created when the parent is disabled (L10).
- `IsVisible` has no notification and no hierarchy query (L11).
- A component that wants to register with a system (renderer, audio, physics) in its own callbacks has no pair it can rely
  on: "entered" is not a state the engine keeps, and each path in and out of a world does something different (the first
  tranche of this chantier, ADR-0248 to ADR-0254, made every path detach, made entry once-only and made failed entry
  leave nothing behind, without defining the states).
- Teardown is parent first (L27); `Entity.World` is never cleared, so a component added to an entity that left its
  world is still initialized with the old world (L24).

Decisions D3 (components register in their own callbacks) and D5 (a disabled entity or a disabled parent makes its
components inactive) of the plan fix the intent; this record fixes the names, the definition of "active", the phases of an
entity, the order of the calls and the cached inherited state.

## Decision

- **Names (K1).** `EntityComponent` gains `protected virtual void OnEnable()`, `protected virtual void OnDisable()`,
  `protected virtual void OnVisibilityChanged(bool isVisibleInHierarchy)` and `public bool IsActiveInWorld { get; }`
  (read-only for games, held by the engine). `Entity` gains `public bool IsEnabledInHierarchy { get; }`,
  `public bool IsVisibleInHierarchy { get; }` and `public bool IsActiveInWorld { get; }`. A search of the engine, the editor,
  `Projects/`, the demos and the consuming projects found none of these names; `IsActive` was rejected because
  `AudioListenerComponent` already has a private method `IsActive()`. The members are additions only.
- **Active (K2).** An entity is *active in the world* when it has finished entering a world (list, immediate entry of the
  editor, entry as a child), has not left it, that world is not asleep (ADR-0259) and `IsEnabledInHierarchy` is true. A
  component is active when it is attached (`Owner != null`) to an active entity. The engine holds these states; a component
  never sets them.
- **Phases of an entity (K2).** *outside a world*, then *entering* (from the moment `World` is set, at the start of the
  `InitializeWithWorld` cascade, until the end of the entry path), then *entered*, then *leaving*. In *entering* and
  *entered*, `EnterAttachedComponent` initializes with the world a component that gets attached (also during the cascade:
  `RaceTrackGeneratorComponent` and `StaticModelComponent` add components in their `InitializeWithWorld`); in *leaving* and
  *outside a world* it does nothing. This **replaces the `World != null` test** that ADR-0250 wrote for
  `EnterAttachedComponent` ("only when the entity is also in a world"), and closes point O4 of the plan (`Entity.World` is
  never set back to `null`). Nothing else of ADR-0250 changes: it is extended, not superseded.
- **When `OnEnable` is raised (K2).** At the end of the entry, by one pass from the parent to the children. A component
  attached afterwards to an active entity gets `OnEnable` right after its `InitializeWithWorld`.
- **Orders (K2).** Entry and re-activation: parent, then children. Leaving, disabling and putting a world to sleep:
  children, then parent (L27). `OnDisable` comes before `Detach`; `OnEnable` after `InitializeWithWorld`. Activity strictly
  alternates `OnEnable` and `OnDisable`, once each per transition, on every path, the editor included.
- **Cached inherited state (K3).** `IsEnabledInHierarchy` is `IsEnabled` of the entity and of all its parents;
  `IsVisibleInHierarchy` is `IsVisible` of the entity and of all its parents. Both are held in the entity and recalculated
  for the subtree on every change: the `IsEnabled` setter, the `IsVisible` setter (which becomes a real setter, source
  compatible), `AddChild`, `RemoveChild`, `UndoAddChild` and the copy. On `AddChild` and `RemoveChild` inside a world the
  recalculation and the callbacks follow the phase of the entity: a child that leaves gets `OnDisable` from its exit, not
  from the change of parent (no stray pair). A change that does not change the inherited state notifies nothing. Per-frame
  paths read a boolean.

## Consequences

- **B1 declared the API; B2 wires the state and the pair.** The engine maintains the phase, the two inherited flags and
  the activity, and raises `OnEnable` and `OnDisable` on every path (see "Implementation notes"). The rest of the wiring is
  B3 (update and draw, ADR-0256), B4 (`OnVisibilityChanged`), B5 (registrations, ADR-0257), B6 (begin and end of play,
  ADR-0258), B7 (sleep, ADR-0259). Until B4 a component never receives `OnVisibilityChanged`; until B5 no component of the
  engine overrides `OnEnable` or `OnDisable`.
- Behaviour changes once wired (B2): the disable cascade leaves children first; a component attached to an entity that has
  left its world is no longer initialized with the old world; non-scene components receive the activity callbacks.
  Games touched: none (the plan's search of one consuming project, RPGDemo, the demos and `Projects/`; another consuming project compiles against its own
  copy of the engine, flagged in tranche 3).
- Entities and components keep working as before for a game that overrides nothing; `OnEnabledValueChange` stays and keeps
  its behaviour until B5 (ADR-0257).
- The editor is covered by the same rule: a deleted and restored entity gets the paired callbacks (ADR-0252 already enters
  before restoring the flags).
- Limits: a world dropped without `Clear` stays registered, as decided in D6 (ADR-0253, "the caller owns the world"); an
  entity that has been initialized with a world but never entered through a path of the engine never becomes active.
- Related records: extends ADR-0248 (every exit detaches), ADR-0249 (`IsEnabled` notifies only a change), ADR-0250
  (re-entry and once-only entry; only its `World != null` entry rule is replaced), ADR-0251 (failed entry), ADR-0252 (editor
  entry order), ADR-0253 and ADR-0254 (unchanged).

## Implementation notes (task B2)

Precisions the implementation made, none of which changes a rule above:

- **Order is the exact reverse.** Activation visits an entity's root component and its scene children, then the components
  of its list, then its child entities, each in order; deactivation visits the child entities, then the list components,
  then the root and its scene children, all in reverse order. "Children first" therefore also means the last added first.
- **One state machine.** The phase (`outside`, `entering`, `entered`, `leaving`), the two inherited flags and
  `IsActiveInWorld` are recomputed by `Entity.RefreshState` from the entity's own flags, its parent and its phase; only a
  change visits the subtree. The entry paths of the world end with `Entity.CompleteEntry` (after `EntityAdded`), and every
  path out of a world begins with `Entity.BeginLeaving`. The phase stays `leaving` after the exit until the entity enters
  again; `Entity.World` is still not set back to `null`.
- **`OnEnable` and `OnDisable` have one entry point.** `EntityComponent.SetActiveInWorld` flips `IsActiveInWorld` before it
  calls the callback, so the component reads the state it is told about, and the flag is the memory of the last callback:
  the two strictly alternate. An activation is refused unless the owner is active. A callback that throws counts as
  received (its pair is sent on the way out); the rollback of a failed entry (ADR-0251) logs the callbacks that throw
  instead of letting them hide the first exception.
- **`Destroy` disables at once.** `OnDisable` goes out inside `Destroy` (children first); `RemoveEntityImmediate` and
  `ClearEntities` now call `Destroy` before anything else, so the exit gives `OnDisable` while the world still holds the
  entity. `ReActivate` before the removal raises `OnEnable` again.
- **A component attached while the entity is entering is entered once.** The cascade of `InitializeWithWorld` can reach a
  component that an earlier callback attached, which `EnterAttachedComponent` has already entered. Each component is marked
  with the entry (`Entity.EntryToken`) and the cascade skips the marked ones, only while the entity is entering: a game that
  calls `InitializeWithWorld` again on a live component or entity (a consuming project) is not affected.
- **`AddChild` and `RemoveChild`.** The inherited flags follow the new parent before `ChildAdded`; on `RemoveChild` they follow
  the loss of the parent after `ChildRemoved`, once the child's exit has begun, which is what prevents a stray pair under a
  disabled parent.
- **Generated sub-components of a `StaticModelComponent`**, which are attached without entry and entered by hand, are
  activated at once only when their parent is already active; otherwise the activation of the parent or the end-of-entry
  pass raises `OnEnable`, the parent first.
- `AttachDetachedComponents` runs before `Initialize` on the three entry paths (closes the corresponding remark of point O4).

## Note (task B8, 2026-11-23)

The sentences of this record that describe intermediate states of the plan are superseded by the later tasks, whose implementation notes are in ADR-0256 to ADR-0260: components receive `OnVisibilityChanged` since B4; the engine components override `OnEnable` and `OnDisable` since B5; `OnEnabledValueChange` is `[Obsolete]` since B5 (group G4) and still called for game overrides. The contract is implemented; the status stays `Proposed` until the author accepts it.
