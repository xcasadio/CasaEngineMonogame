# ADR-0583: A disabled entity is saved as disabled

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [the plan](../../openspec/changes/repair-world-and-entity-state/design.md), D2, and the answer of the author of 2026-12-31 (finding S02-D18 of the retrodocumentation)

## Context

`EditorEntityJsonSerializer.SaveEntity` wrote `is_visible` but nothing about `Entity.IsEnabled`, so a disabled entity came back enabled. A world holds an entity placed from an asset as a reference envelope (asset id, instance name, root transform) and refuses to save any other change of that instance.

## Decision

- `is_enabled` is written only when it is `false`, like `is_visible`. A value that is not a boolean is refused.
- For an entity placed from an asset, the state of the instance is written in the reference envelope, next to its name. The envelope is authoritative: an envelope without `is_enabled` gives an enabled instance, whatever the asset says.
- The editor's Play starts from what the world would save, so a disabled entity is disabled in Play.

## Consequences

- An enabled entity is saved as before, and a file without `is_enabled` loads as before.
- A child entity of a placed instance has no envelope: disabling it is still refused, like any other change of the instance.
- An entity disabled by a script while the world is open in the editor is saved disabled.
