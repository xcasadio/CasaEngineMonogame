# Depth warp

> **Status:** Implemented
> **Verified against:** `7f3f6593`; the shadow caster query against `6f76fd28f`; the removal of instanced rendering against `f98e3e462` + this change
> **Verification:** manual check missing
> **Summary:** The per-world render-only depth warp: the `depth_warp` settings block and its keys, the formula and its C# reference, which passes and shaders apply it and which do not, how the draw query and the lens flare follow it, per-view resolution, the editor section and the Depth warp demo.
> **Code:** `CasaEngine/Framework/Rendering/Environment/DepthWarpSettings.cs`, `WorldEnvironmentSettings.cs`, `EnvironmentResolver.cs`, `CasaEngine/Framework/Rendering/DepthWarp.cs`, `DepthWarpShaderBinder.cs`, `CasaEngine/Content/Shaders/DepthWarp.fxh`, `CasaEngine/Framework/Scene/World/World.cs` (draw query), `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Demos/Demos/DepthWarpDemo.cs`

A world can flatten the heights of what it draws with the depth from the camera, so that a field of tall objects falls away toward the horizon. The warp changes where the geometry is drawn and nothing else: collisions, physics, picking and gameplay code keep the real geometry. It is set per world and replaceable per view. Decision: ADR-0322. It is off by default: a world without a `depth_warp` block renders exactly as before.

## Settings: the `depth_warp` key

The settings live in `WorldEnvironmentSettings.DepthWarp` (`DepthWarpSettings`). They are saved under `depth_warp`, omitted while every field has its default value. Keys are read case-insensitively and a key absent from the block keeps its default.

| Field | Key | Default | Effect |
|---|---|---|---|
| `Enabled` | `enabled` | false | Turns the warp on. |
| `PivotHeight` | `pivot_height` | 0 | World altitude (`y`) that the warp leaves fixed. Any finite value. |
| `Strength` | `strength` | 0.01 | Flattening per unit of view depth. A negative value becomes 0 (no warp). |

A non-finite value becomes the default of its field. Every `Load`, `ResetToDefaults` and `CopyFrom` of the world settings raises their version, so loading a world without a `depth_warp` block into an object that had a warp resolves to disabled. After changing a field in code, call `MarkDirty()`.

```csharp
var warp = world.EnvironmentSettings.DepthWarp;
warp.Enabled = true;
warp.PivotHeight = 0.0f;
warp.Strength = 0.01f;
world.EnvironmentSettings.MarkDirty();
```

## The formula

`y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1)`, with `y0` the pivot height, `k` the strength and `d = dot(PositionWS - Eye, Forward)` the view depth of the vertex **before** the warp, measured from the eye and the forward direction of the camera of the view being drawn (not of the light and not of another view).

- `k = 0` is the identity, a depth at most 0 is the identity, a vertex at `y0` never moves, and from the depth `1 / k` every height is flat at `y0`.
- The warp is computed per vertex, so a model with few vertices (a cube) is warped by interpolation between its corners, not per pixel.
- `DepthWarp.Apply(position, in view)` (with `DepthWarpView`, built by `DepthWarpView.Create(in frame)` from the camera and the resolved environment of a `RenderFrame`) is the C# reference of the formula. Use it to convert a real position into the position the screen shows, since picking and physics queries read the real geometry.

## What the shaders do

`DepthWarp.fxh` computes the altitude shift `dy = (y0 - y) * (1 - clamp(1 - k * d, 0, 1))` from `World` and adds its clip-space image to the clip position, `clip += dy * ViewProjRowY`, where `ViewProjRowY` is the Y row of the view-projection matrix **of the pass**: the camera for the colour and depth passes, the light for the shadow pass. `WorldViewProj` is unchanged. `PositionWS` is shifted too, so lighting, fog and shadow lookups work on the geometry that is drawn. With a strength of 0 the shift is exactly 0 and the clip position is unchanged bit for bit.

The three constants (`WarpEyeStrength`, `WarpForwardPivot`, `WarpViewProjRowY`) are written by `DepthWarpShaderBinder.Bind` at every draw site, from the current `RenderFrame`, together with `World`. Nothing depends on `ShaderBindCache.BindGlobals`, which the depth and shadow passes never call.

## Coverage

| Warped | Not warped |
|---|---|
| Colour passes: `LitForward` (through the `ComputeCommonVSOutput*` functions of `Lighting.fxh`), `LitPbr`, `UnlitTexture`, and the colour and normal techniques of `skinEffect`. Every 3D quad drawn with `UnlitTexture` is warped too, such as the surface of `TileMapSurfaceComponent` and the panel of `WorldUIComponent`. Scene depth pre-pass (`SceneDepth.fx`, `skinEffect` depth), shadow pass (`ShadowDepth.fx`, `skinEffect` shadow caster). | Particles, sprites and tilemaps drawn by the sprite path (`TileMapComponent`), 3D lines, the sky and the background; `RiggedModel.DrawImmediateMesh` (reached only by a test); the debug techniques of `skinEffect`. |

Normals are not corrected: lighting on strongly warped surfaces is an approximation. A lens flare whose source is relative to the camera (the sun) is warped like any other source while the sky is not, so at a great depth its source drifts toward the pivot height.

## Culling and lens flares

- **Draw query.** While the warp is active for a view (`DepthWarpView.Create(in frame).IsActive`), `World.Draw` no longer tests the camera frustum but `DepthWarp.GetCullingBounds`: the horizontal extent (`x`, `z`) of the frustum with an unbounded height. The warp only moves a point along `y`, it is not invertible (every height collapses on the pivot from `1 / k`) and a camera that looks up folds the heights above it, so no height can be excluded from the frustum alone. The culling is thus horizontal only while the warp is active, and exact (the frustum) otherwise: more entities are submitted, never fewer than needed.
- **Shadow caster query.** With active shadows `World.Draw` makes a second query, with the volume of the shadow map, to submit the casters that the view does not see to the shadow map only; while the warp is active that volume is widened the same way ([ADR-0429](../decisions/0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md)).
- **Lens flare.** `LensFlareRendererComponent` places the source, and tests its occlusion against the depth buffer, at the position `DepthWarp.Apply` returns.

## Per view

`EnvironmentResolver.Resolve` copies the fields from `view.EnvironmentOverride ?? world.EnvironmentSettings` into `ResolvedEnvironmentSettings` (`DepthWarpEnabled`, `DepthWarpPivotHeight`, `DepthWarpStrength`), so a view can set its own warp by overriding the environment (the override replaces the settings as a whole). Each view is warped from its own camera, in the colour, depth and shadow passes.

## Editor

Selecting the world root in the hierarchy shows a `Depth Warp` section in the inspector (`EntityDetailsPanel.BuildWorldPropertyEditors`), after the `Fog` section, with the enabled check box, the pivot height and the strength. Every change goes through the editor history (undo and redo) and marks the settings dirty, so it is visible at once in the viewport and saved with the world.

## Depth warp demo

`DepthWarpDemo` (title `Depth warp`, theme Rendering) draws a 400 m ground, 84 pillars of different heights in twelve rows (lit diffuse, PBR and unlit in turn) and two skinned characters, one near and one far, under a sun that casts shadows. Keys (actions of `demos-input.buttonsMapping`): `M` turns the warp on and off, `F` picks the field (pivot height, strength) and `Page Up` / `Page Down` (or the numpad `+` / `-`) raise or lower it. The values read in the corner of the screen. Harness variables: `CASAENGINE_DEPTH_WARP_DEMO_ENABLED=0` starts without the warp, `CASAENGINE_DEPTH_WARP_DEMO_SHADOWS=0` switches the shadows off and `CASAENGINE_DEPTH_WARP_DEMO_SECOND_VIEW=1` splits the window into two views of two cameras, each warped from its own camera. The SSAO is turned on with the demo game variables `CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr` and `CASAENGINE_DEMO_SSAO=1`. A split of views with shadows needs the `LinearHdr` colour pipeline: on `Legacy`, only the last view stays visible (ADR-0105).
