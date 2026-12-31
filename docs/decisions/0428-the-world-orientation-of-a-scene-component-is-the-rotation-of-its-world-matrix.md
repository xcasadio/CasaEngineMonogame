# ADR-0428: The world orientation of a scene component is the rotation of its world matrix

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/archive/2026-12-31-fix-scene-component-world-orientation/` (`design.md` decisions 1 to 3, questions Q1 to Q3 answered with their recommendations by the author on 2026-12-23), branch `chantier/fix-scene-orientation`.

## Context

- `SceneComponent.Orientation` added the quaternions of the chain instead of composing them: `LocalOrientation`, plus `Parent.Orientation`, plus `Owner.ParentSpaceComponent.Orientation` (`CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:133-150` before this change). The sum of two unit quaternions is neither a composition nor a unit quaternion: with two identities it is `(0, 0, 0, 2)`.
- The setter multiplied the value by the inverses of these wrong parent values (`SceneComponent.cs:151-166` before this change); writing then reading did not give the written value. `Forward` and `Up` transform an axis by `Orientation` (`SceneComponent.cs:205-206` before this change), so they were wrong under a turned parent too; `LightComponent.Direction` is `Forward` (`LightComponent.cs:66`).
- The world matrices compose the local matrix with the parent and with the space of the parent entity (`SceneComponent.cs:38-89`, through `ComposeWorldMatrixWithScale` and `ComposeWorldMatrixNoScale`); the drawing uses `WorldMatrixWithScale`. `WorldMatrixNoScale` multiplies matrices without scale only, so its 3 × 3 part is a pure rotation up to rounding, as long as the local orientations of the chain are unit quaternions. `BoneAttachmentComponent` overrides the world matrices to put the bone in them (ADR-0426), but `Orientation` is not virtual.
- `AudioScenePose` already read the pose from `WorldMatrixNoScale` to avoid the defect (`AudioScenePose.cs:9-11` before this change).
- Without a parent and without a parent entity space, the getter returned `LocalOrientation` and the setter wrote it unchanged: that path was exact, and the tests of the repository that read `Orientation` at the root of an entity compare it, for many of them, with exact equality.

How modern engines do it: Unity `Transform.rotation` is "A Quaternion that stores the rotation of the Transform in world space", with a getter and a setter (https://docs.unity.com/en-us/engine/current/script-reference/unityengine/transform/rotation), next to `Transform.localRotation`. Godot `Node3D.global_basis` is the "Basis of the global_transform property. Represents the rotation, scale, and shear of this node in global space", and `global_rotation` "is obtained from global_basis's rotation" (https://docs.godotengine.org/en/stable/classes/class_node3d.html). Both derive the world rotation from the composed world transform. The Unreal API page of `USceneComponent::GetComponentRotation` could not be read (the page renders by script, the older documentation answers 403), so it is not cited here.

## Decision

- **Path without a parent.** When the component has no `Parent` and its entity has no parent space, `Orientation` reads `LocalOrientation` and writes `LocalOrientation = value` unchanged, as before.
- **Read under a parent.** Otherwise `Orientation` is `Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(WorldMatrixNoScale))`. Reading through the virtual matrix gives the rotation of the matrix the drawing is built from (the drawing uses `WorldMatrixWithScale`, which differs only by the scales), the bone of an attachment included, without a second composition of the chain.
- **Write under a parent.** Otherwise, with `F = Invert(LocalMatrixNoScale) × WorldMatrixNoScale`, the frame in which the local matrix is multiplied (it holds the bone for an attachment), the local orientation becomes the normalized rotation of `CreateFromQuaternion(Normalize(value)) × Invert(F)`. Reading back gives `Normalize(value)` to single precision rounding (Q and -Q being the same rotation). A zero quaternion is not a rotation and gives NaN, as `Quaternion.Normalize` does. The local position and scale are not changed.
- **Presented render-time pose.** While a component presents a local matrix at render time (`TryGetPresentedLocalMatrix`, the render interpolation of a perspective camera), the getter returns the rotation of that matrix composed with the parents (`ComposeWorldMatrixNoScale`), as the world matrices do, with or without a parent. The setter still writes `LocalOrientation`, and under a parent `F` is computed from the presented matrix, the one `WorldMatrixNoScale` holds, not from the drawn local matrix that `LocalMatrixNoScale` returns inside the render scope. Writing a transform while the world is drawn is a developer error (ADR-0350, an exception in `DEBUG`); in other builds such a write is relative to the parent frame (`SceneComponentPresentedOrientationTests`).
- `Forward` and `Up` keep their code and follow. No signature changes; `Orientation` stays non-virtual.
- `Position` and `Scale`, which still add or multiply component by component, and the parent entity space applied twice to a component nested under the root of a child entity (`ComposeWorldMatrixWithScale` and `ComposeWorldMatrixNoScale` multiply by the parent, whose matrix already holds that space, then by the space again), are left to separate changes (Q1, Q2). The fixed getter follows `WorldMatrixNoScale` as it is, so it keeps reading the rotation of the matrix that is drawn.

## Consequences

- Behaviour change (a fix): under a parent, or at the root of a child entity, the values read and written by `Orientation`, `Forward`, `Up` and `LightComponent.Direction` change. The gizmo of the editor rotates a nested component (selected from the component tree) and the root of a child entity correctly; the direction of a light under a turned parent, and therefore its lighting, changes. A user code tuned to the old values gets other values.
- Under a parent the value read is a normalized rotation, not the written quaternion bit for bit: tests compare with a tolerance (1e-5 per component, Q or -Q).
- A write under a parent inverts two 4 × 4 matrices; it runs every frame for some callers (character controller, cutscene turns), at a negligible cost; reads and writes allocate nothing.
- A local orientation that is not a unit quaternion somewhere up the chain (written directly in `LocalOrientation`, or left by the old setter) makes the 3 × 3 part of `WorldMatrixNoScale` other than a rotation; the value read is then the normalized rotation `CreateFromRotationMatrix` extracts from it.
- No file format changes: the serialized orientation is the local one.
- Numbering: this record was written as ADR-0358 on its branch and renumbered ADR-0404 when origin/main, which already used ADR-0345 to ADR-0390, was merged (the local ADR-0345 to ADR-0365 shift by 46), then ADR-0428 when origin/main, which had meanwhile published ADR-0404, was merged again on 2026-12-24.
- `AudioScenePose` still reads the matrix, which stays right for the position until `Position` is fixed.

See also: ADR-0426, ADR-0427.
