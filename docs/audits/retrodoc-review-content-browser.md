# Revue du système S31 — Content Browser

- Date : 2026-12-23
- Commit lu : `76fcbb6ca`
- Objet : audit de revue du système S31, Content Browser, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.57). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S31 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `HEAD` de la branche `xcasadio/docs-retrodocumentation-workflow-review` (dernier commit `df5e27c15`). Outils : Read et `rg` ; ni Serena ni CodeGraph. Aucun build, aucun test, aucun lancement.

**Lu en entier :**
- `CasaEngine.Editor/Controls/ContentBrowserPanel.cs` (2640 lignes).
- `CasaEngine.Editor/ContentBrowser/` : `ContentBrowserConfig.cs` (27), `ContentBrowserEvents.cs` (21), `ContentBrowserItemQuery.cs` (65), `ContentItemDisplay.cs` (100), `Controls/ContentContextMenu.cs` (120), `Controls/InlineRenameOverlay.cs` (273), `Models/ContentItem.cs` (269), `Models/ContentItemType.cs` (23), `Services/ContentBrowserTrashService.cs` (148), `Services/FileOperationService.cs` (1345), `Services/FileSystemScanner.cs` (107), `Services/ParticleSceneThumbnailRenderer.cs` (394), `Services/ReversibleFileOperation.cs` (40), `Services/SpriteSceneThumbnailRenderer.cs` (387), `Services/ThumbnailCache.cs` (439), `Views/DetailView.cs` (308), `Views/GridView.cs` (594), `Views/IContentView.cs` (26).
- `CasaEngine.Editor/Controls/AssetPreviewPanel.cs` (932).
- ADR-0184, ADR-0238, ADR-0143 (en entier) ; ADR-0307 (section Decision).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` (12191) : 1215-1230, 1588-1609 (`GetOrCreateContentBrowserContent`, menu du dossier), 4820-4860 (`OnContentBrowserFileOpened`, début de `CreateSoundAssetInFolder`), 5410-5460 (`InvalidateSavedSpriteThumbnail`, `TryOpenEditorAsset`), 6005-6088 (`TryOpenAssetPreview`, `CreateAssetPreviewDocumentKey`) ; les autres sites (`--content-folder` 9193-9200, `--content-scroll` 9215-9229, automation 11471-11477, `Update` 8032-8034) seulement par la sortie de `rg`.
- `CasaEngine/Framework/Assets/AssetContentManager.cs:125-140` (`Replace`), `AssetCatalog.cs:20-60, 238-252`, `EditorAssetCatalogService.cs:36-59`, `EditorAssetImportService.cs:1095-1130`, `SpriteAssetInspectorPanel.cs:605-629` et la sortie de `rg` sur `_loadedRelativePath`.
- `CasaEngine.Tests/ContentBrowser/` : noms des tests seulement (preuve d'usage, non audités).
- Documents de `docs/editor/` cités par `rg -i "content browser"` : lignes trouvées, plus `assets-editor.md:13, 25-29, 73`, `particles-editor.md:25, 179`, `sprites-editor.md:142`, `editor-history.md:45-80`, `cutscene-editor.md:17`.
- Audits `docs/audits/retrodoc-review-*.md` : entrées qui citent les fichiers du système (`rg`).

## 1. Défauts de code

### D1 — Annuler une copie, une duplication ou un import une deuxième fois laisse les fichiers sur le disque
- Gravité : bloquant (résultat faux : fichiers présents, entrées de catalogue retirées)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:196-218, 241-263`
- Symbole : `FileOperationService.TryCopyOperation`, `FileOperationService.TryImportOperation` (lambdas d'annulation)
- Preuve : `List<ContentBrowserTrashEntry> trashEntries = null;` (196) puis, dans l'annulation, `if (trashEntries == null && !service.TryMovePathsToTrash(createdPaths, out trashEntries)) { return false; }` (201) ; le rétablissement appelle `TryRedoCopyLikeOperation(trashEntries, ...)` (198), qui sort les fichiers de la corbeille (`TryRestoreTrashEntries`, 476).
- Faits :
  - La variable capturée `trashEntries` reste non nulle après la première annulation.
  - Séquence annuler, rétablir, annuler : à la deuxième annulation, le déplacement vers la corbeille est sauté ; seules les entrées de catalogue sont retirées (`TryRemoveAssetEntries`, 206) et la lambda renvoie `true` (214).
  - Les fichiers copiés restent donc dans le dossier, hors catalogue, et la vue est remise dans l'état « annulé » (`ExecutedContentBrowserCommand.Undo`, `ContentBrowserPanel.cs:175-181`).
  - Un rétablissement suivant échoue : `ContentBrowserTrashService.TryRestore` renvoie `false` faute de fichier en corbeille (`ContentBrowserTrashService.cs:67-70`), ce qui lève l'`IOException` de `FileOperationService.cs:940-943`.
  - Même mécanisme quand `TryMovePathsToTrash` échoue : il remet une liste partielle non nulle dans `trashEntries` (882, 900-905).
  - Touche « Duplicate », « Copy Items », « Import » (`ContentBrowserPanel.cs:1084, 1971, 1144, 1226`). Aucun test de `FileOperationServiceTests.cs` ne rejoue deux cycles (noms des tests lus).
- Hypothèses : aucune.

### D2 — Restaurer depuis la corbeille supprime ce qui occupe entre-temps le chemin d'origine
- Gravité : bloquant (perte de données sans question)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:63-85, 90-116`
- Symbole : `ContentBrowserTrashService.TryRestore`, `TryMove`
- Preuve : `if (Directory.Exists(destinationPath)) { Directory.Delete(destinationPath, true); }` (100-103) et `if (File.Exists(destinationPath)) { File.Delete(destinationPath); }` (109-112), avec `TryMove(trashEntry.StoragePath, trashEntry.OriginalPath, ...)` (78).
- Faits :
  - Annuler une suppression (« Delete », « Delete Items ») passe par `TryUndoDeleteOperation` puis `TryRestoreTrashEntries` (`FileOperationService.cs:496-505, 932-954`).
  - Si l'auteur a recréé un fichier ou un dossier du même nom après la suppression, l'annulation l'efface (dossier : récursivement) sans question et sans message.
  - Le même `TryMove` sert au rétablissement d'une copie (D1), avec le même effacement.
- Hypothèses : aucune.

### D3 — Renommer, déplacer ou supprimer un fichier ouvert dans un document n'en informe personne
- Gravité : majeur (ADR-0184 E9 publie `FileDeleted`, `FileRenamed`, `FileMoved` ; aucun n'est consommé, `FileMoved` du panneau n'est jamais levé)
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:204-214, 1068-1069, 1982, 2301-2302`, `CasaEngine.Editor/GameEditor.cs:1597`, `CasaEngine.EditorServices/EditorAssetCatalogService.cs:36-43`, `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:136, 201`
- Symbole : `ContentBrowserPanel.FileDeleted` / `FileRenamed` / `FileMoved`, `ContentBrowserEvents`, `EditorAssetCatalogService.TryRemoveEntry` / `RestoreEntry`
- Preuve :
  - `GameEditor.cs:1597` : `_contentBrowserPanel.FileOpened += OnContentBrowserFileOpened;`, seul abonnement (`rg "\.FileDeleted|\.FileRenamed|\.FileMoved|Events\.File"` dans `CasaEngine.Editor`, hors du panneau : rien).
  - Pour un déplacement, le panneau ne lève que `Events.RaiseFileMoved(items[i], items[i].Parent);` (1982) ; `rg "FileMoved"` dans le panneau ne trouve aucun `FileMoved?.Invoke`.
  - `TryRemoveEntry` et `RestoreEntry` appellent `AssetCatalog.RemoveInternal` / `AddInternal` sans lever `AssetRemoved`, `AssetAdded` ni `AssetRenamed` (36-43), au contraire de `Remove` (54).
  - Le document de sprite garde son chemin de chargement : `_loadedRelativePath = Path.GetRelativePath(...)` (136) et sauvegarde par `EditorAssetWriterService.SaveAsset(_loadedRelativePath, ...)` (201).
- Faits :
  - Aucune des opérations du Content Browser, ni leurs annulations, ne prévient les documents ouverts ni l'`AssetContentManager`.
  - ADR-0143 consigne ce point comme hors champ : « deleting or renaming in the Content Browser an asset whose document is open does not close it ». Il est toujours vrai.
- Hypothèses : un sprite ouvert puis renommé, enregistré ensuite, recrée un fichier à l'ancien chemin. L'entrée de catalogue suit le nouveau chemin et ne porte pas les modifications. Les autres documents n'ont pas été lus.

### D4 — Les textures de vignette sont libérées alors que la vue et les infobulles les gardent
- Gravité : majeur (`AGENTS.md` §9.2, propriété explicite des objets)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs:186-203, 389-422`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:907-918, 2368, 2375, 2529`, `CasaEngine.Editor/ContentBrowser/Views/GridView.cs:63-77`
- Symbole : `ThumbnailCache.TrimToBudget`, `ThumbnailCache.Invalidate`, `ContentBrowserPanel.GetGridItemPreviewTexture`
- Preuve : `_entries.Remove(leastRecentlyUsed.Path); ... texture.Dispose();` (`ThumbnailCache.cs:410-420`) ; `item.Thumbnail = cached.Texture;` puis `return item.Thumbnail ?? placeholder;` (`ContentBrowserPanel.cs:913, 917`).
- Faits :
  - Le cache possède la texture et la libère quand l'entrée sort du budget de 500 (`ContentBrowserPanel.cs:294`) ou est invalidée.
  - `ContentItem.Thumbnail`, les `MGImage` des cartes (`GridView.cs:63, 77`) et les images des infobulles (`ContentBrowserPanel.cs:2375, 2529`) gardent la même référence.
  - Après une éviction, `GetOrRequest` recrée une entrée en chargement et `GetGridItemPreviewTexture` renvoie `item.Thumbnail`, donc la texture libérée.
  - `InvalidateThumbnail` remet `item.Thumbnail` à null (402) ; `TrimToBudget` ne le fait pas, ni pour les infobulles.
- Hypothèses : dessiner une `Texture2D` libérée lève une exception ou dessine n'importe quoi dans MonoGame. Ce comportement n'a pas été vérifié. Il faut plus de 500 vignettes demandées, ce que la recherche récursive (D7) et les infobulles de la vue Détails (D12) rendent plus probable.

### D5 — Un déplacement ou une copie de plusieurs éléments qui échoue au milieu laisse un état partiel, hors historique
- Gravité : majeur (`AGENTS.md` §9.10, valider avant d'exécuter ; le catalogue diverge du disque)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:135-171, 173-191, 1053-1072, 1095-1114`
- Symbole : `FileOperationService.TryMoveOperation`, `TryCopyOperation`, `TryApplyPathMoves`, `TryApplyCopies`
- Preuve : `for (...) { MovePathExact(...); }` dans un seul `try`, puis `catch (Exception ex) { ReportError("Cannot move items.", ex); return false; }` (1059-1071) ; l'appelant fait `if (!TryApplyPathMoves(pathMoves)) { return false; }` (152-155).
- Faits :
  - Un échec au k-ième élément (fichier verrouillé, chemin trop long) laisse les k-1 premiers déplacés. Le catalogue n'est pas mis à jour (`TryReplaceAssetEntries` n'est pas appelé) et aucune opération d'historique n'est créée (`ContentBrowserPanel.cs:1959-1962`).
  - Les entrées de catalogue des éléments déplacés pointent alors vers un fichier absent.
  - Même chose pour une copie : les copies déjà faites restent, non cataloguées, sans annulation (188-191). Un dossier à moitié copié reste à moitié copié (`CopyDirectory`, 1292-1307).
  - À l'inverse, `TryMovePathsToTrash` remet en place ce qu'il a déplacé (`FileOperationService.cs:900-903`).
  - L'import a le même défaut, déjà consigné : D16 de `retrodoc-review-assets.md` et D22 de `retrodoc-review-tilemaps.md`.
- Hypothèses : aucune.

### D6 — Chaque opération du Content Browser relance un scan complet et invalide toutes les vignettes
- Gravité : mineur
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:429-432, 798-801, 828-831, 856-859, 570-579, 626-634`, `CasaEngine.Editor/ContentBrowser/Services/FileSystemScanner.cs:40-54`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:507-511, 2085-2090`
- Symbole : `FileOperationService.RefreshRootModel`, `OnWatcherChanged`, `ContentBrowserPanel.Update`, `RestoreViewState`
- Preuve :
  - `EditorAssetCatalogService.Save();` est appelé hors du bloc `using (SuspendWatcherNotifications())` (431 après la fin du bloc en 427 ; 800, 830, 858 sans bloc).
  - `if (_fileOperationService.ConsumePendingExternalChanges()) { _thumbnailCache.InvalidateAll(); RebuildTree(); }` (`ContentBrowserPanel.cs:507-511`).
  - `FileSystemScanner.Refresh` est documenté « non-recursive » (41-44) mais appelle `PopulateChildren`, récursif (84).
- Faits :
  - Une opération scanne tout le projet dans `RefreshRootModel`, puis encore dans `RebuildTree` par `RestoreViewState`.
  - L'écriture du catalogue sous la racine surveillée lève le drapeau du watcher. Le `Update` suivant libère toutes les vignettes et rescanne une troisième fois.
  - Le watcher surveille aussi `LastWrite` (599) : tout enregistrement d'un fichier du projet par un autre service a le même effet.
- Hypothèses : le catalogue est écrit sous la racine du Content Browser (`AssetInfos.json` des projets) ; `EditorAssetCatalogService.Save` n'a pas été lu. Les vignettes de particules et de sprites sont rendues une à une (une par `Update`), donc refaites lentement.

### D7 — La recherche descend dans les dossiers exclus et montre les fichiers de la corbeille
- Gravité : mineur
- Fichier : `CasaEngine.Editor/ContentBrowser/ContentBrowserItemQuery.cs:41-54`, `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:27-28, 131`
- Symbole : `ContentBrowserItemQuery.CollectMatches`
- Preuve : `if (shouldIncludeItem(item) && item.Name.Contains(...)) { matches.Add(item); }` (45-48), puis `if (item.IsDirectory) { CollectMatches(item, ...); }` (50-52), sans tester l'inclusion du dossier.
- Faits :
  - `ShouldIncludeItem` cache les dossiers dont le nom commence par `.` et ceux de `ExcludedDirectories` (`ContentBrowserPanel.cs:2239-2257`), mais la recherche descend quand même dedans.
  - La corbeille est `<projet>/.editor-trash/content-browser/<guid>/<nom>` (`ContentBrowserTrashService.cs:27-28, 121, 131`). `FileSystemScanner` ne l'ignore pas (`IgnoredFolders`, 14-17).
  - Une recherche montre donc les fichiers supprimés, et ceux de `.casaeditor`, qu'on peut ouvrir, renommer ou déplacer depuis les résultats.
- Hypothèses : aucune.

### D8 — La corbeille de l'éditeur, dans le dossier du projet, n'est jamais vidée
- Gravité : question (aucune spec ni ADR lu ne fixe sa durée de vie)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:118-132, 134-148`
- Symbole : `ContentBrowserTrashService`
- Preuve : `Path.Combine(EngineEnvironment.ProjectPath, TrashDirectoryName, ContentBrowserDirectoryName)` (131) ; seul `DeleteEmptyTrashDirectories` supprime quelque chose, après une restauration (83).
- Faits : `rg "editor-trash"` ne trouve que ce fichier et une mention dans `docs/tasks/yarn-spinner-integration-agent-plan.md:23` (« `Projects/SampleProject/.editor-trash/` »). Rien ne purge la corbeille quand l'historique est vidé ou à la fermeture.
- Hypothèses : la corbeille grossit sans limite et peut finir dans un paquet ou un dépôt du projet. L'empaquetage n'a pas été lu.

### D9 — Exceptions avalées sans trace dans les vignettes et les commandes du panneau
- Gravité : majeur (`AGENTS.md` §9.10, ne jamais avaler une exception en silence)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs:263-270`, `SpriteSceneThumbnailRenderer.cs:190-206`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1040-1044, 1264-1278`, `FileSystemScanner.cs:87, 105`
- Symbole : `ThumbnailCache.LoadThumbnailAsync`, `SpriteSceneThumbnailRenderer.TryCompleteActiveRequest`, `ContentBrowserPanel.OnShowInExplorer`, `OnRenameItemRequested`, `FileSystemScanner.PopulateChildren`
- Preuve : `catch { completedLoad = new PendingThumbnailLoad(requestId, path, null, null, false); }` (`ThumbnailCache.cs:267-270`) ; `catch { _completedResults.Enqueue(...false)); }` (`SpriteSceneThumbnailRenderer.cs:203-206`) ; `Debug.WriteLine($"[ContentBrowser] Show in explorer failed: {ex.Message}");` (`ContentBrowserPanel.cs:1276`).
- Faits :
  - Une image illisible, un PNG qu'on ne peut écrire ou une erreur de GDI+ donne une vignette absente, sans journal.
  - « Show in Explorer » et un renommage sans ancre n'écrivent qu'en `Debug.WriteLine`, invisible dans un build Release.
  - `FileSystemScanner` saute un dossier protégé sans le dire (`catch (UnauthorizedAccessException) { /* skip protected folders */ }`).
  - Le cas des particules est déjà consigné : D5 de `retrodoc-review-particles.md`. La lecture d'un `.sprite` qui échoue sans message est D7 de `docs/editor/sprites-editor.md` (fonction `SpriteAssetInspectorPanel.TryLoadAsset`, système S15).
- Hypothèses : aucune.

### D10 — Entrée ouvre un fichier sans lever `Events.FileOpened`
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1334-1345, 683-690, 978-988`
- Symbole : `ContentBrowserPanel.OnAssetListKeyPressed`
- Preuve : `else { FileOpened?.Invoke(selected); }` (1339-1342), alors que le double-clic et « Open » appellent aussi `Events.RaiseFileOpened(item);` (688, 987).
- Faits : un abonné de `ContentBrowserEvents.FileOpened` ne voit pas une ouverture au clavier. Aucun abonné n'existe aujourd'hui (D3).
- Hypothèses : aucune.

### D11 — Renommer en changeant seulement la casse est refusé sans message
- Gravité : mineur
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:104-109`, `CasaEngine.Editor/ContentBrowser/Controls/InlineRenameOverlay.cs:187-207, 213-239`
- Symbole : `FileOperationService.TryRenameOperation`, `InlineRenameOverlay.TryCommit`, `ValidateName`
- Preuve : `if (string.Equals(sourcePath, targetPath, StringComparison.OrdinalIgnoreCase)) { return false; }` (106-109) ; côté champ, `if (!_commitRename(_item, proposedName)) { _textBox.RequestFocus(); return false; }` (203-207).
- Faits :
  - `hero.png` → `Hero.png` : le champ reste ouvert, sans message.
  - Le texte d'erreur de `ValidateName` (« Name contains invalid characters. », « An item with this name already exists. ») est calculé puis jeté : seule la bordure change (188-193).
  - `ValidateName` teste le nom tapé, mais le service ajoute l'extension d'origine quand le nom n'en a pas (`GetRenameTargetPath`, 671-681). Un nom pris après cet ajout n'est vu qu'à `File.Move`, qui signale « Cannot move items. ».
- Hypothèses : aucune.

### D12 — Allocations à chaque carte réalisée pendant le défilement et à chaque survol
- Gravité : mineur (`AGENTS.md` §9.3 cite le layout ; ici le coût vient à la réalisation d'une carte et au survol, pas à chaque frame)
- Fichier : `CasaEngine.Editor/ContentBrowser/Views/GridView.cs:63, 554-570`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:878-885, 2404-2434`, `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs:287-301`
- Symbole : `GridItemCard.SetPreview`, `GridView.UpdateCardVisualState`, `ContentBrowserPanel.ConfigureItemToolTip`, `DetailView.ApplyItemElementInitializers`
- Preuve : `var textureData = new MGTextureData(...)` (`GridView.cs:63`) ; `card.Border.BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(backgroundColor));` (569) ; `SetToolTipText(binding.TypeText, $"Type: {...}")` et `GetConfiguredRootPath()` (`ContentBrowserPanel.cs:2413-2414`).
- Faits :
  - Chaque carte liée par `VirtualizingWrapPanel` (`GridView.cs:135, 310-327`) alloue des données de texture, des brosses, sept chaînes interpolées et un `Path.GetFullPath`.
  - Chaque entrée ou sortie de survol alloue deux brosses. `UpdateAllCardVisualStates` les alloue pour toutes les cartes à chaque clic.
  - La vue Détails appelle l'initialiseur pour chaque cellule (5 par ligne) : cinq `MGToolTip` et cinq `GetOrRequest` par ligne, pour toutes les lignes du dossier, sans virtualisation.
- Hypothèses : `VirtualizingWrapPanel` appelle le générateur pendant le layout ; cela n'a pas été lu dans MGUI.

### D13 — Ctrl lu par `Keyboard.GetState`, et une seule sélection en vue Détails
- Gravité : mineur
- Fichier : `CasaEngine.Editor/ContentBrowser/Views/GridView.cs:489-505, 572-576`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1742-1748`, `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs:31-38, 109-134`
- Symbole : `GridView.IsControlDown`, `ContentBrowserPanel.GetCurrentDropEffect`, `DetailView.SelectedItems`
- Preuve : `var state = Keyboard.GetState(); return state.IsKeyDown(Keys.LeftControl) || ...` (`GridView.cs:574-575`) ; `return selected == null ? Array.Empty<ContentItem>() : new[] { selected };` (`DetailView.cs:36`).
- Faits :
  - La sélection multiple et l'effet du glisser lisent le clavier de l'OS, pas l'entrée routée par MGUI. Ils ne voient donc ni l'état de la fenêtre focalisée, ni une entrée envoyée par l'automation.
  - La vue Détails n'a qu'une sélection. « Delete Items », copier ou couper plusieurs éléments n'existent qu'en vue Grille. Il n'y a ni Maj (plage) ni Ctrl+A.
  - Les raccourcis eux-mêmes (Entrée, F2, Suppr, Retour arrière) passent par `KeyboardHandler.Pressed` de l'élément focalisé (`ContentBrowserPanel.cs:320, 707` ; commentaire `GridView.cs:158-160`). Ils ne se déclenchent donc pas pendant la saisie dans la recherche.
- Hypothèses : aucune.

### D14 — Le panneau ne libère ni son cache, ni ses rendus de vignettes, ni ses abonnements statiques
- Gravité : mineur (`AGENTS.md` §9.2)
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:184-185, 291-301, 365-369`, `ThumbnailCache.cs:228-240`, `FileOperationService.cs:444-447`
- Symbole : `ContentBrowserPanel` (pas de `Dispose`), `ThumbnailCache.Dispose`, `FileOperationService.Dispose`
- Preuve : `EditorAssetCatalogService.AssetAdded += OnAssetAdded;` (365), sans désabonnement ; `rg "_thumbnailCache\.Dispose|_fileOperationService\.Dispose"` dans `CasaEngine.Editor` : rien.
- Faits :
  - Les deux rendus de vignettes possèdent un `RenderTargetSurface` et une vue du `ViewManager` (`ParticleSceneThumbnailRenderer.cs:286-308`, `SpriteSceneThumbnailRenderer.cs:256-277`). Ils ne sont libérés que par `ThumbnailCache.Dispose`, jamais appelé. Il en va de même du `FileSystemWatcher`.
  - Le panneau est créé une seule fois (`GameEditor.cs:1594-1606`). La fuite se limite donc à la durée de l'éditeur.
- Hypothèses : aucune.

### D15 — Le menu de l'arbre agit sur la sélection, pas sur le nœud cliqué, et pas toujours sur la même cible
- Gravité : question
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:923-937, 1014-1031`, `CasaEngine.Editor/ContentBrowser/Controls/ContentContextMenu.cs:17-57`
- Symbole : `ContentBrowserPanel.OnTreeViewRightClick`
- Preuve : `() => OnCopyRequested(_currentFolder)`, `() => OnCutRequested(_currentFolder)` (931-932) contre `OnRenameFolderRequested` et `OnDeleteFolderRequested`, qui lisent `_treeView?.SelectedItem` (1017, 1026).
- Faits :
  - Le clic droit ne sélectionne rien lui-même. Copier et couper visent le dossier courant, renommer et supprimer le nœud sélectionné de l'arbre.
  - « Open » ne fait rien (`OnOpenFolderRequested`, 969-976 : « nothing extra to do »).
  - Les extensions du dossier (« Create Particle Effect » et les autres) ne sont ajoutées qu'au menu de la vue de contenu, sur un dossier sélectionné (960-963), jamais au menu de l'arbre.
- Hypothèses : `MGTreeView` sélectionne peut-être le nœud au clic droit, ce qui rendrait les deux cibles égales ; MGUI n'a pas été lu.

### D16 — Rouvrir un aperçu déjà ouvert garde l'ancien contenu
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:6016, 6026-6031, 6060-6063`
- Symbole : `GameEditor.TryOpenAssetPreview`
- Preuve : `var info = AssetPreviewReader.Read(fullPath);` (6016), puis, si le panneau existe, seul `existingPanel.Title = info.FileName;` (6062).
- Faits :
  - Le fichier est relu à chaque ouverture, mais `AssetPreviewPanel` garde son `_info` et le contenu construit au premier appel (`AssetPreviewPanel.cs:149-152`).
  - Un fichier modifié sur le disque garde son ancien aperçu jusqu'à la fermeture de l'onglet. Rien n'invalide l'aperçu quand le fichier change.
- Hypothèses : aucune.

### D17 — Une entrée de catalogue écrite avec `/` échappe au suivi des opérations
- Gravité : question
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:726-731, 755-759, 1227-1228`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:1193-1195`
- Symbole : `CaptureAssetEntriesUnderPaths`, `BuildMovedAssetEntries`, `CaptureDirectorySnapshot`
- Preuve : `string assetFullPath = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);` puis `IsSamePathOrDescendant(assetFullPath, sourcePaths[i])`, une comparaison de chaînes par `StartsWith`.
- Faits :
  - `AssetCatalog` ne normalise pas les séparateurs (`NormalizeAssetInfo`, `AssetCatalog.cs:242-252`).
  - Le code lui-même cherche les deux formes ailleurs : `GetByFileName(relativeFilePath) ?? GetByFileName(relativeFilePath.Replace(...DirectorySeparatorChar, ...AltDirectorySeparatorChar))` (1194-1195).
  - Les catalogues des samples lus utilisent `\\` (`Projects/WalkMeshSample/AssetInfos.json:12`).
- Hypothèses : une entrée en `Meshes/field.collisionMesh` ne serait ni retirée à la suppression, ni déplacée avec son fichier. Aucun catalogue de ce type n'a été trouvé.

### D18 — Les références par chemin, et l'identifiant interne d'un fichier dupliqué, ne suivent pas l'opération
- Gravité : question
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:744-783, 1185-1203`, `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:700-709`, `ParticleSceneThumbnailRenderer.cs:318-319`, `SpriteSceneThumbnailRenderer.cs:282-289`
- Symbole : `BuildMovedAssetEntries`, `RegisterAssetFile`, `SpriteSceneThumbnailRenderer.CacheSpriteAsset`
- Preuve : un déplacement ne change que `FileName` (et `Name` pour un fichier renommé) de l'`AssetInfo`, et garde son `Id` (770-774) ; l'aperçu de police cherche ses pages par `Path.Combine(folder, pageFile)` à côté du descripteur (`AssetPreviewPanel.cs:700-708`) ; `Guid spriteAssetId = spriteAsset.AssetId != Guid.Empty ? spriteAsset.AssetId : spriteAsset.Id; AssetInfo assetInfo = AssetCatalog.Get(spriteAssetId);` (`SpriteSceneThumbnailRenderer.cs:282-283`).
- Faits :
  - Les références par `Guid` survivent au renommage et au déplacement.
  - Rien ne met à jour une référence écrite par chemin relatif, par exemple les pages d'une police déplacée sans elles.
  - Une copie reçoit un nouveau `Guid` de catalogue (`EnsureFileAssetRegistered`), mais son contenu n'est pas réécrit.
- Hypothèses : si un `.sprite` ou un `.particle` porte son identifiant dans le fichier (`asset.AssetId = asset.Id;`, `ParticleSceneThumbnailRenderer.cs:319`), la vignette du double résout l'entrée de l'original et remplace son instance dans le gestionnaire (voir D17 de `retrodoc-review-sprites.md`). Le format des fichiers n'a pas été relu.

### D19 — L'aperçu binaire et le maillage de collision s'écartent du texte d'ADR-0307
- Gravité : question
- Fichier : `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:124-129, 508-530, 879-919`
- Symbole : `AssetPreviewPanel.UsesStandardViewport`, `BuildBinaryPreview`, `BuildCollisionMeshPreview`
- Preuve : `AssetPreviewKind.Binary => _info.SquareMapSide > 0,` (127) et `return CreateTextureViewport(new[] { texture }, new[] { Point.Zero });` (919) ; `return CreateFitImage(texture, minHeight: 320);` (529).
- Faits :
  - ADR-0307 écrit « Text and binary previews stay read-only text views ». Le code montre une carte binaire carrée en niveaux de gris dans la vue 2D standard.
  - Le maillage de collision est une image dans l'onglet, hors de la vue standard. ADR-0307 ne le range pas dans ses exceptions.
- Hypothèses : l'écart est peut-être une décision plus récente du plan P6 cité en tête du fichier (« plan P6 », ligne 35). Ce plan n'a pas été lu.

### D20 — « Back », « Forward », « Parent folder », « Refresh » ne s'affichent jamais
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:604-616, 755-776`
- Symbole : `ContentBrowserPanel.MakeIconButton`
- Preuve : `if (icon != null) { btn.SetContent(new MGImage(...)); } else { btn.SetContent(new MGTextBlock(_window, tooltip)); }` (762-773).
- Faits : le paramètre `tooltip` ne sert que de texte de repli quand l'icône manque ; aucune `MGToolTip` n'est créée. Avec les icônes, les quatre boutons n'ont ni texte ni infobulle.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. `rg -i "psx|playstation|decomp"` sur `CasaEngine.Editor/ContentBrowser`, `ContentBrowserPanel.cs` et `AssetPreviewPanel.cs` ne trouve rien.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Ce qui avance par appel de `Update` (`ThumbnailCache.Update(int maxCreatesPerTick = 4)`, `ThumbnailCache.cs:146` ; une vignette rendue par `Update` dans les deux rendus) est un budget de travail de l'éditeur, pas une simulation. Le préchauffage des particules avance en secondes (`WarmupSeconds / WarmupStepCount`, `ParticleSceneThumbnailRenderer.cs:332-336`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux jeux d'opérations de fichiers dans `FileOperationService`
- Fichiers et symboles : A = `FileOperationService.Delete`, `Rename`, `Move`, `Copy` (285-393) ; B = `TryDeleteOperation`, `TryRenameOperation`, `TryMoveOperation`, `TryCopyOperation` (64-219).
- Preuve : A supprime pour de bon (`Directory.Delete(item.FullPath, true);`, 295) et ne touche pas au catalogue ; B passe par la corbeille et met à jour le catalogue.
- Ce qu'ils font en commun : supprimer, renommer, déplacer, copier un fichier ou un dossier du projet.
- Qui appelle A : seulement `CasaEngine.Tests/ContentBrowser/FileOperationServiceTests.cs:37, 42, 49` (`rg` dans `CasaEngine.Editor` : aucun appel). Qui appelle B : `ContentBrowserPanel` (1064, 1081, 1893, 1956-1958, 2292).
- Systèmes qui en dépendent : S31, S09 (catalogue).
- Piste : A est une API publique qui contourne la corbeille et le catalogue ; les tests couvrent A, pas B en cycles répétés (D1).

### X2 — Fonctions de chemin recopiées entre le panneau et le service
- Fichiers et symboles : A = `ContentBrowserPanel.IsSamePathOrDescendant` (2172-2183), `PredictDestinationPath` (1989-2005), `IsChildPath` (1833-1843) ; B = `FileOperationService.IsSamePathOrDescendant` (1001-1012), `GetUniqueDestinationPath` (683-699) ; et dans B, deux `GetRenameTargetPath` (656-669, 671-681).
- Preuve : les deux `IsSamePathOrDescendant` ont le même corps ; `PredictDestinationPath` et `GetUniqueDestinationPath` font la même boucle `while (Directory.Exists(candidate) || File.Exists(candidate))` avec le suffixe ` (n)`.
- Ce qu'ils font en commun : tester l'inclusion d'un chemin, choisir un nom libre, calculer la cible d'un renommage.
- Qui appelle A : `IsSamePathOrDescendant` par `GetFolderPathAfterDelete` et `TranslateFolderPath` ; `PredictDestinationPath` n'a aucun appelant (`rg`). Qui appelle B : tout le service ; la surcharge `GetRenameTargetPath(ContentItem, ...)` n'est appelée que par `Rename` (X1).
- Systèmes qui en dépendent : S31.
- Piste : `PredictDestinationPath` est du code mort.

### X3 — Deux rendus de vignettes au même squelette
- Fichiers et symboles : A = `ParticleSceneThumbnailRenderer` ; B = `SpriteSceneThumbnailRenderer`.
- Preuve : même `PendingThumbnailRequest`, mêmes `Enqueue`, `Update`, `TryDequeueCompleted`, `Dispose` (A 40-161 contre B 25-142), même `EnsureRenderViewCreated` (A 265-309 contre B 235-278 : entité caméra, `RenderTargetSurface`, `ViewManager.CreateView` en `OnDemand`) et même capture `SaveAsPng` dans `TryCompleteActiveRequest` (A 194-234 contre B 172-213).
- Ce qu'ils font en commun : file de demandes, rendu hors écran d'un monde d'aperçu, capture PNG.
- Qui appelle A et B : `ContentBrowserPanel` (286-287) par `ThumbnailCache` (117, 153).
- Systèmes qui en dépendent : S31, S19 (particules), S15 (sprites).
- Piste : une base commune ; B ajoute le recadrage (`CropTransparentPadding`). La scène et la mise en cache de B ont aussi un double côté sprite : X6 de `retrodoc-review-sprites.md`.

### X4 — Deux listes de dossiers exclus
- Fichiers et symboles : A = `FileSystemScanner.IgnoredFolders` (14-17 : `bin`, `obj`, `.git`, `.vs`, `.idea`) ; B = `ContentBrowserConfig.ExcludedDirectories` (19 : `bin`, `obj`, `.git`, `.casaeditor`, `.vs`), appliqué par `ContentBrowserPanel.ShouldIncludeItem` (2239-2257).
- Preuve : les deux listes se recouvrent sur quatre noms et diffèrent sur `.idea` et `.casaeditor`.
- Ce qu'ils font en commun : écarter des dossiers du Content Browser. A les écarte du scan, B seulement de l'affichage, et pas de la recherche (D7).
- Qui appelle A : `ScanDirectory`, `Refresh`. Qui appelle B : `BuildTreeItem`, `RefreshAssetList`.
- Systèmes qui en dépendent : S31.
- Piste : une seule liste, lue par le scan.

### 3.2 Candidats

### C1 — Chemin d'un fichier vers son entrée de catalogue, recopié encore trois fois
- Fichiers et symboles : `AssetPreviewPanel.FindCatalogEntry` (677-687) ; `FileOperationService.RegisterAssetFile` (1193-1195) ; `SpriteAssetInspectorPanel` (611-613).
- Preuve : les trois font `AssetCatalog.GetByFileName(relativePath) ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))`.
- Ce qu'ils font en commun : chemin du projet → `AssetInfo`, avec les deux séparateurs. Même famille que X6 de `retrodoc-review-world-editing.md` (`EntitiesPanel` et `WorldViewportPanel`).
- Qui appelle : `PlayPreview` (332) ; `RegisterAssetsUnderPath` (1173, 1181) ; `CacheLoadedSpriteAsset` du document de sprite.
- Systèmes qui en dépendent : S31, S09, S15, S29.
- Piste : un service partagé, à confirmer avec les copies de X6 de `retrodoc-review-world-editing.md`.

## 4. Réponses aux points de la fiche S31

1. Périmètre : confirmé. Le dossier `ContentBrowser/` contient aussi `ContentBrowserConfig.cs`, `ContentBrowserEvents.cs`, `ContentBrowserItemQuery.cs`, `ContentItemDisplay.cs`, `Controls/InlineRenameOverlay.cs`, `Models/`, `Services/FileSystemScanner.cs` et `Views/IContentView.cs`, absents de la liste de la fiche ; tous lus.
2. « Raccourcis lignes 1300-1354 » : confirmé (arbre 1298-1316, vue de contenu 1332-1358).
3. « `GridView` raccourcis ligne 575 » : à corriger. La ligne 575 est `IsControlDown` (Ctrl pour la sélection multiple, 572-576). Les raccourcis sont abonnés par le panneau sur la racine de la vue (`GridView.cs:158-160`, `ContentBrowserPanel.cs:707`).
4. `AssetPreviewPanel` aperçu de repli de `TryOpenEditorAsset` (`GameEditor.cs` ligne 5432), via `TryOpenAssetPreview` (lignes 6009 et 5450) : confirmé.
5. `GetOrCreateContentBrowserContent` ligne 1592, `FileOpened` puis `OnContentBrowserFileOpened` : confirmé (1597, 4824-4827). Le résultat de `TryOpenEditorAsset` est ignoré, déjà consigné (D23 de `retrodoc-review-skeletal-animation.md`).
6. Libellés de barre : « Search... » (placeholder, 643), « Grid » et « Details » (liste déroulante, 672) confirmés. « Back », « Forward », « Parent folder », « Refresh » ne s'affichent pas (D20).
7. « Menu fichier » : la liste de la fiche mêle trois menus. Menu d'un élément : « Open », « Rename », « Duplicate », « Copy », « Cut », « Copy Path », « Show in Explorer », « Properties », « Delete » (`ContentContextMenu.cs:78-88`). Menu du fond : « New Folder », « Import File... », « Refresh », « Paste » (92-99). Menu de l'arbre : « Open », « New Folder », « Rename », « Copy », « Cut », « Copy Path », « Paste », « Delete » (31-53).
8. Menu dossier (`GameEditor.cs` lignes 1598-1604) : confirmé, six entrées en 1598-1603. Elles n'apparaissent que sur un dossier sélectionné dans la vue de contenu (D15).
9. Dialogues « Import files into the Content Browser » (1129), « Delete '{name}'? » (1051), « Delete {n} items? » (1869) : confirmés.
10. Raccourcis Entrée, F2, Suppr, Retour arrière : confirmés. Ctrl pour la sélection multiple : vue Grille seulement (D13).
11. Libellés d'historique : confirmés (« Create Folder » 1010, « Delete » 1067, « Duplicate » 1084, « Import » 1144 et 1226, « Rename » 2299, « Copy Items » et « Move Items » 1971, « Delete Items » 1896).
12. Options `--content-folder`, `--content-scroll` : vues par `rg` seulement (`GameEditor.cs:9193-9229`). Commandes distantes `asset.list` et `asset.open` : non lues (S32).
13. Aperçu générique : « Play », « Stop » (637-638), « Playing » et « The sound could not be played. » (359), catégories « File » et « Details » (233, 244) : confirmés.
14. Fonctionnalité partielle `AssetPreviewPanel.cs:619` : confirmé. L'exception vient de `GetSurfaceByteCount` pour un format de face de cube map non listé. Elle est attrapée par le filtre de la ligne 568 et donne « The faces cannot be shown: ... » dans la ligne d'état, avec un avertissement au journal.
15. Mentions PSX établies : rien, confirmé (partie 2).
16. Soupçons d'imitation PSX : rien, confirmé (partie 2).
17. Doublon candidat `ContentContextMenu` / menu contextuel de `ContentBrowserPanel` : écarté. `ContentContextMenu` est le seul constructeur de menus ; le panneau l'appelle (925-935, 943-958) et n'ajoute que les extensions (`AppendContextMenuExtensions`, 2206-2218).
18. Limites de la fiche, aperçus voisins :
    - `TextureAssetDocumentPanel` : doublon déjà consigné, X5 de `retrodoc-review-assets.md`, avec D17 (pan et F annoncés, absents).
    - `GltfModelPreview` : écarté comme doublon. Seul `AssetPreviewPanel` l'appelle (`rg`, 804).
    - `ModelPreviewViewport` : écarté. C'est un constructeur partagé, appelé par `AssetPreviewPanel` (834) et `StaticModelAssetDocumentPanel` (128). Aucun des deux n'a été lu en entier.
19. Point propre 1, opérations de fichiers :
    - Catalogue : renommer et déplacer remplacent les entrées en gardant leur `Guid` ; supprimer les retire ; copier et importer en ajoutent (D17 pour les séparateurs).
    - Références : seules celles par `Guid` suivent (D18).
    - Documents ouverts : jamais informés (D3).
    - Annulable : tout ce qui passe par `ExecuteHistoryOperation`, sauf « Copy Path », « Show in Explorer » et « Properties ». Une annulation répétée d'une copie est fausse (D1), une restauration peut effacer (D2).
    - Échec à mi-chemin : la corbeille revient en arrière, pas le déplacement ni la copie (D5) ; l'import est déjà consigné (D16 de `retrodoc-review-assets.md`, D22 de `retrodoc-review-tilemaps.md`, et D22 de `retrodoc-review-assets.md` pour un dossier importé).
    - Fichier verrouillé ou nom déjà pris : signalé par `ReportError` (message différé à `Update`, 513-517).
20. Point propre 2, vignettes :
    - Durée de vie : textures libérées encore utilisées (D4) ; rendus et cibles jamais libérés (D14).
    - État du `GraphicsDevice` : le panneau ne le change pas lui-même, les rendus passent par le `ViewManager` (§9.4 : rien relevé).
    - Allocations : D12.
    - Invalidation : par le watcher (`InvalidateAll`, trop large, D6), par `InvalidateSavedSpriteThumbnail` à l'enregistrement (`GameEditor.cs:5422-5430`), et au renommage et à la suppression (2289, 1062).
21. Point propre 3, entrées :
    - Focus : les raccourcis dépendent du focus clavier MGUI, mais les modificateurs sont lus hors de MGUI (D13).
    - Glisser-déposer : il passe par `DoDragDrop` (1369). La capture et l'annulation par Échap relèvent de MGUI, non lu. Le dépôt dans un dossier, dans lui-même ou dans un descendant est refusé (`CanDropIntoFolder`, 1750-1782).
    - Sélection multiple : D13.
22. Point propre 4, erreurs :
    - `catch` muets : D9.
    - Chemins hors du projet : le renommage refuse les séparateurs (`Path.GetInvalidFileNameChars`, `InlineRenameOverlay.cs:220`) ; `TryNavigateToFolderPath` ne trouve pas un dossier hors racine et renvoie `false` (568-584).
    - Noms invalides : refusés sans texte (D11). Les noms réservés de Windows (`CON`, point final) ne sont pas testés ; l'échec arrive par `File.Move`.
23. Point propre 5 : voir les points 17 et 18.
24. Point propre 6 : défauts déjà consignés et cités sans être réécrits :
    - D5 de `retrodoc-review-particles.md` (vignette de particule muette) ;
    - D17 de `retrodoc-review-sprites.md` (`CacheSpriteAsset` remplace l'instance du gestionnaire) ;
    - X6 de `retrodoc-review-sprites.md` ;
    - D16, D17, D22 et X5 de `retrodoc-review-assets.md` ;
    - D22 de `retrodoc-review-tilemaps.md` ;
    - D23 de `retrodoc-review-skeletal-animation.md` ;
    - X6 de `retrodoc-review-world-editing.md`, et ses défauts de dépôt dans le viewport (D3, X2), qui partent du glisser du Content Browser mais relèvent de S29 ;
    - C1 de `retrodoc-review-editor-shell.md` (presse-papiers du Content Browser).
25. Documents de `docs/editor/` confrontés au code :
    - `particles-editor.md:25` : « The folder menu has four entries ». Contredit : six entrées sont enregistrées (`GameEditor.cs:1598-1603`, dont « Create Sound » et « Create Audio Mixer »), ce que dit bien `cutscene-editor.md:17`.
    - `assets-editor.md:13` : « The Content Browser (...) has its own page ». Aucune page du Content Browser n'existe dans `docs/editor/` (`ls docs/editor | rg -i content` : rien).
    - `editor-history.md:79` : « Copy and import restore created files and catalog entries on redo ». Vrai pour le premier cycle seulement (D1).
    - `editor-history.md:78` : « Move and rename update the asset catalog together with filesystem paths ». Faux en cas d'échec partiel (D5).
    - `editor-history.md:77` (« Delete is staged through editor trash ») : juste, avec D2 pour la restauration.
    - `materials-and-shaders-editor.md:18` (« no asset creation » dans les menus) : à nuancer. Le menu d'un dossier crée des particules, un son et un mixeur, mais pas de matériau.
    - `assets-editor.md:27` (dossier déposé copié sans enregistrement) et `tilemaps-editor.md:92` (« Cannot import into '<folder>'. ») : conformes au code (`FileOperationService.cs:414-418, 439`).
26. ADR :
    - ADR-0184 (Proposed, rétro-saisie) :
      - E2 annonce `MGUniformGrid`, le code utilise `VirtualizingWrapPanel` (`GridView.cs:87, 126`).
      - E5 annonce un dossier `DragDrop/`, absent.
      - E7 annonce une fenêtre `MGWindow` modale pour les erreurs, remplacée par `EditorMessageBoxes` (ADR-0041 ; `ContentBrowserPanel.cs:515`).
      - E8 annonce des vignettes de 128x128, le code en fait 96 (`ContentBrowserConfig.cs:21`) ; le budget de 500 entrées est tenu (`ContentBrowserPanel.cs:294`).
      - E9 : les événements existent, mais `FileMoved` du panneau n'est jamais levé et aucun n'est consommé (D3).
    - ADR-0238 :
      - E3, recadrage d'après le rendu : tenu (`CropTransparentPadding` sur le PNG rendu, `SpriteSceneThumbnailRenderer.cs:195`).
      - E13, rendu dans `ContentBrowser/Services` sur le fil principal : tenu.
      - E14, invalidation à l'enregistrement, au renommage et à la suppression : tenue (`GameEditor.cs:5429`, `ContentBrowserPanel.cs:2289, 1062`).
    - ADR-0307 : tenu pour les images, les cube maps et les polices (vue 2D de face, `UseFront2dCamera = true`, 467), pour l'audio (en-tête dans l'Inspector, onde et Play/Stop dans l'onglet, 135, 630-660) et pour le texte (863-875). Écarts sur l'aperçu binaire et le maillage de collision : D19.
    - ADR-0143 : son point hors champ sur le renommage et la suppression est toujours vrai (D3).
    - ADR-0041 : les deux confirmations de suppression sont des `AskYesNo` MGUI (1051, 1869) ; le sélecteur d'import reste natif (1127). Tenu.

## 5. Rattachements (P21)

- `GameEditor.CreateParticleAssetInFolder`, `CreateSoundAssetInFolder`, `CreateAudioMixerAssetInFolder` (`GameEditor.cs:1598-1603, 4829-4854`) ne sont que branchés par le Content Browser. Ils relèvent de S19 (particules) et des systèmes audio. Déjà relevé pour les particules par `retrodoc-review-editor-shell.md` (Rattachements, `GameEditor.cs:5038-5395`).
- `SpriteSceneThumbnailRenderer` charge par `SpriteAssetInspectorPanel.TryLoadAsset` (148) et met en cache comme le document de sprite. `ParticleSceneThumbnailRenderer` valide par `ParticleEffectAsset.Validate` (321). Ils restent dans S31 par leur rôle, mais leurs défauts de chargement relèvent de S15 et S19 (voir les audits cités).
- `AssetPreviewPanel` dépend de `AssetPreviewReader` et `AssetPreviewKind` (`CasaEngine.EditorServices/AssetPreview/`), hors périmètre S31 et revus en partie par `retrodoc-review-assets.md`.

## 6. Limites de lecture

- `GameEditor.cs` n'est lu qu'aux lignes citées. Les routes d'ouverture de chaque document (`TryOpen*Asset`) et le comportement de chaque document après un renommage n'ont pas été lus ; seul le document de sprite l'a été, par `rg` (D3).
- Non lus : MGUI (`VirtualizingWrapPanel`, `MGTreeView`, `DoDragDrop`, routage du clavier), `EditorAssetCatalogService.Save`, `EditorAssetImportService` hors lignes 1095-1130, `AssetPreviewReader`, `TexturePreviewWorld`, `WorldViewportPanel`, `ModelPreviewViewport`, `GltfModelPreview`, `PreviewWorldDriver`, `RenderTargetSurface`, `ViewManager`, les commandes distantes `asset.list` et `asset.open`.
- `CasaEngine.Tests/ContentBrowser/` : noms des tests seulement.
- Les absences d'appelant (`PredictDestinationPath`, opérations de X1, abonnés des événements, `Dispose`) viennent de `rg` sur `CasaEngine.Editor` et `CasaEngine.Tests`. Ce n'est pas une preuve absolue (réflexion, autre dépôt).
- Aucun comportement n'a été observé dans l'éditeur. D1, D2, D4 et D5 sont déduits du code.

## 7. Décompte

- Défauts (D) : 20 (2 bloquants, 4 majeurs, 9 mineurs, 5 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 4
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D21 à D24) : 4 (2 majeurs, 1 mineur, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.58), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `f041715a5`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Correction de l'audit, D24 : la sélection de la vue Détails ne se vide pas seulement au changement de dossier. `DetailView.RestoreSelection` (`DetailView.cs:108-134`) appelle `ClearSelection` dès que l'élément sélectionné n'est plus retrouvé, et elle est appelée après chaque reconstruction de la liste (`ContentBrowserPanel.cs:1706`) et à chaque changement de vue (`ContentBrowserPanel.cs:730-734`). Une recherche qui masque la ligne, la suppression de la ligne, ou le passage en vue Grille suivi d'un clic sur le fond vident donc la sélection : le menu du fond reste accessible à la souris par ce détour. Relevé par la troisième passe du `doc-verifier`, preuve relue par le coordinateur à `50129ec4d`.
- Suite du point 25 : `docs/editor/particles-editor.md:25` est corrigé dans le commit de la tâche 4.58 (six entrées **Create ...**, dont quatre pour les particules).

### D21 — La touche Suppr de l'arbre propose de supprimer le dossier racine du projet
- Gravité : majeur (`AGENTS.md` §9.10, « valider avant d'exécuter » : la seule garde est l'échec supposé du système de fichiers)
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:1308-1310`, `CasaEngine.Editor/ContentBrowser/Services/ContentBrowserTrashService.cs:90-105, 118-132`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:64-78, 880-905`
- Symbole : `ContentBrowserPanel.OnTreeViewKeyPressed`, `ContentBrowserTrashService.TryMoveToTrash` / `TryMove`, `FileOperationService.TryMovePathsToTrash`
- Preuve :
  - `case Keys.Delete: OnDeleteItemRequested(folder);` (1308-1309) ne teste pas `folder.Parent`.
  - Le menu de l'arbre, lui, teste `if (currentFolder?.Parent != null)` (`ContentContextMenu.cs:50`), et `OnRenameItemRequested` teste `item.Parent == null` (1035-1038).
  - La racine est `EngineEnvironment.ProjectPath`, car `GameEditor` ne passe pas de configuration (`GameEditor.cs:1596`, `ContentBrowserPanel.cs:264-274, 2222-2224`).
  - La corbeille est `Path.Combine(EngineEnvironment.ProjectPath, ".editor-trash", "content-browser")`, plus `<guid>/<nom>` (`ContentBrowserTrashService.cs:121, 131`).
- Faits :
  - Racine sélectionnée dans l'arbre, touche Suppr : la question « Delete '<dossier du projet>'? » est posée (`ContentBrowserPanel.cs:1051`).
  - Après Yes, `DeleteItem` appelle d'abord `InvalidateThumbnailForItem(root)` (1062, 2388-2402), qui libère toutes les vignettes en cache du projet.
  - `TryMove` crée `<projet>/.editor-trash/content-browser/<guid>` (92-96), puis appelle `Directory.Move(<projet>, <projet>/.editor-trash/content-browser/<guid>/<nom>)` (105) : la destination est dans la source.
  - Toute exception est attrapée en `FileOperationService.cs:900-904` : `ReportError("Cannot move items to the editor trash.", ex)`, puis `false`. Rien n'entre dans l'historique et le catalogue n'est pas touché, car le retrait des entrées vient après (80).
  - Le dossier `<guid>` vide reste. Seule une restauration nettoie la corbeille (`DeleteEmptyTrashDirectories`, 83).
- Hypothèses :
  - Windows refuse de déplacer un dossier dans l'un de ses descendants, donc `Directory.Move` lève une `IOException` et la boîte « Content Browser » s'affiche à l'`Update` suivant (513-517). Ce comportement de la bibliothèque standard n'est prouvé par aucun fichier du dépôt et n'a pas été essayé.
  - Les cartes visibles gardent les textures libérées, puisqu'aucun `RebuildTree` ne suit l'échec (même famille que D4).
  - Avec un `Config.RootDirectory` hors du dossier qui contient la corbeille (constructeur public, 259-262, que `GameEditor` n'utilise pas), le déplacement réussirait et tout le contenu partirait à la corbeille.

### D22 — La marque ` *` de l'onglet Content Browser ne s'efface par aucune sauvegarde
- Gravité : question (la décoration est voulue dans le code, mais « modifié non enregistré » ne correspond à rien : chaque opération écrit le disque tout de suite ; aucun ADR ni aucune spec ne fixe le comportement)
- Fichier : `CasaEngine.Editor/GameEditor.cs:7501-7505`, `CasaEngine.Editor/History/EditorDirtyStateService.cs:11-12, 71-83, 97-101`
- Symbole : `GameEditor.GetContentBrowserTitle`, `EditorDirtyStateService`
- Preuve :
  - `DecorateDirtyTitle(EditorHistoryContext.ContentBrowser, "Content Browser")` (7502) ; `isDirty = state.CurrentRevision != state.SavedRevision` (99).
  - `MarkSaved` n'est jamais appelé pour ce contexte : `EditorHistoryContext.ContentBrowser` n'apparaît dans `CasaEngine.Editor` qu'en `ContentBrowserPanel.cs:2114`, `GameEditor.cs:3792` et `7502`.
- Faits :
  - Toute opération du panneau ajoute ` *`.
  - La marque ne part qu'en annulant jusqu'à la révision 0, ou au chargement d'un projet (`ClearAll`, `GameEditor.cs:730-731`).
  - Un vidage de l'historique la garde (78).
  - Le panneau ne pose aucune question à la fermeture ni à la sortie : aucun autre `IsDirty` ne vise ce contexte.
- Hypothèses : la marque voulait peut-être dire « historique non vide ». L'intention n'est écrite nulle part.

### D23 — L'infobulle affiche « Dimensions: loading... » sans fin pour `.tga`, `.dds` et une image illisible
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:2417-2424`, `CasaEngine.Editor/ContentBrowser/Services/ThumbnailCache.cs:94-97, 242-258, 267-270`, `CasaEngine.Editor/ContentBrowser/Models/ContentItem.cs:212-213`
- Symbole : `ContentBrowserPanel.ConfigureItemToolTip`, `ThumbnailCache.GetOrRequest`, `SupportsThumbnail`
- Preuve :
  - `previewResult.SourceSize.HasValue ? … : "Dimensions: loading..."` (2419-2421) pour tout `ContentItemType.Texture`.
  - `.tga` et `.dds` sont des textures (212-213), mais `SupportsThumbnail` les refuse (`IsGdiDecodableImage`, 251-257) et `GetOrRequest` renvoie une taille nulle (94-97).
  - Un échec de chargement renvoie aussi une taille nulle (267-270).
- Faits : aucune lecture ne viendra jamais remplacer « loading... » pour ces fichiers.
- Hypothèses : aucune.

### D24 — En vue Détails, le clic droit ne sélectionne pas la ligne et aucun clic ne vide la sélection
- Gravité : majeur (le menu agit sur un autre élément que celui cliqué ; seule la question de **Delete** nomme sa cible)
- Fichier : `CasaEngine.Editor/ContentBrowser/Views/DetailView.cs:68`, `MGUI/MGUI.Core/UI/Containers/Grids/MGGrid.cs:784, 811, 830, 1088-1098`, `CasaEngine.Editor/Controls/ContentBrowserPanel.cs:709, 901-905, 939-958, 1736-1739`
- Symbole : `DetailView` (constructeur), `MGGrid.UpdateSelection`, `ContentBrowserPanel.OnAssetListRightClick`, `ContentBrowserPanel.GetSelectedItem`
- Preuve :
  - `SelectionMouseHandler.LMBPressedInside` et `LMBReleasedInside` sont les seuls appels de `UpdateSelection` (`MGGrid.cs:1088-1098`) ; aucun bouton droit.
  - `_listView.DataGrid.CanDeselectByClickingSelectedCell = false;` (`DetailView.cs:68`) ; `AllowDeselect = AllowDeselect && CanDeselectByClickingSelectedCell;` (`MGGrid.cs:784`).
  - Un clic hors des cellules laisse la sélection telle quelle (`if (Cell.HasValue)`, `MGGrid.cs:811`).
  - Le menu est construit sur `var selected = GetSelectedItem();` (`ContentBrowserPanel.cs:941`).
  - La vue Grille, elle, sélectionne la carte au clic droit (`GridView.cs:424-428`) et vide la sélection au clic sur le fond (`GridView.cs:144`).
- Faits :
  - En vue Détails, un clic droit sur une ligne non sélectionnée ouvre le menu de la ligne sélectionnée, ou le menu du fond s'il n'y a pas de sélection.
  - **Open**, **Rename**, **Duplicate**, **Copy**, **Cut**, **Copy Path**, **Show in Explorer**, **Properties** et **Delete** visent alors cette ligne-là.
  - Une fois une ligne sélectionnée, aucun clic ne vide la sélection. Seul un changement de dossier, ou une restauration sans correspondance, appelle `ClearSelection` (`DetailView.cs:103-134`). Le menu du fond (**New Folder**, **Import File...**, **Paste**) reste donc inaccessible par la souris.
- Hypothèses : aucun autre gestionnaire de `MGListView` ne modifie la sélection au clic droit. Seule la sélection de `MGGrid` a été lue, pas tout `MGListView.cs`. Rien n'a été essayé dans l'éditeur.
