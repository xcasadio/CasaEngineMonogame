# ADR-0400: A child entity can follow a bone attachment of its parent

- **Status**: Accepted, amended by ADR-0413
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-mesh-texture-flipbook-and-bone-attachment/` (`design.md` decision 5, question Q5 answered (a) by the author on 2026-12-23), branch `chantier/mesh-flipbook-and-bone-attachment`.
- Amended by [ADR-0413](0413-a-bone-attachment-follows-the-drawn-pose-of-its-mesh.md) (Proposed) on 2026-12-23: inside the render scope, a child entity is placed by the attachment on the drawn bone; outside it, on the logic bone as before.

## Context

- A child entity is placed by the root component of its parent entity: every `SceneComponent` of the child multiplies its world matrix by `Owner.Parent.RootComponent` and adds its position (`SceneComponent.cs:33-219`).
- The parent link comes from `Entity.AddChild` (`Entity.cs:820`); the entity file does not write the children of an entity (`EditorEntityJsonSerializer.SaveEntity`).
- ADR-0399 adds `BoneAttachmentComponent`, a component that follows a bone.

How modern engines do it: Unreal `AttachToActor(Parent, AttachmentRules, SocketName)` attaches an actor to a socket or a bone of the root of another actor. Godot and Unity place a node or a `Transform` under the attachment node or the bone.

## Decision

- An entity has an optional `ParentAttachmentName` (JSON key `parent_attachment`, written by the editor only when not empty). It names a `BoneAttachmentComponent` of the parent entity (ordinal name comparison, searched in the root component tree and the other components of the parent).
- It is resolved when the entity is initialized with its world. When it names nothing, or the entity has no parent, the initialization fails with an error that names the entity and the attachment. The resolved component is kept until the parent changes.
- While it is resolved, every place of `SceneComponent` that used the root of the parent entity (the three world matrices, and the position, orientation and scale getters and setters) uses the attachment instead: one branch. Without a name, the placement is the one of before.

## Consequences

- An entity with its own components and script can be carried by a hand, a weapon by a character for instance, and follow the animation.
- The parent link itself is still made by code (`AddChild`), as before.
- The update order rule of ADR-0399 applies: a reader in an `Update` that runs before the mesh's reads the previous pose.

See also: ADR-0399.
