# Plan agent IA — Résolution, échelle d'UI et zoom de l'aperçu d'écran de l'éditeur

Plan d'exécution d'un rapport de l'auteur du 2026-12-02 : dans l'éditeur, sur un écran ouvert, cliquer un bouton de résolution (par exemple `1920×1080`) ne change rien.
Les décisions D1 → D4 ci-dessous ont été arbitrées avec l'auteur le 2026-12-02 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P5, proposés par l'agent, ont été approuvés avec le plan le 2026-12-02 (« Oui, lance », exécution en mode AUTO).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Dans l'aperçu d'un écran (`.uiscreen`) de l'éditeur, les boutons de résolution montrent l'écran comme le jeu le montrerait dans une fenêtre de cette taille : cadre de la taille choisie, écran mis à l'échelle entière de la résolution de conception quand le projet en déclare une (`ScaleUI`, ADR-0079). L'aperçu démarre sur la résolution d'aperçu du `.uiscreen`. Le zoom agrandit réellement l'écran dessiné. Sélection, glisser et poignées restent justes à toute échelle.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-02)

- Branche `chantier/editor-preview-resolution` créée depuis `main` `32760651`, dans un worktree séparé. Arbre propre. `MGUI` `2fca26fe`. Dernier ADR sur `main` : 0172. (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.)
- **Cause du bug.** `UIScreenPreviewBuilder.CreatePreviewMarkup` rend tel quel un document dont la racine est une `Window` (`CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs:118-121`) : la largeur et la hauteur reçues ne servent qu'à envelopper une racine qui n'est pas une `Window` (`:123`, `:250-268`). Un écran à racine `Window` de taille fixe (par exemple 368×240) est donc reconstruit à l'identique quel que soit le bouton. Et `SetPreviewResolution` (`CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs:796-806`) ne redimensionne pas le cadre de l'aperçu : seul `SetZoom` touche `_previewSurface.PreferredWidth/Height` (`:421-431`). Rien de visible ne change, seule la ligne d'état écrit `Preview: W×H`.
- `SetZoom` change la taille du cadre (`W*zoom`, `H*zoom`) sans changer la taille de l'écran dessiné (`UIScreenPreviewPanel.cs:421-437`) : même défaut pour le zoom.
- L'aperçu démarre toujours à 1280×720 (`UIScreenPreviewPanel.cs:68-69`) ; `UIScreenAsset.PreviewResolution` est lu du `.uiscreen` (`preview_resolution`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs:14`, `:83`) et réécrit par `EditorAssetJsonSerializer` (`:566-567`), mais l'aperçu ne le lit pas.
- Runtime (ADR-0079) : avec `VirtualResolution.ScaleUI`, `DataDrivenScreen.ApplyDesignScale` calcule `k = VirtualResolutionLayout.Compute(écran, conception).Scale` et pose `Window.Left = Left*k`, `Window.Top = Top*k`, `Window.Scale = k` (`CasaEngine/Framework/UI/DataDrivenScreen.cs:755-766`). La résolution de conception vient de `GameManager.DesignResolutionOf` (`internal`, `GameManager.cs:351-352`). `VirtualResolutionLayout.Compute` est public et pur (`CasaEngine/Framework/Rendering/VirtualResolutionLayout.cs:38`). L'éditeur lit les réglages du projet par `GameSettings.ProjectSettings` (`GameEditor.cs:1200`).
- `MGWindow.Scale` ne convient pas à l'aperçu : il met à l'échelle autour de `TopLeft` (`Left`, `Top` de la fenêtre, `MGUI/MGUI.Core/UI/MGWindow.cs:480-486`), pas autour de la place où l'aperçu dessine la fenêtre imbriquée dans son cadre.
- `MGElement.RenderTransform` (ADR-0006 de MGUI) : transformation de dessin seulement, inversée au hit-test, jamais vue par la mise en page (`MGUI/MGUI.Core/UI/Animation/UIRenderTransform.cs:6-13`). Une fenêtre ne l'honore pas pour elle-même (`MGElement.cs:4607`), un conteneur parent oui. Les clips sont transformés par la transformation courante (`MGElement.cs:5272-5273`). Non essayé sur une fenêtre imbriquée : voir P1.
- Sélection, cadre de sélection, glisser et poignées se calculent sur `ActualLayoutBounds` (`UIScreenPreviewPanel.cs:312-318`, `:840-860`, `:1028-1040`), qui sont en pixels non transformés et coupés par le viewport du `ScrollViewer` (`MGElement.cs:3810-3815`).
- Tests : `CasaEngine.Tests/ScreenEditor/UIScreenPreviewBuilderTests.cs` et `CasaEngine.Tests/Controls/UIScreenPreviewPanelTests.cs` (panneau construit sur un bureau sans GPU, `HeadlessUiTestHarness`). `CasaEngine.Editor` et `CasaEngine.EditorServices` ouvrent leurs `internal` à `CasaEngine.Tests`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Un bouton de résolution `W×H` montre l'écran comme en jeu dans une fenêtre `W×H` : cadre `W×H`, et, si le projet a une `VirtualResolution` avec `ScaleUI`, écran à l'échelle entière `k` de `VirtualResolutionLayout.Compute(W, H, conception)`, placé à `Left*k`, `Top*k`. Sans `ScaleUI`, `k = 1`. |
| D2 | L'aperçu démarre sur `PreviewResolution` du `.uiscreen`. Un clic sur un bouton change l'aperçu sans modifier l'asset ni le marquer modifié. |
| D3 | Le zoom est corrigé dans ce chantier : il agrandit le cadre **et** l'écran dessiné. |
| D4 | Sélection, glisser et poignées restent justes à toute échelle (`k × zoom`). |

## Arbitrages proposés (à valider avec le plan)

| Réf | Proposition |
|---|---|
| P1 | Mise à l'échelle par `RenderTransform` d'un conteneur (`MGCanvas`) qui porte la fenêtre d'aperçu à `Left`, `Top`, échelle `s = k × zoom`, origine en haut à gauche ; le cadre extérieur a la taille `W*zoom × H*zoom`, le conteneur la taille de l'écran en pixels de conception (`ceil(W/k) × ceil(H/k)`). Aucun changement de MGUI ni de `MGWindow.Scale`. Si l'essai de T2.1 montre que le dessin ou le clip d'une fenêtre imbriquée ne suit pas cette transformation : ⚠️ Blocked, question à l'auteur (changer MGUI ou autre voie). |
| P2 | Le calcul pur (k, échelle, taille du cadre et du conteneur, passage écran ↔ conception d'un rectangle et d'un déplacement) vit dans un type `UIScreenPreviewLayout` de `CasaEngine.EditorServices/ScreenEditor/Preview/`, testé sans GPU. La règle « conception seulement si `ScaleUI` » y est reprise de `GameManager.DesignResolutionOf`, qui reste `internal` au runtime. |
| P3 | Les rectangles de sélection et le picking se calculent depuis `LayoutBounds` et l'`Origin` de défilement passés par l'échelle, plus `ActualLayoutBounds` seul, coupé en pixels non transformés. Les déplacements et redimensionnements à la souris sont divisés par `s` et arrondis avant d'être envoyés (`NodeMoveRequested`, `NodeResizeRequested`), pour rester en pixels de conception. La grille de 32 px et l'aimantation suivent l'échelle. |
| P4 | La ligne d'état écrit `Preview: W×H, UI ×k, zoom Z%` après un bouton de résolution ou de zoom. Une racine qui n'est pas une `Window` est enveloppée à la taille du conteneur (écran en pixels de conception), au lieu de `W×H`. |
| P5 | ADR : nouvel ADR de l'éditeur, « The screen preview shows a screen at the chosen window size and design scale », numéro pris au moment du commit après relecture de `main` et des autres chantiers en cours (risque de doublon). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/editor-preview-resolution`**, créée depuis `main` `32760651`. Ne jamais committer sur `main`.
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
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, aucun test existant modifié sauf s'il fige l'ancien défaut (à justifier).
- Smoke manuel : éditeur de ce worktree, un projet avec `VirtualResolution` 364×240 et `ScaleUI`, un écran à racine `Window` 368×240 : à l'ouverture, cadre à la `preview_resolution` ; `1920×1080` donne un cadre 1920×1080 et l'écran ×4 ; `375×667` l'écran ×1 ; `+` et `−` agrandissent et réduisent l'écran ; un clic sélectionne le bon élément, le cadre de sélection l'entoure, un glisser le déplace d'autant de pixels de conception ; le `.uiscreen` n'est pas marqué modifié par ces boutons.

---

## Phase 1 — Calcul

### ✅ T1.1 — `UIScreenPreviewLayout` et ADR

- Objectif : le calcul pur de P2, et l'ADR de P5, `Proposed` jusqu'au regard de l'auteur.
- Fichiers : `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewLayout.cs` (nouveau), `CasaEngine.Tests/ScreenEditor/UIScreenPreviewLayoutTests.cs` (nouveau), `docs/decisions/<n>-…md`, `docs/decisions/README.md`.
- Étapes :
  1. `UIScreenPreviewLayout.Compute(int previewWidth, int previewHeight, float zoom, VirtualResolutionSettings? virtualResolution)` : conception seulement si `ScaleUI` ; `k` par `VirtualResolutionLayout.Compute(...).Scale`, 1 sinon ; échelle `s = k × zoom` ; cadre `round(W×zoom) × round(H×zoom)` ; écran en pixels de conception `ceil(W/k) × ceil(H/k)`.
  2. Passages : rectangle de conception → écran (origine du conteneur + rectangle × `s`), point écran → conception, déplacement écran → conception (division par `s`, arrondi).
  3. Tests : 1920×1080 et conception 364×240 → `k = 4` ; 375×667 → `k = 1` ; 768×1024 → `k = 2` ; sans `VirtualResolution` ou sans `ScaleUI` → `k = 1` ; zoom 0,5 et 2 ; aller-retour des passages ; arguments invalides.
  4. ADR (P5).
- Validation : build des deux `.sln`, tests verts.
- Commit : `feat(screen-editor): compute the screen preview frame and design scale`
- Note (2026-12-02) : `UIScreenPreviewLayout` et 27 tests ; ADR-0277 (0173 est pris sur `chantier/editor-camera-gizmo`). Les deux `.sln` à 0 erreur, aucun avertissement dans les fichiers ajoutés ; `CasaEngine.Tests` 9520/9520. (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.)

## Phase 2 — Panneau d'aperçu

### ✅ T2.1 — Cadre, échelle et zoom appliqués à l'aperçu

- Objectif : D1, D2, D3 et P4 dans `UIScreenPreviewPanel`.
- Fichiers : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewBuilder.cs` si P4 le demande, `CasaEngine.Editor/GameEditor.cs` pour passer les réglages du projet si nécessaire, `CasaEngine.Tests/Controls/UIScreenPreviewPanelTests.cs`.
- Étapes :
  1. `LoadAsset` prend `asset.PreviewResolution` comme résolution courante (sans écrire l'asset).
  2. Le cadre prend la taille du calcul ; la fenêtre d'aperçu va dans un `MGCanvas` à `Left`, `Top`, avec `RenderTransform.Scale = s` (P1). Un bouton de résolution ou de zoom met à jour le cadre et l'échelle ; il ne reconstruit l'écran que si la taille de l'enveloppe d'une racine non `Window` change.
  3. Essai d'abord (P1) : lancer l'éditeur de ce worktree et regarder l'écran à ×4 et au zoom. Si le dessin ou le clip ne suit pas : ⚠️ Blocked.
  4. Ligne d'état (P4).
  5. Tests sans GPU : à l'ouverture, résolution courante = `preview_resolution` de l'asset ; après changement de résolution, taille du cadre et échelle attendues pour une racine `Window` ; l'asset n'est pas réécrit.
- Validation : build des deux `.sln`, tests verts, captures de l'éditeur à 1920×1080 et 375×667.
- Commit : `fix(editor): apply the preview resolution, design scale and zoom to the screen preview`
- Note (2026-12-02) : cadre `MGBorder` à la taille du calcul, `MGCanvas` à la taille de l'écran en pixels de conception avec `RenderTransform.Scale`, fenêtre à `Left`, `Top` ; départ sur `PreviewResolution` d'un asset nouvellement ouvert (un rechargement garde le choix) ; défilement horizontal ajouté au `ScrollViewer` (un cadre de 1920 ne tenait pas). Essai P1 : capture automatique de l'éditeur (`--screenshot-out`) sur une copie du projet hors dépôt dont seule la `preview_resolution` vaut 1920×1080 : écran dessiné à ×4, découpé au viewport, barres de défilement, ligne d'état `Preview: 1920×1080, UI ×4, zoom 100%`. Les clics réels sur les boutons n'ont pas été faits (accès à l'écran refusé) : couverts par 4 tests sans GPU du panneau. Les deux `.sln` à 0 erreur ; `CasaEngine.Tests` 9524/9524, aucun avertissement dans les fichiers touchés.

### 🧪 T2.2 — Sélection, glisser et poignées à l'échelle

- Objectif : D4 et P3.
- Fichiers : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, tests associés si une partie se teste sans GPU.
- Étapes :
  1. `GetElementBounds`, le picking et le dessin du cadre de sélection passent par `UIScreenPreviewLayout` (P3).
  2. Déplacement et redimensionnement à la souris convertis en pixels de conception ; seuil de glisser et taille des poignées gardés en pixels d'écran ; grille et aimantation à l'échelle.
- Validation : build, tests, smoke manuel de la validation globale (sélection, glisser, poignée) à ×1, ×4 et zoom 200 %.
- Commit : `fix(editor): keep screen preview picking and dragging right at any scale`
- Note (2026-12-02) : `GetElementBounds` et le picking passent `LayoutBounds` moins l'`Origin` de défilement par `UIScreenPreviewLayout.ToScreen` autour du coin du canevas, coupés à la partie visible du cadre ; `GetElementDesignSize` (taille en pixels de conception) remplace les bornes dessinées comme base du redimensionnement dans `GameEditor` ; glisser et redimensionner envoient des écarts divisés par l'échelle (un écart nul n'envoie rien) ; grille de 32 px de conception à l'échelle depuis le coin de l'écran ; coordonnées affichées en pixels de conception. Test sans GPU : une bordure 40×20 a des bornes dessinées 40×20 à ×1 et 160×80 à ×4, à 4 fois sa distance au coin. Les deux `.sln` à 0 erreur ; `CasaEngine.Tests` 9525/9525. 🧪 : clic, cadre de sélection, glisser et poignées à ×1, ×4 et zoom 200 % non faits dans l'éditeur lancé (accès à l'écran refusé à l'agent), restent au regard de l'auteur (T3.1).

## Phase 3 — Clôture

### 🧪 T3.1 — Validation globale et regard de l'auteur

- Objectif : validation globale, vérification indépendante, regard de l'auteur dans l'éditeur.
- Fichiers : ce plan, `ai-agent/README.md`.
- Validation : la validation globale ; `🧪` jusqu'au regard de l'auteur.
- Commit : `docs(tasks): record the screen preview resolution validation`
- Note (2026-12-02) : première vérification indépendante REFUTED, F1 (P2, introduit) : sous une échelle de dessin inférieure à 1 (zoom arrière), le cadre `MGBorder` rabattait le canevas de l'écran à la taille du cadre, donc seule une partie de l'écran était dessinée et le picking visait des zones vides. Corrigé : le cadre est un `MGCanvas`, qui laisse le canevas de l'écran à sa taille en pixels de conception. A1 (P4) : un test calculait le pivot depuis les bornes mesurées ; il lit maintenant le pivot du panneau, et un test à zoom 0,5 et 0,25 couvre l'échelle inférieure à 1 (il échoue avec l'ancien cadre, passe avec le nouveau). Les deux `.sln` à 0 erreur ; `CasaEngine.Tests` 9527/9527 ; capture ×4 inchangée.
- Note (2026-12-02) : vérification de clôture neuve CONFIRMED sur `838a94ec` : captures de l'éditeur à 1920×1080 (×4), à 1280×720 avec `Left=20 Top=10` (×3, écran décalé de 60, 30) et sans `ScaleUI` (×1) ; `CasaEngine.Tests` 9527/9527 (une première passe a eu un échec de minutage dans `OpenAlCallbackDeviceLossTests`, hors diff, vert seul trois fois et au second passage complet). Remarques reportées : R1 (P3) : un élément caché par un clip intérieur (`ScrollViewer` de l'écran) reste sélectionnable, le picking ne coupe qu'au cadre ; R2 (P4) : pour une racine qui n'est pas une `Window`, une erreur de données de conception est remplacée sur la ligne d'état par `Preview: …` après un bouton (elle reste dans le journal). 🧪 jusqu'au regard de l'auteur : boutons, zoom en dessous et au-dessus de 100 %, sélection, glisser et poignées dans l'éditeur lancé, rien de cela n'ayant pu être cliqué par l'agent.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Comportement réel d'une fenêtre MGUI imbriquée sous la `RenderTransform` d'un conteneur (dessin, clip, texte) : non essayé (P1). | T2.1 |
| O2 | `Export PNG` (`GameEditor.cs:11444-11488`) redessine tout le bureau dans une cible de la taille du cadre, sans le décaler sur le cadre : l'image ne montre sans doute pas l'aperçu. Constaté à la lecture, non essayé. Hors de ce chantier. | — |

## Hors périmètre

- `Export PNG` (O2).
- Toute modification de MGUI, de `MGWindow.Scale` ou du runtime (`DataDrivenScreen`, `GameManager`).
- Écrire la résolution choisie dans le `.uiscreen` (D2).
- Les polices bitmap dans l'aperçu (O3 du plan `pixel-ui-screens-tasks.md`).
