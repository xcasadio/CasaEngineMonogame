# ADR-0450: A skinned mesh texture region shows flipbook frames by UV redirection

- **Status**: Accepted; the coordinates of `OpacityTexture` amended by [ADR-0462](0462-the-mask-of-a-flipbook-region-follows-the-frame-when-it-is-in-the-same-texture.md)
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-mesh-texture-flipbook-and-bone-attachment/` (`design.md` decision 1, question Q1 answered (a) and Q2 answered (a) by the author on 2026-12-23), branch `chantier/mesh-flipbook-and-bone-attachment`.

## Context

- A skinned model has one base colour texture per mesh (`RiggedModel.RiggedModelMesh.Texture`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:1099-1107`), bound at every draw by `SkinnedMeshRendererComponent` (`DrawRiggedMesh`, `DrawSceneDepthMesh`, `DrawRiggedMeshShadowCaster`).
- `skinEffect.fx` reads no texture coordinate transform. The UV transform of the materials (ADR-0324, ADR-0325) is only used by the static meshes.
- Six pixel shaders of `skinEffect.fx` sample `Texture`: the Blinn-Phong and PBR colour passes, the shadow depth and scene depth passes (for the alpha cut) and the two debug techniques.
- A game needs to animate a detail of a shared texture (eyes that blink, for instance) without writing into the texture and without cutting the model into more meshes.

How modern engines do it: Unreal has the `Flipbook` material function and Unity Shader Graph the `Flipbook` node, which both compute the sub-UV of one tile of an atlas from a time or an index and feed it to a texture sample. Godot 3 has `AnimatedTexture`, a texture whose frames each have their own delay. All of them change the coordinates a texture is sampled with, never the texture itself.

## Decision

- A flipbook of a skinned mesh is a **region**: a source rectangle of the mesh texture, and frames, each a rectangle of the same size elsewhere in the same texture.
- At draw time the renderer writes two constants for every mesh: `SkinnedFlipbookSource` (xy = minimum, zw = size of the source rectangle, in texture coordinates) and `SkinnedFlipbookFrame` (xy = offset from the source rectangle to the current frame rectangle, zw = half a texel). A size of 0 turns the region off: that is what a mesh without a flipbook, the immediate `RiggedModel.Draw` and the end of a renderer flush write.
- In the six pixel shaders that sample `Texture`, a coordinate inside the source rectangle (minimum included, maximum excluded) receives the offset, then is clamped half a texel inside the frame rectangle, so bilinear filtering never reads the texels around the frame (the same precaution as ADR-0325). Other coordinates are returned unchanged. `OpacityTexture` keeps the original coordinates: the region is defined on the base colour texture only.
- The constants are converted from texels at draw time, with the size of the mesh texture (`RiggedModelMesh.Texture`). A mesh without a texture draws its region off.
- Only skinned models get this (Q2). Static models keep the material UV transform and the slot UV offsets (ADR-0324).

## Consequences

- No write into any texture: a texture shared by other models stays unchanged for them, and two instances of a model can show different frames.
- The geometry is not touched: a face that straddles the border of the region is sampled per pixel, so no mesh has to be cut.
- Cost: two constants per mesh draw and one test per pixel.
- Limits: one rectangular region per mesh per draw; frames in the same texture; the test is on the raw coordinates, so a mesh that wraps its coordinates outside [0, 1] must place the region in the coordinates it uses.
- The half-texel clamp protects the full-resolution level only. With a mipmapped texture and a mip filter, the jump of the coordinate at the border of the region can make the hardware pick a smaller level along that border (a thin seam), and smaller levels mix texels around the frame. Not measured; sampling with the derivatives of the original coordinate is the known remedy, not done here.
- A whole-material flipbook (Q1 (b)) and frames in a second texture (Q1 (c)) are not done; they can reuse these constants later.

See also: ADR-0451, ADR-0425, ADR-0324, ADR-0325.
