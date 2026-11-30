# GameplayMode dans CasaEngine

> **Status:** Partial
> **Verified against:** `7bb760f7`
> **Summary:** `GameplayMode` holds the gameplay rules of a `World` (result, pause, restart, objectives, events) and `GameplayModeRunner` runs the active mode; the player startup settings (`.gameMode`) are a separate asset. The editor panel for the live mode state is design only.
> **Code:** `CasaEngine/Framework/Gameplay/` (`GameplayMode`, `GameplayModeRunner`, `GameplayState`, `GameplayContext`, `ObjectiveGameplayMode`, `GameplayModeAsset`, `PlayerStartupSettings`), `World.SetGameplayMode`

## But

`GameplayMode` est responsable des règles de gameplay d'un `World` : succès ou échec d'un niveau, pause, reprise, arrêt et redémarrage, timer, score, vies, état runtime simple, objectifs. Il ne prend en charge ni le rendu, ni l'input brut, ni la physique, ni l'audio bas niveau, ni l'UI complète, ni les dialogues, ni les cutscenes : il reçoit seulement un contexte limité (`GameplayContext`). Décisions d'origine : [ADR-0024](../decisions/0024-gameplaymode-v1.md).

Il n'existe pas de classe `GameMode` dans le code : la configuration de démarrage joueur (pion, classe de controller, HUD) vit dans `PlayerStartupSettings` (voir plus bas).

Ce qui n'est pas construit (panneau d'éditeur du mode actif et de son état, pistes de migration du spawn non retenues) est dans [gameplay-mode-design-notes.md](gameplay-mode-design-notes.md).

## Types runtime

Tous sous `CasaEngine/Framework/Gameplay/`.

| Type | Rôle |
|---|---|
| `GameplayResult` | `Running`, `Success`, `Failure`, `Cancelled` |
| `GameplayPhase` | `NotStarted`, `Playing`, `Paused`, `Success`, `Failure`, `Stopped` |
| `GameplayState` | `Phase`, `Result`, `ElapsedTime`, `Score`, `Lives`, `Variables` (`Dictionary<string, object>`) |
| `GameplayContext` | `World`, `Events` (`GameplayEventBus`), `CoroutineManager` (= `World.RuntimeSystems.CoroutineManager`). Ne contient que des contrats existants : pas de `Scene`, audio, input, UI, dialogue ni cutscene. |
| `GameplayMode` | Classe abstraite (pas un `ObjectBase`, pas un asset). `Initialize(context, state)` puis hooks virtuels : `OnInitialize`, `Start`, `Update(FrameTime)`, `Pause`, `Resume`, `Stop`, `Restart`, `Abort`, et `EvaluateResult()` (renvoie `Running` par défaut). `Context` et `State` sont protégés. |
| `GameplayModeRunner` | Cycle de vie du mode actif : `CurrentMode`, `CurrentState`, `Events`, `Start`, `Update`, `Pause`, `Resume`, `Stop`, `Restart`, `Abort`. |
| `ObjectiveGameplayMode` | Mode abstrait dont le résultat vient d'objectifs (`GameplayObjective`). |
| `GameplayObjective` | `Id`, `DisplayName`, `IsCompleted`, `IsFailed`, `Initialize(context)`, `Update(frameTime)`. Deux implémentations : `CollectItemsObjective`, `SurviveTimerObjective`. |
| `GameplayEventBus` | `Register`/`Unregister` d'`IGameplayEventListener`, `Publish(IGameplayEvent)` (appel direct des listeners, dans l'ordre d'inscription). Événement fourni : `ItemCollectedEvent` (`Entity`, `ItemId`). |
| `GameplayModeAsset` | Asset `.gameplayMode` : `ModeClassName` (clé JSON `mode_class_name`) et `CreateMode()`. |

### `GameplayModeRunner`

- `Start(mode, context)` : appelle `Stop()` sur le mode précédent, crée un nouveau `GameplayState`, appelle `mode.Initialize` puis `mode.Start()`, puis pose `Phase = Playing` et `Result = Running`.
- `Update(frameTime)` : sans effet hors de la phase `Playing`. Sinon ajoute `frameTime.DeltaTime` à `ElapsedTime`, appelle `mode.Update`, puis `EvaluateResult()` : `Success` met la phase à `Success`, `Failure` à `Failure`, `Cancelled` à `Stopped`.
- `Pause()` (depuis `Playing`) et `Resume()` (depuis `Paused`) changent la phase puis appellent `mode.Pause()` / `mode.Resume()`.
- `Stop()` appelle `mode.Stop()` puis vide `CurrentMode` et `CurrentState`.
- `Restart()` remet `ElapsedTime` à 0, `Result` à `Running`, `Phase` à `Playing` puis appelle `mode.Restart()`. `Abort()` appelle `mode.Abort()` puis pose `Result = Cancelled` et `Phase = Stopped`.
- Le runner n'appelle ni le rendu, ni la physique, ni l'UI, ni les scripts d'entité.

### `ObjectiveGameplayMode`

Les objectifs sont ajoutés par la sous-classe dans la liste protégée `Objectives` (lecture seule publique : `ActiveObjectives`). `OnInitialize` appelle `Initialize(Context)` sur chaque objectif et inscrit au bus d'événements ceux qui sont des `IGameplayEventListener` ; `Stop` les désinscrit. `Update` met à jour chaque objectif. `EvaluateResult` renvoie `Failure` dès qu'un objectif a échoué, `Running` tant qu'un objectif n'est pas complété, `Success` quand tous sont complétés, et `Running` s'il n'y a aucun objectif.

`CollectItemsObjective` (`RequiredCount`, `RequiredItemId`, `CurrentCount`) compte les `ItemCollectedEvent` (filtrés par `RequiredItemId` sans tenir compte de la casse, s'il est renseigné) ou les appels à `OnItemCollected()`. `SurviveTimerObjective` (`Duration`) se complète quand le temps cumulé de ses `Update` atteint `Duration`.

## Intégration dans `World`

- `World.GameplayModeRunner` (créé avec le monde) et `World.GameplayEvents` (le bus du runner).
- `World.SetGameplayMode(GameplayMode)` démarre un mode par code : `GameplayModeRunner.Start(mode, new GameplayContext(this, GameplayModeRunner.Events))`.
- `World.GameplayModeAssetId` (clé JSON `gameplay_mode_asset_id`) : au `BeginPlay`, `StartGameplayModeAsset` acquiert l'asset `GameplayModeAsset`, appelle `CreateMode()` (le nom de classe se résout par `ElementFactory.CreateScriptObject<GameplayMode>`, donc une classe de l'assembly de gameplay, ADR-0075) et démarre le mode s'il n'est pas null. Un id vide ne démarre rien.
- `World.Update(FrameTime)` appelle `GameplayModeRunner.Update(frameTime)` en premier, avant `InternalAddEntities()`, `RuntimeSystems.Update(frameTime)` et l'update des entités.
- `World.Clear()` appelle `GameplayModeRunner.Stop()` avant `RuntimeSystems.Clear()`.

## Configuration de démarrage joueur (`.gameMode`)

`PlayerStartupSettings` (extension `.gameMode`, loader `AssetLoader<PlayerStartupSettings>`) porte : `DefaultPawnAssetId` (`default_pawn_asset_id`), `PlayerControllerClass` (`player_controller_class`, nom complet d'une classe de l'assembly de gameplay, ADR-0075 ; vide = le `PlayerController` du moteur), `AIControllerClass` (`ai_controller_class`, optionnelle à la lecture, défaut `AIController`) et `HUDClass` (`hud_class`, ou l'ancienne clé `hud_classClass` à la lecture). Un nom de classe court ou inconnu lève `ScriptTypeResolutionException`. `World.InitializePlayerControllers()` consomme ces réglages (voir [gameplay-possession.md](gameplay-possession.md)).

Le monde référence ce fichier par `PlayerStartupSettingsAssetId`. Le monde lit la clé JSON `player_startup_settings_asset_id`, et aussi l'ancienne clé `game_mode_asset_id` (si les deux existent, `player_startup_settings_asset_id` l'emporte : `World.Load` la lit en dernier) ; l'éditeur n'écrit que `player_startup_settings_asset_id`. `World.LoadPlayerStartupSettings()` (publique) recharge les réglages. Le seul fichier `.gameMode` du dépôt est `Projects/RPGDemo/RpgGameMode.gameMode` (clé `hud_classClass`, `player_controller_class` vide).

## Exemples

Mode de survie (échec si le joueur meurt, succès après une durée), le code de gameplay appelle `OnPlayerDead()` :

```csharp
public sealed class SurvivalGameplayMode : GameplayMode
{
    private readonly float _duration;
    private bool _playerDead;

    public SurvivalGameplayMode(float duration)
    {
        _duration = duration;
    }

    public void OnPlayerDead()
    {
        _playerDead = true;
    }

    public override GameplayResult EvaluateResult()
    {
        if (_playerDead)
        {
            return GameplayResult.Failure;
        }

        if (State.ElapsedTime >= _duration)
        {
            return GameplayResult.Success;
        }

        return GameplayResult.Running;
    }
}
```

Démarrage par code : `world.SetGameplayMode(new SurvivalGameplayMode(60f));`. `Projects/CasaEngine.RPGDemo/GameModes/RPGActionGameMode.cs` est un `GameplayMode` dont `EvaluateResult` n'a pas encore de règle (le test « joueur mort » est commenté) ; aucun asset `.gameplayMode` du dépôt ne le référence.

## Édition dans l'inspecteur du monde

L'inspecteur de l'éditeur (`EntityDetailsPanel`, [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md)) montre, pour le monde sélectionné et sous la ligne « Script » :

- **Game Mode** : `World.PlayerStartupSettingsAssetId`, choisi parmi les seuls `.gameMode`. Le changer recharge les réglages du monde (`World.LoadPlayerStartupSettings`) quand le monde a un `Game`.
- **Default Pawn** : `DefaultPawnAssetId` du mode du monde, choisi parmi les seuls `.entity`. Le pion appartient au `.gameMode`, partagé par tous les mondes qui l'utilisent : un texte sous les lignes le dit, et la ligne est grisée quand le monde n'a pas de mode.
- **Gameplay Mode** : `World.GameplayModeAssetId`, choisi parmi les seuls `.gameplayMode`. Lu au démarrage du jeu seulement : rien à recharger.

Chaque choix passe par l'historique et s'annule. Game Mode et Gameplay Mode sont sauvés avec le monde. Le `.gameMode` d'un pion modifié n'est écrit qu'avec la sauvegarde du projet, par `PendingGameModeEdits` (`CasaEngine.Editor/Controls/`) : clés `id`, `name`, `default_pawn_asset_id`, `player_controller_class`, `ai_controller_class`, `hud_class` (l'ancienne clé `hud_classClass` reste lue, elle n'est plus écrite, `EditorAssetJsonSerializer`). Quitter le monde courant sans sauver abandonne les modifications (le pion d'origine est remis) ; un rechargement des scripts les garde ; une écriture qui échoue est journalisée (avertissement) et son entrée est conservée.

## Tests

`CasaEngine.Tests/Gameplay/GameplayModeRunnerTests.cs` : démarrage, transitions terminales, pause/reprise, stop, restart, `World.SetGameplayMode`, lecture de la forme historique de `.gameMode`, résultat d'un `ObjectiveGameplayMode`, événements, création par `GameplayModeAsset`. Éditeur : `CasaEngine.Tests/Editor/EntityDetailsGameModeRowsTests.cs`, `EntityDetailsDefaultPawnRowTests.cs`, `PendingGameModeEditsTests.cs`.
