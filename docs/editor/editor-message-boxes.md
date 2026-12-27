# Editor message boxes

> **Status:** Implemented
> **Verified against:** `354bcf49c`; the Dialogs section against `109f31013` + this change; the `Save failed` box against `109f31013` + this change (tests, not tried in the editor); the refusal of a component under a generated Sub Mesh against `96cb93a06` + this change (tests, not tried in the editor)
> **Verification:** code, build, tests, manual check missing
> **Summary:** Every question and message of the editor is an MGUI message box shown one at a time over the editor desktop, and every modified document asks to save before its changes are lost.
> **Code:** `CasaEngine.Editor/Controls/EditorMessageBoxes.cs`, `EditorMessageBoxQueue`, `CasaEngine.Editor/History/ModifiedScreenCloseCoordinator.cs`, `ModifiedScreensExitCoordinator`, `ModifiedDocumentsGate`, `CasaEngine.Editor/Controls/EditorDialog.cs`

Every question and message of the editor is an MGUI message box (`MGMessageBox`), shown over the whole editor desktop,
in the editor theme, while the game loop keeps running. Decisions: [ADR-0041](../decisions/0041-editor-message-boxes-are-mgui.md)
(editor) and MGUI ADR-0018 (`MGUI/Docs/decisions/0018-modal-message-box-in-the-desktop-overlay.md`).

## What the user sees

- One box at a time, in the order the questions were asked; the next one opens when the previous one is answered.
- While a box is open, nothing else of the editor takes input: docked and floating panels, menus, the viewports and the
  editor shortcuts (Ctrl+S, Ctrl+Z, F5...) are blocked.
- Keyboard: the default button has the focus when the box opens, and Enter answers with it ("Yes" for a question, "Save" for a save question, "No" for the question about a screen changed on disk); Escape chooses the cancel button ("No", or "Cancel"). Space and Tab are MGUI behaviour that this pass did not trace.
- Labels: plain messages have "OK"; delete confirmations "Yes" / "No"; save questions "Save" / "Don't Save" / "Cancel".
- A message too tall for the screen scrolls with the mouse wheel or its scroll bar, under the title; the buttons keep their place and size. `EditorMessageBoxes` puts the message block of `MGMessageBox` in a scroll viewer, so it relies on the box keeping that block and its button row in one panel (checked by `EditorMessageBoxesTests`). The keyboard does not scroll it: the focus stays on the buttons.
  No icons.

## Dialogs

Four windows of the editor ask for a choice or a text: `Select Asset`, `Add Component`, the name editor of the Hierarchy
(`Rename Entity`) and `Open a project`. All are opened through `EditorDialog` and behave the same
([ADR-0537](../decisions/0537-every-editor-dialog-goes-through-editor-dialog.md)):

- The cross, Escape (also while a text is being typed) and the `Cancel` button close the dialog. Nothing changes and no
  history entry is made. The project launcher has no `Cancel` button.
- Enter does the main button, unless a button has the keyboard focus: Enter then does that button. A refused input, such
  as an empty name, keeps the dialog open. In the project launcher the main button is `Open Selected`, and `Create` while the new project form is shown.
- The first useful field has the focus when the dialog opens, without a click.
- A click outside does nothing: the dialog stays and the editor behind it does not get the click.
- With a message box over a dialog, Escape closes the message first.
- While a dialog is open, no shortcut of the editor acts (F5, Ctrl+Z, Ctrl+Y, Ctrl+S, Ctrl+D, C, X, V), whatever has
  the focus in the dialog. A double-click on a recent project or on a list item opens or chooses it.

In code, build the `EditorDialog` with its owner window, size and title, then call `Open(content, initialFocus, accept)`;
the main button calls `Accept()` and `Cancel` calls `Cancel()`. `EditorDialogGuardTests` refuses a window built another
way in `CasaEngine.Editor`. It does not read the sources of an editor plugin: a window that a plugin builds itself has
none of these behaviours, apart from its cross, which MGUI wires itself (MGUI ADR-0058).

## Usage (code)

`GameEditor` owns one `EditorMessageBoxes` (`CasaEngine.Editor/Controls/EditorMessageBoxes.cs`) and passes it to the
panels that need it (`ContentBrowserPanel`, `ProjectLauncherWindow`, through their internal constructors). The answer
arrives in a callback, never on the line after the call:

```csharp
_messageBoxes.ShowMessage("Content Browser", errorMessage);

_messageBoxes.AskYesNo("Content Browser", $"Delete '{item.Name}'?", confirmed =>
{
    if (confirmed)
    {
        DeleteItem(item);
    }
});

_messageBoxes.AskSave("Close Screen", $"Save changes to '{title}' before closing?", answer =>
{
    // EditorSaveAnswer.Save, DontSave or Cancel
});
```

The ordering is `EditorMessageBoxQueue` (pure, tested in `CasaEngine.Tests/Editor/EditorMessageBoxQueueTests.cs`). A
question asked from an answer's callback comes after the questions already waiting.

## The "save before losing changes?" questions

Every open document that can be modified asks before its changes are lost. Decisions: [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md).

A native box answered on the next line; an MGUI box answers later. Each flow therefore refuses or stops at once, asks,
and redoes the action by code once the answer lets it go. The decision itself is `ModifiedScreenCloseDecision.ApplyAnswer`:
Save saves then proceeds (or stops if the save failed), Don't Save proceeds without saving, Cancel stops.

Documents that ask (eleven kinds): Screen, Cutscene, Material, Sprite, Particle, Animation2D, Entity, Audio Mixer, Sound,
Texture and Static Model. A document is "modified" when its tab shows ` *`; the question, the list and the save all read
that same condition. The kind names above are the `<Kind>` labels of the texts below. The read-only asset preview, the
tile map and the animation clip are not modifiable and never ask.

| Flow | Title and message | Where | Once the answer lets it go |
|---|---|---|---|
| Closing a modified document (tab, Close Others, Close All, floating tab, auto-hide drawer, whole floating window) | `Close <Kind>`, "Save changes to '<title>' before closing?" | `ModifiedScreenCloseCoordinator` (`CasaEngine.Editor/History`) | `MGDockHost.ClosePanel(panel)`; for a whole floating window, `TryCloseWindow()` on it again, which asks about its next modified document |
| Quitting with modified documents or a modified world (File > Exit, window close button) | `Quit`, "Save changes to the modified documents before quitting?" followed by the list `- <Kind>: <title>` (the world is `World: <name>`) | `ModifiedScreensExitCoordinator` (`CasaEngine.Editor/History`) | `Game.Exit()` again; that one exit is let through |
| Opening or creating another project while documents or the world are modified | `Open Project`, "Save changes to the modified documents before opening another project?" followed by the same list | `ModifiedDocumentsGate` (`CasaEngine.Editor/History`), asked once the project is chosen in the launcher, before loading | The queued open or create action runs; Cancel keeps the current project and does not reopen the launcher |
| Opening a world while the current one is modified | `Open World`, "The current world has unsaved changes." then a blank line and "Save the project before opening '<world name>'?" (`GameEditor.AskSaveBeforeOpeningWorld`) | `GameEditor` | `OpenWorldAsset(fullPath, unsavedChangesHandled: true)`, which redoes every other check |

"Close All" and "Close Others" ask each modified document in turn; Cancel keeps that document only. A whole floating
window stops at its first modified document and retries after each document it closed; Cancel or a failed save stops
the chain.

On quit and on project switch, Save writes each modified document one by one, then the world through the project
save. The action goes on only if nothing of the list is still modified; otherwise it is cancelled, the reason is in
the log, and a `Save failed` box says that the editor stays open (or that the other project was not opened), lists the
documents still modified as `- <Kind>: <title>` and says what to do: restore a deleted asset or close its tab without
saving, release a locked or read-only file (`ModifiedDocuments.TrySaveAllOrReport`). Under automation no box is shown. If a play session is running when Save is answered on quit, it is stopped first (the project save is refused
during a session). Closing a tab during a session saves that document directly.

When another project is loaded, every open document of the previous project is closed by code first (saved or
abandoned according to the answer), so none stays open with the paths of the old project.

Under editor automation, nothing is asked on any of the three paths: the exit logs `[Automation] Exiting with N modified
document(s) abandoned`. "Under automation" is `EditorAutomationOptions.HasAutomation`: an editor started with only `--project`, `--open-asset` or `--remote` still asks.

## The box about a component that would not be saved

In the Inspector of a world entity or of an `.entity` asset, adding a scene component under a Sub Mesh built by a model shows `Component not added`: the text names the Static Model, `Add to Static Model` adds the component there as one history entry, `Cancel` (Escape) adds nothing. The rule is `EditorSavedComponents` (`CasaEngine.EditorServices/EditorSavedComponents.cs`), the one the save uses.

## The question about a screen changed on disk

A screen is the one document whose save asks a second question. When another program changed the XAML or the
`.uiscreen` file of a modified screen since it was loaded, the editor asks, before saving it, with the title
`Screen changed on disk`: "'<path>' changed on disk since it was loaded. Save the screen anyway?" (Yes / No), naming the
changed file or both. It is asked on Ctrl+S, File > Save and each "Save" answer of the questions above, one screen at a
time. No is the default and the Escape answer: nothing is written and the close, quit or switch in progress is cancelled.
The rules are in [ui-screens-editor.md](ui-screens-editor.md); the sequence is `ScreenOverwriteQuestions`
(`CasaEngine.Editor/History`). Under automation and for `project.save`, nothing is asked and the screen is not written.
Not tried in the running editor.

## Limits

- The file and folder pickers stay native Windows dialogs (Content Browser import, Export PNG, the project launcher's
  Browse and project folder), as do "Open in Explorer" and the WinForms clipboard. `UseWindowsForms` therefore stays in
  `CasaEngine.Editor.csproj`.
- No icons in the boxes.
- The question lists and texts are fixed when the question is queued: a quit question queued behind another question
  lists the documents modified at the time the user asked to quit.
- Text typed in a field and not yet validated counts as a change for two kinds only. The cutscene: its pending text is written before the document is asked (`GameEditor.CreateCutsceneSavableDocument`), when that cutscene is the one shown in the details panel. The audio mixer: `AudioMixerPanel.IsDirty` includes a numeric field with changes not written yet. For every other kind, the condition reads the history state and the panel flag only (`GameEditor.Is<Kind>DocumentModified`).
- After `Reset Layout`, open documents lose their tab but stay open: they are saved by "Save project" and listed when quitting (the dock reset replaces only the docked tree, `GameEditor.ResetDockLayoutToDefault`; the comment of `CloseAllDocumentsOfCurrentProject` states the same). Opening the asset again from the Content Browser docks the tab again. After `Load Layout`, seven kinds of documents get a tab that reads "Panel unavailable" instead of their content (D7 of [the review](../audits/retrodoc-review-editor-shell.md)).
- Opening an asset whose document is already open and modified keeps the unsaved changes for a screen, a sound, a material, a particle, an Animation2D document, a texture, a static model, an audio mixer, a cutscene, an entity asset and a sprite (`GameEditor.ShouldLoadSpriteOnOpen`): the open route reloads the file when it creates the panel (`GameEditor` open routes, `if (createdPanel)`), and for a screen and a sprite also when the open document is not modified. Only the screen and the sound write a message, the log line "Unsaved changes kept for <path>"; the other kinds do nothing visible. The TileMap route calls `LoadAsset` on every opening, without testing the panel state. Nothing is lost, because the tile map document cannot be modified, but reopening it reads the file again and resets the view: zoom, position, layer visibility and selected layer (`TileMapEditorPanel.LoadAsset`; D23 of [the tile maps review](../audits/retrodoc-review-tilemaps.md)).
- The status-text line "Unsaved changes kept for <path>" of the material, particle and Animation2D panels is a different case: it comes from `ReloadFromDisk` of those panels when a modified document refuses the reload (`GameEditor.OnEditorAssetSaved` calls it on the material and particle panels after an asset save), not from opening the asset again.
- A second quit request while the quit question is open cancels the exit again without asking twice (`ModifiedScreensExitCoordinator.OnExiting`). A second project open requested while its question is open is ignored, without a message (`ModifiedDocumentsGate.Request`).
- The questions rely on the modified state of the history. A closed Animation2D document keeps its history, so a reopened one can show as modified without a change (D3).
- Closing a project's documents on a project switch happens before loading: if the load then fails, the documents of
  the previous project are already closed.
- To be checked by hand in the running editor (automated tests cover the logic, not the clicks): each close gesture,
  File > Exit and the window close button with each answer - only a real run shows that `Exit()` requested again after
  a cancelled exit closes the editor under MonoGame DesktopGL.
