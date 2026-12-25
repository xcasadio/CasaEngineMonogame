# ADR-0515: A model is reloaded in place by evicting its cached instances

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-model-reimport/design.md` (D6)

## Context

A reimport writes new files for a model that the open worlds and documents already show. `AssetContentManager.Replace` counts the holders of the old and of the new instance together and never disposes the old one, so a replaced model would keep its images, clips and GPU buffers for the life of the editor. Reloading the whole open world would lose unsaved changes.

## Decision

- `CasaEngineGame.ReloadModelAssets(ids)` takes the listed assets, and every cached asset made of one of them, out of the cache, each with the count of its own holders. When a texture or an image is among them, every cached static model is included.
- A cached asset is made of another when it names its id (model, texture, material) or holds its instance (a clip or a retarget profile and its skeleton).
- The new assets are loaded before any component changes: the evicted ones that someone holds, and the changed images, textures and materials, whose loading errors are otherwise only logged. When a load fails, the old instances are put back and stay in use, and so are the compiled materials, which are only set aside until then.
- The components of the current world and of the worlds of the views are initialised again (static models, skinned meshes, mesh particles). Placement and chosen materials stay; the current clip starts over.
- A component that cannot take its new model is left without one and the error is logged; the others are reloaded. A bone constraint on a joint the new skeleton lacks is disabled.
- After a texture or a material changed, the models that were not replaced resolve their materials again. The holds of the old compiled materials are given back at the next `CollectUnreferenced`, so that a holder the reload did not reach draws an old texture rather than a freed one until then.
- An evicted instance is freed once nobody holds it. A replaced static model then releases its vertex and index buffers.
- The open editor documents that depend on a reloaded file read it again. A static model document with unsaved changes (history included) keeps its copy and only resolves its materials again, as do the documents that do not depend on the files.
- The reload is not called during Play: the sleeping edit world is not reloaded and would keep materials whose old textures are freed.

## Consequences

- A holder that was not refreshed keeps the old model. It keeps it alive as long as it holds a handle; a material kept without a handle may lose its texture at the next collection, as after any other reload of a material.
- An animation graph in progress is not restarted.
- The reload is an operation between two frames; it allocates and is not for gameplay.
- Reloading the whole open world was rejected: unsaved changes would be lost.
