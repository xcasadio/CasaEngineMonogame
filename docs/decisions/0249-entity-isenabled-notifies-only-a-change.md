# ADR-0249: Entity.IsEnabled notifies only a change

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A2) and the audit
  `ai-agent/audits/analysis-component-lifecycle.md` (L37, with L5).
- Renumbered from ADR-0158 on 2026-11-30 when origin/main was merged (its ADR-0158 is another decision)

## Context

The `IsEnabled` setter of `Entity` stored the value and always called `OnEnabledValueChange`, which tells the root
component, the components of the list and the child entities. Verified in the code at `9ab107ee3`:

- A component that builds or releases a resource in `OnEnabledValueChange` (`PhysicsBaseComponent` creates its bodies
  when the entity is enabled, `StaticSpriteComponent` its collisions, `AnimatedSpriteComponent` its bodies) did it again
  for a value it already had. `PhysicsBaseComponent` appended a second set of bodies (L5).
- The editor's reparent (`EditorWorldOperations.TryReparentEntity`) restores the flag it read before the move with
  `entity.IsEnabled = enabled`; `Entity.ReActivate` assigns `true` to an entity that may already be enabled; `Destroy`
  assigns `false` to one that may already be disabled.
- The games assign `IsEnabled` without checking the current value: RPGDemo (`ScriptPlayer.cs:63` after
  `ScriptPlayerWeapon.cs:15`, `MeleeWeapon.Attach` and `UnAttachWeapon`).

## Decision

- The `Entity.IsEnabled` setter does nothing when the value does not change: no store, no notification. A change
  notifies as before (root component, component list, child entities).

## Consequences

- Assigning the value an entity already has no longer reaches the components. No game depends on it: the sprite
  components of RPGDemo read `IsEnabled` again on their own (`AnimatedSpriteComponent` each frame), and the editor
  reparent, `ReActivate` and `Destroy` only need the notification when the flag really flips.
- A component keeps the guarantee it had: after a real change it has been told once, in the order of the entity tree.
  A component that needs idempotence for its own entry into a world (a second `InitializeWithWorld`) gets it from
  [ADR-0250](0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md), not from this
  guard.
- The enabled state of a parent is still not inherited by its children (audit L10, tranche 2): a child's components are
  told when the parent flips, and must tolerate a notification that does not change their own entity's flag.
- No public member changes.
