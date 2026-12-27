# ADR-0531: The edited world moves no character

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: lost component settings (branch `fix/component-settings-leftovers`), approved by the author after its review

## Context

The editor updates the open world at each frame. Physics bodies follow `ExecutionPolicy.UpdatePhysicsComponents`, false in `EditorPreview`, but `CharacterMotionSystem` did not: a character with gravity fell as soon as the world was opened. The fallen position was saved without a warning, and a `.entity` with the character on a child entity made the world refuse to be saved and played.

## Decision

`CharacterMotionSystem.Update` does nothing in a world whose execution policy has `UpdatePhysicsComponents` false. A world without a policy moves its characters.

## Consequences

- In the edited world no character moves by itself: gravity, controller, navigation, steering, `MoveTo`, the root motion, steering and animation bridges, the trigger segments and ground regions all wait, and `BeforeStep` and `AfterStep` are not raised.
- Play, a game and the cutscene preview keep their behaviour: their policies update the physics components.
- A skinned mesh with a root motion bridge shows its chosen mode in the edited world, not `Apply`.
- A `MoveTo` asked in the edited world stays pending there. Play runs a copy of the world, which does not have it.
- A character already saved too low keeps its wrong position: it has to be placed again.
