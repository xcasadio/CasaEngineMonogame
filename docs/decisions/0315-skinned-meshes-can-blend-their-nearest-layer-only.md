# ADR-0315: Skinned meshes can blend their nearest layer only

- **Status**: Proposed
- **Date**: 2026-12-13
- **Source**: this chantier: [skinned-nearest-layer-tasks.md](../tasks/skinned-nearest-layer-tasks.md); the author approved the plan on 2026-12-13 with options (a) for P1 to P4.

## Context

A blended primitive of a skinned mesh is drawn with `DepthStencilState.DepthRead`: it is tested against the depth already written but does not write its own (`SkinnedMeshRendererComponent.DrawRiggedMesh`, the depth override chosen from `SkinnedMaterialCoverage.IsBlend`). It is also left out of the view's scene depth pre-pass of ADR-0116, which writes a view depth into a target of its own, not into the depth buffer. So where a translucent model covers itself on screen (an arm in front of the body, a weapon in front of a leg), every layer is blended: in `Additive` (ADR-0292, ADR-0295) the layers add up, in `Alpha` they stack. A model faded out with one opacity therefore looks thicker where it overlaps itself.

Common engines offer an option that keeps only the nearest surface of a transparent object: Unity HDRP's "Transparent Depth Prepass" surface option adds the polygons of the transparent surface to the depth buffer before the lighting pass ([Lit shader, HDRP 14](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@14.0/manual/Lit-Shader.html)); in ShaderLab such a pass is a pass with `ColorMask 0` and `ZWrite On` ([ColorMask](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-color-mask), [ZWrite](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-zwrite)). Godot 4 has a related "Depth Pre-Pass" mode ([Standard Material 3D](https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html)).

## Decision

- **API (P1).** `SkinnedMeshComponent` gets a runtime property `BlendLayering` of the new enumeration `SkinnedBlendLayering { AllLayers, NearestLayer }`, default `AllLayers`. It is copied by the copy constructor, sent to the renderer by a new `AddMesh` overload (the older overloads pass `AllLayers`), not serialized and hidden from the editor grid, like the properties of ADR-0295 and ADR-0296. An enumeration rather than a boolean leaves room for another way to keep one layer (an offscreen target) without an API change.
- **When the depth is written (P2).** For a component in `NearestLayer`, the depth of all its blended primitives is written once per frame, just before the first colour draw of one of them in the transparent order (the renderer's own sorted list, or the view's `ViewTransparentQueue`).
- **How (P3).** The depth pass uses the same technique, parameters and rasterizer state as the colour pass, with a blend state whose `ColorWriteChannels` is `None` and `DepthStencilState.Default`, so both passes produce the same depth. The colour pass of these primitives keeps `DepthStencilState.DepthRead`, whose test is `LessEqual` without depth writes in MonoGame: the nearest layer passes, the layers behind it fail. All states go through the renderer's `RenderStateCache`.
- **Scope (P4).** Runtime only; serialization and an inspector field are left open.
- `AllLayers` keeps the output of every existing path identical.

## Consequences

- A translucent skinned model can be faded out with one opacity and keep the same intensity everywhere; the additive and alpha modes are both covered.
- Cost: one more draw per blended primitive of a component in `NearestLayer`, without colour writes.
- The depth is written into the main depth buffer. Transparent primitives of other components drawn **before** the depth pass (sorted behind the component) stay visible through it. A transparent primitive of another component that lies behind the component but is sorted **after** its first blended primitive (the queue sorts each primitive by the view depth of its centroid) fails the depth test and is hidden where the component covers it.
- The depth stays in the buffer for the rest of the frame: the renderers drawn after the meshes that test the depth (particles with `DepthTest`, 3D lines) are hidden where the component covers them, whatever their order.
- The depth covers the whole blended primitive, texels of alpha 0 included, because the blend path does not clip: fully transparent regions of a blended primitive (a hair card, a decal) hide what lies behind them. A clip in the depth pass is left out until a need appears.
- Opaque and masked primitives of the same component already write their depth; the depth pass only covers the blended ones.
- Static meshes are not covered.
