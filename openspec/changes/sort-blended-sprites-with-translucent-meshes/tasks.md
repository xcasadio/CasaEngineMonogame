# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2026-12-31, branche `fix/translucent-meshes-over-sprites`, à la suite de `draw-translucent-meshes-after-opaque-sprites`. Accord de l'auteur le 2026-12-31, « oui » à Q1, Q2 et Q3. Code dans `feat/common-translucent-sort`, partie de la tête de l'option A. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour 1.5. Tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 (petite) Donner à toute la file des sprites la suite de critères de `design.md`, § 2 : clé, `translucent` en dernier, puis `draw_order` (Q2) et profondeur dans la vue, ou Z et `draw_order`, puis soumission. Validation : tests d'ordre sans carte graphique, écrits d'abord, dont un mélange des trois familles soumis dans plusieurs ordres et une position non finie ; tests de sprites existants verts. Fait le 2026-12-31 : 10 cas neufs de plus, dont les 720 ordres de soumission d'un mélange des trois familles, et autant avec des positions non finies. Groupes `Rendering` 2 852 et `TileMap` 217 réussis, 0 échec, 0 ignoré.
- [x] ✅ 1.2 (petite) Transmettre `translucent` aux sprites à clé de tri. Ne dépend d'aucune question. Validation : tests du composant, test graphique de la profondeur non écrite, ordre entre sprites à clé inchangé. Fait le 2026-12-31 : 62 tests du composant, 28 tests graphiques de l'ordre et 42 tests de la file réussis, 0 échec.
- [x] ✅ 1.3 (petite) Traiter comme `translucent` un sprite sans clé mélangé. Validation : tests du composant ; tests graphiques de la régression 1, d'un film et d'une particule derrière le sprite ; tests de sprites et de films verts. Fait le 2026-12-31 : 67 tests du composant et 31 tests graphiques réussis, 0 échec, dont le film, la particule et la ligne 3D. Un test existant change d'attendu : à Z égal, les sprites opaques passent avant les mélangés (`Static_WithADrawOrder_AtEqualZ_…`).
- [x] ✅ 1.4 (moyenne) Fusionner la plage commune des sprites et la file translucide des maillages, en une et en deux résolutions. Validation : tests graphiques écrits d'abord, rouges pour « maillage devant un sprite mélangé » ; tests de l'ADR-0570 réécrits et cités ; tests des appelants de `FlushRenderers` verts. Fait le 2026-12-31 : groupe `Rendering`, 2883 réussis, 0 échec. Test de l'ADR-0570 réécrit : `ATranslucentSprite_IsDrawnOverTheMesh_BehindItOrInFrontOfIt` devient `ATranslucentSprite_AndTheMesh_AreDrawnFromTheFarthest`.
- [x] ✅ 1.5 (petite) Couvrir les voisins (film, `Overlay`, `HideTransparent`, `LinearHdr`, éditeur, image d'un effet) et mesurer le coût : 200 sprites et 200 maillages alternés, avant et après, appels de dessin et allocations. Validation : ces tests, les groupes `Rendering`, `Video` et `Effects`, chiffres notés ici. Fait le 2026-12-31 : 200 sprites et 200 maillages alternés coûtent 400 appels de dessin, comme sans alternance, et pas une allocation de plus. Groupes `Rendering` 2 887, `Video` 452 et `Effects` 1 173 réussis, 0 échec, 0 ignoré. Temps processeur mesuré ensuite (`design.md`, § 8) : inchangé sans alternance ; 0,44 ms → 1,03 ms pour 200 sprites et 200 maillages parfaitement alternés.

## 2. Démo

- [ ] 🧪 2.1 (petite) Compléter `TranslucentDrawOrderDemo` : la plaque de droite passe devant puis derrière le sprite mélangé. Validation : captures de la démo aux deux instants ; captures avant et après de `ColorPipelineDemo` et des mondes des cinq premières lignes du relevé (`design.md`, § 7), identiques ou comparées à l'œil quand ils sont animés. Reste 🧪 jusqu'à la recette de l'auteur. Validation du 2026-12-31 : à 1 s la plaque de droite est devant le sprite mélangé et passe par-dessus ; à 3 s elle est derrière et passe dessous. Avant et après, au même pas de temps fixe : `ColorPipelineDemo`, `DrawOrderWorld` (2 instants), `CameraWorld` (2), `SpriteWorld` (4), `LiveWorld` (24) et `VideoSpriteWorld` (3) sans un pixel différent. `RandomWorld` tire ses délais au hasard : comparé à l'œil, même aspect. Reste la recette de l'auteur.

## 3. Documentation

- [x] ✅ 3.1 (petite) Mettre à jour les pages de « Documentation Impact », les lignes de statut des ADR amendées si l'ADR-0571 est acceptée, et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate sort-blended-sprites-with-translucent-meshes --strict`. Fait le 2026-12-31 : neuf pages mises à jour, tutoriel relu sans changement à faire, `check_docs --strict` 0 violation, changement valide. Les lignes de statut des ADR amendées attendent l'acceptation de l'ADR-0571.

## 4. Intégration

- [x] ✅ 4.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici. Fait le 2026-12-31 : relecture approuvée avec réserves, toutes traitées ; sur `6ab365ad4`, qui contient `d49afe9d4`, les deux solutions compilent et la suite complète passe, 42 groupes, 22 753 tests, aucun échec, aucun test ignoré. Le commit qui note ce résultat ne change que ce fichier.

## Suites (hors de ce plan)

- Particules, faisceaux et traînées dans l'ordre commun, un système à la fois (Q3) : juste après ce changement, car Q1 les fait passer devant un sprite mélangé plus proche. Plan écrit : `sort-particle-effects-with-translucent-objects` (ADR-0590).
- Film dessiné comme une image opaque qui teste et écrit la profondeur.
- Priorité de tri sur les composants de maillage.
- Réduire le coût des sprites et des maillages translucides alternés en profondeur : ne poser qu'une fois par vue les constantes que chaque série de sprites repose. Aujourd'hui, environ 3 à 4 µs par maillage placé entre deux sprites (`design.md`, § 8). Gain non mesuré ; refaire la même mesure avant et après.

## Points ouverts

Aucun. Q1, Q2 et Q3 ont leur réponse (`design.md`, « Open Questions »).
