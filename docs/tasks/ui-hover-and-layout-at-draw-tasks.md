# Plan agent IA — Survol après une mise en page, mise en page au moment du dessin

Suite de [ui-layout-before-draw-tasks.md](archive/ui-layout-before-draw-tasks.md) (ADR-0309, MGUI ADR-0043), qui laissait deux restes :
le survol calculé sur des rectangles périmés après une mise en page, et les changements faits après la frame de l'interface (par la logique
d'un monde) qui ne sont pas mis en page avant le dessin.
Demande de l'auteur du 2026-12-12 : corriger ces deux restes, « pas de workaround que des corrections intelligente », et « sois autonome et
approuve le plan tout seul et fait touttes le's taches ». Plan approuvé par l'agent le 2026-12-12 sur cette délégation.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

1. **Survol.** Une fenêtre MGUI calcule l'élément survolé au début de sa mise à jour (`MGWindow.BeginUpdateInternal`), sur les
   `ActualLayoutBounds` que la mise à jour précédente des éléments a laissés. Quand une mise en page vient de déplacer des éléments (dans cette
   mise à jour, ou entre deux mises à jour par `MGDesktop.ValidateLayout`), ce calcul voit leur ancienne place ; à la mise à jour suivante, la
   souris immobile et la mise en page valide ne relancent plus le calcul. Un élément déplacé sous une souris immobile n'est survolé qu'au
   prochain mouvement. Le chantier refait le test de survol à la mise à jour qui suit une mise en page, quand les rectangles sont à jour. C'est
   ce que fait WPF : la souris est resynchronisée de façon différée après une passe de layout (`Mouse.Synchronize`,
   https://learn.microsoft.com/dotnet/api/system.windows.input.mouse.synchronize).
2. **Mise en page au dessin.** `UIRoot.RunFrame` met en page à la fin de la frame de l'interface, mais `CasaEngineGame` met à jour les
   interfaces des vues avant les mondes : ce qu'un monde change dans les écrans (un écran réglé par la logique du jeu après son tick) est dessiné
   une frame avec la mise en page d'avant. Un jeu doit alors mettre la fenêtre en page lui-même (`MGWindow.ApplySizeToContent`). Le chantier
   fait la mise en page dans `UIRoot.Draw`, juste avant le dessin, après toutes les mises à jour de la frame : c'est l'ordre de Unity, qui
   reconstruit les layouts juste avant le rendu (`Canvas.willRenderCanvases`,
   https://docs.unity3d.com/ScriptReference/Canvas-willRenderCanvases.html).

Hors périmètre : un élément déplacé sans mise en page de sa fenêtre (transformation de rendu, défilement) ; l'éditeur, qui appelle
`_desktop.Update()` lui-même (O2 du plan précédent) ; les popups (O1 du plan précédent) ; retirer les contournements des jeux (chaque jeu dans
son dépôt, après ce chantier).

## État vérifié du dépôt (2026-12-12)

- Base : `main` du moteur = `9023d817d` (dépôt partagé ; contient `1ee655585`, égal à `gh/main`, plus la ligne locale de la timeline des
  cutscenes). `MGUI` = `4f1b760c`, égal à `origin/develop`.
- `MGUI/MGUI.Core/UI/MGWindow.cs:1900-1927` (`BeginUpdateInternal`) : `shouldUpdateHoveredElement` vaut vrai si la souris a bougé, si la
  mise en page est invalide, si `LaidOutSinceLastUpdate`, etc. ; `ValidateOwnLayout()` (son retour est ignoré) vient avant
  `GetTopmostHoveredElement`.
- `MGUI/MGUI.Core/UI/MGElement.cs:2751` : `ContainsUnscaledInputPoint` teste `ActualLayoutBounds` ; `MGElement.cs:4010-4016` :
  `ActualLayoutBounds` n'est écrit que dans `MGElement.Update`, après la mise en page de la fenêtre.
- `CasaEngine/Framework/Application/CasaEngineGame.cs:632-638` : interfaces des vues puis interface de fenêtre mises à jour avant les mondes ;
  `CasaEngine/Framework/UI/UIRoot.cs:195` : `desktop.ValidateLayout()` à la fin de `RunFrame` ; `UIRoot.Draw` (ligne 203) ne fait que
  `Desktop.Draw()`. `UIRoot` est le seul `IUIViewRuntime` du moteur.
- ADR : prochains numéros libres sur toutes les branches, moteur `ADR-0312`, MGUI `ADR-0044`.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Corriger à la source, dans MGUI et le moteur, sans contournement (demande de l'auteur du 2026-12-12). |
| D2 | Base : le `main` du dépôt partagé du moteur (`9023d817d`) et `develop` de MGUI (`4f1b760c`) ; l'agent choisit sur délégation de l'auteur. |

## Règles d'exécution pour l'agent

- **Branches dédiées** : `chantier/hover-and-layout-at-draw` dans le moteur, depuis `main` ; `chantier/hover-after-layout` dans `MGUI`, depuis
  `develop`. Ne jamais committer sur `main` ni sur `develop`.
- **Une seule tâche à la fois**, icône mise à jour, note de validation, un commit par tâche qui inclut ce fichier (pour T1.1, le commit MGUI,
  puis le pointeur et ce plan dans le moteur).
- **Ne jamais pousser** sans demande de l'auteur.
- **Build** : `dotnet build MGUI/MGUI.sln`, `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`.
  **Tests** : `dotnet test MGUI/MGUI.Tests/MGUI.Tests.csproj`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- `git add` fichier par fichier ; plan en français ; code, commits, docs et ADR en anglais.
- Chemins chauds : aucune allocation ajoutée ; la mise en page au dessin ne fait qu'un parcours des fenêtres quand rien n'est invalide.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked.

## Validation globale

- Les trois builds sans erreur ; les tests MGUI et moteur passent.
- Les nouveaux tests échouent sans la correction et passent avec.
- Un jeu qui règle ses écrans depuis la logique d'un monde, sans `ApplySizeToContent`, dessine ses éléments à leur place dès la frame où il les
  règle (vérifié dans le dépôt du jeu, hors de ce plan).

---

## Phase 1 — Correctifs

### ✅ T1.1 — MGUI : le survol est testé de nouveau après une mise en page

- Objectif : quand une mise en page a eu lieu dans la mise à jour d'une fenêtre ou entre deux mises à jour, la mise à jour suivante refait le
  test de survol, sur les rectangles que la mise à jour d'après la mise en page a écrits.
- Fichiers : `MGUI/MGUI.Core/UI/MGWindow.cs`, `MGUI/MGUI.Tests/Architecture/WindowHoverAfterLayoutTests.cs` (nouveau),
  `MGUI/Docs/decisions/0044-…md`, `MGUI/Docs/decisions/README.md`, `MGUI/Docs/input-architecture.md` ou `layout-architecture.md`, la limite
  notée dans l'ADR-0043 de MGUI.
- Étapes :
  1. `BeginUpdateInternal` garde le retour de `ValidateOwnLayout()` ; un champ (`_RefreshHoveredElementAfterLayout`) vaut vrai quand cette
     mise à jour ou `ValidateLayout` a mis la fenêtre en page, et entre dans `shouldUpdateHoveredElement` à la mise à jour suivante.
  2. Test : une bordure déplacée par une mise en page sous une souris immobile est l'élément survolé deux mises à jour plus tard, sans
     mouvement ; sans la correction, l'élément survolé reste l'ancien.
  3. ADR-0044 de MGUI, ligne d'index, doc ; la limite de l'ADR-0043 renvoie à l'ADR-0044.
- Validation : build et tests MGUI ; le nouveau test échoue sans l'étape 1.
- Commit MGUI : `fix(input): test the hovered element again after a layout moved the elements` ; commit moteur : pointeur et plan.
- Note de validation (2026-12-12) : MGUI `744e414b` sur `chantier/hover-after-layout`. Les deux tests de `WindowHoverAfterLayoutTests` échouaient
  sans la correction (élément survolé : le canevas) et passent avec. Deux tests de `NavigationFrontToBackFallbackTests` supposaient « aucun
  survol » avec la souris en (0, 0), sur le bouton de la fenêtre du fond : ils ne passaient que grâce au survol périmé ; leur souris est mise hors
  des fenêtres, comme dans le troisième test du fichier. `dotnet build MGUI/MGUI.sln` : 0 erreur ; tests MGUI 5368/5368.

### ✅ T1.2 — Moteur : la mise en page a lieu au moment du dessin

- Objectif : `UIRoot.Draw` met en page les fenêtres invalidées juste avant de dessiner ; ce qu'un monde a changé dans les écrans après la
  frame de l'interface est dessiné à sa place dès cette frame.
- Fichiers : `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine.Tests/UI/UIRootRunFrameLayoutTests.cs`, `docs/decisions/0312-…md`,
  `docs/decisions/README.md`, `docs/engine/casaengine-mgui-backend.md`, la mention de l'ADR-0309.
- Étapes :
  1. L'appel `desktop.ValidateLayout()` quitte la fin de `RunFrame` pour une méthode statique interne appelée par `Draw` avant
     `Desktop.Draw()` (testable sans périphérique graphique).
  2. Tests : le cas de l'ADR-0309 (changement dans `IUIScreen.Update`) et le nouveau cas (changement après `RunFrame`) sont mis en page par
     la passe d'avant le dessin.
  3. ADR-0312, qui remplace la place de l'appel décrite par l'ADR-0309 (statut de l'ADR-0309 mis à jour), ligne d'index, doc.
- Validation : builds des deux solutions, tests du moteur ; le nouveau test échoue sans l'étape 1.
- Commit : `fix(ui): lay out the UI just before it is drawn, after the worlds' update`
- Note de validation (2026-12-12) : les deux tests de `UIRootRunFrameLayoutTests` échouent sans l'appel et passent avec. Builds
  `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur ; tests du moteur 11842/11842 ; `check-docs --strict` : 0 violation.
  Essai en jeu sur une copie hors dépôt (combat rejoué, HUD réglé par la logique du monde, sans mise en page faite par le jeu), relevé
  temporaire au dessin de la fenêtre du HUD : appel en fin de `RunFrame` (ancienne place), 125 dessins sur 1380 avec une mise en page
  invalide ; appel dans `Draw`, 0 sur 1380.

### ✅ T1.3 — Vérification indépendante

- Objectif : un vérificateur neuf confirme les deux correctifs sur le diff et les tests.
- Commit : `docs(plan): record the verification of the hover and layout at draw fixes`
- Note de validation (2026-12-12) : vérificateur neuf, verdict CONFIRMED sur les quatre points (survol testé de nouveau après une mise en
  page ; mise en page dans `UIRoot.Draw`, tous les chemins de dessin d'un `UIRoot` y passent, rien ne lit la mise en page entre `RunFrame` et
  `Draw` ; retrait sûr des `ApplySizeToContent` d'un jeu, la taille de fenêtre venant de son XAML ; tests ciblés 11/11 et 2/2). Remarque P4
  laissée en l'état : une mise en page pendant un glisser à la souris ne relance pas le test du survol après le relâchement (rattrapé au
  mouvement ou à la mise en page suivante).

---

## Points ouverts

- Aucun.
