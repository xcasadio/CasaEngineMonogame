# ADR-0300: A world may use the whole window, or render at the presented size

- **Status**: Accepted
- **Date**: 2026-12-10
- **Source**: this chantier: `docs/tasks/native-resolution-tasks.md` (decisions D1 to D5, approved by the author on 2026-12-10)

## Context

ADR-0087 lets a world declare its own virtual resolution in its `.world`, and adds two buffered modes that render into a target of the virtual size. A consumer project wants a 3D scene drawn at the resolution of the window, either over the whole window or in a frame of fixed aspect ratio with bands, while the full-screen pass of ADR-0294 still covers the whole window. Facts of the code at `main` (`4ba55c6d`):

- A world without a block falls back to the project's setting (`WorldVirtualResolutionState`). No form lets a world drop a resolution the project declares. Removing the project setting is not an option for such a project: its `ScaleUI` gives data-driven screens their design resolution and drives the editor's screen preview.
- A user resize of the window resizes the views only when a virtual resolution is active (`CasaEngineGame.OnWindowClientSizeChanged`). Without one, the view and its camera keep their old size.
- The buffered modes render into a target of the virtual size. `IntegerFit` draws at native resolution, but only at a whole factor.
- The `Window` scope of the full-screen pass needs a view shown by a `VirtualResolutionPresenter` (ADR-0294).
- `WindowToVirtual` is the single conversion the view manager, the input router and the UI host use for a buffered view.

## Decision

- **D1. The `Window` mode of a world.** `"virtual_resolution": { "mode": "Window" }`, with no `width` or `height`, says the world uses the whole window, whatever the project declares. A size given with it fails at load, naming the world and the key. The project setting does not accept `Window`. The world has no active virtual resolution (`World.UsesWindowResolution`, `WorldVirtualResolutionState.UsesWindow`). Unlike a project without a setting, its view follows user resizes of the window (`VirtualResolutionRuntime.ShouldFollowUserResize`), so its view, its camera and its screens' bounds take the new size.
- **D2. The `NativeFit` mode.** A buffered mode that shows its image where `BufferedFit` does: the aspect ratio of the declared size, the largest factor that fits, black bands. The target has the size of that image in window pixels (`VirtualResolutionPresenter.TargetWidth` and `TargetHeight`) and is resized with the window in `VirtualResolutionPresenter.Resize`. The camera and the screens of the view take the size of the target. The presenter copies it 1:1 with point sampling. `WindowToVirtual` returns pixels of the target. `width` and `height` give the aspect ratio and stay the design size.
- **D3. The full-screen pass.** The `Window` scope of ADR-0294 applies to `NativeFit` unchanged: it is a view shown by a `VirtualResolutionPresenter`.
- **D4. The editor.** `EditorEntityJsonSerializer` writes `{ "mode": "Window" }` alone for a world that uses the whole window, and `NativeFit` like the other modes. A world without a block keeps its file unchanged.
- **D5. This record.** ADR-0087 and ADR-0294 are not rewritten; they point here with a "See also" line.

## Consequences

- A project can keep a virtual resolution for its 2D worlds and screens, and still draw a 3D world over the whole window (`Window`) or at native resolution in a fixed frame (`NativeFit`), with the effect of ADR-0294 over the bands.
- `NativeFit` costs one full-image copy per frame, as the other buffered modes do, and one target recreation per window resize.
- A screen in a `NativeFit` view gets the target's bounds, which follow the window. A screen placed once at its creation, and not on a bounds change, does not follow a resize. A data-driven screen of a project with `ScaleUI` takes the whole factor of the target for its design resolution, from the top-left corner (`DataDrivenScreen.ApplyDesignScale`: 4 for 320 x 240 in a 1440 x 1080 target, so it covers 1280 x 960); without `ScaleUI` it is drawn 1:1 in target pixels.
- Code that read `VirtualWidth` and `VirtualHeight` of the presenter as the size of the target must read `TargetWidth` and `TargetHeight`. In the engine only `FrameBufferedCamera` did.
- The editor still ignores the world's block when it renders, and does not show it in the inspector.
- Limits: no render scale other than 1 for `NativeFit`; no band colour; a project without any setting keeps ignoring user resizes, as before.

See also: ADR-0087, ADR-0294, ADR-0048, ADR-0333 (2D layers at the virtual size, 3D passes at native size), ADR-0429 (a world in the `Window` mode may scale its screens).
