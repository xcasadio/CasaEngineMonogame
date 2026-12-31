# ADR-0594: The locomotion animation data is built from the controller only

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this change (`openspec/changes/archive/2026-12-31-repair-character-motion-and-navigation`), task 1.4 and its review; removal approved by the author on 2026-12-31

## Context

`CharacterControllerLocomotionAnimationData.From(snapshot, maxHorizontalSpeed)` was public and assumed that Y is up: a snapshot does not know the axes of its world. No game calls it.

## Decision

The public overload is removed, without `[Obsolete]`. `From(controller)` is the only public way to build the data. The overload that takes a snapshot and the two horizontal axes is internal.

## Consequences

- **API break**: code that called `From(snapshot, maxHorizontalSpeed)` must call `From(controller)`.
- Rejected: keeping it, which gives wrong speeds in a world whose up axis is Z.
