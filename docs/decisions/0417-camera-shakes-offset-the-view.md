# ADR-0417: Camera shakes offset the view, not the camera

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/add-camera-shake/design.md` (decisions 1 to 6)

## Context

- No camera of the engine can shake; only the background layers have a shake (`ScrollingLayerService`).
- A camera is posed by a track, a shot or a behaviour component. A shot starts from the position and the last target of its camera ([ADR-0355](0355-cutscenes-drive-virtual-camera-shots.md) P5), so a shake written in the transform would leak into the next shot.

Unity adds a Cinemachine impulse, and Unreal a camera shake, on top of the posed camera.

## Decision

- **D1. View offset.** A camera holds the sum of the offsets of its shakes, in camera space. `ViewMatrix` includes it, and the render frame takes the eye of that view. The transform, the kept target, the tracks and the shots never see it. Without a shake the view is bit-identical.
- **D2. Law.** Per axis, `amplitude x waveform(frequency x t) x envelope(t)`. The waveform is `noise` (the default, continuous, from a seed) or `sine`; both leave from 0. The envelope has a linear fade in, an optional exponential damping given by its half-life and a linear fade out, in seconds; the two fades fit together in the duration. The offset is exactly zero at the end. The law depends on the elapsed time only.
- **D3. `CameraShake` action.** It names the entity of a perspective camera and gives the amplitudes in meters and degrees, the frequency in cycles per second and the times in seconds. `wait: false` lets the sequence go on. Any end of the play removes its shakes.
- **D4. Game API.** `WorldRuntimeSystems.CameraShakes` starts and stops the same shakes from code, on the time of the world. Shakes add up.
- **D5. Clock.** A cutscene shake is evaluated at the steps of its director. On a render clock, the drawn offset is interpolated between the last two steps, as the camera is.

Rejected: writing the transform and restoring it (a shot would start from the shaken position); keys in a camera track (they do not work on a shot that follows an entity).

## Consequences

- A shake works on any framing, cuts included, and never leaves a trace.
- `Position` stays the position of the camera; a reader that needs the drawn eye uses the render frame. Picking and world-attached interface follow the drawn view.
- Scenery that gives way to the camera ([ADR-0394](0394-scenery-may-give-way-to-the-camera.md)) must not flicker: the render frame also carries the unshaken eye and view at the presented pose, and `CameraOccluderSystem` reads those.
- A capture of the view freezes the shaken image of its instant. The screen texel grid ([ADR-0301](0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md)) falls back to the single-precision view during a shake.
- A frequency near or above the step rate is sampled at the steps.
- Not covered: a shake with a source in the world and a distance falloff, the field of view, 2D cameras, controller vibration, a global accessibility setting.
