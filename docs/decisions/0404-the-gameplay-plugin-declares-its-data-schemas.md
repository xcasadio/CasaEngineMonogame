# ADR-0404: The gameplay plugin declares its typed data schemas in the runtime context

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-plugin-data-schema-registration` (decisions D1 to D5; the author accepted the plan and its three recommendations on 2026-12-23)

## Context

- A `.typeddata` document only loads when its schema and version were mapped to a type of the game ([ADR-0388](0388-catalogue-typed-game-data-with-explicit-schemas.md)). The registry belonged to one content manager.
- The gameplay plugin initializes before the catalog and any content ([ADR-0330](0330-launch-arguments-reach-the-gameplay-code.md)), but its context gave no access to that registry. In the editor, the content manager does not even exist when the plugin of the first project initializes.
- The content manager of the editor then lives as long as the editor, and a schema registered twice is refused: a script that registers at the start of a world fails at the second Play.
- The editor rebuilds and reloads the gameplay assembly in a collectible load context, which any reference to one of its types keeps alive.

## Decision

- **Owner.** `EngineRuntimeContext.TypedDataSchemas` owns the registry; clones of the context share it. `AssetContentManager.TypedDataSchemas` returns the registry of its context, or one of its own without a context. This replaces the scope "one content manager" of ADR-0388: the scope is one project. Giving a context to a manager that already has schemas of its own throws.
- **Declaration.** The plugin declares its schemas by an explicit call on `PluginContext.TypedDataSchemas`, in `IPluginWithContext.Initialize(PluginContext)`.
- **Lifetime.** What the plugin declares while it initializes belongs to it. The engine removes it before it loads the plugin again, when another project is opened or created, and when the plugin throws. What a host registers itself stays.
- **Duplicate.** The same schema and version declared twice is an error that names them, and the project does not open.
- **Reload.** `EditorScriptReloadCoordinator` passes the runtime context, so a reloaded plugin declares into the same project.
- **Documents.** A `TypedDataAsset` finds its schema in the registry each time it is read, instead of keeping it.

Rejected options:

- **Give the content manager to the plugin**: it does not exist yet in the editor, and the catalog is not loaded.
- **A registry in `GameSettings`**: hidden global state, against decision D20 of ADR-0330.
- **An attribute on the data class, found by scanning the assembly**: a second mechanism beside the explicit mapping of ADR-0388. It can be added later without breaking anything.
- **Clear the whole registry at a reload**: it would drop the schemas of the host.

## Consequences

- The launcher, the editor, repeated Play sessions and tests share one declaration point. Existing plugins compile and run unchanged, and no file format changes.
- Two content managers of one context share their schemas.
- A schema that a script registers later counts as a schema of the host: a reload does not remove it, and a second registration throws.
- `AssemblyManager.Load(string)` has no project: it logs a warning when the plugin declared schemas.
- A document already in memory survives a reload. If its content no longer fits the new type, reading it fails, not loading it.
