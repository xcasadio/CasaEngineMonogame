# Plan agent IA — Résolution « fenêtre » par monde et mode tamponné natif

Demande d'un projet consommateur, arbitrée avec l'auteur le 2026-12-10 : une scène 3D doit pouvoir être rendue à la résolution de la fenêtre, soit sur toute la fenêtre, soit dans un cadre aux proportions fixes avec des bandes, sans perdre la passe plein écran qui couvre la fenêtre entière (ADR-0294).
Les décisions D1 → D5 ci-dessous ont été arbitrées avec l'auteur le 2026-12-10 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

- Un monde peut déclarer qu'il n'utilise aucune résolution virtuelle, même quand le projet en déclare une : sa vue prend alors toute la fenêtre, comme dans un projet sans réglage.
- Un nouveau mode tamponné, `NativeFit`, présente l'image comme `BufferedFit` (proportions de la taille déclarée, facteur libre, bandes noires), mais la cible de rendu a la taille du rectangle présenté, en pixels de la fenêtre : la scène et ses écrans sont rendus à la résolution native, puis recopiés 1:1. La portée `Window` de la passe plein écran s'y applique comme à tout mode tamponné.
- L'éditeur relit et réécrit les deux formes ; une ADR les enregistre ; des tests et la démo `Projects/BufferedResolutionSample` les couvrent.

Le chantier ne livre ni mipmaps, ni réglage de couleur des bandes, ni édition de `virtual_resolution` dans l'inspecteur (voir « Hors périmètre »).

## État vérifié du dépôt (2026-12-10)

Lu sur `main` à `4ba55c6d` (égal à `origin/main`), en lecture seule.

- **Lecture du `.world`.** `WorldVirtualResolutionReader.Read` exige un objet avec `width`, `height` (entiers 1..int.MaxValue) et un `mode` facultatif parmi `IntegerFit`, `BufferedIntegerFit`, `BufferedFit` ; un `null` ou une clé absente donnent null (`CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs:14-50`).
- **Composition.** Un bloc de monde null retombe sur le projet (`CasaEngine/Framework/Application/WorldVirtualResolutionState.cs:15-21`) : aucune forme ne permet aujourd'hui à un monde d'écarter la résolution du projet. `ScaleUI` vient toujours du projet (`:24-30`) ; il donne la résolution de conception des écrans pilotés par données au runtime (`GameManager.cs:449, 471`) et sert à l'aperçu des écrans de l'éditeur (`CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewLayout.cs:68`).
- **Modes.** `VirtualResolutionMode` et `IsBuffered()` : `CasaEngine/Framework/Configuration/Project/VirtualResolutionSettings.cs:4-30`. `IntegerFit` dessine dans le tampon arrière au facteur entier (`VirtualResolutionLayout.cs:58-105`). Les modes tamponnés créent une `RenderTargetSurface` de la taille virtuelle et un `VirtualResolutionPresenter` (`DefaultRuntimeViewBootstrapper.cs:82-101`) ; la caméra prend la taille virtuelle (`VirtualResolutionRuntime.cs:44-56`) ; un redimensionnement de la fenêtre ne recalcule que le rectangle présenté (`VirtualResolutionRuntime.cs:93-103`, `VirtualResolutionPresenter.cs:61-62`).
- **Présentation.** `ComputePresentation` donne le rectangle des deux modes tamponnés, `BufferedFit` au facteur libre, arrondi à l'inférieur (`VirtualResolutionLayout.cs:107-151`). Le présentateur vide le tampon arrière en noir et dessine la cible dans `PresentedRect`, en `PointClamp` pour `BufferedIntegerFit`, `LinearClamp` sinon (`VirtualResolutionPresenter.cs:82-114`).
- **Conversions de position.** `WindowToVirtual` et `WindowToVirtualPixel` (`VirtualResolutionPresenter.cs:66-79`) servent au gestionnaire de vues (`ViewManager.cs:486`), au routeur d'entrée (`InputRouter.cs:265`) et à l'hôte d'UI (`ViewRenderHost.cs:74`) ; tous trois veulent des pixels de la cible de la vue.
- **Cible redimensionnable.** `RenderTargetSurface` a `RequestResize`, `EnsureSize` et `ApplyPendingResize` (`CasaEngine/Framework/Rendering/RenderTargetSurface.cs:62-111`).
- **Passe plein écran.** La portée `Window` exige une vue montrée par un `VirtualResolutionPresenter` non libéré (`RenderPipeline.cs:428-437`) ; elle lit `PresentedRect` et la taille du tampon arrière (`RenderPipeline.cs:717-752`, ADR-0294).
- **Redimensionnement.** `OnWindowClientSizeChanged` ne fait rien quand aucune résolution virtuelle n'est active (`CasaEngine/Framework/Application/CasaEngineGame.cs:381-404`, retour anticipé `:391-394`) : la vue et sa caméra gardent alors la taille d'avant. Au runtime, `ScreenSizeWidth`/`ScreenSizeHeight` rendent `Window.ClientBounds` (`:136-164`) ; la reprise d'un monde endormi refait les vues avec eux (`GameManager.cs:628-636`, `DefaultRuntimeViewBootstrapper.cs:25-26`).
- **Éditeur.** Sous gestion externe des vues, aucune résolution virtuelle n'est appliquée (`WorldVirtualResolutionState.cs:20`). `EditorEntityJsonSerializer` réécrit `width`, `height` et `mode` quand le monde a un bloc (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:72-80`) : une forme sans taille serait mal réécrite aujourd'hui.
- **Démo.** `Projects/BufferedResolutionSample` (`TitleWorld.world`, `FitWorld.world`) montre déjà les modes tamponnés.
- **Arbre de travail.** Dossiers `.casaeditor` non suivis dans `Projects/PixelUiSample` et `Projects/SpriteCutsceneSample` : à l'auteur, jamais indexés.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un monde écarte la résolution virtuelle du projet par `"virtual_resolution": { "mode": "Window" }`, sans `width` ni `height` (une taille avec `Window` est refusée au chargement, en nommant le monde). La résolution active de ce monde est null : sa vue prend toute la zone de mise en page. Contrairement à un projet sans réglage, un monde `Window` suit les redimensionnements de la fenêtre par l'utilisateur : sa vue, sa caméra et les bornes de ses écrans sont mises à jour (le retour anticipé de `OnWindowClientSizeChanged` ne s'applique pas à lui). `Window` n'est accepté que dans un `.world`, pas dans le réglage du projet. |
| D2 | Nouveau mode `NativeFit` : `IsBuffered()` vrai ; le rectangle présenté est celui de `BufferedFit` ; la cible a la taille de ce rectangle et la suit à chaque redimensionnement de la fenêtre ; la caméra et les écrans de la vue prennent la taille de la cible ; le présentateur recopie la cible 1:1 (`PointClamp`) ; `WindowToVirtual` rend des pixels de la cible (origine retranchée, sans changement d'échelle). `width` et `height` ne donnent que les proportions et restent exposés comme taille de conception. |
| D3 | La portée `Window` de la passe plein écran s'applique à `NativeFit` sans changement de son code ; `ViewSize`, `TexelSize` et `PresentedRect` gardent leur sens. |
| D4 | L'éditeur relit et réécrit `Window` (sans taille) et `NativeFit` à l'identique ; un monde sans bloc reste sans bloc. |
| D5 | Une ADR (`ADR-0300`, numéro à revérifier à l'écriture) enregistre D1 à D4 ; ADR-0087 et ADR-0294 ne sont pas réécrites, elles reçoivent une ligne « See also ». |

## Règles d'exécution pour l'agent

- **Branche dédiée `feature/native-resolution`**, créée depuis `main` (`4ba55c6d`). Si `main` a bougé, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln`, et `dotnet build CasaEngine.Editor.MonoGame.sln` pour T2.1) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé.
- Si une vérification visuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, nouveaux tests compris.
- Démo `Projects/BufferedResolutionSample` : un monde `Window` couvre toute la fenêtre alors que le projet déclare une résolution virtuelle, et la couvre encore après un redimensionnement ; un monde `NativeFit` montre une scène nette (pas de pixels agrandis) dans un cadre aux proportions déclarées, avec des bandes ; redimensionner la fenêtre garde la scène nette ; un effet plein écran en portée `Window` couvre les bandes.

---

## Phase 1 — Lecture et runtime

### ✅ T1.1 — Lire `Window` dans un `.world`

- Objectif : D1 côté lecture et composition.
- Fichiers : `CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs`, `CasaEngine/Framework/Application/WorldVirtualResolutionState.cs`, le type porteur de la déclaration du monde (à choisir au plus petit : un indicateur à côté de `VirtualResolutionSettings`), `CasaEngine.Tests/…` (tests du lecteur et de la composition).
- Étapes :
  1. Le lecteur accepte `{ "mode": "Window" }` sans taille et refuse `Window` avec une taille, ou une taille absente avec un autre mode, en nommant le monde et la clé ; le message des modes acceptés liste `Window` et `NativeFit`.
  2. La composition donne null pour un monde `Window`, quel que soit le projet.
  3. Le réglage du projet refuse `Window`.
  4. Un monde `Window` suit les redimensionnements (D1) : `OnWindowClientSizeChanged` appelle `OnScreenResized` pour lui ; un projet sans aucun réglage garde son comportement actuel.
- Validation : tests unitaires des cas acceptés et refusés, de `Active()` pour un monde `Window` avec et sans réglage de projet, et d'un redimensionnement pendant un monde `Window` sous un projet qui déclare une résolution virtuelle (rectangle de la vue et viewport de la caméra à la nouvelle taille) ; build et tests.
- Commit : `feat(world): let a world use the whole window whatever the project's virtual resolution`
- Note (2026-12-10) : `World.UsesWindowResolution` porte la déclaration (O1 : un booléen à côté de `VirtualResolution`, qui reste null) ; `WorldVirtualResolutionState.UsesWindow` ; `VirtualResolutionRuntime.ShouldFollowUserResize` décide si un redimensionnement est suivi (`CasaEngineGame.WorldFollowsWindow`, jamais dans l'éditeur). Build de `CasaEngine.MonoGame.sln` : 0 erreur ; tests : 11 187 réussis (un échec isolé au premier passage, réussi au second : test instable, sans rapport avec ces fichiers). Le message des modes acceptés ne liste pas encore `NativeFit` (T1.2).

### ✅ T1.2 — Mode `NativeFit`

- Objectif : D2 et D3.
- Fichiers : `VirtualResolutionSettings.cs` (enum, `IsBuffered`), `WorldVirtualResolutionReader.cs`, `ProjectSettingsHelper.cs` (si le projet peut le déclarer : oui, comme les autres modes tamponnés), `VirtualResolutionLayout.cs` (`ComputePresentation`), `VirtualResolutionPresenter.cs` (taille de la cible, copie 1:1, `WindowToVirtual`), `DefaultRuntimeViewBootstrapper.cs` (cible à la taille présentée), `VirtualResolutionRuntime.cs` (caméra à la taille de la cible, redimensionnement de la cible avec la fenêtre), tests.
- Étapes :
  1. `ComputePresentation` rend pour `NativeFit` le rectangle de `BufferedFit`.
  2. À la création de la vue, la cible a la taille de ce rectangle ; à chaque redimensionnement, la cible est redimensionnée (`RenderTargetSurface.RequestResize` puis application avant le rendu), la caméra et les bornes des écrans suivent.
  3. Le présentateur recopie la cible dans `PresentedRect` en `PointClamp` ; `WindowToVirtual` retranche l'origine sans changer d'échelle ; `VirtualWidth`/`VirtualHeight` restent la taille déclarée, une propriété nouvelle donne la taille de la cible.
  4. Vérifier, sans changer leur code si possible, le gestionnaire de vues, le routeur d'entrée, l'hôte d'UI et la portée `Window` de la passe plein écran avec le nouveau mode.
  5. Vérifier aussi la reprise d'un monde endormi (`GameManager.ResumeWorld`, ADR-0293), qui refait la résolution virtuelle et les vues : un monde `NativeFit` repris retrouve une cible à la taille présentée, un monde `Window` repris retrouve toute la fenêtre.
- Validation : tests de `ComputePresentation`, du présentateur (taille de cible, `WindowToVirtual`), du redimensionnement ; build et tests.
- Commit : `feat(rendering): add a buffered mode that renders at the presented size`
- Note (2026-12-10) : `VirtualResolutionPresenter.TargetWidth`/`TargetHeight` (taille présentée en `NativeFit`, taille virtuelle sinon) ; `Resize` redimensionne aussitôt la cible possédée (`RenderTargetSurface.EnsureSize`) ; `WindowToVirtual` rend des pixels de la cible ; copie en `PointClamp` ; `FrameBufferedCamera` prend la taille de la cible ; le bootstrapper crée la cible à la taille présentée. Étape 4 : le gestionnaire de vues, le routeur d'entrée et l'hôte d'UI passent tous par `WindowToVirtual`, sans autre changement ; la portée `Window` lit `PresentedRect` et la taille du tampon arrière, inchangées. Étape 5 : la reprise refait la vue par le même bootstrapper. Build : 0 erreur ; tests : 11 192 réussis, dont deux tests GPU (`BufferedViewGpuTests`) et trois tests du présentateur ; un passage précédent sur des binaires de test périmés avait vu échouer deux tests d'allocation de la physique, réussis ensuite.

## Phase 2 — Éditeur, ADR, démo

### ✅ T2.1 — L'éditeur relit et réécrit les deux formes

- Objectif : D4.
- Fichiers : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`, tests de sérialisation s'il en existe pour ce bloc.
- Étapes : écrire `{ "mode": "Window" }` sans taille pour un monde `Window` ; écrire `NativeFit` comme les autres modes ; un monde sans bloc reste sans bloc.
- Validation : aller-retour lecture puis écriture des deux formes (test, ou recette dans l'éditeur notée) ; build de la solution de l'éditeur.
- Commit : `feat(editor): keep the window and native virtual resolutions of a world when saving`
- Note (2026-12-10) : `EditorEntityJsonSerializer.SaveWorld` écrit `{ "mode": "Window" }` seul pour un monde qui utilise la fenêtre ; `NativeFit` passe par l'écriture existante du mode. Tests d'aller-retour (`NativeFit`, `Window`) et de l'instantané du mode Play ; build de `CasaEngine.Editor.MonoGame.sln` : 0 erreur ; 146 tests de la résolution virtuelle réussis.

### ✅ T2.2 — ADR et documentation

- Objectif : D5.
- Fichiers : `docs/decisions/0300-…md` (numéro revérifié), `docs/decisions/README.md`, ADR-0087 et ADR-0294 (ligne « See also »), la doc moteur qui décrit `virtual_resolution` (à trouver par `rg`).
- Validation : relecture ; liens valides.
- Commit : `docs(adr): record the window and native virtual resolutions of a world`
- Note (2026-12-10) : ADR-0300 (`Proposed`), index, « See also » dans ADR-0087 et ADR-0294, tableau des modes et section de `docs/engine/rendering-2d-3d-spaces.md`. `bash Tools/check-docs.sh --strict` : 0 violation.

### 🧪 T2.3 — Démo

- Objectif : montrer les deux formes dans `Projects/BufferedResolutionSample`.
- Fichiers : un monde `Window` et un monde `NativeFit` dans ce sample, son README.
- Validation : lancer le sample ; observations de la « Validation globale » ; captures hors du dépôt.
- Commit : `feat(samples): show the window and native virtual resolutions`
- Note (2026-12-10) : `NativeWorld.world` (320x240 `NativeFit`) et `WindowWorld.world` (`Window`), boutons `NATIVE 4:3` et `WHOLE WINDOW` de l'écran titre, README. Lancés au Launcher (copies hors du dépôt qui démarrent sur chacun de ces mondes, `D:\development\r7-runs`), sans erreur : à 960x540, `NativeFit` occupe x = 120 à 839 (720x540, bandes noires) et `Window` toute la fenêtre ; à 1092x720, x = 66 à 1025 (960x720) et toute la fenêtre. Reste à observer à la main : un redimensionnement de la fenêtre (couvert par les tests GPU de T1.2 et le test de T1.1, pas vu dans le sample ; l'agent n'envoie pas d'entrée aux fenêtres), la netteté d'une scène (les mondes du sample sont des aplats) et l'effet plein écran en portée `Window` sur les bandes (aucun effet dans ce sample ; vu plus tard dans le projet consommateur).

---

## Vérification

- 2026-12-10 : vérificateur neuf sur `0ab9623c..c369589b` : CONFIRMED (builds, 11 195 tests dont les GPU, sample lancé sur chaque nouveau monde, docs, noms). Avis P3 corrigé dans la doc et l'ADR-0300 : en `NativeFit` avec `ScaleUI`, un écran piloté par données prend le facteur entier de la cible depuis le coin haut gauche. Avis P4 laissés : `Resize` après `Dispose` recréerait une cible (aucun chemin du moteur ne le fait) ; un présentateur `NativeFit` sans `RenderTargetSurface` annoncerait une taille de cible qu'il n'a pas (seuls les tests le construisent ainsi) ; en-tête `Verified against` du document non rafraîchi.

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le type qui porte « ce monde utilise la fenêtre » (indicateur ou type dédié) : le plus petit changement qui garde `VirtualResolutionSettings` inchangé pour les autres usages. | T1.1 |
| O2 | Si la portée `Window` ou l'hôte d'UI demande un changement de code avec `NativeFit`, il est fait dans T1.2 et noté ; un changement de forme publique arrête le chantier. | T1.2 |

| O3 | Retour arrière : si le chantier est abandonné, la branche `feature/native-resolution` est laissée sans fusion ; s'il a été fusionné localement, `main` revient à `4ba55c6d` (`git reset` sur la fusion locale non poussée, avec l'accord de l'auteur). Preuve : build et tests à `4ba55c6d`. | toutes |

## Hors périmètre

- Les mipmaps des textures, le filtrage des textures 3D (réglé par les assets).
- La couleur des bandes, un mode Fill ou Stretch.
- L'édition de `virtual_resolution` dans l'inspecteur du monde.
- Une échelle de rendu différente de 1 pour `NativeFit`.
