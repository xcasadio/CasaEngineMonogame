# ADR-0329: Particle shape arc and orientation, per-axis start velocity and damping, uniform start size

- **Status**: Proposed
- **Date**: 2026-12-15
- **Source**: this chantier: `docs/tasks/particle-shape-velocity-tasks.md` (choices P1 to P6 approved by the author on 2026-12-15: P1 and P3 to P6 = (a), P2 = (b)). Builds on [ADR-0228](0228-backfill-particle-system-implementation.md) and [ADR-0324](0324-visual-effect-assets.md) (P9(4), emitters advanced by their owner).

## Context

A particle emitter must be able to describe a puff of dust lifted by a character who runs: it leaves on a horizontal arc from a single point, rises at a speed drawn on its own, slows down horizontally only (the vertical speed is kept), and its quad stays square. The author chose on 2026-12-15 to add these capabilities to the engine instead of approximating the effect with the existing modules.

Facts of the repository at `634178259` (base of the chantier):

- `ParticleShapeModule` has `ShapeType`, `Size`, `Radius`, `AngleDegrees` and `EmitFromShell`; it has neither an arc nor an orientation. `ParticleShapeSampler.SampleCircle` draws an angle over the whole turn, places the birth in the XY plane and takes the direction from the position (`NormalizeOrFallback(position, Vector3.UnitY)`), which is `UnitY` for any birth within 0.001 of the centre; a radius of zero is valid.
- `ParticleInitialModule` draws `Speed` (`FloatRange`) and `Size` (`Vector2Range`, x and y drawn apart). The start velocity is `direction * speed`.
- `Integrate` adds gravity, applies `Drag` (`v *= max(0, 1 - drag * dt)` on the three axes), then moves. The owner step calls it with `dt = 1 / c`.
- The serializer always writes `size`, `radius` and `angle_degrees` of the shape and `drag` of the simulation; the modules added by ADR-0324 are written only when they differ from their default.

## Decision

- **P1. Arc.** `arc_degrees` on the shape, default 360, in ]0, 360]. For `Circle`, the angle is drawn in [0, arc[; at 360 the calculation is the one of today.
- **P2. Direction of the circle.** A flag `direction_from_angle`, false by default. When true, the direction is that of the drawn angle, `(cos a, sin a, 0)`, whatever the radius, so a particle born at the centre leaves along its angle. When false, the direction is taken from the position as today, so an existing file keeps its particles bit for bit.
- **P3. Orientation of the shape.** `rotation_degrees` (Vector3, degrees, yaw-pitch-roll order of the engine), default zero. It rotates the birth position and direction before the matrix of the entity, for every shape type.
- **P4. Added start velocity.** `initial.velocity_add`: one range per axis (`min` and `max`, Vector3), default zero. It is drawn in the axes of the emitter and added after the current calculation, which is unchanged. In `World` space it is rotated by the rotation of the entity, without its scale. When the range is zero, the draw, the rotation and the addition are skipped (no random number is drawn).
- **P5. Per-axis damping.** `simulation.damping` (Vector3, 1/s, finite and non-negative), default zero, applied after the move: `p += v * s * dt`, then `v *= exp(-k * dt)` axis by axis, in the axes of the simulation. At a step clock of c steps per second this is the exact factor `exp(-k / c)` per step. `drag` is unchanged.
- **P6. Uniform start size.** `initial.uniform_size` (boolean), false by default. When true, one draw t in [0, 1[ gives `lerp(min, max, t)` on both axes of the size range.
- **P7. Additivity.** Every new field is written only when it differs from its default. At its defaults the read and simulation path is identical, bit for bit, to the previous one: no extra draw, no changed calculation. `CurrentVersion` stays 2. An existing `.particle` reads and writes back identically.

Rejected alternatives:

- **P1 (b), a start angle and an end angle.** More fields for the same shape; the orientation of P3 already places the arc.
- **P2 (a), the direction is always that of the angle.** It changes the particles of existing files (a circle of radius up to 0.001, and any birth within 0.001 of the centre, left toward `UnitY`; elsewhere the two directions are equal only up to rounding).
- **P3 (b), a plane choice for the circle only.** The rotation serves every shape and any plane.
- **P4 (b), a range in world axes.** The emitter axes keep the asset independent of where it is played.
- **P5, replacing `drag`.** It would change the existing files.
- **P6 (b), a separate size `FloatRange` replacing `size`.** It would change the format of the existing field.

## Consequences

- An emitter can describe a dust trail: a horizontal arc from a point, a rise, a horizontal slow-down and square quads, exact to the step when its owner advances it (ADR-0324 P9(4)); damping and the draws are the same law at a step clock.
- The five fields appear in the particle inspector, are shown by a demo and are documented in `docs/engine/particle-system-features.md`.
- The arc applies to `Circle` only; the rotation applies to every shape. `drag` stays before the move, as before.
- A read-identity test records the particles of the existing sample files and of a default `Circle` emitter, and it must pass unchanged after each change of the particle runtime.
- Out of scope: GPU particles, collisions, sub-emitters, any change of the cutscene or effect asset elements.
