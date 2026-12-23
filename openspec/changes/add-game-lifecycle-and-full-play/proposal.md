# Proposal

## Why

Un jeu CasaEngine n'a pas d'objet qui vit du démarrage à l'arrêt, d'un monde à l'autre. Le launcher crée un `CasaEngineGame` nu (`CasaEngine.Launcher/Program.cs`), et une DLL de gameplay ne reçoit qu'un `Initialize` avant que le jeu existe. Un jeu qui a des menus, des options et une musique doit donc écrire son propre exécutable. C'est le cas de RacingGame, qui dérive `CasaEngineGame` (`RacingGameCasaEngine/Bootstrap/RacingGameCasaEngineGame.cs`, dépôt du jeu). Ce jeu ne tourne alors ni avec le launcher standard, ni avec Play.

Décisions de l'auteur du 2026-12-23 :

- « Play offers a choice: the open world, or the full game with its menus. »
- « The game must run with the standard launcher and the editor's Play. » L'exécutable du jeu reste pour le banc d'images, puis n'est plus qu'un outil de banc.

Le besoin est formulé ici de façon générique : rien de propre à RacingGame n'entre dans le moteur.

### Faits vérifiés dans le code

- **Plugin sans suite.** `AssemblyManager.Load` crée le premier `IPlugin`, l'initialise et ne le garde pas (`CasaEngine/Engine/Plugins/AssemblyManager.cs:29-52`). Il est chargé avant le catalogue d'assets (`ProjectSettingsHelper.cs:63-76`).
- **Contrôleurs fermés.** `World._playerControllers` est privé (`World.cs:50`), et seule `CreateLocalPlayerController`, interne, y ajoute (`:906-927`). `PlayerController.Input` a un `set` interne (`PlayerController.cs:33`). RacingGame passe par la réflexion (`RuntimeRaceWorldBinder.cs:18-20`).
- **Caméra de Play liée une seule fois.** `GameEditor.OnPlayWorldLoaded` se désabonne après le premier monde (`GameEditor.cs:1402-1410`). Ensuite la vue remet à chaque image la première caméra (`WorldViewportPanel.cs:633-646`). Défaut D2 de `docs/editor/play-in-editor.md`.
- **Nettoyage partiel.** Stop ne vide que le monde créé par la session (`EditorPlaySessionController.cs:65-106`). Un monde chargé ensuite par son nom n'est pas vidé. Défaut D1.
- **Écrans.** En Play, `FirstScreenName` et les écrans des cutscenes ne s'ouvrent pas (`GameManager.cs:332-344`, `:379-406`). Un écran fait en code passe par `GameScreenManager.TransitionTo`, qui le pousse dans toutes les vues, celles de l'éditeur comprises. Son état et ses fabriques ne sont jamais remis à zéro (`GameScreenManager.cs:24-27`, `:89-127`).
- **Options d'affichage.** En Play, `ApplyDisplaySettings` écrit d'abord dans les réglages du projet, puis rend `false` (`CasaEngineGame.cs:270-290`). `SaveDisplaySettings` enregistre la taille du viewport (`:230-237`, `:383-386`).
- **Quitter.** L'action `quit` appelle `Game.Exit` sur le jeu hébergé (`GameManager.cs:462-468`).

### Hypothèses, à vérifier par une tâche

- L'effet de `Game.Exit()`, de `IsMouseVisible`, de `Window` et de `IsActive` sur le jeu hébergé par l'éditeur : non vérifié. Les sources de MonoGame ne sont pas dans le dépôt. Le design évite de s'y fier.
- L'affichage d'un écran fait en code dans le viewport de Play : le code convertit bien la souris (`ViewRenderHost.cs:61-75`), mais rien n'a été lancé.

## What Changes

- **`GameInstance`** : un objet de jeu écrit par le projet. Il reçoit le démarrage, chaque monde chargé ou repris, la mise à jour et l'arrêt. Il porte les services du jeu et vit d'un monde à l'autre.
- **Clé de projet `GameInstanceClass`**, facultative. Un projet sans cette clé se comporte comme avant.
- **Contrôleurs de joueur** : `World.AddPlayerController`, `RemovePlayerController` et `ClearPlayerControllers`, publics.
- **Vues du jeu** : `GameManager.GameViews` donne les vues à habiller (pipeline, couleur de fond), prêtes à chaque monde. `GameManager.CreateGameView` crée une vue que le moteur retire lui-même.
- **Écrans faits en code** : visent les vues du jeu, et sont remis à zéro en fin de session.
- **Quitter** : `CasaEngineGame.RequestExit()`. Le launcher ferme la fenêtre, Play s'arrête.
- **Play, deux modes** : `Open world` (le monde ouvert, comme aujourd'hui) et `Full game` (le jeu depuis son premier monde, avec ses menus). Les deux tournent dans le viewport.
- **Options de Play** : le mode et les arguments de lancement, gardés par projet dans `.casaeditor/`.
- **Changement de monde en Play** : caméra, interface et habillage de la vue refaits à chaque monde.
- **Stop** : vide tous les mondes de la session, arrête la `GameInstance`, puis remet les services du moteur dans leur état d'avant Play.
- **Plein écran et résolution en Play** : simulés, sans toucher à l'éditeur ni au projet.
- **Commandes distantes et automation** : `play.start` accepte `mode` et `arguments` ; `--play-smoke` a une variante `full-game`.
- **Sample** `Projects/GameInstanceSample`, documentation, ADR-0396 et ADR-0397.

Aucun changement incompatible. `play.start` sans paramètre lance le monde ouvert.

**Hors périmètre :**

- le chargement asynchrone et un écran de chargement animé. Un monde se charge en une image (`GameManager.cs:156-216`). Le jeu actuel fait de même, sans animation (`RaceFrontEndFlow.cs`) : il n'en a pas besoin ;
- Play dans un processus launcher séparé (design, décision 9) ;
- plusieurs fenêtres de Play, avance image par image, caméra libre ;
- la résolution virtuelle et les écarts de physique propres aux vues de l'éditeur (design, Risks) ;
- le chargement de plusieurs plugins et leur rechargement : `add-project-plugins` ;
- le déplacement du code de RacingGame : `run-the-game-from-the-editor`, dépôt du jeu ;
- les défauts D5 à D11 de `docs/editor/play-in-editor.md`.

## Capabilities

### New Capabilities

- `game-lifecycle` : objet de jeu persistant, ses appels, ses vues, ses contrôleurs, ses écrans, sa demande d'arrêt, avec le launcher.
- `play-in-editor` : les deux modes de Play, leurs options, le changement de monde, l'arrêt et ce qui est simulé.

### Modified Capabilities

Aucune. `cutscene-actions` et `ui-screen-commands` gardent leurs exigences : le mode `Full game` les applique comme le launcher.

## Impact

- **Runtime (`CasaEngine`)** : nouveaux types dans `Framework/Application/` ; `CasaEngineGame.cs`, `GameManager.cs`, `GameplayExecutionPolicy.cs`, `EngineRuntimeContext.cs`, `Framework/Configuration/Project/`, `Framework/Scene/World/World.cs`, `Framework/UI/GameScreenManager.cs`, `ViewRenderHost.cs`, `UIRoot.cs`.
- **Services d'édition** : `CasaEngine.EditorServices/PlayMode/`.
- **Éditeur** : `EditorPlaySessionController.cs`, `WorldViewportPanel.cs`, `GameEditor.cs`, `GameEditor.Remote.cs`, `EditorRemoteViewCommands.cs`, `EditorAutomationOptions.cs`.
- **Launcher** : aucun changement de code. Tout passe par `CasaEngineGame`.
- **Dépendances** : aucune nouvelle.
- **Changements liés** : `add-project-plugins` et `add-viewport-component-handles` touchent aussi `GameEditor.cs` ; le premier touche `ProjectSettingsHelper.cs`, le second `WorldViewportPanel.cs` (tasks, « Fichiers partagés »). `run-the-game-from-the-editor` est le premier utilisateur.

## Documentation Impact

- **Engine** : nouveau `docs/engine/game-instance.md` ; mises à jour de `application-and-game-loop.md`, `gameplay-possession.md`, `cameras-and-views.md`, `launch-arguments.md`, `demos-and-samples.md` et de l'index.
- **Editor** : `docs/editor/play-in-editor.md` (deux modes, options, D1, D2, D4, « No first screen »), `docs/editor/editor-remote-control.md`.
- **Architecture** : `docs/architecture/play-in-editor-guide.md` et `docs/architecture/application-and-game-loop.md`.
- **Tutorials** : aucun. Le `README.md` du sample donne le parcours complet.
- **ADR** : ADR-0396 (objet de jeu et son hôte) et ADR-0397 (deux modes de Play dans le viewport).
- **Screenshots** : deux captures du sample en Play, `Open world` et `Full game`, dans `docs/images/editor/`.
- **Examples** : les extraits viennent de `Projects/CasaEngine.GameInstanceSample`, qui est compilé et lancé.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, agent `doc-verifier`, index des dossiers et lignes concernées de `docs/documentation-coverage.md`.
