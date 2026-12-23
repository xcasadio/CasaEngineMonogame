# ADR-0406: A project lists its plugins, and they share one load context

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-project-plugins/design.md` (decisions 1 to 6, 8, 9, 10 and 12)

## Context

- A project could name one gameplay DLL (`GameplayDllName`). It had no dependency, no editor part, and no way to undo what it registered.
- `AssemblyManager` loads that DLL with `Assembly.LoadFile`, which uses a new context for each file and does not look for the dependencies beside it. Two DLLs that share types cannot be loaded that way.
- A type is the same for two assemblies only when both see the same instance of the assembly that declares it.
- A load context is unloaded by cooperation: one remaining reference, thread or subscription keeps the old code alive.
- The author asked for the gameplay and the editor code of a project to be separate, and for the editor code to stay out of the shipped game.

## Decision

- **Format.** The project file holds an ordered `Plugins` list of `.casaplugin` manifests. A manifest has a `FormatVersion`, an `Id`, optional `Dependencies`, and at most two modules, `Runtime` and `Editor`, whose binaries lie in separate folders. Folders are never scanned: only the list counts.
- **Existing projects.** Without an enabled plugin, a project follows the former path unchanged. With plugins, `GameplayDllName` stays allowed: its DLL is loaded last and may use the plugins, never the reverse.
- **One context.** Every module of a project, runtime and editor, is loaded in one `AssemblyLoadContext`. An assembly the host provides always wins over a copy beside a plugin. The context can be unloaded in the editor only. One context per plugin was rejected: it needs delegation to share types, and a plugin with dependents could not be reloaded alone anyway.
- **Order.** Dependencies first, then the order of the project. The stop follows the reverse order. Editor modules start after all the runtime modules and before the first world is loaded.
- **Errors.** Every plugin is tried, and each failure names the plugin, the step and the cause. The game then throws `PluginLoadException` with all of them; the editor opens the project and keeps the unknown components unresolved, so that the author can repair it.
- **Removal by the host.** What a plugin registers goes through a scope the host undoes, once and in reverse order. Typed data schemas and asset loaders are declared through `IPluginAssetRegistry`, applied to each content manager, and withdrawn with their cached assets. A host that references the module at compile time uses `HostAssetRegistry` with the same registration function; a host uses one of the two ways, never both.
- **Reload.** The editor compiles all modules first; a failed build or an unsaved plugin document changes nothing. It then stops, unloads and reloads all the plugins together. Play reloads before it copies the world, also when an IDE replaced a module since it was loaded, and is refused while a plugin does not run. When the new code cannot open the world, its content is kept, with the unsaved changes, until a reload opens it.
- **Shipping.** The runtime never reads the `Editor` section. The editor refuses a runtime module that references an editor assembly.

## Consequences

- Plugins of one project share types and private dependencies; two incompatible versions of a dependency are an error that names both.
- Reloading one plugin alone is not possible.
- **The old code stays in memory after each reload in the editor.** The constructor of `MGElement` (`MGUI/MGUI.Core/UI/MGElement.cs:3528` and `:3560`) subscribes to two events of its window and never unsubscribes. An element created in the main window therefore lives until the editor closes, with what it refers to: the panel of a plugin, a row of the hierarchy, its entity and its components. Read in two process dumps on 2026-12-23: without these two events nothing else held the old code, except the inspector of an open `.entity` document.
  - The memory held grows with each reload; closing the editor returns it. Measured once, on 2026-12-23, with `Projects/PluginSample` (two entities) in a Debug editor on .NET 9.0.23: each reload added about 8.5 MB of reachable managed objects and 17.6 MB of private memory, over 10 reloads made by Play after a change. 10 Play sessions without a reload added 0.9 MB and 1.4 MB each. A bigger world costs more, because the entities of the closed world are held too. The editor logs a warning each time and goes on.
  - The new code is the one in use: the old one receives no update and no event, and lookups of types return the new types only. `EditorPluginUnloadTests` checks it.
  - This limit was accepted for the first delivery by the orchestrating agent. It is being fixed in MGUI separately.
  - A project with only `GameplayDllName` logs the same kind of warning when it reloads; its cause was not analyzed.
- `System.Xaml` keeps in a static cache every assembly loaded when it first resolves an assembly name. The editor creates its window before it opens a project, so plugins are not in that cache; a test must follow the same order.
- **Measured, not documented.** `System.Text.Json` keeps the accessors of a type for about one second after its last use, and lets go of them only at a later use. When a schema was withdrawn and the context is still alive, the editor waits less than two seconds, uses `JsonSerializer` once on an engine type, and checks again. This was measured on .NET 9.0.23 and rests on no documented behavior; a runtime update may change it. It is a technical decision of the orchestrating agent of 2026-12-23, not of the author. A test unloads a context after a typed read and shows a change.
- An object of a plugin type that a plugin puts in a cache or a static field without telling the host keeps the old context alive.
- The engine has no packaging tool: a project that ships excludes `Binaries/Editor` and `Source` by a rule of its own.
