# ADR-0399: A bone attachment component follows a bone of its skinned mesh

- **Status**: Accepted, amended by ADR-0413
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-mesh-texture-flipbook-and-bone-attachment/` (`design.md` decisions 4 and 6, questions Q4 answered (a) and Q6 answered (a) by the author on 2026-12-23), branch `chantier/mesh-flipbook-and-bone-attachment`.
- Amended by [ADR-0413](0413-a-bone-attachment-follows-the-drawn-pose-of-its-mesh.md) (Proposed) on 2026-12-23: inside the render scope of the mesh's interpolation clock, the bone is read from the drawn pose (`TryGetDrawnJoint`); outside it, from the logic pose as before.

## Context

- Nothing attaches an object to a bone. The only bone placement is the sound of a cutscene: the translation of `pose.GetTransform(joint)` (model space) transformed by `WorldMatrixWithScale` of the mesh (`CutsceneActionCoroutineFactory.TryGetSoundSourcePosition`, ADR-0317).
- `SkinnedMeshComponent.CurrentModelPose` is public and updated in `Update`; a joint is found by name with `SkeletonDefinition.TryGetJointIndex`.
- The world matrices of a `SceneComponent` (`WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale`) are computed when read: local, times the parent, times the root of the parent entity (`SceneComponent.cs:33-91`). The sprites place themselves with `Position`, the sum of the local positions up the chain (`SceneComponent.cs:113-147`).

How modern engines do it: Godot `BoneAttachment3D` is a node under a `Skeleton3D` that follows one bone; its children follow it. Unreal `AttachToComponent(Parent, AttachmentRules, SocketName)` attaches to a socket or a bone with one rule per channel (location, rotation, scale; `EAttachmentRule`: `KeepRelative`, `KeepWorld`, `SnapToTarget`). Unity parents a `Transform` under the `Transform` of the bone.

## Decision

- A dedicated scene component, `BoneAttachmentComponent` ("Bone Attachment" in the editor), placed under a `SkinnedMeshComponent`, names a bone (`bone_name`) and two channel settings, `follow_rotation` and `follow_scale`, true by default. The position of the bone is always followed; a channel that is not followed keeps the one of the mesh. The three keys are `[SerializedProperty]` properties (ADR-0118).
- Its world matrix is its local matrix, times the bone transform of the current pose reduced to the followed channels, times the world matrix of the mesh, then the root of the parent entity as for any component. Its children follow it like under any parent.
- The three world matrix properties and the `Position` getter of `SceneComponent` become `virtual`; only the attachment overrides them (its `Position` is the translation of its world matrix). The other components compute their matrices as before.
- The joint index is resolved by name the first time the pose of a skeleton is read, and again when the skeleton changes. An unknown bone logs one error that names the entity, the component and the bone, and the attachment follows the mesh alone. A mesh without a pose (no clip) logs one warning and the attachment follows the mesh alone (Q6). `BoneAttachmentComponent.Status` tells which case applies.
- A parent that is not a `SkinnedMeshComponent` fails the initialization of the attachment with an error that names the entity and the component.
- **Update order (decision 6).** The matrices are computed when read, so a draw always reads the pose of the frame. A component that reads the attachment in its own `Update` before the `Update` of the mesh reads the pose of the previous frame. The order is not changed.

## Consequences

- No game code copies a bone position every frame; reading the matrix allocates nothing.
- A virtual call is added to the matrix reads of every scene component, and no branch.
- Godot's rule "children follow" holds for matrices and for `Position`; the additive `Orientation` and `Scale` getters of `SceneComponent` are not changed, so a child that reads them gets the values of before.
- `KeepWorld` and attachment between unrelated entities are not done.

See also: ADR-0400, ADR-0317.
