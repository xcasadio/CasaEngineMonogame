# ADR-0460: A particle is born with its curves

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: this chantier: branch `fix/particle-birth-curves`; fix requested by the author on 2026-12-25

## Context

- The size, the colour, the intensity and the opacity of a particle are its start values times `SizeOverLifetime`, `ColorOverLifetime` and `AlphaOverLifetime`. Only an update applied the curves: a birth wrote the start values alone.
- `Update(dt)` ages a particle in the call it is born in, so its birth was not drawn. `Step` ([ADR-0351](0351-visual-effect-assets.md)) keeps it at the age 0 for the whole step of its birth, 1/15 s at 15 steps per second: a particle that grows from nothing, or fades in, was drawn at its full size and opacity for that time. So were the particles born from an event ([ADR-0371](0371-particle-meshes-and-contact-events.md)) and those of `Emit`, in both playbacks, until the next update.
- The guide documented it: the capture of the fire preset showed the first particle white, "not yet the gradient".
- Other engines:
  - Unity computes the current size and colour from the start value and the curves when they are read ([`GetCurrentSize`, `GetCurrentColor`](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.Particle.html)): there is no state without the curves.
  - Godot applies them at 0 in the `start()` of its particle shader, with the function that `process()` calls ([source, 4.3](https://github.com/godotengine/godot/blob/4.3-stable/scene/resources/particle_process_material.cpp)).
  - Niagara lets the emitter choose: `RunUpdateScript` and `Interpolation` run the update script for a particle that has just spawned, `NoInterpolation` skips it on the first frame ([`ENiagaraInterpolatedSpawnMode`](https://dev.epicgames.com/documentation/unreal-engine/API/Plugins/Niagara/ENiagaraInterpolatedSpawnMode)).

## Decision

- A particle is born with the values its curves give at the age 0. The birth and the update call one function, `FixedParticleEmitterRuntimeModules.ApplyLifetimeCurves`.
- There is no option to keep the start values at birth, and no change of the `.particle` format.

## Consequences

- The box, the packets and the ribbons read these values, so they are right from the birth on, in `Local` and `World` space and in every render mode.
- Without a curve, or with curves that start at 1, a particle is the same to the bit. No random draw is added or moved, and nothing is allocated.
- Effects whose curves do not start at 1 are drawn differently at the step of a birth: a `.vfx` on a director of fixed steps, the preview of a `.particle` in the editor (60 steps per second), the children of an event and the particles of `Emit`. No file is converted. An effect tuned with a flash at the birth loses it: give its curve a first key of that value.
- A particle whose size or opacity starts at 0 shows nothing at the step of its birth. The preview of the editor, which pauses on the first visible particle, then pauses on a later step (the next one for the fire preset).
- In a playback by steps, a particle whose life is one step is drawn at the age 0 only: when its size or its opacity starts at 0, it is never seen. No sample of the repository has such a particle.
- The samples whose drawing changes, at the step of a birth only. Every other `.particle` and `.vfx` of `Projects/` is drawn as before.
  - `SampleProject`, in the preview of the editor only, since the demos play them continuously: `Converge_Radial`, `DustTrail_Minimal`, `FireLoop_Minimal`, `Halos_CameraPlane`, `Inhale_Attraction`, `Lines_StretchedGradient`, `Rain_Stretched`, `Ring_Orbit`, `SmokePuff_Minimal`, `Spiral_OrbitRadial` and `Whirl_Vortex`.
  - `SkinnedAnimationSample`, five `.particle` and the nine `.vfx` that play them:

    | `.particle` | `.vfx` |
    |---|---|
    | `AnchorAxesHdrSparks` | `AnchorAxesHdr` |
    | `AnchorPathComet` | `AnchorPath` |
    | `CameraFrameSparks` | `CameraFrame` |
    | `PreviewSparks` | `AnchorDraws`, `AttachPointSpark`, `HandSparkPreview`, `SkinWalkSparks` |
    | `ProjectedDust` | `ParticleContacts`, `RenderClockImpact` |

- The other modules needed no change. The frame of the flipbook and the motion that aligns a particle were already read at the age 0. The rotations, the velocity, the damping and the forces are integrated over a duration, which is zero at a birth.
