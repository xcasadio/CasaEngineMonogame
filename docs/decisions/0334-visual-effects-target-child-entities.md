# ADR-0334: Visual effects can target child entities

- **Status**: Proposed
- **Date**: 2026-12-16
- **Source**: this chantier: [Child entity targets for visual effects](../tasks/effect-child-target-tasks.md), D1 and proposal P1. Extends [ADR-0324](0324-visual-effect-assets.md).

## Context

A `.vfx` can animate meshes carried by its target entity or position a mesh or particle element at an anchor. A target name or `$role` currently resolves only to an entity in `World.Entities` (`VisualEffectRuntime.ResolveEntity`). An entity attached with `Entity.AddChild` belongs to its parent's hierarchy instead of that list. A child may carry its own skinned mesh and move independently of its parent. The runtime checks world membership again when it applies and restores bound tracks and when it reads an anchor, so changing only the initial lookup would not enable following or editing the child.

## Decision

- Add an optional `child_path` string to a `bound_meshes` element and to a single-`target` anchor. Keep the existing entity name or `$role` as the base, e.g. `"target": "$actor", "child_path": "Rig/Lamp"`. The equivalent `EffectAnchorData.ChildPath` is also available to callers of the director method. A fixed `position`, a `targets` list, and the cutscene action's own serialized anchor do not gain path syntax.
- Each slash-separated segment is an exact, case-sensitive name of a direct child. Reject non-string or null JSON values, empty or whitespace-only segments, `.` and `..`; there is no absolute path, recursive search, or slash escape. A missing or ambiguous segment fails startup. Leave existing lookups and serialization unchanged when `child_path` is omitted.
- Resolve the path once at effect startup, including for elements that start later. Keep the resulting entity reference, and check its live membership through its parent chain in the same world. Do not resolve the path again or retarget by name during playback. `bound_meshes` keeps its existing scope and restoration rules on the selected entity; an anchor reads that entity's root or its named bone using the existing world-pose reader. The existing `follow` setting still determines when the pose is read.
- Report startup errors through the existing effect failure path, with the effect, element, base reference, child path and reason. Leave no partial effect and never substitute the parent. After startup, keep the last valid anchor position and warn once when it cannot be read; stop writing bound tracks if the target is lost, as for existing targets.

Like Unity's [`Transform.Find`](https://docs.unity3d.com/ScriptReference/Transform.Find.html) and Godot's [`NodePath`](https://docs.godotengine.org/en/stable/classes/class_nodepath.html), the selector is relative to an object in a hierarchy. Unity's [Timeline bindings](https://docs.unity3d.com/ScriptReference/Playables.PlayableDirector.SetGenericBinding.html) and Unreal's [component and optional named socket attachments](https://dev.epicgames.com/documentation/en-us/unreal-engine/BlueprintAPI/Transformation/AttachActorToComponent) also keep the attachment explicit. This decision adds only descendant selection to the existing role and pose model; it does not add a socket system or reparent the effect's entities.

## Consequences

- Reusable effects can address a named part of the bound entity without adding child entities to `World.Entities`, requiring globally unique child names, or changing name and role resolution in other cutscene actions.
- Path traversal only occurs when playing the effect. Per-update follow only checks the cached entity's membership and reads its pose, with no path parsing or allocation.
- Each name used in a path must be stable and identify exactly one child of the current entity. An editor preview uses the same contract: its stand-in entity must contain the requested hierarchy. Paths are not rewritten when entities are renamed.
