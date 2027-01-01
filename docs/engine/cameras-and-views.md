# Cameras and views

> **Status:** Implemented
> **Verified against:** `766750000`; the four view limit of the automatic layout against `e1068fa70` + this change; the requested size of a scaled render target against `5a30348af` + this change; the camera loading messages against `93c5daebf` + this change; the removal of the back buffer presenter against `d71e1d9a5` + this change; the refresh of the debug overlay text against `9bea60fa0` + this change; the pose written after the physics step against `b2e46af06` + this change; the removal of the `view_distance` key against `a49813c42` + this change (tests); the viewport size written by a save against `cc11d9b38` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Entry point of the camera and view system: the camera components, the camera behaviours and tracks, the `RenderView` and its `ViewManager`, split screen, render to a texture, the virtual resolution, the presenters and the debug overlay; it links the detailed pages instead of repeating them.
> **Code:** `CasaEngine/Framework/Scene/Cameras/`, `CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs`, `Camera2dComponent.cs`, `PerspectiveCameraComponent.cs`, `OrbitCameraComponent.cs`, `Follow2dCameraComponent.cs`, `PictureFollowCameraComponent.cs`, `CameraTrackComponent.cs`, `CasaEngine/Framework/Rendering/RenderView.cs`, `ViewManager.cs`, `ViewDefinition.cs`, `SplitScreenLayout.cs`, `RenderTargetSurface.cs`, `RenderTargetPool.cs`, `VirtualResolutionLayout.cs`, `VirtualResolutionPresenter.cs`, `DebugOverlay.cs`, `PixelPerfectDiagnostics.cs`, `CasaEngine/Framework/Application/DefaultRuntimeViewBootstrapper.cs`, `VirtualResolutionRuntime.cs`

## Objective

A world is drawn through a view. A view is a `RenderView`: one world, one camera, one output surface. The camera is a component of an entity of the world; the surface is the back buffer (or a rectangle of it) or a texture. A runtime game normally has one view that covers the window and is built for you; a game that wants split screen, a minimap or a render to a texture builds more views and registers them in the `ViewManager`.

This page is the entry point. The detailed pages are [perspective-camera-component.md](perspective-camera-component.md) (the 3D camera, its projection and its data), [camera-behaviour-components.md](camera-behaviour-components.md) (orbit, 2D follow, camera track and the `.cameratrack` asset) and [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) (the 2D camera, pixel-perfect checks, virtual resolutions). How the pieces work inside is in [the architecture document](../architecture/cameras-and-views.md). What draws the scene inside a view is another system (the 3D render pipeline) and is not described here. There is no OpenSpec spec for this system.

## Concepts

- **Camera.** A `CameraComponent` (`CasaEngine/Framework/Scene/Entities/Components/CameraComponent.cs`) is an abstract scene component that gives a view matrix, a projection matrix and a `Viewport`. Two concrete cameras exist: `PerspectiveCameraComponent` (3D) and `Camera2dComponent` (orthographic, world units are pixels). Both are posed by the transform of their component.
- **Camera behaviour.** A component of the same entity that writes the transform of the camera: `OrbitCameraComponent`, `Follow2dCameraComponent`, `CameraTrackComponent`. `ScriptArcBallCamera` (`CasaEngine/Framework/Scripting/ScriptArcBallCamera.cs`) is a script that drives an orbit from the mouse and keyboard. They are not cameras: they find the camera of their entity. `PictureFollowCameraComponent` finds it too, but shifts its picture instead of moving it.
- **View.** `RenderView` (`CasaEngine/Framework/Rendering/RenderView.cs`) carries the world, the camera, the surface, the clear colour, how often it redraws (`UpdateMode`), a resolution scale, an optional pipeline, presenter and host, its own UI runtime and its own render statistics.
- **Surface.** `IRenderSurface`: `BackBufferSurface` draws in a rectangle of the back buffer, `RenderTargetSurface` draws in a texture (`Texture`).
- **View manager.** `ViewManager` (`GameManager.ViewManager`) owns the list of views, gives each a `ViewId`, keeps the active view, lays out back-buffer views, and maps a screen point to a view and to a world ray.
- **Presenter.** An `IViewPresenter` runs after a view is rendered. `VirtualResolutionPresenter` shows a view that was drawn in a small target; `TexturePresenter` only exposes the texture.
- **Host.** An `IViewHost` is the UI container of a view (an editor panel). The editor implements it; a game normally has none.
- **Virtual resolution.** A fixed logical picture size (for example 320 x 180) that the engine fits in the window. Declared in the project file, or per world.

## Features

### Cameras

- `PerspectiveCameraComponent`: vertical field of view (default 45 degrees, clamped 0.1 to pi - 0.1), picture offset and picture scale. See [perspective-camera-component.md](perspective-camera-component.md).
- `Camera2dComponent`: `Zoom` and `PixelSnap`, orthographic. See [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md).
- Both: `NearPlane` and `FarPlane` (the depth range of the viewport), `SetPositionAndTarget(position, target)`, `OnScreenResized(width, height)`.
- A camera that stops being active (`OnDisable`) tells its world. The game manager then moves the views of the game (`GameManager.GameViews`) that looked through it to the first active camera of the world (ADR-0260, [decision](../decisions/0260-a-view-keeps-an-active-camera.md)). It does this once, after the whole update, and logs one warning when the world has no active camera (the view keeps its camera).
- Shakes of a perspective camera: an additive offset of its view, see [Camera shakes](#camera-shakes-adr-0417).
- Behaviours: orbit, 2D follow, picture follow (a scene on a large painted backdrop), camera track. See [camera-behaviour-components.md](camera-behaviour-components.md). The viewport navigation of the editor (`ViewportCameraNavigation`) is shared with `ScriptArcBallCamera` (ADR-0089).
- A camera that follows an entity driven by a dynamic body (2D follow, a camera track with a follow, a camera shot) shows it at the same instant: it is applied again after the physics step, once per frame for dead zones and damping ([ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md)).

### Camera shakes (ADR-0417)

A camera shake offsets the **view** of a camera and never its transform ([ADR-0417](../decisions/0417-camera-shakes-offset-the-view.md)): a track, a shot, a behaviour or the game poses the camera as if nothing shook, and when the shake ends the view is exactly that of the camera again. A cutscene starts one with the action [`CameraShake`](cutscene_commandes_sequentielles_async_coroutine.md#camerashake-adr-0417), the game with `World.RuntimeSystems.CameraShakes`:

```csharp
CameraShakeHandle shake = world.RuntimeSystems.CameraShakes.Start(camera, new CameraShakeSettings
{
    Seconds = 0.8f,
    PositionAmplitude = new Vector3(0f, 0.3f, 0f),
    RotationAmplitudeDegrees = new Vector3(0f, 0f, 1.5f),
    Frequency = 12f,
    HalfLifeSeconds = 0.2f,
    FadeOutSeconds = 0.1f,
});
world.RuntimeSystems.CameraShakes.Stop(shake); // before its end; a stale handle does nothing
```

- **Law.** On each axis, amplitude x waveform(`Frequency` x t) x envelope(t). The amplitudes are metres along the right, up and back axes of the camera, and degrees of pitch, yaw and roll. `Waveform` is `Noise` (the default: continuous, different on each axis, the same for the same `Seed`) or `Sine` (a regular oscillation, the same on every axis). The envelope goes up over `FadeInSeconds`, is halved every `HalfLifeSeconds` when it is given, and goes down over `FadeOutSeconds`. The offset starts at 0, never exceeds the amplitude on an axis and is exactly 0 from `Seconds` on.
- **Time.** A shake of the game follows the time of its world: a stopped time holds it. A shake of a cutscene follows the clock of its play.
- **Several shakes add up.** A shake also ends when its camera leaves the world and when the world is cleared.
- **What follows the picture.** `ViewMatrix`, the `RenderFrame` (`View` and `CameraPosition`, so the fog, the reflections and the sorting), the picking (`ViewManager.ViewToWorldRay`) and the interface attached to the world. `Position` stays the position of the camera. The scenery that gives way to the camera ([camera-occluders.md](camera-occluders.md)) reads the view without the shake, so it does not flicker.
- **Limits.** Perspective cameras only; no source in the world with a distance falloff, no shake of the field of view, no global accessibility setting. The capture of a view freezes the shaken picture of its instant; a capture of entities from the camera of the view shakes too, one from a declared camera does not. The [screen texel grid](../decisions/0301-a-sprite-may-pick-its-texel-from-its-position-on-the-screen.md) falls back to the single-precision view during a shake.

### Views and the view manager

- Create a view with `new RenderView(world, camera, surface)` and `ViewManager.Add(view)`, or with `ViewManager.CreateView(ViewDefinition)`, which returns the `ViewId`. `TryGetView(id, out view)` finds it again.
- `GameManager.GameViews` lists the views that show the game, in the order they were added: every view when the game owns its window, and never a view of the editor under a host. `GameManager.CreateGameView(ViewDefinition)` creates one more; the engine removes it at the next world, loaded or resumed. A game sets the look of its views each time a world is ready ([game-instance.md](game-instance.md)).
- `Remove(view)` and `Clear()` unregister views. The first view added is the active view; `SetActive(view)` changes it. `InputCaptureView` (`CaptureInput`, `ReleaseInput`) sends all input to one view during a drag.
- `ScreenToView(Point)` returns the topmost view under a screen point (the last added is tried first) and the point in view-local pixels. `ViewToWorldRay(view, localPoint)` returns a world ray through that point.
- Events: `ViewAdded`, `ViewRemoved`, `ViewResized` (raised by a host), `ViewInvalidated`.
- The engine can draw a view from another viewpoint than its camera, for the free camera of the debug tools (`camera.free`, [debug-tools.md](debug-tools.md); `RenderView.ViewpointOverride`, internal). Only the picture moves: `RenderView.Camera`, the screen to world conversions and the camera occluders stay those of the game, the projection is kept (a 2D scene pans but does not zoom) and the camera shakes do not apply ([ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md)).
- Each view that is added gets its own UI runtime (`RenderView.UIView`), disposed when the view is removed.
- A view is drawn when it is enabled (`Enabled`) and visible (`IsVisible`; with a host, the host's visibility).

### Update modes

`RenderView.UpdateMode`:

| Mode | The view is redrawn |
|---|---|
| `RealTime` (default) | every frame |
| `OnDemand` | when `Invalidate()` was called since its last draw; it starts dirty so it draws once |
| `Throttled` | at `TargetFrameRate` frames per second (default 10) |

A window resize invalidates every view.

A view that is not due is skipped by `RenderPipeline.Render`, and no code keeps the pixels of a skipped view that draws on the back buffer: see D19 of [the review](../audits/retrodoc-review-cameras-and-views.md) and [Limitations](#limitations).

### Split screen

`SplitScreenLayout.Compute(area, viewCount, SplitMode)` returns non-overlapping rectangles: `Vertical` (side by side), `Horizontal` (stacked), `Grid4` (2 x 2). `ViewManager.AutoLayoutMode` makes `ViewManager.ApplyBackBufferLayout(width, height)` place every back-buffer view with that layout and call `OnScreenResized` on its camera; the game calls it when the window is resized. `ViewManager.LayoutInsets` keeps margins of the window free of views (ADR-0070): `GetLayoutArea(width, height)` is the window minus the margins. The automatic layout takes at most four back-buffer views: with more, `ApplyBackBufferLayout` throws an `InvalidOperationException` that gives the number of views and the limit, and moves none. `SplitScreenLayout.Compute` itself returns at most four rectangles.

![Two views of one world side by side, each with its debug overlay, and a red UI window in the right view.](../images/engine/cameras-and-views-split-screen.png)

`SplitScreenDemo` (1024 x 768): the left view looks at a heavy cluster of objects, the right view at a light one; each overlay shows its own statistics; the red panel is a UI screen pushed on the right view only.

### Render to a texture

A `RenderTargetSurface` is a surface that is a `RenderTarget2D`. A view that uses it draws into the texture; `surface.Texture` gives it to any consumer. Views that draw into a texture are rendered before views that draw into the back buffer, so a back-buffer view can show the result in the same frame. `RenderTargetSurface.EnsureSize` resizes it; targets are taken from and returned to a `RenderTargetPool`, which disposes a target left unused for five seconds. Read `surface.Texture` again after a resize instead of keeping the old texture.

![A scene seen from the front, with a small inset in the bottom-right corner showing the same scene from above.](../images/engine/cameras-and-views-render-to-texture.png)

`RenderToTextureDemo` (1024 x 768): the main view and, in the bottom-right corner, the 128 x 128 thumbnail of the top-down view that renders into a 256 x 256 `RenderTargetSurface`. The demo draws the thumbnail with a `SpriteBatch` after the pipeline.

### Virtual resolution

> **PSX imitation:** `IntegerFit` and `BufferedIntegerFit` reproduce a PlayStation hardware behaviour (a fixed-size picture, as the original game showed, enlarged by a whole factor with point sampling and centred in black bands). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S03.

A project or a world declares a logical picture size; the engine fits it in the window. Four modes (`VirtualResolutionMode`):

| Mode | Where the scene is drawn | How it is shown |
|---|---|---|
| `IntegerFit` | straight in the window, camera at zoom `k` | whole factor `k`, black bands |
| `BufferedIntegerFit` | in a target of the virtual size | whole factor, point sampling, black bands |
| `BufferedFit` | in a target of the virtual size | largest factor, whole or not, linear sampling, black bands |
| `NativeFit` | in a target of the size of the presented image, which follows the window | copied 1:1, black bands (ADR-0300) |

A world may also declare `"virtual_resolution": { "mode": "Window" }` to use the whole window. The keys, the layout arithmetic and the limits are in [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md). The buffered modes are shown by `VirtualResolutionPresenter`, which also converts a window position to a position in the target (`WindowToVirtual`); the view manager and the input router use it, so the pointer is in virtual pixels.

![The title screen of BufferedResolutionSample filling the Launcher window.](../images/engine/cameras-and-views-buffered-resolution.png)

`Projects/BufferedResolutionSample`, `TitleWorld` (320 x 180, `BufferedIntegerFit`), in the Launcher window (976 x 579 with its frame). The pixel font and buttons are drawn at the size of a 320 x 180 target. The thin black strips at the left and bottom edges are on the copy of the window: they are the frame of the window, not presentation bands (the window is 960 x 540 in `BufferedResolutionSample.json` and the world is 320 x 180, a factor of exactly 3).

### Pixel-perfect check and debug overlay

- `RenderView.ShowDebugOverlay = true` draws a `DebugOverlay` over the view: view name, frame rate and update mode, game update and draw times, view size and scale, camera position, draw statistics, entity policy counters, and the number of render targets in the pool. With a `Camera2dComponent` it adds one line, `PixelPerfect: OK` or `PixelPerfect: degraded (reason)`. [render-stats-demo-workflow.md](render-stats-demo-workflow.md) is the checklist that uses the statistics. The text of a view is rebuilt every half second, so the values are up to half a second old and the overlay does not allocate in between.
- When a view whose camera is a pixel-snapped `Camera2dComponent` runs with a resolution scale other than 1 or a non-integer zoom, the engine logs one warning for that view (`PixelPerfectDiagnostics.WarnOnce`).

### Post-UI overlays

`RenderView.RegisterPostUIOverlay(overlay, order)` adds an `IPostUIOverlay` that is drawn right after the UI of the view, lower `order` first (`PostUIOverlayOrder.FrozenFrame` is -100, `Default` is 0).

## Prerequisites

- A world with at least one active camera. Without a camera the runtime creates one and logs "No camera found in the world <name>. Create default one" (`World.CreateDefaultCamera`: a perspective camera at (0, 0, 10) looking at the origin).
- Cameras take the size of the window when they join a world and when the window is resized. A camera that draws in a smaller surface must be given its size again after a resize: `RenderToTextureDemo.OnScreenResized` does this for its render-target camera.
- A virtual resolution is read from the project file (`VirtualResolution`) or from the world file (`virtual_resolution`); see [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md).
- A camera track needs a catalogued `cameratrack` asset.

## Configuration

Keys read by the camera components (all in the world file, in the entity data):

| Component | Keys | Detail |
|---|---|---|
| every camera | `viewport` (`x`, `y`, `w`, `h`, `min_depth`, `max_depth`) | [perspective-camera-component.md](perspective-camera-component.md#data) |
| `PerspectiveCameraComponent` | `fieldOfView`, `picture_offset`, `picture_scale` | same |
| `Camera2dComponent` | `zoom`, `pixel_snap` | [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) |
| `OrbitCameraComponent` | `target`, `distance`, `yaw`, `pitch` | [camera-behaviour-components.md](camera-behaviour-components.md#orbitcameracomponent) |
| `Follow2dCameraComponent` | `target_entity_name`, `dead_zone`, `limits` | [camera-behaviour-components.md](camera-behaviour-components.md#follow2dcameracomponent) |
| `PictureFollowCameraComponent` | `target_entity_name`, `target_offset`, `has_bounds`, `bounds_min`, `bounds_max` | [camera-behaviour-components.md](camera-behaviour-components.md#picturefollowcameracomponent) |
| `CameraTrackComponent` | `track`, `clock` | [camera-behaviour-components.md](camera-behaviour-components.md#cameratrackcomponent) |

Component names in the editor (the `DisplayName` attribute of each class): "Camera 2d", "Perspective Camera", "Orbit Camera", "Follow Camera 2d", "Follow Camera (picture)", "Camera Track".

A view is not declared in a file: a world file declares its cameras and an optional `virtual_resolution` block, and views are built in code or by the runtime. The project file `VirtualResolution` block, as in `Projects/BufferedResolutionSample/BufferedResolutionSample.json`:

```json
"VirtualResolution": { "Width": 320, "Height": 180, "Mode": "IntegerFit", "ScaleUI": true }
```

A world block, as in `Projects/BufferedResolutionSample/FitWorld.world`:

```json
"virtual_resolution": { "width": 200, "height": 150, "mode": "BufferedFit" }
```

## Required components

- A camera is a `SceneComponent`: it is the root component of its entity, or a child of another scene component. The default view takes the first camera found on a root entity of the world (`DefaultRuntimeViewBootstrapper.BootstrapViews` reads `world.Entities` and `Entity.GetComponent<CameraComponent>()`, which does not look into child entities): a camera held only by a child entity is not found and the runtime creates a default camera instead, and a camera that is not active can be taken. The search of the rebinding of ADR-0260 (`ActiveCameraSearch`) does look into child entities and keeps active cameras only. D17 of [the review](../audits/retrodoc-review-cameras-and-views.md).
- A behaviour component (orbit, follow, track) is a component of the same entity as the camera. `OrbitCameraComponent` and `Follow2dCameraComponent` find it with `Owner.GetComponent<CameraComponent>()`; `CameraTrackComponent` needs a `PerspectiveCameraComponent`. They expect a camera with no parent.
- `ScriptArcBallCamera` needs an `OrbitCameraComponent` and a perspective camera on its entity; on an entity with no orbit it does nothing.
- `CameraTrackComponent.clock` names an entity whose root component is a loaded `VideoSpriteComponent`.

## Visible lifecycle

1. A world loads. Its cameras read their data and, once in the world, take the window size and a valid depth range (`CameraComponent.InitializeWithWorld`).
2. The game manager clears the views and asks the runtime view bootstrapper for a default one: it looks for the first root entity that holds a camera (active or not, child entities not searched, D17 of [the review](../audits/retrodoc-review-cameras-and-views.md)), or creates a default camera, then builds one view over the layout area of the window (or the fitted image of a virtual resolution, or a render target for a buffered mode). The view gets a UI runtime.
3. Each frame, the world updates, then the views whose cameras went inactive are moved to an active camera. Then every view that is due is drawn: render-target views first, then back-buffer views; for each, the scene, then its UI and overlays, then the debug overlay, then its presenter.
4. A window resize resizes cameras and surfaces: a single view takes the layout area, several views with `AutoLayoutMode` are laid out again, a buffered view keeps its target size and only the presented rectangle changes, except in `NativeFit`, whose target follows the window. Every view is then invalidated.
5. A world change clears the views; the UI runtimes, and the target owned by a buffered default view, are released with them.

The exact order inside a frame is in [the architecture document](../architecture/cameras-and-views.md#update-and-render-order).

## C# usage

Two views side by side, from `CasaEngine.Demos/Demos/SplitScreenDemo.cs` (`InitializeCamera`, lines trimmed):

```csharp
var sceneArea = game.GameManager.ViewManager.GetLayoutArea(pp.BackBufferWidth, pp.BackBufferHeight);
var rects = SplitScreenLayout.Compute(sceneArea, 2, SplitMode.Vertical);
cam1.OnScreenResized(rects[0].Width, rects[0].Height);
_camera2.OnScreenResized(rects[1].Width, rects[1].Height);

viewManager.Clear();
viewManager.AutoLayoutMode = SplitMode.Vertical;
viewManager.Add(new RenderView(world, cam1, new BackBufferSurface(rects[0]))
{
    Name = "View 1 (stats heavy)",
    ClearColor = Color.CornflowerBlue,
    ShowDebugOverlay = true,
});
```

A view drawn into a texture, from `CasaEngine.Demos/Demos/RenderToTextureDemo.cs` (`InitializeCamera`):

```csharp
_rtSurface = new RenderTargetSurface(game.GraphicsDevice, RtSize, RtSize);
viewManager.Add(new RenderView(world, _camera2, _rtSurface)
{
    Name = "Top-down RT",
    ClearColor = new Color(0.05f, 0.05f, 0.15f),
});
// later, any consumer reads _rtSurface.Texture
```

Update modes, from `CasaEngine.Demos/Demos/ViewManagerSandbox.cs` (`InitializeCamera`, lines trimmed):

```csharp
var view = new RenderView(world, _cameras[i], new BackBufferSurface(rects[i]))
{
    UpdateMode = i switch
    {
        0 => ViewUpdateMode.RealTime,
        1 => ViewUpdateMode.Throttled,
        2 => ViewUpdateMode.OnDemand,
        _ => ViewUpdateMode.RealTime,
    },
    TargetFrameRate = 5f,   // Throttled view: 5 fps
};

if (view.UpdateMode == ViewUpdateMode.OnDemand)
{
    view.Invalidate();
}
```

Placing a camera, from `World.CreateDefaultCamera` (`CasaEngine/Framework/Scene/World/World.cs`):

```csharp
var camera = new PerspectiveCameraComponent();
entityCamera.RootComponent = camera;
camera.SetPositionAndTarget(Vector3.Forward * -10, Vector3.Zero);
```

The 2D camera example is in [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md#mode-2--world-space-2d-pixel-perfect). Namespaces: `CasaEngine.Framework.Rendering` (views, surfaces, layouts, presenters), `CasaEngine.Framework.Scene.Entities.Components` (cameras and behaviours), `CasaEngine.Framework.Scene.Cameras` (`CameraTrackAsset`, `ViewportCameraNavigation`).

## Verified examples

- Tests. Command: `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~<class>|..."` with these classes: `Camera2dComponentTests`, `Camera2dTargetKeyTests`, `Camera2dWorldDataTests`, `Camera3dFieldOfViewTests`, `CameraDepthRangeTests`, `CameraTrackAssetTests`, `CameraTrackComponentTests`, `CameraTrackComponentGpuTests`, `CameraTrackCutsceneActionTests`, `CameraTrackCutsceneActionGpuTests`, `DemoCameraFramingTests`, `Follow2dCameraComponentTests`, `LegacyCameraEntityDataTests`, `OrbitCameraComponentTests`, `OrbitCameraPlacementTests`, `PerspectiveCameraComponentTests`, `PerspectiveCameraSampleDataTests`, `ScriptArcBallCameraOrbitTests`, `ViewportCameraNavigationTests`, `ViewportCameraNavigationFlySpeedTests`, `ViewportCameraNavigationUpAxisTests`, `PixelPerfectDiagnosticsTests`, `RenderViewPostUIOverlayOrderTests`, `ViewLayoutAreaTests`, `VirtualResolutionLayoutTests`, `VirtualResolutionRuntimeTests`, `WorldVirtualResolutionStateTests`, `WorldVirtualResolutionTests`, `ProjectSettingsVirtualResolutionTests`, `BufferedPresentationGpuTests`, `ViewCameraRebindingTests`, `VideoCameraTrackSampleDataTests`. Result with the test assembly built at `8ae432136` (code unchanged since, HEAD `eddae6c67` when run): 595 passed, 0 failed, 0 skipped. No test class is named after `ViewManager`, `SplitScreenLayout`, `RenderTargetPool` or `DebugOverlay`; `SplitScreenLayout.Compute` and `ApplyBackBufferLayout` are exercised in `ViewLayoutAreaTests` and `ScreenToView` in `BufferedPointerTests`.
- Demos launched with `--no-build` executables, from `CasaEngine.Demos/bin/Debug/net9.0-windows`: `CASAENGINE_START_DEMO="Split-screen demo (2 views)"`, `"Render-to-texture demo"` and `"ViewManager v2 Sandbox"`, each with `CASAENGINE_CAPTURE_SCREENSHOT_PATH` and `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`. The first two were looked at and are the screenshots above. In the sandbox (four views in a 2 x 2 grid, one `RealTime`, one `Throttled` at 5 fps, one `OnDemand`, one `RealTime`) the three views that draw per frame or at 5 fps showed their scene; the quadrant of the `OnDemand` view (bottom left, the HUD says `dirty=False`) was white at 3 s and at 8 s. What an `OnDemand` view on the back buffer shows after its first draw is the open question of D19 (see Limitations).
- Samples launched on temporary copies in `C:/Users/casad/AppData/Local/Temp/retrodoc-cameras-and-views/copy`, through `CasaEngine.Launcher.exe <copy>/<sample>.json`, window copied after 8 s: `Projects/BufferedResolutionSample` (screenshot above) and `Projects/PerspectiveCameraSample`. No input was sent: the offset and scale controls of that sample, the world buttons of `BufferedResolutionSample`, and `WorldResumeDemo` were not run.

![A checkerboard backdrop, green on the left half and brown on the right half, with an orange box on a yellow square at the lower right.](../images/engine/cameras-and-views-perspective-sample.png)

`Projects/PerspectiveCameraSample` at start, in the Launcher window (976 x 759 with its frame): the backdrop and the box that the sample README describes, with the camera at rest.

## Editor integration

The system has no editor tool of its own. The editor hosts views of its own: the world viewport and the camera previews use `IViewHost` implementations (`WorldViewportPanel.MguiViewportViewHost`, `EditorCameraPreviewView.PreviewHost` in `CasaEngine.Editor`), and the editor ignores the project and world virtual resolution. The navigation of the editor 3D viewport is described in [viewport-camera-controls.md](../editor/viewport-camera-controls.md), the cameras of the world viewport in [world-viewport-cameras.md](../editor/world-viewport-cameras.md) and the 2D viewport in [editor-2d-viewport.md](../editor/editor-2d-viewport.md). Saving a world writes the camera data through `EditorEntityJsonSerializer`.

## Constraints

- A camera is posed by the transform of its component; the view matrix is the inverse of `WorldMatrixNoScale`, so the scale is ignored.
- The behaviours write the local transform of the camera and expect a camera with no parent. A behaviour owns the pose while it acts: a pose written directly on the camera is overwritten.
- `PerspectiveCameraComponent.FieldOfView` is vertical, in radians, clamped to 0.1 .. pi - 0.1. `Camera2dComponent` units are pixels, +Y up, the camera looks down -Z.
- `RenderView.ResolutionScale` is clamped to 0.25 .. 2. For a view that draws into a texture, the pipeline gives the texture the requested size times the scale: the requested size is the size of the host, or the last size given to the `RenderTargetSurface`, and `RenderTargetHost.Width` and `Height` return it, not the size of the texture. `UISafeAreaInset` is clamped to 0 .. 0.45.
- `ViewManager.LayoutInsets` cannot be combined with a virtual resolution: creating the default view or resizing the single view throws an `InvalidOperationException` when the layout area is not the whole window.
- Views that draw into a texture are drawn before views that draw into the back buffer; inside each group, in the order they were added.
- Resize every camera that draws into a surface smaller than the window after each window resize: the world resizes all its cameras to the window.
- `ViewId` values are assigned by the manager (`Add` assigns one when the view has none).
- The graphics device is used from the game thread. No thread API appears in the files of this system, except `Interlocked` in `ViewId.Next`.

## Messages of a camera file

Loading a camera never stops on one value ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)). Each case logs a warning that names the camera, its entity and the key:

- a missing or wrong `viewport`, `zoom`, `pixel_snap`, `fieldOfView`, `target`, `distance`, `yaw` or `pitch` takes the default of the camera;
- a `zoom` below 0.0001 becomes 0.0001;
- a `fieldOfView` of 0 or less is replaced by 45 degrees when the camera joins a world;
- a `fieldOfView` of pi or more becomes pi - 0.1.

## Limitations

Defects of [the review](../audits/retrodoc-review-cameras-and-views.md) that touch the behaviour described here:

- **Unused hosts, D8.** `RenderTargetHost`, `BackBufferHost` and `TexturePresenter` have no caller outside the tests. To show a view in the window, use `VirtualResolutionPresenter`.
- **Loading.** A missing or wrong camera value takes its default and is warned about with the camera, its entity and the key; see [Messages of a camera file](#messages-of-a-camera-file).
- **Camera data, D15.** The view distance is not stored: `CameraComponent.Load` computes it as `max_depth - min_depth`, and the `view_distance` key of older files is not read ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)). The window size replaces the viewport of a camera in a world, but a save writes the authored position and size: those of the file, or, for a camera without them, the ones it first got from the window. The depth range is written as it is now.
- **Ray position, D13 (open question).** `ViewManager.ViewToWorldRay` takes a view-local point and `RayHelper` also subtracts the `x` and `y` of the camera viewport read from the file; with a non-zero `x` or `y` in the file the ray is shifted.
- **Active view, D9.** `ViewManager.SetActive` does not check that the view was added.
- **Pixel-perfect check, D12 (open question).** The diagnostic reads the zoom and the resolution scale only, so a `BufferedFit` view, shown at a non-integer factor with linear sampling, can report `PixelPerfect: OK`. After a warning it is never raised again for that view, even if its camera changes.
- **Debug overlay, D4 and D7.** `DebugOverlay.Draw` allocates a list and about a dozen strings per view and per frame, and the overlay's 1x1 texture is never disposed.
- **Pool.** A size a view has left keeps its free target for five seconds, then the game disposes it ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)). `RenderTargetPool.Shared` is replaced by each `CasaEngineGame`.
- **Viewport navigation, D11.** `ViewportCameraState.ApplyTo` writes five orbit properties, each of which poses the camera.
- **Input path, D10.** `ViewManager.SynchronizeHostStates` uses LINQ when the active view stops being presented.
- **Follow camera, D16 (open question).** The copy constructor of `Follow2dCameraComponent` copies `Target`, so a clone made after the target was resolved follows the entity of the original.
- **Demo text, D18.** The description of `RenderToTextureDemo` says the texture is shown "on a quad inside the main scene"; the demo draws a thumbnail with a `SpriteBatch` after the pipeline (its summary comment and the screenshot above agree on the thumbnail). See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **`OnDemand` on the back buffer, D19 (open question).** `RenderPipeline.Render` skips a view that is not due (`ShouldRenderThisFrame`), and no code copies or keeps the pixels of a skipped `BackBufferSurface` view. In `ViewManagerSandbox`, whose views all use `BackBufferSurface`, the `OnDemand` quadrant (`dirty=False`) was white at 3 s and at 8 s, while the demo text says "An on-demand view keeps its last image until you press Space.". Whether the back buffer keeps its content between two frames depends on MonoGame and the driver and was not read. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- Not verified: the editor hosts (`MguiViewportViewHost`, `PreviewHost`) with a `ResolutionScale` other than 1; whether `GraphicsDevice.GetRenderTargets()` allocates at each capture of `GraphicsStateGuard` (D14, depends on MonoGame); the exception type thrown by a missing key (D5, depends on Newtonsoft).

## Performance

- Fewer or cheaper views: use `Throttled` or `OnDemand` for secondary views (a minimap, a preview); a window resize makes every `OnDemand` view draw once.
- A buffered virtual resolution renders into a target of the virtual size, so the scene fills fewer pixels than the window; `NativeFit` renders at the size of the presented image.
- `VirtualResolutionPresenter.Present` allocates nothing and restores the states it changes (viewport, blend, depth, rasterizer, sampler 0).
- The camera view and projection are recomputed only when the transform or a camera value changed; reading `ViewMatrix` compares two matrices.
- `ShowDebugOverlay` allocates each frame (D4 above): switch it off when measuring allocations.
- Each frame, for each view drawn, `RenderPipeline` captures the GPU state in a `GraphicsStateGuard`, which reads the render targets (D14, whether this allocates is not verified).
- `ViewManager.ScreenToView` and `GetActiveUIView` run `SynchronizeHostStates` over all views on each call.

## Common errors

- A world with no camera: the runtime creates one and logs a warning. A view whose camera is inactive and a world with no active camera: the view keeps its camera and logs "its camera ... is not active and world ... has no active camera".
- A world file that names a removed camera type is reported and kept as an unresolved component: the entity has no camera (see [perspective-camera-component.md](perspective-camera-component.md#migrating-a-file-that-names-an-old-camera)).
- `Camera2dComponent` data that still has a `target` key: logged as an error, the key is ignored.
- `PerspectiveCameraComponent.PictureScale` with a component that is not positive and finite throws `ArgumentOutOfRangeException`; `SetPositionAndTarget` with the target at the position, or straight above or below, throws `ArgumentException`.
- `CameraTrackComponent.Play()` before the entity joined a world throws `InvalidOperationException`; a missing or wrong `track` throws `InvalidDataException` at initialisation. A missing clock or camera is logged and the track does not play.
- A virtual resolution with `LayoutInsets` set: `InvalidOperationException` (see Constraints). A virtual size of 0 or less: `ArgumentOutOfRangeException`. `VirtualResolutionPresenter` with `IntegerFit`: `ArgumentException`.
- Showing the debug overlay on a view whose camera is not a `Camera2dComponent`: no pixel-perfect line, by design.

## Links

- Architecture: [cameras-and-views.md](../architecture/cameras-and-views.md).
- Detailed pages: [perspective-camera-component.md](perspective-camera-component.md), [camera-behaviour-components.md](camera-behaviour-components.md), [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md), [render-stats-demo-workflow.md](render-stats-demo-workflow.md), [oriented-sprites.md](oriented-sprites.md) (sprites attached to a camera), [video.md](video.md) (clock of a camera track).
- Editor: [viewport-camera-controls.md](../editor/viewport-camera-controls.md), [world-viewport-cameras.md](../editor/world-viewport-cameras.md), [editor-2d-viewport.md](../editor/editor-2d-viewport.md).
- ADR: [0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md), [0070](../decisions/0070-view-layout-area-and-window-ui.md), [0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md), [0089](../decisions/0089-viewport-camera-navigation-follows-unreal.md), [0147](../decisions/0147-simple-cameras-and-behaviour-components.md), [0148](../decisions/0148-camera-behaviours-are-components-that-pose-a-simple-camera.md), [0149](../decisions/0149-the-old-camera-classes-are-removed-and-their-data-is-migrated-once.md), [0150](../decisions/0150-the-2d-camera-is-posed-by-its-transform.md), [0260](../decisions/0260-a-view-keeps-an-active-camera.md), [0266](../decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md), [0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md).
- Review: [retrodoc-review-cameras-and-views.md](../audits/retrodoc-review-cameras-and-views.md).
