# ADR-0529: What the editor does with old or redundant keys of the project files

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/separate-saving-from-runtime/` (answers Q1, Q2 and Q5 of `tasks.md`), approved by the author on 2026-12-26

## Context

Some keys of the project files were read and not written, or written and not used. `lane_id` of a 2D animation track was read and never written by the asset save, so a lane that differs from its part was lost at the first save, and the undo history of the panel added the key back by hand.

## Decision

- `lane_id` of a 2D animation track is written only when it is not blank and differs from `target_part_id`. A file whose lanes are those of its parts does not change.
- `updates_enabled` of an entity is still read and applied as before, and writes one warning that gives the old value and says to set Policy Source to Explicit and Tick Policy to `Never` or `EveryFrame`. It is not written, so the Play copy of the editor, built by the same writer, does not have it either.
- Particle effects, visual effects and dialogues: only `version` is read. `schema_version` is still written, so that the files do not change.
- `view_distance` of a camera is neither written nor read: it was always replaced by `max_depth - min_depth` of the viewport. Reading it without writing it would have warned on every new file.

## Consequences

- The asset save and the undo snapshot of the panel are the same serializer again, with no key added by hand.
- A `lane_id` equal to the part of its track, written by another tool, is dropped at the next save; the runtime and the editor read the same lane without it.
- An old entity saved by the editor loses `updates_enabled`: its value has to be set again with the current keys, which the warning says.
- An older camera loads with the same distance and no new warning, and loses the key at its next save. A tool that reads `view_distance` from a saved file no longer finds it.
