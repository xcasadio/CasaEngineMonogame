# ADR-0509: Debug views draw with a replacement shader

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-debug-render-views/design.md` (D4)

## Context

The debug views of a running game (base colour, normals, depth, overdraw) must show the three ways meshes are drawn: static,
instanced and skinned. `LitForward.fx` has 28 techniques and `LitPbr.fx` 12, so a debug variant inside every material shader would
multiply them. `skinEffect.fx` held two debug techniques with no caller, `RiggedModelNormalDraw` (which mixed the normal view with
lighting) and `SkinedDebugModelDraw`.

## Decision

- A debug view replaces the shader at draw time; the material is never written.
- `DebugView.fx` holds one technique per view for static vertices (its instanced techniques were removed on 2026-12-25 with the
  instanced rendering of the engine, ADR-0519). `skinEffect.fx` holds the same
  views for both skinning modes, over the vertex shaders of its colour techniques.
- The normals view shows the normal the lighting uses: a second static technique, `DebugNormalsMapped`, reads the normal map
  of a mesh whose lit technique reads it, and the skinned technique turns the normal on the back of a double-sided face
  ([ADR-0518](0518-the-seen-side-of-a-double-sided-skinned-face-comes-from-geometry.md)).
- The lighting-only and no-texture views are not replacement shaders: the materials draw with their own shaders, which pay
  nothing for the tools, and read a white texture instead of theirs. A material whose cut-out or blending reads the alpha of its
  texture gets a copy of it with white colours and the same alpha, drawn on the graphics card by `DebugWhiteCopy` in
  `DebugView.fx` before any view of a render, with no readback. The copies are released with the view, the tools and their
  source. Rejected: a uniform in every material shader, which the games would pay for; keeping the textures of cut-out
  materials, which would leave the view incomplete.
- A view cuts the pixels the ordinary shader cuts (alpha test, camera occlusion dither, and for skinned meshes coverage and
  dissolve) and applies the depth warp and the texture coordinate transform. The colour pass of a PBR skinned material also
  cuts on the base colour alpha: the caller of a skinned view writes `DebugBaseColorAlphaCut` = 1 for such a material.
- A surface whose blend is not opaque stays see-through (added 2026-12-26): `Unlit` draws it with the blend of its material,
  multiplying by the alpha when the ordinary shader does it itself. `Normals` and `Depth` are values and are never blended: they
  cut the pixels of zero alpha and write the others. `Overdraw` counts every computed pixel.
- The views write display values: no colour decoding, so what is read back is what the shader computed.
- The two techniques with no caller are removed, without `[Obsolete]`.

## Consequences

- A project effect with its own vertex deformation is not reproduced by a replacement shader. The tool that switches views counts
  what it cannot replace.
- The vertex colour of a static mesh is not part of the static views; the skinned views multiply it.
- `DebugView.fx` is not in `BuiltInShaderCatalog.RuntimeShaders`, the list the editor watches, while nothing rebinds it on a source
  change.
- The instanced techniques read the instance stream of `InstanceData`. When this was decided, no other shader of the engine read it,
  and no code of the engine set `ShaderFeature.Instanced`: the instanced draw of the ordinary materials is not exercised by the
  engine today.
