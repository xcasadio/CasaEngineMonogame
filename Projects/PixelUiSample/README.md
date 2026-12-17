# PixelUiSample

A project with no gameplay DLL whose screens are written in design pixels and stay pixel-exact at any window size, with a bitmap font the screen declares (ADR-0079), whose navigation comes from a buttons mapping (ADR-0080), that fades to black from a button, with a cursor made of an opaque and a subtractive sprite (ADR-0081), and that fades in when it opens, with that cursor shown only while its button holds the focus (ADR-0082).

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/PixelUiSample/PixelUiSample.json
```

For the isolated first-world-update diagnostic and its fixed/variable-clock smoke matrix, see [the probe procedure](../../docs/engine/first-world-update-probe.md). This sample checks the Launcher wiring, not gameplay determinism.

## Controls

- Arrow keys or D-pad: move the focus. Held, they repeat. The focus wraps at the ends: up and down on the title, left and right on the options.
- `Z` or gamepad A: confirm. Enter does nothing here: the mapping replaces it.
- `X` or gamepad B: cancel, on the options screen.
- Tab, Shift+Tab: move the focus. The mapping does not bind Tab, so it keeps working.
- Mouse: click a button.
- Resize the window: the screen takes the largest whole factor that fits, and the rest of the window is black.
- `FADE OUT`: fades the screen to black over 1.5 s, then loads a black world. The keys do nothing during the fade, and the focus stays. Close the window to leave: nothing removes the fade, and the black world has no screen.

## What to look at

- `PixelUiSample.json`: `VirtualResolution` declares 320x180, and `ScaleUI` makes the screens follow it. `DebugWidth` and `DebugHeight` set the first window size. `UIInputMapping` names the mapping.
- `ui-input.buttonsMapping`: the UI actions, each with a key and a gamepad button, and the repeat in milliseconds.
- `Screens/title.uiscreen`: `fonts` holds the font for the screen's lifetime, `focus_wrap` joins the ends, `move_command` plays a sound when the focus moves.
- `Screens/options.uiscreen`: a modal screen with `focus_wrap` on a row and a `cancel_command`. Its `EDGES` button opens the next screen.
- `Screens/edges.uiscreen`, field `fill_view` (ADR-0278): the screen's window takes the whole view in design pixels, whatever size its XAML declares, and `Screens/edges.xaml` anchors a label to each corner with `CanvasRight` and `CanvasBottom`. Here the view is the integer-fit image, always 320x180 design pixels, so the window keeps that size; a view that is not letterboxed (a project without `ScaleUI`, a window-level UI) gives the window the extra room, and the labels stay in the corners.
- `Audio/cursor_move.sound`: `exclusion_group` stops the previous move sound, so a held direction never stacks it.
- `Screens/title.xaml`: everything is in design pixels, including `Left` and `Top`. A text element names the font in its `FontFamily`, and a button holds a `TextBlock` to carry it.
- `Screens/title.uiscreen`, command `FadeOut`: `fade_screen`, `wait_fade`, `change_world`.
- `Screens/title.uiscreen`, field `on_open_command`: the screen fades in when it opens, and takes no key until that ends.
- `Screens/title.uiscreen`, field `focus_markers`: the cursor shows only while `FADE OUT` holds the focus.
- `Screens/title.xaml`, button `btnFade`: the cursor is two sprites stacked in an `OverlayPanel`, the second with `BlendType="Subtractive"`. Its shadow takes 112 from each channel of what is below it.
- `TitleWorld.world` and `BlackWorld.world`: each declares an entity with a `Camera2dComponent`, which a fade above the UI relies on.
- `Cursor/`: the cursor, drawn for this sample. `cursor.source.txt` is its source, and `make-cursor.ps1` writes `cursor.png` from it, the body on the left and the shade on the right. A texel of one is transparent black in the other.
- `Fonts/`: the font, drawn for this sample. `pixel-block.glyphs.txt` is its source, and `make-pixel-block.ps1` writes `pixel-block.png` and `pixel-block.fnt` from it. Lower-case letters reuse the capitals. It has no glyphs beyond those of the source file.
- `Audio/`: the sound comes from `Projects/SampleProject/Audio`.

The format is described in `docs/engine/data-driven-screens.md`.
