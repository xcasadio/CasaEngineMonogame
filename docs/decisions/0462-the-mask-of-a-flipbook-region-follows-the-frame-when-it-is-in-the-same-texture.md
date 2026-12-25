# ADR-0462: The mask of a flipbook region follows the frame when it is in the same texture

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: this chantier: branch `fix/flipbook-region-mask`; fix approved by the author on 2026-12-25. Amends [ADR-0450](0450-a-skinned-mesh-texture-region-shows-flipbook-frames-by-uv-redirection.md)

## Context

- ADR-0450 redirects the coordinates of the base colour texture inside a region, and keeps those of `OpacityTexture`.
- `OpacityTexture` is the mask of a `MASK` or `BLEND` primitive: the alpha of its imported base colour texture, or of the texture of the mesh when it has no imported material. Unless a material override binds another colour texture, it is the same image as the colour.
- So the region showed the colour of the current frame cut by the alpha of the source rectangle: a frame with another outline was cut by the wrong one, in the colour, the scene depth and the shadow.
- Other engines read the colour and its alpha in one sample, so with one coordinate:
  - Godot reads `albedo_tex` once at `base_uv`, then uses its `rgb` for `ALBEDO` and its `a` for `ALPHA` ([source, 4.3](https://github.com/godotengine/godot/blob/4.3-stable/scene/resources/material.cpp)).
  - Unity (URP) gives the shadow and depth passes the transformed coordinate of `_BaseMap`, and reads its alpha there ([ShadowCasterPass.hlsl](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl), [DepthOnlyPass.hlsl](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl)).

## Decision

- When the mask and the colour come from the same texture, the mask reads the redirected coordinate, with the same half-texel clamp. When they come from two textures, the mask keeps the coordinate of the mesh.
- "The same texture" is the test `SkinnedMaterialCoverage` already made to avoid multiplying one alpha twice, given to the shader in `SkinnedOverrideCoverage.w`: the same `Texture2D`, or the two textures the engine keeps of one imported image (straight and with its transparent texels zeroed). There is no new constant and no option.
- One function, `ComputeSkinnedCoverage` of `skinEffect.fx`, reads the mask for every pass: the colour (Blinn-Phong and PBR), the depth of the nearest layer, the scene depth and the shadow. The rule is there only.
- A mesh the camera does not see gives its regions to the shadow map too (`SkinnedMeshRendererComponent.AddShadowCaster`, [ADR-0429](0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md)). That path submitted no region: its shadow would have kept the shape of the source rectangle, and changed when the mesh left the view.

## Consequences

- The colour, the scene depth and the shadow of a region are cut by the frame it shows, and the shadow is the same whether the camera sees the mesh or not. A component that fades, is tinted or dissolves keeps this mask: these effects apply after it.
- Unchanged: a mesh without a region, or whose flipbook does not apply, draws the same pixels; so does a region on its own image with nearest filtering. With a linear filter, the mask at the border of a region is now clamped like the colour.
- `OPAQUE` primitives have no mask and do not change. The primitives without an imported material and without a cutoff already read their alpha from the redirected colour.
- No sample and no demo changes: the only flipbook of the repository is the one of the texture flipbook demo, whose material is `OPAQUE`. A project with a flipbook on a `MASK` or `BLEND` material changes.
- Limit: with a material override that binds another colour texture, the region moves the colour of that texture while the mask of the mesh stays in place. This differs from Unity, Unreal and Godot, where another material replaces the alpha with the colour (Godot: `material_override` is "used instead of any material set in any material slot of the mesh", [class reference, 4.3](https://docs.godotengine.org/en/4.3/classes/class_geometryinstance3d.html)). It comes from [ADR-0160](0160-skinned-pbr-materials-and-shared-transparency.md), which keeps the coverage of the mesh under an override, and is not changed here.
- Limit: two textures loaded separately from one file count as two textures.
