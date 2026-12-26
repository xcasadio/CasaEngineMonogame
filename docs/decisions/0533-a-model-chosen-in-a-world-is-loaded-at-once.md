# ADR-0533: A mesh or model asset chosen on a component in a world is loaded at once

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: task of 2026-12-26, agreed by the author (a Skinned Mesh given a model must show at once)

## Context

`SkinnedMeshComponent.SkinnedMeshAssetId` and `StaticModelComponent.StaticModelAssetId` took effect only in `InitializeWithWorld`. A component added to an entity and then given an asset showed nothing until the world was opened again. The remote command `property.set` was affected for both components, the Inspector for the skinned mesh (the Static Model inspector called `InitializeWithWorld` itself), and so was code running during a game.

## Decision

- On a component that is in a world (between `InitializeWithWorld` and `Detach`), setting the asset id loads the asset at once; the static model also rebuilds its generated parts. `Guid.Empty` removes what was shown. This follows ADR-0524 for the static sprite.
- An asset that cannot be used is logged with its file name, and the component keeps the asset and the id it had. The setter throws nothing for it. This covers an asset that cannot be loaded, a model whose parts cannot be built, and a skinned mesh that lacks the texture of one of the texture flipbooks of the component: entering a world refuses the whole entity for that last one, so the component must not be left holding such a mesh.
- An asset whose catalog file is not a `.model` (skinned mesh) or a `.staticModel` (static model) is refused before it is loaded, so it is not left in the cache under another type.
- Outside a world, the setter only keeps the id, as before.
- A choice never rewrites the material slot overrides of a static model. The component keeps a copy matched to the chosen model, which is drawn and shown; going back to the previous model finds the overrides whole. Editing an override after a choice first writes the matched names and numbers on the overrides. Entering a world matches them as before.
- The history entry of a choice keeps a copy of the overrides as they were and puts it back on undo, before the previous model is set. Without it, undoing a choice and then an edit would leave the slot names of the chosen model on the overrides, and the previous model would show materials on other parts. A script that changed the overrides after the choice, outside the history, loses that change on undo.
- A skeleton with fewer joints than a constraint names disables that constraint, as a reload does (ADR-0515).

## Consequences

- The editor, undo and redo, and game scripts need no other call after setting the id.
- A refused choice adds no history entry, in the Inspector and by remote control. `property.set` and `entity_asset.set_property` answer with an error that gives the reason, which the component keeps in `AssetRefusal`. The editor reads the value back for these two settings only; every other setting is recorded as before.
- The Inspector lists only `.model` assets for a skinned mesh and only `.staticModel` assets for a static model.
- The skinned mesh has no saved setting that a choice rewrites. A constraint disabled by a smaller skeleton stays disabled in memory (constraints are not saved).
- Choosing the same id again returns at once and allocates nothing.
- The current animation of the previous mesh is not carried over to the new one.
- A script that sets an id that cannot be loaded on every frame tries the load and logs on every frame.
