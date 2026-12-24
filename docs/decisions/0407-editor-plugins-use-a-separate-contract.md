# ADR-0407: Editor plugins use a separate contract, and the host removes what they add

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-project-plugins/design.md` (decisions 6, 7 and 8)

## Context

- `CasaEngine.Editor` is an executable. Its public types were not designed as a contract, and `GameEditor` changes often.
- Its static services allow registrations the host does not know about, and so cannot undo. One of them left behind keeps the code of a plugin loaded after a reload.
- The editor had lists closed at compile time for component editors, panels, menus and asset types.

## Decision

- An editor module references `CasaEngine.Editor.Extensibility`, a small library of interfaces that the editor implements. A reference to `CasaEngine.Editor` itself gives an "unsupported API" warning.
- The module has one public `IEditorPlugin`. It receives an `IEditorPluginContext` with one registry for each kind of addition: component editors, tool panels, menu commands, asset types and viewport handle providers ([ADR-0398](0398-viewport-component-handles.md)). It can read the session and use the history of the world.
- Each registration belongs to the plugin and returns an `IDisposable`. The host removes everything when the plugin stops, whether the plugin disposed it or not.
- The nearest component type wins. At the same distance a plugin comes before the built-in editor, and a second plugin for the same type is refused. An extension that already has an owner is refused.
- Panel identifiers are `plugin:<PluginId>:<Id>`. The editor owns the element that holds a panel, so a panel keeps its place in the layout while its plugin is reloaded or missing.
- The host guards every call to the module: a failing panel shows that it is unavailable, a failing component editor gives way to the generic one, a value that cannot be read is not written, a failing command, undo, redo or selection handler is logged. An exception that repeats is not logged at each frame.

## Consequences

- The contract can be tested with a host without a window or a GPU.
- Each new need of a plugin asks for an extension of the contract and an adapter in the editor.
- A plugin component editor replaces every section of the inspector for that component, the transform included.
- A reload closes the documents of the plugins; it does not open them again.
- The code of a component in the edited world, and the windows a plugin opens by itself, are not guarded.
- The contract exposes MGUI elements, so a breaking change of MGUI is one for the editor plugins too.
