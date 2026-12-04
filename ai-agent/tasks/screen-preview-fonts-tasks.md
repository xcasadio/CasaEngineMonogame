# Plan agent IA — Polices bitmap d'un écran dans l'aperçu de l'éditeur

Plan d'exécution d'un constat de l'auteur du 2026-12-03 : dans l'aperçu d'un écran de l'éditeur, les textes se chevauchent, alors qu'au jeu ils sont à leur place.
La décision D1 ci-dessous a été prise par l'auteur le 2026-12-03 : **ce plan l'applique, il ne la rediscute pas**. Les points P1 → P4, proposés par l'agent, ont été approuvés avec le plan le 2026-12-03 (« Approuvés, lance »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

L'aperçu d'un écran (`.uiscreen`) dessine ses textes avec les polices bitmap que l'écran déclare dans son champ `fonts` (ADR-0079), comme le jeu, au lieu de la police de l'éditeur. Une police introuvable est signalée sans casser l'aperçu.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-03)

- Branche `chantier/screen-preview-fonts` créée depuis `chantier/screen-fill-view-preview` `12b4696f`, elle-même `chantier/screen-fill-view` rebasée sur `chantier/editor-preview-resolution` `9e438c92` ; rien de cela n'est fusionné dans `main` (`32760651`). Ce plan touche le même panneau d'aperçu : il se pose au-dessus de la pile et se rebase avec elle.
- **Au jeu.** `DataDrivenScreen.HoldFonts` (`CasaEngine/Framework/UI/DataDrivenScreen.cs:324-337`) prend une tenue par nom de `fonts` via `UIScreenActionContext.AcquireFont`, que `GameManager` relie à `game.HoldFont(FindFontAsset(nom).Id)` (`CasaEngine/Framework/Application/GameManager.cs:330`), c'est-à-dire `CasaEngineGame.UIFonts.Acquire(id)` (`:310`). `FindFontAsset` cherche le nom ou l'id dans le catalogue et vérifie le type `fnt` (`:379-391`, `internal`).
- **Le registre.** `UIFontRegistry` (`CasaEngine/Framework/UI/UIFontRegistry.cs`) tient les polices et les donne aux moteurs de texte attachés (`Attach`, `:84` ; `Detach`, `:103`) ; une famille s'appelle ensuite dans le XAML par `FontFamily`. `UIRoot` attache son moteur de texte au registre du jeu (`CasaEngine/Framework/UI/UIRoot.cs:97-98`).
- **Dans l'éditeur.** Aucun code de `CasaEngine.Editor` ni de `CasaEngine.EditorServices` ne lit `UIScreenAsset.Fonts`, sauf la sérialisation (`EditorAssetJsonSerializer.cs:622-624`). Le bureau de l'éditeur a son propre moteur de texte, `_fontStashSharpEngine`, avec une seule famille, `JetBrainsMono`, police par défaut (`CasaEngine.Editor/GameEditor.cs:417-444`) ; l'aperçu est construit sur ce bureau (`UIScreenPreviewPanel.BuildPreviewWithMapping`, `_window.GetDesktop()`). Un texte dont la famille est inconnue y est donc dessiné dans une autre police que celle du jeu : la famille de repli exacte n'est pas lue ici (limite déjà notée en O3 de `ai-agent/tasks/pixel-ui-screens-tasks.md`).
- L'éditeur a un runtime de jeu, `HostedEditorGameAdapter : CasaEngineGame` (`CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs:7`, créé à `GameEditor.cs:1241`), qui a un `UIFonts` (`CasaEngineGame.cs:450`). À quel moment il est prêt par rapport à l'ouverture d'un écran : à vérifier en T1.1.
- `CasaEngine` ouvre ses `internal` à `CasaEngine.EditorServices` et `CasaEngine.Tests` (`CasaEngine/InternalsVisibleTo.*.cs`), pas à `CasaEngine.Editor`.
- Dernier ADR sur la pile : 0174 (prérequis) ; 0175 est réservé (Numéros d'avant la renumérotation du 2026-12-04 : 0174, 0175 et 0176 sont devenues 0277, 0278 et 0279.) par `chantier/screen-fill-view`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | L'aperçu d'un écran charge les polices de son champ `fonts`, comme le jeu. |

## Arbitrages proposés (à valider avec le plan)

| Réf | Proposition |
|---|---|
| P1 | Un type de `CasaEngine.EditorServices/ScreenEditor/Preview/`, par exemple `UIScreenPreviewFonts`, prend les tenues des polices d'un asset (nom ou id résolu comme `GameManager.FindFontAsset`, type `fnt` vérifié) sur un `UIFontRegistry`, les rend au changement d'asset, au rechargement et à la fermeture du panneau, et dit lesquelles ont échoué. |
| P2 | Le registre utilisé est celui du runtime de l'éditeur (`HostedEditorGameAdapter.UIFonts`) ; le moteur de texte du bureau de l'éditeur lui est attaché une fois (`Attach`), pour que les familles tenues y soient résolues. Si T1.1 montre que ce registre n'est pas utilisable à ce moment (projet non chargé, autre gestionnaire d'assets), un registre propre au panneau sur le gestionnaire d'assets du projet, et ⚠️ question à l'auteur si aucun des deux ne convient. |
| P3 | Une police introuvable ou illisible ne fait pas échouer l'aperçu : elle est écrite dans la ligne d'état, comme une erreur des données de conception, et le texte garde la police de repli. |
| P4 | Les familles tenues sont posées sur le moteur de texte global de l'éditeur : une famille du projet qui porterait le nom d'une famille de l'éditeur (`JetBrainsMono`) la remplacerait. Accepté et écrit dans l'ADR (nouvel ADR, numéro pris au commit après relecture de `main` et des chantiers en cours ; 0176 au 2026-12-03). (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.) |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/screen-preview-fonts`**, posée sur la pile décrite plus haut. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`).
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun nom de jeu commercial ni de projet privé dans ce dépôt, ni donnée de jeu ; tailles neutres dans les tests.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (détail dans `AGENTS.md` et les règles par chemin).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun nouvel avertissement.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tout vert, aucun test existant modifié.
- Smoke manuel : l'éditeur sur `Projects/PixelUiSample`, écrans `title`, `options` et `edges` : les textes sont dans la police `pixel-block` du sample, comme au Launcher ; un `.uiscreen` qui nomme une police absente montre l'erreur dans la ligne d'état et un aperçu.

---

## Phase 1 — Polices de l'aperçu

### ✅ T1.1 — Tenir les polices d'un écran

- Objectif : P1, P2 (choix du registre), P3.
- Fichiers : `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewFonts.cs` (nouveau), `CasaEngine.Tests/ScreenEditor/UIScreenPreviewFontsTests.cs` (nouveau).
- Étapes : lire d'abord quand le runtime de l'éditeur et son `UIFonts` existent par rapport à `LoadAsset`, et écrire le constat ici ; puis le type : `Hold(asset)`, `Release()`, erreurs par nom ; tests sur un catalogue de test (nom, id, type faux, absent, rendu au changement d'asset, deux tenues de la même police).
- Validation : build, tests verts.
- Commit : `feat(screen-editor): hold the bitmap fonts a previewed screen declares`
- Note (2026-12-03) : O1 réglé : le runtime de l'éditeur est initialisé au démarrage (`GameEditor.cs:1266`, `InitializeHost`, qui crée `UIFonts`, `CasaEngineGame.cs:450`), donc avant toute ouverture d'écran : P2 tient tel quel. `UIScreenPreviewFonts` : tient avant de rendre, une erreur par police, rien ne casse ; 6 tests. Validation commune à T1.1 et T1.2 : les deux `.sln` à 0 erreur, `CasaEngine.Tests` 9572/9572.

### ✅ T1.2 — L'aperçu utilise ces polices

- Objectif : D1, P2, P3, P4.
- Fichiers : `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Tests/Controls/UIScreenPreviewPanelTests.cs`.
- Étapes : le panneau tient les polices avant de construire l'aperçu, les rend au changement et à la fermeture ; `GameEditor` attache son moteur de texte au registre et le passe au panneau ; ligne d'état en cas d'échec ; tests sans GPU : un texte d'une famille déclarée a la largeur de la police bitmap, une police absente laisse un aperçu et une erreur.
- Validation : build, tests, éditeur sur `Projects/PixelUiSample` (captures).
- Commit : `fix(editor): draw a previewed screen with the bitmap fonts it declares`
- Note (2026-12-03) : le panneau tient les polices de l'asset avant de construire l'aperçu (`LoadAsset`), les rend à la fermeture (`GameEditor`, fermeture d'un panneau d'écran) ; `GameEditor` attache une fois son moteur de texte au registre du runtime. 3 tests sans GPU (tenue, changement d'écran et fermeture, police absente dans la ligne d'état). Capture de l'éditeur en automatisation (`--open-asset`, `--screenshot-out`) sur un projet de jeu : les textes sont dans les polices bitmap déclarées, sans chevauchement, sans erreur dans la ligne d'état. 🧪 : regard de l'auteur ; la largeur du texte n'a pas de test sans GPU (une police bitmap demande une texture).

## Phase 2 — Clôture

### ✅ T2.1 — ADR, validation globale, vérification et regard de l'auteur

- Fichiers : `docs/decisions/<n>-…md`, `docs/decisions/README.md`, ce plan, `ai-agent/README.md`.
- Validation : la validation globale ; vérificateur neuf ; `🧪` jusqu'au regard de l'auteur.
- Commit : `docs(screen-editor): record the bitmap fonts of the screen preview`
- Note (2026-12-03) : recette de l'auteur acceptée dans l'éditeur (« recette ok fussione ») ; ADR-0279 passe `Accepted`.
- Note (2026-12-03) : ADR-0279 `Proposed`. Vérificateur neuf : CONFIRMED (les deux `.sln` à 0 erreur, 9572/9572, tenues équilibrées au rechargement, au changement d'écran et à la fermeture, moteur de texte attaché = celui qui dessine l'aperçu, aucun nom interdit). Avis P3 reporté (O3). 🧪 : regard de l'auteur dans l'éditeur.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Moment où le runtime de l'éditeur et son registre de polices sont prêts, et gestionnaire d'assets qui charge les `.fnt` du projet. | T1.1 |
| O2 | La pile `chantier/editor-preview-resolution` → `chantier/screen-fill-view-preview` → ce chantier se fusionne dans cet ordre ; une recette qui change un étage oblige à rebaser les suivants. | Toutes |
| O3 | Avis P3 du vérificateur : après un rechargement depuis le disque, `ReloadFromDisk` réécrit la ligne d'état (`UIScreenPreviewPanel.cs:830`, ligne d'avant ce chantier) et efface la mention « Fonts: » ; l'échec reste dans le journal. Reporté. | — |

## Hors périmètre

- Les éléments que le code d'un jeu montre ou cache à l'exécution : l'éditeur n'exécute pas ce code ; c'est au XAML de donner l'état de départ.
- Les polices TTF des thèmes.
- Toute modification de MGUI.
