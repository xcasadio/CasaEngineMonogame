# Shadow settings

> **Status:** Implemented
> **Verified against:** `19ac21338`; the off-screen shadow casters against `6f76fd28f`; the settings loading warnings against `679b60b7f` + this change; the warning of a refused shadow map against `cc174c6e2` + this change; the child entities of a caster against `f2d00d581` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** `ShadowSettings` of a world: keys, defaults and effect of the directional shadow map (mode, bias, soft edges, fade, depth range, perspective projection) and how the lit shaders apply it.
> **Code:** `CasaEngine/Framework/Rendering/Shadows/ShadowSettings.cs`, `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs`, `ForwardLightBinder`, `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`

How a world configures the forward directional shadow map and how the lit shaders (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`) apply it. Decisions: ADR-0102, for the tap count of the soft-edge filter ADR-0127 and, for the perspective projection, ADR-0155. The settings live in `WorldEnvironmentSettings.Shadows` (`ShadowSettings`), are serialized with the world (`shadows` object) and are edited in the world details panel of the editor (`EntityDetailsPanel`, section "Directional Shadows (V1)").

## The settings

| Setting | Key | Default | Effect |
|---|---|---|---|
| `Enabled` | `enabled` | `false` | Renders the shadow map of the first shadow-casting directional light. |
| `Resolution` | `resolution` | 1024 | Side of the square shadow map, in texels. |
| `DepthBias` | `depth_bias` | 0.001 | Bias on the compared depth, a fraction of the map depth (see "Depth range"). |
| `NormalBias` | `normal_bias` | 0 | Offset of the receiver position along its interpolated vertex normal (never the normal-mapped normal), in world units. |
| `MaxDistance` | `max_distance` | 100 | Half-side, in world units, of the square the map covers around the camera (the lateral extent). |
| `Mode` | `mode` | `OccludeDirectLight` | How the shadow is applied (see below). |
| `ShadowColor` | `shadow_color` | black | Colour of a fully shadowed pixel in `MultiplyLitColor` mode. |
| `FilterRadius` | `filter_radius` | 0 | Soft edge: radius, in texels, of the disc the filter reads on. |
| `FilterTaps` | `filter_taps` | 12 | Soft edge: number of shadow-map reads of the filter, 12, 32 or 64 (only when `FilterRadius` is above 0). |
| `FadeDistance` | `fade_distance` | 0 | Width of the band before `MaxDistance` over which the shadow fades out. |
| `DepthRange` | `depth_range` | 0 | Depth extent of the map, kept separate from `MaxDistance`. |
| `Projection` | `projection` | `Orthographic` | `Orthographic` (the centred square map) or `Perspective` (a map seen from a virtual light, see "Perspective projection"). |
| `LightDistance` | `light_distance` | 100 | Perspective only: distance from the virtual light to the aimed point. Kept in [1, 100000]. |
| `ViewWidth` | `view_width` | 100 | Perspective only: width, in world units, of the rectangle the map covers at the distance of the aimed point. Kept in [1, 100000]. |
| `ViewHeight` | `view_height` | 100 | Perspective only: height of that rectangle. Kept in [1, 100000]. |
| `NearPlane` | `near_plane` | 1 | Perspective only: distance from the virtual light to the near plane. Kept in [0.01, 100000]. |
| `FarPlane` | `far_plane` | 200 | Perspective only: distance from the virtual light to the far plane. Kept in [1, 100000]. |
| `FocusPosition` | none (runtime only) | `null` | The world position the map is aimed at, set by the game each frame; `null` aims at the camera. Used by both projections, never written to the file. |

`mode`, `shadow_color`, `filter_radius`, `filter_taps`, `fade_distance`, `depth_range`, `projection` and the five perspective parameters are optional in the file: they are written only when they differ from the default, and an absent key reads as the default. `enabled`, `resolution`, `depth_bias`, `normal_bias` and `max_distance` are always written.

```csharp
var shadows = world.EnvironmentSettings.Shadows;
shadows.Enabled = true;
shadows.Resolution = 4096;
shadows.MaxDistance = 100.0f;                       // lateral half-extent of the map around the camera
shadows.DepthRange = 150.0f;                        // depth of the map, independent of MaxDistance
shadows.FadeDistance = 15.0f;                       // fade out between 85 and 100 m from the map centre
shadows.FilterRadius = 2.0f;                        // soft edge, 2 texels
shadows.FilterTaps = 64;                            // 12 (default), 32 or 64 reads for that soft edge
shadows.Mode = ShadowMode.MultiplyLitColor;         // multiply the lit colour instead of removing the light
shadows.Projection = ShadowProjection.Perspective;   // optional: a map seen from a virtual light (see below)
shadows.FocusPosition = carPosition;                // optional, set each frame: the point the map is aimed at
shadows.ShadowColor = new Vector3(0.25f, 0.26f, 0.27f);
world.EnvironmentSettings.MarkDirty();
```

## Mode and colour

- `OccludeDirectLight` (default): the shadow factor scales the direct diffuse and specular of the shadowed light. The ambient term, the emissive colour and the reflections are not shadowed: a fully shadowed pixel is lit by the ambient term alone. `ShadowColor` is not used.
- `MultiplyLitColor`: the shadowed light is not occluded. The final colour of the pixel, excluding the emissive colour (lit colour, specular and reflection contribution), is multiplied by `lerp(1, ShadowColor, 1 - shadowFactor)`. Alpha and emissive are untouched. This reproduces a game that multiplies the whole image by a shadow tint: a shadow of `(0.25, 0.26, 0.27)` leaves a pixel at a quarter of its lit colour, specular highlights and reflections included.

The shadow factor is computed once per pixel. With several lights, `MultiplyLitColor` tints the contributions of every light, and the ambient term, by the factor of the single shadowed light: a shadowed pixel is darkened even for the unshadowed lights. Use it for one dominant shadow-casting light (the sun). `ReceiveShadows = false` on a component, or no shadowed light, leave the colour unchanged. Vertex-lighting techniques (`LitForward_VertexLighting*`, `LitForward_OneLight*`) have no shadows in either mode.

## Normal bias (`NormalBias`)

The shadow lookup reads the shadow map at the receiver position moved by `NormalBias` along the interpolated vertex normal (normalised), in every lit shader (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`). A normal map does not move it: it changes how the pixel is lit, not where its shadow edge is, so a normal-mapped wall keeps a clean shadow edge whatever its relief. Back faces use the same normal as before (no flip).

## Soft edges (`FilterRadius`, `FilterTaps`)

0 uses the 4-tap filter. Above 0 the receiver averages depth comparisons taken on a disc of radius `FilterRadius` texels; `FilterTaps` is the number of comparisons: 12 (default) on a fixed Poisson disc, 32 or 64 on a Vogel disc (tap `i` of `N` at radius `sqrt((i + 0.5) / N)` and angle `i * 2.39996323` rad on the unit disc, scaled by the radius). Any other value is brought back to the nearest of the three: 12 below 22, 32 from 22 to 47, 64 from 48. The shader reads the count from the uniform `ShadowFilterTaps` set by `ForwardLightBinder`; it runs the 32-tap or the 64-tap disc for exactly those values and the 12-tap Poisson code, unchanged, for every other value, so a setting left at 12 uses the 12-tap code. In the demo's measurement configuration the width of the transition between 10 % and 90 % of a shadow edge is 0.8 pixel at radius 0, 2.5 pixels at 3 and 4.5 pixels at 6. The disc is not rotated per pixel: a large radius can show its 12-tap pattern as banding on a smooth edge and calls for a larger `DepthBias` or `NormalBias` to avoid self-shadowing on faces turned away from the light. At a grazing angle the penumbra of a shadow is wide and 12 fixed taps show it as a fan of bands; 32 taps make the bands thinner and 64 give a smooth gradient (in the GPU test `ShadowFilterTapsGpuTests`, a penumbra of about 430 pixel columns shows 13 levels at 12 taps, 33 at 32 taps and 62 at 64 taps). The cost is `FilterTaps` shadow-map reads per shadowed pixel (12, 32 or 64) instead of 4, which is not measured in frame time.

## Fade out (`FadeDistance`)

The shadow goes linearly to "lit" between `MaxDistance - FadeDistance` and `MaxDistance`, measured from the centre of the shadow map in the plane of the map as a square (the shape of the map, not a circle). `FadeDistance` is limited to `MaxDistance`. The centre of the map is the camera position, so the band follows the camera. Without a fade the shadow stops at the edge of the map.

## Depth range (`DepthRange`)

By default the depth of the shadow map follows `MaxDistance`: the light is `MaxDistance` upstream of the camera and the far plane is at `2 * MaxDistance`, so shrinking the map to sharpen the shadows also clips tall casters. With `DepthRange > 0` the light is placed `DepthRange` upstream (at least 1) and the far plane at `2 * DepthRange`, while the lateral extent stays `MaxDistance`. It changes only the matrix of the shadow pass: there is no shader uniform.

The depth bias is a fraction of the depth span, so it depends on the depth range `R` (`DepthRange`, or `MaxDistance` when it is 0): the bias in metres is `DepthBias * (2 * R - 0.1)` under DirectX and `2 * DepthBias * (2 * R - 0.1)` under DesktopGL (the shaders remap the depth with `* 0.5 + 0.5` there), for example 0.4 m for `DepthBias` 0.001 and `R` 100 on DesktopGL. Changing `DepthRange` scales it in proportion; lower `DepthBias` by the same ratio to keep the same bias in metres.

## Perspective projection (`Projection`)

With `Projection = Perspective` the map is no longer the square centred on the camera but the view from a virtual light placed `LightDistance` from the aimed point (`FocusPosition`, the camera when it is `null`), against the direction of the light, looking at that point. The map covers a rectangle of `ViewWidth` by `ViewHeight` at the distance of the aimed point and grows in proportion to the distance from the virtual light, so the shadows of parallel casters spread out as they move away from it instead of staying parallel. It reproduces the shadow of the original game (a light 129.25 m from a point near the car, a rectangle of 83.44 by 129.25 m, near plane 1, far plane 218.75). The matrix is `ShadowPass.BuildPerspectiveShadowViewProjection`, a pure function (ADR-0155).

- **Linear depth.** The casters write the distance from the virtual light measured from the near plane, `(w - NearPlane) / (far - NearPlane)`, and the receiver compares the same value, instead of the post-projection depth, which is far from linear in perspective. The values reach the shaders as the uniforms `ShadowLinearDepthNear` and `ShadowLinearDepthScale` (0 and 0 in the orthographic mode, where the shaders use the post-projection depth). The value is not clamped, so a triangle that crosses the near or the far plane keeps the right depth on its visible part. Beyond the far plane nothing is shadowed, nor outside the rectangle of the map.
- **Planes.** The far plane is raised just above the near plane when it is not above it (`max(far, near * 1.01 + 0.01)`), so any pair of values in the bounds gives a valid matrix; the file keeps the values that were set.
- **Units.** `DepthBias` is a fraction of the interval between the near and the far plane (the bias in metres is `DepthBias * (far - near)` on both backends: the OpenGL remap of the post-projection depth does not apply to the linear depth, so the factor 2 of the orthographic mode on DesktopGL is absent here). A face almost parallel to the rays of the virtual light shadows itself when that bias in metres is small against the depth covered by a texel there: the static shadow demo shows it on one face with a far plane of 60 (0.059 m, light at 15 m) and not with a far plane of 200 (0.2 m). `MaxDistance` and `DepthRange` are not used. `FadeDistance` is measured against `ViewWidth / 2` (the band on the other axis is proportional) and stays bounded by `MaxDistance`: keep `MaxDistance` at least equal to `FadeDistance` in this mode. The original measures its depth from `far / 10` and biases both the caster and the receiver by 0.00065; the same offset in metres is `DepthBias` = 0.0013 * 196.875 / 217.75, about 0.00118.
- **No texel snapping.** The orthographic map moves by whole texels; with a perspective the texel size depends on the depth, so the map follows the aimed point exactly and the edge of a shadow can crawl when it moves.
- **Fade.** The fade is the square of the orthographic mode, going to zero at the corners; the original fades with a texture (a rounded square that keeps 26 / 255 in the middle of the edges).
- **Skinned meshes** receive and project the perspective shadow like static meshes.
- **Editor.** The "Directional Shadows (V1)" section of the world details panel has rows for the other settings (enabled, resolution, depth bias, normal bias, max distance, mode, shadow colour, filter radius, filter taps, fade distance, depth range) but none for these: set them in the `shadows` object of the world file (`"projection": "Perspective"`, `"light_distance"`, `"view_width"`, `"view_height"`, `"near_plane"`, `"far_plane"`) or by code, and set `FocusPosition` from code each frame.

## Measuring it

`StaticShadowValidationDemo` in its measurement configuration reads the variables below (see `docs/engine/lit-ambient-and-ambient-source.md` for the configuration itself). Without them the demo image is unchanged.

| Variable | Effect |
|---|---|
| `CASAENGINE_SHADOW_DEMO_MODE=MultiplyLitColor` | `ShadowSettings.Mode` |
| `CASAENGINE_SHADOW_DEMO_COLOR=0.25,0.26,0.27` | `ShadowSettings.ShadowColor` |
| `CASAENGINE_SHADOW_DEMO_FILTER_RADIUS=3` | `ShadowSettings.FilterRadius` |
| `CASAENGINE_SHADOW_DEMO_MAX_DISTANCE=28` | `ShadowSettings.MaxDistance` (48 in the demo by default) |
| `CASAENGINE_SHADOW_DEMO_FADE_DISTANCE=2` | `ShadowSettings.FadeDistance` |
| `CASAENGINE_SHADOW_DEMO_DEPTH_RANGE=96` | `ShadowSettings.DepthRange` |
| `CASAENGINE_SHADOW_DEMO_PROJECTION=Perspective` | `ShadowSettings.Projection` |
| `CASAENGINE_SHADOW_DEMO_LIGHT_DISTANCE=129.25` | `ShadowSettings.LightDistance` |
| `CASAENGINE_SHADOW_DEMO_VIEW_WIDTH=83.44` | `ShadowSettings.ViewWidth` |
| `CASAENGINE_SHADOW_DEMO_VIEW_HEIGHT=129.25` | `ShadowSettings.ViewHeight` |
| `CASAENGINE_SHADOW_DEMO_NEAR_PLANE=1` | `ShadowSettings.NearPlane` |
| `CASAENGINE_SHADOW_DEMO_FAR_PLANE=218.75` | `ShadowSettings.FarPlane` |
| `CASAENGINE_SHADOW_DEMO_FOCUS=0,0,0` | `ShadowSettings.FocusPosition` (x,y,z; the camera when absent) |

Capture with `CASAENGINE_START_DEMO="Static shadow validation demo"` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH=<png>` on a 1024 x 768 window. In the measurement configuration (`CASAENGINE_SHADOW_DEMO_VALIDATION=1`) the shadowed pixel (240, 435) is `(64, 64, 64)` and a lit receiver pixel such as (130, 455) is `(223, 215, 198)`; with `MultiplyLitColor` and the colour above the shadowed pixel is `(56, 56, 53)`, the lit value times the colour. These values were read again on 2026-12-23 on a capture of the built demo (the coordinates of the earlier text, (310, 420) and (240, 435), did not match the current layout of the demo: (310, 420) falls on the cube).

## Limits

- One shadow-casting directional light and one shadow map per view, received by the models that share a [lighting layer](light-component.md#lighting-layers) with that light and cast by all of them; point and spot lights do not cast shadows: their `CastShadows` flag is stored and has no effect (see [the review](../audits/retrodoc-review-render-pipeline.md), D9).
- By default the map is orthographic and centred on the camera, not on the shadow caster or the player; `FocusPosition` aims it at another point, and `Projection = Perspective` replaces it by a map seen from a virtual light (see above).
- Casters in a transparent render queue are skipped by the shadow pass. The shadow pass reads the queue of the material, while the colour passes read the queue of the compiled material when there is one; the two can differ (D13).
- A mesh outside the camera frustum casts its shadow when it is in the volume of the shadow map: `World.Draw` queries the index a second time with that volume and draws it into the map only, never into the colour passes (ADR-0429). An entity is found by the box the index stores for its root entity, which covers its child entities ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)).
- For a mesh outside the frustum, a `Draw` override of a game component is not run and cannot be matched (the walk is internal to the engine): a component that skips `base.Draw` to hide its meshes still lets them cast a shadow from outside the frustum (ADR-0429).
- If the shadow map cannot be created, a warning gives the size, the image is drawn without shadows, and that size is not tried again; `Resolution` is bounded below by 1 and not above, so a very large value leads there.
- Loading the `shadows` block never stops on one value ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)): a value that is wrong (an unknown `mode` or `projection`, a text for a number) keeps the default, and a value out of range is corrected (a negative bias becomes 0, `FilterTaps` goes to 12, 32 or 64). Both log a warning that names the block and the key. A value set by code is corrected without a message.
- Not re-measured on 2026-12-23: the transition widths of the soft edge in "Soft edges" (0.8, 2.5 and 4.5 pixels) and the GPU test figures (13, 33 and 62 levels); the GPU test `ShadowFilterTapsGpuTests` passed in the run of that day.
- `FilterRadius`, `FilterTaps`, `FadeDistance`, `ShadowColor` and `Mode` apply to the lit pixel-lighting techniques and to the skinned shader (rigged models); a shadow tint on textured, normal-mapped and skinned surfaces is covered by shader source checks and compilation, the demo scene does not exercise those techniques.
- A world saved with the new keys, read by an older engine version, loses them (unknown keys are ignored).
