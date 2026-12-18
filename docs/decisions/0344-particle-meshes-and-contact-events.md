# ADR-0344: Particle meshes and contact events

- **Status**: Proposed
- **Date**: 2026-12-18
- **Source**: this chantier: [particle mesh and event execution plan](../tasks/particle-events-tasks.md), mandate D1–D3 and recommendations O1–O7 pending author approval.

## Context

At `a49b12fcc`, `ParticleRendererComponent` builds camera-facing quads, while the `.vfx` static mesh path can already preserve vertex colors. Particle initialization and integration live in `ParticleRuntimeModuleInterfaces.cs`; they have seeded continuous ranges but do not produce contact events. `VisualEffectRuntime.cs` samples anchor positions, not full joint poses, and cannot project each sample onto a ground plane. The `.particle` and `.vfx` readers have version gates. [ADR-0324](0324-visual-effect-assets.md) defines timing, anchors and ownership; [ADR-0337](0337-visual-effect-editor-workspace.md) defines a non-executable System Overview and Inspector-driven editing.

Unreal's [Niagara Renderers](https://dev.epicgames.com/documentation/en-us/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine) and [CPU Event Handlers](https://dev.epicgames.com/documentation/en-us/unreal-engine/events-and-event-handlers-in-niagara-effects-for-unreal-engine) are precedents for separating rendering from simulation and spawning in response to a particle event. Unity's [Collision module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysCollisionModule.html) offers a plane mode, and its [Sub Emitters module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysSubEmitModule.html) offers birth, collision and death triggers.

## Decision

The following is proposed, not authority to change code or assets:

- Add a mesh mode to the CPU particle system: one shared catalogued static model per emitter, with vertex colors, optional texture, and particle position, uniform size, orientation and color/opacity. Use the existing static effect render path where applicable, keeping the sorted order of mixed particle packets. No entity or material per particle.
- Add seeded uniform samples over a finite arithmetic progression for initial mesh yaw, per-axis initial velocity additions and collision perturbations. Use the existing generator and unbiased range reduction for the new settings only. Do not change the legacy draw sequence when the settings are absent.
- Extend `.vfx` element anchors with opt-in rigid bone pose and ground projection. Compose the offset in its selected basis, then project the resulting point onto a world-horizontal plane. Read once at each element activation or refresh while following. World-space particles take the current emission pose at birth and do not follow later motion. Leave cutscene, camera and sound contracts unchanged.
- For world-space particles, an optional point-plane test resolves the first entering crossing in an advance. Bounce with normal restitution, tangential retention and sampled perturbation. An optional positive contact limit ends the particle on that contact; the contact position and ordinal are still available to the event consumer. Stationary support is not a new impact on each advance.
- Dispatch typed birth, contact and death events inside the owning `.particle` instance. Capture event data before a particle slot can be reused; drain it in stable order after the ordinary emitter advances and before bounds and rendering. Children are at age zero in the same advance. A contact that ends the parent can trigger contact and then death. Event-only targets have stable identifiers; no chains or cycles. Enforce capacity deterministically and count rejected births. Reuse bounded buffers without allocations per particle or advance.
- Use additive settings with neutral defaults; propose `.particle` v3 and `.vfx` v2 with backward-reading migration/defaults, without bulk rewriting old assets. Edit settings in the existing Inspectors, including existing gravity and simulation space; project any new group in System Overview without introducing data links.

## Consequences

The owner clock remains authoritative, and assets that omit the new options retain their existing behavior. Reproducibility requires the same seed, poses, time inputs and asset order, not equivalent trajectories across different time inputs. A legacy executable must reject new versions rather than silently play an incomplete effect. The preview and runtime use the same particle logic.

Preallocated event and render storage, asset lifetime, mesh draw ordering and world/local transforms must be verified by tests and a catalogued demo. The first implementation does not solve general geometry collisions, add a GPU particle backend or turn the editor graph into a program.
