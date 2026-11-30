# ADR-0200: Light component editor visualization, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/light-component-editor-visualization-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/light-component-editor-visualization-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan shows in the editor viewport a billboard icon per `LightComponent` (according to its type) and, for a selected light, wire helpers (sphere, cone, three arrows). LIGHTVIS-001 to 006 are done, the `LightOverlay` tests passed 5, the editor build is OK and the visual smoke was validated manually for Point, Spot and Directional; the merge is not stated. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: The feature is strictly editor: it modifies neither the runtime rendering, nor the serialization of the worlds, nor the lighting of `LightingContext`; editor-only layer under `CasaEngine.Editor/Runtime/Overlays/`, never exposed to the normal runtime, `CasaEngine` does not depend on these classes.
- **E2**: Billboard icon per type, strict mapping: `Spot` to `cone.png`, `Point` to `lightbulb.png`, `Directional` to `sun.png`; addition of `EditorIcons.Cone` and `EditorIcons.Sun` (loaded by `Prefix + "cone"` and `Prefix + "sun"`), `Content.mgcb` entries for `icons/png-white/cone.png` and `sun.png`; discreet visual fallback if a texture is missing, without exception during the draw.
- **E3**: Billboard: projection by the camera (`Viewport.Project` or equivalent), constant size in pixels (22 to 28 px), lights behind the camera or outside the viewport ignored, drawn after the world and the gizmos but before the MGUI composition (through `OverlayViewPipeline.RenderUIOverlayAction`, chaining any action already present); no hit-test on the icons in this plan.
- **E4**: Wire helpers of a selected light: `Point` sphere of radius `Range`; `Spot` cone of length `Range`, base radius `Range * tan(OuterConeAngleRadians)`, oriented along `Direction`; `Directional` 3 parallel arrows spaced perpendicular to `Direction`, constant editor length; `Range <= 0` ignored for point and spot; colour derived from `LightComponent.Color` with a minimum brightness; 3D line-list on `DebugPrimitiveColor` or the debug effect of the gizmo, precomputed unit vertices, reused buffers.
- **E5**: Selection: a selected entity marks all its `LightComponent` for the helpers; a `LightComponent` selected directly takes priority even if the entity has several; the transform gizmo keeps its behaviour; explicit viewport API (`SetSelectedComponent(EntityComponent?)` or equivalent); a selected non-light component keeps at least the billboards visible.
- **E6**: Collection: `EditorLightOverlayCollector` and `EditorLightOverlayItem`; one entry per active `LightComponent` of the active `World` (owner, component, type, position, direction, range, angles, colour, selected status), internal list reused with `Clear()`, without LINQ or per-frame allocation.
- **E7**: GPU state restoration: any `SpriteBatch` rendering, line-list or state change restores the `GraphicsDevice` through `GraphicsStateGuard` or an equivalent guard (`BlendState`, `DepthStencilState`, `RasterizerState`, viewport, scissor); never silently replace an existing overlay action.

## Consequences

- The light overlay lives only in the editor layer under `CasaEngine.Editor/Runtime/Overlays/`; `CasaEngine` does not depend on it and the runtime rendering and world serialization are unchanged.
- Icons are not hit-testable in this plan, and the overlay must not replace an existing overlay action.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/light-component-editor-visualization-tasks.md`.
