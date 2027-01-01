# Debug tools

> **Status:** Partial
> **Verified against:** `6a99fc656`; a game driven from outside against `ff657028c` + this change; the text of `draw.spatial_index` against `911b1e7cf` + this change (code); `perf.visibility` against `9fc711df5` + this change (build, tests)
> **Verification:** code, build, tests, demo
> **Summary:** The debug tool registry of a game: what a tool is, how a game adds its own, and how a build leaves the tools out. Built-in tools for the physics volumes, time, measures, the free camera and the effects of the picture, and an in-game menu; the same content in a panel of the editor, and remote commands of the editor and of a game run alone.
> **Code:** `CasaEngine/Framework/DebugTools/` (`DebugToolRegistry`, `DebugTool` and its six kinds), `CasaEngine/Framework/Application/CasaEngineGame.DebugTools.cs`, `CasaEngine/Framework/DebugTools/Internal/FreeCamera.cs`, `CasaEngine/Framework/DebugTools/Internal/RenderDebugTools.cs`, `CasaEngine/Framework/Rendering/RenderDebugState.cs`, `CasaEngine/Framework/DebugTools/Internal/DebugToolsMenu.cs`, `CasaEngine/Framework/DebugTools/Internal/DebugToolsPanel.cs`, `CasaEngine.Launcher/Program.cs`, `CasaEngine.Remote/GameRemoteHost.cs`, `CasaEngine.Remote/GamePicture.cs`, `CasaEngine.Remote/RemoteCompareCommands.cs`, `CasaEngine.Remote/RemoteReportCommands.cs`, `CasaEngine.Remote/DebugLogBuffer.cs`, `Directory.Build.props`, `Tools/publish-launcher.sh`

## Objective

Give a game one place to declare what it lets a developer change or read while it runs. A tool is written once; the interfaces that show the tools read the registry. How it works inside: [../architecture/debug-tools.md](../architecture/debug-tools.md).

## Concepts

- **Registry** (`DebugToolRegistry`, `CasaEngineGame.DebugTools`): the tools of one game. Two games in one process have two registries.
- **Tool** (`DebugTool`): an identifier, a title, a category, a help text and a kind. An identifier is lower case words (letters, digits, underscores) separated by dots, and unique in its registry.
- **Kinds**: `DebugToggle` (a switch), `DebugNumber` (between a minimum and a maximum, with a unit), `DebugChoice` (one of a list, by index), `DebugVector` (three numbers), `DebugReadout` (a text, only read) and `DebugAction` (run from 1 to its maximum count).
- **Value** (`DebugToolValue`): a kind and its field.
- **Session**: what a game adds while a host session runs (the editor play mode) leaves the registry when the session ends.

## Features

- `Register`, `Unregister`, `TryFind`, `Tools` (in registration order) and `Version`, which changes when a tool enters or leaves.
- `TrySet` and `TryRun` are the only path that writes. They check the kind, the bounds, that numbers are finite, the choice index and availability. A refused value changes nothing, and the error says what is allowed and the current value of a number, a choice or a vector.
- An exception of a tool is caught by the registry, logged once for that tool, and returned as an error. `Read` then gives a value of kind `Readout` with the error text.
- `Unavailable`: a function that returns why the tool cannot be used now, or null.
- At the end of a session the tools added during it are removed, a tool from before it that the game removed comes back, and those tools get back the values they had when the session began.
- Time tools, which drive `CasaEngineGame.SimulationClock` ([application-and-game-loop.md](application-and-game-loop.md)). Under the editor `time.pause`, `time.step` and `time.speed` are unavailable while nothing is played.

  | Tool | Kind | What it does |
  |---|---|---|
  | `time.pause` | toggle | Pauses or resumes. |
  | `time.step` | action, 1 to 600 | Pauses, then runs that many frames of one physics step each. Pending until they are run. |
  | `time.speed` | number, 0.05 to 1 | Slows the game; multiplies its `TimeScale`, without writing it. |
  | `time.frame` | readout | The number of the last simulated frame. |

  While paused the game gets no new input, its interface is still ([input.md](input.md)) and its sound is silent, after a step too ([audio.md](audio.md)); the previews of the editor still play. A slowed game keeps the sound at its normal speed.
- `physics.debug_draw`: the physics debug view (`PhysicsDebugViewRendererComponent.DisplayPhysics`), off by default in a game; the editor turns it on. Unavailable before the game is initialized.

## In-game menu

In a game run alone, `F10` opens and closes a window listing every tool of the registry, those a game adds too. The editor never opens it.

![The in-game menu over the game screen of SampleProject](../images/engine/debug-tools-menu.png)

- Turn the tools on first: `game.DebugTools.IsEnabled = true`, or start `CasaEngine.Launcher` with the environment variable `CASAENGINE_DEBUG_TOOLS` set to `1`. Another key: `DebugTools.MenuKey`.
- The tools are listed under their category, one row per tool: a box for a toggle, a field for a number or a vector, a list for a choice, a text for a readout, a `Run` button for an action (it runs it once). The field above keeps the tools whose identifier or title contains the text.
- A row is disabled and says why while its tool is unavailable; a refused value is shown in its row. In a field of a number with decimals or of a vector axis, `0,25` is read as `0.25`; the value is shown with a point.
- While it is open, the keyboard is the menu's. The mouse is the menu's over it, or for a gesture that started on it; elsewhere it stays with the game, or with the free camera when that one is on. The gamepad stays with the game. A gesture the menu holds when it closes, by its key, its button or the tools turned off, stays away from the game until the buttons are released. So does a key held at that moment, until it is released; the menu key, and a key pressed afterwards, are the game's. The game still sees the key press that opens the menu.
- The menu and the free camera of a game run alone read the window itself: they answer while a modal screen of the game takes the keyboard and the mouse from the game.
- A game that hides the system cursor gets it shown while the menu is open, and hidden again when it closes. A game that itself shows the cursor while the menu is open has it hidden at the close all the same: the value it writes is the one already there, and nothing tells them apart. Set `IsMouseVisible` after the menu closed (`IsDebugMenuOpen`).
- The menu works while the game is paused or slowed. To fly the free camera by the keyboard, turn it on, then close the menu.

## Effects of the picture

Cuts effects of the picture to find which one spoils it. Only the picture changes: the world, its environment, the materials and the files are left as they are, and once everything is back the picture is the same to the pixel ([ADR-0508](../decisions/0508-the-debug-render-state-applies-after-the-environment-resolution.md)).

| Tool | Kind | What it does |
|---|---|---|
| `render.shadows` | toggle | Off: the shadow pass is not drawn. |
| `render.bloom` | toggle | Off: no bloom. |
| `render.ssao` | toggle | Off: no ambient occlusion. |
| `render.fog` | toggle | Off: no fog. |
| `render.antialiasing` | toggle | Off: no FXAA. |
| `render.tonemap` | toggle | Off: the legacy colour pipeline, so without bloom, ambient occlusion and FXAA too. |
| `render.exposure` | number, -8 to 8 stops | Added to the exposure of the world, which the game may keep animating. |
| `render.reset` | action | Draws the world as it asks again. |

- A toggle is on while the effect is drawn as the world asks; it can only cut an effect, never add one. It is unavailable, and says why, when the world does not use the effect.
- The cuts are the same for every view of the game. A new world gets them too; the end of a session takes them back.
- Under the editor, outside a play session, they apply to the views of the edited world, not to the asset previews.

### Families of draws

A whole family can be hidden too, to find which one draws what is wrong. These toggles are always available, and `render.reset` puts them back with the rest.

| Tool | What it hides |
|---|---|
| `render.sky` | The sky and the other backgrounds behind the scene. |
| `render.opaque` | The opaque static and skinned meshes. They keep casting their shadows. |
| `render.transparent` | The transparent static and skinned meshes. |
| `render.particles` | The particles. |
| `render.interface` | The interface of the game, of the views and of the window. The menu of the tools stays. |

- Only the drawing is skipped: the game keeps submitting what is hidden, and nothing piles up meanwhile.
- Sprites, tiles and debug lines belong to none of these families.

### Views

`render.view` is a choice of what the meshes are drawn as. `render.reset` brings `Normal` back.

![The eight views of Debug tools demo, two rows of four: the normal picture, wireframe, unlit, normals, depth, overdraw, lighting only and no texture](../images/engine/debug-tools-views.png)

In `Debug tools demo`, from left to right: `Normal`, `Wireframe`, `Unlit`, `Normals`; then `Depth` (range 40), `Overdraw`, `Lighting only`, `No texture`.

| Value | What is drawn |
|---|---|
| `Normal` | The picture as the world asks. |
| `Wireframe` | The edges of the triangles of the static and skinned meshes, moving with their animation. |
| `Unlit` | The base colour of each surface: texture and material colour, without any light. |
| `Normals` | The normal each pixel is lit with, in world space, from -1..1 to a colour: facing +X is red, +Y green, +Z blue. |
| `Depth` | The distance to the camera, black at 0 and white at `render.depth_range` (100 units by default). |
| `Overdraw` | A fixed step added for every surface painted on a pixel: the brighter, the more layers. |
| `Lighting only` | The lighting on white surfaces: the materials with a white texture and a white colour. |
| `No texture` | The materials with a white texture, their colours kept. |

- `Unlit`, `Normals`, `Depth` and `Overdraw` replace the shader of the meshes. The picture is then drawn with the legacy colours and without post effects, so what is read on screen is the value itself. Cut-out textures keep their holes.
- A see-through surface (a blend other than opaque) keeps its shape in those views too. `Unlit` blends it over what is behind, as its material does. `Normals` and `Depth` show values, which are not mixed: the surface is written over what is behind, and only what is completely empty (an alpha of zero) is left out. `Overdraw` counts every pixel the surface is computed for, the empty ones too.
- `Normals` includes the normal map of a static mesh, and turns the normal on the back of a double-sided skinned face, as the lighting does ([ADR-0518](../decisions/0518-the-seen-side-of-a-double-sided-skinned-face-comes-from-geometry.md)). The lit shaders of the static meshes turn none, so neither does the view.
- A mesh drawn with a shader of the project, or with the effect material of a played model, keeps its draw. `render.view_skipped` says how many draws of the last frame were kept that way.
- `Lighting only` and `No texture` keep the materials and their shaders, and change only what is read. Cut-out and see-through surfaces keep their shape: the tool makes, once for each of their textures, a white copy with the same transparency. Under a blend that adds the colour as it is (`AlphaBlend`, the default of a transparent material), the colours of the copy equal its alpha, so that what is empty stays empty. A mesh waits one frame for its copy, counted meanwhile; it is also kept and counted when its texture cannot be copied (a render target, or no memory left). The copies are released when the view or the tools are turned off, and when their texture is disposed or no longer drawn.
- Vertex colours, emission and, in `Lighting only`, the reflections stay.
- Not shown by the four replacement views: detail textures, the colour or texture overrides of one instance, and in `Unlit` the vertex colours of a static mesh.

- In `Wireframe` a face that is hidden stays hidden, and the depth bias of the materials is kept. The sky, the sprites, the particles, the shadows and the interface are drawn as usual.

## Freezing what is visible

`render.freeze_visible` keeps the entities the free camera sees at the moment it is turned on: fly away, and only those are drawn, inside the yellow lines of the frozen volume. It shows what the culling keeps.

- It needs `camera.free`, and is lifted when the free camera is turned off. It applies to the view the free camera draws; the other views go on as usual.
- Only the choice of the entities drawn is frozen. They keep moving, and the shadows follow their own rule: an entity out of the volume can still cast into the picture.

## Free camera

Draws the game from a camera of its own, to look at a scene from anywhere while it runs, is paused or is slowed. Only the picture moves: the camera the game reads, its screen to world conversions and the camera occluders stay those of the game ([ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md)). Under the editor the camera tools are unavailable while nothing is played.

| Tool | Kind | What it does |
|---|---|---|
| `camera.free` | toggle | Turns the free camera on or off. |
| `camera.position` | vector | World units. |
| `camera.yaw` | number, -180 to 180 degrees | Heading, growing to the right. |
| `camera.pitch` | number, -90 to 90 degrees | Growing upwards. |
| `camera.speed` | number, 0.1 to 1000 units per second, 10 by default | Speed of flight; panning and the wheel grow with it. |

- The first time it is turned on in a session, it starts from the viewpoint of the game (without the shakes and without any roll). Turned off and on again, it is where it was left. It stays there across worlds, and applies to the active view among the views of the game. The end of a session turns it off and forgets the place.
- `camera.position`, `camera.yaw` and `camera.pitch` can only be set while it is on; off, they read where it would be.
- Controls, those of the editor viewport ([../editor/viewport-camera-controls.md](../editor/viewport-camera-controls.md)): right button to look, with the movement keys to fly (keys by their place on a QWERTY keyboard, arrows too; E and Q, or Page Up and Page Down, along the vertical of the world, +Y or +Z), wheel during the right button for the speed, wheel alone to advance, middle button to pan. It moves in real time, so pause and slow motion do not slow it.
- While it is on, the keyboard and the mouse are its own: the game and its interfaces see them at rest (a held key is seen released once). The gamepad stays with the game. Under the editor, it only takes what is given to a view of the game.
- The projection stays the one of the game: a 2D scene pans but does not zoom. In a scene whose unit is a pixel, raise `camera.speed`.
- A view drawn on demand is drawn again when the camera moves.

There is no key to turn it on: tick `Free camera` in the in-game menu, or use the registry.

```csharp
game.DebugTools.TryFind("camera.free", out var free);
game.DebugTools.TrySet(free, DebugToolValue.Toggle(true));
```

## Prerequisites

Not applicable: the registry exists on every `CasaEngineGame`.

## Configuration

- `DebugTools.IsEnabled`: false by default. While false, no key is answered and no menu is created.
- Turning it off while the game runs ends the effects of the tools of the engine: `errors.pause` is off and its remembered errors are forgotten, `ui.inspect`, `camera.free`, the cuts of the picture, `perf.measure` (and so the curve and a running period) are off, the steps asked for are dropped, and a pause, a speed or physics volumes set through the tools are given back. A pause, a speed or volumes the game set itself stay. Turning the tools on again starts none of them; their settings (`camera.speed`, `perf.hitch_ms`) are kept. Tools a game added are not touched.
- `DebugTools.MenuKey`: `F10` by default.
- `CASAENGINE_DEBUG_TOOLS=1`: `CasaEngine.Launcher` turns the tools on. Read by the launcher only.
- `CASAENGINE_DEBUG_REMOTE=1`: `CasaEngine.Launcher` turns the tools on and serves them on a local pipe ([below](#drive-a-game-from-outside)). Read by the launcher only.
- MSBuild property `CasaEngineDebugTools`, `true` by default. With `-p:CasaEngineDebugTools=false`, `IsAvailable` is false, `Register` and `IsEnabled = true` do nothing, and the first such request writes one warning. The public types stay, so a game assembly built with the tools still loads. The property must be global (on the command line): it has to reach `CasaEngine.csproj`, which other projects build by reference.

## Publish a game

```bash
Tools/publish-launcher.sh <output-folder>
```

The script publishes `CasaEngine.Launcher` in Release without the debug tools into the folder, which must not exist or be empty, then proves it: the publication holds neither `CasaEngine.Remote.dll` nor `CasaEngine.Editor.Remote.Protocol.dll`, `FreeCamera`, `DebugToolsMenu`, `BuiltInDebugTools`, `UIInspector`, `ErrorPause`, `MeasurementTools` and `FrameRecorder` are types of an ordinary `CasaEngine.dll` and not of the published one, and the published launcher, started on a copy of `Projects/VideoSample` with `CASAENGINE_DEBUG_TOOLS=1` and `CASAENGINE_DEBUG_REMOTE=1`, logs the warning about the missing tools and opens no pipe. The game opens a window for about 30 seconds. It needs `bash` and `pwsh`.

A game gets its own name and icon with two more arguments, `-p:CasaEngineGameName=<name>` and `-p:CasaEngineGameIcon=<absolute path to an .ico>` ([ADR-0601](../decisions/0601-the-launcher-takes-the-project-beside-it-and-logs-in-the-users-folder.md)): the executable is `<name>.exe`, which the script checks and starts, the other libraries keep their names, and the window shows the icon. A project placed in `Game/project.json` beside it starts with a double click ([launch-arguments.md](launch-arguments.md)).

- `Tools/publish-launcher.sh --check <published-folder>` runs the proofs on the files of a publication made another way.
- Arguments after the folder go to `dotnet publish`.
- The script also refuses a publication that holds a `tahoma*` or `arial*` file under `Content`. The content projects no longer ship those fonts (ADR-0600), but an output folder built before that keeps them and they are published: delete the `bin` and `obj` folders of the content projects and build again. A `dotnet publish` without the script does not check this.
- `dotnet publish` of the launcher without `-p:CasaEngineDebugTools=false` warns that the publication keeps the tools. A game with its own executable passes the property itself and gets no such warning.
- `CasaEngine.Editor` refuses to build with the property set to `false`: its pause goes through the tools.
- A build without the tools leaves a `CasaEngine.dll` without them in its output folder. Give it its own `--artifacts-path`, as the script does. Building `CasaEngine.MonoGame.sln` that way still copies the game assemblies of the samples into `Projects/`; an ordinary build puts them back.

## Required components

Not applicable: no component.

## Visible lifecycle

The menu is created at its first opening and kept until the game closes.

## C# usage

From `CasaEngine.Tests/DebugTools/DebugToolRegistryTests.cs`:

```csharp
using CasaEngine.Framework.DebugTools;

game.DebugTools.Register(new DebugNumber(
    "test.speed", "Speed", "Test", "A speed.", 0.05f, 1f, "x",
    () => model.Speed, value => model.Speed = value));

if (game.DebugTools.TryFind("test.speed", out var tool))
{
    DebugToolResult result = game.DebugTools.TrySet(tool, DebugToolValue.Number(0.25f));
}
```

`Register` throws `ArgumentException` for an identifier already taken or an invalid description.

## Verified examples

`DebugToolRegistryTests` (ran): every kind, every refusal, the session scope, two independent registries, and that the end of a session keeps no reference to the game.

`FreeCameraTests` (ran): the start from the game viewpoint, the game camera left unchanged, pause and slow motion, the next world, the vertical of a Z-up world, the input the game sees. The author tried the gestures on screen on 2026-12-25 and found them good.

`DebugToolsPanelTests` and `DebugToolsMenuTests` (ran, without a window): one row per kind, the search, tools added and removed, refusals, the menu key, what the menu takes from the game and its closing.

`Debug tools demo` of `CasaEngine.Demos` shows the tools on a living scene and adds four tools of its own, `demo.drop_boxes`, `demo.spin_speed`, `demo.load_ms` (0 to 100 ms that the script of the cube wastes each frame) and `demo.error` (logs one error, to try `errors.pause`), which leave with it (`DebugToolsDemoTests`, ran). With `perf.overlay` on, a load above `perf.hitch_ms` shows as a hitch whose slowest step is `update/world/entities`, and `perf.measure_a`, a change of the load and `perf.measure_b` give a comparison with a known answer. Leaving the demo also gives back the pause, the speed, the free camera, the measure and the physics volumes as they were when it was entered, because the menu is off in the other demos. Run on 2026-12-25 with a temporary capture harness, not committed: paused, the boxes, the script and coroutine counters and the picture stayed the same over 180 frames, and the free camera moved the view.

`Tools/publish-launcher.sh`, run on 2026-12-25: the three types were absent from the published `CasaEngine.dll`, and the published game ran on `VideoSample` with the warning and no error in its log; `F10` was not pressed in it. The same check failed on a publication made without the property. `CasaEngine.MonoGame.sln` built without the tools with no error.

The demo does its own logic outside the world, so `DemosGame` reads `SimulationClock.IsNextFrameHalted` before it updates a demo.

## Inspect the interface

Three tools of the `Interface` category read the interface of the running game: the desktops of its views and of its window, never the one of the in-game menu.

| Tool | Kind | What it does |
|---|---|---|
| `ui.inspect` | toggle | Frames the element under the mouse, looked for again when the mouse moves and otherwise four times a second. Unavailable under the editor. |
| `ui.element` | readout | The type, name and area of that element, its visual state and where its values come from; it says so when a modal window keeps the mouse from it. |
| `ui.focus` | readout | The element that has the keyboard focus. |

The readouts are made at most four times a second, and only when read; in pause they stay current. The tools take neither the keyboard nor the mouse from the game. A part of a control with no name of its own (the border of a button) is reported as the control.

![A magenta frame around the text of the button Count a click of Debug tools demo, the element under the mouse](../images/engine/debug-tools-interface.png)

## Pause on an error

| Tool | Kind | What it does |
|---|---|---|
| `errors.pause` | toggle, off | The first logged error pauses the game before its next frame. Steps still to run are given up, as on `time.pause` off. |
| `errors.last` | readout | The last error or reason that paused, with its frame. |
| `errors.count` | readout | How many errors were logged while the toggle was on. |
| `errors.clear` | action | Forgets the errors seen. |

A message that already paused the game does not pause it again, until `errors.clear` or the end of the play session; another message does. A script pauses its game on a condition of its own:

```csharp
if (health < 0)
{
    game.DebugTools.RequestPause("health below zero");
}
```

It does nothing while the tools are off or left out of the build.

## Measuring time, draws and memory

| Tool | Kind | What it does |
|---|---|---|
| `perf.measure` | toggle, off | Records each frame while on. Turning it on starts over, and gives the periods A and B up. |
| `perf.overlay` | toggle, off | Draws the work of the last 150 frames as a curve in the lower left corner of the window, the newest on the right, with the hitch limit as a yellow line and the frames per second, the work of the last frame and the draws of the game above. Turns the measure on; turning the measure off turns the curve off. It does not use `RenderView.ShowDebugOverlay`. Unavailable under the editor. |
| `perf.frame` | readout | Frames per second; median, 95th percentile and worst work of the kept frames (at most 600). |
| `perf.steps` | readout | The steps of a frame as a tree: average total time, own time and calls per frame. |
| `perf.visibility` | readout | The search for the visible entities in the last frame: entities indexed, kept for the views, added for the shadow maps, moves in the spatial index, and entities without finite bounds. |
| `perf.gpu` | readout | Average time of the graphics card in each drawn step, over the last 60 frames read. |
| `perf.draws` | readout | Draws, primitives, sprites and target changes of the last frame, the game and the tools apart. |
| `perf.memory` | readout | Managed memory, bytes allocated per frame by the game thread, collections since the measure began. |
| `perf.hitch_ms` | number, 5 to 1000, 33 | A frame whose work lasts longer is kept. |
| `perf.hitches` | readout | The last 16: time of day, frame, duration and slowest step. |
| `perf.period_seconds` | number, 1 to 60, 5 | How long `perf.measure_a` and `perf.measure_b` measure. |
| `perf.measure_a`, `perf.measure_b` | actions | Measure for that time and keep the frames as A or B. Turn the measure on; the action is pending until the period is over. |
| `perf.comparison` | readout | A and B: frames, median and 95th percentile; the change of the frame and of each step whose difference is proven. |
| `perf.export` | action | Writes the kept frames, and A and B, as one CSV file and one JSON file. |
| `perf.last_export` | readout | The paths of the files the last export wrote. |

`perf.visibility` writes for instance `512 indexed, 87 kept for 1 view, 14 more for shadows, 3 re-indexed, 0 without usable bounds`. The entities kept include those drawn for an Always Visible effect the index did not keep. With several views, the entities kept and added for shadows are summed over them; the indexed entities and those without finite bounds are those of the largest world drawn. The times of the two searches are the steps `visibility` and `shadow_visibility` of `perf.steps`. With the measure off, the readout says so and shows no figure.

The work of a frame goes from its first `Update` to the end of its `Draw`: the presentation, and the wait for the vertical blank, are not in it; frames per second counts from one frame to the next. The steps are wide (the entities are one step, scripts and animations included) and listed in [../architecture/debug-tools.md](../architecture/debug-tools.md#frame-steps). A frame cut by an exception is left out and counted. Off, the measure costs nothing and allocates nothing; on, a frame costs a few hundred nanoseconds more (about 60 ns for one step) and no allocation, except when a readout is read, which happens at most four times a second. The engine allocates on its own in some frames: `perf.memory` shows the total of the game thread, engine included.

`perf.gpu` reads OpenGL timestamps ([ADR-0507](../decisions/0507-gpu-time-is-measured-with-opengl-timestamp-queries.md)) for `draw` and the steps inside it, only while the measure is on. A frame is read once the card has finished it, a few frames later, so nothing waits; the readout says how many. When the card is more than 8 frames behind, frames are left out and counted. A frame times at most 64 steps; the others are counted and said. The times of the card do not add to the times of `perf.steps`: the card works while the game thread does something else. Without an OpenGL context, or without `GL_ARB_timer_query`, the tool is unavailable and says why. The export and the comparison of A and B use the times of the game thread only.

### Comparing two settings

Run `perf.measure_a`, change one setting, run `perf.measure_b`, read `perf.comparison`. It gives for each period the frames, the median, the two quartiles (half of the frames lie between them) and the 95th percentile, then the observed difference of the medians, B minus A, in all and by step. It gives no verdict ([ADR-0521](../decisions/0521-the-comparison-of-two-periods-gives-no-verdict.md)): two periods of the same settings differ, by 0.2 to 0.3 ms in a light scene and sometimes by 1 ms. Before concluding, repeat the comparison in both orders (A then B, then B then A) on a quiet machine, and trust a difference that keeps its sign and its size.

A period is given up if the game is paused, the world changes, the measure is turned off or another period starts; starting A forgets A and B, starting B forgets B. With vertical sync on, compare the work times, not the frames per second.

`perf.export` writes to `CasaEngine/debug-tools` under the temporary folder of the system, and nowhere else. The CSV has one line per frame (`set`, `frame`, `frame_ms`, then one column per step, in milliseconds); the JSON has the engine version, the graphics adapter, the window size, vertical sync and, for each set, the frames, the medians and the 95th percentiles. Numbers are written with a dot whatever the language of the system.

## Debug lines

`Line3dRendererComponent` draws the debug lines of a view. `AddLine` is hidden by what stands in front of it; `AddOverlayLine` is drawn without depth test and shows through. A flush draws up to `Line3dRendererComponent.MaximumLinesPerView` (50 000) lines of both kinds, in batches of 5 000; the lines beyond are dropped and counted in `FrameDroppedLineCount` until the next update.

## Debug drawings of the engine

The drawings the engine already had, as tools of the categories `Physics` and `Drawing`. All are off at start.

| Tool | Kind | What it draws or does |
|---|---|---|
| `physics.debug_mode` | choice | What `physics.debug_draw` shows: `Volumes`, `Volumes and contacts` (the default) or `Boxes`. It writes `PhysicsDebugViewRendererComponent.DebugMode`. |
| `draw.spatial_index` | toggle | The box the spatial index keeps for each entity (`World.DisplaySpacePartitioning`). |
| `draw.camera_occluders` | toggle | What the camera occlusion tests (`World.DisplayCameraOccluders`). |
| `draw.skeletons` | toggle | The bones and axes of the visible skinned meshes, over the mesh that holds them. |
| `draw.navigation` | toggle | The path each `NavigationAgentComponent` follows, in cyan. |
| `draw.lost_lines` | readout | The debug lines the last frame could not draw (see below). |

The two world settings are the ones of the game code: the tool reads them, puts the value asked for on each world loaded while it is on, and gives each world its own value back. Turning the tools off, or ending a session, gives everything back.

## Draw from a script

`CasaEngineGame.DebugDraw` draws in the world from the code of a game ([ADR-0510](../decisions/0510-debug-draw-is-a-public-api-that-does-nothing-without-the-tools.md)):

```csharp
var draw = game.DebugDraw;
draw.Line(start, end, Color.Red);
draw.Sphere(target, 0.5f, Color.Yellow, new DebugDrawOptions(Seconds: 2f, Category: "ai", ThroughWalls: true));
if (draw.IsActive)
{
    draw.Text(head, $"state {state}", Color.White);   // the text is built only when it is shown
}
```

| Call | Draws |
|---|---|
| `Line` | A line. |
| `Box` | The edges of a bounding box. |
| `Sphere` | Three circles. |
| `Axes` | The axes of a pose: X red, Y green, Z blue. |
| `Text` | A text over the picture, where the position is seen; walls do not hide it. |

- Without `Seconds`, a drawing lasts the frame of the game it was asked in: ask it again each frame. With it, it stays that long in game time, so it stays while the game is paused.
- Every view of the game shows the drawings. `ThroughWalls` shows the lines through what stands in front of them.
- A category gives the switch `draw.script.<category>` (lower case words), gone with the session; a name that cannot be one goes to `draw.script.other`, with a warning. So do the categories beyond the 64th, with one warning. Turning the tools off removes these switches.
- A change of world forgets the drawings, whatever their time left.
- While the tools are off or left out of the build, the calls do nothing and allocate nothing.
- 4096 drawings at most; the ones beyond are counted in `draw.lost_shapes`.

![Debug tools demo: a box, a sphere and the text script: 507 drawn by a script around a blue cube, the bones of the character over its mesh, the path of the walker, and its state written above it](../images/engine/debug-tools-drawings.png)

## Inspect the entities

The menu and the editor panel have a second tab, `Entities`: the tree of the entities of the current world, a search by name, and under it the values of the components of the chosen entity.

- The values are those the editor lets a user change ([ADR-0511](../decisions/0511-one-rule-for-the-properties-that-can-be-inspected.md)). While the world is played (a game, or Play in the editor) they can be changed; the change acts on the running game only, is saved nowhere and makes no history entry. In the editor outside Play they are read only. A property that throws shows its error instead of a value, and a type without an editor (a GUID) is read only.
- The readouts `inspect.coroutines` (the running coroutines, their owner, what each waits for and the time left) and `inspect.cutscene` (the cutscene, its state and current action) show what the scripts of the world are doing; a tool that asks for them from outside has a fresh value even while the game is paused. They are made only when read, at most four times a second.
- With `inspect.overlay` (category `Inspection`) on, the state of the chosen entity is written above it: its name, then the movement state, ground contact and speed of its character controller, and the animation its sprite or skinned mesh plays. What it does not have is left out. The text is made at most four times a second and the choice stays when the menu is closed.
- The tree is read at most twice a second, while the tab is shown. A destroyed entity leaves the inspector, and a new world replaces the tree.
- In a running game, a left click in the picture chooses the entity under the pointer while the `Entities` tab is shown; the game does not receive that click. The nearest visible entity whose box the ray enters is chosen, seen from the free camera when it is on; a box that holds the camera (a room) is passed over, and a click in the void chooses nothing. The editor panel does not pick.

![The Entities tab of the in-game menu in Debug tools demo: the list of entities and, under it, the editable position and scale of the chosen one](../images/engine/debug-tools-entities.png)

## Drive a game from outside

Start the launcher with `CASAENGINE_DEBUG_REMOTE=1`, from a build that has the tools:

```bash
CASAENGINE_DEBUG_REMOTE=1 CasaEngine.Launcher.exe MyGame.json
casa-editor targets
casa-editor call debug.set '{"tool":"time.pause","value":true}' --target game
casa-editor call debug.run '{"tool":"time.step","count":3}' --target game
```

The game then answers `debug.list`, `debug.get`, `debug.set` and `debug.run` as the editor does, paused or not: the commands run on the game thread at the start of each update. `debug.run` answers once the action is done, with the number of the last simulated frame.

It also serves two commands the editor does not have under these names:

| Command | What it does |
|---|---|
| `game.status` | `tools_enabled`, the name of the project and, while the tools are on, of the current world. No path. |
| `capture.game` | Writes the picture the game shows after its next draw to a PNG file in `%TEMP%/CasaEngine/debug-tools/`, and returns its path and size. The in-game menu, the frame curve and the inspection frame are left out; `{"tools":true}` keeps them. Through the MCP server the picture comes back as an image. |
| `world.entities`, `entity.get` | The entities of the current world and the editable properties of the components of one of them, in the shape the editor answers ([../editor/editor-remote-control.md](../editor/editor-remote-control.md)). |
| `entity.set_live` | Changes one of those properties in the running game: `entity_id`, `component_id`, `property`, `value`. Nothing is saved. |
| `logs.read` | The log of the game since the access opened: the last 2000 lines, at most 200 per read, from a cursor (`from_sequence`, `next_sequence`); `lost` counts the lines dropped before they were read. |

`debug.report`, served by the editor too, answers in one command for one frame of the game: the picture (without the menu), the frame number, the world, the view cameras, the pause, the value of every tool that can be used and why the others cannot, the errors and the last 100 log lines. It writes `report.json` and `image.png` to a `report-<time>` folder of `%TEMP%/CasaEngine/debug-tools/`. A readout your game adds appears under `tools` without more work. A report whose picture does not come in 30 seconds fails and leaves no folder. The answer stays under one message: the log is cut first and `log_truncated` says so.

```bash
casa-editor call debug.report --target game
```

`capture.compare`, served by the editor too ([../editor/editor-remote-control.md](../editor/editor-remote-control.md)), compares two PNG files with a tolerance and writes where they differ: the first picture in grey, the different pixels in red. Here, a paused game with and without `perf.overlay` (`capture.game` with `tools` true for the second):

![Difference picture of two captures of VideoSample: the frame curve of perf.overlay in red over the grey video frame](../images/engine/debug-tools-difference.png)

```bash
casa-editor call capture.compare '{"first":"C:/.../game-A.png","second":"C:/.../game-B.png"}' --target game
```

A picture or a log sent to an agent leaves the machine with the requests of the model.

The access has the protections of the one of the editor ([../editor/editor-remote-control.md](../editor/editor-remote-control.md)): a local pipe for the current user, a token in the discovery file, no network port, and it is refused while the game runs as administrator. A game reads no argument of its own for it. Without the variable there is no pipe and no discovery file; the discovery file is removed when the game ends normally.

`casa-editor --target game` and `casa-editor-mcp --target game` (the `casa-game` entry of `.mcp.json` and `.vscode/mcp.json`) reach it; without `--target` both reach an editor. With several games, pass `--pid`.

The access stays open when the game turns the tools off, but it then refuses every command, reads included (`The debug tools are off.`), and ends those still waiting. Only `game.status`, `editor.hello` and `commands.list` answer, until the game turns the tools on again; nothing from outside turns them on. A command of this access refuses an argument it does not know.

A game with its own executable does not get the access: `GameRemoteHost` is internal to the engine and only the launcher opens it.

### A session of an agent

On a copy of `Projects/VideoSample` (`<copy>`), with the launcher and `casa-editor` built:

```bash
CASAENGINE_DEBUG_REMOTE=1 CasaEngine.Launcher.exe <copy>/VideoSample.json &
casa-editor targets                                                                     # one program of kind "game"
casa-editor call debug.set '{"tool":"errors.pause","value":true}' --target game          # stop on the first error
casa-editor call debug.set '{"tool":"time.pause","value":true}' --target game
casa-editor call debug.run '{"tool":"time.step","count":3}' --target game               # answers with the frame reached
casa-editor call debug.report --target game                                             # report.json and image.png
casa-editor call capture.game --target game                                             # first picture: note "file"
casa-editor call debug.run '{"tool":"time.step","count":30}' --target game
casa-editor call capture.game --target game                                             # second picture
casa-editor call capture.compare '{"first":"<file 1>","second":"<file 2>"}' --target game
casa-editor call logs.read '{"max_entries":5}' --target game
casa-editor call debug.get '{"tool":"errors.count"}' --target game
casa-editor call debug.set '{"tool":"time.pause","value":false}' --target game
```

Each answer is JSON on the standard output; a refusal ends with exit code 1 and says why. To see `errors.pause` stop a game, turn it on in `Debug tools demo` and run `demo.error` from the menu; that demo is not reached from outside, since only the launcher opens the access.

## Editor integration

The editor play mode opens and closes the session scope, through `CasaEngineGame.BeginGameSession` and the end of the session. It turns the tools on for the session, starts with `physics.debug_draw` off and the clock running, and gives everything back at Stop ([../editor/play-in-editor.md](../editor/play-in-editor.md#pause)). Its Pause toggle and `time.pause` are one state. The editor shows the tools in its `Debug Tools` panel (`Windows > Debug Tools`), with the content of the in-game menu, which itself does not open under the editor.

## Constraints

- A delegate of a tool runs on the thread that calls the registry; nothing marshals it to the game thread.
- A tool of the game that must not outlive a session has to be registered after the session began, which is the case for scripts and the game instance.

## Limitations

- A running editor serves the tools to agents and scripts through `debug.list`, `debug.get`, `debug.set` and `debug.run` ([../editor/editor-remote-control.md](../editor/editor-remote-control.md#debug-tools)); a game run alone serves them when its launcher is asked to ([above](#drive-a-game-from-outside)).
- The author tried on screen on 2026-12-25 the hidden physics volumes, the in-game menu with its search and its settings by mouse, the free camera, the pause of the editor play mode and its sound, the editor panel and step button, and the demo (frame by frame, slow motion): all good.
- A mesh moved by physics is drawn one physics step behind its body, which shows when the volumes are displayed or the game is stepped. A fix is in progress apart from these tools.

## Performance

The registry does nothing per frame; a frame of the free camera allocates nothing (`FreeCameraTests`). `Read` calls the delegate of the tool; a `DebugReadout` may allocate and is meant to be read on demand only.

## Common errors

- A delegate of a tool that throws does not stop the game or the editor: the error is logged once per tool; a throwing `Unavailable` makes the tool unavailable, with the error as the reason. Code that shows tools asks `DebugTools.UnavailableReason(tool)`, not `tool.Unavailable`.
- A second tool with the same identifier: `ArgumentException` naming the identifier.
- An identifier with a capital or a space: `ArgumentException`.

## Links

- [../architecture/debug-tools.md](../architecture/debug-tools.md)
- [ADR-0485](../decisions/0485-debug-tool-registry-per-game.md)
- [ADR-0486](../decisions/0486-simulation-clock-apart-from-time-scale.md)
- [ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md)
