Branche `fix/mirrored-body-and-video-sprites` depuis `46653bf93`. Demande de l'auteur du 2026-12-24.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## 1. Corrections

- [x] ✅ 1.1 Volumes des sprites animés à échelle négative ou nulle. Validation : tests rouges avant (6 cas, puis l'animation en pause).
- [x] ✅ 1.2 Composants de collision à échelle négative ou nulle. Validation : 7 tests rouges avant.
- [x] ✅ 1.3 Corps des tuiles à échelle nulle. Validation : 3 tests rouges avant.
- [x] ✅ 1.4 Sprite vidéo en miroir. Validation : 2 tests graphiques rouges avant.
- [x] ✅ 1.5 Rotation des parties d'une animation composée en miroir. Validation : test graphique rouge avant ; aucune partie tournée dans les .anim2d de D:\development\repo.
- [x] ✅ 1.6 Relecture B1 : corps d'un sprite tourné sous un parent en miroir, statique et animé. Validation : 6 tests rouges avant.
- [x] ✅ 1.7 Relecture N4 : volumes d'un sprite animé en miroir, sprite racine de son entité compris. Déjà corrigé par 1.1 ; sondes de la relecture ajoutées aux tests.
- [x] ✅ 1.8 Relecture N2 et N3 : un corps statique créé en retard suit l'échelle ; boîte tournée sous un parent à échelle nulle. Validation : 2 tests rouges avant.
- [x] ✅ 1.9 Relecture N5 et N6 : tests du culling, du drapeau remis, du seuil et de l'échelle locale. Tests ajoutés : sprite tourné vu de dos placé ailleurs, drapeau remis, seuil, échelle locale.
- [x] ✅ 1.10 Relecture N1, N8 et ADR : ADR-0458, ADR-0457, documentation. Validation : `openspec validate --all` 41/41.
- [x] ✅ 1.11 Compilations et tests ciblés. 2026-12-24 : les deux solutions et le projet de test à 0 erreur ; tests ciblés Rendering, Physics, Scene, TileMap, Animation, Video et Sprite : 5701 réussis sur 5701, graphiques compris, sans autre hôte de test ; `openspec validate --all` 41/41. Pas de suite complète.
- [x] ✅ 1.12 Seconde relecture N1 : le suivi de l'échelle survit à la désactivation et au rechargement. Validation : 3 tests rouges avant.
- [x] ✅ 1.13 Seconde relecture N5 : test d'une fixture tournée sur X ou Y. Le code était juste.
- [x] ✅ 1.14 Seconde relecture N2, N3, N4 : limites écrites, documents à jour. Validation : `openspec validate --all`, contrôle des documents.
- [x] ✅ 1.15 Compilations et tests ciblés.
  - 2026-12-24 : les deux solutions et le projet de test à 0 erreur ; tests ciblés Rendering, Physics, Scene, TileMap, Animation, Video et Sprite : 5705 réussis sur 5705, graphiques compris, sans autre hôte de test ; `openspec validate --all` 41/41. Pas de suite complète.

## Intégration

2026-12-24, branche `integration/play-modes-alundra-sprites`, sur `1718af9ce` (origin/main `e931aea1d` compris). Les ADR de ce chantier sont devenues 0457 et 0458 ; en mode face caméra, le miroir est gardé (ADR-0452 amendée, décision de l'auteur). Les deux solutions et le projet de test à 0 erreur ; suite complète par `run-test-groups.sh` : 19 299 réussis sur 19 299, 0 ignoré, tests graphiques compris (groupe Diagnostics vide), pics de 18 objets USER et 17 objets GDI ; `openspec validate --all` 51/51 ; contrôle des documents sans écart.

## Points ouverts
