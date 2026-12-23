# Buttons mapping editor

> **Status:** Implemented
> **Verified against:** `ee100bf09` and the changes that follow it
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.buttonsMapping` asset: its input sequences and its four directions are edited, with undo, redo and save; its actions are shown only.
> **Code:** `CasaEngine.Editor/Controls/ButtonsMappingDocumentPanel.cs`, `CasaEngine.Editor/GameEditor.ButtonsMappingDocument.cs`, `CasaEngine.EditorServices/Input/ButtonsMappingDocument.cs`

## Objective

Write the [input sequences](../engine/input-sequences.md) of a game (double taps, a direction then a button, rotations) without editing the file by hand.

## Prerequisites

- A project is open, and it has a `.buttonsMapping` file with the actions of the game. The editor neither creates this file nor edits its actions.
- The sequences are recognized only in the mapping that the project file names in `PlayerInputMapping` ([player-input.md](../engine/player-input.md#actions-of-each-player)).

## Access

Double-click a `.buttonsMapping` in the Content Browser, or start the editor with `--open-asset <path>`. There is one tab per file. Opening a file that is already open brings its tab to the front and keeps its unsaved changes, unless the file on disk can no longer be read.

A file that cannot be read, or that breaks a rule of the sequences, does not open: the reason is a warning in the Logs panel. Correct it in a text editor.

## Interface

The whole document is in its tab, titled with the name of the file; ` *` follows the title while it is modified. From top to bottom: the path, the buttons "Save", "Reload" and "Add sequence", the result of the last save or reload, the problems in orange, then a search box and three categories. The Hierarchy and the Inspector have nothing for this document.

## Panels

| Category | Shows |
|---|---|
| Input sequences | One group per sequence, titled with its name and its steps, for example `FireballRight: Down, Right, Attack` |
| Directions (for rotations) | The four actions that a rotation turns |
| Actions (read-only) | Each action with its keys, buttons and axes |

## Actions

- **Add sequence**: adds, at the end, a double press of the first action, with a free name (`Sequence1`).
- In a sequence: **Add step** (a press), **Move up**, **Move down**, **Remove sequence**.
- In a step: **Move up**, **Move down**, **Remove step**. The first step has no "Within (s)": a step that becomes the first loses it, and one that stops being the first gets 0.25 s.
- **Save** writes the file. **Reload** reads it again and drops the unsaved changes without asking.

The order of the sequences changes nothing in the game: the game decides which one wins ([taking a press](../engine/input-sequences.md#taking-a-press)).

## Editable properties

| Label | Values | For |
|---|---|---|
| Name | The name the game reads | A sequence |
| Kind | `Press`, `RepeatedPress`, `Rotation`; another kind starts with usual values | A step |
| Action | An action of the file | A press, repeated presses |
| Presses | 2 to 20 | Repeated presses |
| Sense | `Clockwise`, `CounterClockwise` | A rotation |
| Angle (degrees) | 90 to 720, by 45 | A rotation |
| Duration (s) | 0.01 to 10 | Repeated presses, a rotation: the longest time in all |
| Within (s) | 0.01 to 10 | Every step but the first: the longest time since the step before |
| Has directions | On or off | The file |
| Up, Down, Left, Right | An action of the file, a different one for each | The directions |

## Workflow

1. Double-click the mapping of the game and click "Add sequence".
2. Name it, choose the kind and the action of its first step, then add the other steps.
3. Click "Save". If orange text says what the game would refuse, correct it first.
4. Start Play: each session reads the saved file again.

## Shortcuts

- **Ctrl+S** runs File > Save, which saves every modified document. It does nothing while a text field has the keyboard, and during a Play session. No other shortcut belongs to this document.

## Saving

- "Save" and File > Save write the `.buttonsMapping`, with its actions unchanged. File > Save skips a document that is not modified, and writes nothing during a Play session (a warning is logged); the "Save" button of the document still writes.
- **A document with a problem is not saved.** The game would refuse the file, so the save stops and says why.
- A modified document asks before it is closed ([editor-message-boxes.md](editor-message-boxes.md)).
- A Play session that is running keeps the mapping it started with.

## Undo and redo

Each change is one entry of the history of the document ([editor-history.md](editor-history.md)), the added, moved and removed sequences and steps included. A change that gives the same value adds none. "Reload" empties the history, "Save" does not. During a Play session the history is suspended: a change is made, but it cannot be undone.

## Limitations

- The actions and their buttons are read-only. Change them in the file.
- No sequence can be tried in the document: use Play.
- After a sequence or a step is moved, the open and closed groups keep their places in the list: they do not follow it.
- `--document-undo-smoke` on this document saves the file with one more sequence and does not restore it: use a copy of the project.
- Replayed in the editor: opening, and one added sequence undone, redone, saved, reloaded and closed. The drop-downs, the typed fields and the buttons were not tried by hand.

## Screenshots

- [buttons-mapping-document.png](../images/editor/buttons-mapping-document.png): the sequences of the demo, `FireballRight` unfolded. The categories "Directions (for rotations)" and "Actions (read-only)" are below the visible part.

![The buttons mapping document, with one sequence unfolded](../images/editor/buttons-mapping-document.png)

## Links

- Engine guides: [input-sequences.md](../engine/input-sequences.md), [player-input.md](../engine/player-input.md).
- Editor: [content-browser.md](content-browser.md), [editor-inspector.md](editor-inspector.md), [editor-history.md](editor-history.md).
- Decision: [ADR-0400](../decisions/0400-input-sequences-are-declared-in-the-mapping-of-the-players.md).
