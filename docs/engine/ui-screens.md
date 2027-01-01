# UI screens

> **Status:** Implemented
> **Verified against:** `6ca39ee7d`; a screen leaving the stack during `ScreenStack.Update` against `7713aa428`; the UI capture in the actions of a player against `ba60bd643 + this change`; the cancel of screens written in code against `00061e5d0` (code, build and its targeted tests; its demo checked without the gamepad, the gamepad B button not checked)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Entry point of the UI screen system for a game developer: the screen stack of each view, the manager that pushes screens, the three screen bases, the `.uiscreen` asset and its XAML, screen commands, elements attached to the world, UI in the world, scaling and keyboard or gamepad navigation. It links the pages that detail each part.
> **Code:** `CasaEngine/Framework/UI/` (`ScreenStack`, `UIRoot`, `GameScreenManager`, `IUIScreen`, `UIScreenBase`, `XamlUIScreenBase`, `DataDrivenScreen`, `UIScreenActionContext`, `UINavigationInput`, `UIScaler`, `WorldUIComponent`, `UIFontRegistry`), `CasaEngine/Framework/UI/WorldAttachments/` (`UIWorldAnchor`, `UIWorldAttachment`, `UIWorldAttachmentSettings`, `UIWorldAttachmentPlacement`), `CasaEngine/Framework/UI/MGUI/` (`UIScreenAsset`, `UIScreenCommandData`, `UIScreenWorldAttachmentData`, `UIScreenLoader`), `CasaEngine/Framework/Application/GameManager.cs` (`OpenFirstScreen`, `CreateScreenActionContext`)

## Objective

A game draws its menus, HUD and dialogue as screens. A screen is a set of MGUI windows, described in XAML, that sits on a stack owned by one view. This page tells a game developer which type to use for which job and where the details live. The internals are in [the architecture document](../architecture/ui-screens.md). The commands a `.uiscreen` declares are specified in [`ui-screen-commands`](../../openspec/specs/ui-screen-commands/spec.md); this page does not repeat that spec.

MGUI is a git submodule with its own documentation. This page describes what CasaEngine takes from it and how. It does not document the MGUI controls.

## Concepts

- **View UI root.** `UIRoot` (`CasaEngine/Framework/UI/UIRoot.cs`) owns one MGUI `MGDesktop` and one `ScreenStack` for one render view. `CasaEngineGame.OnViewAddedCreateUIRuntime` creates it when a view is added to the `ViewManager`, and `OnViewRemovedDisposeUIRuntime` disposes it when the view is removed. Code reaches it through the interface `IUIViewRuntime`, for example `ViewManager.GetActiveUIView()`.
- **Screen.** `IUIScreen` is one logical screen. It owns MGUI windows (`GetWindows`), says whether it is modal (`IsModal`, `BlocksViewsBelow`) and has `Initialize`, `Show`, `Hide` and `Update`.
- **Screen stack.** `ScreenStack` orders the screens of a view from bottom to top. Windows are registered on the desktop when a screen is pushed and removed when it leaves.
- **Modal rule.** The topmost screen whose `BlocksViewsBelow` is true, and every screen above it, get `Update`. The screens below it are still drawn and get no `Update`. The rule stops nothing else: `ScreenStack.Update` only skips their `Update`, and the gameplay side reads `HasModalInput` (`InputRouter`, `ScriptArcBallCamera`). See D26 in Limitations.
- **The screen that takes the keys** ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)). `ScreenStack.InputScreen` is the topmost screen that is not frozen by a modal one above it and whose `IUIScreenInputPolicy.AcceptsInput` is true, the default. Set `AcceptsInput` to false on a caption or a HUD: the screens under it keep the keyboard and the gamepad. That screen decides the navigation pause and the directions, gets Cancel, skips its videos and runs its commands. A click still goes to the window under the cursor. With no such screen, nothing is paused.
- **Who gets `Submit`.** Among the same screens, neither frozen nor refusing the keys, the topmost one that has the focus or implements `IUIScreenSubmitHandler`. So a menu with the focus gets the press above a non-modal dialogue box, and need not be modal. A HUD without the focus leaves it to the box. A modal handler, such as a modal dialogue box, keeps the press while it is the last pushed of the highest `Layer`, whatever non-modal screen is pushed after it (ADR-0446). A HUD whose button has the focus takes the press: MGUI gives the focus to a lone button on the first key pressed. Set `AcceptsInput` to false on such a HUD.
- **When `Submit` is paused.** It follows the screen that gets it. A dialogue box that opens or closes lets no press choose, under a HUD too. A HUD without the focus that pauses the navigation, for a fade or an animation, leaves `Submit` to the box under it, and keeps its videos. A menu that does not implement `IUIScreenSubmitHandler` still waits for a screen above that pauses. The directions, Cancel and the mouse follow the screen that takes the keys.
- **Hide a focused element before you remove it.** An element taken out of its window, or a nested window closed, keeps the focus in MGUI while it stays visible. Its screen then keeps `Submit`, and the box below gets nothing. Set its `Visibility` to `Collapsed` first.
- **What ADR-0569 changes in a game without a non-modal dialogue box.**
  - A modal menu gets `Submit` over a modal dialogue box of a higher layer that it froze.
  - A modal dialogue box that has the focus, on its close button for instance, under a non-modal screen of a higher layer (`Tooltip`, `Debug`): `Submit` moves the line on. It used to press the button.
  - A non-modal screen of the game that implements `IUIScreenSubmitHandler` leaves `Submit` to a screen above it that has the focus. It gets it under a screen of a higher layer that has not.
  - `Submit` is paused by the screen that gets it, as said above. So a modal dialogue box goes on under a HUD that pauses the navigation.
  - `DialogueScreenYarnBinding.ContinueWith` stops the runner when its box closes or its view goes away. A game that goes on with the same dialogue in another box gives it the new box before it closes the first one ([dialogue guide](dialogue-choices-and-bitmap-fonts.md#10-moving-the-box-on-with-the-ui-continue-action)).
- **Blocking the player.** A non-modal screen with `BlocksPlayer` true keeps the player of its view from reading the devices ([player input](player-input.md)). It freezes no screen and takes no input source, unlike a modal screen. False by default on `UIScreenBase`.
- **Three bases for a screen.**
  - `UIScreenBase`: build the windows in C# in `OnInitialize`.
  - `XamlUIScreenBase`: the tree comes from a XAML document, the code looks controls up by name.
  - `DataDrivenScreen`: no code of its own. Everything comes from a `.uiscreen` asset, and buttons reach commands declared in data.
- **`.uiscreen` asset.** A JSON envelope (`UIScreenAsset`) that points at a XAML file with `source_xaml_file` and, for a data-driven screen, carries the commands and navigation fields.
- **Screen action context.** `UIScreenActionContext` is the set of delegates a `DataDrivenScreen` calls to open a screen, change the world, play a sound, quit or start a fade. `GameManager.CreateScreenActionContext` builds it.

## Features

- A screen stack per view, with a modal rule and a navigation pause while a command waits for a fade.
- A façade, `GameScreenManager` (`GameManager.ScreenManager`), that pushes a screen on a given view or on the active view.
- Screens written in C#, in XAML plus code, or entirely in data.
- A first screen opened by the project (`FirstScreenName`, `GameManager.OpenFirstScreen`).
- Commands, fades, sounds, world changes, bitmap fonts, focus markers and a design-pixel scale for data-driven screens, described in [Data-driven screens](data-driven-screens.md).
- Keyboard and gamepad navigation read from a `.buttonsMapping` (`UINavigationInput`), also in [Data-driven screens](data-driven-screens.md#navigation).
- Elements of a screen that follow a point of the world, an entity or a bone, at a constant size (`XamlUIScreenBase.AttachToWorld`); see [Elements attached to the world](#elements-attached-to-the-world).
- UI drawn on a render target and shown on a world quad (`WorldUIComponent`).
- A UI that belongs to no view, installed with `CasaEngineGame.SetWindowUI` and drawn last, on its own surface.
- Per-view scale metrics and a safe area (`UIScaler`, `UIViewMetrics`).
- The dialogue box is a `XamlUIScreenBase` too; see [Dialogue and fonts](dialogue-and-fonts.md).

## Prerequisites

- A project with a view that hosts a UI. The runtime creates the `UIRoot` of a view itself.
- For a screen written in XAML: the XAML file. For a data-driven screen: a `.uiscreen` asset in the project catalogue, and its XAML file. `UIScreenLoader` looks for the XAML in this order: an absolute path, then relative to the `.uiscreen` file, then relative to the project folder. An absolute path loads with a warning that names the screen: it works on one machine only.
- For a project with no gameplay DLL: `FirstScreenName` in the project file, and the world that follows. See [Data-driven screens](data-driven-screens.md#opening-the-first-screen).

## Configuration

Project file keys read by this system (`ProjectSettingsHelper`):

| Key | Effect | Details |
|---|---|---|
| `FirstScreenName` | Name or id of the screen opened once after the first world loads | [Data-driven screens](data-driven-screens.md#opening-the-first-screen) |
| `UIInputMapping` | Name or id of the `.buttonsMapping` the UI reads instead of MGUI's fixed key tables | [Data-driven screens](data-driven-screens.md#the-input-mapping) |
| `VirtualResolution.ScaleUI` | Data-driven screens are written in design pixels and follow the window at a whole factor | [Data-driven screens](data-driven-screens.md#pixel-screens) |

Fields of a `.uiscreen` envelope, read by `UIScreenAsset.Load`:

| Field | Read by | Notes |
|---|---|---|
| `source_xaml_file` | `UIScreenLoader` | Required for any screen built from an envelope |
| `theme_name` | `UIScreenLoader` | Applied to the loaded window; an unknown name falls back to MGUI's default theme |
| `preview_resolution`, `design_time_data_file` | The editor preview only | The runtime reads them and does not use them |
| `resource_files` | Nobody in the runtime | `UIScreenAsset` reads it and `EditorAssetJsonSerializer` writes it back; no other reader was found by `rg` |
| `is_modal`, `fill_view`, `default_focus`, `fonts`, `ui_commands`, `focus_wrap`, `cancel_command`, `move_command`, `on_open_command`, `focus_markers` | `DataDrivenScreen` only | A screen with its own class ignores them. Semantics: [Data-driven screens](data-driven-screens.md#the-envelope) |
| `world_attachments` | Every `XamlUIScreenBase` built from an envelope | The elements that can be attached to the world; see [Elements attached to the world](#elements-attached-to-the-world) |

A field of the second group with the wrong JSON type does not throw in `Load`: it is added to `UIScreenAsset.CommandFormatErrors`, and `DataDrivenScreen` refuses the envelope when it loads. The errors of `world_attachments` go to `WorldAttachmentFormatErrors`, and every `XamlUIScreenBase` refuses them. The five base fields (`source_xaml_file`, `theme_name`, `preview_resolution`, `design_time_data_file`, `resource_files`) are read without that check; see Limitations.

## Required components

Not applicable: the system needs no component on an entity. The UI lives on the render views and is created by the engine. The one component-like object is `WorldUIComponent`, a plain class a world registers with `World.RegisterWorldUI`, not an `Entity` component.

## Visible lifecycle

What a player sees, in frame order (the internals are in [the architecture document](../architecture/ui-screens.md#update-and-render-order)):

1. The game updates every view's UI first, then the window UI, then the world UIs, then the world (`CasaEngineGame.Update`). A click on a button is therefore seen before gameplay.
2. A screen pushed during an update gets `Show`. Just before the draw, `UIRoot.Draw` lays out every window whose layout is invalid (`LayOutBeforeDraw`, ADR-0312), so from the code a window pushed in an update is laid out for the draw of the same frame. The measurements in [Data-driven screens](data-driven-screens.md#limits) say a window opened by `open_screen` is first drawn one frame later; they date from 2026-11-01 (ADR-0082), before that layout moved (2026-12-12), and were not repeated here.
3. The world UIs are drawn into their textures at the start of `RenderPipeline.Render`, before any view.
4. Each view draws its world, then the UI is composed on top of it (`DefaultUICompositionService.Compose`), then any post-UI overlay. Between the layout and the draw, the elements attached to the world are put on their point, seen by the camera the view was drawn with (`UIRoot.Draw(in RenderFrame)`).
5. The window UI, if any, is drawn after everything else.
6. A screen leaves the stack with `Pop`, `Remove` or `Clear`. `Hide` runs, its attachments to the world end, and its windows leave the desktop. A `DataDrivenScreen` disposes itself in `Hide`.

![UIOverlayDemo: a HUD window at the top left of a 3D scene, with a time counter and two buttons](../images/engine/ui-screens-overlay-hud.png)

## C# usage

Namespaces: `CasaEngine.Framework.UI`, `CasaEngine.Framework.UI.MGUI`, `MGUI.Core.UI`.

**A screen with XAML and code.** The XAML owns the tree and the code owns what changes. Source: `CasaEngine.Demos/Demos/UIOverlay/HudScreen.cs`, class `HudScreen`.

```csharp
internal sealed class HudScreen : XamlUIScreenBase
{
    public override UILayer Layer   => UILayer.HUD;
    public override bool    IsModal => false;

    public HudScreen(Action requestPause, Action requestDialogue)
        : base(DemoScreenXaml.Source("ui-overlay-hud.xaml"))
    {
        _requestPause = requestPause;
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        _timeLabel = FindControl<MGTextBlock>("lblTime");
        FindControl<MGButton>("btnPause").AddCommandHandler((_, _) => _requestPause());
    }
}
```

The excerpt is shortened from the demo: it shows the two-argument constructor without its `_requestDialogue` assignment, and leaves out the one-argument constructor (which calls the two-argument one), a second button and the `Update` override. Look controls up once, in `OnWindowLoaded`, and keep them in fields: `Update` runs every frame (the remark is in the `XamlUIScreenBase` summary).

**A modal screen.** Source: `CasaEngine.Demos/Demos/UIOverlay/PauseMenuScreen.cs`, class `PauseMenuScreen`. It overrides `IsModal => true` and `Layer => UILayer.Menu`.

**Push and pop.** Source: `CasaEngine.Demos/Demos/UIOverlayDemo.cs`, methods `InitializeCamera`, `OnOpenPauseMenu`, `OnResume` and `Clean`.

```csharp
var uiView = _game?.GameManager.ViewManager.GetActiveUIView();   // IUIViewRuntime
uiView.PushScreen(_hudScreen);        // the HUD stays until Clean
uiView.PushScreen(_pauseScreen);      // modal: the HUD screen below gets no Update (its clicks are not stopped, see D26)
uiView.PopScreen();                   // takes the pause menu off
uiView.RemoveScreen(_hudScreen);      // takes a given screen off, wherever it is
```

**The manager façade.** Source: `CasaEngine.Demos/DemosGame.cs` (lines `GameManager.ScreenManager.PushScreenToActiveView(_mainMenu)` and `RemoveScreenFromActiveView`), and `Projects/CasaEngine.RPGDemo/Scripts/ScriptWorld.cs`. `GameScreenManager` also has `PushScreen(screen, viewId)` and `RemoveScreen(screen, viewId)`. `RegisterFactory`, `TransitionTo` and `ClearState` have no caller in `CasaEngine`, `CasaEngine.Demos` or `Projects` (found by `rg`); see Limitations.

**UI on a world quad.** Source: `CasaEngine.Demos/Demos/WorldSpaceUIDemo.cs`, method `Initialize`.

```csharp
_worldUi = new WorldUIComponent(game.GraphicsDevice, 1024, 576) { UIView = null };
_worldUi.UIView = game.UIViewRuntimeFactory.Create(game, _worldUi.Surface, worldUiRuntimeContext);
_worldUi.BindToMaterial(screenMaterial);          // UnlitTextureMaterial of the quad
world.RegisterWorldUI(_worldUi);
_worldUi.UIView?.PushScreen(_hudScreen);
```

`ProjectedMouseInputSource` is an engine type (`CasaEngine/Framework/Input/ProjectedMouseInputSource.cs`). The projection of the mouse onto the quad is done by the demo (`TryProjectWorldUiMouse`); the engine does not do it for you.

![WorldSpaceUIDemo: a white quad in the 3D scene with a HUD window drawn in its top-left corner](../images/engine/ui-screens-world-space.png)

In the capture the HUD window fills only the top-left of the quad, on a white background, and its text is small. That is what the demo draws at the default capture size.

## Screens and the actions of a player

Any element under the pointer takes the mouse from the actions read with `PlayerInput.GetButtonState`, clickable or not. Give a full-screen display that only shows things `IsHitTestVisible="False"`:

```xml
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Width="1280" Height="720" IsHitTestVisible="False">
  <TextBlock Text="Score 0" />
</Window>
```

See [player-input.md](player-input.md#actions-and-the-ui).

## Elements attached to the world

A name over a character, a damage number or a marker on a door: an element of a screen that follows a point of the world and keeps its size on the screen, whatever the distance (ADR-0435). For an interface that is an object of the scene, with its perspective, use `WorldUIComponent` instead.

The XAML declares the element, `Hidden`, in a panel that fills the window:

```xml
<Canvas>
  <TextBlock Name="targetName" Visibility="Hidden" Text="Guard" />
</Canvas>
```

The `.uiscreen` says how it is placed. Only `element` is required:

```json
"world_attachments": [
  {
    "element": "targetName",
    "pivot": [0.5, 1.0],
    "offset": [0, -4],
    "bounds": { "mode": "clamp", "left": 8, "top": 8, "right": 8, "bottom": 8 },
    "when_target_lost": "hide",
    "preview_point": [0.5, 0.4]
  }
]
```

| Field | Default | Meaning |
|---|---|---|
| `element` | | Name of the element. One entry per element. It is not the window, and not inside another attached element |
| `pivot` | `[0.5, 0.5]` | The point of the element put on the projected point, from `[0, 0]`, its top-left corner, to `[1, 1]` |
| `offset` | `[0, 0]` | Added to the projected point, in design pixels, `y` downwards |
| `bounds.mode` | `none` | `clamp` holds the point in the window less the margins, `hide` hides the element when the point is out of them |
| `bounds.left`, `top`, `right`, `bottom` | `0` | Margins, in design pixels. When they leave no room, `clamp` takes the middle of the window and `hide` hides |
| `when_target_lost` | `hide` | `hide`, or `keep`: the element stays on the last point read, which still follows the camera |
| `preview_point` | `[0.5, 0.5]` | Where the screen editor shows the point, from the top-left corner of the view. The game does not read it |

The code says what it follows:

```csharp
UIWorldAttachment attachment = screen.AttachToWorld("targetName", UIWorldAnchor.Follow(entity, new Vector3(0f, 2f, 0f)));
attachment.Detach();

screen.AttachToWorld("targetName", UIWorldAnchor.AtPoint(position));
screen.AttachToWorld("targetName", UIWorldAnchor.FollowBone(entity, "Head"));
```

- The offset of an anchor is along the axes of the world, not those of the entity or the bone.
- Attaching an element again replaces what it followed. `Detach()` on the former handle then does nothing.
- An unknown element, a screen that is not loaded or a bone the skeleton does not have throws. When the skeleton is not loaded yet, the bone is looked for when it is; a missing one then ends the attachment with one warning.
- The element is hidden while its point is behind the camera or outside its near and far planes, and while its entity has not entered its world.
- The target is lost when the entity is removed, leaves its world, or changes skeleton. An entity that changes parent leaves its world and comes back: attach it again.
- The attachments of a screen end when it leaves its stack. A screen pushed again shows nothing until it is attached again.
- The attachment owns the `Visibility` of the element and its `RenderTransform.Translation`. **Put on a child everything that moves, turns or scales**: a rise, a pop, a layout transition. An enter or exit effect on the element, and an animation, a transition or a visual state that moves it, are refused at load; an animation the code starts itself is not seen, and is written over. A static scale or rotation of the element itself moves its pivot.
- The element shows only inside the bounds of its parents. Give it a canvas in a window that takes the whole view: `fill_view` does it for a `DataDrivenScreen`; a screen with its own class sizes its window itself, when it is loaded and in `OnScreenBoundsChanged` (see `WorldAttachedUIScreen` of the demos).
- It is drawn with its screen: over the scene, never hidden by it, and under the screens above.
- In split screen, push one screen per view and attach each one.
- `world_attachments` of the envelope that replaces the markup of the dialogue box is not read.
- An interface drawn without a camera, on a `WorldUIComponent` or as the window UI, keeps attached elements hidden and writes one warning. A host that composes a view itself calls `IUIViewRuntime.Draw(in RenderFrame)`, not `Draw()`.

Placing allocates nothing and lays nothing out again.

### Several texts that rise

Damage numbers need several elements at once. Declare as many as can be seen together, each with its entry, and use them in turn. The attachment places the parent; the text inside it rises, with an animation of MGUI in seconds:

```xml
<Border Name="rise0" Visibility="Hidden" ClipToBounds="False" Padding="0" BorderThickness="0">
  <TextBlock Name="riseText0" FontSize="16" />
</Border>
<!-- rise1, rise2: the same -->
```

```csharp
// Once for each text, when the screen is loaded.
_rise = text.Animate("RenderTransform.Translation", Vector2.Zero, new Vector2(0f, -60f), 1.2)
    .Ease(UIEasing.QuadOut)
    .Build();
_rise.Completed += (_, _) => _attachment.Detach();

// For each value: the first text whose attachment is over (_attachment.IsAttached is false).
_text.Text = value;
_attachment = screen.AttachToWorld("rise0", UIWorldAnchor.AtPoint(position));
_text.Animations.Start(_rise);
```

`ClipToBounds="False"` lets the text go out of its parent: MGUI cuts a child at the bounds of its parent otherwise, and the text would go away as it rises. Attach to the point, not to the entity, when the text must stay where the hit was. The game chooses what happens when every text is in use: the demo shows nothing more.

Source: `CasaEngine.Demos/Demos/WorldAttachedUIScreen.cs`, class `RisingText`, with `Content/Screens/world-attached-ui.xaml` and `.uiscreen`. The demo is "World-attached UI demo" ([what to check](demos-check-notes.md#world-attached-ui-demo)).

## Verified examples

- `UIOverlayDemo` ("MGUI UI Overlay Demo (HUD + Modal Screens)") and `WorldSpaceUIDemo` ("World-space UI demo") were started from a temporary copy of the `CasaEngine.Demos` output with `CASAENGINE_START_DEMO` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH`. Each wrote a PNG and exited with code 0; both images were looked at. The two images above are those captures. Nothing was clicked: the pause menu, the dialogue and the mouse projection on the quad were not run in this pass.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.UI"`: 648 passed, 0 failed. The data-driven screen behaviours are in `DataDrivenScreenTests`, the first screen in `FirstScreenTests`, the action wiring in `ScreenActionContextWiringTests`, the navigation in `UINavigationInputTests`, and the frame order in `UIRootRunFrameLayoutTests`.
- The C# excerpts above come from demo files that compile in `CasaEngine.MonoGame.sln` (built at `8ae432136`, no code file changed since). They were shortened for reading, not rewritten.

## Editor integration

A `.uiscreen` opens in the screen editor, which shows a live preview, a hierarchy, a toolbox and an inspector. See [the screen editor guide](../editor/ui-screens-editor.md) and [the tutorial](../tutorials/ui-screen.md). In edit mode and in Play-in-Editor the editor owns the views, so the runtime opens no first screen (`GameManager.OpenFirstScreen` returns when `policy.UseExternalViewManagement`). The editor has no panel for the `ui_commands` of an envelope: no editor code outside the serializer reads them.

## Constraints

- **One command at a time, in `Update`.** A `DataDrivenScreen` never runs an action inside MGUI's input handling: a click is remembered and `Update` runs it (class summary of `DataDrivenScreen`).
- **Only the top screen runs commands.** `DataDrivenScreen.Remember` drops a click or a Cancel when the screen is not at the top of its stack, or while a list waits.
- **Who gets a Cancel nothing consumed.** With a `UIInputMapping`, when the screen that takes the keys is a data-driven screen it gets it for its `cancel_command`; otherwise the screen at the top of the highest layer gets it when it implements `IUIScreenCancelHandler` (ADR-0420). The focused element always comes first. Details: [Data-driven screens](data-driven-screens.md#screens-written-in-code-1).
- **Nobody owns a pushed data-driven screen.** `DataDrivenScreen.Hide` disposes it, so it cannot be pushed again. A `XamlUIScreenBase` that is not data-driven is not disposed by the stack: the caller disposes it (see Limitations, D20).
- **Do not look a control up by name in `Update`.** `FindControl` is for `OnWindowLoaded`.
- **A screen that fails to load never reaches the stack.** `GameManager.PushNewScreen` disposes it and rethrows.
- **MGUI needs a MonoGame backend.** `UIRoot` throws `InvalidOperationException("UIRoot requires a MonoGame-backed MGUI runtime.")` otherwise.
- **Single thread.** `CasaEngine/Framework/UI/` has no thread, task, lock or async code (searched with `rg`): everything runs on the game thread, in `Update` and `Draw`.

## Limitations

Each item that comes from the review links to [the review of the system](../audits/retrodoc-review-ui-screens.md).

- **A modal screen does not stop the clicks of a code-written screen below it.** `IUIScreen.IsModal` is documented as blocking "input and updates" for the screens below, and so are `PauseMenuScreen` and a comment of `UIOverlayDemo`. The code only skips the `Update` of those screens (`ScreenStack.Update`); `BlocksViewsBelow` is read elsewhere only through `HasModalInput`, on the gameplay side. The buttons of `HudScreen` are MGUI command handlers, so from the code they still receive clicks under the pause menu. Only `DataDrivenScreen` drops a click when it is not at the top of its stack (`Remember`). Nothing was clicked in `UIOverlayDemo`, so this is not observed in execution. Unverified, question for the author: do the HUD buttons react while the pause menu is open, and does a second click on "Open Pause Menu" push `_pauseScreen` again (`OnOpenPauseMenu` does not test for it, see D13)? See D26.
- **`Layer` orders neither the drawing nor the updates.** `UILayer` and `IUIScreen.Layer` are declared, and their documentation says higher layers are drawn on top and updated first. The order is the order of the pushes, bottom to top. Only the choice of the screen that gets `Submit` reads `Layer` (see Concepts). The `ScreenStack` summary says `IsModal` where the code uses `BlocksViewsBelow`. See D11.
- **`GameScreenManager` state machine is unused.** `RegisterFactory`, `TransitionTo` and `ClearState` have no caller, and `TransitionTo` pops the top screen of each view without checking that it is the screen of the current state. See D12.
- **`ScreenStack.Push` does not check its argument.** The same screen can be pushed twice, and a disposed screen can be pushed. See D13.
- **Base fields are read without a type check.** A `source_xaml_file`, `theme_name`, `preview_resolution`, `design_time_data_file` or `resource_files` entry of the wrong JSON type throws inside `UIScreenAsset.Load`. `AssetLoader` logs `Can't load asset <file>` without the field name and returns no asset. See D15.
- **Wrong field name in an error.** `UIScreenLoader` says `missing 'SourceXamlFile'` when the key to write is `source_xaml_file`. See D22.
- **`UIRoot.UIScale` has no reader.** The property is public and set from the view metrics. `UIRoot.UpdateMetrics` invalidates the desktop layouts when the metrics change, and no other code reads `UIScale` or `UIRoot.Metrics` (found by `rg`). The window scale of a data-driven screen comes from `ScaleUI` and `DataDrivenScreen`, not from `UIScaler`. See D19.
- **Disposing a `UIRoot` does not dispose its screens or its GPU objects.** `UIRoot.Dispose` clears the stack, which only calls `Hide` on each screen, and releases the fonts and the asset provider. It does not dispose the runtime's `SpriteBatch`, `PrimitiveBatch` or content manager, and the handlers its `ViewRenderHost` and `CasaDesktopRuntime` added to the game's `PreviewUpdate` and `EndUpdate` are never removed. A disposed `UIRoot` therefore stays reachable from the game. See D5 and D20, and [Memory and ownership](../architecture/ui-screens.md#memory-and-ownership).
- **Comment of `ScreenStack.Update`.** The comment says "lowest blocking screen"; the code starts at the topmost blocking screen (`TopBlockingScreen`). See D25.
- **Texture failures are silent.** `CasaUIAssetProvider.TryLoadTexture` returns `false` on any exception and logs nothing. See D8.
- **Allocations in drawing and input.** `ViewRenderHost.GetMouseState` runs a LINQ `FirstOrDefault` with a capturing lambda at each read. Gradient fills, circle and ellipse strokes, mask clips and `UIRoot.IsPointerOverUI` also allocate. See D6, D7 and D18, and [Performance constraints](../architecture/ui-screens.md#performance-constraints).
- **`TryResolveImage` has no cache and grows its hold lists.** Resolving the same sprite name again adds to the held lists until the provider is disposed. See D14.
- **A disposed font can stay registered.** `UIFontRegistry.OnFontDisposed` keeps an entry that still has holders. See D16.
- **Stale comments.** Two `TODO` comments in `CasaDrawTransaction` describe things that are implemented. See D17.
- **State of the device after the UI.** Whether the backend or the caller must leave the `GraphicsDevice` in a clean state between the UI and the post-UI overlays is an open question for the author. See D23.
- **Which path writes a `.uiscreen`.** `UIScreenAsset` only has `Load`. `EditorAssetJsonSerializer.SaveUIScreenAsset` writes the envelope, and the screen editor's `UIScreenPreviewPanel.TrySaveDocument` writes the XAML file, and the `world_attachments` key of the `.uiscreen` when it changed (ADR-0435). It refuses to write an envelope that has a malformed field. Whether such a field is lost when `SaveUIScreenAsset` rewrites the envelope is an open question for the author. See D24.
- **Preview resolution.** The runtime reads `preview_resolution` and ignores it. The editor preview starts a newly opened asset at that size (`UIScreenPreviewPanel.LoadAsset`, ADR-0277), while the `screen-editor` spec says the preview does not use it. The two sources disagree. See D4 and [the screen-editor spec](../../openspec/specs/screen-editor/spec.md).
- **`FirstScreenName` applies to every project.** A name that designates no screen asset stops the game when the first world loads, also in a project with a gameplay DLL (`OpenFirstScreen`, `AcquireScreenAsset`).
- **Partial backend functions.** `CasaDrawTransaction` throws `NotImplementedException` in four methods when the rasterizer culls faces; those are guards, and every rasterizer of the backend uses `CullMode.None`, so they are not reached. See [Errors in the architecture document](../architecture/ui-screens.md#errors).

## Performance

- Keep `Update` of a screen free of allocation and name lookups. Use `MGTextBlock.SetText(ReadOnlySpan<char>)` for a text that changes every frame; the technique is in [the MGUI backend page](casaengine-mgui-backend.md#allocation-free-text).
- `HudScreen.Update` in the demo builds a string every frame (`_timeLabel.Text = $"..."`). It is a demo, and not an example to follow on a hot path.
- Each `UIRoot` costs a `SpriteBatch`, a `PrimitiveBatch(1024)` and a content manager. A world UI adds a render target and a second `UIRoot`.
- The costs the engine adds on its own are listed in [the architecture document](../architecture/ui-screens.md#performance-constraints).

## Common errors

| Symptom | Cause (site) |
|---|---|
| The game stops when the first world loads | `FirstScreenName` names no screen (`GameManager.OpenFirstScreen`, `XamlUIScreenBase.AcquireScreenAsset`), or no active view hosts a UI |
| `UIScreen asset '<file>': ...` at screen open | Invalid envelope: unknown action type, missing target, button with an unknown `CommandName`, and so on. The list is in [Data-driven screens](data-driven-screens.md#errors) |
| `UIScreen XAML file '<x>' ... was not found. Tried ...` | `UIScreenLoader.ResolveSourceXamlPath`: none of the three candidate paths exists |
| `XamlLoaderException` with a file, line and column | Strict XAML parsing: unknown element, a name declared twice (`UIScreenLoader.Load`) |
| `Screen '<Type>' expects a control named '<name>'` | `XamlUIScreenBase.FindControl`: the name is absent or belongs to another control type |
| `UI input mapping '<file>': ...` at the first view | `UINavigationInput` refused the mapping: a required action missing, an analog input, a mouse binding |
| Image or texture of the UI not shown, no message | `CasaUIAssetProvider.TryLoadTexture` returns `false` silently (D8) |

## Links

- Guides: [Data-driven screens](data-driven-screens.md) (commands, fades, navigation, first screen, cutscene-driven screens, video), [Dialogue and fonts](dialogue-and-fonts.md), [Screen effects](screen-effects.md), [MGUI backend](casaengine-mgui-backend.md), [Backend extensibility](casaengine-mgui-backend-extensibility.md), [Cameras and views](cameras-and-views.md), [Input](input.md).
- Architecture: [UI screens architecture](../architecture/ui-screens.md).
- Editor and tutorial: [Screen editor](../editor/ui-screens-editor.md), [UI screen tutorial](../tutorials/ui-screen.md).
- Specs: [`ui-screen-commands`](../../openspec/specs/ui-screen-commands/spec.md), [`screen-editor`](../../openspec/specs/screen-editor/spec.md).
- Review: [retrodoc-review-ui-screens.md](../audits/retrodoc-review-ui-screens.md).
- ADR: [0078](../decisions/0078-ui-screens-declare-commands-in-data.md), [0079](../decisions/0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md), [0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md), [0081](../decisions/0081-screen-fades-and-waits-in-data-driven-commands.md), [0082](../decisions/0082-screens-run-a-command-on-open-and-mark-the-focus.md), [0038](../decisions/0038-game-screens-are-assets-bound-to-view-models.md), [0070](../decisions/0070-view-layout-area-and-window-ui.md), [0278](../decisions/0278-a-screen-may-fill-the-view-in-design-pixels.md).
