# ADR-0547: Position and scale under a bone attachment follow its world matrix

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-fix-transforms-under-bone-attachments/` (`design.md` decisions 1 to 4; the scale rules decided by the author on 2026-12-26, questions Q1 to Q5 answered with the recommendations the same day), branch `chantier/bone-attachment-scale`.
- Amends [ADR-0432](0432-world-pose-follows-the-matrices.md) (the world `Scale` and the write of `Position` when a bone attachment is in the chain) and [ADR-0402](0402-a-bone-attachment-can-take-its-rotation-and-scale-in-world-space.md) (what the world rule gives to what is under the attachment).

## Context

- The world matrix of a bone attachment is its local matrix, times the bone reduced to the followed channels, times the world matrix of the mesh; under a world rule it is a scale and a rotation at the place of that product (`BoneAttachmentComponent.WorldMatrixWithScale`).
- `SceneComponent.Scale` multiplied the `LocalScale` of every ancestor. It read neither the bone nor the world rules, so an animated sprite of scale 1 under an attachment with `AbsoluteScale` and a mesh scaled to 0.01 was drawn at 0.01 while its matrix gave 1. The write of `Position` of an attachment inverted the matrix of the mesh without the bone.
- `ScreenTexelGrid` rebuilt the chain without the bone. `VisualEffectRuntime.FindRenderClock`, `SharesRenderClock`, `SkinnedMeshComponent.IsDrawnJointSpatialParent` and the gizmo of the editor went from an entity to the root of its parent entity, past the attachment the entity names (ADR-0427).

How modern engines do it: Unreal describes `absolute_scale` as "If RelativeScale3D should be considered relative to the world, rather than the parent" ([SceneComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/SceneComponent)). Godot describes `Basis.get_scale()` as "Returns the length of each axis of this basis, as a Vector3" ([Basis](https://docs.godotengine.org/en/stable/classes/class_basis.html)). Unity says `lossyScale` "attempts to match the actual world scale as much as it can" ([lossyScale](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/transform/lossyscale)). The sign rule by axis is this engine's own (ADR-0432).

## Decision

- **Size.** When the component or one of its ancestors is a bone attachment, each axis of `Scale` is the local scale times the length of that axis once turned by the local rotation and multiplied by the frame of the parent. That frame holds the bone, and its scale when `FollowScale` is true.
- **World scale.** The `Scale` of an attachment with `AbsoluteScale` is its `LocalScale`, read and written exactly. Nothing above the attachment changes the size or the sign of what is under it.
- **Sign.** The rule of ADR-0432 stays: the product, on the axis of the same name, of the signs of the parent scales and of the local scale. Two limits:
  - Under `AbsoluteRotation` alone, the matrix carries no mirror: neither the sign of the attachment nor those above it reach what is under it. The attachment itself keeps the sign of its own local scale only, so a written value reads back.
  - A negative scale of the bone counts for the size, not for the sign: the matrix of the bone does not say which axis carried the minus.
- **Writing.** `Scale` divides by the same factor and leaves a crushed axis unchanged. `Position` of an attachment goes through the inverse of the bone times the mesh; a frame whose determinant is under 1e-12 in absolute value changes nothing.
- **One hierarchy.** The texel grid, the two searches of a render clock, the drawn joint binding and the gizmo climb by `SceneComponent.SpatialParent`. The grid enters an attachment under a world rule with its world matrix, as one block. `BindDrawnJointXZ` refuses a mesh whose entity is placed by an attachment of the source.

A chain without a bone attachment keeps its values to the bit. Reading and writing allocate nothing.

## Consequences

- An animated sprite, a video sprite or a turned tile map under a bone attachment is drawn at the size of its matrix; it was drawn at another size when the bone was scaled, or when the attachment took its scale in world space under a scaled mesh.
- Under a mirrored mesh, an animated sprite held by an attachment with `AbsoluteScale` or `AbsoluteRotation` is no longer flipped. A project that compensated by hand sees its picture change. There is no compatibility mode.
- `Scale` depends on the pose at the time of the read, as `Position` does. Inside the render scope it follows the drawn bone (ADR-0413).
- Physics bodies keep the size set on their own component (ADR-0432): the size of a bone changes the picture, not the bodies.
- A static sprite that faces the camera keeps its own rule (ADR-0452): it is still flipped by a mirror above an attachment with `AbsoluteRotation` alone.
- A read of `Scale` under an attachment composes a world matrix, so it costs more than on another chain.
- Above an attachment under a world rule, the texel grid is computed in single precision.
- No file format and no public signature changes.

See also: ADR-0301, ADR-0350, ADR-0402, ADR-0413, ADR-0426, ADR-0427, ADR-0432, ADR-0452, ADR-0461.
