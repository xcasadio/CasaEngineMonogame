# ADR-0445: A model asset adds events to the clips it shows

- **Status**: Accepted, amended by ADR-0492 (the clips are no longer shared between models)
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-add-animation-event-sounds/` (`design.md`, decision D9 and the answer of the author of 2026-12-23 to Q1, option (a)), branch `chantier/animation-sound-events`.

## Context

- A `.model` (`SkinnedMeshAsset`) references a glTF geometry and, when the editor imported it, separated `.skeletonAnim` clips. Without separated clips, the clips are built from the glTF by `RiggedModel.BuildAnimationClip`, with no event track: such a clip cannot carry an event, so neither a sound (ADR-0444).
- The `RiggedModel` of a glTF is a shared asset: two `.model` on the same geometry already replace each other's clips (`RiggedModel.OverrideRuntimeAnimationAssets`).
- Unity puts the events of an imported clip in the import settings of the model (`ModelImporterClipAnimation.events`), not in the source file. glTF 2.0 allows `extras` on an `animation`, but they would mix engine asset ids into a file another tool writes and may re-export.

## Decision

- A `.model` may carry an `animation_events` object: each key is the name of a clip of the model, each value an array of events in the `.skeletonAnim` format, `sound` included (ADR-0444). Not written when empty.
- `SkinnedMesh.Initialize` adds these events to the clips of the model, glTF or separated, by name: the added events are sorted by time, after the own events of the clip at the same time, in a copy of the clip.
- A clip name the model lacks, or an event sound that fails validation, is logged with the model and the clip; the other clips still get their events. A malformed key fails the read of the `.model`.
- The `SkinnedMesh` acquires the `.sound` assets of these events and gives them back in `Dispose`.
- A clip keeps the events of one model only: adding the events of a model starts from the clip before any model added events to it.

## Consequences

- A footstep on a clip of a glTF needs no editor import and no change to the glTF, which can be re-exported.
- The clips stay shared by every model of the same geometry: the last model initialized gives its events to everyone, as the separated clips already do. Fixing that sharing is out of this decision. Two effects of it: a model without the key leaves the clips with the events another model of the same geometry gave them, and when that other model is freed while the geometry is still held, its clips keep pointing to `.sound` assets it no longer holds.
- Adding events replaces the clips of the shared `RiggedModel` (`OverrideRuntimeAnimationAssets`), which resets its own pose and controller, as loading separated clips already does; a glTF-only model now does it too when it has the key.
- An event the track refuses (empty name, negative time) skips the events of its clip with a logged error, like an invalid sound; the `.sound` assets already acquired for that clip are held until the model is freed.
- Deferred: events read from glTF `extras`, an editor for these events.

See also: ADR-0037, ADR-0444.
