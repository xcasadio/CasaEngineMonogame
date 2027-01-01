# Cameras and views architecture

> **Status:** Implemented
> **Verified against:** `766750000`; the four view limit of the automatic layout against `e1068fa70` + this change; the requested size of a scaled render target against `5a30348af` + this change; the camera loading messages against `93c5daebf` + this change; the removal of the back buffer presenter against `d71e1d9a5` + this change; the refresh of the debug overlay text against `9bea60fa0` + this change; the list of presenters against `2c0093922` + this change; the pose written after the physics step against `b2e46af06` + this change; the removal of the `view_distance` key against `a49813c42` + this change (tests); the viewport a save writes against `984095ee5` (code)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a world reaches a surface: the camera components, `RenderView`, `ViewManager`, surfaces and hosts, presenters, the render target pool, the default view pipeline, the composition of the UI, the virtual resolution runtime, and who owns and disposes each object.
> **Code:** `CasaEngine/Framework/Rendering/` (`RenderView.cs`, `ViewManager.cs`, `ViewDefinition.cs`, `ViewId.cs`, `IRenderSurface.cs`, `BackBufferSurface.cs`, `RenderTargetSurface.cs`, `RenderTargetPool.cs`, `IViewHost.cs`, `BackBufferHost.cs`, `RenderTargetHost.cs`, `IViewPresenter.cs`, `VirtualResolutionPresenter.cs`, `TexturePresenter.cs`, `VirtualResolutionLayout.cs`, `SplitScreenLayout.cs`, `DefaultViewPipeline.cs`, `IViewRenderPipeline.cs`, `IScenePhaseViewPipeline.cs`, `IUICompositionService.cs`, `DefaultUICompositionService.cs`, `IPostUIOverlay.cs`, `DebugOverlay.cs`, `PixelPerfectDiagnostics.cs`, `GraphicsStateGuard.cs`), `CasaEngine/Framework/Scene/Cameras/`, `CasaEngine/Framework/Scene/Entities/Components/*Camera*.cs`, `CasaEngine/Framework/Application/` (`DefaultRuntimeViewBootstrapper.cs`, `VirtualResolutionRuntime.cs`, `ActiveCameraSearch.cs`, `GameManager.cs`, `CasaEngineGame.cs`)

This page describes what the code contains. The usage is in [the engine guide](../engine/cameras-and-views.md). What the render pipeline draws inside a view (passes, lights, shadows, the colour pipeline) is another system and is only named here.

## Solutions and projects

- `CasaEngine/CasaEngine.csproj` is in both `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln`; `CasaEngine.Demos` is only in `CasaEngine.MonoGame.sln`; `CasaEngine.Editor` and `CasaEngine.EditorServices` are only in `CasaEngine.Editor.MonoGame.sln`.
- `CasaEngine/CasaEngine.csproj` holds the whole system: the view types in `Framework/Rendering/`, the cameras in `Framework/Scene/Entities/Components/` and `Framework/Scene/Cameras/`, the view creation and resize logic in `Framework/Application/`, the camera track loader in `Framework/Assets/Loaders/CameraTrackAssetLoader.cs` and the cutscene actions in `Framework/Cutscenes/PlayCameraTrackCutsceneActionData.cs` and `StartCameraTrackCutsceneActionData.cs`.
- `CasaEngine.Editor/CasaEngine.Editor.csproj`: the two `IViewHost` implementations (`Controls/WorldViewportPanel.cs`, nested `MguiViewportViewHost`; `Runtime/EditorCameraPreviewView.cs`, nested `PreviewHost`), `Runtime/EditorCameraFactory.cs` and `Runtime/EditorViewportCameraController.cs`.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`: writes the camera components into a world file.
- `CasaEngine.Demos/Demos/`: `SplitScreenDemo.cs`, `RenderToTextureDemo.cs`, `ViewManagerSandbox.cs`, `WorldResumeDemo.cs`. `Projects/PerspectiveCameraSample`, `Projects/BufferedResolutionSample`, `Projects/VideoCameraTrackSample`.
- `CasaEngine.Tests/`: tests are spread by name over `Scene/`, `Rendering/`, `Application/`, `Video/`, `Editor/`, `Scripting/` and `Cutscenes/`; there is no folder of their own.

## Runtime and editor boundary

- Everything that creates, lays out and draws views is in the runtime project. The runtime does not reference the editor.
- The editor supplies hosts. A host (`IViewHost`) owns the surface of a view, reports its size and visibility, and raises `Resized` and `Closed`; `ViewManager` subscribes to both. `BackBufferHost` and `RenderTargetHost` are runtime implementations that nothing builds (D8 of [the review](../audits/retrodoc-review-cameras-and-views.md)).
- The editor tells the runtime that it manages the views itself through the execution policy `GameplayExecutionPolicy.UseExternalViewManagement`. When it is true, `GameManager` does not clear the views or run the runtime view bootstrapper when a world is loaded, does not rebind views to another camera, and `WorldVirtualResolutionState.Active` returns no virtual resolution. The three editor policies (`EditorPreview`, `EditorLivePreview`, `EditorSimulation` of `GameplayExecutionPolicies`) set it to true; `Runtime` sets it to false (`GameplayExecutionPolicy.cs`).
- The editor cameras are created by `EditorCameraFactory.CreateCameraEntity`: a hidden entity (`IsVisible = false`) initialised in the world with `FarPlane = float.PositiveInfinity` (ADR-0121). No `AddEntity` call was found for it in `EditorViewportCameraController`, `EditorCameraPreviewView`, `WorldViewportPanel` or the factory, so it is not in the entity list that the world serializer writes.
- Saving camera data belongs to the editor tooling (`EditorEntityJsonSerializer.SaveCameraComponent`); loading belongs to the runtime (`CameraComponent.Load` and its overrides).
- `ViewportCameraNavigation` and `ViewportCameraState` are runtime types used by the editor viewport and by `ScriptArcBallCamera`.

## Dependencies

```mermaid
flowchart LR
    GM[GameManager] --> VM[ViewManager]
    CEG[CasaEngineGame] --> RP[RenderPipeline]
    CEG --> VM
    RP --> VM
    VM --> RV[RenderView]
    RV --> W[World]
    RV --> C[CameraComponent]
    RV --> S[IRenderSurface]
    RV --> P[IViewPresenter]
    RV --> H[IViewHost]
    RV --> VP[IViewRenderPipeline]
    RV --> UI[IUIViewRuntime]
    S --> POOL[RenderTargetPool]
    IR[InputRouter] --> VM
    ED[Editor hosts] --> H
```

- The view types depend on MonoGame (`GraphicsDevice`, `RenderTarget2D`, `SpriteBatch`), on `World` and the camera components, on the UI runtime abstraction (`IUIViewRuntime`, `UIScaler`), on `VirtualResolutionSettings` (`Framework/Configuration/Project/`) and, for `DebugOverlay`, on FontStashSharp. `CameraComponent.Load` uses `JsonHelper` (`CasaEngine/Core/Serialization/`); `CameraTrackComponent` uses `AssetContentManager`, `AssetCatalog` and `VideoSpriteComponent`.
- What depends on them: `RenderPipeline.Render(views, dt)` (`CasaEngineGame.Draw`), `GameManager` (view creation, rebinding, player view assignment), `CasaEngineGame` (resize, UI runtime per view, band clearing), `InputRouter` (`ViewManager.ScreenToView`), the editor panels, `WorldSpaceUIDemo` (`ViewToWorldRay`) and the cutscene actions that play a camera track.
- Graph limits: callers were found with `rg` and by reading, not with a code graph tool; the absence of a caller in `rg` is not a proof. `ViewManager.ViewResized` and `ViewInvalidated` have no subscriber outside `ViewManager` in the search (`rg "\.ViewResized\s*[+-]="`).
- Boundaries: the scene drawing in a view (`RenderPipeline` passes, `RenderFrameFactory`, lighting, the HDR path) belongs to the 3D render pipeline system. `ViewBackgroundRendererComponent` (a video drawn behind a view), `ColorSpace`, `GraphicsStateGuard` and `GraphicsStateSnapshot` live in the same folder and are used here but belong to other systems according to [the review](../audits/retrodoc-review-cameras-and-views.md) (section 5).

## Responsibilities

| Type | Duty |
|---|---|
| `CameraComponent` (abstract), `PerspectiveCameraComponent`, `Camera2dComponent` | View and projection matrices from the world transform; viewport and depth range; lazy recomputation (`ViewMatrix`, `ProjectionMatrix`); holds the offsets of its shakes, which `ViewMatrix` adds and the transform never sees (ADR-0417); notifies the world when it stops being active |
| `OrbitCameraComponent`, `Follow2dCameraComponent`, `CameraTrackComponent` | Write the local transform of the camera of their entity (entity components, not cameras) |
| `PictureFollowCameraComponent` | Shifts the picture of the camera of its entity towards a target. The camera asks it for the shift (`IPictureShift`) each time its projection is read; nothing is written to the camera |
| `CameraPoseHold` | The pose of a camera with a picture follow while cutscenes and tracks use it: kept for the first reader, written back after the last |
| `CameraTrackAsset` | Parses and samples a `.cameratrack`; no allocation when sampling |
| `ViewportCameraNavigation`, `ViewportCameraState` | The gesture state and the eye placement of an Unreal-style viewport navigation; the caller owns the state |
| `ScriptArcBallCamera` (`Framework/Scripting/`) | A `GameplayProxy` that drives an orbit with `ViewportCameraNavigation` |
| `RenderView` | The data of one view: world, camera, surface, clear options, update mode, resolution scale, pipeline, presenter, host, UI runtime, post-UI overlays, statistics |
| `ViewDefinition` | Immutable description for `ViewManager.CreateView` (it has no host and no UI fields) |
| `ViewId` | Identifier from an `Interlocked` counter; `ViewId.Empty` is 0 |
| `ViewManager` | The view list, the `ViewId` index, the active view, input capture, back-buffer layout, host event wiring, screen to view and view to ray |
| `IRenderSurface`: `BackBufferSurface`, `RenderTargetSurface` | Bind the target and viewport of a view (`Apply`, `Restore`) |
| `RenderTargetPool` | Reuses `RenderTarget2D` by (width, height, surface format, depth format) |
| `IViewHost`: `BackBufferHost`, `RenderTargetHost`, editor hosts | UI container of a view |
| `IViewPresenter`: `VirtualResolutionPresenter`, `TexturePresenter` | Final step of a view after the pipeline |
| `VirtualResolutionLayout` | Pure arithmetic of the integer fit, the buffered presentation rectangle and the design-pixel fill |
| `SplitScreenLayout` | Pure arithmetic of the split rectangles |
| `IViewRenderPipeline`, `IScenePhaseViewPipeline`, `DefaultViewPipeline` | Draw the scene of a view, then its UI; the scene phase alone is used by the HDR path |
| `IUICompositionService`, `DefaultUICompositionService` | Draw `view.UIView`, then the registered `IPostUIOverlay` objects |
| `DebugOverlay`, `PixelPerfectDiagnostics` | Per-view statistics text; evaluation of the pixel-perfect contract |
| `DefaultRuntimeViewBootstrapper` (`IRuntimeViewBootstrapper`) | Builds the default view of a loaded world |
| `VirtualResolutionRuntime` (internal) | Resize, fit and release rules of the default view with a virtual resolution |
| `ActiveCameraSearch` (internal) | The first active camera of a world, for the rebinding of a view |
| `GraphicsStateGuard` | Restores the GPU state captured at construction |

## Entry points

- Runtime default: `GameManager.UpdateWorld` (when a new world is installed; `_isNewWorld`) calls `ViewManager.Clear()` then `IRuntimeViewBootstrapper.BootstrapViews`, unless `UseExternalViewManagement`. `DefaultRuntimeViewBootstrapper.BootstrapViews` does nothing when the manager already has a view; otherwise it takes the first camera found with `GetComponent<CameraComponent>()` on the entities of `world.Entities` (root entities: child entities are not searched, and the camera need not be active; D17 of [the review](../audits/retrodoc-review-cameras-and-views.md)), or `World.CreateDefaultCamera()`, and calls `CreateDefaultView`, which goes through `ViewManager.CreateView`.
- World resume: `GameManager.ResumeWorld` reaches the same bootstrapper (`BootstrapViewsOfTheGame`, ADR-0293). `WorldResumeDemo` checks it.
- By code: `ViewManager.Add(view)` or `CreateView(definition)`; the demos of `CasaEngine.Demos` do it after `viewManager.Clear()`.
- Editor: the panel builds a `RenderView` with its host and calls `ViewManager.Add`, then `HookViewHost` when the host is set later.
- Resize: `CasaEngineGame.OnScreenResized(width, height)`, called by `OnDeviceReset`, by `OnWindowClientSizeChanged` (only when a virtual resolution is active or the world follows the window) and by the editor.
- Draw: `CasaEngineGame.Draw` calls `RenderPipeline.Render(views, dt)`.
- Camera: `CameraComponent.InitializeWithWorld`, `OnScreenResized`, `Load`.

## Lifecycles

**RenderView.**
1. Built by `new RenderView(...)` or by `CreateView`. `Id` is empty until the manager assigns it.
2. `ViewManager.Add` / `CreateView` → `RegisterView`: appended to the list and the id index, host state read (`IsVisible` copied from the host; a view that becomes visible is invalidated), host `Resized` and `Closed` subscribed, made active if none is, marked dirty if `OnDemand`, `Invalidated` subscribed, then `ViewAdded` raised. `CasaEngineGame.OnViewAddedCreateUIRuntime` creates `UIView` and sets `UICompositionService` when it is null; `GameManager` re-syncs the player view assignments.
3. Each frame: see [Update and render order](#update-and-render-order).
4. `Remove(view)` → host events unsubscribed, the id removed, `InputCaptureView` cleared if it was the view, a new active view chosen (the first remaining), `ViewRemoved` raised. `CasaEngineGame.OnViewRemovedDisposeUIRuntime` disposes `UIView`, sets it to null, and disposes a `VirtualResolutionPresenter` held by the view. `Clear()` does the same for all views. The manager disposes neither the surface nor the host.
5. A host `Closed` event removes its view.

**Camera.** `CameraComponent.InitializeWithWorld` copies the screen size into the viewport and replaces an invalid depth range by 1..1000, warning unless both depths are 0 (ADR-0153). `OnScreenResized` sets the viewport size and marks the projection dirty. `OnDisable` calls `World.NotifyCameraDeactivated`. `GameManager.OnCameraDeactivated` marks the views whose camera is that camera; after `CurrentWorld.Update`, `RebindViewsOfInactiveCameras` moves each marked view whose camera is still inactive to `ActiveCameraSearch.FindFirstActiveCamera(world)`, fits the camera to the view (`VirtualResolutionRuntime.FitCameraToView`) and invalidates the view (ADR-0260). A world that is cleared, asleep or managed by the editor changes nothing.

**Behaviours.** `OrbitCameraComponent` writes the camera on each change of a value and at initialisation, never per frame. `Follow2dCameraComponent.Update` writes the camera position. `PictureFollowCameraComponent` writes nothing: its shift is derived when the projection is read, from the drawn places inside a render scope, and only its blend has a state, interpolated between two steps. `CameraTrackComponent.Play` resolves the camera and the clock, subscribes to the clock `FrameChanged`; `Stop`, `OnDisable`, the end of the track and `Detach` unsubscribe.

**Surfaces.** `RenderTargetSurface` creates its target in the constructor (from the pool when there is one), resizes it on `EnsureSize` / `ApplyPendingResize` (called at the start of `Apply`), and returns it to the pool on `Dispose`.

**Virtual resolution default view.** `CreateDefaultView` makes the surface and the presenter together; the presenter is the owner of the surface. A window resize calls `VirtualResolutionRuntime.TryResizeBufferedView` (presenter `Resize`, camera back to the target size at zoom 1), or `ResizeSingleBackBufferView` for a back-buffer view.

## Update and render order

Per frame, in `CasaEngineGame`:

```mermaid
flowchart TD
    U[GameManager.UpdateWorld] --> W[CurrentWorld.Update]
    W --> R[RebindViewsOfInactiveCameras]
    R --> D[CasaEngineGame.Draw]
    D --> P1[components with DrawOrder below MeshComponent]
    P1 --> B[ClearVirtualResolutionBands]
    B --> RP[RenderPipeline.Render views]
    RP --> A[AfterRenderPipeline hook]
    A --> P3[components with DrawOrder from MeshComponent]
    P3 --> WU[window UI, ADR-0070]
```

The physics steps after the update of the world, in `PhysicsSystemComponent`, a game component. When a dynamic body moved, `World.ApplySteppedBodyPoses` writes its entity again, then `Follow2dCameraComponent`, a following `CameraTrackComponent` and a following camera shot whose own target was moved redo their step of the frame, from the state they started it with, so the camera and its target are drawn at the same instant (not for a camera drawn through a render interpolation clock: its captured pose dates from before the step, one step more behind a dynamic target off that clock; `ShiftEntities` shifts what is redone with the group) ([ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md)). A camera attached to an entity follows it through the transform hierarchy and needs nothing. `OrbitCameraComponent` orbits a point the game sets, and camera shakes depend on time only.

Inside `RenderPipeline.Render(views, dt)` (`RenderPipeline.cs`):

1. The image-based lighting requests of the previous frame are flushed (3D pipeline).
2. For each distinct world of the views: `DrawWorldUIToTextures()` and `DrawTileMapSurfacesToTextures()` (off-screen passes, before any view).
3. The render target that is bound on entry is captured; it is restored after each render-target view and at the end.
4. Views are ordered: those with `Enabled`, presented, and not a back-buffer surface first, then back-buffer views; each group in list order. The views this render draws are chosen here, once, into a kept list (`ShouldRenderThisFrame`); then the requested scene captures that are due are taken, before any view ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)).
5. For each view that is due (`ShouldRenderThisFrame`, decided once for the whole render, before the scene captures: `RealTime` always, `OnDemand` when dirty, `Throttled` when the accumulated time reaches `1 / TargetFrameRate`): `ApplyResolutionScale` (a render-target surface keeps the requested size apart from the size of its target; the scale applies to the requested size, or to the size of the host), `PixelPerfectDiagnostics.WarnOnce`; the scene and colour planning (3D pipeline); a `GraphicsStateGuard`; surface applied (a back-buffer view starts from the initial target, a render-target view binds its texture); clear; the `RenderFrame` from `view.Camera` and the surface viewport, then, when `view.ViewpointOverride` is set (debug camera, ADR-0490), its view, view-projection and camera position replaced by those of the override, whose eye also ranks the lights and chooses the reflection probes (`RenderView.RenderEye`); `RenderStats.Reset`; the `BeforeViewRender` hook (physics debug, lens flare); then `(view.Pipeline ?? default).RenderView(...)`, or the HDR path, which draws the scene phase through `IScenePhaseViewPipeline`, tonemaps, and composes the UI itself.
6. After an RT view, the initial target is restored. Then the debug overlay (`DebugOverlay.Draw`, when `ShowDebugOverlay`), then `view.Presenter.Present` (or `PresentWithWindowFeedback` for a view of the window screen-feedback scope), then the `OnDemand` dirty flag is cleared, then the guard restores the state.
7. After all views: the initial target and the full back-buffer viewport are restored.

`DefaultViewPipeline.RenderView`: `World.Draw(frame)` queues the world; the renderers are flushed in their list order (static and skinned meshes share one transparent pass); then `IUICompositionService.Compose` draws `view.UIView` and the post-UI overlays in order (lower order first, then registration order), with the surface still bound. The renderer order itself belongs to the 3D pipeline.

Paths that draw or flush outside this order:

- the off-screen world UI and tile map surface passes (step 2), before every view;
- `ClearVirtualResolutionBands`, before the pipeline;
- `BeforeViewRender` hooks, inside each view, before the view pipeline;
- the debug overlay and the presenter, after the view pipeline, drawn with `SpriteBatch`;
- `VirtualResolutionPresenter.Present`, which clears the whole back buffer to black and draws the target in `PresentedRect`;
- `AfterRenderPipeline`, a hook of the game (`RenderToTextureDemo` draws its thumbnail there, through `Demo.PostDraw`);
- components with `DrawOrder` at or after `MeshComponent`, which draw after all views, in window coordinates;
- the window-level UI, last, on its own surface.

The order of the two component groups is fixed by `DrawOrder` (`CasaEngineGame.Draw` sorts `Components` each frame). The order of the views is the list order, split in render targets first; nothing sorts by camera or priority.

## Data flows

**Camera to matrices.** The transform of the camera component → `WorldMatrixNoScale` → `ViewMatrix` (inverse, recomputed when the matrix differs from the last one used; `Camera2dComponent` snaps x and y to the texel grid when `PixelSnap`) and `ProjectionMatrix` (recomputed when the flag is set by the viewport size, field of view, offset, scale, zoom or depth range) → `RenderFrameFactory.From(view.Camera, surface viewport, ...)` (3D pipeline). With a shake (`CameraShakeSystem`, `Scene/CameraShakes/`), `ViewMatrix` is that inverse followed by the inverse of the summed offset, and the frame has the eye of this view; it also carries the view and the eye without the shake (`UnshakenView`, `UnshakenCameraPosition`), which `CameraOccluderSystem` reads. Without a shake both are the same values, bit for bit.

**Window size to surface and camera.** `OnScreenResized(w, h)` → `GameManager.CurrentWorld.OnScreenResized` (every camera takes the window size) → one of: `TryResizeBufferedView` (one view with a `VirtualResolutionPresenter`); `ResizeSingleBackBufferView` (one back-buffer view: the layout area, or the integer-fit image of `VirtualResolutionLayout.Apply`); `ViewManager.ApplyBackBufferLayout` (several views with `AutoLayoutMode`); the active camera alone (otherwise) → `OnViewsResized` for the game → every view is invalidated.

**Screen point to view and ray.** `InputRouter` → `ViewManager.ScreenToView(Point)`: the capture view, else the last-added view that is enabled, visible and whose bounds contain the point. Bounds: the host's `ScreenBounds` (`IViewScreenBoundsHost`), else the `PresentedRect` of a `VirtualResolutionPresenter`, else the surface rectangle. Local point: `WindowToVirtual` for a buffered view with no host, else the point minus the bounds origin. `ViewToWorldRay(view, local)` → `RayHelper.CalculateRayFromScreenCoordinate(local, projection, view, camera viewport)`.

### Virtual resolution

> **PSX imitation:** `IntegerFit` and `BufferedIntegerFit` reproduce a PlayStation hardware behaviour (a fixed-size picture, as the original game showed, enlarged by a whole factor with point sampling and centred in black bands). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S03.

`VirtualResolutionSettings` (project, or the world block composed by `WorldVirtualResolutionState`: size and mode of the world, `ScaleUI` of the project) → `IntegerFit`: `VirtualResolutionLayout.Compute` gives the factor `k` and the cropped image rectangle, which becomes the `BackBufferSurface` rectangle, and the camera gets that size and `Zoom = k`. Buffered modes: `ComputePresentation` gives the `PresentedRect`; the view renders into a `RenderTargetSurface`; the presenter draws it, with point sampling for `BufferedIntegerFit` and `NativeFit`, linear for `BufferedFit`. `ComputeFill` is used by the UI (ADR-0278) to place a screen that fills the view in design pixels.

### Camera track

`.cameratrack` JSON → `CameraTrackAssetLoader` → `CameraTrackAsset` (validated, immutable keys) → `CameraTrackComponent.ApplyFrame(frame)` → local position and orientation, `FieldOfView`, near and far planes of the camera. The frame comes from the clock `VideoSpriteComponent.FrameChanged`, or from the elapsed time and the frame rate of the track.

## Memory and ownership

- `ViewManager` holds the views and the id index; it creates and holds the `UIView` of each view through `CasaEngineGame`. It never disposes a surface, a host or a presenter.
- `RenderTargetSurface` owns its `RenderTarget2D`. With a pool (the one passed to it, else `RenderTargetPool.Shared`), the target is acquired from it and released to it on resize and on `Dispose`; without a pool, it is created and disposed directly. `CasaEngineGame.Initialize` creates the game pool and assigns it to `RuntimeContext.RenderTargetPool` and to the static `RenderTargetPool.Shared`.
- `RenderTargetPool` keeps a list of free targets per key and hands out the most recently released first; `Trim`, `TrimFree` and `DisposeAll` dispose the free targets. Outside the tests, the only caller found for `TrimFree` is `HdrTargetEviction` (HDR targets). At run time `CasaEngineGame.Update` calls `ReleaseIdle`, which disposes the targets free for more than five seconds ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)); closing disposes the others: `CasaEngineGame.Dispose(bool)` calls `DisposeAll` after the render pipeline, and `GameEditor.Dispose(bool)` does it for the hosted runtime (ADR-0244). A target given back is not reset: the next `Acquire` of its key returns it as it is.
- `VirtualResolutionPresenter` owns the surface it was given and its `SpriteBatch` (created at the first `Present`); `Dispose` releases both. The default view creates it; the removal of the view disposes it.
- `RenderTargetHost` owns its surface and disposes it on `Dispose`; `BackBufferHost` owns a `BackBufferSurface`. The editor hosts own their surfaces.
- `CameraTrackComponent` holds an `AssetHandle<CameraTrackAsset>` from `InitializeWithWorld` until `Detach` or `Dispose`.
- `DebugOverlay` is created by `CasaEngineGame.Initialize` and kept by `RenderPipeline.DebugOverlay`; it creates a 1x1 `Texture2D` that nothing disposes (D7). `DebugOverlay` keeps the text of each view in a `ConditionalWeakTable` and rebuilds it every half second.
- `RenderView` allocates its post-UI overlay lists on the first registration (capacity 4); `PostUIOverlays` returns an empty shared array until then.
- `GraphicsStateGuard` is a `readonly struct`; `GraphicsStateSnapshot` is captured by value and holds the array returned by `GetRenderTargets()`.
- `ViewManager.ApplyBackBufferLayout` allocates a list and the rectangles on each call (resize only).

## Threading

No thread, task or lock is used in the files of this system. `ViewId.Next` uses `Interlocked.Increment`. All the view types are meant to be used from the game thread that owns the `GraphicsDevice`. The editor hosts were not read for their threading.

## Events

| Event | Declared in | Raised when | Subscribers found |
|---|---|---|---|
| `ViewManager.ViewAdded`, `ViewRemoved` | `ViewManager` | a view is registered or removed (`Clear` raises `ViewRemoved` for each) | `CasaEngineGame` (UI runtime), `GameManager` (player view assignment) |
| `ViewManager.ViewResized` | `ViewManager` | a host raises `Resized` | none found with `rg` |
| `ViewManager.ViewInvalidated` | `ViewManager` | a view's `Invalidate()` is called | none found with `rg` |
| `RenderView.Invalidated` | `RenderView` | `Invalidate()` | `ViewManager` |
| `IViewHost.Resized`, `Closed` | `IViewHost` | the host changes size or is closed or disposed | `ViewManager` (`OnHostResized`, `OnHostClosed`) |
| `World.CameraDeactivated` (internal) | `World` | `CameraComponent.OnDisable` | `GameManager.OnCameraDeactivated` |
| `Window.ClientSizeChanged`, `GraphicsDevice.DeviceReset` | MonoGame | window resize, device reset | `CasaEngineGame` |
| `VideoSpriteComponent.FrameChanged` | `VideoSpriteComponent` | the picture of the video changes | `CameraTrackComponent` while it plays |

## Serialization

- `CameraComponent.Load` reads `viewport` (`x`, `y`, `w`, `h`, `min_depth`, `max_depth`); `PerspectiveCameraComponent.Load` adds `fieldOfView`; `Camera2dComponent.Load` adds `zoom` and `pixel_snap`; `OrbitCameraComponent.Load` reads `target`, `distance`, `yaw`, `pitch`; `Follow2dCameraComponent.Load` reads the optional `limits`; properties marked `[SerializedProperty]` use their key (`picture_offset`, `picture_scale`, `target_entity_name`, `dead_zone`, `track`, `clock`). `UpAxis` of the orbit is not serialized.
- The writer is in `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (`SaveCameraComponent`, `SavePerspectiveCameraComponent`, `SaveCamera2dComponent`, `SaveOrbitCameraComponent`, `SaveFollow2dCameraComponent`). It writes `viewport` from `CameraComponent.AuthoredViewport`: the position and size of the file, or, for a camera without them, the ones it first got from the window, with the current depth range. The view distance, `max_depth - min_depth`, is computed at load and not written ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)). The camera data written is not versioned.
- `CameraTrackAsset` JSON: `frame_rate`, `interpolation`, `keys`; documented in [camera-behaviour-components.md](../engine/camera-behaviour-components.md#the-cameratrack-asset).
- Project and world virtual resolution: `VirtualResolution` of the project file and `virtual_resolution` of a world (`WorldVirtualResolutionReader.Key`); see [rendering-2d-3d-spaces.md](../engine/rendering-2d-3d-spaces.md).
- Views are not serialized. The editor can store the state of its own viewport camera (`EditorViewportViewStateSerializer`); that belongs to the editor tooling.

## Asset pipeline

- Cameras are components of the world asset (`.world`, `.entity`): loaded with the entity.
- A camera track is an asset of type `cameratrack` in the asset catalog (`Constants.FileNameExtensions.CameraTrack`). `CameraTrackComponent.InitializeWithWorld` resolves `track` by id or name in `AssetCatalog`, checks the type, and acquires it with `AssetContentManager.Acquire<CameraTrackAsset>` (loader `CameraTrackAssetLoader`).
- Views, surfaces and presenters are not assets.

## Errors

- Camera data: every camera key is read with `ReadOptional` (ADR-0500): a missing or wrong value keeps the default and is warned about with the component, entity and key. A `zoom` under `Camera2dComponent.MinimumZoom`, and a `fieldOfView` that is 0 or less or at least pi, are warned about too. A depth range that is invalid when the camera joins a world is replaced by 1..1000 with a warning.
- Camera track: `CameraTrackAsset` refuses any invalid field with an `InvalidDataException` that names the asset, the key and the field; `CameraTrackComponent.InitializeWithWorld` throws an `InvalidDataException` naming the component, the field and the value; `Play` logs an error when the clock or the camera is missing, and throws `InvalidOperationException` when the track is not loaded.
- Views: `ViewManager` methods throw `ArgumentNullException` on a null view. `SetActive` does not check registration (D9). `RenderTargetPool.Acquire` throws `ObjectDisposedException` on a disposed pool.
- Layout: `SplitScreenLayout.Compute` clamps the count to 1..4; `ApplyBackBufferLayout` refuses more than four back-buffer views with an `InvalidOperationException` before it moves any view. `VirtualResolutionLayout.Compute` and `ComputePresentation` throw `ArgumentOutOfRangeException` for a size of 0 or less. A layout area that is not the whole window with a virtual resolution throws `InvalidOperationException` (`VirtualResolutionRuntime.ThrowIfLayoutAreaIsNotTheWindow`).
- Rebinding: a view whose camera is inactive in a world with no active camera keeps its camera and logs a warning; a view moved is logged at information level.
- `CasaEngineGame.Draw` catches every exception of the frame and logs it (`Logs.WriteException`), so an exception inside the pipeline does not stop the game.

## Extension points

- `IViewRenderPipeline` (and `IScenePhaseViewPipeline` for the HDR path): assigned to `RenderView.Pipeline`; null means `DefaultViewPipeline`. The editor has an implementation, `OverlayViewPipeline` (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`), which was not read beyond its declaration.
- `IViewPresenter`: assigned to `RenderView.Presenter`.
- `IViewHost` (and `IViewScreenBoundsHost` for the screen bounds): assigned to `RenderView.Host`, then `ViewManager.HookViewHost` when set after `Add`.
- `IRenderSurface`: a new surface type.
- `IUICompositionService`: assigned to `RenderView.UICompositionService` (`CasaEngineGame.DefaultUICompositionService` otherwise). `IPostUIOverlay` through `RenderView.RegisterPostUIOverlay`.
- `IRuntimeViewBootstrapper` (`CasaEngineGame.RuntimeViewBootstrapper`) decides which views a loaded world gets; the game sets `DefaultRuntimeViewBootstrapper.Instance`.
- A new camera: derive from `CameraComponent` (`ComputeViewMatrix`, `ComputeProjectionMatrix`, `SetPositionAndTarget`, `IsViewOutOfDate`); a component type is found by its name when a world loads (`ElementFactory.LoadComponent`: a name no loaded assembly declares is logged and the node is kept as an `UnresolvedComponent`, ADR-0119; "Unknown type" is thrown only by `ElementFactory.Load`). A new behaviour: derive from `EntityComponent` and write the transform of `Owner.GetComponent<CameraComponent>()`, as the three existing ones do.
- `RenderPipeline.BeforeViewRender` and `AfterRenderPipeline` (a virtual method of the game) for per-view and post-pipeline work.

## Performance constraints

- Hot paths here: `ViewManager.ScreenToView` (each pointer event), `ViewMatrix` and `ProjectionMatrix` reads, `RenderPipeline.Render`, `DefaultUICompositionService.Compose`, the presenters, `DebugOverlay.Draw`.
- Followed (AGENTS.md section 9.3): the camera view cache compares two matrices without allocating; `CameraTrackAsset.TrySample` and `CameraTrackComponent.Update` allocate nothing; `Follow2dCameraComponent.ResolveTarget` indexes the entity list with a `for` loop; `ActiveCameraSearch` allocates nothing and runs only when a camera went inactive; `PixelPerfectDiagnostics` returns cached strings; `VirtualResolutionPresenter.Present` allocates nothing and restores the states it changes; `DefaultUICompositionService.Compose` loops with `for`; `RenderView.PostUIOverlays` never allocates.
- Broken or unchecked: `DebugOverlay.Draw` builds its list and strings only at a refresh, twice a second (measured: nothing between two refreshes); `ViewManager.SynchronizeHostStates` uses `FirstOrDefault` with a method group when the active view stops being presented, and runs on each `ScreenToView` (D10); `ViewportCameraState.ApplyTo` poses the camera five times (D11); `RenderPipeline.Render` builds the view order with `Where`/`Concat` and a lambda and the distinct worlds with `Select`/`Distinct` in each frame (noted by the review as a point for the 3D pipeline system); `GraphicsStateGuard` reads the render targets for each view and each overlay (D14, whether `GetRenderTargets` allocates was not verified); `RenderTargetPool` keeps targets of every size a view took (D6).
- The pool and the surfaces avoid allocation of GPU memory during a docking resize: a view that changes size several times in one frame recreates its target once (`RequestResize` then `ApplyPendingResize`).

## Patterns in use

- **Per-view strategy objects.** `IViewRenderPipeline`, `IViewPresenter`, `IUICompositionService`, `IViewHost` and `IRenderSurface` are plugged into a `RenderView`; defaults exist for the pipeline and the UI composition.
- **Registry with stable ids.** `ViewManager` (list plus `Dictionary<ViewId, RenderView>`).
- **Behaviour components posing a simple camera** (ADR-0148): the camera is passive, orbit, follow and track write its transform.
- **Lazy dirty flags.** `_needToComputeViewMatrix`, `_needToComputeProjectionMatrix`, `IsViewOutOfDate`; `RenderView.IsDirty`; the debounced resize of `RenderTargetSurface`.
- **Pooling.** `RenderTargetPool`.
- **Pure layout functions.** `SplitScreenLayout`, `VirtualResolutionLayout`: no device, no state.
- **RAII state guard.** `GraphicsStateGuard`.
- Duplicates found by the review, stated as facts ([the review](../audits/retrodoc-review-cameras-and-views.md)):
  - X1: four places look up an entity by name in `world.Entities` with small differences (two camera components, the cutscene factory, the steering component).
  - X2: the fit of an image in a rectangle with bands is computed in two places (`VirtualResolutionLayout.ComputePresentation`, `ViewBackgroundRendererComponent.Flush`).
  - X4: three places save and restore GPU state by hand next to `GraphicsStateGuard`.
  - X5: the yaw and pitch convention is written twice (`OrbitCameraComponent.ComputeOrientation`, `ViewportCameraNavigation.ComputeForward`).
  - X6: the selection of back-buffer views is repeated in `ViewManager.ApplyBackBufferLayout` and `CasaEngineGame.OnScreenResized`.
  - X7: the view matrix cache is copied in `Camera2dComponent` and `PerspectiveCameraComponent`.
  - Candidates: C1 (`ActiveCameraSearch` and `Entity.GetComponent<T>`), C2 (`RenderTargetPool` and `CasaRenderTargetPool`), C3 (demos that lay out views by hand next to `ApplyBackBufferLayout`).

## Related ADRs

- [ADR-0048](../decisions/0048-virtual-resolution-with-integer-fit-and-black-bands.md): the integer-fit virtual resolution.
- [ADR-0054](../decisions/0054-mgui-clip-rectangles-are-local-to-the-view.md): UI clip rectangles are local to the view.
- [ADR-0070](../decisions/0070-view-layout-area-and-window-ui.md): the layout area and the window-level UI.
- [ADR-0087](../decisions/0087-a-world-declares-its-design-resolution-and-may-render-into-a-buffer.md): a world declares its resolution and may render into a buffer.
- [ADR-0499](../decisions/0499-a-dynamic-body-pose-is-written-again-after-the-step.md): cameras that follow are applied again after the physics step.
- [ADR-0089](../decisions/0089-viewport-camera-navigation-follows-unreal.md): the viewport navigation.
- [ADR-0095](../decisions/0095-3d-camera-keeps-its-vertical-field-of-view.md): the vertical field of view.
- [ADR-0105](../decisions/0105-the-linear-hdr-pipeline-renders-the-scene-into-a-pooled-hdr-target-and-tonemaps-before-the-ui.md): the HDR scene phase and the UI after it.
- [ADR-0121](../decisions/0121-editor-cameras-have-an-infinite-far-plane.md): the infinite far plane of the editor cameras.
- [ADR-0147](../decisions/0147-simple-cameras-and-behaviour-components.md), [ADR-0148](../decisions/0148-camera-behaviours-are-components-that-pose-a-simple-camera.md), [ADR-0149](../decisions/0149-the-old-camera-classes-are-removed-and-their-data-is-migrated-once.md), [ADR-0150](../decisions/0150-the-2d-camera-is-posed-by-its-transform.md): the camera model.
- [ADR-0153](../decisions/0153-a-camera-keeps-its-depth-range-when-it-joins-a-world.md): the depth range kept at world entry.
- [ADR-0169](../decisions/0169-the-perspective-camera-scales-its-picture-for-non-square-pixels.md): the picture scale.
- [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): `OnEnable` and `OnDisable`.
- [ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md): the rebinding of a view.
- [ADR-0266](../decisions/0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md): the camera track.
- [ADR-0609](../decisions/0609-a-component-follows-an-entity-by-shifting-the-picture.md): a camera follows an entity by shifting its picture.
- [ADR-0278](../decisions/0278-a-screen-may-fill-the-view-in-design-pixels.md): a screen that fills the view in design pixels.
- [ADR-0294](../decisions/0294-the-full-screen-pass-may-cover-the-whole-window.md): the window scope of the screen feedback pass.
- [ADR-0300](../decisions/0300-a-world-may-use-the-whole-window-or-render-at-the-presented-size.md): `NativeFit` and the `Window` mode.
- [ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md): a debug camera changes the viewpoint of the drawn picture only.
