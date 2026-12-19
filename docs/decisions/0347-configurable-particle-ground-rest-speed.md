# ADR-0347: Configurable particle ground rest speed

- **Status**: Proposed
- **Date**: 2026-12-19
- **Source**: [Particle ground rest speed plan, D1 and T1.1](../tasks/particle-rest-speed-tasks.md)

## Context

[ADR-0344](0344-particle-meshes-and-contact-events.md) places a particle in support when its outgoing vertical speed is at most the gravity change over the full step. This can suppress a weak but positive rebound and its later `Contact` event.

## Decision

- Add optional `collision.rest_speed` in world m/s on the horizontal ground module. Compare the stored outgoing Y speed after restitution, jitter and the clamp to zero, before remaining gravity and the `VelocityOverLifetime` movement multiplier. At or below the threshold the particle enters support, not death. Explicit zero preserves positive rebounds; omission keeps the entire historical path.
- In explicit mode keep the discrete move when it ends above the plane. When it loses separation, use the analytical normal flight under vertical gravity. A return within the remaining time holds the particle at the landing point and retains the impact velocity, independently of damping and the next step's forces.
- Keep at most one contact per particle per step. Consume a retained return at the start of the next live step, so delivery can lag by one step. Lifetime expiry takes priority and discards a pending return. A terminal contact precedes death and does not draw jitter.
- Write `.particle` v4 only for an explicit setting (including zero), v3 for existing extended settings and editor IDs, and v2 otherwise. Read v1 through v4; reject the new field in an older schema. Explicit migration rewrites both headers in memory; normal saving always selects the minimum version.

## Consequences

Old assets keep their simulation and serialized output. A v3 reader rejects assets that require the new behavior rather than silently using the automatic threshold. Callers that inline `ParticleEffectAsset.CurrentVersion` must rebuild to see the new maximum; callers that query `CanMigrate` use the running engine's version policy. No `.vfx` schema change or event buffer expansion is required.
