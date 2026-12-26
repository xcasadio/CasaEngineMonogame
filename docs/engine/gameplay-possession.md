# Possession in CasaEngine

> **Status:** Implemented
> **Verified against:** `81ab6c5be`
> **Verification:** code, tests
> **Summary:** Explicit `Controller` to `Entity` possession that drives movement authority (`CharacterControlMode`), and the local multi-player spawn loop of `World` built on it.
> **Code:** `CasaEngine/Framework/Gameplay/Controller.cs`, `PlayerController`, `AIController`, `World.InitializePlayerControllers`, `PlayerStartComponent`

## Overview

Possession links a [`PlayerController`](../../CasaEngine/Framework/Gameplay/PlayerController.cs) or an [`AIController`](../../CasaEngine/Framework/Gameplay/AIController.cs) to any `Entity` through `Controller.Possess(Entity)` / `Controller.UnPossess()`. There is no `Pawn` class: possession applies to any `Entity`. When the possessed entity carries a `CharacterControllerComponent`, possession captures the current `ControlMode` of the component, applies the mode of the controller, then restores the captured mode on release:

- `PlayerController` imposes `CharacterControlMode.Player`;
- `AIController` imposes `CharacterControlMode.AI`;
- `Controller` (the base class) imposes nothing (`PossessedControlMode` is `null`).

This connects two systems that already existed separately: `PlayerController`/`AIController` (who plays) and `CharacterControllerComponent.ControlMode` (who has movement authority over the body).

## API

```csharp
var controller = new PlayerController();
controller.Possess(pawn); // captures pawn.ControlMode, applies CharacterControlMode.Player

// ... later
controller.UnPossess(); // restores the captured ControlMode, controller.Pawn becomes null again
```

- `Controller.Pawn` is of type `Entity` (private setter, assigned only by `Possess`/`UnPossess`): any entity can be possessed; the capture and restore of the mode apply only if it carries a `CharacterControllerComponent`.
- Possessing the entity that is already possessed is a no-op; possessing a new entity while another one is possessed first calls `UnPossess()` on the old one.
- The protected hooks `OnPossess(Entity)` / `OnUnPossess(Entity)` let derived controllers react (input wiring, FSM state change, etc.) without duplicating the capture and restore logic of the `ControlMode`.
- If the entity has no `CharacterControllerComponent`, possession only sets `Controller.Pawn` and touches no component.

## Local multiplayer

`World.InitializePlayerControllers()` (which does nothing when `PlayerStartupSettings.DefaultPawnAssetId` is `Guid.Empty`) loops over the player indices declared by the [`PlayerStartComponent`](../../CasaEngine/Framework/Scene/Entities/Components/PlayerStartComponent.cs)s of the world (`PlayerStartComponent.PlayerIndex`, serialized under the JSON key `player_index`):

1. `CollectLocalPlayerIndices` collects the distinct `PlayerIndex` values among the `PlayerStartComponent`s of the world, sorted, or `[PlayerIndex.One]` if no `PlayerStartComponent` declares one (single-player fallback);
2. for each index, a pawn is spawned (`SpawnEntity<Entity>(PlayerStartupSettings.DefaultPawnAssetId)`), then a `PlayerController` is created and associated with it through `CreateLocalPlayerController`;
3. `CreateLocalPlayerController` creates the `PlayerController` (the `PlayerController` class of the engine, or the class named by `PlayerStartupSettings.PlayerControllerClass`, JSON key `player_controller_class`, when it is set), sets `Player = new LocalPlayer { ControllerId = playerIndex }`, calls `Possess(pawn)`, wires `PlayerInput` when a `Game.InputComponent` exists, then places the pawn on the `PlayerStartComponent` that matches the index (`FindPlayerStart`) if there is one.

Each spawned pawn has its own `Entity.Id`: `World.SpawnEntity<T>(Guid)` loads a copy of the asset (`AssetContentManager.LoadCopy`) then calls `Clone()`, whose copy constructor generates a new `Id` (`ObjectBase(ObjectBase)`), so several players spawned from the same `DefaultPawnAssetId` do not share the `Id` of the source asset.

The view and UI assignment per player (`GameManager.SyncPlayerViewAssignments`, `PlayerController.AssignedViewId`/`UIView`) works for N players: `LocalPlayer.ControllerId` (the `PlayerIndex`) is the key shared by the spawn described here and the view and input routing.

## Controllers made by the game

`World.AddPlayerController`, `RemovePlayerController` and `ClearPlayerControllers` are public. A game that spawns its pawn in code uses them, usually from `GameInstance.OnWorldLoaded` ([game-instance.md](game-instance.md)):

```csharp
_controller = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One } };
world.AddPlayerController(_controller);
```

- Set `Player` before the call: it gives the player whose input the controller receives. The same controller added twice throws an `InvalidOperationException`.
- In the current world the controller also receives a view of the game. Added before the world loads, it is connected when the world loads.
- The pawn is up to the caller (`Possess`). The controllers of the default pawn are created all the same.
- `RemovePlayerController` releases the pawn, which stays in the world, the input and the view; it returns false for a controller that is not in the world. `ClearPlayerControllers` does the same for all.

## Serialization

`PlayerStartComponent.PlayerIndex` is read from the JSON key `player_index` if present (`element.ContainsKey("player_index")`); otherwise the default value `PlayerIndex.One` applies. The value is cast to `PlayerIndex` without a range check (D5, see [Limitations](#limitations)). `PlayerStartupSettings.DefaultPawnAssetId` uses the key `default_pawn_asset_id`; the collision profile `"Pawn"` (`CollisionProfiles.Pawn`) is independent of possession.

## Tests

- [`CasaEngine.Tests/Gameplay/ControllerPossessionTests.cs`](../../CasaEngine.Tests/Gameplay/ControllerPossessionTests.cs) (8 tests): `Possess`/`UnPossess`, capture and restore of the `ControlMode`, change of pawn, no-op re-possession, entity without a `CharacterControllerComponent`, null argument.
- [`CasaEngine.Tests/Gameplay/LocalMultiplayerTests.cs`](../../CasaEngine.Tests/Gameplay/LocalMultiplayerTests.cs) (11 tests): `CollectLocalPlayerIndices`, `FindPlayerStart`, `CreateLocalPlayerController`, single-player fallback.

## Limitations

- No automatic join or leave: the engine creates the `PlayerController`s once, when the world loads. A game adds and removes players itself (see [Controllers made by the game](#controllers-made-by-the-game)).
- No device to player pairing: `PlayerIndex` is set by `PlayerStartComponent`/`LocalPlayer`, and nothing dynamically links a detected gamepad or keyboard to a player index.
- No `ControlRotation`: unlike the original Unreal model, nothing separates the aim from the orientation of the possessed body.
- `AIController` stays minimal: it applies `CharacterControlMode.AI` on possession but still has no decision logic (no AI brain); navigation and steering stay in dedicated components (`CharacterControllerNavigationDriverComponent`, `CharacterControllerSteeringBridgeComponent`).
- **Player controllers are not emptied (D13).** `World.Clear` does not empty `World.PlayerControllers` and does not call `UnPossess`; `World.ClearPlayerControllers` does both, and the game calls it. After a `Clear`, the list keeps controllers whose pawn is destroyed, and a second `LoadContent` on the same object adds new ones. `GameManager` loads a new copy of each world, so the case arises only when a world is reused after `Clear`. See [the review](../audits/retrodoc-review-world-and-entities.md), D13.
- **Unchecked `player_index` (D5).** `PlayerStartComponent.Load` casts the integer to `PlayerIndex` without a range check, so a corrupted value gives an index that is not a member of the enum. See [the review](../audits/retrodoc-review-world-and-entities.md), D5.

Origin: [docs/audits/analysis-possession-gameplay-framework.md](../audits/analysis-possession-gameplay-framework.md), points 2, 4, 5 and 6 of the recommendations.
