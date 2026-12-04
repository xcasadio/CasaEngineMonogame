# Plan agent IA — Vitesse de vol et grille à l'échelle du monde dans la vue de l'éditeur

Plan d'exécution d'une demande de l'auteur du 2026-12-01 : dans un monde aux grandes unités, le vol de la caméra de l'éditeur est très lent et la grille minuscule.
Les décisions D1 → D3 ci-dessous ont été arbitrées avec l'auteur le 2026-12-01 : **ce plan les applique, il ne les rediscute pas**. Les points P1 → P7 sont des arbitrages proposés par l'agent, à valider avec le plan.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

1. **Vol à l'échelle.** Dans la vue de l'éditeur, la vitesse de vol (clic droit + touches) est proportionnelle à la distance au pivot de la caméra, comme le zoom à la molette et le panoramique le sont déjà. Après un cadrage (F) sur un grand objet, le vol est aussitôt à la bonne échelle. La molette tenue avec le clic droit garde son réglage fin, par-dessus.
2. **Grille adaptative.** Le pas de la grille 3D suit la distance de la caméra, par puissances de 10, et la grille suit le pivot de la caméra.
3. **Bouton de grille.** Un bouton de la barre de la vue montre ou masque la grille, montrée par défaut ; le choix est gardé dans les préférences.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-01)

Branche courante du sous-module : `chantier/editor-hidden-entities-up-axis` à `f637a6f0` (non fusionnée, contient l'axe haut de la vue, ADR-0273) ; `main` à `26254030`. Non suivis préexistants de l'auteur : `Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/` (ne jamais les indexer).

- `ViewportCameraNavigation` (runtime partagé, ADR-0089) : `FlySpeed` 10 unités par seconde, `MinFlySpeed` 0,1, `MaxFlySpeed` 1000, `FlySpeedWheelFactor` 1,25 (`CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs:191-198`) ; la molette avec le clic droit multiplie `FlySpeed` (`:272`) ; sans le clic droit, le pas de molette vaut `max(MinWheelStep, WheelStepRatio × Distance)` (`:185-188`, `:276`) ; le panoramique vaut `PanSensitivity × Distance` par pixel (`:182`, ADR-0089) ; le vol déplace le pivot de `FlySpeed × secondes` sans changer la distance (`Fly`, `:612-633`).
- `EditorViewportCameraController` : distance de départ 10 (`DefaultDistance`), bornes de distance 0,5 et 100 000 (`CasaEngine.Editor/Runtime/EditorViewportCameraController.cs:40-43`), `FlySpeed` et `FlySpeedWheelFactor` lus des préférences (`:82-83`).
- Préférences de l'éditeur (ADR-0091) : `fly_speed` borné à [0,1 ; 1000] et `fly_speed_wheel_factor` à [1,05 ; 3] (`CasaEngine.Editor/Runtime/EditorPreferences.cs:106-107`) ; bloc `viewport` avec `show_hidden_entities` (`EditorPreferences.cs:27-30`, `EditorPreferencesSerializer.cs:18`), ajouté par le chantier précédent.
- Grille 3D : `GridComponent` (`CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs`), `Size = 50`, lignes au pas de 1 de −50 à +50, une ligne sur 5 en gris foncé, une sur 10 et les deux lignes centrales en bleu foncé ; deux tableaux construits une fois au chargement (Y haut, Z haut) ; `DrawLines` envoie `frame.View * frame.Projection` comme `WorldViewProj`. Grille 2D (`DrawForView2d`) au pas de 32 pixels, inchangée ici.
- Le dessin de la grille passe par `WorldViewportPanel.RenderEditorGrid` (`CasaEngine.Editor/Controls/WorldViewportPanel.cs:2255-2269`), branché sur `OverlayViewPipeline.RenderGridAction` (`:2238`).
- Barre de la vue : construite par `BuildGizmoToolbar` seulement si `ShowGizmoToolbar` (`WorldViewportPanel.cs:352`, `:1555`), vrai seulement pour la vue principale (`GameEditor.cs:1565`) ; bouton à bascule existant pour les entités cachées (`CreateGizmoToggleButton(EditorIcons.EyeOff, …)`, `:1653`). Icône disponible : `EditorIcons.Grid3x3` (`CasaEngine.Editor/EditorIcons.cs:69`).
- Dernier ADR : 0171 ; prochain libre : ADR-0172. (Numéros d'avant la renumérotation du 2026-12-04 : 0171 et 0172 sont devenues 0274 et 0275.)

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Vitesse de vol liée à la distance au pivot (point 1 de la proposition du 2026-12-01). |
| D2 | Grille adaptative à la distance de la caméra, par puissances de 10 (point 2). |
| D3 | Un bouton de la barre de la vue masque ou montre la grille, montrée par défaut. L'échelle du monde en mètres (point 3) reste hors périmètre. |

## Points à valider (proposés par l'agent)

| Réf | Proposition |
|---|---|
| P1 | **Vol, runtime.** Propriété additive `FlySpeedReferenceDistance` de `ViewportCameraNavigation` (`float`, 0 par défaut = comportement actuel). Si elle est positive, le vol avance de `FlySpeed × (Distance / FlySpeedReferenceDistance) × secondes`. `FlySpeed`, ses bornes et la molette ne changent pas. Les démos et `ScriptArcBallCamera` restent à 0, donc identiques. |
| P2 | **Vol, éditeur.** Nouvelle préférence `camera_3d.fly_speed_follows_distance` (booléen, vrai par défaut). Vrai : le contrôleur met `FlySpeedReferenceDistance` à sa distance de départ (10), donc à la distance de départ le vol garde la vitesse d'aujourd'hui. Faux : 0, comportement actuel. Une case dans le panneau « Editor Preferences ». |
| P3 | **Pas de la grille.** Pas = 10^⌊log10(max(Distance, 1) / 10)⌋, plancher 1 : 1 jusqu'à une distance de 100, 10 jusqu'à 1000, 100 jusqu'à 10 000, et ainsi de suite. À la distance de départ (10), la grille est celle d'aujourd'hui. |
| P4 | **Dessin de la grille.** Aucun nouveau tableau de sommets : les lignes existantes (pas de 1, ±50) sont dessinées avec une matrice monde = échelle du pas × translation vers l'origine de la grille. L'origine est la projection du pivot sur le plan horizontal (Z = 0 si Z haut, Y = 0 si Y haut), arrondie au multiple de 10 × pas le plus proche (`MathF.Round`, `MidpointRounding.AwayFromZero`), pour que les lignes majeures restent fixes dans le monde. Le shader reçoit `World × View × Projection`. Pas d'allocation par image. Les lignes centrales ne marquent plus les axes du monde dès que l'origine bouge ; elles ont déjà la couleur des lignes majeures. |
| P5 | **Bouton.** Bouton à bascule « Grid » (icône `EditorIcons.Grid3x3`, infobulle « Grid »), actif par défaut, dans la barre de la vue principale. Il masque la grille 3D et la grille 2D. Gardé dans la préférence `viewport.show_grid` (vrai par défaut), lue de façon tolérante comme `show_hidden_entities`. |
| P7 | **Vues touchées.** `WorldViewportPanel` sert aussi aux aperçus (matériau `GameEditor.cs:4060`, asset d'entité `EntityAssetEditorPanel.cs:82`, cutscene `CutsceneAssetInspectorPanel.cs:1097`, animation 2D `Animation2dAssetInspectorPanel.cs:261`), qui appliquent les mêmes préférences (`ApplyPreferences`, `WorldViewportPanel.cs:245-261`) et dessinent par le même `RenderEditorGrid`. Règle de la grille adaptative : une fonction pure `ComputeGridPlacement(isPlayModeActive, usesFront2dCamera, usesCamera2d, distance, pivot, upAxis)` rend le pas et l'origine ; **pas 1 à l'origine (la grille d'aujourd'hui)** en Play (la vue montre alors la caméra du jeu, et l'état du contrôleur est figé, `WorldViewportPanel.cs:481`, `:526`, `:543`) et dans une vue à caméra de face 2D (`UseFront2dCamera` : aperçus de cutscene `CutsceneAssetInspectorPanel.cs:1102` et d'animation 2D `Animation2dAssetInspectorPanel.cs:266`, dont la distance vient des pixels par unité, `WorldViewportPanel.cs:968-976`) ; la grille 2D (`UsesCamera2d`) reste celle d'aujourd'hui ; **sinon pas et origine de P3/P4**. Conséquence acceptée : l'aperçu d'asset d'entité cadre son entité à l'ouverture (`EntityAssetEditorPanel.cs:325`, distance = max(5 ; 1,5 × diagonale), pivot au centre des bornes, `WorldViewportPanel.cs:933-935`), donc sa grille et sa vitesse de vol suivent la taille de l'entité dès l'ouverture : c'est le comportement voulu. L'aperçu de matériau garde sa distance de départ. Le vol (P1/P2) vaut pour toutes les vues où le vol existe (il est coupé en face 2D, `WorldViewportPanel.cs:672`, `:687`). **P5 (bouton et `show_grid`)** ne vaut que pour la vue principale, par la porte `ShowGizmoToolbar` (vraie seulement à `GameEditor.cs:1565`) : `ShouldDrawGrid(showGizmoToolbar, showGrid)` = `!showGizmoToolbar \|\| showGrid`, donc un aperçu dessine toujours sa grille. |

| P6 | **ADR.** ADR-0275 « The editor viewport scales its fly speed and its grid with the camera distance », `Proposed`, liée à ADR-0089, ADR-0091 et ADR-0273. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/editor-camera-scale`**, créée depuis la base choisie par l'auteur (O1). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build obligatoire** (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) et **tests** (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`) avant ✅.
- L'agent ne lance pas l'éditeur : le regard dans l'éditeur revient à l'auteur (🧪).
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session. **Ne jamais indexer** les modifications préexistantes de l'auteur.
- **Langue** : plan en français ; code, commits, docs et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (navigation, dessin de la grille) ; restaurer l'état GPU ; sérialisation additive.
- Nommage : aucun plan, ADR, commit ou fichier ne nomme un jeu tiers ni un projet client, ni ne recopie un motif de recherche de noms.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- Builds des deux solutions : 0 erreur, aucun avertissement nouveau sur les fichiers touchés.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous verts, aucun test existant modifié (flaky connus rejoués seuls : `ShowHideSpriteCutsceneActionsTests.AnEntityWithoutASpriteRoot_FailsThePlayNamingIt`, `OpenAlCallbackDeviceLossTests.*`, `ExternalMoveTests.ExternalMoveSteps_AllocateNothing`).
- Samples `WalkMeshSample` et `RPGDemo` par le Launcher : code 0.
- Regard de l'auteur dans l'éditeur (🧪) : après F sur un grand objet, vol rapide ; près d'un petit objet, vol lent ; grille qui change de pas en s'éloignant et suit la caméra ; bouton Grid ; case de la préférence.

---

## Phase 0 — Préparation

### ✅ T0.1 — Branche et plan

- Objectif : branche créée depuis la base de O1, plan indexé.
- Fichiers : ce plan, `ai-agent/README.md`.
- Étapes : créer la branche ; relire les faits de « État vérifié » à la base ; un écart qui touche P1 à P7 arrête en ⚠️.
- Validation : `git log --oneline -1` sur la base attendue ; faits relus.
- Note de validation (2026-12-01) : branche `chantier/editor-camera-scale` créée depuis `f637a6f0`. Faits relus à la base : les valeurs et propriétés de `ViewportCameraNavigation` (`PanSensitivity`, `WheelStepRatio`, `MinWheelStep`, `FlySpeed`, bornes, molette `:272`, pas de molette `:276`, `Fly` `:632`), les constantes de `EditorViewportCameraController` (`:40-43`, préférences `:82-83`), les plages de `EditorPreferences.cs:106-107`, la clé `show_hidden_entities`, `RenderEditorGrid` (`:2238`, `:2255`), `ShowGizmoToolbar` (`:352`), `EditorIcons.Grid3x3`, `GridComponent.Size = 50`, et le dernier ADR 0171 concordent avec le plan. Aucun écart touchant P1 à P7. Aucun code touché, pas de build. (Numéros d'avant la renumérotation du 2026-12-04 : ajouter 103.)
- Commit : `docs(tasks): plan the fly speed and the grid at the scale of the world`

## Phase 1 — Vol

### ✅ T1.1 — Vitesse de vol proportionnelle à la distance (runtime)

- Objectif : P1.
- Fichiers : `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs`, tests (`CasaEngine.Tests/Scene/ViewportCameraNavigationTests.cs` ou nouveau fichier).
- Étapes : ajouter `FlySpeedReferenceDistance` (doc XML) ; `Fly` applique le facteur `Distance / FlySpeedReferenceDistance` quand elle est positive ; refuser une valeur négative (exception d'usage).
- Validation : tests (à 0, déplacement identique au bit près à aujourd'hui ; à 10 et distance 10, identique ; à 10 et distance 3000, ×300 ; distance inchangée par le vol ; molette avec clic droit qui change toujours `FlySpeed` dans ses bornes ; valeur négative refusée) ; build ; tests complets.
- Note de validation (2026-12-01) : `FlySpeedReferenceDistance` ajoutée à `ViewportCameraNavigation` (0 par défaut ; valeur négative ou NaN refusée par `ArgumentOutOfRangeException`, la valeur restant inchangée) ; `Fly` multiplie `FlySpeed` par `Distance / FlySpeedReferenceDistance` quand elle est positive, sans allocation. Nouveau fichier `CasaEngine.Tests/Scene/ViewportCameraNavigationFlySpeedTests.cs` (à 0 : déplacement identique à `FlySpeed × secondes` sur trois distances et indépendant de la distance ; à 10 et distance 10 : identique ; à 10 et distance 3000 : ×300, pivot Z = -300 pour 0,1 s ; distance 1 : ×0,1 ; distance inchangée par le vol ; molette avec le clic droit : `FlySpeed` toujours dans ses bornes ; valeurs négatives et NaN refusées ; retour à 0). `dotnet build` des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` : 9443 verts, dont 67 de navigation de vue.
- Commit : `feat(cameras): scale the fly speed with the pivot distance on request`

### ✅ T1.2 — Préférence et réglage de l'éditeur

- Objectif : P2.
- Fichiers : `CasaEngine.Editor/Runtime/EditorPreferences.cs`, `EditorPreferencesSerializer.cs`, `EditorViewportCameraController.cs`, panneau « Editor Preferences », tests.
- Étapes : préférence `fly_speed_follows_distance` (vrai par défaut, lue de façon tolérante, écrite) ; le contrôleur règle `FlySpeedReferenceDistance` (10 ou 0) à l'application des préférences ; case dans le panneau, appliquée en direct comme les autres réglages.
- Validation : tests (défaut vrai ; fichier sans la clé → vrai ; valeur non booléenne → défaut avec avertissement ; aller-retour ; le contrôleur reçoit 10 ou 0) ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : `Camera3dPreferences.FlySpeedFollowsDistance` (vrai par défaut), lue de façon tolérante et écrite sous `camera_3d.fly_speed_follows_distance` (clé absente : vrai sans avertissement ; valeur non booléenne : vrai avec un avertissement). `EditorViewportCameraController.ApplyPreferences` règle `FlySpeedReferenceDistance` à `DefaultDistance` (10) ou à 0 ; propriété en lecture `FlySpeedReferenceDistance` ajoutée au contrôleur pour les tests. Case « Fly speed follows the pivot distance » dans le panneau « Editor Preferences », appliquée en direct par le magasin comme les autres réglages. Nouveau fichier `CasaEngine.Tests/Editor/FlySpeedFollowsDistancePreferenceTests.cs` (11 cas : défaut, fichier sans clé, valeur mal typée, aller-retour vrai/faux, 10 ou 0 reçu par le contrôleur, et un vol réel par `Update` : distance 10 -> 10 unités par seconde, distance 3000 -> 3000, préférence fausse à 3000 -> 10). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` : 9454 verts (9443 + 11). Reste le regard de l'auteur dans l'éditeur (case du panneau, vol après F sur un grand objet).
- Commit : `feat(editor): let the fly speed of the viewport follow the camera distance`

## Phase 2 — Grille

### ✅ T2.1 — Grille adaptative

- Objectif : P3 et P4.
- Fichiers : `CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`RenderEditorGrid` passe la distance et le pivot), tests.
- Étapes : fonctions pures `ComputeSpacing(distance)`, `ComputeOrigin(pivot, spacing, upAxis)` et `ComputeGridPlacement(...)` de P7 ; `RenderEditorGrid` passe l'état Play, le mode de face 2D, la distance et le pivot ; `DrawForView` dessine les lignes existantes avec la matrice monde de P4 ; grille 2D inchangée.
- Validation : tests (pas : 1 à 10, 1 à 99, 10 à 100, 100 à 3000, plancher 1 sous 1 ; origine arrondie au multiple de 10 × pas sur le bon plan pour Y et Z ; à distance 10 et pivot à l'origine, matrice identité ; `ComputeGridPlacement` : Play → pas 1 à l'origine quel que soit l'état du contrôleur ; face 2D (distance 800, pivot (300, 200, 0)) → pas 1 à l'origine ; aperçu d'entité cadré sur des bornes de diagonale 400 centrées en (1000, 0, 1000), Y haut → distance 600, pas 10, origine (1000, 0, 1000) ; vue principale en Z haut à distance 3000, pivot (3700, 28000, 300) → pas 100, origine (4000, 28000, 0)) ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : `GridComponent` reçoit les fonctions pures `ComputeSpacing(distance)` (boucle sur des puissances de 10 exactes, sans logarithme, donc sans arrondi au bord d'une décade ; 1 jusqu à 100, 10 jusqu à 1000, etc. ; plancher 1 ; distance NaN, nulle ou négative : 1 ; infinie : borne à 1e9), `ComputeOrigin(pivot, spacing, upAxis)` (projection sur le plan horizontal, `MidpointRounding.AwayFromZero`, multiple de 10 x pas) et `ComputeGridPlacement(...)` (Play, face 2D ou vue 2D : pas 1 à l'origine). Nouveau type `GridPlacement` (pas, origine, `ToWorldMatrix()` = échelle x translation, sans allocation par image) ; `DrawForView` a une surcharge qui prend le placement, l'ancienne reste (placement par défaut) ; `DrawLines` envoie `World x View x Projection` (identité pour la grille 2D, inchangée). `WorldViewportPanel.RenderEditorGrid` passe l'état Play, `UseFront2dCamera`, `UsesCamera2d`, la distance, le pivot (`Target`) et l'axe haut du contrôleur. Nouveau fichier `CasaEngine.Tests/Editor/GridPlacementTests.cs` (31 cas : pas aux bords de décade, origine Y et Z, arrondi à mi-chemin, identité à distance 10, Play, face 2D, vue 2D, aperçu d'entité (distance 600, pas 10, origine (1000, 0, 1000)), vue principale Z haut (distance 3000, pivot (3700, 28000, 300) -> pas 100, origine (4000, 28000, 0)), matrice monde). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` : 9485 verts (9454 + 31). Pas de sample lancé (non exigé par la tâche ; validation globale en clôture). Reste le regard de l'auteur dans l'éditeur (grille qui change de pas en s'éloignant et suit la caméra).
- Commit : `feat(editor): scale and follow the viewport grid with the camera`

### ✅ T2.2 — Bouton « Grid »

- Objectif : P5.
- Fichiers : `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `EditorPreferences.cs`, `EditorPreferencesSerializer.cs`, tests.
- Étapes : préférence `viewport.show_grid` ; bouton à bascule dans `BuildGizmoToolbar` ; `RenderEditorGrid` consulte `ShouldDrawGrid(ShowGizmoToolbar, showGrid)` (P7) et ne dessine rien quand elle est fausse (3D et 2D).
- Validation : tests (préférence : défaut vrai, fichier sans la clé, aller-retour ; `ShouldDrawGrid` : vraie pour une vue sans barre (aperçu) même avec `show_grid` faux, fausse seulement pour la vue principale avec `show_grid` faux) ; build ; tests complets. 🧪 pour le regard.
- Note de validation (2026-12-01) : `ViewportPreferences.ShowGrid` (vrai par défaut), écrite et lue sous `viewport.show_grid` (clé absente : vrai sans avertissement ; valeur non booléenne : vrai avec un avertissement ; survit à `Clamp`). Nouvelle fonction pure `GridViewRules.ShouldDrawGrid(showGizmoToolbar, showGrid)` = `!showGizmoToolbar || showGrid` (`Runtime/GridViewRules.cs`). `WorldViewportPanel` : champ `_showGrid` suivi par `ApplyPreferences`, bouton à bascule « Grid » (icône `EditorIcons.Grid3x3`, infobulle « Grid ») ajouté à `BuildGizmoToolbar` après le bouton des entités cachées, écrit la préférence par le magasin comme `SetShowHiddenEntities` ; `RenderEditorGrid` ne dessine rien (3D et 2D) quand `ShouldDrawGrid(ShowGizmoToolbar, _showGrid)` est faux, donc un aperçu sans barre dessine toujours sa grille. Nouveau fichier `CasaEngine.Tests/Editor/GridVisibilityTests.cs` (8 cas : les quatre combinaisons de la règle, défaut, aller-retour, clé absente et valeur mal typée, `Clamp`). Builds des deux solutions : 0 erreur, aucun avertissement sur les fichiers touchés (Editor reconstruite avec `--no-incremental`) ; `dotnet test` : 9493 verts (9485 + 8). Pas de sample lancé (non exigé par la tâche). Reste le regard de l auteur dans l éditeur (bouton Grid, grille masquée puis revenue au redémarrage).
- Commit : `feat(editor): show or hide the viewport grid from the toolbar`

## Phase 3 — Clôture

### ✅ T3.1 — ADR, documentation, vérification

- Objectif : P6, docs, vérification indépendante.
- Fichiers : `docs/decisions/0275-…md`, index, `docs/editor/viewport-camera-controls.md`, `docs/editor/editor-preferences.md`, ce plan, `ai-agent/README.md`.
- Étapes : ADR-0275 `Proposed` ; docs (vol lié à la distance, grille, bouton, préférences) ; contrôle de nommage par commit ; vérificateur neuf sur la branche.
- Validation : validation globale ; verdict du vérificateur.
- Note de validation (2026-12-01) : ADR-0275 `Proposed` écrit d'après `docs/decisions/template.md` et ajouté à l'index ; docs mises à jour : `viewport-camera-controls.md` (vol lié à la distance, grille, bouton), `editor-preferences.md` (clés `camera_3d.fly_speed_follows_distance` et `viewport.show_grid`, exemple Json), et une phrase de `world-viewport-hidden-entities-and-up-axis.md` qui disait la grille fixée à Z = 0 (renvoi vers la nouvelle section). Contrôle de nommage fait commit par commit sur les lignes ajoutées depuis `f637a6f0` (5 commits) et sur l'arbre de travail, avec un motif large non recopié : aucun nom de jeu tiers ni de projet client (seuls deux mots génériques, dans la règle de nommage du plan et dans une phrase de l'ADR, sont ressortis). Builds des deux solutions : 0 erreur (aucun code touché dans cette tâche, donc aucun avertissement nouveau) ; `dotnet test` : 9493 verts, 0 échec. Vérification indépendante : CONFIRMED le 2026-12-01 (vérificateur neuf sur la branche entière : builds 0 erreur, 9493 tests verts, calculs de P3, P4 et P7 refaits, samples code 0, nommage propre, aucun finding P0 à P2). Reste le regard de l'auteur dans l'éditeur.
- Commit : `docs(adr): record the fly speed and the grid at the scale of the camera`

---

> Regard de l'auteur (2026-12-01) : « le vol et la grille fonctionnent » ; T1.2, T2.1, T2.2 et T3.1 passent en ✅. Plan terminé ; ni poussé ni fusionné.

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | ✅ Tranché (approuvé par l'auteur le 2026-12-01, « Oui, lance en AUTO ») : base `chantier/editor-hidden-entities-up-axis` (`f637a6f0`), dont la grille Z-haut et la barre de la vue sont la base de T2.1 et T2.2. | T0.1 |
| O2 | ✅ Tranché (approuvé par l'auteur le 2026-12-01, « Oui, lance en AUTO ») : P1 à P7 validés avec le plan. | toutes |

## Hors périmètre

- Une échelle du monde (unités par mètre) déclarée par le monde ou le projet.
- L'accélération du vol quand on garde la touche, et un multiplicateur de vitesse dans la barre.
- Les plans de coupe et la grille 2D (pas en pixels).
- Un bouton « Grid » dans les aperçus d'asset : ils dessinent toujours leur grille (P7).

> Relecture (2026-12-01) : première passe REVISE sur la portée par vue (les aperçus sont aussi des `WorldViewportPanel`) : corrigé par P7. Deuxième passe REVISE (état d'ouverture réel des aperçus, grille en Play) : corrigé par la règle de `ComputeGridPlacement` dans P7 et ses cas dans T2.1. Passe de clôture : READY. Faits, formule de P3, matrice de P4 et porte de P2 confirmés par la même passe.
