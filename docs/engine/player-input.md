# PlayerInput in CasaEngine

> **Status:** Implemented
> **Verified against:** `7bb760f7`; sections "Actions of each player" and "Reading an action": `921f4a6b5`; `TryConsumeAction` and the input sequences: `c1026d33a` and the change that follows it
> **Verification:** code, build, tests, manual check missing
> **Summary:** `PlayerInput` is the per-player input facade that gates gameplay reads of keyboard, mouse, gamepad and input mappings behind input enabling, per-view routing and UI capture; an analog action or half axis can rescale the raw stick through an axial or radial `axis_dead_zone`.
> **Code:** `CasaEngine/Framework/Input/PlayerInput.cs`, `PlayerController.Input`, `World.CreateLocalPlayerController`, `CasaEngine/Framework/Input/PlayerInputMappings.cs`, `CasaEngine/Framework/Input/AxisDeadZone.cs`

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

### Reading an action

| Member | Gives |
|---|---|
| `IsActionPressed(name)` | `true` while the action is pressed |
| `IsActionJustPressed(name)` | `true` on the update the action becomes pressed |
| `GetActionValue(name)` | the value of an analog action, 0 for another |
| `GetButtonState(name)` | the three together, in a new object at each call |
| `TryConsumeAction(name, withinSeconds)` | `true` once for a press at most that old, which it takes; actions and sequences of the player mapping only |

Only `GetButtonState` allocates: use the others in an update. The first four read the same thing, chosen in this order: the action in the copy of the player (next section), the [input sequence](input-sequences.md) of that copy, then the action of the shared `InputMappingManager`. An example of a shared action is `ScriptSign.OnHit` in `Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs`.

## Actions of each player

The key `PlayerInputMapping` of the project file names (name or id) one `.buttonsMapping` asset that holds the gameplay actions ([ADR-0398](../decisions/0398-each-player-has-rebindable-copies-of-the-input-mapping.md)):

```json
"PlayerInputMapping": "game-mapping"
```

- The engine loads one copy for each of the four players and reads it on the gamepad of that player; the `game_pad_number` of the file is not used. Two players can then read the same action, `Attack` for example, each on its own pad.
- The copies are loaded at startup, before the first world. The editor loads them at the start of a play session and forgets them at its end. A name that is not a buttons mapping of the project stops the game, and refuses Play with a line in the log.
- Without the key nothing changes: every player reads the shared list that code fills with `InputMappingManager.AddInputMapping`.
- An action that is in both is read in the copy of the player, and the log warns once for each time it is added.
- The copies are `InputComponent.PlayerInputMappings`. The user interface keeps its own copy of its own mapping (`UIInputMapping`).

To let a player exchange the buttons of some actions, declare a setting of the type `input_bindings`: see [user-settings.md](user-settings.md#buttons-of-a-player).

`IsKeyPressed`, `IsKeyJustPressed` and `IsKeyReleased` read the key by letter. They do not translate it to the active keyboard layout, which only mappings do ([ADR-0096](../decisions/0096-keyboard-bindings-are-key-positions.md)).

## Availability rules

| Source | Gate 1 (`IsInputEnable`) | Gate 2 (view routing) | Gate 3 (UI capture) |
|---|:---:|:---:|:---:|
| Keyboard | yes | yes | yes (keyboard) |
| Mouse | yes | yes | yes (mouse) |
| Gamepad | yes | no | no |
| Actions (`GetButtonState`, `IsActionPressed`, `IsActionJustPressed`, `GetActionValue`, `TryConsumeAction`) | yes | through the keyboard | through the keyboard, unless a gamepad is connected (see Limitations) |

## Limitations

- **Mixed keyboard and gamepad mapping (V1).** `GetButtonState(name)` returns a neutral state only when the keyboard is unavailable **and** no gamepad is connected for this player. A mapping that has both a key and a button can therefore read its keyboard side while the UI holds the keyboard, as soon as a pad is connected (D3). The class comment calls this a V1 limitation. [ADR-0027](../decisions/0027-possession-and-per-player-input.md) says the facade returns "nothing" when the UI captures the keyboard; the code and the ADR disagree here. See [the review](../audits/retrodoc-review-input.md).
- **An action of the shared list is not per player (D2).** Every player gets the same state, on the pad of the mapping's own `GamePadNumber`. Name a `PlayerInputMapping` to give each player its own. Even then the keyboard is shared: a key of an action presses it for every player.
- **`GetButtonState` allocates (D4).** Each call returns a new `ButtonState` object. `IsActionPressed`, `IsActionJustPressed` and `GetActionValue` do not allocate.
- **Reading an unknown action throws** (`InvalidOperationException`). It does not throw when the gates return a neutral state first.
- **Controllers created by hand.** A `PlayerController` created outside `World.CreateLocalPlayerController` has no `Input`; the caller builds `PlayerInput` itself.

## Axis dead zone of an analog action

An analog entry of a `.buttonsMapping` (`"button_behavior": "AnalogInput"`), and a half axis of its `additional_bindings`, can take the optional object `axis_dead_zone` (ADR-0342):

```json
"axis_dead_zone": { "shape": "Radial", "lower": 0.2, "upper": 0.9 }
```

- **What it does.** Below `lower` the value is 0, from `upper` it is 1, in between it is rescaled linearly from 0 to 1; the sign is kept. `Axial` rescales the axis alone. `Radial` rescales the length of the whole stick of the axis (`LeftStickX` with `LeftStickY`) and keeps its direction, then returns the component of the entry's axis, so a stick pushed on a diagonal passes the dead zone as soon as its length does.
- **Which value it reads.** With the key, the axis is read raw, as MonoGame gives it with `GamePadDeadZone.None` (`GamePad.RawState`, `RawLeftStick`, `RawRightStick`, `RawLeftTrigger`, `RawRightTrigger`), so MonoGame's own dead zone does not add to it. Without the key, nothing changes: the entry reads the filtered state as before, and the raw state is not read at all. The raw state is read on demand, once per update.
- **Order.** Raw value, then `axis_dead_zone`, then `invert`, then the thresholds. For an analog entry, `Value` is the rescaled, inverted value and `Pressed` is `Value >= dead_zone`. For a half axis, the binding is pressed when the rescaled, inverted value reaches `dead_zone`, and once held it is released below `dead_zone * release_threshold` (ADR-0338): both thresholds apply to the rescaled value.
- **`dead_zone` is a press threshold.** Despite its name, `dead_zone` does not change `Value`; it only says from which value the entry or the half axis counts as pressed. `axis_dead_zone` is what changes the value.
- **Validation.** `shape` (`Axial` or `Radial`), `lower` and `upper` are required, with `0 <= lower < upper <= 1`. The key is refused on `MouseX`, `MouseY` and `MouseWheel`, `Triggers` (the right trigger minus the left one) accepts `Axial` only, and it is refused on an entry that is not `AnalogInput` and on a key or button binding. The error names the entry and the faulty key, such as `additional_bindings[0].axis_dead_zone.shape`.
- **Saving.** The editor writes the object only when it is set.
- **In code.** `InputMapping.AxisDeadZone`, `InputBinding.AxisDeadZone` and `InputBinding.ForHalfAxis(axis, invert, deadZone, releaseThreshold, axisDeadZone)`; `AxisDeadZone` is immutable, and its computations do not allocate.
- **Demo.** `PlayerInputDemo` draws the left stick raw, then through the actions `PlayerInput.AxialX/Y` and `PlayerInput.RadialX/Y` of `CasaEngine.Demos/Content/demos-input.buttonsMapping`, both with `lower` 0.2 and `upper` 0.9.

Limits:

- There is no 2D action: a radial dead zone is set on each of the two entries of a stick, which should give them the same thresholds.
- There is no project-wide dead zone, and no editor field for it.

## Tests

[`CasaEngine.Tests/Input/PlayerInputTests.cs`](../../CasaEngine.Tests/Input/PlayerInputTests.cs) has 7 tests of the gates: input disabled, no router, fallback context, context routed to another view, keyboard captured by the UI, pointer over the UI, and `PlayerIndex` resolution. The axis dead zone: [`AxisDeadZoneTests.cs`](../../CasaEngine.Tests/Input/AxisDeadZoneTests.cs) and [`GamePadRawStateTests.cs`](../../CasaEngine.Tests/Input/GamePadRawStateTests.cs).

Origin: [docs/audits/analysis-possession-gameplay-framework.md](../audits/analysis-possession-gameplay-framework.md), recommendation 3. Possession and local multiplayer: [gameplay-possession.md](gameplay-possession.md).
