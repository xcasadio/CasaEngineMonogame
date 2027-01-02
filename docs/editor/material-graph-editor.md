# Material graph editor

> **Status:** Partial
> **Verified against:** `f0469088b + this change`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.materialgraph` file: opening, creating, wiring and saving a graph, and what a save generates.
> **Code:** `CasaEngine.Editor/GameEditor.MaterialGraph.cs`, `CasaEngine.Editor/Controls/MaterialGraphPanel.cs`, `CasaEngine.Editor/Controls/MaterialGraphInspector.cs`, `CasaEngine.Editor/Controls/MaterialGraphDocumentMapper.cs`, `CasaEngine.Editor/Controls/MaterialGraphCommandStack.cs`, `CasaEngine.Editor/Controls/MaterialGraphCompatibility.cs`, `CasaEngine.Editor/Controls/MaterialGraphPanel.Preview.cs`, `CasaEngine.Editor/Controls/MaterialGraphPreview.cs`

## Objective

Describe the surface of a material with nodes and wires. Saving the graph generates the effect and the material type that materials then use. The file and what is generated from it are described in [material-graphs.md](../engine/material-graphs.md).

## Prerequisites

An open project.

## Access

- Right-click a folder in the grid of the Content Browser (not in the folder tree), then `Create Material Graph`: a `NewMaterialGraph.materialgraph` file holding only the surface node is created, added to the asset catalogue and opened.
- Double-click a `.materialgraph` file in the Content Browser to open it.

Opening a graph that is already open activates its tab and keeps its changes. A graph deleted and created again under the same name opens in a tab of its own: the old tab keeps its changes, cannot save them, and is marked `(deleted)` in its title. Open graphs that share a file name show their folder in their titles. A file that cannot be read is refused with its reason in the log. A link that names a port which does not exist opens the graph read only.

## Interface

One tab per graph, named after the file, with `*` when it has unsaved changes. The tab holds, from top to bottom:

- a toolbar: `Apply`, `Auto apply`, the shape of the preview (`Sphere`, `Cube`, `Plane`), `Code`, then the added pixel instructions, the textures out of 16 and the settings;
- the node graph, with a faint grid that nodes snap to, and the 3D preview on its right;
- the errors and warnings, each with the node and, when known, the port.

A graph that is read only shows the reason above the graph.

## Panels

The Hierarchy panel is empty. The Inspector shows the values of the selected node, or those of the surface while nothing is selected; with several nodes selected it says how many.

## Actions

- Add a node: right-click empty space and pick it in the list, or drag a wire from a port to empty space and pick among the nodes it can connect to.
- The list holds the categories `Inputs`, `Settings`, `Patterns`, `Math` and `Channels`, and `Comment`.
- Connect: drag from a port to another one. A wire that the graph could not generate is refused. A second wire on an input replaces the first one.
- Select with a click, Ctrl+click or a rectangle; drag to move.
- Delete, copy and paste nodes and comments. A pasted setting node gets a key of its own. The surface node cannot be deleted or copied.
- Write or edit the text of a comment: double-click it.
- Middle-drag moves the view, the mouse wheel zooms.

## Preview

The preview shows the last graph that compiled, and shows the missing material before the first one. A value of a setting (`Number`, `Color` default) shows at the next frame. Anything that changes the effect (a node, a wire, a value typed on an input, the surface mode, the faces, a texture node's filter, wrap or empty texture) shows after a compilation: `Apply`, or half a second after the last change while `Auto apply` is on, which it is when the graph opens. The automatic Apply does not validate the text being typed in the Inspector, and a graph that cannot be compiled is applied once it is fixed. With `Auto apply` off, the toolbar says `Preview out of date: press Apply` while the graph differs from the last Apply. A compilation writes only under `.cache/material-graphs`: the files of the project and the world change at the save. Textures are empty in the preview, since a material chooses them. `Code` shows the effect of the preview instead of the graph, read only.

## Errors and cost

An error of the graph is shown without compiling: the node has a red border and the message names it. An error of the compiler is put on the node that wrote the faulty line, and one outside the lines of the graph is reported as a defect of the template. In both cases the preview keeps the last valid effect. Above 16 textures the graph is neither compiled nor generated. More than 6 textures, 128 added instructions or 16 settings only warn, as does a wired `Opacity Mask`: the shadow stays solid, and `cast_shadows` set to `false` in a material removes it. The instruction count is the one of the compiled program, not a duration, and it is that of the last compilation.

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

Ctrl+S or `File > Save` writes the graph at once, then compiles its effect in the background and writes the `.fx` and `.matdef` files next to it when the compilation ends. Intermediate files go to `.cache/material-graphs` in the project. A save with a graph as the active document generates that graph even when it is not modified: this brings back the question about files changed by hand after `No` or after a regeneration, and writes a deleted effect again. Another graph that was only opened is not written.

- A graph that does not compile is saved, and a message gives the errors.
- A refused save shows its reason in a message and in the log. A message also says when a saved graph was not generated, because its file was renamed, moved, deleted or changed while the effect compiled.
- Generated files changed by hand are kept, and the editor asks before it replaces them; `No` is the default. The question can come after the tab was closed with a save. While quitting, it stops the quit once: answer, then quit again.
- When the generated files belong to another graph, a message says so. A copy made outside the editor is also offered `Generate its own files` when the generated files carry the name of another graph, or its own name and lie in another folder where another graph of the project names them, under that name or a new one; the original is not. If the files of the copy's name are refused too, the copy keeps the ids it had.
- A graph file changed by another program while the graph is open is not overwritten without a question: Ctrl+S, `File > Save` and the save asked on close or quit ask first, and `No` keeps the file. A change made while the effect compiles is kept as well, and nothing is generated until the next save. The remote command `project.save` does not ask and does not overwrite.
- Closing a modified graph asks to save it, as for the other documents ([editor-message-boxes.md](editor-message-boxes.md)).

## Regenerating after an engine update

A generated effect holds a copy of the material template, so it keeps working when the engine changes. Opening a project rewrites nothing: when graphs come from an older template, a message and the log give their number. `Tools > Regenerate material graphs` compiles them one after the other and writes their files, then says how many were regenerated. A generated file changed by hand is kept and named, and so is a graph that does not compile, with its reason. The command works on the files on disk, not on unsaved changes of an open graph. It is not offered during play mode. Opening another project stops it, and the message says how many graphs were left.

## Undo and redo

Each gesture is one entry of the history of the open graph: Ctrl+Z and the Edit menu undo it, and so does the remote command `history.undo` with `context` = the `.materialgraph` file. While a graph is the active document, undo does not change the world or another graph. A read-only graph accepts no change.

## Limitations

- `Auto apply`, the shape and `Code` are not remembered between two openings.
- A graph renamed or moved in the Content Browser while open is followed by its asset id: the next save writes the new file, and its `.fx` and `.matdef` keep their names. The tab takes the new name at that save. A compilation that ends after the rename writes nothing and says so. A graph deleted, or renamed by another program, is not followed: its save is refused with a message.
- A remote client edits a graph with the `material_graph.*` commands of [editor-remote-control.md](editor-remote-control.md); it cannot move a node, edit a comment or replace generated files changed by hand.
- The colour picker of the Inspector is confirmed with Enter: at 1600x900 its OK and Cancel buttons were not visible.
- A comment is drawn over the nodes it covers, which dims them.
- A compiler error could not be provoked from a graph: its display is covered by a test with a replaced compiler only.
- The messages of a refused or skipped generation, and the tab of a graph created again after its deletion, are covered by tests only: not checked in the editor.

## Screenshots

![A graph with a Number setting wired to a noise](../images/editor/material-graph-editor-graph.png)

The `Shield` graph of `Projects/MaterialGraphSample` with its preview. The graph is larger than the tab: part of it is outside the view.

![A node in error](../images/editor/material-graph-editor-error.png)

A colour wired to the `Power` of a `Fresnel`: the node is bordered in red, the message is under the graph, and the preview shows the missing material since nothing compiled yet.

![The Inspector of a Number setting](../images/editor/material-graph-editor-inspector.png)

The `Edge width` setting selected: its name, its key, its default and its bounds.

## Links

- Tutorial: [material-graph.md](../tutorials/material-graph.md)
- [material-graphs.md](../engine/material-graphs.md), [material-definitions.md](../engine/material-definitions.md)
- [materials-and-shaders-editor.md](materials-and-shaders-editor.md)
- [ADR-0659](../decisions/0659-a-material-graph-fills-an-engine-template.md)
