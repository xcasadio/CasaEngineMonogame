# ADR-0375: Particle billboard render pivots

- **Status**: Proposed
- **Date**: 2026-12-19
- **Source**: [Particle billboard pivot plan, D1 and P1–P3](../tasks/particle-billboard-pivot-tasks.md#decisions-verrouillees)

## Context

The billboard and sprite render modes draw a quad centered on the drawn particle position. Sub-emitters start children at the event position ([ADR-0371](0371-particle-meshes-and-contact-events.md)), and the existing camera bias only slides the draw along the view ray. A contact spark can need its bottom edge on the contact point without moving the simulated particle.

## Decision

- Add optional `renderer.billboard_pivot` to `.particle` assets, with finite numeric `x` and `y`. It locates a point of the unflipped cell relative to its center, in signed fractions of its current width and height, positive right and up. `(0, -0.5)` anchors the bottom edge. Do not allow nonzero pivots in Mesh mode.
- Anchor that point at the drawn position after camera bias. Mirror the pivot coordinates with the UVs, rotate the quad about the anchor, and scale the offset with the current size. Keep packet position, sort distance, simulation and event data unchanged. Expand live world render bounds only for active pivots; leave the no-particle authoring fallback unchanged.
- Write v5 only for a nonzero pivot. Treat signed zero as zero, omit the key, and keep the existing minimum v2–v4 policy ([ADR-0374](0374-configurable-particle-ground-rest-speed.md)). Reject the key below v5.

## Consequences

Old assets keep the same serialized data and vertex math when the setting is absent or zero. A v4 reader rejects v5 instead of silently drawing an incorrectly anchored quad. The setting applies to every frame in the flipbook and does not change the texture or create a per-frame pivot. Unity's [particle renderer](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystemRenderer-pivot.html) also uses size fractions; [Niagara](https://dev.epicgames.com/documentation/en-us/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine#sprite-renderer) uses UV coordinates with `(0.5, 0.5)` at the center.
