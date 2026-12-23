# Revue du système S28 — Shell de l'éditeur

- Date : 2026-12-23
- Commit lu : `df5e27c15`
- Objet : audit de revue du système S28, Shell de l'éditeur, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.51). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S28 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `58b202e54` (HEAD de la branche `xcasadio/docs-retrodocumentation-workflow-review`). Lecture seule, sans build, sans test, sans lancement de l'éditeur.

**Lu en entier :**
- `CasaEngine.Editor/Program.cs` (36 lignes), `CasaEngine.Editor/EditorAutomationOptions.cs` (445, analyse des options seulement), `CasaEngine.Editor/EditorAutomationOutcome.cs` (55).
- `CasaEngine.Editor/History/` : `EditorHistoryService.cs` (295), `EditorDirtyStateService.cs` (130), `EditorHistoryContext.cs` (38), `EditorHistoryContextKind.cs` (20), `EditorSavableDocument.cs` (38), `ModifiedDocuments.cs` (64), `ModifiedDocumentsGate.cs` (84), `ModifiedScreenCloseCoordinator.cs` (91), `ModifiedScreenCloseDecision.cs` (96), `ModifiedScreensExitCoordinator.cs` (103), `EditorDirtyStateChangeKind.cs` (10), `EditorDirtyStateChangedEventArgs.cs` (18), `EditorHistoryChangedEventArgs.cs` (19).
- Pile commune `CasaEngine.EditorServices/History/` : `EditorHistoryStack.cs` (184), `EditorCompositeCommand.cs` (40), `EditorHistoryTransactionScope.cs` (45).
- `CasaEngine.Editor/Workspaces/` : `EditorPanelDescriptor.cs` (20), `EditorPanelIds.cs` (28), `EditorPanelKind.cs` (6), `EditorPanelRegistry.cs` (34).
- `CasaEngine.Editor/Docking/EditorShellLayoutBuilder.cs` (89).
- `CasaEngine.Editor/Log/` : `LoggerEditor.cs` (128), `EditorDiagnosticsBuffer.cs` (41).
- `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs` (288).
- `CasaEngine.Editor/Runtime/` : `EditorPreferences.cs` (122), `EditorPreferencesSerializer.cs` (204), `EditorPreferencesStore.cs` (143).
- `CasaEngine.Editor/Controls/LogsPanel.cs` (392), `CasaEngine.Editor/Controls/EditorPreferencesPanel.cs` (178).
- `CasaEngine.Editor/Controls/Timeline/` : `TimelineModel.cs` (73), `TimelineViewState.cs` (17), `TimelineTickCalculator.cs` (52).
- `CasaEngine/Core/Logging/Logs.cs` (108).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` (12 191 lignes) : 60-892 (types internes, champs, constructeur, `Initialize`, `Dispose`, menus, `OnProjectLoaded`, début de `OnEditorAssetSaved`), 1199-1610 (présentation du projet, runtime, Play, scripts, dock host), 1952-1985, 2321-2620 (pile d'écran, Undo/Redo, Duplicate/Cut/Copy/Paste, rafraîchissements), 2631-3860 (Logs, préférences, registre de panneaux, panneau actif, lanceur, `SaveCurrentProject`, dispositions, fermeture, `OnExiting`, changement de projet, `ReleaseDocumentPanel`, contexte d'historique), 4001-4160 (panneaux contextuels), 4405-4466, 4612-4707, 5396-5580 (routes d'assets, ouverture d'un monde), 5857-5875, 5971-5981, 6158-6170, 6344-6400, 6567-7505 (états modifiés, sauvegardes par type, documents sauvables, titres), 7903-8362 (`Update`, raccourcis, sonde d'entrée), 8880-8939, 10880-11060 (instantanés et restauration de l'automation), 11355-11447 (diagnostics), 11896-12056 (`Draw`, `ExportPreviewAsPng`, `IsShortcutJustPressed`).
- `CasaEngine.Editor/Controls/Timeline/TimelineControl.cs` (1484) : 1-300, 1060-1180, 1390-1484. `TimelineRuler.cs` (290) : 55-170. `TimelineViewport.cs` (751) : 81-170, 668-700.
- Preuves d'usage hors périmètre : `Animation2dAssetInspectorPanel.cs:3235-3314, 490-500`, `Animation2dTimelineControl.cs:255-275`, `CutsceneActionMenu.cs:60-74`, `ContentContextMenu.cs:36-42, 78-84`, `EntitiesPanel.cs:316-324`, `UIScreenHierarchyPanel.cs:355-362`, `UIScreenInspectorPanel.cs:520-560`, `EditorSliderValueEditor.cs:60-100`, `AudioMixerPanel.cs:570-590`, `EditorProjectEffectService.cs:175-215`, `EditorShaderSourceHotReloadService.cs:155-180`, `UIScreenPreviewPanel.cs:940-960`, `MonoGameWindowInputSource.cs:17-65`, `EditorProjectAuthoringService.cs:150-176`, `EditorWorldWriter.cs:9-45`, `EditorAssetCatalogService.cs:78-96`, `CutsceneEditOperation.cs:18-58`.
- MGUI (preuve d'usage) : `MGDesktop.cs:635-638`, `DockLayoutModel.cs:1-60, 224, 276, 309-376`, `DockTabGroupNode.cs:193-227`, `MGDockHost.cs:1195-1260, 2733-2746, 2845-2866`, `DockLayoutSerializer.cs:14-30, 386-388` (par `rg`).
- Documents : fiche S28 (`retrodoc-audit-systems.md:951-985`), section S28 de `retrodoc-audit-existing-docs.md:290-305`, `docs/editor/editor-workspace-layouts.md` (en entier), audits `retrodoc-review-sprites.md` (D31), `retrodoc-review-ui-screens.md` (D1, D3, D9), `retrodoc-review-application-and-game-loop.md` (D20), liste des titres de `retrodoc-review-animation2d.md`, `retrodoc-review-cutscenes.md`, `retrodoc-review-input.md`.

## 1. Défauts de code

### D1 — Une erreur d'écriture pendant `Save` ou `Save Layout` fait planter l'éditeur
- Gravité : bloquant (plantage ; les modifications du monde non écrites sont perdues). Aussi contraire à AGENTS.md §9.10.
- Fichier : `CasaEngine.Editor/GameEditor.cs:2991-3033` (`SaveCurrentProject`), `GameEditor.cs:3155-3178` (`SavePersistedDockLayout`), appelants `GameEditor.cs:631`, `654`, `7977-7981`
- Symbole : `GameEditor.SaveCurrentProject`, `GameEditor.SavePersistedDockLayout`
- Preuve :
  - `GameEditor.cs:3022-3023` : `EditorProjectAuthoringService.SaveProject(_editorRuntime?.GameManager.CurrentWorld); EditorAssetCatalogService.Save();`, sans `try`.
  - `EditorProjectAuthoringService.cs:167` : `throw new InvalidOperationException("The current world does not have a file name and cannot be saved.");` ; `EditorAssetCatalogService.cs:93` : `using StreamWriter file = File.CreateText(fileName);`.
  - `GameEditor.cs:3172-3175` : `Directory.CreateDirectory(layoutDirectory);` puis `File.WriteAllText(layoutPath, ...)`, sans `try`.
  - `GameEditor.cs:7977-7981` : Ctrl+S appelle `SaveCurrentProject()` depuis `Update`.
- Faits :
  - Ni `SaveCurrentProject` ni ses appelants directs (menu File > Save, Ctrl+S) ne rattrapent d'exception. Seul `TrySaveProjectAndWorld` le fait (`GameEditor.cs:5563-5571`), pour les questions « enregistrer avant… ».
  - Les gestionnaires de MGUI n'ont pas de `catch` (`rg "catch"` sans résultat dans `MGButton.cs`, `MGContextMenu.cs`, `MGDesktop.cs`). L'exception sort de `Game.Run` et `Program.Main` la relance (`Program.cs:34`).
  - Les documents sont écrits avant le monde (`GameEditor.cs:3005-3017`) : ce qui est perdu, c'est l'état du monde et le reste de la session.
  - `SaveCurrentProject` écrit « Project saved » (`GameEditor.cs:3032`) même quand un document a échoué : les `TrySave<Kind>Document` rendent un `bool` que les `SaveDirty<Kind>` ignorent (`GameEditor.cs:6699-6769`).
- Hypothèses : un fichier en lecture seule, verrouillé ou un monde sans nom suffit à déclencher le plantage (non essayé).

### D2 — Au-delà de 100 entrées, annuler jusqu'au bout marque comme non modifié un document qui l'est encore
- Gravité : bloquant (perte de données : aucune question à la fermeture ni à la sortie)
- Fichier : `CasaEngine.EditorServices/History/EditorHistoryStack.cs:10, 39, 167-179`, `CasaEngine.Editor/History/EditorDirtyStateService.cs:12, 81, 99`
- Symbole : `EditorHistoryStack.PushExecutedCommand`, `EditorHistoryStack.CurrentRevision`, `EditorDirtyStateService.UpdateDirtyState`
- Preuve :
  - `EditorHistoryStack.cs:173-176` : `while (_undoStack.Count > _capacity) { _undoStack.RemoveFirst(); }`, avec `DefaultCapacity = 100` (ligne 10).
  - `EditorHistoryStack.cs:39` : `public long CurrentRevision => _undoStack.Last?.Value.Revision ?? 0;`.
  - `EditorDirtyStateService.cs:99` : `bool isDirty = state.CurrentRevision != state.SavedRevision;`.
- Faits :
  - Un document ouvert part de `SavedRevision = 0` et `CurrentRevision = 0` (entrée neuve).
  - Après 101 modifications, la première entrée (révision 1) est retirée sans être annulable. Annuler les 100 restantes vide la pile : `CurrentRevision` revient à 0, égal à `SavedRevision`.
  - Le document est alors déclaré non modifié alors qu'il garde la première modification. Le titre perd « * », et `GetModifiedDocumentTitles` (`GameEditor.cs:3428-3433`) ne le liste plus : fermeture, sortie et changement de projet ne demandent rien.
- Hypothèses : aucune.

### D3 — Fermer un document Animation2D garde son historique : rouvert, ses annulations visent l'ancien panneau disposé
- Gravité : bloquant (résultat faux : Undo et Redo agissent sur un objet fermé, et l'état modifié du document rouvert devient faux)
- Fichier : `CasaEngine.Editor/GameEditor.cs:3741-3753`, comparé à `GameEditor.cs:3618-3631` (sprite) et `5857-5865` (texture)
- Symbole : `GameEditor.ReleaseDocumentPanel`
- Preuve :
  - `GameEditor.cs:3747` : `_editorDirtyState.Remove(new EditorHistoryContext(EditorHistoryContextKind.Animation2d, panelId));`, sans `_editorHistory.Remove(...)` pour ce contexte. Toutes les autres branches appellent les deux, par exemple les lignes 3624-3625 pour le sprite.
  - `GameEditor.cs:6354` : `string panelId = $"{EditorPanelIds.Animation2dAssetDocumentPrefix}{documentId:N}";`, un identifiant stable par asset.
  - `Animation2dAssetInspectorPanel.cs:3285-3290` : `new EditorDelegateCommand(description, () => ApplyHistorySnapshot(after), () => ApplyHistorySnapshot(before))`. Les commandes capturent le panneau.
- Faits :
  - La pile `Animation2d` d'un document fermé reste dans `EditorHistoryService`. Rouvrir le même asset crée un nouveau panneau (`GameEditor.cs:6357-6362`) avec le même contexte (`SetHistoryContextId(panelId)`, ligne 6364), donc la même pile.
  - Undo applique alors un instantané au panneau disposé, pas au document affiché.
  - L'entrée d'état modifié a été retirée et repart de `CurrentRevision = 0`. Le premier Undo publie une révision non nulle : le document rouvert, identique au disque, s'affiche modifié.
- Hypothèses : `ApplyHistorySnapshot` sur un panneau disposé peut lever (ressources graphiques libérées) ; non vérifié.

### D4 — `SyncActiveEditorDocumentFromDockState` ignore les documents Sprite et rend le monde actif
- Gravité : bloquant (résultat faux : Undo, Redo, Save du document actif et menus visent le monde alors qu'un sprite est au premier plan), sous l'hypothèse d'ordre décrite plus bas
- Fichier : `CasaEngine.Editor/GameEditor.cs:4612-4707`, comparé à `GameEditor.cs:2824-2827`
- Symbole : `GameEditor.SyncActiveEditorDocumentFromDockState`
- Preuve :
  - La chaîne de `SyncActiveEditorDocumentFromDockState` teste écran, matériau, entité, particule, cutscene, Animation2D, clip, tile map, mixeur, aperçu, modèle statique, texture et son, puis finit par `ActivateWorldDocument();` (ligne 4706). Elle n'a pas de branche `TryGetSpriteAssetInspectorPanel`.
  - `OnDockHostActivePanelChanged` en a une : `else if (TryGetSpriteAssetInspectorPanel(panel.Id, out var spriteInspectorPanel)) { ActivateSpriteDocument(...); }` (lignes 2824-2827).
- Faits :
  - `SyncActiveEditorDocumentFromDockState` est appelée par Load Layout (3067), Reset Layout (3074) et à la fin de chaque `ReleaseDocumentPanel` (3784).
  - MGUI retire le panneau du modèle avant de lever `PanelRemoved` (`MGDockHost.cs:1207-1211`). `MutateModelSuspended` ne coupe que `LayoutChanged` (`MGDockHost.cs:2733-2745`), pas le `PropertyChanged` des groupes qui lève `ActivePanelChanged` (`MGDockHost.cs:2857-2866`).
- Hypothèses : en fermant un onglet dont le voisin est un sprite, le groupe passe le sprite au premier plan (`ActivePanelChanged`, donc `ActivateSpriteDocument`), puis `PanelRemoved` appelle `ReleaseDocumentPanel`, qui rend le monde actif. Que `DockTabGroupNode` change son `ActivePanelId` quand un panneau est retiré n'a pas été relu (`DockTabGroupNode.RemovePanel` fait seulement `Panels.Remove(panel)`, ligne 200).

### D5 — Le code de sortie de l'automation ne voit que les 256 dernières lignes de diagnostic
- Gravité : bloquant (résultat faux : une exécution en échec peut sortir avec le code 0), si une exécution dépasse 256 entrées
- Fichier : `CasaEngine.Editor/Log/EditorDiagnosticsBuffer.cs:11, 19-25`, `CasaEngine.Editor/EditorAutomationOutcome.cs:26-43`, `CasaEngine.Editor/GameEditor.cs:8907-8908`
- Symbole : `EditorDiagnosticsBuffer.Append`, `EditorAutomationOutcome.ComputeExitCode`
- Preuve :
  - `EditorDiagnosticsBuffer.cs:11` : `private const int MaxEntries = 256;` ; lignes 22-25 : `Entries.RemoveRange(0, Entries.Count - MaxEntries);`.
  - `GameEditor.cs:8908` : `EditorAutomationOutcome.ComputeExitCode(EditorDiagnosticsBuffer.GetEntriesSnapshot(), ...)`.
  - `EditorAutomationOutcome.cs:33-43` cherche les préfixes `"[Automation] Failed to "`, `"[Automation] Refused to "`, etc. dans ces seules entrées.
- Faits :
  - Une ligne d'échec suivie de plus de 255 entrées est retirée du tampon. Le code de sortie et le fichier de diagnostics (`GameEditor.cs:11383, 11440-11443`) ne la contiennent plus.
  - Le tampon reçoit aussi des entrées hors automation : ouverture d'assets, rechargements, compilation d'effets (`GameEditor.cs:884, 914, 961`, `EditorProjectEffectService.cs:182`).
- Hypothèses : le nombre d'entrées d'une exécution réelle (par exemple `--cutscene-edit-ops` long ou `--document-undo-smoke`) n'a pas été compté. L'exécution de l'automation relève de S32 ; le tampon relève de S28.

### D6 — Le shell ne cherche ses panneaux que dans l'arbre docké : flottants et masqués lui échappent
- Gravité : mineur (affichage faux ; voir les hypothèses)
- Fichier : `CasaEngine.Editor/GameEditor.cs:7356-7363`, `2872-2883`, `4090-4138`, et les `existingPanel = _dockHost?.LayoutModel?.FindPanelById(panelId)` des routes d'ouverture (lignes 5635, 5699, 5759, 5820, 5934, 6033, 6109, 6201, 6257, 6317, 6375, 6430, 6493, 6542)
- Symbole : `UpdateDockPanelTitle`, `ActivateDockPanel`, `EnsureContextualToolPanelPresent`, `EnsureContextualToolPanelAbsent`, les `TryOpen<Kind>Asset`
- Preuve :
  - `DockLayoutModel.cs:316` : `return RootNode?.FindNodeById(id);` ; `GetAllTabGroups` part aussi de `RootNode` (lignes 368-376). Les fenêtres flottantes sont dans une liste à part (`FloatingGroups`, ligne 224).
  - Le shell le sait ailleurs : `IsDockPanelPresent` ajoute `FindFloatingGroupOf` (`GameEditor.cs:2716`), et `FindDocumentPanelNode` parcourt flottants, masqués puis arbre (3523-3556).
- Faits :
  - Le titre d'un document flottant ou masqué n'est jamais mis à jour : la marque « * » n'apparaît ni ne disparaît.
  - `ActivateDockPanel` ne fait rien pour un panneau flottant.
  - Rouvrir l'asset d'un document flottant ne trouve pas le panneau et en docke un second, de même identifiant, dans la zone document (`DockOperation.DockAsTab`, par exemple ligne 6378).
  - Une timeline contextuelle flottante n'est pas retirée quand le document change (`EnsureContextualToolPanelAbsent`, 4129-4133). `EnsureContextualToolPanelPresent` en ajoute alors une seconde (4092-4096).
- Hypothèses : deux nœuds de même identifiant dans le dock peuvent fausser `ClosePanel` et le registre de panneaux de MGUI (non vérifié).

### D7 — Une disposition rechargée affiche « Panel unavailable » pour sept types de documents, même ouverts
- Gravité : mineur (en partie documenté dans `editor-workspace-layouts.md`, « Limites actuelles »)
- Fichier : `CasaEngine.Editor/GameEditor.cs:3078-3121`
- Symbole : `GameEditor.GetPanelContentFactory`
- Preuve : la fabrique connaît le registre, les écrans, les clips, les matériaux, les cutscenes, les entités, les tile maps et les mixeurs, puis `return () => CreateUnavailablePanelContent(panelId);` (ligne 3120).
- Faits :
  - Sprite, particule, Animation2D, son, texture, modèle statique et aperçu d'asset n'y figurent pas. Load Layout (`GameEditor.cs:3060-3069`) remplace donc leur onglet par le texte « The saved layout references a panel that is not registered in this editor build. » (3136), alors que le document est ouvert dans ses tables.
  - La limite documentée ne parle que des documents non recréés dans la session. Ici, même un document ouvert est perdu à l'écran.
  - À l'ouverture d'un projet, la disposition enregistrée est relue (`GameEditor.cs:1213`) : tous les onglets de documents de la session précédente deviennent ce texte.
- Hypothèses : aucune.

### D8 — Reset Layout ne remet que l'arbre docké, et retire les onglets des documents sans les fermer
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:3071-3076, 3292-3301`
- Symbole : `GameEditor.ResetDockLayout`, `GameEditor.ResetDockLayoutToDefault`
- Preuve :
  - `GameEditor.cs:3299` : `_dockHost.LayoutModel.RootNode = CreateDefaultDockLayout();`.
  - Le commentaire de `CloseAllDocumentsOfCurrentProject` le reconnaît : « a layout reset leaves documents in the tables without a tab, P11 » (3477-3478).
- Faits :
  - Les fenêtres flottantes et les panneaux masqués sont hors de `RootNode` (`DockLayoutModel.cs:224`, `_autoHideStore`). Le code lu ne les remet pas à zéro.
  - Les documents ouverts perdent leur onglet, mais restent dans les tables, l'historique et la liste des documents modifiés. Rien n'est demandé.
  - La disposition par défaut (`EditorShellLayoutBuilder.cs:309-368`) ne contient que World Viewport, Hierarchy, Toolbox, Inspector, Content Browser et Logs.
- Hypothèses : le contenu de MGUI, après remplacement de la racine, n'a pas été relu pour les fenêtres flottantes (`SyncFloatingWindows`, `MGDockHost.cs:2757`, seulement l'en-tête).

### D9 — Fermer le lanceur au démarrage laisse un éditeur sans menu et sans moyen d'ouvrir un projet
- Gravité : mineur
- Fichier : `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs:66-71`, `CasaEngine.Editor/GameEditor.cs:539-546, 1210, 1236-1244`
- Symbole : `ProjectLauncherWindow.Show`, `GameEditor.EnsureShellChromeInitialized`
- Preuve :
  - `ProjectLauncherWindow.cs:69` : `IsCloseButtonVisible = true`.
  - `GameEditor.cs:518` : « editor chrome is added only once a project has actually been opened ». La barre de menus est créée dans `EnsureShellChromeInitialized`, appelée seulement par `PresentLoadedProject` (1210).
- Faits : sans `--project`, le lanceur est la seule entrée (545). Une fois fermé par sa croix, `OpenProjectLauncher` n'est plus joignable : il n'est appelé que par les menus (628-629) et après un échec d'ouverture (2957, 2974).
- Hypothèses : aucune.

### D10 — Le lanceur garde les projets récents dans le dossier courant et avale ses erreurs
- Gravité : majeur (AGENTS.md §9.10, exception avalée en silence)
- Fichier : `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs:23, 252-280`
- Symbole : `ProjectLauncherWindow.LoadRecentProjects`, `ProjectLauncherWindow.SaveRecentProjects`
- Preuve :
  - Ligne 23 : `private const string RecentProjectsFile = "mostRecentProjects.json";`, un chemin relatif.
  - Lignes 264-267 : `catch { return new List<string>(); }` ; lignes 277-279 : `catch { }`.
- Faits :
  - Le fichier se lit et s'écrit dans `Environment.CurrentDirectory`. La liste change donc selon le dossier de lancement.
  - Un fichier illisible donne une liste vide, et une écriture refusée est perdue, sans message.
  - Autres écarts relevés dans le même fichier :
    - le chemin est inséré sans échappement dans le texte balisé de MGUI (`Path.GetFileName(path) + "\n[i]" + path + "[/i]"`, ligne 83) ;
    - chaque clic sur « New Project » ajoute un nouveau formulaire (lignes 106, 171-249) ;
    - le projet créé est ajouté aux récents avant sa création (lignes 238-242) ;
    - le nom n'est pas validé (caractères interdits).
- Hypothèses : aucune.

### D11 — Sans projet, la disposition et l'état de vue s'écrivent dans le dossier courant
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:3144-3153, 3163-3167, 3309-3322`
- Symbole : `GameEditor.GetCurrentProjectDirectory`, `GameEditor.GetPersistedLayoutPath`
- Preuve : ligne 3321 : `return Environment.CurrentDirectory;` quand aucun fichier de projet n'est ouvert.
- Faits : `GetPersistedLayoutPath` ne rend `null` que pour un dossier absent. Le repli existe toujours : le message « Cannot save editor layout because no project directory is available. » (3165) ne peut pas s'afficher, et `.casaeditor/` est créé dans le dossier de lancement.
- Hypothèses : le menu Windows n'existe qu'après l'ouverture d'un projet (D9). Seul `Dispose` (556) peut donc écrire sans projet, et seulement s'il existe un état de vue.

### D12 — Menus : entrées sans effet ou sans cible
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:628-629, 673, 686-690, 2441-2548`
- Symbole : `GameEditor.BuildMenuBar`, `GameEditor.BuildEditMenu`, `ExecuteDuplicate`, `ExecuteCopy`, `ExecuteCut`, `ExecutePaste`
- Preuve :
  - Ligne 673 : `item.Submenu.AddButton("About CasaEngine", _ => { });`.
  - Lignes 628-629 : « New Project » et « Open Project » appellent tous deux `OpenProjectLauncher()`.
  - Lignes 686-690 : Duplicate, Cut, Copy et Paste sont ajoutés sans `IsEnabled`, alors que Undo et Redo en ont un (680, 683).
- Faits :
  - Hors cutscene, les quatre commandes n'agissent que sur `_activeScreenPreviewPanel`, qui n'est pas remis à `null` quand un autre document devient actif (`ActivateWorldDocument`, 4405-4414).
  - Avec le monde actif, Ctrl+C (7965-7968) remplace donc le presse-papiers d'écran par un nœud du dernier écran ouvert (2484-2487).
  - Duplicate, Cut et Paste ne font rien hors écran : `TryGetActiveScreenCommandStack` refuse (2336-2340).
  - Le monde a sa propre duplication (`EntitiesPanel.cs:320`) que ni le menu ni Ctrl+D n'atteignent.
  - « New Project » ouvre le lanceur sur la liste des récents, pas sur le formulaire de création.
- Hypothèses : aucune.

### D13 — Historique : Undo annoncé réussi sans effet, refus muet pendant le Play, `Clear` qui défait une transaction ouverte
- Gravité : mineur
- Fichier : `CasaEngine.Editor/History/EditorHistoryService.cs:206-226`, `CasaEngine.EditorServices/History/EditorHistoryStack.cs:79-84, 155-160`, `CasaEngine.Editor/GameEditor.cs:2406-2428`
- Symbole : `EditorHistoryService.Undo`, `EditorHistoryService.Redo`, `EditorHistoryStack.Clear`
- Preuve :
  - `EditorHistoryService.cs:213-214` : `_activeStack.Undo(); return true;`, alors que `EditorHistoryStack.Undo` sort sans rien faire si `IsTransactionOpen` (ligne 81).
  - `EditorHistoryService.cs:208` : `if (IsSuspended || ...) return false;`, sans message, alors que `RefuseWhileSuspended` journalise (146).
  - `EditorHistoryStack.cs:157-160` : `Clear` appelle `CancelTransaction()`, qui rejoue `Undo` des commandes en attente (149-152).
- Faits :
  - Pendant une transaction ouverte (texte de l'Inspector d'écran, `UIScreenInspectorPanel.cs:535`), Edit > Undo est actif (`CanUndo`) et `TryUndo` rafraîchit les vues comme si l'annulation avait eu lieu (2414).
  - Ctrl+Z pendant le Play ne fait rien et ne dit rien.
  - Le commentaire de `EndGesture` dit qu'une pile vidée « has already dropped its transaction » (`EditorHistoryService.cs:177`). En réalité, `Clear` défait aussi les changements du geste.
- Hypothèses : aucune.

### D14 — Raccourcis globaux lus au clavier brut, même fenêtre inactive et sans regarder si MGUI les a traités
- Gravité : question
- Fichier : `CasaEngine.Editor/GameEditor.cs:426-430, 7929-7984, 8037-8046`
- Symbole : `GameEditor.Update`
- Preuve :
  - `GameEditor.cs:429` : `suppressKeyboardWhenInactive: false` ; `MonoGameWindowInputSource.cs:57-63` lit alors `Keyboard.GetState()` même fenêtre inactive.
  - `GameEditor.cs:7930` calcule `IsEditorShellCapturingKeyboard()` avant `_desktop.Update()` (8039), donc avec l'état du focus de la frame précédente.
  - `MGDesktop.cs:636-638` : le shell ne se tait que pour un menu contextuel, une fenêtre modale ou un champ de texte modifiable.
- Faits :
  - Un élément MGUI focalisé qui traite Ctrl+D, Ctrl+C et Ctrl+V lui-même, comme `TimelineControl` (`TimelineControl.cs:1430-1460`), n'empêche pas le shell de lancer aussi `ExecuteDuplicate`, `ExecuteCopy` et `ExecutePaste`.
  - Aujourd'hui, le cumul n'a pas d'effet double : la timeline de cutscene ne s'abonne ni à `DuplicateRequested` ni à `CopyRequested` ni à `PasteRequested` (`rg` sans résultat dans `Controls/Cutscenes/`), et la timeline Animation2D n'a pas de pile d'écran active.
  - La règle `.claude/rules/editor-mgui.md` ne dit rien de plus sur l'arbitrage des raccourcis.
- Hypothèses : si MonoGame rend sous Windows l'état réel du clavier quand la fenêtre n'a pas le focus, Ctrl+S tapé dans une autre application déclencherait la sauvegarde. Non vérifié dans les sources de MonoGame.

### D15 — Une option de ligne de commande inconnue ou mal formée est ignorée sans message
- Gravité : majeur (AGENTS.md §9.10, échouer tôt sur un usage développeur invalide)
- Fichier : `CasaEngine.Editor/EditorAutomationOptions.cs:152-418`
- Symbole : `EditorAutomationOptions.Parse`
- Preuve :
  - Le `switch (arg.ToLowerInvariant())` (157-415) n'a pas de `default`.
  - `--set-particle-property` (220-228), `--entity-index` (294-301), `--capture-delay` (390-397) et `--automation-timeout` (400-406) passent la valeur suivante même si elle est illisible.
  - Ligne 155 : `string next = index + 1 < args.Length ? args[index + 1] : string.Empty;`.
- Faits :
  - Une faute de frappe (`--projet`) ou une valeur mal formée n'est signalée nulle part. L'exécution part avec les valeurs par défaut ; pour `--set-...`, l'étape est simplement absente.
  - Une option à valeur suivie d'une autre option avale celle-ci (`--project --remote` donne `ProjectPath = "--remote"`). Seul `--cutscene-preview-input` se protège (376-380).
  - Une liste `--cutscene-preview-seek` invalide est jetée en entier, sans message (421-444).
- Hypothèses : aucune.

### D16 — `Program.Main` écrit `editor-automation-error.txt` pour tout plantage, et cette écriture peut masquer l'exception
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Program.cs:10-35`
- Symbole : `Program.Main`
- Preuve :
  - Lignes 18-20 : `: Path.Combine(Environment.CurrentDirectory, "editor-automation-error.txt");`.
  - Lignes 25 et 33 : `Directory.CreateDirectory(outputDirectory);` et `File.WriteAllText(outputPath, ...)` dans le `catch`, sans protection.
- Faits :
  - Un plantage hors automation écrit aussi ce fichier, au nom trompeur, dans le dossier de lancement.
  - Si l'écriture échoue (dossier protégé, chemin `--diagnostics-out` invalide), la nouvelle exception remplace l'originale, qui n'est ni écrite ni relancée.
  - `EditorAutomationOptions.Parse(args)` est hors du `try` (ligne 10). À la lecture, elle ne peut pas lever pour un `args` non nul.
- Hypothèses : aucune.

### D17 — Restauration des fichiers modifiés par l'automation : les cas où elle n'a pas lieu
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:551-558, 8896-8898, 8922-8924, 10993-11030, 11445`
- Symbole : `GameEditor.RestoreAutomationEditedFilesIfNeeded`, `GameEditor.Dispose`
- Preuve :
  - `GameEditor.cs:8896-8897` : `CaptureAutomationDiagnostics(); RestoreAutomationEditedFilesIfNeeded();`. `CaptureAutomationDiagnostics` écrit par `File.WriteAllText(outputPath, ...)` (11445) sans `try`.
  - `GameEditor.cs:556-558` : dans `Dispose`, `SavePersistedViewportViewState(); _remoteControl?.Dispose(); RestoreAutomationEditedFilesIfNeeded();`.
  - `GameEditor.cs:11001-11007` : les instantanés binaires (texture, modèle statique) sont réécrits sans le test `IsAutomationFileUnchangedSinceWrite` que les instantanés texte passent (11016-11019).
- Faits :
  - Si l'écriture des diagnostics lève, la restauration de la ligne 8897 est sautée. Elle est rattrapée par `Dispose`, puisque `using var game` (`Program.cs:13`) dispose avant le `catch`.
  - Elle n'a pas lieu si `SavePersistedViewportViewState` lève avant elle dans `Dispose` : `_worldViewportPanel?.CaptureViewState()` (3199) est hors de son `try`. Même chose si `_remoteControl.Dispose()` lève, ou si le processus est tué.
  - Une écriture qui lève au milieu de la boucle arrête la restauration des fichiers suivants. `_automationEditedFilesRestored` reste faux, et `Dispose` réessaie.
  - Un fichier binaire modifié par quelqu'un d'autre depuis l'écriture de l'automation est quand même écrasé. Un fichier texte, non.
  - `--save-project` ne restaure rien, volontairement (381-384).
  - `Dispose` écrit `viewport.editor.json` dans le projet même sous automation, sans instantané. La lecture de ce fichier est déjà relevée par `retrodoc-review-sprites.md`, D31.
- Hypothèses : aucune.

### D18 — Un fichier de préférences illisible ou d'une version future est écrasé à la première modification
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Runtime/EditorPreferencesStore.cs:52-77, 107-132`, `CasaEngine.Editor/Runtime/EditorPreferencesSerializer.cs:229-235, 175`
- Symbole : `EditorPreferencesStore.Load`, `EditorPreferencesStore.Flush`, `EditorPreferencesSerializer.TryRead`
- Preuve :
  - `EditorPreferencesStore.cs:53-54` : « an unreadable one gives the defaults with a warning and is left as it is until a preference changes ».
  - `EditorPreferencesSerializer.cs:234` : « known keys are read, others are ignored » ; ligne 175 : `[VersionKey] = EditorPreferences.CurrentVersion`.
- Faits :
  - Les erreurs sont bien signalées avec le chemin (`WarnWithPath`, ligne 136).
  - La première modification réécrit pourtant tout le fichier en version 1, avec les seules clés connues. Un fichier illisible, ou les clés d'une version plus récente, sont perdus sans copie de sauvegarde.
  - L'écriture pendant la fermeture passe par `Flush` dans `OnExiting` (`GameEditor.cs:3421`), seulement si la sortie n'est pas annulée. Une erreur d'écriture y est journalisée sans lever (`EditorPreferencesStore.cs:127-131`).
- Hypothèses : aucune.

### D19 — La règle de la timeline formate une chaîne par graduation majeure à chaque dessin
- Gravité : majeur (AGENTS.md §9.3, formatage de chaîne dans un chemin chaud)
- Fichier : `CasaEngine.Editor/Controls/Timeline/TimelineRuler.cs:55-130`, `CasaEngine.Editor/Controls/Timeline/TimelineTickCalculator.cs:8-16`
- Symbole : `TimelineRuler.DrawSelf`, `TimelineTickCalculator.FormatTimeLabel`
- Preuve :
  - `TimelineRuler.cs:120` : `string label = TimelineTickCalculator.FormatTimeLabel(timeSeconds, timeUnit, frameRate);`, dans la boucle des graduations de `DrawSelf`.
  - `TimelineTickCalculator.cs:12, 15` : `.ToString("0", ...)` et `.ToString("0.##", ...)`.
- Faits : chaque dessin de chaque timeline visible (Animation2D, cutscene) alloue une chaîne par graduation majeure visible. La règle ne met rien en cache.
- Hypothèses : le nombre de dessins par seconde de la règle (redessin à chaque frame ou seulement après invalidation) dépend de MGUI. Non vérifié.

### D20 — Exceptions avalées sans trace dans le shell
- Gravité : majeur (AGENTS.md §9.10, « ne jamais avaler une exception en silence »)
- Fichier : `CasaEngine.Editor/Controls/LogsPanel.cs:378-388`, `CasaEngine.Editor/GameEditor.cs:2527-2535`
- Symbole : `LogsPanel.CopyToClipboard`, `GameEditor.ExecutePaste`
- Preuve :
  - `LogsPanel.cs:384-387` : `catch { // clipboard access can fail in some environments; silently ignore }`.
  - `GameEditor.cs:2532-2535` : `catch { return; // invalid clipboard content }`.
- Faits :
  - « Copy all » et « Copy line » échouent sans message. Un collage d'écran refusé ne laisse aucune trace.
  - Les `catch` vides du lanceur sont en D10. Celui de `UIScreenPreviewPanel.CopyToClipboard` est déjà relevé par `retrodoc-review-ui-screens.md`, D9.
- Hypothèses : aucune.

### D21 — Panneau Logs : filtre exact, défilement forcé, re-projection entière
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/LogsPanel.cs:271-274, 337-366, 390-391`
- Symbole : `LogsPanel.PassesFilter`, `LogsPanel.AppendEntry`, `LogsPanel.RefreshList`
- Preuve :
  - Ligne 391 : `_activeFilter == null || entry.Verbosity == _activeFilter;`.
  - Lignes 357-359 : chaque entrée ajoutée appelle `ScrollToBottom()`.
  - Lignes 339-349 : `RefreshList` vide puis remplit `_visibleEntries` entrée par entrée.
- Faits :
  - Le filtre « Warning » n'affiche pas les erreurs : un seul niveau est montré.
  - Une nouvelle ligne ramène la liste en bas même si l'utilisateur lit plus haut.
  - À chaque découpe du journal (`EntriesTrimmed`, tous les 1 000 messages au-delà de 10 000, `LoggerEditor.cs:115, 200-203`), la vue filtrée est reconstruite par jusqu'à 9 000 `Add`. Chacun lève une notification de `ObservableCollection`.
  - Le journal est borné (`LoggerEditor.DefaultMaxEntries = 10_000`), sans verrou. Sa doc dit « Not thread-safe » (`LoggerEditor.cs:33`).
- Hypothèses : le coût réel des notifications pour `MGListBox` (reconstruction par élément ou en lot) n'a pas été relu.

### D22 — `EditorPanelRegistry` accepte deux descripteurs de même identifiant sans le signaler
- Gravité : mineur (AGENTS.md §9.10 pour une erreur de développeur)
- Fichier : `CasaEngine.Editor/Workspaces/EditorPanelRegistry.cs:10-18`
- Symbole : `EditorPanelRegistry` (constructeur)
- Preuve : `_descriptors[descriptor.Id] = descriptor;` (ligne 16).
- Faits : un doublon d'identifiant remplace le premier descripteur en silence. Le registre actuel (`GameEditor.cs:2719-2798`) n'a pas de doublon.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. `rg -i "psx|playstation|ps1|decomp"` ne trouve rien dans tout le périmètre lu (`GameEditor.cs`, `Program.cs`, `EditorAutomationOptions.cs`, `History/`, `Workspaces/`, `Docking/`, `Log/`, `ProjectLauncher/`, `Runtime/EditorPreferences*.cs`, `LogsPanel.cs`, `EditorPreferencesPanel.cs`, `Controls/Timeline/`, `CasaEngine.EditorServices/History/`).

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. J'ai cherché ce qui avance par frame au lieu du temps écoulé :
- les préférences écrivent sur une horloge `Stopwatch` (`EditorPreferencesStore.cs:139-142`) ;
- la sonde d'entrée écrit une ligne toutes les 30 frames (`GameEditor.cs:8281-8282`), mais c'est un diagnostic activé par `CASA_EDITOR_INPUT_PROBE` ;
- les attentes en frames de l'automation (`_automationSaveProjectFramesRemaining`, `_automationCutsceneOpWaitFrames`) relèvent de S32 et ne sont pas des fonctions de jeu.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — L'aiguillage par type de document est écrit au moins six fois, avec des divergences
- Fichiers et symboles : `GameEditor.cs`, `OnDockHostActivePanelChanged` (2801-2870), `SyncActiveEditorDocumentFromDockState` (4612-4707), `GetPanelContentFactory` (3078-3121), `TryGetSavableDocument` (7005-7055), `CollectSavableDocuments` (7060-7123), `CollectOpenDocumentPanelIds` (3503-3519), `ReleaseDocumentPanel` (3564-3786). Mêmes listes par type dans `Update` (7995-8186), `Draw` (11925-11971) et `HookViewportInputCoordination` (2904-2941).
- Preuve :
  - chaque méthode enchaîne `TryGet<Kind>...(panelId, out var ...)` pour les quatorze types ;
  - les listes ne sont pas les mêmes : Sprite manque à `SyncActiveEditorDocumentFromDockState` (D4) ; sept types manquent à `GetPanelContentFactory` (D7) ; `Animation2d` manque à l'`_editorHistory.Remove` de `ReleaseDocumentPanel` (D3).
- Ce qu'ils ont en commun : retrouver le panneau d'un identifiant et lui appliquer l'action de son type.
- Appelants : le dock host (`ActivePanelChanged`, `PanelRemoved`, `PanelClosing`), Load Layout et Reset Layout, les questions de sauvegarde, le changement de projet.
- Systèmes qui en dépendent : S28, et tous les éditeurs d'assets (S06 à S24) qui ouvrent un document.
- Piste : une table unique par type de document (fabrique, activation, libération, sauvegarde) supprimerait les divergences. À trancher par l'auteur.

### X2 — La duplication d'un nœud d'écran est écrite deux fois dans `GameEditor`
- Fichiers et symboles : `GameEditor.ExecuteDuplicate` (2441-2468) et le gestionnaire `_screenHierarchyPanel.NodeDuplicateRequested` (1963-1978).
- Preuve : les deux font `DuplicateNodeCommand.CanDuplicate(...)`, `TryGetActiveScreenCommandStack(out var commandStack)`, `new DuplicateNodeCommand(...)`, `commandStack.Execute(...)`, `RefreshScreenPanelsAfterCommand()`, puis `_screenSelection.Select(...CreatedNode.Id)`.
- Ce qu'ils ont en commun : tout le traitement. Seule la source du nœud diffère : la sélection pour le premier, l'argument de l'événement pour le second.
- Appelants : menu Edit > Duplicate et Ctrl+D (`GameEditor.cs:686, 7961-7964`) ; menu contextuel « Duplicate » de `UIScreenHierarchyPanel` (`UIScreenHierarchyPanel.cs:359-362`).
- Systèmes qui en dépendent : S28 et l'éditeur d'écrans.
- Piste : une méthode partagée qui prend le document et l'identifiant du nœud.

### X3 — Treize sauvegardes par type presque identiques, avec leurs tests d'état et leurs titres
- Fichiers et symboles : `GameEditor.TrySave<Kind>Document` (6784-7001), `SaveDirty<Kind>` (6699-6769), `Is<Kind>DocumentModified` (7378-7419), `Get<Kind>DocumentTitle` (7421-7499), `Create<Kind>SavableDocument` (7128-7190), `TryGet<Kind>InspectorPanelId` (6624-6697).
- Preuve : la même forme partout : `if (!Is<Kind>DocumentModified(...)) return true;`, puis `TrySaveLoadedAsset(out string errorMessage...)`, `WarnSaveFailed`, `MarkSaved`, `UpdateDockPanelTitle`, `Logs.WriteInfo`. Le commentaire des lignes 6771-6774 décrit ce contrat commun.
- Ce qu'ils ont en commun : le contrat. Les écarts sont voulus et commentés : `force: true` pour matériau, sprite, particule et Animation2D ; le mixeur et la cutscene marquent eux-mêmes leur contexte.
- Appelants : `SaveCurrentProject`, `EditorSavableDocument` (questions de fermeture, de sortie et de changement de projet).
- Systèmes qui en dépendent : S28 et les éditeurs d'assets.
- Piste : une interface « document sauvable » portée par les panneaux réduirait ce code.

### X4 — Deux journaux en mémoire : `LoggerEditor` et `EditorDiagnosticsBuffer`
- Fichiers et symboles : `Log/LoggerEditor.cs` (`LogEntry`, `LoggerEditor`), `Log/EditorDiagnosticsBuffer.cs` (`DiagnosticEntry`, `EditorDiagnosticsBuffer`).
- Preuve :
  - `LogEntry` : `Timestamp`, `Verbosity`, `Message` (`LoggerEditor.cs:12-16`) ;
  - `DiagnosticEntry(DateTime Timestamp, LogVerbosity Verbosity, string Message)` (`EditorDiagnosticsBuffer.cs:6`) ;
  - bornes de 10 000 et de 256 entrées ; le second a un verrou, le premier n'en a pas.
- Ce qu'ils ont en commun : garder les derniers messages horodatés par niveau. Le premier est alimenté par `Logs` et affiché par le panneau Logs. Le second est alimenté à part par `EditorDiagnosticsBuffer.Append`, lu par l'automation et `logs.read`. Un message envoyé à l'un n'apparaît pas dans l'autre : `LogDocumentsAbandonedByAutomatedExit` écrit dans les deux (`GameEditor.cs:3438-3440`).
- Appelants : `Logs.AddLogger(_loggerEditor)` (`GameEditor.cs:486`), `LogsPanel`, `AppendEditorLogDiagnostics` (11355-11372) ; une cinquantaine d'appels à `EditorDiagnosticsBuffer.Append` (`rg`).
- Systèmes qui en dépendent : S28, S32.
- Piste : un seul journal, avec une catégorie « diagnostic », éviterait les messages présents d'un seul côté et la borne de D5.

### X5 — La question « enregistrer avant de perdre les modifications ? » est écrite trois fois
- Fichiers et symboles : `ModifiedScreensExitCoordinator` (sortie), `ModifiedDocumentsGate` (changement de projet), `GameEditor.AskSaveBeforeOpeningWorld` avec `_worldOpenQuestionPending` (5535-5557). S'y ajoute `ModifiedScreenCloseCoordinator`, par panneau.
- Preuve :
  - les trois tiennent un drapeau « question en attente » (`_questionPending`, `ModifiedScreensExitCoordinator.cs:23` et `ModifiedDocumentsGate.cs:14` ; `_worldOpenQuestionPending`, `GameEditor.cs:154`) ;
  - les trois appellent `ModifiedScreenCloseDecision.ApplyAnswer`, puis l'action si `ShouldProceed`.
- Ce qu'ils ont en commun : demander, attendre la réponse asynchrone, enregistrer, puis continuer. Seule la sortie a la reprise « `_exitConfirmed` ».
- Appelants : `OnExiting` (3413-3425), `QueueProjectOpen` et `QueueProjectCreate` (2944-2977), `OpenWorldAsset` (5493-5497).
- Systèmes qui en dépendent : S28 (ADR-0041, ADR-0143 cités par le code).
- Piste : `ModifiedDocumentsGate` couvre déjà le cas du monde ; la question d'ouverture de monde pourrait le réutiliser.

### 3.2 Candidats

### C1 — Couper, copier, coller : quatre presse-papiers séparés
- Fichiers et symboles :
  - menu Edit (`GameEditor.cs:688-690`, `_nodeClipboard`, ligne 282) ;
  - menu d'action de cutscene (`CutsceneActionMenu.cs:60-74`) ;
  - presse-papiers de cutscene (`CutsceneClipboard`, `GameEditor.cs:250`) ;
  - menu contextuel du Content Browser (`ContentContextMenu.cs:39-40, 81-82`, `_clipboardPaths` dans `ContentBrowserPanel.cs:199`) ;
  - timeline Animation2D (`Animation2dTimelineControl.cs:259-265`).
- Preuve : le menu Edit et le menu d'action de cutscene appellent les mêmes méthodes du document (`CutSelectedAction`, `CopySelectedAction`, `PasteAction` ; `GameEditor.cs:2494, 2474, 2519` et `CutsceneActionMenu.cs:62-72`).
- Constat :
  - pour la cutscene, ce n'est pas un doublon de code, le traitement est partagé ;
  - les autres cibles diffèrent (nœuds d'écran en XAML, fichiers, clés d'animation), et chacune a son presse-papiers ;
  - rien n'est commun au niveau de la fonction, et Ctrl+C dans le monde écrase le presse-papiers d'écran (D12).
- Systèmes qui en dépendent : S28, S22, S31, S16, éditeur d'écrans.
- Piste : doublon de besoin plus que de code. Un service de presse-papiers typé est à décider par l'auteur.

### C2 — Dupliquer : cinq traitements pour cinq cibles
- Fichiers et symboles :
  - `EntitiesPanel.DuplicateEntity` (`EntitiesPanel.cs:320`) ;
  - les deux duplications de nœud d'écran (X2) ;
  - `ContentContextMenu` « Duplicate » (`ContentContextMenu.cs:80`) ;
  - `TimelineControl.TryDuplicateSelectedItem` (`TimelineControl.cs:1074-1093`).
- Preuve : les cibles diffèrent (entité, nœud d'écran, fichier, élément de timeline). Seule la duplication d'écran est écrite deux fois (X2).
- Systèmes qui en dépendent : S29, S31, S28 et ses timelines.
- Piste : pas de doublon de code hors X2. À noter : Edit > Duplicate n'atteint pas la duplication d'entité (D12).

### C3 — `Animation2dTimelinePanel` et `CutsceneTimelinePanel`, deux panneaux autour de la timeline commune
- Fichiers et symboles : `Controls/Animation2dTimelinePanel.cs`, `Controls/CutsceneTimelinePanel.cs` (non lus), sur `Animation2dTimelineControl : TimelineControl` (`Animation2dTimelineControl.cs:15`) et `CutsceneTimelineControl : TimelineControl` (`CutsceneTimelineControl.cs:35`).
- Preuve : les deux contrôles dérivent de `TimelineControl`. La « troisième timeline » de la fiche est leur base commune, pas une copie.
- Systèmes qui en dépendent : S16, S22.
- Piste : le doublon de contrôle est écarté. Celui des deux panneaux reste ouvert, faute de les avoir lus.

## 4. Réponses aux points de la fiche S28

1. Marqueurs (TODO, FIXME, HACK, XXX) : aucun dans le périmètre lu (`rg` sans résultat).
2. Fonctionnalité partielle `GameEditor.cs:673` (« About CasaEngine » vide) : confirmé, D12. La fiche ne relevait pas les autres entrées sans cible : New Project identique à Open Project, Duplicate/Cut/Copy/Paste hors écran et cutscene (D12).
3. Mentions PSX établies (« rien ») : confirmé, aucune (section 2.1).
4. Soupçons PSX (« rien ») : confirmé, aucun (section 2.2).
5. Doublon candidat couper/copier/coller : écarté pour la cutscene (traitement partagé). Laissé ouvert comme doublon de besoin pour les autres (C1).
6. Doublon candidat dupliquer : écarté sauf la duplication d'écran, écrite deux fois dans le shell (X2, C2).
7. Doublon candidat des trois timelines : écarté pour les contrôles, qui dérivent tous deux de `TimelineControl`. Ouvert pour les deux panneaux non lus (C3).
8. Menus (fiche, lignes 622-712) : relus en entier. Undo et Redo portent la description par `BuildHistoryMenuLabel` (714-715), calculée à l'ouverture du menu (`ItemsFactory = BuildEditMenu`, 643). La case « Remote Control » ne fait rien si `_remoteControl` est nul (698-701). Ce cas ne se produit pas : le menu n'existe qu'après la création du runtime (1202, 1210, 1303).
9. Disposition `layout.editor.json` (129-130, 3144-3152) : confirmé. L'écriture n'est faite que par Windows > Save Layout (654, 3055-3058), jamais à la fermeture. Écriture non protégée : D1. Fichier absent : avertissement « No persisted editor layout was found. » si demandé, sinon disposition par défaut (1213-1216, 3260-3268). Fichier illisible ou de version inconnue : `catch` qui journalise avec le chemin (3285-3288). MGUI refuse une version autre que « 2.0 » (`DockLayoutSerializer.cs:386-388`).
10. Reset Layout : ne remet que l'arbre docké (D8).
11. `viewport.editor.json` (3188) : écrit à chaque `Dispose`, lu seulement avec la disposition. Déjà relevé : `retrodoc-review-sprites.md`, D31 (non recopié). Écriture sous automation : D17.
12. Lanceur (545, 2896) : titre « Open a project » (ligne 68) et bouton « New Project » (107) confirmés. Autres libellés lus : « Recent Projects », « Open Selected », « Browse », « Name: », « Path: », « Cancel », « Create », « File Not Found », « Validation », « Error ». Messages « Failed to open project: ... » et « Failed to create project: ... » confirmés (2957, 2974). Défauts : D9, D10.
13. Build Scripts : appelle `RebuildScriptsNow` (633, 1425-1446), refusé pendant le Play avec un avertissement. `EditorShaderSourceHotReloadService.cs` n'est lu qu'aux lignes 155-180.
14. `Program.Main` et `editor-automation-error.txt` : confirmé. Défaut : D16.
15. Options de ligne de commande (`switch`, lignes 159-412) : les 42 options de la fiche sont présentes. Défaut : D15. `--open-asset`, `--project` et `--remote` ne comptent pas dans `HasAutomation` (110-146) : un `--open-asset` seul n'est pas une exécution automatisée.
16. Historique (`EditorHistoryService`), « lu par recherche ciblée » : lu en entier, avec la pile commune.
    - Transactions imbriquées : refusées par `InvalidOperationException` (`EditorHistoryStack.cs:55-58`). Un geste rejoint une transaction déjà ouverte au lieu d'en ouvrir une (`EditorHistoryService.cs:124-129`).
    - `RefuseWhileSuspended` journalise un avertissement par refus. Undo et Redo, eux, sont refusés sans message (D13).
    - Fermeture d'un document : historique et état retirés, sauf Animation2D (D3).
    - Changement de projet : `ClearAll` des deux services (`GameEditor.cs:730-731`), après la fermeture des documents (2949).
    - État modifié après sauvegarde puis annulation : correct (révision enregistrée comparée à la révision courante), sauf au-delà de 100 entrées (D2).
    - Le D1 de `retrodoc-review-ui-screens.md` vient des commandes d'écran, pas de la pile commune : `Redo` rejoue `Execute` (`EditorHistoryStack.cs:103`), ce qui est le contrat attendu.
17. Sortie et changement de projet avec modifications : une seule question liste tous les documents modifiés et le monde (3428-3433, 3443-3448, 3470-3475). Cas où rien n'est demandé :
    - automation active : la sortie journalise les documents abandonnés (3435-3441) ;
    - document que le compteur croit non modifié (D2, D3) ;
    - documents sans sauvegarde (tile map, clip, aperçu), qui n'ont rien à enregistrer selon `IsDocumentAskedBeforeClose` (3350-3353) ;
    - une seconde demande pendant qu'une question attend est ignorée en silence (`ModifiedDocumentsGate.cs:42-45`).
18. Préférences : fichier absent, valeurs par défaut sans message. Fichier illisible, valeurs par défaut avec avertissement et chemin. Version inconnue, avertissement et lecture des clés connues. Écriture pendant la fermeture par `Flush` dans `OnExiting`. Défaut : D18.
19. Raccourcis globaux : D14. Aucun conflit actif relevé avec les raccourcis des documents. La saisie de texte est protégée par `ShouldCaptureGameplayInput` (`MGDesktop.cs:636-638`).
20. Chemins chauds du shell : `Update` et `Draw` parcourent les tables par `foreach` sur `Dictionary<,>.ValueCollection`, dont l'énumérateur est une structure : pas d'allocation relevée. Les chaînes de `CreateEditorPerformanceContext` et de la sonde d'entrée ne sont construites que si la sonde est active (7911-7914, 8263-8266). Panneau Logs : pas de formatage par frame, mais une re-projection à chaque découpe (D21). Règle de timeline : D19.
21. Journal : borné (10 000 et 256), voir D5 et D21. `LoggerEditor` n'est pas protégé pour plusieurs threads. Les rappels de `FileSystemWatcher` lus (shaders, écrans, effets du projet) passent par `EditorDiagnosticsBuffer`, qui a un verrou, ou par un drapeau sous verrou. L'accès concurrent à `Logs` est déjà relevé : `retrodoc-review-application-and-game-loop.md`, D20.
22. Restauration des fichiers de l'automation (8896, 11001) : D17.
23. Documents existants (une ligne, non audités) : `editor-workspace-layouts.md` (lignes 10-14) annonce une « status bar » dans le shell, mais `rg -i "statusbar|status bar"` ne trouve rien dans `GameEditor.cs`.
24. Titres des panneaux de document (fiche, lignes 3859-3989, « non lus ») : lus aux lignes 7365-7505. La marque « * » vient de `Is<Kind>DocumentModified`. Le clip et la tile map n'en ont pas (7491-7499), ce qui est cohérent avec leur absence de sauvegarde.

## 5. Rattachements (P21)

- `GameEditor.cs:5038-5395` (création d'assets de particules et presets `CreateFireLoopEmitterPreset`, `CreateSmokePuffEmitterPreset`, `CreateSparkBurstEmitterPreset`) irait mieux avec les particules (S19). Le shell n'en a besoin que pour l'entrée de menu du Content Browser (`GameEditor.cs:1598`).
- `GameEditor.cs:12000-12044` (`ExportPreviewAsPng`) et `12052-12177` (`OnScreenNodeMoveRequested`, `OnScreenNodeResizeRequested`) appartiennent à l'éditeur d'écrans. `ExportPreviewAsPng` est déjà audité par `retrodoc-review-ui-screens.md`, D3.
- `Controls/Timeline/` n'a que deux utilisateurs, Animation2D (S16) et cutscene (S22). Le garder en S28, comme contrôle générique, se tient.
- `EditorDiagnosticsBuffer` sert surtout à l'automation et au pilotage à distance (S32, code de sortie et `logs.read`). Il est dans `Log/`, mais sa borne (D5) touche surtout S32.
- `ModifiedScreenCloseDecision`, `ModifiedScreenCloseCoordinator` et `ModifiedScreensExitCoordinator` portent « Screen » dans leur nom mais servent à tous les documents. Leur code le dit (`ModifiedScreenCloseCoordinator.cs:7-8`, `ModifiedScreensExitCoordinator.cs:7-8`). Ce n'est pas un rattachement, seulement un nom trompeur.

## 6. Limites de lecture

- `GameEditor.cs` n'est pas lu en entier. Restent non lus :
  - 892-1198 (rechargements à chaud après sauvegarde) ;
  - 1610-1951 et 1987-2320 (fabriques de contenu Hierarchy, Inspector, Toolbox, relevant de S29 et des éditeurs d'assets) ;
  - 3860-4000 (création des nœuds de document) ;
  - 4160-4404 et 4467-4611 (activation des autres documents) ;
  - 4708-5395 (vues, création d'assets) ;
  - 5580-6566 (routes d'ouverture par type, sauf 6344-6400 et les lignes `FindPanelById` relevées) ;
  - 7505-7902 (chargements, sélection) ;
  - 8362-8880 et 8939-10880 (automation, S32) ;
  - 11060-11355 et 11447-11895.
- `GameEditor.Remote.cs` et `GameEditor.DocumentUndoSmoke.cs` ne sont pas lus (S32).
- `Controls/Timeline/` est lu en partie. Non lus :
  - `TimelineControl.cs` 300-1060 et 1180-1390 ;
  - `TimelineViewport.cs` hors 81-170 et 668-700 (en particulier `DrawItems`) ;
  - `TimelineRuler.cs` hors 55-170 ;
  - `TimelineTrackHeaderPanel.cs`, `TimelineHitTest.cs`, `TimelineVerticalScroll.cs`, `TimelineViewTransform.cs`, `TimelineCornerHeader.cs`, `TimelineHorizontalScrollBar.cs`, `TimelineControlMetrics.cs`, `TimelineHitTestResult.cs`, `TimelineTimeUnit.cs` ;
  - les dossiers `Editing/`, `Menu/`, `Playback/` et `Rendering/` (357 lignes).
- `Animation2dTimelinePanel.cs`, `CutsceneTimelinePanel.cs` et `CutsceneTimelineControl.cs` ne sont pas lus (C3).
- MGUI n'est lu qu'aux lignes citées. Restent non vérifiés :
  - l'effet d'un retrait de panneau sur `ActivePanelId` (D4) ;
  - le sort des fenêtres flottantes après le remplacement de `RootNode` (D8) ;
  - l'effet de deux panneaux de même identifiant (D6) ;
  - le coût des notifications de `MGListBox` (D21).
- Le comportement de `Keyboard.GetState()` de MonoGame quand la fenêtre est inactive n'est pas vérifié (D14).
- Les absences d'appelant sont établies par `rg` seulement. Je n'ai utilisé ni CodeGraph ni Serena. L'absence d'un résultat `rg` n'est pas une preuve absolue.
- Aucun build, aucun test et aucun lancement de l'éditeur n'ont été faits, conformément à la consigne. Les tests `CasaEngine.Tests/Editor/` n'ont pas été relus.

## 7. Décompte

- Défauts (D) : 22 (5 bloquants, 4 majeurs, 12 mineurs, 1 question)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 5
- Doublons candidats (C) : 3
- Défauts ajoutés le 2026-12-23, partie 8 (D23 à D26) : 4 (2 majeurs, 2 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.52), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `0d0ff91b6`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Précision de l'audit, D13 : la commande distante `history.undo` répond `done: true` dans le même cas (transaction ouverte de l'Inspector d'écran). `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs:382-405` teste `stack.CanUndo`, appelle `stack.Undo()` puis `call.Succeed(new { done = true, description })`, alors que `EditorHistoryStack.Undo` sort sans rien faire si une transaction est ouverte. Le cas a été observé pendant le rejeu du tutoriel des écrans d'UI (tâche 4.46) ; preuve relue à `0d0ff91b6`.
- Origine de D26 : ce défaut vient de la vérification de `docs/architecture/overview.md` (tâche 4.63) ; sa preuve a été relue à `ccaa3ad81` par un `doc-verifier` en opus.
- Correction de citation, D22 : l'affectation `_descriptors[descriptor.Id] = descriptor;` est à la ligne 17 de `EditorPanelRegistry.cs`, pas à la ligne 16. Le fait décrit par D22 est inchangé.

### D23 — Edit > Cut et Ctrl+X hors écran écrasent le presse-papiers de nœuds
- Gravité : mineur (presse-papiers d'écran perdu sans action visible)
- Fichier : `CasaEngine.Editor/GameEditor.cs:2490-2513`
- Symbole : `GameEditor.ExecuteCut`
- Preuve : `GameEditor.cs:2498` appelle `ExecuteCopy();` avant tout contrôle du document actif. `TryGetActiveScreenCommandStack` ne refuse qu'ensuite (`:2505`, `:2336-2340`).
- Faits : quand le document actif n'est ni un écran ni une cutscene et qu'un nœud du dernier écran ouvert est sélectionné, Cut ou Ctrl+X remplace `_nodeClipboard` par ce nœud sans rien couper. D12 dit au contraire que « Duplicate, Cut et Paste ne font rien hors écran ».
- Hypothèses : aucune.

### D24 — La zone des pistes de la timeline alloue un contexte de rendu et résout la police à chaque dessin
- Gravité : majeur (AGENTS.md §9.3, allocation dans un chemin chaud de dessin)
- Fichier : `CasaEngine.Editor/Controls/Timeline/TimelineViewport.cs:173-191, 255-261`
- Symbole : `TimelineViewport.DrawItems`, `TimelineViewport.TryResolveFont`
- Preuve :
  - `TimelineViewport.cs:183` : `TimelineRenderContext context = new() { … };`. `TimelineRenderContext` est une classe (`Rendering/TimelineRenderContext.cs:8`, `public sealed class`).
  - `TimelineViewport.cs:182` : `TryResolveFont(...)` à chaque appel. La ligne 258 appelle `textEngine.ResolveFont(new FontSpec(...))`, qui rend un `ResolvedFont` (classe, `MGUI.Shared/Text/ResolvedFont.cs:10`).
- Faits : chaque dessin de la zone des pistes de chaque timeline visible (Animation2D, cutscene) alloue un `TimelineRenderContext`. La règle (`TimelineRuler.cs:90, 152`) et les en-têtes de pistes (`TimelineTrackHeaderPanel.cs:361`) résolvent aussi la police à chaque dessin. D19 ne couvre que les chaînes de la règle.
- Hypothèses : que `ResolveFont` alloue ou rende un objet en cache n'a pas été lu dans MGUI. Le nombre de dessins par seconde dépend de MGUI (comme pour D19).

### D25 — Le survol de la timeline alloue un résultat de hit-test à chaque mouvement du pointeur
- Gravité : majeur (AGENTS.md §9.3, allocation dans un chemin chaud d'input)
- Fichier : `CasaEngine.Editor/Controls/Timeline/TimelineViewport.cs:555-570, 635-654`, `CasaEngine.Editor/Controls/Timeline/TimelineHitTest.cs:96, 117, 215, 226, 249, 258`
- Symbole : `TimelineViewport.OnMouseMovedInside`, `TimelineViewport.HitTestAt`, `TimelineHitTest.HitTestTrack`, `TimelineHitTest.HitTestTrackPrecise`
- Preuve :
  - `TimelineViewport.cs:569` : `HitTestAt(layoutPosition, layoutBounds, timeAreaBounds, lane).Item`, à chaque mouvement au-dessus d'une piste.
  - Chaque chemin de `TimelineHitTest` fait `return new TimelineHitTestResult { … }`. `TimelineHitTestResult` est une classe (`TimelineHitTestResult.cs:17`, `public sealed class`).
- Faits : chaque mouvement du pointeur au-dessus d'une piste, hors glisser, alloue un objet, même quand l'item survolé ne change pas (la sortie anticipée de la ligne 572 vient après l'appel). L'infobulle n'est reconstruite qu'au changement d'item.
- Hypothèses : aucune.

### D26 — `CasaEngine.Editor` ouvre ses internes à un assembly `CasaEngine.SimpleEditor` qui n'existe plus
- Gravité : mineur (attribut mort, sans effet tant qu'aucun assembly ne porte ce nom ; tout assembly non signé qui prendrait ce nom recevrait l'accès aux types `internal` de l'éditeur)
- Fichier : `CasaEngine.Editor/InternalsVisibleTo.SimpleEditor.cs:3`
- Symbole : `[assembly: InternalsVisibleTo("CasaEngine.SimpleEditor")]`
- Preuve : aucun des 42 `.csproj` du dépôt, sous-modules compris, ne s'appelle `CasaEngine.SimpleEditor` ni ne porte cet `AssemblyName`, et aucune des deux solutions ne le déclare (`CasaEngine.Editor.MonoGame.sln:6-58`, `CasaEngine.MonoGame.sln:6-44`). La recherche textuelle de `SimpleEditor` hors `docs/` ne trouve que ce fichier.
- Faits : le projet a existé. `docs/decisions/0178-backfill-architecture-editor-refacto.md:24` dit que « `EditorServices`, `Editor` and `SimpleEditor` no longer define `EDITOR` », et `docs/audits/editor-input-routing-validation.md:11` builde `CasaEngine.SimpleEditor/CasaEngine.SimpleEditor.csproj`, aujourd'hui absent. `docs/architecture/world-editing.md:27` cite ce projet comme un consommateur de `EditorWorldOperations`.
- Hypothèses : reliquat de la suppression du projet ; l'auteur décide de le retirer ou de le garder.
