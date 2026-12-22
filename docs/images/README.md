# Screenshots (`docs/images/`)

Screenshots used by the documents of `docs/`. They come from the real editor or from a real demo, taken without manual intervention; none is drawn or retouched (ADR-0321).

- A screenshot lives in `engine/`, `editor/` or `tutorials/`, after the nature of the document that shows it, and is named `<system slug>-<name>.png`.
- Each screenshot has one row in the table below. The row is the scenario: replaying it takes the screenshot again.
- The editor only opens a temporary copy of a sample of `Projects/`, outside the repository. The projects of the author are neither modified nor saved.
- A screenshot that the automation cannot reach is not taken: it is listed in [../documentation-coverage.md](../documentation-coverage.md) as a manual screenshot to take.

## What the automation can capture

Measured on 2026-12-22 at commit `3a5867fcd`, on a temporary copy of `Projects/SpriteDrawOrderSample` outside the repository, after `dotnet build CasaEngine.Editor.MonoGame.sln`. `<copy>` is the folder of the copy and `<out>` a folder for the files. All three routes produced an image without manual intervention.

| Route | Command | Result | Reaches | Does not reach |
|---|---|---|---|---|
| A. Remote control | `CasaEngine.Editor.exe --remote --project <copy>/SpriteDrawOrderSample.json`, then `casa-editor call capture.window --pid <pid>` and `casa-editor call capture.viewport --pid <pid>` | `capture.window`: PNG 1600x900 (153 098 bytes), the whole editor window. `capture.viewport`: PNG 914x550 (38 349 bytes), the world viewport alone | The editor window and the world viewport as they are displayed; `panel.list` returned the six panels of the layout | The panel of a `.sprite`: `asset.open` refused `Images/disc-red.sprite` ("only material, particle, uiscreen, sound and entity assets open here") |
| B. Start-up options | `CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample.json --open-asset Images/disc-red.sprite --screenshot-out <out>/B.png --capture-delay 4` | `<out>/B-final.png`, PNG 1600x900 (121 981 bytes): the editor window with the sprite panel active (tab `disc-red`, sprite preview, Inspector) | The panel of an asset that `--open-asset` opens, one file per launch; the editor closed by itself after about 7 s | A sequence of states in one launch |
| C. Demo environment variables | `CASAENGINE_START_DEMO="2D layers demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/C.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=3000 CasaEngine.Demos.exe` | `<out>/C.png`, PNG 1024x768 (35 353 bytes): the running demo | A running demo, without the editor; the demo closed by itself after about 7 s | Anything of the editor |

What the measure showed, to know before taking a screenshot:

- `capture.window` and `capture.viewport` answer with the path of a PNG written under `%TEMP%/CasaEngine/editor-remote/`, not with the image: copy the file before the editor closes.
- `--screenshot-out <name>.png` writes `<name>-final.png`. The demo route writes the path it is given, unchanged.
- No remote command closes the editor: the editor started for route A was ended by its process id. Several editors may serve at once, so every `casa-editor` call names its editor with `--pid`.
- The world viewport of route A showed the default 3D camera of the editor, zoomed on the sprites: the three discs were not readable. A viewport screenshot needs its framing checked by looking at the image.
- The editor wrote one file in the copy, `.casaeditor/viewport.editor.json`. Nothing changed under `Projects/` in the repository.
- Not measured: `panel.activate`, `--activate-panel`, a screenshot in play mode (`play.start` was not run).

A scenario row of the table below has this form:

```text
| editor/sprites-editor-panel.png | The sprite panel on disc-red | Projects/SpriteDrawOrderSample | CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample.json --open-asset Images/disc-red.sprite --screenshot-out <out>/panel.png --capture-delay 4 | none | 2026-12-22 | 3a5867fcd |
```

"Launch command" starts the editor or the demo on the copy; "Driving commands" lists the `casa-editor` calls made after the launch, in order, or `none`.

## Screenshots

| File | Shows | Sample copied | Launch command | Driving commands | Date | Commit |
|---|---|---|---|---|---|---|
| [editor/sprites-editor-panel.png](editor/sprites-editor-panel.png) | The sprite document of `disc-red`: preview, hotspot cross, Collisions and Hotspot boxes, Inspector (Texture Rectangle, Origin, Sockets (0), Collisions (0)) | `Projects/SpriteDrawOrderSample` | `CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample.json --open-asset Images/disc-red.sprite --screenshot-out <out>/panel.png --capture-delay 4` (the file taken is `<out>/panel-final.png`) | none | 2026-12-22 | `5488b53b3` |
