# ADR-0186: A lens flare component drawn after the tone curve

- **Status**: Proposed; occlusion amended by ADR-0187
- **Date**: 2026-12-01
- **Source**: this chantier: `ai-agent/tasks/lens-flare-tasks.md` (decisions D1 to D4, proposal P1, task L1), which takes over
  task T3 of `ai-agent/tasks/render-fidelity-tasks.md`; the author's answers of 2026-11-30 (registration through
  `OnEnable`/`OnDisable`, the component life cycle records cited as Proposed). The flare it reproduces is the one of the
  original RacingGame, `RacingGameOriginal/Core/Graphics/LensFlare.cs:277-343` and
  `RacingGameOriginal/Core/Graphics/BaseGame.cs` (`Convert3DPointTo2D`, `IsInFrontOfCamera`), in the game repository.

## Context

- The original RacingGame draws its sun as a lens flare: seven sprites on the line that joins the screen position of the
  sun to the centre of the screen, drawn additively over the image, with no occlusion test (the occlusion query of the
  XNA 1 version is commented out, `LensFlare.cs:291-294`). The sun is a direction: its position is the camera position plus
  a fixed offset (`LensFlare.cs:280`).
- The engine had no lens flare. Decision D1 of the plan: a component in the manner of Unity's lens flare, a list of elements
  as data, drawn additively, without occlusion.
- The render pipeline already calls the renderers of a view in a fixed list (`CasaEngineGame`, `RenderPipeline`), and in the
  `LinearHdr` colour pipeline it flushes the renderers that implement `IPostTonemapRenderer` after the tone curve and before
  the interface (ADR-0107). `RenderPipeline.BeforeViewRender` is called before each view.
- The component life cycle records (ADR-0180 to ADR-0182, Proposed) make `OnEnable`/`OnDisable` the place where a component
  registers with a system: the pair alternates strictly, and a component is registered exactly while it is active.

## Decision

- **Data.** `LensFlareElement` (public class): `TextureAssetId` (a `Texture` asset, as `ParticleRendererComponent`,
  `ScrollingLayerComponent` and sprites use), `Position` (1 on the source, 0 on the centre of the view, negative on the
  opposite side), `Scale` (side as a factor of the reference size), `Color` (RGB tint, A opacity), `Intensity` (default 1),
  `FadesAtScreenEdge` (default true).
- **Component.** `LensFlareComponent : SceneComponent`, display name "Lens Flare": `CameraRelative` (the world position of the
  component is an offset from the camera of the view, a sun), `Intensity` (default 1; zero or less draws nothing), `Size`
  (reference size as a fraction of the view width, default 0.25), `EdgeFadeStart` (distance from the centre, as a fraction of
  the view height, where the elements that fade start fading, reaching zero at twice that distance; default 0, no fade),
  `Elements`. `Clone` copies the elements in depth and no registration.
- **Layout.** A pure static class, `LensFlareLayout`: `TryComputeSourcePoint` (clip coordinates through the view-projection;
  no point when `w <= 0`; `x = round(ndc.x * width / 2) + width / 2`, `y = round(-ndc.y * height / 2) + height / 2`, halves
  in integer division, as `Convert3DPointTo2D`) and `Compute` (reference size `(int)(Size * width)`; for each element a square
  of side `(int)(reference * Scale)` centred on `centre - (centre - source) * Position`, truncated as the original;
  opacity `A / 255 * element.Intensity * Intensity * fade`, clamped to [0, 1]; an element of zero side or zero opacity byte is
  left out). It writes into a list the caller clears and keeps: no allocation.
- **Registration.** The component registers with the game's `LensFlareRendererComponent` in `OnEnable` and leaves it in
  `OnDisable` (ADR-0180, ADR-0182); there is no rule of its own, no walk of the world and no idempotence guard (an assertion
  refuses a double registration).
- **Drawing.** `LensFlareRendererComponent` (a `DrawableGameComponent`, `IViewFlushableRenderer`, `IPostTonemapRenderer`) is
  created by `CasaEngineGame` with the other renderers, exposed by a property, and placed in the renderer list of the pipeline
  just before `Renderer2DComponent`. `BeforeViewRender` tells it the world of the view about to be rendered. Its `Flush`
  (`Legacy` pipeline) and `FlushPostTonemap` (`LinearHdr` pipeline) draw the same thing: the registered components of the
  world of the view whose entity is visible in the hierarchy and whose intensity is positive, with a sprite batch of its own,
  `BlendState.Additive`, `SamplerState.LinearClamp` (the default sampler of the original's sprite batch; the sampler of the
  texture asset is not used), no depth, no culling, in coordinates local to the viewport of the view. With nothing to draw
  it returns before touching the device; after drawing it gives back the blend, depth, rasterizer and first sampler states.
  A texture that cannot be loaded is skipped with one warning per identifier; textures are held for the life of the renderer,
  as `ParticleRendererComponent` holds its own.
- **Serialization.** The editor writes the component in a case of its own (before the scene component case): `camera_relative`
  when true, `intensity` when not 1, `size` when not 0.25, `edge_fade_start` when not 0, and `elements` always; an element
  always writes `texture_asset_id`, `position`, `scale` and `color`, and `intensity` when not 1, `fades_at_screen_edge` when
  false. `LensFlareComponent.Load` reads them back; a missing required key or a malformed value throws
  `InvalidDataException`. No world key and no other format changes.

## Consequences

- In `LinearHdr`, the flare adds display-ready colours over the tonemapped image, before the interface, as the original adds
  its sprites over the final image. In `Legacy`, it is drawn in the usual renderer loop, after the 3D renderers and before the
  2D renderer. A view without a scene phase draws it before the tone curve.
- No occlusion: a flare shows through the scenery, as in the original. A caller that wants it hidden (the game in a tunnel)
  sets `Intensity` to zero or hides the entity.
- Four deviations from the original, chosen for the general component: (1) the fade distance is the larger of the two absolute
  offsets (the original takes `|max(rel.x, rel.y)|`, which ignores a source far on the negative side of one axis); (2) the
  elements that do not fade stay drawn beyond twice the fade start (the original stops drawing the whole flare); (3) the source
  is in front of the camera when `w > 0` (the original tests `z > w - near plane`); (4) no smoothing of the intensity over
  time (the original rises from 0 to 0.75 by 10 % of the remaining gap per frame).
- Porting the original's data in its steady state: the sun and glow elements at `Intensity` 0.75 and without fade, the others
  at 0.5625 (0.75 squared) with fade, the component's `Intensity` at 1, `Size` 250 / 1024, `EdgeFadeStart` 1 / 1.75; the
  original's sun colour is neutral (white).
- The editor shows the component through `GenericComponentEditor`, as for any component without a panel of its own: the scalar
  settings are editable there; the list of elements is not.
- Limits: a world dropped without `Clear` keeps its registered components (ADR-0178); the filter by the world of the view keeps
  them from being drawn in another world. An entity that never entered a world (the default camera, the tool cameras) never
  carries a drawn flare. Registration does not throw, so an activation is not left half done by it.
