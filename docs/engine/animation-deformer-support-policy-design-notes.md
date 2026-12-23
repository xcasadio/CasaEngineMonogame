# Animation Deformer Support Policy: design notes

> **Status:** Design only
> **Verified against:** `de39d5746`
> **Verification:** code
> **Summary:** Import-side policy and future extension points of the deformer support policy, moved from the main document because the code does not contain them.
> **Code:** none (the editor importer converts non-glTF files to glTF with `AssimpToGltfConverter`, and `GltfRiggedModelReader` does not read morph targets)

Main document: [animation-deformer-support-policy.md](animation-deformer-support-policy.md).

> **Checked against the code:** the passages below describe an Assimp-based import path that the code does not contain. `GltfRiggedModelReader` states that non-glTF formats are converted to glTF first (editor side); the editor import does this with `AssimpToGltfConverter` (`CasaEngine.EditorServices/Import/`), and a search for `morph` in `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` finds no morph code (it sets `HasMeshAnimations = false`). `new MorphTarget(` appears only in two test files. This document therefore stays "Design only".

## Supported through import

- Blend-shape style morph targets are supported when Assimp exposes them through mesh animation attachments plus morph animation channels.

## Import conversions

- Assimp mesh bones are converted into the existing rigged-model bone palette and runtime skeleton data.
- Assimp mesh animation attachments are converted into MorphTarget runtime objects.
- Assimp mesh morph animation channels are converted into MorphClip, MorphChannel, and MorphKeyframe runtime objects.
- Empty Assimp UV and color channels are filtered during import so fixed-size Assimp channel arrays do not inflate runtime data.

## Unsupported deformers

- Deformer families that do not lower to bone skinning or Assimp mesh attachments are not supported.
- This includes lattice-style deformers, wire deformers, muscle systems, cloth or physics-driven deformers, and cache-driven geometry deformation paths.
- The importer keeps the base mesh, skeleton, and supported animation data, but does not build runtime objects for those unsupported deformers.
- Files that only rely on unsupported deformers still import, but the unsupported deformation result is absent at runtime.

## Future extension points

- Add graph-aware morph blending so blend trees and layered animation can drive morph weights alongside skeletal pose blending.
- Expand the vertex format and renderer if multiple UV sets or multiple color channels must be morphed at runtime.
- Revisit bounds inflation when morph-heavy content becomes important for culling or editor framing.
