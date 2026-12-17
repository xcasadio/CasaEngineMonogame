# ADR-0343: Read autonomous tracks at commits and place drawn children

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [render-commit-reads-tasks.md](../tasks/render-commit-reads-tasks.md), scope D1–D4 and recommendations O2–O5. The author authorized drafting, not implementation.

## Context

[ADR-0323](0323-logic-steps-are-drawn-interpolated.md) dates commits on the presentation clock, and [ADR-0342](0342-read-joints-and-camera-tracks-at-render-time.md) evaluates the camera curve between positions captured at those commits. `World.Update` advances the autonomous `CameraTrackComponent` before the gameplay script. `PerspectiveCameraComponent` then captures the current track position, not the position at the commit date. Two commits that catch up in the same update can therefore capture two different actor poses but the same camera track position. Dating the commit does not fix that read by itself.

`TryGetDrawnJoint` already returns the composed model-space joint used to build the skinning palette. `SkinnedMeshComponent.Draw` submits the component's world matrix and blend settings together. Replacing the scene component's presented local matrix would affect its other transform readers, while writing `LocalPosition` during the render scope would violate ADR-0323.

## Decision

- Add an opt-in capture of an autonomous camera track's position on the presentation clock. Give the capture the date of the commit and use an explicit alignment between that clock and the current play's track time. Capture positions, not camera matrices, and keep the existing curve, optics, and drawn follow reads between the captured positions. Do not advance, seek, or pose the logic track from this read. Keep autonomous playback and the video, director-driven, and non-opted-in paths unchanged.
- Add an opt-in, draw-only placement for a child component, initially on the standard skinned mesh submission path. Use the translation of the composed drawn joint to replace the child's local X and Z in the matching parent space, keeping its Y, rotation, scale, and parent composition. Pass that matrix by value through the normal draw, including all blend options. Do not write a transform, substitute public transform reads, or change the logic placement.

## Consequences

- A catch-up frame can present the camera and character from the same committed step without replaying camera logic. Explicit time alignment also supports an owner that advances its clock directly to each step.
- The attachment affects only submission, not the scene graph, logic bounds, or other consumers of the child's transform. It is not a full socket or a new renderer.
- Both additions are runtime opt-ins without asset format changes and must allocate zero managed bytes in steady-state commits and draws. The plan's open points govern activation, lifetime, and the fallback when the presentation source is unavailable. This ADR remains `Proposed` until the author decides.
