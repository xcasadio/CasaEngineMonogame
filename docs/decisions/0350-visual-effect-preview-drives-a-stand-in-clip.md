# ADR-0350: Visual effect preview drives a stand-in clip

- **Status**: Proposed
- **Date**: 2026-12-20
- **Source**: [Visual effect preview clip plan](../tasks/vfx-preview-clip-tasks.md), P1–P6, D1 and D2

## Context

The `.vfx` preview binds every `$role` to an optional stand-in (**Preview entity**) and plays the effect on its own director, at a stepped cadence or on the time of the world. The stand-in is not animated, so an anchor that follows a bone, or that reads the start-of-step pose ([ADR-0349](0349-visual-effect-anchor-step-start-poses.md)), can only be judged in a demo. A game produces that pose with a `PlayClip` action on a game-driven director that samples clip anchor poses ([ADR-0333](0333-opt-in-clip-anchor-pose.md)), stepped before the effect's director. The preview settings (cadence, loop, stand-in) are editor state of the open tab and are not saved.

## Decision

- The preview can play one clip on the stand-in: a clip name found the way `PlayClip` finds it (root skinned mesh, otherwise the first one among the components; ordinal name), a speed and a loop flag with the defaults of `PlayClip`. Without a clip, the preview does exactly what it did before and creates no extra director.
- The clip is played by an in-memory cutscene (`PlayClip` with `wait: none`, followed by a wait longer than the effect) on a clip director owned by the preview. At a stepped cadence it is `CreateCutsceneDirector(rate, sampleClipAnchorPoses: true)`: `Start` plays the clip and steps it once before `PlayEffect`, and every step advances the clip director, then the effect director, then the world. Every start (restart, replay, either loop) replays the clip from its beginning with the effect. On the time of the world it is a continuous director the world advances; no start-of-step sample exists and the preview keeps reporting that `step_start` anchors use the logical pose. A followed anchor there reads the pose of the same world update, because the world advances its effects after its entities.
- A clip the stand-in does not have is checked before the preview assessment and degrades the preview without blocking it. A clip cutscene that cannot play, at the start or later, is reported in a field of its own (`VisualEffectPreviewPlayback.ClipFailure`) and degrades the preview; it never becomes an effect failure.
- The clip settings are not document edits: no Undo/Redo, no modified state. Each of them restarts the preview at step 0, keeping pause. They are not saved, like the other preview settings, and never written to the `.vfx`.

## Consequences

The editor shows the same placements as a host that steps the clip director before the effect director, step for step and after a replay. The runtime, `ClipDrive`, the cutscene director and the asset formats do not change. One clip plays on the single stand-in; several clips, fades, clip start times and one clip per role are out of scope. A project that wants the preview group remembered per effect would need a separate editor preference, which the author declined on 2026-12-20.
