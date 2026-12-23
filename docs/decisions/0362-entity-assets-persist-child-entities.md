# ADR-0362: Entity assets persist child entities

- **Status**: Proposed
- **Date**: 2026-12-16
- **Source**: this chantier: [Entity hierarchy plan](../tasks/entity-children-tasks.md), D1–D3 and P1–P4, approved and launched by the author on 2026-12-16; includes the author's follow-up choice « Comparer à l'état chargé ». Builds on [ADR-0360](0360-visual-effects-target-child-entities.md).

## Context

The editor's entity writer (`EditorEntityJsonSerializer.SaveEntity`) saves the entity and its components; `Entity.Load` does not read child entities. A world saves root references by asset ID or embeds an entity using the same writer and reader. Neither path currently persists a child entity tree. This is separate from the existing child scene components inside an entity. The world editor already supports reparenting ([ADR-0093](0093-editor-remote-control-covers-assets-panels-and-automation.md), P8); moving a root under another entity removes its world reference without saving it as a child. The entity asset editor already displays descendants in its hierarchy panel and saves the same live entity that it adds to the preview world.

`VisualEffectPreviewViewport.TrySetStandIn` spawns an entity asset and binds preview roles to its root. The spawn path already clones descendants if present. The existing preview playback test builds descendants in memory, so it does not demonstrate that a saved stand-in can supply a descendant required by `child_path`.

## Decision

- Extend the existing entity object with an optional, ordered `children` array. Each entry is an inline entity object with the same fields as its parent, recursively. Reuse the entity writer and reader for both standalone assets and inline entities in worlds; do not change the world reference envelope or register children as separate assets. Omit the field for a leaf. Missing or empty means no children; a present non-array, non-object entry or invalid child fails to load with context.
- Attach loaded descendants through the existing entity hierarchy before adding the root to the world. The graph remains an entity tree, not additional world roots or child scene components. Keep existing clone, transform and lifecycle behavior.
- Editor services expose one public query identifying whether an entity belongs to a referenced branch, based on the existing entity references and their asset IDs. The serializer remains internal. Add, duplicate, delete and reparent operations and viewport deletion use the query and refuse unsupported hierarchy changes before mutation, including on undo and redo; saving rejects unrepresentable changes before writing as a last resort. Deleting a referenced root is allowed if undo can restore its asset reference with little code; otherwise it is refused and the limitation documented.
- Duplicating a referenced root creates another reference to the same asset. Save-time validation compares each referenced instance to its snapshot taken at load or instantiation, not to the current source file. File > Save, Ctrl+S, Play and script reload show a refusal naming the affected entity without propagating it as an unhandled exception.
- The visual effect preview uses the same `.entity` load and spawn path as the runtime and passes the root to its existing preview role binding. Keep [ADR-0360](0360-visual-effects-target-child-entities.md) path semantics and diagnostics; do not synthesize missing children, add a preview-only format or fall back to the root.

This follows the composition used by [Unity Prefabs](https://docs.unity.com/en-us/engine/6000.0/manual/working-with-gameobjects/prefabs) and [Godot scenes](https://docs.godotengine.org/en/stable/getting_started/step_by_step/nodes_and_scenes.html). Unreal's Blueprint-spawnable [Child Actor Component](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/UChildActorComponent) offers actor composition with a component-driven lifecycle; this decision instead uses the engine's existing entity hierarchy.

## Consequences

- An existing entity asset without `children` loads unchanged and requires no migration. An older reader ignores children in a new asset and should not be used to resave it.
- A reparented inline entity under an inline parent is saved as part of that parent's tree. A referenced root keeps the hierarchy from its asset, not per-world hierarchy overrides. The editor refuses reparenting that would alter such an instance's hierarchy or turn an asset reference into inline data. If an edit bypasses that check and cannot be represented, saving must fail with a diagnostic before writing rather than silently dropping the edit. Unmodified asset hierarchies are valid in referenced roots.
- Saving a source asset does not invalidate already loaded references for saving, Play or script reload. Reloading the world uses the updated asset.
- The existing entity asset editor can round-trip descendants and their local transforms through its live preview instance without a new hierarchy editor.
- The same authored hierarchy can be instantiated in a world or selected in the effect editor. Child names and hierarchy remain part of the `child_path` contract; renaming an entity does not rewrite effects.
- Child asset references, prefab overrides, new hierarchy editing controls and hot reload of the selected stand-in are outside this decision.
