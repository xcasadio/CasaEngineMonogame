# ADR-0403: GetYawPitchRoll is the inverse of Quaternion.CreateFromYawPitchRoll

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/fix-editor-data-loss/design.md`, decision 7

## Context

`QuaternionExtension.GetYawPitchRoll` is public API of the runtime. Its angles did not compose back the rotation they were read from with `Quaternion.CreateFromYawPitchRoll`: the identity read as (1.571, 0, 1.571). Its only caller in the repository is the `Rotation` row of the Inspector (`TransformComponentEditor`), which writes the three displayed angles back as one rotation, so editing one angle changed the orientation in a way nobody asked for.

## Decision

The method is corrected in place, with the same signature and the same order of the returned vector: X is the yaw, Y the pitch, Z the roll, in radians.

- For a unit quaternion, `Quaternion.CreateFromYawPitchRoll(v.X, v.Y, v.Z)` gives the same rotation; the sign of the quaternion may differ.
- The pitch is in [-π/2, π/2].
- At gimbal lock (pitch at ±π/2) the roll is 0 and the yaw holds the whole rotation.
- The identity reads as zero.

## Consequences

The method returns other values than before: a game that read them must be checked. No asset format changes, since orientations are stored as quaternions. The `Rotation` row has a reset button again. Angles outside these ranges are not read back as typed: a typed pitch of 2 radians reads as π − 2 with the yaw and the roll turned by half a turn, for the same rotation. `MatrixExtensions.DecomposeYawPitchRoll`, which has no caller, is not changed. `Geometry3D.AngleTo`, which only the previous method called, has no caller left in the repository; it stays in the public API.
