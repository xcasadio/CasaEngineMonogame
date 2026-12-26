# ADR-0524: A static sprite keeps the chosen asset

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: lost component settings (branch `fix/component-settings-leftovers`)

## Context

The Inspector writes `StaticSpriteComponent.SpriteAssetId`. The component did not load the sprite when the id changed, and the save writes the name of the loaded sprite (`spriteDataName`) only, so the chosen image was neither shown nor saved. The asset catalog does not enforce unique names: `AssetCatalog.Get(name)` returns one of the assets of that name.

## Decision

- Setting `SpriteAssetId` on a component that is in a world loads the sprite of that asset; `Guid.Empty` removes it.
- `spriteDataName` stays the key of the sprite. The optional key `sprite_asset_id` is written only when the name alone does not give the chosen asset back; on load it wins over the name when the catalog knows it.

## Consequences

- Files written before this decision load as before, and a sprite whose name is unique is saved as before.
- A file with `sprite_asset_id` read by an older version of the engine shows the asset found by name.
- A sprite whose name becomes ambiguous after the save keeps only its name until the world is saved again.
