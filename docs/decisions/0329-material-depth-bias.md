# ADR-0329: A material carries a depth bias applied by the rasterizer state

- **Status**: Proposed
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D12 to D15, answers O9 to O12 of the author), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`.

## Context

- Coplanar geometry, for example a road laid on the ground, fights the ground in the depth test. The engine has no way to let one surface win: the only depth bias is the one of the shadow map, carried by the light (`ShadowLight.DepthBias`, subtracted in `Lighting.fxh`).
- The rasterizer state of a material is a name among three presets, `CullNone`, `CullClockwise` and `CullCounterClockwise` (`MaterialBase.RasterizerStateNames`), stored in `MaterialAsset.RasterizerStateName` and serialized as `rasterizer_state`. The compiler copies the preset into `MaterialBase.RasterizerState` and `CompiledMaterial.RasterizerState`. The colour pass sets it through `RenderStateCache`, which compares states by reference; the scene depth pre-pass and the shadow pass set it themselves; the skinned path sets it too, or `CullNone` for a double-sided mesh.
- MonoGame documents `RasterizerState.DepthBias` and `SlopeScaleDepthBias` with `bias = m x SlopeScaleDepthBias + DepthBias`, where `m` is the maximum depth slope of the triangle (<https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.RasterizerState.html>). The page gives no unit.
- The MonoGame 3.8.5.1 binaries used by the engine (`Directory.Packages.props`), read in their intermediate language with ILSpy:
  - DesktopGL applies `glPolygonOffset(SlopeScaleDepthBias, DepthBias x k)` at each change of the state;
  - WindowsDX builds a Direct3D 11 state once, at its first use, with `DepthBias = (int)(DepthBias x k)`, `SlopeScaledDepthBias = SlopeScaleDepthBias` and no clamp;
  - on both, `k` is 32768 for a `Depth16` target, 8388608 for `Depth24` and `Depth24Stencil8`, and 0 without depth, taken from the depth format active when the state is applied;
  - a state other than the three presets is bound to the first `GraphicsDevice` that uses it: it can no longer be modified, and binding it to a second device throws.
- Unity sets the same hardware bias in a shader with `Offset <factor>, <units>`: `factor` scales the depth slope, `units` the smallest resolvable depth value, and a negative value brings the polygon closer to the camera (<https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-offset>). Godot's `BaseMaterial3D` has no depth bias property (<https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html>).

## Decision

- **D12, data.** `MaterialAsset` gains two additive fields next to `rasterizer_state`: `DepthBias` and `SlopeScaleDepthBias` (`float`, default 0), serialized as `depth_bias` and `slope_scale_depth_bias` only when they are not 0. A missing field reads as 0, so every existing `.material` is unchanged to the byte and renders as before. A non-finite value is refused. The values are the ones of MonoGame's `RasterizerState`, unconverted; a negative value brings the polygon closer to the camera, like Unity's `units`. The size of one unit on each backend is measured first (answer O9; the measurement is recorded below by its task). If the two backends disagree, the bias moves to a clip-space depth offset in the vertex shaders instead.
- **D13, mechanism.** The bias goes through `RasterizerState.DepthBias` and `SlopeScaleDepthBias`, with no shader change. At compilation, a material with a bias receives a state that copies the cull mode of its named preset and adds the bias. The states are cached by the triple (preset, bias, slope scale), so equal materials share one reference, which keeps the reference comparison of `RenderStateCache`. Nothing is created at draw time. The cache lives for the process, like the custom states of the interface backend (`CasaMonoGameRenderInterop`), which assumes one graphics device per process.
- **D14, passes.** The bias applies to the colour pass and to the scene depth pre-pass, so that the SSAO and the other readers of the pre-pass see the road above the ground. It does not apply to the shadow pass (answer O11): the light has its own bias, and the shadow pass uses the unbiased preset of the material.
- **D13 and O10, skinned meshes are excluded.** The skinned path uses the unbiased preset of the material; its double-sided override (`CullNone`) does not change.
- **D15, editor.** The render states are not edited in the material Inspector (answer O12). The bias is written in the `.material` file.

Rejected options:

- **A clip-space depth offset in the vertex shader.** Portable and independent of the depth format, but without a slope term, and it touches every shader of the static meshes. It stays the fallback if the measurement shows units that differ between the backends.
- **A bias converted from resolvable units, like Unity's `units`.** The conversion needs the depth format of the target, which the compiled material does not know, and MonoGame already scales its value by the depth format.
- **One state per draw, or per material without a cache.** A state per draw allocates; a state per material breaks the sharing of equal states by reference.

## Consequences

- A coplanar surface wins the depth test with a small negative `depth_bias`, or a negative `slope_scale_depth_bias` for a surface seen at a grazing angle.
- The runtime JSON format of `MaterialBase` (`LoadRenderStates`, `SaveRenderStates`, the editor's `SaveMaterialBase`) does not carry the bias: it lives in the `.material` only. The name of a biased state reads as the name of its preset.
- The remote command `material.set_property` edits the properties of the material definition only, not its render states: it does not set `rasterizer_state` today, and it does not set the bias either.
- The cache keeps every distinct triple for the life of the process. A process that creates a second graphics device cannot share a biased state with it, like the other custom states of the engine.
- On WindowsDX the integer bias drops the fraction of `DepthBias x k`, and the state keeps the depth format of its first use.

## Measurement (plan T3.2, 2026-12-22)

Measured with `CasaEngine.Tests/Rendering/RasterizerDepthBiasProbe.cs` on one machine (AMD Radeon RX 9060 XT), with the DesktopGL backend of the tests and with the same probe compiled against MonoGame.Framework.WindowsDX 3.8.5.1. The offset is in window depth, toward the camera for a negative value:

| Term | DesktopGL | WindowsDX |
|---|---|---|
| `DepthBias`, `Depth24` and `Depth24Stencil8` | 1.97 to 2.02 per unit | 0.47 to 0.52 per unit |
| `DepthBias`, `Depth16` | 0.98 to 1.03 per unit | 0.47 to 0.52 per unit |
| `SlopeScaleDepthBias` | 1.00 to 1.06 times `m` | 1.00 to 1.06 times `m` |

- Both backends agree on the sign of both terms, on the slope term, and on a state created once and bound again and again, which cannot be modified once bound.
- The constant term differs between the backends, and on DesktopGL between the depth formats. Following answer O9, the mechanism of D13 is therefore not applied until the author chooses how to follow up (open point O17 of the plan). The measurement covers one graphics card and one driver for each backend.
