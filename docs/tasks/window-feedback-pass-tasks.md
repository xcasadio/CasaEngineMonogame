# Plan agent IA — Passe plein écran sur toute la fenêtre, bandes comprises

Plan d'exécution écrit le 2026-12-07 pour un jeu dont un monde est dessiné dans une résolution virtuelle tamponnée (ADR-0087, bandes noires autour de l'image) et qui veut qu'un effet plein écran avec historique (ADR-0288, ADR-0289) couvre toute la fenêtre, bandes comprises, le temps de l'effet, alors que le monde garde ses bandes avant et après. Demande de l'auteur du 2026-12-07 (un effet de transition qui doit être « plein écran » et couvrir les bandes). Les décisions D1 → D6 ci-dessous sont celles de l'agent ; l'auteur a approuvé le plan le 2026-12-07.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Donner à la passe plein écran (ADR-0288) une portée « fenêtre » : pour une vue dessinée dans sa propre cible et montrée par un présentateur (ADR-0289, ADR-0087), l'effet lit et écrit l'image de toute la fenêtre telle que le présentateur la produit (image mise à l'échelle et bandes), avec son historique à la taille de la fenêtre, et l'effet reçoit le rectangle où l'image de la vue est posée. La portée par défaut reste celle d'aujourd'hui (la cible de la vue).

Hors périmètre : un effet sur plusieurs vues à la fois ; un effet sur une vue sans présentateur autre que le comportement actuel ; tout changement du présentateur hors de la frame où la portée « fenêtre » est active ; l'effet du jeu lui-même (il est réécrit côté jeu après la fusion).

## État vérifié du dépôt (2026-12-07, `main` = `52262d1f`)

- Passe : `RenderPipeline.cs:593-605` lance `screenFeedback.Run` sur `view.Surface.RenderTarget` (vue dessinée dans sa cible, ADR-0289, `plan.ScreenFeedbackOnSurface`) ou sur la cible de scène, à la taille `viewRectangle` (la taille virtuelle pour une vue tamponnée) ; `ScreenFeedbackPass.ApplyEffect` et `CopyOutputTo` (`ScreenFeedbackPass.cs:139-186`) travaillent à cette taille, historique compris (`EnsureTargets`, `:188-204`).
- Présentateur : étape 8 de la vue, après la passe (`RenderPipeline.cs:670-673`) ; `VirtualResolutionPresenter.Present` (`VirtualResolutionPresenter.cs:82-114`) efface toute la cible liée à la taille du tampon d'affichage (`PresentationParameters`, `:99-102`), puis dessine la cible de la vue dans `PresentedRect` (`:104-106`) : les bandes sont cet effacement. Il est créé par `DefaultRuntimeViewBootstrapper.cs:46-68` pour les modes tamponnés.
- Entrées de l'effet : `SceneTexture`, `HistoryTexture`, `HistoryValid`, `ViewSize`, `TexelSize`, chacune posée seulement si l'effet la déclare (`ScreenFeedbackPass.BindInputs`, `:206-240`).
- `ScreenFeedbackOptions` (`ScreenFeedbackOptions.cs`) n'a aucun réglage ; son commentaire prévoit d'en ajouter sans changer la signature de `ScreenFeedbackService.Start`.
- Aucun crochet n'exécute la passe après le présentateur ; le tampon d'affichage n'est pas une `RenderTarget2D`.
- Tests : `CasaEngine.Tests/Rendering/ScreenFeedback/` (`ScreenFeedbackServiceTests.cs`, `ScreenFeedbackPassGpuTests.cs`, `ScreenFeedbackPipelineGpuTests.cs`, dont le cas d'une vue dans sa cible) ; présentation tamponnée : `CasaEngine.Tests/Rendering/BufferedPresentationGpuTests.cs`, `BufferedViewGpuTests.cs`. Démo : `CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs` (`CASAENGINE_DEMO_VIEW=Buffered`).
- Arbre de travail : worktree `D:/development/repo/CasaEngineMonogame-window-pass`, branche `chantier/window-feedback-pass` depuis `main`, propre. Un autre chantier (`chantier/world-resume`) prend ADR-0293 : ce plan prend ADR-0294.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Changement additif. `ScreenFeedbackOptions` gagne `Scope` (énumération nouvelle `ScreenFeedbackScope` : `View`, valeur par défaut, comportement actuel inchangé ; `Window`). `ScreenFeedbackService` garde la portée de l'effet en cours ; rien de public n'est renommé ni retiré. |
| D2 | Portée `Window` sur une vue dessinée dans sa propre cible et montrée par un `VirtualResolutionPresenter` (le cas d'ADR-0289 dont le présentateur est de ce type ; c'est le seul présentateur du moteur qui couvre toute la fenêtre, puisqu'il efface toute la cible liée avant de poser l'image, `VirtualResolutionPresenter.cs:99-106`, et qui expose le rectangle posé) : la passe ne tourne plus à l'insertion d'ADR-0288 pour cette vue ; à l'étape 8, le présentateur dessine dans une cible du pool à la taille du tampon d'affichage (au lieu du tampon), la passe tourne sur cette cible avec son historique à cette taille, puis la cible est copiée dans le tampon d'affichage. Les états GPU sont rendus comme avant. Portée `Window` sur toute autre vue (tampon d'affichage, sans présentateur, ou présentateur d'un autre type : `TexturePresenter` ne dessine rien et expose la cible à une interface, `BackBufferPresenter` dessine dans un sous-rectangle sans couvrir la fenêtre) : même comportement que `View` ; c'est écrit dans la doc XML. `IViewPresenter` ne change pas. La taille de la fenêtre est celle du tampon d'affichage (`GraphicsDevice.PresentationParameters.BackBufferWidth`/`BackBufferHeight`, la même que le présentateur efface) ; en portée `Window`, c'est elle, et non `viewRectangle`, qui est passée à `ScreenFeedbackService.Decide` (taille de sortie retenue, `ScreenFeedbackService.cs:88-106`) et à `ReleaseTargetsIfResized`. |
| D3 | Entrée standard nouvelle `PresentedRect` (float4 : x, y, largeur, hauteur en pixels de la cible de la passe) posée si l'effet la déclare : en portée `Window`, `VirtualResolutionPresenter.PresentedRect` (propriété publique existante) ; en portée `View`, toute la cible (0, 0, `ViewSize`). `ViewSize` et `TexelSize` valent la taille de la cible de la passe (la fenêtre en portée `Window`). |
| D4 | Changement de taille de la fenêtre pendant l'effet : l'historique est rendu au pool et repart de l'image courante, comme pour la taille de la vue aujourd'hui (`ReleaseTargetsIfResized`). |
| D5 | La rétention et l'image figée (ADR-0086) ne changent pas ; la portée `Window` ne s'applique pas à une vue retenue (écrit comme limite dans l'ADR) si la lecture du code montre un conflit, sinon elle s'y applique sans changement. |
| D6 | ADR-0294 enregistre D1 à D5. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/window-feedback-pass`**, créée depuis `main` (`52262d1f`), dans le worktree ci-dessus. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt. Sinon : ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- **Ne jamais indexer** de modification préexistante : `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs de `docs/` et ADR en anglais. Aucun document ni commit ne nomme un jeu ou un projet qui utilise le moteur.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux.
- Smoke : la démo `ScreenFeedbackDemo` en vue tamponnée (fenêtre d'un autre rapport que la résolution virtuelle, pour avoir des bandes) avec la portée `Window` montre l'effet sur toute la fenêtre, bandes comprises ; avec `View`, les bandes restent noires comme avant ; après l'arrêt de l'effet, les bandes reviennent.
- `python -I Tools/check_docs.py --strict` passe.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0294

- Objectif : D1 à D5 enregistrés (`Proposed` jusqu'à la fusion), index de `docs/decisions/README.md`, renvoi depuis ADR-0288 et ADR-0289 par une ligne « See also » si leur format le permet (sans réécrire leur décision).
- Fichiers : `docs/decisions/0294-the-full-screen-pass-may-cover-the-whole-window.md`, `docs/decisions/README.md`.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(adr): the full-screen pass may cover the whole window`
- Validation faite (2026-12-07) : ADR-0294 écrit (Proposed), index mis à jour, ligne « See also » ajoutée à ADR-0288 et ADR-0289 ; contrôles de `Tools/check-docs.sh --strict` : 0 violation (voir la note sur la lenteur du script dans le rapport de T2.1).

## Phase 1 — Runtime

### ✅ T1.1 — Portée « fenêtre » de la passe plein écran

- Objectif : D1 à D5 dans le runtime.
- Fichiers : `CasaEngine/Framework/Rendering/ScreenFeedback/ScreenFeedbackOptions.cs`, `ScreenFeedbackScope.cs` (nouveau), `ScreenFeedbackService.cs`, `ScreenFeedbackPlanner.cs` et `ScreenFeedbackInputs.cs` si la décision doit porter la portée, `ScreenFeedbackPass.cs` (entrée `PresentedRect`, cible à la taille de la fenêtre), `CasaEngine/Framework/Rendering/RenderPipeline.cs` (étape 8), `VirtualResolutionPresenter.cs` seulement si `Present` doit dessiner dans la cible liée sans changer son comportement actuel (`IViewPresenter`, `TexturePresenter`, `BackBufferPresenter` ne changent pas) ; `CasaEngine.Tests/Rendering/ScreenFeedback/` (tests nouveaux).
- Étapes :
  1. `ScreenFeedbackScope`, `ScreenFeedbackOptions.Scope`, la portée gardée par le service ;
  2. le planificateur ne lance pas la passe à l'insertion d'ADR-0288 pour une vue en portée `Window` montrée par un `VirtualResolutionPresenter` ; `Decide` et `ReleaseTargetsIfResized` reçoivent alors la taille du tampon d'affichage (D2) ; à l'étape 8, présentateur dans une cible du pool à la taille du tampon, passe, copie au tampon ; états GPU rendus ;
  3. entrée `PresentedRect` (D3), `ViewSize` et `TexelSize` à la taille de la cible de la passe ;
  4. D4 : historique rendu au changement de taille de la fenêtre ;
  5. tests :
     - service : `Scope` par défaut `View` ; la portée de `Start` est gardée jusqu'à `Stop` ;
     - GPU, sur le tampon fixe du banc (`GpuDeviceHost.BackBufferWidth` × `BackBufferHeight`, 256 × 192), une vue tamponnée de 100 × 100 en `BufferedFit` (échelle 1,92, image 192 × 192, bandes de 32 pixels à gauche et à droite, comme `BufferedPresentationGpuTests.cs:130-148` obtient des bandes) ; le test vérifie d'abord que `PresentedRect` est plus étroit que le tampon. Portée `View` : les bandes restent noires et l'image est celle d'aujourd'hui (non-régression) ; portée `Window` avec un effet qui écrit une couleur constante : tous les pixels du tampon, bandes comprises, ont cette couleur ; un effet qui écrit `PresentedRect` et `ViewSize` dans la couleur : valeurs égales au rectangle du présentateur et à 256 × 192 ;
     - historique : en portée `Window`, la seconde image lit la première (un effet qui accumule) ;
     - changement de taille (D4), sans GPU : `ScreenFeedbackService.Decide` appelé deux fois avec des tailles de sortie différentes (la taille de la fenêtre que le pipeline lui passe en portée `Window`) rend `HistoryValid` faux à la seconde ; et un test du pipeline vérifie, sur le tampon fixe, que la taille passée à `Decide` en portée `Window` est 256 × 192 et non la taille virtuelle (100 × 100) ;
     - portée `Window` sur une vue montrée par un `TexturePresenter`, puis par un `BackBufferPresenter` : image égale à celle de la portée `View` ;
     - après `Stop`, le tampon redevient celui du présentateur seul (bandes noires).
- Validation : builds des deux solutions, tests.
- Commit : `feat(rendering): let the full-screen pass cover the whole window`
- Validation faite (2026-12-07) : builds des deux solutions, 0 erreur, aucun avertissement nouveau ; `dotnet test CasaEngine.Tests` : 10946 réussis, 0 échec, 0 ignoré. Tests nouveaux : 4 dans `ScreenFeedbackServiceTests.cs` (portée par défaut `View`, gardée de `Start` à `Stop`, nouvelle portée au redémarrage, taille de fenêtre changée donne un historique invalide) et 11 GPU dans `ScreenFeedbackWindowGpuTests.cs` (bandes noires en portée `View`, couleur constante sur tous les pixels du tampon 256 × 192 en portée `Window` avec `PresentedRect` = (32, 0, 192, 192), valeurs de `PresentedRect` et `ViewSize` lues dans la couleur, historique à la taille de la fenêtre et seconde image qui lit la première, retour des bandes noires après `Stop`, présentateur seul avant le premier pas, image identique à la portée `View` avec `TexturePresenter`, `BackBufferPresenter` et sans présentateur). Écart au plan : le changement réel de taille du tampon n'est pas testé sur GPU (le tampon du banc est fixe) ; D4 est prouvé sans GPU par `Decide` appelé avec deux tailles, et le test du pipeline prouve que l'historique est à 256 × 192 et non 100 × 100.

## Phase 2 — Démo et documentation

### ✅ T2.1 — Démo et doc

- Objectif : `ScreenFeedbackDemo` gagne la portée `Window` (variable d'environnement ou touche, à la manière de `CASAENGINE_DEMO_VIEW`), avec un journal de la portée et du rectangle posé ; la doc du moteur sur la passe plein écran (`docs/engine/`, en-tête `Status` et `Verified against`) dit la portée, l'entrée `PresentedRect` et les limites.
- Fichiers : `CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs`, la page de `docs/engine/` qui décrit la passe.
- Validation : build ; la démo lancée en vue tamponnée, portée `Window`, montre l'effet sur les bandes (capture ou journal) ; `bash Tools/check-docs.sh --strict`.
- Commit : `feat(demos): show the full-screen pass over the whole window`
- Validation faite (2026-12-07) : builds des deux solutions, 0 erreur ; démo lancée sans entrée dans les fenêtres (variables `CASAENGINE_START_DEMO`, `CASAENGINE_DEMO_VIEW=Buffered`, `CASAENGINE_DEMO_SCOPE=Window|View`, `CASAENGINE_DEMO_PIXELS_PATH`), fenêtre 800 × 480 pour une résolution virtuelle 320 × 240 (image posée en (80, 0, 640, 480), bandes de 80 pixels) : portée `Window` en `Legacy` et en `LinearHdr`, `result=PASS` (bandes non noires sur les tours 12 à 20 et 23, noires sur les autres ; prédictions E1 à E4 exactes à la taille de la fenêtre) ; portée `View`, `result=PASS` (bandes toujours noires) ; démo sans portée, vue tamponnée et vue sur le tampon d'affichage, `result=PASS` (non-régression). Journal : « pass started with scope=Window window=800x480 presentedRect=(80,0,640,480) ». Captures : une image PNG par tour à côté du rapport. Page `docs/engine/screen-feedback-pass.md` mise à jour (portée, entrée `PresentedRect`, limites).

## Points ouverts

| Réf | Question | Tâche |
|---|---|---|
| — | Aucun à l'écriture du plan. | — |
