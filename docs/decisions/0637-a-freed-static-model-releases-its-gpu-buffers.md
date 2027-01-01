# ADR-0637: A freed static model releases its GPU buffers

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/release-graphics-memory-and-allocations/tasks.md` (task 1.4, question Q2), from the retrodocumentation audit (S13-D5); the author's answer of 2027-01-01.

## Context

`CollectUnreferenced`, at a world change, frees the assets nobody holds. `StaticModel.Dispose` only gives back the texture handles, so the vertex and index buffers of a freed static model stayed in graphics memory until a finalizer ran. Measured: 256 MB of abandoned buffers were still there 90 seconds later. `RiggedModel.Dispose` already releases its buffers.

## Decision

- The asset manager releases the vertex and index buffers of a static model wherever it frees it: at the collection, for a replaced instance and when a loader is removed. `StaticModel.Dispose` is unchanged.
- A mesh that another model of the same manager also holds, cached or replaced, keeps its buffers.
- A released mesh has no buffers (`null`) and the model is no longer initialised, so a holder that kept the instance uploads them again at its next `Initialize`, and the draws skip it meanwhile.

## Consequences

- The buffers of a world left behind are released at the next world change, like the other assets: the collection runs before the old world is cleared, so what it holds is still held at that moment.
- A code that keeps a catalogued `StaticModel` after giving its handle back, and does not initialise it again, no longer sees it drawn. The asset cache already treated such a model as held by nobody and released its textures.
- Buffers a code made itself (`StaticModel.CreateFromPrimitive`, never registered) are not concerned: the manager never frees them.
- No public API changes.
