# ADR-0533: A mesh or model asset chosen on a component in a world is loaded at once

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: task of 2026-12-26, agreed by the author (a Skinned Mesh given a model must show at once)

## Context

`SkinnedMeshComponent.SkinnedMeshAssetId` and `StaticModelComponent.StaticModelAssetId` took effect only in `InitializeWithWorld`. A component added to an entity and then given an asset showed nothing until the world was opened again. The remote command `property.set` was affected for both components, the Inspector for the skinned mesh (the Static Model inspector called `InitializeWithWorld` itself), and so was code running during a game.

## Decision

- On a component that is in a world (between `InitializeWithWorld` and `Detach`), setting the asset id loads the asset at once; the static model also rebuilds its generated parts. `Guid.Empty` removes what was shown. This follows ADR-0524 for the static sprite.
- An asset that cannot be loaded is logged, and the component keeps the asset and the id it had.
- Outside a world, the setter only keeps the id, as before.
- A skeleton with fewer joints than a constraint names disables that constraint, as a reload does (ADR-0515).

## Consequences

- The editor, undo and redo, and game scripts need no other call after setting the id.
- Choosing the same id again returns at once and allocates nothing.
- A constraint disabled by a smaller skeleton stays disabled, also after undo.
- The current animation of the previous mesh is not carried over to the new one.
- A script that sets an id that cannot be loaded on every frame tries the load and logs on every frame.
