# ADR-0241: TileMap depth settings applied at render time, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-07, opened and finished the same day, revisions 2 and 3)
- **Source**: `docs/tasks/archive/tilemap-depth-settings-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/tilemap-depth-settings-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan made the render honor the `depth.*` properties of tilemap layers parsed by `TileMapDepthSettings` (steps 4 and 5 of the migration described in `docs/engine/tilemaps-gestion-profondeur.md`). Four tasks are done (T1.1, T2.1, T3.1, T4.1) and the verifier returned CONFIRMED on the 484 real `.tileMap` files; the summary does not state a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D1**: Fixed layers: the pass enters the Z, `zOffset` stays the fine separator, `Layers` is never reordered. A layer with `depth.*` metadata (D7) that stays chunked is drawn at `translation.Z + DeriveDepthOffset(RenderPass) + zOffset`, `DeriveDepthOffset` pure, monotonic, exactly 0 for `YSortedWorld`. `SortingLayer`, `OrderInLayer` and `Elevation` are not consumed for chunked layers (non-static tiles are queued and flushed after all the batches).
- **D2**: A layer is sorted tile by tile if and only if `UsesDynamicSort` (`depth.sortMode` set or `depth.ySort = true`), whatever its role: the explicit sort request takes precedence over the role. It leaves the chunked path, each tile is submitted with a `RenderSortKey2D` at the coplanar Z `translation.Z` (mechanism of `AddSortedOverlayTile`), with the `TileCellFlags` carried over into `SpriteEffects`; on the rotated path `DrawWithWorldMatrix`, the layer is drawn flat with a single warning.
- **D4**: The residue of step 1 enters the work, shrunk to its safe half (revision 3, to be confirmed by the author): any `depth.*` property that is not understood gives a load warning, once, with layer name and key, the default applying. The "invalid value, load error" half required by the document is postponed: no value is invalid today (each reader silently falls back to its default), and a load failure shared by the 483 maps of the port and the editor import requires a decision on the mechanism (exception or logged error with fallback) and on the effect on the existing content.
- **D6**: The absence of metadata reproduces exactly the current order (array order, `zOffset`), a test pins it on the values.
- **D7**: Predicate "carries metadata": at least one key of `TileMapLayerData.CustomProperties` starts with `depth.`, computed once at load and memorized on the layer; only the raw key counts (`TileMapDepthSettings` has no presence indicator); the 483 maps of a consuming project depend on it.
- **P1**: Participation of chunked layers in the global order: routes (a) derived scalar Z, (b) sorted queue without chunking, (c) nothing changed; recommendation (a) for fixed layers and (c) for the others, decided in D1 and D2.
- **P3**: The residue of step 1 enters the work (recommendation), decided in D4.
- **P5**: The absence of `depth.*` reproduces the current order and a test pins it (recommendation), decided in D6.
- **E1**: Revision 3: `HasDepthMetadata` is carried (or recomputed) by `CreateWorldWorkingCopy` (the working copy that the component draws never calls `Load`); the Z test runs on a working copy.
- **E2**: Revision 3 / T1.1: the two culling sites (`GetRenderedLayerWorldZRange` and `GetBoundingBox`, the latter feeding the world spatial index) apply the same Z derivation through `GetLayerRenderZOffset`, otherwise the tilemap entity could be culled entirely.
- **E3**: T1.1: `DeriveDepthOffset(RenderPass2D)` static, pure, monotonic, negative before `YSortedWorld`, positive after, minimal step of 1 between neighboring passes (any `zOffset` of the content being below 1); no draw order array.
- **E4**: T2.1: guard of `GetLayerRenderZOffset` = `HasDepthMetadata && KeepsStaticChunking && !UsesDynamicSort`; tiles submitted by `SpriteRendererComponent.DrawSprite(..., in RenderSortKey2D, ...)` with the explicit scissor overload (`Rectangle.Empty`); `Logs.WriteWarning` warning once per layer on the rotated path (`HashSet<int>` per component cleared in `InitializeWithWorld`).
- **E5**: T3.1: four warning cases (unrecognized key, enumeration value outside the enumeration, non-integer value, non-boolean value), once per (layer, key) at load, through an additive overload taking the layer name (the old signature stays silent, `TileMapObjectLayerData` untouched); twelve keys and not eleven; `depth.sortingLayer` never warns (it hashes any string); the `sortAnchor*` trio is recognized but not validated in value.

## Consequences

- Layers without `depth.*` metadata keep the current order exactly, pinned by a test.
- The "invalid value, load error" half of step 1 is postponed by this plan; it needs a separate decision on the mechanism and on the effect on existing content.
- Culling and bounding box use the same Z derivation as drawing (`GetLayerRenderZOffset`).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/tilemap-depth-settings-tasks.md`.
