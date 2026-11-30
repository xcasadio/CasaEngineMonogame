# ADR-0229: Sound exclusion groups, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-01, author acceptance tests on 2026-11-17)
- **Source**: `docs/tasks/archive/sound-exclusion-groups-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/sound-exclusion-groups-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan let a `.sound` declare an exclusion group: starting a sound of the group stops the running voice of the same group, by data alone. All tasks (T0.1, T1.1 to T1.4, T2.1) are done. The summary does not state a merge (the triage report indicates a merge into `main` on 2026-11-07, before the acceptance tests). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E5**: T1.3: `VoiceEntry` carries the group, written by `PlayClipCore` from `start.Asset` and reset by `Reset`; the stop is in `PlaySoundCore` after the bus resolution, the loop skips the voices of the Editor bus.

## Consequences

- The exclusion stop is done in `PlaySoundCore` after the bus resolution and skips the voices of the Editor bus.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/sound-exclusion-groups-tasks.md`.
