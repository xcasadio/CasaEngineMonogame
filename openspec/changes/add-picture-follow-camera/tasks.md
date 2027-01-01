# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked. L'auteur a accepté le plan et les sept choix de `design.md` le 2027-01-01 ; l'ADR-0609 est `Accepted`, lot accepté sur images le même jour. Branche `feat/follow-camera`, sur `main` `d7474c7ac` : les fichiers de caméra et de cutscene cités n'ont pas changé depuis `f65e42c5a`. Rien n'est livré entre 1.2 et 1.4 : une cutscene y serait décalée. Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés par tâche ; tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 Ajouter le décalage de suivi à la projection de `PerspectiveCameraComponent`, à côté de `PictureOffset` (design, décision 2), et le faire lire à `EditorCameraFrustum`. Validation : projection identique au bit près sans composant ; décalage total ; cache de la matrice ; lecture dans et hors d'une portée de rendu ; un test qui échoue si `EditorCameraFrustum` ne lit que `PictureOffset`. Les deux builds, tests des caméras. Commit : `feat(rendering): let a component shift the picture of a perspective camera`
- [x] ✅ 1.2 Écrire `PictureFollowCameraComponent` : cible, décalage, bords, calcul (design, décisions 1, 3 et 4). Validation : chaque bord, le coin, la fenêtre plus grande que le décor, 4:3, 16:9 et 21:9, `PictureOffset`, `PictureScale`, caméra inclinée, point derrière la caméra, dès le départ et ensuite ; cible absente, détruite, renommée, remplacée par une entité du même nom, cachée, téléportée avec le rendu interpolé ; le dernier point suivi ne dépend pas du nombre de lectures, et une fenêtre qui change de forme garde ses bords ; cocher `has_bounds`, enregistrer, recharger ; maximum sous le minimum : avertissement et axe centré ; valeur non finie ; aller-retour de sauvegarde ; clone ; zéro allocation. Les deux builds, car l'éditeur montre et enregistre le composant ; tests ciblés. Commit : `feat(scene): follow an entity by shifting the picture of the camera`
- [x] ✅ 1.3 Ajouter les changements en jeu et la transition (design, décision 5). Validation : coupe, `Linear`, `Ease`, `Damp` refusée, cible mobile, remplacement, pause et échelle du temps, deux cadences ; logique à 30 pas par seconde et écran à 120 Hz pendant une transition et pendant son remplacement ; coupe jamais étalée ; défilement par le jeu puis retour, avec `PictureOffset` remis. Build runtime, tests ciblés. Commit : `feat(scene): blend the picture follow between targets`
- [x] ✅ 1.4 Donner l'image aux cutscenes, puis la rendre avec la pose d'avant (design, décision 6). Validation : piste, attente d'une seconde, seconde piste, sans aucun saut ; piste seule, pilotée et calée sur une vidéo ; `StartCameraTrack` qui survit à sa cutscene ; deux lectures sur la même caméra ; plan ; plan qui remplace une piste ; cutscene qui ne touche pas la caméra ; pose rendue avant `Ended`, et pose écrite par le jeu dans `Ended` ; caméra sans le composant : dernière pose gardée ; fin, arrêt, échec, remplacement ; dernier intervalle dessiné ; les deux horloges. Build runtime, tests des cutscenes et des caméras. Commit : `feat(cutscenes): let a cutscene hold the picture and the pose of a follow camera`

## 2. Éditeur

- [ ] 🧪 2.1 Montrer le suivi dans l'aperçu et dessiner les bords (design, décision 8). Validation : ajout du composant, inspecteur, annulation, enregistrement sans valeur calculée, aperçu, vue pilotée, coins du rectangle ; monde ouvert sans jouer, cible listée après la caméra, puis renommée, puis nom retapé. Build éditeur, tests ciblés ; 🧪 jusqu'à la recette de l'auteur. Commit : `feat(editor): show the picture follow and its bounds`
  - Note (2027-01-01) : vérifié dans l'éditeur par son contrôle à distance, sur une copie : ajout et retrait du composant, annulation, cible renommée puis nom retapé, décalage, bords, aperçu, enregistrement sans valeur calculée. Sélectionner le composant de suivi montre le cadre, les bords et l'aperçu de sa caméra. La vue pilotée n'a pas été lancée : elle demande un clic ; elle dessine avec la même caméra (lu dans le code). Reste la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.

## 3. Démo et documentation

- [ ] 🧪 3.1 Ajouter à `Projects/PerspectiveCameraSample` un monde où le suivi fait défiler le décor, et la documentation de `proposal.md`. Le jeu d'exemple change de cible avec et sans transition, et montre plusieurs tailles de fenêtre. Validation : exemple lancé, captures par le jeu lui-même, `python -I Tools/check_docs.py --strict` ; 🧪 jusqu'à la recette de l'auteur. Commit : `docs(scene): document and demonstrate the picture follow`
  - Note (2027-01-01) : tour de 24 s joué par le jeu lui-même et capturé par lui à 960×720, 1680×720 et 720×720, sans clic ni touche : suivi, arrêt aux bords, transition, coupe, plan puis retour. Les touches de l'exemple n'ont pas été essayées. Reste la recette de l'auteur : `dotnet run --project CasaEngine.Launcher -- Projects/PerspectiveCameraSample/PictureFollowSample.json`.
  Accepté sur images par l'auteur le 2027-01-01 ; reste à essayer devant le PC le mouvement de la caméra.

## 4. Fin

- [ ] 🧪 4.1 Les deux builds complets ; la suite entière par `Tools/test-resources/run-test-groups.sh`, sans autre `testhost` sur la machine ; `openspec validate add-picture-follow-camera --strict` ; relecture indépendante. Validation : sorties et verdict notés ici. Commit : `docs(openspec): record the final checks of the picture follow`
  - Note (2027-01-01) : sur `fbb3eac77`, les deux solutions compilent (0 erreur), 3583 tests ciblés passent (caméras, cutscenes, rendu interpolé, éditeur, architecture), le change est valide. Restent la suite entière, lancée à part, et la relecture indépendante.

- [ ] 🧪 4.2 Corrections après la relecture indépendante (approuvée) et le contrôle d'un jeu : temps d'une transition lancée pendant une mise à jour, bords pendant une transition, cutscenes enchaînées (design, décisions 5 et 6) ; tests ajoutés pour la cible détruite pendant une transition et l'annulation des bords dans l'éditeur. Validation : chaque correction a un test qui échouait avant. Commits : `fix(scene): start a picture blend with the update it is asked in` et `fix(cutscenes): keep the picture between two chained cutscenes`
  - Note (2027-01-01) : les tests des trois corrections échouaient avant elles ; 3715 tests ciblés passent, les deux solutions compilent (0 erreur), le change et la documentation sont valides. Restent la suite entière, lancée à part, et le nouveau contrôle du jeu.

## Workflow follow-up

- Recette de l'auteur : accepté sur images le 2027-01-01 ; restent à essayer devant le PC le mouvement de la caméra et les boutons de l'éditeur.
- ADR-0609 `Accepted` le 2027-01-01. Reste `openspec archive add-picture-follow-camera`.
