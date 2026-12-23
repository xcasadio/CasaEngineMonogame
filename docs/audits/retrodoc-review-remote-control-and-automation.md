# Revue du système S32 — Pilotage à distance et automation

- Date : 2026-12-23
- Commit lu : `355ad13c8`
- Objet : audit de revue du système S32, Pilotage à distance et automation, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.59). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S32 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Lecture seule à `HEAD` de la branche `xcasadio/docs-retrodocumentation-workflow-review`, sans build, sans test, sans lancement de l'éditeur, du CLI ni du serveur MCP. Aucun outil `mcp__casa-editor__*` n'a été appelé.

**Lu en entier :**
- `CasaEngine.Editor/Remote/` (20 fichiers, 4 446 lignes) : `EditorRemoteServer.cs` (313), `EditorRemoteControl.cs` (446), `EditorRemoteDispatcher.cs` (196), `EditorRemoteCommandRegistry.cs` (88), `EditorRemoteCall.cs` (176), `EditorRemoteValidation.cs` (422), `EditorRemoteReadCommands.cs` (142), `EditorRemoteEditCommands.cs` (428), `EditorRemoteViewCommands.cs` (118), `EditorRemoteAssetCommands.cs` (144), `EditorRemoteAssetCreation.cs` (136), `EditorRemoteAssets.cs` (99), `EditorRemoteMaterialCommands.cs` (271), `EditorRemoteParticleCommands.cs` (283), `EditorRemoteScreenCommands.cs` (312), `EditorRemoteSoundCommands.cs` (351), `EditorRemoteEntityAssetCommands.cs` (257), `EditorRemoteEntityAssets.cs` (116), `EditorRemoteWorldModel.cs` (247), `EditorRemoteLogReader.cs` (101).
- `CasaEngine.Editor/GameEditor.Remote.cs` (861), `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs` (275), `CasaEngine.Editor/EditorAutomationOptions.cs` (445), `CasaEngine.Editor/EditorAutomationOutcome.cs` (55), `CasaEngine.Editor/Log/EditorDiagnosticsBuffer.cs` (41).
- `Tools/CasaEngine.Editor.Remote.Protocol/` : `RemoteDiscovery.cs` (150), `RemoteEditorClient.cs` (126), `RemoteLineReader.cs` (95), `RemoteMessageCodec.cs` (110), `RemoteMessages.cs` (136).
- `Tools/CasaEngine.Editor.Cli/` : `CliApp.cs` (151), `CliArguments.cs` (155), `CliScript.cs` (74), `Program.cs` (10).
- `Tools/CasaEngine.Editor.Mcp/` : `Program.cs` (119), `EditorConnection.cs` (150), `EditorToolCatalog.cs` (156), `EditorToolCatalogState.cs` (82).
- `Tools/automation-smokes.sh` (45), `.mcp.json`, `.vscode/mcp.json`.
- Documents : `docs/editor/editor-remote-control.md` (142), ADR-0092 (29), ADR-0093 (30) ; fiche S32 (`retrodoc-audit-systems.md:1059-1084`).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` (12 191 lignes) : 690-712 (menu Tools), 1290-1314 (création du contrôle distant), 3410-3425 (`OnExiting`), 5459-5499 (`OpenWorldAsset`), 7908-7947 et 8030-8070 (`Update`, appel de `Pump`), 8180-8204 (appel de `RunAutomation`), 8362-8933 (play smoke, `RunAutomation`, code de sortie, délai dépassé), 10294-10447 (ouverture, création de particule, édition de matériau), 10608-10660 (édition d'écran), 10688-10736 (`--save-project`), 10817-10872 (dépôt de particule), 10993-11056 (restauration, suppression de la particule créée), 11355-11447 (fichier de diagnostics), 11791-11801 (chemin des diagnostics), 11960-11995 (fin de `Draw`). Recherches `rg` sur tout le fichier : messages `[Automation]`, usages de `_remoteControl`, appelants de `SaveDesktopAsPng`, `RunAutomation`, `CaptureAutomationScreenshot`, `EditorAssetCatalogService.Save()`.
- `CasaEngine.EditorServices/EditorAssetCatalogService.cs` (1-112), `EditorWorldWriter.cs` (9-14, par `rg`), `CasaEngine.Editor/Log/LoggerEditor.cs` (par `rg` : `EntriesTrimmed`, `Clear`).
- ADR-0145 : lignes 29 et 35, par `rg`.
- Audits cités : `retrodoc-review-editor-shell.md` (1-40, D5, D13 à D17), `retrodoc-review-cutscenes.md` (D15), `retrodoc-review-world-editing.md` (D15), `retrodoc-review-audio.md` (D10, D11 ; titre de D14).

**Non lu :** le reste de l'automation de `GameEditor.cs` (cutscenes 9469-10290, dock 8951-9240, texture et modèle statique 10449-10607, particule 10738-10816, instantanés 10880-10992, rechargements 11058-11354) ; `CasaEngine.Tests/Editor/Remote/` (preuve d'usage, non nécessaire) ; les panneaux appelés par l'hôte (`MaterialAssetInspectorPanel.TryApplyPropertyValue`, `ParticleAssetInspectorPanel.TryApplyPropertyValue`, `SoundAssetInspectorPanel.ApplyChange`, `SetPropertyCommand`).

## 1. Défauts de code

### D1 — Le code de sortie de l'automation ignore la plupart des échecs d'étape
- Gravité : bloquant (résultat faux : une exécution dont une étape a échoué sort avec le code 0)
- Fichier : `CasaEngine.Editor/EditorAutomationOutcome.cs:18-24, 34-43` ; messages d'échec dans `CasaEngine.Editor/GameEditor.cs:8957, 8972, 9019, 9209, 10307, 10346, 10354, 10361, 10374, 10397, 10632, 10712, 10835, 10842, 10849, 10857` et `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs:63, 233-234, 248-249, 271-273`
- Symbole : `EditorAutomationOutcome.FailurePrefixes`, `EditorAutomationOutcome.ComputeExitCode`
- Preuve :
  - `EditorAutomationOutcome.cs:18-24` : seuls `"[Automation] Unable to open asset"`, `"[Automation] Failed to "`, `"[Automation] Refused to "` et `"[Automation] Timed out"` comptent comme échec.
  - `GameEditor.cs:10712` : `$"[Automation] project.save failed: {saveError}"` ; `10374` : `$"[Automation] Unable to create particle asset in '...': {errorMessage}"` ; `10857` : `$"[Automation] Unable to drop particle asset '...' on entity='...': {dropError}"` ; `10307` : `$"[Automation] asset.open refused '...'"` ; `10632` : `$"[Automation] Screen node '...' or property '...' not found."` ; `10397` : `"... but failed to open it."`.
  - `GameEditor.DocumentUndoSmoke.cs:271-273` : une étape du smoke qui n'a pas le résultat attendu est écrite `[Automation] Document undo smoke kind=...` en `Warning`, préfixe non reconnu ; même chose ligne 63 (`Document undo smoke refused`).
  - Après ces messages, l'étape est marquée tentée et `RunAutomation` continue jusqu'à `ExitAutomation` (`GameEditor.cs:8694-8752, 8896-8904`).
- Faits :
  - `--save-project` qui échoue, `--create-particle-asset` refusé, `--drop-particle-asset` refusé, `--set-screen-property` sur un nœud absent, `--document-undo-smoke` dont une étape échoue, `--activate-panel`, `--dock-resize`, `--logs-filter` ou `--content-folder` mal nommés : le processus sort avec 0.
  - `Tools/automation-smokes.sh:25` enregistre ce code dans `sN-exit.txt` ; s4, s5, s6 et s7 y sont exposés.
  - Le défaut est distinct de D5 de `retrodoc-review-editor-shell.md` (lignes d'échec perdues au-delà de 256 entrées) : ici, la ligne est présente mais n'est pas reconnue.
- Hypothèses : « Entity not found » (11283) et « Component not found » (11310) laissent peut-être la sélection non appliquée jusqu'au délai, donc le code 2 ; non suivi.

### D2 — `--document-undo-smoke` sur un son écrit le fichier `.sound` du projet sans le restaurer
- Gravité : bloquant (perte de données : la valeur d'origine du volume est écrasée dans le projet)
- Fichier : `CasaEngine.Editor/GameEditor.DocumentUndoSmoke.cs:97-103, 237-242` ; `CasaEngine.Editor/GameEditor.cs:10880-10990` (instantanés), `10993-11030` (restauration)
- Symbole : `GameEditor.TryFindDocumentUndoTarget`, `GameEditor.RunDocumentUndoSmoke`
- Preuve :
  - `DocumentUndoSmoke.cs:97-101` : l'édition change `asset.Volume` de ±0,1 ; ligne 103 : `Save = () => TrySaveSoundDocument(panelId, panel)`.
  - `DocumentUndoSmoke.cs:228-242` : redo (la valeur éditée revient), puis `target.Save()`.
  - `rg "_automationEditedFileSnapshots\.(Add|TryAdd)|_automationEditedFileByteSnapshots\.(Add|TryAdd)"` : quatre ajouts seulement, `GameEditor.cs:10902, 10930, 10961, 10988`, dans les quatre surcharges `TrySnapshotAutomationEditableFile` (matériau, texture, modèle statique, particule). Aucun instantané pour un son, et `DocumentUndoSmoke.cs` n'en prend pas.
- Faits :
  - Le fichier `.sound` ouvert par `--open-asset` garde le volume modifié après la fin de l'exécution ; `RestoreAutomationEditedFilesIfNeeded` ne le connaît pas.
  - `editor-remote-control.md:121` dit : « At the end of a run the automation restores the files it edited ».
- Hypothèses : l'auteur lance peut-être ce smoke seulement sur une copie de projet (le journal de `tasks.md:84` le note pour un sprite) ; le code ne l'impose pas.

### D3 — `world.create` ne sauvegarde pas le catalogue et ne réserve pas son fichier
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.Remote.cs:255-275` ; `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs:57-67`
- Symbole : `GameEditorRemoteHost.CreateWorld`, commande `world.create`
- Preuve :
  - `GameEditor.Remote.cs:265-266` : `EditorWorldWriter.SaveWorld(world); EditorAssetCatalogService.Add(world);`, sans `EditorAssetCatalogService.Save()`. `EditorAssetCatalogService.Add` (`EditorAssetCatalogService.cs:22-27`) n'écrit pas `AssetInfos.json`.
  - À comparer : `material.create` appelle `host.SaveAssetCatalog()` (`EditorRemoteMaterialCommands.cs:57`), particule et son appellent `EditorAssetCatalogService.Save()` (`GameEditor.Remote.cs:530, 601`).
  - `EditCommands.cs:57-62` : `if (File.Exists(fullPath)) throw ...;` puis `host.CreateWorld`, qui écrit par `EditorAssetWriterService.SaveDocument` (`EditorWorldWriter.cs:13`), sans `FileMode.CreateNew` ni `EditorRemoteAssetCreation.Reserve`.
  - `EditCommands.cs:62-64` : si `BeginOpenWorld` échoue après la création, la commande échoue avec `error ?? "... could not be opened."` ; le fichier et l'entrée en mémoire restent.
- Faits :
  - Le monde créé est ouvert, donc propre (`RequireSaved` l'exige avant) ; si personne n'appelle ensuite `project.save` (qui écrit le catalogue, `GameEditor.cs:3023`), l'entrée n'est jamais écrite et le `.world` reste hors catalogue au prochain démarrage.
  - ADR-0093 (Consequences, ligne 24) et `editor-remote-control.md:128` annoncent une création « never over an existing file » ; les autres créations réservent leur fichier en `CreateNew` (`EditorRemoteAssetCreation.cs:120-135`), pas celle du monde.
- Hypothèses : aucune.

### D4 — Retour arrière incohérent quand une création d'asset échoue
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.Remote.cs:524-538, 591-609` ; `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:53-58` ; `CasaEngine.EditorServices/EditorAssetCatalogService.cs:45-55`
- Symbole : `GameEditorRemoteHost.CreateParticleAsset`, `GameEditorRemoteHost.CreateSoundAsset`, commande `material.create`
- Preuve :
  - Particule et son : `catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { EditorAssetCatalogService.Remove(particleAsset.Id); File.Delete(file.FullPath); ... }`.
  - `EditorAssetCatalogService.Remove` (45-55) supprime le fichier, puis appelle `Save()` (réécrit `AssetInfos.json`) et lève `AssetRemoved`.
  - `material.create` : `WriteNew(...)`, `EditorAssetCatalogService.Add(material)`, `host.SaveAssetCatalog()` sans `try`.
  - `EditorRemoteEntityAssets.Create` (64-115) fait le retour arrière soigneux : toute exception, `TryRemoveEntry` en mémoire, chaque étape gardée.
- Faits :
  - Si l'échec vient de `EditorAssetCatalogService.Save()`, le `Remove` du `catch` rappelle `Save()`, qui peut lever à nouveau depuis le `catch` : l'exception sort, `File.Delete` n'est pas atteint, et le dispatcher répond `InternalError` (`EditorRemoteDispatcher.cs:188-191`).
  - Une exception d'un autre type (par exemple d'un abonné de `AssetAdded`) n'est pas rattrapée : le fichier réservé vide et l'entrée restent.
  - `material.create` n'a aucun retour arrière : un échec du catalogue laisse le fichier écrit et l'entrée en mémoire.
- Hypothèses : aucune.

### D5 — Les drapeaux `readOnly` et `destructive` ne suivent pas la définition du protocole
- Gravité : mineur
- Fichier : `Tools/CasaEngine.Editor.Remote.Protocol/RemoteMessages.cs:126-130` ; `EditorRemoteEditCommands.cs:99-103` ; `EditorRemoteMaterialCommands.cs:62-66, 93-97` ; `EditorRemoteParticleCommands.cs:112-116, 164-168` ; `EditorRemoteScreenCommands.cs:38-43` ; `EditorRemoteSoundCommands.cs:170-174` ; `EditorRemoteEntityAssetCommands.cs:55-62, 186-191` ; `Tools/CasaEngine.Editor.Mcp/EditorToolCatalog.cs:47-52`
- Symbole : `RemoteCommandDescriptor.ReadOnly`, `RemoteCommandDescriptor.Destructive`
- Preuve :
  - `RemoteMessages.cs:126-130` : `ReadOnly` = « The command reads the editor state and changes nothing » ; `Destructive` = « The command can delete or overwrite project data, or run project code ».
  - `project.save`, `material.save`, `particle.save`, `sound.save`, `entity_asset.save` : `destructive: false`, alors qu'elles réécrivent des fichiers du projet.
  - `entity_asset.get` : `readOnly: true, destructive: false`, alors que sa description dit « Opening loads the asset's components and script in a preview world, so project code runs » (57-59).
  - `material.get`, `particle.get`, `screen.get` : `readOnly: true`, et toutes ouvrent un panneau (`OpenMaterial`, `OpenParticle`, `OpenScreen` appellent `host.OpenAsset`).
  - Le serveur MCP recopie ces drapeaux en `ReadOnlyHint` et `DestructiveHint` (`EditorToolCatalog.cs:49-50`).
- Faits :
  - Pour `sound.get`, le cas est déjà consigné : D11 de `retrodoc-review-audio.md` (question). Ce défaut l'étend à `material.get`, `particle.get`, `screen.get`, `entity_asset.get`, et ajoute le cas `destructive` des sauvegardes.
  - ADR-0145 (ligne 35) a choisi `readOnly` pour `entity_asset.get` « because it does not change the project, not because it runs nothing » ; la définition de `Destructive` dans le protocole compte l'exécution du code du projet, et la commande n'est pas marquée.
  - Un client MCP qui laisse passer sans demander les outils non destructifs laisse donc passer les sauvegardes.
- Hypothèses : le sens voulu de `destructive` pour une sauvegarde n'est pas écrit dans ADR-0092 ni ADR-0093 (lus en entier) ; à trancher par l'auteur.

### D6 — `logs.read` avec `source: diagnostics` n'a pas de curseur
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteReadCommands.cs:18-23, 90-115, 125-141` ; `CasaEngine.Editor/Log/EditorDiagnosticsBuffer.cs:11, 20-23`
- Symbole : commande `logs.read`, `EditorRemoteReadCommands.ReadDiagnostics`
- Preuve :
  - Lignes 99-103 : `if (source == "diagnostics") { call.Succeed(ReadDiagnostics(maxEntries)); return; }`, avant toute lecture de `from_sequence`.
  - Lignes 129-133 : `Sequence = i`, indice dans l'instantané du tampon, qui garde 256 entrées et retire les plus anciennes (`EditorDiagnosticsBuffer.cs:20-23`).
  - La réponse est `new { entries = lines }`, sans `next_sequence` ni `lost`.
- Faits :
  - `from_sequence` est ignoré en silence pour cette source ; la description de la commande (92) et le schéma (20) le présentent comme le curseur de toute lecture.
  - Une fois le tampon plein, la même entrée change de `sequence` à chaque ajout : un client ne peut pas reprendre sa lecture.
  - `editor-remote-control.md:62` décrit le curseur puis « `source: diagnostics` reads the automation buffer », sans dire que le curseur n'y vaut pas.
- Hypothèses : aucune.

### D7 — Un client qui abandonne ne retire pas sa commande, et le CLI appelle « pas d'éditeur » un délai dépassé
- Gravité : mineur
- Fichier : `Tools/CasaEngine.Editor.Cli/CliApp.cs:96-112` ; `Tools/CasaEngine.Editor.Cli/CliArguments.cs:46, 54` ; `CasaEngine.Editor/Remote/EditorRemoteServer.cs:295-311` ; `CasaEngine.Editor/Remote/EditorRemoteControl.cs:164`
- Symbole : `CliApp.RunAsync`, `EditorRemoteServer.RunAsync`
- Preuve :
  - `CliArguments.cs:54` : délai par défaut 120 s ; `EditorRemoteControl.cs:164` : `AnswerTimeout = TimeSpan.FromMinutes(5)`.
  - `CliApp.cs:107-111` : `catch (Exception ex) when (ex is IOException or OperationCanceledException)` → message « The connection to the editor failed » et `return NoEditor;` (3).
  - `EditorRemoteServer.cs:297-311` : la commande est mise en file, puis attendue jusqu'à `_answerTimeout` ; rien ne la retire quand le client s'en va.
- Faits :
  - Une commande encore en file quand le CLI abandonne (éditeur occupé, plus de 4 appels par frame en attente) s'exécute quand même plus tard ; le CLI a déjà rendu le code 3 et le script s'est arrêté.
  - Le code 3 est documenté « no editor or lost connection » (`editor-remote-control.md:36`, `CliArguments.cs:33`) ; un délai dépassé n'est ni l'un ni l'autre.
- Hypothèses : aucune.

### D8 — Une écriture de réponse vers un client qui ne lit pas n'a pas de délai
- Gravité : question
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteServer.cs:140-149, 243-255, 290-291`
- Symbole : `EditorRemoteServer.ServeClientAsync`
- Preuve : le délai d'inactivité ne couvre que la lecture (`idle.CancelAfter(_idleTimeout)`, 245-248) ; `await pipe.WriteAsync(encoded, stop)` (290) n'a que le jeton d'arrêt ; les instances sont créées avec `outBufferSize: 0` (148).
- Faits : une réponse longue (jusqu'à 1 MiB) envoyée à un client vivant qui ne lit plus garde l'instance jusqu'à l'arrêt du serveur. Quatre clients dans cet état rendent l'éditeur injoignable, ce que ADR-0093 (Context, ligne 12) voulait éviter.
- Hypothèses : le comportement réel d'un tube nommé Windows à tampon 0 sur une écriture de 1 MiB n'est pas vérifié.

### D9 — Capture de la fenêtre : seule la cible de rendu est restaurée, et l'automation la prend pendant `Update`
- Gravité : question (AGENTS.md §9.4)
- Fichier : `CasaEngine.Editor/GameEditor.Remote.cs:36-56, 59-98` ; `CasaEngine.Editor/GameEditor.cs:8195, 8535-8557, 11979-11994`
- Symbole : `GameEditor.SaveDesktopAsPng`, `GameEditor.ProcessRemoteCapture`, `GameEditor.CaptureAutomationScreenshot`
- Preuve :
  - `GameEditor.Remote.cs:42-52` : `var previousTargets = GraphicsDevice.GetRenderTargets(); GraphicsDevice.SetRenderTarget(renderTarget); try { GraphicsDevice.Clear(...); _desktop?.Draw(); } finally { GraphicsDevice.SetRenderTargets(previousTargets); }`. `Viewport`, `ScissorRectangle`, `BlendState`, `RasterizerState`, `DepthStencilState` ne sont ni lus ni remis.
  - La capture distante est prise à la fin de `Draw` (`GameEditor.cs:11993-11994`) ; la capture de l'automation est appelée depuis `RunAutomation` (8893) et le play smoke (8411, 8448, 8505), donc depuis `Update` (8195).
- Faits :
  - Le bureau MGUI est dessiné une deuxième fois dans la frame (une fois à l'écran, 11981, une fois dans la cible de capture), et, pour l'automation, hors de la phase `Draw`.
  - Le `RenderTarget2D` est créé et libéré à chaque capture (allocation hors chemin chaud : une par capture).
- Hypothèses : `SetRenderTargets` de MonoGame remet peut-être le viewport à la taille de la cible, ce qui suffirait si le viewport précédent était plein écran ; non vérifié dans les sources de MonoGame. Un second `_desktop.Draw()` peut avoir des effets de bord (compteurs, sondes de performance) ; non lu dans MGUI.

### D10 — Sans `--pid`, le serveur MCP peut changer d'éditeur d'un appel à l'autre
- Gravité : mineur
- Fichier : `Tools/CasaEngine.Editor.Mcp/EditorConnection.cs:65-98, 115-140`
- Symbole : `EditorConnection.ConnectAsync`, `EditorConnection.CallAsync`
- Preuve : la connexion est refaite à chaque appel (« Release the pipe after every call », 94-95) ; l'éditeur est rechoisi à chaque fois : `editors.Count == 1 ? editors[0] : editors.OrderByDescending(e => e.ProcessStartUtcTicks).FirstOrDefault()` (120).
- Faits :
  - Si un second éditeur démarre avec `--remote` pendant une session, l'appel suivant part vers lui, sans avertissement ; les identifiants d'entité ou d'asset lus dans le premier éditeur sont alors envoyés au second.
  - Le CLI refuse dans ce cas (« Several editors serve remote control: choose one with --pid », `CliApp.cs:140-142`). Le choix « the most recently started » est documenté (`editor-remote-control.md:51`), pas le changement en cours de session.
- Hypothèses : aucune.

### D11 — Les schémas d'arguments ne sont pas appliqués : un argument inconnu est ignoré
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteDispatcher.cs:125-161` ; `CasaEngine.Editor/Remote/EditorRemoteCall.cs:66-79` ; `Tools/CasaEngine.Editor.Mcp/EditorToolCatalog.cs:87-95`
- Symbole : `EditorRemoteDispatcher.Execute`, `EditorRemoteCall.GetArgument`
- Preuve :
  - Chaque schéma déclare `"additionalProperties":false` (par exemple `EditorRemoteEditCommands.cs:123`), mais `Execute` appelle `command.Handler(call)` sans comparer `Request.Params` au schéma ; les gestionnaires ne lisent que les noms attendus.
  - `EditorToolCatalog.ToParams` transmet les arguments MCP tels quels.
- Faits : `entity.create` avec `{"name":"A","parent":"<guid>"}` (faute de frappe sur `parent_id`) crée l'entité à la racine et répond un succès. Le CLI et l'automation n'ont aucune validation de schéma non plus.
- Hypothèses : un client MCP valide peut-être les arguments contre le schéma avant l'appel ; dépend du client.

### D12 — `--keep-open` : pas de code de sortie, et la particule créée reste alors que les fichiers édités sont restaurés
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:8896-8904, 8911-8915, 8922-8930, 11032-11041`
- Symbole : `GameEditor.RunAutomation`, `GameEditor.DeleteAutomationCreatedParticleAssetIfNeeded`
- Preuve :
  - `Environment.ExitCode = ComputeAutomationExitCode();` n'est écrit que dans `ExitAutomation`, appelée seulement `if (_automationOptions.ExitAfterCapture)` (8901-8904, 8927-8930).
  - `RestoreAutomationEditedFilesIfNeeded()` est appelée sans condition (8897), alors que `DeleteAutomationCreatedParticleAssetIfNeeded` sort tout de suite si `!_automationOptions.ExitAfterCapture` (11034).
- Faits :
  - Avec `--keep-open`, l'éditeur fermé plus tard à la main sort avec le code par défaut, quel que soit le résultat de l'exécution.
  - Avec `--keep-open`, les fichiers édités reviennent à leur contenu d'origine et sont rechargés, mais l'asset `--create-particle-asset` reste dans le projet et dans `AssetInfos.json`. `editor-remote-control.md:121` annonce les deux à la fin d'une exécution, sans exception.
- Hypothèses : garder la particule ouverte avec `--keep-open` est peut-être voulu (pour la regarder) ; aucun commentaire ne le dit.

### D13 — Le fichier de diagnostics est écrit avant la restauration et la suppression
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:8896-8898, 8922-8924, 11435, 11445, 11054-11055` ; `CasaEngine.Editor/GameEditor.Remote.cs:171-183`
- Symbole : `GameEditor.CaptureAutomationDiagnostics`, `GameEditor.RunAutomation`
- Preuve :
  - Ordre : `CaptureAutomationDiagnostics(); RestoreAutomationEditedFilesIfNeeded(); DeleteAutomationCreatedParticleAssetIfNeeded();` (8896-8898).
  - Les lignes « Deleted created particle asset » (11054-11055) et « Restored edited ... » (11102, 11125, 11148, 11191, par `rg`) vont seulement dans le tampon ; seule la ligne « Kept » est ajoutée au fichier à part (`GameEditor.Remote.cs:175-183`).
  - Le fichier porte « Automation outcome (exit code) » calculé avant ces étapes (11435) ; `ExitAutomation` le recalcule après (8913).
- Faits : le fichier ne dit pas si la restauration et la suppression ont eu lieu ; `automation-smokes.sh:28` ne lit que ce fichier et la sortie standard, donc s4 ne voit pas la suppression de son asset.
- Hypothèses : aucune.

### D14 — Réponses d'échec mal qualifiées
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteParticleCommands.cs:104-107, 156-159` ; `EditorRemoteMaterialCommands.cs:85-88` ; `CasaEngine.Editor/GameEditor.Remote.cs:628-639`
- Symbole : `particle.create`, `particle.set_property`, `material.set_property`, `GameEditorRemoteHost.TrySetSoundProperty`
- Preuve :
  - `particle.create` : un échec d'écriture de l'hôte (`"'...' could not be written: ..."`, `GameEditor.Remote.cs:536`) devient `throw new EditorRemoteArgumentException(error ?? ...)`, donc `InvalidParams` / `invalid_argument` (`EditorRemoteDispatcher.cs:182-184`) ; `sound.create` rend `failed` pour le même cas (`EditorRemoteSoundCommands.cs:93-96`).
  - `material.set_property` et `particle.set_property` : `throw new EditorRemoteArgumentException(error)` sans repli quand `error` est nul.
  - `TrySetSoundProperty` : `if (... || !panel.ApplyChange(change)) { error = "The sound is not open."; ... }`, même quand le panneau est ouvert et que `ApplyChange` a refusé.
- Faits : le client reçoit une raison fausse (argument invalide pour une erreur disque, son « non ouvert » alors qu'il l'est).
- Hypothèses : les cas où `ApplyChange` rend `false` et où `TryApplyPropertyValue` laisse `error` nul ne sont pas lus.

Défauts du système déjà consignés ailleurs, cités sans réécriture : D15 de `retrodoc-review-cutscenes.md` (`project.save` répond `saved: true` quand la garde de sauvegarde d'une cutscene refuse) ; D13 de `retrodoc-review-editor-shell.md` (`history.undo` passe par `EditorHistoryStack.Undo`, ici `stack.Undo()` en `EditorRemoteEditCommands.cs:391`, qui ne fait rien pendant une transaction ouverte, et la commande répond `done: true`) ; D5 de `retrodoc-review-editor-shell.md` (tampon de 256 entrées et code de sortie) ; D15 de `retrodoc-review-editor-shell.md` (options inconnues ou mal formées ignorées) ; D16 et D17 de `retrodoc-review-editor-shell.md` (fichier d'erreur de `Program.Main`, cas sans restauration) ; D10, D11, D14 de `retrodoc-review-audio.md` (distance illimitée, `sound.get` en lecture seule, son non annulable) ; D15 de `retrodoc-review-world-editing.md` (retrait de composant et reparentage seulement par le pilotage à distance).

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherché : `PSX`, `PlayStation`, `decomp` dans les fichiers lus en entier (lecture directe, aucune occurrence) ; aucun ADR lu (0092, 0093) ne nomme la PSX.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — L'automation `--save-project` attend 60 frames au lieu d'une durée
- Fichiers : `CasaEngine.Editor/GameEditor.cs`
- Symboles : `GameEditor.TryApplyAutomationSaveProject`, `_automationSaveProjectFramesRemaining`
- Preuve : `GameEditor.cs:10715` : `_automationSaveProjectFramesRemaining = 60;` ; 10719-10722 : `if (_automationSaveProjectFramesRemaining > 0) { _automationSaveProjectFramesRemaining--; return; }`.
- Systèmes qui en dépendent : S32 (automation), S28 (shell, sauvegarde).
- Faits : l'attente avant le relevé de l'état des écrans dépend du nombre d'appels de `Update`, contraire à la règle du dépôt (tout avance avec le temps écoulé). Aucune source ne nomme la PSX ni la décompilation : ce n'est probablement pas une imitation PSX, mais une attente d'outillage comptée en frames.
- Piste : remplacer par une durée sur `totalGameTime`, déjà utilisé par les autres étapes.

### H2 — Les opérations `--cutscene-edit-ops` sont appliquées une par frame
- Fichiers : `CasaEngine.Editor/EditorAutomationOptions.cs`
- Symboles : `EditorAutomationOptions.CutsceneEditOperations`
- Preuve : `EditorAutomationOptions.cs:71-74` : « applied one per frame after the select and add edits ».
- Systèmes qui en dépendent : S32 (automation), cutscenes.
- Faits : même règle que H1. Le code d'application (`GameEditor.cs:9707-9733`) n'a pas été lu ; seule la documentation XML le dit. Aucune mention PSX.
- Piste : confirmer par la lecture de `ApplyNextAutomationCutsceneOperation`.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Six copies du refus en mode Play et cinq de « résoudre puis ouvrir l'asset »
- Fichiers : `EditorRemoteEditCommands.cs:334-340`, `EditorRemoteMaterialCommands.cs:253-270`, `EditorRemoteParticleCommands.cs:265-282`, `EditorRemoteSoundCommands.cs:333-350`, `EditorRemoteScreenCommands.cs:69-72, 298-307`, `EditorRemoteEntityAssetCommands.cs:41-44, 216-225`
- Symboles : `RequireEditable` (quatre méthodes privées identiques), tests en ligne de `screen.set_property` et `entity_asset.*` ; `OpenMaterial`, `OpenParticle`, `OpenScreen`, `OpenSound`, début de `OpenEntityAsset`
- Preuve : même corps `if (host.IsPlaySessionActive) throw new EditorRemoteRefusedException(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");` ; même suite `EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), <type>)` puis `if (host.OpenAsset(asset.FullPath, asset.Type) == null) throw ... "could not be opened: see logs.read."`.
- Systèmes qui en dépendent : S32 ; appelés par chaque commande d'écriture de leur famille.
- Piste : une aide commune dans `EditorRemoteReadCommands` (où vivent déjà `RequireWorld` et `RequireEntity`).

### X2 — `component.add` et `entity_asset.add_component`, `property.set` et `entity_asset.set_property`
- Fichiers : `EditorRemoteEditCommands.cs:214-247, 274-291, 350-352` ; `EditorRemoteEntityAssetCommands.cs:94-110, 121-164, 254-256`
- Symboles : gestionnaires des quatre commandes, deux `RequireComponent` privés identiques
- Preuve : même calcul du placement (`parent_component_id` → `Child`, `SceneComponent` sans racine → `Root`, sinon `List`) avec les mêmes messages ; même suite `FindEditableProperty` → `ConvertPropertyValue` → `EditorWorldOperations.SetProperty` avec le même libellé `$"Edit {GetTypeName(component)} {property.DisplayName}"`.
- Systèmes qui en dépendent : S32, édition du monde (S30 selon `retrodoc-review-world-editing.md`).
- Piste : extraire le placement et l'édition de propriété, paramétrés par le contexte d'historique et la sélection.

### X3 — Deux contrôles de chemin dans le projet et deux rédactions du refus de lien
- Fichiers : `CasaEngine.Editor/Remote/EditorRemoteValidation.cs:65-105, 246-290` ; `EditorRemoteAssetCreation.cs:95-114`
- Symboles : `TryResolveInsideProject`, `TryResolveAutomationPath`, `LinkRefusal`, `HasOnlyPlainSegments`
- Preuve : le test de confinement (`GetRelativePath`, `".."`, `IsPathRooted`) est écrit deux fois (79-83 et 257-270) ; le texte du refus de lien existe en `LinkRefusal` (102-104) et en ligne (281-283) ; `HasOnlyPlainSegments` refait le test « finit par un point ou un blanc » que `IsFreeOfLinksBelowRoot` fait déjà (133-143), et ajoute le segment vide.
- Systèmes qui en dépendent : S32 (commandes et options de l'automation), ouverture `--open-asset` au démarrage.
- Piste : un seul cœur de confinement, deux façades (chemin relatif, chemin absolu).

### X4 — Trois façons de créer un asset et de revenir en arrière
- Fichiers : `GameEditor.Remote.cs:515-543, 588-614, 661-667` ; `EditorRemoteEntityAssets.cs:64-115` ; `EditorRemoteMaterialCommands.cs:39-58`
- Symboles : `CreateParticleAsset`, `CreateSoundAsset`, `EditorRemoteEntityAssets.Create`, gestionnaire de `material.create`
- Preuve : voir D4 : réservation puis écriture puis catalogue dans les trois premiers, avec deux retours arrière différents (`Remove` sur exceptions d'E/S, `TryRemoveEntry` sur toute exception) ; aucun pour le matériau.
- Systèmes qui en dépendent : S32, catalogue d'assets.
- Piste : généraliser `EditorRemoteEntityAssets.Create` (écrivain et sauvegarde passés en délégués) aux quatre types.

### 3.2 Candidats

### C1 — Le dossier des captures est écrit deux fois, dans deux processus
- Fichiers : `CasaEngine.Editor/Remote/EditorRemoteControl.cs:194-196` ; `Tools/CasaEngine.Editor.Mcp/EditorToolCatalog.cs:132`
- Symboles : `EditorRemoteControl.DefaultCaptureDirectory`, `EditorToolCatalog.TryReadCapture`
- Preuve : `Path.Combine(Path.GetTempPath(), "CasaEngine", "editor-remote")` des deux côtés ; `CaptureDirectory { get; init; }` peut être changé côté éditeur.
- Systèmes qui en dépendent : captures distantes, serveur MCP.
- Piste : une constante dans `Remote.Protocol`, partagée par les deux.

### C2 — Contrôles de valeurs répétés entre familles d'assets
- Fichiers : `EditorRemoteMaterialCommands.cs:165-179` ; `EditorRemoteParticleCommands.cs:227-240, 252-263` ; `EditorRemoteSoundCommands.cs:306-320` ; `EditorRemoteValidation.cs:379-392`
- Symboles : texture du catalogue (matériau, particule) ; `CheckEnumName` (particule), `CheckEnum` (son), boucle d'enum de `ConvertPropertyValue`
- Preuve : même test `AssetCatalog.Get(id)` + `InferAssetType(...) == "texture"` ; trois boucles de noms d'enum, deux sans casse (`OrdinalIgnoreCase`), une avec (`Ordinal`).
- Systèmes qui en dépendent : S32.
- Piste : à confirmer : la différence de casse entre `property.set` (exacte) et les assets (sans casse) est peut-être voulue.

## 4. Réponses aux points de la fiche S32

1. Types d'entrée de la fiche : tous lus en entier (voir Périmètre), y compris ceux marqués « non lu » par la fiche (`EditorRemoteDispatcher`, `EditorRemoteCommandRegistry`, `RemoteEditorClient`, `RemoteMessageCodec`, `RemoteLineReader`, `RemoteMessages`, `CliScript`, `EditorToolCatalog`, `EditorToolCatalogState`). `WriteDiscovery` est bien à `EditorRemoteControl.cs:288`. Confirmé.
2. Outil d'éditeur : libellé « Remote Control » (`GameEditor.cs:695`), titre « [Remote Control] » (`GameEditor.cs:1251`), `--remote` (`EditorAutomationOptions.cs:412-414`). Confirmé.
3. Liste des commandes (point 1 de la consigne) : 54 commandes enregistrées : `editor.hello`, `commands.list`, `editor.status` (`EditorRemoteControl.cs:397-434`) ; `world.entities`, `entity.get`, `component.types`, `selection.get`, `logs.read` (lecture) ; `world.create`, `world.open`, `project.save`, `entity.create`, `entity.delete`, `entity.rename`, `entity.reparent`, `entity.duplicate`, `component.add`, `component.remove`, `property.set`, `selection.set`, `history.undo`, `history.redo` ; `capture.window`, `capture.viewport`, `play.status`, `play.start`, `play.stop` ; `asset.list`, `asset.open`, `panel.list`, `panel.activate`, `panel.close` ; `material.create`, `material.get`, `material.set_property`, `material.save`, `component.material_override` ; `particle.create`, `particle.get`, `particle.set_property`, `particle.save`, `particle.drop` ; `screen.get`, `screen.set_property` ; `sound.create`, `sound.get`, `sound.set_property`, `sound.save` ; six `entity_asset.*`. Les `material.*`, `particle.*`, `sound.*`, `entity_asset.*` de la fiche sont ainsi détaillés.
   - Lecture seule (`readOnly: true`) : `editor.hello`, `commands.list`, `editor.status`, les cinq lectures, `capture.*`, `play.status`, `asset.list`, `panel.list`, `material.get`, `particle.get`, `screen.get`, `sound.get`, `entity_asset.get`. Les quatre derniers `*.get` ouvrent un panneau (D5, et D11 de l'audit audio). Destructives : `entity.delete`, `component.remove`, `entity_asset.remove_component`, `play.start`.
   - Entrée d'historique : une par appel dans le contexte du monde pour les `entity.*` d'écriture, `component.add/remove`, `property.set`, `component.material_override`, `particle.drop` ; dans le contexte du panneau pour `material.set_property`, `particle.set_property`, `screen.set_property`, `entity_asset.set_property/add_component/remove_component`. Aucune : `world.create`, `world.open` (l'ouverture vide l'historique selon ADR-0092), `project.save`, `selection.set`, `panel.*`, `asset.open`, `*.create`, `*.save`, `play.*`, `capture.*`. `sound.set_property` : déjà traité par D14 de l'audit audio.
   - Refus : `play_mode_active` (toutes les écritures sauf `selection.set`, `panel.activate`, `panel.close`, `asset.open` hors `.entity`) ; `unsaved_changes` (`world.create`, `world.open`, `panel.close` d'un panneau modifié) ; `not_found` (monde, entité, composant, asset, panneau, journal absents) ; `invalid_argument` sous deux codes JSON-RPC différents (`-32602` pour `EditorRemoteArgumentException`, `-32000` pour les refus `InvalidArgument` de `world.create`, `Prepare`, `WriteNew`) ; `failed` ; `timeout` ; `message_too_long`.
   - Outils MCP : un outil par commande sauf `editor.hello` et `commands.list` (`EditorToolCatalog.cs:70-74`), soit 52 outils, plus `editor_connection` quand aucun éditeur ne sert (`EditorToolCatalogState.cs:64-68`). Aucune commande sans outil hors ces deux ; aucun outil sans commande ; les descriptions sont celles de l'éditeur, suivies du nom de la commande et de `DataNotice` (45). Les noms d'outils proposés à cette session (52 `casa-editor__*`) correspondent à cette liste.
   - Comparaison avec `editor-remote-control.md` (tableau 55-83) : les 52 commandes y sont. Contradictions : la liste des raisons (91) omet `message_too_long`, cité plus bas (136) ; « Edits are refused during play mode » (88) ne dit pas que `selection.set`, `panel.activate`, `panel.close` et `asset.open` hors `.entity` passent ; « logs.read ... `source: diagnostics` » (62) laisse croire au curseur (D6) ; « never over an existing file » (128) ne vaut pas strictement pour `world.create` (D3) ; « restores the files it edited and deletes the particle asset it created » (121) est contredit par D2 et D12, et par `--save-project`, qui ne restaure rien (D17 de l'audit du shell) ; « 3 no editor or lost connection » (36) couvre aussi le délai dépassé (D7). Les ServerInstructions du serveur MCP (`Program.cs:39-42`) disent « Each world change is one undoable step », ce que `world.create` et `world.open` ne sont pas.
4. Transport (point 2 de la consigne) : tube nommé `casaengine-editor-<32 hex>` (`RemoteDiscovery.cs:43, 50`), 4 instances (`EditorRemoteServer.cs:30`), première en `FirstPipeInstance` (146), ACL utilisateur courant + refus du groupe NETWORK (129-137), refus des clients venus par le redirecteur réseau (`IsLocalClient`, 226-235), refus en administrateur (`EditorRemoteControl.cs:315-319`). Client : `"."`, `CurrentUserOnly`, `Identification`, jeton vérifié (`RemoteEditorClient.cs:39-58`). Le jeton n'authentifie que le serveur auprès du client : l'éditeur le rend à quiconque appelle `editor.hello` (405-411) ; seule l'ACL protège le serveur. Activation : `--remote` ou la case du menu Tools (`GameEditor.cs:695-711, 1305-1308`) ; arrêt dans `OnExiting` (3423). Paramètres : types et longueurs contrôlés par `EditorRemoteCall` ; schémas non appliqués (D11). Chemins : tout chemin passe par `TryResolveInsideProject` (refus des chemins racine, `:`, sorties du projet, liens, segments finissant par un point ou un blanc) ; à la lecture, aucune commande n'écrit ni ne lit hors du projet, sauf les captures, écrites dans `%TEMP%/CasaEngine/editor-remote` sous un nom que le client ne choisit pas (`EditorRemoteControl.cs:200-205`). Taille : 1 MiB par ligne dans les deux sens (`RemoteLineReader`, `EditorRemoteServer.cs:263-288`). Exceptions : aucune ne sort de `Pump` (`EditorRemoteDispatcher.cs:139-146, 165-175`), une exception inattendue est journalisée en avertissement et rendue `InternalError`. Fil : les commandes s'exécutent sur le fil du jeu, dans `Update` (`GameEditor.cs:8054`), quatre nouvelles au plus par frame ; le fil du tube ne journalise que par `PostLog`. Restes : D7, D8, D10.
5. Réponses fausses (point 3) : nouvelles : D1 (code de sortie), D6 (curseur ignoré), D14 (raisons fausses). `entity_asset.save` rend `written` lu avant la sauvegarde (198-199), cohérent. Déjà consignés et cités en fin de partie 1 : D15 cutscenes, D13 et D5 du shell, D10, D11, D14 audio, D15 édition du monde.
6. Automation en ligne de commande (point 4) : options qui modifient des fichiers : `--set-material-property`, `--set-particle-property`, `--set-texture-sampler`, `--set-static-model-material` (instantané puis restauration), `--create-particle-asset` (supprimé à la fin, sauf `--keep-open`, D12), `--save-project` (non restauré, D17 du shell), `--document-undo-smoke` sur un son (non restauré, D2), et `viewport.editor.json` (D17 du shell). Code de sortie : D1 et D5 du shell ; `--keep-open` : D12. `--diagnostics-out` : écrit sans `try` (D17 du shell), avant la restauration (D13) ; par défaut `editor-diagnostics.txt` à côté du fichier de projet (`GameEditor.cs:11798-11800`), donc dans le projet.
7. Captures (point 5) : D9 pour l'état du `GraphicsDevice`. Fichiers : `capture-<guid>.png` en `CreateNew` dans le dossier temporaire, supprimés à `Dispose` (`EditorRemoteControl.cs:208-226, 390-395`), pas à `Stop` ; une capture dont la réponse a expiré (30 s) reste jusqu'à la fermeture. Les captures de l'automation (`--screenshot-out`) écrasent leur fichier (`FileMode.Create`, `GameEditor.cs:8550`) où l'appelant le demande, hors de toute règle de chemin (documenté : `editor-remote-control.md:118`).
8. Déclarations MCP : `.mcp.json` et `.vscode/mcp.json` lus, conformes à la fiche. `Program.cs:12-23` : tout autre argument rend 2 ; `--pid` suivi d'une valeur illisible rend aussi 2 (le test `int.TryParse` est dans la même condition). Liste rafraîchie toutes les 5 s (99-103). Confirmé.
9. Échec `CONNECTION_CLOSED` du serveur MCP pendant E5 et E6 : laissé ouvert ; la cause ne se lit pas dans le code (aucun lancement permis).
10. Fonctionnalité partielle : aucune relevée par la fiche ; la lecture ajoute que le pilotage à distance est le seul accès au retrait de composant et au reparentage (déjà D15 de l'audit d'édition du monde).
11. Mentions PSX établies : aucune ; confirmé (partie 2.1).
12. Soupçons d'imitation PSX : aucun par la fiche ; la lecture ajoute H1 et H2, attentes comptées en frames, sans lien PSX.
13. Doublon candidat `CliApp.TrySelectEditor` / `EditorConnection` : écarté comme doublon. La sélection n'est pas dupliquée : les deux règles diffèrent (le CLI refuse plusieurs éditeurs sans `--pid`, le MCP prend le plus récent), et les deux sont documentées (`editor-remote-control.md:36, 51`). La différence a une conséquence relevée en D10. Le code commun (découverte, connexion, poignée de main) est bien partagé par `RemoteDiscovery` et `RemoteEditorClient`.
14. Tests `CasaEngine.Tests/Editor/Remote/` : non lus ; non nécessaires aux constats ci-dessus.

## 5. Rattachements (P21)

Rien à signaler hors du système. Remarque interne à S32 : `GameEditor.Remote.cs` porte aussi des aides de l'automation sans rapport avec le tube (`SaveDesktopAsPng`, utilisée par `--screenshot-out` ; `_automationWrittenFileContents`, `RecordAutomationWrittenFile`, `IsAutomationFileUnchangedSinceWrite`, `TryResolveAutomationProjectPath`, lignes 36-56, 100-186). `EditorDiagnosticsBuffer` reste rattaché à S28, comme l'a écrit l'audit du shell (D5).

## 6. Limites de lecture

- Environ 2 000 lignes de l'automation de `GameEditor.cs` non lues (cutscenes, dock, texture, modèle statique, particule, instantanés, rechargements) : d'autres messages d'échec non reconnus par D1 peuvent s'y trouver ; la liste de D1 vient d'une recherche `rg` sur tout le fichier, pas de la lecture de chaque chemin.
- Les méthodes de panneau appelées par l'hôte (`TryApplyPropertyValue`, `ApplyChange`, `TrySaveLoadedAsset`, `SetPropertyCommand`) ne sont pas lues : leurs propres validations et cas d'échec ne sont pas vérifiés (D14).
- Le comportement de MonoGame (`SetRenderTargets` et viewport, D9) et des tubes nommés Windows à tampon nul (D8) n'est pas vérifié dans leurs sources.
- Aucun appel réel n'a été fait : ni CLI, ni MCP, ni automation ; le nombre d'outils MCP vu dans la session est une observation de l'environnement, pas un test.
- L'absence d'appelants a été cherchée par `rg` seulement (pas CodeGraph ni Serena).

## 7. Décompte

- D : 14 (bloquants 2 : D1, D2 ; majeurs 0 ; mineurs 10 : D3, D4, D5, D6, D7, D10, D11, D12, D13, D14 ; questions 2 : D8, D9)
- P : 0
- H : 2
- X : 4
- C : 2

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : la rédaction et la vérification des documents du système (tâche 4.60) n'ont ajouté aucun défaut de code. Cette partie ne porte qu'une précision, consignée selon la décision de l'auteur (`design.md`, D26).
- Précision de l'audit, X1 : le titre compte « six copies » du refus en mode Play. Le message `The editor is in play mode: call play.stop first.` est écrit sept fois, dans six fichiers : `EditorRemoteEditCommands.cs:338`, `EditorRemoteEntityAssetCommands.cs:43` et `:218`, `EditorRemoteMaterialCommands.cs:268`, `EditorRemoteParticleCommands.cs:280`, `EditorRemoteScreenCommands.cs:71`, `EditorRemoteSoundCommands.cs:348` (recherche `rg` relue à `f041715a5`). La liste de fichiers de X1 porte bien ces sept emplacements. `EditorRemoteAssetCommands.cs:88` porte un huitième refus, avec son propre message. Relevé par la seconde passe du `doc-verifier`.
