# Plan agent IA — Profondeurs de caméra gardées à l'entrée dans un monde

Plan d'exécution d'un petit chantier sans audit préalable : le besoin et les faits sont écrits ci-dessous.
Les décisions D1 à D6 ci-dessous ont été arbitrées avec l'auteur le 2026-11-22 (« Approuvé AUTO », sur les six propositions de l'agent) : **ce plan les applique, il ne les rediscute pas**. Exécution en mode AUTO : travail réversible du périmètre approuvé, un commit par tâche, ni push ni fusion.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Une caméra garde ses plans proche et lointain quand elle rejoint un monde. Aujourd'hui, le fichier d'un monde les écrit, l'éditeur les propose à la saisie, mais le moteur les remplace par 1 et 1000 à chaque entrée dans un monde. Une scène dont la caméra est à plus de 1000 unités de ce qu'elle regarde ne peut donc pas être décrite par les données.

Le chantier livre : la règle de conservation, ses tests, un ADR, une scène de démonstration.

## État vérifié du dépôt (2026-11-22, `main` = `origin/main` = `164f8d68`)

- `CameraComponent.InitializeWithWorld` écrit `MinDepth = 1.0f` et `MaxDepth = 1000.0f` sans condition (`CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs:91-100`).
- `CameraComponent.Load` lit `viewport`, dont `min_depth` et `max_depth` (`CameraComponent.cs:128-134`, `CasaEngine/Core/Serialization/JsonHelper.cs:135-143`).
- L'éditeur écrit ces deux clés (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:378-382`, `EditorJsonSaveHelper.cs:110-111`) et propose `NearPlane` et `FarPlane` à la saisie (`CasaEngine.Editor/Controls/ComponentEditors/CameraComponentEditor.cs:58-76`).
- Les deux projections lisent `_viewport.MinDepth` et `_viewport.MaxDepth` (`PerspectiveCameraComponent.cs:97-120`, `Camera2dComponent.cs:83-84`). `FarPlane` à `+infini` est déjà pris en charge (ADR-0121).
- `EditorCameraFactory` sait que l'entrée dans un monde remet 1..1000 : il applique son plan lointain infini après (`CasaEngine.Editor/Runtime/EditorCameraFactory.cs:12-13, 54-60`).
- Données du dépôt, hors `bin` et `obj` (`rg "min_depth"`) : 18 caméras, 16 à 1 et 1000, 2 à 0 et 0 (`Projects/SampleProject/Entities/camera.entity`, `CasaEngine.Demos/Content/EditorWorld/Entities/camera.entity`). Aucune n'a d'autre valeur.
- Des caméras sont créées par le code sans passer par `Load` : `World.cs:539`, et huit endroits de `CasaEngine.Editor`. Leur viewport vaut alors 0 et 0 avant l'entrée dans un monde.
- Les tests fixent les profondeurs à la main, `FarPlane` puis `NearPlane`, parce qu'ils n'entrent pas dans un monde (par exemple `CasaEngine.Tests/Scene/PerspectiveCameraComponentTests.cs:24-25`).
- **Non vérifié** : l'ordre exact entre `Load` et `InitializeWithWorld` sur tous les chemins de chargement ; la précision du tampon de profondeur pour un grand rapport entre les deux plans.
- Arbre de travail : deux dossiers non suivis, `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`. Ils ne sont pas de ce chantier et ne sont jamais indexés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | À l'entrée dans un monde, la caméra garde ses deux profondeurs si `MinDepth > 0` et `MaxDepth > MinDepth` ; sinon elle prend 1 et 1000. |
| D2 | Aucun changement de format : les clés `viewport.min_depth` et `viewport.max_depth` existantes suffisent. |
| D3 | La largeur et la hauteur du viewport écrites dans le fichier restent remplacées par la taille de l'écran. |
| D4 | Le plan lointain infini écrit dans les données est hors périmètre. |
| D5 | La scène de démonstration va dans le sample des sprites orientés. |
| D6 | Une paire invalide donne un avertissement au journal, puis 1 et 1000. Une paire absente (0 et 0) ne donne aucun avertissement. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/camera-depth-range`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon, passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant ✅ (`dotnet build CasaEngine.Editor.MonoGame.sln`, l'éditeur étant touché par un commentaire et par le comportement) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** les modifications préexistantes : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation dans les chemins chauds ; sérialisation additive ; le runtime ne dépend pas de l'éditeur.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

- `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, les nouveaux compris.
- Scène de démonstration au Launcher : l'objet lointain est visible ; la même scène sur `main` ne le montre pas.
- Recette de l'auteur : la scène, et les champs `NearPlane` et `FarPlane` de l'éditeur gardés après enregistrement et réouverture.

---

## Phase 0 — Règle et tests

### ✅ T0.1 — Garder les profondeurs à l'entrée dans un monde

- Objectif : `InitializeWithWorld` garde les profondeurs déjà portées par la caméra quand elles sont valides, et met 1 et 1000 sinon (D1). La largeur et la hauteur restent celles de l'écran (D3).
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs` ; `CasaEngine.Editor/Runtime/EditorCameraFactory.cs` (commentaire seulement, s'il devient faux) ; `CasaEngine.Tests/Scene/CameraDepthRangeTests.cs` (nouveau).
- Étapes :
  1. Écrire les tests d'abord : profondeurs chargées gardées après l'entrée dans un monde, pour la caméra perspective et la caméra 2D ; profondeurs posées par `FarPlane` et `NearPlane` avant l'entrée gardées ; 0 et 0 donnent 1 et 1000 ; une paire invalide (proche négatif ou nul, lointain inférieur ou égal au proche) donne 1 et 1000 ; `+infini` posé par le code est gardé ; une caméra clonée garde les siennes ; la matrice de projection suit les valeurs gardées.
  2. Vérifier par lecture l'ordre `Load` puis `InitializeWithWorld` sur les chemins de chargement d'un monde et d'une entité ; l'écrire dans la note. Si un chemin fait l'inverse : ⚠️ Blocked.
  3. Changer `InitializeWithWorld`.
  4. Relire les huit caméras créées par le code de l'éditeur et `World.cs:539` : leur comportement ne doit pas changer (viewport à 0 et 0 avant l'entrée, donc 1 et 1000, puis leurs propres réglages).
- Validation : build et tests ; les 18 caméras des données du dépôt gardent 1 et 1000 (contrôle par `rg`, déjà fait, à redire dans la note).
- Commit : `fix(camera): keep the depth range of a camera when it joins a world`
- Validation (2026-11-22) : `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 8558 tests passent, dont les 25 de `CameraDepthRangeTests`. Ordre vérifié par lecture : les deux endroits où un monde fait entrer une entité (`World.cs:923-925`, `World.cs:1175-1179`) appellent `Initialize` puis `InitializeWithWorld` sur une entité déjà construite ou chargée ; aucun chemin lu ne charge après l'entrée. Caméras créées par le code : aucune ne pose de profondeur avant sa première entrée dans un monde (`World.cs:539-544` ; `ModelPreviewViewport.cs:329-331` pose son plan proche après) ; elles reçoivent donc toujours 1 et 1000 à la première entrée. Différence voulue : une profondeur posée par le code après une première entrée survit maintenant à une entrée suivante (test `ACamera_KeepsItsDepthRange_WhenItJoinsAWorldAgain`). Ajouts publics : `CameraComponent.DefaultNearPlane`, `DefaultFarPlane`, `IsValidDepthRange`. Les 18 caméras des données du dépôt gardent 1 et 1000 (16 les portent, 2 sont à 0 et 0).

### ✅ T0.2 — Aller et retour par l'éditeur

- Objectif : prouver par un test que des profondeurs écrites par le sérialiseur de l'éditeur reviennent identiques après `Load` et entrée dans un monde.
- Fichiers : un test dans le projet de test qui couvre déjà `EditorEntityJsonSerializer` (à trouver par `rg` ; s'il n'y en a pas, le dire et s'arrêter sur la question du projet de test).
- Étapes :
  1. Sérialiser une caméra à 50 et 40 000, la relire, la faire entrer dans un monde, comparer.
- Validation : tests.
- Commit : `test(camera): cover the depth range through the editor serializer`
- Validation (2026-11-22) : le test `TheDepthRangeWrittenByTheEditorSerializer_ComesBack_AfterLoadingAndJoiningAWorld` de `CasaEngine.Tests/Scene/CameraDepthRangeTests.cs`, pour la caméra perspective et la caméra 2D : `EditorEntityJsonSerializer.SaveEntity` écrit 50 et 40 000 dans `viewport.min_depth` et `viewport.max_depth`, `ElementFactory.LoadComponent` les relit, l'entrée dans un monde les garde. Les 27 tests de la classe passent. Le projet de test existant couvre déjà ce sérialiseur (`PerspectiveCameraComponentTests`) : pas de nouveau projet.

## Phase 1 — Décision et démonstration

### ✅ T1.1 — ADR

- Objectif : enregistrer la règle (skill `adr`, numéro suivant de `docs/decisions/`, aujourd'hui 0153 à confirmer), avec son lien vers ADR-0121.
- Fichiers : `docs/decisions/<numéro>-a-camera-keeps-its-depth-range-when-it-joins-a-world.md`, `docs/decisions/README.md`.
- Validation : relecture ; l'index liste l'ADR.
- Commit : `docs(adr): record that a camera keeps its depth range`
- Validation (2026-11-22) : ADR-0153 écrit et indexé dans `docs/decisions/README.md` ; `docs/engine/perspective-camera-component.md` disait que les profondeurs devenaient 1 et 1000 quoi que dise le fichier : phrase mise à jour. `docs/engine/rendering-2d-3d-spaces.md:54` parle des valeurs par défaut et reste juste.

### 🧪 T1.2 — Scène de démonstration

- Objectif : une scène où la caméra est à environ 20 000 unités de ce qu'elle regarde, plans à 100 et 40 000 écrits dans les données (D5).
- Fichiers : un monde et ses entités dans un projet de sample existant (D5) ; son README.
- Étapes :
  1. Écrire le monde ; le charger au Launcher sur cette branche et sur `main` ; garder les deux captures hors dépôt.
- Validation : l'objet est visible sur la branche, absent sur `main`. Reste 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(sample): add a scene with a distant camera`
- Validation (2026-11-22) : `Projects/OrientedSpriteSample/DistantWorld.world`, catalogué dans `AssetInfos.json`, est le monde `OrientedWorld` agrandi 50 fois autour de sa caméra, avec les plans 100 et 40 000 dans ses données. `dotnet build CasaEngine.MonoGame.sln` à 0 erreur ; 8562 tests passent, dont deux nouveaux dans `OrientedSpriteSampleDataTests` (la scène est bien la même à 50 fois la distance, chaque objet au-delà de 1000 et entre les deux plans). Au Launcher, fenêtre de 640x480, journal sans erreur ni avertissement : la capture de `DistantWorld` est **identique à l'octet** à celle de `OrientedWorld` (0 pixel différent sur 307 200) ; la même scène avec 1 et 1000 écrits dans ses données montre un cadre vide.
- **Écart au plan** : la capture « sur `main` » n'est pas faite. Elle est remplacée par la capture de la scène avec 1 et 1000 dans ses données, les valeurs que `main` force à toute caméra (`CameraComponent.cs:97-98` de `main`) : même projection, sans reconstruire `main`.
- Recette de l'auteur (2026-11-22, « Recette ok ») : la scène lointaine est acceptée sur deux captures du Launcher envoyées à distance, la scène avec 100 et 40 000, et la même avec 1 et 1000, image d'une seule couleur (`#14141C`).
- 🧪 : restent les champs `NearPlane` et `FarPlane` de l'éditeur gardés après enregistrement et réouverture, essayés ni par l'agent ni par l'auteur.

### ✅ T1.3 — Clôture

- Objectif : `docs/tasks/README.md` à jour, notes de validation, rapport de fin.
- Commit : `docs(plan): close the camera depth range plan`
- Validation (2026-11-22) : **vérification indépendante sur `f9027f8c` : CONFIRMED**, aucun point P0 à P2. Contrôlé : la règle et son avertissement ; l'absence de régression (les 18 caméras des données, les caméras créées par le code, celles qui entrent plusieurs fois dans un monde, les clones) ; build de l'éditeur à 0 erreur et 8562 tests ; les tests de `CameraDepthRangeTests` échoueraient sans le correctif, sauf deux gardes de non-régression ; la scène lointaine recalculée à part (profondeurs 30 000, 12 000, 20 000 et 16 500) ; les documents ; la capture à 1 et 1000 jugée équivalente à une capture sur `main`.
- Remarques P4 reportées, non corrigées, à trancher par l'auteur :
  - les deux tests de `DistantWorld` contrôlent les données, pas le correctif (ils passeraient sans lui) ; l'entrée dans un monde est couverte par `CameraDepthRangeTests` ;
  - `InitializeWithWorld` de la classe de base demande maintenant le recalcul de la projection à chaque entrée ; la caméra 2D ne le faisait pas sur `main`. L'ADR-0153 ne le dit pas ;
  - l'ADR-0121 décrit encore l'ancienne remise à 1 et 1000 (ligne 19), sans renvoi à l'ADR-0153 ;
  - « État vérifié » parle de huit caméras créées par le code de l'éditeur : il y en a neuf, aucune ne change de comportement.
- Reste : l'essai des champs de l'éditeur (T1.2 🧪) ; la scène est acceptée par l'auteur sur captures. Fusionné dans `main` et poussé le 2026-11-22, à la demande de l'auteur.

---

## Points ouverts

Les six questions d'avant l'approbation sont tranchées : voir D1 à D6. Aucun point ouvert à ce jour.

| Réf | Sujet | Tâche concernée |
|---|---|---|

## Risques

- **Changement de rendu de données existantes** : aucun fichier du dépôt n'a d'autre valeur que 1 et 1000, ou 0 et 0. Un projet hors dépôt qui aurait écrit d'autres valeurs, sans effet jusqu'ici, changerait de rendu. À écrire dans l'ADR.
- **Précision du tampon de profondeur** : un grand rapport entre les deux plans dégrade le tri par profondeur. Le choix des plans devient la responsabilité de l'auteur des données ; l'ADR le dit. Non mesuré.
- **Code qui compte sur la remise à 1 et 1000** : `EditorCameraFactory` le sait et règle après. Les autres caméras de l'éditeur sont à relire en T0.1.

## Hors périmètre

- Plan lointain infini dans les données (D4).
- Tampon de profondeur inversé ou logarithmique.
- Tout changement des projections ou du tri des sprites.
