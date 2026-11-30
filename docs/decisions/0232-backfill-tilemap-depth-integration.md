# ADR-0232: TileMap 2D depth integration plan, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/tilemap-depth-integration-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/tilemap-depth-integration-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan covered a modern and progressive handling of 2D depth so that characters and entities integrate into a TileMap world without being attached to `TileMapComponent`. All nine tasks are done (2D sorting foundations `RenderSortKey2D`, `depth.*` metadata of TileMap layers, `DepthSortable2DComponent`, optional sort key in `SpriteRendererComponent`, consumption by `StaticSpriteComponent` and `AnimatedSpriteComponent`, exposure by `TileMapLayerData`, update of `RPGDemo`, final validation). The summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Goal: modern and progressive handling of 2D depth, so that characters and entities integrate into a TileMap world without belonging to `TileMapComponent`, without breaking chunking and without relying only on `z_offset`.
- **E2**: 2D sorting foundations: comparable sort key (`RenderSortKey2D`), minimal enums of render pass and sort mode, helpers without allocation per frame, tests of the lexicographic order and of the stable tie-break.
- **E3**: TileMap depth metadata `depth.*` for layers and object layers, read from the existing custom properties without breaking `z_offset`, with defaults compatible with the current assets.
- **E4**: Depth component for entities (`DepthSortable2DComponent` or equivalent) exposing `RenderPass`, `SortingLayer`, `OrderInLayer`, `Elevation`, `SortAnchorLocal`, `LocalSortOffset`, `StableId`; computes a `RenderSortKey2D` from the world position and the `RenderFrame` when available; fields loaded from JSON with defaults.
- **E5**: `SpriteRendererComponent` accepts an optional sort key in addition to the historical `z`; existing overloads kept; sorting by the modern key when it is provided, otherwise the historical behavior by `z`.
- **E6**: `StaticSpriteComponent` and `AnimatedSpriteComponent` consume `DepthSortable2DComponent`, with a fallback identical to the current behavior if the component is absent.
- **E7**: TileMap preparation: depth metadata exposed from `TileMapLayerData`, default mapping of the existing layers to the fixed passes (coded or documented), static chunk rendering kept for the fixed layers.

## Consequences

- `z_offset` and the historical `z` behavior are kept; the modern sort key applies only where provided, and entities without `DepthSortable2DComponent` keep the current behavior.
- Fixed layers keep static chunk rendering.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/tilemap-depth-integration-plan.md`.
