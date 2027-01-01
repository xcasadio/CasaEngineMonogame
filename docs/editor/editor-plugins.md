# Editor plugins

> **Status:** Implemented
> **Verified against:** `ac43ebc09`; the rebuild after an added, renamed or removed source against `2020d9962 + this change`; the build of the plugins in the background against `1134f7409` + this change (tests)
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
| Play | Does the same first, when a source is newer than the loaded module, was added, renamed or removed, or when an IDE rebuilt it |

1. A modified document of a plugin, or a shared asset edited in the viewport and not saved, refuses the reload, with a message that names it: save or undo first.
2. All the modules are built, in `.casaeditor/plugin-build/`, in the background: the editor stays usable and the World Viewport says `Building scripts...`. Play waits and starts by itself; Play or Stop asked again takes the request back (see [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md)). The result is loaded once no drag and no field being typed in is in progress, and the documents of step 1 are checked again then. If one does not build, nothing changes: the old code stays in use. When `dotnet` cannot be started, the reload is refused with a message.
3. The world is kept in memory, the plugins are stopped, the new modules are copied to `Binaries` and loaded, and the world is created again with the new types. The contents of the panels are created after the world, here and when a project opens.

Each installed build writes the list of the sources of a module to `.casaeditor/script-build/<assembly name>.sources.txt`, with the date of the assembly it describes; nothing is added to `Binaries`. A module that has no list for the date of its DLL, delivered with its sources, built by an older editor or by an IDE, is built once at the next Play.

The editor deletes the previous build when a new one is installed, and a failed one at once. It loads copies of the modules, kept in one temporary folder until it closes. The next editor deletes the folders of those that ended, never those of one that runs.

Changes of the world that are not saved are kept. The undo history is emptied, and the selection is cleared. The open documents of the plugins are closed and not opened again.

## When a plugin fails

The editor stays usable, and the log names the plugin.

| What fails | What the editor does |
|---|---|
| The manifest is refused, or a runtime module or the gameplay assembly does not load, or its `Initialize` throws | Opens the project; the unknown components of the world are kept as they are; Play is refused with the reason |
| An editor module does not load | Logs the reason and goes on without what this module adds. Its runtime module stays active and Play is allowed |
| The code cannot open a world at the start of the project or from the Content Browser | Shows an empty world and the error, and does not change the file. The next successful reload opens the world, unless unsaved changes of an earlier one are kept: that one opens then. Play is refused |
| The new code cannot open the world after a reload | Shows an empty world and the error, and keeps the content of the world with its unsaved changes: `Save` writes it, and the next successful reload opens it. What is added to the empty world is lost. Play is refused |
| The world cannot be kept before a reload, or the build cannot run (disk full, `dotnet` not found) | Refuses the reload with the reason; the current plugins go on |
| `Activate` throws | Removes what the plugin had registered; its runtime module stays active |
| The content of a panel is created, measured or drawn, or fails at two updates in a row | Shows that the panel is unavailable. One failed update, such as a click, only logs the error |
| A component editor is built, shown or refreshed | Shows the standard details |
| The getter given to `CreateProperty` | Keeps the last value shown, logs the error once, and refuses an edit of that value |
| The setter given to `CreateProperty` | Refuses the edit and logs the error |
| A command, its undo or its redo | Logs the error. A command that fails when it runs is not in the history |
| A handler of `SelectionChanged` | Logs the error; the other handlers are called |

Repair the source and use `File` > `Build Scripts` again.

A project that was never built here (no `.casaeditor/script-build` and no `.casaeditor/plugin-build` folder) is not a failure to repair: a module that has a csproj and no assembly yet, the plugins that depend on it and the gameplay assembly are logged as information, not as errors, and Play builds them first. Once a build has run, a failed one included, a missing module is an error again.

## Known limits

- **The old code can stay in memory after a reload**; the editor then logs a warning.
  - The old code is freed some frames after the reload. The user interface keeps what it drew last until its next update, so `PluginManager.UpdateReleaseCheck` looks again three frames later, and only then logs either `Plugin context unloaded.` or a warning that the code stays in memory.
  - Measured on 2026-12-24 by an agent, with remote commands, on a copy of `Projects/PluginSample` in a Debug editor. Nine reloads in a row, with the panel shown, and in six of them the component selected and edited: the old code was freed each time, with one panel each time. Private memory still rose from 416 to 484 MB, about 8.5 MB per reload; the working set stayed between 281 and 293 MB. The cause of that rise is not known.
  - **One case is not explained.** The first time the drop-down of a plugin enumeration is opened and closed in a session, the next reload does not free the old code, which was still there two reloads later. This was seen in three sessions. In the one session where the drop-down was opened and closed again, that code was freed. No managed reference to it was found in a process dump.
  - MGUI or .NET also keeps the old code in these cases: a binding that converts a value of a plugin type, such as an enumeration to text, because `TypeDescriptor` keeps every type it is asked about; a host whose content is set to null, which keeps its last element; the last element clicked with a mouse button, until the next click with that button.
  - Old code that stays in memory is not used: it receives no update and no event, and lookups of types return the new types only. `EditorPluginUnloadTests` checks it. Restart the editor to give the memory back.
  - A project with only `GameplayDllName` logs the same kind of warning when it reloads. Its cause was not analyzed.
- An open `.entity` document also kept a component of the old code on 2026-12-23. This was not tried again since.
- An object of a plugin kept in a static field of the engine or of the editor, or in a cache the editor does not know, also keeps the old code in memory: the editor removes only what goes through the context.
- After a typed data schema of a plugin is withdrawn, a reload can wait up to 2 seconds for .NET to let go of its type ([ADR-0406](../decisions/0406-project-plugins-share-one-load-context.md)). The editor does not answer during that time.
- The contract exposes the elements of MGUI: a breaking change of MGUI also breaks the editor modules ([ADR-0407](../decisions/0407-editor-plugins-use-a-separate-contract.md)).
- Creating an asset from a plugin is not in the undo history.
- The code of a component itself, such as `Update`, is not guarded in the edited world: an exception there closes the editor, as for a gameplay script. Neither is the code of a window or a menu that a plugin opens by itself.
- `Load Layout` drops the document tabs.
- While the old code is still in memory, an MGUI theme that names a control class of a plugin can fail with `Multiple control types matched`.

## Verified in the editor

On a copy of `Projects/PluginSample`, on 2026-12-23: `Build Scripts`, the details and the panel, the command and its undo, a change of both modules followed by `Build Scripts`, a change followed by Play, an exception in `Activate` and its repair, and the save. The modified plugin document and the panel of a missing plugin were seen with a trial plugin that is not in the repository.

On 2026-12-24, an agent played these with remote commands: a world that cannot be opened, as the first and as the second world; a build folder that cannot be written; the series of reloads described in the known limits.
