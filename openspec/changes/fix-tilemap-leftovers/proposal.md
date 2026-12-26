## Why

Les relectures des correctifs de cartes en miroir (`c27f6f582` à `6d4092c0d`) laissent des défauts antérieurs : cadrage hors écran d'une carte tournée, `zOffset` non mis à l'échelle, corps d'une tuile retournée, calque trié absent hors écran, carte en miroir sur un seul axe invisible. Approbation de l'auteur du 2026-12-24 : « oui aux trois, pousse puis corrige toute la liste » (le push est fait par l'orchestrateur).

## What Changes

1. Hors écran, une carte tournée est cadrée sur la boîte englobante de ses coins.
2. Sur le chemin aligné, le `zOffset` d'un calque suit l'échelle Z, comme sur le chemin général.
3. Le volume rectangle d'une tuile retournée est retourné avec l'image, et les corps sont refaits quand les drapeaux changent.
4. Une carte en miroir dessine son calque trié et ses calques à tri dynamique.
5. Après un demi-tour autour de Y, la surface hors écran garde l'ordre des calques.
6. Une carte en miroir sur un seul axe est visible.

Hors périmètre : profil et profil de collision des volumes (D8), rotation diagonale et hexagonale non dessinées (D6).

Relevé du 2026-12-24 (dépôt, convertisseur Alundra, ff7, ff9, RacingGame, dbz-legends-decomp) : aucune carte de données d'échelle Z différente de 1, aucune tuile retournée, aucun volume de collision de tuile. En code, `CasaEngine.Demos/Demos/TileMap3dDemo.cs` met ses deux cartes à l'échelle 0,05 ; elles sont tournées, donc sur le chemin qui mettait déjà le `zOffset` à l'échelle : leur image ne change pas.

## Capabilities

### New Capabilities

- `tilemap-rendering` : dessin, surface hors écran et corps des cartes de tuiles en miroir, tournées ou retournées.

### Modified Capabilities

Aucune.

## Impact

`TileMapComponent`, `TileMapSurfaceComponent`, `SpriteRendererComponent` (membres internes seulement). Aucune API publique ni format d'asset modifié.

## Documentation Impact

- Engine : `docs/engine/tilemaps.md`, `rendering-2d-3d-spaces.md`, `tilemaps-gestion-profondeur.md` si elle décrit la règle changée.
- Editor : aucun.
- Architecture : `docs/architecture/tilemaps.md` si elle décrit la règle changée.
- Tutorials : aucun.
- ADR : un ADR pour les règles de dessin et de cadrage.
- Screenshots : aucune.
- Examples : aucun.
- Documentation validation : `openspec validate --all`, `check_docs_fast.py --strict`.
