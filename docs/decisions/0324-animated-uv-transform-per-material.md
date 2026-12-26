# ADR-0324: A static model material carries one animated UV transform, driven by the time of its world

- **Status**: Proposed (D7 amended by ADR-0519: there are no instanced batches)
- **Date**: 2026-12-21
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decisions D2 to D7, approved by the author on 2026-12-21 with the answers O1 to O4), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`.

## Context

- A game that draws terrain or water with scrolling textures needs a texture coordinate offset that moves over time. No static mesh shader offsets its coordinates today: `UnlitTexture.fx`, `LitForward.fx` and `LitPbr.fx` copy `TEXCOORD0` from the vertex unchanged. The only coordinate transform is `DetailTiling`, which scales the coordinates of the detail texture alone.
- The depth pre-pass (`SceneDepth.fx`) and the shadow pass (`ShadowDepth.fx`) read the alpha of the base texture of an `AlphaTest` material (`MaterialBase.ShadowMaskTexture`). A transform applied to the colour passes only would cut the colour and the shadow or depth at different places.
- The per-slot property overrides of a static model reach the shader through a `MaterialPropertyBlock` built from a fixed list of properties per definition (`MaterialInstancePropertyBlockMapper`), applied in the colour pass only (`RenderPass.DrawItem`), not in the depth, shadow or instanced paths. It cannot carry a value that depends on time.
- `RenderContext.GameTime` is the MonoGame clock, which never stops. `GameManager` keeps one scaled total time for every world and passes it in `FrameTime.TotalTime`; it keeps running while a world sleeps. No member of `World` exposes a time.
- `StaticMeshRendererComponent` is a game component shared by every world. `StaticModelSubMeshComponent.Draw` submits its mesh through `AddMesh`, and `Flush` builds one `RenderItem` per sub-mesh. The skinned renderer also calls `Bind` of these materials.
- Other engines (official documentation read on 2026-12-21):
  - Unity: `Material.SetTextureOffset` sets the offset of a texture named by the shader; the example of the page scrolls a texture with `Time.time * scrollSpeed`, written in every `Update` (<https://docs.unity.com/en-us/engine/current/script-reference/unityengine/material/settextureoffset>).
  - Unreal: the `Panner` material expression outputs coordinates that move with its `Time` input at the speed of `SpeedX` and `SpeedY` (<https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine>).
  - Godot: `BaseMaterial3D.uv1_offset` is added to `UV` and `uv1_scale` multiplies it, in the vertex function (<https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html>).
  - glTF: `KHR_texture_transform` carries `offset`, `rotation`, `scale` and `texCoord` per texture, applied as `translation * rotation * scale`, with no animation (<https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_texture_transform/README.md>).

## Decision

- **D2, data.** The `lit-diffuse`, `unlit-texture` and `lit-pbr` definitions gain additive `Vector2` properties in the `Textures` group: `uv_offset` (default `(0, 0)`), `uv_scale` (default `(1, 1)`) and `uv_scroll_velocity` (texture coordinates per second, default `(0, 0)`). They do not carry `SupportsOverrides` (see D5). An absent property takes its default, so existing `.material` files and their rendering are unchanged; a non-finite value is read as the default.
- **D3, formula.** `uv' = uv * uv_scale + o`, with `o = uv_offset + frac(uv_scroll_velocity * t)`. The animated part is computed in C# in `double` and reduced to `[0, 1)`, so the precision holds over a long session; the fixed `uv_offset` is not reduced, so a fixed offset keeps its effect with a clamping sampler. The reduction is invisible with `Wrap` addressing; with `Clamp` addressing a scroll repeats instead of leaving the texture. One transform per material (scale then translation, no rotation), applied to the vertex coordinates in the vertex shader, so to every texture of the material; the detail texture reads `uv' * DetailTiling`.
- **D4, clock.** `t` is the scaled time of the world: `World` accumulates in `double` the `FrameTime.DeltaTime` of every `Update` in a new read-only property. The scroll stops when the game is paused (time scale 0) and while the world sleeps, with no jump when it wakes. The time reaches the renderer through the submission: the component that submits a mesh passes the time of its own world to `AddMesh`, like its world matrix, and `Flush` computes the transform of each `RenderItem`. The renderer does not depend on the world, and two worlds drawn in the same view keep their own clock.
- **D5, game override.** `StaticModelComponent.SetUvOffset(int slotIndex, Vector2 offset)` and `ClearUvOffset(int slotIndex)` store a per-slot offset in arrays of the component, shared with its generated sub-meshes, with no allocation at draw time. An override replaces the animated offset of the material for that slot (`o = offset`, not reduced); the scale stays the one of the material. It applies to the colour, depth and shadow passes.
- **D6, coverage.** Every technique of `LitForward`, `LitPbr` and `UnlitTexture`, and `SceneDepth` and `ShadowDepth` for the `AlphaTest` cut-out. Out of scope, and documented: skinned models (`skinEffect.fx`), `KHR_texture_transform` at import, sprites, tilemaps and particles.
- **D7, shaders and binding.** One constant `float4 UvTransform` (`xy` scale, `zw` offset) per shader, applied in the vertex shader by a function of a shared include `UvTransform.fxh`, default `(1, 1, 0, 0)`. The three material `Bind` methods write the identity, so any path that does not draw a `RenderItem` (the skinned renderer included) draws untransformed. Every site that draws a `RenderItem` then writes the value of the item: `RenderPass.DrawItem`, `InstanceBatcher.DrawInstancedGroup`, `SceneDepthPass.DrawItemDepth` and `ShadowPass.DrawShadowCaster`. The transform is part of the key of the instanced groups.

Rejected options:

- The MonoGame clock (`GameTime`), which never stops, and the shared total time of `GameManager`, which jumps when a sleeping world wakes.
- Reading the time of the world through the camera of the view (`RenderFrame.Camera`): the camera may be absent, and one view may draw meshes submitted by several worlds.
- A rotation, and one transform per texture as in `KHR_texture_transform` or Unity: refused by the author (O1), one constant and one computation per texture.
- A per-slot override through `MaterialPropertyBlock`: colour pass only, a fixed property list, and every `Set` of a value type boxes it.

## Consequences

- Existing materials, scenes and images are unchanged: the defaults give the identity transform.
- A game scrolls a texture by setting `uv_scroll_velocity` in the material, or drives the offset itself per component and slot. The shadow and depth cut-outs of an `AlphaTest` material follow the colour.
- Each `RenderItem` carries the transform, computed once per item and per flush; two instances of one material with different overrides are no longer drawn in the same instanced batch.
- Skinned models, imported texture transforms, sprites, tilemaps and particles do not scroll; the material properties are not overridable per slot in the inspector.
- A scroll with a clamping sampler repeats every `1 / velocity` seconds instead of drifting off the texture.
