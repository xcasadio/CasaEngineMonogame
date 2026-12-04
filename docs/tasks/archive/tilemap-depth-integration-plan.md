# Plan agent IA - Profondeur TileMap et integration des entities — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/tilemap-depth-integration-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : gestion moderne et progressive de la profondeur 2D pour intégrer personnages et entities à un monde TileMap, sans les rattacher à `TileMapComponent`.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun produit ou mis à jour d'après le plan (il cite [tilemaps-gestion-profondeur.md](../../engine/tilemaps-gestion-profondeur.md) comme source des contraintes).

## Résultat

Les neuf tâches sont ✅. Fondations de tri 2D (`RenderSortKey2D`, enums de passe et de mode de tri, tests), metadata `depth.*` des layers TileMap, `DepthSortable2DComponent`, clé de tri optionnelle dans `SpriteRendererComponent`, consommation par `StaticSpriteComponent` et `AnimatedSpriteComponent` avec fallback identique, exposition des metadata par `TileMapLayerData`, mise à jour de `RPGDemo` et validation finale (build `CasaEngine.Launcher`, tests pertinents).

## Décisions

- E1 à E3 : objectif (profondeur progressive, chunking préservé), fondations de tri, metadata `depth.*` lue sans casser `z_offset`, sans ADR.
- E4 à E7 : composant de profondeur d'entity, clé optionnelle dans `SpriteRendererComponent`, sprites routés avec fallback, préparation TileMap avec chunk statique conservé, sans ADR.
- E8, E9 : mise à jour de `RPGDemo`, règles d'exécution (commit par tâche, pas de binaires générés), sans ADR.

## Restes à faire et points ouverts

- Aucun.
