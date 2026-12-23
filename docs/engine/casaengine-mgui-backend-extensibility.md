# CasaEngine extensible MonoGame backend

> **Status:** Partial
> **Verified against:** `6ca39ee7d`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The layering of the CasaEngine-owned MonoGame UI backend: runtime, draw transaction, swappable shape renderer (optional Apos.Shapes), clip executors, explicit surface targets, asset adapters and the editor vector overlay stage.
> **Code:** `CasaEngine/Framework/UI/Backend/MonoGame/`, `CasaEngine.AposShapes/`, `CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`

Not built: [casaengine-mgui-backend-extensibility-design-notes.md](casaengine-mgui-backend-extensibility-design-notes.md).

## Target layering

The extensible UI backend keeps a single concrete MonoGame backend owned by CasaEngine and splits responsibilities into explicit layers:

1. Runtime orchestration
   - `CasaDesktopRuntime` owns host integration, per-frame input refresh and the backend composition root. `RegisterView` only checks its argument: the runtime keeps no list of views.
2. Draw orchestration
   - `CasaDrawTransaction` coordinates draw settings, batching context switches, clip requests, and render-target transitions.
3. Primitive rendering
   - `IShapeRenderer2D` hides the concrete primitive implementation.
   - The default implementation preserves the current CasaEngine behavior.
   - `CasaMonoGameBackendOptions.CreateAposShapeRendererFactory()` is meant to enable the optional `Apos.Shapes` implementation without changing MGUI code. No `.sln` or `.csproj` references `CasaEngine.AposShapes` and the factory has no caller (found by `rg`); without the assembly it throws (`CasaMonoGameBackendOptions.cs`). This is candidate C3 of [the review of the UI screens](../audits/retrodoc-review-ui-screens.md).
   - `Apos.Shapes` lives behind that contract in the optional `CasaEngine.AposShapes` backend assembly.
4. Clipping
   - Logical clip requests stay expressed through `ClipDefinition` and `ClipStrategy`.
   - Backend executors own scissor, stencil, and mask application details.
5. Surface and render-target services
   - UI surfaces keep the MGUI compatibility shim `GetRenderTarget()`.
   - CasaEngine adds an explicit surface target descriptor so backbuffer and offscreen targets are modeled without relying on an implicit `null!` convention.
6. Asset and backend adapters
   - Image and render-target bridging uses an explicit CasaEngine adapter registry.
   - No reflection-based property probing is required in the nominal path.
7. Editor vector overlay canvas
   - The dedicated `IEditorVectorCanvas` / `IVectorCanvasSession` contract was removed; no vector-canvas abstraction isolates editor overlays from MGUI today.
   - `OverlayViewPipeline` still exposes a dedicated vector overlay stage that runs before MGUI composition.
   - `NvgSharp` survives only as project references of `CasaEngine.Editor` (`NvgSharp.MonoGame`, `NvgSharp.Text.MonoGame`); no `.cs` file calls into it.

## Boundary rules

- `MGUI.Shared` and `MGUI.Core` remain free of `Apos.Shapes` and `NvgSharp` references.
- `Apos.Shapes` is only allowed in the optional `CasaEngine.AposShapes` backend implementation code.
- `NvgSharp` is only allowed in editor-facing implementation code.
- MGUI contracts remain widget/layout/input oriented and do not become a general vector API.

## Upstream legacy backend split

- The legacy upstream `MainRenderer` implementation lives in the dedicated `MGUI/MGUI.MonoGame.LegacyRenderer` project.
- `MGUI.MonoGame.Integration` keeps only the MonoGame contracts and shared text/image infrastructure needed by `MGUI.Core`, `MGUI.FontStashSharp`, and CasaEngine.
- This keeps the main CasaEngine runtime free of a direct `Apos.Shapes` dependency, so the editor path does not inherit the `MonoGame.Extended` version required by the optional Apos backend.

## Surface target model

MGUI still consumes `IUISurface.GetRenderTarget()` as a compatibility shim:

- backbuffer surfaces expose no render target through the legacy API,
- render-target surfaces expose an opaque `IUIRenderTarget` handle,
- CasaEngine backend code resolves the real surface mode through `CasaSurfaceTargetDescriptor`.

This removes semantic ambiguity from CasaEngine code while preserving the current shared MGUI contract.

## Validation matrix

### Automated

- `dotnet build CasaEngine/CasaEngine.csproj -c Debug --no-restore`
- `dotnet build CasaEngine.Editor/CasaEngine.Editor.csproj -c Debug --no-restore`
- `dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-restore`
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug --filter CasaMguiBackendOwnershipTests --no-restore`

### Manual

- `UIOverlayDemo`: nominal desktop UI rendering and clipping.
- `WorldSpaceUIDemo`: offscreen surface routing through `CasaRenderSurfaceAdapter`.
- CasaEngine editor shell: viewport overlays, gizmos, and MGUI composition order.

Not done in this pass (`manual check missing`): the editor shell check was not run. `UIOverlayDemo` and `WorldSpaceUIDemo` were launched once with a screenshot capture, and nothing was clicked, so clipping behaviour under interaction and the composition order of the editor overlays are not observed.

## Acceptance checkpoints

- Primitive rendering can be swapped without modifying `MGUI.Core`.
- Backbuffer and render-target surfaces are explicit in CasaEngine code.
- GPU state is not restored at the end of the transaction: a clip changes the scissor and the rasterizer type and restores them when it is pushed and popped, but `CasaDrawTransaction.Dispose` does not restore the device state, and the caller's `GraphicsStateGuard` does (`RenderPipeline` around each view, `CasaEngineGame` around the window UI). The earlier wording of this checkpoint, which gave the restoration to the backend services, did not match the code. Whether the transaction should restore it is an open question (see [UI screens architecture](../architecture/ui-screens.md)).