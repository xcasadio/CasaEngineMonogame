# Plan agent IA — Mondes de démonstration pour l'aperçu des cutscenes

Plan d'exécution du chantier « une scène de démonstration » : l'aperçu d'une cutscene à rôles joue dans un monde de démonstration qui lie ses rôles à des entités, en 3D.
Les décisions D1 → D7 ci-dessous ont été arbitrées avec l'auteur le 2026-12-12 : **ce plan les applique, il ne les rediscute pas**. Les choix P1 → P6 ont été tranchés par l'auteur le 2026-12-12 (réponses recommandées, (a) partout), et le plan approuvé le même jour.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Une cutscene qui déclare des rôles (ADR-0302) se joue dans l'aperçu de l'éditeur : un **monde de démonstration** lie chacun de ses rôles à une entité et donne ses paramètres de lecture.
- Un monde de démonstration est un monde du projet marqué par un drapeau du `.world`. L'éditeur l'ouvre et le propose pour l'aperçu ; le jeu refuse de le charger.
- Les liaisons sont un **composant par cutscene liée**, posé sur une entité du monde de démonstration : la cutscene, l'entité de chaque rôle, la valeur de chaque paramètre. C'est la forme du `PlayableDirector` d'Unity et des « Binding Overrides » du `LevelSequenceActor` d'Unreal (sources dans D3).
- L'aperçu montre un monde de démonstration en 3D, avec la caméra orbitale de l'éditeur cadrée sur les entités liées, et un bouton pour passer à la caméra du monde.
- Les liaisons s'éditent dans l'Inspector de l'éditeur.
- Ce que le chantier ne livre pas est dans « Hors périmètre » (la timeline par rôle est un plan à part).

## État vérifié du dépôt (2026-12-12)

Base : `main` du moteur au 2026-12-12, `1ee655585` (égal à `origin/main`). Références `fichier:ligne` sur ce commit.

- `CutsceneDirector.Play(asset, roles, parameters)` existe (`CasaEngine/Framework/Cutscenes/CutsceneDirector.cs:212`) : `roles` va d'un nom de rôle à une `Entity`, `parameters` d'un nom à un `float`.
- L'aperçu joue sans rôle ni paramètre : `_director!.Play(copy)` (`CasaEngine.Editor/Runtime/CutscenePreviewSession.cs:535`). Une cutscene à rôles y est `Invalid`, et la doc le dit (`docs/editor/cutscene-editor.md`, « Roles »).
- Un paramètre lu par une action et non donné rend la lecture `Invalid` (`docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`, « Play parameters »).
- Le viewport de l'aperçu est créé avec `UseFront2dCamera = true` (`CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs:1199`). Sans ce drapeau, `WorldViewportPanel` utilise la caméra orbitale de l'éditeur (`WorldViewportPanel.cs:1288-1289` pour l'état d'entrée dans un monde d'aperçu). ADR-0307 pose la règle : perspective pour un contenu 3D, front 2D pour un contenu 2D.
- La vue d'une caméra du monde existe dans le viewport principal (ADR-0276, `CasaEngine.Editor/Runtime/EditorCameraPreviewView.cs:15`), pas dans le viewport d'aperçu.
- Le monde d'aperçu est choisi par `CutscenePreviewWorldResolver.Resolve` (`CasaEngine.EditorServices/Cutscenes/CutscenePreviewWorldResolver.cs:35`) : monde retenu pour la cutscene, mondes dont elle est la cutscene de démarrage, premier monde du projet, puis les autres par nom de fichier. Le choix retenu est un réglage de l'éditeur (`.casaeditor/cutscene-preview.editor.json`, ADR-0135).
- Le `.world` est lu par `World.Load` (par exemple `startup_cutscene_asset_id`, `CasaEngine/Framework/Scene/World/World.cs:1464`) et écrit par `EditorEntityJsonSerializer` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`). Aucun drapeau ne marque un monde de démonstration ou réservé à l'éditeur.
- Le jeu charge un monde par `GameManager.SetWorldToLoad(string)` ou `SetWorldToLoad(World)`, puis `GameManager.UpdateWorld` (`CasaEngine/Framework/Application/GameManager.cs:128`).
- Les propriétés d'un composant marquées `[SerializedProperty]` n'acceptent que des scalaires, des vecteurs, `Guid`, `Color` et les énumérations (`CasaEngine/Core/Serialization/SerializedProperties.cs:43`). Une table rôle → entité demande un `Load` propre au composant et un cas dans `EditorEntityJsonSerializer.SaveComponentCore` (`:238`, comme `SkinnedMeshComponent` à `:286`).
- Mesure du 2026-12-12 dans l'éditeur réel (hors de ce dépôt) : un clip à squelette joué par une cutscene s'anime dans l'aperçu, et deux seeks au même temps donnent la même image. La ligne « Unverified » sur l'animation à squelette dans `docs/editor/cutscene-editor.md` est donc fausse.
- `Projects/SkinnedAnimationSample` a un personnage à squelette, ses clips et un monde (`DefaultWorld.world`) : base possible de l'exemple.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'aperçu 3D utilise la caméra orbitale de l'éditeur, cadrée sur les entités liées aux rôles, avec un bouton pour passer à la caméra du monde. |
| D2 | Un drapeau du `.world` marque un monde de démonstration ; le jeu refuse de le charger ; l'éditeur l'ouvre et l'édite comme un autre monde. |
| D3 | Les liaisons sont un composant par cutscene liée, sur une entité du monde de démonstration : la cutscene, l'entité de chaque rôle, la valeur de chaque paramètre. Équivalents : `PlayableDirector.SetGenericBinding` (https://docs.unity3d.com/ScriptReference/Playables.PlayableDirector.SetGenericBinding.html) et les « Binding Overrides » de `ALevelSequenceActor` (https://dev.epicgames.com/documentation/unreal-engine/API/Runtime/LevelSequence/ALevelSequenceActor). Les paramètres de lecture sont une extension propre au moteur. |
| D4 | Les entités que la cutscene ne joue pas restent dans leur pose d'origine : l'aperçu ne leur joue aucun clip de repos. |
| D5 | La cutscene reste générique : rien de la liaison n'entre dans le `.cutscene`. |
| D6 | Le composant de liaison est une donnée de l'éditeur : le jeu ne le lit jamais pour jouer (il ne charge pas de monde de démonstration, D2). |
| D7 | Seul le jeu refuse un monde de démonstration : la politique d'exécution `GameplayExecutionPolicies.Runtime`. L'éditeur l'ouvre, le recharge et le joue (Play de l'éditeur autorisé, réponse de l'auteur du 2026-12-12). |

## Choix tranchés

Réponse retenue par l'auteur le 2026-12-12 : (a), la première de chaque ligne, en gras.

| Réf | Question | Réponses possibles |
|---|---|---|
| P1 | La clé du `.world` et le refus du jeu ? | **(a) `"demo_world": true`, écrite seulement quand elle est vraie ; sous la politique du jeu (D7), `GameManager` refuse un monde de démonstration (chargé par nom ou donné tout fait) : il écrit une erreur qui nomme le monde et garde le monde courant. Sans monde courant (le premier monde du projet est un monde de démonstration), il lève une `InvalidOperationException` qui nomme le monde, comme pour un `FirstWorldLoaded` absent.** (b) Même clé, mais le refus lève une exception. |
| P2 | Quel monde l'aperçu propose-t-il d'abord ? | **(a) Le monde retenu pour la cutscene, puis les mondes de démonstration qui la lient, puis l'ordre actuel.** (b) Les mondes de démonstration qui la lient d'abord, même avant le monde retenu. |
| P3 | Quand l'aperçu est-il en 3D ? | **(a) Un bouton 2D / 3D dans la barre de transport ; 3D par défaut quand le monde d'aperçu lie la cutscene, 2D sinon (comportement actuel) ; le choix est retenu par cutscene dans `.casaeditor/cutscene-preview.editor.json`.** (b) 3D pour tout monde de démonstration, 2D pour les autres, sans bouton. |
| P4 | Deux composants du même monde lient la même cutscene ? | **(a) L'aperçu prend le premier dans l'ordre des entités et l'écrit dans sa ligne d'état.** (b) Une liste pour choisir la liaison. |
| P5 | Un rôle lié à un nom d'entité absent du monde ? | **(a) La lecture est `Invalid`, avec un message qui nomme le rôle et l'entité, comme un rôle non lié aujourd'hui.** (b) Le rôle est ignoré et la lecture continue sans lui. |
| P6 | Le nom du composant ? | **(a) `CutsceneBindingComponent`, affiché « Cutscene Binding ».** (b) `CutscenePreviewBindingComponent`, affiché « Cutscene Preview Binding ». |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/cutscene-demo-worlds`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout passe, dont les tests neufs du drapeau, du composant, du choix du monde d'aperçu et de la lecture avec liaisons.
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Smoke : l'éditeur ouvert sur l'exemple (T3.2) montre la cutscene à rôles dans le monde de démonstration, en 3D, cadrée sur les deux personnages ; `Play`, seek et image par image marchent ; le bouton de la caméra du monde montre la vue de la caméra du monde. Le refus du jeu est prouvé par les tests de T1.1 (chemin de démarrage compris), pas par le Launcher : faire du monde de démonstration le premier monde de l'exemple changerait aussi le monde ouvert par l'éditeur.
- Recette de l'auteur sur cet exemple.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR des mondes de démonstration

- Objectif : une ADR (`Proposed`) qui fixe D1 à D7 et les réponses P1 à P6, avec les références d'Unity et d'Unreal de D3. Prochain numéro libre de `docs/decisions/README.md` au moment de l'écrire.
- Fichiers : `docs/decisions/<n>-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md`, `docs/decisions/README.md`, ce plan.
- Validation : `bash Tools/check-docs.sh --strict` sans violation.
- Note de validation (2026-12-12) : ADR-0313 écrite et indexée ; `check-docs --strict` sans violation.
- Commit : `docs(decisions): record demo worlds that bind the roles of a previewed cutscene`

---

## Phase 1 — Runtime

### ✅ T1.1 — Le drapeau de monde de démonstration

- Objectif : `World.IsDemoWorld`, lu par `World.Load` et écrit par `EditorEntityJsonSerializer` selon P1 ; `GameManager` refuse un monde de démonstration selon P1 et D7.
- Fichiers : `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, `CasaEngine/Framework/Application/GameManager.cs`, tests dans `CasaEngine.Tests`.
- Chemins vérifiés le 2026-12-12 : l'éditeur ouvre un monde par `SetWorldToLoad(World)` après avoir vidé le monde courant (`CasaEngine.Editor/GameEditor.cs:5514-5518`), charge son monde de départ par nom (`GameEditor.cs:1568`), recharge après un build de scripts (`GameEditor.cs:1462-1465`), et le Play de l'éditeur installe sa copie (`CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:55-57`), sous les politiques `EditorPreview` et `EditorSimulation`. L'aperçu des cutscenes ne passe pas par `GameManager` (`CutscenePreviewSession.cs:617-627`). Un chargement par nom vide le monde courant avant de charger le nouveau (`GameManager.cs:153`, puis `:169`) ; le démarrage charge `FirstWorldLoaded` par nom sans monde courant (`GameManager.cs:117-124`).
- Étapes :
  1. Lire et écrire la clé ; un fichier sans la clé reste un monde normal (rien à migrer).
  2. Le refus ne vaut que sous `GameplayExecutionPolicies.Runtime` (D7) : sous les politiques de l'éditeur, rien ne change.
  3. Chargement par nom : lire la seule clé `demo_world` du fichier, sans charger le monde, **avant** de vider le monde courant ; refusé, le monde courant n'est pas vidé et la demande est oubliée. Sans monde courant : `InvalidOperationException` qui nomme le monde (P1).
  4. Monde donné tout fait : refusé, il n'est pas installé et le monde courant reste (l'appelant garde le monde refusé, comme ADR-0253 le dit d'un monde donné).
  5. Tests : aller-retour de la clé ; absence de la clé ; sous la politique du jeu, refus par nom avec le monde courant ni vidé ni remplacé, refus tout fait, refus du monde de démarrage par une exception qui le nomme ; sous les politiques de l'éditeur (`EditorPreview`, `EditorSimulation`), un monde de démonstration s'installe par nom et tout fait.
- Validation : builds, tests.
- Note de validation (2026-12-12) : `World.IsDemoWorld` et `DemoWorldFlag` (lecture du document, et de la seule clé d'un fichier) ; `GameplayExecutionPolicy.RefusesDemoWorlds`, vrai pour `Runtime` seulement ; `GameManager` refuse par nom (clé lue avant de vider le monde courant ; un chemin inconnu vide toujours le monde courant avant de lever, comme avant) et tout fait. 19 tests neufs dans `CasaEngine.Tests/Scene/DemoWorldTests.cs`. Le chargement par nom accepté sous une politique de l'éditeur est prouvé jusqu'au vidage du monde courant : la suite demande un jeu lancé. Builds : 0 erreur. Tests : 11833/11833. Instables avant ce chantier, hors périmètre : les tests d'allocation nulle `WalkMeshStep_DoesNotAllocate` et `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` échouent parfois dans la suite complète, et passent seuls ; sur le même build, une suite complète est passée entière.
- Commit : `feat(world): mark a world as a demo world that the game refuses to load`

### ✅ T1.2 — Le composant de liaison

- Objectif : le composant de P6, avec l'id de la cutscene (`Guid`), la table rôle → nom d'entité et la table paramètre → valeur ; `Load` propre, cas dans `EditorEntityJsonSerializer.SaveComponentCore` ; le composant ne fait rien en jeu (D6).
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/<nom>.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, tests.
- Étapes :
  1. Format JSON additif : `"cutscene_asset_id"`, `"roles": { "<rôle>": "<nom d'entité>" }`, `"parameters": { "<nom>": <nombre> }`, ordre stable à l'écriture.
  2. Valeurs invalides (rôle au nom invalide selon `CutsceneRoles.IsValidName`, nombre non fini) signalées au chargement avec le contexte, et ignorées.
  3. Tests : aller-retour, tables vides, valeurs invalides.
- Validation : builds, tests.
- Note de validation (2026-12-12) : `CutsceneBindingComponent` (« Cutscene Binding ») avec `SetRole`, `SetParameter`, `Remove*`, `Clone`, `Load` qui écarte et signale les entrées invalides ; écrit par `EditorEntityJsonSerializer.SaveCutsceneBindingComponent`, noms en ordre ordinal. 7 tests neufs (`CasaEngine.Tests/Scene/CutsceneBindingComponentTests.cs`). Builds : 0 erreur. Tests : 11840/11840.
- Commit : `feat(cutscenes): add a component that binds the roles and parameters of a cutscene in a world`

---

## Phase 2 — Éditeur

### ✅ T2.1 — Le choix du monde d'aperçu

- Objectif : `CutscenePreviewWorldResolver` classe les mondes de démonstration qui lient la cutscene selon P2, en lisant le `.world` sans le charger, comme il lit déjà `startup_cutscene_asset_id`.
- Fichiers : `CasaEngine.EditorServices/Cutscenes/CutscenePreviewWorldResolver.cs`, son appelant dans `CutsceneAssetInspectorPanel.cs`, tests du résolveur.
- Validation : builds, tests du résolveur (ordre, monde retenu, plusieurs mondes de démonstration).
- Note de validation (2026-12-12) : `CutscenePreviewWorldCandidate.BoundCutsceneAssetIds` et `Binds` ; rang 1 pour un monde de démonstration qui lie la cutscene, entre le monde retenu et le monde de démarrage ; `ReadBoundCutsceneAssetIds` lit les liaisons du `.world` sans le charger (seulement les entités écrites dans le monde) ; le panneau les lit pour chaque monde. 4 tests neufs. Builds : 0 erreur. Tests : 11843/11844, le seul échec étant `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, instable (noté en T1.1) ; lancés seuls, les 43 tests d'allocation nulle échouent aussi parfois, sans aucun code de ce chantier dans leur chemin.
- Commit : `feat(editor): offer the demo worlds that bind a cutscene for its preview`

### ✅ T2.2 — L'aperçu joue avec les liaisons

- Objectif : quand le monde d'aperçu a un composant de liaison pour la cutscene ouverte, `CutscenePreviewSession` résout les noms d'entité dans sa copie du monde et appelle `Play(copy, roles, parameters)` ; P4 et P5 s'appliquent ; sans liaison, rien ne change.
- Fichiers : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`, la ligne d'état de l'aperçu, tests.
- Validation : builds, tests (liaison complète jouée, entité absente, paramètre absent, deux liaisons, monde sans liaison inchangé).
- Note de validation (2026-12-12) : `CutscenePreviewBindings.Resolve` (EditorServices) trouve la première liaison de la cutscene dans le monde, entités puis enfants, et résout les noms ; un nom absent donne une erreur qui nomme le rôle et l'entité (P5), plusieurs liaisons une note (P4). `CutscenePreviewSession.Launch` joue avec les rôles et paramètres liés, sinon comme avant ; `BindingNote` est affichée dans la ligne d'état. `CutscenePreviewRoleReport.Describe(messages, bindingUsed)` attribue à la liaison le rôle ou le paramètre manquant. 5 tests neufs. Builds : 0 erreur. Tests : 11849/11849. Reste à voir dans l'éditeur avec l'exemple de T3.2.
- Commit : `feat(editor): play a previewed cutscene with the roles and parameters its demo world binds`

### ✅ T2.3 — L'aperçu en 3D, cadré sur les entités liées

- Objectif : le viewport d'aperçu passe en perspective selon P3, avec la caméra orbitale ; le cadrage d'entrée prend les entités liées aux rôles quand il y en a, toutes les entités sinon.
- Fichiers : `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs` si un réglage manque, `CasaEngine.EditorServices/Cutscenes/CutscenePreviewSettings.cs` si P3 (a).
- Validation : builds, tests ; l'éditeur lancé sur l'exemple montre les deux personnages en 3D ; capture.
- Note de validation (2026-12-12) : bouton « View: 2D / View: 3D » sur la ligne du temps (la ligne de transport n'a plus de place à 1600 px) ; vue retenue par cutscene dans `cutscene-preview.editor.json` (clé `views`, écrite seulement quand un choix existe), 3D par défaut quand le monde lie la cutscene ; cadrage sur les entités liées aux rôles, toutes les entités sinon. 2 tests neufs. Builds : 0 erreur. Tests : 11849/11851 ; les deux échecs, `WalkMeshStep_DoesNotAllocate` (instable, T1.1) et `OpenAlCallbackDeviceLossTests` (mesure de durée en millisecondes, 3/3 lancé seul), sont hors du chemin de ce chantier. Éditeur sur l'exemple de T3.2 (non encore committé) : `DemoWorld.world` choisi, « Preview: Paused. Bindings: 'Bindings'. », les deux soldats en 3D, le premier en marche vers le second à 1 s ; capture prise. Les personnages sont noirs : le monde de l'exemple n'a pas de lumière (à ajouter en T3.2).
- Commit : `feat(editor): preview a cutscene in 3D, framed on the entities its roles bind`

### ✅ T2.4 — La caméra du monde dans l'aperçu

- Objectif : un bouton de la barre de transport montre l'aperçu par la caméra du monde (D1), en réutilisant ce qui rend la vue d'une caméra dans le viewport principal (ADR-0276) si sa lecture le permet.
- Fichiers : à fixer après la lecture de `EditorCameraPreviewView` et de son appelant dans `WorldViewportPanel`.
- Étapes :
  1. Lire le rendu par caméra du viewport principal et dire s'il s'applique au viewport d'aperçu.
  2. S'il ne s'applique pas sans changement d'architecture : ⚠️ Blocked, question dans « Points ouverts ».
- Validation : builds ; capture de l'aperçu par la caméra du monde de l'exemple.
- Note de validation (2026-12-12) : lecture faite. Le rendu par caméra du viewport principal (pilote, P6 d, et vue de coin `EditorCameraPreviewView`) passe par `_renderView.Camera`, une surface à l'aspect de la caméra (`EditorCameraPilotSession.FitToAspect`) et une image en `Stretch.Uniform` ; il s'applique sans changement d'architecture. `WorldViewportPanel.SetLookThroughCamera` regarde le monde de remplacement par une de ses caméras, sans la déplacer ni la redimensionner ; un changement de monde l'abandonne. Bouton « World camera » sur la ligne du temps : la première caméra des entités du monde, comme le mode Play ; « none » sans caméra. Builds : 0 erreur. Tests : 11852/11853, le seul échec étant le compte des fichiers `.cutscene` du dépôt (21 au lieu de 20), dû à la cutscene de l'exemple, non encore committée, mis à jour en T3.2. Capture : l'aperçu de l'exemple par sa caméra, au format 16:9 avec des bandes ; pour la prendre, le bouton a été mis à « on » par défaut le temps d'un build, puis remis.
- Commit : `feat(editor): show the cutscene preview through the camera of its world`

### ✅ T2.5 — Éditer les liaisons dans l'Inspector

- Objectif : l'Inspector du composant de liaison propose la cutscene (liste des cutscenes du catalogue), une ligne par rôle déclaré par la cutscene avec la liste des entités du monde, une ligne par paramètre que ses actions lisent ; chaque changement est une entrée d'historique.
- Fichiers : l'Inspector des composants (ADR-0308), tests de l'éditeur.
- Validation : builds, tests ; dans l'éditeur, lier les deux rôles de l'exemple puis rejouer l'aperçu ; capture.
- Note de validation (2026-12-12) : `CutsceneBindingComponentEditor`, inscrit dans `ComponentEditorRegistry` : liste `Cutscene` (cutscenes du catalogue), catégorie `Roles` (une liste par rôle déclaré, noms des entités du monde, enfants compris), catégorie `Play parameters` (un nombre par paramètre lu par les actions) ; chaque changement passe par `ApplyValueChange` (une entrée d'historique) ; les entrées que la cutscene n'utilise plus restent dans le fichier et sont listées. `CutsceneBindingSlots` (EditorServices) donne rôles, paramètres et noms d'entités : 4 tests neufs. Builds : 0 erreur. Tests : 11856/11857, le seul échec étant le compte des fichiers `.cutscene` (exemple non encore committé, T3.2). Éditeur : `DemoWorld.world`, entité `Bindings` sélectionnée, l'Inspector montre `Approach`, `self` → Hero, `target` → Enemy, `reach` 0.5 ; capture. Le changement des listes à la souris n'a pas été joué par l'automatisation, qui ne sait pas les ouvrir : il reste à la recette.
- Commit : `feat(editor): edit the role and parameter bindings of a cutscene in the Inspector`

---

## Phase 3 — Documentation, exemple et vérification

### ✅ T3.1 — Documentation

- Objectif : `docs/editor/cutscene-editor.md` (aperçu avec liaisons, 3D, caméra du monde ; la ligne « Unverified » sur l'animation à squelette remplacée par le comportement mesuré), la doc du format `.world` et du composant, avec leurs en-têtes `Verified against`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Note de validation (2026-12-12) : `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (clé `demo_world`, section « Demo worlds and bound previews », format du composant), `docs/engine/world-execution-policy.md` (`RefusesDemoWorlds`), `docs/editor/cutscene-editor.md` (rôles liés, ordre des mondes, boutons `View` et `World camera` ; la ligne « Unverified » sur l'animation à squelette remplacée par le comportement mesuré sur l'exemple), `docs/editor/editor-inspector.md` (l'éditeur du composant) ; la doc dit que `demo_world` se tape dans le fichier. `bash Tools/check-docs.sh --strict` : 0 violation.
- Commit : `docs(cutscenes): document demo worlds and bound previews`

### ✅ T3.2 — Exemple

- Objectif : dans `Projects/SkinnedAnimationSample`, une cutscene à deux rôles (`self`, `target`), un monde de démonstration avec deux personnages et son composant de liaison ; le README dit quoi regarder.
- Validation : l'éditeur ouvert sur l'exemple joue la cutscene dans l'aperçu ; le Launcher lancé sur l'exemple démarre sur son premier monde, qui n'est pas le monde de démonstration ; captures.
- Note de validation (2026-12-12) : `DemoWorld.world` (caméra, `Hero`, `Enemy`, lumière directionnelle, `Bindings`), `Cutscenes/Approach.cutscene` (rôles `self` et `target`, paramètre `reach`), deux entrées du catalogue, README. `CutsceneSaveTests` compte 21 fichiers `.cutscene` ; `DemoWorldSampleDataTests` (2 tests) vérifie le drapeau, le premier monde du projet et la cohérence de la liaison. Builds : 0 erreur. Tests : 11858/11859, le seul échec étant `SolidInteractionTests.Query_DoesNotAllocate`, de la même famille instable qu'en T1.1 (52/52 trois fois lancé seul). Éditeur : l'aperçu de `Approach` joue dans `DemoWorld.world`, soldats éclairés ; capture. Launcher sur l'exemple : démarre sur `DefaultWorld.world` (un soldat) ; capture. Mesure en plus : avec une copie du projet dont `FirstWorldLoaded` est `DemoWorld.world` (copie supprimée), le Launcher s'arrête sur `InvalidOperationException: The world 'DemoWorld.world' is a demo world (demo_world): the game does not load it, and there is no other world to keep.`
- Commit : `feat(samples): show a cutscene with roles previewed in a demo world`

### ✅ T3.3 — Vérification et recette

- Objectif : un vérificateur indépendant contre la validation globale ; puis la recette de l'auteur sur l'exemple.
- Validation : verdict CONFIRMED ; la recette reste 🧪 jusqu'à l'auteur.
- Note de validation (2026-12-12) : vérificateur indépendant sur `1ee655585..cbd0053f8` : **CONFIRMED**. Builds 0 erreur ; tests 11859/11859 ; les 8 affirmations (format, refus du jeu seul, composant, aperçu lié, vue et caméra du monde, Inspector, exemple, noms du dépôt public) confirmées par le code et les tests. Réserves différées (P3/P4, voir « Points ouverts ») : un paramètre absent ne peut pas être fixé à 0 dans l'Inspector, et annuler sa première valeur ne le retire pas ; la note de liaison reste affichée après un changement de monde jusqu'au lancement suivant ; la bascule 2D→3D sur un même monde garde l'angle de face ; trois commentaires XML déplacés par les insertions ; lecture complète de chaque `.world` à l'ouverture de l'aperçu ; `"demo_world": null` lu comme false. Reste la recette de l'auteur (interface : aperçu, 2D/3D, caméra du monde, listes de l'Inspector, Launcher).
- Correctifs après vérification (2026-12-12, demande de l'auteur) : les deux P3. (1) Un paramètre de la liaison passe par une valeur `float?` dans l'historique : un paramètre absent peut être mis à 0, et annuler sa première valeur le retire (`CutsceneBindingComponentEditor.CreateParameterProperty`, 3 tests neufs dans `CutsceneBindingComponentEditorTests`). (2) `CutscenePreviewSession` vide `BindingNote` au changement de monde et au début de chaque lancement, avant le chargement du monde (vérifié par la lecture du code : la session demande le runtime de l'éditeur, sans test unitaire). Builds : 0 erreur. Tests : 11862/11862.
- Recette (2026-12-13) : l'auteur accepte la recette dans l'éditeur, sur l'exemple au commit `fd7d3db95` (aperçu de `Approach` dans `DemoWorld.world`, vue 2D/3D, caméra du monde, listes de l'Inspector). Le diagnostic de l'éditeur montre que la dernière lecture de l'aperçu s'est terminée sans erreur.
- Commit : `docs(plan): record the verification of demo worlds`

---

## Points ouverts

- (T3.3, P4) Bascule 2D→3D sur le même monde : l'angle 45°/30° n'est pas réappliqué ; commentaires XML déplacés (`SaveLensFlareComponent`, `SetWorldOverrideKeepingCamera`, `ApplyPreviewWorldToViewport`) ; `ReadBoundCutsceneAssetIds` pourrait tester `demo_world` avant de charger le document ; `"demo_world": null` lu comme false (documenté).

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le rendu par la caméra du monde (ADR-0276) est fait pour le viewport principal, en mode édition. Sa réutilisation dans le viewport d'aperçu n'est pas lue : T2.4 la lit d'abord et s'arrête si elle demande un changement d'architecture. | T2.4 |
| O2 | L'aperçu joue sur le directeur du monde, au temps des images de l'éditeur ; une cutscene jouée en jeu sur l'horloge avancée par le jeu (ADR-0304) peut différer d'une fraction d'image. Hors de ce plan ; à noter dans la doc. | T3.1 |

## Hors périmètre

- La timeline avec une ligne par rôle, les barres de clip à leur durée et les marqueurs d'événement : plan à part (« pistes par rôle »).
- Un clip de repos pour les entités non jouées (D4).
- Jouer une cutscene en jeu depuis le composant de liaison (D6) : le jeu continue de lier les rôles par code.
- Un aperçu sur l'horloge avancée par le jeu.
