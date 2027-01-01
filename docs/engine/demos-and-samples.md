# Demos and sample projects

> **Status:** Implemented
> **Verified against:** `f041715a5`; `SandBoxGame` against `ec1ebf184 + this change`; the scene management demo against `911b1e7cf` + this change (demo); the flipbook demo against `d3107dd65 with the change add-held-flipbook-image`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Catalogue of what `CasaEngine.Demos` (77 demos, in 11 themes) and the 27 folders of `Projects/` show, how to start each, and which guide explains the system it shows.
> **Code:** `CasaEngine.Demos/Program.cs`, `CasaEngine.Demos/DemosGame.cs` (`LoadContentPrivate`, `AddDemo`, `ResolveStartupDemoIndex`), `CasaEngine.Demos/Demo.cs`, `CasaEngine.Demos/DemoCycleAutomation.cs`, `CasaEngine.Demos/DemoFrameStats.cs`, `CasaEngine.Demos/Demos/DemoUI/MainMenuScreen.cs`, `CasaEngine.Launcher/Program.cs`, `Projects/`

## Objective

This page is the entry point for the examples that ship with the engine: the demos of `CasaEngine.Demos`, which are built in code and teach one engine feature each, and the projects of `Projects/`, which are data folders (and, for four of them, a small game DLL) that the Launcher or the editor opens. For each one it says what it shows, how to start it, and which guide of `docs/engine/` explains the system.

The menu itself (controls, one world per demo, adding a demo, the input mapping file) is in [demos-main-menu.md](demos-main-menu.md). What to look at in some demos, with measured pixel values, is in [demos-check-notes.md](demos-check-notes.md). Neither is repeated here.

## Concepts

- **Demo**: a class that derives from `Demo` (`CasaEngine.Demos/Demo.cs`) and is registered by `DemosGame.AddDemo(demo, theme)` in `DemosGame.LoadContentPrivate`. It builds its world in code. Its *sheet* (`Title`, `Description`, `Highlights`, `Controls`, `DocumentationPath`) is what the main screen shows.
- **Theme**: the group a demo has in the main screen tree. There are 11, in the order of `DemosGame.ThemeOrder`: Getting started, Rendering, Animation, Physics, Gameplay, Scene and views, Cutscenes, 2D and tile maps, UI, Audio, Engine validation.
- **Project of `Projects/`**: a folder with a project file (`<Name>.json`; `empty.json` for `EmptyProject`), an `AssetInfos.json` catalogue, worlds, screens and assets. Most have no code; the folders `CasaEngine.GameInstanceSample`, `CasaEngine.PerspectiveCameraSample`, `CasaEngine.RPGDemo` and `CasaEngine.WalkMeshSample` are the C# projects of a game DLL whose post-build step copies the DLL next to the data project of the same name. `SandBoxGame` is a stand-alone executable.
- **Launcher**: `CasaEngine.Launcher`, an executable (`OutputType` `WinExe`) that opens a project file and runs it as a game.

## Features

The table of each theme lists the demos in the order of the main screen. "Guide" is the page of `docs/engine/` that explains the system; it is not always the page the demo's sheet names (see "Limitations", D7 and D8). The classes are in `CasaEngine.Demos/Demos/`.

### Getting started

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Hello world | `HelloWorldDemo` | The smallest scene: one entity with a cube mesh and a material, a directional light, a camera; the cube spins. | [world-and-entities.md](world-and-entities.md) |
| Moving an entity | `MovingAnEntityDemo` | A cube moved with the arrow keys by velocity times elapsed time, no physics. | [input.md](input.md), [world-and-entities.md](world-and-entities.md) |
| Loading a model | `LoadingAModelDemo` | An animated character loaded from `SkinnedMesh/kid_idle.model` through the asset catalogue. | [models.md](models.md) |
| World made in the editor | `EditorWorldDemo` | A world authored in the editor (ground, three boxes, two lights, camera) and loaded from its file; the demo creates nothing in code. | [demos-main-menu.md](demos-main-menu.md#a-world-made-in-the-editor) |

### Rendering

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Static model demo | `StaticModelDemo` | A `StaticModel` built in code from box and sphere primitives, drawn by a `StaticModelComponent`. | [models.md](models.md) |
| Material system demo | `MaterialDemo` | Unlit and lit materials, per-instance colours, alpha-test, normal map, transparency, environment reflection and a light rig. | [materials-workflow.md](materials-workflow.md) |
| Particle system demo | `ParticleSystemDemo` | The CPU particle system: looping fire, spark bursts, smoke puffs. | [particle-system-features.md](particle-system-features.md) |
| Particle modules | `ParticleModulesDemo` | One state per module of a particle emitter: the subtractive blend, the forces, the rotation of meshes, stretched billboards, ribbons, the directional force. | [demos-check-notes.md](demos-check-notes.md#particle-modules-demo) |
| Lens flare demo | `LensFlareDemo` | A sun drawn as additive lens-flare sprites, hidden by an occlusion query. | [lens-flare-component.md](lens-flare-component.md) |
| Environment showcase | `EnvironmentShowcaseDemo` | One cubemap lights the scene while the visible background is chosen separately. | [environment-and-sky.md](environment-and-sky.md), [environment-system-v1.md](environment-system-v1.md) |
| Mesh blend modes | `MeshBlendModesDemo` | A grey plane and two discs, one subtractive and one additive, set by the model asset. | [demos-check-notes.md](demos-check-notes.md#mesh-blend-modes-demo) |
| Static model vertex colours | `StaticModelVertexColorsDemo` | Two copies of an imported glTF with vertex colours over a checker image, lit forward and lit PBR. | [demos-check-notes.md](demos-check-notes.md#static-model-vertex-colours-demo) |
| Skinned tint and blend | `SkinnedTintBlendDemo` | One skinned model changed frame by frame through per-component tint, blend mode and opacity, in six states. | [demos-check-notes.md](demos-check-notes.md#skinned-tint-and-blend-demo) |
| Render group tint | `RenderGroupTintDemo` | A cutscene tints the whole scenery, one render group named on its root entity; the character in front and a lamp taken out of the group keep their colours. | [render-groups.md](render-groups.md) |
| Screen veils | `ScreenVeilsDemo` | One effect with three screen veils: a night held over the scene and three additive flashes, both under the interface, then a red veil that covers the interface too. | [screen-effects.md](screen-effects.md) |
| Translucent meshes among sprites | `TranslucentDrawOrderDemo` | Three translucent plates that go back and forth through an opaque, a cut-out and a blended sprite, in front of a large opaque sprite. | [render-pipeline.md](render-pipeline.md) |
| Lit and unlit characters | `SkinnedUnlitDemo` | The same animated character twice under a light that turns: the right one has a material marked unlit in its glTF file and keeps its colours. | [skinned-mesh-animation.md](skinned-mesh-animation.md#unlit-materials) |
| Lighting layers | `LightingLayersDemo` | Three identical characters on one floor, each on its lighting layer with its own lights and ambient; the sun only reaches the floor, where they cast their shadow. | [light-component.md](light-component.md#lighting-layers) |

### Animation

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Skinned mesh demo | `SkinnedMeshDemo` | Three pairs of skinned characters (linear blend and dual quaternion skinning), changing animation every 2.5 s, with per-pair shadow flags. | [skinned-mesh-animation.md](skinned-mesh-animation.md) |
| Rigid-part character | `RigidCharacterDemo` | A character of seven rigid boxes, each following a bone, with a linear loop and a step animation played once. | [skinned-mesh-animation.md](skinned-mesh-animation.md) |
| Animation blend demo | `AnimationBlendDemo` | The animation runtime page by page: blend trees, 1D and 2D blend spaces, cross-fades, an upper-body layer, additive breathing, root motion. | [animation-blend-demo.md](animation-blend-demo.md) |
| Animation IK demo | `AnimationIkDemo` | A two-bone inverse-kinematics chain reaching a target. | [animation-ik-demo.md](animation-ik-demo.md) |
| Skeletal animation blending | `SkeletalAnimationBlendingDemo` | Idle, walk and run blended on one character from a Controls panel. | [skeletal-animation.md](skeletal-animation.md) |

### Physics

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Collision 3d basic demo | `Collision3dBasicDemo` | Dynamic boxes falling on a static ground, thrown balls, a shape-sweep marker. | [physics-and-collision.md](physics-and-collision.md) |
| Collision 2d basic demo | `Collision2dBasicDemo` | Boxes and discs kept in a plane, a trigger zone with a lamp. | [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md) |
| Top down elevation demo | `TopDownElevationDemo` | A top-down world whose physics space is (x, ground depth, elevation): boxes at different elevations never collide. | [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md) |
| Triangle collision field demo | `TriangleCollisionFieldDemo` | A pawn walking on a field of triangles (floor, ramp, upper platform) with ground regions and interactive solids. | [triangle-collision-field.md](triangle-collision-field.md) |

### Gameplay

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Player input and possession demo | `PlayerInputDemo` | One player, three pawns: the controller possesses one at a time; the player's input can be cut. | [gameplay-possession.md](gameplay-possession.md), [player-input.md](player-input.md) |
| Coroutine demo | `CoroutineDemo` | A cube patrols four corners from one coroutine method; its colour shows the running line. | [coroutines_specifications.md](coroutines_specifications.md) |
| Save game demo | `SaveGameDemo` | Move a cube, save, move, load: the cube returns to the saved place, kept in a file on disk. | [save-games.md](save-games.md) |
| Debug tools demo | `DebugToolsDemo` | Falling boxes, an animated character, particles, a walker on a navigation path, a jumping character, a counting script that draws around its cube, a counting coroutine, an interface, music and a veil, to pause, step, slow down and look around from (`F10`); adds four tools of its own, among them an extra load (`demo.load_ms`) to see a hitch and compare two settings with the `perf.*` tools, and an error on demand (`demo.error`) for `errors.pause`. Its cut-out leaves, two see-through panes, glowing block, bloom, ambient occlusion, fog and anti-aliasing give each `render.*` switch and view something to show. | [debug-tools.md](debug-tools.md) |

### Scene and views

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Scene management demo | `SceneManagementDemo` | A world of several hundred entities with the boxes of its spatial index drawn over them. | [world-and-entities.md](world-and-entities.md) |
| Split-screen demo (2 views) | `SplitScreenDemo` | Two views of one world, each with its camera and its render statistics. | [render-stats-demo-workflow.md](render-stats-demo-workflow.md), [cameras-and-views.md](cameras-and-views.md) |
| Render-to-texture demo | `RenderToTextureDemo` | A second camera renders into a texture shown as a thumbnail (see D18 in the limitations). | [cameras-and-views.md](cameras-and-views.md) |
| World resume demo | `WorldResumeDemo` | A game leaves world A for world B and resumes A as it was, with its resolution and camera back. | [entity-component-lifecycle.md](entity-component-lifecycle.md) |
| Spline demo | `SplineDemo` | A cube follows a closed `.spline` curve at constant speed; an action moves a point in an edit session that can be committed or cancelled. | [splines.md](splines.md) |

### Cutscenes

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Cutscene MoveTo demo | `CutsceneMoveToDemo` | A cutscene asset walks a cube from one marker to another with a `MoveTo` action; restart and stop. | [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) |
| Cutscene NavigateTo demo | `CutsceneNavigateToDemo` | A `NavigateTo` action sends a cube through a navigation grid. | [navigation-engine-features.md](navigation-engine-features.md) |
| Cutscene roles demo | `CutsceneRolesDemo` | One asset targeting the role `$attacker` plays on two cubes at once, on two extra directors. | [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) |
| Cutscene gestures demo | `CutsceneGesturesDemo` | One generic attack (turn, walk, clip, hit event, step back) on two pairs of skinned actors with different reach. | [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) |
| Cutscene manual clock demo | `CutsceneManualClockDemo` | The same attack on one pair, played by a director whose clock the game advances at 15 steps per second; pausable and steppable. | [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) |
| Entity transform track | `EntityTransformTrackDemo` | One cutscene moves, turns and scales two characters of different sizes from the same keyed tracks. | [demos-check-notes.md](demos-check-notes.md#entity-transform-track) |
| Camera shake | `CameraShakeDemo` | An impact, a tremor and a regular swing on top of a camera that follows a character. | [demos-check-notes.md](demos-check-notes.md#camera-shake) |

### 2D and tile maps

> **PSX imitation:** this feature reproduces PlayStation behaviours (scrolling and cellular layers in `Layers2dDemo`; the subtractive veil above the UI in `TileMapDemo`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S33-P4.

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Tile map demo | `TileMapDemo` | A tile map loaded from assets, a walking animated character, a 2D camera, screen fades to black below or above the HUD (keys 1 and 2), and a gradient picture subtracted from the whole screen, HUD included (key 3). | [tilemaps.md](tilemaps.md), [screen-effects.md](screen-effects.md) |
| Tile map 3d demo | `TileMap3dDemo` | The same map placed twice in a 3D scene, as a ground plane and as a wall. | [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) |
| Tile map surface screen demo | `TileMapSurfaceScreenDemo` | A tile map rendered off-screen in pixel-perfect space, shown on the screen of a 3D arcade cabinet. | [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) |
| 2D layers demo | `Layers2dDemo` | Background layers with parallax, drifting clouds and a snow layer made of independent cells. | [scrolling-layers.md](scrolling-layers.md) |
| Parallax layers | `ParallaxLayersDemo` | A sky that scrolls alone, far hills, a fixed additive mist and near bushes around ordinary boxes, with a 2D then a perspective camera; a cutscene stops the sky and shakes the camera. | [parallax-layers.md](parallax-layers.md) |

### UI

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| MGUI UI Overlay Demo (HUD + Modal Screens) | `UIOverlayDemo` | A HUD, a modal pause menu and a modal dialogue over a scene. | [casaengine-mgui-backend.md](casaengine-mgui-backend.md), [ui-screens.md](ui-screens.md) |
| World-space UI demo | `WorldSpaceUIDemo` | A UI rendered off-screen and shown on a quad in the 3D world, still interactive. | [casaengine-mgui-backend.md](casaengine-mgui-backend.md) |
| Placed dialogue boxes demo | `PlacedDialogueDemo` | Three dialogue boxes at their own places while the player walks: a cutscene opens one that counts down and one that talks, then a script opens one with a choice. | [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md#14-the-boxes-of-a-world), [demos-check-notes.md](demos-check-notes.md#placed-dialogue-boxes-demo) |
| World-attached UI demo | `WorldAttachedUIDemo` | Labels of a screen that follow a fixed point, a moving entity and a bone at a constant size, and texts that rise, in two views. | [ui-screens.md](ui-screens.md#elements-attached-to-the-world), [demos-check-notes.md](demos-check-notes.md#world-attached-ui-demo) |

### Audio

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Audio demo | `AudioDemo` (with `AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`) | One-shot, looping and faded sound effects, streamed music with fade and crossfade, from its WAV or its Ogg Vorbis file (F key; the Ogg files were encoded once from the WAV ones with `ffmpeg -i music.wav -map_metadata -1 -c:a libvorbis -q:a 10 music.ogg`, about 6 MB), the Master, Sfx and Music buses, a spatial loop orbiting the listener; the G key starts a garbage-collection stress test. | [audio-system.md](audio-system.md) |

### Engine validation

> **PSX imitation:** this feature reproduces a PlayStation behaviour (the frozen frame of `FrozenFrameDemo`, the image of the previous turn kept and shown as in the original game). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S33-P4.

These scenes check the engine rather than teach a feature. Two of them (`FrozenFrameDemo` and `ScreenFeedbackDemo`) read their own back buffer and override `Demo.ReadsItsOwnImage`, so the app draws no reminder or help panel over them.

| Title | Class | What it shows | Guide |
| --- | --- | --- | --- |
| Static shadow validation demo | `StaticShadowValidationDemo` | Directional shadows on static meshes in three columns (normal, receiving off, casting off), and a ground in front shadowed by a box above the view (not in the measurement configuration). | [shadow-settings.md](shadow-settings.md), [light-component.md](light-component.md) |
| ViewManager v2 Sandbox | `ViewManagerSandbox` | Views added and removed at run time, each redrawn every frame, throttled or on demand, with the debug overlay. | [cameras-and-views.md](cameras-and-views.md), [render-stats-demo-workflow.md](render-stats-demo-workflow.md) |
| Frozen frame demo | `FrozenFrameDemo` | A scripted sequence that freezes the previous image, UI included, and checks the back buffer by itself; nothing to press. | [frozen-frame.md](frozen-frame.md) |
| Screen transition demo | `ScreenTransitionDemo` | Four ways to leave a scene (gathered blocks, falling blocks, shaken lines, closing window), then the next one opens through a rectangle; nothing to press. | [screen-transitions.md](screen-transitions.md) |
| Colour pipeline demo | `ColorPipelineDemo` | A measurement scene of the colour pipeline: grey ramp, lit spheres, emissive plane, panel and text; mode, tone mapper and exposure by keys M, T and +/-. | [color-pipeline.md](color-pipeline.md) |
| PBR material demo | `PbrMaterialDemo` | The `lit-pbr` material: a roughness by metal grid, a coloured metal sphere, emissive and glass spheres, a skinned character, a sun and a studio environment. | [pbr-rendering.md](pbr-rendering.md) |
| Screen feedback demo | `ScreenFeedbackDemo` | A full-screen effect that reads the view image and its own previous output after the UI, checked against an exact prediction; nothing to press. | [screen-feedback-pass.md](screen-feedback-pass.md) |

### Content left from removed PSX demos

> **PSX imitation:** this content was made for demos that showed PlayStation semi-transparency and free quads (`BackdropLayersPsxSemiTransparencyDemo`, `BackgroundTintPsxMode0Demo`, `PsxFreeQuadDemo`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S33-P3.

`CasaEngine.Demos/Content/PsxBackdropLayers/` holds five PNG files (`background.png`, `cellsheet.png`, `mode0.png`, `mode1.png`, `none.png`) copied to the output by `CasaEngine.Demos.csproj`. The demos that read them were removed (commit `07e354d0b`): no demo of the menu shows them today (D11).

### Projects of `Projects/`

Only `RPGDemo` is a game project, with its code project `CasaEngine.RPGDemo`. All the others are minimal samples, each with one main feature. "Start" names the way the folder's README gives, or says that there is none. A README that gives a command gives `dotnet run --project CasaEngine.Launcher -- Projects/<Name>/<Name>.json`, run from the repository root, where `<Name>` is the folder name. See "Configuration" for the Launcher.

#### Game projects and code projects

| Folder | What it shows | Start | README | Guide |
| --- | --- | --- | --- | --- |
| `RPGDemo` | The data of the RPG game: maps, tile sets, entities, screens, shaders, a game mode. First world `TitleScreenWorld.world`, gameplay DLL `CasaEngine.RPGDemo.dll`. The DLL is not versioned; the post-build step of `CasaEngine.RPGDemo` copies it here. | No README. The project file is `RPGDemo.json`; `CasaEngine.Launcher/Properties/launchSettings.json` declares a launch profile whose arguments name it. Not launched while writing this page. | none | [application-and-game-loop.md](application-and-game-loop.md), [gameplay-mode.md](gameplay-mode.md) |
| `CasaEngine.RPGDemo` | The C# library of the RPG game (47 `.cs` files: components, controllers, game modes, scripts, weapons, `Plugin`). | Library, built by `CasaEngine.MonoGame.sln`. | none | [application-and-game-loop.md](application-and-game-loop.md) |
| `SandBoxGame` | A stand-alone MonoGame executable (`OutputType` `WinExe`) used as a sandbox: one box built in code and drawn by the engine (D4). | Its own executable, built by `CasaEngine.MonoGame.sln`. Launched on 2026-12-25. | none | [application-and-game-loop.md](application-and-game-loop.md) |
| `CasaEngine.GameInstanceSample` | The gameplay DLL with `SampleGameInstance` and its screens; its post-build step copies the DLL to `GameInstanceSample`. | Library, built by `CasaEngine.MonoGame.sln`. | none | [game-instance.md](game-instance.md) |
| `CasaEngine.PerspectiveCameraSample` | The gameplay DLL with the scripts `PictureOffsetKeys` and `PictureFollowTour`; its post-build step copies the DLL to `PerspectiveCameraSample` and `OrientedSpriteSample`. | Library, built by `CasaEngine.MonoGame.sln`. | none | [perspective-camera-component.md](perspective-camera-component.md) |
| `CasaEngine.WalkMeshSample` | The gameplay DLL with `WalkMeshSampleScript`; its post-build step copies the DLL to `WalkMeshSample`. | Library, built by `CasaEngine.MonoGame.sln`. | none | [scripting-and-coroutines.md](scripting-and-coroutines.md) |

#### Starter and editor samples

| Folder | What it shows | Start | README | Guide |
| --- | --- | --- | --- | --- |
| `EmptyProject` | An empty project: `empty.json` and `DefaultWorld.world`. | Not stated. | none | [world-and-entities.md](world-and-entities.md) |
| `SampleProject` | A menu that opens, wires its buttons and changes world from data alone (ADR-0078). | Launcher. | yes | [data-driven-screens.md](data-driven-screens.md) |
| `GameInstanceSample` | Two worlds under one game instance: a menu, options, a sky set on the views, a controller made by code, and a count that survives the world changes (ADR-0399). | Launcher, after building the solution for the DLL; `--world BlueWorld` starts in the second world. Also in the editor, in both play modes. | yes | [game-instance.md](game-instance.md) |
| `PluginSample` | Two boxes turned by the component of a plugin, `Spinner`, whose editor module adds the details of the component, a panel and a command (ADR-0406, ADR-0407). | Launcher or editor, after building `CasaEngine.Editor.MonoGame.sln` for both modules. | yes | [project-plugins.md](project-plugins.md) |
| `SkinnedAnimationSample` | A rigged soldier with four clips, a `.skeletonAnim` document, and a cutscene with roles previewed in a demo world; meant for the editor. | Editor, `--open-asset` (see README). | yes | [skeletal-animation.md](skeletal-animation.md) |
| `SourceEffectSample` | An effect kept as text source in the catalogue (`Effects/Ripple.fx`, asset type `fx`), compiled by the tooling into a cache file. | Editor. | yes | [project-effect-cache.md](project-effect-cache.md) |
| `SplineEditingSample` | A closed `.spline` of eight points with a `width` channel, a `tunnel` range and two markers, placed by two entities of `SplineWorld.world`; the second one is moved, turned and scaled. A spline draws nothing in the game: the sample is meant for the editor. | Editor. | yes | [splines.md](splines.md), [viewport-component-handles.md](../editor/viewport-component-handles.md) |

#### Video samples

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the MDEC video decoder: the clips are synthetic MDEC streams, `mdecvideo` assets). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S33-P2.

| Folder | What it shows | Start | README | Guide |
| --- | --- | --- | --- | --- |
| `VideoSample` | A clip with a sound track in a screen, played by a `PlayVideo` cutscene action, looping (ADR-0128). | Launcher. | yes | [video-guide.md](video-guide.md) |
| `VideoAudioSample` | `VideoSample` with a 4 s sound track of its own clip (ADR-0162). | Launcher. | yes | [video-guide.md](video-guide.md) |
| `VideoSpriteSample` | A clip as a world sprite with another sprite fading in over it; exit on any key (ADR-0130). | Launcher. | yes | [video-guide.md](video-guide.md) |
| `VideoSpriteExitSample` | A world video that plays to its end after the cutscene that started it was left (ADR-0132). | Launcher. | yes | [video-guide.md](video-guide.md) |
| `VideoCameraTrackSample` | A clip as the background of the 3D view while a camera track poses the camera on the clock of the clip (ADR-0265, ADR-0266). | Launcher. | yes | [video-guide.md](video-guide.md) |

#### Resolution, camera and walk-mesh samples

> **PSX imitation:** this feature reproduces PlayStation behaviours (the virtual resolution at an integer factor with black bands in `BufferedResolutionSample` and `PixelUiSample`; the fixed 30 Hz character step in `WalkMeshSample`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S33-P4.

| Folder | What it shows | Start | README | Guide |
| --- | --- | --- | --- | --- |
| `BufferedResolutionSample` | Five worlds, each declaring its own virtual resolution and fit mode in a window that never changes size (ADR-0087, ADR-0300). | Launcher. | yes | [cameras-and-views.md](cameras-and-views.md) |
| `PixelUiSample` | Screens written in design pixels, a bitmap font, navigation from a buttons mapping, a fade, a cursor (ADR-0079, ADR-0080). | Launcher. | yes | [data-driven-screens.md](data-driven-screens.md) |
| `PerspectiveCameraSample` | A `PerspectiveCameraComponent` with `PictureOffset` and `PictureScale`, driven by the `PictureOffsetKeys` script (ADR-0147, ADR-0169). A second project file, `PictureFollowSample.json`, opens a world whose picture follows an entity (ADR-0609). | Launcher, after building the solution for the DLL. | yes | [perspective-camera-component.md](perspective-camera-component.md) |
| `OrientedSpriteSample` | A sprite drawn under the full transform of its component, including as a child of a camera (ADR-0151). | Launcher, after building the solution for the DLL of `CasaEngine.PerspectiveCameraSample`. | yes | [oriented-sprites.md](oriented-sprites.md) |
| `WalkMeshSample` | A two-level walk mesh, a keyboard-driven character, a patrol and a follower driven by a script (ADR-0267 to ADR-0271, ADR-0282). | Launcher, after building the solution for the DLL. | yes | [walk-mesh.md](walk-mesh.md) |

#### Sprite, cutscene and screen samples

| Folder | What it shows | Start | README | Guide |
| --- | --- | --- | --- | --- |
| `SpriteDrawOrderSample` | Three overlapping sprites stacked by their `draw_order` field (ADR-0131). | Launcher. | yes | [static-sprite-component.md](static-sprite-component.md) |
| `SpriteCutsceneSample` | Sprites driven by a cutscene from data alone: `ShowSprite`, `Repeat`, `ExitOnInput` (ADR-0129). | Launcher. | yes | [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) |
| `TimedScreenSample` | Two worlds that chain timed screens (fade, wait, fade, change world) from cutscenes counted in frames (ADR-0088). | Launcher. | yes | [data-driven-screens.md](data-driven-screens.md) |
| `CutsceneAudioLifetimeSample` | The `lifetime` option of the `PlaySound` and `PlayMusic` cutscene actions across a world change (ADR-0161). | Launcher. | yes | [audio-system.md](audio-system.md) |

## Prerequisites

- Build `CasaEngine.MonoGame.sln`: it contains `CasaEngine.Demos`, `CasaEngine.Launcher`, `SandBoxGame` and the four game-DLL projects. `CasaEngine.Editor.MonoGame.sln` contains none of them.
- A sample that has a gameplay DLL (`RPGDemo`, `GameInstanceSample`, `PerspectiveCameraSample`, `OrientedSpriteSample`, `WalkMeshSample`) needs the solution built first: the DLLs are not versioned and come from the post-build step of their code project.
- `PluginSample` needs a build too: the binaries of its plugin are not versioned. `CasaEngine.MonoGame.sln` builds the game module, `CasaEngine.Editor.MonoGame.sln` both.
- The demos need nothing else: their content is copied next to the executable (`CasaEngine.Demos.csproj`).

## Configuration

### Starting the demos

```bash
cd CasaEngine.Demos/bin/Debug/net9.0-windows
./CasaEngine.Demos.exe
```

The current folder must be the output folder (or the project folder): `DemosGame` reads `Content/DemosGame.json` from `Environment.CurrentDirectory`, and writes `log.txt` there (D2). The main screen opens; see [demos-main-menu.md](demos-main-menu.md).

### Starting a project with the Launcher

```bash
dotnet run --project CasaEngine.Launcher -- Projects/VideoSample/VideoSample.json
```

This form is the one the READMEs give. `CasaEngine.Launcher/Program.cs` opens `Game/project.json` beside the executable when it exists and otherwise takes the project file as its first argument, sets the project path to the folder of that file and runs the game; it writes its log to `%LOCALAPPDATA%\<ProjectName>\Logs\log.txt` ([application-and-game-loop.md](application-and-game-loop.md)). The other arguments go to the game ([launch-arguments.md](launch-arguments.md)). There is no capture option.

### Environment variables of the demos

Read by the host (`DemosGame`, `DemoCycleAutomation`, `DemoFrameStats`), for any demo:

| Variable | Effect |
| --- | --- |
| `CASAENGINE_START_DEMO` | Starts that demo without the main screen. A number is an index (clamped to the range); a text is matched against titles, exactly ignoring case first, then as a part of a title; no match logs a warning and starts demo 0. Use the title: indices change when a demo is added. |
| `CASAENGINE_CAPTURE_SCREENSHOT_PATH` | Captures the main screen, or the demo started above, to that file, then quits. |
| `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS` | Delay before the capture; 1500 ms when absent or not a non-negative integer. Read only with a capture path. |
| `CASAENGINE_CAPTURE_ON_IBL_GENERATION` | `1`: one more capture, with suffix `-gen`, at the end of the first frame in which the generation counter of the IBL cache has increased. |
| `CASAENGINE_DEMO_CYCLE` | `<frames>`: goes from the main screen to every demo and back, twice, `<frames>` frames per world (60 when the value is not an integer above 1); exits with 0 when every check passed, 1 otherwise. |
| `CASAENGINE_THEN_DEMO`, `CASAENGINE_THEN_DEMO_FRAME` | Switches once to the demo of that title after that many updates (default 120). |
| `CASAENGINE_DEMO_FRAME_STATS` | `1`: measures the cost of updates 101 to 700, logs one `[FrameStats]` line and quits. |
| `CASAENGINE_DEMO_PIXELS_PATH` | A report file written by `FrozenFrameDemo`, `ScreenFeedbackDemo` and `SplitScreenDemo`; while it is set, the reminder and help panel are not drawn. |
| `CASAENGINE_DEMO_SHOW_HELP` | Any non-empty value keeps the reminder and the help panel in a capture. |
| `CASAENGINE_SHOW_DEBUG_OVERLAY` | `1`, `true`, `yes` or `on`: shows the debug overlay on every view. |
| `CASAENGINE_DEMO_COLOR_PIPELINE`, `_TONEMAPPER`, `_EXPOSURE` | Puts any demo in `Legacy` or `LinearHdr`, with the `AcesApprox` or `Reinhard` operator and an exposure (invariant culture). |
| `CASAENGINE_DEMO_AA` | `Fxaa` or `None`. |
| `CASAENGINE_DEMO_BLOOM` (`1`, `0`, `true`, `false`), `_BLOOM_THRESHOLD`, `_BLOOM_INTENSITY`, `_BLOOM_RADIUS` | The bloom of the colour pipeline. |
| `CASAENGINE_DEMO_SSAO` (same values), `_SSAO_RADIUS`, `_SSAO_INTENSITY`, `_SSAO_BIAS` | The screen-space ambient occlusion. |
| `CASAENGINE_DEMO_BRIGHTNESS`, `_CONTRAST`, `_COLOR_OFFSET` (`r,g,b`) | Colour settings of the display image; effective in `LinearHdr` only. |

An unreadable value of the colour-pipeline group is logged as a warning and ignored (`DemosGame.ApplyColorPipelineHarness` and its helpers). The cycle, the frame statistics, the screenshot and the World resume variables are explained in [demos-main-menu.md](demos-main-menu.md#automation); the colour group in [color-pipeline.md](color-pipeline.md).

Read by one demo only (the exact effect is in the class summary of the demo; the guide column of the table above gives the page that explains the demo):

| Demo | Variables |
| --- | --- |
| Placed dialogue boxes demo | `CASAENGINE_PLACED_DIALOGUE_SKIP`: skips the cutscene after that many seconds ([demos-check-notes.md](demos-check-notes.md#placed-dialogue-boxes-demo)) |
| Animation blend demo | `CASAENGINE_ANIMATION_BLEND_MODE`, `CASAENGINE_ANIMATION_BLEND_SPACE_2D_X`, `CASAENGINE_ANIMATION_BLEND_SPACE_2D_Y` ([animation-blend-demo.md](animation-blend-demo.md)) |
| Audio demo | `CASAENGINE_AUDIO_STRESS_SECONDS` (starts the stress test without a key, logs, then exits after that many seconds) |
| Colour pipeline demo | `CASAENGINE_COLOR_DEMO_LIGHT_INTENSITY`, `_BUFFERED`, `_PBR`, `_GLASS`, `_IBL`, `_IBL_FORCE_BASE_LEVEL`, `_IBL_CHANGE_ENVIRONMENT`, `_PROBES`, `_PROBE_CASE`, `_SSAO` |
| Cutscene MoveTo demo | `CASAENGINE_CUTSCENE_RESTART_AT_MS` (restarts the cutscene after that delay) |
| Render group tint, Screen veils, Entity transform track, Camera shake, Translucent meshes among sprites | `CASAENGINE_RENDER_GROUP_TINT_DEMO_TIME`, `CASAENGINE_SCREEN_VEILS_DEMO_TIME`, `CASAENGINE_ENTITY_TRANSFORM_TRACK_DEMO_TIME`, `CASAENGINE_CAMERA_SHAKE_DEMO_TIME`, `CASAENGINE_TRANSLUCENT_ORDER_DEMO_TIME` (seconds: freezes the demo at that time, for a capture; [demos-check-notes.md](demos-check-notes.md)) |
| Parallax layers | `CASAENGINE_PARALLAX_LAYERS_DEMO_CAMERA` (`2D` or `Perspective`: keeps one camera; [demos-check-notes.md](demos-check-notes.md#parallax-layers)) |
| PBR material demo | `CASAENGINE_PBR_DEMO_VALIDATION`, `_IBL`, `_BLOOM`, `_GLASS`, `_SKINNED`, `_CLEARCOAT`, `_AMBIENT` ([demos-check-notes.md](demos-check-notes.md#pbr-material-demo)) |
| Screen feedback demo | `CASAENGINE_DEMO_VIEW`, `CASAENGINE_DEMO_SCOPE`, `CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH` ([screen-feedback-pass.md](screen-feedback-pass.md)) |
| Skinned mesh demo | `CASAENGINE_SKINNED_DEMO_FREEZE`, `_PBR`, `_SHADOWS` ([demos-check-notes.md](demos-check-notes.md#skinned-mesh-demo)) |
| Skinned tint and blend | `CASAENGINE_SKINNED_TINT_STATE` (0 to 5), `_BASE`, `_LAYERING` ([demos-check-notes.md](demos-check-notes.md#skinned-tint-and-blend-demo)) |
| Split-screen demo | `CASAENGINE_SPLIT_DEMO_PBR` |
| Static shadow validation demo | `CASAENGINE_SHADOW_DEMO_VALIDATION` and the `CASAENGINE_SHADOW_DEMO_*` variables of [shadow-settings.md](shadow-settings.md) |
| Tile map demo | `CASAENGINE_TILEMAP_FADE_SMOKE_LAYER` (`BelowUI` or `AboveUI` starts a fade at once), `CASAENGINE_TILEMAP_GRADIENT_OVERLAY` (`1` shows the gradient picture at once) |
| World resume demo | `CASAENGINE_DEMO_WORLD_RESUME` (`<frames>`, 30 when the value is not a number; needs `CASAENGINE_START_DEMO="World resume demo"`): plays the two worlds by itself, writes `result=PASS` or `FAIL`, sets the exit code and closes |
| Spline demo | `CASAENGINE_SPLINE_DEMO_SAMPLE` (`hold` keeps the point moving; `commit` and `cancel` end the gesture that way after one second) |
| Triangle collision field demo | `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK` (`1` walks the pawn by itself; [triangle-collision-field.md](triangle-collision-field.md)) |

## Required components

Not applicable: this page is a catalogue and defines no component. Each guide of the table names the components of its system.

## Visible lifecycle

- A demo: main screen, Launch, a fresh world, then Esc or Select back to the main screen. The details are in [demos-main-menu.md](demos-main-menu.md#worlds).
- A project of `Projects/` run by the Launcher: the project's `FirstWorldLoaded` world loads and the game runs until the window is closed. Most samples loop by design (a cutscene changes back to the first world; see the README of each); the Launcher has no end of its own.

## C# usage

Not applicable: the page describes no API. To add a demo (`AddDemo`, `Demo` members, `DemoInput`), see [demos-main-menu.md](demos-main-menu.md#adding-a-demo). To read a sample's script, open the code project named in the tables above.

## Verified examples

Run on 2026-12-23 at `f041715a5` (no code change since `8ae432136`), on a copy of the built `CasaEngine.Demos` output in a temporary folder outside the repository, with that folder as the current folder:

- The main screen, with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and a delay of 3000 ms: exit code 0, no error in `log.txt`.

  ![The main screen of CasaEngine.Demos: the tree of themes with Getting started open and Hello world selected, its sheet on the right, and the Launch and Quit buttons](../images/engine/demos-and-samples-main-menu.png)

  The capture is 1024 x 768. The title reads "CasaEngine demos (46)"; the sheet shows the description, "What to look at" and `Documentation: docs/engine/demos-main-menu.md`.
- Three demos of three themes, started with `CASAENGINE_START_DEMO` and a capture at 2500 ms: `Coroutine demo` (Gameplay), `Cutscene MoveTo demo` (Cutscenes) and `Static model demo` (Rendering). Each exited with code 0 and `log.txt` holds no error. Only the exit code and the log were checked; the three images were not looked at.
- `CASAENGINE_DEMO_CYCLE=20`: exit code 0, `[DemoCycle] result=PASS steps=185 failedChecks=0 errors=0 defaultCameraWarnings=0`, with 92 demo visits (46 demos, twice).
- `VideoSample` started by `CasaEngine.Launcher.exe` from a copy in a temporary folder: the process ran for 12 seconds, was ended by its process id, and `log.txt` holds no error (the log was then in the folder of the launch; the launcher now writes it in the user's folder, ADR-0601). The picture was not looked at.
- Tests: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter` on `DemoMainMenuTests`, `DemoInputConfigurationTests`, `DemoHelpOverlayTests` and `MainMenuScreenTests`: 37 passed, 0 failed.
- `Debug tools demo`, run on 2026-12-25 with a temporary capture harness, not committed: running, paused (two captures 180 frames apart are identical) and paused from the free camera. The in-game menu was not opened and nothing was listened to.
- `Debug tools demo`, run on 2026-12-26 with a temporary capture harness, not committed, after the walker, the jumper and the shapes of the script were added: the three captures of [debug-tools.md](debug-tools.md) were looked at, and `DebugToolsDemoTests` passed (3 tests). Nothing was listened to.

## Editor integration

- The editor opens a project file with `--project <file>`; `--open-asset` names an asset to open (`CasaEngine.Editor/EditorAutomationOptions.cs`). `SkinnedAnimationSample` and `SourceEffectSample` are written for the editor; their READMEs give the commands.
- `Content/DemosGame.json` in `CasaEngine.Demos` is a regular editor project: opening it lets you change the world of "World made in the editor" ([demos-main-menu.md](demos-main-menu.md#a-world-made-in-the-editor)).
- Opening a project in the editor writes files in the project folder: the measure of [../images/README.md](../images/README.md) found `.casaeditor/viewport.editor.json` written in the opened copy. Work on a copy outside the repository.
- Guides of the editor: [../editor/editor-shell.md](../editor/editor-shell.md), [../editor/play-in-editor.md](../editor/play-in-editor.md), [../editor/skeletal-animation-editor.md](../editor/skeletal-animation-editor.md).

## Constraints

- `CasaEngine.Demos.exe` must start in a folder that holds `Content/DemosGame.json`: its output folder or the project folder (D2).
- The Launcher needs the project file as its first argument (D1).
- A demo is started by its title, not by its index (ADR-0090): the index is the registration order, and six demos are registered last but shown in earlier themes.
- A sample README is the source of its controls and of its launch command; the demos' controls are on their sheet and in the help panel (F1).

## Limitations

The defects below come from [the review of this system](../audits/retrodoc-review-demos-and-samples.md).

- **D1.** The Launcher reads `args[0]` with no check: without an argument it throws `IndexOutOfRangeException` (seen: exit code 127, `Program.cs:line 18`) and does not check that the file exists. A commented line of `Program.cs` keeps a local development path.
- **D2.** `DemosGame` takes its project file and `log.txt` from the current folder, while the screens of the demos (`DemoScreenXaml`) take theirs from the folder of the executable, and `SaveGameDemo` writes its saves next to the executable. Started from another folder, the demos stop with a `DirectoryNotFoundException` on `Content\DemosGame.json` (seen when the executable was started from a sibling folder), and `log.txt` is created in that folder. [demos-check-notes.md](demos-check-notes.md) said the log was next to the executable; it is in the current folder.
- **D4.** `SandBoxGame` loads `Content\checkboard.png` from the current folder and has no README; its box shows no checkerboard when it is run (seen 2026-12-25, cause not looked for).
- **D5.** In the Tile map demo, holding the previous or next animation key changes the animation at every update: the speed depends on the frame rate (`PlayerComponent` reads `DemoInput.IsDown`, not `WasPressed`).
- **D6.** `TileMapDemo.LoadSprites` loads a copy of every sprite of the catalogue and drops it.
- **D7.** The sheet of five demos names a page of another subject as its documentation: Loading a model (`asset-handles-and-bitmap-fonts.md`), Skeletal animation blending (`animation-blend-demo.md`, which says it describes the Animation blend demo only), World made in the editor (`docs/editor/play-in-editor.md`), Skinned mesh demo (`light-component.md`) and Tile map demo (`screen-effects.md`, a choice commented in `DemosGame.cs`). The Guide column of this page gives the page of the subject. `DocumentationPath` is not corrected by this chantier.
- **D8.** Five demos have no documentation page, so their sheet shows no Documentation line: Static model demo, Scene management demo, Colour pipeline demo, Screen feedback demo and ViewManager v2 Sandbox. The Guide column names the nearest page.
- **D9.** The description of the Skinned tint and blend demo names three states; it has six (`StateLabels`): the alpha state with a blue copy behind is only in its `Highlights`. Related description defects of other systems: D18 of [the cameras review](../audits/retrodoc-review-cameras-and-views.md) (the Render-to-texture demo shows a thumbnail, not a quad), D24 and D25 of [the materials review](../audits/retrodoc-review-materials-and-shaders.md) (Material system demo texts), D26 of [the skeletal animation review](../audits/retrodoc-review-skeletal-animation.md) (the event of the Animation blend demo never fires), D4 of [the save games review](../audits/retrodoc-review-save-games-guide.md) (the lamp of the Save game demo).
- **D11.** The demos that used `CasaEngine.Demos/Content/PsxBackdropLayers/` were removed and the files and their copy rule stayed.
- **D12.** If the map `Maps\map_1_1.tileMap` is missing from the catalogue, the Tile map, Tile map 3d and Tile map surface screen demos throw a `NullReferenceException` with no message that names the file (the host's `DemoInput.Load` names its file).
- X2. The Cutscene gestures demo and the Cutscene manual clock demo each build their own attack asset, with two differences: the turn lasts 0.3 s in the first and 0.2 s in the second, and the first plays its sound on the head bone of the target while the second plays it on the target without a bone.
- Not verified: the README claims of the samples were not checked by running them, except `VideoSample` (started, picture not looked at); `RPGDemo` was not started; the buttons of the gamepad were not checked.
- `TextureFlipbookBoneAttachmentDemo` ("Texture flipbook and bone attachments") also plays a cutscene that holds the named image "closed" on the left character with `SetTextureFlipbook`, then releases it, while the right one keeps blinking.
- The tables above lack 17 demos registered after they were written: `FogDemo`, `DepthWarpDemo`, `UvScrollDemo`, `DepthOffsetDemo`, `StackedFloorsDemo`, `EntityShiftDemo`, `RenderInterpolationDemo`, `CutsceneEntityPresenceDemo`, `CutsceneCameraFollowDemo`, `CutsceneDrivenCameraDemo`, `CutsceneCameraShotDemo`, `EffectAssetDemo`, `BackgroundLayerDemo`, `ScreenEffectCoverageDemo`, `CameraOccluderDemo`, `TextureFlipbookBoneAttachmentDemo` and `WorldDialogueDemo`. The dated measurements with 46 demos were not taken again.

## Performance

Not applicable: no cost is documented on this page. The measure of the frame cost of a demo (`CASAENGINE_DEMO_FRAME_STATS`) is in [demos-main-menu.md](demos-main-menu.md#automation).

## Common errors

- Starting `CasaEngine.Demos.exe` from another folder: `DirectoryNotFoundException` on `Content\DemosGame.json` (D2).
- Starting the Launcher with no argument: `IndexOutOfRangeException` (D1).
- A `CASAENGINE_START_DEMO` that matches no title: the host logs "Startup demo ... was not found" and falls back to the first demo; it does not stop.
- Starting a sample that has a gameplay DLL before building the solution: the DLL is missing (it is not versioned).

## Links

- [demos-main-menu.md](demos-main-menu.md): the main screen, the input mapping file, adding a demo, the automation variables.
- [demos-check-notes.md](demos-check-notes.md): what to look at, keys and measured values for the demos judged by eye.
- [overview.md](overview.md): the entry point to the engine guides.
- [core-concepts.md](core-concepts.md): the words of the engine.
- [application-and-game-loop.md](application-and-game-loop.md): the Launcher and the game loop.
- [the review of this system](../audits/retrodoc-review-demos-and-samples.md).
