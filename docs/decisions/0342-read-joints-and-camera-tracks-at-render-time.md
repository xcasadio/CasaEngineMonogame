# ADR-0342: Read joints and camera tracks at render time

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [render-time-reads-tasks.md](../tasks/render-time-reads-tasks.md), scope D1–D3 and recommendations O2–O5. The author authorized drafting, not implementation.

## Context

[ADR-0323](0323-logic-steps-are-drawn-interpolated.md) keeps drawn transforms and skinning palettes separate from logic. `SkinnedMeshComponent.CurrentModelPose` returns the logic pose even inside the render scope. `SkinnedMeshRenderPose` already computes the drawn joint hierarchy privately when it builds the palette. A draw-time attachment cannot currently read the same model-space joint as the renderer.

`CameraTrackAsset.TrySample(double, …)` evaluates the keyed position, rotation, field of view and optional depth range ([ADR-0321](0321-camera-tracks-can-use-hermite-keys.md)). Standalone tracks apply their own elapsed time; driven tracks apply the director's step after the other actions ([ADR-0325](0325-a-game-driven-director-poses-camera-tracks-at-its-steps.md)). Both write the logic camera. Blending two camera transforms after sampling does not evaluate the Hermite/SQUAD curve at the presented time and does not interpolate the optical properties. A track that follows a bone currently reads the logic joint ([ADR-0320](0320-a-camera-track-may-follow-an-entity-or-a-bone.md)). [ADR-0328](0328-cutscenes-drive-virtual-camera-shots.md) lets a virtual camera shot take over from a track, and vice versa.

## Decision

- Provide a read-only model-space joint transform from the same hierarchical pose as skinning inside the interpolated mesh's render scope. Reuse its computation and cache; do not expose mutable pose storage, change `CurrentModelPose`, or advance the animation.
- For opted-in standalone and director-driven tracks, read the track on the existing presentation clock within the render scope. Sample the fractional track position through the asset, then build view, eye and projection from that one sample, including field of view and optional near/far planes. Preserve per-view projection settings. Do not blend already sampled camera matrices, mutate the logic camera to draw, advance a track or run cutscene actions from drawing.
- A followed render joint contributes its drawn world position; the logic follow still reads the logic joint. Keep track ownership and discontinuities explicit: a new piece is a cut, not a blend with the outgoing track's transform or optics. Verify track/`CameraShot` handoffs without adding a separate evaluator for virtual shots in this proposal.

## Consequences

- Draw-time attachments and camera-follow offsets can use the actor pose actually drawn and the same camera as the view. Logic, events, audio, end steps and trace readers remain on their existing state.
- The new reads are additive. No scene or track format changes, no change to the video clock path, and zero managed allocations per rendered frame in steady state. Existing behavior remains the default.
- The plan's approval must settle API shape, activation and the boundary rules for missing follow sources, ends and handoffs. This record remains `Proposed` pending the author's decision.
