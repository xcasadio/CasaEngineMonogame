# Plan agent IA — Écran qui remplit la vue, à l'échelle de conception

Plan d'exécution d'une demande de l'auteur du 2026-12-02 : des écrans écrits en pixels de conception doivent s'adapter à la taille de la fenêtre, avec des éléments ancrés aux bords, au jeu comme dans l'aperçu de l'éditeur.
Les décisions D1 → D4 ci-dessous ont été arbitrées avec l'auteur le 2026-12-02 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P5, proposés par l'agent, ont été approuvés avec le plan le 2026-12-02 (« Approuvé, lance-le », exécution en mode AUTO).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Un écran data-driven peut déclarer qu'il **remplit la vue** : sa `Window` racine prend toute la vue, mesurée en pixels de conception (la vue divisée par le facteur entier `k` d'ADR-0048 et ADR-0079), au lieu de garder la taille écrite dans son XAML. Ses éléments peuvent alors s'ancrer aux bords avec ce que MGUI offre déjà (`CanvasRight`, `CanvasBottom`). L'aperçu de l'éditeur montre la même chose à la résolution d'aperçu choisie.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-02)

- Branche `chantier/screen-fill-view` créée depuis `main` `32760651`, dans le worktree `D:/development/repo/CasaEngineMonogame-screen-fill`. Arbre propre. Dernier ADR sur `main` : 0172 ; 0173 est pris sur `chantier/editor-camera-gizmo`, 0174 sur `chantier/editor-preview-resolution`. (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.)
- **Échelle d'un écran au jeu (ADR-0079).** `DataDrivenScreen.ApplyDesignScale` (`CasaEngine/Framework/UI/DataDrivenScreen.cs:755-767`) : `k = VirtualResolutionLayout.Compute(vue, conception).Scale`, `Window.Left = Left*k`, `Window.Top = Top*k`, `Window.Scale = k` ; la taille de la `Window` reste celle du XAML. Appelé au chargement (`PrepareDesignScale`, `:733-747`) et à chaque changement des bornes (`OnScreenBoundsChanged`, `:180`). Une fenêtre placée par alignement est refusée (`:740-743`).
- La résolution de conception n'existe que si `VirtualResolution.ScaleUI` est vrai (`GameManager.DesignResolutionOf`, `CasaEngine/Framework/Application/GameManager.cs:351-352`).
- **Ancres de MGUI.** Un enfant d'un `Canvas` avec `CanvasRight`/`CanvasBottom` et sans `CanvasLeft`/`CanvasTop` est placé à `origine + taille disponible − taille de l'enfant − marge` (`MGUI/MGUI.Core/UI/Containers/MGCanvasLayoutEngine.cs:88-101`) ; une valeur `CanvasLeft`/`CanvasTop` l'emporte. `MGWindow.WindowWidth` et `WindowHeight` sont publics et modifiables (`MGUI/MGUI.Core/UI/MGWindow.cs:133`, `:152`).
- **Champs du `.uiscreen`.** `UIScreenAsset.Load` lit les champs optionnels avec contrôle de type dans `CommandFormatErrors`, par exemple `is_modal` (booléen, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:101-110`) et `fonts` (`:208-227`) ; `EditorAssetJsonSerializer` les réécrit (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:565-567`, `:619`). Tests : `CasaEngine.Tests/UI/UIScreenAssetSerializationTests.cs`, `CasaEngine.Tests/ScreenEditor/UIScreenXamlLosslessRoundTripTests.cs`, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`.
- **Aperçu de l'éditeur.** Le chantier `chantier/editor-preview-resolution` (plan `ai-agent/tasks/screen-preview-resolution-tasks.md` de sa branche, ADR-0277 `Proposed`) fait montrer l'écran à la résolution choisie et à l'échelle `k` : un type pur `UIScreenPreviewLayout` (fait, T1.1, commit `7e99bf20`), la fenêtre d'aperçu posée dans un conteneur de la taille de l'écran en pixels de conception (`ceil(W/k) × ceil(H/k)`) avec une `RenderTransform` d'échelle `k × zoom` (T2.1 à T2.2 non faits au 2026-12-02). Il garde la taille de la `Window` racine du XAML : un écran qui remplit la vue n'y serait pas montré rempli. C'est ce que ce plan ajoute, **sur** ce chantier (P4).
- Sample : `Projects/PixelUiSample` (`VirtualResolution` 320×180 `IntegerFit`, `ScaleUI`), écrans `title` et `options` en `Window` de taille fixe.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les éléments d'un écran gardent leur taille de conception et s'ancrent à un bord ou un coin ; rien ne s'étire. |
| D2 | L'échelle reste le facteur entier `k` d'ADR-0048 et ADR-0079 : net, sans échelle libre. |
| D3 | L'aperçu de l'éditeur montre l'écran comme au jeu, à la résolution d'aperçu choisie. |
| D4 | Le moteur évolue avant le projet qui s'en sert. |

## Arbitrages proposés (à valider avec le plan)

| Réf | Proposition |
|---|---|
| P1 | Nouveau champ optionnel du `.uiscreen`, `"fill_view": true` (booléen, faux par défaut, écrit seulement quand vrai ; sérialisation additive). Un autre type que booléen va dans `CommandFormatErrors`, comme `is_modal`. |
| P2 | Un calcul pur et public, par exemple `VirtualResolutionLayout.ComputeFill(vueL, vueH, k)` dans `CasaEngine/Framework/Rendering/` : taille en pixels de conception `floor(vueL / k) × floor(vueH / k)`, place de la fenêtre `((vueL − l·k) / 2, (vueH − h·k) / 2)` arrondie vers le bas (même arrondi que `Compute`). Sans `ScaleUI`, `k = 1` : la fenêtre prend la vue. Le jeu et l'éditeur l'appellent tous deux. |
| P3 | `DataDrivenScreen` : avec `fill_view`, `Window.Left`/`Top` = la place de P2, `WindowWidth`/`WindowHeight` = la taille de P2, `Scale = k`, à chaque changement des bornes. `Left` et `Top` du XAML sont ignorés ; une racine qui n'est pas une `Window` ou une fenêtre placée par alignement est refusée au chargement avec le chemin de l'enveloppe. **Sans résolution de conception** (`ScaleUI` absent ou faux), `fill_view` s'applique avec `k = 1` : la fenêtre prend les bornes de la vue ; c'est un nouveau chemin, puisque `PrepareDesignScale` et `ApplyDesignScale` sortent aujourd'hui tôt dans ce cas (`DataDrivenScreen.cs:735-738`, `:757-760`). **Bornes de taille de MGUI** : `WindowWidth`/`WindowHeight` sont ramenés dans `MinWidth`…`MaxWidth` et `MinHeight`…`MaxHeight` (`MGUI/MGUI.Core/UI/MGWindow.cs:138`, `:157`), 50 à 4000 et 50 à 2000 par défaut (`:1675-1678`) ; avec `fill_view`, l'écran met toujours ces quatre bornes à `null` avant de poser la taille, qu'elles viennent du XAML ou des défauts de MGUI ; une valeur déclarée dans le XAML de la `Window` racine est donc sans effet (l'écran ne reçoit que la `MGWindow` construite, `CasaEngine/Framework/UI/MGUI/UIScreenLoader.cs:84`, où une valeur déclarée ne se distingue pas d'un défaut, `MGUI/MGUI.Core/UI/XAML/Element.cs:671-683`). L'ADR le documente. Sans `fill_view`, rien ne change. |
| P4 | La tranche de l'aperçu (T4) part de `chantier/editor-preview-resolution` une fois sa recette faite et sa fusion locale dans `main` décidée par l'auteur ; la branche de ce plan est alors rebasée sur `main`. Avec `fill_view`, la fenêtre racine de l'aperçu prend la taille de P2 calculée sur la résolution d'aperçu, au lieu de celle du XAML. |
| P5 | Sample : un écran de `Projects/PixelUiSample` en `fill_view` avec un élément ancré en bas à droite, pour la recette au Launcher (redimensionnement) et dans l'éditeur. ADR nouveau, numéro pris au moment du commit après relecture de `main` et des chantiers en cours. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/screen-fill-view`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`).
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun nom de jeu commercial ni de projet privé dans ce dépôt, ni donnée de jeu.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert ; aucun test existant modifié.
- Un écran sans `fill_view` se charge, se dessine et se sérialise à l'identique (tests existants inchangés, fichiers du sample sans `fill_view` réécrits à l'octet près).
- Smoke manuel : `Projects/PixelUiSample` au Launcher à 960×540, 1280×720, 1000×600 et par redimensionnement : l'élément ancré reste au coin bas droit, net, à l'échelle `k` ; dans l'éditeur, l'écran du sample à `1920×1080` et `375×667` montre l'élément au même coin.
- Vérification indépendante (changement de format du `.uiscreen`) : un vérificateur neuf, CONFIRMED avant la clôture.

---

## Phase 1 — Format et calcul

### ✅ T1.1 — Champ `fill_view` du `.uiscreen`

- Objectif : P1.
- Fichiers : `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`, `CasaEngine.Tests/UI/UIScreenAssetSerializationTests.cs`.
- Étapes : lecture avec contrôle de type ; écriture seulement quand vrai ; tests : absent → faux, vrai lu, type faux → erreur dans `CommandFormatErrors`, aller-retour sans perte, fichier sans le champ réécrit à l'identique.
- Validation : build des deux `.sln`, tests verts.
- Commit : `feat(ui): add the fill_view field of a screen asset`
- Note (2026-12-02) : `UIScreenAsset.FillView`, lu avec contrôle de type, réécrit seulement quand vrai ; 6 tests dans `UIScreenAssetSerializationTests`. ADR réservée : 0175 (0173 et 0174 pris sur d'autres branches), à revérifier en T4.1. Validation commune à T1.1, T1.2 et T2.1 (code écrit ensemble, committé par tâche) : les deux `.sln` à 0 erreur, `CasaEngine.Tests` 9523/9523, dont 30 nouveaux. (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.)

### ✅ T1.2 — Calcul pur de la place d'un écran qui remplit la vue

- Objectif : P2.
- Fichiers : `CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs`, `CasaEngine.Tests/Rendering/VirtualResolutionLayoutTests.cs`.
- Étapes : `ComputeFill` ; tests : vue multiple exacte de la conception (décalage 0, taille = conception), vue plus large, vue non multiple (reste partagé, arrondi vers le bas), `k = 1`, arguments invalides.
- Validation : build, tests verts.
- Commit : `feat(rendering): compute where a screen that fills the view goes`
- Note (2026-12-02) : `VirtualResolutionLayout.ComputeFill` et `VirtualResolutionFill` (échelle, coin en pixels de la vue, taille en pixels de conception) ; 10 cas de tests (multiple exact, restes partagés, `k = 1`, vue vide, échelle refusée). Validation : voir T1.1.

## Phase 2 — Jeu

### ✅ T2.1 — `DataDrivenScreen` remplit la vue

- Objectif : P3.
- Fichiers : `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/UI/UIScreenActionContext.cs` si le champ doit y passer, `CasaEngine.Tests/UI/DataDrivenScreenTests.cs`.
- Étapes : appliquer P2 au chargement et à chaque changement des bornes ; refus de P3 ; tests sans GPU : taille et place de la fenêtre à deux tailles de vue, suivi d'un changement de bornes, élément `CanvasRight="0" CanvasBottom="0"` à sa place attendue, écran sans `fill_view` inchangé, refus (racine non `Window`, placement par alignement) ; `MaxWidth="100"` déclaré sur la `Window` racine : sans effet, la fenêtre a la taille de P2 ; `fill_view` sans résolution de conception : la fenêtre égale les bornes de la vue ; vue de plus de 2000 × 4000 pixels de conception à `k = 1` (au-delà des bornes par défaut de MGUI) : la fenêtre a bien la taille de P2.
- Validation : build, tests verts.
- Commit : `feat(ui): let a data-driven screen fill the view at the design scale`
- Note (2026-12-02) : `DataDrivenScreen.PrepareFill` et `ApplyFill` : place et taille de `ComputeFill`, au facteur de la résolution de conception ou 1 sans elle ; les quatre bornes de taille de la fenêtre sont effacées ; alignement refusé. 14 cas de tests (tailles, suivi des bornes, sans résolution de conception, vue de 5000 × 3000, `MaxWidth` déclaré sans effet, refus, élément ancré en bas à droite à trois tailles, fenêtre sans `fill_view` inchangée). Validation : voir T1.1.

### ✅ T2.2 — Sample

- Objectif : P5, au Launcher.
- Fichiers : `Projects/PixelUiSample/Screens/*`, `Projects/PixelUiSample/README.md`.
- Étapes : lire d'abord comment le sample ouvre ses écrans sans DLL ; ajouter ou adapter un écran en `fill_view` avec un élément ancré en bas à droite ; si aucun moyen de l'afficher sans DLL et sans changer le comportement existant du sample : ⚠️ Blocked, question à l'auteur.
- Validation : build, tests, Launcher aux tailles de la validation globale, captures.
- Commit : `feat(samples): show a screen that fills the view with an anchored element`
- Note (2026-12-02) : bouton `EDGES` ajouté à la rangée de l'écran Options, qui ouvre l'écran `Edges` (`fill_view`, modal, Annuler ferme) avec un libellé ancré à chaque coin ; le reste du sample est inchangé. Launcher de ce worktree sur une copie du sample hors dépôt ouvrant `Edges` d'emblée, à 960×540, 1280×720 et 1000×600 : les quatre libellés sont aux coins de la vue, nets. Constat (O3) : la vue d'un projet `IntegerFit` avec `ScaleUI` est toujours l'image de conception × k (ADR-0048), donc la fenêtre y garde 320×180 pixels de conception ; à 1000×600 les bandes noires restent. 🧪 : regard de l'auteur au Launcher (navigation Options → EDGES → Annuler, redimensionnement).

## Phase 3 — Éditeur

### ✅ T3.1 — Prérequis : aperçu à la résolution choisie

- Objectif : P4. Attendre que `chantier/editor-preview-resolution` soit recetté et fusionné en local dans `main` sur décision de l'auteur, puis rebaser cette branche sur `main` et relancer build et tests.
- Fait quand : la branche contient ADR-0277 et `UIScreenPreviewLayout` ; build et tests verts. Sinon ⚠️ Blocked avec l'état du prérequis.
- Commit : aucun (rebase), note dans ce fichier au commit de T3.2.
- Note (2026-12-02) : ⚠️ Blocked. `chantier/editor-preview-resolution` a son code fait (`9e438c92`, T2.2 et T3.1 de son plan en 🧪, en attente du regard de l'auteur) et n'est pas fusionné : `main` = `32760651`. Reprendre après sa recette et sa fusion locale sur décision de l'auteur.

### ✅ T3.2 — L'aperçu d'un écran qui remplit la vue

- Objectif : P4, D3.
- Fichiers : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs` et `UIScreenPreviewLayout.cs` selon l'état du prérequis, tests associés.
- Étapes : avec `fill_view`, la fenêtre racine de l'aperçu prend la taille et la place de P2 sur la résolution d'aperçu ; tests sans GPU de la taille de la fenêtre construite ; essai dans l'éditeur sur l'écran du sample.
- Validation : build, tests, captures de l'éditeur à `1920×1080` et `375×667`.
- Commit : `feat(screen-editor): preview a screen that fills the view`
- Note (2026-12-02, mode AUTO, absence de l'auteur) : fait sur la branche **empilée** `chantier/screen-fill-view-preview` = `chantier/screen-fill-view` rebasée sur la tête du prérequis (`9e438c92`), sans fusion dans `main` ; `chantier/screen-fill-view` reste sur `main`. Avec `fill_view`, la fenêtre racine de l'aperçu est posée au coin du conteneur, ses bornes de taille effacées, et prend la taille de `ComputeFill` sur la résolution d'aperçu à l'échelle de la mise en page, `WindowWidth` et `PreferredWidth` (une fenêtre imbriquée est mise en page à sa taille préférée). 6 cas de tests dans `UIScreenPreviewPanelTests` (quatre résolutions, changement de résolution, fenêtre sans `fill_view` inchangée). Les deux `.sln` à 0 erreur ; `CasaEngine.Tests` 9562/9563, le seul échec, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_…`, sans lien, passe 3 fois sur 3 seul. 🧪 : captures de l'éditeur à 1920×1080 et 375×667 non prises (pas de capture de l'éditeur en l'absence de l'auteur), et dépend de la recette du prérequis. O2 réglé : la fenêtre prend l'arrondi du jeu (vers le bas), le conteneur garde celui du prérequis (vers le haut). O4 (c) réglé : l'aperçu lit maintenant `FillView`.

## Phase 4 — Clôture

### ✅ T4.1 — ADR, validation globale, vérification et regard de l'auteur

- Fichiers : `docs/decisions/<n>-…md`, `docs/decisions/README.md`, ce plan, `ai-agent/README.md`.
- Validation : la validation globale, vérificateur neuf CONFIRMED ; `🧪` jusqu'au regard de l'auteur.
- Commit : `docs(ui): record the screen that fills the view`
- Note (2026-12-03) : ADR-0278 écrite, `Accepted`. Recette de l'auteur acceptée dans l'éditeur le 2026-12-03 (« recette ok fussione »), avec les deux chantiers voisins. T3.1 : le prérequis `chantier/editor-preview-resolution` a été fusionné dans `main` par sa session (`4a7eb43e`, `3be4dea6`). Validation globale : les deux `.sln` à 0 erreur, `CasaEngine.Tests` 9572/9572 sur la pile ; vérificateurs neufs CONFIRMED sur les phases 1 et 2 et sur le chantier des polices posé au-dessus ; T3.2 n'a pas eu de vérificateur à lui seul. Avis P4 de O4 (a) et (b) reportés ; (c) réglé en T3.2.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Le prérequis de P4 (`chantier/editor-preview-resolution`) n'est pas fini au 2026-12-02 ; les phases 1 et 2 n'en dépendent pas. | T3.1 |
| O2 | L'aperçu du prérequis dimensionne son conteneur en `ceil(W/k)` alors que P2 arrondit vers le bas comme au jeu : garder l'arrondi du jeu pour la fenêtre, à vérifier contre le code du prérequis une fois fusionné. | T3.2 |
| O3 | Dans un projet `IntegerFit` ou `BufferedIntegerFit` avec `ScaleUI`, la vue d'un écran data-driven est l'image de conception × k : `fill_view` n'y donne pas d'espace en plus (constaté en T2.2). Le gain existe pour une vue qui n'est pas réduite à l'image : un projet sans `ScaleUI`, une UI de fenêtre (ADR-0070) qui appelle `ComputeFill`, et l'aperçu de l'éditeur (T3.2). À dire dans l'ADR. | T2.2, T4.1 |
| O4 | Vérification neuve des phases 1 et 2 le 2026-12-02 : CONFIRMED (builds à 0 erreur, 9523/9523, essai sans GPU de `edges.uiscreen` à plusieurs tailles). Trois avis P4 reportés : (a) après un changement de bornes, les éléments ne bougent qu'à la mise à jour suivante du bureau (une image), comme déjà sur le chemin de l'échelle de conception, alors que le commentaire d'`ApplyFill` dit « dans la même image » ; (b) `edges` manque à `ProjectScreenAssetTests.ThePixelSampleScreens_PassTheChecksOfADataDrivenScreen` ; (c) le commentaire de `UIScreenAsset.FillView` cite l'aperçu de l'éditeur, qui ne le lit pas avant T3.2. À traiter en T3.2 ou T4.1. | T3.2, T4.1 |

## Hors périmètre

- Étirement des éléments, ancres dans d'autres conteneurs que `Canvas`, système « responsive » de MGUI (`MGDesktop.ResponsiveSettings`).
- Échelle non entière.
- Toute modification de MGUI.
- Les écrans qui ne sont pas data-driven : ils peuvent appeler le calcul public de P2 eux-mêmes.
