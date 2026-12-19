# ADR-0346: Independent particle spawn velocity frames

- **Status**: Accepted
- **Date**: 2026-12-19
- **Source**: [Particle spawn frame plan, decisions O1–O4](../tasks/particle-spawn-frame-tasks.md#points-ouverts)

## Context

A `.vfx` particle element can place its emitter at an entity or joint. Its placement also sets the axes for world-space initial velocity and mesh orientation. An effect may need to emit from an animated hand while using body axes to aim, without rotating the birth point or mesh with those axes.

## Decision

- Add optional `velocity_frame` to a `particles` element. `VisualEffectParticlesElement.VelocityFrame` takes an `EffectVelocityFrameData`: entity name or `$role`, optional `child_path` and `bone`, and `follow` (default `true`). The frame supplies rigid rotation only. The element's `anchor` keeps its own independent `follow`, placement and mesh orientation.
- Read the sources from the logical pose before particle advancement. Activation requires valid reads for both on the same step. Once active, each followed source keeps its last valid value on loss, warns once, and resumes on recovery without blocking the other.
- Rotate the sampled shape direction and additive initial velocity of ordinary `World` emitters. Reject ordinary `Local` emitters on opt-in elements. Event-target emitters retain their existing behavior. Leave `.particle` assets, live particles, and elements without the field unchanged.
- Write `.vfx` version and schema version `3` only when a frame is present; otherwise write the existing minimum version `1` or `2`. Accept versions `1` through `3` and reject use of this field below `3`.

## Consequences

One reusable `.particle` can be aimed differently by different `.vfx` elements. A frame supplies neither translation nor motion of its source. The editor preview uses one stand-in hierarchy; effects requiring independent entities must be verified in an actual world or demo.
