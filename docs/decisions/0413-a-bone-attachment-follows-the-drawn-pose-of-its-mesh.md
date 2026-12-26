# ADR-0413: A bone attachment follows the drawn pose of its mesh

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/follow-drawn-pose-in-bone-attachment/` (`design.md` decisions 1, 2, 4 and 5; questions Q1 to Q5 answered with the recommendations by the author on 2026-12-23), branch `chantier/attachment-drawn-pose`.
- Amends [ADR-0426](0426-a-bone-attachment-component-follows-a-bone-of-its-skinned-mesh.md) (which pose the attachment reads) and [ADR-0427](0427-a-child-entity-can-follow-a-bone-attachment-of-its-parent.md) (what places a child entity while it is drawn).

## Context

- `BoneAttachmentComponent.GetBoneMatrix` reads its bone in `SkinnedMeshComponent.CurrentModelPose`, which is always the logic pose. Every world matrix of the attachment, its `Position`, its `Orientation`, the world-space rule (ADR-0402), the components under it and a child entity that names it (ADR-0427) go through that read.
- With a render interpolation clock (ADR-0350), the root of the mesh's entity is drawn interpolated inside the render scope, and the mesh is skinned from a pose blended between its two last steps. The bone of the attachment is not: what it holds is drawn with the interpolated root and the bone of the last step, up to one step away from the drawn hand, by an amount that changes from frame to frame.
- `SkinnedMeshComponent.TryGetDrawnJoint` (ADR-0369) already returns, by value, the model-space joint of the drawn hierarchy inside the scope of the mesh's clock, and the logic joint outside it; it returns false when no drawn pose can be read (synchronous capture before the first render pose, an animation runtime that is not the one of the current model).

- At world entry, `SkinnedMeshComponent.InitializeWithWorld` called its base first, which initializes the child components and reads their world matrices, and only then acquired its model by `SkinnedMeshAssetId` and created its animation runtime. A bone attachment under a mesh loaded with the world therefore read its bone before the pose existed and wrote its "no animated pose" warning once. The runtime creates its pose when it is built (`SkinnedMeshAnimationRuntime.ModelPose`).

How modern engines do it: Unreal sockets are "dedicated attach points within the hierarchy of your Skeleton" to which objects and actors are attached (Skeletal Mesh Sockets). In Unity a bone is a `Transform`, and "Every Transform can have a parent, which allows you to apply position, rotation and scale hierarchically": a child of a bone follows the bone as it is drawn. In Godot, `BoneAttachment3D` "selects a bone in a Skeleton3D and attaches to it"; with physics interpolation "the child's inherited transform will still be interpolated if the parent is moving", while the ordinary global transform gives the current physics tick and `get_global_transform_interpolated()` is kept for special cases such as cameras (Advanced physics interpolation).

## Decision

- Inside the render scope of the clock of the root of the mesh's entity, the attachment takes the transform of its bone from `TryGetDrawnJoint`; the reduction to the followed channels and the world-space rule apply unchanged. The bone is still resolved on the logic pose.
- Outside the scope, or when the mesh has no clock, the attachment computes exactly what it computed before, from the logic pose. Gameplay, physics, audio, cutscenes and traces, which read in updates, keep the position of the logic step.
- Always on (Q1): no serialized setting, no format change.
- Fallback (Q2): when the drawn joint cannot be read inside the scope, the attachment takes the logic bone, with no error and no warning; `Status` stays `FollowingBone`.
- No explicit logic reader (Q3): the rule of ADR-0350 applies, the same getters give the drawn state inside the scope and the exact state outside it; code that needs the exact state reads it outside `Draw`.
- The pose exists before the children enter (author decision of 2026-12-23): `SkinnedMeshComponent.InitializeWithWorld` acquires its model and creates its animation runtime before it calls its base, which initializes the child components; creating the runtime also preloads its event sounds and registers the synchronous render pose. The preparation shared with a change of asset runs after the children entered: it repeats these steps and binds the texture flipbooks. An attachment loaded with the world finds the pose at its entry and writes no warning, as a socket is resolved once its mesh is ready.
- Reading allocates nothing in steady state: the drawn hierarchy is computed once per scope version and alpha and shared with the palette of the mesh.

## Consequences

- What a bone attachment holds (a component under it, a child entity) is drawn on the bone as it is drawn, at every alpha. A camera that follows such an entity at render time targets the same place.
- An effect element anchored to what an attachment holds does not read the drawn bone: it takes its place from its anchor in logic and is drawn between its places of the two last steps (ADR-0378). When the bone turns within a step, the element follows the chord and the held object the arc.
- A project with a clock sees its held objects drawn at another place than before inside `Draw`; a project without a clock sees nothing change.
- During the single frame before the first render pose of a synchronous clock, a child can be drawn on the logic bone; the mesh itself is not submitted in that frame.
- In a hosted game with a clock, the editor gizmo reads the box of a component under an attachment at the drawn bone, like the image.
- Culling and the spatial index stay on the boxes computed in updates (ADR-0350).

See also: ADR-0350, ADR-0369, ADR-0370, ADR-0378, ADR-0402, ADR-0426, ADR-0427.
