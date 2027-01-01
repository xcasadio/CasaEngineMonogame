# CasaEngine MGUI backend

> **Status:** Implemented
> **Verified against:** `6ca39ee7d`; the warning of an image that does not load against `c9cd00865` + this change; the draw allocations (gradient, circle, ellipse, mask clip) against `0262ecd7d` + this change
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the engine and the editor boot MGUI through the CasaEngine-owned MonoGame backend (`CasaDesktopRuntime`, `CasaDrawTransaction`, clip and surface adapters) and what the text and desktop frame allocate.
> **Code:** `CasaEngine/Framework/UI/Backend/MonoGame/`, `CasaEngine/Framework/UI/UIRoot.cs`, `CasaEngine/Framework/UI/ViewRenderHost.cs`, `CasaEngine/Framework/UI/UIWorldProjection.cs`

The per-view UI that sits on this backend (screens, stack, update and draw order) is described in [UI screens](ui-screens.md).

## Final bootstrap

- Runtime overlay and per-view UI flow through `UIRoot`, `ViewRenderHost`, `CasaRenderSurfaceAdapter`, and `CasaMonoGameBackendBootstrap` before building `MGDesktop`.
- The editor shell boots MGUI through `CasaGameRenderHost<GameEditor>` and `CasaMonoGameBackendBootstrap` (`CasaEngine.Editor/GameEditor.cs`).
- World-space and offscreen UI use the same `UIRoot` path, with `CasaRenderSurfaceAdapter` exposing the engine render target to MGUI.

## MainRenderer parity matrix

| MainRenderer responsibility | CasaEngine equivalent | State |
| --- | --- | --- |
| Host / raw input / surface | `ViewRenderHost`, `CasaGameRenderHost`, `CasaRenderSurfaceAdapter`, `CasaBackBufferSurface` | adapted |
| GraphicsDevice / SpriteBatch / PrimitiveBatch | `CasaDesktopRuntime` | ported |
| ContentManager / FontManager / AssetProvider / TextEngine | `CasaDesktopRuntime`, `CasaUIAssetProvider`, `FontStashSharpTextEngine` wiring | adapted |
| RegisterView | `CasaDesktopRuntime` (no list of views is kept: `UnregisterView`, `Views`, `UpdateViews` and `DrawViews` were removed, ADR-0097) | adapted |
| ScrollMarker / solid color cache / circle cache | `CasaDesktopRuntime` utility texture caches | ported |
| Draw transaction | `CasaDrawTransaction` | ported |
| Rectangle / stencil / mask clipping | `CasaClipManager`, `CasaRenderTargetPool` | ported |
| Runtime bootstrap | `UIRoot` + `CasaMonoGameBackendBootstrap` | adapted |
| Editor bootstrap | `CasaEngine.Editor/GameEditor.cs` + `CasaGameRenderHost<GameEditor>` | adapted |
| World-space / offscreen surface | `UIRoot`, `WorldUIComponent`, `CasaRenderSurfaceAdapter` | adapted |

## Allocation-free text

`CasaDrawTransaction` draws a `ReadOnlySpan<char>` through the text engine without allocating (MGUI ADR-0026), like the `string` overload for the same characters. With `FontStashSharpTextEngine`, the engine the runtime and the editor wire, an `MGTextBlock` whose text changes every frame can therefore be changed, measured and drawn with zero allocation (the block is proven on MGUI's test engines, the engine overloads on a real GPU: there is no single end-to-end test of both).

Use `SetText(ReadOnlySpan<char>)` for a text that changes every frame (HUD counter, value label, telemetry), from a buffer the caller keeps:

```csharp
private readonly char[] _scoreChars = new char[16];

if (score.TryFormat(_scoreChars, out int written))
{
    scoreText.SetText(_scoreChars.AsSpan(0, written));
}
```

- Building a `string` first (`$"{score}"`, `ToString()`) allocates before MGUI is reached: keep `Text = ...` for texts that change rarely.
- Do not read `Text`, `Runs` or `Lines` of such a block in a hot path: they are built on read.
- What is covered, and the cases that still allocate (first sight of a markup value, invalid markup, `TextCharactersPerSecond`, a font change, the rest of the desktop frame), is listed in `MGUI/Docs/text-architecture.md`, section "Texte sans allocation".
- Proof on the engine side: `CasaEngine.Tests/UI/Backend/TextSpanGpuTests.cs` (real GPU; equal pixels, zero bytes per draw).

## Allocation-free desktop frame

Drawing a desktop through `CasaDrawTransaction` allocates nothing in the frame that was measured, which uses rectangle clips and no gradient fill, circle or ellipse stroke, mask clip or polygon fill (those are covered below): a window with a title bar holding an `MGStackPanel`, an `MGTextBlock` and an `MGSlider`, updated and drawn on a real GPU with `FontStashSharpTextEngine`, costs zero bytes per frame at rest and while the slider is dragged.

- The transaction keeps its scissor clip scopes and re-arms them (`ClipScope.ResetRectangle`, MGUI ADR-0027). A `ClipScope` reference must not be disposed again after the clip was released: the scope may already serve a newer clip, which the second `Dispose` would release.
- **The device is given back (MGUI ADR-0069).** `Dispose` restores the render targets, viewport, scissor rectangle and device states the caller had when the transaction was opened.
- **One transaction per runtime (ADR-0097).** `CasaDesktopRuntime` creates its `CasaDrawTransaction` once and `BeginDrawTransaction` opens it again, in the state of a new transaction, at each frame; `Dispose` closes it. One is open at a time (a second request throws `InvalidOperationException`) and a transaction is not to be used after its `Dispose`: the next request hands the same object to the next draw. The shape renderer of `CreateShapeRenderer` is created once per runtime, not once per frame. The runtime keeps no list of views (`UnregisterView`, `Views`, `UpdateViews` and `DrawViews` were removed) and the constructor of `CasaDrawTransaction` is internal. A real frame (`MGDesktop.Update()` then `MGDesktop.Draw()`, the call `UIRoot` and the editor make; `UIRoot` also calls `MGDesktop.ValidateLayout()` in `UIRoot.Draw`, just before `MGDesktop.Draw()`, after the screens and the worlds, ADR-0309 and ADR-0312) allocates 0 bytes at rest and during a drag. The desktop keeps its default draw settings instead of building them at each frame.
- Once their settings and buffers exist, the stencil clip, `SetDrawSettingsTemporary`, `SetTransformTemporary` with a transform that keeps its value, the gradient fill (`FillQuadrilateralLinearClamp`), `StrokeCircle` and `StrokeEllipse` in the Primitives context and the mask clip allocate nothing: the derived settings are kept, the outline points are written in one buffer of the shape renderer, and a mask clip reuses the object that holds what it restores. A transform whose value is new at each use still creates one `DrawSettings`.
- Still allocating, from the code: `StrokeAndFillPolygon` calls `Vertices.ToList()` when the vertices are not already an `IReadOnlyList`. `StrokeCircle` and `StrokeEllipse` in the Sprites context draw through MonoGame.Extended and were not measured. See also D5, D8 and D23 of [the review of the UI screens](../audits/retrodoc-review-ui-screens.md).
- What MGUI itself guarantees, and the controls that still allocate, is listed in `MGUI/Docs/layout-architecture.md`, section "Image du bureau sans allocation".
- Proof on the engine side: `CasaEngine.Tests/UI/Backend/DesktopFrameGpuAllocationTests.cs` (real GPU; zero bytes per frame on a kept transaction and on the real path, frozen pixel hashes, which are specific to the GPU and driver they were taken on; the failures of the transaction of the runtime are covered there too).

## World points on the desktop

The desktop of a view is the rectangle the view is drawn into, local to it (`ViewRenderHost.GetBounds`), and the 3D of the view is drawn there with its camera's view and projection matrices. `UIWorldProjection.TryProject` turns a world point into a desktop position from those matrices (ADR-0422), so a screen can place an element over a world object:

```csharp
CameraComponent camera = Root.View?.Camera; // the camera of the view that shows this screen
if (camera != null && UIWorldProjection.TryProject(camera, Window.Desktop.ValidScreenBounds, head, out Vector2 position))
{
    // position: desktop pixels, y down
}
```

- A perspective camera's `PictureOffset` and `PictureScale` are in its projection: the position follows the picture.
- It holds in every virtual resolution mode: the desktop has the size of the target the view is drawn into.
- It answers false for a point behind the camera or outside its near and far planes, and allocates nothing.
- `UIRoot.View` is the render view of a root the game created for a view, null otherwise. A view may change camera: read `View.Camera` when projecting.

## Images that do not load

`CasaUIAssetProvider` never throws from `TryLoadImage`, `TryLoadTexture` or `TryResolveImage`: the image is missing and one warning per name gives the cause, until the provider is attached to another asset manager or releases its assets.

## Build and test commands

- `dotnet build .\CasaEngine\CasaEngine.csproj -nologo -v:q`
- `dotnet build .\CasaEngine.Editor\CasaEngine.Editor.csproj -nologo -v:q`
- `dotnet build .\CasaEngine.Demos\CasaEngine.Demos.csproj -nologo -v:q`
- `dotnet build .\CasaEngine.Tests\CasaEngine.Tests.csproj -nologo`

## Current limits

`UIOverlayDemo` and `WorldSpaceUIDemo` were launched with a screenshot capture after 4 seconds and both exited with code 0; the images show the HUD window over the scene and the HUD on the world-space quad (see [UI screens](ui-screens.md)).

> **Unverified:** nothing was clicked in either demo (pause menu, dialogue, mouse projection onto the quad) and the editor was not launched, so a real editor launch path stays a human check that no file of the repository records.

- `MGUI.Core` transitively references `MGUI.MonoGame.Integration` for compatibility shims, but CasaEngine source paths do not instantiate the upstream concrete backend types on the nominal runtime, editor, or demo paths.
