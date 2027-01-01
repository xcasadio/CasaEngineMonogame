# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/flipbook-hold-plan`. Rien ne démarre sans l'accord de l'auteur. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Runtime

- [ ] ⏳ 1.1 (petite) Ajouter les images nommées à la définition, et rendre `frames` facultatif avec elles : lecture, copie, écriture et état sans suite, ensemble. Validation : tests « Données » et « Hasard » de `design.md`, écrits d'abord ; un fichier sans `images` enregistré à l'octet près ; les deux builds.
- [ ] ⏳ 1.2 (petite) Ajouter `ShowTextureFlipbookImage`, `GetTextureFlipbookImage` et la reprise par `Play` et `Restart`. Validation : tests « État » et « Pixels », écrits d'abord ; images sans image tenue identiques au bit près, par empreinte entre le commit de départ et le nouveau ; aucune allocation par `Update`.

## 2. Cutscene

- [ ] ⏳ 2.1 (moyenne) Ajouter l'action `SetTextureFlipbook` : type, lecture, écriture, validation, exécution, rôle, et sa présence dans l'éditeur de cutscene (catalogue, résumé, timeline, listes de textures et d'images tirées du monde d'aperçu). Validation : tests « Action », retour en arrière de l'aperçu compris ; tests existants du catalogue et des propriétés ; les deux builds.
- [ ] ⏳ 2.2 (moyenne) Dessiner l'image tenue au pas de l'horloge de rendu (O4). Validation : tests « Pas de rendu », écrits d'abord ; la suite garde sa cadence ; tests existants des horloges de rendu verts.

## 3. Éditeur

- [ ] ⏳ 3.1 (moyenne) Ajouter `SkinnedMeshComponentEditor` et sa section « Texture flipbooks » : tous les champs, la graine, les vignettes, l'historique. Validation : tests « Inspecteur » ; les champs actuels du modèle restent visibles ; monde enregistré, rouvert et identique ; capture de la section. Reste 🧪 jusqu'à la recette de l'auteur.

## 4. Démo

- [ ] ⏳ 4.1 (petite) Étendre la démo des flipbooks : un personnage cligne, tient une image, puis reprend, par une cutscene ; un second cligne sans changer. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.

## 5. Documentation

- [ ] ⏳ 5.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-held-flipbook-image --strict`.

## 6. Intégration

- [ ] ⏳ 6.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.

## Points ouverts

- **O1** à **O4** de `design.md` attendent la réponse de l'auteur. Le plan applique la recommandation : images nommées, image gardée après la cutscene, pas de `.sprite`, dessin au pas. Si O4 est refusée, la tâche 2.2 disparaît et la limite est écrite dans la documentation.
