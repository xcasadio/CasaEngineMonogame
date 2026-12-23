# ADR-0389: Effect anchors choose the source of their axes, and effect meshes take a position track

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: [plan](../tasks/effect-anchor-axes-hdr-tasks.md), phases 1 and 2, O1 to O9 and O18, reserve R5 of the plan review; approved on 2026-12-22 by the coordinator in the absence of the author

## Context

The anchor of a `.vfx` element ([ADR-0351](0351-visual-effect-assets.md)) reads its position and its rigid axes from one source: the joint of its bone, or the root of its target without a bone ([ADR-0385](0385-effect-anchors-root-axes-and-bone-walks.md)). `AnchorState.TryRead` reads one rigid frame (`TryReadRigidFrame`), turns the offset by its rotation when `offset_in_bone_space`, orients the element by it when `inherit_bone_rotation`, and gives it to the emitters (`WorldEmissionRotation`). A game that wants an element at a bone, but turned with the body, has to read the bone and the root itself and play one effect per element with a fixed anchor.

The model of a `mesh` element is placed with its origin at the anchor: the root of the element takes the position of the anchor, the scale of the `scale` track and the orientation of `rotation_degrees` and of the `rotation` track ([ADR-0384](0384-effect-mesh-rotation-flipbook-and-particle-rows.md)). The offset of the anchor is fixed for the life of the element. A model that grows around a point away from the anchor cannot be written.

Modern engines (official documentation, read for this chantier):

- Unreal `FAttachmentTransformRules` has separate rules for location, rotation and scale: "LocationRule: The rule to apply to location when attaching", "RotationRule: The rule to apply to rotation when attaching" ([FAttachmentTransformRules](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/FAttachmentTransformRules)).
- Unity has separate `PositionConstraint` and `RotationConstraint` components, each with its own sources; `RotationConstraint.rotationAxis` is "The axes affected by the RotationConstraint" ([PositionConstraint](https://docs.unity3d.com/ScriptReference/Animations.PositionConstraint.html), [RotationConstraint](https://docs.unity3d.com/ScriptReference/Animations.RotationConstraint.html)).
- Godot 4 `RemoteTransform3D` updates the position, the rotation and the scale of a node under three separate flags, `update_position`, `update_rotation`, `update_scale` ([RemoteTransform3D](https://docs.godotengine.org/en/stable/classes/class_remotetransform3d.html)).
- A child transform has a local position "relative to the parent transform" (Unity [Transform.localPosition](https://docs.unity3d.com/ScriptReference/Transform-localPosition.html)): its own scale and rotation do not move it.

## Decision

- **Axes source.** An anchor of a `mesh` or `particles` element takes `axes`: `bone` (the default, not written), `root` or `root_yaw`. The position of the anchor does not change source: the joint of its bone (fixed or drawn by a bone walk), in the pose that `bone_pose_sample` chooses, or the root without a bone.
  - `root`: the rigid rotation of the root of the resolved entity (the target or its `child_path` descendant), from `WorldMatrixWithScale` with scale and shear removed, by the computation of the anchor without a bone of ADR-0385.
  - `root_yaw`: only the heading of that rotation about the up of the world (`ResolveUp`): a rotation of angle θ about up, θ being the signed angle, about up, from the projection of the world forward to the projection of the forward of the root on the plane orthogonal to up. A projection shorter than 1e-6 makes the anchor unreadable (one warning, as any unreadable anchor).
  - `inherit_bone_rotation` orients the element by the chosen axes; `offset_in_bone_space` expresses the offset in them; `offset_turn` turns about their +Y. The keys keep their names.
  - Refused by the validator and at start: `axes` on a `trail` (its base and tip are in the axes of its bone); `axes` without `inherit_bone_rotation` nor `offset_in_bone_space` ("has no effect"); `axes: root` without `bone` nor `bone_walk` (those are already the axes of an anchor without a bone, one spelling per meaning); an unknown value. `root_yaw` is allowed without a bone. `velocity_frame` does not change.
  - With `bone_pose_sample: step_start`, the position is the bone at the start of the step and the axes are those of the root at its current logic matrix: there is no step-start sample of a root.
- **Position track.** A `mesh` element takes a `position` track (`VisualEffectProperty.Position`, added last): three numbers in metres, `{x, y, z}`; `step`, `linear` by default or `ease`; `scale_by`, `min` and `max` apply to each axis. No other element type takes it. At each step (or each advance on the world time), the position of the root of the element is the position of the anchor plus R × the value of the track, where R is the rotation of the anchor when `offset_in_bone_space`, the identity (world axes) otherwise. It is added after `ground_height`. The `scale` track and the orientation of the element (`rotation_degrees`, `rotation`) do not change it: the model grows and turns about its own origin, placed at the pivot. With `follow: false` the anchor keeps its last placement and the track is still applied at every step. An element without an anchor of its own takes the anchor of the play; with neither, the play is refused as before ("the element has no anchor and the play gives none"), so the track always has the position of an anchor as its base (reserve R5, answered by the existing refusal). While the anchor has never been read, the element keeps its place and the track is not applied.
- **Format.** `.vfx` version 9 (`PlacementVersion`), written only when an anchor has `axes` other than `bone` or when a `position` track exists. A file that uses neither keeps its version and its bytes. A version 9 key read under an older version is refused with "requires visual effect version 9" and the path of the key; a reader of version 8 refuses a version 9 file.
- **Editor.** An anchor shows an **Axes** row (`Bone`, `Root`, `Root yaw`) next to the two axis options; the `position` track is offered in **Tracks** and on the timeline of a `mesh`. Every edit goes through the history.
- **No allocation** by step.

## Consequences

- **Deliberate differences from the modern engines.** No `pivot` key in the space of the model: a pivot inside the model is set by the origin of the model, a pivot away from the anchor by the `position` track. No `position` track on `particles`, `bound_meshes` nor `trail`. The heading of `root_yaw` is defined about the up of the world, not about an axis chosen per anchor.
- **Known limit.** With `step_start` the position and the axes are read at two instants (the bone at the start of the step, the root at the logic matrix): at the step where the root jumps while the pose compensates it, the element turns one step early relative to its position.
- A game places an element at a bone with the axes of the body, or makes a model grow around a point away from its anchor, without reading the pose itself.
- Readers of version 8 refuse the new files. The `.particle` and `.cutscene` formats do not change.
