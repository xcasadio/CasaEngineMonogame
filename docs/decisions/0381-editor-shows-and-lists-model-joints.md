# ADR-0381: Editor shows and lists the joints of a model

- **Status**: Proposed. Amended by [ADR-0395](0395-declared-attach-points-are-not-skeleton-bones.md) (D1 and D5: a joint of the skin palette may be declared an attach point by a key of the asset, and is then a point; the author lifted the refusal of a new key for it)
- **Date**: 2026-12-21
- **Source**: [Editor joint picker plan](../tasks/editor-joint-picker-tasks.md), D1–D9 and O1–O10

## Context

Every node of a glTF scene becomes a node of the rigged model and a joint of its `SkeletonDefinition`, with or without a mesh or a skin (`GltfRiggedModelReader`, `RiggedModel`). A node that is not a skin bone has `SkinPaletteIndex = -1`. Every action that cites a bone (`PlaySound`, `PlayEffect`, `PlayCameraTrack`, the points of `CameraShot`, the anchors and `velocity_frame` of a `.vfx`) resolves it by name through `CutsceneActionCoroutineFactory.TryGetJointSource`, in the skeleton of the logical pose (`SkinnedMeshComponent.CurrentModelPose`), and fails when the mesh has no pose. An empty named node under a bone is therefore already an attach point at runtime. The editor, however, shows no joint, and every `bone` field of the cutscene detail panel and of the `.vfx` inspector is free text. The validators accept a `bone` only under a single `target`, never under `targets`.

## Decision

- **D1.** An attach point is an empty named node of the glTF, child of a bone; it is cited by the existing `bone` key. No format changes; no key is added or renamed. (Amended by ADR-0395: a node may also declare itself an attach point with `extras.attach_point`, which matters when it is in the skin palette.)
- **D2.** The editor viewport can show the bones and the points of the skinned models of the world it shows.
- **D3.** The `bone` fields of `PlaySound`, `PlayEffect`, `PlayCameraTrack`, `CameraShot` (`eye`, `focus`) and of the `.vfx` anchor and `velocity_frame` become a list of the joints of the bound model when the preview knows it, and stay free text when the entity is bound only by the `Play()` of the game.
- **D4.** A test pins the runtime path: an empty node under a skin bone is found by `PlaySound` and `PlayEffect`, with the offset of the node.
- **D5.** A joint is a **bone** when `SkinPaletteIndex >= 0`, a **point** otherwise (amended by ADR-0395: a declared attach point is a point, whatever its palette). The list shows `name` for a bone and `name (point)` for a point; the value written is always the name alone.
- **D6.** The list is strict, like the entity list of the cutscene panel (ADR-0136): `(none)` writes the empty value, a value the bound model does not have stays as it is, marked `(missing)`, and is never erased. No free text next to a list.
- **D7.** The joints offered are the ones the runtime would read: the mesh `PlayClip` would animate, the skeleton of `CurrentModelPose`, in skeleton order. Without a pose there is no list (free text), as the runtime fails without a pose; there is no fallback on `SkeletonDefinition`. A `$role` is resolved to the entity the preview binds, kept only when it is a top-level entity of the world, compared by reference, as the runtime does.
- **D8.** The viewport overlay reads the logical pose and `WorldMatrixWithScale` of the mesh. It is off by default and kept as a view preference (`ShowJoints`, key `show_joints`).
- **D9.** Under `targets`, a `bone` is never valid; when `targets` is not empty, no list is offered and the field stays text, with the validator message.
- The `child_path` descent of an effect anchor moves out of `VisualEffectRuntime` into an internal helper (`EffectChildPath`), with the same messages, so the editor resolves a child entity as the runtime does. This is the only runtime change.
- The joints the selected action or element cites are highlighted in the viewport, even with the Joints button off. No 3D text label is drawn.

## Consequences

The `.cutscene`, `.vfx`, `.model`, glTF and world files stay byte for byte the same after opening, picking a value already present and saving. A point is authored in the modelling tool or by a converter, not in the editor: the editor neither creates, moves nor renames a point. A model with a separate `.skeleton` shows the points only when that skeleton has them, in the same order and under the same names as the model. The overlay draws the logical pose: when the preview interpolates the drawing (ADR-0350), the joints may lag the drawn skin by at most one step. A joint is checked only when the action starts, as before; the static validators do not know the bound model.

## Alternatives considered

- Attach points declared outside the glTF (in the `.model` or a new asset), or a new `socket` key: a format change the author refused.
- Free text next to the list: the list would no longer be a guarantee of what the runtime finds.
- A fallback on `SkeletonDefinition` without a pose: it would offer names the runtime cannot resolve.
- Joints common to every entity of `targets`: it would help to write a document the validators refuse.

## Modern equivalents

- Unity: an attach point is a `Transform` child of a bone, made in the modelling tool or in the editor; the fields that aim at it take an object reference.
- Godot: `BoneAttachment3D` follows a bone chosen in a list of the bones of its `Skeleton3D`.
- Unreal: sockets are added in the skeleton editor, and the socket fields of notifies and components are lists of the sockets and bones of the mesh.
- Assumed gap: this chantier does not create or move a point in the editor; the point comes from the source file.
