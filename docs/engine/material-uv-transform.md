# Material UV transform

> **Status:** Implemented
> **Verified against:** `5bdc7410`; the removal of instanced rendering against `f98e3e462` + this change
> **Verification:** manual check missing
> **Summary:** The animated texture coordinate transform of the `lit-diffuse`, `unlit-texture` and `lit-pbr` materials: the `uv_` keys, the formula and its clock (the scaled time of the world), the offset set by the game per slot, the wrap inside a sub-rectangle of a shared texture, the passes and shaders that apply it, the limits and the UV scroll demo.
> **Code:** `CasaEngine/Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs`, `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs`, `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs`, `MaterialUvTransform.cs`, `MaterialUvOffsetOverrides.cs`, `CasaEngine/Framework/Rendering/UvTransformShaderBinder.cs`, `CasaEngine/Content/Shaders/UvTransform.fxh`, `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine.Demos/Demos/UvScrollDemo.cs`

A static model material can offset, scale and scroll the texture coordinates of its mesh, for terrain, water, conveyor belts or signs whose textures move. The scroll follows the time of the world that draws the mesh, so it stops when the game is paused. The game can also set the offset itself, per component and material slot, and a material can keep its scroll inside one zone of a texture page shared with other images. Decisions: ADR-0324 (transform, clock, per-slot offset) and ADR-0325 (wrap sub-rectangle). Everything is off by default: a material without the keys renders exactly as before.

## Keys

The five keys are in the `Textures` group of the `lit-diffuse`, `unlit-texture` and `lit-pbr` definitions; the material inspector shows them in its UV section with a two-axis editor. An absent key keeps its default, so existing `.material` files are unchanged; a component that is not finite is read as the default. They are not overridable per slot in a model asset: see "Offset set by the game".

| Key | Type | Default | Meaning |
|---|---|---|---|
| `uv_offset` | Vector2 | (0, 0) | Fixed offset added to the scaled coordinates. |
| `uv_scale` | Vector2 | (1, 1) | Scale of the coordinates, applied first. |
| `uv_scroll_velocity` | Vector2 | (0, 0) | Scroll in texture coordinates per second of the scaled time of the world. |
| `uv_wrap_rect_min` | Vector2 | (0, 0) | Lower corner of the wrap sub-rectangle, in texture coordinates. |
| `uv_wrap_rect_max` | Vector2 | (0, 0) | Upper corner. The rectangle is active when it is greater than the minimum on both axes. |

```json
"properties": {
  "uv_scale": { "x": 4, "y": 4 },
  "uv_scroll_velocity": { "x": 0.05, "y": 0 }
}
```

A `Vector2` is written `{ "x": ..., "y": ... }` (`MaterialValueJsonWriter` of the editor services writes it, `MaterialValueJsonSerializer` reads it). In code, the same values are `MaterialBase.UvOffset`, `UvScale`, `UvScrollVelocity`, `UvWrapRectMin` and `UvWrapRectMax`.

## Formula and clock

`uv' = uv * uv_scale + o`, with `o = uv_offset + frac(uv_scroll_velocity * t)`. The scale and the offset apply to `TEXCOORD0` of the vertex, so to every texture of the material (base, normal, metallic-roughness, occlusion, emissive); the detail texture then reads `uv' * detail_tiling`. `MaterialBase.GetUvTransform(double)` is the C# reference.

- `t` is `World.ScaledTime`: the world adds the scaled `DeltaTime` of each of its updates. It does not move while the time scale is 0 (pause) or while the world sleeps, and it does not jump when the world wakes. Two worlds drawn in the same view keep their own clock.
- The scroll `uv_scroll_velocity * t` is computed in double precision and reduced to [0, 1): the precision holds over a session of days. With a `Wrap` sampler the reduction is invisible; with a `Clamp` sampler a scroll repeats every `1 / velocity` seconds instead of leaving the texture. The fixed `uv_offset` is not reduced.
- `StaticModelSubMeshComponent` passes the time of its world to `StaticMeshRendererComponent.AddMesh`, and every `RenderItem` carries its transform (`RenderItem.UvTransform`). Another caller of `AddMesh` passes its own time to the overload that takes `uvTime`; the older overloads draw at time 0.

## Offset set by the game

```csharp
// Show frame 2 of a four-frame strip whose material has uv_scale (0.25, 1).
model.SetUvOffset(slotIndex: 0, new Vector2(2 * 0.25f, 0));
model.ClearUvOffset(0);   // back to the offset and scroll of the material
```

`StaticModelComponent.SetUvOffset`, `ClearUvOffset` and `TryGetUvOffset` work per material slot, for this component only, without allocation once a slot has been set. The offset replaces `uv_offset` and the scroll of the material for that slot; the scale and the wrap rectangle stay those of the material. It is runtime-only: not saved and not copied by `Clone`. It applies to the colour, depth and shadow passes. A mesh built in code from a primitive has no slot (`MaterialSlotIndex` is -1): give it one (the UV scroll demo sets 0) before setting an offset.

## Wrap inside a sub-rectangle

A texture page often holds several images side by side. With an active rectangle `[uv_wrap_rect_min, uv_wrap_rect_max]`, the pixel shader brings the transformed coordinate back into the rectangle before any texture read, `min + frac((uv' - min) / size) * size`, then clamps it half a texel of the base texture inside the rectangle. The material scrolls through its own image and never shows its neighbours, with point and linear filtering alike, and a triangle that crosses the border wraps in its middle. The scroll is then reduced modulo the size of the rectangle.

```json
"properties": {
  "uv_scale": { "x": 0.5, "y": 1 },
  "uv_scroll_velocity": { "x": 0.15, "y": 0 },
  "uv_wrap_rect_min": { "x": 0, "y": 0 },
  "uv_wrap_rect_max": { "x": 0.5, "y": 1 }
}
```

Limits:

- At the seam of the wrap the derivative of the coordinates jumps: with mipmaps or anisotropic filtering a line one texel wide can appear, and the reduced mip levels blend the neighbouring images anyway. Draw a shared page without mipmaps.
- The half texel comes from the base texture (`MaterialBase.UvWrapReferenceTexture`): another texture of the material with a lower resolution can still blend its neighbouring texels at the border with linear filtering. Without a base texture the bounds are the rectangle itself.

## Passes and shaders

`UvTransform.fxh` holds `ApplyUvTransform` (vertex shader) and `ApplyUvWrap` (start of each pixel shader that reads the coordinates). `LitForward.fx`, `LitPbr.fx`, `UnlitTexture.fx`, `SceneDepth.fx` and `ShadowDepth.fx` declare the three constants `UvTransform`, `UvWrapRect` and `UvWrapClamp`. The material `Bind` methods write the identity with no wrap; `RenderPass`, `SceneDepthPass` and `ShadowPass` then write the values of the item (`UvTransformShaderBinder`). The `AlphaTest` cut-out of the depth pre-pass and of the shadow map therefore follows the colour. The HLSL initial value of `UvTransform` is not kept by the DesktopGL build, which is why every draw writes it.

## Not covered

- Skinned meshes (`skinEffect.fx`): their draws bind the identity. A skinned mesh animates a texture region with a texture flipbook instead: see [skinned-mesh-animation.md](skinned-mesh-animation.md#texture-flipbooks) (ADR-0450).
- `KHR_texture_transform` at glTF import, sprites, tile maps and particles. A sprite that scrolls and repeats is a parallax layer: see [parallax-layers.md](parallax-layers.md).
- A rotation, or one transform per texture: one scale and one offset per material.

## UV scroll demo

`CasaEngine.Demos`, theme Rendering, `UV scroll`: a lit-diffuse ground, a lit-pbr water pool, an unlit panel and an alpha-tested grid scroll from their materials alone, and the shadow of the grid follows its holes. Two panels read the same two-zone page with the same scroll: the left one wraps inside its yellow zone, the right one shows the magenta zone go by. A box steps through a four-frame strip through `SetUvOffset`. The pause key sets the time scale to 0 and everything stops; the wrap key turns the rectangle of the left panel on and off. `CASAENGINE_UV_SCROLL_DEMO_PAUSED=1` starts the demo paused: two captures at different delays are then identical.
