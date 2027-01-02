# 2D / 3D render spaces

> **Status:** Implemented
> **Verified against:** `cdb36a13e`; the texel grid under a bone attachment against `551a0447a` + this change (tests); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`
> **Verification:** manual check missing
> **Summary:** How 2D data (tilemaps, sprites) reaches the screen: screen-space UI, orthographic `Camera2dComponent`, rotated 3D tilemaps, render-to-texture surfaces, pixel-perfect checks and virtual resolutions.
> **Code:** `Camera2dComponent`, `TileMapComponent`, `TileMapSurfaceComponent`, `PixelPerfectDiagnostics`, `VirtualResolutionLayout`, `VirtualResolutionPresenter`, `LayeredViewPipeline`, `LayeredViewTargets`

Scope of the 2026-12-23 verification pass (made at `766750000`): the sections on the 2D camera (mode 2), the pixel-perfect checklist and diagnostic, the virtual resolutions, the migration of a world that carries `Camera3dIn2dAxisComponent` and the 3D camera with no far plane were read against the code. The sections on tilemaps (modes 3 and 4) and on screen texel snap belong to other systems and were not re-read; the part on the clip of the UI in the virtual resolution section (`CasaDrawTransaction`, `XamlUIScreenBase`) was not re-read either. The other sections were not re-read by that pass. For the overall picture of views, see [cameras-and-views.md](cameras-and-views.md).

This document describes how 2D data (tilemap, sprite) reaches the screen in CasaEngine, and which mode to choose for the wanted rendering.

Decisions: see [ADR-0011](../decisions/0011-tilemap-render-spaces.md).

## Projection rule

> A tilemap is a world-space object. Its display space is decided only by the camera of the view
> (orthographic = pixel-perfect 2D, perspective = 3D object) or by an intermediate render target.
> No space or projection logic must enter `TileMapComponent` or the TileMap assets.

In practice, you do not "put a tilemap in 2D": you assign an orthographic camera to the `RenderView`. The same asset, the same
component and the same renderer serve the four modes below.

```text
TileMapData / TileSetData / TileMapComponent   data            (independent of the space)
CameraComponent                                projection      (decides the display space)
SpriteRendererComponent                        interpretation  (consumes RenderFrame)
RenderPipeline / RenderView                    order of the passes
```

---

## Mode 1 — Screen-space 2D (UI / HUD)

`Renderer2DComponent` and MGUI draw in screen coordinates (pixels, `ZOrder` from 0 to 1), with no scene view/projection
matrix.

The queue of `Renderer2DComponent` is a screen-space layer of each view (ADR-0391): the composition of the view draws it at `Renderer2DComponent.ScreenLayerOrder`, 200 by default, above the screen effect veil (100) and under the interface (`RenderView.InterfaceOrder`, 1000). See [screen-effects.md](screen-effects.md) §3.1.

Reserved for the UI and the HUD. **Do not route a tilemap there**: the map would lose culling, static chunks, depth per layer
and its coexistence with the entities of the world.

---

## Mode 2 — World-space 2D pixel-perfect

The nominal mode of a 2D game. The view uses `Camera2dComponent`
([Camera2dComponent.cs](../../CasaEngine/Framework/Scene/Entities/Components/Camera2dComponent.cs)):
world units are pixels, +Y points up, the camera looks along −Z.

The camera is posed by the transform of its component (ADR-0150): its view is the inverse of
`WorldMatrixNoScale`, parents included. A component created in code starts at `LocalPosition = (0, 0, DefaultDistance)`
(`DefaultDistance` = 500); `CentreOn(point)` writes the local position `(point.X, point.Y, point.Z + 500)` (a world
position only without a parent) and does not change the orientation. A rotation turns the picture.

Properties:

- `Zoom` — magnification factor, clamped to `MinimumZoom` (`0.0001`). The orthographic volume is
  `viewport / Zoom`;
- `PixelSnap` — rounds the X and Y of the camera to the texel grid (step `1 / Zoom`) **when the view
  matrix is computed only**. The transform of the component is never modified.

Projection: `Matrix.CreateOrthographic(viewport.Width / Zoom, viewport.Height / Zoom,
viewport.MinDepth, viewport.MaxDepth)`, recomputed on resize. With the default values of
`CameraComponent.InitializeWithWorld` (near `1`, far `1000`) and a camera posed by `CentreOn` (500 in front of the point),
the useful depth window is **`[Z of the point − 500, Z of the point + 499]`**. The layer `zOffset` values
of a map in pixels fit well inside it; content outside this range is clipped.

At `Zoom = 1`, a point of the plane located at `DefaultDistance` in front of the camera projects to the same pixel as with a
perspective camera (pulled back to `z = (view height / 2) / tan(FOV / 2)`) — but **without perspective
distortion** on the layers placed at another Z, which is the decisive advantage of the mode.

```csharp
// CasaEngine.Demos/Demos/TileMapDemo.cs
var entity = new Entity();
var camera = new Camera2dComponent();
// Posed by its transform (ADR-0150): CentreOn places the camera 500 units in front of the point.
camera.CentreOn(new Vector3(game.Window.ClientBounds.Size.X / 2f,
                            game.Window.ClientBounds.Size.Y / 2f,
                            0.0f));
entity.AddComponent(camera);
entity.Initialize();
game.GameManager.CurrentWorld.AddEntity(entity);
```

---

## Mode 3 — World-space 3D (orientable tilemap)

Under a perspective camera, the tilemap is a full 3D object: it can lie on the ground, stand as a wall, be turned freely.
`TileMapComponent.Draw` chooses its path **once per draw** according to `IsAxisAlignedWorldMatrix(WorldMatrixWithScale)` (6
comparisons on the off-diagonal terms).

- **Axis-aligned fast path** — world matrix without rotation and with positive axes: position/scale arithmetic and culling by tile
  range with `TryGetVisibleTileRange`. The position and the scale are the translation and the diagonal of the world matrix, not
  `Position` and `Scale`: `Scale` keeps the sign of the mirrors of the parent chain, which a half turn cancels in the picture.
- **Rotation path** — the local geometry of the chunks is transformed by the full world matrix; culling is done chunk by chunk,
  world `BoundingBox` against a reused `BoundingFrustum` (a single instance, reassigned on each draw).

### Semantics of the layer `zOffset`

The layer Z is a local depth, scaled by the Z scale of the map on both paths:

| Path | Application of the layer Z |
| --- | --- |
| axis-aligned | `worldZ = position.Z + layerZ * world Z scale` — **local depth, therefore scaled** |
| rotation | `Matrix.CreateTranslation(0, 0, layerZ) * worldMatrix` — **local space, therefore scaled** |

`layerZ` is `zOffset`, to which the depth offset of the render pass (`RenderPassDepthOffset.DeriveDepthOffset`) is added for
a layer that carries depth metadata, stays in static chunks and is not sorted dynamically
(`TileMapComponent.GetLayerRenderZOffset`).

With a scale of 0.05 on Z (`LocalScale = 0.05`, the case of
`TileMap3dDemo`), a `zOffset` of 1 separates the layers by only 0.05 world unit: risk of
z-fighting. Work around it by increasing the `zOffset` values of the asset or the scale of the component.

### Sorting of dynamic tiles

`SpriteRendererComponent` sorts dynamic sprites by an explicit sort key when they carry one, otherwise by
world `WorldMatrix.Translation.Z` (then `DrawOrder`, ADR-0131), which is
**not correlated with the camera depth once the map is rotated** (a map on the ground has all its
quads at a nearly constant world Z). This has no consequence when opaque — the depth buffer decides — but ordering
artefacts are possible on tiles that are really alpha-blended. The static path (indexed
batches) is not concerned.

### Collisions

The collision bodies follow the full world transform: the centre of the tile, expressed in local
pixels, is transformed by `WorldMatrixWithScale`, the orientation coming from
`WorldMatrixNoScale`, or, under a parent with a negative scale, from the axes of the drawn matrix. The size of a box takes the map's own `LocalScale`, not the scale of its parents. The physics
debug therefore matches the rendering with a rotated or scaled map, but not under a scaled parent: the boxes are
at the drawn centres without the drawn size ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).

```csharp
// CasaEngine.Demos/Demos/TileMap3dDemo.cs — the same map laid on the ground, then stood up as a wall
var groundTileMap = new TileMapComponent();
groundEntity.RootComponent = groundTileMap;
groundTileMap.TileMapData = tileMapData;
groundTileMap.LocalScale = new Vector3(MapScale);
groundTileMap.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);

var wallTileMap = new TileMapComponent();
wallEntity.RootComponent = wallTileMap;
wallTileMap.TileMapData = tileMapData;
wallTileMap.LocalScale = new Vector3(MapScale);
// The tile quads are single-sided (normal towards local +Z, CullCounterClockwise):
// +90° around Y turns this normal towards world +X, facing the default camera.
wallTileMap.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
```

---

## Mode 4 — Render-to-texture (`TileMapSurfaceComponent`)

To mix a pixel-perfect 2D map with a 3D scene (arcade screen, minimap, in-game display), the map is painted offscreen in its
natural orthographic space, and it is the *resulting texture* that lives in 3D.

`TileMapSurfaceComponent`
([TileMapSurfaceComponent.cs](../../CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs))
follows the exact model of `WorldUIComponent`: it is **not** a `SceneComponent`, it is neither
attached to an entity nor serialized. It is an `IDisposable` object registered on the world through
`World.RegisterTileMapSurface` / `UnregisterTileMapSurface`; its pass is triggered by
`World.DrawTileMapSurfacesToTextures()`, called in `RenderPipeline.Render` right next to
`DrawWorldUIToTextures()`, therefore before the world pass. `World.Clear()` disposes the surfaces.

Course of the pass: `GraphicsStateGuard` → `Surface.Apply` → clear → installation of an orthographic
`RenderFrame` framing the map (`World.SetCurrentRenderFrame`, restored in a `finally`) →
`TileMapComponent.DrawTileMap()` → `SpriteRendererComponent.Flush(in frame)` (the flush also empties the
queues so as not to poison the world pass).

Size of the render target: size of the map in pixels × `Zoom` (integer, ≥ 1), reduced uniformly
beyond `MaximumSurfaceSize` (4096).

### Opt-in and counters

`TileMapComponent.SkipMainPassDraw` (runtime bool, not serialized, copied by the copy constructor)
makes `Draw` return immediately: the map is no longer drawn in the world pass. The surface
calls `DrawTileMap()`, which ignores the flag.

Beware of the counters: when `SkipMainPassDraw` is active, `Draw` returns **before** the reset of the
counters, so `LastVisitedTileCount`, `LastDrawnTileCount` and `LastStaticBatch*` describe the
last offscreen pass, not the world pass (frozen values on a static map).

### Invalidation

The surface repaints only when needed. `ShouldRedraw` predicate: never rendered, explicit `Invalidate()`,
animated tiles present, dirty autotiles, or `TileMapComponent.TileRevision` different from
the last rendered one. A static map already rendered costs **one integer comparison per frame and
zero GPU work**.

`TileRevision` is incremented only by mutations that go through the component (`SetTileReference`
and the like, autotile refresh in `Update`, `InitializeWithWorld`).

> **Limitation** — a direct write on the asset (`TileMapData.SetTile*`) bypasses the component:
> the chunks are not invalidated and the surface stays on its last rendering. Call
> `TileMapSurfaceComponent.Invalidate()` explicitly in that case.

> **Framing** — for a world matrix without rotation, its axes following the world ones or going against them (mirror, half
> turn), the orthographic frame is built from its translation and diagonal and the texture has the size of the map; the layers
> keep their order, the camera taking the other side when the depth axis of the map is turned away. For a
> turned map the frame is the box of its four corners, extended to the depth offsets of its layers, and the texture takes the size of that box, in map pixels.
> A map seen edge on (laid on the ground, for example) has a flat box and leaves the texture empty. A map with a rotation
> or an axis against the world takes the world matrix path in the pass, which draws sorted overlay tiles only for a map without rotation.

The consumer must set `SamplerState.PointClamp` on its material: the surface exposes only the
texture, the sampling policy belongs to the material.

```csharp
// CasaEngine.Demos/Demos/TileMapSurfaceScreenDemo.cs
var tileMapComponent = new TileMapComponent
{
    TileMapData = tileMapData,
    SkipMainPassDraw = true,
};

var screenMaterial = new UnlitTextureMaterial
{
    Tint = Color.White,
    Alpha = 1.0f,
    SamplerState = SamplerState.PointClamp,
};

_tileMapSurface = new TileMapSurfaceComponent(game.GraphicsDevice, tileMapComponent)
{
    ClearColor = Color.Black,
};
_tileMapSurface.BindToMaterial(screenMaterial);
world.RegisterTileMapSurface(_tileMapSurface);
```

`Clean()` must unregister, then dispose the surface.

---

## Pixel-perfect checklist

For a tileset texel to cover exactly one screen pixel:

1. `Camera2dComponent` on the view (never a perspective camera);
2. `PixelSnap = true`;
3. integer `Zoom` (×1, ×2, ×3…) — with a virtual resolution, the engine sets it (see below);
4. `RenderView.ResolutionScale = 1`;
5. `SamplerState.PointClamp` on the materials that display tile textures.

### Diagnostic

`PixelPerfectDiagnostics`
([PixelPerfectDiagnostics.cs](../../CasaEngine/Framework/Rendering/PixelPerfectDiagnostics.cs))
evaluates the contract and returns a `PixelPerfectDegradation` (`ResolutionScale`, `NonIntegerZoom`).

- `RenderPipeline` calls `WarnOnce(view)`: a warning is logged **once per view**
  (flag `RenderView.PixelPerfectWarningLogged`), never per frame.
- `DebugOverlay` adds a line `PixelPerfect: OK` / `PixelPerfect: degraded (reason)` when the
  camera of the view is a `Camera2dComponent`. The strings of this line are precomposed constants (`PixelPerfectDiagnostics.DescribeOverlayLine`).

> Limit, D12 (open question): the diagnostic reads the zoom and the resolution scale only and ignores the presentation of the view, so a `BufferedFit` view shown at a non-integer factor can report `PixelPerfect: OK`; after a warning it is not raised again for that view. See [the review](../audits/retrodoc-review-cameras-and-views.md).

> Note: the diagnostic applies only to cameras with `PixelSnap` active. A `Camera2dComponent`
> with `PixelSnap = false` therefore displays `PixelPerfect: OK` in the overlay — the line says "the
> contract is not broken", not "the image is snapped".

---

## Integer-fit virtual resolution

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (a fixed-size picture, as the original game showed, enlarged by a whole factor with point sampling and centred in black bands). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S03.

A 2D game with a fixed logical picture (for example 320 × 240) declares it in the project file:

```json
"VirtualResolution": { "Width": 320, "Height": 240, "Mode": "IntegerFit" }
```

(`ProjectSettings.VirtualResolution`, `VirtualResolutionSettings`). Setting absent: the single view covers the whole window,
as before. The editor (external view management) never applies this setting.

With the setting, outside the editor, the engine computes `VirtualResolutionLayout.Compute(window, resolution)`:

- `k = max(1, floor(min(W / width, H / height)))`;
- the image is `width·k × height·k`, centred with offsets rounded down, then cropped by the window (a window
  smaller than the image shows its centre at scale 1);
- 1280 × 960 → ×4 with no band; 1920 × 1080 → ×4, image (320, 60, 1280, 960); 1280 × 944 → ×3, image (160, 112, 960, 720).

What it does with it (`DefaultRuntimeViewBootstrapper.CreateDefaultView`, `CasaEngineGame.OnScreenResized`):

- the `ViewportRect` of the single view = the rectangle of the image;
- its `Camera2dComponent` receives `Zoom = k` **and a viewport of the size of the cropped rectangle**, set after
  `World.OnScreenResized` (which sized every camera to the window): without this, the `viewport / Zoom` projection
  would be computed on the whole window and the image would be squashed. The camera frames exactly
  `width × height` world units;
- the engine subscribes to `Window.ClientSizeChanged`: a user resize only changes the
  back buffer (it does not reset the device), so the layout is redone at each change. A window
  reduced to nothing keeps the last layout;
- when the image does not cover the window, the whole back buffer is cleared to black before the views, at each frame;
- the game no longer sets the zoom of the camera: the engine owns it.

Content in world units (backgrounds, cellular layers, fades) is sized by the view of the camera and does not change.
The MGUI interface is local to the view, clips included: the draw transaction of MGUI shifts each clip rectangle by the origin of the
view when it writes it into the scissor of the device (in absolute pixels of the buffer) and brings it back when reading it, and the scissor of the
device is reset to the whole buffer at each `ClientSizeChanged` (ADR-0054); a XAML screen that places its window from the bounds of its desktop
recomputes them in `XamlUIScreenBase.OnScreenBoundsChanged(Rectangle)`, called by `UIRoot.Update` (through
`ScreenStack.NotifyScreenBounds`, screens frozen under a modal included) when these bounds change.

Limits: `IntegerFit` draws straight into the viewport of the back buffer (no render target); the modes that go through a
target are described below; the subscription to `ClientSizeChanged` and the clearing of the bands need a
graphics device and are checked in a running game. Decisions: see ADR-0048, ADR-0054.

## Per-world resolution and rendering into a buffer (ADR-0087)

A world can declare its own virtual resolution in its `.world`. Without this block, the one of the project applies:

```json
"virtual_resolution": { "width": 200, "height": 150, "mode": "BufferedFit" }
```

`mode` is optional (`IntegerFit` by default). The `Mode` of the project accepts the same values. The `ScaleUI` of a world that
has a block comes from the project, false if the project has no `VirtualResolution`. The resolution is fixed when the world is loaded,
when its views are rebuilt (`WorldVirtualResolutionState`); the window never changes size.

| Mode | Rendering | Presentation |
|---|---|---|
| `IntegerFit` | Straight into the window, camera at zoom `k` (previous section) | Integer factor, black bands |
| `BufferedIntegerFit` | Into a target of the virtual size, camera at zoom 1 | Integer factor `k`, nearest sampling, black bands |
| `BufferedFit` | Into a target of the virtual size, camera at zoom 1 | Factor `min(W / width, H / height)`, size rounded down, linear sampling, black bands |
| `NativeFit` | Into a target of the size of the presented image, in window pixels, which follows the window; camera at that size | Image of `BufferedFit`, copied 1:1 (nearest), black bands (ADR-0300) |
| `LayeredIntegerFit` | 2D layers into a target of the virtual size, 3D passes into a target of the size of the presented image that follows the window; perspective camera at that size | Image of `BufferedIntegerFit`, copied 1:1, black bands (ADR-0333, see "2D layers at the virtual size, 3D at the native size" below); `.world` only |

A world can also override the resolution of the project: `"virtual_resolution": { "mode": "Window" }`, with no size. It then has
no active resolution, its view takes the whole window and follows its resizes (ADR-0300).

For the buffer modes (`DefaultRuntimeViewBootstrapper.CreateDefaultView`, `VirtualResolutionPresenter`):

- the view renders into a `RenderTargetSurface` of the virtual size (of the presented image in `NativeFit`, resized with
  the window), with no `Host`; its MGUI screens and the screen fade are drawn into it, and binding the target sets the scissor of the
  device to its bounds. Their bounds are those of the target: at scale 1 in `BufferedIntegerFit` and `BufferedFit`;
  in `NativeFit`, a data-driven screen of a `ScaleUI` project takes the integer factor of the target for its design resolution,
  placed from the top left corner (`DataDrivenScreen.ApplyDesignScale`: 4 for 320 x 240 in a target
  of 1440 x 1080, i.e. 1280 x 960), and without `ScaleUI` it is drawn 1:1 in pixels of the target;
- `VirtualResolutionPresenter` clears the whole back buffer to black, then draws the target in `PresentedRect`
  (`VirtualResolutionLayout.ComputePresentation`, not cropped by the window). It allocates nothing per frame and puts back the states
  it changes;
- at each resize, after `World.OnScreenResized`, the camera goes back to the viewport of the target at zoom 1; only the
  presented rectangle changes, and the target with it in `NativeFit`;
- `PresentedRect` is the single source of the pointer: `ViewManager.ScreenToView`, `InputRouter` and `ViewRenderHost` find the
  view in the whole image and give positions in pixels of the target (`WindowToVirtual`); a point in a band has no
  view;
- the default view owns its target: it is released when the view is removed, for example when the world changes.

Example: `Projects/BufferedResolutionSample`. `BufferedIntegerFit` at `k` gives the same pixels as `IntegerFit` at `k` for
content on whole virtual pixels (`BufferedPresentationGpuTests`).

Limits: `BufferedFit` is smoothed, so not pixel-exact; the components drawn after the pipeline (`Line3d`,
`PhysicsDebug`, `Axis`) stay in window coordinates, over the presented image; the editor ignores the block of the world
like the setting of the project, and does not show it in the inspector yet; the effect of shadows on a buffer view is not
checked; Fill and Stretch modes and the colour of the bands are still postponed. Decision: see ADR-0087, ADR-0300.

---

## Migrating a world that carries `Camera3dIn2dAxisComponent`

`Camera3dIn2dAxisComponent` no longer exists in the engine; `Camera2dComponent` replaces it (ADR-0011). A serialized
world that still carries `"type": "Camera3dIn2dAxisComponent"` still loads: `ElementFactory.LoadComponent` logs the unknown type
and keeps the node as an unresolved component (ADR-0119), so the entity has no camera. It must be migrated by hand: replace the `type` and the `name` with
`Camera2dComponent`, remove `fieldOfView`, add the keys that `Camera2dComponent.Load` reads, and write the position of the
camera in `coordinates`: the point to centre on, pulled back by 500 in z (ADR-0150).

```json
"zoom": 1.0,
"pixel_snap": false
```

`Camera2dComponent.Load` no longer reads a `target` key (ADR-0150). A world that still carries it opens, the key is reported
in the log (`Logs.WriteError`), and the camera takes its saved transform. To migrate it: write
(target.x, target.y, target.z + 500) in `coordinates.position` of the camera, then remove `target`.

The X/Y framing is equivalent to `Zoom = 1`; only the depth window changes (see mode 2).

---

## 3D camera with no far plane (editor)

The 3D cameras of the editor (edit camera of the world view, previews of model, material, sprite,
particles and animation clip) have no far plane: `EditorCameraFactory` gives them
`FarPlane = float.PositiveInfinity` (ADR-0121). It also gives them the near plane of the
`camera_3d.near_plane` preference (0.1 by default, see [editor-preferences.md](../editor/editor-preferences.md)) instead of
the default 1 of `CameraComponent`, so that an object is not cut when the camera comes near it.

- **Projection**: `Matrix.CreatePerspectiveFieldOfView(…, near, +∞)` gives the exact infinite-far perspective
  (`M33 = M34 = -1`, `M43 = -near`). The depth precision depends on the near plane; within the first 1,000
  units, it is that of a far plane of 1,000 with the same near plane. With the near plane at 0.1, the depth step at a
  given distance is ten times that of a near plane at 1: two almost coplanar surfaces far away can flicker.
- **What reads the depth of the viewport of the camera** (`MinDepth`, `MaxDepth`, therefore `NearPlane`, `FarPlane`,
  `ViewDistance`): the projection and the saving of the camera. `ViewDistance` is `+∞`, and saving a scene camera with an
  infinite far plane is not supported (ADR-0121): `EditorEntityJsonSerializer.SaveCameraComponent` writes `ViewDistance` and the
  depths of the viewport as the camera holds them, with no finiteness check. The editor cameras are not saved:
  `EditorCameraFactory.CreateCameraEntity` initialises their hidden entity in the world, and no `AddEntity` call was found for
  it in `EditorViewportCameraController`, `EditorCameraPreviewView`, `WorldViewportPanel` or the factory.
- **Culling**: the frustum of `RenderFrame.ViewProjection` has an undefined (NaN) far plane, but its five other
  planes cull as before. Its far corners are not finite: the tile range of an aligned tilemap
  (`TileMapComponent.TryGetFrustumSlabBounds`) then keeps the whole range.
- **Picking rays**: `RayHelper.CalculateRayFromScreenCoordinate` (and `GizmoRay.FromScreen` for the gizmo)
  unprojects the clip depths 0 and 0.5 in view space, then moves the origin and the direction to world space. The
  ray reads only the position and the size of the viewport (D13, open question: `ViewManager.ViewToWorldRay` gives a view-local point and the ray also subtracts the `x` and `y` of the camera viewport read from the file, so a non-zero value there shifts it; see [the review](../audits/retrodoc-review-cameras-and-views.md)), stays defined without a far plane, and keeps its precision
  when the camera is far from the origin, in perspective as in orthographic.
- **Cubemap sky**: `SkyCubemap.fx` computes `normalize(worldPosition.xyz - EyePosition * worldPosition.w)`,
  the same direction as before for a finite projection, and defined at infinity.
- The cameras of play mode and of the runtime keep their near and far planes.

## 2D layers at the virtual size, 3D at the native size (ADR-0333)

A world whose scenery is made of low-resolution 2D layers (sprites in front of a perspective camera) and whose 3D
characters must be sharp declares `"mode": "LayeredIntegerFit"`:

```json
"virtual_resolution": { "width": 320, "height": 224, "mode": "LayeredIntegerFit" }
```

One view, one `World.Draw`, two resolutions (`LayeredViewPipeline`, plugged in by the default view):

1. the colour target of the virtual size (`LayeredViewTargets.Color`, `Depth24`) is bound and cleared; the world is drawn
   with a frame on the virtual viewport (2D sort keys and direct draws of the world in virtual pixels); the view background and
   the entries of `SpriteRendererComponent` that write depth are flushed into it;
2. the `Single` target of the virtual size (`LayeredViewTargets.Depth`, cleared to 1) receives the window depth of these
   same entries, drawn a second time with the `Depth` technique of their effect (`SpriteBatch.fx`, `PsxQuad.fx`,
   `ScreenTexelSprite.fx`: same texels kept, same texel choice);
3. a quad over the whole native target (`LayeredComposite.fx`, technique `ColourAndDepth`) copies the colour and writes the
   depth from the pixel shader (`DEPTH0`), both enlarged by the whole factor `k` with point sampling: the depth
   edges are those of the colour, in virtual pixels;
4. the other renderers are flushed into the native target with the native frame and the same projection (a perspective
   projection depends only on the width/height ratio, which the whole factor keeps): meshes, then, in place of the
   sprites, their translucent entries in one order with the transparent meshes (ADR-0571) and the particle effects (ADR-0590), and their `IgnoresDepth`
   (ADR-0034) entries, at the native resolution, then particles, 3D lines, halos and any renderer added by a project;
5. the interface is composed into the native target, above the 3D, with the screen-space layers of the view in their order, the 2D layer of `Renderer2DComponent` among them (ADR-0391); the full-screen pass (`View` and `Window` scopes) and
   the presentation are those of `NativeFit`.

A mesh behind an opaque 2D layer is hidden by it, cut on its virtual pixels; in front of a background layer, it
covers it with its native edges. `TargetWidth`, `TargetHeight`, the camera and `WindowToVirtual` are in pixels of the
native target; `VirtualResolutionPresenter.LayeredScale` gives `k`. A `ScaleUI` screen drawn at the virtual size takes
exactly `k`.

Refusals: the project setting refuses the mode (it applies in a `.world` only); a world of this mode whose
`environment.color_pipeline` asks for `LinearHdr`, SSAO or FXAA fails to load, naming the world and the key;
a camera that is not a `PerspectiveCameraComponent` fails when the view frames it. A `LinearHdr` request made at
run time (environment override of the view) is ignored, with one warning per view.

Cost per frame: two targets of the virtual size, a second draw of the 2D entries that write depth, a full quad at the
native size that writes the depth from the pixel shader; the native target is recreated at each
resize, as in `NativeFit`.

Limits: whole factor and perspective camera only; no HDR colour pipeline, no SSAO, no FXAA; the translucent
and `IgnoresDepth` entries are rasterised at the native resolution and drawn after the opaque 3D, even an
`IgnoresDepth` entry whose sort key would place it before other sprites; the static batches of the tilemaps
(`TileMapComponent`), drawn during `World.Draw`, go into the virtual colour but not into the carried-over depth,
so they do not hide the 3D; a sprite effect of a project with no `Depth` technique is reported once and its entries do not
hide the 3D; the writing of the depth from the pixel shader is measured on a single card
(`PixelDepthOutputGpuTests`), and `PerLayerResolutionGpuTests` redoes it on each test machine. Example:
`Projects/BufferedResolutionSample`, world `LayeredWorld`. Decision: see ADR-0333.

---

## Sprites snapped to the screen grid (ADR-0301)

A backdrop made of `StaticSpriteComponent` layers at different depths, each scaled to its depth to cover the same rectangle of the screen, shows one-pixel fringes at a non-integer scale: at a pixel whose centre falls on a texel edge, two layers do not choose the same texel. `"screen_texel_snap": true` on each layer makes the texel be chosen by the position of the pixel on the screen, on a common grid (`ScreenTexelGrid`, effect `ScreenTexelSprite.fx`).

```json
{ "type": "StaticSpriteComponent", "spriteDataName": "backdrop-layer-1", "screen_texel_snap": true }
```

- The grid is recomputed at each frame from the world matrix of the entry, the view, the projection and the viewport: it follows the size of the window. For a component, the chain of local matrices (quad, component, then each spatial parent: the parent component, else the bone attachment the entity names, else the root of the parent entity; a bone attachment adds its bone) is multiplied in double precision, and the view is redone in double precision from the camera of the frame (`RenderFrame.Camera`): far from the origin of the world, the view inverted in single precision shifted the grid of a layer close to the camera by a quarter of a pixel. A bone attachment that takes its rotation or its scale in world space enters as one matrix in single precision, with all that is above it ([ADR-0547](../decisions/0547-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md)).
- Origin rounded to a quarter of a pixel, texel size to 1/1024: the image can move by an eighth of a pixel.
- A sprite turned around the view axis, tilted or behind the camera has no grid: it is drawn without the snap, with a single warning.

## What not to do

```text
- Do not add space or projection logic in TileMapComponent or the TileMap assets.
- Do not route a tilemap to Renderer2DComponent / MGUI (screen-space).
- Do not route a tilemap seen edge on (laid on the ground) to TileMapSurfaceComponent.
- Do not rely on the draw counters of a map in SkipMainPassDraw to measure the world pass.
- Do not expect a pixel-perfect rendering from a perspective camera.
```

## See also

- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) — depth model of 2D between tilemap and entities.
- [../editor/editor-2d-viewport.md](../editor/editor-2d-viewport.md) — 2D mode of the editor viewport.
