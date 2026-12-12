# Plan agent IA — Mise en page de l'interface après les écrans, avant le dessin

Plan d'un correctif : un écran qui change un élément dans son `Update` le voit dessiné à la bonne place dès la même frame.
Demande de l'auteur du 2026-12-12 : « pas de workaround mais un correctif intelligent », base « le dernier main ». Plan approuvé par l'auteur le 2026-12-12 (« ok plan approuvé, vas-y »).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Aujourd'hui, une frame de l'interface d'une vue fait la mise en page MGUI, puis met à jour les écrans, puis dessine. Tout ce qu'un écran change
dans son `Update` (position, taille, texte) est donc dessiné une frame avec la mise en page de la frame précédente, alors que la visibilité,
lue au dessin, s'applique tout de suite. Résultat visible : un élément montré et déplacé dans le même `Update` apparaît une frame à son ancienne
place, puis saute à la nouvelle.

Le chantier ajoute à MGUI une passe publique qui met en page les fenêtres invalidées sans traiter d'entrée, et l'appelle dans le moteur après les
écrans, juste avant le dessin. C'est l'ordre des moteurs actuels : Unity reconstruit les layouts de l'UI juste avant le rendu
(`Canvas.willRenderCanvases`, https://docs.unity3d.com/ScriptReference/Canvas-willRenderCanvases.html), WPF fait sa passe de layout avant
le rendu (https://learn.microsoft.com/dotnet/desktop/wpf/advanced/layout).

## État vérifié du dépôt (2026-12-12)

- Base : `main` = `9c4b1b79c`, égal à `origin/main` sur GitHub (récupéré le 2026-12-12). Sous-module `MGUI` = `466b7c7a`, égal à
  `origin/develop` sur GitHub.
- `CasaEngine/Framework/UI/UIRoot.cs:169-190` (`RunFrame`) : `desktop.Update()`, puis la navigation, puis `screenStack.Update(gameTime)`.
  Le dessin vient ensuite (`UIRoot.Draw`, appelé par le pipeline de la vue ou par `CasaEngineGame` pour l'interface de fenêtre).
- `MGUI/MGUI.Core/UI/MGWindow.cs:1865-1881` : la mise en page d'une fenêtre (`ValidateWindowSizeAndPosition`, puis `UpdateLayout` ou
  `RevalidateSizeToContent` si `!IsLayoutValid || QueueLayoutRefresh`) n'a lieu que dans la mise à jour de la fenêtre.
- `MGUI/MGUI.Core/UI/MGWindow.cs:1862-1863` : le survol est recalculé quand `!IsLayoutValid || QueueLayoutRefresh` (entre autres).
  Une mise en page faite hors de cette mise à jour doit donc laisser une trace pour que le survol soit recalculé à la mise à jour suivante.
- `MGUI/MGUI.Core/UI/MGElement.cs` : `UpdateLayout(Rectangle)` est `internal protected` (ligne 5731) ; le dessin teste `Visibility` en
  direct et dessine aux `LayoutBounds` en cache (ligne 5368). Une fenêtre ne peut être mise en page tout de suite, de l'extérieur de MGUI,
  que par `MGWindow.ApplySizeToContent`, qui change aussi la règle de taille de la fenêtre.
- `MGUI/MGUI.Core/UI/MGElement.cs:5731-5800` : un élément `Hidden` est mis en page comme un élément visible ; seul `Collapsed` est écarté
  par `MGCanvas`.
- `MGUI/MGUI.Core/UI/MGDesktop.cs:1587` (`Update`) et `1819` (`Draw`) : pas de passe de mise en page entre les deux.
- Tests qui passent par `UIRoot.RunFrame` : `CasaEngine.Tests/UI/DataDrivenScreenTests.cs:2641`, `DataDrivenScreenVideoTests.cs`,
  `Cutscenes/PlayVideoCutsceneActionTests.cs`.
- ADR : dernier numéro du moteur `ADR-0306`, de MGUI `ADR-0040`.
- Arbre de travail : propre sur la branche `chantier/layout-before-draw` (moteur) au moment d'écrire ce plan.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Corriger à la source, dans MGUI et le moteur : pas de contournement dans les écrans des jeux (demande de l'auteur du 2026-12-12). |
| D2 | Base : le dernier `main` du moteur (`9c4b1b79c`) et le `develop` de MGUI (`466b7c7a`) (demande de l'auteur du 2026-12-12). |

## Règles d'exécution pour l'agent

- **Branches dédiées** : `chantier/layout-before-draw` dans le moteur, depuis `main` ; `chantier/layout-before-draw` dans `MGUI`, depuis
  `develop`. Ne jamais committer sur `main` ni sur `develop`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée,
  remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la
  mise à jour de ce fichier (pour T0.x, le commit MGUI, puis la mise à jour de ce plan dans le moteur avec le pointeur).
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` et sur `develop` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` ; `dotnet build MGUI/MGUI.sln`.
  **Tests** : `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- `git add` fichier par fichier.
- **Langue** : ce plan en français ; code, commits, docs et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds. La passe ajoutée tourne à chaque frame : elle ne fait
  rien d'autre qu'un parcours des fenêtres quand aucune n'est invalidée.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- `dotnet build MGUI/MGUI.sln`, `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj` et `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, nouveaux tests compris.
- Le test de T1.1 montre, par `RunFrame`, qu'un élément déplacé et montré par un écran dans son `Update` a ses `LayoutBounds` à sa nouvelle
  place avant le dessin de la même frame. Le même test échoue sans l'appel ajouté (vérifié une fois, noté sous la tâche).
- Vérification indépendante (rôle `verifier`) de l'ensemble avant de déclarer le chantier fini.

---

## Phase 0 — MGUI : une passe de mise en page sans entrée

### ✅ T0.1 — `MGDesktop.ValidateLayout()`

- Objectif : une méthode publique qui met en page, tout de suite, les fenêtres du bureau dont la mise en page est invalide, sans traiter
  d'entrée ni d'animation, pour un hôte qui change l'interface après `Update` et dessine ensuite.
- Fichiers : `MGUI/MGUI.Core/UI/MGWindow.cs`, `MGUI/MGUI.Core/UI/MGDesktop.cs`, `MGUI/MGUI.Tests/…` (nouveau fichier de tests),
  `MGUI/Docs/decisions/0041-…md` et son index, `MGUI/Docs/layout-architecture.md` (ordre d'une frame).
- Étapes :
  1. Sortir les lignes 1865-1881 de `MGWindow.UpdateSelf` dans une méthode `internal void ValidateLayout()`, appelée au même endroit :
     le comportement de `Update` ne change pas.
  2. Dans cette méthode, quand une mise en page a lieu, garder une marque privée que la mise à jour suivante lit dans le calcul de
     `shouldUpdateHoveredElement` (lignes 1862-1863), pour que le survol soit recalculé comme aujourd'hui après un changement de mise en page.
  3. `ValidateLayout` traite aussi les fenêtres modales de la fenêtre (`ModalWindows`), dans une boucle `for` sans allocation.
  4. `public void MGDesktop.ValidateLayout()` : parcours de `Windows` et d'`OverlayWindow` par boucle `for`, appel de `MGWindow.ValidateLayout()`.
  5. Tests : (a) un élément de canevas déplacé et montré après `Desktop.Update()` a ses `LayoutBounds` à sa nouvelle place après
     `Desktop.ValidateLayout()` ; (b) une fenêtre valide n'est pas remise en page (compteur ou `LayoutBounds` inchangés, sans nouvelle mesure) ;
     (c) après `ValidateLayout`, l'`Update` suivant recalcule toujours le survol ; (d) `ValidateLayout` n'alloue pas quand rien n'est invalide
     (même outillage que `DesktopFrameZeroAllocationTests.cs`).
  6. ADR MGUI 0041 (`Proposed`) : la passe, son contrat (pas d'entrée, pas d'animation, appelable entre `Update` et `Draw`), le survol.
- Validation : `dotnet build MGUI/MGUI.sln`, `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj` verts.
- Commit (MGUI) : `feat(layout): lay out invalidated windows between update and draw`
- Fait le 2026-12-12 : MGUI `146ffa44` sur `chantier/layout-before-draw` (depuis `develop` `466b7c7a`). `dotnet build MGUI/MGUI.sln` : 0 erreur, aucun
  avertissement nouveau (les avertissements de `MGWindow.cs` et `MGDesktop.cs` existent à `466b7c7a`). `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj` :
  5309/5309. Nouveaux tests : `DesktopValidateLayoutTests` (4). Écarts au plan : les fenêtres modales parcourues sont celles que la mise à jour parcourt
  (`ModalWindow`, puis `NestedWindows`) ; le test (c) vérifie la marque `LaidOutSinceLastUpdate` posée par la passe et effacée par la mise à jour, car le
  survol se calcule sur les `ActualLayoutBounds` de la mise à jour précédente : un élément déplacé sous une souris immobile n'est pas trouvé, avec ou sans la
  passe (limite préexistante, vérifiée par un essai, notée dans l'ADR-0041 de MGUI et dans « Hors périmètre »).

---

## Phase 1 — Moteur : l'appel après les écrans

### ✅ T1.1 — `UIRoot.RunFrame` met en page avant le dessin

- Objectif : chaque vue et l'interface de fenêtre (`CasaEngineGame.SetWindowUI`, qui passe par `UIRoot`) dessinent l'état que leurs écrans
  viennent d'écrire.
- Fichiers : pointeur `MGUI`, `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine.Tests/UI/…` (nouveau test), `docs/decisions/0307-…md` et
  son index, ce plan.
- Étapes :
  1. Pointeur `MGUI` sur le commit de T0.1.
  2. Dans `RunFrame`, après `screenStack.Update(gameTime)` et la ligne `desktop.IsNavigationInputSuspended = …`, appeler
     `desktop.ValidateLayout()`, avec un commentaire qui dit pourquoi (le dessin suit, il doit voir l'état des écrans).
  3. Test par `RunFrame` : un écran qui, dans son `Update`, rend visible et déplace un élément de canevas ; après `RunFrame`, les
     `LayoutBounds` de l'élément sont à la nouvelle place. Lancer le test une fois sans l'appel de l'étape 2 et noter qu'il échoue.
  4. ADR moteur 0307 (`Proposed`) : l'ordre d'une frame d'interface (mise à jour du bureau, écrans, mise en page, dessin).
- Validation : les deux solutions construisent ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` vert.
- Commit : `fix(ui): lay out the screens' changes before the frame is drawn`
- Fait le 2026-12-12 : pointeur `MGUI` sur `146ffa44` (commit `579a78d26`), appel ajouté en fin de `RunFrame`, test
  `CasaEngine.Tests/UI/UIRootRunFrameLayoutTests.cs`. Sans l'appel, le test échoue : bordure à `{X:27 Y:37}` au lieu de `{X:77 Y:97}`, l'ancienne place ;
  avec l'appel, il passe. `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
  `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11754/11754. ADR-0307 (`Proposed`) et ADR-0041 de MGUI : numéros libres dans toutes les
  branches locales du moteur et de MGUI (vérifié le 2026-12-12). `docs/engine/casaengine-mgui-backend.md` cite le nouvel appel.

### ✅ T1.2 — Vérification indépendante

- Objectif : une vérification `verifier` de T0.1 et T1.1 contre la validation globale, avant de rendre le chantier.
- Fichiers : ce plan (note de résultat).
- Validation : verdict CONFIRMED noté ici ; sinon, traitement selon les règles de vérification.
- Commit : `docs(tasks): record the verification of the layout before draw`
- Fait le 2026-12-12 : verdict **CONFIRMED** (rôle `verifier`) sur les sept points (cause, passe MGUI, parité du survol, appel dans `RunFrame`, builds et
  tests 5309/5309 et 11754/11754, hôtes qui mettent déjà en page après leur mise à jour, aucun nom du jeu dans les commits). Sondes hors dépôt : fenêtres
  imbriquées et modales (0 octet alloué), réentrance (fenêtres ajoutées ou retirées pendant la passe), fenêtre à `SizeToContent`, retrait de l'appel dans une
  copie (seul le nouveau test échoue). Remarques P4, reportées sans changement : (1) la passe valide toujours taille et position d'une fenêtre valide
  (`ValidateWindowSizeAndPosition`) : les événements de position et de taille d'une fenêtre déplacée par un écran partent en fin de `RunFrame` plutôt qu'à la
  mise à jour suivante ; « rien pour une fenêtre valide » s'entend « aucune mise en page » ; (2) une fenêtre invalidée dans la même frame par une animation et
  par un écran est mise en page deux fois ; (3) limites hors périmètre déjà notées (popups, éditeur, survol sous une souris immobile).

### ✅ T1.3 — Recette de l'auteur

- Objectif : l'auteur vérifie, dans son jeu, qu'un élément montré et déplacé par un écran apparaît directement à sa place.
- Validation : accord de l'auteur noté ici.
- Fait le 2026-12-12 : accord de l'auteur, « ok merge dans main du moteur et mets à jour le pointeur ». Mesure dans le jeu avant l'accord, relevé pris au
  dessin de l'élément (`OnBeginDraw`), même jeu sans contournement : sans l'appel (`579a78d26`), 2 frames dessinées à l'ancienne place ; avec l'appel
  (`c37c42f57`), 0 frame mal placée sur 1834. Fusion en avance rapide dans `main` du moteur et dans `develop` de MGUI, non poussées.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Les popups (menu contextuel, info-bulle) ne sont pas dans la passe : leur place suit la souris et se calcule dans leur propre mise à jour. Les y mettre aussi ? Proposition : non. | T0.1 |
| O2 | L'éditeur appelle `_desktop.Update()` lui-même (`CasaEngine.Editor/GameEditor.cs:7660`) et met ensuite à jour ses panneaux : il a le même décalage d'une frame. Le corriger dans ce chantier ? Proposition : non, chantier à part si l'auteur le souhaite. | — |
| O3 | Les numéros ADR-0307 (moteur) et ADR-0041 (MGUI) peuvent être pris par une branche non fusionnée : vérifier au moment d'écrire l'ADR et prendre le suivant libre. | T0.1, T1.1 |

## Hors périmètre

- Retirer les contournements déjà écrits dans les jeux qui utilisent le moteur (appel de `ApplySizeToContent` après une mise à jour d'écran,
  curseur montré une frame plus tard) : chaque jeu le fait dans son dépôt une fois ce chantier fusionné.
- Toute autre réorganisation de `MGDesktop.Update` (animations, focus, entrées).
- Le survol calculé sur les `ActualLayoutBounds` de la mise à jour précédente (un élément déplacé sous une souris immobile n'est survolé qu'au prochain mouvement de la souris) : limite préexistante de MGUI, chantier à part.
- Pousser ou fusionner : décision de l'auteur.
