# ADR-0472: A particle emitter chooses its texture filter

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-particle-texture-filter/design.md` (decisions 1 to 5); plan approved on 2026-12-23 under the mandate of the author

## Context

- The particle renderer always read the texture of a quad with `SamplerState.LinearClamp`. A pixel art image drawn larger than its size was blurred, and no setting could change it.
- Particles are drawn in batches that share a render state. A new state must be compared there, or two emitters would share the wrong one.
- The particle format has a version, and older files must keep loading unchanged.

## Decision

- The renderer settings of an emitter carry `TextureFilter`, a `ParticleTextureFilter`: `Linear`, the default, or `Point`. They are the shared `SamplerState.LinearClamp` and `SamplerState.PointClamp` of MonoGame. An enumeration, not a boolean, so that another filter can be added without a change of the format.
- The filter belongs to the render state of a batch: two emitters with different filters are never drawn in one batch. The sort order of the particles does not change.
- An emitter in `Mesh` mode refuses `Point`: the filter of a mesh comes from the material of its model. A trail always uses `Linear`.
- The key `texture_filter` of the renderer node is written only when it differs from `Linear`, and the file then has version 9 (version 8 until `main` was merged, which had taken that number). The key in a file of a lower version, or an unknown value, is refused with its path.

## Consequences

- Files, saves and pictures without the setting do not change.
- Emitters with different filters that mix in the sort order give more batches.
- With `Linear`, a cell of a flipbook can bleed into its neighbour; `Point` avoids it at the normal size.
- There are no mipmaps: a small particle drawn with `Point` can shimmer. The default stays `Linear`.
- The particle editor does not show the setting yet (task 2.1 of the change).
