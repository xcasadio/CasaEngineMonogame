# ADR-0639: The engine draws its UI with the drawing code of MGUI

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: OpenSpec change `remove-duplicated-code`, design D3 and open point Q1, approved by the author on 2027-01-01.

## Context

The CasaEngine backend holds a copy of the drawing code of MGUI (`CasaDrawTransaction`, its state tables, render target pool, clipping, texture cache and adapter registry), and the two copies had diverged. The Apos.Shapes project behind `IShapeRenderer2D` (ADR-0017) is not used.

## Decision

- `CasaDesktopRuntime` stays the UI runtime of the engine, with its own input and no list of views, and hands the drawing to a `MainRenderer` created with `MainRenderer.CreateForDrawingOnly` (MGUI ADR-0073).
- `CasaEngine.csproj` references `MGUI.MonoGame.LegacyRenderer`, the project that compiles `MainRenderer` and `DrawTransaction` (author, 2027-01-01). The ban of `CasaMguiBackendOwnershipTests` on that reference is lifted for this project only. The dependency still points one way: no MGUI project references the engine.
- The copied drawing code is removed, then `IShapeRenderer2D`, its options and the `CasaEngine.AposShapes` project, without a compatibility path.
- Where the copies differ, the choice of design D3 applies: the clip conversion of the engine is ported into MGUI, and any other difference of pixels stops the work.
- Porting the engine showed three more differences, and the engine behaviour was ported into MGUI (coordinator, 2027-01-01): `StrokeAndFillPolygon` gives the winding it receives to its contour; `PreviousSettings` is `DrawSettings.Default` on a new and on a re-armed transaction (no MGUI code outside its tests read the null); `StrokeCircle`, `StrokeEllipse` and the mask clip allocate nothing once their buffers exist.

## Consequences

- One copy of the drawing code to maintain; MGUI still draws on its own.
- The public types of the copy are removed: a break for a project that names them.
- `CasaDesktopRuntime` no longer has `SpriteBatch`, `PrimitiveBatch` and `ClearDisposedCircleTextures`, and `ScrollMarker` is a property instead of a read-only field: a project that reads the removed members changes, and one that reads `ScrollMarker` is compiled again.
- The runtime must give the renderer the text engine it measures with.
- Supersedes the parts of ADR-0017 about a drawing backend of the engine and Apos.Shapes behind a CasaEngine contract. The NvgSharp decision is unchanged.
- Known limit, not changed by this decision: a rounded clip on a target without a stencil buffer clips nothing.
