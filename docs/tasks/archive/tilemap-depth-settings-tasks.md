# Plan agent IA — Faire agir `TileMapDepthSettings` au rendu (étapes 4 et 5) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/tilemap-depth-settings-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : faire agir au rendu les propriétés `depth.*` des couches de tilemap analysées par `TileMapDepthSettings` (étapes 4 et 5 de la migration décrite dans `docs/engine/tilemaps-gestion-profondeur.md`).
- **Période** : chantier ouvert et terminé le 2026-09-07 (révisions 2 et 3, clôture et vérification CONFIRMED le même jour).
- **Branche** : `chantier/profondeur-tilemap-etapes-4-5`.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [tilemaps-gestion-profondeur.md](../../engine/tilemaps-gestion-profondeur.md) mis à jour (T4.1).

## Résultat

Quatre tâches ✅ (T1.1, T2.1, T3.1, T4.1). `RenderPassDepthOffset.DeriveDepthOffset` et `TileMapLayerData.HasDepthMetadata` plient la passe dans le Z des couches fixes chunkées (`GetLayerRenderZOffset`, culling aligné) ; les couches `UsesDynamicSort` soumettent chaque tuile à la file triée (`DrawDynamicSortedLayerTiles`) ; avertissements de chargement pour les `depth.*` non compris. Suite moteur 1618/1618, tests du projet consommateur 815 inchangés, les deux solutions à 0 erreur ; vérificateur CONFIRMED sur les 484 `.tileMap` réels (sans métadonnée, bit-identique) ; capture RPGDemo confirmée contre le moteur d'avant.

## Décisions

- D1, D2, D6, D7 (et P1, P5) : passe repliée dans le Z des couches fixes, tri tuile par tuile pour `UsesDynamicSort`, absence de métadonnée à l'identique, prédicat sur la clé brute, sans ADR.
- D3 (P2), D5 (P4) : étape 6 hors périmètre, fixture RPGDemo, sans ADR.
- D4 (P3) : seul l'avertissement de chargement est livré, la moitié « erreur » est reportée, sans ADR.
- E1 à E5 : drapeau transporté par la copie de travail, deux sites de culling alignés, `DeriveDepthOffset`, détails du tri dynamique, détails des diagnostics, sans ADR.
- E6 à E9 : méthode de capture, mise à jour du document, plafond de relecture, Z = 0,3 périmé du pion du joueur, sans ADR.

## Restes à faire et points ouverts

- D4 : confirmation de l'auteur non écrite dans le plan ; moitié « valeur invalide, erreur de chargement » reportée (mécanisme à décider).
- Hors périmètre : étape 6 (`SpawnAsEntity` et `EmitsSortableObjects` restent morts), étape 7 (ponts et escaliers), étape 8 (scène de démonstration).
- Avis reportés : [V-A1] `depth.sortAnchor*` non validé en valeur ; [V-A2] une couche sans `name` n'avertit jamais (quatre couches sans nom dans la carte des démos) ; [V-A3] dalle de culling dérivée d'un Z non utilisé (sans effet) ; [V-A4] `LastVisitedChunkCount` non incrémenté par le chemin dynamique.
- [T4-a] Z = 0,3 périmé du pion du joueur dans `Projects/RPGDemo/DefaultWorld.world` : correction du contenu à faire à part si l'auteur le veut.
