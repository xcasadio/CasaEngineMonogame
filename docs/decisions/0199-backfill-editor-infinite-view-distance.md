# ADR-0199: Infinite view distance for editor cameras, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-10-09)
- **Source**: `docs/tasks/archive/editor-infinite-view-distance-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-infinite-view-distance-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan gives the editor cameras (world view and asset previews) an infinite view distance, without changing the game cameras. Tasks T1.1 to T1.3 are done (author request and validation of 2026-10-09, branch `chantier/rgce-editor-project`); the triage report notes the branch was not merged. Most decisions of the plan are recorded in ADR-0121. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E6**: T1.2: the model preview keeps its near plane of 0.05 and loses its far plane of 50.

## Consequences

- The model preview camera has no far plane of 50 any more, while its near plane stays 0.05.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-infinite-view-distance-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E6, near plane of the preview.** The editor cameras have a near plane of 0.1 by default, not 0.05 (`EditorCameraFactory.DefaultNearPlane`), and the `camera_3d.near_plane` preference sets it (commit `5ecec3f53`). The author keeps this value and the preference.
