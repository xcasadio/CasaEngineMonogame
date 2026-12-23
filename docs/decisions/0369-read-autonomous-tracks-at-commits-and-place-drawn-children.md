# ADR-0369: Read autonomous tracks at commits and place drawn children

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [render-commit-reads-tasks.md](../tasks/render-commit-reads-tasks.md), scope D1–D5 and recommendations O2–O6. The author authorized drafting, not implementation.

## Context

[ADR-0349](0349-logic-steps-are-drawn-interpolated.md) dates commits on the presentation clock, and [ADR-0368](0368-read-joints-and-camera-tracks-at-render-time.md) evaluates the camera curve between positions captured at those commits. `World.Update` advances the autonomous `CameraTrackComponent` before the gameplay script. `PerspectiveCameraComponent` then captures the current track position, not the position at the commit date. Two commits that catch up in the same update can therefore capture two different actor poses but the same camera track position. Dating the commit does not fix that read by itself.

`TryGetDrawnJoint` already returns the composed model-space joint used to build the skinning palette. `SkinnedMeshComponent.Draw` submits the component's world matrix and blend settings together. Replacing the scene component's presented local matrix would affect its other transform readers, while writing `LocalPosition` during the render scope would violate ADR-0349.

At the last logic step of a driven track piece, `PoseDriven` applies the last key, then calls `End()` and `ClearFollow()`. The piece can still supply the camera's final presentation interval, but `TrySampleRenderTrack` already adds the last logic offset rather than the drawn joint. At alpha zero of that interval, the character still presents its previous step, so the two positions can differ.

## Decision

- Add an opt-in capture of an autonomous camera track's position on the presentation clock. During `CaptureStep`, an internal read-only clock accessor provides the effective commit date, with identical or earlier dates normalized by the existing clock rule. Leave the capture interface unchanged. The owner aligns a clock date `c0` with track time `t0` for the current play. One clock second equals one track second: request `t0 + (effectiveCommitDate - c0)`, then convert the resolved seconds to track frames at the asset's rate.
- Do not sample ahead of the time the track has reached. Allow historical reads back to the start of this world's update of the track, less one nominal presentation step; if the track has not advanced in this update, use its current time instead of the start. A request older than that window snaps to the reached time, without replaying older positions in the same play. In the update that ends the track naturally, valid historical commits may still precede the end. Mark the terminal snapshot when a resolved read reaches the end, or at the first commit in a later update if the clock still lags. Capture positions, not camera matrices, and keep the existing curve, optics, and drawn follow reads. Do not advance, seek, or pose the logic track from this read. This dated capture does not apply to video, director-driven, or non-opted-in tracks.
- Add an opt-in, draw-only placement for a child component, initially on the standard skinned mesh submission path. Use the translation of the composed drawn joint to replace the child's local X and Z in the matching parent space, keeping its Y, rotation, scale, and parent composition. The source must be the component's direct spatial parent or the parent entity's root, not an arbitrary component of that entity. Pass the matrix by value through the normal draw, including all blend options. Do not write a transform, substitute public transform reads, or change the logic placement.

- **Proposed amendment to O4 of the [ADR-0368 plan](../tasks/render-time-reads-tasks.md#points-ouverts), pending author approval.** For driven tracks already opted into render-time sampling, end playback and logic follow at the existing step, but keep the valid draw-time follow source for that play generation's final presentation interval. Release the source at the existing `CaptureStep` that closes the interval, without freezing an offset in drawing. A new play, takeover, or explicit stop releases it immediately. During the final interval, only a commit checks and latches source loss for the remainder of the generation; a failed draw read uses the last valid logic offset for that read without latching. Neither the next generation nor `CameraShot` may read the outgoing source.

## Consequences

- A catch-up frame can present the camera and character from the same committed step without replaying camera logic. Explicit time alignment also supports an owner that advances its clock directly to each step.
- The attachment affects only submission, not the scene graph, logic bounds, or other consumers of the child's transform. It is not a full socket or a new renderer.
- Placement and camera sampling remain runtime opt-ins and require no asset format changes. The zero-managed-byte requirement includes queuing skinned submissions in steady state, with or without the placement opt-in (plan O7, approved 2026-12-18). The renderer reuses submissions only after the passes that reference them have finished. The driven follow change does not add another switch or change logic end steps, events, or ownership. This ADR remains `Proposed` until the author decides.
