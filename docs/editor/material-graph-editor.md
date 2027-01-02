# Material graph editor

> **Status:** Partial
> **Verified against:** `08b5b7041` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.materialgraph` file: opening, creating, wiring and saving a graph, and what a save generates.
> **Code:** `CasaEngine.Editor/GameEditor.MaterialGraph.cs`, `CasaEngine.Editor/Controls/MaterialGraphPanel.cs`, `CasaEngine.Editor/Controls/MaterialGraphDocumentMapper.cs`, `CasaEngine.Editor/Controls/MaterialGraphCommandStack.cs`, `CasaEngine.Editor/Controls/MaterialGraphCompatibility.cs`

## Objective

Describe the surface of a material with nodes and wires. Saving the graph generates the effect and the material type that materials then use. The file and what is generated from it are described in [material-graphs.md](../engine/material-graphs.md).

## Prerequisites

An open project.

## Access

- Right-click a folder in the Content Browser, then `Create Material Graph`: a `NewMaterialGraph.materialgraph` file holding only the surface node is created and opened.
- Double-click a `.materialgraph` file in the Content Browser to open it.

Opening a graph that is already open activates its tab and keeps its changes.

## Interface

One tab per graph, named after the file, with `*` when it has unsaved changes. The tab holds the node graph with a faint grid that nodes snap to. A graph that is read only shows the reason above the graph.

## Panels

The Hierarchy and Inspector panels are empty while a graph is the active document.

## Actions

- Add a node: right-click empty space and pick it in the list, or drag a wire from a port to empty space and pick among the nodes it can connect to.
- The list holds the categories `Inputs`, `Settings`, `Patterns`, `Math` and `Channels`, and `Comment`.
- Connect: drag from a port to another one. A wire that the graph could not generate is refused. A second wire on an input replaces the first one.
- Select with a click, Ctrl+click or a rectangle; drag to move.
- Delete, copy and paste nodes and comments. A pasted setting node gets a key of its own. The surface node cannot be deleted or copied.
- Edit a comment: double-click it.
- Middle-drag moves the view, the mouse wheel zooms.

## Editable properties

Node positions, wires and comments. A new `Number` setting has the default 0 and a new `Color` setting is white. The editor has no screen yet to change the values of a node or the surface mode: they are edited in the file.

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
- Generated files changed by hand are kept, and the editor asks before it replaces them.
- When the generated files belong to another graph, the message offers `Generate its own files`.
- Closing a modified graph asks to save it, as for the other documents ([editor-message-boxes.md](editor-message-boxes.md)).

## Undo and redo

Each gesture is one entry of the history of the open graph: Ctrl+Z, the Edit menu and the remote command `history.undo` undo it. While a graph is the active document, undo does not change the world or another graph. A read-only graph accepts no change.

## Limitations

- No screen for the values of a node, no preview, no `Apply`, no errors shown on the nodes and no cost counter. They are planned by the `add-material-graph` change.
- The default value of an unconnected input is not shown.
- A graph renamed, moved or deleted while open is not followed: its save is refused, close it and open it again.
- No remote command edits a graph.
- Not checked in the running editor: creation from the folder menu, paste, comments, the questions asked after a save and on close.

## Screenshots

![A graph with a Number setting wired to a noise](../images/editor/material-graph-editor-graph.png)

The `Shield` graph of `Projects/MaterialGraphSample` after a `Number` node was wired to a noise and saved. The graph is larger than the tab: part of it is outside the view.

## Links

- [material-graphs.md](../engine/material-graphs.md), [material-definitions.md](../engine/material-definitions.md)
- [materials-and-shaders-editor.md](materials-and-shaders-editor.md)
- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
