# Lens flare component

> **Status:** Implemented
> **Verified against:** `82f80707d`
> **Verification:** code, tests, demo, manual check missing
> **Summary:** A lens flare of sprites drawn after the tone curve and before the interface, its layout, its registration through `OnEnable`/`OnDisable`, its optional occlusion by GPU occlusion queries with a fade, its serialization and its demo.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/LensFlareComponent.cs`, `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs`, `CasaEngine/Framework/Rendering/LensFlareOcclusion.cs`, `CasaEngine.Demos/Demos/LensFlareDemo.cs`

Decisions: see [ADR-0261](../decisions/0261-a-lens-flare-component-drawn-after-the-tone-curve.md) and, for the occlusion,
[ADR-0262](../decisions/0262-the-lens-flare-is-occluded-by-an-occlusion-query.md).

`LensFlareComponent` draws a lens flare: a list of sprites, the elements, on the line that joins the screen position of a
source to the centre of the view, added over the image after the tone curve and before the interface. Without `Occlusion`
(the default) the flare shows through the scenery. The demo "Lens flare demo" (theme Rendering) shows a sun
and a block that hides it as the camera sweeps.

## Usage

```csharp
var flare = new LensFlareComponent
{
    CameraRelative = true,                        // LocalPosition is an offset from the camera: a sun
    LocalPosition = new Vector3(-105f, 75f, -300f),
    EdgeFadeStart = 1f / 1.75f,                   // fade the elements as the sun leaves the view
};
flare.Elements.Add(new LensFlareElement
{
    TextureAssetId = sunTextureId,                // a Texture asset (.texture)
    Position = 1f,                                // on the source
    Scale = 0.9f,                                 // side = 0.9 x the reference size
    Color = new Color(255, 244, 214, 255),        // tint and opacity
    FadesAtScreenEdge = false,
});
flare.Elements.Add(new LensFlareElement { TextureAssetId = ringTextureId, Position = -0.5f, Scale = 0.2f });
world.AddEntity(new Entity { Name = "Sun", RootComponent = flare });
```

The component can be the root of an entity, a child of the root, or a component of the entity's list.

## Settings

| Member | Default | Meaning |
| --- | --- | --- |
| `CameraRelative` | `false` | When true, the world position of the component is an offset from the camera of the view (a sun, which stays at the same place in the sky). Otherwise it is a point of the world. |
| `Intensity` | 1 | Factor of the opacity of every element; at zero or less nothing is drawn. |
| `Size` | 0.25 | Reference size of the elements, as a fraction of the view width. |
| `EdgeFadeStart` | 0 | Distance from the centre of the view, as a fraction of its height, where the elements that fade start fading; they are gone at twice that distance. 0: no fade. |
| `Occlusion` | `false` | When true, the flare fades out while the geometry of the scene hides its source (see [Occlusion](#occlusion)). When false, the flare is drawn as if the feature did not exist. |
| `OcclusionSize` | 0.2 | Side of the square tested against the depth of the scene, as a fraction of the reference size `(int)(Size x view width)`; at least one pixel. A value below 0.001 is raised to it, and a value that is not finite becomes the default. |
| `OcclusionFadeSpeed` | 6.3 | Rate per second at which the visibility reaches what was measured: each frame it covers `1 - e^(-rate x dt)` of the gap (about a tenth per frame at 60 frames per second). 0: at once. A negative value is raised to 0, and a value that is not finite becomes the default. |
| `Elements` | empty | The elements, drawn in this order. |

An element (`LensFlareElement`):

| Member | Default | Meaning |
| --- | --- | --- |
| `TextureAssetId` | empty | The `Texture` asset drawn. A texture that cannot be loaded is skipped, with one warning. |
| `Position` | 0 | Place on the line: 1 on the source, 0 on the centre of the view, negative on the opposite side. |
| `Scale` | 0 | Side of the square sprite, as a factor of the reference size. |
| `Color` | white | RGB tint; A is the opacity. |
| `Intensity` | 1 | Factor of the opacity. |
| `FadesAtScreenEdge` | `true` | Whether the element fades as the source nears the edge of the view. |

The opacity of an element is `A / 255 * element.Intensity * component.Intensity * fade`, clamped to [0, 1]. The sprites are
drawn additively (`BlendState.Additive`) with `SamplerState.LinearClamp`; the sampler of the texture asset is not used. With
`Occlusion` set, the visibility described below multiplies `component.Intensity`, so it multiplies every element linearly.

## How it is drawn

- The component registers with `LensFlareRendererComponent` (created by `CasaEngineGame`) in `OnEnable` and leaves it in
  `OnDisable` ([entity-component-lifecycle.md](entity-component-lifecycle.md), ADR-0257): it is registered exactly while it
  is active in its world.
- For each view, the renderer draws the registered components of the view's world whose entity is visible in the hierarchy
  and whose intensity is positive. A source behind the camera draws nothing.
- `LinearHdr` colour pipeline: after the tone curve, before the interface. `Legacy`: in the renderer loop, after the 3D
  renderers, before the 2D renderer.
- The layout is a pure function, `LensFlareLayout`, tested on its own.

## Occlusion

Set `Occlusion` to hide the flare while its source is behind the geometry of the scene (ADR-0262):

```csharp
var flare = new LensFlareComponent { CameraRelative = true, LocalPosition = sunOffset, Occlusion = true };
```

How it works:

- Where the flare would be flushed, with the depth buffer of the scene still bound, the renderer draws a small square at the
  source, inside an occlusion query. The square writes no colour and no depth and uses the depth test of the scene. Its side is
  `OcclusionSize` times the reference size, centred on the source point and clipped to the view; it is drawn at the depth of the
  source, limited to 1.0, so a sun beyond the far plane gives exactly 1.0 and is hidden only by geometry that was drawn there.
- In the `LinearHdr` colour pipeline the depth of the scene is not bound any more when the flare is flushed after the tone
  curve, so `DefaultViewPipeline` calls the new `ISceneDepthQueryRenderer.QuerySceneDepth` of the renderer at its slot in the
  renderer list, once per view; in `Legacy`, `Flush` issues the query before it draws.
- Each (flare, view) pair keeps two queries used in turn. The result is read when it is complete, a frame or more later, and
  never waited for. A query is begun only when it is free: when both are still pending, no query is made at that frame and the
  last measure is kept.
- The visibility measured is the share of the pixels of the square that passed the depth test, within [0, 1]. The first result
  is taken as it is and nothing is drawn before it; after that, `Update` of the renderer moves the visibility toward the last
  measure at `OcclusionFadeSpeed`, and it multiplies the intensity of the flare.
- Nothing is drawn for a source behind the camera. A square entirely outside the view makes no query and the flare keeps its
  last measure.
- The measures of a flare are freed when the component is disabled or removed, when `Occlusion` is found switched off (switching
  it on again waits for a new first result) and when the renderer is disposed.

Limits:

- The `Reach` graphics profile is not handled: MonoGame refuses occlusion queries there, so the first query of a flare whose
  `Occlusion` is set throws. The engine runs in `HiDef`.
- The visibility lags the scene by the latency of the query and the fade. Only what is in the depth buffer at the slot of the
  renderer occludes: the interface and the 2D renderer, drawn after it, do not.
- The measures of a view that is no longer rendered are kept until the component leaves the renderer or the renderer is disposed.
- Cost, per flare with `Occlusion` set and per view where it is measured: one draw of two triangles without colour output and
  one query. A flare without it makes no query.
- The test square uses the `DebugPrimitiveColor` effect of the engine; no shader or content was added.

## Saved form

The editor writes the component with the scene component keys and:

```json
"camera_relative": true,
"intensity": 0.8,
"size": 0.2441406,
"edge_fade_start": 0.5714286,
"occlusion": true,
"occlusion_size": 0.15,
"occlusion_fade_speed": 4.0,
"elements": [
  { "texture_asset_id": "2af8c1e7-8d4e-4a87-b146-8b84d888fff2", "position": 1.0, "scale": 0.9,
    "color": { "r": 255, "g": 244, "b": 214, "a": 255 }, "intensity": 0.75, "fades_at_screen_edge": false }
]
```

`camera_relative`, `intensity`, `size`, `edge_fade_start`, `occlusion`, `occlusion_size` and `occlusion_fade_speed` are written
only when they differ from their default (`occlusion` when it is true), and `elements` always. A file without the three
occlusion keys loads as before, with the occlusion off. `occlusion_size` must be greater than zero and `occlusion_fade_speed` must
not be negative. An element always writes `texture_asset_id`, `position`, `scale` and `color`; `intensity` and
`fades_at_screen_edge` only when they differ from their default. A missing required key or a malformed value fails the load
with `InvalidDataException`.

## Porting the flare of the original RacingGame

The formulas follow the original's `LensFlare.Render`, with four differences (ADR-0261): the fade distance is the larger of
the two absolute offsets from the centre; the elements that do not fade stay beyond twice the fade start; the source is in
front of the camera when its clip `w` is positive; the intensity is not smoothed over time (the fade of the occlusion,
`OcclusionFadeSpeed`, is the only smoothing, and its default is about the rate of the original's, ADR-0262; the original never
ran its occlusion test). The original's data in its steady state: `Size` 250 / 1024, `EdgeFadeStart` 1 / 1.75, the sun and
glow elements at `Intensity` 0.75 without fade, the others at 0.5625 with fade, a white sun colour.

## Limits

- No occlusion unless `Occlusion` is set (see [Occlusion](#occlusion)); no smoothing of the intensity other than the fade of the
  occlusion. A caller that hides the flare by its own rule (a tunnel) can still set `Intensity` to zero or hide the entity.
- The editor shows the scalar settings through the generic component panel; the list of elements is edited in the file or in
  code. Not verified in the editor: this is read from the property filter of `ComponentEditorBase`, which lists public
  properties, and from the absence of any lens flare type in `CasaEngine.Editor`.
- The measures of the occlusion are kept for views that are no longer rendered (D11 in [the review of the environment and sky system](../audits/retrodoc-review-environment-and-sky.md)). The
  system is described in [environment-and-sky.md](environment-and-sky.md).
- A world dropped without `Clear` keeps its registered components; the filter by the world of the view keeps them from being
  drawn elsewhere.
