# Demos main screen

> **Status:** Implemented
> **Verified against:** `09f78dab0`
> **Verification:** manual check missing
> **Summary:** The main screen of `CasaEngine.Demos` (themed demo tree, one fresh world per demo), how to add a demo, the demo input mapping and the environment variables that automate a run.
> **Code:** `CasaEngine.Demos/DemosGame.cs`, `CasaEngine.Demos/Demos/DemoUI/MainMenuScreen.cs`, `DemoInput`, `Demo`

`CasaEngine.Demos` starts on a main screen that presents the demos. Choosing one loads a fresh world for it; during a
demo, Esc or the gamepad Select (Back) button returns to the main screen. Every demo uses the whole window. What each demo shows, and the sample projects of `Projects/`, are in
[demos-and-samples.md](demos-and-samples.md).

## Main screen

- It lives in a world of its own, the menu world, rebuilt every time the player comes back. That world has a fixed
  camera and no scene; the screen covers its whole view (`Content/Screens/main-menu.xaml`, `MainMenuScreen`, MGUI
  built-in Dark theme).
- Left: the themes and their demos, in a tree. Right: the sheet of the selected demo (title, theme, description, then the controls, the points to look at and the documentation page when the demo has them; `MainMenuScreen.ShowSheetOf`).
  Bottom: the controls hint, and the Launch and Quit buttons.
- It opens on the first registered demo (index 0), or on the demo the player just left.

## Controls

| Where | Input | Effect |
| --- | --- | --- |
| Main screen | Up / Down, D-pad | Moves the selection; the sheet follows. |
| Main screen | Right / Left, D-pad | Expands a theme or goes down to its first demo / collapses a theme or goes up to it. |
| Main screen | Enter, A, double click on a demo, Launch | Launches the selected demo ("Loading ..." shows for one frame). |
| Main screen | Quit, closing the window | Quits. Esc and Back do not quit from the main screen. |
| Demo | Esc, Select (Back) | Returns to the main screen. Esc does nothing while the debug menu (`F10`) is open; Select still returns. |
| Demo | F1, Start | Hides or shows the help panel. |

The keys and buttons of a demo are on its sheet and in its help panel; both are written from the input configuration
(see "Input" below).

## Worlds

- Each launch creates a new `World`, which the demo builds in code before the world loads (`Demo.Initialize`,
  `ConfigureSceneLighting`, `CreateCamera`): its entities, physics space policy and camera are in place when
  `World.LoadContent` and the view bootstrapper run. Only `InitializeCamera` and the demo's UI wait for
  `GameManager.WorldLoaded`.
- Leaving a world (to a demo or back to the menu) clears it first: `GameManager.SetWorldToLoad(World)` replaces the
  current world without clearing it. Its entities, physics context, voices and UI are released, then the demo's `Clean`
  runs. The engine then frees the assets no one holds any more (ADR-0036, ADR-0037).

## Themes

The themes and their demos are a learning path, in this order (ADR-0090). Inside a theme, the registration order in
`DemosGame.LoadContentPrivate` is the order of the tree; the themes are ordered by `DemosGame.ThemeOrder`, so a demo
registered last (for example Skinned tint and blend) appears in its own theme, not at the end.

| Theme | Demos (by `Title`) |
| --- | --- |
| Getting started | Hello world, Moving an entity, Loading a model, World made in the editor: the minimal, commented demos to read first. |
| Rendering | Static model demo, Material system demo, Particle system demo, Lens flare demo, Environment showcase, Fog, Depth warp, UV scroll, Depth offset, Mesh blend modes, Static model vertex colours, Skinned tint and blend, Render group tint, Screen veils, Translucent meshes among sprites |
| Animation | Skinned mesh demo, Rigid-part character, Animation blend demo, Animation IK demo, Skeletal animation blending |
| Physics | Collision 3d basic demo, Collision 2d basic demo, Top down elevation demo, Triangle collision field demo, Stacked floors |
| Gameplay | Player input and possession demo, Coroutine demo, Save game demo |
| Scene and views | Scene management demo, Split-screen demo (2 views), Render-to-texture demo, Entity shift, World resume demo, Spline demo |
| Cutscenes | Cutscene MoveTo demo, Cutscene NavigateTo demo, Cutscene roles demo, Cutscene gestures demo, Cutscene manual clock demo, Entity transform track, Camera shake |
| 2D and tile maps | Tile map demo, Tile map 3d demo, Tile map surface screen demo, 2D layers demo |
| UI | MGUI UI Overlay Demo (HUD + Modal Screens), World-space UI demo, World-Anchored Dialogue Demo, Placed dialogue boxes demo |
| Audio | Audio demo |
| Engine validation | Static shadow validation demo, ViewManager v2 Sandbox, Frozen frame demo, Colour pipeline demo, PBR material demo, Screen feedback demo: scenes that check the engine rather than teach a feature. |

## A world made in the editor

"World made in the editor" is the one demo that builds nothing in code. `Demo.CreateWorld` returns the world of a demo:
a new empty `World` by default, and for this demo a copy loaded from the asset catalogue, the way the engine loads
`FirstWorldLoaded`:

```csharp
AssetInfo worldAsset = AssetCatalog.GetByFileName(@"EditorWorld\EditorWorld.world");
return game.AssetContentManager.LoadCopy<World>(worldAsset.Id);
```

- The world and its assets are in `CasaEngine.Demos/Content/EditorWorld/`, listed in `Content/AssetInfos.json`. They are
  a copy of the first world of `Projects/SampleProject` (a ground with a collider, three instances of `Box.entity`, two
  lights, a camera).
- The demo creates no camera: the view shows the camera saved in the world, and `InitializeCamera` receives it. That
  camera was saved under the ground, so the demo frames the scene and gives it the demos' camera script.
- `CasaEngine.Demos/Content/DemosGame.json` is the project file to open in the editor to change the world.
- Limit: the editor automation has no command that creates a world or an entity, so this world could not be authored
  by a script; it is a copy.

## Adding a demo

```csharp
// DemosGame.LoadContentPrivate: the registration order is the order inside the theme. Name a demo by its title in
// scripts and documentation: its index changes when a demo is added before it.
AddDemo(new MyDemo(), ThemeRendering);
```

- `Title` is the tree entry and the sheet title, `Description` the sheet text (plain text, no MGUI markup).
- Build the scene in `Initialize` on `game.GameManager.CurrentWorld`: it is the demo's new world, not yet loaded.
- Read input with `DemoInput.IsDown(game, action)` and `DemoInput.WasPressed(game, action)`, never a key or a button:
  add the action to `Content/demos-input.buttonsMapping`, and name it in `Controls` with `DemoControl.ForActions`.
  Esc, F1 and Enter belong to the demos app.
- Release in `Clean` what the world does not own; the world itself is already cleared when `Clean` runs.
- A demo that reads its own back buffer to check itself overrides `ReadsItsOwnImage`: the app then draws neither the
  reminder nor the help panel over it (the Frozen frame demo). Count from the state found in `Initialize`, not from
  zero: a service of the game keeps its counters from one visit of the demo to the next.
- Keep the demo file for what the demo teaches. A text overlay, a stress run or meshes built in code go in a
  neighbour file of the same partial class: `AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`, `AnimationBlendDemo.Hud.cs`,
  `MaterialDemo.Procedural.cs`.

## Input

Every demo, the main screen and the help panel read named actions; the keys and the gamepad buttons are in one file,
`CasaEngine.Demos/Content/demos-input.buttonsMapping`. It is an ordinary `.buttonsMapping` asset of the engine:
`DemoInput.Load` reads it with `AssetContentManager.LoadCopy<ButtonsMapping>` and adds its actions to the game's
`InputMappingManager`, which the engine updates once per frame.

```csharp
if (DemoInput.WasPressed(game, "Collision.Throw")) { ... }   // the frame the key or the button goes down
if (DemoInput.IsDown(game, DemoInput.MoveLeft)) { ... }      // while it is held

public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
{
    DemoControl.ForActions("throw a ball", "Collision.Throw"),                 // sheet: "Space / A: throw a ball"
    DemoControl.ForActions("move the cube", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
};
```

- To change a key or a button, edit the file: the demo and its sheet follow. An action is `Group.Name`
  (`Move.Left`, `Audio.OneShot`); `key_button` is its key, `alternative_key_button` its gamepad button, a second
  key, or nothing (`NoDevice`).
- An action holds one key and one alternative, and no combination of keys. Three demos have more actions than a
  gamepad has buttons: the Audio, Animation blend and Animation IK demos give a button to their main actions only,
  and the rest stay on the keyboard (their sheet then shows a key alone).
- Nothing is read while the window is inactive.
- While a demo shows a modal screen (the pause menu of the UI overlay demo), the engine routes the keyboard to that
  screen only, so the demo's actions do not answer. The three actions of the app (back to the menu, help, launch) take
  their key and button from the same file but read the devices themselves, so that leaving a demo always works.
- The UI of the demos reads its navigation from a UI input mapping, `Content/demos-ui-input.buttonsMapping`, named by
  `UIInputMapping` in `Content/DemosGame.json` (ADR-0080). It binds what MGUI reads on its own without one: Enter, Space and
  A submit; Escape, B and Back cancel; the arrows, the D-pad and the left stick move; Apps and X open a context menu; the
  shoulders and the triggers. The modal dialogue bubble of the World-Anchored Dialogue Demo goes on with its `Submit`
  (ADR-0446), so that demo reads no device for it.
- A key in the file is a key position on a US QWERTY keyboard, read on the active layout (ADR-0096): `W` is the key
  above `S` whatever it types, `Z` on AZERTY. The sheets, the help panel and the text overlays of the Audio, Animation
  blend and Animation IK demos name the key of the active layout.
- Not in the file: the mouse and W A S D of the default camera (`ScriptArcBallCamera`, engine code, also read by
  position), the navigation of the tree of the main screen (MGUI) and the footer line of the main screen
  (`main-menu.xaml`).
- `CasaEngine.Tests/UI/DemoInputConfigurationTests.cs` checks that every action a demo names is in the file and that
  every action of the file is read.

## Automation

- `CASAENGINE_START_DEMO` (title, or index) starts that demo directly, without the main screen. Use the title: the
  index of a demo is its place in the learning path and is not stable (ADR-0090).
- `CASAENGINE_CAPTURE_SCREENSHOT_PATH` (and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`) captures the main screen, or the
  demo started by `CASAENGINE_START_DEMO`, then quits. A path ending in `.jpg` or `.jpeg` writes a JPEG, any other a PNG. The in-demo reminder "Esc / Select: back to the menu" and the help panel are hidden
  while the back buffer is captured or probed (`CASAENGINE_DEMO_PIXELS_PATH`), and in a demo that reads its own image
  (`Demo.ReadsItsOwnImage`); `CASAENGINE_DEMO_SHOW_HELP` set to any non-empty value keeps both in a capture.
- `CASAENGINE_THEN_DEMO=<title>` switches, once, to that demo after `CASAENGINE_THEN_DEMO_FRAME` updates (default 120) of the demo
  started by `CASAENGINE_START_DEMO`, through the same path as a request from the menu. With a capture path, the capture is of
  the demo switched to, which proves what the first demo leaves behind.
- `CASAENGINE_DEMO_FRAME_STATS=1` measures the cost of the demo started by `CASAENGINE_START_DEMO` (`DemoFrameStats`): vertical
  synchronisation and the fixed step are off, updates 101 to 700 are added up (CPU time of `Update` and of `Draw`, wall time per
  image, pipeline CPU time of the first view), one `[FrameStats]` line with the last image's `RenderStats` counters is logged
  and the game quits. The line ends with the activation counters of the first view (`fxaaDraws`, `ssaoStaticDraws`,
  `ssaoSkinnedDraws`, `ssaoPasses`), and a `[DemoConfig]` line follows it with the settings in effect at the last measured image
  (`mode`, `aa`, `ssao`, and for the PBR demo `clearCoatRow`): a cost line whose counters do not match its configuration
  (at least 1 when the feature is on, 0 when off) does not count. Meant for `Release` builds, built just before the measure.
- `CASAENGINE_DEMO_WORLD_RESUME=<frames>` makes the World resume demo run alone: world A for `<frames>` frames (30 when the
  value is not a number above 1), world B for as many, world A again for as many, then it writes the `[WorldResume]` lines
  (one per moment: the virtual resolution in force, the camera of the view, the UI screens on it, the counter and the
  positions of world A), `result=PASS` or `FAIL`, sets the exit code (0 when every check holds) and closes. Start it with
  `CASAENGINE_START_DEMO="World resume demo"` from the `CasaEngine.Demos` folder. Without the variable the demo waits for
  its two keys. Inside `CASAENGINE_DEMO_CYCLE` the demo plays world A only.
- `CASAENGINE_SCREEN_EFFECT_COVERAGE=<camera>:<effect>` starts the Screen effect coverage demo in that state. Cameras: `front`,
  `turned` (looking along +x), `behind` (behind the plane z = 0, looking away), `far` (2500 units away), `ortho2d` (a 2D camera),
  `split` (two views, the active one on the left), `buffered` (a buffered virtual resolution of 640 x 480). Effects: `none`,
  `fade` (black, alpha 128), `flash` (additive white), `wipe` (opaque black, left half), `mask` (the tint through a horizontal grey ramp
  mask at half advance, left half), `tint` (128, 64, 192, opaque) below the interface, `tintabove` (the same above it), `tintover2d` (the same tint at the explicit order 300, above the 2D layer of `Renderer2DComponent`, ADR-0391), `tint2dbelow` (the same tint at its default order, with the 2D layer moved to the order 50, under it). With `CASAENGINE_DEMO_PIXELS_PATH` the demo reads the back buffer at its 60th
  image and writes a report (share of a 16 x 12 grid of the active view that carries the overlay colour, landmarks: a particle,
  3D lines, a sprite queued in `Renderer2DComponent`, a sprite drawn after the render pipeline, an interface window, the centre
  of the second view, SHA-256 of the pixels) and a PNG, counts the bytes the game thread allocates over 120 more images, then
  closes with exit code 0.
- `CASAENGINE_SKINNED_TINT_STATE=<0 to 5>` starts the Skinned tint and blend demo in that state (six states: no effect, tint 0.5, tint 1,
  additive with a fading tint, alpha at opacity 0.5 over a blue copy, hidden), for a capture. Without it the demo starts in state 0 and the
  Space key (gamepad A) goes to the next one. `CASAENGINE_SKINNED_TINT_BASE=1` starts it with the red tint driving the base colour tint
  (`BaseTintColor`, `BaseTintAmount`) instead of the final colour tint; the B key (gamepad X) switches between the two while the demo
  runs. `CASAENGINE_SKINNED_TINT_LAYERING=1` starts it with the nearest blended layer instead of all layers; the L key (gamepad Y) switches.
- `CASAENGINE_SHOW_DEBUG_OVERLAY` (`1`, `true`, `yes` or `on`) shows the debug overlay on every view.
- `CASAENGINE_CAPTURE_ON_IBL_GENERATION=1`, with a capture path, takes one more capture, with the suffix `-gen`, at the end of the first
  frame in which the generation counter of the IBL cache has increased.
- Colour pipeline harness, applied to the world of any demo once the demo has built it: `CASAENGINE_DEMO_COLOR_PIPELINE`
  (`Legacy` or `LinearHdr`), `CASAENGINE_DEMO_TONEMAPPER` (`AcesApprox` or `Reinhard`), `CASAENGINE_DEMO_EXPOSURE`,
  `CASAENGINE_DEMO_AA` (`Fxaa` or `None`), `CASAENGINE_DEMO_BLOOM` and `_BLOOM_THRESHOLD`, `_BLOOM_INTENSITY`, `_BLOOM_RADIUS`,
  `CASAENGINE_DEMO_SSAO` and `_SSAO_RADIUS`, `_SSAO_INTENSITY`, `_SSAO_BIAS`, `CASAENGINE_DEMO_BRIGHTNESS`, `_CONTRAST` and
  `_COLOR_OFFSET`. Numbers use the invariant culture; an unreadable value is logged and ignored. See [color-pipeline.md](color-pipeline.md).
- `CASAENGINE_DEPTH_OFFSET_DEMO_BIAS_OFF=1` starts the Depth offset demo without the depth bias of its road materials, to capture the flickering road (`B` turns the bias back on).
- `CASAENGINE_UV_SCROLL_DEMO_PAUSED=1` starts the UV scroll demo paused (time scale 0): two captures at different delays
  are identical. Without it the demo runs and its pause key (gamepad X) stops and resumes the game.
- `CASAENGINE_STACKED_FLOORS_DEMO_AUTOWALK=1` walks the pawn of the Stacked floors demo across the deck area;
  `CASAENGINE_STACKED_FLOORS_DEMO_SELECTION=NearestToFoot` and `CASAENGINE_STACKED_FLOORS_DEMO_DECK_OFF=1` start it with the
  nearest floor to the foot or with the collision of the deck off ([triangle-collision-field.md](triangle-collision-field.md#demo)).
- `CASAENGINE_DEMO_CYCLE=<frames>` goes from the main screen to every demo and back, twice, `<frames>` frames per world
  (default 60). It checks every world change and exits with code 0, or 1 when a check failed or an error was logged:
  - the new world is a new instance and the world left holds no entity;
  - every view camera belongs to the new world, and the camera the demo created is in a view, so no default camera was
    created;
  - the menu world has one view, and the UI stack of its active view holds the main screen the game opened, once; a
    demo world holds none;
  - every world that loads was asked for: during the loading frame of each launch the cycle asks for the same demo
    again, as a second click would, and the game drops that request;
  - a world that has not loaded 300 updates after it was asked for ends the run with code 1 instead of hanging.

## Limits

- The world change is synchronous: a heavy demo freezes the frame it loads in. "Loading ..." is the frame before it.
- Some captures depend on time: the pace is variable, so a physics demo captured at a given delay is not identical from one
  build to the next. Compare such demos while their scene is still static.
- A view in `OnDemand` mode (ViewManager v2 Sandbox, view 3) keeps its previous image after a resize until it is
  invalidated.

Decisions: see ADR-0072 (main screen, one world per demo). The view layout area and window-level UI of ADR-0070 stay in
the engine; the demos do not use them.
