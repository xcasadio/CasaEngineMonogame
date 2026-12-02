# ADR-0226: Sprites oriented by their transform, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-21)
- **Source**: `docs/tasks/archive/oriented-sprites-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/oriented-sprites-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-08.md`

## Context

The plan draws a static sprite with the full world transform of its component (position, orientation, scale, parents included), so that a child sprite of a camera follows it and faces it. It is done: approval, execution, verification and acceptance on 2026-11-21, independent check CONFIRMED, merged into `main` by fast-forward the same day. Other decisions of the plan are recorded in ADR-0151 and ADR-0152. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E6**: T1.2: under a world transform, the size of the focus shapes is that of the x and y axes of the transform (length of the axes, hence the absolute value of a negative scale); the collision shapes are at the translation of the transform.

## Consequences

- Under a world transform, the size of the focus shapes follows the length of the transform's x and y axes, and the collision shapes sit at its translation (E6).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/oriented-sprites-tasks.md`.
