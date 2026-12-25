# Tasks

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`. **Plan approuvé par l'auteur le 2026-12-23**, avec toutes les options recommandées. Exécution sur la branche `xcasadio/battle-engine-plans`, choisie par l'auteur.

Tests : ciblés par classe ou dossier pendant les tâches ; suite complète une seule fois, à la fin, par `Tools/test-resources/run-test-groups.sh` (AGENTS.md §6). Relecture finale par un agent `general-purpose` (modèle opus) : aucun agent `verifier` n'est installé.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Calcul de l'orientation

- [x] ✅ 1.1 Ajouter `SpriteOrientationMode` et la fonction qui calcule le plan d'un sprite pour une vue (design, décisions 1 et 2). Déplacer la règle de l'axe vertical dans un endroit commun, sans changer son résultat. Validation : tests de chaque mode avec caméra de face, tournée, inclinée, avec roulis et à la verticale ; tests d'échelle et de parents ; tests avec un axe vertical +Z ; aucune allocation. Build moteur et tests verts.
  - Fait. Plan : `SpriteOrientation.ComputeFacingPlane` ; caméra lue dans la vue par `ViewBasis` ; axe vertical : `World.VerticalAxis`, qui remplace `CutsceneActionCoroutineFactory.ResolveUp`. 136 tests ciblés verts ; contrôle négatif : signe du repli vertical inversé, test rouge. Les parents sont testés avec les composants (2.2, 2.3), car la fonction reçoit une position et une échelle déjà composées.

## 2. Rendu

- [x] ✅ 2.1 Ajouter à `SpriteRendererComponent` les surcharges de la décision 3 : sprite avec matrice, retournement et tri explicite, et quadrilatère à coins 3D. Validation : tests des coins envoyés, des retournements et du tri ; tests existants inchangés et verts.
  - Fait. Surcharges ajoutées : `DrawSprite(sprite, position, rotation, effets, matrice, …)` avec Z de tri ou clé, et `DrawQuad` (quatre coins 3D) avec Z de tri ou clé. Le Z de tri est un champ de l'entrée (`SortZ`), égal au Z de la matrice pour tous les appels existants. 303 tests ciblés verts, tests existants non modifiés ; contrôle négatif : tri par le Z de la matrice, test rouge. Écart au design : voir décision 3.
- [x] ✅ 2.2 Dessiner `AnimatedSpriteComponent` dans les trois nouveaux modes, avec le tri et la profondeur de la décision 4. Validation :
  - tests des parties tournées, retournées et à coins, avec et sans `DepthSortable2DComponent` ;
  - test sur carte graphique, sur le modèle de `OrientedSpriteGpuTests` : l'ordre des parties est stable sur un tour complet, à courte et à longue distance ;
  - test d'un objet 3D devant et derrière ;
  - la valeur retenue pour le pas de profondeur est notée dans le design ;
  - `AnimatedSpriteComposedSortTests` passe sans modification.
  - Code et tests sans carte graphique faits. **En attente** : `SpriteOrientationGpuTests` après la correction de l'espace de la vue ; d'autres sessions avaient des `testhost` en cours.
  - `SpriteOrientationGpuTests` est vert dans la suite complète notée en 5.1. Contrôle négatif fait le 2026-12-23 : avec un pas nul entre les parties, le test du tour complet échoue dans 13 cas sur 14 ; avec le vrai pas, les 14 passent. Le cas qui passe sans pas est `FaceCamera` en orthographique : les parties, parallèles à l'écran, y ont la même profondeur, et l'ordre de dessin suffit.
- [x] ✅ 2.3 Ajouter les deux modes face à la caméra à `StaticSpriteComponent`. Validation : tests avec les modes de fusion, `translucent`, `color_scale` et `screen_texel_snap` ; `StaticSpriteWorldTransformTests` passe sans modification.
  - Fait. `StaticSpriteComponent.OrientationMode`, `World` par défaut, `Planar` refusé. En mode face à la caméra, la grille de `screen_texel_snap` vient de la matrice de l'entrée, pas de la chaîne du composant. Tests ciblés verts (248, dont `StaticSpriteWorldTransformTests` sans modification).
- [x] ✅ 2.4 Adapter les limites des deux composants (design, décision 5). Validation : test qui compare les limites aux coins dessinés pour de nombreuses caméras ; limites inchangées en modes `Planar` et `World`.
  - Fait. Limites testées pour 216 caméras par mode, contre les coins envoyés, avec un rayon exact. 530 tests ciblés verts ; contrôle négatif : position de partie oubliée dans le rayon, test rouge. Le test a trouvé un défaut, corrigé ici : un sprite debout vu de dos par une caméra plongeante disparaissait (design, décision 4 ; scénario ajouté à la spec).

## 3. Format et éditeur

- [x] ✅ 3.1 Lire et écrire `orientation_mode`, et le montrer dans l'inspecteur. Validation : tests d'aller-retour, de valeur par défaut non écrite, de valeur inconnue et de `Planar` refusé sur un sprite statique ; test d'annulation dans l'inspecteur ; builds moteur et éditeur.
  - Clé écrite seulement si elle diffère du défaut, lue par `SpriteOrientation.ReadMode`. L'inspecteur générique montre déjà la propriété ; pour un sprite statique, une liste propre (`StaticSpriteOrientationValueEditor`) ne propose pas `Planar`. La commande distante refuse `Planar` par le setter, mais son type décrit encore les quatre noms. 166 tests ciblés passent ; contrôles négatifs (défaut toujours écrit, `Planar` lu sur un sprite statique, liste générique) : 3 rouges. Les deux solutions se construisent sans erreur.

## 4. Sample et documentation

- [ ] 🧪 4.1 Ajouter à `Projects/OrientedSpriteSample` un monde avec une caméra qui tourne, un sprite animé par mode, un sprite statique face à la caméra et un cube. Validation : test de chargement des données ; sample lancé. La tâche reste 🧪 tant que l'auteur ne l'a pas vu.
  - Monde `FacingWorld.world`, projet `FacingWorldSample.json`, caméra tournée par `TurningCamera` (DLL de gameplay des samples). 29 tests de données passent. Sample lancé et capturé à plusieurs angles : pas de miroir, badge entier en `World`, `FaceCamera` et `FaceCameraUpright`, cube devant ce qu'il cache. En `Planar`, le badge scintille vu de biais : le chemin existant, inchangé, donne une seule profondeur aux parties ; c'est documenté. **Reste : la recette de l'auteur à l'écran.** Constaté hors tâche : le Launcher refuse un chemin de projet relatif quand le projet a une DLL de gameplay ; le README donne donc un chemin absolu.
- [x] ✅ 4.2 Mettre à jour `docs/engine/oriented-sprites.md`, `docs/engine/static-sprite-component.md`, `docs/engine/animation2d-composed-format-v1.md` et leur index. Écrire l'ADR (skill `adr`, statut `Proposed`) et mettre à jour `docs/decisions/README.md`. Validation : liens et index vérifiés sur les fichiers touchés. `Tools/check-docs.sh` dépasse une heure sur cette machine : le lancer seulement avec l'accord de l'auteur.
  - Pages mises à jour : `oriented-sprites.md`, `static-sprite-component.md`, `animation2d-composed-format-v1.md`, et aussi `animation2d.md`, `sprites.md`, `demos-and-samples.md`, `architecture/sprites.md` et le suivi de couverture, qui décrivaient l'ancien état. ADR-0467 écrite (`Proposed`) et inscrite à l'index. Contrôle ciblé des liens et des ancres des fichiers touchés ; `Tools/check-docs.sh` n'a pas été lancé, il est trop long sur cette machine.

## 5. Intégration

- [x] ✅ 5.1 Lancer les deux builds, toute la suite de tests et `openspec validate --all`, puis faire vérifier le changement par l'agent `verifier`. Validation : sorties et verdict notés ici.
  - Relecture indépendante (`general-purpose`, opus) : **REFUTED** sur un point, corrigé. Le pas de profondeur devenait invalide (NaN) quand l'origine d'un sprite `World` était dans le plan de la caméra ; `SpriteDepthStepTests` échoue sur l'ancien code (4 cas sur 6) et passe sur le nouveau. Second point, documenté : avec un plan proche très petit, le pas atteint plusieurs unités au loin. Trous de test signalés et non comblés : dessin `Planar` et bascule de `ViewProj` testés seulement sur carte graphique, aucun test propre aux collisions ni à la vue du monde de l'éditeur.
  - Fait le 2026-12-23. Builds des deux solutions : 0 erreur. `openspec validate --all` : 13 sur 13. Suite complète : lancée une fois par la session `ce-directional` sur `85c1b6c5c`, qui contient tout ce changement (`cf270fed5`) ; 36 groupes, 15 303 tests verts, 0 échec, 0 ignoré, tests graphiques compris. Le commit de fusion `d635c6473` a exactement le même code : la suite n'a pas été relancée.

## 6. Mode par défaut du sprite animé

- [x] ✅ 6.1 Passer le défaut de `AnimatedSpriteComponent` de `Planar` à `World` (décision de l'auteur du 2026-12-25) : code, lecture, écriture, fichiers du dépôt sans la clé, tests, ADR-0484, spec et documentation. Validation : builds des deux solutions, tests ciblés, dont un sprite tourné, retourné et composé de plusieurs parties, avec `Planar` pour contrôle négatif.
  - Fait. Huit sprites du dépôt n'avaient pas la clé : six entités de `Projects/RPGDemo`, `LiveWorld.world` et `FacingWorld.world` ; ils portent maintenant `Planar`. Écart trouvé par un test : sans `DepthSortable2DComponent`, les parties qui se recouvrent sont dans l'ordre inverse en `Planar`, donc un sprite non tourné peut aussi changer d'aspect ; c'est écrit dans l'ADR-0484 et `oriented-sprites.md`. Builds des deux solutions : 0 erreur. Tests ciblés : 8 570 sans carte graphique et 74 de rendu, tous verts. Pas de suite complète ni d'essai dans l'éditeur ou en jeu.

## Workflow follow-up

- Recette de l'auteur sur le sample et l'éditeur.
- Passage de l'ADR de `Proposed` à `Accepted` après la recette.
