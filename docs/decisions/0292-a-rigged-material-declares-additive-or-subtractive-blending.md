# ADR-0292: A rigged material declares additive or subtractive blending

- **Status**: Accepted
- **Date**: 2026-12-06
- **Source**: this chantier: [mesh-material-blend-modes-tasks.md](../tasks/mesh-material-blend-modes-tasks.md)

## Context

The glTF format gives a material three alpha modes: `OPAQUE`, `MASK` and `BLEND`. `GltfRiggedMaterialReader` translates them into `RiggedMaterialAlphaMode`, and a `BLEND` mesh is drawn in the transparent queue with `BlendState.AlphaBlend` and `DepthStencilState.DepthRead`. The glTF format has no additive or subtractive mode, and the reader read neither material `extras` nor any blending extension.

Sprites already draw additive and subtractive blending (`SpriteBlendMode.Additive`, `SpriteBlendMode.Subtractive`, cached states in `SpriteRendererComponent`). Common engines offer the same choice on 3D materials: `blend_mode` Add / Subtract of `BaseMaterial3D` in Godot, `BlendOp RevSub` in Unity shaders. A rigged mesh could not be drawn that way.

## Decision

- A material declares its blending in the glTF `extras` of the material: `"extras": { "blend_mode": "additive" }` or `"subtractive"`, on a material whose `alphaMode` is `BLEND`. Without the key, or with `"alpha"`, nothing changes.
- Another value, a non-string value, or the key on a material that is not `BLEND`, makes the model fail to load, with an error that names the model and the material.
- The colour of the source is the shader output premultiplied by its alpha, as for `BLEND`: `dst' = dst + rgb · a` (additive) or `dst' = dst − rgb · a` (subtractive, bounded at 0). The alpha of the target is kept.
- Additive and subtractive meshes go through the existing transparent queue, sorted with the other transparent meshes, with `DepthRead`.
- Scope: rigged models (`GltfRiggedModelReader`, the drawing paths of `SkinnedMeshRendererComponent` and `RiggedModel`). `RiggedModelMaterial.BlendMode` (`RiggedMaterialBlendMode`: `Alpha`, `Additive`, `Subtractive`) carries the mode; `Alpha` is the default.

## Consequences

- An artist or a converter can mark a mesh as additive or subtractive in a standard glTF file; tools that do not know the key still load the file as a plain `BLEND` material.
- Static models (`GltfStaticModelReader`) are not covered; the same key could be read there later.
- Per-component material overrides keep their current blending.
- Multiplicative or quarter (`dst + src / 4`) modes are not offered.
- The bounds at 0 and 1 are those of the blender on an 8-bit target. On a floating-point scene target (HDR), additive can exceed 1 and subtractive can go below 0 before tonemapping, as for the additive and subtractive sprites.
- The cached blend states are static, as those of the sprites: they bind to the first graphics device that uses them.
