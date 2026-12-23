# BufferedResolutionSample

A project with no gameplay DLL whose worlds each declare their own virtual resolution (ADR-0087). Each world shows it a different way in a window that never changes size:

- `TitleWorld.world`: 320x180 in `BufferedIntegerFit`. The world and its title screen render into a 320x180 target, shown at the largest whole factor with point sampling and black bands. The title screen lays out and takes clicks in virtual pixels.
- `FitWorld.world`: 200x150 in `BufferedFit`. The target is shown at the largest factor, whole or not, that keeps its proportions, with linear sampling and black bands.
- `DirectWorld.world`: no `virtual_resolution` block, so the project's 320x180 `IntegerFit` applies: drawn straight into the window at a whole factor, as before ADR-0087.
- `NativeWorld.world`: 320x240 in `NativeFit` (ADR-0300). The image sits where `BufferedFit` would put a 4:3 picture, with black bands, but its target has the size of that image in window pixels: the world renders at the native resolution, and the target follows a resize. It shows two pairs of sprite layers (ADR-0301), children of a camera far from the origin of the world and turned: in each pair a checkerboard of opaque and transparent texels at depth 10 hides a back layer at depth 57 that is red exactly under its opaque texels, both scaled to cover the same square at 4.5 pixels per texel in a 1920 x 1080 window. The centre pair is drawn as usual: where the two layers do not pick the same texel, red seams show. The right pair sets `"screen_texel_snap": true`: no red pixel.
- `LayeredWorld.world`: 320x240 in `LayeredIntegerFit` (ADR-0333). The image is placed as in `BufferedIntegerFit`, at the largest whole factor k with black bands, but only the sprite layers are drawn at 320x240: the box is drawn at the size of the image in window pixels. A perspective camera (vertical view angle of 45 degrees, 289.7056 units from the plane Z = 0) sees a back layer, a 320x240 blue checkerboard with a yellow ring at Z = 0, and a front layer, a 320x240 picture at Z = 100 scaled to cover the same frame, transparent except a green checkered border and a slanted bar. Both layers show one texel per virtual pixel. Between them, at Z = 50, a 60 unit box turns about the vertical axis: `Cutscenes/turn.cutscene`, the startup cutscene of the world, repeats for ever four `FaceEntity` actions of 1.5 seconds toward four markers placed east, south, west and north of the box.
- `WindowWorld.world`: `{ "mode": "Window" }` (ADR-0300). Although the project declares 320x180 `IntegerFit`, the world has no virtual resolution: its colour fills the whole window, and still does after a resize.

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/BufferedResolutionSample/BufferedResolutionSample.json
```

## Controls

- Mouse: click a button. Tab, Shift+Tab, arrow keys and Enter move the focus and press.
- `SMOOTH 200 X 150` loads `FitWorld`, `DIRECT 320 X 180` loads `DirectWorld`, `NATIVE 4:3` loads `NativeWorld`, `LAYERED 320 X 240` loads `LayeredWorld`, `WHOLE WINDOW` loads `WindowWorld`, `QUIT` closes the window.
- Resize the window: the image follows; the target keeps its size, except in `NativeWorld`, where it takes the new image's size, and in `LayeredWorld`, where the layers keep 320x240 and the box is drawn at the new image's size.

A screen only opens with the first world (`FirstScreenName`), so the other worlds show their content without the menu, with no way back: close the window to leave.

## What to look at

- `TitleWorld.world` and `FitWorld.world`: the `virtual_resolution` object, with `width`, `height` and `mode`.
- `BufferedResolutionSample.json`: the project's `VirtualResolution`, used by any world without a block.
- `Fonts/`: the font of `Projects/PixelUiSample`, copied as is.
- `NativeWorld.world` and `Images/`: the two pairs of layers, `screen_texel_snap` on the right pair only. The pictures are 64 x 64 checkerboards made for this sample.
- `LayeredWorld.world`: the layers are made of blocks of k x k window pixels, with stair steps on the ring and on the slanted bar; the edges of the box are fine, one window pixel. The box passes in front of the back layer and behind the front layer, cut along the stair steps of the bar. Resize the window: k follows the largest whole factor that fits, and the layers stay aligned with the box. `Images/layered-*.png` are made for this sample; `Models/box.*` and `Images/box.*` are the box of `Projects/PerspectiveCameraSample`, copied as is.

The format is described in `docs/engine/` (virtual resolution).
