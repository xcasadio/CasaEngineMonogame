# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2026-12-29, branche `fix/translucent-meshes-over-sprites`. Lancé par l'auteur le 2026-12-31, sur `origin/main` `9e2c23d70` (`feat/effect-captures` comprise), fusionnée dans la branche. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour 1.3. Tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 (petite) Calculer la coupure de la file des sprites dans `FillVertices` et ajouter les deux vidages par intervalle à `SpriteRendererComponent`. Aucun appelant : aucune image ne change. Validation : tests sans carte graphique de la coupure (file vide, tout opaque, tout mélangé, mélangé avant opaque, sans profondeur au début, au milieu et à la fin, entrées à clé) ; tests de sprites existants verts. Fait le 2026-12-31 : `FlushOpaque` et `FlushFrom`, 10 cas de coupure et deux files mêlées, 169 tests de sprites réussis, 0 échec.
- [x] ✅ 1.2 (moyenne) Dessiner la file translucide au rang des sprites dans `DefaultViewPipeline.FlushRenderers`. Validation : tests sur un vrai périphérique, écrits d'abord et rouges pour « devant un sprite opaque » et « devant un sprite découpé » : les six cas du tableau de `design.md`, en statique et à squelette, en alpha et en additif ; vue sans maillage translucide identique ; aucune allocation. Fait le 2026-12-31 : 15 tests neufs, rouges avant pour « devant » ; 426 tests des appelants de `FlushRenderers` réussis, 0 échec. L'allocation est comparée au même dessin sans coupure : le vidage d'un maillage translucide allouait déjà avant ce changement (72 octets lus), la coupure n'ajoute rien.
- [x] ✅ 1.3 (petite) Couvrir les voisins par des tests : voile ; film à ses deux places ; sprite mélangé sans `translucent` (régression 1) ; sprite mélangé à clé de tri, où `translucent` est sans effet ; sprite `translucent` avant un sprite opaque à clé (régression 2) ; moteur ajouté ; un seul test en `LinearHdr` ; `LayeredIntegerFit` ; `OverlayViewPipeline` ; image de `SceneCaptureService`. Validation : ces tests, et les groupes `Rendering`, `Video` et `Effects`. Fait le 2026-12-31 : 12 tests neufs, 27 en tout pour l'ordre. Correction désactivée, 18 des 27 échouent ; remise, les 27 réussissent. Groupes `Rendering` 2842, `Video` 452, `Effects` 1173 réussis, 0 échec, 0 ignoré. Les deux solutions compilent, 0 erreur.

## 2. Démo

- [x] ✅ 2.1 (petite) Ajouter une démo : un grand sprite opaque en décor, un sprite découpé, un sprite `translucent`, et un maillage translucide qui passe devant et derrière chacun. Validation : démo lancée et capturée ; captures avant et après de `ColorPipelineDemo` et de `TextureFlipbookBoneAttachmentDemo`, identiques. Reste 🧪 jusqu'à la recette de l'auteur. Fait le 2026-12-31 : `TranslucentDrawOrderDemo`, capturée plaques devant et derrière. Avec le moteur d'avant la correction, les plaques disparaissent sur le damier ; avec la correction, elles se voient. `ColorPipelineDemo` : fichiers identiques avant et après. `TextureFlipbookBoneAttachmentDemo` est animée par l'horloge : comparée à l'œil, seule la pose diffère. 182 tests des démos et du menu réussis, 0 échec. Recette de l'auteur faite le 2026-12-31.

## 3. Documentation

- [x] ✅ 3.1 (petite) Mettre à jour les pages citées dans « Documentation Impact », la ligne de statut de l'ADR-0163 si l'ADR-0570 est acceptée, et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate draw-translucent-meshes-after-opaque-sprites --strict`. Fait le 2026-12-31 : `check_docs.py --strict` 0 violation, `openspec validate --strict` valide. La ligne de statut de l'ADR-0163 attend l'acceptation de l'ADR-0570.

## 4. Intégration

- [x] ✅ 4.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici. Fait le 2026-12-31 : relecture indépendante, option A approuvée. Suite complète sur `c5140e3fe`, qui contient `origin/main` `9466fe476` : 42 groupes, 22 532 tests réussis, 0 échec, 0 ignoré. `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` compilent, 0 erreur. Les commits qui suivent `c5140e3fe` ne touchent que des documents.

## Suites (hors de ce plan)

- Tri commun des sprites mélangés et des maillages translucides (option B) : changement `sort-blended-sprites-with-translucent-meshes`.
- Transmettre `translucent` aux sprites à clé de tri.
- Film en `LayeredIntegerFit` : il passe après tous les sprites opaques, donc devant ceux qui devraient le couvrir (lu dans le code, non mesuré) ; le fond de vue (`view_background`) l'évite.

## Points ouverts

Aucun. **O1** et **O2** ont reçu leur réponse le 2026-12-31 (`design.md`).
