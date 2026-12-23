# PlayerInput in CasaEngine

> **Status:** Implemented
> **Verified against:** `fef8d7e74`
> **Verification:** code, build, tests, manual check missing
> **Summary:** `PlayerInput` is the per-player input facade that gates gameplay reads of keyboard, mouse, gamepad and input mappings behind input enabling, per-view routing and UI capture.
> **Code:** `CasaEngine/Framework/Input/PlayerInput.cs`, `PlayerController.Input`, `World.CreateLocalPlayerController`

This page is part of the input system. The overall guide is [input.md](input.md); the internals are in [../architecture/input.md](../architecture/input.md). Defects quoted below (D numbers) come from the review [retrodoc-review-input.md](../audits/retrodoc-review-input.md).

## Overview

Gameplay should not read `KeyboardManager`, `MouseManager`, `GamePadManager` or `InputMappingManager` directly: that would bypass the per-view routing (`InputRouter`, used in multi-viewport and editor contexts) and the UI-first arbitration of MGUI (a UI that captures the keyboard or the mouse comes before gameplay).

[`PlayerInput`](../../CasaEngine/Framework/Input/PlayerInput.cs) is a `sealed` facade, one per player, that applies three gates before it returns a value:

1. **`PlayerController.IsInputEnable`** switches everything off (keyboard, mouse, gamepad, mappings) when `false`. It is `true` by default.
2. **Per-view routing** (`InputRouter.CurrentInputContext`), keyboard and mouse only. A read is allowed when the input context of the frame has no view (the shared fallback context, `ViewId.Empty`), or when it belongs to the player's view (`InputRouter.GetRenderViewForPlayer`). It is also allowed when there is no `InputRouter`. When the context has a view and the player has no assigned view, the read is refused.
3. **UI-first arbitration.** For the player's view, `InputRouter.IsKeyboardCapturedByUI` switches the keyboard off and `InputRouter.IsMouseHandledByUI` switches the mouse off. This test comes before gate 2 and applies only when the player has an assigned view.

The gamepad is tied to `PlayerController.PlayerIndex` (taken from `LocalPlayer.ControllerId`) and goes through gate 1 only: there is no per-view routing and no UI capture for the gamepad.

## Wiring

`World.CreateLocalPlayerController`, called by the private `World.InitializePlayerControllers` (which runs when the execution policy sets `InitializePlayerControllers` and returns at once when `PlayerStartupSettings.DefaultPawnAssetId` is empty), creates the facade:

```csharp
playerController.Input = new PlayerInput(playerController, Game.InputComponent);
```

This happens only when a `Game` with an `InputComponent` exists. `PlayerController.Input` can therefore be `null`:

- in a headless or editor-preview context (no `InputComponent`);
- for a `PlayerController` created by hand, outside `CreateLocalPlayerController`.

In those cases the calling code builds the facade with the public constructor, `new PlayerInput(playerController, inputComponent)`. The constructor throws `ArgumentNullException` when either argument is null.

## Usage

Gameplay gets the facade from the `World`, with a manual fallback when it is missing. From `HumanPlayerController.InitializePrivate` in `Projects/CasaEngine.RPGDemo/Controllers/HumanPlayerController.cs`:

```csharp
_playerInput = world.GetPlayerController(Character.Owner)?.Input;
if (_playerInput == null)
{
    var playerController = new PlayerController
    {
        Player = new LocalPlayer { ControllerId = _playerIndex },
    };
    playerController.Possess(Character.Owner);
    _playerInput = new PlayerInput(playerController, world.Game.GetGameComponent<InputComponent>());
}
```

The same file reads the pad and the stick through the facade (`_playerInput.IsGamePadConnected`, `_playerInput.ThumbStickLeft`). From `PlayerInputDemo.Update` in `CasaEngine.Demos/Demos/PlayerInputDemo.cs`, the two availability flags are read once per frame:

```csharp
bool keyboardOpen = _input.IsKeyboardAvailable;
bool gamePadOpen = _input.IsGamePadAvailable && _input.IsGamePadConnected;
```

An action of the `InputMappingManager` is read with `GetButtonState(name)` (`ScriptSign.OnHit` in `Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs`).

`IsKeyPressed`, `IsKeyJustPressed` and `IsKeyReleased` read the key by letter. They do not translate it to the active keyboard layout, which only mappings do ([ADR-0096](../decisions/0096-keyboard-bindings-are-key-positions.md)).

## Availability rules

| Source | Gate 1 (`IsInputEnable`) | Gate 2 (view routing) | Gate 3 (UI capture) |
|---|:---:|:---:|:---:|
| Keyboard | yes | yes | yes (keyboard) |
| Mouse | yes | yes | yes (mouse) |
| Gamepad | yes | no | no |
| Mappings (`GetButtonState`) | yes | through the keyboard | through the keyboard, unless a gamepad is connected (see Limitations) |

## Limitations

- **Mixed keyboard and gamepad mapping (V1).** `GetButtonState(name)` returns a neutral state only when the keyboard is unavailable **and** no gamepad is connected for this player. A mapping that has both a key and a button can therefore read its keyboard side while the UI holds the keyboard, as soon as a pad is connected (D3). The class comment calls this a V1 limitation. [ADR-0027](../decisions/0027-possession-and-per-player-input.md) says the facade returns "nothing" when the UI captures the keyboard; the code and the ADR disagree here. See [the review](../audits/retrodoc-review-input.md).
- **`GetButtonState` is not per player (D2).** It reads the `InputMappingManager` of the `InputComponent`, shared by all players, and the pad a mapping reads is the mapping's own `GamePadNumber`. Two players that ask for the same name get the same state. The pairing of devices to players is open in ADR-0027. See [the review](../audits/retrodoc-review-input.md).
- **`GetButtonState` allocates (D4).** Each call returns a new `ButtonState` object and searches the mapping list three times. `PlayerInputDemo` avoids it for that reason. See [the review](../audits/retrodoc-review-input.md).
- **`GetButtonState` throws for an unknown action name** (`InvalidOperationException`, from `InputMappingManager`). It does not throw when the gates return a neutral state first.
- **Controllers created by hand.** A `PlayerController` created outside `World.CreateLocalPlayerController` has no `Input`; the caller builds `PlayerInput` itself.

## Tests

[`CasaEngine.Tests/Input/PlayerInputTests.cs`](../../CasaEngine.Tests/Input/PlayerInputTests.cs) has 7 tests of the gates: input disabled, no router, fallback context, context routed to another view, keyboard captured by the UI, pointer over the UI, and `PlayerIndex` resolution. They were run for this page (100 tests of the namespace `CasaEngine.Tests.Input` passed, 0 failed). No demo was run.

Origin: [docs/audits/analysis-possession-gameplay-framework.md](../audits/analysis-possession-gameplay-framework.md), recommendation 3. Possession and local multiplayer: [gameplay-possession.md](gameplay-possession.md).
