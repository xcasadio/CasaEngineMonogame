# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/flipbook-hold-plan`. Le 2027-01-01, l'auteur a accepté le plan et tous les choix recommandés (O1 à O5) ; le code est écrit sur `feat/flipbook-hold`, après fusion d'`origin/main` `d7474c7ac`. Les ADR-0648 et ADR-0649 sont `Accepted` : lot accepté par l'auteur sur images le 2027-01-01. La suite complète (tâche 6.1) est planifiée à part, pour tous les lots réunis. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 (petite) Ajouter les images nommées à la définition, et rendre `frames` facultatif avec elles : lecture, copie, écriture et état sans suite (décision 2 bis), ensemble. Validation : tests « Données » et « Hasard » de `design.md`, et chaque méthode sans suite dans les deux modes, écrits d'abord ; un fichier sans `images` enregistré à l'octet près ; les deux builds.
- [x] ✅ 1.2 (petite) Ajouter `ShowTextureFlipbookImage`, `GetTextureFlipbookImage`, la reprise par `Play` et `Restart`, et `SetTextureFlipbooks`, qui remplace la liste et refait le lien. Validation : tests « État », « Remplacement » et « Pixels », écrits d'abord ; images sans image tenue identiques au bit près, par empreinte entre le commit de départ et le nouveau ; aucune allocation par `Update`. Fait le 2027-01-01 : 688 empreintes de pixels (couleur, profondeur, ombre) identiques entre `79af2e688` et la tâche, sur la même machine.

## 2. Cutscene

- [ ] 🧪 2.1 (moyenne) Ajouter l'action `SetTextureFlipbook` : type, lecture, écriture, validation, exécution, rôle, échec réservé aux noms que la liste ne déclare pas (décision 4 ; le modèle sans la texture est testé en 3.1), et sa présence dans l'éditeur de cutscene (catalogue, résumé, timeline, listes de textures et d'images tirées du monde d'aperçu). Validation : tests « Action », retour en arrière de l'aperçu compris ; tests existants du catalogue et des propriétés ; les deux builds. Fait : tests ciblés 3539 réussis, deux builds à 0 erreur. Le retour en arrière de l’aperçu est testé depuis l’intégration (`CutscenePreviewSeekBackTests`) ; il reste à le voir dans l’éditeur (recette).
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.
- [x] ✅ 2.2 (moyenne) Dessiner l'image tenue au pas de l'horloge de rendu (O4) : tableaux de `SkinnedMeshRenderPose`, état attaché à part de celui du fondu, reprise par un geste. Validation : tests « Pas de rendu », écrits d'abord ; la suite garde sa cadence ; tests existants des horloges de rendu verts. Fait : 8 cas de « Pas de rendu » rouges avant le code, puis 2382 tests ciblés et 10 tests GPU des flipbooks réussis, deux builds à 0 erreur.

## 3. Définition partagée et édition

- [x] ✅ 3.1 (moyenne) Ajouter l'asset `.textureFlipbooks` et la référence du composant : type, chargeur, écriture, tenue, copie, et les règles d'une texture absente du modèle (décision 4). L'écriture ne produit jamais la référence et la liste ensemble. Validation : tests « Asset » de `design.md`, écrits d'abord ; un monde existant enregistré à l'octet près ; les deux builds. Fait : 9 tests « Asset » et 375 tests autour du modèle à squelette et de l’écriture JSON réussis, deux builds à 0 erreur.
- [ ] 🧪 3.2 (moyenne) Ajouter le document de l'asset : champs, listes, flipbook neuf, refus avec leur cause, historique, création depuis le navigateur de contenu. Validation : tests « Éditeur » de ces points ; asset enregistré, rouvert et identique. Reste 🧪 jusqu'à la recette de l'auteur. Fait : tests du document et de la création réussis, 6306 tests de l’éditeur sans GPU réussis, deux builds à 0 erreur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.
- [ ] 🧪 3.3 (petite) Ajouter au document le modèle d'aperçu, les vignettes et le signalement d'un rectangle hors de la texture. Validation : tests de ces points, avec et sans modèle ; capture. Reste 🧪 jusqu'à la recette de l'auteur. Fait : 11 tests du document réussis, deux builds à 0 erreur. La capture de l’éditeur reste à faire avec la recette.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.
- [ ] 🧪 3.4 (moyenne) Ajouter `SkinnedMeshComponentEditor` : asset cité, ouverture, graine, asset choisi à la place d'une liste, liste d'un monde changée en asset ; après l'enregistrement de l'asset, remplacer l'instance du cache, puis mettre à jour les mondes ouverts. Validation : tests de ces points, sans `Update`, second monde ouvert après l'enregistrement compris ; les champs actuels du modèle restent visibles. Reste 🧪 jusqu'à la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.

## 4. Démo

- [x] ✅ 4.1 (petite) Étendre la démo des flipbooks : un personnage cligne, tient une image, puis reprend, par une cutscene ; un second cligne sans changer. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01.

## 5. Documentation

- [x] ✅ 5.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-held-flipbook-image --strict`.

## 6. Intégration

- [ ] 🧪 6.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici. Fait le 2027-01-01 : relecture indépendante (un défaut au réimport d'un modèle et une allocation de chaîne, corrigés), les deux builds à 0 erreur, 4146 tests Flipbook et Cutscene hors GPU réussis. La suite complète est laissée au coordinateur, qui la planifie pour tous les lots réunis.

## Points ouverts

- **O1** à **O5** de `design.md` : acceptées par l'auteur le 2027-01-01, comme recommandé : images nommées, image gardée après la cutscene, pas de `.sprite`, dessin au pas, asset partagé.
