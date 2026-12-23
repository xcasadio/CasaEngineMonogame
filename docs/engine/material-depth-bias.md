# Material depth bias

> **Status:** Implemented
> **Verified against:** `b91621751`
> **Verification:** manual check missing
> **Summary:** The depth bias of a material: the `depth_bias` and `slope_scale_depth_bias` keys of a `.material`, the shared biased rasterizer states, the passes that apply them, the unit that depends on the backend, the limits and the Depth offset demo.
> **Code:** `CasaEngine/Framework/Materials/Runtime/MaterialAsset.cs`, `MaterialBase.cs`, `CasaEngine/Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs`, `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs`, `CompiledMaterial.cs`, `CasaEngine/Framework/Rendering/Draw/DepthBiasRasterizerStateCache.cs`, `MaterialRasterizerStates.cs`, `RenderStateCache.cs`, `SceneDepthPass.cs`, `ShadowPass.cs`, `CasaEngine.Demos/Demos/DepthOffsetDemo.cs`

A surface laid in the plane of another one, for example a road on the ground or a decal mesh on a wall, fights it in the depth test: stripes of the surface below show through. A material can carry a depth bias that moves its surface toward the camera in the depth test only, so that it wins without being moved in the world. It is the hardware depth bias of the graphics API, the one that Unity sets with `Offset <factor>, <units>`. Decisions: ADR-0329. A material without the keys renders exactly as before.

## Keys

Two fields of the `.material`, next to `rasterizer_state`, written only when they are not 0:

| Key | Type | Default | Meaning |
|---|---|---|---|
| `depth_bias` | number | 0 | Constant term, MonoGame's `RasterizerState.DepthBias`. Negative brings the surface closer to the camera. |
| `slope_scale_depth_bias` | number | 0 | Slope term, MonoGame's `RasterizerState.SlopeScaleDepthBias`: multiplies the largest depth slope of the triangle, so it grows for a surface seen at a grazing angle and is 0 for a surface that faces the camera. Negative brings the surface closer. |

```json
{
  "definition_id": "lit-diffuse",
  "rasterizer_state": "CullCounterClockwise",
  "depth_bias": -2e-05,
  "slope_scale_depth_bias": -1,
  "properties": { }
}
```

A value that is not a finite number is refused when it is set (`ArgumentOutOfRangeException`). In code, the same two properties exist on `MaterialAsset` and on the runtime `MaterialBase`. The material inspector does not show them; the remote control of the editor sets them, with the other render states, by `material.set_render_states` (ADR-0331, `docs/editor/editor-remote-control.md`).

## Unit

MonoGame computes `bias = m x SlopeScaleDepthBias + DepthBias`, where `m` is the largest depth slope of the triangle. **The size of one unit of the constant term depends on the backend, the depth format and the implementation**, as it does for `glPolygonOffset` in OpenGL ("an implementation-specific value") and `DepthBias` in Direct3D (scaled by the smallest representable value of the depth format). Measured on one machine (plan T3.2, `CasaEngine.Tests/Rendering/RasterizerDepthBiasGpuTests.cs`), in window depth per unit: about 2 on DesktopGL with a 24-bit depth buffer, 1 with a 16-bit one, and 0.5 on WindowsDX with either. The slope term measured the same on both backends. Tune `depth_bias` on the target backend; prefer the slope term when it is enough. The tests write the measured unit to their output.

## Passes

At compilation, a material with a bias receives a rasterizer state that copies its named preset (culling, fill mode) and adds the two terms. States are created once per (preset, bias, slope scale) triple by `DepthBiasRasterizerStateCache` and shared, so that equal materials keep one reference and the state cache of the colour pass skips redundant changes. Nothing is created at draw time; a runtime `MaterialBase` recomputes its biased state when its state or a term changes.

- `MaterialBase.RasterizerState` and `CompiledMaterial.RasterizerState` stay the preset, without bias; the biased state is `DepthBiasedRasterizerState`.
- **With the bias**: the colour pass of the static meshes (`RenderStateCache.Apply` for a render item, instanced groups included) and the scene depth pre-pass (`SceneDepthPass`), so that the SSAO and the other readers of the pre-pass see the biased surface.
- **Without it**: the shadow pass (`ShadowPass`), which keeps the bias of the light, and the skinned meshes, whose double-sided path is unchanged.

## Limits

- The constant term is not portable between backends or depth formats (see Unit).
- The cache keeps every distinct triple for the life of the process. MonoGame binds a custom state to the first graphics device that uses it: a process that creates a second device cannot share the biased states, like the other custom states of the engine.
- On WindowsDX, MonoGame turns `DepthBias x k` into an integer and keeps the depth format of the first use of the state.
- The runtime JSON format of `MaterialBase` (`rasterizer_state` of the legacy material files) does not carry the bias: it lives in the `.material` only.
- Skinned meshes have no material depth bias.
- Sprites have no material: they carry a [depth offset](oriented-sprites.md#depth-offset), a distance in units of the world that is the same on every backend. Its sign is the opposite: a positive offset is nearer, as a negative bias is.

## Demo

`Depth offset` (Rendering theme): a road and a crossing in the plane of the ground, a box on the road, SSAO and shadows on. `B` (pad `X`) turns the bias of the road materials (`-2e-05`, `-1`) on and off: with it the road is drawn whole; without it, stripes of ground show through. `CASAENGINE_DEPTH_OFFSET_DEMO_BIAS_OFF=1` starts without bias, for a capture.
