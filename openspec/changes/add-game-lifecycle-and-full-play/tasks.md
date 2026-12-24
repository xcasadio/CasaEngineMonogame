# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- **Builds** : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. « Builds » veut dire les deux, sans erreur.
- **Tests** : ciblés, par `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. La suite complète n'est lancée qu'en 9.1.
- **Éditeur et launcher** : une seule instance lancée à la fois sur la machine, arrêtée par son PID.
- Les noms viennent de `design.md`, « Contrat public ».

## Lots et dépendances

| Lot | Contenu | Dépend de | Fichiers réservés |
| --- | --- | --- | --- |
| 1 | Cycle de vie, runtime | 1.3 : 2.1, 3.1 ; 1.4 : 4.1 | `CasaEngineGame.cs`, `GameManager.cs`, `EngineRuntimeContext.cs`, `GameplayExecutionPolicy.cs`, nouveaux types |
| 2 | Écrans et interface | rien | `GameScreenManager.cs`, `ViewRenderHost.cs`, `UIRoot.cs` |
| 3 | Contrôleurs de joueur | rien | `World.cs` |
| 4 | Clé de projet | rien | `ProjectSettings.cs`, `ProjectSettingsHelper.cs` |
| 5 | Éditeur | 5.1 : 1.5, 2.2, E2 4.4, E3 E.3 ; 5.2 : 6.1 ; 5.6 : E3 F.2 | `WorldViewportPanel.cs`, `GameEditor.cs`, `EditorPlaySessionController.cs`, commandes distantes |
| 6 | Options de Play | 1.1 | `CasaEngine.EditorServices/PlayMode/` (options, service, interface) |
| 7 | Sample | 7.1 : 1.5 ; 7.2 : 5.5, 5.6 | `Projects/*GameInstanceSample/`, `CasaEngine.MonoGame.sln` |
| 8 | ADR et documentation | 8.1 rien ; 8.2 : 1.5, 7.1 ; 8.3 : 7.2 | `docs/` |
| 9 | Validation finale | tout | aucun |

```text
1.1 ─► 1.2 ─► 1.3 ─► 1.4 ─► 1.5 ─► 5.1 ─► 5.2 ─► 5.3 ─► 5.4 ─► 5.5 ─► 7.2 ─► 8.3 ─► 9.1
2.1, 3.1 ───► 1.3
4.1 ────────► 1.4
2.2 ────────► 5.1
E2 4.1 à 4.4, E3 E.1 à E.3 ─► 5.1
E3 F.2 ─► 5.6
4.1 ─► E2 1.2      1.5 ─► E2 1.7
1.1 ─► 6.1 ─► 5.2
5.3 ─► 5.6 ─► 7.2        en même temps que 5.4 et 5.5
1.5 ─► 7.1 ─► 7.2        en même temps que le lot 5
8.1, 7.1 ─► 8.2 ─► 8.3   en même temps que le lot 5
```

**Première tâche : 1.1.** Peuvent partir en même temps, chacune dans son worktree : 1.1, 2.1, 2.2, 3.1, 4.1 et 8.1.

### Fichiers partagés avec d'autres changements

E1 est `add-spline-asset`, E2 `add-project-plugins`, E3 `add-viewport-component-handles`. L'ordre est arbitré, et chaque étape part d'une branche qui contient la précédente :

| Fichier | Ordre |
| --- | --- |
| `ProjectSettings.cs`, `ProjectSettingsHelper.cs` | 4.1, puis E2 1.2 |
| `CasaEngineGame.cs` | 1.1, 1.4, 1.5, puis E2 1.7 |
| `GameEditor.cs`, `WorldViewportPanel.cs` | E2 4.1 à 4.4 et E3 E.1 à E.3, puis 5.1 à 5.5 |
| `GameEditor.Remote.cs` | E3 F.2, puis 5.6 |

Les tâches 1.1 à 1.5 et 4.1 n'attendent donc aucun autre changement, et E2 les attend : les mener en premier. Le lot 5 attend E2 4.4 et E3 E.3. Sur ces deux fichiers, aucune tâche d'E2 n'attend ce changement.

- `CasaEngine.MonoGame.sln` : 7.1 et E2 5.1, jamais en même temps.
- `docs/decisions/README.md`, `docs/engine/README.md`, `docs/documentation-coverage.md` : ajouts de lignes, conflits simples à l'intégration.

## 1. Cycle de vie, runtime

- [x] ✅ 1.1 Ajouter `GameInstance`, `GameInstanceContext`, `GameStartMode`, `IGameHost` et `EngineRuntimeContext.GameInstanceFactory` (copiée par `Clone`). Ajouter sur `CasaEngineGame` les propriétés `GameInstance` et `Host`, encore nulles.
  - Dépend de : rien.
  - Fichiers : quatre nouveaux dans `CasaEngine/Framework/Application/`, `EngineRuntimeContext.cs`, `CasaEngineGame.cs`.
  - Validation : builds ; `CasaEngine.Tests/Application/GameInstanceContextTests.cs` (arguments jamais nuls, copie par `Clone`).
  - Commit : `feat(application): add the game instance contract`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `GameInstanceContextTests` : 4 tests réussis. `GameInstance` et `Host` sont rangés dans le `GameManager` (membres internes), que `CasaEngineGame` relit : les tests du `GameManager` n'ont pas besoin d'un jeu.

- [x] ✅ 1.2 Ajouter `GameplayExecutionPolicy.HostsGameUI` et `GameplayExecutionPolicies.EditorFullGame` (design, décision 5).
  - Dépend de : rien. Se fait dans le worktree du lot 1.
  - Fichiers : `GameplayExecutionPolicy.cs`.
  - Validation : builds ; `CasaEngine.Tests/Application/GameplayExecutionPolicyTests.cs` : `EditorFullGame` ne diffère de `EditorSimulation` que par les deux propriétés, et les quatre politiques existantes ont `HostsGameUI` faux.
  - Commit : `feat(application): add the full game execution policy`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `GameplayExecutionPolicyTests` et `WorldExecutionPolicyOverrideTests` : 15 tests réussis.

- [x] ✅ 1.3 Dans `GameManager` :
  - `GameViews` et `CreateGameView`, suivis par l'assignation des joueurs et par les transitions d'écran ;
  - `IGameHost.BindWorld` au chargement et à la reprise ; reprise de caméra active pour les vues du jeu ;
  - appels `OnWorldLoaded` et `OnWorldResumed` ;
  - `EndLoadContent` respecte un monde déjà demandé ;
  - détachement du monde courant sans vidage et `WorldSourceOverride`, internes ;
  - premier écran, écrans et vidéos des cutscenes selon `HostsGameUI` ; premier écran réarmable.
  - Dépend de : 1.1, 1.2, 2.1, 3.1.
  - Fichiers : `GameManager.cs`.
  - Validation : builds ; nouveaux `GameManagerGameInstanceTests.cs` et `GameViewsTests.cs` (deux mondes, reprise, vue prête à l'appel, vue d'aperçu exclue, vue créée puis retirée, monde demandé avant `EndLoadContent`, monde détaché non vidé) ; `GameManagerWorldLoadTests`, `GameManagerResumeWorldTests`, `ViewCameraRebindingTests`, `FirstScreenTests` toujours verts.
  - Commit : `feat(application): bind the game views and notify the game instance on every world`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; 131 tests ciblés réussis : `GameManager*`, `GameViewsTests`, `ViewCameraRebindingTests`, `FirstScreenTests`, contrôleurs, cutscenes, fermeture et session de Play. Les tests passent par `HeadlessGameRig`, un jeu sans périphérique ni fenêtre qui charge de vrais mondes. Sous un hôte, le premier écran et ceux des cutscenes visent la vue de l'hôte, pas la vue active, qui peut être un aperçu.

- [x] ✅ 1.4 Dans `CasaEngineGame` : création de l'objet (fabrique, puis `GameInstanceClass`), `OnStart` avant `EndLoadContent`, `OnUpdate` en fin de mise à jour, `OnShutdown` dans `UnloadContent`. `OnShutdown` est appelé une seule fois, aussi après un `OnStart` en échec.
  - Dépend de : 1.3, 4.1.
  - Fichiers : `CasaEngineGame.cs`, `GameManager.cs` (temps de la dernière image).
  - Validation : builds ; `GameInstanceLifecycleTests.cs` (ordre complet des appels, arguments, classe introuvable, échec au démarrage, échelle de temps nulle, aucune allocation par image) ; lancement de `Projects/WalkMeshSample` par le launcher, sans changement.
  - Commit : `feat(application): run the game instance from start to shutdown`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; `GameInstanceLifecycleTests` et les tests filtrés de 1.3 : 142 réussis, 0 échec. L'ajout d'un objet n'augmente pas les octets alloués par mise à jour. `WalkMeshSample` par le lanceur : l'image s'affiche, la fermeture de la fenêtre rend le code 0, aucune erreur dans `log.txt`. Avec un hôte ou l'aperçu de l'éditeur (vues gérées à l'extérieur), `LoadContent` ne crée pas l'objet : `StartGameInstance` et `ShutdownGameInstance`, internes, servent à la session.

- [x] ✅ 1.5 Ajouter `RequestExit`, `HostWindow`, `IsGameActive`, `GameScreenBounds`, l'affichage simulé avec un hôte, la recréation interne de l'interface d'une vue, et la fin de session interne (design, décision 7, étapes 2 à 5). L'action `quit` et `ScriptTitleScreenWorld` passent à `RequestExit`.
  - Dépend de : 1.4.
  - Fichiers : `CasaEngineGame.cs`, `GameManager.cs`, `Projects/CasaEngine.RPGDemo/Scripts/ScriptTitleScreenWorld.cs`.
  - Validation : builds ; `GameSessionEndTests.cs` (chaque service remis à zéro, une étape en échec n'arrête pas les autres, volumes rendus) et `HostedDisplaySettingsTests.cs` (projet inchangé, lecture de la valeur demandée, fichier du joueur) ; RPGDemo par le launcher : le bouton Quitter ferme la fenêtre.
  - Commit : `feat(application): add exit requests, hosted display settings and session cleanup`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; `GameSessionEndTests`, `HostedDisplaySettingsTests` et les tests voisins (affichage, écrans, couches cellulaires, filtre de 1.3 et 1.4) : 551 réussis, 0 échec. RPGDemo : lancé par une copie du `Main` du lanceur, hors du dépôt, qui remplace seulement la source de souris et de clavier ; un clic scripté sur `Exit` ferme la fenêtre, code 0. Le bouton n'a pas été cliqué avec une vraie souris. Précisions techniques : la session commence par `BeginGameSession(host)`, qui relève les volumes et la souris et lit `UIInputMapping` ; le code est dans `GameSession.cs` ; `CellularLayerComponent.RandomSource`, que le jeu remplace, est aussi remis à zéro. La coupure du son d'un bus n'est pas rendue : `ApplySnapshot` n'y touche pas.

## 2. Écrans et interface

- [x] ✅ 2.1 Dans `GameScreenManager` : `UnregisterFactory`, `Reset`, et une source de vues par défaut fournie par le `GameManager`. Sans source, toutes les vues, comme aujourd'hui.
  - Dépend de : rien.
  - Fichiers : `CasaEngine/Framework/UI/GameScreenManager.cs`.
  - Validation : builds ; `CasaEngine.Tests/UI/GameScreenManagerTests.cs` (même état rouvert après `Reset`, fabrique retirée, vues par défaut respectées).
  - Commit : `feat(ui): reset the game screen manager and choose its default views`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `GameScreenManagerTests` et `FirstScreenTests` : 21 tests réussis. `Reset` ne ferme pas les écrans ouverts : ils partent avec l'interface de leur vue.

- [x] ✅ 2.2 Désabonner `ViewRenderHost` du jeu quand son `UIRoot` est libéré.
  - Dépend de : rien.
  - Fichiers : `ViewRenderHost.cs`, `UIRoot.cs`.
  - Validation : builds ; test dans `CasaEngine.Tests/UI/` : après libération, les événements du jeu n'ont plus d'abonné. Test GPU en série si `UIRoot` a besoin d'un périphérique.
  - Commit : `fix(ui): release the game events of a disposed view interface`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `ViewRenderHostTests` et `UIRootRunFrameLayoutTests` : 4 tests réussis. L'appel de `UIRoot.Dispose` à `ViewRenderHost.Dispose` est lu dans le code, sans test propre : un `UIRoot` a besoin d'un `CasaEngineGame` avec son périphérique.

## 3. Contrôleurs de joueur

- [x] ✅ 3.1 Ajouter `World.AddPlayerController`, `RemovePlayerController` et `ClearPlayerControllers`. `CreateLocalPlayerController` passe par l'ajout public. L'ajout branche l'entrée et refuse un contrôleur nul ou déjà présent. Si le monde est le monde courant, les vues des joueurs sont assignées de nouveau.
  - Dépend de : rien.
  - Fichiers : `CasaEngine/Framework/Scene/World/World.cs`.
  - Validation : builds ; `CasaEngine.Tests/Gameplay/WorldPlayerControllerTests.cs` (ajout avant et après chargement, retrait avec abandon du pion, doublon) ; tests de possession existants verts.
  - Commit : `feat(gameplay): let game code add and remove player controllers`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `CasaEngine.Tests.Gameplay` : 38 tests réussis, dont les 7 nouveaux et ceux de possession. Un contrôleur retiré perd aussi son entrée et sa vue. Les contrôleurs du pion par défaut sont créés même si le jeu en a ajouté avant le chargement.

## 4. Clé de projet

- [x] ✅ 4.1 Ajouter `GameInstanceClass` à `ProjectSettings`, à la lecture (absente = vide, jamais la valeur du projet précédent) et à l'écriture (seulement si non vide).
  - Dépend de : rien.
  - Fichiers : `ProjectSettings.cs`, `ProjectSettingsHelper.cs`.
  - Validation : builds ; `CasaEngine.Tests/Configuration/ProjectSettingsGameInstanceTests.cs` (aller-retour, clé absente, projet suivant sans la clé).
  - Commit : `feat(project): add the game instance class setting`
  > Validation (2026-12-23) : les deux solutions se construisent sans erreur ; `ProjectSettings*` : 69 tests réussis, dont les 4 nouveaux.

## 5. Éditeur

- [x] ✅ 5.1 Écrire l'hôte de Play et la liaison de la vue : `EditorGameHost` (`IGameHost`), et dans `WorldViewportPanel` les étapes de la décision 4, la fin de la caméra remise à chaque image, et le retour complet de la vue à Stop. Vérifier d'abord qu'aucun code de l'éditeur ne garde l'ancienne interface de la vue.
  - Dépend de : 1.5, 2.2, E2 4.4, E3 E.3.
  - Fichiers : nouveaux `CasaEngine.Editor/PlayMode/EditorGameHost.cs` et `CasaEngine.EditorServices/PlayMode/EditorGameSessionService.cs` (accès aux membres internes du moteur), `WorldViewportPanel.cs`.
  - Validation : builds ; `CasaEngine.Tests/Editor/EditorGameHostTests.cs` (habillage par mode, rectangle, demande d'arrêt notée et non exécutée). L'hôte n'est branché qu'en 5.3 : d'ici là, Play garde son comportement.
  - Commit : `feat(editor): bind the play view to every world`
  > Validation (2026-12-23) : les deux solutions compilent (0 erreur) ; 482 tests ciblés passent (`EditorGameHost`, session, vues, viewport, garde des fenêtres d’allocation). Aucun code de l’éditeur ne garde l’interface de la vue (`UIView` n’est lu nulle part dans `CasaEngine.Editor` ni `CasaEngine.EditorServices`). La vue reprend aussi à chaque monde ses autres réglages (résolution, environnement, effacement, cadence). Pendant Play, les caméras du monde suivent la taille du viewport, et le bouton 2D ne change plus la caméra du jeu. L’éditeur n’a pas été lancé : l’hôte n’est branché qu’en 5.3.

- [x] ✅ 5.2 Réécrire `EditorPlaySessionController` pour les deux modes : copie unique, monde édité détaché, hôte installé, `GameInstance` démarrée, premier monde choisi, arrêt par étapes, retour complet après un démarrage en échec, pause qui rend l'échelle de temps du jeu. Les membres internes du moteur passent par `EditorGameSessionService`. Sans hôte, la session reste celle d'aujourd'hui jusqu'à 5.3.
  - Dépend de : 5.1, 6.1.
  - Fichiers : `EditorPlaySessionController.cs`, `CasaEngine.EditorServices/PlayMode/EditorGameSessionService.cs`, `EditorWorldPlaySnapshot.cs`.
  - Validation : builds ; `EditorPlaySessionControllerTests` étendu (monde par nom vidé à Stop, monde édité jamais vidé, monde introuvable puis Stop, monde demandé dans `OnStart` en `Open world`, deux sessions de suite, `OnStart` en échec, étape en échec).
  - Commit : `feat(editor): play the open world or the full game and clean up on stop`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; sessions hébergées, contrôleur, copie du monde, fin de session et résolution virtuelle : 197 tests réussis, 0 échec. Un départ qui échoue après la copie est écrit en erreur, la session est rendue et `StartSession` renvoie faux ; un monde qui ne peut pas être copié lève encore son exception, avant tout changement. Éditeur non lancé : il utilise encore l'ancien chemin jusqu'à 5.3.

- [x] ✅ 5.3 Brancher la session dans `GameEditor` : hôte, options, arrêt demandé par le jeu exécuté après `UpdateHost`, `F5` sans effet pendant une session, fermeture de l'éditeur pendant Play. `StartPlayMode` suit l'ordre de la décision 6.
  - Dépend de : 5.2.
  - Fichiers : `GameEditor.cs`.
  - Validation : builds ; tests de `GameEditor` et des mondes à fermer verts ; test de l'ordre de `StartPlayMode`, compilation en échec comprise ; dans l'éditeur, sur une copie de `Projects/RPGDemo` : Play, changement de monde, Stop, Play de nouveau, Quitter depuis le menu, fermeture pendant Play. Captures et logs joints à la tâche.
  - Commit : `feat(editor): wire the two play modes into the editor`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; 164 tests ciblés réussis (sessions, contrôleur, mondes à fermer, ordre geste, scripts, copie, départ, y compris une compilation en échec, viewport). Passage dans l'éditeur sur une copie de `RPGDemo` : à faire avec ceux de 5.4 à 5.6, regroupés pour ne pas garder le verrou de la machine.
  > Validation (2026-12-24) : joué par un agent dans le vrai éditeur, souris et clavier scriptés envoyés à la fenêtre, captures regardées ; ce n'est pas une validation de l'auteur. Copie de `RPGDemo`, jeu complet : titre, Entrée, `DefaultWorld`, `Maj+F5`, seconde partie, bouton Exit (« the game asked to exit », monde édité rendu), fermeture de l'éditeur pendant une partie (code 0). Lanceur de projet ouvert, `F5`, puis autre projet, avec deux copies dont le monde a le même nom relatif (`DefaultWorld.world`) : la session s'arrête d'abord, le projet B montre son propre monde, et après deux enregistrements dans B les SHA-1 des deux fichiers sont inchangés (A 8cd10ff7714c, B 1a94ddeca863). Sans monde ouvert : monde ouvert refusé, jeu complet joué avec `--world BlueWorld`, arrêt sans monde. Réglages du joueur inchangés. Preuves dans `CasaEngine/artifacts/play-scenarios/` (ignoré par git, dans ce worktree) : `sc3/`, `sc7/` et `logs/sc3.log`, `logs/sc7.log` (RPGDemo), `sc2/` et `logs/sc5.log` (lanceur et autre projet, avec les SHA-1), `sc7b/` (sans monde ouvert).

- [x] ✅ 5.4 Ajouter à la barre du viewport le sélecteur de mode et le champ d'arguments, lus et écrits par `EditorPlayOptionsStore`.
  - Dépend de : 5.3.
  - Fichiers : `WorldViewportPanel.cs`, `GameEditor.cs`.
  - Validation : builds ; dans l'éditeur : choix gardé après redémarrage, propre à chaque projet, `F5` suit le choix. Clic réel : 🧪 si l'automation ne peut pas le faire.
  - Commit : `feat(editor): choose the play mode and arguments from the viewport toolbar`
  > Validation (2026-12-23) : la solution de l'éditeur se compile avec 0 erreur ; 158 tests ciblés réussis. Écart au texte de `design.md`, décision 11 : la liste et le champ sont directement dans la barre du viewport, pas dans un menu, car un menu contextuel de MGUI ne porte pas de champ de saisie ; même écriture que dans `ContentBrowserPanel`. Une session demandée par `play.start` ou par la fumée n'utilise pas ce choix. Passage dans l'éditeur (choix gardé, propre au projet, `F5`) : avec ceux de 5.3 à 5.6.
  > Validation (2026-12-24) : joué par un agent dans le vrai éditeur, souris et clavier scriptés envoyés à la fenêtre, captures regardées ; ce n'est pas une validation de l'auteur. Liste et case Arguments utilisées à la souris ; `F5` depuis la case joue avec le texte tapé ; choix retrouvé après redémarrage et suivi par `F5` ; un autre projet garde le choix par défaut. Preuves dans `CasaEngine/artifacts/play-scenarios/` (ignoré par git, dans ce worktree) : captures `sc1/` et `sc1b/` ; le journal de ce premier passage n'a pas été gardé.

- [x] ✅ 5.5 Ajouter `--play-smoke-mode` et les contrôles du mode complet : objet de jeu démarré, premier monde, monde de la vue, monde vidé, monde édité réveillé. Ajouter un scénario au script de fumée.
  - Dépend de : 5.4.
  - Fichiers : `EditorAutomationOptions.cs`, `GameEditor.cs`, `Tools/automation-smokes.sh`.
  - Validation : builds ; `EditorAutomationOptionsTests` ; `--play-smoke` sur une copie de `SampleProject` : mêmes lignes `PASS` qu'avant.
  - Commit : `test(editor): smoke test the full game play mode`
  > Validation (2026-12-23) : le projet de tests et l'éditeur se compilent avec 0 erreur ; `EditorAutomationOptionsTests` et sessions : 149 tests réussis. `--play-smoke-mode` demande aussi la fumée ; un mot inconnu donne un `FAIL` sans jouer. Scénario `s9` ajouté au script. Fumées dans l'éditeur : avec les passages de 5.3 à 5.6.
  > Validation (2026-12-24) : passée par un agent. `Tools/automation-smokes.sh` sur la branche et sur le commit de départ 220510faa (clone séparé), une fumée à la fois sous le verrou, éditeur lancé par `dotnet CasaEngine.Editor.dll` : S1 à S9 finissent avec le code 0 ; codes, lignes `[Automation]` et `[PlaySmoke]` et empreintes des fichiers de S1 à S8 identiques ; S8 et S9 (`--play-smoke-mode full-game`) avec toutes leurs lignes PASS. Le projet `SampleProject` n'a pas d'objet de jeu : S9 vérifie son absence, et le démarrage d'un objet de jeu dans l'éditeur est couvert par la partie jouée de 7.2. Preuves dans `CasaEngine/artifacts/play-scenarios/` (ignoré par git, dans ce worktree) : `smokes-branch/` et `smokes-220510faa/`.

- [x] ✅ 5.6 Étendre `play.start` (`mode`, `arguments`) et `play.status` (mode, monde courant).
  - Dépend de : 5.3, E3 F.2. Peut se faire en même temps que 5.4 et 5.5.
  - Fichiers : `EditorRemoteViewCommands.cs`, `GameEditor.Remote.cs`, interface `IEditorRemoteHost`, `CasaEngine.Tests/Editor/Remote/RemoteTestHost.cs`.
  - Validation : builds ; `EditorRemoteViewCommandsTests` (sans paramètre, chaque mode, mode inconnu refusé) ; un aller-retour réel par `casa-editor`.
  - Commit : `feat(editor): start either play mode by remote control`
  > Validation (2026-12-23) : après fusion de `chantier/add-viewport-component-handles` (b7a0111cb), compilation avec 0 erreur et 856 tests ciblés réussis (commandes distantes, sessions, poignées). Pendant une session, `play.start` ne change rien et renvoie son état, comme avant. Aller-retour réel par `casa-editor` : avec les passages de 5.3 à 5.5.
  > Relecture du lot 5 (2026-12-24) : sept défauts signalés, tous confirmés, reproduits par un test avant correction (14 cas en échec), puis corrigés : la session s'arrête avant d'ouvrir ou de créer un projet, et l'action est refusée si elle ne s'arrête pas ; les mondes que le jeu a remplacés sans les vider sont vidés à la fin de la session, après l'arrêt de l'objet de jeu ; les surcouches enregistrées par le jeu quittent la vue à chaque monde et à l'arrêt, celles de l'éditeur restent ; la vibration et la musique s'arrêtent avec la session ; la reprise garde une échelle de temps écrite par le jeu pendant la pause ; le jeu complet démarre sans monde ouvert, et l'arrêt rend « aucun monde » ; `F5` et `Maj+F5` sont lus depuis la case Arguments. Après : les deux solutions se compilent avec 0 erreur ; 808 puis 1167 tests ciblés réussis.
  > Défaut trouvé en jouant dans l'éditeur (2026-12-24), présent avant ce changement : pendant une partie, Tab, les flèches et Entrée pilotaient aussi l'interface de l'éditeur. Dans le sample, Tab donnait le clavier à une case de texte et `Maj+F5` ne répondait plus ; dans `RPGDemo`, Entrée appuyait sur le bouton Play et arrêtait la partie. La navigation de l'éditeur est suspendue tant que la vue du jeu a le clavier. Test en échec avant la correction, 49 tests ciblés réussis après.
  > Validation (2026-12-24) : aller-retour réel par `casa-editor` (lancé par `dotnet casa-editor.dll`) : `play.start` sans paramètre, dans chaque mode et avec arguments, `play.status` (mode et monde, après un changement de monde aussi), `play.stop`, refus avec sa raison sans premier monde.

## 6. Options de Play

- [x] ✅ 6.1 Ajouter `EditorPlayOptions`, `EditorPlayOptionsStore` (fichier, découpage des arguments), la surcharge `TryStartPlay(EditorPlayOptions)` et `StartSession(EditorPlayOptions)`, dont l'implémentation par défaut appelle `StartSession()`.
  - Dépend de : 1.1.
  - Fichiers : deux nouveaux dans `CasaEngine.EditorServices/PlayMode/`, `EditorPlayModeService.cs`, `IEditorPlaySessionController.cs`.
  - Validation : builds ; `EditorPlayOptionsStoreTests.cs` (aller-retour, fichier absent, illisible, guillemets) et `EditorPlayModeServiceTests` étendu.
  - Commit : `feat(editor): add the play options and their project file`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; tests `EditorPlay*` : 43 réussis, 0 échec. `TryStartPlay()` appelle la surcharge avec les options par défaut. Le découpage n'a pas d'échappement : un argument ne peut pas contenir de guillemet double. Aucun fichier de l'éditeur n'appelle encore ces types : c'est la tâche 5.2.

## 7. Sample

- [x] ✅ 7.1 Créer `Projects/GameInstanceSample` et `Projects/CasaEngine.GameInstanceSample`, sur le modèle de `WalkMeshSample` : deux mondes avec chacun sa caméra ; une `GameInstance` avec un compteur gardé d'un monde à l'autre ; un menu fait en code (Jouer, Options, Quitter) ; un contrôleur ajouté par le jeu ; un pipeline de fond posé sur `GameViews` ; un argument `--world <nom>`.
  - Dépend de : 1.5.
  - Fichiers : les deux dossiers, `CasaEngine.MonoGame.sln`, `CasaEngine.Tests/Application/GameInstanceSampleDataTests.cs`.
  - Validation : builds ; test des données ; launcher : menu, passage d'un monde à l'autre, compteur gardé, argument, Quitter. Log et captures joints.
  - Commit : `feat(samples): add a game instance sample`
  > Validation (2026-12-23) : les deux solutions se compilent avec 0 erreur ; `GameInstanceSampleDataTests` et tests voisins : 58 réussis, 0 échec. Lanceur réel : le menu s'affiche, `--world BlueWorld` ouvre ce monde, code 0 à la fermeture. Copie du `Main` du lanceur avec souris et clavier scriptés : Jouer, déplacement, passage rouge, bleu, rouge avec un compteur à 1, 2, 3, menu, Options avec fenêtre en 1280 x 720, et Quitter qui ferme la fenêtre, code 0 ; un nom inconnu écrit une erreur et charge le premier monde. Pas essayé : souris et clavier physiques, saisie du nom (tâche 7.2). Captures et logs hors du dépôt, dans `%TEMP%/egl/run-g*`. Constat : un écran écrit en code (`XamlUIScreenBase`) garde le focus du clavier quand la pile le retire, et `PlayerInput` ne lit alors plus rien ; `DataDrivenScreen` évite cela en fermant sa fenêtre. Le sample fait de même (`MenuScreenBase`) ; le moteur n'est pas changé, c'est hors de ce plan. Fichiers en plus : `.gitignore` et `CasaEngine.Tests.csproj` (référence au sample).

- [x] ✅ 7.2 Jouer le sample dans l'éditeur, dans les deux modes, deux fois de suite, avec un monde modifié et non enregistré. Vérifier souris et clavier dans le menu, options d'affichage, saisie de texte, pause, Quitter et retour de la vue. Ajouter un test qui joue deux sessions de suite. Écrire le `README.md` du sample.
  - Dépend de : 5.5, 5.6, 7.1.
  - Fichiers : `Projects/GameInstanceSample/README.md`, `CasaEngine.Tests/Editor/GameInstanceSamplePlayTests.cs`. Un défaut trouvé est corrigé dans son propre commit.
  - Validation : test vert ; résultat de chaque point écrit sous la tâche, avec captures ; même parcours qu'avec le launcher.
  - Commit : `docs(samples): describe and check the game instance sample in play`
  > Validation (2026-12-24) : `GameInstanceSamplePlayTests` vert. joué par un agent dans le vrai éditeur, souris et clavier scriptés envoyés à la fenêtre, captures regardées ; ce n'est pas une validation de l'auteur. Jeu complet deux fois de suite avec `RedWorld` modifié et non enregistré : la boîte déplacée est jouée, aussi au retour dans ce monde ; monde ouvert deux fois de suite. Menu à la souris et au clavier (Tab, Entrée, Échap), taille 1280 x 720 demandée sans effet sur la fenêtre, nom tapé et gardé d'un monde à l'autre, remis à `Player` à la session suivante, pause (la boîte ne bouge plus), Quitter, vue de l'éditeur rendue. Défaut trouvé et corrigé : navigation de l'éditeur pendant la partie (ec1996176). Non essayés : vraie souris, vrai clavier, manette. Preuves dans `CasaEngine/artifacts/play-scenarios/` (ignoré par git, dans ce worktree) : captures `sc1/`, `sc4/`, `sc6/` et journaux `logs/sc4.log`, `logs/sc6.log` ; le journal du passage `sc1` n'a pas été gardé.

- [x] ✅ 7.4 Corriger les remarques de la revue indépendante de la partie moteur (2026-12-23).
  - `3fdac2fb2` : les écrans des vues du jeu se ferment après le vidage du monde et avant `OnShutdown`, l'hôte encore présent. La vue principale reste sans interface : l'hôte du lot 5 doit lui en redonner une.
  - `1e8082297` : l'état des écrans est oublié quand un monde remplace les vues ; les fabriques restent.
  - `5041114d0` : un monde demandé dans `OnWorldLoaded` ou `OnWorldResumed` est chargé avant toute annonce.
  - `cedda27da` : sans hôte, une erreur du chargement ou d'une mise à jour vide le monde, appelle `OnShutdown` une fois, puis remonte. Avec un hôte, la fin de session s'en charge : le lot 5 doit arrêter la session dans ce cas.
  - `e2bdff7cd` : temps et numéro d'image repartent de zéro à chaque session ; tests du mapping, du curseur et des vues créées à la reprise d'un monde.
  - `6bb6df115` : `SkyBackgroundViewPipeline` est `IDisposable`.
  > Validation (2026-12-23) : chaque défaut reproduit par un test avant correction ; après, les deux solutions se compilent avec 0 erreur et 4608 tests ciblés réussissent (garde d'allocation comprise). Les commits ont été séparés ensuite : contenu final identique à celui testé, commits intermédiaires non compilés un par un. Parcours scripté du sample rejoué, code 0. Suite complète et éditeur : non lancés.

- [x] ✅ 7.3 Rendre le clavier quand un écran quitte `ScreenStack`. Origine : trouvé pendant 7.1 (le menu du sample, fait en code, gardait le focus après Jouer, et `PlayerInput` ne lisait plus aucune touche) ; correction demandée par le coordinateur, sans contournement côté jeu.
  - Dépend de : 7.1.
  - Fichiers : `CasaEngine/Framework/UI/ScreenStack.cs`, `DataDrivenScreen.cs` (commentaire), `CasaEngine.Tests/UI/ScreenStackFocusTests.cs`, `Projects/CasaEngine.GameInstanceSample/MenuScreenBase.cs`, `docs/engine/game-instance.md`.
  - Cause : `ScreenStack` retirait la fenêtre de `Desktop.Windows` sans prévenir MGUI, qui gardait le focus sur un élément disparu. La fermer par `TryCloseWindow` lèverait `WindowClosed`, auquel des écrans répondent par un nouveau `PopScreen` (`UIOverlayDemo`).
  - Correction : la fenêtre passe par la liste modale d'une fenêtre jamais affichée, seule voie publique qui la fait oublier de MGUI sans cet événement. Le focus revient à l'élément qui l'avait à l'ouverture de l'écran. MGUI n'est pas modifié ; une méthode publique `MGDesktop.RemoveWindow` serait plus directe.
  - Commit : `fix(ui): release the keyboard focus of a screen that leaves the stack`
  > Validation (2026-12-23) : `ScreenStackFocusTests` : 9 échecs sur 11 avant la correction, 11 réussis après ; tests UI, dialogue, game instance et garde d'allocation : 951 réussis, 0 échec. Contournement du sample retiré, parcours scripté rejoué (copie du `Main` du lanceur) : Jouer, déplacement, rouge, bleu, rouge, menu, Quitter, code 0. Souris et clavier physiques : non essayés.

## 8. ADR et documentation

- [x] ✅ 8.1 Écrire ADR-0399 et ADR-0400 avec le skill `adr`, et leurs lignes dans l'index.
  - Dépend de : rien, sinon l'approbation de ce changement.
  - Fichiers : `docs/decisions/0399-*.md`, `docs/decisions/0400-*.md`, `docs/decisions/README.md`.
  - Validation : `bash Tools/check-docs.sh --strict`.
  - Commit : `docs(adr): record the game instance and the two play modes`
  > Validation (2026-12-23) : 2026-12-23 : passage complet de `bash Tools/check-docs.sh --strict`, fait avec les documents de 8.2 : code de sortie 1, 15 `MISSING-DOC`, tous dans les plans de `add-project-plugins`, `add-spline-asset` et `add-viewport-component-handles`, qui citent des documents que ces changements n'ont pas encore écrits. Aucun écart dans les ADR ni dans l'index. Un premier passage avait été coupé après 30 minutes, sans résultat. Les deux ADR sont au statut Proposed.

- [x] ✅ 8.2 Écrire `docs/engine/game-instance.md` (cycle de vie, vues, contrôleurs, écrans, arrêt, règle des champs statiques, limites). Mettre à jour `application-and-game-loop.md` (engine et architecture), `gameplay-possession.md`, `cameras-and-views.md`, `launch-arguments.md`, `demos-and-samples.md`, l'index et la ligne S01 du suivi.
  - Dépend de : 1.5, 7.1, 8.1.
  - Fichiers : les documents cités, `docs/documentation-coverage.md`.
  - Validation : `bash Tools/check-docs.sh --strict` ; extraits identiques au code du sample ; agent `doc-verifier`.
  - Commit : `docs(engine): document the game instance`
  > Validation (2026-12-23) : 2026-12-23 : même passage complet de `bash Tools/check-docs.sh --strict` que 8.1 : 15 écarts, aucun dans les documents de cette tâche (fins de ligne de `game-instance.md` remises en CRLF pendant le passage, texte inchangé). Extraits C# comparés au code du sample par script : identiques, à l'indentation près. Reste à faire : l'agent `doc-verifier`, non lancé, car les règles d'exécution interdisent les sous-agents ; il revient à l'orchestrateur. Les documents disent que l'éditeur ne crée pas encore la game instance : à revoir en 8.3, après le lot 5.
  > Vérification des documents (2026-12-24) : faite sur 049deb7ca par une vérification indépendante que le coordinateur a lancée. Huit pages à corriger, et une remarque facultative ; chaque point relu dans le code avant d'écrire, puis corrigé. D5 de `play-in-editor.md` (sélection après Stop) essayé dans l'éditeur par un agent, avec des commandes distantes, dans les deux modes : sélection vide après le départ et après Stop (`CasaEngine/artifacts/play-scenarios/sc13/`). La même phrase périmée a été corrigée dans `docs/architecture/play-in-editor-guide.md` et le suivi. Règles de `check-docs` appliquées par la copie en Python : 0 écart. Aucun fichier de code modifié.

- [x] ✅ 8.3 Mettre à jour `docs/editor/play-in-editor.md` (deux modes, options, affichage simulé, arrêt ; D1, D2, D4 et « No first screen » retirés des limites), `docs/architecture/play-in-editor-guide.md`, `docs/editor/editor-remote-control.md`, deux captures et le suivi.
  - Dépend de : 7.2, 8.2.
  - Fichiers : les documents cités, `docs/images/editor/`, `docs/images/README.md`, `docs/documentation-coverage.md`.
  - Validation : `bash Tools/check-docs.sh --strict` ; agent `doc-verifier`.
  - Commit : `docs(editor): document the two play modes`
  > Validation (2026-12-24) : documents, deux captures et suivi écrits. `bash Tools/check-docs.sh --strict --only <pages de la tâche>` arrêté par sa limite de 25 minutes avant tout résultat (machine chargée). Contrôle fait à la place par un script Python sur les mêmes pages : liens relatifs, en-tête des pages et présence dans l'index, 0 écart. Le passage complet de `check-docs --strict`, lancé avant sur les mêmes documents, a fini ensuite : 10 écarts `MISSING-DOC`, tous dans les textes de `add-project-plugins` et `add-viewport-component-handles`, aucun dans les pages de cette tâche (`CasaEngine/artifacts/play-scenarios/logs/check-docs.log`). La vérification des documents est faite par le coordinateur ; contrôle complet à refaire sur l'état fusionné (9.1). Dans cette tâche aussi : la section Controls du README du sample (menu utilisable au clavier) et le chemin des preuves de 5.3, 5.4, 5.5 et 7.2.

## 9. Validation finale

- [x] ✅ 9.1 Builds des deux solutions, puis suite complète par `bash Tools/test-resources/run-test-groups.sh`, jamais dans deux worktrees en même temps. Fumées `Tools/automation-smokes.sh`, comparées à la branche de départ. Revue indépendante du code par un agent `general-purpose` (opus). Vérifier que RacingGame compile sans changement contre ce moteur.
  - Dépend de : toutes les tâches.
  - Fichiers : ce fichier.
  - Validation : résultats exacts écrits sous la tâche ; chaque remarque de la revue corrigée ou justifiée.
  - Commit : `chore(openspec): close add-game-lifecycle-and-full-play`
  > Validation (2026-12-24) : sur l'état fusionné avec 91a9b0785 (extensions, origin/main 031757dc8, MGUI 83f8ea3d), par un agent. Compilations de `CasaEngine.MonoGame.sln`, `CasaEngine.Editor.MonoGame.sln` et des tests : 0 erreur. Groupes ciblés sans carte graphique : 2529 (Editor), 3792 (EditorServices, Plugins, Scripting, Splines, Cutscenes) et 4398 (Application, Gameplay, Input, Scene, UI, Rendering) réussis, 0 échec. Fumées S1 à S8 identiques au commit de départ 220510faa (codes, lignes, empreintes), S9 identique au passage d'avant la fusion, aucun FAIL. `RacingGameCasaEngine` et `RacingGame.Gameplay` (f01137f, clone à part) compilent sans changement contre ce moteur : 0 erreur. Scénarios rejoués dans le vrai éditeur (souris et clavier scriptés, pas une validation de l'auteur) : Play avec une extension dans les deux modes, deux fois ; reconstruction puis Play ; Play refusé (code qui ne compile pas, monde qui ne s'ouvre pas) ; changement de projet pendant Play ; liste déroulante de l'éditeur ouverte et utilisée au clavier pendant Play. Trouvé et corrigé : premier monde ouvert sous sa garde avant Play, raison du refus dans le journal. Trouvé et noté (D13 de `play-in-editor.md`, comportement antérieur) : après un clic dans un panneau, le jeu lit aussi les touches. Preuves dans `CasaEngine/artifacts/play-scenarios/` (`sc8/` à `sc10/`, `smokes-merged/`, `logs/`). Suite complète, lancée par le coordinateur sur d127434dc : 16 738 réussis, 0 échec, 0 ignoré, tests graphiques compris ; revue indépendante sur le même commit : fusion sans risque, un défaut mineur. Règles de `check-docs` appliquées par une copie en Python : 1 écart, `docs/engine/camera-occluders.md` sans ligne Verification, hors de ce changement. Défaut mineur corrigé ensuite (8b3df5b71) : le monde vide montré à la place d'un monde qui ne s'ouvre pas ne laisse ni historique, ni sélection, ni objets quand le vrai monde s'ouvre, et reste tel quel quand un nouvel essai échoue. Ses 4 tests et les 2 de 87d6dd794 échouaient sans les corrections ; après : compilations avec 0 erreur, 2535 (Editor), 2181 (EditorServices, Plugins, Scripting), 1747 (Application, Gameplay, Input, Scene) et 76 tests graphiques réussis, scénario joué par un agent dans le vrai éditeur (`sc11/`). Ensuite fusionné avec origin/main bbc6a81a9, sans conflit : compilations avec 0 erreur, 2572 (Editor), 2982 (EditorServices, Plugins, Scripting, ScreenEditor, Controls, Particles, TileMap), 4420 (Application, Gameplay, Input, Scene, UI, Rendering) et 126 tests graphiques réussis, règles de `check-docs` sans écart, 62 commandes distantes comptées dans l'éditeur, les deux modes joués par un agent. La suite complète de cet état reste à passer avant tout envoi. Reste connu : après la réparation du fichier, le monde garde sa marque « modifié » si le monde vide avait été modifié.

