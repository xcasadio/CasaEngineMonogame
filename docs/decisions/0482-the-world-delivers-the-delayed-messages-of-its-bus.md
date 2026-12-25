# ADR-0482: The world delivers the delayed messages of its bus

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-editor-and-ui-audit-majors` (task 3.1, S26-D1; answer of the author: delayed messages are delivered by the world)

## Context

`WorldMessageBus.SendMessage` with a delay queued the message and returned `true`, but nothing called `DispatchDueMessages`: a delayed message was never delivered. ADR-0245 expects the bus to empty its queue at each world tick (E3) and to be tickable from a world loop (E9).

## Decision

- `World.UpdateBody` calls `MessageBus.DispatchDueMessages(ScaledTime)` after the entities that wait have entered and before the runtime systems update, so an entity that enters in this update already receives, and the reaction shows in the same image.
- The delays count on the scaled time of the world: a pause or a time scale applies to them.
- `World.Clear` resets the bus at `ScaledTime`, not at 0, so a delay asked just after a clear is not already over.
- A receiver that sends a delayed message while it handles one waits for a later update.

## Consequences

A game that sent delayed messages and compensated for their absence now receives them. A game must not call `DispatchDueMessages` itself with another clock. This settles E3 and E9 of ADR-0245, which is not modified.
