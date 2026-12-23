# World viewport: joints and attach points

> **Status:** Implemented
> **Verified against:** `097131b4e`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How to declare an attach point (an empty named node of the glTF under a bone, or a joint of the skin marked as one), how the editor viewports draw the bones and the points of skinned models, and how the `bone` fields of cutscene actions and visual effects list them.
> **Code:** `CasaEngine.Editor/Runtime/Overlays/EditorJointOverlayCollector.cs`, `EditorJointWireOverlayRenderer.cs`, `WorldViewportPanel`, `CasaEngine.EditorServices/Cutscenes/PreviewJointLookup.cs`, `CutsceneJointChoices.cs`, `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs`, `VisualEffectAssetInspectorPanel.cs`, `VisualEffectPreviewViewport.cs`

Decisions: [ADR-0381](../decisions/0381-editor-shows-and-lists-model-joints.md), [ADR-0395](../decisions/0395-declared-attach-points-are-not-skeleton-bones.md) (declared attach points).

## Attach points

An attach point is an **empty named node of the glTF, child of a bone** (or of another point). It has no mesh and no skin; its translation, rotation and scale are the offset from its parent. Every node of a glTF scene becomes a joint of the skeleton of the rigged model, so the point follows its bone when a clip plays, and every key that already cites a bone finds it by name: `PlaySound.bone`, `PlayEffect.bone`, `PlayCameraTrack.bone`, the `bone` of the `eye` and `focus` points of `CameraShot`, and the `bone` of the `anchor` and `velocity_frame` of a `.vfx` element. No key is needed; a point is cited exactly as a bone is.

A joint **in the skin** can be an attach point too, for a prop skinned rigidly to its own joint: its node declares `"extras": { "attach_point": true }` (ADR-0395, see [../engine/skinned-mesh-animation.md](../engine/skinned-mesh-animation.md#declared-attach-points)). It keeps its place in the skin, and everything below treats it as a point.

| Rule | Why |
| --- | --- |
| Names are unique in the scene and compared by ordinal (case counts). | `SkeletonDefinition` refuses a duplicated joint name. |
| A point needs a skinned mesh with a logical pose, as a bone does. | The actions read the joint in `SkinnedMeshComponent.CurrentModelPose` and fail without a pose. |
| A model whose clips use a separate `.skeleton` sees a point only if that skeleton has it, in the same order and under the same name as the model's nodes, and with the same declaration. | `RiggedModel.OverrideRuntimeAnimationAssets` refuses a skeleton whose node count, names or declared attach points differ from the model. |
| A point is authored in the modelling tool or by a converter. | The editor neither creates, moves nor renames a point. |

A joint is a **bone** when it is in the skin (`SkinPaletteIndex >= 0`) and not declared an attach point, and a **point** otherwise (`SkeletonJointDefinition.IsSkeletonBone`). When the scene of a glTF has more than one top-level node, the reader adds a root of its own, `__GltfRoot__`, which is a point too and appears in the lists; give the scene a single top-level node, as the sample rig does, to keep the lists to the nodes of the file.

The sample `Projects/SkinnedAnimationSample` has a rig with a point `tip_socket` under its bone `arm`, an effect and a cutscene that cite it: see the section "Attach points and the joint picker" of its README. Its rig `SkinWalkRig` has a declared attach point, `prop`, in its skin.

## The Joints button

"Joints" in the toolbar of the World Viewport draws the joints of the skinned models of the world, off by default. It is kept in `editor.preferences.json` as `viewport.show_joints` (see [editor-preferences.md](editor-preferences.md)); the asset previews have no toolbar button and follow the same preference (the cutscene preview and the `.vfx` preview).

| Line | Colour | Shape |
| --- | --- | --- |
| Skeleton bone | Blue | A segment from its parent joint to it |
| Point | Yellow | Three short axes (0.1 world units) along its own axes |
| Joint the selection cites | Magenta | A cross of 0.4 world units, plus the segment to its parent for a bone |

- The overlay reads the logical pose of each mesh (the pose the actions read) placed by its world matrix. When the drawing is interpolated (ADR-0350), the joints may lag the drawn skin by at most one step.
- **Highlight.** The joints that the selected cutscene action cites (its `bone` fields), or that the selected `.vfx` element cites (its anchor and its initial velocity frame), are drawn in magenta, **even with the button off**. A joint is highlighted only while its mesh is in the world the view shows.
- During Play, only a view that shows the editor overlays draws the joints. A preview without the editor overlay pass (the cutscene preview) draws them after the interface pass.
- No text label is drawn in 3D: the name of a joint is read in the `bone` list.

## The Bone list

When the preview knows the bound model, a `bone` field is a drop-down list of its joints, in skeleton order, the joints the runtime would read when the action starts: the skinned mesh `PlayClip` would animate on the entity (the root skinned mesh, otherwise the first one among its components) and its logical pose.

| Entry | Meaning |
| --- | --- |
| `(none)` | First; writes the empty value (no key). |
| `name` | A skeleton bone. |
| `name (point)` | A point. The value written is the name alone. |
| `name (missing)` | Last, when the stored value is not a joint of the model. It is kept as it is and never erased unless another entry is chosen. |

The list is strict: there is no free text beside it. Opening, picking the value already present and saving leaves the `.cutscene` and `.vfx` files byte for byte the same.

The field stays a **text box** when the preview cannot know the joints:

- the entity the action names is missing from the preview world, or a `$role` is not bound to a top-level entity of that world;
- the entity has no skinned mesh, or its mesh has no logical pose;
- in a `CameraShot` point, `targets` is not empty (a `bone` is never valid there; the validator reports it);
- in a `.vfx`, the target is a named entity rather than a `$role` (the preview binds every role to the stand-in, a named entity is resolved only by the game), or no preview entity is chosen.

Which entity a field reads:

| Field | Entity |
| --- | --- |
| `PlaySound.bone`, `PlayEffect.bone` | `entity` |
| `PlayCameraTrack.bone` | `follow` |
| `CameraShot` `eye.bone`, `focus.bone` | the `target` of the same point |
| `.vfx` `anchor.bone`, `velocity_frame.bone` | the stand-in for a `$role` target, then its descendant at `child_path` |

## Limits

- A joint is checked only when the action starts, as before; the static validators do not know the bound model.
- The cutscene preview resolves a name or a `$role` as the runtime does when the action starts, in the world of the preview: a cutscene bound by the game only (`Play()` with another world) keeps a text box.
