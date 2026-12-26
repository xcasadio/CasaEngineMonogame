# Design

## Context

Voir `proposal.md` (faits vérifiés) et les specs `game-lifecycle` et `play-in-editor`. `E` est ce dépôt, `G` le dépôt RacingGame. Les chemins sans préfixe sont dans E.

État actuel, lu dans le code :

- **Chargement d'un monde** (`CasaEngine/Framework/Application/GameManager.cs:133-248`). Tout se fait dans une seule mise à jour : vidage du monde courant (`:170-173`), chargement, `ViewManager.Clear`, `LoadContent`, `BootstrapViews`, `SyncPlayerViewAssignments`, `BeginPlay`, `WorldLoaded`, premier écran. Quand l'éditeur gère les vues (`UseExternalViewManagement`), le vidage et la création des vues sont sautés (`:197-208`), comme la reprise de caméra de l'ADR-0260 (`:255-263`).
- **Premier monde.** `EndLoadContent` écrit `FirstWorldLoaded` si `CurrentWorld` est nul, même quand un monde a déjà été demandé par son nom (`:115-131`).
- **Boucle** (`CasaEngineGame.cs:714-808`). Interface des vues, puis monde, puis composants, puis `EndUpdate` et `FrameComputed`.
- **Session de Play** (`CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs`). Copie du monde, sommeil du monde édité, politique `EditorSimulation`, puis `SetWorldToLoad(copie)`. Le monde édité reste `CurrentWorld` jusque-là.
- **Vue de Play.** `view.World` ne change qu'à `PrepareForHostDraw`, donc après `WorldLoaded` (`WorldViewportPanel.cs:673`, `:2595`). Un jeu qui habille à `WorldLoaded` les vues dont le monde est le monde courant ne trouve alors rien. C'est ce que fait RacingGame (`G/RacingGameCasaEngine/Bootstrap/RacingGameCasaEngineGame.cs:340-376`).
- **Assemblies.** `CasaEngine` ouvre ses membres internes à `CasaEngine.EditorServices` et aux tests, pas à `CasaEngine.Editor` (`InternalsVisibleTo.*.cs`).

### Besoins du premier consommateur

Tout ce que l'exécutable de RacingGame fait lui-même, et ce qui le remplace :

| Besoin (dans `G/RacingGameCasaEngine/`) | Réponse |
| --- | --- |
| Session de course, vibration, sons, options, gardés d'un monde à l'autre (`Bootstrap/RacingGameCasaEngineGame.cs`) | Champs de la `GameInstance` |
| `World.Game is IRaceGameHost` dans les composants (`G/RacingGame.Gameplay/`) | `World.Game.GameInstance is IRaceGameHost` |
| Travail au chargement d'un monde (`:294-303`) | `OnWorldLoaded` |
| Travail après `base.Update` (`:332-338`) | `OnUpdate` |
| Contrôleur par réflexion (`Bootstrap/RuntimeRaceWorldBinder.cs:18-20`) | `World.AddPlayerController` |
| Pipeline de ciel et couleur de fond des vues (`:340-376`) | `GameManager.GameViews` |
| Vue du carrousel de voitures (`UI/CarSelectionCarousel.cs`) | `GameManager.CreateGameView` |
| Huit fabriques d'écrans et `TransitionTo` (`Bootstrap/RaceFrontEndFlow.cs`) | Inchangé, visé sur les vues du jeu |
| Quitter (`RaceFrontEndFlow.cs:110-113`) | `RequestExit` |
| Options d'affichage et leur fichier (`:160-216`) | `ApplyDisplaySettings`, simulé en Play |
| Saisie du nom (`Screens/OptionsScreen.cs:108`) | `HostWindow.TextInput` |
| Focus et centre de la souris (`G/RacingGame.Gameplay/Components/DebugFreeCameraComponent.cs:39`, `:145-165`) | `IsGameActive`, `GameScreenBounds` |
| Arguments (`Program.cs`) | `GameInstanceContext.LaunchArguments` |
| `Content.Load("Shaders\\LegacySkyCube")` (`:388`) | Déjà dans le contenu du moteur (`CasaEngine/Content/Shaders/LegacySkyCube.fx`). Présence dans la sortie du launcher : à vérifier par `run-the-game-from-the-editor` |
| Captures du banc, dans `Draw` (`:531`) | Restent dans l'exécutable du banc. Il fournit la même `GameInstance` par `GameInstanceFactory` |

## Goals / Non-Goals

**Goals**

- Un seul code de jeu pour le launcher, Play et un exécutable de banc.
- Mêmes appels, dans le même ordre, dans les trois cas.
- Aucune trace d'une session dans l'éditeur ni dans la session suivante, pour tout ce que le moteur possède.
- Aucun changement pour un projet sans `GameInstanceClass`.
- Aucune allocation par image ajoutée.

**Non-Goals**

- Voir « Hors périmètre » de `proposal.md`.
- Un conteneur de services. Les services sont les champs de la `GameInstance`.
- Une remise à zéro des champs statiques du jeu (décision 8).

## Contrat public

Ce changement est propriétaire de ces noms. Les autres changements les citent tels quels.

### Runtime, espace de noms `CasaEngine.Framework.Application`

```csharp
public abstract class GameInstance
{
    public CasaEngineGame Game { get; }                       // set by the engine before OnStart
    protected internal virtual void OnStart(GameInstanceContext context) { }
    protected internal virtual void OnWorldLoaded(World world) { }
    protected internal virtual void OnWorldResumed(World world) { }
    protected internal virtual void OnUpdate(FrameTime frameTime) { }
    protected internal virtual void OnShutdown() { }
}

public enum GameStartMode { FullGame, OpenWorld }

public sealed class GameInstanceContext
{
    public CasaEngineGame Game { get; }
    public IReadOnlyList<string> LaunchArguments { get; }
    public string ProjectPath { get; }
    public GameStartMode StartMode { get; }
    public bool IsInEditor { get; }
}

/// What owns the window when the game does not: the editor during Play.
public interface IGameHost
{
    GameWindow Window { get; }
    bool IsActive { get; }
    Rectangle ScreenBounds { get; }                           // the game's rectangle in Window
    RenderView MainView { get; }
    void BindWorld(World world);                              // world, camera, fresh UI, default look
    void RequestExit();
}
```

| Type | Ajouts publics |
| --- | --- |
| `CasaEngineGame` | `GameInstance`, `Host` (nul avec le launcher), `RequestExit()`, `HostWindow`, `IsGameActive`, `GameScreenBounds` |
| `EngineRuntimeContext` | `Func<GameInstance> GameInstanceFactory` (nul par défaut, copié par `Clone`) |
| `GameManager` | `IReadOnlyList<RenderView> GameViews`, `RenderView CreateGameView(ViewDefinition definition)` |
| `GameplayExecutionPolicy` | `HostsGameUI` (non requis, faux par défaut) |
| `GameplayExecutionPolicies` | `EditorFullGame` |
| `ProjectSettings` | `GameInstanceClass` (chaîne vide par défaut), clé JSON du même nom |
| `World` | `AddPlayerController(PlayerController)`, `bool RemovePlayerController(PlayerController)`, `ClearPlayerControllers()` |
| `GameScreenManager` | `bool UnregisterFactory(string stateName)`, `Reset()` |

### Éditeur

- `EditorPlayOptions` (`CasaEngine.EditorServices.PlayMode`) : `GameStartMode Mode`, `IReadOnlyList<string> LaunchArguments`. Par défaut `OpenWorld` et aucun argument.
- `EditorPlayOptionsStore` : lit et écrit `.casaeditor/play.editor.json` dans le dossier du projet.
- `EditorPlayModeService.TryStartPlay(EditorPlayOptions options)` : surcharge. `TryStartPlay()` garde son sens, le monde ouvert.
- Commande distante `play.start` : paramètres `mode` (`open_world`, `full_game`) et `arguments` (tableau de chaînes).
- Automation : `--play-smoke` inchangé, et nouvelle option `--play-smoke-mode open-world|full-game`.

## Decisions

### 1. Un objet de jeu, `GameInstance`, comme dans Unreal

Un objet simple créé par session. Il n'est ni un composant, ni une entité, ni un asset.

- *Rejeté, prolonger `IPlugin`* : un plugin vit avec son assembly, pas avec une partie. Il est créé avant le catalogue d'assets et survit à Stop. Il y a aussi plusieurs plugins par projet, et un seul jeu.
- *Rejeté, une sous-classe de `CasaEngineGame`* : l'éditeur a la sienne, `HostedEditorGameAdapter`. C'est la cause du problème actuel.
- *Rejeté, une entité persistante* : elle appartient à un monde, or l'objet doit survivre à tous.

Il n'y a pas d'appel « monde bientôt déchargé » : `OnEndPlay` des scripts du monde le couvre. Il n'y a pas d'appel de dessin : seul le banc d'images en a besoin.

### 2. Déclaré par une clé de projet et créé par nom complet

`GameInstanceClass` est lue après le chargement des assemblies. L'objet est créé par `ElementFactory.CreateScriptObject<GameInstance>`, comme les autres objets de script (ADR-0075). Cela marche avec une ou plusieurs assemblies, donc sans attendre `add-project-plugins`. La clé n'est écrite que si elle n'est pas vide.

`GameInstanceFactory` passe avant la clé. Elle sert aux tests et à un exécutable qui ne charge pas de fichier projet.

*Rejeté, prendre la première classe trouvée* : avec plusieurs plugins, le résultat dépendrait de l'ordre.

### 3. Ordre des appels

| Moment | Launcher | Play |
| --- | --- | --- |
| `OnStart` | `LoadContent`, après `LoadContentPrivate`, avant `EndLoadContent` | `StartSession`, après la politique, avant la demande du premier monde |
| `OnWorldLoaded` | juste avant l'événement `WorldLoaded`, donc avant le premier écran | idem |
| `OnWorldResumed` | juste avant `WorldResumed` (ADR-0293) | idem |
| `OnUpdate` | fin de `CasaEngineGame.Update`, après `FrameComputed` | idem |
| `OnShutdown` | `UnloadContent`, après le vidage du monde courant | `StopSession`, après le vidage du monde courant |

- `OnUpdate` vient en dernier parce que RacingGame fait ce travail après `base.Update`. Une vue peut y être ajoutée ou retirée : la boucle sur les vues est finie.
- `OnUpdate` reçoit le `FrameTime` calculé par `UpdateWorld` pour cette image. Il porte le temps mis à l'échelle et le temps réel.
- `EndLoadContent` n'écrit plus `FirstWorldLoaded` si un monde est déjà demandé.
- Si `OnStart` échoue, `OnShutdown` est appelé et l'exception d'origine remonte. `OnShutdown` doit donc supporter un démarrage incomplet. C'est écrit dans sa documentation.
- Un monde mis en sommeil par le jeu lui appartient (ADR-0293). Le jeu le vide dans `OnShutdown`.

### 4. L'hôte lie la vue là où le launcher crée la sienne

`IGameHost.BindWorld` est appelé à la place de `BootstrapViews`, au chargement comme à la reprise. À chaque monde, l'éditeur :

1. donne le monde à la vue ;
2. recrée l'interface de la vue, ce qui retire les écrans du monde précédent ;
3. remet l'habillage par défaut ;
4. pose la caméra, avec la règle actuelle : la première caméra des entités racines, sinon la caméra par défaut.

L'habillage par défaut en `Full game` est celui du launcher : `Pipeline` nul, donc le pipeline par défaut (`RenderPipeline.cs:588`), et la couleur de `DefaultRuntimeViewBootstrapper`. En `Open world`, c'est l'habillage actuel de Play : `OverlayViewPipeline` et la couleur du viewport. Rien ne change donc pour un projet existant.

Pendant Play, `DrawViewport` ne remet plus la caméra du premier monde à chaque image. La reprise de caméra de l'ADR-0260 devient active pour les vues de `GameViews`, et seulement pour elles.

`GameViews` contient toutes les vues avec le launcher. En Play, elle contient la vue principale et celles de `CreateGameView`. La liste est tenue à jour aux ajouts et aux retraits, jamais recalculée par image. L'assignation des joueurs aux vues la suit aussi, pour qu'un joueur ne reçoive jamais une vue d'aperçu.

*Rejeté, un point d'accroche pour fournir le pipeline* : `RenderView.Pipeline` est déjà public. Il manquait seulement de savoir quelles vues habiller, et quand.

### 5. Deux modes, une politique de plus

| | `Open world` | `Full game` |
| --- | --- | --- |
| Politique | `EditorSimulation`, inchangée | `EditorFullGame` |
| Premier monde | copie du monde édité | choix de `OnStart`, sinon `FirstWorldLoaded` |
| `FirstScreenName` | non, comme aujourd'hui | oui |
| Écrans et vidéos des cutscenes | non, comme aujourd'hui | oui |
| `UIInputMapping` du projet (ADR-0080) | non, comme aujourd'hui | oui |
| Refus des mondes de démo (ADR-0313) | non, comme aujourd'hui | oui, comme le launcher |
| `GameInstance` | oui, `StartMode = OpenWorld` | oui, `StartMode = FullGame` |

`EditorFullGame` a les valeurs de `EditorSimulation`, plus `HostsGameUI` et `RefusesDemoWorlds`. Les tests « l'éditeur gère les vues » des écrans deviennent « … et la politique n'accueille pas l'interface du jeu ».

En `Open world`, le jeu décide avec `StartMode` et le monde reçu. RacingGame peut y démarrer une course directe sur une piste. Un monde demandé dans `OnStart` est ignoré, avec une ligne de log, parce que l'auteur a choisi ce monde-ci. Ensuite le jeu change de monde librement.

### 6. Le monde édité est mis de côté avant `OnStart`

Aujourd'hui, un chargement par nom vide `CurrentWorld` (`GameManager.cs:170-173`). En `Full game`, ce serait le monde édité. La session détache donc d'abord le monde édité, sans le vider. `OnStart` voit alors `CurrentWorld` nul, comme avec le launcher.

La copie du monde édité est prise une fois, en JSON, au lancement de Play. Quand le jeu charge ce monde par son nom, le `GameManager` demande un nouveau monde construit depuis cette copie, par un délégué interne `WorldSourceOverride`. Les modifications non enregistrées sont donc visibles à chaque passage, et la première partie ne laisse pas de trace. Les autres mondes viennent du disque.

**Ordre de `GameEditor.StartPlayMode`**, commun aux trois changements qui le modifient. Pendant une session, il ne fait rien. Sinon :

1. abandonner le geste de poignée en cours (`add-viewport-component-handles`) : le monde reprend ses valeurs d'avant le geste ;
2. recompiler et recharger les scripts ou les plugins s'ils ont changé (`add-project-plugins`) : le monde édité est alors recréé. En cas d'échec ou de refus, Play est annulé ;
3. prendre la copie du monde édité ;
4. démarrer la session : sommeil et détachement du monde édité, politique, hôte, `OnStart`, premier monde.

La copie vient après le rechargement, donc elle décrit le monde recréé. Elle ne contient jamais un geste à moitié fait. Aucune `GameInstance` n'existe avant l'étape 4, donc aucune n'est vivante pendant un rechargement.

### 7. Arrêt en étapes indépendantes

`StopSession` exécute ces étapes dans l'ordre. Une étape qui échoue est écrite dans le log, puis la suivante est tentée.

1. Couper le son, sauf le bus `Editor`.
2. Vider le monde courant s'il n'est pas le monde édité. Vider aussi le premier monde de la session s'il n'a jamais été installé ni vidé.
3. `OnShutdown`, puis oublier la `GameInstance`.
4. Retirer les vues de `CreateGameView`.
5. Remettre les services du moteur :
   - `GameScreenManager.Reset`, premier écran à ouvrir de nouveau, interface de fenêtre retirée ;
   - effets d'écran, image figée, couches défilantes et cellulaires, effets en quad, retour d'écran ;
   - échelle de temps, volumes de bus (`AudioService.CaptureSnapshot` et `ApplySnapshot`, `AudioService.cs:1428-1462`) ;
   - `SoundEffect.MasterVolume`, `MediaPlayer.Volume` et `IsMouseVisible`, relevés au départ. Les deux volumes sont communs à tout le processus ;
   - réglages d'affichage simulés, `UIInputMapping`.
6. Politique `EditorPreview`, réveil puis retour du monde édité.
7. Vue de l'éditeur : interface neuve, pipeline d'édition, couleur, affichage de débogage, caméra.

Les étapes 2 à 5 forment `EndGameSession`. Le jeu du launcher n'en a besoin que pour 2 et 3 : il se ferme. La fermeture de l'éditeur pendant Play fait 1 à 3, puis vide le monde édité.

La pause relève l'échelle de temps et la reprise la rend. Aujourd'hui la reprise écrit 1 (`EditorPlaySessionController.cs:138-159`), ce qui efface un ralenti du jeu.

`ViewRenderHost` s'abonne au jeu par deux lambdas et ne se désabonne jamais (`ViewRenderHost.cs:37-38`). Refaire l'interface à chaque monde accumulerait ces abonnements. Il se désabonne donc quand `UIRoot` est libéré.

### 8. Champs statiques du jeu : une règle, pas un mécanisme

Le moteur ne peut remettre à zéro les champs statiques d'une DLL qu'en la rechargeant. Un rechargement recrée le monde édité et vide son historique d'annulation (`GameEditor.cs`, `PrepareWorldsForScriptReload`). Le faire à chaque Play ferait perdre l'historique.

La règle est donc :

- l'état d'une partie vit dans la `GameInstance` ou dans un monde ;
- un champ statique ne garde qu'un cache de données immuables ;
- un objet qui tient une ressource graphique ou un monde n'est jamais statique, sinon `OnShutdown` le libère.

Unity suit la même règle quand le rechargement du domaine est coupé. Le sample a un test qui joue deux sessions de suite. RacingGame doit revoir ses champs statiques (`LegacyTrackSceneFactory`, `LegacyCarVisualFactory`, meilleurs temps).

### 9. Le jeu complet se joue dans le viewport

| | Viewport | Processus launcher séparé |
| --- | --- | --- |
| Modifications non enregistrées | visibles | non, il lit le disque |
| Pause, captures, commandes distantes, arrêt sur exception | existants, réutilisés | à refaire par une communication entre processus |
| Compilation des scripts | libre après Stop | la DLL chargée par `Assembly.LoadFile` (`AssemblyManager.cs:16`) reste ouverte, sa mise à jour échoue |
| Isolation, vraie fenêtre, plein écran | non | oui |
| Mêmes appels au jeu | oui, même `GameManager` | oui |

Le viewport est choisi pour les deux modes. L'usage courant est de corriger, jouer et revenir, et il a déjà presque tout. Le plein écran et la vraie résolution se vérifient en lançant le launcher à la main sur le projet enregistré. Il reste la référence de parité. Un bouton « lancer dans le launcher » peut s'ajouter plus tard sans changer ce contrat.

### 10. Quitter, affichage et fenêtre

- **`RequestExit`** : sans hôte, `Exit()`. Avec un hôte, la demande est notée. L'éditeur arrête la session après la mise à jour du jeu hébergé, jamais pendant. `Game.Exit()` appelé directement par un script reste possible, avec un effet non vérifié en Play : la documentation le déconseille. Le script du sample RPGDemo passe à `RequestExit` (`Projects/CasaEngine.RPGDemo/Scripts/ScriptTitleScreenWorld.cs:39`).
- **Affichage** : avec un hôte, `ApplyDisplaySettings` ne garde que les valeurs demandées, écrit une ligne de log et rend vrai si elles ont changé. `persistToProjectSettings` est ignoré. `GetDisplaySettings` rend ces valeurs, au départ celles du projet. `SaveDisplaySettings` écrit alors ce que le joueur a choisi, et non la taille du viewport. La taille réelle reste dans `ScreenSizeWidth` et `ScreenSizeHeight`. Hors session, l'éditeur garde le comportement actuel.
- **Fenêtre** : `HostWindow`, `IsGameActive` et `GameScreenBounds` lisent l'hôte, ou la fenêtre du jeu sans hôte. Le jeu n'a pas à savoir où il tourne.

### 11. Options de Play dans la barre du viewport

Un sélecteur `Open world` / `Full game` est placé à côté du bouton Play. Son menu a aussi un champ d'arguments, découpé aux espaces, avec des guillemets pour en garder un. `F5` et le bouton utilisent le mode choisi.

Les options sont dans `.casaeditor/play.editor.json`, avec les autres réglages locaux d'un projet. Les préférences de l'éditeur sont communes à tous les projets : des arguments passeraient de l'un à l'autre. Un fichier illisible donne les valeurs par défaut et un avertissement.

`play.start` et l'automation n'utilisent pas le choix de l'auteur : un script doit donner le même résultat sur toutes les machines.

Les arguments vont dans `GameInstanceContext`. `PluginContext` reste vide dans l'éditeur, car les plugins sont chargés avant Play (ADR-0330).

### 12. Chargement d'un monde : synchrone, inchangé

RacingGame change de monde par `SetWorldToLoad`, sans écran d'attente animé. Un chargement asynchrone n'est donc pas nécessaire. Il toucherait le chargement des assets et la création des ressources graphiques : c'est un autre changement.

### ADR

- **ADR-0399** : `GameInstance`, sa déclaration, l'ordre des appels, `IGameHost`, `GameViews`, contrôleurs publics (décisions 1 à 4, 8, 10).
- **ADR-0400** : deux modes de Play dans le viewport, premier monde, arrêt, affichage simulé, options (décisions 5 à 7, 9, 11). Il complète les ADR-0018, 0259 et 0260, sans les remplacer.

## Besoins adressés aux autres changements

- **`add-project-plugins`** :
  - garder la clé `GameInstanceClass` à l'enregistrement du projet ;
  - enregistrer les assemblies de tous les modules runtime dans `ElementFactory` avant `OnStart` ;
  - refuser un rechargement pendant une session. Au départ de Play, le rechargement passe avant la copie du monde et avant `OnStart` (décision 6).
- **`add-viewport-component-handles`** : aucune poignée pendant Play, dans les deux modes. Le geste est abandonné en premier au départ de Play, avant le rechargement et la copie (décision 6).
- **`add-spline-asset`** : un asset partagé par le monde édité et le monde de Play est la même instance. Un jeu qui le modifie en Play modifie aussi l'éditeur (Risks).
- **`run-the-game-from-the-editor`** (dépôt du jeu) : écrire la `GameInstance` du jeu, revoir les champs statiques, déplacer dans le fichier projet les réglages écrits aujourd'hui par `Initialize` (`:218-226`), régler le volume par les bus du moteur, créer le carrousel par `CreateGameView`.

## Risks / Trade-offs

- [Un jeu en Play partage le processus de l'éditeur] → L'arrêt sur exception existe en mise à jour et en dessin. Un blocage ou un crash natif emporte l'éditeur, comme aujourd'hui.
- [Les assets sont partagés entre l'éditeur et Play] → Limite existante, documentée. La règle est de modifier une copie.
- [Écarts entre Play et le launcher] → Résolution virtuelle (`CasaEngineGame.cs:103-104`), temps de chargement non retiré, et quelques branches de physique propres aux vues externes (`PhysicsBaseComponent.cs:112`, `:182`, `:433`). Documentés, non traités ici.
- [`HostsGameUI` active un chemin jamais lancé dans un viewport] → Le sample le vérifie en vrai, au clavier et à la souris, avant la fin.
- [L'interface de la vue est recréée à chaque monde] → Même coût qu'avec le launcher. La tâche 5.1 vérifie qu'aucun code de l'éditeur ne garde l'ancienne interface.
- [Le vidage peut être demandé deux fois après un chargement en échec] → Un test couvre l'arrêt après un monde introuvable.
- [`GameEditor.cs`, `WorldViewportPanel.cs` et `ProjectSettingsHelper.cs` sont touchés par trois changements] → Le code nouveau va dans des fichiers nouveaux. L'ordre des tâches entre les changements est fixé (tasks, « Fichiers partagés »).

## Migration Plan

Aucune migration. La clé, la fabrique et l'hôte sont absents par défaut. Un projet existant garde son comportement avec le launcher et en Play `Open world`, avec trois corrections voulues : la caméra suit le monde, le monde chargé par son nom est vidé à Stop, et les réglages d'affichage du projet ne sont plus écrits par un jeu en Play.

Retour arrière : annuler les commits. Un projet qui porte `GameInstanceClass` se charge encore, mais sans objet de jeu.

## Points ouverts

Aucun.
