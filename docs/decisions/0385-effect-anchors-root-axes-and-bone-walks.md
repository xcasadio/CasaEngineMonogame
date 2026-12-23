# ADR-0385: Effect anchors take the axes of the target root, and draw their bone from bone walks

- **Status**: Proposed. Amended by [ADR-0395](0395-declared-attach-points-are-not-skeleton-bones.md) (`bones: "skin"` takes the skeleton bones: a joint of the skin palette that is a declared attach point is not a candidate)
- **Date**: 2026-12-22
- **Source**: this chantier: [plan](../tasks/effect-mesh-motion-tasks.md), phase 2, O10 to O14, O17, O18 and the reserve R1 of the plan review

## Context

The anchor of a `.vfx` element ([ADR-0351](0351-visual-effect-assets.md)) takes the rigid axes of its target only through a bone: `inherit_bone_rotation` and `offset_in_bone_space` require a single target **and** a `bone` (`EffectAnchorData.RequiresBonePose`, refused at start and by the validator). Without a bone an anchor passes the position of the root and nothing else. The engine already reads the rigid axes of a root without a bone in two places: the `trail` element (`AnchorState.TryReadRigidFrame`, scale and shear removed) and `velocity_frame` without `bone`.

The bone of an anchor is a fixed name, resolved once at start on the `SkinnedMeshComponent` of the target. A skeleton counts every node of the glTF file; a joint is a skin bone when its `SkinPaletteIndex` is 0 or more, an attach point otherwise (amended by ADR-0395: a declared attach point is not a skin bone either). The glTF reader keeps palette index 0 for a dummy bone that is not a joint, so the skin bones have the palettes 1 to n.

Modern engines (official documentation, cited in the plan, "Équivalent moderne"):

- Unreal attaches to a component with or without a socket, `AttachToComponent(Parent, Rules, SocketName)`: the rotation rule (`KeepRelative`, `KeepWorld`, `SnapToTarget`) applies to the socket or to the component itself. A Godot 4 child `Node3D` inherits the transform of its parent.
- The Niagara Skeletal Mesh data interface filters bones ("Filtered Bones") and reads one at random (`RandomFilteredBone`).

## Decision

- **Root axes.** `inherit_bone_rotation` and `offset_in_bone_space` are allowed without `bone`. Without a bone they read the rigid axes of the root of the target, or of its descendant named by `child_path`: position and rotation of `WorldMatrixWithScale`, scale and shear removed, by the same computation as `trail` and `velocity_frame`. With a bone nothing changes. A single target is still required. No key is renamed: the keys keep their names, as the socket of Unreal is optional.
- **Bone walks.** The asset declares `bone_walks`, an object from a name to a walk. A walk has a `target` (a name or a `$role`, with an optional `child_path`), a `law` (required), `step_min` (1 by default), `step_max` (required by `walk`), `initial` (0 by default) and `bones`. `law` is `uniform` (a rank drawn in `[0, n − 1]`) or `walk` (`(previous + an integer drawn in [step_min, step_max]) mod n`). `step_min` and `step_max` are integers of 0 or more, `step_min ≤ step_max`; `initial` is an integer of 0 or more, the "previous" rank before the first draw. The three keys belong to `walk`: they are refused with `uniform`.
- **Numbering.** A law draws a **rank** in the list of the candidates, from 0 to n − 1, never a palette index nor a joint index. `bones` is `skin` by default (the string `"skin"`, not written): the joints whose `SkinPaletteIndex` is 0 or more, sorted by increasing palette (amended by ADR-0395: without the declared attach points, each of which shifts the ranks after it by one). With the glTF reader of the engine, rank r is the bone of palette r + 1, and no candidate has palette 0. `bones` may instead list joint names, in that order; an empty list or a duplicated name is refused.
- **Citing a walk.** An anchor names a walk with `bone_walk`, in place of `bone` (the two keys are exclusive). The target of the anchor must be the target of the walk. Only the anchors of `mesh` and `particles` elements take `bone_walk`; `trail` and `velocity_frame` refuse it. Once drawn, the bone is read as a fixed bone is: `bone_pose_sample`, `inherit_bone_rotation` and `offset_in_bone_space` apply.
- **Order of the draws.** Each element that names a walk draws one bone when it is activated, in the order of the activation steps, then of the element indices. The bones of every element that starts at step 0 are drawn in one place, before the initial placements are sampled and before the first apply, in the order of the element indices, whether the element has an extended placement or not (reserve R1). The elements of later steps draw at their activation, after all those of step 0. A restart of the effect draws again from `initial`.
- **Random stream.** Each walk has its own `ParticleRandom` stream, seeded from the seed of the play and the index of the walk: `seed XOR ((walk index + 1) × 0x9E3779B9)`, in 32-bit arithmetic, pinned by a test. The seeds of the particles of an element (seed of the play plus element index) do not change.
- **Format.** `.vfx` version 7, written only when an anchor uses the root axes without a bone, or when `bone_walks` exists. A file that uses neither keeps its version and its bytes. A version 7 key read under an older version is refused with "requires visual effect version 7", with the path of the key.
- **Editor.** The two axis options no longer ask for a bone ("bone or root"). The effect has a **Bone walks** category (add, rename, remove, law and bounds), and an anchor chooses its **Bone source**: a fixed bone or a walk. The preview highlights the candidates of the cited walk as it highlights the cited joints ([ADR-0381](0381-editor-shows-and-lists-model-joints.md)), and shows the bone drawn at the current step.
- **No allocation** by step: the candidate lists are built at start, a draw happens at an activation and allocates nothing.

## Consequences

- **Deliberate differences from the modern engines.** The `walk` law is not a Niagara module (it would be a custom module there). A bone is drawn once per element, at its activation: no draw per particle, no new draw during the life of an element.
- A game draws its bones in the effect, from a seed, without a gameplay workaround (one effect per element with an anchor it gives). The same seed gives the same bones.
- Readers of version 6 refuse the new files. The `.cutscene` format does not change.
