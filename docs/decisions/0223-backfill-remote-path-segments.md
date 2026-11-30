# ADR-0223: Editor remote control path segments check, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-19)
- **Source**: `docs/tasks/archive/remote-path-segments-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/remote-path-segments-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan closed the open point O4 of the plan `origin-main-integration-2-tasks.md`: the link check of the editor remote control was fooled by a folder whose name ends with a dot or a space, and the shared check now refuses any path with a segment ending that way. All six tasks are done (fix `40681136e`); a fast-forward of `main` and `remaster` then a push were planned (P9, D2), "done for the engine if this commit is read on `origin/main`", and the merge hash is not stated in the plan. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P3**: Messages: the refusal of a name says so (`ends with a dot`, `ends with a space`, `ends with a white-space character`) instead of talking about a link, same error class (`invalid_argument`); comments updated; contract of the 54 commands unchanged.
- **P4**: Nothing is removed: `HasOnlyPlainSegments` stays in front of the creations, no check removed or moved, no public signature changed.
- **P11**: Residues not handled, with reasons: project root and ancestors, hard links, race between check and use; Windows reserved names (on Windows 11 `NUL` is refused by the fail-closed behavior and pinned by a test, Windows 10 not tried, no refusal by the text); not holes: 8.3 short names in an intermediate position (in last position, see O4), case and Unicode normalization, mixed separators, tabs, long paths, `:` and alternate streams.
- **S5-1**: Windows reserved names (`NUL`, `CON`, `COM1`...) as an intermediate segment: probed, refusal by the fail-closed behavior on Windows 11 pinned by a test, Windows 10 not tried; extension by the text left to the author (O3).
- **S5-7**: `linkPath` also names a component refused for its name; comments updated; the final character is made visible in the message.

## Consequences

- The refusal of a path segment ending with a dot or a space is reported as `invalid_argument`, and the contract of the 54 commands is unchanged.
- The residues listed in P11 and the extension by the text for Windows reserved names (O3) are not handled by this plan.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/remote-path-segments-tasks.md`.
