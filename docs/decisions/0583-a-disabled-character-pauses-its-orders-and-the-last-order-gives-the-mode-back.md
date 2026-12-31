# ADR-0583: A disabled character pauses its orders, and the last order gives the mode back

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: review of the change `openspec/changes/repair-character-motion-and-navigation`, and the answer of the change coordinator of 2026-12-31 on the disabled case

## Context

A cutscene `NavigateTo` without a timeout waited for ever when its entity left the world or lost its navigation driver. A `MoveTo` and a navigation driver running on one character each restored the control mode it had found, so the final mode depended on which ended first.

## Decision

- Disabling an entity is a pause: its orders (`MoveTo`, navigation) wait and go on when it is enabled again, and a cutscene waits with them.
- Leaving the world, or removing the navigation agent or the driver, ends the order: the character stops, and a cutscene `NavigateTo` ends with the reason `Cancelled`.
- The controller counts the orders in progress (move-to requests and drivers). It remembers the control mode from before the first one, and the last one to end gives it back.

## Consequences

- A character left disabled keeps a cutscene without timeout waiting.
- A navigation driver with `RestoreControlModeOnComplete` off that ends last leaves the mode as it is.
- Rejected: failing a navigation on disable, which would give `NavigateTo` another rule than `MoveTo`.
