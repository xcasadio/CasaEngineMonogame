# UI screen editor

> **Status:** Partial
> **Verified against:** `6ca39ee7d`; saving a renamed or deleted screen, the warning of a screen that does not open, and the PNG export, against `e249e3dc2 + this change`; following a screen that did not open against `851a3914c + this change`
> **Verification:** code, build, editor, manual check missing
> **Summary:** How to open, edit, preview and save a UI screen (`.uiscreen` and its XAML) in the editor: the four panels, the commands that exist, what a save writes, undo and redo, the remote commands, and the known defects of the tool. The Export PNG button, the close questions and the reload from disk were read in the code and not replayed.
> **Code:** `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, `UIScreenHierarchyPanel.cs`, `UIScreenInspectorPanel.cs`, `UIScreenToolboxPanel.cs`, `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Editor/Remote/EditorRemoteScreenCommands.cs`, `CasaEngine.EditorServices/ScreenEditor/`

Defects of this tool found by the review are listed in [the review](../audits/retrodoc-review-ui-screens.md) and cited by their identifier in [Limitations](#limitations).

## Objective

Edit an MGUI screen of a game without writing its XAML by hand: pick controls from a toolbox, set their properties in an inspector, move and resize them in a preview drawn at a chosen window size, and save the result back to the XAML file. A screen is two files, a `.uiscreen` JSON envelope and the XAML it names (`source_xaml_file`); the authoring rules are in [screen-authoring-conventions.md](ui-screen-editor/screen-authoring-conventions.md).

## Prerequisites

- A project open in the editor, with a `.uiscreen` asset in its catalog whose `source_xaml_file` names an existing XAML file. The editor has no command that creates a screen: write the envelope and the XAML by hand first.
- A screen file that is missing, cannot be read or has no `source_xaml_file` does not open, and the log gets one warning that names the file and the cause. The legacy `*.screen` extension is routed to the same code and is refused the same way.

## Access

Double-click a `.uiscreen` file in the Content Browser, or call `asset.open` from the remote control (see [Remote control](#remote-control)). The screen opens as a document tab titled with the asset name, in the document tab group. Its panel id is `panel_ui_screen_<asset id>`.

Opening a screen that is already open activates its tab. If that screen has unsaved changes, they are kept and the file is not reloaded; the log gets `Unsaved changes kept for <xaml path>`. Otherwise the files are read again and the undo history of the screen is cleared.

## Interface

When a screen is active, the editor shows four panels (replayed in the editor, see [Screenshots](#screenshots)):

- the **preview** in the central document tab group, with a header and a toolbar above the drawing and a status line under it;
- the **Hierarchy** and the **Toolbox** as two tabs of the same group on the left;
- the **Inspector** on the right.

Hierarchy, Toolbox and Inspector follow the active screen document: there is one panel of each kind, and it is bound to the active screen document.

![The Hierarchy, preview and Inspector of the Main Menu screen of the SampleProject sample](../images/editor/ui-screens-editor-panels.png)

## Panels

### Preview (tab titled with the asset name)

The tab title is the asset name, followed by ` *` while the document is modified. Above the drawing:

- a line `<.uiscreen file> -> <xaml file>`;
- the resolution presets **1280×720**, **1920×1080**, **375×667**, **768×1024**;
- **Grid** and **Snap** toggles (snap step 32 design pixels), the zoom buttons **-**, the zoom value (**100%**) and **+** (step 25%, from 25% to 400%), and **Export PNG**.

Under the drawing, a status line, for example `Loaded main-menu.xaml. Preview: 1920×1080, UI ×1, zoom 100%`, then `Preview rebuilt.` or `Preview refreshed.` after an edit. A load or build error is shown in the panel with a **Copy error** button.

The preview is built by MGUI from the serialized document (see [architecture.md](ui-screen-editor/architecture.md)). A newly opened screen starts at the `preview_resolution` of its `.uiscreen` (the sample uses 1920x1080); a preset changes the resolution of that panel only and is written nowhere. The screen is drawn at its design scale inside the chosen window size (ADR-0277), a screen with `fill_view` fills it (ADR-0278), and the bitmap fonts the screen declares are used (ADR-0279). In design time the preview replaces some texts by sample text, see [Limitations](#limitations).

Interaction in the preview:
- a click selects the node under the pointer; when several overlap, the smallest area wins, then the deepest node;
- dragging a node (after a 3 px threshold) moves it: it changes its `Margin`, or its position among the children when its parent is a `StackPanel`; the command is created once, when the mouse is released;
- the corner handles (12 px) of the selected node resize it: one "Resize" command that sets `Width`, `Height` and, when needed, `Margin`.

An element of `world_attachments` ([ADR-0435](../decisions/0435-screen-elements-are-attached-to-the-world.md)) is `Hidden` in the XAML: the preview shows it on its `preview_point`, with the pivot, the offset and the bounds the game uses, at every resolution and zoom. It is selected and resized where it is shown, and a drag does not move it. The status line names what the game would refuse (an element that is not declared, not `Hidden`, or inside another attached one) and a malformed `preview_point`, for which the centre is used.

### Hierarchy (tab "Hierarchy")

A tree of the nodes of the screen. Each line shows the control type and, in italics, the node `Name`. Above it: a refresh button, a delete button (shown as an x), a **Filter…** box and a breadcrumb such as `Window › StackPanel › TextBlock[lbl1]`. The status line reads `No screen loaded`, `No matches.` or `N result(s)`. A right-click opens a menu with **Select**, **Duplicate** and **Delete**. Selecting a line selects the node in the preview and in the Inspector, and the reverse.

### Toolbox (tab "Toolbox")

Click-only (no drag and drop). Buttons by category:

| Category | Controls |
|---|---|
| Layout | Stack Panel, Dock Panel, Grid, Uniform Grid, Scroll Viewer, Border, Expander |
| Controls | Button, Text Block, Text Box, Check Box, Radio Button, Combo Box, List Box, Image |
| Input | Slider, Progress Bar |

![The Toolbox tab](../images/editor/ui-screens-editor-toolbox.png)

### Inspector (panel "Inspector")

An inspector with a **Search** box that filters the rows. The categories are **General** (the node `Name`), then those of the properties of the control: for example **Layout** (Width, Height, Margin, Padding, alignments, min and max sizes), **Appearance** (Opacity, Visible, Enabled, and for a `Button` [Focused Background](ui-screen-editor/screen-authoring-conventions.md#the-look-of-the-element-that-has-the-focus), its look while the keyboard or the gamepad has chosen it) and one category named after the control type (for example **TextBlock**: Text, Font Size, Wrap Text, Bold, Italic). Rows for a property of an asset reference (an `Image` source, for example) add a second row `<name> asset` that picks the asset from the catalog.

The last category, **World attachment**, edits the entry of the node in `world_attachments` of the `.uiscreen` ([ADR-0435](../decisions/0435-screen-elements-are-attached-to-the-world.md), fields in [UI screens](../engine/ui-screens.md)). **Can be attached** adds or removes the entry; the other rows show while there is one: **Pivot**, **Offset**, **Bounds** and its four margins, **When target lost**, **Preview point**. Each change is one undo step and redraws the preview. The root, a node without a name, and a node whose name another one has are refused with the reason under the row. The element must also be `Hidden` in the XAML, which the status line of the preview says.

Status texts: `No node selected.`, `No screen loaded.`, `Node not found.`.

## Actions

| Action | Where | Effect |
|---|---|---|
| Open a screen | Content Browser | See [Access](#access). |
| Add a control | Toolbox button | The new node becomes the last child of the selected node if that node can hold children (a `Button` can: it holds a single content child), otherwise the last child of the selected node's parent (D30: the specification says "after" the selected node, the code appends at the end of the parent; see [Limitations](#limitations)). With nothing selected it goes into the root when the root holds children. A screen whose root is a leaf control and nothing selected refuses the add with a message, and nothing is added to the history. When a leaf root is selected, the root is wrapped in a `StackPanel` that receives the new node. The new node is selected and gets a name from its type (`lbl1`, `btn2`, ...); a `TextBlock` starts with `Text="Text"`. |
| Select a node | Hierarchy line, preview click | Shared by the three panels. |
| Edit a property | Inspector row | A text value is applied on Enter or when the field loses focus. An empty value is stored as no value (`null`) and a property that had none is left unchanged. A property that had a value keeps its entry with a `null` value, which is not written: the attribute leaves the XAML and the control takes its default. An integer field refuses a bad value with `Must be an integer.`, a number field with `Must be a number.`, a boolean field with `Must be True or False.`. |
| Rename | Inspector, `Name` row | A command of its own (`RenameNodeCommand`). The attachment to the world of the node follows the new name; an attached node cannot lose its name or take one already used, and another node cannot take the name of an attached one. An entry of `world_attachments` that no node has is given to the node renamed to its name; a pasted, duplicated or added node does not get such a name on its own. |
| Duplicate | Hierarchy menu, Edit > Duplicate | A copy of the node next to it, with a new unique name (`btnPlay` gives `btnPlay2`). |
| Delete | Hierarchy delete button and menu | Removes the node and its leading comments from the XAML on save, and the attachments to the world of the node and of what it holds. The root cannot be deleted: a message says so, and nothing changes. |
| Cut, Copy, Paste | Edit menu, Ctrl+X, Ctrl+C, Ctrl+V | The node is copied as XAML text; a paste parses that text. A cut also keeps the attachments to the world it removes, and each paste of it gives them to the pasted elements, under their new names; a copy takes none, like a duplicate. The root cannot be cut: a message says so, and neither the document nor the clipboard changes. |
| Move, resize | Preview | See [Preview](#preview-tab-titled-with-the-asset-name). |
| Refresh | Hierarchy refresh button | Redraws the tree. |
| Export PNG | Preview toolbar | Opens a file dialog titled "Export screen as PNG", then writes the visible part of the preview frame, replacing an existing file. A frame partly hidden by the zoom or the scroll position gives a warning in the log; a frame entirely hidden writes no file. A failed write is logged. |
| Reload | Automatic | A watcher on the `.uiscreen` and its XAML reacts when the file bytes change on disk. A screen that is not modified is reloaded, its undo history is cleared and it reads as saved. A modified screen keeps its unsaved edits, and a message naming the changed files warns once for each external version, and again if that version comes back after a save. Under automation the warning only goes to the log. A file that cannot be read or parsed leaves the shown document, and the next change is tried. Before saving a screen whose XAML or `.uiscreen` file changed since it was loaded, the editor asks `'<path>' changed on disk since it was loaded. Save the screen anyway?` (Yes / No), naming the file or both files that changed, one question per screen. No is the default: Enter and Escape answer it. No keeps the edits, writes nothing and cancels a close, a quit or a project switch in progress. Yes covers the content the files had when the question was asked: if they changed since, the question comes back. A file that exists but cannot be read is never written over: the save fails and the log names it. Under automation and for `project.save`, nothing is asked: the screen is not written and the caller gets an error. |

## Editable properties

The properties come from the control registry (`UIPropertyRegistry`) and are the rows the Inspector shows for the selected control. Their labels are in the Inspector; a node can also carry properties the Inspector does not list (`screen.get` names them in `other_properties`). Defaults are those of MGUI: a property that is not set has no attribute in the XAML, and clearing a row removes the attribute.

## Workflow

1. Open a screen: double-click its `.uiscreen` in the Content Browser.
2. Read its hierarchy in the **Hierarchy** tab and click a line to select a node.
3. Open the **Toolbox** tab and click a control to add it; the tab title gets ` *`.
4. Edit its properties in the **Inspector**; the preview updates at once.
5. Adjust the layout in the preview: drag to move, drag a corner handle to resize. Switch presets to check other sizes.
6. Undo or redo as needed (see [Undo and redo](#undo-and-redo)).
7. Save with **File > Save** or Ctrl+S (see [Saving](#saving)).

The same path, replayed step by step on a copy of a sample, is the [UI screen tutorial](../tutorials/ui-screen.md).

## Shortcuts

Bound in `GameEditor` (the keyboard handler near `Ctrl+Z`):

| Shortcut | Action |
|---|---|
| Ctrl+Z | Undo |
| Ctrl+Y, Ctrl+Shift+Z | Redo |
| Ctrl+D | Duplicate |
| Ctrl+C, Ctrl+X, Ctrl+V | Copy, cut, paste |
| Ctrl+S | Save (the whole project, see below) |

The Edit menu holds **Undo**, **Redo** (with the description of the entry), **Duplicate**, **Cut**, **Copy** and **Paste**.

## Saving

File > Save and Ctrl+S both call `RequestSaveProject`, which asks about the screens another program changed and then calls `SaveCurrentProject`, which saves the **whole project**: every modified screen document first (with the other modified asset documents), then the current world and the asset catalog. For a screen, `UIScreenDocumentFileWriter` writes the **XAML file**:

- if the document did not change semantically, the original bytes are written back unchanged;
- otherwise the lossless serializer edits the kept XML tree: comments, namespaces, attribute order and the formatting of untouched tags are preserved, a new node is written as a new element (the `Name` attribute first, then the other attributes by name), and the BOM of the source is kept. Details: [xaml-support-matrix.md](ui-screen-editor/xaml-support-matrix.md).

The `.uiscreen` file is written in one case: when the attachments to the world changed since the last load or save ([ADR-0435](../decisions/0435-screen-elements-are-attached-to-the-world.md)). `UIScreenWorldAttachmentFileWriter` reads the file again and replaces its `world_attachments` key only; the other keys, known to the engine or not, stay as they are on disk. Changing the preview resolution or any other envelope field is not saved (D24 in the review). The content of both files is made before the first write: an envelope that cannot be read, or that has a malformed field, fails the save with both files intact. The `.uiscreen` goes first; if the XAML then cannot be written, the message names it, the screen stays modified, and the next save writes the XAML only.

A screen renamed or moved in the Content Browser while it is open is followed by its catalog id: the save writes the files the asset has now, and the old `.uiscreen` is not written back. The XAML file is the one the `.uiscreen` names at its new place, so a file left or put back at the old place is not written; the XAML the screen was loaded from is kept only when that name reaches no file (a screen that did not open, for a broken XAML, is read again at its new place). When the screen was deleted, the tab stays open and the save is refused with a message (`UIScreenPreviewPanel.TryFollowFiles`). A XAML file renamed alone is not followed.

After a successful save the tab loses its ` *`.

Closing the tab of a modified screen, or quitting the editor with one, asks a question with the buttons **Save**, **Don't Save** and **Cancel**. Closing a tab asks `Save changes to '<title>' before closing?` under the title `Close Screen`; quitting asks `Save changes to the modified documents before quitting?` followed by the list of the modified documents, under the title `Quit`. A save failure cancels the close. Under editor automation nothing is asked and the documents are abandoned with a log line. Not replayed.

## Undo and redo

Every screen document has its own history (a `UICommandStack` over an `EditorHistoryStack`, created for the screen asset). Ctrl+Z, Ctrl+Y and the Edit menu apply to the active document. The entries are: add, remove, duplicate, paste, move among children, rename, set property, apply a design constraint, and a composite for a resize. The label of an entry is its description, for example `Add Text Block`, `Set Text = Credits`.

Text typed in the Inspector is grouped into one transaction, so one undo reverts the whole typing.

Defects that touch this behavior:
- Observation: in a replay, the first `history.undo` after a text edit in the Inspector reported the previous entry and changed nothing visible; the second undo then reverted the text edit. The cause is in the code: while an Inspector text transaction is open, `EditorHistoryStack.Undo` returns without doing anything, yet the remote command reports the description of the last entry (`Add Text Block`); the refresh that follows rebuilds the Inspector, which closes the transaction and records the text edit, so the second undo reverts it. This is D13 of [the editor shell review](../audits/retrodoc-review-editor-shell.md). Why the transaction was still open after the click on another row is not established.

## Remote control

The editor can be driven by the CLI `casa-editor` or the MCP server of the same name, see [editor-remote-control.md](editor-remote-control.md) (ADR-0092). For screens:

- `asset.open` opens the screen and returns the panel id.
- `screen.get` opens the screen and returns its nodes, depth first, 1000 at most (`truncated` says when it was cut): `id`, `parent_id`, `name`, `control_type`, the editable `properties` (`name`, `type`, `value`, `editable`, `asset_types`) and the names of the other set properties (`other_properties`).
- `screen.set_property` sets a property of a node (`node` is its id or a unique name) through the history of the panel, so it is undoable. The property must be one the Inspector lists as editable and its name must not contain `{`, `:` or `.`. The value is an integer, a finite number, `true` or `false`, a text of at most 4096 characters that does not start with `{` (no markup or binding), an asset id for an image property, or `null` (or an empty text), which leaves the property without a value: it is then not written in the XAML. The command is refused in play mode and does not change the selection.
- `history.undo` and `history.redo` with `context` set to the asset id.
- `panel.list`, `panel.activate`, `capture.window`, `project.save`.

No remote command adds, deletes or selects a node. The launch option `--set-screen-property <Node>:<Prop>=<Value>` of the editor does the same as `screen.set_property` at start-up (`EditorAutomationOptions`).

## Limitations

- On a selected leaf control, the toolbox adds the new node as the last child of the parent, not right after the selected node (D30 in [the review](../audits/retrodoc-review-ui-screens.md)). Whether "after" in the specification means "just after" is an open question; this guide says what the code does.
- Export PNG writes what the window shows of the frame, not the whole screen at its own resolution: zoom out until the frame fits to export all of it. The button needs a modal Win32 dialog, so no automation can drive it: the export is covered by graphics tests, not replayed in the editor.
- The screen editor writes no other field of the `.uiscreen` than `world_attachments` (D24).
- The Inspector has a **Focused Background** row for a `Button` but no `Background` row: the background of its normal state is written in the XAML only.
- A modified screen whose XAML was deleted, replaced and then restored under a free name keeps the path it loaded (`x.xaml`), while the restored `.uiscreen` names `x_2.xaml`. The save asks its question about `x.xaml`; Yes writes over the new `x.xaml`. Nothing is overwritten without that answer. Read in the code, not reproduced.
- A screen that cannot be saved (locked or unreadable file) only writes a warning in the log, with no message box. It stays marked modified, and closing it is cancelled.
- Answering Yes to the question about an external change does not reload the `.uiscreen`: the save writes the XAML, and `world_attachments` when the editor changed them. When the editor changed none, the open screen takes the `world_attachments` of the file, so that a later change does not write over the other program's entries, and undoing an older step only restores the entries that step touched; an entry another program wrote under a name that a rename, undone or redone, takes back is set aside until the opposite step. A file that names an element twice, which the game refuses, opens with the first entry and a message. Opening it does not mark the screen modified: change the screen and save it to write only that entry. When other errors of the field would remain, the editor leaves the `.uiscreen` as it is, so the XAML still saves, and the file is corrected by hand. The rest of the envelope the screen loaded stays until it is loaded again.
- Loading a screen reads its XAML twice, once to parse it and once to remember its bytes. A change made by another program between the two reads is not detected.
- A value cleared in the Inspector or by `screen.set_property` does not rebuild the preview: it is patched on the live control (`UIScreenPreviewPanel.TryApplyPropertyUpdate`, `MGElementPropertyApplier`), so until the next rebuild the preview may differ from the default the saved file gives. A property without a value is not written (`UIScreenXamlSerializer`, tests `UIScreenXamlLosslessRoundTripTests`; checked by tests, not replayed in the editor).
- Once a preview was rebuilt by an edit or a refresh, design time is on for the rest of the session, for every screen built afterwards, and a `Button` without child elements is shown with the mock label `(name)` even though its `Content` is set (observed in the replay: `Play` became `(btnPlay)`). It is not linked to the save. The XAML on disk is not changed by this (D28 in [the review](../audits/retrodoc-review-ui-screens.md); `UIScreenPreviewBuilder.InjectMockData`, `UIDesignModeContext`).
- `UIScreenEditorSession` and `UIScreenValidator` are not used by the panels: validation is the Inspector's own, row by row.
- The editor does not cover styles, control templates or editing of bindings: those parts of a XAML file are kept as raw text (see the [matrix](ui-screen-editor/xaml-support-matrix.md)).
- Not replayed: Export PNG, cut, copy and paste, duplicate, delete, move and resize in the preview, the close questions, the reload from disk.

Specs: [screen-editor](../../openspec/specs/screen-editor/spec.md) and [ui-screen-commands](../../openspec/specs/ui-screen-commands/spec.md). The first says a toolbox control is inserted "after or inside" the selected node: the code appends it as the last child of the target (see [Actions](#actions); whether that meets "after" is the open question D30). It also says the close questions are Yes/No/Cancel, while the buttons read Save, Don't Save, Cancel.

## Screenshots

- `../images/editor/ui-screens-editor-panels.png`: Hierarchy, preview of the Main Menu screen and Inspector (StackPanel selected).
- `../images/editor/ui-screens-editor-toolbox.png`: the Toolbox tab with its three categories.

Both are recorded in [../images/README.md](../images/README.md). No screenshot of the Export PNG dialog, which automation cannot reach: manual capture to do.

## Links

- Engine guide: [ui-screens.md](../engine/ui-screens.md)
- Architecture of the system: [ui-screens.md](../architecture/ui-screens.md)
- Tutorial: [ui-screen.md](../tutorials/ui-screen.md)
- Documents of the tool: [ui-screen-editor/README.md](ui-screen-editor/README.md)
- Remote control: [editor-remote-control.md](editor-remote-control.md)
- Decisions: [ADR-0016](../decisions/0016-ui-screen-editor-v1.md), [ADR-0038](../decisions/0038-game-screens-are-assets-bound-to-view-models.md), [ADR-0277](../decisions/0277-the-screen-preview-shows-a-screen-at-the-chosen-window-size-and-design-scale.md), [ADR-0278](../decisions/0278-a-screen-may-fill-the-view-in-design-pixels.md), [ADR-0279](../decisions/0279-the-screen-preview-holds-the-bitmap-fonts-a-screen-declares.md)
