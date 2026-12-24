## Why

Défauts voisins de `fix-static-sprite-mirror-and-zero-size`, relevés à la lecture, que l'auteur demande de corriger (2026-12-24). Chacun est d'abord prouvé par un test rouge ; un défaut sans test rouge n'est pas corrigé.

1. Les corps des volumes d'un sprite animé lèvent `ArgumentException` à échelle négative ou nulle (prouvé).
2. Les composants de collision lèvent la même exception (prouvé).
3. Les corps des tuiles la lèvent à échelle nulle (prouvé).
4. Un `VideoSpriteComponent` en miroir ne serait pas dessiné (à prouver).
5. La rotation d'une partie d'animation composée en miroir ne serait pas inversée (à prouver ; données existantes à examiner avant de corriger).

La relecture de la première branche ajoute : le corps d'un sprite tourné sous un parent en miroir tourne à l'envers de l'image ; un corps statique créé en retard reste à la taille d'alors ; une boîte tournée créée sous un parent à échelle nulle reste mal dimensionnée ; des tests manquent.

## What Changes

- Sprite animé et composant de collision : la taille d'un corps est la valeur absolue de l'échelle, les fixtures sont mises en miroir comme l'image, et il n'y a pas de corps tant que la taille est nulle.
- Carte de tuiles : pas de corps tant que la taille est nulle.
- Sprite vidéo en miroir : dessiné des deux côtés.
- Partie tournée sous un seul miroir : rotation inversée.

## Capabilities

### New Capabilities

- `mirrored-bodies-and-images`: corps et images sous une échelle négative ou nulle.

### Modified Capabilities

## Impact

`ColliderFixture` (méthode interne ajoutée), `AnimatedSpriteComponent`, `StaticSpriteComponent`, `SpriteCollisionHelper`, `PhysicsBaseComponent`, `TileMapComponent`, `VideoSpriteComponent`. Aucune API publique ni aucun format changé. Effet sur les jeux : sous un parent en miroir, les volumes d'un sprite animé décalés par rapport à la racine passent du côté de l'image.

## Documentation Impact

- Engine: `docs/engine/sprites.md`, `docs/engine/animation2d.md`, `docs/engine/physics-and-collision.md`, `docs/engine/tilemaps.md`, `docs/engine/video-guide.md`, `docs/engine/static-sprite-component.md`, `docs/engine/collision-2d-3d-architecture.md`, selon ce que chacun dit des échelles.
- Editor: aucun (aucune interface changée).
- Architecture: `docs/architecture/physics-and-collision.md`, `docs/architecture/sprites.md`.
- Tutorials: aucun.
- ADR: ADR-0458.
- Screenshots: aucune.
- Examples: aucun.
- Documentation validation: `openspec validate --all`, contrôle des liens et des index.
