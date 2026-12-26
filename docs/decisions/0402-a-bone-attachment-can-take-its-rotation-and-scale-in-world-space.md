# ADR-0402: A bone attachment can take its rotation and scale in world space

- **Status**: Accepted, amended by ADR-0544
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-world-space-bone-attachment-rule/` (`design.md` decisions 1 and 2, questions Q1, Q2 and Q3 answered (a) by the author on 2026-12-23), branch `chantier/world-space-bone-attachment`.
- Amended by [ADR-0544](0544-position-and-scale-under-a-bone-attachment-follow-its-world-matrix.md) on 2026-12-26: the world scale also holds for the `Scale` of what is under the attachment, and a world rule passes no mirror from above.

## Context

- `BoneAttachmentComponent` (ADR-0426) reduces the bone transform to the followed channels: with `follow_rotation` false the rotation of the bone is replaced by the identity, with `follow_scale` false its scale is removed (`BoneAttachmentComponent.GetBoneMatrix`). Its three world matrices then multiply by the world matrix of the mesh and by the space of the parent entity (`SceneComponent.ToWorldWithScale`, `ToWorldNoParentScale`). A channel that is not followed keeps the one of the mesh: the rotation and the scale of the mesh and of its whole chain of parents stay in the frame of the attachment.
- A child entity that names the attachment (ADR-0427) has it as its parent space (`Entity.ParentSpaceComponent`).
- A game that holds an object at a bone of a character that turns (a sprite in a hand) and wants the object to keep a rotation and a scale chosen in world space must cancel the rotation of the character itself on every frame.

How modern engines do it: Unreal `USceneComponent::bAbsoluteRotation` ("If RelativeRotation should be considered relative to the world, rather than the parent"), with `bAbsoluteScale` and `bAbsoluteLocation`; `EAttachmentRule::KeepWorld` only sets the relative transform at the time of the attachment. Unity `PositionConstraint` moves an object to follow its sources, the rotation being the job of a separate `RotationConstraint`. Godot `Node3D.top_level` makes a node ignore the transform of its parent.

## Decision

- Two `[SerializedProperty]` properties of `BoneAttachmentComponent`, false by default: `AbsoluteRotation` (`absolute_rotation`) and `AbsoluteScale` (`absolute_scale`), named after Unreal's flags. They are copied by the copy constructor. The rule is carried by the attachment only (Q1), not by every `SceneComponent`; the existing keys `follow_rotation` and `follow_scale` are kept (Q2).
- Let `C` be the matrix the attachment has without the rule (local, times the bone reduced by `follow_*`, times the mesh, times the parent space) and `p` its translation. Under either rule:
  - the world position is `p` in all three matrices (Q3): the real place of the bone, taken on the chain with scale, the local offset applied in the frame that `follow_rotation` and `follow_scale` give;
  - the world rotation is `LocalOrientation` when `AbsoluteRotation`, otherwise the rotation of the chain without scale (the current `WorldMatrixNoScale`, a pure rotation whose decomposition is exact);
  - the world scale is `LocalScale` when `AbsoluteScale`, otherwise the decomposed scale of `C`;
  - `WorldMatrixWithScale` = scale × rotation × translation(`p`); `WorldMatrixNoParentScale` = `LocalScale` × rotation × translation(`p`); `WorldMatrixNoScale` = rotation × translation(`p`).
- A channel placed in world space ignores its `follow_*` setting for the rotation or the scale of the attachment; that setting stays the rule of the frame where the local offset applies.
- Without either rule the current computation is kept unchanged, with no decomposition added. The computation allocates nothing.

## Consequences

- A sprite or an entity under the attachment follows the position of the bone and keeps a rotation and a scale chosen in world space, with no code of the game run on every frame.
- What is under the attachment (child component, child entity) is placed in its frame as under any other attachment.
- Existing worlds load and place as before: the keys are optional and false by default; the editor writes them with the other serialized properties.
- Limits: the additive `Position`, `Orientation` and `Scale` getters of `SceneComponent` do not compose rotations, so a child of an attachment whose world rotation is not the identity reads a wrong `Position` (the world matrices, used to draw, are right); the decomposed scale of a chain that mixes rotation and non-uniform scale is not exact (shear), only for a scale channel that is not in world space.
- A world rule on every `SceneComponent` (Unreal's flags on any component, Godot's `top_level`) is not done; it can be proposed when another component needs it.

See also: ADR-0426, ADR-0427, ADR-0452.
