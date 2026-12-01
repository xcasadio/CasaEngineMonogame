# Lens flare component

Decisions: see [ADR-0186](../decisions/0186-a-lens-flare-component-drawn-after-the-tone-curve.md).

`LensFlareComponent` draws a lens flare: a list of sprites, the elements, on the line that joins the screen position of a
source to the centre of the view, added over the image after the tone curve and before the interface. There is no
occlusion: the flare shows through the scenery. The demo "Lens flare demo" (theme Rendering) shows a sun.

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
drawn additively (`BlendState.Additive`) with `SamplerState.LinearClamp`; the sampler of the texture asset is not used.

## How it is drawn

- The component registers with `LensFlareRendererComponent` (created by `CasaEngineGame`) in `OnEnable` and leaves it in
  `OnDisable` ([entity-component-lifecycle.md](entity-component-lifecycle.md), ADR-0182): it is registered exactly while it
  is active in its world.
- For each view, the renderer draws the registered components of the view's world whose entity is visible in the hierarchy
  and whose intensity is positive. A source behind the camera draws nothing.
- `LinearHdr` colour pipeline: after the tone curve, before the interface. `Legacy`: in the renderer loop, after the 3D
  renderers, before the 2D renderer.
- The layout is a pure function, `LensFlareLayout`, tested on its own.

## Saved form

The editor writes the component with the scene component keys and:

```json
"camera_relative": true,
"intensity": 0.8,
"size": 0.2441406,
"edge_fade_start": 0.5714286,
"elements": [
  { "texture_asset_id": "2af8c1e7-8d4e-4a87-b146-8b84d888fff2", "position": 1.0, "scale": 0.9,
    "color": { "r": 255, "g": 244, "b": 214, "a": 255 }, "intensity": 0.75, "fades_at_screen_edge": false }
]
```

`camera_relative`, `intensity`, `size` and `edge_fade_start` are written only when they differ from their default, and
`elements` always. An element always writes `texture_asset_id`, `position`, `scale` and `color`; `intensity` and
`fades_at_screen_edge` only when they differ from their default. A missing required key or a malformed value fails the load
with `InvalidDataException`.

## Porting the flare of the original RacingGame

The formulas follow the original's `LensFlare.Render`, with four differences (ADR-0186): the fade distance is the larger of
the two absolute offsets from the centre; the elements that do not fade stay beyond twice the fade start; the source is in
front of the camera when its clip `w` is positive; the intensity is not smoothed over time. The original's data in its steady
state: `Size` 250 / 1024, `EdgeFadeStart` 1 / 1.75, the sun and glow elements at `Intensity` 0.75 without fade, the others at
0.5625 with fade, a white sun colour.

## Limits

- No occlusion, no smoothing of the intensity: a caller that hides the flare (a tunnel) sets `Intensity` to zero or hides the
  entity.
- The editor shows the scalar settings through the generic component panel; the list of elements is edited in the file or in
  code.
- A world dropped without `Clear` keeps its registered components; the filter by the world of the view keeps them from being
  drawn elsewhere.
