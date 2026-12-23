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
- `CasaEngine.Launcher.exe` has no capture option, so none of the three routes shows a sample of `Projects/` running. The three screenshots of the sprite tutorial were taken on 2026-12-22 by a PowerShell script kept outside the repository: it starts `CasaEngine.Launcher.exe <copy>/SpriteDrawOrderSample.json`, waits 8 seconds, copies the main window of the process with the Win32 call `PrintWindow`, saves the PNG and stops the process by its id. Their rows give the command and the state of the copy, but no file of the repository replays them. Whether to keep this fourth route is a question for the author.

A scenario row of the table below has this form:

```text
| editor/sprites-editor-panel.png | The sprite panel on disc-red | Projects/SpriteDrawOrderSample | CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample.json --open-asset Images/disc-red.sprite --screenshot-out <out>/panel.png --capture-delay 4 | none | 2026-12-22 | 3a5867fcd |
```

"Launch command" starts the editor or the demo on the copy; "Driving commands" lists the `casa-editor` calls made after the launch, in order, or `none`.

## Screenshots

| File | Shows | Sample copied | Launch command | Driving commands | Date | Commit |
|---|---|---|---|---|---|---|
| [editor/sprites-editor-panel.png](editor/sprites-editor-panel.png) | The sprite document of `disc-red`: preview, hotspot cross, Collisions and Hotspot boxes, Inspector (Texture Rectangle, Origin, Sockets (0), Collisions (0)) | `Projects/SpriteDrawOrderSample` | `CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample.json --open-asset Images/disc-red.sprite --screenshot-out <out>/panel.png --capture-delay 4` (the file taken is `<out>/panel-final.png`) | none | 2026-12-22 | `5488b53b3` |
| [tutorials/sprites-start.png](tutorials/sprites-start.png) | Launcher window, 976x579: the red disc over the green one over the blue one (starting stack) | `Projects/SpriteDrawOrderSample` | `CasaEngine.Launcher.exe <copy>/SpriteDrawOrderSample.json`, window copied after 8 s by the script described above (`PrintWindow`) | none | 2026-12-22 | `8ae432136` |
| [tutorials/sprites-draw-order.png](tutorials/sprites-draw-order.png) | Same window, the green disc over the red one (`draw_order` 3) | `Projects/SpriteDrawOrderSample` | same | none; by hand on the copy before the launch: in `DrawOrderWorld.world`, entity `disc-green`, `"draw_order": 1` becomes `3` | 2026-12-22 | `8ae432136` |
| [tutorials/sprites-additive.png](tutorials/sprites-additive.png) | Same window, the green disc additive: white over the background, yellow over red, cyan over blue | `Projects/SpriteDrawOrderSample` | same | none; by hand on the copy before the launch: `disc-green` has `"draw_order": 3` and `"blend_mode": "Additive"` | 2026-12-22 | `8ae432136` |
| [tutorials/save-games-saved.png](tutorials/save-games-saved.png) | Save game demo after a save: green lamp, yellow marker at the saved position, cube moved away from it | none (the built `CasaEngine.Demos` output, copied to a temporary folder) | `CASAENGINE_START_DEMO="Save game demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/A.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=14000 <copy>/demos/CasaEngine.Demos.exe` | keys sent to the window by a script outside the repository (Win32 `keybd_event`): hold Right 800 ms, F5, hold Down 800 ms | 2026-12-23 | `fef8d7e74` |
| [tutorials/save-games-loaded.png](tutorials/save-games-loaded.png) | Same demo after a load: cube back on the yellow marker, green lamp | none (same temporary copy, `SaveGames/demo.sav` from the previous row present) | same, with `<out>/B.png` and the delay 14000 | same script: hold Up 800 ms, F9 | 2026-12-23 | `fef8d7e74` |
| [tutorials/save-games-deleted.png](tutorials/save-games-deleted.png) | Same demo after Delete: grey lamp, no marker, the cube loaded at start at the saved place | none (same temporary copy, `demo.sav` present at start) | same, with `<out>/C.png` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=10000` | same script: Delete | 2026-12-23 | `fef8d7e74` |
| [engine/cameras-and-views-split-screen.png](engine/cameras-and-views-split-screen.png) | SplitScreenDemo: two views of one world side by side, each with its debug overlay, and a UI window in the right view | none (demo, no project) | `CASAENGINE_START_DEMO="Split-screen demo (2 views)" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<png> CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=3000` then `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` | none (automatic capture after 3 s) | 2026-12-23 | 766750000 |
| [engine/cameras-and-views-render-to-texture.png](engine/cameras-and-views-render-to-texture.png) | RenderToTextureDemo: the main view and, in the bottom-right corner, a thumbnail of the render-target view drawn with SpriteBatch | none (demo, no project) | `CASAENGINE_START_DEMO="Render-to-texture demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<png> CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=3000` then `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` | none (automatic capture after 3 s) | 2026-12-23 | 766750000 |
| [engine/cameras-and-views-buffered-resolution.png](engine/cameras-and-views-buffered-resolution.png) | BufferedResolutionSample (TitleWorld) in the Launcher window, virtual resolution presented in the window | `Projects/BufferedResolutionSample` copied outside the repository | `CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe <copy>.json` | window captured after 8 s by a PrintWindow script, no input | 2026-12-23 | 766750000 |
| [engine/cameras-and-views-perspective-sample.png](engine/cameras-and-views-perspective-sample.png) | PerspectiveCameraSample in the Launcher window: checkerboard backdrop, green and brown halves, orange box on a yellow square | `Projects/PerspectiveCameraSample` copied outside the repository | `CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe <copy>.json` | window captured after 8 s by a PrintWindow script, no input | 2026-12-23 | 766750000 |
| [engine/physics-and-collision-3d-demo.png](engine/physics-and-collision-3d-demo.png) | Collision 3D demo: a pile of boxes with the green wireframes of the physics debug view and the yellow marker of a shape sweep | none (the built `CasaEngine.Demos` output, run in place, no `Projects/` copy needed) | `CASAENGINE_START_DEMO="Collision 3d basic demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/c3d.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=4000 CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` | none | 2026-12-23 | `cd06e20b1` |
| [engine/physics-and-collision-2d-demo.png](engine/physics-and-collision-2d-demo.png) | Collision 2D demo: boxes and discs, the blue frame of the trigger zone, the green lamp lit | none (same built output) | `CASAENGINE_START_DEMO="Collision 2d basic demo" CASAENGINE_CAPTURE_SCREENSHOT_PATH=<out>/c2d.png CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS=5000 CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` | none | 2026-12-23 | `cd06e20b1` |
