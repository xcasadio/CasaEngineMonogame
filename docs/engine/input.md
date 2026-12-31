# Input

> **Status:** Implemented
> **Verified against:** `fef8d7e74`; the wheel delta at a change of target against `25fc167ba`; the mouse of an inactive window against `85f5dc890`, checked by hand by the author on 2026-12-25 (the rest of the page was not); the errors of a wrong entry against `e249e3dc2 + this change`; the UI capture in the actions of a player against `ba60bd643 + this change`; the removal of `Axis` and `AxisManager` and the speed of the mouse axes against `c8eb3e76f + this change`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How a game reads the keyboard, the mouse and the gamepads: the per-frame window snapshot, the device managers of `InputComponent`, named actions (`InputMapping`, the `.buttonsMapping` asset), key positions on every keyboard layout, the per-view `InputRouter`, and the `PlayerInput` facade that gameplay code reads through.
> **Code:** `CasaEngine/Engine/Input/` (`KeyboardManager`, `MouseManager`, `GamePadManager`, `GamePad`, `KeyButton`, `InputDevices`, `ButtonBehaviors`, `AnalogAxis`, `MouseButtons`, `ButtonState`, `Providers/`), `CasaEngine/Framework/Input/` (`InputComponent`, `InputMappingManager`, `InputMapping`, `ButtonsMapping`, `InputRouter`, `ViewInputContext`, `InputRoutingState`, `PlayerInput`, `KeyboardLayout`, `IWindowInputSource`, `FrameCachedWindowInputSource`, `MonoGameWindowInputSource`, `InactiveWindowMouseFilter`, `ProjectedMouseInputSource`), `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine/Framework/Gameplay/PlayerController.cs`

The defects quoted below (D numbers) come from the review [retrodoc-review-input.md](../audits/retrodoc-review-input.md). Each one was read again in the code for this document, and nothing is corrected by it. No OpenSpec spec covers this system. How the pieces fit inside is in the architecture document [input.md](../architecture/input.md). The `PlayerInput` facade has its own page, [player-input.md](player-input.md), which this page does not repeat.

## Objective

A game reads its input in three layers.

1. **Devices.** `InputComponent` owns one `KeyboardManager`, one `MouseManager` and one `GamePadManager` (four pads). They are refreshed once per frame and tell what is held and what went down on this frame.
2. **Actions.** A named action (`"Jump"`, `"Action"`) is an `InputMapping`: a key plus a second key or a button. Mappings live in the `InputMappingManager` of the component. A `.buttonsMapping` asset is a list of them.
3. **Players.** `PlayerController.Input` is a `PlayerInput`, the object gameplay code reads. It answers "nothing" when the player's input is disabled, when the UI holds the keyboard or the pointer, or when the frame's input belongs to another view.

## Concepts

- **Window input snapshot.** `WindowInputSnapshot` (`CasaEngine/Framework/Input/IWindowInputSource.cs`) is one keyboard state and one mouse state with a frame id. An `IWindowInputSource` gives it. The game wraps a `MonoGameWindowInputSource` in a `FrameCachedWindowInputSource`, which takes one snapshot per frame and gives the same one to every reader of that frame.
- **Device managers.** `KeyboardManager`, `MouseManager` and `GamePadManager` (`CasaEngine/Engine/Input/`) keep the current and the previous state of their device. `KeyboardManager.IsKeyJustPressed(key)` is the frame a key goes down; `MouseManager.LeftButtonJustPressed` and `GamePad.ButtonJustPressed(button)` are the same for the mouse and a pad.
- **`KeyButton`.** One binding: a device (`InputDevices`: `NoDevice`, `Keyboard`, `GamePad`, `Mouse`, `AnyKey`) and the key, pad button or mouse button for that device. `new KeyButton(Keys.W)`, `new KeyButton(Buttons.A)` and `new KeyButton(MouseButtons.LeftButton)` build one.
- **`InputMapping`.** A named action: `KeyButton` and `AlternativeKeyButton` (digital: pressed when either is), or an analog axis (`AnalogAxis`: mouse X, Y, wheel, the four stick axes, triggers) with `Invert` and `DeadZone` (0.75 by default). It exposes `Pressed`, `PressedPreviousFrame` and `Value`.
- **`ButtonsMapping`.** The asset: a list of `InputMapping` in `Buttons`, plus the two repeat delays of the UI navigation (`RepeatInitialDelayMs`, `RepeatIntervalMs`, [ADR-0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md)). It has the file extension `.buttonsMapping` and the catalog type `buttonsmapping`.
- **Key positions.** A keyboard key written in a mapping names a position on a US QWERTY keyboard. `KeyButton.KeyOnLayout()` gives the key the active layout puts there: W reads as Z on AZERTY ([ADR-0096](../decisions/0096-keyboard-bindings-are-key-positions.md)).
- **`InputRouter`.** It decides which view the frame's input belongs to (modal UI, engine capture, UI pointer capture, view under the pointer, keyboard focus, then a fallback source) and builds a `ViewInputContext` for it. It also answers whether the UI of a view holds the keyboard or the pointer. The UI holds the keyboard while a control has the focus, except one that the scrolling of a `ScrollViewer` took out of view: the game then reads the keys again, save on a frame where the UI acted on a navigation input. The wheel delta of that context counts only what was turned while the view, or the fallback source, stayed the target: a target that comes back receives zero on its first frame.
- **`PlayerInput`.** The per-player facade, see [player-input.md](player-input.md).

## Features

- One snapshot per frame for every reader (`FrameCachedWindowInputSource`), with the text typed and the files dropped on the window queued for the UI (`IWindowTextInputSource`, `IWindowFileDropSource`).
- The keyboard is empty while the game window is inactive (`MonoGameWindowInputSource`, `suppressKeyboardWhenInactive`, true by default). The mouse is not suppressed.
- Keys reported by the window's `KeyDown` and `KeyUp` events are added to the polled keyboard state until their `KeyUp`.
- Four gamepads, one `GamePad` per `PlayerIndex`, with a dead-zone mode (`GamePadDeadZone`, default `IndependentAxes`) and `SetVibration`.
- Named actions, digital or analog, loaded from a `.buttonsMapping` file or built in code, updated once per frame by `InputComponent`.
- A mapping of the device `AnyKey` that is true on the frame any key goes down, except Shift, Control, Alt and Windows alone, and nothing while Alt or Windows is held (`KeyboardManager.IsAnyKeyJustPressed`).
- Keyboard bindings by position, on any layout (`KeyboardLayout`, Windows only; elsewhere the keys are read as on QWERTY, with a warning logged).
- Per-view routing and a view-local mouse position, for the editor viewports only (see the limitations). In a game with a buffered virtual-resolution view ([ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md)), the mouse position that gameplay reads through `PlayerInput` stays in window pixels; only the UI receives virtual pixels (`ViewRenderHost`).
- Player-to-view assignment (`InputRouter.AssignPlayer`, done by `GameManager.SyncPlayerViewAssignments`).
- A press of `Submit` used by a non-modal dialogue box is hidden from the game until its release ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)): `InputComponent` takes it out of the managers and the mappings, on the keyboard and on the gamepad. An `ExitOnInput` action bound to the same key does not see it either. A press that no screen uses is not hidden, nor is a click. Any screen written in code can ask for it with `IUIScreenSubmitHandler.HidesSubmitFromGame`.
- The per-player gates of `PlayerInput` ([ADR-0027](../decisions/0027-possession-and-per-player-input.md)).
- Mouse projection into another space for UI shown in the world (`ProjectedMouseInputSource`; the `WorldSpaceUIDemo` is the one user found).

## Prerequisites

- A `CasaEngineGame`. It creates the `InputComponent`, the `InputRouter` and the window source in `Initialize` (`CasaEngineGame.cs`). Without a game (a test, a headless preview) there is no `InputComponent`, and `PlayerController.Input` stays null.
- Optional: a project that names a UI mapping (`ProjectSettings.UIInputMapping`, the asset name or id of a `.buttonsMapping` of the catalog) for UI navigation, and a `.buttonsMapping` asset for any other action set.
- Nothing registers the mappings of a `.buttonsMapping` into the `InputMappingManager` for you. The engine loads the UI mapping (`CasaEngineGame.LoadUIInputMapping`, read by `UINavigationInput`) and the mapping an `ExitOnInput` cutscene action names. Any other action set is registered by the game's own code, as `DemoInput.Load` does.

## Configuration

### `.buttonsMapping`

The loader is `ButtonsMapping.Load`, the writer `EditorAssetJsonSerializer.SaveButtonsMapping`. Real files: `Projects/RPGDemo/buttonsMapping.buttonsMapping`, `Projects/PixelUiSample/ui-input.buttonsMapping`.

```json
{
  "id": "90f95427-c427-4c9a-bc21-a357ece175cd",
  "name": "ui-input",
  "buttons": [
    {
      "id": "d589f4f5-9c2a-4ca1-9d38-bf8fd787dbe2",
      "name": "Submit",
      "game_pad_number": "One",
      "button_behavior": "DigitalInput",
      "analog_axis": "MouseX",
      "invert": false,
      "dead_zone": 0.75,
      "key_button": { "key": "Z", "game_pad_button": "None", "mouse_button": "LeftButton", "input_device": "Keyboard" },
      "alternative_key_button": { "key": "None", "game_pad_button": "A", "mouse_button": "LeftButton", "input_device": "GamePad" }
    }
  ],
  "repeat_initial_delay_ms": 300,
  "repeat_interval_ms": 150
}
```

The example is `Projects/PixelUiSample/ui-input.buttonsMapping` reduced to its first entry (the other entries are cut, and the two `key_button` objects are written on one line each). The two repeat keys are the ones of that file.

| Key | Meaning |
|---|---|
| `id`, `name` (file and each entry) | `ObjectBase` identity. `name` is the action name that code reads. |
| `game_pad_number` | The pad (`One` to `Four`, `PlayerIndex`) the mapping reads for its pad bindings and sticks. |
| `button_behavior` | `DigitalInput` or `AnalogInput`. |
| `analog_axis` | `MouseX`, `MouseY`, `MouseWheel`, `LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY`, `Triggers`. Read only for an analog mapping. |
| `invert`, `dead_zone` | Analog only: the value is negated when `invert`; the mapping is pressed when the value is at least `dead_zone`. On `MouseX` and `MouseY`, `dead_zone` is the movement over 1/60 s ([ADR-0589](../decisions/0589-sixty-updates-per-second-is-the-reference-of-per-update-settings.md)). |
| `key_button`, `alternative_key_button` | A `KeyButton`: `input_device` (`NoDevice`, `Keyboard`, `GamePad`, `Mouse`, `AnyKey`) and `key`, `game_pad_button`, `mouse_button`. Only the field of the chosen device is read. |
| `repeat_initial_delay_ms`, `repeat_interval_ms` | Optional integers. Read by the UI navigation only. A value that is not a JSON integer fails the load and names the key. |

Enum values are read case-insensitively by name. Every key of an entry is required: the loader does not give a default to a missing key (see Common errors). The writer writes every key of every entry, and writes the two repeat keys only when they are set.

### Project setting

`UIInputMapping` in the project file names the mapping the UI navigation reads. It is an empty string by default; the game then builds no UI navigation (`CasaEngineGame.LoadUIInputMapping`, `UIRoot`). The navigation itself (`UINavigationInput`) belongs to the UI system and is not described here; see [ADR-0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md).

## Required components

- `InputComponent` is a MonoGame `GameComponent`, not an entity component. `CasaEngineGame` creates it and adds it to `Components`; read it with `game.InputComponent` or `world.Game.InputComponent`.
- `PlayerController.Input` is created by `World.CreateLocalPlayerController` when the world has a game, see [player-input.md](player-input.md).
- Entities need no input component. Gameplay code (a script, a controller) reads the devices through the player's `PlayerInput`, or the mappings through the `InputMappingManager`.

## Visible lifecycle

1. **Start.** `CasaEngineGame.Initialize` creates the `InputComponent`, then an `InputRouter` for the view manager, then a `MonoGameWindowInputSource` (unless the runtime context already has a source) wrapped in a `FrameCachedWindowInputSource`, and registers it as the router's fallback source.
2. **Each frame**, in `CasaEngineGame.Update`:
   1. the frame's snapshot is taken (`FrameCachedWindowInputSource.CaptureFrameInput`);
   2. every view's UI and the window UI update, so their capture state is fresh;
   3. the world updates (`GameManager.UpdateWorld`): scripts and controllers run here;
   4. the game components update; `InputComponent` is one of them (`ComponentUpdateOrder.Input`). It routes the snapshot, updates the three managers, then updates every mapping.
   While the simulation is paused (`CasaEngineGame.SimulationClock`), the managers get their own last state again: nothing is just pressed and what is held stays held; the interfaces of the game views and of the window receive no event. A step reads the real state and compares it with the last simulated frame. The mouse position and wheel start again from where they are on the first simulated frame, so a pause makes no movement. The rumble started with `GamePad.SetVibration` stops while paused and starts again after; a vibration sent to MonoGame directly goes on. `InputComponent.CurrentViewInputContext` is still computed from the real devices. While the free camera of the debug tools is on or their menu takes them, the game sees the keyboard and the mouse at rest ([debug-tools.md](debug-tools.md)); the gamepads stay with it.
3. **Consequence.** Because `InputComponent.Update` comes after the world update in this method, what a script reads in `World.Update` of frame N is the state computed by the `InputComponent` update of frame N-1. Collision callbacks (`OnHit`, and `OnHitEnded` for a contact that ends) run from `PhysicsSystemComponent`, whose order (`Physics`) comes after `Input`, so they read the state of frame N. An `OnHitEnded` caused by removing or disabling a collider (`PhysicsBaseComponent.DestroyPhysicsObject` calls `PhysicsWorld.ClearCollisionDataFrom`) runs from the caller, for example a script during `World.Update`, and can read the state of frame N-1. This follows from the order of the calls in `CasaEngineGame.Update`; it was not measured at run time. The UI capture flags that `PlayerInput` tests (`IsKeyboardCapturedByUI`, `IsMouseHandledByUI`) are the ones of the current frame.
4. **World change.** Mappings added to the `InputMappingManager` stay when a world is replaced: the manager belongs to the game. A script that adds mappings at the start of play removes them at the end of play (`ScriptSign.OnBeginPlay`, `OnEndPlay`).

## C# usage

Examples come from code that compiles in the solution. Namespaces: `CasaEngine.Framework.Input` (`InputComponent`, `InputMapping`, `InputMappingManager`, `ButtonsMapping`, `PlayerInput`, `KeyboardLayout`), `CasaEngine.Engine.Input` (`KeyButton`, `ButtonBehaviors`, `InputDevices`, the managers).

### Load a `.buttonsMapping` and register its actions

From `DemoInput.Load` in `CasaEngine.Demos/DemoInput.cs`:

```csharp
AssetInfo asset = AssetCatalog.GetByFileName(MappingFileName)
    ?? throw new InvalidOperationException($"Demo input: '{MappingFileName}' is missing from Content/AssetInfos.json.");

ButtonsMapping mapping = game.AssetContentManager.LoadCopy<ButtonsMapping>(asset.Id);
InputMappingManager manager = game.InputComponent.InputMappingManager;
for (int i = 0; i < mapping.Buttons.Count; i++)
{
    if (manager.Contains(mapping.Buttons[i].Name))
    {
        throw new InvalidOperationException($"Demo input: the action '{mapping.Buttons[i].Name}' is declared twice in '{MappingFileName}'.");
    }

    manager.AddInputMapping(mapping.Buttons[i]);
}
```

`LoadCopy` gives the game its own copy ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)). `Contains` is there because `AddInputMapping` does not check for a duplicate name.

### Build an action in code

From `ScriptSign.AddInputMapping` in `Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs`:

```csharp
var inputMapping = new InputMapping();
inputMapping.Name = name;
inputMapping.KeyButton = new KeyButton(key);
inputMapping.AlternativeKeyButton = new KeyButton(button);
inputMapping.ButtonBehavior = ButtonBehaviors.DigitalInput;
_inputComponent.InputMappingManager.AddInputMapping(inputMapping);
```

Both `KeyButton` and `AlternativeKeyButton` must be set: an unset one throws on every update (see Common errors, D12). A binding that is not needed is `new KeyButton()`, whose device is `NoDevice`.

### Read an action through the player

From `ScriptSign.OnHit` in the same file:

```csharp
var actionPressed = playerController.Input != null
    ? playerController.Input.GetButtonState("Action").IsKeyPressed
    : _inputComponent.InputMappingManager.GetButtonState("Action").IsKeyPressed;
```

`GetButtonState` returns `IsKeyPressed`, `IsKeyJustPressed` and `Value` (`Engine.Input.ButtonState`). `Value` is the raw axis value of an analog mapping and stays 0 for a digital mapping, because only the analog branch of `InputMapping.Update` sets it.

### Read the devices through the gates

From `PlayerInputDemo.Update` in `CasaEngine.Demos/Demos/PlayerInputDemo.cs`:

```csharp
bool keyboardOpen = _input.IsKeyboardAvailable;
bool gamePadOpen = _input.IsGamePadAvailable && _input.IsGamePadConnected;
```

The demo reads the two flags once per frame, then reads the mappings of its own action file device by device. Its own comment says it avoids `PlayerInput.GetButtonState` because that method returns a new object at each call (D4).

### Read a UI mapping or a mapping outside the game

`CutsceneInputWatch` (`CasaEngine/Framework/Cutscenes/CutsceneInputWatch.cs`) is the model for a mapping set that must not collide with the game's: it owns an `InputMappingManager`, adds the mappings it watches, and updates it each frame from the managers it was given.

**Moving from the earlier API.** `InputMappingManager.Update` now takes the elapsed time of the frame in seconds as its fourth argument, the unscaled time (`Update(keyboard, mouse, pads, elapsedSeconds)`), so that a mouse axis is pressed by its speed. `Axis` and `AxisManager` are removed; an analog `InputMapping` reads the same devices.

## Verified examples

- The four snippets above are read from code that is built in `CasaEngine.MonoGame.sln` (`CasaEngine.Demos`, `Projects/CasaEngine.RPGDemo`). They were not run for this document: no demo was launched.
- Tests that ran (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Input"`, 100 passed, 0 failed):
  - `PlayerInputTests`: the gates of `PlayerInput` (7 tests);
  - `InputRouterTests`: routing priority, local pointer, UI arbitration, wheel at a change of target (11 tests);
  - `ButtonsMappingAssetLoaderTests`: the real RPG demo file, the catalog path, the repeat fields;
  - `KeyPositionBindingTests` and `KeyboardLayoutTests`: key positions on a simulated AZERTY layout;
  - `AnyKeyInputTests`, `MouseManagerTests`, `BufferedPointerTests`, `InputMappingManagerContainsTests`.
- A second run (`--filter "FullyQualifiedName~DemoInputConfigurationTests|FullyQualifiedName~ScriptSignInputMappingTests|FullyQualifiedName~ExitOnInputCutsceneActionTests|FullyQualifiedName~ProjectSettingsUIInputMappingTests"`) passed 54 tests, 0 failed. These test the demo file, the sign script, the `ExitOnInput` action and the project setting.

## Editor integration

The editor has no panel for the input system. This review found three links:

- The editor saves `.buttonsMapping` assets (`EditorAssetJsonSerializer.SaveButtonsMapping`) and counts the extension among the engine asset extensions of the asset preview (`AssetPreviewClassifier.EngineAssetExtensions`). No dedicated editor for the asset was found.
- Each editor world viewport registers its own input source with the router (`WorldViewportPanel.RegisterViewportInput`) and takes the keyboard focus and the input capture when it is used. The routing is described in [../editor/editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md).
- Cutscene `ExitOnInput` actions name a buttons mapping and its entries.

No editor guide was written for the input system; nothing was opened in the editor for this document.

## Constraints

- The mouse belongs to the focused window (ADR-0493). While the game or the editor has no focus, the pointer stays where it was, no button is down and the wheel does not turn, even over the visible part of the window; a button held when the focus goes reads as released. Files dropped from another program are the one exception: the pointer is given where the drop happened, with no button. The click that gives the focus back still acts, one frame later, and `MouseManager` reports the jump of the pointer on the frame before it.
- Read gameplay input through `PlayerInput`. Reading `InputComponent.KeyboardManager` and the other managers directly skips the three gates of the facade (input enabled, routed view, UI capture).
- Action names are matched exactly (ordinal) and the first mapping with the name wins. Keep names unique: `AddInputMapping` does not check.
- Keyboard bindings of a mapping are key positions on a US QWERTY keyboard (ADR-0096). `PlayerInput.IsKeyPressed`, `IsKeyJustPressed` and `IsKeyReleased` read the key by letter and do not translate it, as the ADR states. The layout is read once, the first time a key is looked up; a layout changed while the game runs is not followed.
- An analog mapping is pressed when its value is at least `DeadZone`. A mouse X or Y axis is pressed by the speed of the hand: its movement divided by the elapsed time times 60 is what is compared, so `DeadZone` is the movement over 1/60 s, the same at every frame rate, and the axis is not pressed when no time has passed. The mouse X and Y axes give the movement in pixels since the previous frame, `MouseWheel` gives the wheel change, the stick and trigger axes give the pad value. `Invert` negates before the test, so an inverted axis is pressed when the original value is at most `-DeadZone`.
- A mapping that reads the pad reads the pad named by its own `GamePadNumber`, not the player's pad.
- Mapping state is computed once per frame, in `InputComponent.Update`. Read it any time within a frame; do not call `InputMapping.Update`, which is internal.
- `ProjectSettings.UIInputMapping` and the mapping of an `ExitOnInput` action are resolved by name or id in the asset catalog; a name that is not a `buttonsmapping` asset throws `InvalidOperationException` (`GameManager.FindButtonsMappingAsset`).

## Limitations

- **`PlayerInput.GetButtonState` is not per player (D2).** It goes to the shared `InputMappingManager`, which has no player index. Two players that read the same name get the same answer, and the pad it reads is the mapping's `GamePadNumber`. See [the review](../audits/retrodoc-review-input.md). The pairing of devices to players is left open by ADR-0027.
- **`GetButtonState` allocates (D4).** It returns a new `ButtonState` object on every call and looks the name up once through `PlayerInput`, three times through `InputMappingManager`. See [the review](../audits/retrodoc-review-input.md).
- **Mouse deltas and "just pressed" jump when the routing changes source (D10).** `MouseManager` and `KeyboardManager` compare a frame to the one before, whichever view it came from. A frame with no target gives an empty state; the next routed frame then reports the whole position as a move and every held key as just pressed. The first update also reports the whole position. Analog mouse mappings read these deltas. See [the review](../audits/retrodoc-review-input.md).
- **A modal or captured view without a registered source cuts all input (D11).** `ResolveModalView` and the engine capture do not check that the view has a source. When it has none, `TryDispatchContext` returns false even with a fallback source, and `InputComponent` gives empty states to the managers. The game registers only the fallback source, so a view of the game with modal UI (`HasModalInput`) has no source. `ViewManager.CaptureInput` is called only by the editor, which registers its view. Whether cutting the gameplay under a modal UI is intended is an open question in the review. See [the review](../audits/retrodoc-review-input.md).
- **An `AnyKey` binding is pressed for one frame only (D14).** `KeyButton.IsPressed` reads `IsAnyKeyJustPressed` for this device, so `Pressed` is not true while the key stays held. See [the review](../audits/retrodoc-review-input.md).
- **`MouseButtons` outside the enum are treated differently (D13).** `MouseManager.ButtonJustPressed` throws `ArgumentOutOfRangeException`; `ButtonPressed` reads the X2 button. See [the review](../audits/retrodoc-review-input.md).
- **A null `KeyButton` in a mapping throws on every update (D12).** See Common errors.
- **Code that nothing can reach (D7, D8, D9).** Do not use it; it is not part of the usable system:
  - `InputConfigurations`, `ButtonConfiguration`, `ButtonMapper`, `CommandButton`: an older button configuration with no caller, whose `Update` and `Load` do nothing (D7). Its default table gives the same key to `Forward` and `Right`.
  - `KeyboardManager.KeyToString` and `IsSpecialKey`: no caller, and the quote, comma and period keys return the wrong characters (D8).
  - `Win32WindowInputSource`: a second window source with no instance, which never removes its message hook (D9).

  See [the review](../audits/retrodoc-review-input.md).
- **Per-view routing is only wired by the editor.** In this repository `InputRouter.RegisterViewInput` is called by `WorldViewportPanel` only (found with a text search; a call by reflection or by a loaded script was not looked for). A running game has the fallback source alone, so its input context has an empty view id and every player passes the routing gate. The player-to-view assignment is still made.
- **Not run.** No demo or editor was launched for this document. D10 and the one-frame delay of the Visible lifecycle were read from the code, not reproduced.

## Performance

- Reading the managers, `InputMapping.Pressed` and `Value` allocates nothing. `KeyboardManager.IsAnyKeyJustPressed` and `KeyboardLayout.FromQwertyPosition` are written not to allocate (their comments say so; the code uses a reused buffer and a table built once).
- `PlayerInput.GetButtonState` allocates one object and walks the mapping list once per call (D4). Read an action once per frame, or read `InputMapping.Pressed` and `PressedPreviousFrame` directly, as `DemoInput.WasPressed` does.
- `PlayerInput.IsKeyboardAvailable` and `IsMouseAvailable` do dictionary lookups on each read (`InputRouter.GetRenderViewForPlayer`). Read them once per frame and keep the result, as `PlayerInputDemo` does.
- `MonoGameWindowInputSource` keeps one key array per distinct combination of keys merged from window events, and never frees them (D15). The review did not measure how many combinations a game produces.
- The number of mappings is a linear cost: each is updated every frame, and a lookup by name is a linear search.

## Common errors

- **`InvalidOperationException` "Input: the button named X does not exist."** `GetButtonState`, called with a name that is not registered. Register the mapping first, or test with `InputMappingManager.Contains`.
- **`NullReferenceException` on every frame.** A digital mapping built in code without its two `KeyButton` (`InputMapping.Update` calls both). Set both, with `new KeyButton()` for an unused one (D12).
- **`InvalidOperationException` "No buttons mapping asset 'X' is registered in this project."** The name given to `ProjectSettings.UIInputMapping` or to an `ExitOnInput` action is not a `buttonsmapping` asset of the catalog.
- **`InvalidDataException` naming `repeat_initial_delay_ms` or `repeat_interval_ms`.** The value in the file is not an integer (`ButtonsMapping.ReadOptionalMilliseconds`).
- **`InvalidDataException` "Input mapping entry '<action>': '<key>' is missing" (or "is <value>, which cannot be read").** A key is absent or a value is misspelled in a `.buttonsMapping` entry. The message names the action and the key (`key_button.key`), not the file.
- **`PlayerController.Input` is null.** The controller was created outside `World.CreateLocalPlayerController`, or there is no game. Build the facade yourself: see [player-input.md](player-input.md).
- **Keys that are wrong on AZERTY.** A mapping written for letters of an AZERTY keyboard is now read by position. Write mappings as QWERTY positions (ADR-0096).
- **`InvalidOperationException` "Fallback input source must implement keyboard and mouse state providers."** `InputComponent.SetFallbackInputSource` on a component that has no router, with a source that is not an `IKeyboardStateProvider` and an `IMouseStateProvider`.

## Links

- Architecture: [../architecture/input.md](../architecture/input.md).
- The facade: [player-input.md](player-input.md). Possession and local players: [gameplay-possession.md](gameplay-possession.md).
- Editor routing: [../editor/editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md).
- Review: [../audits/retrodoc-review-input.md](../audits/retrodoc-review-input.md).
- ADR: [0027](../decisions/0027-possession-and-per-player-input.md) (possession and per-player input), [0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md) (UI input mapping), [0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md) (buffered views and virtual pixels), [0096](../decisions/0096-keyboard-bindings-are-key-positions.md) (key positions).
