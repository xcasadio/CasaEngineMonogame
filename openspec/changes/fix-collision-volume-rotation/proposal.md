## Why

La rotation propre d'un volume rectangle (`Collision2d.Rotation`) est lue, sauvée et éditable, mais n'est appliquée ni aux corps, ni aux dessins de collision, ni à l'import Tiled. Décision de l'auteur du 2026-12-24 : « 1 centre / 2 ne change rien » — elle est appliquée autour du centre du volume ; une carte de tuiles vue par la tranche hors écran reste comme elle est (point clos).

## What Changes

- Le corps d'un volume rectangle d'un sprite ou d'une tuile est tourné autour de son centre : `Rotation` en degrés, sens horaire sur l'image telle qu'elle est dessinée. Un miroir ou un retournement simple inverse le sens ; deux le conservent.
- Les dessins de collision (debug des sprites, surcouche des sprites et surcouche Collisions de l'éditeur de carte) montrent le volume tourné.
- L'import Tiled lit `rotation` (degrés, horaire, autour du coin haut gauche) et convertit la position pour que le volume tombe au même endroit que dans Tiled.
- Rotation nulle : rien ne change.

Relevé du 2026-12-24, en lecture seule (dépôt `Projects/` et `CasaEngine.Demos/`, ff7, ff9, RacingGame, dbz-legends-decomp, convertisseur Alundra ; les volumes trouvés hors de ce dépôt sont des copies des exemples du moteur, pas des données propres à ces jeux, qui n'ont aucun `.sprite` à eux) : 10 595 volumes 2D lus (`orientation`), aucun non nul ; aucun objet de collision Tiled tourné ; les 9 307 volumes 3D des keyframes d'animation n'ont aucune rotation. Aucune donnée existante ne change de collision.

Les volumes des keyframes d'animation (`.anim2d`) sont des `ColliderFixture` avec leur propre rotation 3D (`local_rotation`), hors de ce changement.

## Capabilities

### New Capabilities

- `collision-volumes`: placement des volumes de collision rectangulaires des sprites et des tuiles.

### Modified Capabilities

## Impact

`Collision2d` (membre public ajouté), `SpriteCollisionHelper`, `StaticSpriteComponent`, `TileMapComponent`, `SpriteRendererComponent`, `Renderer2DComponent`, `TiledMapImporter`, `TiledTileCollision`, `EditorAssetImportService`, `EditorSpriteOverlayRenderer`, `TileMapEditorPanel`. Aucun format changé.

## Documentation Impact

Guides moteur (tuiles, sprites/physique), guides éditeur (sprite, carte de tuiles), ADR-0443. Aucun tutoriel, capture ni exemple : aucun contenu du dépôt n'a de volume tourné.
