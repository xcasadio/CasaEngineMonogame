# ADR-0407: Particle forces

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-particle-forces`](../../openspec/changes/add-particle-forces/design.md)

## Context

A particle follows its start velocity, a constant gravity, a drag, a damping per axis and a curve that scales its velocity. Rings, spirals, vortices and particles drawn to a point need game code.

Modern engines have these as data: `Orbital`, `Offset` and `Radial` of Velocity over Lifetime in Unity ([manual](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysVelOverLifeModule.html)), `Point Attraction Force` and `Vortex Force` in Niagara ([reference](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine)), `orbit_velocity`, `radial_velocity`, `radial_accel` and `tangential_accel` in Godot ([ParticleProcessMaterial](https://docs.godotengine.org/en/stable/classes/class_particleprocessmaterial.html)).

## Decision

- An emitter has an ordered, typed list `simulation.forces`: `attraction` and `vortex` (accelerations, m/s²), `orbit` (degrees per second) and `radial` (m/s). A list rather than fixed modules, so an effect can combine several forces of one type and a later type does not change the format.
- Each force has a centre, an axis, a strength range drawn once per particle and a curve over the life of the particle. The strength is drawn after every existing draw, and only when its minimum differs from its maximum.
- `attraction` and `vortex` add to the acceleration like gravity. `orbit` and `radial` move the position and leave the stored velocity alone, so drag, damping and the velocity curve do not change them. A negative `radial` stops at the centre.
- The angle of an orbit and the distance of a radial force use the exact integral of the curve over the step: they do not depend on the step rate. Accelerations keep the integration of gravity.
- Centre and axis are in the axes of the emitter and follow its current matrix in `World` simulation. The scale does not tilt the axis.
- An emitter with ground collision and a force is refused: the bounce is computed under a constant acceleration.
- `.particle` version 8 ([ADR-0406](0406-particles-blend-subtractively.md)), written only when one of its features is used.

## Consequences

- An emitter without a force keeps its particles bit for bit.
- An `attraction` overshoots its centre, since it is an acceleration; a negative `radial` converges without overshooting.
- A changing radius is an `orbit` and a `radial` force with a curve; a rise is a start velocity along the axis; a convergence is a shell shape and a negative `radial`. No force type is added for them.
- A centre placed on another entity is not covered. A later key can add it without changing the existing ones.
- No noise, no vector field, no falloff with distance.
