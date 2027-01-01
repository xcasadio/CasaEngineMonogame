# ADR-0616: The screen effects are not an entity component

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: the question "screen effect as an entity component" of the planning of 2027-01-01, answered by the author the same day

## Context

`ScreenEffectComponent` is a game component: it owns the screen fade, tint, wipe and picture, and the veils of each world. A
script, a cutscene action and the `screen_veil` element of a visual effect reach it. An entity component was considered.

## Decision

No entity component for the screen effects. The work on that idea is dropped.

## Consequences

- One path stays: the service of the game component. Two entities cannot compete for the screen.
- A need that the script, the cutscene action and the visual effect element do not cover reopens the question.
