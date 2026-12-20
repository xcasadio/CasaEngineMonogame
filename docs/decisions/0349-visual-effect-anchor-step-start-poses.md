# ADR-0349: Visual effect anchor step-start poses

- **Status**: Proposed
- **Date**: 2026-12-20
- **Source**: [Visual effect anchor step-pose plan](../tasks/vfx-anchor-step-pose-tasks.md), D1–D3 and T1.1

## Context

A game-driven clip evaluates its logical pose at the middle of the step. ADR-0333 lets the clip director also publish the pose at the start of that step. By default, a visual effect bone anchor reads the logical pose, which can already differ from the first pose of a clip started on the same step.

## Decision

- A mesh or particles anchor can opt into `bone_pose_sample: "step_start"` in `.vfx` version 4. It needs a named bone on a single target, optionally resolved through `child_path`. Code can set `EffectAnchorData.BonePoseSample` on an element or on the fallback anchor passed to `PlayEffect`; `.cutscene` and `.particle` gain no keys. Without this option the writer still emits the minimum version from 1 to 3 and anchors still read the logical pose.
- Read the existing sample from the **clip** director (`sampleClipAnchorPoses: true`), with the mesh's current world transform. `follow: false` takes the pose at the element's actual birth; `follow: true` reads it again before placement and emission. `velocity_frame` remains independent and reads the logical pose, even if it names the same bone.
- The host advances the clip director before the effect's read to use the sample of that step. The engine does not reorder directors or actions or defer activation. Until another sample is produced, the last valid sample is still available while the driven state stays frozen. If none is valid, use the logical pose and warn once per element per effect instance, identifying both.

## Consequences

The effect does not reevaluate the animation, change the clip clock, or read render interpolation. Cameras and sound retain their behavior. A different play generation or state, a pose revision, resumed playback, time changes, and the existing animation and post-processing guards invalidate or prevent the sample. An effect on elapsed time can read a valid driven sample; a continuously played clip or a driven clip without sampling cannot produce one. Older readers reject version 4.
