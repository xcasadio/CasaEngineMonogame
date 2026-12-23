# PixelUiSample

A project with no gameplay DLL whose screens are written in design pixels and stay pixel-exact at any window size, with a bitmap font the screen declares (ADR-0079), whose navigation comes from a buttons mapping (ADR-0080), that fades to black from a button, with a cursor made of an opaque and a subtractive sprite (ADR-0081), and that fades in when it opens, with that cursor shown only while its button holds the focus (ADR-0082). Its choices then appear with an animation of their opacity and position, no cursor showing and no key working until it ends (ADR-0334, ADR-0335); confirm takes four inputs and the stick navigates (ADR-0336); the title navigates up and down only (ADR-0337). Any gamepad drives the menus (ADR-0393).

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/PixelUiSample/PixelUiSample.json
```

For the isolated first-world-update diagnostic and its fixed/variable-clock smoke matrix, see [the probe procedure](../../docs/engine/first-world-update-probe.md). This sample checks the Launcher wiring, not gameplay determinism.

## Controls

- Arrow keys, D-pad or left stick: move the focus. Held, they repeat. The focus wraps at the ends: up and down on the title, the options and the buttons. On the title, left and right do nothing.
- Left and right on `SOUND` and `SHOW`, on the options screen: change the option in yellow. A click on an option chooses it too.
- `BUTTONS 1` and `BUTTONS 2`, on the options screen: the buttons of player 1 and of player 2. There, confirm a button to take it, then another one to exchange their actions. Cancel releases the taken one. On that screen, left and right do nothing.
- `Z`, Enter, gamepad A or Start: confirm.
- `X` or gamepad B: cancel, on the options screen and on the buttons screen.
- Every connected gamepad works, from the first to the fourth. They share one focus.
- Tab, Shift+Tab: move the focus. The mapping does not bind Tab, so it keeps working.
- Mouse: click a button.
- Resize the window: the screen takes the largest whole factor that fits, and the rest of the window is black.
- `FADE OUT`: fades the screen to black over 1.5 s, then loads a black world. The keys do nothing during the fade, and the focus stays. Close the window to leave: nothing removes the fade, and the black world has no screen.

## What to look at

- `PixelUiSample.json`: `VirtualResolution` declares 320x180, and `ScaleUI` makes the screens follow it. `DebugWidth` and `DebugHeight` set the first window size. `UIInputMapping` names the mapping, and `UIGamePads` lets every gamepad use it, although each entry names gamepad `One`.
- `ui-input.buttonsMapping`: the UI actions, each with a key and a gamepad button, and the repeat in milliseconds. `additional_bindings` adds Enter and Start to `Submit`, and a half of the left stick, with a threshold of 0.5, to each direction.
- `player.userSettings`, named by `UserSettings` in the project file: the settings of the player (ADR-0396). `audio.output` is `stereo` or `mono`, and its `engine_target` makes the sound output follow it. The values live in `%LOCALAPPDATA%/PixelUiSample/UserSettings/settings.json`, for example `{ "settings": { "audio.output": "mono" } }`; delete that file to go back to the defaults. The options screen changes and saves them. The log gives the values at startup.
- `Screens/title.uiscreen`: `fonts` holds the font for the screen's lifetime, `focus_wrap` joins the ends, `move_command` plays a sound when the focus moves.
- `Screens/options.uiscreen`: a modal options menu with no code (ADR-0397), with a `cancel_command`.
  - `selectors`, element `rowSound`: bound to the setting `audio.output`. The sound output changes at once, and nothing is written.
  - `selectors`, element `rowShow`: a state of the screen. Confirming it runs the `command` of the chosen option, which opens the screen `Edges` or the splash. `SPLASH` is available only while a first gamepad is connected (`available_when`), and `wrap` is `false`.
  - `SAVE` and `RELOAD`: `save_settings` and `reload_settings`, each with a command per result that shows a message for two seconds. `RELOAD` before any `SAVE` says that nothing is saved; damage the file by hand to see the failure, which changes no value.
  - `RESET`: `reset_setting` gives the declared default back, without writing it.
  - `remember_state`: leave the screen and open it again, the focus and the option of `SHOW` are where they were. The next launch starts over.
- `Screens/options.xaml`: an option is a grey text with its yellow `marker` on top, so the chosen one is yellow.
- `game-input.buttonsMapping`, named by `PlayerInputMapping` in the project file: the actions of a game, `Attack`, `Guard` and `Jump` (ADR-0398). The sample has no gameplay, so nothing reacts to them; the log gives their buttons at startup.
- `player.userSettings`, settings `input.player1` and `input.player2`: the buttons of these actions, for each player. Only the gamepad buttons are per player: a key of the mapping presses the action of every player.
- `Screens/buttons.uiscreen`, field `input_binding_rows`: one row per button, with the image of the action it carries. `TAKEN` shows on the taken row, which the focus skips. The two rows of an exchange play their `leave_animation`, the images change, then they play their `enter_animation`. `SAVE` keeps the choice for the next launch, `RESET` gives the buttons of the mapping back. The menus keep their own buttons.
- `Screens/buttons.uiscreen`, field `parameters` (ADR-0413): one file for the two players. `player` is `one` or `two`; it shows one of the two titles, and chooses the `setting` of the rows and the `target` of `reset_setting`. The two commands of `Screens/options.uiscreen` give it with `open_screen`.
- `Screens/edges.uiscreen`, parameter `arrival`: it chooses the `on_open_command`. From the options, nothing is given, so the default `animated` fades the screen in. `OPEN AGAIN AT ONCE` opens the same screen on top with `still`, whose command sets the opacity before the first frame. Cancel goes back one screen at a time.
- `Labels/`: the images of the actions. `make-labels.ps1` writes `labels.png` with the glyphs of `Fonts/pixel-block.glyphs.txt`.
- `Screens/edges.uiscreen`, field `fill_view` (ADR-0278): the screen's window takes the whole view in design pixels, whatever size its XAML declares, and `Screens/edges.xaml` anchors a label to each corner with `CanvasRight` and `CanvasBottom`. Here the view is the integer-fit image, always 320x180 design pixels, so the window keeps that size; a view that is not letterboxed (a project without `ScaleUI`, a window-level UI) gives the window the extra room, and the labels stay in the corners.
- `Audio/cursor_move.sound`: `exclusion_group` stops the previous move sound, so a held direction never stacks it.
- `Screens/title.xaml`: everything is in design pixels, including `Left` and `Top`. A text element names the font in its `FontFamily`, and a button holds a `TextBlock` to carry it.
- `Screens/title.uiscreen`, command `FadeOut`: `fade_screen`, `wait_fade`, `change_world`.
- `Screens/title.uiscreen`, field `on_open_command`: the screen fades in when it opens, then `animate` raises the opacity of the `Choices` panel from 0 to 1 and slides it up 8 design pixels, and `wait_animations` waits for both. It takes no key until all of that ends.
- `Screens/title.uiscreen`, field `hide_focus_markers_while_blocked`: no cursor shows while the screen waits, at the opening or during `FADE OUT`.
- `Screens/title.uiscreen`, field `navigation_directions`: `vertical`, so left and right send nothing on the title, while the options screen, which declares nothing, still uses them.
- `Screens/title.xaml`, panel `Choices`: `Opacity="0"`, the value the animation starts from, so that the choices do not show before it.
- `Screens/title.uiscreen`, field `focus_markers`: the cursor shows only while `FADE OUT` holds the focus.
- `Screens/title.xaml`, button `btnFade`: the cursor is two sprites stacked in an `OverlayPanel`, the second with `BlendType="Subtractive"`. Its shadow takes 112 from each channel of what is below it.
- `TitleWorld.world` and `BlackWorld.world`: each declares an entity with a `Camera2dComponent`, which a fade above the UI relies on.
- `Cursor/`: the cursor, drawn for this sample. `cursor.source.txt` is its source, and `make-cursor.ps1` writes `cursor.png` from it, the body on the left and the shade on the right. A texel of one is transparent black in the other.
- `Fonts/`: the font, drawn for this sample. `pixel-block.glyphs.txt` is its source, and `make-pixel-block.ps1` writes `pixel-block.png` and `pixel-block.fnt` from it. Lower-case letters reuse the capitals. It has no glyphs beyond those of the source file.
- `Audio/`: the sound comes from `Projects/SampleProject/Audio`.

The format is described in `docs/engine/data-driven-screens.md`.
