# ADR-0360: Opt-in clip anchor poses at logic steps

- **Status**: Proposed
- **Date**: 2026-12-16
- **Source**: [Anchor pose task plan](../tasks/anchor-pose-tasks.md), D1–D3 and O1–O3.

## Context

A game can drive cutscene clips with its own clock ([ADR-0304](0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md)). `ClipDrive` advances playback to the middle of each step, using the clip start offset from [ADR-0305](0305-cutscene-clips-may-start-at-a-given-time.md). When a render interpolation clock is attached, it supplies the whole-step time separately for rendering ([ADR-0350](0350-logic-steps-are-drawn-interpolated.md)). `CameraShot` ([ADR-0355](0355-cutscenes-drive-virtual-camera-shots.md)) currently reads bone anchors from `CurrentModelPose`, so it sees the mid-step pose rather than the whole-step sample. Seeking to the whole-step time and back would mutate playback and root-motion tracking.

## Decision

- An opt-in on the game-driven clip director produces a separate, read-only model-space bone pose. Sample at `start + step / rate × speed` from step zero, with the same start normalization, loop period, pre-end clamp, exact end step and clip-ownership checks as `ClipDrive`. Hold the last sample while that driven clip remains frozen; never expose it after the animation or mesh changes ownership or the sample no longer matches the state.
- For a `CameraShot` bone anchor, use that sample if valid, otherwise read `CurrentModelPose` as today. Both the first read and subsequent `follow` reads use the same rule. Apply the existing scaled mesh world transform and leave offsets, transitions, source validation and all non-bone anchors unchanged.
- Keep sampling independent of rendering and playback. It does not seek, advance the controller, apply post-processing again, dispatch animation events, or mutate root motion, morphs, or pose histories. For unsupported composite or post-processed poses, and when root motion is `Apply` (the entity position is not sampled at the anchor time), keep reading `CurrentModelPose`. Do not change audio, effect or camera track anchor consumers.

## Consequences

The camera can read the animated bones at a reproducible logic step while rendering continues to interpolate. If clip and shot use separate directors, the host must advance the clip director first to read the same step. Evaluate at most one extra pose per opted-in clip step, shared by all anchors reading that sample. Reuse its storage and do not allocate or evaluate an extra pose on the default path. No asset migration is needed. The additive API and the precise fallback and frozen-pose lifetime are proposed in O1–O3 of the plan.
