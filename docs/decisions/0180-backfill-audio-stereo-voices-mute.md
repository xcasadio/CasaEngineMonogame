# ADR-0180: Software stereo voices and project audio mute, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated approved on 2026-09-25 in AUTO mode, finished on 2026-09-26)
- **Source**: `docs/tasks/archive/audio-stereo-voices-mute-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/audio-stereo-voices-mute-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan covers playing a mono clip on a software stereo voice with exact left/right gains, and muting the sound of a project through a project setting (engine part of a parent plan of a consuming project). T1, T2 and T3 are done; the merge into `main` is not stated (the plan says it remains a human decision). Other decisions of the plan are recorded in ADR-0039 and ADR-0040. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: T2: the loader fallback now catches only `NotSupportedException` and `InvalidDataException` (AGENTS.md §9.10).
- **E4**: T3: the subscriber reads the emitter instance of `ProjectLoaded`, `GameSettings.ProjectSettings` (`FromGlobals` wraps the same one); the `IsMuted` setter updates both instances if they differ.

## Consequences

- The loader fallback is limited to two exception types.
- The mute subscriber works on the `ProjectSettings` instance carried by `ProjectLoaded`, and `IsMuted` keeps the two instances consistent.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/audio-stereo-voices-mute-tasks.md`.
