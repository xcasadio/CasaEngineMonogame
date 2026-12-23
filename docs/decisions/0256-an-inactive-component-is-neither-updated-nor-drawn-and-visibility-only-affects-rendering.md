# ADR-0256: An inactive component is neither updated nor drawn, and visibility only affects rendering

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposals K4 and K5, approved by the
  author on 2026-11-23; decision D5) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L11, L38).
- Renumbered from ADR-0165 on 2026-11-30 when origin/main was merged (its ADR-0165 is another decision)

## Context

- `Entity.Update` checks neither `ToBeRemoved`, `IsEnabled` nor `IsVisible`: a disabled entity's components keep updating,
  `CharacterMotionSystem` and the steering spatial index ignore enablement too, and a sound emitter keeps moving its voice
  (L38, with L29).
- Only `Entity.Draw`, `WorldLightCollector` and the editor overlay collectors inherit visibility, each by its own recursion;
  a component that registers with a renderer cannot learn that its entity became hidden through a parent (L11).
- Decision D5: "disabled" means the component is not updated, not drawn and unregistered from every system; "invisible"
  touches rendering only (as Godot does), with a notification to the components.

## Decision

- **Inactive (K4).** An inactive component (ADR-0255) is neither updated nor drawn: the engine does not call `Update` nor
  `Draw` on it (`World.Update`, `Entity.Update`, `World.Draw`, `Entity.Draw`).
- **Coroutines (K4).** The coroutines of an entity and of its components are suspended while the owner is inactive and
  resume at the re-activation. Only leaving the world stops them, as today.
- **Systems (K4).** `CharacterMotionSystem` and the steering spatial index drive only active components (the registration
  side is ADR-0257). `WorldLightCollector` reads the inherited state.
- **Message bus (K4).** Unchanged: the bus keeps delivering to an inactive entity (it is point to point and is tied to the
  existence of the entity in the world, not to its activity). This is written here on purpose.
- **Invisible (K5).** Invisibility only affects rendering: `Entity.Draw`, the lights and any component registered with a
  renderer read `IsVisibleInHierarchy`. It does not stop updates, coroutines, physics, audio or the bus.
- **Notification (K5).** `OnVisibilityChanged(bool isVisibleInHierarchy)` is sent to the active components when the
  inherited state changes. A component that becomes active reads `IsVisibleInHierarchy` in its `OnEnable`.

## Consequences

- Wired by B3 (update, draw, coroutines, lights) and B4 (visibility, notification); B1 only declares
  `OnVisibilityChanged`. Until then nothing changes.
- Behaviour changes once wired: an inactive entity is no longer updated nor drawn and its coroutines wait; a visibility
  change reaches the components. Games touched: RPGDemo, whose sword is disabled when stored (`ScriptPlayer.cs:62-63`,
  `MeleeWeapon.cs:23`, `:33`) stops being updated and drawn while stored (the plan has the executor check that it is already
  hidden today); the demos and RacingGame write no entity `IsEnabled` (search of 2026-11-23); RacingGame and a consuming project write
  `IsVisible` on roots (`RacingGameCasaEngineGame.cs:581`, `ReferenceViewCaptureValidator.cs:575`, the consuming project's gameplay scripts
  and frame synchronisation passes): drawing is unchanged because the recursion already hid the
  subtree.
- Existing tests that update or draw an entity that never entered a world, or that state the old rule, are adapted in B3
  (`AudioListenerComponentTests`, `SoundEmitterComponentSpatialTests`, `WorldExecutionPolicyOverrideTests`, GPU video tests).
- Relation to earlier records: extends ADR-0249 (a change of enabled state notifies) and ADR-0255 (definition of active and
  of the cached inherited state); supersedes none.

## Implementation notes (task B3)

Precisions the implementation made, none of which changes a rule above:

- **Where the rule is read.** `Entity.Update` and `Entity.Draw` return at once when `Entity.IsActiveInWorld` is false, so a
  disabled, not entered or leaving entity is not updated nor drawn, and neither are its components, its child entities and its
  gameplay proxy (`GameplayProxy.Update` and `Draw` go through the entity). The child loop of `Entity.Update` tests the flag
  before resolving the policies of the child, and `World.Update` adds it to its policy test, so an inactive entity is not
  counted as updated in the policy diagnostics and a pending conditional update request waits for it to be active again. Reading a boolean per
  entity is the whole cost; nothing is allocated. `World.Draw` needs no test of its own, it calls `Entity.Draw`.
  `Entity.Update` and `Entity.Draw` are public: called by hand on an entity that never entered a world, they now do nothing
  (the engine's only callers are `World.Update` and `World.Draw`). The world's own gameplay proxy is not an entity and is
  unchanged.
- **Gates kept.** The tick policy, the `IWorldSystemDrivenComponent` skip and the entity's own `IsVisible` check stay as they
  were; `IsVisible` is switched to the inherited state by B4. An invisible entity is still updated.
- **Coroutines.** `CoroutineManager.Update` skips (does not advance, does not stop) a coroutine whose owner is an
  `EntityComponent` (`!IsActiveInWorld`) or an `Entity` (`!IsActiveInWorld`); any other owner (none, the world, a director,
  any object) is never suspended. So a coroutine of an entity that is entering, leaving, asleep (B7) or disabled in the
  hierarchy waits, and a coroutine started in `InitializeWithWorld` starts to run once the entry ends. The suspended
  instructions are not evaluated, so a `WaitForSeconds` does not count down meanwhile. Leaving the world still stops them
  (ADR-0248). The debug listing reports a suspended coroutine as `Waiting`.
- **Lights.** `WorldLightCollector` reads `Entity.IsActiveInWorld` instead of `IsEnabled`: it is the inherited enabled state
  and also excludes an entity that is listed but not entered yet or already leaving (and, with B7, a world that sleeps). The
  recursion into the children stays; each child reads its own flag. `IsVisible` is still the entity's own flag with the
  recursion until B4.
- **Editor.** A disabled entity of an edit world is no longer drawn in the viewport (it was drawn before, only `IsVisible`
  hid it): this is the rule, "disabled" means not updated and not drawn.


## Implementation notes (task B4)

Precisions the implementation made, none of which changes a rule above:

- **Where it is raised.** `Entity.RefreshState` knows when the inherited visible state differs from the cached one. When the
  entity is active before and after the change (it stays active), it tells its components through the internal entry point
  `EntityComponent.NotifyVisibilityChanged` (the only place that raises `OnVisibilityChanged`, as `SetActiveInWorld` is for
  the pair), then refreshes its children. An entity that becomes active, stops being active or is not active tells nothing:
  its components read `IsVisibleInHierarchy` in `OnEnable` and have no callback while inactive. So a child added under a hidden
  parent, a child removed from one, an entity hidden while entering (`VideoSpriteComponent`) or hidden by `Destroy` (which
  disables first) raise no `OnVisibilityChanged`.
- **Order.** Parent entity first, then its children (the same order as the activation). Inside an entity: the root component
  and its scene components (parent then children), then the components of the list in order.
- **Once per change.** Each component remembers the visible state it last read (at activation) or was told about, and is told
  only when the entity's state differs from it. A handler that changes the visibility again therefore cannot make a component
  receive the same state twice or an older state after a newer one.
- **Failures.** A handler that throws propagates, as for `OnEnable` and `OnDisable` on the normal paths; the entry point takes
  `tolerateFailures` and logs instead, as `SetActiveInWorld` does for the rollback of a failed entry (no rollback path
  reaches it today: an entity that leaves is not active). The children are refreshed in a `finally`, so the cached flags of the
  subtree are right whatever a handler does; during a handler the cache of the entity and its ancestors is up to date and the
  cache of its descendants is updated just after.
- **Reading the state.** `Entity.Draw` returns when `IsActiveInWorld` is false or `IsVisibleInHierarchy` is false;
  `World.Draw` has no test of its own (it calls `Entity.Draw`). `WorldLightCollector` and the editor overlay collectors
  (`EditorLightOverlayCollector`, `EditorParticleOverlayCollector`) read the inherited flags and keep their recursion into the
  children. The overlay collectors read `IsEnabledInHierarchy` and `IsVisibleInHierarchy`, not `IsActiveInWorld`, so an edit
  world entity that is listed but not entered (or, with B7, asleep) is still shown. Drawing is unchanged for every caller that
  reaches an entity from a world root: the recursion already hid the subtree of a hidden entity; only a direct `Entity.Draw`
  on a child of a hidden parent changes (it is now skipped).
- **Writers of `IsVisible`.** Cutscene actions, `VideoSpriteComponent`, `Entity.Load`, `ReActivate`, `Destroy` and
  `EntityActivationFlags` keep writing the entity's own flag; the setter updates the cache and tells the active components.
  `ReActivate` enables first, so a component enabled by it reads the old (hidden) state in `OnEnable` and is then told the
  show once. The editor's `AddEntity` gives the entity back as visible after the entry, so a component that hid its entity
  while entering is told the show right after `OnEnable` on that path (the game's entry paths keep the hidden state).

## Note (task B8, 2026-11-23)

Superseded intermediate sentences: the light collector reads both inherited states (`IsActiveInWorld` and `IsVisibleInHierarchy`) since B4, and a sleeping world counts as inactive since B7.
