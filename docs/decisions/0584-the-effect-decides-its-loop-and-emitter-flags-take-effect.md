# ADR-0584: The effect decides its loop, and a disabled or always visible emitter is honoured

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [the plan](../../openspec/changes/repair-world-and-entity-state/design.md), D5 to D7, approved by the author on 2026-12-31 (findings S19-D7 and S19-D8 of [the particle review](../audits/retrodoc-review-particles.md))

## Context

`ParticleSystemComponent.Looping` was `true` by default and written into every emitter when the runtime was built, so the loop authored in the effect had no effect in a world. `ParticleEmitterDefinition.Enabled` and `ParticleRendererModule.AlwaysVisible` were saved but read by nothing at runtime.

## Decision

- **Loop.** `ParticleSystemComponent.LoopingOverride` replaces `Looping`: `null` (default) lets each emitter follow its definition, `true` or `false` is imposed on every emitter. The file key is `looping_override`, written only when set; `looping` is no longer written. An old `looping: false` is read as `false`; an old `looping: true` is read as `null`, because it cannot be told apart from the former default. The inspector offers "From effect", "Loop" and "Once".
- **Disabled emitter.** It keeps its place, so that sub-emitter indices do not move, but emits nothing, even when another emitter calls it.
- **Always Visible.** Every view draws the entity of such an effect, once, and the entity stays in the spatial index, so `World.QueryEntities` still returns it. The component tells the world at each update, so a setting changed while the game runs is followed and an effect carried by a child entity counts. The list of ADR-0573 was rejected: an entity in it leaves the index and queries lose it.

## Consequences

- Breaking change of the public API: `Looping` is removed.
- An old file that relied on `looping: true` to repeat a non-looping effect now plays it once.
- Other keys would not have served: reusing `looping` could not distinguish a chosen `true` from a written default.
