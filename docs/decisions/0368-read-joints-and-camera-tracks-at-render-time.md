# ADR-0368: Read joints and camera tracks at render time

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [render-time-reads-tasks.md](../tasks/render-time-reads-tasks.md), scope D1–D4 and recommendations O2–O6. The author authorized drafting, not implementation.

## Context

[ADR-0349](0349-logic-steps-are-drawn-interpolated.md) keeps drawn transforms and skinning palettes separate from logic. `SkinnedMeshComponent.CurrentModelPose` returns the logic pose even inside the render scope. `SkinnedMeshRenderPose` already computes the drawn joint hierarchy privately when it builds the palette. A draw-time attachment cannot currently read the same model-space joint as the renderer.

`CameraTrackAsset.TrySample(double, …)` evaluates the keyed position, rotation, field of view and optional depth range ([ADR-0347](0347-camera-tracks-can-use-hermite-keys.md)). Standalone tracks apply their own elapsed time; driven tracks apply the director's step after the other actions ([ADR-0351](0351-a-game-driven-director-poses-camera-tracks-at-its-steps.md)). Both write the logic camera. Blending two camera transforms after sampling does not evaluate the Hermite/SQUAD curve at the presented time and does not interpolate the optical properties. A track that follows a bone currently reads the logic joint ([ADR-0346](0346-a-camera-track-may-follow-an-entity-or-a-bone.md)). [ADR-0354](0354-cutscenes-drive-virtual-camera-shots.md) lets a virtual camera shot take over from a track, and vice versa.

## Decision

- Provide a read-only model-space joint transform from the same hierarchical pose as skinning inside the interpolated mesh's render scope. Reuse its computation and cache; do not expose mutable pose storage, change `CurrentModelPose`, or advance the animation.
- For opted-in standalone and director-driven tracks, read the track on the existing presentation clock within the render scope. Sample the fractional track position through the asset and serve view, eye, world transform and optics (field of view and optional near/far planes) through the existing camera reads. The frame factory and direct draws must not see different cameras. Preserve per-view projection settings and leave out-of-scope reads and the video path unchanged. Do not blend already sampled camera matrices, mutate the logic camera to draw, advance a track or run cutscene actions from drawing.
- A followed render joint contributes its drawn world position; the logic follow still reads the logic joint. Keep track ownership and discontinuities explicit: a new piece is a cut, not a blend with the outgoing track's transform or optics. Verify track/`CameraShot` handoffs without adding a separate evaluator for virtual shots in this proposal.

## Consequences

- Draw-time attachments and camera-follow offsets can use the actor pose actually drawn and the same camera as the view. Logic, events, audio, end steps and trace readers remain on their existing state.
- The new reads are additive. No scene or track format changes, no change to the video clock path, and zero managed allocations per rendered frame in steady state. Existing behavior remains the default.
- The plan's approval must settle API shape, activation and the boundary rules for missing follow sources, ends and handoffs. This record remains `Proposed` pending the author's decision.

## Addition: Capture the skinned pose at the root commit

- **Source**: the author extended the scope on 2026-12-17; see D4 and T0.2 in the [plan](../tasks/render-time-reads-tasks.md).
- **Context**: `LocalTransformRenderState.CaptureStep` copies the root immediately, but `SkinnedMeshRenderPose.CaptureStep` defers copying the pose until drawing or the next commit. If two steps commit without drawing and the next step already changed the pose, the previous root can be paired with the next skeleton. A render-time sample is not a workaround for a clip change: `TrySampleRenderPose` requires the original `AnimationState` to still be current.
- **Decision**: Add an opt-in synchronous capture for clocks whose owner commits after logic has finalized the pose. At that same commit, copy the step's local joint transforms into the render snapshots; neither opening a render scope nor reading a palette is required. Keep deferred capture as the unchanged default for callers that commit before other components update. Rendering still interpolates the snapshots and builds the palette; neither mode advances the animation or changes the logic pose.
- **Initialization and reset**: For a ready mesh, initial attachment and a root reset seed both pose snapshots immediately with the matching root state; no initial or reset capture is pending. A runtime that becomes ready or is replaced later is registered on the logic side and starts with a paired root-and-pose placement, not invented history. Drawing never initializes synchronous history from a later pose.
- **Consequences**: A skipped draw cannot cause a committed root and pose to come from different steps in synchronous mode. Test the compensated root move across a clip change without an intervening render read and retain the early-commit regression test for deferred mode. The snapshot fix can ship independently of the read APIs and must precede joint and bone-follow acceptance tests that exercise skipped draws.
