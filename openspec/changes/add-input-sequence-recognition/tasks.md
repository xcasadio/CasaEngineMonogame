# Tasks

## Règle moteur moderne

« Il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas "moderne", et on ne contourne pas les features du moteur dans la DLL gameplay. » Durées en secondes, jamais en nombre d'images.

**Statuts :** ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche = un commit buildable, qui met à jour ce fichier et les documents touchés.

**Accord de l'auteur, 2026-12-23** : plan approuvé, avec Q1 A, Q2 A, Q3 B, Q4 A et Q5 A (`proposal.md`).

**Avant de commencer :** aucun code tant que `add-runtime-input-rebinding` n'est pas fini. Sa présence dans `main` n'est pas exigée : le coordinateur donne le commit de `xcasadio/input-rebinding` à fusionner ici.

**Contrôles communs**, notés « contrôles » : `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, puis les tests ciblés `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.Input."`.

## 0. Dépendance

- [x] ✅ 0.1 Fusionner dans `xcasadio/input-sequence-plan` le commit de `xcasadio/input-rebinding` donné par le coordinateur, puis relire les fichiers cités dans `proposal.md` et corriger le plan si l'un d'eux a changé. Validation : contrôles, avant tout nouveau code ; `openspec validate add-input-sequence-recognition --strict` ; commit fusionné écrit ici. Commit : celui de la fusion.
  - **Fait le 2026-12-23.** Commit fusionné : `814dc0800`. Un seul conflit, l'index des ADR : le statut accepté d'ADR-0390 est gardé, et les cinq lignes de la branche sont ajoutées. Les fichiers cités dans la proposition n'ont pas changé depuis `b2526a6a7`. Sous-modules initialisés (MGUI `c4a66eaa`, NvgSharp `9c0da031`). Validation : les deux solutions et `CasaEngine.Tests` construits, 0 erreur ; dossier `Input` 192/192 ; plan valide.

## 1. Format et reconnaissance

- [x] ✅ 1.1 Lire, vérifier et écrire `directions` et `sequences` dans `.buttonsMapping` (design, décision 1). Écrire l'ADR, sa ligne d'index et la partie « format » de `docs/engine/input-sequences.md`. Validation : contrôles ; tests d'aller-retour, d'un ancien fichier inchangé, et d'une erreur par règle de refus. Commit : `feat(input): declare input sequences in a buttons mapping`.
  - **Fait le 2026-12-23.** `InputSequence`, `InputSequenceStep` et `InputDirections` ne changent pas après leur création ; `InputSequenceValidator` donne la liste des problèmes, pour le chargement et pour l'éditeur. ADR-0400 (0399 est pris sur une autre branche). Précision apportée au plan : une clé inconnue dans une suite est refusée. Validation : `CasaEngine.Tests` et l'éditeur construits, 0 erreur ; dossier `Input` 227/227, dont 35 nouveaux cas.
- [x] ✅ 1.2 Reconnaître les suites d'appuis et les appuis répétés, par joueur, avec l'horloge réelle ; les lire par leur nom avec `PlayerInput`. Mettre à jour `docs/architecture/input.md`. Validation : contrôles ; tests des exigences « Suite d'appuis », « Appuis répétés », « Lecture par joueur », « Touches choisies par le joueur », « Suites qui se ressemblent » et « Une suite par côté » ; mêmes appuis rejoués à 30, 60 et 144 images par seconde ; ralenti et échelle de temps nulle ; 0 octet alloué ; `PlayerInputTests` sans modification. Commit : `feat(input): recognize press sequences for each player`.
  - **Fait le 2026-12-23.** Un `InputSequenceRecognizer` par copie de joueur, mis à jour après les actions. Le code des rotations est déjà dans ce commit, car il partage la même classe ; ses tests et sa documentation sont la tâche 1.3. Précision apportée au plan : la durée d'une rotation commence quand la première direction est quittée. Validation : deux solutions construites, 0 erreur ; dossiers `Input` et `UserSettings` 396/396 ; `PlayerInputTests` non modifié.
- [x] ✅ 1.3 Reconnaître les rotations. Compléter le guide. Validation : contrôles ; tests des deux sens, d'un saut de 90 degrés, d'un saut plus grand, d'un changement de sens et du passage au neutre, aux trois cadences ; 0 octet alloué. Commit : `feat(input): recognize direction rotations`.
  - **Fait le 2026-12-23.** Code commité avec 1.2 ; ce commit apporte les 13 tests, dont le demi-tour en deux sauts de 90 degrés, le tour complet et les 720 degrés, et la section « Rotations » du guide. Le message de commit devient donc `test(input): cover direction rotations`. Validation : dossiers `Input` et `UserSettings` 396/396 ; 0 octet alloué ; les solutions n'ont pas changé depuis 1.2.

## 2. Règles de jeu

- [x] ✅ 2.1 Effacer la progression quand l'entrée est coupée ou que la fenêtre perd le focus, et ignorer les actions tenues au retour ; ajouter `PlayerInput.TryConsumeAction`. Mettre à jour `docs/engine/player-input.md`. Validation : contrôles ; tests des exigences « Consommation d'un appui » et « Pause, focus et entrée coupée » ; test d'une session Play lancée deux fois et d'un changement de monde ; 0 octet alloué. Commit : `feat(input): consume recent presses and forget them when input is closed`.
  - **Fait le 2026-12-23.** `InputComponent.IsWindowActive` est donné par le jeu, puis remplacé par l'éditeur. Une direction tenue au retour ne commence pas non plus une rotation. La première mise à jour après une coupure ne fait que relever les actions tenues : un appui fait exactement à ce moment attend donc le suivant. Validation : deux solutions construites, 0 erreur ; tests `Input`, `UserSettings`, `EditorPlaySession` et `RPGDemo` 442/442. Les deux sessions Play et le changement de monde sont testés au niveau des copies (vidées, rechargées, façade reconstruite), pas avec l'éditeur lancé.

## 3. Démo

- [ ] 🧪 3.1 Ajouter à `CasaEngine.Demos` une démo qui montre un double appui, une suite, une rotation, un appui répété, deux suites proches et l'entrée coupée. Elle charge ses propres touches de joueur et les retire en sortant. Mettre à jour `docs/engine/demos-and-samples.md`. Validation : contrôles ; démo lancée une fois ; essai de l'auteur au clavier et à la manette (🧪 jusque-là). Commit : `feat(demos): show input sequences`.
  - **Écrit le 2026-12-23, essai de l'auteur à faire.** `InputSequenceDemo`, thème Gameplay. Validation : deux solutions construites, 0 erreur ; tests `Input` et démos 352/352, dont chaque coup de la démo joué sur une fausse manette avec son vrai fichier ; démo lancée deux fois (affichage, puis passage à une autre démo), code 0, aucune erreur au journal. **Pas essayé** : les coups au vrai clavier et à la vraie manette.

## 4. Éditeur

- [x] ✅ 4.1 Écrire le document `.buttonsMapping` sans interface : lecture, modification des suites, annulation, problèmes, enregistrement refusé si une suite est invalide. Validation : contrôles ; tests du dossier des services d'édition touché, dont l'annulation de chaque modification et les actions inchangées après enregistrement. Commit : `feat(editor): add the buttons mapping document`.
  - **Fait le 2026-12-23.** `ButtonsMappingDocument`, dans `CasaEngine.EditorServices/Input`. La place d'une étape décide de son délai : la première le perd, une autre en reçoit un. Un fichier que le jeu refuse n'est pas ouvert, avec le message du chargement. Validation : deux solutions construites, 0 erreur ; dossiers `EditorServices` et `Input` des tests 2151/2151. Deux tests d'allocation ont ensuite échoué une fois, faute d'`AllocationWindow` : corrigé dans un commit à part, 315/315. Avant cette tâche, `061506512` (corrections de relecture d'`add-runtime-input-rebinding`) a été fusionné à la demande du coordinateur, sans conflit : tests ciblés 865/865, deux solutions construites.
- [ ] 🧪 4.2 Ajouter le panneau et sa route dans l'éditeur. Écrire `docs/editor/buttons-mapping-editor.md` avec une image, et corriger `asset-documents.md` et `content-browser.md`. Validation : contrôles ; tests du panneau et de la route ; éditeur lancé, une suite ajoutée, annulée, rétablie, enregistrée et relue ; essai de l'auteur (🧪 jusque-là). Commit : `feat(editor): edit input sequences in a document`.
  - Fait : 607 tests ciblés sur 607 (inspecteurs, historique, aperçus, automation, mapping), les deux solutions sans erreur, liens contrôlés. Éditeur lancé sur une copie d'un petit projet : une suite ajoutée, annulée, rétablie, enregistrée, relue, document fermé ; seule la suite ajoutée change dans le fichier. La ligne d'état ne dit pas « modifié » : ce texte serait faux juste après un changement, l'historique n'étant pas encore à jour ; le titre de l'onglet le dit. Reste l'essai de l'auteur (listes, champs et boutons à la main).

## 5. Contrôle final

- [ ] 🧪 5.1 Contrôler l'ensemble : relecture indépendante du code, `doc-verifier` sur les nouveaux documents, ligne S04 de `docs/documentation-coverage.md`, `bash Tools/check-docs.sh --strict`, `openspec validate add-input-sequence-recognition --strict`, puis la suite complète par groupes avec `Tools/test-resources/run-test-groups.sh` si aucun autre `testhost` ne tourne. Validation : résultats exacts écrits ici. Commit : `docs(input): record the final checks of input sequences`.
  - Fusion de `a7607c40b` (origin/main) dans la branche, à la demande du coordinateur : commit `be7361199`, conflits dans l'index des ADR et le suivi de couverture seulement, les deux côtés gardés, MGUI `c4a66eaaf`. Après la fusion : les deux solutions sans erreur, tests ciblés 771/771, `openspec validate --strict` valide, liens contrôlés par un script ciblé au lieu de `check-docs.sh`, trop lent. Seconde relecture : documents confirmés ; code sans défaut important restant. Restent écrits comme limites ou non testés : une façade construite par le jeu lui-même n'est pas reprise avec son monde ; l'allocation avec un vrai routeur et l'entrée donnée à une autre vue ne sont pas testées pour les suites.
  - **Relectures indépendantes du 2026-12-23**, code et documents, corrigées dans `fix(input): forget the presses of a player when the world changes`. Code : la façade d'un monde remplacé décidait encore après `ResumeWorld` ; un appui de l'écran titre pouvait faire sauter le personnage du monde suivant ; l'appui qui termine une rotation pouvait franchir aussi l'étape suivante ; prendre un appui récent bloquait une suite finie par un appui plus ancien ; un très grand entier donnait une erreur sans nom de suite. Règle ajoutée : `directions` nomme quatre actions différentes. Un test par correction, et un test du clavier pris par l'interface. Documents : six phrases trop larges corrigées dans les deux guides, une septième retirée avec la nouvelle règle. Tests ciblés 530/530, les deux solutions sans erreur.
  - **Suite complète non lancée ici** : le coordinateur la lance une seule fois, sur la branche commune (`D:/development/repo/ce-union`). La tâche reste 🧪 jusque-là.
  - **Hors tâche, venus de la fusion, non corrigés** : les numéros d'ADR 0395, 0396 et 0397 désignent chacun deux décisions ; dans `docs/engine/demos-check-notes.md`, une ancre vers le README de `SkinnedAnimationSample` n'existe pas.

## Points ouverts

Aucun.
