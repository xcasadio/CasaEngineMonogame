# Input architecture

> **Status:** Implemented
> **Verified against:** `fef8d7e74`; the wheel delta at a change of target against `25fc167ba`; the mouse of an inactive window against `85f5dc890`, checked by hand by the author on 2026-12-25 (the rest of the page was not); the UI capture in the actions of a player against `ba60bd643 + this change`; the removal of `Axis` and `AxisManager` and the speed of the mouse axes against `c8eb3e76f + this change`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How input reaches gameplay and the UI: the window sources and the per-frame snapshot, `InputComponent` and the device managers, the `InputRouter` and its view contexts, UI capture, `PlayerInput` and the button mappings, how a `.buttonsMapping` is loaded, the order inside a frame, and the defects the review found.
> **Code:** `CasaEngine/Engine/Input/`, `CasaEngine/Framework/Input/`, `CasaEngine/Framework/Application/CasaEngineGame.cs` (`Initialize`, `Update`, `LoadUIInputMapping`), `CasaEngine/Framework/Application/GameManager.cs` (`SyncPlayerViewAssignments`, `FindButtonsMappingAsset`), `CasaEngine/Framework/Application/ComponentOrder.cs`, `CasaEngine/Framework/Application/EngineRuntimeContext.cs`, `CasaEngine/Framework/Gameplay/PlayerController.cs`, `CasaEngine/Framework/Scene/World/World.cs` (`CreateLocalPlayerController`), `CasaEngine/Framework/Cutscenes/CutsceneInputWatch.cs`, `CasaEngine/Framework/UI/ViewRenderHost.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`SaveButtonsMapping`), `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`RegisterViewportInput`)

This document describes the input system (S04 of the retrodocumentation audit) as the code stands. The usage side is in the guide [input.md](../engine/input.md) and the facade page [player-input.md](../engine/player-input.md); the editor side of the routing is in [editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md). The defects quoted below come from the review [retrodoc-review-input.md](../audits/retrodoc-review-input.md) (D, X and C numbers); each was read again in the code for this document, and nothing is corrected by it. No OpenSpec spec covers this system.

Out of scope, only named where they touch input: `ViewManager` (`ScreenToView`, `SynchronizeHostStates`, `CaptureInput`, read only for what the router calls), the UI runtime that implements `IUIViewRuntime`, and `UINavigationInput` (reads a `ButtonsMapping`, see ADR-0080).

## Solutions and projects

| Project | What it holds for input |
|---|---|
| `CasaEngine` (`CasaEngine/CasaEngine.csproj`, in both solutions) | All the types: `Engine/Input/` (device managers, `KeyButton`, enums, `Providers/`, `Sequences/ButtonMapper.cs`) and `Framework/Input/` (component, router, mappings, window sources, facade, key layout). The wiring is in `Framework/Application/`. |
| `CasaEngine.EditorServices` (editor solution) | The writer of `.buttonsMapping`: `EditorAssetJsonSerializer.SaveButtonsMapping`, `SaveInputMapping`, `SaveKeyButton`. |
| `CasaEngine.Editor` (editor solution) | The editor registers its viewport views with the router (`WorldViewportPanel`) and owns its own `FrameCachedWindowInputSource` (`GameEditor`). |
| `CasaEngine.Demos` (`CasaEngine.MonoGame.sln`) | `DemoInput` registers a mapping file into the game; `PlayerInputDemo` reads through `PlayerInput`; `WorldSpaceUIDemo` uses `ProjectedMouseInputSource`. |
| `GizmoTool` (editor solution) | Reads the mouse buttons with its own helper (`Gizmo.GetButtonState`), see Patterns in use (C1). |
| `CasaEngine.Tests` | `CasaEngine.Tests/Input/` (10 files, namespace `CasaEngine.Tests.Input`), and tests of the consumers (`UI/DemoInputConfigurationTests.cs`, `UI/UINavigationInputTests.cs`, `RPGDemo/ScriptSignInputMappingTests.cs`, `Cutscenes/ExitOnInputCutsceneActionTests.cs`, `Configuration/ProjectSettingsUIInputMappingTests.cs`). |

`CasaEngine` references the `MGUI` projects (`MGUI.Core`, `MGUI.Shared`, `MGUI.FontStashSharp`, `CasaEngine/CasaEngine.csproj`). The window sources implement `MGUI.Shared.Input.IRawInputSource` and the text and file queues take MGUI's `IKeyboardTextInputSink`.

## Runtime and editor boundary

- The runtime owns every type of the system. The editor adds no type to the input model: it uses `InputRouter.RegisterViewInput`, `SetKeyboardFocus` and `ViewManager.CaptureInput` from `WorldViewportPanel`, and `FrameCachedWindowInputSource.CaptureFrameInput` and `QueueNextSnapshot` from `GameEditor`.
- The editor takes the frame snapshot itself: its `FrameCachedWindowInputSource` is built with `captureAutomatically: false` (`GameEditor.Initialize`) and `CaptureFrameInput` is called from the editor's update (`GameEditor.cs`, "Input.CaptureAndPreview" phase). The game's source captures automatically (`CasaEngineGame.Update`).
- Saving a `.buttonsMapping` is an editor and tooling duty (`EditorAssetJsonSerializer`); loading is runtime (`ButtonsMapping.Load` through `AssetLoader<ButtonsMapping>`, registered in `AssetLoaderRegistry`). The runtime has no writer.
- Per-view routing is used only by the editor. `RegisterViewInput` has one caller in the repository, `WorldViewportPanel.RegisterViewportInput`; the game registers only a fallback source (see Entry points).

## Dependencies

Depends on:

- MonoGame input (`Keyboard`, `Mouse`, `GamePad` state types, `GameWindow` events), through the `Providers/` wrappers and `MonoGameWindowInputSource`.
- `ViewManager`, `RenderView`, `ViewId`, `VirtualResolutionPresenter`, `IViewScreenBoundsHost` (`CasaEngine/Framework/Rendering/`) for routing and local coordinates.
- `IUIViewRuntime` and `UIViewInputState` (`CasaEngine/Framework/UI/`): the router reads `view.UIView.InputState` (`IsPointerOverUI`, `IsPointerCaptured`, `IsKeyboardCaptured`, `HasModalInput`).
- `PlayerController` (`CasaEngine/Framework/Gameplay/`) for `PlayerIndex` and `IsInputEnable`.
- `ObjectBase` (`CasaEngine/Framework/Common/ObjectBase.cs`) and `JsonHelper` (`CasaEngine/Core/Serialization/`) for the file format.
- `Logs` (`CasaEngine/Core/Logging`) for the layout warnings of `KeyboardLayout`.

Depended on by (callers found with `rg` on `*.cs`; a caller through reflection or a loaded script would not appear):

- `CasaEngineGame` (creates the component, router and source), `GameManager` (`SyncPlayerViewAssignments`), `World.CreateLocalPlayerController`.
- `UINavigationInput` and `UIRoot` (the UI mapping and `KeyOnLayout`), `ViewportCameraNavigation` and the demos (`KeyboardLayout`), `ScriptArcBallCamera` (the router's UI arbitration), `CutsceneInputWatch` and `CutsceneActionCoroutineFactory` (`ExitOnInput`), `ViewRenderHost` (the window source for the UI host).
- The editor's camera controllers read `ViewInputContext.VerticalWheelDelta` (`EditorViewportCameraController`, `EditorViewport2dCameraController`).

CodeGraph was not used for this document; the lists above come from `rg` and from reading the call sites.

## Responsibilities

| Type | Duty |
|---|---|
| `IWindowInputSource`, `WindowInputSnapshot` (`IWindowInputSource.cs`) | Contract of a source: one snapshot (frame id, keyboard state, mouse state). |
| `MonoGameWindowInputSource` | Reads MonoGame keyboard and mouse, merges keys known from window events, queues typed text and dropped files. |
| `FrameCachedWindowInputSource` | Takes one snapshot per frame from an inner source, stamps it with a frame id, and returns it to every reader until the next capture. Can queue a snapshot override. |
| `ProjectedMouseInputSource` | Wraps a source and replaces the mouse state with a projected one (inactive position -1,-1 when the projection gives null). |
| `Win32WindowInputSource` | A second source on `user32`; no instance exists (D9). |
| `InputComponent` | The `GameComponent` that, once per frame, picks the keyboard and mouse state, feeds the managers and updates the mappings. Holds the `InputRouter` and the `InputMappingManager`. |
| `KeyboardManager`, `MouseManager`, `GamePadManager` / `GamePad` | Current and previous state of a device, with just-pressed, released and delta reads. `GamePadManager` owns four `GamePad`. |
| `IKeyboardStateProvider`, `IMouseStateProvider`, `IGamePadStateProvider` and their implementations | Relays to MonoGame, replaceable by `InputComponent.SetProviders`. |
| `KeyButton` | One binding: device plus key, pad button or mouse button. `KeyOnLayout()` applies the layout. |
| `InputMapping` | A named action. Computes `Pressed`, `PressedPreviousFrame` and `Value` in `Update`; loads itself from JSON. |
| `InputMappingManager` | The list of mappings of the component; updates them, finds one by name, answers `GetButtonState`. |
| `ButtonsMapping` | The asset: a list of `InputMapping` and the two repeat delays. |
| `KeyboardLayout` | Table from a QWERTY position to the key of the active layout. |
| `InputRouter` | Chooses the target view of the frame, builds the `ViewInputContext`, keeps the player-to-view table, answers the UI arbitration questions. |
| `InputRoutingState`, `InputRoutingReason`, `ViewInputContext` | The decision and the context handed out. |
| `PlayerInput` | Per-player facade with three gates (input enabled, routed view, UI capture or block). |
| `HiddenPresses` | The keys and pad buttons the UI used, kept out of the managers until their release on the device (ADR-0569). |
| `InputConfigurations`, `ButtonConfiguration`, `ButtonMapper`, `CommandButton` | Caller-less code (D7). |

## Entry points

- **Creation.** `CasaEngineGame.Initialize` runs, in this order: `new InputComponent(this)` (which adds itself to `Components` and sets `UpdateOrder` to `ComponentUpdateOrder.Input`), `InputComponent.InputRouter = new InputRouter(GameManager.ViewManager)`, a `MonoGameWindowInputSource` built on `IsActive` and `Window` when `RuntimeContext.WindowInputSource` is null, the wrap in a `FrameCachedWindowInputSource` unless it already is one, then `InputComponent.SetFallbackInputSource`, which calls `InputRouter.RegisterFallbackInput` because the router exists.
- **UI mapping.** `LoadUIInputMapping` (same method, later) loads `ProjectSettings.UIInputMapping` as a copy, or returns null when the game uses external view management or the setting is empty. `UIRoot` hands it to `UINavigationInput`.
- **Player facade.** `World.CreateLocalPlayerController` sets `PlayerController.Input = new PlayerInput(playerController, Game.InputComponent)` when the world has a game.
- **Player to view.** `GameManager.SyncPlayerViewAssignments` calls `InputRouter.AssignPlayer` or `UnassignPlayer`. It runs on `ViewManager.ViewAdded` and `ViewRemoved`, and after a world is loaded.
- **View registration (editor).** `WorldViewportPanel.RegisterViewportInput` calls `InputRouter.RegisterViewInput`; `ActivateThisView` calls `SetKeyboardFocus` and, when asked, `ViewManager.CaptureInput`.
- **Mappings.** Registered by game code: `InputMappingManager.AddInputMapping` (`DemoInput.Load`, `ScriptSign.AddInputMapping`). Nothing in the engine registers the mappings of a `.buttonsMapping` into that manager.

## Lifecycles

- **`InputComponent`.** Created by `CasaEngineGame.Initialize`; updated each frame; `Dispose` removes it from the game components under `lock (this)`. Nothing in the code read recreates it for a world change.
- **`InputRouter`.** Created once with the game; its tables (`_playerViews`, `_viewInputs`, `_previousMouseStatesByView`) live as long as the game. `UnregisterViewInput` clears the router state that names the view and the previous mouse state of the view.
- **Window source.** Subscribes to `Window.TextInput`, `KeyDown`, `KeyUp` and `FileDrop` the first time it is read, and re-subscribes if `getWindow` returns another window (`EnsureWindowSubscription`). It has no `Dispose`; it never unsubscribes at the end of the game.
- **Mappings.** `InputMapping` objects are owned by whoever creates them. The `InputMappingManager` only holds references; a script that adds mappings removes them itself (`ScriptSign.OnEndPlay`). A `ButtonsMapping` loaded with `LoadCopy` belongs to the code that loaded it.
- **`PlayerInput`.** Created with the player controller; it holds references to the managers and a function that returns the router, so a router set after its creation is seen.

## Update and render order

Input has no draw path. The update order inside `CasaEngineGame.Update` (`CasaEngine/Framework/Application/CasaEngineGame.cs`) is:

```mermaid
flowchart TD
    A[CaptureFrameInput: one snapshot for the frame] --> B[PreviewUpdate event: MGUI hosts refresh their input]
    B --> C[each view UI Update, then the window UI Update]
    C --> D[world UI update]
    D --> E[GameManager.UpdateWorld: World.Update, scripts and controllers]
    E --> F[base.Update: game components by UpdateOrder]
    F --> G[InputComponent.Update: route, update managers, update mappings]
    G --> H[EndUpdate event]
```

What fixes the order is the sequence of calls in `CasaEngineGame.Update`, and `UpdateOrder = ComponentUpdateOrder.Input` for the component (`Input` follows `DebugManager` in the enum). When the execution policy uses external view management, the same method updates the components sorted by `UpdateOrder` itself, after the world update, instead of calling `base.Update`.

Consequences, read from the order and not measured at run time:

- The UI of every view updates before the world, so `IsPointerOverUI`, `IsKeyboardCaptured` and `HasModalInput` are the current frame's values when gameplay reads them.
- `InputComponent.Update` comes after `GameManager.UpdateWorld`. The managers, the mappings and `InputRouter.CurrentInputContext` that a script reads in `World.Update` of frame N were computed in frame N-1. The snapshot itself is taken at the start of frame N, but the managers do not see it until `InputComponent.Update` of frame N. Collision callbacks (`OnHit`, and `OnHitEnded` for a contact that ends) run later in the same frame, from `PhysicsSystemComponent`, whose update order (`Physics`) comes after `Input`; they read the state of frame N. An `OnHitEnded` caused by removing or disabling a collider (`PhysicsBaseComponent.DestroyPhysicsObject` calls `PhysicsWorld.ClearCollisionDataFrom`, which reaches `BepuPhysicsEngine.ClearCollisionDataOf`) runs from the caller, for example a script during `World.Update`, and can read the state of frame N-1.
- `FrameCachedWindowInputSource.GetSnapshot` returns the cached snapshot if there is one, and takes a new one otherwise; a reader that runs before the first capture takes the first snapshot.

Inside `InputComponent.Update`: route (`TryDispatchContext`) or read the providers; `GamePadManager.Update`, `KeyboardManager.Update`, `MouseManager.Update` (`UpdateManagers`); `InputMappingManager.Update`.

`UpdateManagers` follows the simulation clock and `CasaEngineGame.DebugInputCapture` ([ADR-0486](../decisions/0486-simulation-clock-apart-from-time-scale.md)). Halted frame: `GamePadManager.Replay` and the managers' own states again; no device is read for them, but the routing still runs. A keyboard taken by a tool is empty; a mouse taken keeps its position and wheels with the buttons released (`MouseAtRest`); the first frame the game sees the mouse again, `MouseManager.Rebase` gives no movement. The gamepads stay with the game. The free camera takes both while it is on, and the debug menu the keyboard while open and the mouse over it ([debug-tools.md](debug-tools.md)). `ViewRenderHost` applies the same to a game view or the window interface (`CasaEngineGame.IsGameSurface`): no `PreviewUpdate` nor `EndUpdate` while halted, and resting keyboard and mouse when taken; the wheel turned meanwhile is taken off the totals given afterwards. A view of the editor is not concerned. Code that reads `Keyboard.GetState()` itself, or `CurrentViewInputContext`, escapes these rules.

**A press the UI used** ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)). `UINavigationInput` fires `Submit`; `UIRoot.HandleSubmitOrCancel` finds the screen that gets it. After `HandleSubmit`, when that screen has `HidesSubmitFromGame`, `InputComponent.HideUntilReleased` records the key or the button in `HiddenPresses`: at once for a press the screen consumed, and in `UINavigationInput.Fire` for one that goes on, only when an element handled it. A press that nothing used is not recorded. `UpdateManagers` then takes it out of the states given to the managers, next to the held keys of the debug menu. The release is read on the device itself, paused or not, so closing the box, its view or its world does not show a held key again. The UI polls the gamepad apart from `GamePadManager`: a press that falls between the two reads is in the managers one frame before the UI sees it. `HideUntilReleased` therefore also takes it out of the states and mappings already read, before the world updates.

No path draws or flushes input.

## Data flows

```mermaid
flowchart LR
    W[MonoGame window] --> M[MonoGameWindowInputSource]
    M --> F[FrameCachedWindowInputSource: snapshot + frame id]
    F --> R[InputRouter.TryDispatchContext]
    R -->|routed or fallback| C[ViewInputContext]
    R -->|no target| E[empty states]
    C --> IC[InputComponent: Keyboard/Mouse/GamePad managers]
    E --> IC
    IC --> MP[InputMappingManager: InputMapping.Update]
    IC --> PI[PlayerInput: gates]
    MP --> PI
    PI --> G[gameplay code]
    F --> UI[ViewRenderHost: MGUI input]
    UI --> S[UIViewInputState: capture flags]
    S --> R
    S --> PI
```

Step by step:

1. **Source to snapshot.** `MonoGameWindowInputSource.GetSnapshot` reads `Keyboard.GetState()` (merged with the keys known from window events, `MergeWithEventState`) and `Mouse.GetState(window)`. When `isWindowActive` is false it clears the event keys and, by default, returns an empty keyboard. The mouse goes through `InactiveWindowMouseFilter` (ADR-0493): on DesktopGL that call reads the desktop's cursor and buttons whatever window is in front, so an inactive window keeps its last pointer position, with no button and no wheel movement, and the first read with the focus back reports no button. A queued file drop makes the next read give the real pointer position, buttons up: the events are pumped before the update, so that read, the hover pass of the UI and the reading of the files (`ContentBrowserPanel.OnRuntimeEndUpdate`) are in the same frame. `FrameCachedWindowInputSource.CaptureFrameInput` stores the snapshot with `FrameId = Interlocked.Increment(...)`.
2. **Routing.** `InputRouter.TryDispatchContext` first calls `ViewManager.SynchronizeHostStates`, then `ResolveRoutingState`, which picks the target by the first rule that holds:

   | Order | Rule | `InputRoutingReason` |
   |---|---|---|
   | 1 | The last enabled, visible view of `ViewManager.Views` whose `UIView.InputState.HasModalInput` is true. | `Modal` |
   | 2 | `ViewManager.InputCaptureView`. | `Capture` |
   | 3 | The last enabled, visible, registered view of `ViewManager.Views` whose UI has the pointer captured. | `UIPointerCapture` |
   | 4 | The view under the pointer: the capture view when registered, else the view `ScreenToView` finds at the fallback source's pointer, when registered. | `Pointer` |
   | 5 | The keyboard-focus view, when enabled, visible and registered; a stale focus is cleared. | `KeyboardFocus` |
   | 6 | No target. | `Fallback` when a fallback source exists, else `None` |

   The comment on `InputRoutingState` lists five levels and omits the UI pointer capture of rule 3 (D16 in [the review](../audits/retrodoc-review-input.md)).
3. **Context.** With a target view that has a registered source, the router makes that view active (`ViewManager.SetActive`), reads that source's snapshot, and builds the local mouse state: the position minus the view's screen bounds, or the virtual pixel for a view that shows a buffered target (`CreateLocalMouseState`, ADR-0087). The screen bounds come from `IViewScreenBoundsHost.ScreenBounds`, else `VirtualResolutionPresenter.PresentedRect`, else the surface viewport. With no target and a fallback source, the context has an empty view id, empty bounds and the unchanged window position (`IsFallback` is true).
4. **Wheel delta.** `CreateInputContext` computes `VerticalWheelDelta` and `HorizontalWheelDelta` against the mouse state of the previous target, kept only when that target is the same view (or the fallback both times). A view or the fallback that becomes the target again receives a zero delta on its first frame: the wheel turned while another target had the pointer is not given to it. The stored state is also forgotten on a frame with no target and by `UnregisterViewInput` of that view.
5. **No target and no fallback, or a target without a registered source.** `TryDispatchContext` returns false. `InputComponent` then gives empty keyboard and mouse states when any source is registered (`HasAnyRegisteredInputSources`), and reads the raw providers otherwise (D11: a modal or captured view that has no registered source takes the empty branch even when a fallback exists).
6. **Managers.** `KeyboardManager.Update` and `MouseManager.Update` copy the current state to the previous one and take the new one, whichever view it came from. A frame with an empty state, then a frame with the real state, gives `MouseManager.DeltaX` and `DeltaY` equal to the whole position and a just-pressed for each held key (D10). `GamePadManager.Update` reads the four pads through `IGamePadStateProvider`; pads are not routed.
7. **Mappings.** `InputMapping.Update` sets `PressedPreviousFrame = Pressed`, then:
   - digital: `Pressed = KeyButton.IsPressed(...) || AlternativeKeyButton.IsPressed(...)`, where a keyboard binding reads `KeyOnLayout()`, a pad binding reads the pad of `GamePadNumber`, `AnyKey` reads `IsAnyKeyJustPressed` (D14);
   - analog: the raw value from the mouse delta, the wheel delta or the pad axis of `GamePadNumber`, negated when `Invert`, `Value = raw`, `Pressed = raw >= DeadZone`; on the mouse X and Y axes `raw / (elapsed * 60)` is compared instead, and nothing is pressed when no time has passed ([ADR-0589](../decisions/0589-sixty-updates-per-second-is-the-reference-of-per-update-settings.md)). The elapsed time is the one given to the last `InputMapping.Update`: the unscaled time of the frame, from `InputComponent` and from the cutscene input watch.
8. **Facade.** `PlayerInput` tests its gates on every read: input enabled; the player's assigned view (`GetRenderViewForPlayer`) not captured by the UI (`IsKeyboardCapturedByUI` or `IsMouseHandledByUI`); the context view is empty (fallback or no routing) or equals the player's view. `GetButtonState(name)` returns an empty state when input is disabled, or when no pad is connected and the context is routed to another view. Otherwise it finds the action once in the shared `InputMappingManager`, which has no player index (D2), and reads it through `InputMapping.Read` with the devices the UI has not taken: `InputMapping.Update` keeps which devices (keyboard, mouse, gamepad) held the action on this update and on the one before.
9. **UI side.** `ViewRenderHost` gives MGUI the same window source (`GetMouseState` converts the position to view-local pixels with the same bounds rules; it reads the snapshot, not the router). The UI reports its capture state back as `UIViewInputState`, which the router and the facade read.

### `.buttonsMapping` loading

`AssetLoader<ButtonsMapping>` (registered in `AssetLoaderRegistry`) creates a `ButtonsMapping` and calls `Load(JObject)`. `ObjectBase.Load` reads `id` and `name`; `buttons` is mapped with `JsonHelper.GetElements` to `InputMapping.Load`, which reads `game_pad_number`, `button_behavior`, `analog_axis`, `invert`, `dead_zone` and two `KeyButton.Load` (`key`, `game_pad_button`, `mouse_button`, `input_device`); then the two optional repeat keys. By name or id, `GameManager.FindButtonsMappingAsset` finds the catalog entry (type `buttonsmapping`) and `AssetContentManager.LoadCopy<ButtonsMapping>` gives the caller its own copy. Three callers do that: `CasaEngineGame.LoadUIInputMapping`, `CutsceneActionCoroutineFactory.ResolveExitOnInput`, and `DemoInput.Load` (by file name). Only `DemoInput.Load` and the scripts that build mappings feed the `InputMappingManager`.

## Memory and ownership

- `InputComponent` owns the three managers, the `InputMappingManager` and, through the router, the registrations. The router owns no source: the sources belong to whoever registered them (`RuntimeContext.WindowInputSource`, the editor).
- `InputMappingManager` holds mappings it does not own. It has no `Dispose`.
- Buffers reused: `KeyboardManager._pressedKeys` (256 keys), `MonoGameWindowInputSource._pressedKeysBuffer`. Key arrays for merged states are cached by a bit-set key (`_cachedKeyArrays`) and never removed (D15): a combination not seen before adds an entry for the life of the source.
- Allocations in the frame path:
  - `InputMappingManager.GetButtonState` and `PlayerInput.GetButtonState` return a new reference-type `ButtonState` (D4).
  - `InputRouter.TryDispatchContext` allocates nothing in the code read: the contexts and routing states are `record struct`.
  - `Win32WindowInputSource` allocates a list and an array per keyboard read (D9); it is not instantiated.
- The text and file queues (`_textInputEvents`, `_fileDropPaths`) are lists that are cleared by `DrainTextInput` and `DrainDroppedFiles`; if no one drains them they grow.

## Threading

`GameWindow` events (`TextInput`, `KeyDown`, `KeyUp`, `FileDrop`) may be raised outside the update call. `MonoGameWindowInputSource` guards the two queues with `lock` (`_textInputEvents`, `_fileDropPaths`) and `FrameCachedWindowInputSource` increments its frame id with `Interlocked.Increment`. The event-key bit set (`_eventKeys0` to `_eventKeys7`) is written by the event handlers and read by `GetKeyboardState` without a lock. Which thread MonoGame raises these events on was not checked. Everything else (managers, router, mappings, facade) is read and written by the update thread only; no lock or task was found there. `InputComponent.Dispose` takes `lock (this)`.

## Events

- Window events subscribed by `MonoGameWindowInputSource`: `TextInput`, `KeyDown`, `KeyUp`, `FileDrop`. Subscribed on first use, swapped when the window changes.
- `CasaEngineGame.PreviewUpdate` and `EndUpdate`: raised around the update; `ViewRenderHost` forwards them to MGUI.
- `ViewManager.ViewAdded` and `ViewRemoved`: `GameManager` subscribes and calls `SyncPlayerViewAssignments` (`GameManager` constructor).
- The input system raises no event of its own. Its state is read by polling (`InputRouter.Current*` properties, the managers, `PlayerInput`).

## Serialization

Format: the JSON of `ButtonsMapping`, key by key, in the guide [input.md](../engine/input.md#buttonsmapping). Reader: `ButtonsMapping.Load`, `InputMapping.Load`, `KeyButton.Load`. Writer: `EditorAssetJsonSerializer.SaveButtonsMapping` (`SaveInputMapping`, `SaveKeyButton`), which writes every key of every entry, enums by `ToString()`, and the repeat keys only when set. Sample files: `Projects/RPGDemo/buttonsMapping.buttonsMapping`, `Projects/PixelUiSample/ui-input.buttonsMapping`. There is no version field. `KeyButton.Key` is saved as written and never rewritten by the layout translation (ADR-0096). Only `ReadOptionalMilliseconds` validates a field; the other keys are required and not checked (D5).

## Asset pipeline

Extension `.buttonsMapping` (`Constants.FileNameExtensions.ButtonsMapping`), catalog type `buttonsmapping` (`GameManager.ButtonsMappingAssetType`), loader `AssetLoader<ButtonsMapping>` (`AssetLoaderRegistry`), copy by `AssetContentManager.LoadCopy`. The project setting `UIInputMapping` and the cutscene action `ExitOnInput` name an asset by name or id. The editor preview classifier counts the extension among the engine assets (`AssetPreviewClassifier`). `ButtonsMappingAssetLoaderTests` covers the registration, the real RPG demo file and the load through the catalog.

## Errors

- `InputMappingManager.GetButtonState` throws `InvalidOperationException` for an unknown name, from three lookups.
- A digital `InputMapping` with a null `KeyButton` or `AlternativeKeyButton` throws a `NullReferenceException` in `InputMapping.Update`, on every call of `InputComponent.Update` (D12). `AddInputMapping` does not validate.
- `KeyButton.IsPressed` throws `ArgumentOutOfRangeException` for an unknown `InputDevices`. `MouseManager.ButtonJustPressed` throws it for an unknown `MouseButtons`, while `ButtonPressed` returns the X2 button (D13). `GamePadManager.GetGamePad` throws it for a `PlayerIndex` outside 0 to 3.
- `.buttonsMapping` load: a missing key or an unreadable value of an entry throws `InvalidDataException` naming the action, the key and the value (`InputMapping.ReadField`); the repeat keys throw `InvalidDataException` with the key name. `FindButtonsMappingAsset` throws `InvalidOperationException` naming the missing asset.
- `KeyboardLayout` logs a warning once, when the table is built, if the layout cannot be read or the system is not Windows, and falls back to QWERTY positions (`Logs.WriteWarning`).
- `InputComponent.SetFallbackInputSource` throws `InvalidOperationException` when there is no router and the source lacks the two state providers.
- Nothing logs per frame in the input paths read.

## Extension points

- A new source of input: implement `IWindowInputSource` (and the state providers if `InputComponent` has no router), set `EngineRuntimeContext.WindowInputSource` before the game initialises (the editor does so, `GameEditor.cs`), or register it for one view with `InputRouter.RegisterViewInput`. `ProjectedMouseInputSource` is the example of a wrapper.
- Test or custom device states: `InputComponent.SetProviders`.
- A key layout for tests: `KeyboardLayout.UseLayout` and `Reset`.
- A new action set: build `InputMapping` objects and call `InputMappingManager.AddInputMapping`, or load a `ButtonsMapping`.
- A new binding device or analog axis: `InputDevices` and `KeyButton.IsPressed`, `AnalogAxis` and the `switch` in `InputMapping.Update`.
- A new routing rule: `InputRouter.ResolveRoutingState`, with a value in `InputRoutingReason`.

## Performance constraints

AGENTS.md section 9.3 forbids allocation in `Update` paths. In the code read:

- Followed: the managers read states into reused buffers; `IsAnyKeyJustPressed` and `KeyboardLayout.FromQwertyPosition` do not allocate; the router and contexts are structs and dictionaries are only read; the mouse and keyboard managers keep value-type states.
- Broken: `GetButtonState` allocates a class instance and does three linear searches per call (D4); it is called from script code such as `ScriptSign.OnHit`. `Win32WindowInputSource` allocates per read, with no instance (D9). `MonoGameWindowInputSource` grows a dictionary without bound (D15).
- `CasaEngineGame.Update` itself allocates around input (`Views.ToArray()`, a LINQ list for the world UIs); that is in the application loop, not the input system.
- The facade's availability checks cost a dictionary lookup and a view lookup per read.

## Patterns in use

- **Source / snapshot / cache.** `IWindowInputSource` with decorators (`FrameCachedWindowInputSource`, `ProjectedMouseInputSource`) around `MonoGameWindowInputSource`.
- **Manager per device.** `KeyboardManager`, `MouseManager`, `GamePadManager`, each with a current and a previous state and an internal `Update`.
- **Facade.** `PlayerInput` in front of the managers and the mapping manager, with gates.
- **Priority resolver.** `InputRouter.ResolveRoutingState`, one result record (`InputRoutingState`) per frame.
- **Poll, not events.** All state is polled; no input event is raised.
- **Duplicates and dead code listed by the review, as facts:**
  - X2: two window sources (`MonoGameWindowInputSource`, `Win32WindowInputSource`); the second has no instance (D9).
  - X3: two systems of button mapping, `InputConfigurations` with `ButtonConfiguration`, `ButtonMapper` and `CommandButton` (no caller, D7) and `ButtonsMapping` with `InputMapping`, `InputMappingManager` and `KeyButton`.
  - X4: a property per button next to `ButtonPressed(Buttons)` and `ButtonJustPressed` on `GamePad` and `MouseManager`.
  - X5: the lookup of a mapping by name is written four times in `InputMappingManager`.
  - C1: `GizmoTool` has its own mouse button reader and enum. C2: `KeyboardManager` and `MouseManager` next to MGUI's trackers. C3: "pressed this frame" of a mapping is written in `DemoInput.WasPressed`, `InputMappingManager.IsJustPressed` and `CutsceneInputWatch.Run`.
  - See [the review](../audits/retrodoc-review-input.md).
- **Intended or not.** The code shows that `ButtonsMapping` is not registered into the manager by the engine; it does not show why the UI mapping and the gameplay mappings are kept apart.

## Related ADRs

- [ADR-0027](../decisions/0027-possession-and-per-player-input.md): possession, the per-player facade and its gates.
- [ADR-0070](../decisions/0070-view-layout-area-and-window-ui.md): the window UI outside every view, counted by the router's UI arbitration.
- [ADR-0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md): the UI input mapping and the repeat delays of `ButtonsMapping`.
- [ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md): local mouse positions in virtual pixels for a buffered view.
- [ADR-0096](../decisions/0096-keyboard-bindings-are-key-positions.md): keyboard bindings are key positions, `KeyboardLayout`.
