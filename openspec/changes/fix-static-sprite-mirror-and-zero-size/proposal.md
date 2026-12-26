## Why

Deux anciens défauts des sprites statiques, avec l'accord de l'auteur (2026-12-24) :

1. Un `StaticSpriteComponent` à échelle négative sur un axe n'est pas dessiné (`SpriteRendererComponent` élimine ses faces arrière) alors que son corps existe.
2. Un sprite statique à volume de collision créé avec une taille nulle sur un axe lève `ArgumentException` (`BepuShapeCache.ValidateScale`).

## What Changes

- Un sprite statique dont la matrice de dessin a un déterminant négatif est dessiné des deux côtés, avec le mécanisme des cartes de tuiles (ADR-0440). Il en va de même d'un sprite animé dont `Scale.X * Scale.Y` est négatif (même défaut, même mécanisme).
- Un sprite statique dont l'échelle locale est nulle sur un axe n'a pas de corps ; ses corps sont créés à la première mise à jour où les trois axes sont non nuls.
- Les autres sprites et appels de `SpriteRendererComponent` gardent leur culling.

Hors périmètre (relevé, non corrigé) : corps des sprites animés, des tuiles et des composants de collision à échelle nulle ou négative ; sprite vidéo en miroir ; rotation des parties d'une animation composée en miroir.

## Capabilities

### New Capabilities

- `sprite-mirror-and-size`: dessin des sprites en miroir et corps des sprites statiques de taille nulle.

### Modified Capabilities

## Impact

`SpriteRendererComponent` (membre interne renommé), `TileMapComponent`, `StaticSpriteComponent`, `AnimatedSpriteComponent`. Aucune API publique ni aucun format changé. Effet sur les jeux : un sprite dont l'échelle le mettait en miroir, invisible jusqu'ici, devient visible.

## Documentation Impact

- Engine: `docs/engine/static-sprite-component.md`, `docs/engine/sprites.md`.
- Editor: aucun (même rendu, aucune interface changée).
- Architecture: aucun.
- Tutorials: aucun.
- ADR: ADR-0457.
- Screenshots: aucune.
- Examples: aucun.
- Documentation validation: `openspec validate --all`, contrôle des liens et des index.
