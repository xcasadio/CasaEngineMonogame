# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. **Aucune tâche ne commence avant l'accord de l'auteur**, y compris sur les cinq choix de `design.md`. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; tests graphiques en série.

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter le décalage de suivi à la projection de `PerspectiveCameraComponent`, à côté de `PictureOffset` (design, décision 2), et le faire lire à `EditorCameraFrustum`. Validation : projection identique au bit près sans composant ; décalage total ; cache de la matrice ; lecture dans et hors d'une portée de rendu. Les deux builds, tests des caméras. Commit : `feat(rendering): let a component shift the picture of a perspective camera`
- [ ] ⏳ 1.2 Écrire `PictureFollowCameraComponent` : cible, décalage, bords, calcul (design, décisions 1, 3 et 4). Validation : chaque bord, le coin, la fenêtre plus grande que le décor, 4:3, 16:9 et 21:9, `PictureOffset`, `PictureScale`, caméra inclinée, point derrière la caméra, cible absente, détruite, renommée ; clés invalides ; aller-retour de sauvegarde ; clone ; zéro allocation. Build runtime, tests ciblés. Commit : `feat(scene): follow an entity by shifting the picture of the camera`
- [ ] ⏳ 1.3 Ajouter les changements en jeu et la transition (design, décision 5). Validation : coupe, `Linear`, `Ease`, `Damp` refusée, cible mobile, remplacement, pause et échelle du temps, deux cadences, désactivation et réactivation. Build runtime, tests ciblés. Commit : `feat(scene): blend the picture follow between targets`
- [ ] ⏳ 1.4 Donner l'image aux pistes et aux plans, puis la rendre (design, décision 6). Validation : piste seule, pilotée et calée sur une vidéo ; plan ; plan qui remplace une piste ; fin, arrêt, échec, remplacement ; dernier intervalle dessiné ; les deux horloges. Build runtime, tests des cutscenes et des caméras. Commit : `feat(cutscenes): let tracks and shots take the picture from the follow`

## 2. Éditeur

- [ ] ⏳ 2.1 Montrer le suivi dans l'aperçu et dessiner les bords (design, décision 8). Validation : ajout du composant, inspecteur, annulation, enregistrement sans valeur calculée, aperçu, vue pilotée, coins du rectangle. Build éditeur, tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): show the picture follow and its bounds`

## 3. Démo et documentation

- [ ] ⏳ 3.1 Ajouter à `Projects/PerspectiveCameraSample` un monde où le suivi fait défiler le décor, et la documentation de `proposal.md`. Le jeu d'exemple change de cible avec et sans transition, et montre plusieurs tailles de fenêtre. Validation : exemple lancé, captures par le jeu lui-même, `python -I Tools/check_docs.py --strict` ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(scene): document and demonstrate the picture follow`

## 4. Fin

- [ ] ⏳ 4.1 Les deux builds complets ; la suite entière par `Tools/test-resources/run-test-groups.sh`, sans autre `testhost` sur la machine ; `openspec validate add-picture-follow-camera --strict` ; relecture indépendante. Validation : sorties et verdict notés ici. Commit : `docs(openspec): record the final checks of the picture follow`

## Workflow follow-up

- Recette de l'auteur : exemple et éditeur.
- ADR-0609 de `Proposed` à `Accepted`, puis `openspec archive add-picture-follow-camera`.
