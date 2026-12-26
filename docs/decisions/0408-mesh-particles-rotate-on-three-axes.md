# ADR-0408: Mesh particles rotate on three axes

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-mesh-particle-rotation`](../../openspec/changes/add-mesh-particle-rotation/design.md)

## Context

A mesh particle ([ADR-0371](0371-particle-meshes-and-contact-events.md)) takes the orientation of its emitter and a drawn yaw at birth, then never turns. Debris slides through the air and bounces without tumbling. Unity turns particles with an angular velocity per axis and a curve ([Rotation over Lifetime](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRotOverLifeModule.html)); Niagara has a `Mesh Rotation Force`, and its mesh renderer can face the velocity, the camera position or the camera plane ([ENiagaraMeshFacingMode](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/ENiagaraMeshFacingMode)).

## Decision

- In `Mesh` render mode, an emitter gives each particle a start rotation and an angular velocity, each drawn between a minimum and a maximum per axis, in the axes of its base orientation.
- `renderer.mesh_alignment` chooses the base orientation: `emitter` (default, as before), `velocity` (the forward axis of the model, `Vector3.Forward`, points along the actual velocity, orbit and radial forces included, from birth on) or `camera_plane` (the model takes the orientation of the camera of each view). The rotation of the particle is added to it. The camera law is shared with a `mesh` element of a `.vfx` that faces the camera.
- The three components of the angular velocity form one vector: its direction is the axis, its length the speed. The orientation is a quaternion, turned at each step by the speed times the duration of the step times the exact mean of an optional curve over the life of the particle. An optional exponential angular damping is in 1/s.
- `collision.angular_retention`, from 0 to 1 and 1 by default, multiplies the angular velocity at each ground contact. A particle that comes to rest stops turning.
- These settings are refused outside `Mesh` mode. The rotation of a quad in the plane of the screen does not change.
- The bounds of an emitter whose models turn or are aligned hold the sphere around each particle that contains its model in every orientation.
- `.particle` version 8 ([ADR-0438](0438-particles-blend-subtractively.md)), written only when one of its features is used.

## Consequences

- Existing mesh particles keep their orientation and random sequence.
- Not a rigid body: no inertia, no torque from the impact point, and the collision is still that of a point, so a tumbling mesh can cross the ground plane.
- The orientation is drawn at the step of the particle, as its position is ([ADR-0378](0378-visual-effects-drawn-at-the-render-time-of-their-clock.md)).
