# ADR-0548: A directional force pushes particles, with the same result at any step rate

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: [OpenSpec change `add-particle-directional-force`](../../openspec/changes/add-particle-directional-force/design.md)

## Context

The forces of an emitter ([ADR-0439](0439-particle-forces.md)) act around or towards a centre or an axis. Only the gravity pushes in one direction, without a curve and without a range per particle. Its axes are those of the world in `World` simulation and those of the emitter in `Local` simulation, so neither a wind in a `Local` emitter nor a jet that follows a `World` emitter can be written.

Modern engines have this force: Force over Lifetime with a `Space` in Unity ([manual](https://docs.unity3d.com/Manual/PartSysForceOverLifeModule.html)), `Acceleration Force` and `Linear Force` in Niagara ([reference](https://dev.epicgames.com/documentation/en-us/unreal-engine/particle-update-group-reference-for-niagara-effects-in-unreal-engine)), a fully directional attractor in Godot ([attractors](https://docs.godotengine.org/en/stable/tutorials/3d/particles/attractors.html)).

The gravity, the attractions and the vortices move a particle by the velocity at the end of each step. Under 10 m/s² for 1 s, that is 5.33 m at 15 steps per second and 5.08 m at 60, instead of 5 m.

## Decision

- `simulation.forces` has a fifth type, `directional`: an acceleration in m/s² along `axis`, with the strength range and the curve of the other forces. It has no centre.
- `space` gives the axes of the direction: `local`, those of the emitter, or `world`. Only this type reads it.
- `local` means the axes of the emitter at the current step, as for the other forces, not at the birth of the particle. In `World` simulation they turn with the emission; the scale does not tilt them and a mirror mirrors them.
- `world` in a `Local` simulation goes through the inverse of the matrix of the emitter at each step, so the acceleration seen in the world is the one written under any rotation, scale or mirror. An emitter with a scale of zero has no inverse: the force does nothing.
- The position is exact: the excess of the end-of-step velocity is taken out with an exact moment of the curve. With a ground collision it is not, because the bounce relies on the integration of the gravity.
- The gravity, the attraction and the vortex keep their integration, so that no existing effect moves.
- `.particle` version 10, written only when an emitter has a directional force. No file of this branch has version 9: a published branch that is not merged yet uses that number for another key.

## Consequences

- An effect without this force keeps its particles and its file bit for bit.
- A gravity and a directional force of the same value do not end at the same place at a low step rate.
- The result is exact without a drag, a damping, a velocity curve that varies, a ground or an emitter that turns. With one of them it converges with the step rate: under a constant force from rest with a drag of 1, the distance after 1 s is 7.4 % short of the exact one at 15 steps per second, and 1.9 % at 60.
- In `Local` simulation the velocity already gained belongs to the emitter: it turns and grows with it, even under a `world` force.
- The direction is not random, and there is no noise and no falloff.
