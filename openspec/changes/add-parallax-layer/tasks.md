# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, accepté par l'auteur le même jour avec les recommandations de O1 à O6. Branche `feat/parallax-layer`, depuis `origin/main` `d3107dd65`. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 (petite) Écrire le calcul seul, sans dessin : pied de la caméra, décalage de la projection, part de la vue, vue sans secousse, coupe du volume borné de la vue par le plan. Validation : tests « Place », « Secousse » et « Borne » de `design.md`, écrits d'abord, sans carte graphique ; aucune allocation. **Fait le 2027-01-01** : calcul dans `Rendering/ParallaxLayers`, testé sans carte graphique, aucune allocation.
- [x] ✅ 1.2 (moyenne) Ajouter `ParallaxLayerComponent` avec ses quatre réglages, et le faire lire par le sprite statique racine, sans répétition : lecture, écriture, copie, inspecteur, ajout et retrait sans `Update`, second composant, entité toujours candidate, image coupée hors de la vue, capture depuis la caméra de la vue. Validation : tests « Données », « Plusieurs sprites » (sauf les messages), « Deux vues », « Capture », « Élagage » et « Ordre », écrits d'abord ; garde-fous de `design.md` ; les deux builds. **Fait le 2027-01-01** : le message des trois cas est écrit par le composant, l'inspecteur le montre en 3.1 ; 1294 tests voisins passent (couches, sprites, captures, particules, caméras), les deux builds aussi. Sans les lignes de la capture, ses quatre tests échouent.
- [x] ✅ 1.3 (moyenne) Ajouter la répétition : `LayerSprite.fx` et sa technique `Depth`, l'entrée répétée, la coordonnée ramenée dans la case, l'avertissement d'une case trop petite. Validation : tests « Répétition, en pixels » et cas limites hors calage, et « Borne » dans la vue de l'éditeur, écrits d'abord ; aucune allocation avec 50 couches ; coût mesuré et noté ici. **Fait le 2027-01-01** : 1064 tests de sprites et de couches et les deux builds passent. Coût de 50 couches répétées dans une vue de 320 × 240, en Debug : 0,12 ms pour les mettre en file, 0,28 ms avec leurs dessins, sur le processeur ; aucune allocation.
- [x] ✅ 1.4 (petite) Ajouter le calage sur les pixels à une couche répétée ou déplacée. Validation : une couche calée et un décor calé choisissent les mêmes texels, aux échelles non entières ; `ScreenTexelSnapGpuTests` inchangés. **Fait le 2027-01-01** : à 4,5 et 3,41 pixels par texel, une couche calée, répétée ou non, tournée vers la caméra ou non, prend les texels du décor calé placé à la même origine. 135 tests passent, `ScreenTexelSnapGpuTests` inchangés, les deux builds aussi.
- [x] ✅ 1.5 (petite) Ajouter le défilement : avance, `ScrollSpeed`, `StartScrollSpeed`, `Scroll`, `ResetScroll`. Validation : tests « Défilement », écrits d'abord. **Fait le 2027-01-01** : même place à 30, 60 et 144 mises à jour par seconde, et après dix heures ; les tests de `ScrollingLayerService` sont inchangés et passent, les deux builds aussi.

## 2. Cutscene

- [x] ✅ 2.1 (moyenne) Ajouter l'action `ScrollLayer` : type, lecture, écriture, validation, exécution, rôle, horloge du jeu, boucle instantanée, et sa présence dans l'éditeur de cutscene (catalogue, propriétés, résumé, document en lecture seule, timeline). Validation : tests « Action », écrits d'abord, retour en arrière compris ; tests existants du catalogue ; les deux builds. **Fait le 2027-01-01** : l'éditeur d'actions gagne un type à deux nombres (`Vector2`) pour la vitesse. 4038 tests de cutscene passent, les deux builds aussi. Le retour en arrière de l'aperçu recharge le monde et rejoue depuis le début : la vitesse et l'avance, qui n'est pas enregistrée, repartent de celles du fichier (lu dans `CutscenePreviewSession.Seek`, vérifié sur la lecture et l'écriture du composant) ; testé depuis l'intégration (`CutscenePreviewSeekBackTests`).

## 3. Éditeur

- [ ] 🧪 3.1 (moyenne) Montrer la couche à sa place dans la vue d'édition, et ajouter le bouton « Parallax » avec sa préférence ; les vues du jeu montrent toujours le mouvement. Désigner la copie posée, `offset` compris. Ajouter à l'inspecteur le message des trois cas de la décision 1. Validation : tests « Éditeur », écrits d'abord, bouton des entités cachées allumé et éteint ; capture. Reste 🧪 jusqu'à la recette de l'auteur. **Fait le 2027-01-01** : bouton « Parallax », éteint par défaut et gardé dans les préférences ; un clic et un objet déposé prennent la copie posée, `offset` compris ; message des trois cas dans l'inspecteur. 516 tests de l'éditeur et les deux builds passent. Inspecteur, message et bouton vus dans l'éditeur. Manque la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.

## 4. Démo

- [ ] 🧪 4.1 (petite) Ajouter `ParallaxLayersDemo` : ciel qui avance seul, collines à 0,3, brume additive fixe, premier plan à 1,5, un modèle entre deux couches ; caméra 2D, puis perspective à image décalée ; une cutscene arrête le ciel en douceur, puis secoue la caméra perspective. Validation : démo lancée et capturée à deux tailles de fenêtre. Reste 🧪 jusqu'à la recette de l'auteur. **Fait le 2027-01-01** : images dessinées dans le code, aucun fichier ajouté ; trois boîtes ordinaires au lieu d'un seul modèle, pour en voir toujours une. Capturée à 1024 × 768 et 1600 × 500, en 2D et en perspective, pendant la secousse aussi. Manque la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; reste à essayer devant le PC le mouvement de la parallaxe.

## 5. Documentation

- [x] ✅ 5.1 (petite) Écrire la page `parallax-layers.md` dans `docs/engine/`, avec ses limites, et mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-parallax-layer --strict`. **Fait le 2027-01-01** : `check_docs.py --strict` : aucune violation ; `openspec validate` : valide. Deux captures ajoutées, avec leur scénario.

## 6. Intégration

- [ ] 🧪 6.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici. **Fait le 2027-01-01** : les deux builds passent, et 7703 tests ciblés aussi (couches, sprites, cutscenes, particules, captures, vues et préférences de l'éditeur, démos). Relecture faite par l'agent qui a écrit le code. Manquent la relecture indépendante et la suite complète, laissée au lot d'intégration.

## Points ouverts

- **O1** à **O6** de `design.md` : l'auteur a accepté les recommandations le 2027-01-01, à savoir : composant à part, couche à sa place quand la vue passe sur elle, vue d'édition sans mouvement avec un bouton, ancien service gardé, vitesse seule en cutscene, couches qui tremblent avec le décor.
