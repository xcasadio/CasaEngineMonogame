# ADR-0593: A disabled character pauses its orders, and the last order gives the mode back

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: review of the change `openspec/changes/archive/2026-12-31-repair-character-motion-and-navigation`, and the answer of the change coordinator of 2026-12-31 on the disabled case

## Context

A cutscene `NavigateTo` without a timeout waited for ever when its entity left the world or lost its navigation driver. A `MoveTo` and a navigation driver running on one character each restored the control mode it had found, so the final mode depended on which ended first.

## Decision

- Disabling an entity is a pause: its orders (`MoveTo`, navigation) wait and go on when it is enabled again, and a cutscene waits with them.
- Leaving the world, or removing the navigation agent or the driver, ends the order: the character stops, and a cutscene `NavigateTo` ends with the reason `Cancelled`.
- The controller counts the orders in progress (move-to requests and drivers). It remembers the control mode from before the first one, and the last one to end gives it back.
- A mode the game sets during an order (`SetControlMode`, `Possess`, `UnPossess`) replaces the remembered one, and is given back even by a driver with `RestoreControlModeOnComplete` off. Its effect on the order in progress is unchanged: the order sets its own mode again at its next step. `Possess` remembers the mode the game chose, not the one an order set.
- The engine sets its own modes (orders, commands, cutscene path suspension, ragdoll) through an internal method, so they never replace the choice of the game. No public API is added.

## Consequences

- A character left disabled keeps a cutscene without timeout waiting.
- A navigation driver with `RestoreControlModeOnComplete` off that ends last leaves the mode as it is, unless the game set one during the orders.
- `RestoreStateSnapshot` sets the mode without counting as a choice of the game.
- Rejected: failing a navigation on disable, which would give `NavigateTo` another rule than `MoveTo`.
