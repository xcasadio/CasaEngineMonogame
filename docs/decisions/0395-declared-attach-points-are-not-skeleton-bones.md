# ADR-0395: Declared attach points are not skeleton bones

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: [plan](../tasks/skin-walk-bones-tasks.md), D0 to D9 and O1 to O10
- Amends [ADR-0381](0381-editor-shows-and-lists-model-joints.md) (D1 and D5) and [ADR-0385](0385-effect-anchors-root-axes-and-bone-walks.md) (the candidates of `bones: "skin"`)

## Context

A bone walk of an effect (`bone_walks`, ADR-0385) over `bones: "skin"` draws among the joints whose `SkinPaletteIndex` is 0 or more. ADR-0381 (D5) uses the same rule to tell a bone from a point: "A joint is a **bone** when `SkinPaletteIndex >= 0`, a **point** otherwise."

The rule fails on one kind of file: a glTF `skin` that lists, besides the bones, a weapon joint added to the skin for attachment, with the weapon primitive rigidly weighted to it. This joint has a palette index, because its vertices need one, so an effect that walks over the skin also draws the weapon joint. Nothing in the file tells it from a bone:

- its place in the hierarchy does not (an attach point may hang from any bone, and `skin.skeleton` is optional in glTF);
- its weights do not (it has weighted vertices, and an ordinary skeleton may hold bones without any).

ADR-0381 had refused a new key. Its D1 reads "No format changes; no key is added or renamed", and its alternatives list "Attach points declared outside the glTF (in the `.model` or a new asset), or a new `socket` key: a format change the author refused." The author lifted this refusal on 2026-12-23 for the key below, in his words: « Lever le refus ».

Modern engines (official documentation, read on 2026-12-23):

- Unreal: sockets are "dedicated attach points within the hierarchy of your Skeleton", saved in the Skeleton asset, to which "you can attach your objects, weapons, and other actors" ([Skeletal Mesh Sockets](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine)). A socket is not a bone.
- Godot: a `BoneAttachment3D` is a node that "selects a bone in a Skeleton3D and attaches to it"; it is not a bone of the `Skeleton3D` ([BoneAttachment3D](https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html)).
- Unity: `SkinnedMeshRenderer.bones` holds "the bones used to skin the mesh" ([reference](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/skinnedmeshrenderer/bones)); any other `Transform` under a bone can serve as an attach point.
- glTF 2.0: `extras` holds "application-specific data" and should be a JSON object ([specification, 5.16](https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html)). Blender exports custom properties to the `extras` of the matching object when the export option **Custom Properties** is on ([manual](https://docs.blender.org/manual/en/latest/addons/scene_gltf2.html)).

## Decision

- **The mark is data of the asset.** A glTF node declares an attach point with `extras.attach_point: true`. The import copies the mark to the joint of the separate `.skeleton`, as `attach_point: true`, written only when true.
- **One predicate.** A joint is an **attach point** when it has no palette index (the rule of ADR-0381, unchanged) or when it is declared one. Every other joint is a **skeleton bone**. `SkeletonJointDefinition` carries the declaration (`IsDeclaredAttachPoint`) and the two predicates (`IsAttachPoint`, `IsSkeletonBone`). The declaration is an `init` property, not a sixth positional parameter: the constructor and `Deconstruct` do not change, so existing sources and binaries keep working.
- **The mark classifies, nothing else.** It changes neither the palette, the pose, the skin, the animation, nor the lookup of a joint by name.
- **Bone walks.** `bones: "skin"` takes the skeleton bones, by increasing palette. The rank stays a rank in that list. An explicit `bones` list may still name an attach point: the list is the choice of the author of the effect. A target without any skeleton bone is refused at start.
- **Editor.** The joint lists, the drawing of the joints and the highlight of the candidates of a walk use the same predicate. A declared attach point reads `name (point)` and is drawn as a point.
- **Values.** A value of `attach_point` that is not a boolean is an error: the glTF model is refused, with the file and the node in the log, as `extras.duration_seconds` is (ADR-0350); a `.skeleton` is refused with the asset and the joint. `false` means "no declaration": on a node outside the skin it is accepted and changes nothing, the node stays a point.
- **A model and its `.skeleton` must agree.** At run time the separate skeleton replaces the one of the model. A `.skeleton` that declares a joint differently from the node of the same name in the model is refused, as a different name is. This holds both ways: a mark missing from the `.skeleton`, and a mark present only in the `.skeleton`.

## Consequences

- A file without the key gives the same candidates, hence the same draws for every seed. `.vfx` does not change. A `.skeleton` without a declared point keeps its bytes.
- "Rank r is the bone of palette r + 1" (ADR-0385) holds up to the first declared attach point of the palette. Each declared point shifts the ranks after it by one. Declaring a point in a model already used by an effect therefore changes the draws of that effect.
- The key belongs to this engine: other glTF readers ignore it. An older version of the engine ignores it too, and draws the marked joint as a bone.
- A `.skeleton` imported before the mark was added to its glTF is refused until it is imported again.
- **Deliberate difference from Unreal.** A socket carries no vertices; a declared attach point may stay in the skin palette, because the source file puts it there. The engine classifies the joint and does not move the geometry. The way closest to Unreal stays open to the producer of the file: the weapon as a separate mesh, a child entity placed on an attach point (ADR-0361, ADR-0363).
- The editor has no control to set the mark: it comes from the source glTF, and the `.skeleton` only repeats it. A mark written by hand in the JSON of the `.skeleton` alone is refused when that skeleton replaces the one of the model.

## Alternatives considered

- **A hierarchy rule** (only the joints under `skin.skeleton`, or under the common root of the bones): implicit and fragile, since `skin.skeleton` is optional and an attach point under a bone would pass for a bone.
- **A joint without weighted vertices is an attach point**: misses the need, since the weapon joint carries the weapon primitive, and would reclassify the joints of existing files.
- **A filter in the effect** (`exclude_bones`, or a `bones` list for each model): the list would belong to one model, and every effect would work around the engine.
- **An open role string** (`extras.joint_role`): there is one need; a boolean says it.
