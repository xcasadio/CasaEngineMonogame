# Possession dans CasaEngine

> **Status:** Implemented
> **Verified against:** `7bb760f7`
> **Summary:** Explicit `Controller` to `Entity` possession that drives movement authority (`CharacterControlMode`), and the local multi-player spawn loop of `World` built on it.
> **Code:** `CasaEngine/Framework/Gameplay/Controller.cs`, `PlayerController`, `AIController`, `World.InitializePlayerControllers`, `PlayerStartComponent`

## Vue d'ensemble

La possession relie un [`PlayerController`](../../CasaEngine/Framework/Gameplay/PlayerController.cs) ou un [`AIController`](../../CasaEngine/Framework/Gameplay/AIController.cs) à une `Entity` quelconque via `Controller.Possess(Entity)` / `Controller.UnPossess()`. Il n'existe pas de classe `Pawn` : la possession s'applique à n'importe quelle `Entity`. Quand l'entité possédée porte un `CharacterControllerComponent`, la possession capture le `ControlMode` courant du composant, applique le mode propre au controller, puis restaure le mode capturé à la libération :

- `PlayerController` impose `CharacterControlMode.Player` ;
- `AIController` impose `CharacterControlMode.AI` ;
- `Controller` (base) n'impose rien (`PossessedControlMode` vaut `null`).

Cela connecte les deux systèmes qui existaient déjà séparément : `PlayerController`/`AIController` (qui joue) et `CharacterControllerComponent.ControlMode` (qui a l'autorité de mouvement sur le corps).

## API

```csharp
var controller = new PlayerController();
controller.Possess(pawn); // capture pawn.ControlMode, applique CharacterControlMode.Player

// ... plus tard
controller.UnPossess(); // restaure le ControlMode capturé, controller.Pawn redevient null
```

- `Controller.Pawn` est de type `Entity` (setter privé, assigné seulement par `Possess`/`UnPossess`) : n'importe quelle entité est possédable ; la capture/restauration du mode ne s'applique que si elle porte un `CharacterControllerComponent`.
- Reposséder l'entité déjà possédée est un no-op ; posséder une nouvelle entité alors qu'une autre l'est déjà appelle d'abord `UnPossess()` sur l'ancienne.
- Les hooks protégés `OnPossess(Entity)` / `OnUnPossess(Entity)` permettent aux controllers dérivés de réagir (câblage d'input, changement d'état FSM, etc.) sans dupliquer la logique de capture/restauration du `ControlMode`.
- Si l'entité n'a pas de `CharacterControllerComponent`, la possession pose simplement `Controller.Pawn` sans toucher à aucun composant.

## Multi-joueur local

`World.InitializePlayerControllers()` (qui ne fait rien quand `PlayerStartupSettings.DefaultPawnAssetId` est `Guid.Empty`) boucle sur les index de joueur déclarés par les [`PlayerStartComponent`](../../CasaEngine/Framework/Scene/Entities/Components/PlayerStartComponent.cs) du monde (`PlayerStartComponent.PlayerIndex`, sérialisé sous la clé JSON `player_index`) :

1. `CollectLocalPlayerIndices` récupère les `PlayerIndex` distincts parmi les `PlayerStartComponent` du monde, triés, ou `[PlayerIndex.One]` si aucun `PlayerStartComponent` n'en déclare (repli mono-joueur) ;
2. pour chaque index, un pawn est spawné (`SpawnEntity<Entity>(PlayerStartupSettings.DefaultPawnAssetId)`) puis un `PlayerController` est créé et lui est associé via `CreateLocalPlayerController` ;
3. `CreateLocalPlayerController` crée le `PlayerController` (la classe `PlayerController` du moteur, ou la classe nommée par `PlayerStartupSettings.PlayerControllerClass`, clé JSON `player_controller_class`, si elle est renseignée), pose `Player = new LocalPlayer { ControllerId = playerIndex }`, appelle `Possess(pawn)`, câble `PlayerInput` quand un `Game.InputComponent` existe, puis place le pawn sur le `PlayerStartComponent` correspondant à l'index (`FindPlayerStart`) s'il existe.

Chaque pawn spawné a un `Entity.Id` propre : `World.SpawnEntity<T>(Guid)` charge une copie de l'asset (`AssetContentManager.LoadCopy`) puis appelle `Clone()`, dont le constructeur de copie génère un nouvel `Id` (`ObjectBase(ObjectBase)`), donc plusieurs joueurs spawnés depuis le même `DefaultPawnAssetId` ne partagent pas l'`Id` de l'asset source.

L'affectation vue/UI par joueur (`GameManager.SyncPlayerViewAssignments`, `PlayerController.AssignedViewId`/`UIView`) fonctionne pour N joueurs : `LocalPlayer.ControllerId` (le `PlayerIndex`) est la clé commune entre le spawn décrit ici et le routage de vue/input.

## Sérialisation

`PlayerStartComponent.PlayerIndex` est lu depuis la clé JSON `player_index` si présente (`element.ContainsKey("player_index")`), sinon la valeur par défaut `PlayerIndex.One` s'applique. `PlayerStartupSettings.DefaultPawnAssetId` utilise la clé `default_pawn_asset_id` ; le profil de collision `"Pawn"` (`CollisionProfiles.Pawn`) est indépendant de la possession.

## Tests

- [`CasaEngine.Tests/Gameplay/ControllerPossessionTests.cs`](../../CasaEngine.Tests/Gameplay/ControllerPossessionTests.cs) (8 tests) — `Possess`/`UnPossess`, capture/restauration du `ControlMode`, changement de pawn, re-possession no-op, entité sans `CharacterControllerComponent`, argument null.
- [`CasaEngine.Tests/Gameplay/LocalMultiplayerTests.cs`](../../CasaEngine.Tests/Gameplay/LocalMultiplayerTests.cs) (11 tests) — `CollectLocalPlayerIndices`, `FindPlayerStart`, `CreateLocalPlayerController`, repli mono-joueur.

## Limites

- Pas de join/leave à chaud : les `PlayerController` sont créés une seule fois au chargement du monde, il n'existe pas d'API pour ajouter ou retirer un joueur en cours de partie.
- Pas d'appairage device ↔ joueur : `PlayerIndex` est posé par `PlayerStartComponent`/`LocalPlayer`, rien ne relie dynamiquement une manette ou un clavier détecté à un index de joueur.
- Pas de `ControlRotation` : contrairement au modèle Unreal d'origine, rien ne sépare la visée de l'orientation du corps possédé.
- `AIController` reste minimal : il applique `CharacterControlMode.AI` à la possession mais n'a toujours pas de logique de décision (pas de cerveau IA) ; navigation et steering restent portés par des composants dédiés (`CharacterControllerNavigationDriverComponent`, `CharacterControllerSteeringBridgeComponent`).

Origine : [docs/audits/analysis-possession-gameplay-framework.md](../audits/analysis-possession-gameplay-framework.md), points 2, 4, 5 et 6 des recommandations.
