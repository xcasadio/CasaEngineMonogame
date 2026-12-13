# ADR-0321: Camera tracks can use Hermite keys

- **Status**: Proposed
- **Date**: 2026-12-13
- **Source**: [render-interpolation-tasks.md](../tasks/render-interpolation-tasks.md), decisions D7, D8 and D10, open point P5 settled as (a); the author chose Hermite keys on 2026-12-13. Extends [ADR-0266](0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md).

## Context

A `.cameratrack` asset (ADR-0266) gives one camera pose per key frame and blends them by `step` or `linear` interpolation. Since ADR-0318 D7 a `linear` track linked to a video is sampled at the played time of the video, between its pictures, so the camera moves at the rate of the screen. A linear track still bends at each key: its speed and direction change at once there. A track with few keys, as an author writes it by hand, shows those corners. Animation tools (Unity's `AnimationCurve`, Blender's F-curves, glTF `CUBICSPLINE`) key values with in and out tangents, and compute smooth tangents when none is given. There is no key editor for camera tracks (ADR-0266): a track is written as text or generated.

## Decision

- **A third interpolation.** `"interpolation": "hermite"` (`CameraTrackInterpolation.Hermite`). Between two keys, position, field of view, near plane and far plane follow the cubic Hermite curve of their values and tangents. A `step` or `linear` track reads and samples as before.
- **Optional tangents per key, per frame.** A key of a Hermite track may give `position_in_tangent` and `position_out_tangent` ([x, y, z]), `field_of_view_in_tangent` and `field_of_view_out_tangent`, and, when the track has a depth range, `near_plane_in_tangent`, `near_plane_out_tangent`, `far_plane_in_tangent` and `far_plane_out_tangent`. Tangents are derivatives per frame of the track: between keys at frames f0 and f1 the curve uses `(f1 - f0) × tangent`. The in tangent arrives at the key, the out tangent leaves it; two different values make a corner on purpose.
- **Computed tangents.** A tangent that is not given is the Catmull-Rom tangent of the key, spaced by the frames of the keys: `(v[k+1] - v[k-1]) / (f[k+1] - f[k-1])`, the slope to the only neighbour at an end, 0 for a single key. A track with no tangent at all is therefore smooth through its keys (continuous slope at each inner key).
- **Rotation (P5 (a)).** The rotation stays a quaternion per key. Between two keys it follows SQUAD: `slerp(slerp(q0, q1, t), slerp(a0, b1, t), 2t(1 - t))`, where `a0` is the out control quaternion of the first key and `b1` the in control quaternion of the second. A key may give them as `rotation_out_tangent` and `rotation_in_tangent` ([x, y, z, w], not zero, normalised); otherwise both are the classic SQUAD control point `q exp(-(log(q⁻¹ q_next) + log(q⁻¹ q_previous)) / 4)`, the key itself at an end. On load each key's rotation is put on the hemisphere of the key before it (and each given control on the hemisphere of its key), so the track turns the short way and its samples never change sign; a key sampled on its frame gives that rotation.
- **Bounds.** The field of view between two keys is clamped to the bounds of `PerspectiveCameraComponent.FieldOfView`. The depth range stays between the planes of its two keys; where the two curves would put the far plane at or before the near plane, both planes blend linearly. Positions are not clamped: an overshoot given by the tangents is the author's.
- **Validation.** A tangent on a `step` or `linear` track, a depth range tangent on a track without a depth range, a vector of the wrong length, a value that is not a finite number, and a zero control quaternion are load errors that name the asset, the key and the field, as other fields do.
- **Sampling.** `TrySample(int)` and `TrySample(double)` give the same pose on a whole frame. Sampling allocates nothing: the tangents and controls are computed once, at load.

## Consequences

- A track can be written with a few keys and still move smoothly; the sample `Projects/VideoCameraTrackSample` plays a Hermite track of five keys on its arc (`orbit-smooth`), its step track of one key per picture kept as a reference.
- SQUAD spaces its rotation controls by key index, not by frame: with keys unevenly spaced in time, the angular speed may change at a key where the position's does not. Given control quaternions can correct it.
- A Catmull-Rom curve through keys on a circle cuts slightly inside the circle between them (about a tenth of a unit on a radius of 9.5 with five keys over 120 degrees in the sample; its data test allows 0.25).
- The format is additive: no version field is needed, and older tracks are unchanged. A future key editor (ADR-0266) would edit these fields.
