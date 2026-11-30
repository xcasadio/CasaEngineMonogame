# Restructuration des documents : couverture des décisions, lot 04

Rapport de T3.1 ([docs-restructure-tasks.md](../tasks/docs-restructure-tasks.md)), référence `8db18fc9`.

| Plan | Tableau D | Décisions D dans le plan | Lignes D relevées | Décisions en route | Sans ADR |
|---|---|---|---|---|---|
| `demos-onboarding-tasks.md` | oui | 11 | 11 | 32 | 31 |
| `drag-n-drop-tasks.md` | non | 0 | 0 | 12 | 12 |
| `editor-contextual-panels-tasks.md` | non | 0 | 0 | 10 | 10 |
| `editor-contextual-tool-panels-tasks.md` | non | 0 | 0 | 8 | 8 |
| `editor-infinite-view-distance-tasks.md` | oui | 4 | 4 | 17 | 8 |
| `editor-material-tasks.md` | non | 0 | 0 | 9 | 9 |
| `editor-mouse-preferences-tasks.md` | oui | 5 | 5 | 17 | 7 |
| `editor-remote-control-2-tasks.md` | oui | 3 | 3 | 28 | 17 |
| `editor-remote-control-tasks.md` | oui | 4 | 4 | 25 | 16 |
| `editor-workspace-layout-tasks.md` | non | 0 | 0 | 8 | 8 |

Pour les plans sans tableau `D`, les décisions relevées par lecture (`E1`, `E2`…) sont comptées dans « Décisions en route ».

## `demos-onboarding-tasks.md`

- Tableau de décisions `D<n>` : oui (11 lignes). Les arbitrages de l'agent `P1` à `P7` (validés à l'approbation du plan) et les points ouverts `O2` à `O4` forment d'autres tableaux, relevés sous « en route ».
- Plan : chantier « démos lisibles par un nouvel utilisateur » sur `CasaEngine.Demos`, branche `chantier/demos-onboarding` créée depuis `chantier/unreal-viewport-camera` (D10), mode AUTO, approuvé le 2026-11-14. Toutes les tâches T0.1 à T6.2 sont ✅ ; terminé le 2026-11-14, recette de l'auteur acceptée (« recette OK, pousse la branche »).
- Contraintes écrites dans les règles d'exécution : ce chantier ne modifie que `CasaEngine.Demos`, `CasaEngine.Tests`, `docs/` et `README.md` (toute modification de `CasaEngine/` passe par ⚠️ Blocked) ; pas d'allocation, de LINQ ni de closure dans les chemins chauds des démos ; état GPU restauré ; le runtime ne dépend pas de l'éditeur ; aucun push, aucune fusion dans `main` sans demande ; fichiers modifiés de l'auteur jamais indexés.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Périmètre : les quatre lots sont dans le plan (aide et fiches, parcours débutant, monde de l'éditeur, interactivité et manques). | SANS ADR (conduite de chantier) |
| D2 | L'ordre d'enregistrement des démos peut changer : les index de `CASAENGINE_START_DEMO` changent, les titres restent stables ; la doc passe un titre. | ADR-0090 |
| D3 | Aide en démo : un panneau MGUI commun, affiché au lancement (titre, contrôles, à observer), repliable par une touche, caché pendant les captures et sondes. | ADR-0090 |
| D4 | Flux éditeur vers jeu : un `.world` dans `CasaEngine.Demos/Content/`, chargé par une démo du menu ; la fiche dit comment l'ouvrir dans l'éditeur. | SANS ADR (architecture/format/API/backend) |
| D5 | Le contrat `Demo` s'enrichit de façon additive (membres virtuels à valeur par défaut) ; aucune démo existante ne casse (AGENTS.md §9.8). | ADR-0090 |
| D6 | Le plan n'attend pas la fusion du chantier caméra ; les contrôles de la caméra par défaut et les touches réservées sont lus sur la branche `chantier/unreal-viewport-camera`. | SANS ADR (conduite de chantier) |
| D7 | Le `.world` de la démo éditeur est créé par l'agent, par l'automatisation de l'éditeur (remplacé par D11). | SANS ADR (conduite de chantier) |
| D8 | En fin de chantier toutes les démos lisent leurs entrées par la configuration d'entrées du moteur (touche et bouton de manette par action) ; panneau d'aide et fiche affichent les deux ; bouton `Start` pour le panneau. | ADR-0090 |
| D9 | La démo de sauvegarde écrit son fichier dans le dossier de l'exécutable (`AppContext.BaseDirectory`), pas dans le dossier par utilisateur ni le répertoire courant. | ADR-0090 |
| D10 | La branche `chantier/demos-onboarding` part de `chantier/unreal-viewport-camera`, pas de `main` (exception à AGENTS.md §4 décidée par l'auteur le 2026-11-14) ; fusion dans `main` seulement après le chantier caméra. | SANS ADR (conduite de chantier) |
| D11 | Le monde de la démo éditeur est une copie de `Projects/SampleProject/DefaultWorld.world` et de ses assets dans `CasaEngine.Demos/Content/` (remplace D7) ; donner plus tard à l'éditeur le moyen de créer ce monde, dans un chantier à part. | SANS ADR (conduite de chantier) |
| P1 | Touche du panneau d'aide : `F1` au clavier, `Start` à la manette (aucune démo ne lit F1 ni Start, vérifié en T1.3). | ADR-0090 |
| P2 | Thème « Getting started » en tête avec trois démos neuves : « Hello world », « Moving an entity », « Loading a model ». | ADR-0090 (le thème) ; titres des trois démos non cités par l'ADR |
| P3 | Thème « Engine validation » en dernier : Frozen frame, Static shadow validation, ViewManager v2 Sandbox ; Split-screen reste dans « Scene and views », description réécrite. | ADR-0090 |
| P4 | Nouvelles démos de la phase 5 : input et possession, coroutines, sauvegarde de partie (D9), couches 2D ; effect quads et bitmap fonts hors plan. | SANS ADR (conduite de chantier) |
| P5 | Scene management : corriger la description, le code reste tel quel. | SANS ADR (conduite de chantier) |
| P6 | Textes des fiches et du panneau en anglais ; les `.md` à côté des démos passent en anglais dans `docs/engine/`. | SANS ADR (conduite de chantier) |
| P7 | Allègement des grosses démos (T4.4) : extraction du HUD et de la validation dans des fichiers voisins, sans changement de comportement ; Audio, AnimationBlend, Material seulement. | SANS ADR (conduite de chantier) |
| O2 | `SkinnedMeshDemo` active `Shadows.Enabled` (réglages de `StaticShadowValidationDemo`, `MaxDistance` 64), un sol par colonne, personnage du fond dans l'ombre de celui de devant, colonnes écartées de 12 unités (réponse de l'auteur « oui activer les ombres »). | SANS ADR (conduite de chantier) |
| O3 | `SaveGameService(string folderPath)` rendu public (changement additif de l'API du moteur, seule modification de `CasaEngine/`), noté dans ADR-0044 D4 et `docs/engine/save-games.md` (réponse « Oui, rends-le public »). | ADR-0044 |
| O4 | Toutes les démos passent par la configuration d'entrées ; dans Audio, Animation blend, Animation IK seules les actions principales ont un bouton (option a, « Oui, option (a) »). | ADR-0090 (amendement du 2026-11-14) |
| E1 | API introduites en T1.1 et T1.2 : `Demo.Controls`, `Demo.Highlights`, `Demo.DocumentationPath` (valeurs par défaut vides), type `DemoControl` (clavier, effet, manette), `DemoSheetText`, `lblControls`, `lblHighlights`, `lblDocumentation` dans `main-menu.xaml`. | SANS ADR (architecture/format/API/backend) pour les noms exacts |
| E2 | Écart T1.3 : `demo-hint.xaml` est gardé comme ligne de rappel (« F1 / Start: help, Esc / Select: back to the menu », 440 px) au lieu d'être remplacé ; panneau `demo-help.xaml` / `DemoHelpOverlay` en bas à droite ; variable `CASAENGINE_DEMO_SHOW_HELP` garde le panneau dans une capture. | SANS ADR (architecture/format/API/backend) |
| E3 | T1.5 : les quatre `.md` posés à côté des démos sont remplacés par `docs/engine/demos-check-notes.md` ; le README racine nomme `CasaEngine.Demos` et pointe vers `docs/engine/`. | SANS ADR (conduite de chantier) |
| E4 | T2.1 : « PSX sprite semi-transparency » (`docs/engine/sprite-psx-semi-transparency.md:92`) ne correspond à aucune démo, déjà avant le chantier : non corrigé en T2.1, traité dans les suites du 2026-11-14 (voir E22). | SANS ADR (conduite de chantier) |
| E5 | T2.2 : la démo « Hello world » règle l'ambiante du material et celle du monde (le terme ambiant est le produit des deux, `Lighting.fxh:53-55`) et le commente ; la lumière vient du côté de la caméra. | SANS ADR (conduite de chantier) |
| E6 | T2.4 : `Content/` n'a pas de modèle statique en fichier ; « Loading a model » charge `SkinnedMesh/kid_idle.model` (modèle animé) par `AssetContentManager.LoadFromFile`. | SANS ADR (conduite de chantier) |
| E7 | T3.1 : point d'extension additif `Demo.CreateWorld` (défaut `new World()`), dans `CasaEngine.Demos` seulement ; la démo garde `CreateCamera` car `DemoCycleAutomation.OnWorldLoaded` contrôle la caméra dans une vue ; l'automatisation de l'éditeur ne crée ni monde ni entité ni composant. | SANS ADR (architecture/format/API/backend) |
| E8 | T3.2 : `Content/EditorWorld/` (monde copié et sept assets, huit entrées dans `Content/AssetInfos.json`) ; la démo recadre la caméra du monde (sous le sol) et lui donne `ScriptArcBallCamera` ; doc dans une section de `docs/engine/demos-main-menu.md`, pas de page `docs/editor/` séparée. | SANS ADR (conduite de chantier) |
| E9 | T4.1 : requête physique par `IPhysicsWorld.ShapeSweep` (`WorldRayCast` ne rend pas le corps touché) ; douze balles réutilisées, forme de requête créée une fois. | SANS ADR (conduite de chantier) |
| E10 | T4.2 : zone déclencheur par `CollisionComponent` cinétique au profil `CollisionProfileNames.Trigger`, lue par `Collisions.Count` ; huit balles réutilisées. | SANS ADR (conduite de chantier) |
| E11 | T4.4 : classes rendues `partial` (`AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`, `AnimationBlendDemo.Hud.cs`, `MaterialDemo.Procedural.cs`) ; écart à P7 : `MaterialDemo` n'a ni HUD ni validation, ce sont ses constructeurs de maillages et textures procéduraux qui partent ; un seul commit. | SANS ADR (conduite de chantier) |
| E12 | T5.1 : `PlayerInputDemo` crée à la main un `PlayerController` avec son `PlayerInput` (setter `PlayerController.Input` `internal`, façade gardée dans un champ) ; rien ne retient un pion au bord du sol. | SANS ADR (conduite de chantier) |
| E13 | T5.3 : une seule démo `Layers2dDemo` (scrolling layers et cellular layers) ; textures dessinées dans le code et enregistrées par `AssetContentManager.Register` (`Content/PsxBackdropLayers` non utilisé) ; la démo fournit `CellularLayerComponent.RandomSource` à graine fixe et remet l'ancien dans `Clean`. | SANS ADR (conduite de chantier) |
| E14 | T5.4 : `SaveGameDemo` (F5 sauve en JSON, F9 charge, Suppr efface) écrit `<dossier de l'exe>/SaveGames/demo.sav`, charge une sauvegarde laissée au démarrage, refuse une position hors du sol. | ADR-0090 (D9) |
| E15 | T6.1, chemin retenu : asset `Content/demos-input.buttonsMapping` (94 actions `Groupe.Nom`, enregistré dans `AssetInfos.json`), chargé par `AssetContentManager.LoadCopy<ButtonsMapping>`, `InputMapping` ajoutés à `game.InputComponent.InputMappingManager` ; API `DemoInput` (`Load`, `IsDown`, `WasPressed`, `Describe`, `IsBoundDown`), `DemoControl.ForActions`, `DemoBindingText` ; `DemoKeyboard.cs` supprimé. Limites : une action = une touche et une alternative, pas de combinaison ; un nom inconnu lève une exception. | ADR-0090 (le fichier de configuration) ; SANS ADR (architecture/format/API/backend) pour les noms exacts |
| E16 | T6.1, répartition : toutes les actions ont un bouton sauf 16 actions sur 26 d'`AudioDemo`, W A S D / pavé numérique / E / R / Q d'`AnimationBlendDemo`, monter et descendre la cible d'`AnimationIkDemo` ; Shift + Tab d'`AnimationBlendDemo` au clavier, LB à la manette (`Blend.PreviousPage`) ; `PlayerInputDemo` : stick gauche remplacé par la croix. | ADR-0090 (amendement O4) |
| E17 | T6.2 : `CASAENGINE_CAPTURE_SCREENSHOT_PATH` écrit un JPEG quand le chemin finit par `.jpg` ou `.jpeg` (`Texture2D.SaveAsJpeg`), un PNG sinon ; capture du menu `github/demos_main_menu.jpg`. | SANS ADR (architecture/format/API/backend) |
| E18 | Suite du 2026-11-14, A1 corrigée : `DemoInputConfigurationTests` contrôle aussi un nom d'action écrit hors d'un appel dès que son groupe est un groupe de la configuration. | SANS ADR (conduite de chantier) |
| E19 | Suite, A2 corrigée : `PlayerInputDemo` ouvre la porte par périphérique ; clavier fermé, seul le bouton de manette est lu par `DemoInput.IsButtonDown` (nouveau). | SANS ADR (architecture/format/API/backend) |
| E20 | Suite, A3 laissée sur décision de l'auteur : une action de démo est vue une image plus tard (`DemosGame.Update` appelle la démo avant `base.Update`). | SANS ADR (conduite de chantier) |
| E21 | Suite, « Frozen frame » : `Demo.ReadsItsOwnImage` (additif), surchargé par `FrozenFrameDemo` (aucun rappel ni panneau) ; `CaptureCount` compté depuis la valeur lue dans `Initialize`. | SANS ADR (architecture/format/API/backend) |
| E22 | Suite : `docs/engine/sprite-psx-semi-transparency.md` dit que les trois démos citées et `PSX free quads` ont été supprimées (`07e354d0`) et cite les tests restants ; ADR 0051, 0053 et 0068 non modifiés. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- A3 (P4, passe `verifier`) : laissée sur décision de l'auteur, une action de démo est vue une image plus tard qu'avant.
- A2 corrigée mais non vérifiée par un appui réel (suites du 2026-11-14).
- T6.1 : pendant le menu pause modal de `UIOverlayDemo`, la touche D de la démo ne répond plus (le moteur ne livre plus le clavier aux mappings quand un écran modal est ouvert) ; non corrigé.
- T6.1 : hors configuration, notés dans la doc : caméra par défaut (`ScriptArcBallCamera`, souris et W A S D, pas de manette), navigation de l'arbre du menu (MGUI), noms de touches écrits à la main dans le texte d'`AudioDemo` et d'`AnimationBlendDemo`.
- T3.2 : ouvrir `Content/DemosGame.json` dans l'éditeur, modifier le monde, relancer la démo : non vérifié par l'agent (clos ensuite par la recette de l'auteur).
- D11 : donner plus tard à l'éditeur le moyen de créer ce monde (commandes d'automatisation), dans un chantier à part.
- Plusieurs tâches (T2.3, T4.1, T4.2, T5.1 à T5.4, T6.1) notent que les touches et boutons n'ont pas été pressés par l'agent ; recette de l'auteur acceptée le 2026-11-14.
- Hors périmètre écrit dans le plan : toute modification de `CasaEngine/` (hors O3), de l'éditeur, de MGUI ou des formats d'assets ; vignettes ou vidéos par démo ; démos d'effect quads et de bitmap fonts, fonctionnalités absentes du moteur (post-process, terrain, réseau) ; traduction des démos ou du menu ; projets de `Projects/` et Launcher.
- Rapport de tri : fusionnée dans `main` (local) le 2026-11-14 après fusion de `main` dans la branche (5167 tests, cycle PASS) ; push à faire par l'auteur.

## `drag-n-drop-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`). Les décisions sont relevées par lecture (objectifs, non-objectifs, tâches, architecture cible), références `E1` à `E12`.
- Plan : refactor du drag and drop d'assets vers une entité dans l'éditeur WPF (`CasaEngine.EditorUI`). Onze tâches, toutes cochées `[x]` (le plan n'utilise pas les icônes de statut). Dates, branche, fusion, approbation et rapport de tri : non précisés dans le plan ; aucune section dans `docs/audits/docs-restructure-plan-triage.md`, aucun ADR ne le cite (`rg` dans `docs/decisions`). Source externe au plan : l'historique git du dépôt montre des commits `feat(dnd): Task N` du 2026-02-26 (`git log -S"AssetDropHandlerRegistry"`).
- Contraintes écrites : chaque tâche compile en Debug et DebugEditor, ne casse pas le drag and drop existant et reste testable à la main ; la logique métier de création d'entité ne vit plus dans un contrôle UI WPF.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Architecture Strategy / Registry pour le drag and drop d'assets, pour respecter Open/Closed : un handler par type d'asset, utilisable depuis n'importe quel contrôle (world editor, futur éditeur de prefabs, de tilemap, de screens). | SANS ADR (architecture/format/API/backend) |
| E2 | Contrat `IAssetDropHandler` (`CasaEngine.EditorUI/DragAndDrop/IAssetDropHandler.cs`) : `IReadOnlyList<string> SupportedExtensions`, `bool CanHandle(AssetInfo)`, `Entity CreateEntity(AssetInfo, CasaEngineGame)`. | SANS ADR (architecture/format/API/backend) |
| E3 | `AssetDropHandlerRegistry` : `Register`, `FindHandler(AssetInfo)` (extension puis `CanHandle`, premier match), `CanHandle` ; accès par propriété statique `AssetDropHandlerRegistry.Instance` « pour commencer » (pas d'injection via `EngineHost`). | SANS ADR (architecture/format/API/backend) |
| E4 | `CreateEntity` ne l'ajoute pas au monde : le contrôle appelant décide. | SANS ADR (architecture/format/API/backend) |
| E5 | Handlers : `EntityAssetDropHandler` (`.entity`, via `EntityReference.CreateFromAssetInfo`), `StaticModelAssetDropHandler` (`.staticModel`, `StaticModelComponent` avec `StaticModelAssetId`, entité nommée d'après le fichier), `SpriteAssetDropHandler` (`.sprite`, `StaticSpriteComponent`), `Animation2dAssetDropHandler` (`.anim2d`, `AnimatedSpriteComponent`). | SANS ADR (architecture/format/API/backend) |
| E6 | Feedback `DragOver` dans `GameEditorWorldControl` : `DragDropEffects.Copy` si `AssetDropHandlerRegistry.Instance.CanHandle`, sinon `None`, `e.Handled = true` ; `AllowDrop="True"` dans le XAML. | SANS ADR (architecture/format/API/backend) |
| E7 | Helper statique `AssetDropHelper` : `ExtractAssetInfo(DragEventArgs)`, `HandleDragOver(DragEventArgs)`, `HandleDrop(DragEventArgs, CasaEngineGame)`. | SANS ADR (architecture/format/API/backend) |
| E8 | Chemin toolbox : le JSON `DragAndDropInfo` reste inchangé jusqu'à la tâche 10, puis passe par `IToolboxDropHandler` (`SupportedType`, `CanHandle(DragAndDropInfo)`, `CreateEntity(DragAndDropInfo)`), `ToolboxDropHandlerRegistry`, `EmptyEntityToolboxHandler` (type `Entity`) et `PlayerStartToolboxHandler` (type `PlayerStart`) ; `OnDrop()` devient un pur dispatcher. Les trois fichiers `DragAndDropInfo*` restent inchangés. | SANS ADR (architecture/format/API/backend) |
| E9 | Initialisation centralisée : `DragAndDropConfiguration.RegisterAllHandlers()` appelée au démarrage de l'éditeur (`App.xaml.cs` ou `EngineHost`, non tranché dans le plan). | SANS ADR (architecture/format/API/backend) |
| E10 | Non-objectifs : pas de refonte du ContentBrowser (la source du drag reste inchangée), pas d'undo/redo dans ce ticket, pas de preview 3D pendant le drag. | SANS ADR (conduite de chantier) |
| E11 | Règle de livraison : chaque tâche compile en Debug et DebugEditor, conserve le comportement existant, est testable à la main. | SANS ADR (conduite de chantier) |
| E12 | Ordre d'exécution recommandé : tâches 1-2, 3-4, 5, 6, 7, 8-9, 10, 11. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Types d'assets non gérés au drop par ce plan : `.material`, `.model`, `.texture`, `.skeletonAnim`, `.tileMap`, `.screen` (listés dans l'état actuel, aucune tâche ne les traite).
- Undo/redo du drop : « sera ajouté ensuite » (non-objectif).
- Preview 3D pendant le drag (ghost entity) : non-objectif.
- Aucun point ouvert ni tâche non cochée dans le plan.

## `editor-contextual-panels-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`). Décisions relevées par lecture (contexte, architecture cible, tâches, règles), références `E1` à `E10`.
- Plan : remplacement du layout spécial par type d'éditeur par un shell docking unique et des panels contextuels. Phases 1 à 5 et toutes les tâches 1.1 à 5.3 ✅. Dates, branche, fusion, approbation : non précisés dans le plan ; aucune section dans `docs/audits/docs-restructure-plan-triage.md`, aucun ADR ne le cite (`rg` dans `docs/decisions`). Documentation produite : `docs/editor/editor-workspace-layouts.md` (existe, citée par la recherche de `EditorContextService`).
- Contraintes écrites dans les règles obligatoires : pas de refactor non relié au sujet, build toujours compilable, validation ciblée avant de clore une tâche, ancienne architecture obsolète supprimée ou neutralisée clairement ; plan en français, code en anglais.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Un shell docking unique et persistant ; le layout du `MGDockHost` ne dépend plus du type d'éditeur actif : gauche `Hierarchy` et `Toolbox`, centre documents, droite `Inspector`, bas `Content Browser` et `Output`. Motif : le modèle précédent rendait le shell instable et `Game1` mélangeait layout, sélection et contexte métier. | SANS ADR (architecture/format/API/backend) |
| E2 | Contexte global `EditorContextService` (document actif, type, sélection active, compteur), avec les types `EditorDocumentKind`, `EditorSelectionKind`, `EditorDocumentContext`, `EditorSelectionState` ; chaque éditeur garde sa logique locale et publie son état. | SANS ADR (architecture/format/API/backend) |
| E3 | Panels sémantiques `Hierarchy`, `Inspector`, `Toolbox` comme hosts contextuels : un rôle de panel, une définition contextuelle de panel, un host `ContextualDockPanelHost` qui choisit la vue selon le type du document actif. | SANS ADR (architecture/format/API/backend) |
| E4 | `EditorShellLayoutBuilder` : un layout par défaut stable, `World Viewport` document par défaut ; suppression d'`EditorWorkspaceManager`, des layouts par workspace et de la persistance multi-layouts (un seul layout shell). | SANS ADR (architecture/format/API/backend) |
| E5 | Vues branchées : `Hierarchy` = `EntitiesPanel` (world), `UIScreenHierarchyPanel` (screen), vue material minimale ; `Inspector` = `EntityDetailsPanel`, `UIScreenInspectorPanel`, `MaterialInspectorView` ; `Toolbox` = `UIScreenToolboxPanel` (screen) et empty state pour les autres documents. | SANS ADR (architecture/format/API/backend) |
| E6 | Sélection globale : projection d'`EditorSelection`, d'`UIScreenSelectionService` et de l'asset material actif dans `EditorContextService` ; multi-sélection exposée par un simple compteur dans `EditorSelectionState`, affiché dans la synthèse du panel world hierarchy, sans UI de multi-sélection complexe. | SANS ADR (architecture/format/API/backend) |
| E7 | Ids de panels sémantiques : `Entities` devient `Hierarchy`, `Details` devient `Inspector` ; documents dynamiques gardés pour screen et material. | SANS ADR (architecture/format/API/backend) |
| E8 | Ajouter un nouvel éditeur = déclarer un type de document, publier son contexte actif, enregistrer ses vues pour `Hierarchy`, `Inspector` et/ou `Toolbox`. | SANS ADR (architecture/format/API/backend) |
| E9 | Règles d'exécution : français pour le document, anglais pour le code ; pas de refactor non relié ; build compilable ; validation ciblée avant clôture d'une tâche. | SANS ADR (conduite de chantier) |
| E10 | Validation : `dotnet build .\CasaEngine.Editor\CasaEngine.Editor.csproj -c Debug --no-restore` réussi ; avertissements historiques `CS8632` du projet hors périmètre. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Aucune tâche non ✅ ni point ouvert.
- Avertissements historiques `CS8632` du projet : hors périmètre, conservés (note de validation).

## `editor-contextual-tool-panels-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`). Le plan a une liste « Décisions validées (utilisateur) » numérotée 1 à 4 et des notes d'implémentation, relevées sous `E1` à `E8`.
- Plan : panneaux spécialisés par type d'asset dans l'éditeur (suite d'`editor-contextual-panels-tasks.md`, qui l'introduit comme « déjà géré par `ContextualDockPanelHost` »). Tâches T1 à T6 toutes ✅. Dates, branche, fusion, approbation : non précisés dans le plan ; aucune section dans `docs/audits/docs-restructure-plan-triage.md`, aucun ADR ne le cite (`rg` dans `docs/decisions`).
- Contraintes écrites : « Aucune régression API publique ; aucun changement de format de sérialisation ».

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | (Décision validée 1) Un panneau spécialisé non pertinent est retiré du dock et réajouté quand il redevient pertinent. | SANS ADR (architecture/format/API/backend) |
| E2 | (Décision validée 2) Mécanisme générique réutilisable : registre `EditorDocumentKind` vers panneaux, `ContextualToolPanelRegistry` (mapping vers ids de panneaux, données et policy réutilisables, sans dépendance UI). | SANS ADR (architecture/format/API/backend) |
| E3 | (Décision validée 3) À l'ouverture, le panneau apparaît sans voler le focus : on capture `group.ActivePanelId`, `AddPanel(node, -1)`, on restaure l'onglet actif, puis `RebuildVisualTree()`. | SANS ADR (architecture/format/API/backend) |
| E4 | (Décision validée 4) Seul « Animation2D Timeline » est concerné aujourd'hui (`Animation2d` vers `Animation2dTimeline`). | SANS ADR (conduite de chantier) |
| E5 | Intégration dans `GameEditor` : `SyncContextualToolPanels()` et helpers `EnsureContextualToolPanelPresent/Absent(panelId)` généralisent `EnsureAnimation2dTimelineDockPanel()` ; pour chaque panneau géré, présent si pertinent pour `ActiveDocument.Kind`, sinon absent. | SANS ADR (architecture/format/API/backend) |
| E6 | Câblage : `SyncContextualToolPanels()` remplace les appels de load et reset ; abonnement à `EditorContextService.ActiveDocumentChanged` pour resynchroniser à chaque changement d'asset. Suppression : `LayoutModel.FindPanelById`, `DockOperation.RemovePanel`, `RebuildVisualTree()` (les panneaux d'un layout chargé ne sont pas dans `MGDockHost._panelRegistry`). | SANS ADR (architecture/format/API/backend) |
| E7 | Données obsolètes et ré-entrance : détacher la vue spécialisée (`_animation2dTimelinePanel.SetInspectorPanel(null)`) quand le panneau est retiré ; garde de ré-entrance sur la synchro. | SANS ADR (architecture/format/API/backend) |
| E8 | Aucune régression d'API publique et aucun changement de format de sérialisation. | SANS ADR (architecture/format/API/backend) |

### Restes à faire et points ouverts

- Aucun. T6 (compiler la solution éditeur, vérifier l'ouverture Animation2D, Material, World) est ✅ sans note de résultat dans le plan.

## `editor-infinite-view-distance-tasks.md`

- Tableau de décisions `D<n>` : oui (4 lignes). Les arbitrages de l'agent `P1` à `P7` (validés par l'approbation du plan) forment un second tableau, relevé sous « en route » avec les notes de tâches (`E1` à `E10`).
- Plan : distance d'affichage infinie des caméras de l'éditeur, demande de l'auteur du 2026-10-09, branche `chantier/rgce-editor-project` (P4). Relectures : REVISE, REVISE, READY, puis révision demandée par l'auteur (D4) et REVISE corrigé (plage de tuiles d'une tilemap). T1.1, T1.2, T1.3 ✅. Vérification indépendante à deux angles : CONFIRMED. Rapport de tri : non fusionnée.
- Contraintes écrites : rien ne change pour le jeu (en mode Play et au runtime les caméras gardent leur plan lointain, aucun format d'asset ne change) ; aucune nouvelle propriété de caméra dans le moteur ; la fabrique est le seul endroit qui crée et règle les caméras de l'éditeur ; ni allocation ni coût ajoutés au rendu ; ni push ni fusion.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | En mode édition, la caméra de la vue du monde a une distance d'affichage infinie ; en mode Play, les caméras du jeu gardent leur plan lointain. | ADR-0121 |
| D2 | La distance maximale de la caméra d'édition à sa cible passe de 1 000 à 100 000 (molette et cadrage par double-clic). | ADR-0121 |
| D3 | Les caméras des aperçus d'assets ont aussi une distance d'affichage infinie. | ADR-0121 |
| D4 | Pas de nouvelle propriété de caméra dans le moteur : une fabrique de l'éditeur crée et règle les caméras de l'éditeur avec `FarPlane = +∞`. | ADR-0121 |
| P1 | Lointain infini par l'API existante : `FarPlane = float.PositiveInfinity`, `ViewDistance` vaut `+∞` ; les caméras de l'éditeur n'étant jamais enregistrées, aucun fichier n'en contient. | ADR-0121 |
| P2 | Culling : par les plans, le frustum reste construit depuis `RenderFrame.ViewProjection` (un test le fixe) ; par les coins, `TryGetFrustumSlabBounds` renvoie faux dès qu'un coin n'est pas fini et l'appelant garde toute la plage de tuiles ; conséquence : les tuiles d'une tilemap alignée ne sont plus cullées une à une avec une caméra de l'éditeur à lointain infini, le culling de l'entité reste actif. | ADR-0121 |
| P3 | `EditorCameraFactory` (`CasaEngine.Editor/Runtime/EditorCameraFactory.cs`, interne) : `ApplySettings(Camera3dComponent)`, `CreateCameraEntity(string, Camera3dComponent, World)`, `InitializeWithWorld(Entity, Camera3dComponent, World)` ; utilisateurs : vue du monde (création et changement de monde) et cinq aperçus ; vignettes, caméra 2D et caméras du mode Play hors fabrique. | ADR-0121 |
| P4 | Branche `chantier/rgce-editor-project`, à la suite de son dernier commit ; après T1.3, RacingGame enregistre le pointeur `CasaEngine` dans un commit `chore(casaengine): …` sur `remaster` ; ni push ni fusion. | SANS ADR (conduite de chantier) |
| P5 | ADR-0121 : la fabrique et le lointain `+∞`, la correction du ciel, les rayons en espace vue, et la limite (une caméra de scène réglée à `+∞` aurait `ViewDistance` et `max_depth` infinis, l'enregistrement d'une valeur non finie n'est pas pris en charge). | ADR-0121 |
| P6 | Ciel par cubemap : `SkyCubemap.fx` calcule `normalize(worldPosition.xyz - EyePosition * worldPosition.w)` au lieu de `normalize(worldPosition.xyz / worldPosition.w - EyePosition)` ; effet attendu : le soleil du ciel procédural, à 2 048 unités, devient visible. | ADR-0121 |
| P7 | Rayons de sélection en espace vue : `RayHelper.CalculateRayFromScreenCoordinate` et le gizmo calculent le rayon par deux points en espace vue (profondeurs de clip 0 et 0,5), ne lisent plus `MinDepth` ni `MaxDepth` ; `GizmoTool` ne référence pas CasaEngine, d'où une fonction publique `GizmoRay.FromScreen(position, viewport, view, projection)` appelée par `Gizmo.ConvertMouseToRay`. | ADR-0121 |
| E1 | Retour arrière : `git revert` de T1.3, T1.2 puis T1.1 sur `chantier/rgce-editor-project`, et du commit `chore(casaengine): …` sur `remaster` puis `git submodule update` ; budget : 3 cycles de correction par tâche, 2 lancements ratés du contrôle visuel et de la comparaison d'export ; arrêts : test existant cassé sans explication, écart de l'export de scène RacingGame, ciel différent hors effet de P6, constat P0 ou P1 du vérificateur. | SANS ADR (conduite de chantier) |
| E2 | Règles d'exécution : un commit par tâche, commandes de commit commençant par `cd D:/development/repo/RacingGame/CasaEngine &&`, lancer l'éditeur sur des copies seulement, un seul processus de jeu ou d'éditeur à la fois, sondes dans le scratchpad. | SANS ADR (conduite de chantier) |
| E3 | L'auteur ayant demandé d'enchaîner toutes les tâches (2026-10-09), exécution sans nouvelle boucle de relecture ; le vérificateur de fin de chantier contrôle le point de la plage de tuiles. | SANS ADR (conduite de chantier) |
| E4 | T1.1 : fichiers `RayHelper.cs`, `SkyCubemap.fx`, `TileMapComponent.cs`, tests `InfiniteFarPlaneTests` (17 cas) et `TileMapVisibleTileRangeTests` ; les tests prouvent la correction (12 des 13 cas de rayon échouent avec l'ancien `RayHelper`, le cas de la tilemap échoue avec l'ancien code). | ADR-0121 |
| E5 | T1.2 : fichiers `EditorCameraFactory`, `WorldViewportPanel`, `EditorViewportCameraController` (`MaxDistance` 100 000), les cinq aperçus (`ModelPreviewViewport`, `MaterialPreviewViewport`, `SpritePreviewViewport`, `ParticlePreviewViewport`, `AnimationClipPreviewPanel`), `GizmoTool/GizmoRay.cs`, tests `EditorCameraFactoryTests` (2) et `GizmoRayTests` (10). | ADR-0121 |
| E6 | T1.2 : l'aperçu de modèle garde son proche de 0,05 et perd son lointain de 50. | SANS ADR (architecture/format/API/backend) |
| E7 | T1.1, précision du ciel : la direction au centre s'écarte de l'axe de 1e-6 à 10 unités, 1e-4 à 3 000, 4e-3 à 100 000, avec l'ancienne comme la nouvelle formule (précision de l'inverse `float`, inchangée) ; le test vérifie 1e-3 à 3 000 unités. | SANS ADR (conduite de chantier) |
| E8 | T1.3 : la sélection du runtime (`ViewManager.ViewToWorldRay`) change aussi, en mieux (l'ancien rayon était faux même au lointain fini). | ADR-0121 |
| E9 | T1.3 : section « Caméra 3D sans plan lointain (éditeur) » de `docs/engine/rendering-2d-3d-spaces.md`, en français comme le reste du document ; le plan passe dans `docs/tasks/archive/`. | SANS ADR (conduite de chantier) |
| E10 | T1.3 : le commit du pointeur sur `remaster` enregistre aussi le commit de l'auteur `ba7b4e41f` (vignettes) ; export de scène RacingGame identique à `artifacts/o7-track-helpers/after/scene-a.json`, `--smoke-frontend` à 0. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Contrôle manuel de l'auteur, que l'automatisation ne sait pas faire (T1.2) : ouvrir `Worlds/Test/TrackBeginnerGenerators.world`, reculer à la molette jusqu'à voir toute la piste, double-cliquer pour cadrer, survoler et déplacer les axes du gizmo près puis loin de l'origine, passer en mode Play et revenir (rapport de tri : reste le contrôle manuel de l'auteur).
- Avis reportés (T1.3) : P3, les caméras des vignettes ne passent pas par la fabrique (voulu, dit dans l'ADR) ; P3, le commentaire de `Gizmo.ActiveViewport` (`GizmoTool/Gizmo.cs:202`) parle encore d'`Unproject` ; P4, avec le plan lointain NaN `BoundingFrustum.Contains` ne rend jamais `Contains`, la requête de l'octree teste chaque objet (résultat juste, léger coût dans l'éditeur) ; P4, la sélection du runtime change aussi (voir E8).
- Non exécuté (T1.3) : l'aperçu de clip d'animation (aucun asset `.skeletonAnim` dans les projets) ; le changement de monde dans l'éditeur (entrée et sortie du mode Play).
- Hors périmètre écrit : vignettes du navigateur de contenu ; caméras de jeu ; caméras de scène réglées à `+∞` ; caméra 2D de la vue ; culling tuile par tuile d'une tilemap alignée (retrouvable avec un frustum fini pour ce seul calcul) ; plan proche (1) et précision de profondeur ; taille de la grille (±50) ; distance de cadrage des aperçus (borne de 1 000 de l'aperçu de sprite, `SpritePreviewViewport.cs:405`) ; push, fusion, pull request.
- Rapport de tri : `chantier/rgce-editor-project` non fusionnée.

## `editor-material-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`). Le plan est marqué `[ARCHIVE]` : il n'est plus un backlog actif et décrit un inspecteur material WPF jamais construit. Les propositions de conception sont relevées par lecture sous `E1` à `E9`, comme intentions du plan et non comme décisions appliquées.
- Plan : dix-sept tâches (Task 1 à Task 17), sans icône de statut ni case cochée. Dates, branche, fusion, approbation : non précisés dans le plan ; aucune section dans `docs/audits/docs-restructure-plan-triage.md`, aucun ADR ne le cite (`rg` dans `docs/decisions`). Ce que le plan dit : le dépôt utilise maintenant un inspecteur material MGUI généré et un preview runtime déjà en place.
- Sources de vérité désignées par le plan à la place : `docs/tasks/archive/material-system-modernization-tasks.md` (migration des materials livrée), `docs/tasks/archive/material-inspector-stability-plan.md` (validation éditeur encore ouverte), `docs/engine/materials-workflow.md` (architecture finale). Les trois fichiers existent.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Le fichier est conservé uniquement comme trace historique du besoin initial, sans nouvelle tâche ; les sources de vérité sont les trois documents nommés ci-dessus. | SANS ADR (conduite de chantier) |
| E2 | Conventions prévues : ViewModels dans `CasaEngine.EditorUI/Controls/EntityControls/ViewModels/`, UserControls XAML dans `CasaEngine.EditorUI/Controls/EntityControls/`, héritage de `NotifyPropertyChangeBase`, `AssetSelectorControl` pour les textures et assets, `ColorEditor` pour les couleurs, `Vector3Editor` pour les vecteurs, `ComboBox` pour les enums avec les clés de `MaterialBase` (`BlendStateMap`, `DepthStateMap`, `RasterizerMap`, `SamplerMap`), blocs `#if EDITOR` si nécessaire, pattern MVVM. | SANS ADR (architecture/format/API/backend) |
| E3 | Hiérarchie de ViewModels prévue : `MaterialViewModel` (propriétés communes de `MaterialBase`, render states exposés par nom de clé, listes statiques `AvailableQueues`, `AvailableBlendStates`, `AvailableDepthStencilStates`, `AvailableRasterizerStates`, `AvailableSamplerStates`), `UnlitTextureMaterialViewModel`, `LitDiffuseMaterialViewModel`, `PbrMaterialViewModel` (huit slots de texture de `Material`), `MaterialViewModelFactory.Create(MaterialBase?)` ; les dictionnaires de `MaterialBase` passeraient de `private static readonly` à `internal static`. | SANS ADR (architecture/format/API/backend) |
| E4 | `StaticModelSubMeshComponentViewModel` exposerait `MaterialVM`, `MaterialTypeName` (« None » si null) et `MaterialAssetId`, le matériau étant lu depuis `_subMesh.ModelMesh?.Material`. | SANS ADR (architecture/format/API/backend) |
| E5 | Contrôles XAML prévus : `MaterialBaseControl`, `UnlitTextureMaterialControl`, `LitDiffuseMaterialControl`, `PbrMaterialControl`, `MaterialControlTemplateSelector` (quatre templates dont un défaut qui n'affiche que `MaterialBaseControl`), intégrés au template `staticModelSubMeshComponentTemplate` de `EntityComponentControl.xaml` ; validation `.texture` sur les sélecteurs de texture. | SANS ADR (architecture/format/API/backend) |
| E6 | Sauvegarde et rechargement prévus : `MaterialViewModel.SaveMaterial()` par `material.Save(JObject)` et `AssetSaver` (fichier résolu par `AssetCatalog.Get(material.Id)`), bouton « Save Material », puis rechargement des textures par une propriété `AssetContentManager?` injectée dans le ViewModel. | SANS ADR (architecture/format/API/backend) |
| E7 | Changement de matériau d'un sub-mesh prévu : `AssetSelectorControl` sur `MaterialAssetId`, chargement par `AssetContentManager.Load<MaterialBase>`, assignation à `ModelMesh.MaterialAssetId` et `ModelMesh.Material`, recréation du `MaterialVM`. | SANS ADR (architecture/format/API/backend) |
| E8 | Création d'un matériau prévue depuis le content browser : option « Create Material », dialogue `CreateMaterialWindow` (nom et type parmi `UnlitTextureMaterial`, `LitDiffuseMaterial`, `Material`), écriture du `.material` et entrée dans `AssetCatalog`. | SANS ADR (architecture/format/API/backend) |
| E9 | Règle de livraison : un commit par tâche avec le message indiqué (préfixe `EditorUI:`) ; Task 17 = validation de bout en bout (compilation de `CasaEngine.Editor.MonoGame.sln`, affichage selon le type, modification en temps réel après save, changement de matériau, création d'un `.material` valide). | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Les dix-sept tâches (Task 1 à Task 17) n'ont aucun statut dans le plan et décrivent un inspecteur WPF que le plan dit remplacé par l'inspecteur MGUI généré ; aucune n'est à reprendre selon le plan (« ne pas y ajouter de nouvelles tâches »).
- Validation éditeur encore ouverte, renvoyée par le plan à `docs/tasks/archive/material-inspector-stability-plan.md`.

## `editor-mouse-preferences-tasks.md`

- Tableau de décisions `D<n>` : oui (5 lignes). Les arbitrages de l'agent `P1` à `P8`, les points ouverts `O2` et `R1` et les notes de tâches forment d'autres relevés, sous « en route » (`P1` à `P8`, `E1` à `E7`, `O2`, `R1`).
- Plan : suite d'`unreal-viewport-camera-tasks.md` (ADR-0089), demandée par l'auteur le 2026-11-14 (panneau de configuration de la souris et de la caméra de l'éditeur avec un fichier JSON). Approuvé le 2026-11-14 (rapport de tri : « Oui, lance-le »), worktree `D:\development\repo\CasaEngineMonogame-prefs`, branche `chantier/editor-mouse-preferences` depuis `e3617e1f` (P7). Toutes les tâches T0.1 à T3.2 ✅. Documentation produite : `docs/editor/editor-preferences.md` (et renvois dans `docs/editor/viewport-camera-controls.md`).
- Contraintes écrites : le runtime et les démos ne lisent pas ce fichier (AGENTS §9.7 et §9.9) ; aucune allocation, LINQ ni closure dans les chemins chauds ; sérialisation additive ; les tests n'écrivent jamais dans le vrai `%APPDATA%` (chemin injectable) ; rien dans `CasaEngine` sauf `InvertY` ; le dossier principal et la branche `chantier/demos-onboarding` ne sont ni touchés ni changés de branche ; `NumericField` n'est pas modifié ; ni push ni fusion.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Fichier par utilisateur, valable pour tous les projets. | ADR-0091 |
| D2 | Réglages exposés : sensibilités de la caméra 3D, inversion de l'axe Y, vitesse de vol mémorisée, réglages de la caméra 2D. | ADR-0091 |
| D3 | Panneau dockable, ouvert depuis `Windows`, appliqué en direct et enregistré, avec un bouton de réinitialisation. | ADR-0091 |
| D4 | Éditeur seulement : les démos et le runtime ne lisent pas ce fichier. | ADR-0091 |
| D5 | Le chantier prolonge ADR-0089 ; le fichier de préférences est une décision de format enregistrée en ADR (prévue ADR-0090, déjà prise, devient ADR-0091). | ADR-0091 |
| P1 | Chemin `%APPDATA%/CasaEngine/editor.preferences.json` (`Environment.SpecialFolder.ApplicationData`). | ADR-0091 |
| P2 | Format en snake_case : `version`, bloc `camera_3d` (`rotation_sensitivity`, `pan_sensitivity`, `wheel_step_ratio`, `fly_speed`, `fly_speed_wheel_factor`, `field_of_view_rate_degrees`, `drag_threshold_pixels`, `invert_y`), bloc `camera_2d` (`pan_speed`, `zoom_steps_per_notch`, `invert_y`) ; clé absente = défaut ; valeur hors bornes bornée et signalée une fois en avertissement avec le nom de la clé ; fichier illisible = défauts, avertissement, fichier non écrasé tant que rien ne change. | ADR-0091 |
| P3 | Valeurs par défaut = valeurs actuelles du code (`invert_y` faux, `pan_speed` 1, `zoom_steps_per_notch` 1) ; bornes : rotation [0.0005, 0.05] rad/px, pan [0.001, 0.1], pas de molette [0.01, 0.5], vol [`MinFlySpeed`, `MaxFlySpeed`], facteur de molette [1.05, 3], champ de vision [5, 180] °/s, seuil [1, 20] px, pan 2D [0.1, 10], crans 2D [1, 5]. | ADR-0091 |
| P4 | Application et écriture séparées : chaque changement met à jour le magasin qui borne et applique tout de suite ; `GameEditor.Update` appelle `EditorPreferencesStore.FlushIfDue(now)` qui écrit une seule fois après 1 seconde sans changement ; écriture forcée à la fermeture ; `NumericField` non modifié. | ADR-0091 |
| P5 | Inversion de Y en 3D : ajout additif `InvertY` à `ViewportCameraNavigation` (regarder, orbite Alt ; avance du glisser gauche non concernée) ; en 2D, inverse le pan vertical. | ADR-0091 |
| P6 | Modèle et sérialiseur dans `CasaEngine.Editor/Runtime/`, panneau dans `CasaEngine.Editor/Controls/` ; rien dans `CasaEngine` sauf `InvertY`. | SANS ADR (architecture/format/API/backend) |
| P7 | Worktree séparé `D:\development\repo\CasaEngineMonogame-prefs` (`git worktree add … -b chantier/editor-mouse-preferences e3617e1f`, puis `git submodule update --init`) ; le fichier du plan est déplacé dans le worktree au début de T0.1. | SANS ADR (conduite de chantier) |
| P8 | Un seul `EditorPreferencesStore` créé par `GameEditor` et exposé par `HostedEditorGameAdapter.Preferences` (aucune signature de constructeur changée, pas d'état statique) ; chaque `WorldViewportPanel` applique à la création, s'abonne à `Changed`, se désabonne dans `Dispose` ; la vitesse de vol est une valeur unique appliquée à tous les viewports. | ADR-0091 |
| E1 | Précondition avant T0.1 : worktree créé, sous-modules initialisés, `dotnet build` des deux `.sln` réussi dans le worktree, sinon ⚠️ Blocked ; un commit par tâche, vérificateur neuf sur la branche. | SANS ADR (conduite de chantier) |
| E2 | T0.2, API introduites (noms exacts) : `EditorPreferences`, `Camera3dPreferences`, `Camera2dPreferences`, `EditorPreferenceBounds`, `EditorPreferencesSerializer` (`Read(string json, Action<string> warn)`, `Write(EditorPreferences)`), `EditorPreferencesStore` (chemin et horloge injectables, `Load`, `Update`, `FlushIfDue`, `Flush`, événement `Changed`, `ChangedSubscriberCount`, `WriteCount`) ; 14 tests dans `CasaEngine.Tests/Editor/EditorPreferencesTests.cs`. | SANS ADR (architecture/format/API/backend) |
| E3 | T1.1 : `EditorViewportCameraController.ApplyPreferences` et `FlySpeed`, `HostedEditorGameAdapter.Preferences`, délégué mis en cache pour `Changed` ; ajout non prévu par le plan : en mode automatisation, fichier temporaire `%TEMP%/CasaEngine/editor.preferences.automation.json` pour ne pas toucher au fichier de l'utilisateur ; `Flush` dans `OnExiting`. | SANS ADR (architecture/format/API/backend) |
| E4 | T1.2 : `EditorViewport2dCameraController.ApplyPreferences`, `PanSpeed`, `ZoomStepsPerNotch`, `InvertY` ; crans de molette multipliés puis toujours bornés par `MinimumZoomStep` et `MaximumZoomStep` ; valeurs par défaut = comportement d'avant. | ADR-0091 |
| E5 | T2.1 : `EditorPreferencesPanel` (groupes « 3D viewport » et « 2D viewport », un `NumericField` borné par valeur, deux cases `Invert Y`, `Reset to defaults`, chemin du fichier affiché), `EditorPanelIds.EditorPreferences` ; un layout sauvegardé sans ce panneau reste valide. | ADR-0091 |
| E6 | T3.2, correctifs après vérification : nombres lus depuis leur texte, filet dans `Load`, avertissements en culture invariante (F1, `59f90efc`) ; `1e400` et `Infinity` bornés au lieu d'être pris pour « pas un nombre » (F2, `4d0221f1`). | ADR-0091 (lecture tolérante) |
| E7 | T3.2, retour de la recette : une barre de défilement verticale ajoutée au panneau (`b94f2583`). | SANS ADR (conduite de chantier) |
| O2 | ADR-0090 étant prise par le chantier `demos-onboarding`, ce chantier prend ADR-0091 ; si les deux branches arrivent dans `main` dans un autre ordre, vérifier les numéros à l'intégration. | SANS ADR (conduite de chantier) |
| R1 | Risque : les écritures sous AppData faites depuis l'app Claude sont virtualisées ; la recette se fait avec l'éditeur lancé hors de l'app. | ADR-0091 (limites connues) |

### Restes à faire et points ouverts

- Smoke éditeur de T1.1 (viewport monde et aperçu d'entité), T1.2 (vue 2D) et T2.1 (panneau) : « Manque » noté sous les tâches, reporté à la recette T3.2, que l'auteur a acceptée le 2026-11-14 (« recette ok »).
- Avis P4 reportés (T3.2) : `zoom_steps_per_notch` arrondi sans avertissement et affiché saturé dans l'avertissement ; `version` non entière lue comme 1 ; avertissement `invert_y` sans le nom du bloc ; `version` infinie affichée entre guillemets ; extensions Newtonsoft (hexadécimal, commentaires) acceptées.
- Le désabonnement des panneaux est couvert par le test du magasin, pas par un test du panneau (demande une fenêtre MGUI) (T1.1).
- Limite connue (ADR-0091) : une valeur tapée caractère par caractère est appliquée à chaque étape (« 0 » bornée au minimum avant « 0.005 »), seule la valeur finale est écrite.
- O2 : vérifier les numéros d'ADR à l'intégration si les deux branches arrivent dans `main` dans un autre ordre.
- Rapport de tri : non fusionné, non poussé ; ADR-0091 à revérifier si `demos-onboarding` (ADR-0090) arrive après.
- Hors périmètre écrit : lecture du fichier par le runtime ou les démos ; raccourcis clavier personnalisables et autres préférences (thème, grille, snapping) ; préférences par projet.

## `editor-remote-control-2-tasks.md`

- Tableau de décisions `D<n>` : oui (3 lignes). Les propositions `P1` à `P13` (validées à l'approbation, P11 à P13 comme décisions de l'auteur), les risques `R1` et `R2` et les notes de tâches sont relevés sous « en route » (`P1` à `P13`, `E1` à `E13`, `R1`, `R2`).
- Plan : deuxième tranche du pilotage de l'éditeur (suite d'`editor-remote-control-tasks.md`, ADR-0092), demandée par l'auteur le 2026-11-14. Relue en sécurité (`security-reviewer`, aucun P0) et par le `plan-verifier` (REVISE corrigé, clôture REVISE corrigée sans nouveau tour). Approuvée le 2026-11-14 (« continue en mode AUTO », P13 tranché « Oui, durcir »). Branche `chantier/editor-remote-control-2` depuis `main` `069ca155`, worktree `D:\development\repo\CasaEngineMonogame-prefs`. Toutes les tâches T0.1 à T4.2 ✅. Vérification : premier vérificateur REFUTED (F1), second CONFIRMED. Recette de l'auteur acceptée le 2026-11-14 (« Recette ok fais la suite »). Documentation produite : `docs/editor/editor-remote-control.md` ; référence des smokes dans `docs/audits/editor-remote-control-2-baseline/`.
- Contraintes écrites : rien d'alloué par image quand rien n'arrive ; aucune exception d'une commande ne sort de `Update` ; aucun changement de comportement des panneaux en usage manuel ; aucune commande joignable par le tube n'a d'argument « de confiance » et l'exécuteur interne n'est jamais une méthode du tube (S2-9) ; les sauvegardes, restaurations et suppressions de fin d'automatisation ne portent que sur ce que l'automatisation a créé ou modifié ; ni push ni fusion sans l'auteur.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Les commandes couvrent les quatre types d'assets : matériaux, particules, écrans UI, sons. | ADR-0093 |
| D2 | Les options de ligne de commande d'`EditorAutomationOptions` sont gardées (mêmes noms, mêmes effets) ; celles qui modifient du contenu passent par les commandes du registre. | ADR-0093 |
| D3 | Des commandes de panneaux (ouvrir un asset, activer, fermer, lister) ; pas de docking ni de redimensionnement. | ADR-0093 |
| P1 | Le tube accepte jusqu'à 4 clients à la fois (une requête en cours par client, file commune vers le fil du jeu) ; toutes les instances par la même fabrique (même ACL, même nombre maximal), les instances 2 à 4 créées pendant que l'instance 1 existe et réutilisées par `Disconnect`, jamais détruites ; `FirstPipeInstance` pour une instance recréée seule ; `IsLocalClient` sur chaque instance ; tests de l'ACL de chaque instance. | ADR-0093 (plusieurs clients, protections de l'instance 1) |
| P2 | MCP : un éditeur découvert mais injoignable dans le délai est « occupé », pas « absent » (le serveur garde sa liste d'outils, l'outil répond « occupé, réessayer ») ; `DisposeAsync` prend le verrou ; le titre perd « [Remote Control] » quand la boucle du serveur s'arrête. | SANS ADR (architecture/format/API/backend) |
| P3 | Référence d'un asset par `id` ou fichier relatif au projet ; contrôle de l'entrée et de ce que le catalogue rend (`FileName` résolu dans le projet par `TryResolveInsideProject`, `AssetType` et extension attendus, fichier présent) ; même règle pour le matériau de `component.material_override` et l'asset de `particle.drop`. | ADR-0093 |
| P4 | Création d'asset (`material.create`, `particle.create`, `sound.create`) : nom et dossier relatif au projet ; nom validé par la règle des mondes, extension imposée ; nom déjà au catalogue (tout type, sans casse) et fichier déjà catalogué refusés ; dossier existant dans le projet ; création sans écrasement (`FileMode.CreateNew`) ; `material.create` part du matériau par défaut que l'inspecteur sait charger. | ADR-0093 |
| P5 | Modification d'asset par le code du panneau de l'asset ; matériaux et particules avec historique (contextes `Material`, `Particle`), écrans par `SetPropertyCommand` (contexte `UIScreen`), sons sans historique ; valeurs bornées (bornes des champs des inspecteurs, `MinValue`/`MaxValue` des définitions de matériau, nombres finis, énumérations par nom défini, textes de 4096 caractères au plus, GUID du catalogue du bon type, clés inconnues refusées) ; écrans : liste blanche `UIPropertyRegistry.Default.GetDescriptors`, noms avec `{`, `:` ou `.` refusés, toute valeur commençant par `{` refusée ; `history.undo` et `history.redo` avec `context` (`"world"` ou l'`id` d'un asset dont le panneau est ouvert, jamais créé) ; `material.save`, `particle.save`, `sound.save` sauvegardent un seul asset par `TrySaveLoadedAsset`. | ADR-0093 |
| P6 | `component.material_override` (entité, composant, `slot` = index entier, matériau ou `null`) et `particle.drop` (entité cible) passent par le contexte du monde, annulables ; références contrôlées par P3. | SANS ADR (architecture/format/API/backend) |
| P7 | Panneaux : `panel.list`, `asset.open` limité aux extensions `.material`, `.particle`, `.uiscreen`, `.sound` (`.world` refusé, il passe par `world.open`), `panel.activate`, `panel.close` limité à ces quatre types de panneaux et refusé si le panneau est modifié, `asset.list` au plus 500 entrées triées par fichier avec `truncated` et `total`. | ADR-0093 |
| P8 | `entity.reparent` (entité, nouveau parent ou racine) : annulable, refuse un cycle (y compris parent égal à l'entité), un parent détruit, une entité d'un autre monde et le Play ; règle revérifiée au Redo ; transform local gardé ; vérification de la cohérence après `child.Initialize()`. | ADR-0093 (la commande) ; règles de refus non reprises par l'ADR |
| P9 | Automatisation sur le registre : un exécuteur interne appelle les commandes sur le fil du jeu, sans tube ; chaque option de contenu devient un ou plusieurs appels ; options d'automatisation seule inchangées ; sauvegardes, restaurations et suppressions de fin limitées à ce que l'automatisation a elle-même créé ou modifié ; smokes avant et après. | ADR-0093 |
| P10 | Hors tranche (avis A5) : les propriétés masquées par les inspecteurs spécialisés restent accessibles par `property.set`. | SANS ADR (conduite de chantier) |
| P11 | `--open-asset`, `--content-folder`, `--create-particle-asset`, `--drop-particle-asset` (liste fermée) : un chemin absolu dans le projet devient relatif, un chemin hors du projet est refusé (changement de comportement documenté) ; `--project`, `--diagnostics-out` et `--screenshot-out` non concernés. | ADR-0093 |
| P12 | `--set-screen-property` passe par la liste blanche de P5 : un nom de propriété inconnu du registre est refusé. | ADR-0093 |
| P13 | `--set-material-property` et `--set-particle-property` appliquent les bornes de P5 : NaN et infini, GUID de texture absent ou d'un autre type, énumération donnée par un nombre, valeurs au-delà des bornes de l'inspecteur refusés (aujourd'hui `maxparticles=2147483647` peut faire planter l'éditeur). | ADR-0093 |
| E1 | Règles d'exécution : branche et worktree dédiés, un commit par tâche incluant le plan, `git add` fichier par fichier, relecture `security-reviewer` et `plan-verifier` avant approbation, vérificateur neuf à la fin ; le ménage (option 2) se fait après ce plan avec l'accord de l'auteur. | SANS ADR (conduite de chantier) |
| E2 | T0.2 : référence des smokes S1 à S8 avant toute modification, script `Tools/automation-smokes.sh` (copie neuve par smoke, artefacts normalisés), résultats dans `docs/audits/editor-remote-control-2-baseline/README.md` ; S2 à S6 et S8 laissent le projet identique à S1, S7 réécrit seulement `DefaultWorld.world`. | SANS ADR (conduite de chantier) |
| E3 | T1.1 (noms exacts) : `EditorRemoteServer` (4 instances, une boucle d'acceptation par instance), `EditorRemoteControl.Pump` (signale une fois un serveur dont toutes les boucles sont mortes), `EditorConnection` avec statut `Answered`, `Failed`, `NoEditor`, `Busy`, `EditorToolCatalogState` (sorti de `Program`). | SANS ADR (architecture/format/API/backend) |
| E4 | T1.2 : `EditorWorldOperations.TryReparentEntity` et commande `entity.reparent` (`parent_id` absent ou `null` = racine) ; écart assumé par rapport à « sans Destroy » : le déplacement réutilise `DetachEntity` / `AttachEntity` (destruction puis réactivation, `IsEnabled` et `IsVisible` restaurés), aucun code du runtime touché ; déplacement sauté et journalisé s'il ferait un cycle à l'Undo ou au Redo. | SANS ADR (architecture/format/API/backend) |
| E5 | T2.1 (noms exacts) : `EditorRemoteAssets.Resolve`, `EditorRemoteAssetCommands`, `GameEditor.Remote.cs` (panneaux lus dans les groupes d'onglets du dock, identifiant de panneau = préfixe du type + id de l'asset) ; plus de `GetOrCreate` pour le contexte du monde. | SANS ADR (architecture/format/API/backend) |
| E6 | T2.2 (noms exacts) : `EditorRemoteMaterialCommands` (`material.create`, `material.get`, `material.set_property`, `material.save`), `component.material_override`, `MaterialAssetInspectorPanel.TryApplyPropertyValue`, `EditorWorldOperations.SetMaterialOverride`, `EditorRemoteAssetCreation` (création commune) ; O2 tranché par le code : matériau par défaut `new MaterialAsset(definitionId)` avec la définition `lit-diffuse`. | SANS ADR (architecture/format/API/backend) |
| E7 | T2.3 (noms exacts) : `EditorRemoteParticleCommands` (`particle.create`, `particle.get`, `particle.set_property`, `particle.save`, `particle.drop`), `ParticleAssetInspectorPanel.TryApplyPropertyValue`, `EditorWorldOperations.DropParticleAsset`, table fermée de clés ; `IEditorRemoteHost.SaveAssetCatalog` (`material.create` enregistre aussi le catalogue). | SANS ADR (architecture/format/API/backend) |
| E8 | T2.4 (noms exacts) : `EditorRemoteScreenCommands` (`screen.get` à plat, 1000 nœuds au plus avec `truncated`, `screen.set_property`), hôte `GetScreenDocument` et `TrySetScreenProperty` ; une image doit être l'id d'un asset du catalogue (un nom d'asset, accepté par l'inspecteur, est refusé). | SANS ADR (architecture/format/API/backend) |
| E9 | T2.5 (noms exacts) : `EditorRemoteSoundCommands` (`sound.create`, `sound.get`, `sound.set_property`, `sound.save`), table fermée de 20 clés aux noms du fichier `.sound`, `SoundAssetInspectorPanel.ApplyChange` sans historique, réponse `undoable: false`. | SANS ADR (architecture/format/API/backend) |
| E10 | T3.1 : exécuteur interne `EditorRemoteControl.Invoke` sur `EditorRemoteDispatcher.ExecuteNow` ; écarts : `--open-asset` d'un monde et des autres types (sprite, animation…) garde la route de l'éditeur ; après `particle.drop` le composant déposé est sélectionné comme avant (hors historique) ; anciennes routes sans bornes supprimées ; restauration et suppression de fin seulement si le fichier contient encore ce que l'automatisation a écrit (`_automationWrittenFileContents`), sinon ligne `Kept '…'` ; `TryResolveAutomationProjectPath` pour P11 ; défaut corrigé : `OpenAsset` de l'hôte active le panneau déjà ouvert au lieu de recharger depuis le disque. | SANS ADR (architecture/format/API/backend) |
| E11 | T4.2, dispositions du premier vérificateur : F1 FIX (restauration limitée aux fichiers réellement écrits, `d66b05f3`), A1 FIX (ligne `Kept` écrite dans `--diagnostics-out`), A2 FIX (clés de couleur `colorlifetime`, `coloroverlifetime`, `colorgradient`, `colorgradientpreset` ajoutées à la table des particules). | SANS ADR (architecture/format/API/backend) |
| E12 | T4.2, A3 DEFER puis fermé le 2026-11-15 par la branche `chantier/remote-path-links` : tout composant existant sous la racine du projet qui est un lien est refusé par les commandes, les options d'automatisation et le `--open-asset` de démarrage ; résidus notés dans ADR-0093. | ADR-0093 |
| E13 | Après la recette, la branche est rebasée sur `main` `f6f8006a` (4 commits glTF arrivés entre-temps) puis revalidée : `CasaEngine.Tests` 5453/5453. | SANS ADR (conduite de chantier) |
| R1 | Risque : T3.1 réécrit des étapes d'automatisation dont dépendent des smokes ; atténuation : smokes rejoués avant et après, mêmes fichiers restaurés. | SANS ADR (conduite de chantier) |
| R2 | Risque : plusieurs clients en même temps (P1) ; atténuation : une requête par client, file unique vers le fil du jeu, tests de concurrence. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Ménage (option 2) hors de ce plan, après accord de l'auteur : pousser `main`, supprimer le worktree et les branches fusionnées.
- Avis P4 différés du second vérificateur : la ligne « Deleted created particle asset » n'atteint pas le fichier de diagnostics (déjà le cas dans la référence) ; la restauration appelée par `Dispose` hors fin d'automatisation écrirait une ligne `Kept` dans le fichier de diagnostics par défaut (chemin non exercé).
- Écart de T4.1 : le refus d'une entrée de catalogue dont le `FileName` sort du projet n'a pas pu être rejoué sur le vrai éditeur (l'entrée préparée a disparu du catalogue) ; il reste couvert par `EditorRemoteAssetCommandsTests` (S2-5, S2-6).
- Résidus acceptés d'ADR-0093 sous le modèle de menace de même utilisateur : liens physiques non détectés ; course entre vérification et usage ; écritures ne passant pas par ces contrôles (`project.save`, `AssetInfos.json`, snapshot et restauration d'inspecteur, suppression de l'asset de particule créé, fichiers ouverts depuis l'interface).
- Avis A5 (P10) : propriétés masquées par les inspecteurs spécialisés accessibles par `property.set`, documenté.
- Hors périmètre écrit : historique d'annulation des sons ; docking et redimensionnement des panneaux ; autres types d'assets (sprites, animations, TileMaps, mixeurs audio, modèles).
- Rapport de tri : rebasée sur `main` `f6f8006a` puis fusionnée (fast-forward) le 2026-11-14, non poussée.

## `editor-remote-control-tasks.md`

- Tableau de décisions `D<n>` : oui (4 lignes). Les propositions `P1` à `P11` (validées à l'approbation), les risques `R1` et `R2` et les notes de tâches sont relevés sous « en route » (`P1` à `P11`, `E1` à `E12`, `R1`, `R2`).
- Plan : pilotage de l'éditeur ouvert par une CLI `casa-editor` et un serveur MCP, demandé par l'auteur le 2026-11-14. Relu en sécurité (`security-reviewer`, aucun P0, S1 à S12 intégrés) puis par le `plan-verifier` (REVISE puis READY). Approuvé et lancé le 2026-11-14 (« les commits de A2 à A5 sont à merger dans main puis lance le plan complet »). Branche `chantier/editor-remote-control`, worktree `D:\development\repo\CasaEngineMonogame-prefs`, depuis `main` `c787e8bd` puis avancée sur `main` `7a83467b`. Toutes les tâches T0.1 à T5.2 ✅. Vérification n°1 REFUTED (F1), n°2 CONFIRMED. Recette de l'auteur acceptée le 2026-11-14 (« recette ok »). Documentation produite : `docs/editor/editor-remote-control.md` (plus un paragraphe d'`AGENTS.md` §7).
- Contraintes écrites : outils séparés du moteur et de l'éditeur (aucune référence des outils vers l'éditeur ou le moteur ; le runtime `CasaEngine` ne dépend d'aucun de ces projets) ; la file de commandes est vidée une fois par image sans allocation quand elle est vide ; le fil du jeu n'attend jamais le tube ni un client ; aucune exception d'une commande ne remonte dans `Update` ; ni push ni fusion.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| D1 | Une CLI et un serveur MCP, chacun dans son propre projet, outils séparés du moteur et de l'éditeur, appelant la même couche de commandes de l'éditeur. | ADR-0092 |
| D2 | Première tranche : lire l'état ; créer et modifier (monde, entité, composant, propriété, sauvegarde) ; voir (capture d'écran) ; Play (lancer, arrêter, lire le journal). | ADR-0092 |
| D3 | Les modifications d'un agent passent par l'historique annuler/rétablir de l'éditeur. | ADR-0092 |
| D4 | Serveur MCP sur le SDK C# officiel (`ModelContextProtocol`). | ADR-0092 |
| P1 | Transport : tube nommé local `casaengine-editor-<guid aléatoire>`, `PipeOptions.FirstPipeInstance`, ACL explicite (utilisateur courant seulement, groupe NETWORK refusé), clients du redirecteur réseau coupés, clients connectés à `"."` avec `CurrentUserOnly` et `TokenImpersonationLevel.Identification` ; fichier de découverte `%LOCALAPPDATA%/CasaEngine/editor-remote/<pid>.json` (pid, heure de démarrage, nom du tube, jeton, projet) écrit de façon atomique, validé par les outils (expression régulière, processus vivant, jeton redemandé par `editor.hello`) ; `--remote` et le menu refusés en administrateur ; un client à la fois. | ADR-0092 |
| P2 | Désactivé par défaut : `--remote` ou menu `Tools > Remote Control` (case à cocher) ; la barre de titre ou la ligne d'état indique qu'il tourne. | ADR-0092 |
| P3 | Protocole : messages JSON-RPC 2.0 une ligne UTF-8, `System.Text.Json` ; méthodes réservées `editor.hello` et `commands.list` ; codes d'erreur de l'éditeur (`play_mode_active`, `unsaved_changes`, `not_found`, `invalid_argument`, `timeout`) ; projet `Tools/CasaEngine.Editor.Remote.Protocol` sans dépendance au moteur ni à MonoGame. | ADR-0092 |
| P4 | Emplacement : `Tools/CasaEngine.Editor.Remote.Protocol`, `Tools/CasaEngine.Editor.Cli` (exécutable `casa-editor`), `Tools/CasaEngine.Editor.Mcp`, ajoutés à `CasaEngine.Editor.MonoGame.sln` dans un dossier de solution « Tools ». | ADR-0092 |
| P5 | Règles des commandes : une commande qui modifie le monde est une entrée d'historique (transaction si plusieurs changements), toujours dans le contexte `EditorHistoryContext(World, WorldViewport)` ; `history.undo` et `history.redo` agissent sur ce contexte ; `world.create` et `world.open` non annulables ; refus pendant le Play et refus de `world.open` et `world.create` avec changements non enregistrés, vérifiés avant `OpenWorldAsset` ; `component.add` (id de l'entité, type d'une liste blanche, `SceneComponent` parent facultatif ; sans parent un `SceneComponent` devient la racine ou est refusé) ; `component.remove` refuse un `SceneComponent` qui a des enfants ; propriétés limitées à celles que l'inspecteur édite (`CanEditProperty`) et à ses types, sans chemin pointé, valeurs en JSON typé, énumération hors valeurs définies, NaN, infini et texte trop long refusés. | ADR-0092 |
| P6 | Pas de logique en double : les opérations d'entité et de composant privées des panneaux passent dans un service partagé `EditorWorldOperations` (éditeur) utilisé par les panneaux et les commandes ; comportement des panneaux inchangé. | SANS ADR (architecture/format/API/backend) |
| P7 | Outils MCP : un outil par commande, généré à la connexion depuis `commands.list` (schéma repris), annotations `readOnlyHint` et `destructiveHint` ; repli sur des outils fixes séparés (lecture, modification, Play) si le SDK ne déclare pas d'outils à l'exécution ; descriptions qui disent que les valeurs rendues sont des données du projet ; textes tronqués ; captures rendues en contenu image MCP ; sans éditeur le serveur démarre quand même. | ADR-0092 |
| P8 | Fichiers écrits : `world.create` prend un nom, pas un chemin (extension `.world` imposée, dossier de contenu du projet, fichier existant refusé, caractères invalides, `:` et noms de périphériques réservés refusés, appartenance au projet par `Path.GetFullPath` puis `Path.GetRelativePath`) ; captures dans `%TEMP%/CasaEngine/editor-remote/` sous un nom aléatoire, `FileMode.CreateNew`, nettoyées à la fermeture ; aucune autre écriture que les chemins de sauvegarde existants. | ADR-0092 |
| P9 | Documentation pour les agents : `docs/editor/editor-remote-control.md` et une section courte dans `AGENTS.md` §7 ; serveur MCP déclaré dans `.mcp.json` et `.vscode/mcp.json` sur l'exécutable construit (pas `dotnet run`). | SANS ADR (conduite de chantier) |
| P10 | Limites contre le blocage : ligne bornée à 1 Mio, délai d'inactivité du client, une seule requête en cours par connexion, au plus quelques commandes par image, seules les écritures sur le tube sur le fil d'arrière-plan, toute commande différée a un délai et répond `timeout` ; `play.start` et `project.save` répondent une erreur en cas d'échec (aujourd'hui `StartPlayMode` et `SaveCurrentProject` journalisent et rendent la main). | SANS ADR (architecture/format/API/backend) |
| P11 | Données qui quittent la machine : ce que lit un agent (journal, captures, noms) part chez le fournisseur du modèle ; `logs.read` plafonné en entrées et en taille ; la documentation le dit. | ADR-0092 |
| E1 | Règles d'exécution : branche et worktree dédiés, un commit par tâche incluant le plan, `git add` fichier par fichier, API du SDK MCP lue dans la documentation officielle citée, relecture `security-reviewer` et `plan-verifier` avant approbation, vérificateur neuf après la dernière tâche de code. | SANS ADR (conduite de chantier) |
| E2 | T1.1 (noms exacts) : projet `Tools/CasaEngine.Editor.Remote.Protocol` (net9.0), `RemoteLineReader` (1 Mio), `RemoteMessageCodec` (ne lève jamais sur une entrée invalide), `RemoteDiscovery`, `RemoteEditorClient` partagé par les deux outils. | SANS ADR (architecture/format/API/backend) |
| E3 | T1.2 (noms exacts) : `EditorRemoteCall`, `EditorRemoteCommandRegistry`, `EditorRemoteDispatcher` (au plus 4 appels par image, appels différés avec délai), `EditorRemoteServer` (délai d'inactivité de 10 min), `EditorRemoteControl`, `GameEditor.Remote.cs` (`GameEditor` devient `partial`), option `--remote`, titre « [Remote Control] » ; O3 tranché par l'essai : une connexion par `\\localhost`, `\\127.0.0.1` ou le nom de la machine passe par le redirecteur réseau sans être dans le groupe NETWORK, donc le serveur refuse tout client dont `GetNamedPipeClientComputerName` rend un nom. | SANS ADR (architecture/format/API/backend) |
| E4 | T2.1 : `EditorWorldOperations` (ajout, duplication, suppression, renommage d'entité ; ajout de composant à une place explicite `List`, `Root` ou `Child` ; `TryGetPlacement` ; `TryRemoveComponent` ; `SetProperty` ; liste blanche `ComponentTypes` et `TryCreateComponent` déplacées depuis `EntityDetailsPanel`) ; chaque opération prend le contexte d'historique. | SANS ADR (architecture/format/API/backend) |
| E5 | T2.2 : `world.entities`, `entity.get`, `component.types`, `selection.get`, `logs.read` (`EditorRemoteReadCommands`, `EditorRemoteWorldModel`, `EditorRemoteLogReader`) ; `EditorPropertyRules` (filtre de l'inspecteur partagé) ; valeurs JSON (vecteurs `[x,y,z]`, couleurs `[r,g,b,a]`, énumérations par nom, textes tronqués à 2000 caractères) ; plafonds de `logs.read` 200 entrées et 64 Ki caractères, curseur valable après `EntriesTrimmed` ; journalisation du fil du tube par `EditorRemoteDispatcher.PostLog` ; protocole qui accepte NaN et l'infini. | SANS ADR (architecture/format/API/backend) |
| E6 | T3.1 : `EditorRemoteEditCommands` (13 commandes : `world.create`, `world.open`, `project.save`, `entity.create`, `entity.delete`, `entity.rename`, `entity.duplicate`, `component.add`, `component.remove`, `property.set`, `selection.set`, `history.undo`, `history.redo`) et `EditorRemoteValidation` ; `world.create` crée `<nom>.world` à la racine du projet et l'ouvre (réponse différée, 60 s) ; `project.save` rend une erreur si le monde reste modifié. | SANS ADR (architecture/format/API/backend) |
| E7 | T3.2 : `EditorRemoteViewCommands` (`capture.window`, `capture.viewport`, `play.start`, `play.stop`, `play.status`) ; capture prise à la fin de `GameEditor.Draw` (30 s), fichiers `capture-<guid>.png` en `FileMode.CreateNew` ; `--screenshot-out` de l'automatisation passe de `File.OpenWrite` à `FileMode.Create` ; `ViewportRenderTarget` ajouté en interne ; `play.start` synchrone. | SANS ADR (architecture/format/API/backend) |
| E8 | T4.1 : CLI `casa-editor` (`editors`, `commands`, `call <commande> [json]`, `run <script.json>` de 1000 étapes au plus avec arrêt à la première erreur, options `--pid` et `--timeout`, codes de sortie 0, 1, 2, 3) ; défaut du serveur trouvé et corrigé (`Disconnect()` toujours appelé, erreur de connexion journalisée sans arrêter la boucle). | SANS ADR (architecture/format/API/backend) |
| E9 | T4.2 : exécutable `casa-editor-mcp` (net9.0), paquet `ModelContextProtocol` 2.4.0 dans `Directory.Packages.props`, API bas niveau `McpServer.Create` avec `ListToolsHandler` et `CallToolHandler` ; O2 tranché (outils déclarés à l'exécution, pas de repli) ; noms `entity.create` devient `entity_create` ; annotations `ReadOnlyHint`, `DestructiveHint`, `OpenWorldHint=false` ; textes tronqués à 100 000 caractères ; capture rendue en image seulement si PNG du dossier de captures (8 Mio au plus) ; sans éditeur un seul outil `editor_connection` ; liste relue toutes les 5 s avec `notifications/tools/list_changed`. | ADR-0092 (outil MCP par commande) ; SANS ADR (architecture/format/API/backend) pour les noms et plafonds |
| E10 | T5.1 : doc `docs/editor/editor-remote-control.md`, ligne dans `docs/README.md`, paragraphe d'`AGENTS.md` §7, serveur `casa-editor` déclaré dans `.mcp.json` et `.vscode/mcp.json` ; aucune règle par chemin de `.claude/rules` ni `.github/instructions` ne traite de l'automatisation ; constat sans correction : un nom de monde avec espace devient sans espace une fois chargé ou sauvegardé (comportement existant). | SANS ADR (conduite de chantier) |
| E11 | T5.1, défauts corrigés : plantage par récursion infinie au démarrage du Play quand le panneau des entités garde en sélection une entité du monde édité (`EntitiesPanel` ne reconstruit plus l'arbre depuis une reconstruction et efface la sélection de l'arbre) ; fichier de découverte sans chemin du projet quand le serveur démarre avant l'ouverture du projet (`EditorRemoteControl.RefreshDiscovery`). | SANS ADR (architecture/format/API/backend) |
| E12 | T5.2, dispositions de la vérification n°1 : F1 `EditorConnection` se connecte pour chaque appel et libère le tube, délai d'appel du MCP porté à 6 min ; A1 appel expiré jamais exécuté par `Pump` ; A2 réponse de plus de 1 Mio remplacée par l'erreur `message_too_long` ; A3 `finally` qui rend les cibles de rendu ; A4 erreur inattendue journalisée, `IsRunning` reflète la boucle, `Start` relance un serveur mort ; A6 repli de l'annulation d'un ajout en racine rétabli ; A5 reporté. | SANS ADR (architecture/format/API/backend) |
| R1 | Risque : tant que le serveur tourne, un processus local du même utilisateur peut modifier et sauvegarder le projet ; atténuation : P1, P2, P8. | ADR-0092 (conséquences) |
| R2 | Risque : T2.1 touche deux panneaux très utilisés ; atténuation : tests du service, comportement inchangé, recette de l'auteur. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Avis A5 reporté : les propriétés masquées par les inspecteurs spécialisés restent visibles si elles passent le filtre générique (documenté dans `EditorPropertyRules` et la doc).
- Avis reportés de la vérification n°2 : (P3) pendant qu'un autre client garde le tube plus de 10 s le serveur MCP croit l'éditeur absent jusqu'au relevé suivant ; (P3, préexistant) un client tué en plein appel occupe le tube jusqu'à la réponse ou au délai de 5 min ; (P4) une boucle de serveur morte ne retire pas « [Remote Control] » du titre ; (P4) petite fenêtre où un appel expiré au même instant s'exécute quand même ; (P4) `EditorConnection.DisposeAsync` sans le verrou à la fermeture. (Le plan de la deuxième tranche reprend plusieurs de ces avis : P1 et P2 de `editor-remote-control-2-tasks.md`.)
- T4.2 : un passage de la suite a vu échouer une fois `StaticModelMaterialOverrideResolverTests.ResolveForMesh_UsesOverrideMaterialAssetAndInstanceOverrides` (sans rapport apparent, non reproduit seul ni sur trois suites complètes), signalé au vérificateur.
- T3.1 : l'échec réel de `SaveCurrentProject` n'est testé qu'à travers un hôte factice, couvert par le smoke T5.1 ; refus en administrateur relu dans le code, non testable sans élévation (T1.2).
- Hors périmètre écrit : migration des 23 options d'`EditorAutomationOptions` vers le registre ; reparentage d'entités, édition des assets autres que le monde, gestion des panneaux et du docking ; accès réseau ou distant, plusieurs clients simultanés ; mode sans fenêtre.
- Rapport de tri : fusionné dans `main` (fast-forward `8e668edc`) le 2026-11-14, non poussé.

## `editor-workspace-layout-tasks.md`

- Tableau de décisions `D<n>` : non (`sans tableau D`). Décisions relevées par lecture (objectif, architecture cible, tâches, notes d'implémentation), références `E1` à `E8`.
- Plan : layouts par mode d'édition (workspaces World et UIScreen) pour `CasaEngine.Editor`. Phases 1 à 5, toutes les tâches 1.1 à 5.3 ✅. Dates, branche, fusion, approbation : non précisés dans le plan ; aucune section dans `docs/audits/docs-restructure-plan-triage.md`, aucun ADR ne le cite (`rg` dans `docs/decisions`). Hashes notés sous les tâches : `5e45a4b2`, `59d2916e`, `79399f56`, `5cca627c`, `8a553191`, `36ffe7dd`, `41a0cad0`, `9e0c772a` (4.2 et 4.3 ensemble), `d19ef7ef`, `874760f0`. Documentation produite : `docs/editor/editor-workspace-layouts.md` (nommée par la note de la tâche 5.3).
- Contraintes écrites : pas de régression fonctionnelle volontaire, pas de refactor massif non lié, un commit atomique après chaque tâche, solution compilable avant chaque commit, mise à jour du plan après chaque tâche.

### Décisions

| Réf | Décision | ADR |
|---|---|---|
| E1 | Un shell unique et des workspaces d'édition avec un layout par défaut et une persistance de layout par mode ; le shell garde la fenêtre, la menu bar, la status bar, le `MGDockHost` et les panneaux communs ; les panneaux sont classés en trois scopes `Common`, `World`, `UIScreen` ; le document actif pilote le workspace actif. | SANS ADR (architecture/format/API/backend) |
| E2 | Types introduits : `EditorWorkspaceId` (ou enum équivalent), `EditorPanelScope`, `EditorPanelDescriptor`, `IEditorWorkspace`, registre centralisé des panneaux (id, titre, scope, factory de contenu, type document ou outil), `WorldEditorWorkspace`, `EditorWorkspaceManager` (workspace actif, chargement et sauvegarde du layout avant bascule), contextes explicites `UIScreenWorkspaceContext` et `WorldWorkspaceContext`. | SANS ADR (architecture/format/API/backend) |
| E3 | Layouts par défaut : World = `Entities` à gauche, `World Viewport` au centre, `Details` à droite ; UIScreen = `Screen Hierarchy` et `Screen Toolbox` à gauche, preview UI au centre, `Screen Inspector` à droite ; `Content Browser` et `Logs` (panneaux communs) en bas dans les deux ; aucun panneau UIScreen dans le layout World et inversement. | SANS ADR (architecture/format/API/backend) |
| E4 | Persistance : un fichier JSON de layout par workspace (au minimum `world` et `uiscreen`), save, load et reset par workspace, fallback sur le layout par défaut du workspace et lecture de l'ancien layout global comme layout World (fallback legacy). | SANS ADR (architecture/format/API/backend) |
| E5 | Le document actif est la source de vérité du mode : bascule automatique vers `UIScreen` quand un écran UI devient actif, retour à `World` quand un document World redevient actif, onglets document connus préservés ; l'ouverture d'un projet active le workspace World ; `Save Layout`, `Load Layout`, `Reset Layout` agissent sur le workspace actif. | SANS ADR (architecture/format/API/backend) |
| E6 | Robustesse : fallback de panneau indisponible conservé, panneaux outil incompatibles avec le workspace restauré retirés automatiquement après chargement, avec log explicite. | SANS ADR (architecture/format/API/backend) |
| E7 | Méthode : français pour le document, anglais pour le code ; un commit atomique par tâche avec hash noté sous la tâche ; extraction incrémentale depuis `Game1` plutôt qu'un grand refactor ; pas de duplication de la logique de factory de panneaux ; ids de panneaux stables (ou compatibilité de lecture avec fallback logué en cas de renommage) ; clarté de responsabilité plutôt qu'abstraction trop générique. | SANS ADR (conduite de chantier) |
| E8 | Validation : `dotnet build .\CasaEngine.Editor\CasaEngine.Editor.csproj -c Debug --no-restore` pour chaque tâche ; validation finale (5.3) limitée au build ciblé, sans scénario UI automatisé. | SANS ADR (conduite de chantier) |

### Restes à faire et points ouverts

- Tâches 1.2 et 5.3 notées ✅ avec `Commit : PENDING` : le hash du commit n'est pas écrit dans le plan.
- Tâche 5.3 : les quatre scénarios à vérifier (démarrage de projet, ouverture d'un UIScreen, aller-retour World et UIScreen, persistance distincte des layouts) n'ont pas été exécutés ; la note dit validation limitée au build ciblé.
- Critères d'acceptation (World sans panneaux UIScreen par défaut, UIScreen sans panneaux World, `Content Browser` et `Logs` dans les deux modes, layout persisté séparément, bascule par document actif, projet et écran UI existants non cassés) : aucune vérification manuelle notée dans le plan.
- Suite (source : `docs/tasks/archive/editor-contextual-panels-tasks.md`, tâche 2.2) : cette suite supprime `EditorWorkspaceManager` et les layouts par workspace au profit d'un shell unique.


## Seconde lecture des plans `sans tableau D`

Lecture indépendante des cinq plans sans tableau de décisions, originaux contre sections ci-dessus. Numéros de ligne de l'original (`git show 8db18fc9:docs/tasks/archive/<fichier>`). Rien d'omis pour `drag-n-drop-tasks.md`, `editor-contextual-panels-tasks.md` et `editor-contextual-tool-panels-tasks.md`. Compléments relevés :

- `editor-material-tasks.md`, L360 (tâche 13, étape 3) : « Vérifier que `AssetSaver` peut écrire un `MaterialBase` — si nécessaire, ajouter le support dans `AssetSaver` (il attend un `ISerializable`, `MaterialBase` implémente déjà `ISerializable`). »
- `editor-workspace-layout-tasks.md`, L84 : le shell reste responsable du « dispatch vers le workspace actif ». L88-92 : « Un workspace d'édition décrit : son identifiant ; son layout par défaut ; les panneaux qu'il autorise ; la façon de binder son contexte au document actif. » L122 : « Créer un contrat minimal pour représenter un document éditable si nécessaire. » L354 (tâche 5.1) : « S'assurer que les boutons communs restent globaux. »
- Remarque : la section de `editor-contextual-panels-tasks.md` lui attribue le document `docs/editor/editor-workspace-layouts.md` ; l'original (tâche 5.2, L244-249) ne nomme aucun fichier, ce document est nommé par `editor-workspace-layout-tasks.md`.

## ADR de rattrapage

Décision de l'auteur du 2026-11-30 : une ADR `Proposed` par plan reprend ses lignes `SANS ADR (architecture/format/API/backend)`. Les lignes `SANS ADR (conduite de chantier)` ne deviennent pas des ADR.

| Plan | ADR | Lignes reprises |
|---|---|---|
| `demos-onboarding-tasks.md` | [ADR-0187](../decisions/0187-backfill-demos-onboarding.md) | 8 |
| `drag-n-drop-tasks.md` | [ADR-0188](../decisions/0188-backfill-drag-n-drop.md) | 9 |
| `editor-contextual-panels-tasks.md` | [ADR-0189](../decisions/0189-backfill-editor-contextual-panels.md) | 8 |
| `editor-contextual-tool-panels-tasks.md` | [ADR-0190](../decisions/0190-backfill-editor-contextual-tool-panels.md) | 7 |
| `editor-infinite-view-distance-tasks.md` | [ADR-0191](../decisions/0191-backfill-editor-infinite-view-distance.md) | 1 |
| `editor-material-tasks.md` | [ADR-0192](../decisions/0192-backfill-editor-material.md) | 7 |
| `editor-mouse-preferences-tasks.md` | [ADR-0193](../decisions/0193-backfill-editor-mouse-preferences.md) | 3 |
| `editor-remote-control-2-tasks.md` | [ADR-0194](../decisions/0194-backfill-editor-remote-control-2.md) | 11 |
| `editor-remote-control-tasks.md` | [ADR-0195](../decisions/0195-backfill-editor-remote-control.md) | 12 |
| `editor-workspace-layout-tasks.md` | [ADR-0196](../decisions/0196-backfill-editor-workspace-layout.md) | 6 |
