# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). **Plan approuvé par l'auteur le 2026-12-23.** Exécution sur la branche `xcasadio/battle-engine-plans`, à la suite de `add-billboard-animated-sprites` ; avant 1.2, fusion de la tête commitée de `xcasadio/directional-sprites`, si elle est construite et testée.

Tests : ciblés par classe pendant les tâches ; tests graphiques en série, sous le verrou commun ; suite complète une seule fois, à la fin (AGENTS.md §6).

## 1. Rendu

- [x] ✅ 1.1 Extraire de `SpriteDepthStep` le calcul qui avance un plan vers la caméra, et ajouter l'avance d'une distance limitée par le plan proche (design, décisions 1 à 3). Validation :
  - tests en perspective et en orthographique : l'image d'un point ne bouge pas, sa profondeur avance de la distance demandée ;
  - test de la distance du plan proche lue dans la projection, pour les caméras du moteur ;
  - tests près du plan proche, avec un sprite face à la caméra, debout et tourné ;
  - `SpriteOrientationTests` et les tests des parties passent sans modification.
  - Fait : `SpriteDepthStep.BringNearer`, qui partage sa réduction et sa translation avec le pas entre les parties. Le plan proche se lit bien dans la projection par `M43 / M33` (perspective, perspective décentrée, orthographique). La réserve laissée devant le plan proche dépend du nombre de parties ; contrôle négatif avec une réserve trop petite : test rouge (la première version de ce test, dans `0009d2b70`, restait verte, contrairement à ce que disait cette note ; corrigé dans le commit suivant). Tests existants de l'orientation et des parties sans modification.
  - Remplacé après la relecture indépendante : l'avance se fait maintenant dans la projection (`SpriteDepthOffset`, design, décision 1). `SpriteDepthStep` retrouve son calcul d'avant ce plan.
- [x] ✅ 1.2 Ajouter `DepthOffset` aux deux composants et l'appliquer au dessin (design, décisions 2, 5, 6 et 7). Lire dans le code ce qui utilise la profondeur écrite par les sprites, et le noter dans le design. Validation :
  - tests des entrées envoyées : identiques avec la valeur 0, tri et limites inchangés avec une autre valeur, copie du composant, mode `Planar` sans effet, deux vues ;
  - test d'absence d'allocation ;
  - tests sur carte graphique : bas de l'image sous un sol, cube plus proche et plus lointain que le décalage, image identique avec et sans décalage à l'origine et loin d'elle, `screen_texel_snap`, ordre des parties sur un tour complet ;
  - contrôle négatif : sans le décalage, le test du sol échoue.
  - Fait : 430 tests ciblés sans carte graphique passent. Ils ont trouvé un défaut, corrigé avant ce commit : en mode `World`, le décalage changeait le Z de tri. Reste : les tests sur carte graphique (`SpriteDepthOffsetGpuTests`, écrits et compilés) et leur contrôle négatif, qui attendent le verrou commun.
  - Relecture indépendante : verdict REFUTED. Constats traités : image décalée loin de l'origine et grille de `screen_texel_snap` changée (causes supprimées, design, décision 1) ; dernière partie devant le plan proche dans un cas orthographique extrême (test ajouté) ; un cas du test du sol trop serré pour la taille de l'image (corrigé) ; formule en perspective trop petite en `FaceCamera` (documentation corrigée : `s / sin(a)` suffit dans 400 000 cas tirés au hasard) ; mode `Planar` sans test (ajouté, sur carte graphique).
  - Tests sur carte graphique lancés sur `97bcd3295`, sous le verrou : 43 passent sur 43. Contrôle négatif, sans le décalage dans la projection : 11 échouent (6 du sol, 4 de l'objet devant, 1 du mélange d'entrées), 32 passent.

## 2. Format et éditeur

- [x] ✅ 2.1 Lire et écrire `depth_offset`, et le montrer dans l'inspecteur avec un minimum de 0. Validation : tests d'aller-retour, de valeur 0 non écrite et de valeurs refusées ; test d'annulation dans l'inspecteur ; builds moteur et éditeur.
  - Fait : 825 tests ciblés passent (sérialisation, inspecteur, pilotage de l'éditeur, sprites), deux builds sans erreur. Contrôle négatif : sans l'écriture de la clé, l'aller-retour échoue ; sans le contrôle du signe, le refus de `-1` échoue. L'éditeur de nombre ramène une valeur tapée négative à 0.

## 3. Sample et documentation

- [ ] 🧪 3.1 Ajouter à `Projects/OrientedSpriteSample` un monde avec un sol, un sprite dont l'image descend sous le sol, le même avec un décalage, et un cube proche. Validation : test de chargement des données ; sample lancé et capturé. La tâche reste 🧪 tant que l'auteur ne l'a pas vu.
  - Fait : `GroundWorld.world` et `GroundWorldSample.json`. Un test vérifie, tous les 5° du tour de la caméra, que le décalage de 60 suffit. Sample lancé et capturé à six angles : jambes entières avec le décalage, coupées sans lui, grand cube toujours devant ce qui est derrière lui. Reste : le regard de l'auteur.
- [x] ✅ 3.2 Mettre à jour les documents de la section « Documentation Impact » de la proposition, leurs index et la ligne S15 du suivi. Écrire l'ADR (skill `adr`, statut `Proposed`). Validation : liens et ancres vérifiés sur les fichiers touchés ; formules de la décision 4 vérifiées par un test de la tâche 1.2.
  - Fait : ADR-0394. 904 liens et ancres contrôlés sur les fichiers touchés, aucun cassé ; `Tools/check-docs.sh` n'a pas été lancé, trop lent sur cette machine. Le test des formules est dans `SpriteDepthOffsetGpuTests` et passe (tâche 1.2).

## 4. Intégration

- [ ] 🧪 4.1 Lancer les deux builds, la suite complète par groupes sous `Tools/test-resources/run-test-groups.sh` et `openspec validate --all`, puis faire relire le changement par un agent `general-purpose` (modèle opus). Validation : sorties et verdict notés ici.
  - Fait sur `97bcd3295`, qui réunit les trois changements de sprites et `origin/main` `a7607c40b` : deux builds sans erreur, 1 689 tests ciblés sans carte graphique et 43 avec, `openspec validate --all` 16 sur 16.
  - Relecture indépendante : première REFUTED, constats traités dans `c3b2ff327` ; seconde CONFIRMED pour le code, remarques mineures traitées dans `04e7e41ca`.
  - Reste : la suite complète. Sur consigne du coordinateur, elle est lancée une seule fois, sur la branche commune et non ici ; la tâche reste 🧪 jusque-là.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur.
- Passage de l'ADR de `Proposed` à `Accepted` après la recette.
