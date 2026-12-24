# Data-driven screens

> **Status:** Implemented
> **Verified against:** `1b3c049a7`; section "Buttons of a player": `cb1253824`; section "Screens opened with parameters": the change `add-ui-screen-open-parameters`, 2026-12-23; section "A class of the game for a screen": the change `add-ui-screen-class`, 2026-12-23; the timed screens of a cutscene in seconds (ADR-0392) against `5a4351c74`
> **Verification:** manual check missing
> **Summary:** How a project with no gameplay DLL opens XAML screens, wires buttons to data-declared command actions, navigates with a UI input mapping, fades, animates its elements, plays named animation trees, starts commands on inputs, plays videos, chains timed screens from a startup cutscene and offers an options menu bound to the player settings.
> **Code:** `CasaEngine/Framework/UI/DataDrivenScreen.cs`, `CasaEngine/Framework/UI/MGUI/UIScreenAsset.cs`, `CasaEngine/Framework/UI/ScreenSelectors.cs`, `CasaEngine/Framework/UI/ScreenInputBindingRows.cs`, `CasaEngine/Framework/UI/UINavigationInput.cs`, `GameManager.OpenFirstScreen`

The system as a whole (stack, bases, world UI, scaling) is in [UI screens](ui-screens.md); this page is the data-driven part. A project with no gameplay DLL can open a XAML screen, wire its buttons to actions and change world from its data alone. The decisions are ADR-0078, ADR-0079, ADR-0080, ADR-0081, ADR-0082, ADR-0334, ADR-0335, ADR-0336, ADR-0337, ADR-0338, ADR-0460, ADR-0463, ADR-0464, ADR-0474 and ADR-0480. `Projects/SampleProject` is the working example, and `Projects/PixelUiSample` adds a design resolution, a bitmap font, its own keys, a screen fade, a subtractive image, a fade when a screen opens, choices that fade and slide in after it, a marker on the focused button hidden during waits, several inputs per action, a title that navigates up and down only, an options menu and a screen that exchanges the buttons of a player.

A project with a DLL keeps every existing path: a `XamlUIScreenBase` subclass reads none of the fields below. `FirstScreenName` applies to every project, though: a value left in a project with a DLL opens that screen, and one that names no screen stops the game when the first world loads.

## Opening the first screen

Name the screen in the project file, by its catalogue name or its id:

```json
"FirstScreenName": "Main Menu"
```

The engine opens it once, after the first `WorldLoaded`, on the active view. In the runtime, a name with no view hosting a UI throws. The Launcher provides that UI. The editor, in edit mode and in Play-in-Editor, opens nothing.

## The envelope

A `.uiscreen` has optional fields besides its XAML source. A field left out keeps its default and is not written back. The fields below are read by `UIScreenAsset.Load` and acted on by `DataDrivenScreen`; the other fields of the file (`theme_name`, `preview_resolution`, `design_time_data_file`, `resource_files`) are listed in [UI screens](ui-screens.md#configuration).

```json
{
  "id": "5b65a744-7adb-4d93-bca0-6afe15a6d6ec",
  "name": "Main Menu",
  "source_xaml_file": "main-menu.xaml",
  "is_modal": false,
  "default_focus": "btnPlay",
  "fonts": [ "pixel-block" ],
  "ui_commands": [
    {
      "name": "Play",
      "actions": [
        { "type": "play_sound", "target": "menu_click" },
        { "type": "change_world", "target": "NextWorld.world" }
      ]
    }
  ]
}
```

- `is_modal`: the screen blocks the screens below it. They stay drawn and receive no `Update`. A click on a data-driven screen below is dropped; a screen with its own class still handles its clicks.
- `fill_view`: `true` makes the root window take the whole view, measured in design pixels at the whole factor of the design resolution, or at 1 without one (ADR-0278). `DataDrivenScreen.PrepareFill` clears the four size bounds of the window (`MinWidth`, `MinHeight`, `MaxWidth`, `MaxHeight`) whatever their origin, so the window always takes the size of the view, and it follows a change of the view bounds. A window placed by alignment is refused. Without `fill_view` the window keeps the size its XAML declares.
- `default_focus`: the name of the XAML element that takes the keyboard focus. Left out, MGUI decides, except when another screen holds the focus: the first button able to take it does.
- `fonts`: the catalogue names or ids of the `.fnt` assets the screen holds for its lifetime. See [Pixel screens](#pixel-screens).
- `ui_commands`: the commands the screen offers. A command name is unique within a screen, and two screens may use the same name.
- `focus_wrap`, `cancel_command`, `move_command`, `navigation_directions`: how the screen reacts to navigation. See [Navigation](#navigation).
- `on_open_command`: the name of a command that starts when the screen loads, before its first frame. It accepts only `play_sound`, `fade_screen`, `wait_fade`, `animate`, `wait_animations` and `play_animation`: the screen is not on the stack yet, so anything else is refused at load (ADR-0082, ADR-0334, ADR-0345). A `wait_fade` or a `wait_animations` here blocks the screen until the fade ends, like any wait. A fade started here shows `from` on its first frame on a project's first screen only: a screen opened by `open_screen` opens on a frame with a normal elapsed time, so its fade shows a first step at once, see [Fades](#fades). The command starts at load because every way of opening a screen goes through it, so the fade runs from the frame the screen opens, whichever way it opened. A first screen gets its first `Update` before its first frame, and a screen opened by `open_screen` gets it on the frame it opens, inside the loop that ran the action, except when the same list of actions closes the screen that opens it (D10, see [Limits](#limits)). Whether the window of a screen opened by `open_screen` is first drawn on the frame of the action or on the next one is an open question, see [Limits](#limits).
- `world_attachments`: how the elements that follow a point of the world are placed (ADR-0435). The entries are read and checked at load, but only code says what an element follows (`AttachToWorld`): no action does, so without code these elements stay hidden. See [Elements attached to the world](ui-screens.md#elements-attached-to-the-world).
- `ui_animations`, `input_commands`: named animations and inputs that start commands. See [Screen animations and input commands](#screen-animations-and-input-commands).
- `input_binding_rows`: rows that exchange the gamepad buttons of a player. See [Buttons of a player](#buttons-of-a-player).
- `screen_class_name`: the full name of the class of the game that runs the screen. See [A class of the game for a screen](#a-class-of-the-game-for-a-screen).
- `parameters`: the values the screen can be opened with. See [Screens opened with parameters](#screens-opened-with-parameters).
- `selectors`, `remember_state`: elements that pick one option among several, and a screen that finds its focus again. See [Options menus](#options-menus).
- `focus_markers`: pairs `{ "element": "btnStart", "marker": "cursorStart" }` of XAML names. The marker is visible only while the element holds the keyboard focus, and it keeps its place when hidden. A marker can sit beside its button on a `Canvas` or inside the button, and one element can have several markers. The load refuses a marker named by two pairs, because only the last pair would drive it, and a marker that is, or contains, the element of any pair, its own or another one: hiding it would hide that element too and take its keyboard input. `CanHandleInputsWhileHidden` does not lift this refusal (ADR-0082).
- `hide_focus_markers_while_blocked`: `true` hides every marker of `focus_markers` while a list of this screen waits, see [Fades](#fades). `false` by default, and written back only when `true` (ADR-0335).

A button reaches a command with its existing XAML property, also shown in the screen editor's inspector:

```xml
<Button Name="btnPlay" CommandName="Play" Content="Play" />
```

A button with no `CommandName` is legal and does nothing.

## Actions

A command runs its actions in order, on the `Update` that follows the click or the Enter key. A list has no conditions, and the only things it can wait for are a screen fade and the element animations of its screen.

| `type` | `target` | Effect |
|---|---|---|
| `open_screen` | Screen asset name or id | Opens a new screen on top of the others, with the values of its optional `parameters`. See [Screens opened with parameters](#screens-opened-with-parameters) |
| `close_screen` | None | Closes the screen running the action |
| `change_world` | World file, as written in the catalogue | Loads that world. Its screens close with the old view |
| `play_sound` | Sound asset name or id | Plays the sound. It goes on after the screen closes. A sound with an `exclusion_group` stops the voices of that group (ADR-0083) |
| `quit` | None | Quits the game |
| `fade_screen` | None | Starts a screen fade. See [Fades](#fades) |
| `wait_fade` | None | Holds the rest of the list until no fade runs |
| `animate` | XAML element name | Animates one property of that element. See [Element animations](#element-animations) |
| `wait_animations` | None | Holds the rest of the list until no animation started by an `animate` of this screen runs |
| `play_animation` | Name of an animation declared in `ui_animations` | Starts the animation and goes on at once. See [Screen animations and input commands](#screen-animations-and-input-commands) |
| `save_settings` | None | Writes the player settings to their file, then runs the command of the result. See [Options menus](#options-menus) |
| `reload_settings` | None | Gives the player settings the values of their file, then runs the command of the result |
| `reset_setting` | Name of a declared player setting, or one per value of a parameter | Gives that setting its declared default back. Nothing is written |

## Fades

```json
{
  "name": "Start",
  "actions": [
    { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 1.5 },
    { "type": "wait_fade" },
    { "type": "change_world", "target": "BlackWorld.world" }
  ]
}
```

`fade_screen` drives the service described in [screen-effects.md](screen-effects.md). All its fields but `sort_order` are required, and none has a default:

- `layer`: `AboveUI` darkens the UI with the world, `BelowUI` leaves the UI on top.
- `blend_mode`: `Opaque`, `AlphaBlend`, `Additive` or `Subtractive`.
- `from`, `to`: `[r, g, b]` or `[r, g, b, a]`, whole numbers from 0 to 255. Without the fourth value the alpha is 255. A subtractive fade to black goes from `[0, 0, 0]`, which changes nothing on screen, to `[255, 255, 255]`. An alpha fade goes from `[0, 0, 0, 0]` to `[0, 0, 0, 255]` with `AlphaBlend`.
- `duration_seconds`: zero or more. Zero applies `to` at once, and a `wait_fade` after it does not wait.

One field is optional:

- `sort_order`: a whole number, the order of the fade among the screen-space layers of the view (ADR-0391): a higher order draws later, above. The scene's 2D layer is at 200 and the interface at 1000 by default, so `300` puts the fade above the 2D layer and under the interface, and `1500` above the interface. With `sort_order` the fade is a screen-space layer under any camera, whatever `layer`. Without it the order follows from `layer`, as before, and a fade without the key clears the order an earlier fade gave. See [screen-effects.md](screen-effects.md).

`wait_fade` waits for any fade of the service, not only the one of its own list. With no fade running it goes straight on.

Only `play_sound`, `fade_screen`, `animate`, `play_animation` and `reset_setting` can come before a `wait_fade` or a `wait_animations`, along with another wait. What comes after it is free. `close_screen`, `change_world`, `quit` and an `open_screen` that opens a modal screen would leave nothing to resume the list, so the file is refused rather than the list dying with no sign. An `open_screen` that opens a non-modal screen would not stop the list, and is refused all the same: the check reads the type of the action, not the screen it opens.

While a list waits:

- no command runs: a second confirm, a Cancel and a focus move are dropped;
- the mouse presses nothing, gives no focus and scrolls nothing: a press and a wheel turn are marked as handled before any window sees them, so a button pressed during the wait and released after it runs nothing (ADR-0335). Hovering goes on and moves no focus;
- the keyboard and the gamepad run nothing and move no focus, for as long as the waiting screen is at the top, so a focus that exists stays where it is. With nothing focused, a key or a button of the gamepad MGUI reads (the first, unless [`UIGamePads`](#the-gamepads-that-drive-the-ui) leaves it out) still gives the focus, as outside a wait, and the marker of that element shows, because MGUI's input mode and auto-focus do not stop. That the input mode and the auto-focus go on is what MGUI documents for `MGDesktop.IsNavigationInputSuspended` ("with nothing focused, a key or a button gives the focus"), and the raw navigation path of `MGDesktop` is the only thing the suspension gates (`ReadsRawNavigationInput`). The measurement that the first key gives the focus to the first button and the next ones move nothing was made on a headless desktop, with and without a mapping;
  > **Unverified:** that measurement was not repeated, and no test of `CasaEngine.Tests/UI` covers a key pressed during a wait with nothing focused. `DataDrivenScreenTests.DuringAWait_AMappedProjectIgnoresItsKeys_AndTheFocusStays` and `DuringAWait_MGUIsOwnPathStops_AndTheFocusStays` cover the focus that already exists. Question: does the first key during a wait give the focus to the first button on both input paths?
- the markers of `focus_markers` stay as they are, unless the screen sets `hide_focus_markers_while_blocked`: then all of them hide on the frame the wait starts and the marker of the focused element shows again on the frame it ends;
- a key or a button held through the wait fires nothing when the wait ends, until it is released, with one exception listed in [Limits](#limits) for a change of world;
- a screen that closes drops the rest of its list, a change of world from code included.

All of this applies to a `wait_animations` as well as to a `wait_fade` (ADR-0335).

The frames, counting the frame of `fade_screen` as the first: the service updates after the UI, so the first step of the fade shows on that frame. The list goes on during the frame after the one that reached `to`, so that frame is drawn at `to` before `change_world` runs. The first frame of the next world still shows the overlay at `to`.

A fade started when the world starts, by `on_open_command` on the first screen for instance, starts later, because a world's time starts at its first frame (ADR-0082). The first frame shows `from` on either kind of step.

- Under a fixed step the second frame shows the first step, and a fade of N steps reaches `to` on frame N + 1: 51 steps of 5 draw 255, 250, then 5 by 5 down to 0 on frame 52.
- Under a variable step, the default, the next two frames get only the gap since the last one was presented, so the first visible step is small and comes later. Over four runs in the Launcher those gaps read 0.2 to 3 ms, and a fade of 0.85 seconds drew 255, 254, 254, then 250 or 251.

  > **Unverified:** the four Launcher runs (gaps of 0.2 to 3 ms, the values drawn) are measurements made outside the repository. The Launcher was not run in this pass, so they were not repeated. `ScreenEffectService.Update` was read: with a frame count it adds one step per call and ignores the elapsed time, otherwise it adds `elapsedSeconds`; the fixed-step counts above are that arithmetic, not a measurement. Question: which gaps and values does a variable-step run read now?

A screen opened by `open_screen` is not at the start of a world, so its fade counts like one started from the UI: a popup with the fade above drew 250 on the frame it opened, then 5 by 5 down to 0 on frame 51 counted from that one, under a fixed step. When its window is first drawn (the second of those frames, at 245, when measured) is an open question since ADR-0312, see [Limits](#limits).

> **Unverified:** the 250 and 245 values and the frame counts of this popup were measured in the Launcher under a fixed step, before the layout moved to `UIRoot.Draw` (ADR-0312), and were not repeated. Since that move the window of a popup is laid out before the draw of the frame that opens it (`UIRoot.LayOutBeforeDraw`), so the "first drawn on the second of those frames" above may no longer hold. Question: what do the frames read now?

Nothing of what the world took to start is replayed. Under a fixed step, MonoGame would otherwise run 30 Updates before the first frame and 26 before the second, so a fade of 51 steps would show on one frame at 110, then at 0. A late frame later on is not protected, see [screen-effects.md](screen-effects.md), section 5.2.

A world used with a fade above the UI declares an entity with a `Camera2dComponent`, like `Projects/PixelUiSample/TitleWorld.world`: the veil is only placed for that camera. A world with no camera gets a 3D one. The sample without its camera was still fully covered at 960x540, but that is one measure and nothing guarantees it (ADR-0033).

> **Unverified:** the 960x540 measurement of the sample without its camera was made outside the repository and was not repeated (no project of `Projects/` was run in this pass). Question: is the veil still fully covering without a `Camera2dComponent`?

A step of exactly so much per frame is described in [screen-effects.md](screen-effects.md), section 5.2.

## Element animations

```json
"on_open_command": "Open",
"ui_commands": [
  {
    "name": "Open",
    "actions": [
      { "type": "animate", "target": "Choices", "property": "Opacity", "from": 0, "to": 1, "duration_seconds": 0.6, "easing": "QuadOut" },
      { "type": "animate", "target": "Choices", "property": "RenderTransform.Translation", "from": [ 0, 8 ], "to": [ 0, 0 ], "duration_seconds": 0.6, "easing": "QuadOut" },
      { "type": "wait_animations" }
    ]
  }
]
```

`animate` starts one MGUI property animation on the XAML element named by `target` (ADR-0334). Two `animate` in a row run together: the action does not wait, a `wait_animations` does.

- `property`: an animation path of MGUI's registry, such as `Opacity`, `RenderTransform.Translation`, `RenderTransform.Scale`, `RenderTransform.Rotation` or a colour path. The engine adds `Image.TextureColor`, the tint of an `Image`, which reads white when the image has none. Only a path whose value is a float, a `Vector2` or a `Color` can be animated from a screen, and the path must apply to the element: `Image.TextureColor` on a `Button` is refused.
- `to`: required. A number for a float path, `[x, y]` for a `Vector2` path, `[r, g, b]` or `[r, g, b, a]` of whole numbers from 0 to 255 for a `Color` path, the alpha being 255 when left out.
- `from`: optional, in the same form. Left out, the animation starts from the value the property has when it starts.
- `duration_seconds`: required, zero or more.
- `delay_seconds`: optional, zero or more, 0 by default. A delayed animation writes nothing until its delay ends, so the element keeps its value meanwhile: give the XAML the starting value, as the sample does with `Opacity="0"`, rather than counting on `from` during the delay.
- `easing`: optional, a name of MGUI's easing registry such as `Linear`, `QuadOut` or `CubicInOut`. `Linear` by default.

The animation holds its last value once it ends. A new animation on the same element and path replaces the one that runs. Closing the screen cancels its animations, and so does a window that closes. The editor writes a whole number without a decimal point.

`wait_animations` waits for the animations started by an `animate` of this screen only: a transition of MGUI's theme or an animation started by code does not hold it. With none running it goes straight on. A screen that waits does not allocate while it waits.

## Subtractive images

An `Image` takes a `BlendType` (MGUI's ADR-0024). `Subtractive` takes the color of each texel from what is below it, saturates at 0, and leaves the destination alpha alone. The attribute is optional, and left out the image draws as before.

```xml
<OverlayPanel>
  <Image SourceName="cursor-body" Stretch="None" />
  <Image SourceName="cursor-shade" Stretch="None" BlendType="Subtractive" />
</OverlayPanel>
```

`Subtractive` ignores the alpha of the texture: every texel with a color subtracts, whatever its alpha. So an image that mixes opaque and subtractive texels is two sprites stacked as above, each with the other's texels transparent black. In `Projects/PixelUiSample`, a shade of 112 on a background of (208, 176, 128) gives (96, 64, 16) exactly, under a window scaled by 3.

The blend state is CasaEngine's: `CasaMonoGameRenderInterop.BlendMap` maps `BlendType.Subtractive` to `BlendFunction.ReverseSubtract` with `One` and `One` for the color, and to `Add` with `Zero` and `One` for the alpha, which keeps the destination alpha. The test `CasaMonoGameRenderInteropTests.Subtractive_TakesTheSourceFromTheDestination_AndKeepsTheDestinationAlpha` checks those values. The `BlendType` attribute of `Image` itself is MGUI's (MGUI ADR-0024).

> **Unverified:** that pixel result (96, 64, 16) is a Launcher measurement, not covered by a test and not repeated. That the color saturates at 0 is the clamp of the GPU blend unit; it was not read or measured here. Question: does the Subtractive blend of this image read (96, 64, 16) on the current build and GPU?

With a `BlendType` other than `AlphaBlend`, a `Brightness` above 1 draws as at 1.

## Pixel screens

A project can write its screens in design pixels and have them follow the window at a whole factor. It sets `ScaleUI` on its virtual resolution (ADR-0048). The key is optional, and left out nothing changes:

```json
"VirtualResolution": { "Width": 320, "Height": 180, "Mode": "IntegerFit", "ScaleUI": true }
```

The factor `k` is the one of the virtual resolution: the largest whole number that fits, and at least 1. It is derived from the window and never written in data. Every data-driven screen then:

- sets its window's `Scale` to `k`, and sets it again when the window changes size;
- reads `Left` and `Top` in the XAML as design pixels and places the window at `Left * k`, `Top * k`. A `Scale` in the XAML is overwritten.

Everything else in the XAML is in design pixels too, and the mouse follows. A window under `k` has its sizes, its fonts and its 1-pixel borders drawn as blocks of `k` by `k` pixels:

```xml
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
        Left="40" Top="20" Width="240" Height="140" WindowStyle="None" IsCloseButtonVisible="False" CanCloseWindow="False">
```

A window placed by alignment, with `ScreenHorizontalAlignment` or `ScreenVerticalAlignment`, is refused under this scale: declare its `Left` and `Top`.

### Bitmap fonts

A screen names its fonts in `fonts`, by catalogue name or id, and a text element names the `face` of the `.fnt` in its `FontFamily`:

```xml
<TextBlock FontFamily="pixel-block" Foreground="White" Text="PIXEL UI SAMPLE" />
```

The screen takes its holds before its XAML loads and gives them back when it closes, through the game's `UIFontRegistry` (ADR-0036). Catalogue the `.fnt` with the type `fnt`, and its page PNG next to it: a `.fnt` names its pages relative to itself. Give the PNG a catalogue name of its own: the catalogue keeps one asset per name, the last it reads, so a PNG named like its `.fnt` hides the font, and the error then names the PNG. A bitmap font keeps its own size, so `FontSize` has no effect on it.

Things measured on `Projects/PixelUiSample`, in the Launcher:

> **Unverified:** the three observations below come from Launcher runs made when the feature was written and were not repeated here. The padding is MGUI's default for a `TextBlock`; its value was not found in the MGUI code that was read. Question: do the three observations still hold in the Launcher, and what is the default padding of an MGUI `TextBlock`?

- A `TextBlock` has a default padding of 1 design pixel, which moves the text by `k` pixels. Set `Padding="0"` to place text exactly.
- The `lineHeight` of the `.fnt` is the height of a line, and a glyph with no `yoffset` starts at the top of it.
- Each button of the sample holds a `TextBlock` that names the font. A button whose text is its `Content`, or a font set by a style, has not been tried.

## Navigation

Without any of this, MGUI reads the keyboard and the gamepad with its fixed tables: arrows, Enter, Space, Escape, the D-pad, A and B.

### The input mapping

A project names a `.buttonsMapping` asset, by catalogue name or id. The key is optional, and left out nothing changes:

```json
"UIInputMapping": "ui-input"
```

The UI then reads that file instead of MGUI's tables. An entry whose name is that of a UI action of `InputAction` binds that action. Any other entry is left alone, so one file can serve gameplay as well.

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

- `Submit`, `Cancel`, `NavigateUp`, `NavigateDown`, `NavigateLeft` and `NavigateRight` are required. The other UI actions, such as `NavigateNext` or `OpenContext`, are optional.
- An entry has two inputs, `key_button` and `alternative_key_button`, usually a key and a gamepad button.
- Tab, Home, End, PageUp and PageDown keep their usual meaning when the mapping does not bind them, Shift+Tab included.
- While an editable text box has the focus, a key MGUI's tables do not know stays text: a letter bound to Cancel does not cancel. A key the focused text box reserves stays its own too: a space bound to Cancel is a space.

### The gamepads that drive the UI

By default the first gamepad alone drives the UI. The optional project key `UIGamePads` (ADR-0460) chooses others:

```json
"UIInputMapping": "ui-input",
"UIGamePads": "All"
```

- `"All"` is every gamepad from 1 to 4. A list, such as `[1, 2]`, is only those: distinct numbers from 1 to 4, and not empty.
- Every UI action, and every entry an `input_commands` names, is then read on each chosen gamepad. The `game_pad_number` of the entry has no effect on the UI any more; it keeps its meaning for gameplay.
- An action fires when it goes from held by no gamepad to held by one. A second player who presses it meanwhile adds nothing. There is one focus and one repeat, shared by all.
- A button held on one gamepad when the screen opens does not count until it is released, and does not mask the same button of another gamepad.
- A chosen gamepad that is absent is at rest. Unplugged while it holds a direction, it stops the repeat; plugged in while a screen is open, it works without a reload.
- The key needs a `UIInputMapping`, and the choice holds for the whole game: no screen and no code changes it while the game runs.

### Several inputs for one action

An entry can bind more than its two inputs with `additional_bindings` (ADR-0336). The key is optional, and an entry without it reads as before:

```json
"additional_bindings": [
  { "input_device": "Keyboard", "key": "Enter" },
  { "input_device": "GamePad", "game_pad_button": "Start" },
  { "analog_axis": "LeftStickY", "invert": true, "dead_zone": 0.5, "release_threshold": 0.75 }
]
```

- A key button gives `input_device` and the field of that device only: `key` for `Keyboard`, `game_pad_button` for `GamePad`, `mouse_button` for `Mouse`. The names are those of the enums, compared without case. A number is refused.
- A half axis gives `analog_axis`: `LeftStickX`, `LeftStickY`, `RightStickX`, `RightStickY` or `Triggers`, the right trigger minus the left one. It is held while the axis value, negated when `invert` is `true`, is at or above `dead_zone`. `invert` is `false` by default and `dead_zone` 0.75, which must be greater than 0 and at most 1. A binding with both `analog_axis` and `input_device` is refused.
- Once held, a half axis stays held until its value drops below `dead_zone` times `release_threshold`, so a stick resting on the threshold does not press again and again (ADR-0338). `release_threshold` is a fraction greater than 0 and at most 1, 0.75 by default, the value Unity's source gives its `buttonReleaseThreshold`. 1 releases the axis below `dead_zone`, with no hysteresis. It is written back only when it is not the default. The UI and gameplay both apply it.
- The UI reads every binding, its first two inputs included: an action is held while any of them is. A half axis binds only a direction, so the left stick can move the focus next to the D-pad. Repeat treats it like a held key.
- For gameplay, `Pressed` is true while any binding is held. `Value` still comes from the entry's own analog fields.
- The editor writes `additional_bindings` only when the list is not empty.
- A half axis also takes `axis_dead_zone`, the continuous dead zone of an analog entry (ADR-0342). It rescales the raw axis before `invert`, `dead_zone` and `release_threshold` apply; see [player-input.md](player-input.md#axis-dead-zone-of-an-analog-action).

### The `AnyKey` device

[ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md) adds the value `AnyKey` to `input_device`. An entry that carries it reacts to a new press of any key of the keyboard. It is meant for `ExitOnInput` ([cut-scene doc](cutscene_commandes_sequentielles_async_coroutine.md#exitoninput)) and other readers of a mapping that go through `InputMapping`. `Projects/VideoSpriteSample` has an example mapping.

The JSON format of `key_button` does not change: its four fields stay required, and a missing one fails the load as before. For `AnyKey`, `key`, `game_pad_button` and `mouse_button` are read and ignored; write them like this:

```json
"key_button": { "key": "None", "game_pad_button": "None", "mouse_button": "LeftButton", "input_device": "AnyKey" }
```

- **Press, not hold.** The input is pressed on the frame a key is down that was up on the previous frame of the `KeyboardManager`. A key that stays down gives nothing more.
- **Keys that do not count.** Shift, Control, Alt and Windows (left and right) alone never count. Shift+A and Ctrl+A count (the letter is a new press). **While an Alt or a Windows key is held, nothing counts**, so Alt+Tab, Alt+F4 or Windows+D do not trigger the input.
- **One edge for two consecutive presses.** The entry reports a press, and a reader that reacts to the edge (`Pressed` and not `PressedPreviousFrame`, as `ExitOnInput` does) sees one edge when new keys go down on two consecutive frames. This is a known limit.
- **The arming rule of `ExitOnInput` is unchanged**: a key held when the watch is armed does not trigger it.
- **UI navigation ignores it.** `UINavigationInput` binds only the `Keyboard` and `GamePad` devices, so an `AnyKey` entry named like a UI action binds nothing.
- Reading it does not allocate: the `KeyboardManager` uses `GetPressedKeyCount` and `GetPressedKeys` on a reused array.
- Not done: an "any button" of the game pad or of the mouse.

### Repeat

A direction moves when it is pressed, then repeats. `repeat_initial_delay_ms` is the wait before the first repeat, 350 by default, and `repeat_interval_ms` the time between two repeats, 120 by default. Each is written back only when set.

Everything else fires once per press, so a held confirm does not run a command again.

There is one timer for all inputs, started again whenever the set of held inputs changes. Pressing or releasing anything during a hold, the second input of the same action included, delays the next repeat by the full initial delay.

Repeat follows the game time, checked once a frame, so a real interval is rounded up to a whole number of frames.

### What a screen declares

```json
"default_focus": "btnStart",
"focus_wrap": "vertical",
"cancel_command": "Back",
"move_command": "Move",
"ui_commands": [
  { "name": "Back", "actions": [ { "type": "close_screen" } ] },
  { "name": "Move", "actions": [ { "type": "play_sound", "target": "cursor_move" } ] }
]
```

- `focus_wrap`, `vertical` or `horizontal`: the first and the last focusable element are joined, up and down or left and right. The order is MGUI's: `TabIndex`, then top, then left. It works with or without a mapping.
- `cancel_command`: the entry of `ui_commands` that runs when Cancel reaches the screen at the top of the stack and nothing consumed it. An open combo box closes first. It needs a project with a `UIInputMapping`.
- `move_command`: the entry of `ui_commands` that runs when the keyboard or the gamepad moves the focus between two elements of this window, a wrap included. A move that stops at an edge moves nothing, so it runs nothing. It does not run for a default focus, for a focus that arrives from another screen, or in pointer mode. A move made while a modal screen freezes this one runs nothing either, then or later. That needs the focus on the frozen screen, which a modal screen with nothing to focus leaves there and a click on the frozen screen brings there. It works with or without a mapping.

- `navigation_directions`, `all`, `vertical` or `horizontal`: the directions that move the focus while this screen is at the top of the stack (ADR-0337). With `vertical`, left and right do nothing on that screen, and the reverse with `horizontal`. A direction held when it stops counting is ignored until it is released. Tab and the other actions that are not directions keep working. `all` by default, written back only when it is not. It needs a project with a `UIInputMapping`: only its reader leaves a direction out.

A command keeps its usual rules: the top of the stack only, run in `Update`, one at a time. A click, a Submit or a Cancel already waiting on that frame takes precedence over a move, which is then dropped.

## Screen animations and input commands

A screen can play named animations and start a command on an input of the project's UI mapping, with no code. The decision is ADR-0345.

This sits next to [Element animations](#element-animations) (ADR-0334). An `animate` action plays one property of one element, and a `wait_animations` holds the rest of its list, the navigation and the input commands with it. A named animation is a whole MGUI animation tree, with sequences, nested groups and repeats, that `play_animation` starts without holding the list: input commands keep running while it plays, and its end can run a command. A screen that must react to an input during a long animation, such as a title screen waiting for Start, uses a named animation.

### `ui_animations`

```json
"ui_animations": [
  { "name": "intro", "animation": { "version": 1, "root": { "kind": "Storyboard", "children": [ ... ] } } },
  { "name": "idle", "completed_command": "Exit", "animation": { "version": 1, "root": { ... } } }
]
```

- `name`: required, non-empty, unique within the screen.
- `animation`: the MGUI animation document of `UIAnimationSerializer` (`version`, `root`), kept as written: storyboard, sequence, delay, property or keyframes nodes, nested. A node targets the XAML element named by its `element`, else the element of its parent; the root targets the window of the screen. Durations are times, never frames.
- `completed_command`: optional, the name of an entry of `ui_commands`.

A group may hold other groups, at any depth: a nested group counts on its parent's timeline for its whole length, delay and repeats included, so a `Sequence` ends, and runs its `completed_command`, only after the last of its nested children.

Only the paths of `UIAnimationTargets` can be animated, for example `Opacity`, `RenderTransform.Translation`, `RenderTransform.Scale`, `RenderTransform.Rotation`, `Margin` or `TextBlock.TextProgress`. A fade or a blink uses `Opacity`, or `fade_screen` for the whole screen.

### Writing an animation from a tool

A tool that generates a screen, such as an importer, writes the `animation` document with the engine, without a window or a live element. It builds the tree with the MGUI animation types and names the XAML element each node targets (MGUI ADR-0048):

```csharp
UIPropertyAnimation<Vector2> slide = new(UIBuiltInAnimationTargets.Paths.RenderTransformTranslation)
{
    From = new Vector2(-320f, 0f),
    To = Vector2.Zero,
    Duration = TimeSpan.FromSeconds(0.2),
};
var root = new UISequenceAnimation().Append(slide);
string json = UIAnimationSerializer.Serialize(root, new Dictionary<UIAnimation, string> { [slide] = "logo" });

UIScreenAnimationData intro = new() { Name = "intro", Animation = JObject.Parse(json) };
```

The write refuses what the format refuses, a blank element name and a name given to a node outside the tree. It does not know the XAML: a name the screen does not declare fails when the screen loads.

### `input_commands`

```json
"input_commands": [ { "input": "start", "command": "Exit" } ]
```

`input` is the name of an entry of the project's UI `ButtonsMapping` (ADR-0080), `command` an entry of `ui_commands`. The command starts when the input is pressed, never while it stays down or repeats. Navigation inputs (the entries named after a UI `InputAction`, such as `Submit`) are refused: the navigation already reads them. Two entries may name the same input: a press runs the first one declared, by the rule of the pending command.

### `play_animation`

`{ "type": "play_animation", "target": "intro" }` starts the animation and the list goes on at once, in the same frame, like `fade_screen`. Nothing waits for the end of an animation: a chain is declared inside the tree (sequence, delay). The action is allowed in `on_open_command`, where the animation starts with the screen before its first frame, and before a `wait_fade`.

### What the load checks

The load fails, naming the envelope and the animation or input, on:

- an animation with no name, or a name declared twice;
- an animation that is absent or malformed: unknown version or node type, unknown property or a property its element does not carry, unreadable value, or a named element the XAML does not declare;
- a `completed_command` that names no declared command;
- a `play_animation` whose `target` is not a declared animation;
- an `input_commands` entry in a project with no `UIInputMapping`, with an input that is not in the mapping or that names a navigation action, or with an undeclared command.

### At run time

- **Same rules as a button click.** A `completed_command` or an input command goes through the same pending command: nothing starts while another command runs, or when the screen is not at the top of its stack. Inputs are read first in each `Update`, then animation endings; the first command retained wins. An animation that ends while a command started by an input waits for a fade starts nothing.
- **The list continues.** `play_animation` never blocks.
- **Restart.** Playing an animation that still runs restarts it from its beginning. Its `completed_command` starts once, at the end of the last play.
- **Completed or cancelled.** Only an animation that ends starts its `completed_command`; a cancelled one starts nothing. An idle delay is therefore the length of an animation: there is no timer.
- **Close.** When the screen closes, its running animations are cancelled and no `completed_command` starts.
- **A held input** starts its command once, on its press: it starts nothing more while it stays down, and nothing on a repeat.
- **The frame a screen opens.** A screen reads no input command on its first `Update`. A screen opened by a command gets that `Update` on the frame of the press that ran the command, and that press belongs to the screen that opened it: one press of `start` that opens a screen does not also run the `start` command of the new screen. The input runs it once released and pressed again.

### The UI clock

Animations advance with the MGUI animation clock, fed with the elapsed time of each frame, so a given time gives the same value at 30 and at 60 frames per second. That clock is not linked to the world time scale or to the pause of the world: a menu animation keeps its speed under both. It starts with the view, so a screen opened with a new world after a `change_world` plays its animations from their beginning (ADR-0082).

### Example

`Projects/PixelUiSample/Screens/splash.uiscreen`, opened by the SPLASH button of the sample's title screen:

```json
"on_open_command": "Open",
"ui_animations": [
  {
    "name": "Intro",
    "completed_command": "Leave",
    "animation": {
      "version": 1,
      "root": {
        "kind": "Sequence",
        "children": [
          { "kind": "Delay", "duration": "00:00:00.5" },
          { "kind": "Property", "element": "lblLogo", "path": "RenderTransform.Translation", "valueType": "Vector2",
            "duration": "00:00:00.4", "from": "-320,0", "to": "0,0", "easing": "Linear" },
          { "kind": "Sequence", "element": "lblPress", "repeatCount": 5, "children": [
            { "kind": "Property", "path": "Opacity", "valueType": "Single", "duration": "00:00:00", "to": "1" },
            { "kind": "Delay", "duration": "00:00:00.4" },
            { "kind": "Property", "path": "Opacity", "valueType": "Single", "duration": "00:00:00", "to": "0" },
            { "kind": "Delay", "duration": "00:00:00.4" } ] }
        ]
      }
    }
  }
],
"input_commands": [ { "input": "start", "command": "Leave" } ],
"ui_commands": [
  { "name": "Open", "actions": [
    { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 255, 255, 255 ], "to": [ 0, 0, 0 ], "duration_seconds": 0.5 },
    { "type": "play_animation", "target": "Intro" } ] },
  { "name": "Leave", "actions": [ { "type": "close_screen" } ] }
]
```

`splash.xaml` declares `lblLogo` (translated by `-320,0`) and `lblPress` (`Opacity="0"`), and the project's UI mapping has a `start` entry (key S, gamepad Start). The logo slides in after half a second, then the prompt blinks: a nested sequence shows it for 0.4 s and hides it for 0.4 s, and its children animate `lblPress`, the element of their group. `repeatCount` counts the iterations after the first, so the blink lasts 6 x 0.8 s and `Intro` ends 5.7 s after the screen opens. The press of `start` runs `Leave` at any time; with no press, the end of `Intro` runs it.

## Options menus

A screen can show, change, save and reload the [player settings](user-settings.md) with no code (ADR-0463). `Projects/PixelUiSample/Screens/options.uiscreen` is the working example. Try such a screen in the Launcher: a play session of the editor reads no `UIInputMapping` and opens no screen from data.

### Selectors

```json
"selectors": [
  { "element": "rowSound", "setting": "audio.output",
    "options": [
      { "value": "stereo", "marker": "stereoOn", "button": "btnStereo" },
      { "value": "mono", "marker": "monoOn", "button": "btnMono" } ] },
  { "element": "rowPlayer", "state": "player", "wrap": false,
    "options": [
      { "value": "one", "marker": "oneOn", "command": "ConfigureOne" },
      { "value": "two", "marker": "twoOn", "command": "ConfigureTwo",
        "available_when": { "gamepad_connected": 2 } } ] }
]
```

- `element`: the XAML element that takes the focus. While it holds it and the screen is at the top, left and right choose the previous or the next option and do not move the focus, even on a screen whose `navigation_directions` is `vertical`. A held direction repeats as the UI input mapping says. A selector needs a project with a `UIInputMapping`.
- `setting` or `state`, exactly one. `setting` names a declared player setting: a choice changes the active value at once, writes nothing, and the options must be exactly the permitted values (`"true"` and `"false"` for a boolean). `state` is a name only this screen knows; it starts on its first option.
- `wrap`: `true` by default. `false` stops at the ends.
- `options`, at least two, each with a `value` and, all optional:
  - `marker`: the XAML element visible only while the option is chosen. It keeps its place when hidden. The screen draws what it wants with it; the engine shows nothing by itself.
  - `button`: a `Button` whose click chooses the option, for the mouse. It stays an ordinary button for the keyboard, which can focus and confirm it.
  - `command`: the entry of `ui_commands` that runs when the element of the selector, a `Button`, is confirmed or clicked while the option is chosen. Without any `command`, the button keeps its own `CommandName`.
  - `available_when`: the only condition is `gamepad_connected`, from 1 to 4. An option that is not available is skipped by left and right and ignores its button. If it is already chosen it stays shown, and its command does not run. The gamepad is looked at when the player acts, so one plugged in while the screen is open counts.

A selector on a setting shows the active value whoever changes it: a reload, a reset or the game's code.

### Saving, reloading, resetting

```json
{ "name": "Save", "actions": [
  { "type": "save_settings", "succeeded_command": "SayDone", "failed_command": "SayFailed" } ] },
{ "name": "Reload", "actions": [
  { "type": "reload_settings", "succeeded_command": "SayDone", "not_found_command": "SayNoFile", "failed_command": "SayFailed" } ] }
```

- `save_settings` and `reload_settings` act on every setting and must be the last action of their list. The result commands are optional: one that is left out runs nothing.
- `failed_command` runs when the disk refuses, and for a reload when the file is damaged. The settings then keep their values, all of them. `not_found_command` belongs to `reload_settings` only.
- The command of the result runs on the same frame. If it saves or reloads too, the command of its own result waits for the next frame, and the screen takes no input meanwhile.
- A message is an element the result command animates, see [Element animations](#element-animations). A "please wait" message is an `animate`, a `wait_animations`, then the `save_settings`.

### Buttons of a player

Rows can exchange the gamepad buttons of a setting of the type `input_bindings` ([user-settings.md](user-settings.md#buttons-of-a-player), ADR-0464). `Projects/PixelUiSample/Screens/buttons.uiscreen` is the working example.

```json
"input_binding_rows": {
  "setting": "input.player1",
  "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "label-jump" },
  "rows": [
    { "element": "rowX", "button": "X", "image": "imgX", "held_marker": "heldX",
      "leave_animation": "leaveX", "enter_animation": "enterX" },
    { "element": "rowB", "button": "B", "image": "imgB" },
    { "element": "rowA", "button": "A", "image": "imgA" } ]
}
```

- A row is a button of the gamepad, and its `image`, an `Image` of the XAML, shows the action this button carries. Every button of the setting has one row. The images follow the setting whoever changes it: a reset, a reload or the game's code.
- `action_images`: for each action of the setting, the `SourceName` its image takes, a texture or a sprite.
- `element`: a `Button` with no `CommandName`. Confirming it takes the row: `held_marker` shows, and the focus goes to the next row. The navigation skips the taken row, `focus_wrap` included. A row is not taken when no other one can take the focus.
- Confirming another row exchanges the actions of the two buttons. Nothing is written to disk: use `save_settings`, and `reset_setting` for the buttons of the asset.
- Cancel releases the taken row and gives it the focus back, without running `cancel_command`. The next cancel runs it.
- A `reset_setting` of the same screen on the setting of the rows also releases the taken row, with no exchange, even when the buttons were already those of the asset. The focus stays where it is. A `reset_setting` on another setting, or a reset by the game's code, leaves the row taken. While the animations of an exchange play, a command confirmed by the player is dropped, a reset included; a reset confirmed on the very frame the exchange begins is applied at once, and the animations end on the buttons of the asset.
- The focus the rows give runs no `move_command`.
- `leave_animation`, `enter_animation`: optional, two entries of `ui_animations`. An image keeps the last value of its animation, so a leave that hides it needs an enter that shows it. The two rows of an exchange play their `leave_animation`; when both ended the images change, and the rows play their `enter_animation`. The game has its new buttons at once. The screen takes no input until the end, as while a list waits: `hide_focus_markers_while_blocked` applies, and the `completed_command` of another animation that ends meanwhile is dropped.

The menus read their own copy of their mapping, so an exchange never changes the buttons of the UI, even when `PlayerInputMapping` and `UIInputMapping` name the same file.

### Coming back to a screen

With `"remember_state": true`, a screen that opens again during the same run of the game gives the focus to the last named element that held it, and its `state` selectors their last option. An element that cannot take the focus any more leaves it to `default_focus`. Nothing is written to disk: the next launch starts over. A screen with `parameters` has one memory per set of values. Only the screens the game opens from data have this memory: a screen built by code with a `UIScreenActionContext` of its own is refused at load.

## Screens opened with parameters

One file can serve several uses (ADR-0474): the screen declares its parameters, and whoever opens it gives their values. `Projects/PixelUiSample/Screens/buttons.uiscreen` serves two players, and `edges.uiscreen` arrives in two ways.

```json
"parameters": [
  { "name": "player", "default": "one",
    "options": [ { "value": "one", "markers": [ "titlePlayer1" ] },
                 { "value": "two", "markers": [ "titlePlayer2" ] } ] }
],
"input_binding_rows": {
  "setting": { "parameter": "player", "values": { "one": "input.player1", "two": "input.player2" } }
}
```

```json
{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "two" } }
```

- `options`: at least two values. `default` is one of them: a parameter that is not given takes it, as when the screen is `FirstScreenName` or is opened by code without values.
- `markers`: elements of the XAML shown for this value only. Hidden, they keep their place.
- `{ "parameter", "values" }` replaces the text of these fields only: `default_focus`, `on_open_command`, the `setting` of `input_binding_rows` and of a selector, and the `target` of `reset_setting`. `values` has a text for each value of the parameter.
- The values are set before the `on_open_command` and the first frame, and do not change until the screen closes. A command that sets a state without an animation uses `animate` with a `duration_seconds` of 0.
- Every value is checked when the screen loads, not only the one it was opened with.
- The values an `open_screen` gives are checked when the screen that holds the action loads. Only the declaration of the other screen is read.
- The `OpenScreen` action of a cutscene takes the same `parameters`, checked when the action runs.
- `change_world` transmits no value: the startup cutscene of a world opens its screen with the values it needs.
- From code: a constructor of `DataDrivenScreen` takes the values. A `UIScreenActionContext` built by code needs `OpenScreenWithParameters` and `ReadScreenParameters` for the screens that give some.

## A class of the game for a screen

When a screen needs rules, such as two cursors or a choice checked against another, its envelope names a class of the gameplay DLL (ADR-0480). The data keeps the layout, the commands and the animations.

```json
"screen_class_name": "MyGame.ModeSelectScreen"
```

```csharp
public class ModeSelectScreen : DataDrivenScreen
{
    private MGTextBlock _title;

    protected override void OnLoaded()
    {
        _title = FindControl<MGTextBlock>("title");
        if (GetParameter("arrival") == "back") SetDefaultFocus("rowVersus");
    }

    protected override void OnCommand(string name)
    {
        if (name == "ChooseVersus") PlayAnimation("versusChosen");
    }
}
```

The class is found like `mode_class_name`: full name, exact case, in the gameplay assemblies only. It is public, top-level and concrete, with a public constructor without parameters. The screen is not usable in that constructor.

| Member | Role |
|---|---|
| `OnLoaded()` | Called once, after the checks of the envelope, before the `on_open_command` and the first frame |
| `OnCommand(name)` | Called when a command of the envelope begins, before its actions. A command with no action is a signal to the class |
| `GetParameter(name)` | The value the screen was opened with, or its default |
| `SetDefaultFocus(element)` | In `OnLoaded` only. Comes before the remembered focus and `default_focus` |
| `TryRunCommand(name)` | Asks for a command under the rule of a click. False when the screen takes no input |
| `PlayAnimation(name)`, `StopAnimation(name)` | Play and stop an animation of `ui_animations`, with no command |
| `Game` | The `CasaEngineGame`: services, inputs, worlds |

- `PlayAnimation` blocks no input. Animations of different elements or properties play together. An animation that already plays starts over.
- A stopped animation gives its properties back the values they had before it, and its `completed_command` does not run. It can play again.
- The `completed_command` of an animation follows the rule of a click: it is lost while the screen waits, and only the first one runs when two animations end on the same frame. Do not make a rule of the game depend on it.
- The animations stop when the screen closes, and the later calls do nothing.
- A class can extend `Update`, `Hide` and `Dispose`. It must call the base method.
- `TryRunCommand` refuses inside `OnCommand`: a command is running. Ask for it in a later `Update`.
- The preview of the editor shows the screen without its class.
- C# code that builds a `DataDrivenScreen` itself chooses the class: `screen_class_name` is not read.

## Timed screens from a cutscene

A world can start a cutscene when it loads, and a cutscene can open a screen, wait, fade the screen and change world, so a project with no gameplay DLL can chain timed screens from data. The decision is ADR-0088. `Projects/TimedScreenSample` is the working example: three worlds in a loop, each starting a cutscene that opens its screen, fades in, waits, fades out and loads the next world. Its cutscenes are version 2 files written in seconds, with `Wait` and the explicit form of `FadeScreen` ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md), [screen-effects.md](screen-effects.md) §5.0). The frame-counted actions that ADR-0088 added are removed ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)).

### The startup cutscene of a world

The optional `.world` key `startup_cutscene_asset_id` holds the id of a `.cutscene` asset, read into `World.StartupCutsceneAssetId`:

```json
"startup_cutscene_asset_id": "11e8363c-0e16-4f5e-8a09-5ac78b803a86"
```

- A world without the key has `Guid.Empty`, also when it is loaded again over a world that had an id. The key is written only when an id is set, so an existing `.world` is unchanged.
- The cutscene is read as a copy (`LoadCopy<CutsceneAsset>`) and played at the end of `World.BeginPlay`. `BeginPlay` does nothing when the execution policy's `RunBeginPlay` is false, so the cutscene plays in the game and in the editor's simulation, and not in the editor's preview.
- In `GameManager.UpdateWorld`, `BeginPlay` runs before `OpenFirstScreen` and before the world's first update, so the first action of the cutscene runs in the update that loads the world, after the first screen has opened.
- An id the project does not have throws an `InvalidOperationException` naming the world and the id.
- An invalid cutscene does not throw: an error naming the world and the validator's messages is logged once, and the world runs without it.
- The world inspector does not show the key.

### Actions

Two actions, `OpenScreen` and `ChangeWorld`, join `Wait`, the explicit `FadeScreen` and the others in a `.cutscene`. Every field of those two is required. A field that is missing or malformed is a validation error that names the action and the field, and a cutscene with a validation error does not play.

> **Removed** ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)): `WaitFrames` and `FadeScreenFrames` counted frames, which have no fixed duration. A version 1 file that uses them is upgraded on load to a `Wait` and an explicit `FadeScreen` of N / 60 seconds, or N / `frames_per_second` when the file declares that rate ([screen-effects.md](screen-effects.md) §5.0.2); in a version 2 file they are unknown types. At 60 frames per second, the `WaitFrames` of 90 frames and the `FadeScreenFrames` of 30 frames that this section showed are:

```json
{ "type": "Wait", "seconds": 1.5 }
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "duration_seconds": 0.5, "layer": "AboveUI", "blend_mode": "AlphaBlend" }
{ "type": "OpenScreen", "target": "FirstScreen" }
{ "type": "ChangeWorld", "target": "SecondWorld.world" }
```

| `type` | Fields | Fails validation when |
|---|---|---|
| `OpenScreen` | `target`: a screen asset name or id; optional `parameters`, an object of texts | `target` is missing, empty, blank or not text; `parameters` is not an object, or one of its values is not text |
| `ChangeWorld` | `target`: a world file name, as written in the catalogue | `target` is missing, empty, blank or not text |

The fields and rules of `Wait` and of the explicit `FadeScreen` are in [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md#actions) and [screen-effects.md](screen-effects.md) §5.0. Without the fourth value a colour of `FadeScreen` has an alpha of 255, like the `fade_screen` of a screen.

At run time:

- `OpenScreen` pushes the data-driven screen on the active UI view, like `FirstScreenName`, and leaves the open-once rule of `FirstScreenName` alone. Under external view management, in the editor, it opens nothing, logs it and completes.
- `OpenScreen` fails the play when the project has no such screen, when the screen does not declare a parameter it is given or does not take its value, when no active view hosts a UI, or when the world has no game. `ChangeWorld` fails the play when the project has no such world, or when the world has no game. The reason is logged once as an error, the director's state becomes `Failed`, and `Ended` is raised.
- `ChangeWorld` requests the world with `GameManager.SetWorldToLoad` and completes at once. The world changes at the next `UpdateWorld`. If the cutscene still plays then, clearing the old world stops it and `Ended` is raised with `Stopped`. It has no guard for the editor's simulation.
- `FadeScreen` completes at once when the game has no screen effect service.
- With `wipe_edge`, the explicit `FadeScreen` is a wipe ([ADR-0172](../decisions/0172-a-frame-fade-can-sweep-the-screen-from-an-edge.md), in seconds since [ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)): the overlay covers only a band of the view that touches that edge, `wipe_from` of the view at the start and `wipe_to` at the end, ramped with the colour. A band of 0 draws nothing. For instance `"wipe_edge": "Left", "wipe_from": 0, "wipe_to": 1` with an opaque black covers the view from the left over `duration_seconds`, and `"wipe_from": 1, "wipe_to": 0` uncovers it towards the left. Without `wipe_edge` the overlay covers the whole view. The next `FadeScreen` without a wipe or `fade_screen` covers the whole view again.

### Timing

A game update (`Game.Update`) is the world update, then the components. Durations are in seconds of the scaled game time: `Wait` adds the deltas in `double` and ends within 10⁻⁶ s, and so does the ramp of the screen effect service ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). For an action reached at update U, at a fixed step of 1/60 s (166 667 ticks, or a delta of the `float` 1/60), with a duration of N / 60 seconds (`CutsceneSecondsEquivalenceTests`):

- `Wait`: the next action runs at U+N. With 0 seconds it runs at U.
- The explicit `FadeScreen`: the action sets `layer` and starts the ramp during update U, unlike the colour-only form, which starts one update later and does not set the layer. The ramp is over after update U+N-1, and the next action runs at U+N, as the removed `FadeScreenFrames` N did; its alpha is within one 8-bit step of the old frame ramp at every update. With 0 seconds the target is set at once and the next action runs at U.

The service behind it is `ScreenEffectService.StartFade`, advanced by its `Update` with the elapsed time. `SetOverlay`, `Clear` and another `StartFade` cancel the ramp. The service belongs to the game, not to the world, so an overlay left by a fade outlives `ChangeWorld`, as for the `fade_screen` of a screen: a fade to black before a world change stays black in the next world until something changes it. Each cutscene of the sample starts with a `FadeScreen` of 0 seconds, in the explicit form, that sets the overlay.

A screen opened by `OpenScreen` is pushed during `UpdateWorld`, after the UI views have updated. The UI views have already updated on that frame, so from the code its first `Update` comes on the next frame. When its window is first drawn is not stated: ADR-0082 measured `open_screen` as drawn from the next frame, before ADR-0312 moved the layout to `UIRoot.Draw`, and nothing was measured for `OpenScreen` (see [Limits](#limits)). Question: is the window of a screen opened by `OpenScreen` drawn on the frame of the push or on the next one?

### The end of a play

`CutsceneDirector.Ended` is an `EventHandler<CutsceneEndedEventArgs>`. The arguments carry `State` and `Asset`. It is raised at most once per started play, after the state is set, so `GetDebugSnapshot().State` already equals `State`. Two started plays raise none: a `Play` started by a handler during `World.Clear` (below), and a play whose root coroutine was stopped by an action exception and that a `Play` replaces (see "Known limits"). The states:

- `Completed` when the play runs to its end.
- `Failed` when an action reported a failure (for instance `OpenScreen`, `ChangeWorld`, `PlayVideo`, `MoveTo` on a missing entity or after its timeout, `NavigateTo`, the sprite actions, an endless `Repeat` lap with no frame passing: each goes through `FailPlay` or `MarkRuntimeFailure` in `CutsceneActionCoroutineFactory`), once the play has unwound to its end. Unwinding can wait: a `Parallel` keeps waiting for the branch it is blocked on until that branch finishes by itself. Every branch the failed play still runs is then stopped, and `Failed` is raised. A failed play that is stopped or replaced before it unwound raises `Failed` from `Stop`.
- `Stopped` when `Stop` stops a play in progress. That includes `World.Clear`, through `RuntimeSystems.Clear`, and a `Play` that replaces a play in progress.

A `Play` of an invalid asset starts nothing and raises nothing, and a `Stop` after the end raises nothing.

An exception thrown by a handler is logged with the cutscene and the state, like a coroutine exception, and does not interrupt `Stop`, a replacing `Play` or `World.Clear`. It is rethrown only when `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set.

A handler may call `Play`:

- during a replacing `Play`, the play the handler started stands and the replacing call starts nothing;
- during `World.Clear`, the new play does not run, because the clear stops every coroutine of the world, and no `Ended` is raised for it. The director stays `Playing` with `IsPlaying` false: a later `Stop` raises `Stopped` for it, and a later `Play` replaces it without raising anything. Every engine caller discards the cleared world.

### Known limits

- An exception thrown by an action (a failure the action reports itself, such as `MoveTo` on a missing entity or after its timeout, does not throw: it ends `Failed`, see above) is caught by the coroutine manager, which stops the coroutine and logs it. When it comes from the root coroutine, including a `Sequence`, whose actions run inside it, the director stays `Playing` and `Ended` is not raised until a `Stop` or a world clear, which raise `Stopped`. A `Play` that replaces it raises nothing for it. When it comes from a branch of a `Parallel`, only that branch is stopped: the play goes on and can end `Completed`, with `Ended(Completed)`.
- An `OpenScreen` whose screen cannot be built (an invalid envelope or XAML, see [Errors](#errors)) throws inside the action, so it falls under the limit above, not under `Failed`.
- The screens' `fade_screen` stays in seconds, and the `FadeScreen` action in seconds is unchanged.
- No action sets a sprite, waits for a key or loops. `PlayVideo` plays a video (see [Video element and PlayVideo](#video-element-and-playvideo)).

Tests: `CasaEngine.Tests/Cutscenes/FrameCutsceneActionsTests.cs` proves the timing above update by update, `CasaEngine.Tests/Scene/WorldStartupCutsceneTests.cs` the world key, and `CasaEngine.Tests/UI/TimedScreenSampleDataTests.cs` the data of the sample.

## Video element and PlayVideo

A screen can play a video stored in a `.mdecvideo` container (asset type `mdecvideo`), and a cutscene can open such a screen and wait for the video to finish. The decision is ADR-0128, the container, the player and the measures are in [video.md](video.md), and `Projects/VideoSample` is the working example (a 160x112 synthetic clip with a synthetic sound track).

### The `Video` tag

```xml
<Video SourceName="clip" IsSkippable="True" EndedCommandName="next" SkippedCommandName="next" />
```

| Attribute | Meaning |
|---|---|
| `SourceName` | The catalogue name or the id of an asset of type `mdecvideo`. |
| `Stretch` | Like an `Image`; absent, the element's default (`Uniform`). |
| `IsSkippable` | `True` lets a Submit or Cancel press skip the video (see below). Absent, the video cannot be skipped. |
| `EndedCommandName` | A command of `ui_commands`, run once when the video reaches its end by playing. |
| `SkippedCommandName` | A command of `ui_commands`, run once when the video is skipped. |

- Each `Video` element gets its own player, which decodes into a texture of the clip's size. The container is described in [video.md](video.md).
- A clip with an audio section plays its sound on the `Music` bus ([ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md)): the XAML has no attribute for the bus. The picture follows the sound played: exactly on the software audio backend, by steps of about 20 ms otherwise. A skip stops the sound, and so does disposing the screen. A game sets a volume or a fade on the sound through `MGVideo.Video`, see [video.md](video.md#4-the-video-element).
- A source the project cannot resolve (unknown name, an asset of another type, a file that cannot be opened) shows nothing and plays nothing; one warning per name is logged.
- A `Video` advances in its own `Update`, so a collapsed one does not advance (`MGVideo.UpdateSelf`, test `ACollapsedVideo_DoesNotAdvance_AndResumesWhenVisibleAgain` in MGUI). `MGElement.Update` also returns early for an element whose visible bounds, once clipped by its parent and the view, are zero in both width and height. A `Video` in either state that is not skippable therefore never ends: a `PlayVideo` on its screen keeps waiting. Nothing times the wait out (`WaitForVideosInstruction` only tests `IsAnyVideoPlaying`).
- The videos of a screen are disposed with it: when the screen is hidden (when a command of the screen closed it, after that command ends) or disposed, and when it fails to load, including when a later element of the XAML fails after a `Video` was built (with the engine's own `CasaUIAssetProvider`; another kind of provider keeps those videos until it is released itself). Each player's texture and open file are released then, so a looping `PlayVideo` does not accumulate them.
- A `Video` that names a command `ui_commands` does not declare is refused when the screen opens, like a button (see [Errors](#errors)).

### Skipping a video

With a `UIInputMapping` (see [The input mapping](#the-input-mapping)), each Submit or Cancel press, not its repeats, asks the screen at the top of the stack to skip its playing videos that have `IsSkippable="True"`.

- If at least one video was skipped, the press is consumed: no focused button is clicked and no `cancel_command` runs. The video raises its skip, and `SkippedCommandName` runs.
- If none was skipped, nothing changes: Submit goes to the focused button, and a Cancel that nobody handled goes to the `cancel_command`.
- Only the screen at the top is concerned. Without a mapping, no key skips a video.
- No skip happens while the navigation is suspended (a command of the screen waits for a fade, [ADR-0081](../decisions/0081-screen-fades-and-waits-in-data-driven-commands.md)): the presses of that time are ignored.

### The `PlayVideo` action

```json
{ "type": "PlayVideo", "target": "ClipScreen" }
```

| `type` | Fields | Fails validation when |
|---|---|---|
| `PlayVideo` | `target`: a screen asset name or id | `target` is missing, empty, blank or not text |

At run time `PlayVideo`:

- opens the screen like `OpenScreen`: same failures (no such screen, no active view that hosts a UI, no game), and under external view management it opens nothing, logs it and completes at once;
- waits until every `Video` of the screen has ended or been skipped. A `Video` whose source could not be resolved is not playing, so it does not hold the action back;
- removes the screen, then the next action runs;
- fails the play, with the reason logged once, when the screen has no `Video` element;
- stops waiting, and completes, when the screen leaves its view's stack by another path (a `close_screen` action, a pop) while a video still plays;
- removes the screen too when the cutscene is stopped meanwhile, except when the world is cleared, whose views go with it.

Chaining is plain data: `PlayVideo` then `OpenScreen` or `ChangeWorld`, as `Projects/VideoSample/Cutscenes/play.cutscene` does.

## Errors

Invalid data throws an `InvalidOperationException` when the screen opens, naming the envelope and the problem:

- a malformed field, or an action of an unknown type;
- a missing target, or a target on `close_screen` or `quit`;
- a screen, world or sound the project does not have, or a target of another asset type;
- a command with no name, or declared twice;
- a `default_focus` that names nothing, or an element that cannot take the focus;
- a button whose `CommandName` resolves to no command;
- a `Video` whose `EndedCommandName` or `SkippedCommandName` names no entry of `ui_commands`;
- a font the project does not have, a name or id that designates an asset of another type, which the message names, or a font that cannot be loaded, such as one whose page is missing;
- a window placed by alignment under a design resolution, or with `fill_view` (`DataDrivenScreen.PrepareFill`);
- a `focus_wrap` that is neither `vertical` nor `horizontal`;
- a `cancel_command`, a `move_command` or an `on_open_command` that names no entry of `ui_commands`;
- a `cancel_command` in a project with no `UIInputMapping`;
- an `on_open_command` with an action other than `play_sound`, `fade_screen`, `wait_fade`, `animate`, `wait_animations` or `play_animation`;
- a `fade_screen` with a field missing or malformed, a negative or endless `duration_seconds`, or a target;
- a `wait_fade` or a `wait_animations` with a target, or after anything other than `play_sound`, `fade_screen`, `animate`, `play_animation`, `reset_setting` or another wait;
- an `animate` whose target the XAML does not declare, with no `property`, `to` or `duration_seconds`, a path the registry does not know or that does not apply to the element, a path that is neither a float, a `Vector2` nor a `Color`, a `from` or a `to` of the wrong form, a negative or endless duration or delay, or an unknown easing;
- an animation with no name or a name declared twice, a malformed animation document, an element it names that the XAML does not declare, a property that is not animatable or that its element does not carry, a `completed_command` that names no command, or a `play_animation` that names no declared animation;
- an `input_commands` entry in a project with no `UIInputMapping`, whose input is not in that mapping or is the name of a UI navigation action, or whose command is not declared;
- a `hide_focus_markers_while_blocked` that is not a boolean;
- a `navigation_directions` that is not `all`, `vertical` or `horizontal`, or one in a project with no `UIInputMapping`;
- a `focus_markers` pair that names nothing, an element that cannot take the focus, a marker named by two pairs, or a marker that is or contains the element of any pair;
- a selector in a project with no `UIInputMapping`; one with no `element`, or with an element that cannot take the focus; one with both or neither of `setting` and `state`; two on one element or one state; fewer than two options, an option with no value or twice the same value;
- a selector on a setting the project does not declare, with an option the setting does not permit, or with no option for a permitted value;
- an option whose `marker` the XAML does not declare, is already used by another option or by `focus_markers`, or is or contains a selector or an option button; a `focus_markers` marker that is or contains one; one whose `button` is not a `Button`, has a `CommandName`, is a selector or already chooses another option; one whose `command` is not declared, or whose selector is not a `Button` or already has a `CommandName`; one with an `available_when` other than `gamepad_connected` from 1 to 4;
- an `input_binding_rows` in a project with no `UIInputMapping` or no player settings, or on a setting that is not declared or not of the type `input_bindings`; a button of the setting with no row, or in two rows; an action with no image, an image for an unknown action, or an image that cannot be found;
- a row whose `element` is not a `Button` that can take the focus, has a `CommandName`, or is also a selector, one of its buttons or another row; whose `image` is not an `Image` or is that of another row; whose `held_marker` is already shown and hidden by something else, or is or contains a row or its image; whose button or image is, or is inside, a marker of `focus_markers` or of a selector; whose animation is not declared, never ends, has a `completed_command` or belongs to another row;
- a parameter without a name, declared twice, with fewer than two options, with a value missing or repeated, or with a `default` that is not one of its values; a value given that the screen does not take; a marker of a value that the XAML does not declare, or that another value, `focus_markers`, a selector or a row already shows and hides;
- a `{ "parameter", "values" }` on a parameter that is not declared, without a text for one of its values or with one for another value; a `default_focus` hidden by a marker for one of the values that name it; a row inside a marker of a parameter;
- an `open_screen` that gives a parameter or a value the other screen does not take, or `parameters` on another action;
- a `save_settings`, `reload_settings` or `reset_setting` in a project with no player settings, or a `reset_setting` on a setting that is not declared;
- a `save_settings` or a `reload_settings` that is not the last action of its list, has a target, names a result command that is not declared, or has one after `open_screen`, `close_screen`, `change_world` or `quit`; a `not_found_command` on `save_settings`;
- a `remember_state` or a `wrap` that is not a boolean, or a `remember_state` in a host that keeps no memory.

An unknown action type stays in the asset with its JSON, so saving an envelope keeps it.

A `UIGamePads` that is neither `"All"` nor a list, not empty, of distinct numbers from 1 to 4, or that comes with no `UIInputMapping`, stops the load of the project with an `InvalidDataException` that names the key.

A project's mapping stops the game at one of two moments. While the game initializes, when `UIInputMapping` names no `.buttonsMapping` of the catalogue or the file cannot be read. Its content is only checked when the first view is created, as the first world loads, for one of these reasons:

- a required action is missing, or binds no input;
- an entry's `additional_bindings` is not an array, or one of its bindings is malformed, which the message names by its index and key;
- a UI action binds a half axis and is not a direction;
- a UI action is an analog input, is declared twice, even with an entry that binds no input, binds a mouse button, or, in a project with no `UIGamePads`, reads a gamepad other than the first;
- `repeat_initial_delay_ms` is negative, or `repeat_interval_ms` is not positive.

## Limits

- Actions are edited by hand in the JSON: the editor has no panel for them.
- A result command that saves or reloads again for ever, such as a `failed_command` that names its own command, does not freeze the game but takes the input away for ever: give the player the choice to try again.
- A click on the `button` of an option gives it the focus, so left and right act on the selector again only once its element has the focus.
- A selector plays no sound and has no command of its own when its option changes. Its condition is a connected gamepad and nothing else. Selectors have been tried on injected inputs only, not on a real gamepad.
- The rows of `input_binding_rows` exchange gamepad buttons only, never keys. Their tests inject the inputs. The author, asked to try the `BUTTONS` screen of `Projects/PixelUiSample` with a gamepad, answered "touches OK" on 2026-12-23.
- An `animate` drives one property. There is no nested storyboard, no keyframe and no loop: chain several `animate` and a `wait_animations`.
- A `Thickness` path, such as `Margin`, and the other paths that are neither a float, a `Vector2` nor a `Color` cannot be animated from a screen.
- `navigation_directions` applies to the whole screen, not to a part of it. Without a mapping it is refused rather than ignored.
- `release_threshold` is set per binding: there is no project-wide setting.
- With `UIGamePads` and nothing focused, the first direction or confirm of a gamepad other than MGUI's only gives the focus. MGUI's gamepad is the first one, or the first of the list when the list leaves gamepad 1 out. A key gives the focus and acts on it at once, and so does MGUI's gamepad, because MGUI looks at those two to give the focus. Cancel and the entries of `input_commands` need no focus. During a wait with nothing focused, the other gamepads give no focus. Measured on a headless desktop for a key and a second gamepad; read in `MGDesktop.Update` for MGUI's gamepad.
- The tests of `UIGamePads` inject the states of the gamepads (`UINavigationInputGamePadTests`). The author tried `Projects/PixelUiSample` with two real gamepads on 2026-12-23 and answered "manettes OK".
- The left stick of the sample has not been tried on a real gamepad: half axes are proved on injected values only.
- `FirstScreenName` runs once, on the first world. A world loaded later opens a screen from its startup cutscene, see [Timed screens from a cutscene](#timed-screens-from-a-cutscene).
- A marker of `focus_markers` jumps with the focus, nothing slides it, and it stays hidden until a focus arrives. With `default_focus`, that is the third `Update` after the load. Without it, a first screen gets no focus before the first key or gamepad press or a click: MGUI's input mode starts as Pointer, and MGUI gives no focus in that mode.
- Without a mapping, a button held through a `change_world` counts as a new press on the next world: the world builds a new `UIRoot`, whose input tracker starts from nothing. Reaching this needs a screen opened on a later world, by code or by the `OpenScreen` action of its startup cutscene. A mapping ignores a held input at its creation.
- No action removes a fade. Its overlay outlives `change_world` and stays on the last value, so a list that fades out ends on a world that stays hidden. `Projects/PixelUiSample` goes to a black world for that reason. `layer` also stays on the service.
- A `BelowUI` fade started by the `on_open_command` of a first screen stacks two quads on frame 1: in that layer `ScreenEffectComponent` submits one per `Update`, frame 1 has two, and the sprite queue only empties when it is drawn. Measured in the Launcher on both kinds of step, two runs each: 2 quads on frame 1, then 1. Both carry `from`, so from reading the code a value that does not saturate is applied twice on that frame. `AboveUI` draws one.
  > **Unverified:** the 2 quads on frame 1, then 1, are a measurement made in the Launcher (two runs per kind of step), not reproduced here; no test counts the quads. The code does show the cause: `ScreenEffectComponent.Update` submits one quad per call while `Service.Layer` is `BelowUI` and the sprite renderer exists. Question: does a `BelowUI` fade on a first screen still draw 2 quads on frame 1?
- A `play_sound` in the `on_open_command` of a first screen starts before the window is shown: the command runs in the Update MonoGame runs before its loop, and the loop is what shows the window. The discard of ADR-0082 holds the game clock, not the audio. In the Launcher, two runs, the action ran 389 and 404 ms before frame 1 was presented. When the sound is heard has not been measured.
  > **Unverified:** the 389 and 404 ms are Launcher measurements (two runs), not reproduced in this pass; when the sound is heard has not been measured at all. Question: how long after the action is the sound audible?
- A project that suppresses or overrides drawing while a world starts leaves its time frozen: the discard only moves on when a frame is presented, and until the first one is, every `Update` runs at time zero. Measured in the Launcher with `Game.SuppressDraw` on the first 300 Updates: all of them read 0 and the fade stayed at `from`, MGUI's clock moved, and time ran again from the first frame presented. An override of `BeginDraw` that returns false leaves `Game.DoDraw` the same way, which comes from reading its IL and has not been run.
  > **Unverified:** the Launcher measurement with `Game.SuppressDraw` (300 Updates all at time zero) was not repeated; the `BeginDraw` case comes from reading MonoGame's IL, outside this repository, and was never run. The mechanism was read: `GameManager.DiscardLoadTime` calls `LoadTimeDiscard.WorldReady` unless the policy uses external view management; `WorldReady` sets two frames to discard, `CasaEngineGame.Update` calls `UpdateStarting`, which resets the elapsed time while both are left, and `CasaEngineGame.EndDraw` calls `FramePresented`, the only thing that lowers the count. So without a presented frame every `Update` resets the elapsed time. That `ResetElapsedTime` then gives zero is MonoGame's behaviour and was not read. Question: does a project that suppresses drawing at world start really read time zero in every `Update`?
- During a wait, hovering is not blocked, and from reading the code the mouse still sets MGUI's input mode to Pointer when it moves. Only presses and the wheel are blocked.
- A focused control that reads keys itself, such as a text box, still sees them during a wait: only navigation stops. This comes from reading the code and has not been run. Read in the code: `UINavigationInput.IsSuspended` stops the mapping's own reading, and in `MGDesktop` `IsNavigationInputSuspended` gates only the two navigation dispatches (`TryDispatchNavigationAction` and `TryDispatchGamePadNavigationActions`, both behind `ReadsRawNavigationInput`), not the keyboard handler of a focused control.
  > **Unverified:** from reading the code, never run; no test covers a text box during a wait (the gate is `UINavigationInput.IsSuspended`, which only stops the mapping's own reading).
- During a wait, a screen pushed by code on top of the waiting one gets the keyboard and the gamepad at once, with or without a mapping. The waiting screen is no longer protected meanwhile, and its commands stay refused.
- A modal screen pushed that way freezes the waiting one: its list goes on only once that screen has closed, however long ago the fade ended. Pushing one needs code, so this is proved on a real `ScreenStack` in a test, not in the Launcher.
- A wait has not been tried with a real gamepad: both paths are proved on injected states.
  > **Unverified:** no run on a real gamepad was made, and none can be made from this environment. Question: do the first wait and the held-button case behave as the injected states say on a real gamepad? The injected-state tests exist and passed in this pass: `UINavigationInputTests.Suspended_TheGamepadReachesNothing_Either` and `DataDrivenScreenTests.AModalPushedOverAWait_HasTheKeyboardAndTheGamepad_AndTheListResumesWhenItCloses`.
- Without a mapping, the first `Desktop.Update` of a first screen is not paused by a `wait_fade` of its `on_open_command`: MGUI's own path is paused at the end of a frame, and that screen opened before any. A mapping has no such frame. No effect came of it on a headless desktop: on that frame a key gave no focus, moved nothing and ran nothing, the same as with a mapping. No element has had an `Update` yet, so none can take the focus. The key still sets the input mode, so from reading the code the focus arrives on the next frame with no other key. That has not been run.
  > **Unverified:** the headless-desktop observation (a key on that frame gave no focus, moved nothing, ran nothing) was made outside the test suite and is not covered by a test; the next-frame focus was never run. Question: does the focus arrive on the next frame with no other key?
- The focus is given once. When a screen on top closes, MGUI chooses it: in the sample it returned to the button that opened the popup.
  > **Unverified:** the observation that the focus returned to the button that opened the popup, in the sample, was not repeated. `DataDrivenScreenTests.AClosedScreen_GivesTheKeyboardBackToTheScreenBelow` covers the keyboard, not which element MGUI picks, and the choice is MGUI's. Question: which element does MGUI give the focus back to?
- Without `default_focus`, the first key both gives the focus and acts. A confirm runs the first button on that frame, and a direction gives the focus to the first element and moves it on to the next one, so a first button that quits or changes world can run on a key pressed to see the focus. Declare `default_focus`. Measured with a key on a headless desktop, with and without a mapping.
  > **Unverified:** the confirm case is covered by `XamlCommandFocusTests.TheFirstEnter_WithNothingFocusedOrHovered_AutoFocusesTheFirstButton_AndRunsItsCommand` (it passed in this pass); the direction case (focus on the first element, then on to the next) and the run without a mapping are a headless-desktop measurement with no test. Question: with nothing focused, does a direction key give the focus to the first element and move it on to the next, with and without a mapping?
- A screen with no button and no `default_focus` never takes the focus from another screen: only buttons are candidates for it, and MGUI gives none to a window opened while another one holds it. The focus stays on the screen below, frozen or not, the keys go on moving it there, and they do not reach the controls of this screen. Declare `default_focus`. Measured on a headless desktop with a `TextBox`, on a modal screen and on one that is not.
  > **Unverified:** the `TextBox` measurement on a headless desktop (modal or not) was not repeated. `DataDrivenScreenTests.AScreenWithoutADefaultFocus_SkipsAButtonThatCannotTakeIt` and `AScreenWithoutADefaultFocus_TakesNothing_WhenNoOtherScreenHoldsTheFocus` cover the neighbouring cases only. The code side is read: `DataDrivenScreen.CollectFocusCandidates` takes buttons only when `default_focus` is empty, and `ApplyDefaultFocus` focuses a candidate only if `default_focus` is set or another window holds the focus. Question: does a screen with only a `TextBox` and no `default_focus`, modal or not, really never take the focus from the screen below?
- A click on a screen under another one is dropped, even when that screen is not modal. It still raises the window, which can hide a non-modal screen above it. It also moves the keyboard focus, and only the mouse can then reach the screen on top.
  The dropped click is read in `DataDrivenScreen.Remember` (it needs `IsTopScreen`) and covered by `DataDrivenScreenTests.AClick_OffTheTopOfTheStack_IsDropped_EvenWhenTheScreenBecomesTopAgain`. That MGUI raises a clicked window is the premise of `KeepModalWindowInFront`, covered by `AModalScreen_ComesBackInFront_WhenAWindowBelowIsRaised`.
  > **Unverified:** that a click on a non-modal screen under another one still raises its window and moves the keyboard focus is an observation with no test here. Question: does a click on a non-modal screen under another one raise its window and move the keyboard focus?
- Under a modal screen, the markers of the frozen screen do not follow a focus that reaches it: only `Update` writes a marker, and a frozen screen gets none. A click on the frozen screen brings the focus there, and a modal screen with nothing to focus leaves it there. Measured on a headless desktop: after the click the focus was on the second button and the first marker still showed. The markers catch up when the modal screen closes.
- Under a modal screen, the keyboard still acts on a control of the frozen screen that holds the focus and is not a button: navigation goes to the focused element, whatever the stack says. Measured on a headless desktop, with a `ComboBox` under a modal screen with nothing to focus: Up changed its selection and Enter opened its list. No command runs.
  > **Unverified:** the `ComboBox` measurement (Up changed its selection, Enter opened its list) was made on a headless desktop and has no test; it was not repeated. Question: under a modal screen with nothing to focus, does a focused `ComboBox` of the frozen screen still react to Up and Enter?
- Closing a window with MGUI's close button does not close its screen. Set `IsCloseButtonVisible="False"` on the window: `CanCloseWindow="False"` alone leaves the button shown.
- A window's exit effect does not show: the window is removed at once.
- Measured before ADR-0312 (see the reserve below), a window opened by `open_screen` was first drawn on the next frame: the action runs after that frame's `Desktop.Update`, a window with no layout draws nothing, and the next `Desktop.Update` lays it out. A fade of its `on_open_command` already draws on the frame of the action. Measured in the Launcher on both kinds of step, on frames with one `Update`. A second `Update` before that frame's `Draw` would lay the window out first, which comes from reading the code and has not been run.
  > **Unverified:** Launcher measurements on both kinds of step (ADR-0082, 2026-11-01) were not repeated; the second-`Update` case comes from reading the code and was never run. These measurements predate ADR-0312 (2026-12-12): `UIRoot.Draw` now calls `MGDesktop.ValidateLayout()` before `Desktop.Draw()`, and its summary says it lays out every window whose layout is invalid. From the code, a window opened by an action in the `Update` of a frame could therefore be laid out and drawn on that frame. No measurement after ADR-0312 exists. Question: is a window opened by `open_screen` first drawn on the frame of the action or on the next one?
- `open_screen` and `close_screen` in one list, in either order, leave one frame with neither window, as measured before ADR-0312 (see the reserve below): the closing window is gone and the new one is not drawn yet. With no other screen on the stack, that frame holds the world and any overlay. Windows of screens below it still draw, read in the code and not run. The new screen also gets no `Update` on it: the closing screen leaves the stack, the new one falls to an index the loop of `ScreenStack.Update` has passed, and its first `Update` comes on the next frame. Its `on_open_command` has started at load all the same, so a fade that starts opaque covers that frame: with a `Subtractive` fade from 255, no pixel of it was above 8 on any channel. Measured in the Launcher: the windows and the fade values on both kinds of step, the pixels under a fixed step (ADR-0082). A `close_screen` from a screen that is not at the top shifts the stack the same way: the screen just above it skips one frame, the skipped Update of the screen above was a measurement on a real `ScreenStack` with screens that count their Updates (see the reserve below).
  Read in `ScreenStack.Update` and `ScreenStack.Remove`: the loop walks `_screens` by index while a `close_screen` removes the running screen from it, so the screen above it moves to the index just passed and is not updated on that frame, and a screen opened by the same list lands at an index the loop has passed too ([review D10](../audits/retrodoc-review-ui-screens.md)). No test counts the updates of the screen above a closing one.
  > **Unverified:** the windows, fade values and pixels (no channel above 8) are Launcher measurements not repeated, and, as above, they predate ADR-0312; the cases with windows of screens below come from reading the code and were never run. The count of Updates on a real `ScreenStack` was not repeated either, and no test counts them. Question: after ADR-0312, which windows are drawn on the frame where `open_screen` and `close_screen` run in one list, and does the screen above a closing one skip one `Update`?
- A screen with a button takes the keyboard from the game. Unless a control is hovered, MGUI's auto-focus gives the focus to its first navigable control at the first key press, or at once if the last input was a key, and `PlayerInput` then stops reading the keyboard. These screens are menus: do not use one with a button as a HUD over a playable world.
- A keyboard press is ignored while the game window is inactive.
- On a real gamepad, only the two trials of `Projects/PixelUiSample` above were made, and they do not mention repeat. Repeat was proved on injected states, and on a held key in the Launcher.
  > **Unverified:** no trial of repeat on a real gamepad is recorded; repeat on injected states is covered by `UINavigationInputTests.AHeldDirection_RepeatsAfterTheDelay_ThenAtTheInterval` (passed in this pass), and the held key in the Launcher is a manual run that was not repeated. Question: does a held direction on a real gamepad repeat at the delay and interval of the mapping?
- `focus_wrap` joins the first and the last element. It covers one row or one column, not a grid.
- `focus_wrap` takes the list once, at the first frame the focus is in the window, and again each time a row of `input_binding_rows` is taken or released. An element shown or enabled in between is not in it, and an end disabled in between stops wrapping there.
- Without `default_focus`, the first key gives the focus, so that key does not wrap yet.
- A `ListBox` does not wrap: the control clamps its own index, and `focus_wrap` only joins elements.
- A move that comes from nothing runs no `move_command`: without `default_focus`, the first key is silent.
- Without a mapping, `move_command` is lost on a frame where the mouse also moves: the mouse wins the input mode, so the focus moves in pointer mode, where the command does not run. A mapping sets the mode with each action and keeps the command. Both measured on a headless desktop.
  > **Unverified:** the two measurements on a headless desktop (mouse and key on one frame) were not repeated; `DataDrivenScreenTests.AMoveCommand_DoesNotRun_ForAFocusTheMouseGave` covers only the pointer-mode half. Question: on one frame with a mouse move and a key, is `move_command` lost without a mapping and kept with one?
- The Apps key, and gamepad buttons the mapping does not name, do nothing under a mapping. X and the shoulders are examples.
- Under a mapping, Ctrl+Tab does not exist, and a focused control that reads a key itself sees the key as well.
- Without a mapping, a held A repeats Submit, so a held button can run a command again, except across a wait. That is MGUI's reading, and a mapping is what changes it. It is proved on injected states, not on a real gamepad.
  > **Unverified:** that the tracker repeats a held button is read: the comment of `MGDesktop.IsNavigationInputSuspended` (`MGUI/MGUI.Core/UI/MGDesktop.cs`) says "The gamepad tracker repeats a held button whoever is looking", and the setter calls `InputTracker.GamePad.ForgetHeldButtons()` when the suspension ends. The repeat itself in the tracker was not read, no test of this repository covers it, and no real gamepad was used. Question: does a held A on a real gamepad repeat Submit without a mapping?
- The threshold of a stick direction such as `LeftThumbstickUp` comes from MonoGame's `GamePadState.IsButtonDown`, and has not been read.
  > **Unverified:** `GamePadState.IsButtonDown` belongs to MonoGame, outside this repository; it was not read. `UINavigationInput.IsHeldOnDevices` calls it through the desktop's input tracker. Question: at what stick deflection does `LeftThumbstickUp` count as held?
- Nothing edits a `.buttonsMapping` for now: it is written by hand.
- A mistyped `FontFamily` falls back to the default font without a message: MGUI does not report it, and the layout moves with the wider font. Telling it apart needs a change in MGUI.
- A screen follows the design resolution of the loaded world: a world may declare its own (ADR-0087), otherwise the project's applies. A world that uses the whole window (`"mode": "Window"`) gives its screens no design resolution, unless it declares `"scale_ui": true`: they then take the project's (ADR-0482). In a buffered mode the screen draws at scale 1 into the world's target, which is then shown in the window; `Projects/BufferedResolutionSample` shows it.
- `ScaleUI` scales the window of a data-driven screen only. A screen with its own class, and the view's `UIScale`, do not change.
- In a window smaller than the design resolution, `k` is 1 and the view shows the center of the image, while a screen draws from the view's top-left corner, so the right and the bottom of the screen are cut.
- A window moved by a drag goes back to `Left * k`, `Top * k` at the next change of size.
- Tooltips, context menus and windows nested in a XAML window have not been tried under this scale.
  > **Unverified:** never tried under this scale, and no test covers them (`rg` over `CasaEngine.Tests/UI` for tooltips and context menus under `DesignResolution` finds none). Question: do tooltips, context menus and nested windows draw and place correctly under a design resolution?
- The screen editor's preview holds the `fonts` of the screen it shows: `UIScreenPreviewPanel.HoldFontsOf` calls `UIScreenPreviewFonts.Hold(asset.Fonts)` on a registry its text engine is attached to (ADR-0279), and a font that cannot be held is reported in the status and the log. An earlier version of this page said the preview took no hold; that was wrong. What the preview draws with a bitmap family was not run in this pass.
