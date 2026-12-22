# TimedScreenSample

A project with no gameplay DLL whose two worlds chain timed screens from data alone (ADR-0088, ADR-0340, ADR-0343). Each world starts a cutscene when it begins to play, through the `startup_cutscene_asset_id` key of its `.world`. The project's `FirstScreenName` is empty: both screens come from the cutscenes.

Each cutscene is the same sequence, in seconds, with the explicit form of `FadeScreen` (ADR-0340):

1. `FadeScreen`, 0 s: the screen goes opaque black at once, above the UI.
2. `OpenScreen`: the world's screen opens, under the black.
3. `first.cutscene`: `FadeScreen`, 1 s, through a mask (ADR-0343): the opaque black opens from the bottom right corner (the lighter pixels, uncovered first as the coverage falls) with a grainy edge, above the UI, as the coverage of `Images/diagonal-mask.png` goes from 1 to 0 (`mask`, `mask_from`, `mask_to`, `mask_softness`). `second.cutscene`: `FadeScreen`, 0.5 s, from opaque black to transparent black, above the UI.
4. `Wait`, 1.5 s.
5. `first.cutscene`: `FadeScreen`, 0.5 s, to opaque black. `second.cutscene`: a wipe in seconds instead, opaque black swept from the left edge over 0.75 s (`wipe_edge`, `wipe_from`, `wipe_to`).
6. `ChangeWorld`: the other world loads, and its own cutscene does the same. The sample loops.

- `FirstWorld.world`: 200x150 in `BufferedFit`. The fade is drawn above the UI of the buffered target.
- `SecondWorld.world`: no `virtual_resolution` block, so the project's 320x180 `IntegerFit` applies. The fade is drawn straight into the window.

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/TimedScreenSample/TimedScreenSample.json
```

Close the window to leave: there is no button.

## What to look at

- `FirstWorld.world` and `SecondWorld.world`: the `startup_cutscene_asset_id` key.
- `Cutscenes/`: the `Wait`, `FadeScreen` (explicit form, through a mask in `first.cutscene`, with a wipe in `second.cutscene`), `OpenScreen` and `ChangeWorld` actions. A `target` is a screen name for `OpenScreen` and a world file name for `ChangeWorld`.
- `Fonts/`: the font of `Projects/PixelUiSample`, copied as is.
- `Images/diagonal-mask.png`: the mask, 256x256, a grey diagonal gradient (dark at the top left, light at the bottom right) with a fine noise on top. It is generated, no external image is involved. The generator is `CasaEngine.Tests/UI/TimedScreenSampleImages.cs`, and `TimedScreenSampleDataTests` checks that the committed pixels equal its output and that the mask of `first.cutscene` names the catalogued `.texture` (`Images/diagonal-mask.texture`) of that image.
