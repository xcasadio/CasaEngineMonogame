# Plan agent IA — Remplir un polygone sans `DrawSolidPolygon` (triangulation sans allocation) — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/mgui-polygon-triangulation-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-07.md).

- **Sujet** : remplir un polygone (`FillPolygon`) et un rectangle en mode primitives (`FillRectangle`) sans allocation dans les deux backends, en remplaçant `PrimitiveDrawing.DrawSolidPolygon` de MonoGame.Extended par une triangulation propre (point ouvert O16 du plan de suite du zéro allocation).
- **Période** : 2026-11-17 (demande, approbation, exécution et clôture)
- **Branche** : `chantier/mgui-polygon-triangulation` (moteur depuis `main` `4dda85ca`, MGUI depuis `develop` `492c5be2`)
- **Fusion** : fusion en avance rapide dans `develop` (MGUI) et `main` (moteur) à la demande de l'auteur, non poussées ; validation sur moteur `baabd183` et MGUI `98bf9edf` ; hash des commits de fusion : non précisé dans le plan
- **ADR produites** : aucune dans `docs/decisions` ; ADR MGUI 0038 (triangulateur, sous-module MGUI)
- **Documents** : `MGUI/Docs/rendering-architecture.md` (section « Triangulation d'un polygone rempli »), sous-module MGUI

## Résultat

T1.1 à T1.4 sont ✅. `PolygonTriangulator` (`MGUI.Shared/Rendering/`, classe publique scellée) porte l'algorithme de `Triangulator.Triangulate` avec tampons gardés et un chemin rapide convexe : 72 921 polygones comparés, 0 écart. `DrawTransaction` (MGUI) et `CasaLegacyShapeRenderer2D` (moteur) envoient les mêmes sommets au lot que `DrawSolidPolygon` (preuve par lecture des champs privés du `PrimitiveBatch`). Octets par appel : triangle 376 / 424 avant, flèche 928 / 952, concave 992, ellipse de 32 segments 3968 / 4248, `FillRectangle` en primitives 552 ; 0 après partout. `MGUI.Tests` 4006 et `CasaEngine.Tests` 6129 verts, aucun sauté ; `verifier` CONFIRMED ; smoke à l'œil validé par l'auteur.

## Décisions

- D1 : plan demandé par l'auteur le 2026-11-17 ; sans ADR.
- D2 : plan approuvé, P1 à P6 compris, chemin convexe sous preuve d'identité ; ADR MGUI 0038.
- P1 : même algorithme que `Triangulator.Triangulate`, preuve entrée par entrée ; ADR MGUI 0038.
- P2 : `PolygonTriangulator` public scellé, une instance par transaction ou rendu, sans état statique ; ADR MGUI 0038.
- P3 : `FillRectangle` en primitives par le même triangulateur sur quatre sommets gardés ; sans ADR.
- P4 : polygone de deux sommets délégué à `DrawSolidPolygon`, vide ou nul lève comme avant ; sans ADR.
- P5 : tampons qui grandissent sans rétrécir ; ADR MGUI 0038.
- P6 : `StrokePolygon` et `CreateTriangulatedClipGeometry` hors du plan ; sans ADR.
- E1 à E8 : règles d'exécution, forme de l'API (ADR MGUI 0038), `MGUI.Shared` sans `PrimitiveBatch` ni `GraphicsDevice` (test d'architecture), collection xunit non parallèle, preuve par réflexion des champs privés du lot, délégation des deux sommets, vérification CONFIRMED, clôture ; sans ADR hors la forme de l'API.

## Restes à faire et points ouverts

- Hors plan (P6) : `StrokePolygon` et `CreateTriangulatedClipGeometry` allouent encore ; le triangle de `MGRatingControl` et une partie de `MGHighlightBorderBrush` gardent du LINQ (traités ensuite par `mgui-draw-nonalloc-finish-tasks.md`, source : rapport de tri).
- Avis P4 reportés de T1.3 : (A1) `PrimitiveBatchProbe.Compare` sans `finally` pour remettre le compteur ; (A2) la sonde dépend des noms de champs privés de MonoGame.Extended 6.1.1 et échoue bruyamment à une montée de version ; (A3) polygones du vérificateur non passés par le backend du moteur.
- Non vérifié : pixels des polygones du vérificateur (sommets seulement) ; NaN au-delà du nombre de triangles ; aucun contrôle à l'œil par le vérificateur.
- Push à faire par l'auteur, MGUI d'abord (source : rapport de tri).
- Hors périmètre : retirer MonoGame.Extended des deux dépôts.
