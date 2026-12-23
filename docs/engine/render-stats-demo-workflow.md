# Render Stats Demo Workflow

> **Status:** Implemented
> **Verified against:** `19ac21338`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Manual checklist that validates the per-view `RenderStats` shown by `DebugOverlay` with `SplitScreenDemo` and `ViewManagerSandbox`, including build and launch commands.
> **Code:** `CasaEngine/Framework/Rendering/RenderStats.cs`, `CasaEngine/Framework/Rendering/DebugOverlay.cs`, `CasaEngine.Demos/Demos/SplitScreenDemo.cs`, `CasaEngine.Demos/Demos/ViewManagerSandbox.cs`

This document describes the reference validation workflow for the `RenderStats` shown in `DebugOverlay`. What the counters measure in the pipeline is described in [render-pipeline.md](render-pipeline.md).

## Reference demos

- `SplitScreenDemo`: quick check of the per-view overlay on two back-buffer viewports.
- `ViewManagerSandbox`: check of the overlays while views are added and removed and while `UpdateMode` changes.

## Minimal build

```powershell
dotnet build CasaEngine.Editor.MonoGame.sln -c Debug --no-restore
dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj -c Debug --no-restore
```

The first build validates the main engine. The second is needed when the demo harness changes. These commands were not run for this document: the demos were run from a copy of the output already built.

## Launch a target demo directly

The environment variable `CASAENGINE_START_DEMO` accepts either:

- a title or a fragment of a title, case-insensitive (preferred: the title is stable);
- a numeric index in the `_demos` list of `DemosGame` (unstable: it is the place of the demo in the menu tour, ADR-0090).

PowerShell example that launches `SplitScreenDemo` directly:

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Split-screen demo (2 views)'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Example with a fragment of a title:

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'Split-screen'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Optional cleanup after closing:

```powershell
Remove-Item Env:CASAENGINE_START_DEMO
```

## SplitScreenDemo checklist

Minimal expectations:

1. The window title becomes `Split-screen demo (2 views)`.
2. Each half of the screen shows a `DebugOverlay` at the top left of its viewport.
3. Each overlay shows `Cam:`, `Draws`, `FX`, `Tex`, `State`, `O`, `T` (fields `DrawCalls`, `EffectBinds`, `TextureBinds`, `StateChanges`, `OpaqueItems`, `TransparentItems` of `RenderStats`), then other lines of `DebugOverlay`.
4. The left view shows `View 1 (stats heavy)` and the right view shows `View 2 (stats light)`.
5. The camera positions shown in `Cam:` differ between the left view and the right view.
6. The counters of the two views differ, each view counting only what it draws. The first version of this checklist expected `Draws` and `O` of the left view to be strictly above those of the right view, and `T` of the right view to be 0. A capture of 2026-12-23 does not show that: the left view read `Draws: 9`, `O: 6`, `T: 3` and the right view read `Draws: 9`, `O: 8`, `T: 1` (one frame, three seconds after the start; see [render-pipeline.md](render-pipeline.md) for the capture). Only the difference between the two views and the presence of transparent items in the left view hold in that capture.

## ViewManagerSandbox checklist

Direct launch:

```powershell
Set-Location CasaEngine.Demos
$env:CASAENGINE_START_DEMO = 'ViewManager v2 Sandbox'
dotnet run --project CasaEngine.Demos.csproj -c Debug --no-build
```

Useful controls:

- `F5`: toggle the debug overlay on view 1
- `F6..F9`: cycle `UpdateMode` of views 1 to 4
- `Tab`: add a view (up to 4)
- `Backspace`: remove the last view
- `Space`: invalidate the `OnDemand` views

Points to check:

1. `F5` shows or hides the overlay with no shift outside the viewport.
2. `Tab` and `Backspace` change the number of views with no obvious leak of the `RenderTargetPool`.
3. `F6..F9` changes the displayed modes and lets you check that the stats stay scoped per view.
4. `Space` forces the refresh of the `OnDemand` views and the overlays update afterwards.

This checklist was not played on 2026-12-23: the keys and the title were read in `ViewManagerSandbox.cs`, the demo itself was not run. `manual check missing`

## Interpretation notes

- The stats are stored per `RenderView` and reset (`RenderStats.Reset`) at the start of each view render by `RenderPipeline`.
- `Draws` (`DrawCalls`) counts the draws executed by the view (render passes, `ShadowPass`, `SceneDepthPass`), one per item and not one per shader pass.
- `Tex` (`TextureBinds`) counts the texture assignments sent to the shaders (materials, `MaterialPropertyBlock`, particle renderer).
- `O` and `T` count the opaque and transparent items routed to the current view.
- `SplitScreenDemo` is deliberately asymmetric: it serves as a regression scene to check that the stats are scoped per view and not shared globally.
- `RenderStats.ClearCpuMilliseconds` is set and then zeroed by `RenderStats.Reset` in the same frame, so it always reads 0. See [the review](../audits/retrodoc-review-render-pipeline.md), D7.
