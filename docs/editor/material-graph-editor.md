# Material graph editor

> **Status:** Partial
> **Verified against:** `c322595c2` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.materialgraph` file: opening, creating, wiring and saving a graph, and what a save generates.
> **Code:** `CasaEngine.Editor/GameEditor.MaterialGraph.cs`, `CasaEngine.Editor/Controls/MaterialGraphPanel.cs`, `CasaEngine.Editor/Controls/MaterialGraphInspector.cs`, `CasaEngine.Editor/Controls/MaterialGraphDocumentMapper.cs`, `CasaEngine.Editor/Controls/MaterialGraphCommandStack.cs`, `CasaEngine.Editor/Controls/MaterialGraphCompatibility.cs`

## Objective

Describe the surface of a material with nodes and wires. Saving the graph generates the effect and the material type that materials then use. The file and what is generated from it are described in [material-graphs.md](../engine/material-graphs.md).

## Prerequisites

An open project.

## Access

- Right-click a folder in the Content Browser, then `Create Material Graph`: a `NewMaterialGraph.materialgraph` file holding only the surface node is created and opened.
- Double-click a `.materialgraph` file in the Content Browser to open it.

Opening a graph that is already open activates its tab and keeps its changes. A file that cannot be read is refused with its reason in the log. A link that names a port which does not exist opens the graph read only.

## Interface

One tab per graph, named after the file, with `*` when it has unsaved changes. The tab holds the node graph with a faint grid that nodes snap to. A graph that is read only shows the reason above the graph.

## Panels

The Hierarchy panel is empty. The Inspector shows the values of the selected node, or those of the surface while nothing is selected; with several nodes selected it says how many.

## Actions

- Add a node: right-click empty space and pick it in the list, or drag a wire from a port to empty space and pick among the nodes it can connect to.
- The list holds the categories `Inputs`, `Settings`, `Patterns`, `Math` and `Channels`, and `Comment`.
- Connect: drag from a port to another one. A wire that the graph could not generate is refused. A second wire on an input replaces the first one.
- Select with a click, Ctrl+click or a rectangle; drag to move.
- Delete, copy and paste nodes and comments. A pasted setting node gets a key of its own. The surface node cannot be deleted or copied.
- Edit a comment: double-click it.
- Middle-drag moves the view, the mouse wheel zooms.

## Editable properties

| Node | Rows |
|---|---|
| Surface (nothing selected, or the surface node) | `Surface` (the surface mode), `Two sided` |
| `Number` | `Name`, `Default`, `Minimum`, `Maximum` (empty for none) |
| `Color` | `Name`, `Default` |
| `Texture` | `Name`, `Without a texture` (White or Black), `Filter`, `Wrap` |
| Any node with an input that no wire feeds | Under `Inputs`, the value of that input |

The `Key` of a setting is shown and cannot be changed: materials store their values under it, so renaming a setting keeps them. A new `Number` setting has the default 0 and a new `Color` setting is white. NaN and infinities are refused.

## Workflow

1. Create a graph from the folder menu, or open one.
2. Add nodes and wire them to the surface node.
3. Press Ctrl+S.
4. Create a material of the generated type.

## Shortcuts

| Keys | Action |
|---|---|
| Delete | Delete the selection |
| Ctrl+C, Ctrl+V | Copy, paste |
| Ctrl+Z, Ctrl+Y | Undo, redo (the history of the editor) |
| A, F, Home | Frame all, frame the selection, go to the origin |
| Escape | Cancel the drag in progress |
| Ctrl+S | Save every modified document |

## Saving

Ctrl+S or `File > Save` writes the graph at once, then compiles its effect in the background and writes the `.fx` and `.matdef` files next to it when the compilation ends. Intermediate files go to `.cache/material-graphs` in the project. A graph that was only opened is not written.

- A graph that does not compile is saved, and a message gives the errors.
- Generated files changed by hand are kept, and the editor asks before it replaces them. The question can come after the tab was closed with a save. While quitting, it stops the quit once: answer, then quit again.
- When the generated files belong to another graph, a message says so. A copy made outside the editor, whose generated files carry the name of another graph, is also offered `Generate its own files`; the original is not. If the files of the copy's name are refused too, the copy keeps the ids it had.
- A graph file changed by another program while the graph is open is not overwritten without a question: Ctrl+S, `File > Save` and the save asked on close or quit ask first, and `No` keeps the file. A change made while the effect compiles is kept as well, and nothing is generated until the next save. The remote command `project.save` does not ask and does not overwrite.
- Closing a modified graph asks to save it, as for the other documents ([editor-message-boxes.md](editor-message-boxes.md)).

## Undo and redo

Each gesture is one entry of the history of the open graph: Ctrl+Z, the Edit menu and the remote command `history.undo` undo it. While a graph is the active document, undo does not change the world or another graph. A read-only graph accepts no change.

## Limitations

- No preview, no `Apply`, no errors shown on the nodes and no cost counter. They are planned by the `add-material-graph` change. Bounds that exclude the default are only reported at the save.
- A graph renamed, moved or deleted while open is not followed: its save is refused with a message. Give the file its old name and place back, then save; closing without saving loses the changes.
- No remote command edits a graph.
- Not checked in the running editor: creation from the folder menu, paste, comments, the questions asked after a save and on close.

## Screenshots

![A graph with a Number setting wired to a noise](../images/editor/material-graph-editor-graph.png)

The `Shield` graph of `Projects/MaterialGraphSample` after a `Number` node was wired to a noise and saved. The graph is larger than the tab: part of it is outside the view.

![The Inspector of a Number setting](../images/editor/material-graph-editor-inspector.png)

The `Edge width` setting selected: its name, its key, its default and its bounds.

## Links

- [material-graphs.md](../engine/material-graphs.md), [material-definitions.md](../engine/material-definitions.md)
- [materials-and-shaders-editor.md](materials-and-shaders-editor.md)
- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
