# ADR-0481: The gameplay plugin declares its typed data schemas in the runtime context

- **Status**: Superseded by [ADR-0406](0406-project-plugins-share-one-load-context.md): a plugin declares its schemas with `PluginContext.Assets`, a tool with `HostAssetRegistry`
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-plugin-data-schema-registration` (decisions D1 to D6; the author accepted the plan and its three recommendations, then the deferred release of the previous assembly, on 2026-12-23)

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
- **JSON.** Each schema has its own `JsonSerializerOptions` and type resolver, with the default settings, so the shared default options never cache a type of the gameplay assembly.
- **Release of the previous assembly.** Once a document was loaded, the previous assembly may stay in memory after a reload. It is released at the latest at the next read of a document by the new plugin, when that read comes more than a second after the last use of the old types.

Rejected options:

- **Give the content manager to the plugin**: it does not exist yet in the editor, and the catalog is not loaded.
- **A registry in `GameSettings`**: hidden global state, against decision D20 of ADR-0330.
- **An attribute on the data class, found by scanning the assembly**: a second mechanism beside the explicit mapping of ADR-0388. It can be added later without breaking anything.
- **Clear the whole registry at a reload**: it would drop the schemas of the host.
- **Release the previous assembly at once, by emptying the internal cache of `System.Text.Json` through reflection**: it depends on private code of .NET.

## Consequences

- The launcher, the editor, repeated Play sessions and tests share one declaration point. Existing plugins compile and run unchanged, and no file format changes.
- Two content managers of one context share their schemas.
- A schema that a script registers later counts as a schema of the host: a reload does not remove it, and a second registration throws.
- `AssemblyManager.Load(string)` has no project: it logs a warning when the plugin declared schemas.
- A document already in memory survives a reload. If its content no longer fits the new type, reading it fails, not loading it.
- The editor may log that the previous script assembly is still alive at a reload, although the next read releases it. In tests, reloads without a pause left at most one old version.
