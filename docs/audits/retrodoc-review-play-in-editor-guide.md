# Revue du système S30 — Play dans l'éditeur

- Date : 2026-12-23
- Commit lu : `79caf8049`
- Objet : audit de revue du système S30, Play dans l'éditeur, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.55). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S30 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier**
- `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs` (159 lignes).
- `CasaEngine.EditorServices/PlayMode/` (dossier que la fiche déclarait non lu) : `EditorPlayModeService.cs` (125), `EditorWorldSleepService.cs` (74), `EditorWorldPlaySnapshot.cs` (42), `IEditorPlaySessionController.cs` (19), `EditorPlayModeStateChangedEventArgs.cs` (13), `EditorPlayModeState.cs` (10).
- `docs/editor/play-in-editor.md` (122), `docs/editor/play-in-editor-design-notes.md` (11).
- `docs/decisions/0018-play-in-editor-session-model.md` (25), `docs/decisions/0259-the-edit-world-sleeps-during-play.md` (87), `docs/decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md` (58).

**Lu en partie**
- `CasaEngine.Editor/GameEditor.cs` : 545-570 (`Dispose`), 610-620 (`CloseEditorWorlds`), 466-482 (portes de sortie et de changement de projet), 725-736 (`OnProjectLoaded`), 1360-1529 (`PlayModeService`, `OnPlaySessionStarted`, `OnPlayWorldLoaded`, `OnPlaySessionStopped`, `EnsureScriptsUpToDateForPlay`, `RebuildScriptsNow`, `PrepareWorldsForScriptReload`, `StartPlayMode`, `StopPlayMode`, `TogglePlayModePause`, `SynchronizePlayToolbar`), 2885-2900 (`OpenProjectLauncher`), 2944-2997 (`QueueProjectOpen`, `QueueProjectCreate`, `ProcessPendingProjectLauncherAction`, garde de `SaveCurrentProject`), 3450-3465 (`TrySaveAllModifiedDocuments`), 5476-5520 (ouverture d'un monde), 7928-7993 (raccourcis F5 et Maj+F5, action différée du smoke), 8053-8079 (fail-stop dans `Update`), 8367-8532 (`--play-smoke`), 11896-11922 (fail-stop dans `Draw`).
- `CasaEngine.Editor/GameEditor.Remote.cs` : 203, 820-833.
- `CasaEngine.Editor/Remote/EditorRemoteViewCommands.cs` : 38-87 (`play.status`, `play.start`, `play.stop`).
- `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs` : 28-130, 325-345 (`RequireEditable`, `world.create`, `world.open`, `project.save`).
- `CasaEngine.Editor/EditorAutomationOptions.cs` : 47, 131, 313-314 (`--play-smoke`).
- `CasaEngine.Editor/History/EditorHistoryService.cs` : 95-230 (`IsSuspended`, `Execute`, `RefuseWhileSuspended`, `Undo`, `Redo`).
- `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs` : 100-165, 204.
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs` : 52-54, 555-732 (`DrawViewport`, `PrepareForHostDraw`, `EnterPlayMode`, `BindPlayWorldCamera`, `ExitPlayMode`), 815-830, 2191-2205 (boutons Play et Pause), 2288-2330, 2333-2367 (liseré, `SynchronizePlayToolbarState`).
- `CasaEngine.Editor/Controls/EntitiesPanel.cs` : 95-175.
- `CasaEngine.Editor/EditorSelection.cs` : déclarations (92 lignes, recherche `rg`).
- `CasaEngine/Framework/Application/GameManager.cs` : 40-224 (`TimeScale`, `SetCurrentWorld`, `UpdateWorld`), 440-460, 560-775 (`SetWorldToLoad`, `ResumeWorld`, `ApplyWorldResume`, `RestoreWorld`), 869-875.
- `CasaEngine/Framework/Application/CasaEngineGame.cs` : 614-693 (`Update`).
- `CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs` : 55-80.
- `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs` : 48-58.
- `CasaEngine/Framework/Scene/World/World.cs` : 300-345 (`Clear`).
- `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs` : 340-372.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : 23-95, 212-227 (`SaveWorld`, `GetEntityReferences`).
- `CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs` : 30-50.
- Preuve d'usage, non audité : `CasaEngine.Tests/Editor/EditorPlaySessionControllerTests.cs` (195, noms des tests), `CasaEngine.Tests/EditorServices/EditorPlayModeServiceTests.cs` (184, noms des tests), `Tools/automation-smokes.sh:42`.
- Audits voisins, par titres et entrées citées : `docs/audits/retrodoc-review-application-and-game-loop.md` (D1, D2, D21, D22, X2), `retrodoc-review-world-editing.md` (D1, D18), `retrodoc-review-world-and-entities.md` (D18), `retrodoc-review-scripting-and-coroutines.md` (D2, D3, D4), `docs/audits/analysis-component-lifecycle.md:100` (L17), `docs/tasks/archive/component-lifecycle-tasks.md:29` (O6).
- Documents de l'éditeur, par `rg` : `editor-remote-control.md`, `editor-inspector.md`, `editor-history.md`, `world-and-entities-editor.md`, `world-viewport-cameras.md`, `viewport-camera-controls.md` (lignes qui citent le Play).

## 1. Défauts de code

### D1 — Un monde vers lequel un script bascule pendant le Play n'est vidé ni au Stop ni à la fermeture de l'éditeur
- Gravité : majeur (propriété des objets : `AGENTS.md` §9.2 « propriété explicite des objets » ; ADR-0293 D6 et doc de `RestoreWorld` : le monde remplacé reste à l'appelant, qui doit le vider)
- Fichier : `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:72, 95, 115-117` ; `CasaEngine/Framework/Application/GameManager.cs:149-181, 454, 756-757`
- Symbole : `EditorPlaySessionController.StopSession`, `EditorPlaySessionController.GetWorldsToClose`
- Preuve :
  - `StopSession` ne vide que le monde qu'il a créé : `_playWorld?.Clear();` (ligne 72), puis `game.GameManager.RestoreWorld(_editWorld);` (ligne 95) ;
  - `GetWorldsToClose` rend `(controller._editWorld, controller._playWorld)` pendant le Play (lignes 115-117), jamais `GameManager.CurrentWorld` ;
  - un script ou un écran peut changer de monde par nom : `ChangeWorld = SetWorldToLoad,` (`GameManager.cs:454`) ; `UpdateWorld` vide alors le monde courant et en charge une copie : `_currentWorld.Clear();` puis `SetCurrentWorld(_game.AssetContentManager.LoadCopy<Scene.World.World>(assetInfo.Id));` (lignes 164, 178) ;
  - `RestoreWorld` : « The world it replaces is not cleared: the caller keeps ownership of it (ADR-0253). » (lignes 756-757).
- Faits :
  - Après un changement de monde par nom pendant le Play, `_playWorld` désigne le monde de jeu déjà vidé par le manager ; le monde chargé par nom est le monde courant. Au Stop, `RestoreWorld` le remplace sans le vider : ni `OnEndPlay`, ni `Detach` de ses composants.
  - À la fermeture pendant le Play, `CloseEditorWorlds` (`GameEditor.cs:615-620`) passe par `GetWorldsToClose` : le monde chargé par nom n'est pas vidé non plus.
  - Le défaut est déjà nommé hors des revues retrodoc : contexte d'ADR-0259 (ligne 13, « stopping the play drops a world a script switched to without `Clear` (L17) ») et point ouvert O6 (7) du plan archivé `docs/tasks/archive/component-lifecycle-tasks.md:29` (« l'éditeur ne vide pas un monde vers lequel un script a basculé pendant le Play (L17, D6) »), reporté sans correction. Aucune revue `retrodoc-review-*` ne le consigne.
  - Aucun test de `EditorPlaySessionControllerTests.cs` ne couvre ce cas (noms des neuf tests lus).
- Hypothèses : les sons de ce monde sont coupés par `StopAllExceptBus` (ligne 71) ; ses corps physiques, ses abonnements et ses écouteurs restent enregistrés. Non vérifié composant par composant.

### D2 — Après un changement de monde par un script pendant le Play, la vue garde la caméra du monde vidé
- Gravité : majeur (contraire à ADR-0018 : « in Play, the viewport's RenderView is driven by the first `CameraComponent` of the played world »)
- Fichier : `CasaEngine.Editor/GameEditor.cs:1387, 1391-1399` ; `CasaEngine.Editor/Controls/WorldViewportPanel.cs:565-573, 687-688`
- Symbole : `GameEditor.OnPlayWorldLoaded`, `WorldViewportPanel.DrawViewport`, `WorldViewportPanel.BindPlayWorldCamera`
- Preuve :
  - `_editorRuntime.GameManager.WorldLoaded += OnPlayWorldLoaded;` (ligne 1387), et le gestionnaire se désabonne dès son premier appel : `_editorRuntime.GameManager.WorldLoaded -= OnPlayWorldLoaded;` (ligne 1395) ;
  - `DrawViewport`, en Play, remet la caméra retenue à chaque frame : `if (_playModeCamera != null && _renderView != null && !ReferenceEquals(_renderView.Camera, _playModeCamera)) { _renderView.Camera = _playModeCamera; }` (lignes 569-573).
- Faits :
  - `BindPlayWorldCamera` ne s'exécute qu'au chargement du premier monde de jeu. Un second `WorldLoaded` pendant la même session (monde chargé par nom, voir D1) ne relie aucune caméra.
  - `_playModeCamera` reste la caméra du premier monde de jeu, vidé par `UpdateWorld` (`GameManager.cs:164`), et `DrawViewport` la réimpose à chaque frame à une vue dont le monde est le nouveau monde courant (`SynchronizeRenderViewWorld`, ligne 563).
- Hypothèses : le rendu par une caméra dont le monde est vidé peut aussi bien afficher un mauvais cadrage que lever ; non vérifié dans le pipeline de rendu.

### D3 — Une exception levée après l'installation du monde de jeu laisse l'éditeur à moitié en Play, en état `Editing`
- Gravité : mineur (déclencheur non établi ; conséquence possible : perte du monde d'édition)
- Fichier : `CasaEngine.EditorServices/PlayMode/EditorPlayModeService.cs:33-41` ; `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:48-60`
- Symbole : `EditorPlayModeService.TryStartPlay`, `EditorPlaySessionController.StartSession`
- Preuve :
  - `StartSession` met le monde d'édition en veille, change la politique et installe le monde de jeu (`EditorWorldSleepService.Sleep(editWorld);`, `game.ExecutionPolicy = GameplayExecutionPolicies.EditorSimulation;`, `game.GameManager.SetWorldToLoad(_playWorld);`, lignes 53-57), puis appelle `SessionStarted?.Invoke();` (ligne 60), sans `try` ;
  - en cas d'exception, `TryStartPlay` ne fait que `SetState(EditorPlayModeState.Editing); throw;` (lignes 37-41) ;
  - `TryStopPlay` refuse tout état autre que `Playing` ou `Paused` (ligne 55).
- Faits :
  - Si un abonné de `SessionStarted` (`GameEditor.OnPlaySessionStarted`, lignes 1377-1389 : `StopCameraPilot`, `IsSuspended = true`, `EnterPlayMode`) lève, le service repasse en `Editing` alors que le monde d'édition dort, que le monde de jeu est courant et que la politique est `EditorSimulation`. Le Stop est alors refusé.
  - Un Play suivant capture `game?.GameManager.CurrentWorld` (ligne 41), c'est-à-dire le monde de jeu, comme monde d'édition, et écrase `_editWorld` (ligne 48) : le vrai monde d'édition, endormi, n'est plus tenu par personne.
  - `TryStartPlay_WhenControllerThrows_ReturnsToEditingAndPropagates` (test du service) ne vérifie que l'état du service.
- Hypothèses : je n'ai pas établi qu'un abonné de `SessionStarted` puisse lever (par exemple `_editorRuntime.InputComponent` nul dans `EnterPlayMode`, ligne 649).

### D4 — F5 pendant le Play avec des scripts modifiés écrit une fausse erreur « Play mode canceled »
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:1413-1430, 1474-1477, 7938-7947`
- Symbole : `GameEditor.StartPlayMode`, `GameEditor.EnsureScriptsUpToDateForPlay`, `GameEditor.RebuildScriptsNow`
- Preuve :
  - F5 sans Maj appelle `StartPlayMode()` sans regarder l'état (lignes 7945-7946) ;
  - `StartPlayMode` vérifie d'abord les scripts : `if (!EnsureScriptsUpToDateForPlay()) { Logs.WriteError("Play mode canceled: gameplay scripts are not buildable."); return; }` (lignes 1474-1477) ;
  - pendant la session, `RebuildScriptsNow` rend false : `Logs.WriteWarning("Stop the play session before rebuilding the gameplay scripts."); return false;` (lignes 1427-1430).
- Faits : avec des sources plus récentes que la DLL, un F5 pendant le Play écrit un avertissement puis une erreur qui dit les scripts « not buildable » et la session « canceled », alors que la session continue. Sans scripts modifiés, `TryStartPlay` refuse sans message (`EditorPlayModeService.cs:25-28`).
- Hypothèses : aucune.

### D5 — La sélection n'est pas vidée au Stop : une entité du monde de jeu détruit peut rester sélectionnée
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:1401-1411, 5512-5517` ; `CasaEngine.Editor/EditorSelection.cs:58`
- Symbole : `GameEditor.OnPlaySessionStopped`
- Preuve :
  - à l'ouverture d'un monde : « Undo entries and the selection reference entities of the outgoing world. » puis `_editorSelection.Clear();` (lignes 5512, 5517) ;
  - `OnPlaySessionStopped` ne touche que l'historique, l'abonnement et le viewport (lignes 1403-1410) ;
  - `rg "EditorSelection.Current.Clear\(\)|_editorSelection.Clear\(\)"` ne trouve que `GameEditor.cs:733`, `:5517` et `GameEditor.Remote.cs:221`.
- Faits :
  - Pendant le Play la Hierarchy montre le monde de jeu (`EntitiesPanel.Update` suit `_getCurrentWorld()`, lignes 101-109), donc l'utilisateur peut y sélectionner une entité du monde de jeu.
  - Au Stop, ce monde est vidé (`StopSession`, ligne 72), mais `EditorSelection` garde l'entité. La Hierarchy du monde d'édition ne la trouve pas et vide seulement son arbre (`EntitiesPanel.cs:163-171`).
- Hypothèses : l'Inspector continue alors d'afficher l'entité détruite, et une écriture y passe par l'historique redevenu actif ; non vérifié dans `EntityDetailsPanel`.

### D6 — La pause ne fige pas tout ce que le document dit figé
- Gravité : question (le document promet plus que le code ; je ne sais pas ce que l'auteur attend de la pause)
- Fichier : `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:137-158` ; `CasaEngine/Framework/Application/GameManager.cs:212-217` ; `CasaEngine/Framework/Application/CasaEngineGame.cs:633-673` ; `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs:344-370`
- Symbole : `EditorPlaySessionController.SetPaused`
- Preuve :
  - la pause ne fait que `game.GameManager.TimeScale = paused ? 0f : 1f;` et `PauseAllExceptBus(AudioBusNames.Editor)` (lignes 145, 152) ;
  - `UpdateWorld` appelle toujours `_frameIndex++;` et `CurrentWorld?.Update(frameTime);` (lignes 214-217) ;
  - une coroutine qui rend `null` reprend à `context.FrameIndex + 1` (`CoroutineManager.cs:369`), et `WaitForSecondsRealtime` décompte `context.UnscaledDeltaTime` (ligne 19) ;
  - `CasaEngineGame.Update` passe le `gameTime` non mis à l'échelle à `view.UIView?.Update(gameTime)`, `world.UpdateWorldUI(gameTime)` et à chaque `GameComponent` (lignes 636, 657, 672) ; `AudioSystemComponent` et `ScreenEffectComponent` font `Service.Update((float)gameTime.ElapsedGameTime.TotalSeconds)` (lignes 112 et 102).
  - `docs/editor/play-in-editor.md:16-17` : « fige gameplay, animations et physique via `GameManager.TimeScale = 0` ».
- Faits :
  - En pause, les `Update` des entités et des scripts sont appelés avec un pas nul ; les coroutines qui attendent une frame avancent ; l'UI des vues et du monde, les fondus d'écran et les fondus audio avancent au temps réel ; une voix lancée pendant la pause joue.
  - La physique s'arrête bien : `elapsedTime = ... * timeScale; if (elapsedTime <= 0f) return;` (`PhysicsSystemComponent.cs:65-69`).
  - Il n'y a pas de pas à pas : ni `EditorPlayModeService` ni `IEditorPlaySessionController` n'ont de méthode de ce genre, et `play-in-editor.md:91` le dit (« Pas de frame-step »).
  - Aucune commande distante de pause : `EditorRemoteViewCommands.cs` n'enregistre que `play.status`, `play.start`, `play.stop` (lignes 44-86).
- Hypothèses : je n'ai pas vérifié que `ScreenEffectComponent` est présent dans le runtime hébergé par l'éditeur.

### D7 — Pendant le Play, les documents Sound, Sprite, StaticModel et Texture sont modifiés sans entrée d'historique, contre le contrat d'`IsSuspended`
- Gravité : question (le comportement est documenté, le commentaire du service dit le contraire)
- Fichier : `CasaEngine.Editor/History/EditorHistoryService.cs:108-112` ; `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs:106-110, 151-156, 204`
- Symbole : `EditorHistoryService.IsSuspended`, `DocumentInspectorHistory.CanRecord`
- Preuve :
  - « While suspended (play-in-editor session), commands are refused instead of being executed: runtime state must not enter the undo stacks nor mutate the documents. » (`EditorHistoryService.cs:109-110`) ;
  - `private bool CanRecord() => HasContext && !_history.IsSuspended;` (ligne 204), et sans enregistrement : `set(after); _changed(rebuildInspector); return DocumentChangeOutcome.Untracked;` (lignes 151-155) ;
  - `docs/editor/editor-inspector.md:47` : « A document written through `DocumentInspectorHistory` (Sound, Sprite, StaticModel, Texture) is changed without an entry and logs nothing. »
- Faits : pendant le Play, une écriture de l'Inspector sur une entité, un composant ou un monde est refusée avec un message (`RefuseWhileSuspended`, lignes 139-148), mais une écriture sur ces quatre documents est appliquée sans entrée d'annulation. Deux politiques pour le même état « historique suspendu ».
- Hypothèses : ADR-0318 D5 a peut-être fixé ce partage ; je n'ai lu cette ADR que par la citation de `RefuseWhileSuspended` (ligne 136).

### D8 — La capture du monde pour le Play modifie le monde d'édition, contrairement à ce qu'elle annonce
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/PlayMode/EditorWorldPlaySnapshot.cs:7-10, 14-20` ; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:35-40`
- Symbole : `EditorWorldPlaySnapshot.Capture`, `EditorEntityJsonSerializer.SaveWorld`
- Preuve :
  - « The edit world itself is never touched, so stopping the play session simply reinstalls it. » (`EditorWorldPlaySnapshot.cs:9-10`) ;
  - `Capture` appelle `EditorEntityJsonSerializer.SaveWorld(world, node);` (ligne 19), qui écrit dans chaque référence du monde : `entityReference.InitialLocalTransform.CopyFrom(entityReference.Entity.RootComponent.LocalTransform);` (`EditorEntityJsonSerializer.cs:39`).
- Faits :
  - Chaque Play (et chaque rechargement de scripts, `GameEditor.cs:1457`) réécrit la pose initiale des références du monde d'édition. Ensuite `StartSession` met ce monde en veille (`OnDisable` de ses composants actifs, ADR-0259) : il n'est pas « never touched ».
  - Le document dit aussi « le monde d'édition — jamais modifié — est réinstallé » (`play-in-editor.md:34-35`) et ne parle pas de la mise en veille.
- Hypothèses : `InitialLocalTransform` n'est lu que par la sauvegarde ; si un autre lecteur existe, la capture change son résultat. Non cherché.

### D9 — Trois contrôles du `--play-smoke` ne peuvent jamais échouer
- Gravité : mineur
- Fichier : `CasaEngine.Editor/GameEditor.cs:8428-8442, 8452-8456`
- Symbole : `GameEditor.ProcessAutomationPlaySmoke`
- Preuve : la branche des contrôles n'est prise que si `playing && worldSwapped && materialized && phaseElapsed > TimeSpan.FromSeconds(1.5)` (ligne 8428), puis enregistre `RecordPlaySmokeCheck("play session started", playing);`, `("world swapped to play copy", worldSwapped);`, `("play world materialized", materialized);` (lignes 8440-8442).
- Faits : ces trois lignes sont toujours PASS. Un échec de l'une de ces conditions n'apparaît que par la ligne unique « FAIL - play never reached running state » après 15 s (lignes 8452-8456). Le smoke ne contrôle pas non plus que le monde d'édition est réveillé après le Stop (lignes 8497-8503 : instance, nombre d'entités, politique, échelle de temps, viewport).
- Hypothèses : aucune.

### D10 — Un changement de projet demandé depuis un lanceur déjà ouvert n'est pas gardé contre le Play
- Gravité : question
- Fichier : `CasaEngine.Editor/GameEditor.cs:2885-2894, 2944-2960, 478-482, 3452-3457`
- Symbole : `GameEditor.OpenProjectLauncher`, `GameEditor.QueueProjectOpen`
- Preuve :
  - seule l'ouverture du lanceur est refusée : `if (_playModeService?.IsPlaySessionActive == true) { Logs.WriteWarning("Play mode is active: stop the play session before switching project."); return; }` (lignes 2887-2891) ;
  - `QueueProjectOpen` et `QueueProjectCreate` ne regardent pas la session (lignes 2944-2977) ; la porte `_projectSwitchGate` n'arrête le Play que si des documents sont modifiés et que l'utilisateur choisit d'enregistrer (`TrySaveAllModifiedDocuments`, lignes 3454-3457).
- Faits : si le lanceur est ouvert avant le Play, choisir un projet pendant le Play charge le projet sans arrêter la session.
- Hypothèses : je n'ai pas vérifié que le lanceur reste ouvert et que F5 ou le bouton Play restent accessibles pendant qu'il l'est (la capture du clavier par le shell, `IsEditorShellCapturingKeyboard`, n'a pas été lue). Ce que deviennent l'état `Playing`, l'historique suspendu et les deux mondes tenus par le contrôleur après `OnProjectLoaded` (lignes 728-736) n'est pas lu.

### D11 — Le retour au monde d'édition ne remet ni sa résolution virtuelle ni la taille de fenêtre
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/GameManager.cs:759-768, 186-187, 731-739` ; `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:88, 95`
- Symbole : `GameManager.RestoreWorld`, `EditorPlaySessionController.StopSession`
- Preuve :
  - `RestoreWorld` fait seulement `_worldToLoad = null; _isNewWorld = false; _worldToResume = null; SetCurrentWorld(world); OnWorldChange();` (lignes 763-767) ;
  - le chargement du monde de jeu applique sa résolution : `_game.UseWorldVirtualResolution(CurrentWorld);` (ligne 187) ;
  - la reprise d'ADR-0293 fait, elle, `useWorldVirtualResolution(world);` et `world.OnScreenResized(screenWidth, screenHeight);` (lignes 732, 739) ; ADR-0293:12 relève déjà que `RestoreWorld` « does not restore the virtual resolution nor rebuild the views ».
- Faits : au Stop, la résolution virtuelle en vigueur reste celle du dernier monde chargé pendant la session. Pour une copie du monde d'édition c'est la même ; après un changement de monde par un script (D1), ce n'est plus le cas. Une taille de fenêtre changée pendant le Play n'est pas donnée aux caméras du monde d'édition par `RestoreWorld`.
- Hypothèses : `ExitPlayMode` redonne la taille à la caméra de la vue (`viewCamera.OnScreenResized(_rtWidth, _rtHeight);`, `WorldViewportPanel.cs:716`), ce qui couvre peut-être le cas courant ; les autres caméras du monde d'édition ne sont pas couvertes. Ce que l'éditeur fait de la résolution virtuelle hors du Play n'est pas lu.

Défauts déjà consignés ailleurs, non réécrits ici, qui touchent la session de jeu :
- `retrodoc-review-application-and-game-loop.md` D2 : `SetWorldToLoad(World)` change le monde courant tout de suite. Conséquence ici : dès `StartSession` (ligne 57), `CurrentWorld` est le monde de jeu non chargé.
- `retrodoc-review-application-and-game-loop.md` D1 : un nom de monde en attente vide le monde passé par référence ; il touche `StartSession` si un chargement par nom était en attente.
- `retrodoc-review-application-and-game-loop.md` D22 et X2 : la caméra choisie peut être inactive ; `BindPlayWorldCamera` a la même règle (voir X1).
- `retrodoc-review-world-editing.md` D1 et `retrodoc-review-world-and-entities.md` D18 : ce que la sauvegarde perd (entités issues d'un `.entity`, entités enfants, `IsEnabled`) manque aussi à la copie de jeu, qui passe par la même `SaveWorld`. `play-in-editor.md:84-86` le dit pour les assets.
- `retrodoc-review-world-editing.md` D18 : `SaveCurrentProject` ; la garde du Play (ligne 2993) y est déjà vue.
- `retrodoc-review-scripting-and-coroutines.md` D2, D3, D4 : build synchrone avant le Play, erreur après le vidage du monde lors d'un rechargement, dossiers de build et copies shadow jamais supprimés.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché : `rg -i "psx|playstation|ps1|alundra|decompil|reverse.engineer"` dans `CasaEngine.Editor/PlayMode`, `CasaEngine.EditorServices/PlayMode`, `docs/editor/play-in-editor.md` et les ADR 0018 et 0259 : aucune occurrence.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. La session de jeu suit le temps écoulé (`TimeScale`, `PhysicsSystemComponent.cs:65-66`). Ce qui avance par frame pendant la pause (coroutines qui rendent `null`, D6) appartient au système des coroutines, revu dans `retrodoc-review-scripting-and-coroutines.md`, et n'est pas propre au Play.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Recherche de « la caméra du monde » : le Play en a une troisième copie
- Fichiers et symboles : A = `WorldViewportPanel.BindPlayWorldCamera` ; B = `DefaultRuntimeViewBootstrapper.BootstrapViews` (recherche de caméra).
- Preuve :
  - A, `WorldViewportPanel.cs:675-685` : `for (int i = 0; i < entities.Count; i++) { gameCamera = entities[i].GetComponent<CameraComponent>(); if (gameCamera != null) break; }` puis `gameCamera ??= world.CreateDefaultCamera();` ;
  - B, `DefaultRuntimeViewBootstrapper.cs:51-57` : `world.Entities.Select(static entity => entity.GetComponent<CameraComponent>()).FirstOrDefault(...)` puis `camera = world.CreateDefaultCamera();`.
- Ce qu'ils font en commun : première caméra des entités racines, sans test d'activité, sinon caméra par défaut. ADR-0018 veut cette égalité (« same rule as `DefaultRuntimeViewBootstrapper` »).
- Qui appelle A : `GameEditor.OnPlayWorldLoaded` (`GameEditor.cs:1398`). Qui appelle B : `GameManager.UpdateWorld` (ligne 199) et `BootstrapViewsOfTheGame` (ligne 708), hors politique à vues externes.
- Systèmes qui en dépendent : S30, S03 (caméras et vues). Prolonge X2 de `retrodoc-review-application-and-game-loop.md` (B y est comparé à `ActiveCameraSearch.FindFirstActiveCamera`).
- Piste : une seule recherche partagée, qui suivrait la correction de D22 de la revue application.

### 3.2 Candidats

### C1 — `GameManager.RestoreWorld` suivi de `EditorWorldSleepService.Wake`, et `GameManager.ResumeWorld`
- Fichiers et symboles : A = `EditorPlaySessionController.StopSession` (`Wake` puis `RestoreWorld`) ; B = `GameManager.ResumeWorld` / `ApplyWorldResume`.
- Preuve :
  - A, `EditorPlaySessionController.cs:88, 95` : `EditorWorldSleepService.Wake(_editWorld);` puis `game.GameManager.RestoreWorld(_editWorld);` ; `RestoreWorld` : « Reinstalls an already-loaded world as the current world without running LoadContent/BeginPlay again » (`GameManager.cs:753-755`) ;
  - B, `GameManager.cs:731-749` : `SetCurrentWorld(world);`, `useWorldVirtualResolution(world);`, `world.Wake();`, `world.OnScreenResized(...)`, synchronisation des joueurs, `OnWorldChange();`, `WorldResumed`.
- Ce qu'ils font en commun : réinstaller comme monde courant un monde déjà chargé et endormi, sans `LoadContent` ni `BeginPlay`, et le réveiller.
- Divergence : A est immédiat, B différé au `UpdateWorld` suivant ; A ne remet ni la résolution virtuelle ni la taille (D11) et ne lance pas `CollectUnreferenced` ; A réveille avant de rendre le monde courant, B après.
- Qui appelle A : `EditorPlayModeService.TryStopPlay` (`EditorPlayModeService.cs:63`). Qui appelle B : les jeux et la démo `WorldResumeDemo` (ADR-0293, notes T2.1).
- Systèmes qui en dépendent : S30, S01 (application et boucle de jeu).
- Piste : ADR-0293 garde exprès `RestoreWorld` pour l'éditeur (« Editor Play and Stop are unchanged ») ; à confirmer par l'auteur avant tout rapprochement.

## 4. Réponses aux points de la fiche S30

1. Type d'entrée `EditorPlaySessionController` : confirmé. Messages « Play mode started on world '...' » ligne 59 et « Play mode stopped, edit world restored. » ligne 102, lus. Défauts D1, D3.
2. Type d'entrée `StartPlayMode`, `StopPlayMode` : confirmés (`GameEditor.cs:1470-1506`). F5 et Maj+F5 : lignes 7938-7947 à `HEAD` (la fiche dit 7938-7945). Défaut D4.
3. Refus de sauvegarde pendant la session : confirmé, `SaveCurrentProject` ligne 2993-2997 (la fiche dit 2994 pour la méthode, qui commence ligne 2991). Ctrl+S passe par la même méthode (ligne 7980). Côté distant, `project.save` appelle `RequireEditable` (`EditorRemoteEditCommands.cs:106`). La sortie et le changement de projet avec documents modifiés arrêtent d'abord le Play (`TrySaveAllModifiedDocuments`, lignes 3454-3457).
4. `RefuseWhileSuspended` : confirmé (`EditorHistoryService.cs:139-148`) ; `Undo` et `Redo` testent `IsSuspended` (lignes 208, 219). `IsSuspended` est posé par `OnPlaySessionStarted` et retiré par `OnPlaySessionStopped` (`GameEditor.cs:1381, 1403`). Écart D7.
5. Composants d'entité exposés : aucun, confirmé.
6. Boutons « Play » et « Pause » : confirmés, `WorldViewportPanel.cs:2191-2205` ; l'état des boutons est resynchronisé sans rappel (`SynchronizePlayToolbarState`, lignes 2350-2367), et chaque action le fait dans son `finally` (`GameEditor.cs:1486-1489, 1502-1505, 1518-1521`).
7. Commandes distantes `play.start`, `play.stop`, `play.status` : confirmées (`EditorRemoteViewCommands.cs:44-86`). Pas de commande de pause. Les éditions distantes sont refusées pendant le Play (`RequireEditable`, `EditorRemoteEditCommands.cs:334-340`, et les familles matériau, particule, son, écran, asset d'entité).
8. Option `--play-smoke` : confirmée (`EditorAutomationOptions.cs:313-314`, `GameEditor.cs:8367-8532`, `Tools/automation-smokes.sh:42`, scénario `s8`). Défaut D9.
9. Tests de session de jeu dans `CasaEngine.Tests/Editor/` : nommés ici, `EditorPlaySessionControllerTests.cs` (9 tests) ; la machine à états est testée dans `CasaEngine.Tests/EditorServices/EditorPlayModeServiceTests.cs` (11 tests), `EditorWorldPlaySnapshotTests.cs` à côté. Lus par leurs noms seulement.
10. Fonctionnalité partielle « aucun relevé » : à nuancer. Pas de pas à pas, pas de caméra libre (`play-in-editor.md:91`, `play-in-editor-design-notes.md`) ; pause partielle (D6).
11. Mentions PSX établies : aucune, confirmé (section 2.1).
12. Soupçons d'imitation PSX : aucun, confirmé (section 2.2).
13. Doublons candidats « aucun relevé » : un doublon constaté (X1) et un candidat (C1) ajoutés.
14. Limite « `CasaEngine.EditorServices/PlayMode/` non lu » : levée, dossier lu en entier (six fichiers, 283 lignes).
15. Limite « mécanisme de mise en veille et de restauration non lu » : levée. Veille : `World.Sleep` par `EditorWorldSleepService.Sleep` au démarrage, avant l'installation du monde de jeu (ligne 53). Restauration : au Stop, sons coupés hors bus `Editor`, monde de jeu vidé, `TimeScale` à 1, politique `EditorPreview`, réveil puis `RestoreWorld`, chacun dans un `finally` (lignes 66-104). Écarts D1, D11, C1.

Points propres à ce système :

16. Copié, mis en veille, restauré, et ce qui fuit :
   - Copié : le document du monde, par la sérialisation de sauvegarde (`EditorWorldPlaySnapshot.Capture`), pas l'état d'exécution des entités. Ce que la sauvegarde perd manque à la copie (revues citées sous la section 1).
   - En veille : le monde d'édition entier (ADR-0259 : `OnDisable` des composants actifs, écouteur, voix, corps physiques rendus). Non remis en état : la sélection (D5).
   - Historique : suspendu, puis rétabli tel quel. Rien n'entre dans la pile du monde pendant le Play. Des documents peuvent être modifiés sans entrée (D7).
   - État « modifié » : ni `StartSession` ni `StopSession` ne le touchent (aucun appel à `_editorDirtyState` dans les lignes 1377-1411).
   - Assets : `RestoreWorld` ne lance pas `CollectUnreferenced`. Ce que seul le monde de jeu tenait est rendu à la prochaine vraie bascule de monde (`GameManager.cs:130-140`). Déduit du code, pas mesuré.
   - Bus audio : `StopAllExceptBus(AudioBusNames.Editor)` au Stop, pause et reprise hors bus `Editor`.
   - Physique : le monde de jeu est vidé au Stop ; le monde d'édition n'est pas avancé pendant la session (ADR-0259, notes B7).
   - Messages différés du bus du monde d'édition : non lus.
   - Monde chargé par un script : fuit (D1, D2).
17. Échecs :
   - Démarrage : un échec de la capture lève avant la veille, et le service revient en `Editing` (`EditorPlayModeService.cs:37-41`). Un échec de build des scripts annule le Play (`GameEditor.cs:1474-1478`). Un échec après l'installation du monde de jeu laisse un état incohérent (D3). Un `LoadContent` qui lève au frame suivant est pris par le fail-stop de `Update` (`GameEditor.cs:8072-8078`).
   - Script qui lève pendant le jeu : fail-stop dans `Update` et dans `Draw` (lignes 8072-8078, 11916-11921). Les deux attrapent toute exception de `UpdateHost` ou `DrawHost` pendant la session, y compris celles du moteur.
   - Éditeur fermé pendant le Play : `Dispose` appelle `CloseEditorWorlds`, qui vide le monde de jeu puis le monde d'édition (lignes 562, 615-620). Le monde chargé par un script n'est pas vidé (D1). Avec des documents modifiés et le choix d'enregistrer, le Play est d'abord arrêté (lignes 3454-3457).
   - Projet changé pendant le Play : refusé à l'ouverture du lanceur, pas garanti depuis un lanceur déjà ouvert (D10). Les commandes distantes `world.create` et `world.open` sont refusées. L'ouverture d'un monde depuis l'éditeur arrête d'abord le Play (`GameEditor.cs:5478-5482`).
18. Pause et pas à pas : la pause existe (bouton, état `Paused`, `TimeScale = 0`, voix en pause hors bus `Editor`) ; pas de pas à pas. Ce qui avance quand même : D6.
19. Défauts déjà consignés : cités sans réécriture (fin de la section 1). `retrodoc-review-editor-shell.md` n'existe pas : rien n'y est renvoyé. Le défaut D1 était déjà nommé dans l'ADR-0259 et dans le plan archivé (O6, 7), pas dans une revue retrodoc.

Document `docs/editor/play-in-editor.md` confronté au code :
20. Lignes 16-17 : « fige gameplay, animations et physique ». Contredit en partie (D6).
21. Lignes 19-20 : « les raccourcis de l'éditeur (undo/redo, etc.) sont suspendus pendant le Play ». Les raccourcis restent lus (`GameEditor.cs:7932-7981`) : Undo et Redo sont refusés par l'historique, Ctrl+S par `SaveCurrentProject`, F5 relance `StartPlayMode` (D4). L'effet est proche, le mécanisme n'est pas celui qui est décrit.
22. Lignes 33-35 : « le monde d'édition — jamais modifié — est réinstallé ». Le document ne dit pas que ce monde dort pendant le Play (ADR-0259), et la capture le modifie (D8).
23. Lignes 37-39 : sauvegarde refusée, historique suspendu, changement de projet bloqué, fail-stop. Conforme, avec D10 pour le projet.
24. Lignes 54-63 et 89-90 : rechargement des scripts. Conforme au code lu (`GameEditor.cs:1413-1468`) ; les défauts du rechargement sont dans la revue des scripts.
25. Ligne 94 : « Un seul monde de play à la fois ». Vrai pour le contrôleur ; un script peut en charger un autre, qui fuit (D1).
26. Ligne 4 : `Verified against: 6d3557a9`. Je n'ai pas comparé ce commit à `HEAD`.
27. Autres documents : `editor-remote-control.md:72, 88` conformes ; `editor-inspector.md:47` conforme au code et en tension avec le commentaire d'`IsSuspended` (D7) ; `editor-history.md:25` conforme.

ADR et spec :
28. ADR-0018 : tenue pour la copie, `RestoreWorld`, la bascule de politique avant l'échange de monde (lignes 55-57), le fail-stop, les refus pendant la session. La règle de caméra n'est tenue qu'au premier monde chargé (D2).
29. ADR-0259 : tenue (veille au démarrage, réveil dans le `finally` puis restauration, `CloseWorlds`, `GetWorldsToClose`, `ReleaseWorlds`). Le cas L17 de son contexte reste ouvert (D1).
30. ADR-0293 : sans effet sur le Play, comme elle le dit (« Editor Play and Stop are unchanged »). Voir C1.
31. Spec OpenSpec : `ls openspec/specs` ne renvoie aucune spec du Play (seulement `screen-editor` parmi les noms qui contiennent « editor »).

## 5. Rattachements (P21)

- La copie shadow des assemblies de scripts (`CasaEngine.EditorServices/Scripting/EditorScriptAssemblyService.cs`) et le rechargement (`EditorScriptReloadCoordinator`) sont appelés par le Play (`GameEditor.cs:1413-1423`), mais ils servent aussi au menu « File > Build Scripts » (`GameEditor.cs:633`). Ils appartiennent au système des scripts, déjà revu dans `retrodoc-review-scripting-and-coroutines.md` (D2, D3, D4) : je ne les ai pas relus.
- `GameManager.RestoreWorld` vit dans le runtime (`CasaEngine/Framework/Application/GameManager.cs:759`) alors que sa doc dit qu'il sert à l'éditeur après une session de jeu (lignes 753-757). C'est un ajout voulu par ADR-0018 (« new additive API ») : rien à déplacer, je le signale seulement.

## 6. Limites de lecture

- `GameEditor.cs` (plus de 11 900 lignes) : seules les plages citées ont été lues. La capture du clavier par le shell (`IsEditorShellCapturingKeyboard`) et le comportement du lanceur de projet pendant le Play n'ont pas été lus (D10).
- `EntityDetailsPanel` et l'Inspector n'ont pas été lus pour la sélection périmée après le Stop (D5).
- `World.Sleep`, `World.Wake` et `Entity.ShouldBeActive` n'ont pas été relus : je m'appuie sur les notes d'implémentation d'ADR-0259 et sur les noms des tests. ADR-0258 n'a pas été lue.
- Le bus de messages du monde (messages différés d'un monde endormi) n'a pas été lu.
- `EditorScriptAssemblyService`, `EditorScriptBuildService` et `EditorScriptReloadCoordinator` n'ont pas été relus (section 5).
- Les tests ne sont lus que par leurs noms. Rien n'a été buildé, lancé ni testé (contrat de lecture seule).
- Les appelants ont été cherchés avec `rg` (textuel) ; ni CodeGraph ni Serena n'ont été utilisés. L'absence d'un appelant n'est donc établie que par recherche textuelle.

## 7. Décompte

- D : 11 (bloquants 0, majeurs 2, mineurs 5, questions 4).
- P : 0.
- H : 0.
- X : 1.
- C : 1.
- Défaut ajouté le 2026-12-23, partie 8 (D12) : 1 (1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.56), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `0d0ff91b6`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D12 — Le commentaire d'`EditorWorldSleepService` dit le sommeil du monde interne au moteur, alors qu'il est public
- Gravité : mineur (commentaire obsolète, sans effet à l'exécution ; il trompe le lecteur sur la frontière runtime/éditeur)
- Fichier : `CasaEngine.EditorServices/PlayMode/EditorWorldSleepService.cs:7-9`
- Symbole : `EditorWorldSleepService` (résumé de classe)
- Preuve : « The engine keeps the sleeping state of a world and the clearing sequence internal; this service sees them (`InternalsVisibleTo`) and gives the editor, which does not, a public way to use them » ; or `CasaEngine/Framework/Scene/World/World.cs:243` `public void Sleep()`, `:261` `public void Wake()`, `:305` `public void Clear()` ; `docs/decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md:19` « D2. Sleeping is public ».
- Faits : depuis ADR-0293, `Sleep`, `Wake`, `IsAsleep` et `Clear` sont publics, donc `CasaEngine.Editor` les voit sans passer par le service. Le résumé de classe décrit l'état antérieur à ADR-0293.
- Hypothèses : aucune.
