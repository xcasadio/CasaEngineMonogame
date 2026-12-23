# Editor plugins

> **Status:** Implemented
> **Verified against:** `ac43ebc09`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How the editor module of a project plugin adds component details, panels, menu commands, asset types and viewport handles to the editor, and how the editor builds and reloads the plugins.
> **Code:** `CasaEngine.Editor.Extensibility/`, `CasaEngine.EditorServices/Plugins/`, `CasaEngine.Editor/Extensibility/`, `CasaEngine.Editor/GameEditor.Plugins.cs`, `Projects/PluginSample/Plugins/Spinner/Source/Spinner.Editor/`

## Objective

A plugin of a project ([../engine/project-plugins.md](../engine/project-plugins.md)) can have an editor module. It adds tools for the components and the assets of the game, without a change in the editor, and it is not shipped with the game. The decision is in [ADR-0407](../decisions/0407-editor-plugins-use-a-separate-contract.md).

![The Spinners panel and the details of a SpinnerComponent](../images/editor/editor-plugins-spinner.png)

*`Projects/PluginSample`, with the tab of an unrelated trial plugin: the details of `SpinnerComponent` at the bottom right and the `Spinners` panel at the bottom come from its plugin.*

## The entry point

The module references `CasaEngine.Editor.Extensibility`, and its own runtime module. It must not reference `CasaEngine.Editor`: the editor warns that this is not a supported API. It has one public class that implements `IEditorPlugin`. From `SpinnerEditorPlugin.cs`:

```csharp
public void Activate(IEditorPluginContext context)
{
    var tools = new SpinnerTools(context.Session, context.History);

    context.ComponentEditors.Register(typeof(SpinnerComponent), () => new SpinnerComponentEditor());
    context.Panels.Register(new EditorPanelContribution
    {
        Id = "spinners",
        Title = "Spinners",
        CreateContent = window => new SpinnerPanel(window, context.Session, tools),
    });
    context.Menus.Register(new EditorMenuCommand
    {
        Label = "Reverse All Spinners",
        Execute = tools.ReverseAll,
        IsEnabled = () => !context.History.IsSuspended,
    });
}
```

The editor calls `Activate` after all the runtime modules are loaded and before it opens the first world. When the plugin stops, it calls `Deactivate`, then removes every registration itself. Undo in `Deactivate` only what was done outside the context.

| Registry | What it adds |
|---|---|
| `ComponentEditors` | The details of a component type and of its subclasses |
| `Panels` | A panel, opened from the `Windows` menu |
| `Menus` | A command in `Tools`, in a submenu with the name of the plugin |
| `AssetTypes` | A file extension: its name, its creation entry and its document |
| `ViewportHandles` | Handles drawn on a component in the world viewport, see [ADR-0398](../decisions/0398-viewport-component-handles.md) |

`Session` gives the edited world, the selection and the play state. `History` is the undo history of the world. `Registrations` takes anything else to undo when the plugin stops.

## Component details

```csharp
public void Build(InspectorBuilder builder, IComponentEditorContext context)
{
    var spinner = (SpinnerComponent)context.Component;
    var category = builder.Category("Spinner");
    category.Property("Degrees per second", context.CreateProperty(
        "Degrees per second", () => spinner.DegreesPerSecond, value => spinner.DegreesPerSecond = value));
    category.Property("Turns per minute", context.CreateProperty(
        "Turns per minute", () => spinner.DegreesPerSecond / 6f, value => spinner.DegreesPerSecond = value * 6f));
}
```

- Each value written through `CreateProperty` is one entry of the undo history.
- `AddProperties` adds the serialized properties of an object as the standard details show them, without those you name.
- The editor of the nearest base type is used. At the same distance a plugin comes before the editor's own; a second plugin for the same type is refused.
- The editor **replaces all the sections** of the component, the transform included. Call `AddProperties` for what you want to keep.

## Panels

The content is created each time the panel is opened. A content that implements `IDisposable` is disposed when the panel is closed: unsubscribe there, as `SpinnerPanel` does.

The layout refers to a panel as `plugin:<plugin id>:<panel id>`. The panel keeps its place in the layout while its plugin is reloaded; if the plugin is missing or failed, the panel says so. Changing an id loses the place.

## Commands and undo

A change of the world goes through `History.Execute`, as `SpinnerTools.ReverseAll` does:

```csharp
void Reverse() => spinners.ForEach(spinner => spinner.DegreesPerSecond = -spinner.DegreesPerSecond);
_history.Execute(new EditorDelegateCommand("Reverse all spinners", Reverse, Reverse));
```

`BeginGesture` and `EndGesture` gather several commands in one entry. During Play the history is suspended and refuses commands: `IsEnabled` greys the menu entry.

## Asset types

An `AssetTypeContribution` gives an extension a name in the content browser and, optionally, a creation entry (`CreateAsset`) and a document (`OpenEditor`). The document is an `IAssetEditorDocument`: its content, its details, whether it is modified, and how it saves. It has its own undo history, and the editor asks before it closes a modified one. An extension that already has an owner is refused. The sample has no asset type; `CasaEngine.Tests/Plugins/` has examples.

## Build and reload

| Action | Effect |
|---|---|
| `File` > `Build Scripts` | Builds and reloads all the plugins and the gameplay project |
| Play | Does the same first, when a source is newer than the loaded module or when an IDE rebuilt it |

1. A modified document of a plugin, or a shared asset edited in the viewport and not saved, refuses the reload, with a message that names it: save or undo first.
2. All the modules are built, in `.casaeditor/plugin-build/`. If one does not build, nothing changes: the old code stays in use.
3. The world is kept in memory, the plugins are stopped, the new modules are copied to `Binaries` and loaded, and the world is created again with the new types.

Changes of the world that are not saved are kept. The undo history is emptied, and the selection is cleared. The open documents of the plugins are closed and not opened again.

## When a plugin fails

The editor stays usable, and the log names the plugin.

| What fails | What the editor does |
|---|---|
| A module does not load, or its runtime `Initialize` throws | Opens the project; the unknown components of the world are kept as they are; Play is refused with the reason |
| The new code cannot open the world after a reload | Shows an empty world and the error, and keeps the content of the world with its unsaved changes: `Save` writes it, and the next successful reload opens it. What is added to the empty world is lost. Play is refused |
| The world cannot be kept before a reload | Refuses the reload with the reason; the current plugins go on |
| `Activate` throws | Removes what the plugin had registered; its runtime module stays active |
| The content of a panel | Shows that the panel is unavailable |
| A component editor | Shows the standard details |
| A command | Logs the error |

Repair the source and use `File` > `Build Scripts` again.

## Known limits

- **The old code stays in memory after each reload**, and the editor logs a warning. The constructor of `MGElement` (`MGUI/MGUI.Core/UI/MGElement.cs:3528` and `:3560`) subscribes to two events of its window and never unsubscribes, so the elements created before the reload live until the editor closes, with what they refer to.
  - Only the new code runs: the old one receives no update.
  - Measured once, on 2026-12-23, with `Projects/PluginSample` (two entities) in a Debug editor on .NET 9.0.23: each reload added about 8.5 MB of reachable managed objects and 17.6 MB of private memory, over 10 reloads made by Play after a change. 10 Play sessions without a reload added 0.9 MB and 1.4 MB each. A bigger world costs more.
  - Restart the editor to give the memory back. The cause is being fixed in MGUI separately.
  - A project with only `GameplayDllName` logs the same kind of warning when it reloads. Its cause was not analyzed.
- An open `.entity` document also keeps a component of the old code.
- Creating an asset from a plugin is not in the undo history.
- The editor does not guard the getter given to `CreateProperty`: one that throws is not caught by the plugin host.
- `Load Layout` drops the document tabs.
- While the old code is still in memory, an MGUI theme that names a control class of a plugin can fail with `Multiple control types matched`.

## Verified in the editor

On a copy of `Projects/PluginSample`, on 2026-12-23: `Build Scripts`, the details and the panel, the command and its undo, a change of both modules followed by `Build Scripts`, a change followed by Play, an exception in `Activate` and its repair, and the save. The modified plugin document and the panel of a missing plugin were seen with a trial plugin that is not in the repository.
