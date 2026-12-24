# Animation Deformer Support Policy

> **Status:** Partial
> **Verified against:** `de39d5746`
> **Verification:** code, build, tests
> **Summary:** Which deformation paths the runtime supports (bone skinning, morph targets) and the limits of morph application. Morph data import is not in the code; see the design notes.
> **Code:** `SkinnedMeshAnimationRuntime`, `MorphVertexApplicator`, `MorphTarget`, `MorphClip`, `RiggedModel.OverrideRuntimeMorphAssets`, `SkinningModeShaderResolver`, `SkinnedMeshBounds`

The import side of this policy (what the importers convert, empty-channel filtering, unsupported deformer families): [animation-deformer-support-policy-design-notes.md](animation-deformer-support-policy-design-notes.md).

## Supported deformers

- Bone skinning with mesh bone weights, on the GPU, in two modes: linear blend and dual quaternion (`SkinningModeShaderResolver`, techniques `RiggedModelDraw*` of `skinEffect.fx`).
- Morph targets (blend shapes): the runtime holds them as `MorphTarget` and `MorphClip` / `MorphChannel` / `MorphKeyframe` objects on `RiggedModel` (`MorphTargets`, `MorphClips`), and applies them.

## Runtime application order

- `SkinnedMeshAnimationRuntime.GetVertexBufferOverride` applies the morph deltas on the CPU in mesh local space (`MorphVertexApplicator.Apply`: positions, normals, tangents, bitangents, one UV set, one vertex colour), into an instance vertex buffer.
- The morphed vertices then go through the normal GPU skinning path, linear blend or dual quaternion alike.
- A `MorphClip` is found by the name of the animation clip being played (`_morphClipsByName`); a channel is resolved by its mesh index, then by its mesh name, and skipped when neither resolves, so it never mutates another mesh.

## Static models

The above is about skinned models. The morph targets and weight animations of a glTF without a skeleton go into its `.staticModel` and are played by a visual effect, by other code (`StaticMorph`, `StaticMorphBlender`, `StaticMorphMeshInstance`); see [visual-effects.md](visual-effects.md#morph-clips) and [ADR-0410](../decisions/0410-effect-meshes-play-morph-targets-read-from-gltf.md).

## Limitations

- Runtime morph application targets the single UV set and the single vertex-colour channel of `VertexPositionTextureNormalTangentWeights`. `MorphTarget` keeps additional UV and colour channels in its data, but `MorphVertexApplicator` applies channel 0 only.
- Morph weights follow direct clip playback and cross-fade transitions only (`UpdateMorphWeights`): with an animation graph playing, morph weights stay at their defaults; layers and IK add no morph blending. The morphs loop on the duration of the morph clip while the skeleton loops on the loop period (D10 of [the review](../audits/retrodoc-review-skeletal-animation.md)).
- Runtime morphing uses per-instance vertex buffers (`MorphRuntimeMesh.VertexBuffer`); the shared `RiggedModel` vertices are copied, not mutated. While a morph weight is non-zero, the whole vertex buffer is sent to the GPU every frame (D18 of [the review](../audits/retrodoc-review-skeletal-animation.md)).
- Mesh bounds do not follow the current morph weights: `SkinnedMeshComponent.GetBoundingBox` widens the skinning boxes of each mesh once by the farthest reach of its morph targets, the sum of their positive, then of their negative, moves (`SkinnedMeshBounds`). A target holds absolute positions, so its move is the target position minus the vertex, as `MorphVertexApplicator` applies it (D22 of [the review](../audits/retrodoc-review-skeletal-animation.md)). The bounds enclose any weights in [0, 1]; a larger or negative weight can leave them.
- Morph assets are not produced by any importer in the repository: `RiggedModel.OverrideRuntimeMorphAssets` is the only entry point, and in this repository only tests build a `MorphTarget` (`CasaEngine.Tests/Animation/MorphVertexApplicatorTests.cs` and `CasaEngine.Tests/Rendering/SkinnedMeshBoundsTests.cs`), and nothing, tests included, calls `OverrideRuntimeMorphAssets`.

Decisions: see [ADR-0026](../decisions/0026-animation-deformer-support-policy-and-motion-matching-rd.md).
