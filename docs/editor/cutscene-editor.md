# Cutscene editor

> **Status:** Implemented
> **Verified against:** `eddd3b224`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The editor for `.cutscene` assets: an action tree in the Hierarchy panel, typed fields in the Inspector panel, structure editing (drag and drop, context menu, clipboard), roles, a Cutscene Timeline that places actions in time, and a transport-driven preview in an isolated copy of a world.
> **Code:** `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CutsceneOutlinerPanel*.cs`, `CutsceneDetailsPanel.cs`, `CutsceneTimelinePanel.cs`, `Controls/Cutscenes/`, `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`, `CasaEngine.Editor/Controls/ComponentEditors/CutsceneBindingComponentEditor.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenCutsceneAsset`, `TrySaveCutsceneDocument`), `CutsceneSaveGuard`, `CutsceneDirector`

This guide is the editor page of the cutscene system. It describes the tool as it is in the editor. The playback model, the action types and their fields are in [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md), and the file format and the validation rules are in the [cutscene-actions spec](../../openspec/specs/cutscene-actions/spec.md). Planned work is in [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md). A step-by-step walk-through is in [the Cutscene tutorial](../tutorials/cutscene.md).

## Objective

Build and adjust a cutscene without editing its JSON: add, move and delete actions in a tree, set their fields, place them in time on a timeline, give a role to an entity, and see the result play in an isolated copy of a world of the project. The action tree (`CutsceneAsset.RootAction`) is the only model: the timeline, the Hierarchy and the Inspector are views of it.

## Prerequisites

- A project is open and it holds a `.cutscene` asset in its asset catalog. A cutscene is created outside the editor: the context menu of a content browser folder registers only `Create Particle Effect`, `Create Sound`, `Create Audio Mixer` and three particle presets (`GameEditor.cs`).
- For the preview, at least one world in the project. A project without a world shows `No preview world is loaded: choose a world above to see the cutscene play.` instead of the preview.
- A project with a play session running (`F5`) refuses every edit and every save: see "Undo and redo" and "Saving".

## Access

- Open a `.cutscene` file from the Content Browser. The route for the extension is `GameEditor.TryOpenCutsceneAsset`.
- Start-up option of the editor: `--open-asset Cutscenes/<name>.cutscene` (see "Workflow, command-line switches"). The remote command `asset.open` does not open a cutscene: it answers that only material, particle, uiscreen, sound and entity assets open there.
- A document tab appears, titled with the asset name from the asset catalog; when the catalog does not know the file, with the `name` stored in the file; when that is empty, with the file name without extension (`GameEditor.TryOpenCutsceneAsset`, `CutsceneAssetInspectorPanel.LoadAsset`). The three panels listed in "Panels" fill with the cutscene. A file that cannot be read (a malformed value in an action, see "Limitations") opens nothing: the exception is written to the log.
- Opening a cutscene that is already open brings its tab to the front and keeps the document as it is, with its unsaved changes and its history.
- Each cutscene document has its own history. Loading a document clears its history.

## Interface

![The cutscene document, the Hierarchy tree, the Inspector and the Cutscene Timeline](../images/editor/cutscenes-editor-panels.png)

The editor window of the capture above has the project `SpriteCutsceneSample` open on `Cutscenes/stagger.cutscene`, with the action `MoveSprite` of `At 0.4 s` selected:

- **Left, `Hierarchy`:** a drop-down list of action types (`Flow / Sequence`), the buttons `Add`, `Duplicate` and `Delete`, the action tree and a status line (`15 actions`).
- **Centre, the document tab `SpriteStagger`:** the transport row (`Preview world`, `Play`, `Stop`, `Restart`, `-1 frame`, `+1 frame`, `Sound: off`), a line with the play state, time and frames, the list `Speed x1`, `View: 2D` and `World camera: off`, a status line (`Validation OK. Not modified.`), the preview status line and the preview of the world.
- **Right, `Inspector`:** the type and the path of the selected action (`root_action.actions[4].actions[1].actions[0]`), a `Search` box, a `Properties` category and a `Messages` category.
- **Bottom, `Cutscene Timeline`:** a tab next to `Content Browser` and `Logs`, rows named `Flow`, `orb-left`, `orb-right`, `ring-left` and `ring-right` (the first is the flow row, the others are one per entity), with the ruler on top. Other rows (`Screen`, `Audio`, ...) appear when an action uses them: see "Cutscene Timeline".

In the same capture three labels read `[b]X[/b]`, `[b]Y[/b]` and `[b]Speed[/b]`: see "Limitations" (the label of a property that holds a value is written with its bold markup visible).

## Panels

| Panel | Title in the editor | Shows |
|---|---|---|
| Hierarchy | `Hierarchy` (contextual: the content of the cutscene when a cutscene document is active) | The action tree, the type list, `Add`, `Duplicate`, `Delete`, and the status line of the tree |
| Document | The asset name, with ` *` when modified | The transport bar, the status line of the document, the preview |
| Inspector | `Inspector` (contextual) | The selected action; with no selection, the cutscene itself: its asset name, its file path (`No source path.` when none), `Roles`, `Validation`, `Editor play mode` |
| Cutscene Timeline | `Cutscene Timeline` (a tool panel, shown while a cutscene document is active) | The action tree projected on rows and time, with the playhead |

The Cutscene Timeline panel comes to the front of the bottom group when a cutscene is opened (observed on opening with `--open-asset`, without other options). It can be docked, resized and maximised like any panel.

The Hierarchy and Inspector panels are shared with the other documents of the editor: they show the cutscene content only while a cutscene document is the active one.

### Hierarchy

One row per action: its type, then a short summary (`MoveSprite  orb-left → (-60, 35) @ 120` (the capture cuts the end of long rows), `Wait  1 s`, `At  0.4 s`, `Sequence  6 actions`, `Repeat  forever` for a count of 0). A missing value shows `?`, an empty name `(none)`. Long summaries are cut at the right edge: a horizontal scroll bar reads them. The status line under the tree shows `1 action` or `N actions` (`No cutscene loaded.` without a document); a refusal message replaces it until the tree is next rebuilt.

The tree is rebuilt only when the document changes. The selection and the expanded nodes are kept by action. On first opening, the root and every container that holds a child are expanded. Selecting an action from the tree, the timeline or a command expands its collapsed ancestors and scrolls its row into view. A selection that is no longer in the tree after an undo, a redo or a reload is cleared, and the Inspector then shows the cutscene view.

### Inspector

For an action: the type, the path of the action (`root_action.actions[2]`, or `(not in the cutscene)`), the `Properties` category (one row per field, see "Editable properties") and a `Messages` category with, for that action only, the validator messages (`Error: ...`, `Warning: ...`), its format errors (`Format error: <key> - ...`), its load losses (`Load loss: <key> - ...`), or `No validation message for this action.`. A `Sequence` or a `Parallel` shows `This action has no property of its own.`; an action of an unknown type shows `Unknown action type: it cannot be edited and a save is refused.`.

Without a selection the Inspector shows the cutscene view (see the capture in "Screenshots"): the `Roles` category (see "Roles"), a `Validation` category (one line per validator message as `<Severity>: <path> - <message>`, one per load loss as `Load loss: <path> (<key>) - ...`, or `No validation warnings or errors.`) and an `Editor play mode` category (`Runtime state`, `Coroutines` and, while an action runs of the world being edited, its type, entity, state and stop reason).

The Inspector uses the MGUI inspector control, common to the other documents: collapsible categories, a `Search` box, a reset button on a row that holds a value, an error message under a row ([editor-inspector.md](editor-inspector.md)).

### Document: transport bar and preview

The document shows, from top to bottom: the transport row (`Preview world` list, `Play` or `Pause`, `Stop`, `Restart`, `-1 frame`, `+1 frame`, `Sound: off` or `Sound: on`), a row of input buttons that stays collapsed until an input is armed, the state word with the play time and the number of frames, the `Speed` list, the `View: 2D` or `View: 3D` button and the `World camera` button, the status line of the document, the status line of the preview, and the world preview on the whole remaining area. When no preview world can be loaded, a message replaces the preview.

## Actions

### Edit the action tree

- **Hierarchy bar.** The drop-down list holds the creatable action types, each prefixed by its category (`Sprites / MoveSprite`). The categories are `Flow`, `Timing`, `Movement`, `Animation`, `Sprites`, `Camera`, `Audio`, `Screen` and `World and input`. `Add` is enabled when a cutscene is shown; `Duplicate` and `Delete` only when an action other than the root is selected.
- **Add.** If the selected action is a `Sequence`, `Parallel`, `Repeat` or `At`, the new action becomes its last child. Otherwise it is inserted right after the selection, in the same parent. With no selection it is appended to the root when the root is a container. The new action is selected. A refusal reads `The root action is a <type>, which cannot hold actions.` when there is no target.
- **Defaults.** A created action has the default values of its class, except `Repeat.count` = 1 and `WaitFrames.frames` = 1. It can be invalid until its required fields are filled: the Inspector lists the validator messages.
- **Duplicate.** Inserts a deep copy right after the source and selects it. The copy goes through the serializer: it is refused, with a message, for a subtree that holds a format error, a load loss or an unknown action type, because the copy would lose those marks. The root cannot be duplicated (`The root action cannot be duplicated.`).
- **Delete.** Removes the action and its children (`The root action cannot be removed.`). A load loss that belongs to the removed subtree is removed with it and comes back at its place on undo. `No action is selected.` is the refusal with no selection.
- **Set a field.** See "Editable properties". Each commit that changes the value is one history entry.
- A change of the document clears the measured durations and replays the preview: a running play restarts from the beginning, a paused play or a seek in progress goes to the same time again and stays paused, and nothing is replayed when no play runs.

### Structure editing

The structure is edited one action at a time in the tree: there is no multiple selection in the tree. To group several actions, wrap one in a container, then drag the others into it. Every operation is one history entry. An operation that is refused shows its reason on the status line under the tree and changes nothing.

![The context menu of an At action in the Hierarchy tree](../images/editor/cutscenes-editor-menu.png)

**Context menu.** A right click on a row of the tree selects it and opens the menu; a right click on an item of the Cutscene Timeline selects its action and opens the same menu. The menu is built when it opens, and an entry whose operation would be refused is not shown (the capture above has no `Paste`, because the clipboard is empty).

| Entry | Effect |
|---|---|
| `Add` | Sub-menu per category, then per type; inserts with the rule of the `Add` button |
| `Wrap in` | `Sequence`, `Parallel`, `Repeat` or `At`: the action is replaced by a new container that holds it. The root can be wrapped: the container becomes the root. A new `Repeat` runs once; a new `At` waits 0 s |
| `Ungroup` | Replaces a container that is not the root by its children, in order, at its place; an empty container is simply removed. The count of a `Repeat` and the delay of an `At` are lost, and come back on undo |
| `Move up`, `Move down` | Swap the action with its neighbour in the same container; an action never leaves its container this way |
| `Cut`, `Copy`, `Paste` | The editor clipboard, see below |
| `Duplicate`, `Delete` | As the buttons |

The `Edit` menu of the editor window has the entries `Duplicate`, `Cut`, `Copy` and `Paste` (after `Undo` and `Redo`). With a cutscene document active they act on that document's selected action, as the context menu entries and Ctrl+D, Ctrl+X, Ctrl+C and Ctrl+V do (`GameEditor.BuildEditMenu`, `ExecuteDuplicate`, `ExecuteCopy`); with another document active they act on that document (UI screen nodes).

A right click on a track header opens nothing. A right click on the empty part of a track of the timeline opens `Add here` when a `Parallel` can receive the action. A right click on the empty part of the tree clears the selection, and the menu then offers only `Add` and `Paste`, which insert at the end of the root.

After an operation the selection follows: the moved action stays selected; a wrap selects the new container; an ungroup selects the first freed child; a paste selects the copy; a cut selects nothing.

**Drag and drop in the tree.** Press the left button on a row and drag it. The root and the expander arrow of a row cannot be dragged. The pointer position gives the destination, shown by a marker:

![A drag over the Parallel row: the marker of a drop inside it](../images/editor/cutscenes-editor-drag.png)

| Row under the pointer | Zone of its band | Destination | Marker |
|---|---|---|---|
| Leaf | Top half or bottom half | Before or after the row, in its container | A line at the indentation of the row |
| Container (`Sequence`, `Parallel`, `Repeat`, `At`) | Top quarter | Before the row | A line |
| Container | Middle half | Inside it, as its last child (also when collapsed or empty) | A filled frame around the row (the capture shows it over `Parallel`) |
| Container | Bottom quarter | After the row; for an expanded container that has children, as its first child | A line at the indentation of the destination |
| Root | Middle half | Inside it, as its last child | A frame |
| Root | Top and bottom quarters | Refused: the root has no side | None |
| Under the last row, inside the visible area | | The end of the root | A line |
| Above the first row, or outside the visible area of the tree | | None | None |

A refused destination shows no marker, and releasing there does nothing. The refusals are: the root as the dragged action, a container dropped into itself or into its own descendants, a destination that is not a container, and a move that would change nothing. The action keeps its identity (it is moved, not copied) and is selected afterwards. Escape cancels the drag. A rebuild of the tree (an undo in the middle of a drag, for example) also cancels it.

**Clipboard.** The clipboard is an object of the editor, shared by every cutscene document: copy in one document, paste in another. It holds one deep copy of one action with its subtree. It is not the system clipboard. Every paste inserts a new copy at the place the `Add` rule gives for the selection. Cut is a copy followed by a delete, in one history entry; the root can be copied but not cut. Copy, cut and duplicate are refused for a subtree that holds an unknown type, a format error or a load loss. An action that names an entity absent from the preview world is pasted as it is, and the validator reports it.

### Roles

A role lets one cutscene be played by different entities (see the roles section of [the engine guide](../engine/cutscene_commandes_sequentielles_async_coroutine.md)). The role list belongs to the asset and is edited in the `Roles` category of the Inspector cutscene view (no action selected): one row per declared role, then a row to declare a new one.

- **Add.** Type a name in the last row and press Enter or the `Add` button. The name is trimmed and must be made of ASCII letters, digits, `-` and `_`, at most 64 characters (the limit of the text box), and differ from the other roles. Refusals: `A role name must not be empty.`, `Role name 'a b' is not an identifier: use ASCII letters, digits, '-' and '_'.`, `Role 'x' is already declared.`.
- **Rename.** Edit the name of a row and press Enter or leave the field. The `$name` references of every action that targets the role, in `entity` and `toward`, are rewritten in the same history entry (`Rename role attacker to striker`).
- **Remove.** The `x` button of a row. It is refused while an action targets the role: `Role 'target' is used by 2 action(s), the first at root_action.actions[1]: target another entity first.`
- **Target a role.** The `entity` field of an action offers `$role` for each declared role, then the entities of the preview world. Without a preview world it is a text box where `$attacker` is typed. A `$name` that is not a declared role is a validation error of the action. The timeline has one row per declared role, named after it; an undeclared `$name` gets a row `$name (undeclared)`.
- **Bind a role to an entity.** The binding is not part of the cutscene file. It is the `Cutscene Binding` component of an entity of a demonstration world: the entity Inspector shows a `Cutscene Binding` category with a `Cutscene` choice, then a `Roles` category (one drop-down list of the entity names of the world per role of the chosen cutscene, `(none)` first) and a `Play parameters` category (one number per parameter that the actions read). The roles are read from the saved `.cutscene` file. The preview plays with the first binding of the cutscene found in the preview world (see "Preview").
- **Load fidelity.** A `roles` value that a save would not write back as it is (not a list, an item that is not a text, null) is a load loss named `roles`, which blocks the save until the role list is edited.

### Cutscene Timeline

The panel is a projection of the action tree: it has no data of its own. It is rebuilt when the document changes, never per frame; per frame only the playhead moves. Time on the ruler is in seconds. The corner of the row headers reads `Rows`.

**Rows**, created only when something uses them, in this order: `Loops` (the ranges of `Repeat`), `Flow` (`Wait`, `WaitFrames`, `Event` as a marker), one row per declared role (even when no action targets it; named `role`, or `role → Entity` when the preview world binds it), one row per entity in order of first appearance (`(no entity)` when the name is empty), `Screen`, `Audio`, `World and input`, `Other` (unknown types, as markers). `Sequence`, `Parallel` and `At` have no item of their own. Two bars of a row that overlap are spread over sub-rows.

**Shapes.** A solid bar is a known duration in seconds. A dashed outline with a lighter fill is an estimate: a duration that only a play can measure (shown as 1 s), or one given in frames and converted at 60 frames per second. A bar open on the right is an `ExitOnInput` (it lasts until the end of the cutscene). A range is the span of a `Repeat`. A diamond is an instant (an action with no duration, or a declared duration of 0). After a play, the measured durations replace the estimates; any change of the document clears them.

**Time layout.** A `Parallel` starts all its children together and lasts as long as its longest branch. An `At` holds its sequence for `seconds`, then its children follow one after the other. A `Repeat` is drawn as one lap under a range `Repeat ×N` or `Repeat forever`; for a count above 1 a second range `×(N-1) more` covers the other laps. The durations that move a sequence on are those of `Wait`, `WaitFrames`, `FadeScreen`, `FadeScreenFrames`, `FadeMusic`, the four entity gestures (`FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`), a `PlayClip` with `wait: "end"`, and `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite`, `PlayCameraTrack` (measured, else 1 s). Every other action takes no time in the sequence. The duration of a `MoveSprite` before any play is computed from the distance and the `speed` ([ADR-0311](../decisions/0311-the-cutscene-timeline-computes-the-duration-of-a-sprite-move-from-its-distance.md)). The times of the items are updated apart from the structure of the projection ([ADR-0310](../decisions/0310-the-cutscene-timeline-updates-its-times-apart-from-its-structure.md)). The rows per role and the multiple selection are in [ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md).

**Playhead.** It always shows the play time of the preview session. At rest, before any play and after `Stop`, it is at 0; when a play ends by itself it stays at the end time. When the cutscene ends with an endless `Repeat`, it loops back on the drawn lap. A click in the ruler or in the empty space of the track area moves the preview to that time and leaves it paused; holding the button in the ruler scrubs.

**Selection.** A click on an item selects its action in the tree and in the Inspector. Ctrl+click adds an item to the selection or removes it; the last one clicked is the action of the tree and of the Inspector. A click without Ctrl, or a selection made in the tree, comes back to one action.

**Placing actions in time.** Free placement is carried by the `At` action: `{ "type": "At", "seconds": 1.5, "actions": [...] }` waits `seconds`, then plays its children one after the other (the file format is in the [cutscene-actions spec](../../openspec/specs/cutscene-actions/spec.md)). The timeline reads and changes the tree; it adds no other model.

- **What can be dragged.** Only the main item of an action. The rule starts from the action of the item and goes up; the first parent met decides: an `At` whose first child it is (the drag changes the `seconds` of that `At`); a `Parallel` (the drag wraps the node in a new `At`, one history entry); a `Sequence` or a `Repeat` whose first child it is (the rule starts again with that parent); otherwise nothing can be dragged. A draggable item has a lighter left edge and a tooltip that says what the drag does.
- **How a drop is converted.** The new `seconds` is the current one (0 for a wrap) plus the drop instant minus the current start of the item, aligned on 1/60 s and not below 0.
- **Change of row.** A draggable item dropped on another role row or entity row takes the `entity` of that row (`$role` or the entity name) and the instant of the drop, as one history entry (`Retarget PlayClip to $target`). A drop on another kind of row (`Flow`, `Screen`, `Audio`, `World and input`, `Loops`, `Other`) is refused (`Only a role row or an entity row can receive an action, not 'Flow'.`), as is an action without an `entity` field. An action that no drag places in time but that has an `entity` field is dragged vertically only: its time is locked.
- **Several actions.** Dragging one of several selected items moves them all by the same offset, as one history entry (`Move 2 actions by 0.5 s`). The change is tried on the tree first and kept only if each action starts at its old start plus the offset; otherwise nothing changes and the refusal names the action. A group does not change row. Delete or Backspace removes all of them as one entry.
- **Resize.** The right edge of a bar with a declared duration can be dragged: `Wait` (`seconds`), `FadeScreen` and `FadeMusic` (`duration_seconds`), `TintSprite` (`duration`), `PlayMusic` (`fade_in_seconds`), `StopMusic` (`fade_out_seconds`), `FaceEntity`, `MoveRelative`, `MoveBy` and `RestoreTransform` (`seconds`), `WaitFrames` and `FadeScreenFrames` (`frames`), and a `PlayClip` that does not loop (it writes `speed`). The duration is aligned on 1/60 s, at least one frame. One gesture is one entry, `Resize <type> to <s> s`. A bar narrower than 10 px, a bar of a measured duration, the open bar of `ExitOnInput`, a `Repeat` range and a marker cannot be resized: set the duration in the Inspector.
- **Snapping.** While an item is dragged or resized, the moving edge snaps to the start or end of another item, or to the playhead when it is at rest, within 8 px. No guide line is drawn and no key turns it off.
- **Add here.** A right click on the empty space of a track row, with a `Parallel` selected (or an action inside one), offers `Add here`, then a category, then a type. The action is created inside a new `At` placed at the end of that `Parallel`, at the instant of the cursor. On a role row or an entity row the new action targets that row when its type has an `entity` field.

### Preview

The preview loads a copy of a world of the project in the document: the world open in the editor is never touched. `Play` runs the real cutscene director on a copy of the asset as it currently is, unsaved edits included; nothing is written to disk.

![The preview paused at 1.50 s: the playhead in the timeline, the sprites in place](../images/editor/cutscenes-editor-preview.png)

- **Preview world.** The first world offered is chosen in this order: the world remembered for this cutscene, the demo worlds that bind it, the world whose startup cutscene it is, the first world loaded by the project, then the first world by file name. The choice made in the list is remembered per cutscene in `<project>/.casaeditor/cutscene-preview.editor.json`, an editor setting that is never part of the `.cutscene` file.
- **Roles and parameters.** With a `Cutscene Binding` of the cutscene in the preview world, the copy is played with the roles and the play parameters of the first such binding; the status line adds `Bindings: '<entity>'.`. A role the binding lacks, or an entity name the world lacks, leaves the play `Invalid`, with a message that names it. Without any binding, the cutscene is played without roles and parameters: a cutscene that declares a role or reads a parameter is `Invalid`, and the line holds the message `The preview does not bind roles to entities.` or `The preview does not supply play parameters.`. Nothing is raised as an error.
- **View.** `View: 2D` shows the front 2D camera of the editor; `View: 3D` the orbit camera. The choice is remembered per cutscene in the same settings file; without one, the preview opens in 3D when its world binds the cutscene, in 2D otherwise.
- **World camera.** `World camera: off` becomes `World camera: <entity>` (or `World camera: none` when the world has no camera) and shows the preview through the first camera of the world, as the game does. The camera is only looked through: the editor neither moves nor resizes it.
- **Status line.** While a play runs it starts with `Preview: Playing.`, `Preview: Paused.` or `Preview: Seeking.`; when no play runs it starts with the state of the last play (`Completed`, `Failed`, `Stopped`, `Invalid`...). It ends with `Gameplay scripts are not updated in the preview.`.

#### A live preview world

The preview world runs under its own execution policy (`GameplayExecutionPolicies.EditorLivePreview`, see [world-execution-policy.md](../engine/world-execution-policy.md)): sprite animations play, particle systems simulate and physics runs; a pause freezes all three and going back in time rebuilds the world. Gameplay scripts are not updated, `BeginPlay` does not run, and no collision or animation event calls game code. `Projects/SpriteCutsceneSample` has `LiveWorld.world` with `Cutscenes/live.cutscene` for this.

**Transport.** The state word and the label of the `Play` / `Pause` button follow this table, first true line:

| Condition | Word | Button | What the button does |
|---|---|---|---|
| A play runs and the preview is seeking | `Seeking` | `Pause` | Abandons the seek and stays paused |
| A play runs and the preview is paused | `Paused` | `Play` | Resumes |
| A play runs | `Playing` | `Pause` | Pauses |
| No play runs, and the state is `Completed` or `Failed`, or `Stopped` after a world change | `Ended` | `Play` | Plays again from the start |
| Otherwise | `Stopped` | `Play` | Plays from the start |

- `Stop` rebuilds the preview world from its asset and puts the playhead back at 0. `Restart` plays from the start. `+1 frame` pauses, then advances by one step of 1/60 s (nothing when no play runs); `-1 frame` goes to the current time minus 1/60 s, not below 0.
- `Speed` offers x0.25, x0.5, x1 and x2 (x1 when a document opens, not remembered). It applies to the steps of a running preview, not to a seek or a frame step.
- A click or a drag in the ruler goes to a time by replaying the cutscene from the start in steps of 1/60 s (when the target is after the current time and the document did not change, from the current state). The state is `Seeking` meanwhile and the play stays paused at the target. If the play ends before the target, the state is `Ended`.
- Going to time 0 shows the first instant: after the rebuild the world receives one update of zero duration, so the actions at time 0 have played. Actions at time 0 inside a `Parallel` are not shown, because its branches start at the next update.
- Editing while paused replays up to the same time and stays paused; during a play, a change restarts the play from the beginning. A save is such a change (see "Saving").
- After a play ends, the transport goes back to running: the preview world advances with the editor frames, like the game world after a cutscene.

**Reported effects.** Effects that would leave the preview world are neutralised and reported in the status line: `ChangeWorld`, `OpenScreen`, `PlayVideo` and the chaining of `ExitOnInput` are skipped and listed (type and target); when a `ChangeWorld` is skipped the play ends on the next step. A `MoveTo` that cannot run ends the play as `Failed` with a reason. Screen fades (`FadeScreen`, `FadeScreenFrames`) are drawn over the preview image with the blend of the game, and the status line says so (`Screen fade in progress.` or `Screen overlay rgba(r,g,b,a).`).

**Simulated input.** In the game, an `ExitOnInput` arms a watch for a key press. The preview cannot press a key: while a play runs, the last `ExitOnInput` it went through is the armed input, and a row under the transport shows one `Press "<name>"` button per input. A press ends the play (state `Ended`) and the status line says `Input "<name>": the game would play <cutscene>. The play ends here.`; the next cutscene is not played.

**Sound.** `Sound: off` / `Sound: on` is off whenever a document opens (not remembered). The sound actions always run with their durations (the preview owns a silent audio service), so a seek replays exactly the course of a play. The editor audio service is lent to the cutscene only when the sound is on and the step is a normal play step at speed x1; it is given back clean (voices stopped, music stopped, mixer state restored) at every stopping point (`Pause`, `Stop`, a seek, `+1 frame`, `Restart`, the end of a play, turning the button off, a change of world, leaving the tab, closing). When the tab is no longer the active document, the sound goes back to off.

## Editable properties

The fields of the selected action are the `Properties` category of the Inspector, one row per key of the file, in the order the serializer writes them. A label is the key with spaces and a capital: `blend_mode` reads `Blend mode`, a trailing `_seconds` becomes ` (s)` (`Fade in (s)`), `stopping_distance` reads `Stop distance`. A value is committed with Enter or by leaving the field; a refused value puts the old value back and the reason is shown under the row. Text typed and not yet validated is written to the action it was typed for when the selection changes or the document is replaced. Enter writes the value again even when the text is unchanged if the field holds a format error or a load loss, so that the write clears that problem. The reset button of a row appears only on an optional number, integer, enumeration or colour property that holds a value (or a format error or load loss): it clears the property ("no value"). Its label is then meant to be bold (see "Limitations").

| Kind of property | Row |
|---|---|
| Number, integer, byte | Text field limited by the bounds of the property: `>= 0` for durations, distances, `At.seconds` and the integers `Repeat.count` and `frames`; `[0, 1]` for `PlaySound.volume`, `FadeMusic.target_volume`, `wipe_from` and `wipe_to`; `> 0` for `MoveSprite.speed` and `PlayClip.speed`; none for `x`, `y`, `yaw_offset_degrees`. A refused value reads `<key> must be at least <n>.`, `<key> must be greater than <n>.` or `<key> must be at most <n>.`. An optional number (`MoveSprite.x`, `y`, `speed`, `ShowSprite.x`, `y`, `TintSprite.duration`, `Repeat.count`, `frames`, `wipe_from`, `wipe_to`) shows empty while unset; an empty text clears it. There are no `+` and `-` buttons. `Repeat.count` = 0 repeats without end. |
| Boolean | Check box |
| Enumeration | Drop-down list of the names (`Blend mode`, `Layer`, `Wipe edge`, `Lifetime`, `Wait` of `PlayClip`). An optional enumeration shows its default while unset, and its reset button clears it |
| Colour (`FadeScreenFrames.from`, `to`, `ShowSprite.color`, `TintSprite.color`) | Colour row with a swatch and a hex text (`#000000FF`) |
| `FadeScreen.r`, `g`, `b` | One row labelled `Color`: one validation writes the three bytes in one history entry (`Set the fade color`); the alpha is not edited |
| Vector (`MoveTo.destination`, `NavigateTo.destination`, `MoveBy.offset`) | A vector row |
| Entity name (`entity`, `toward`) | Drop-down list: `(none)`, a `$role` for each role of the cutscene, then the entity names of the preview world; the current value marked `(missing)` when absent. A text box when no preview world is loaded or the list is empty: type the name, or `$role` |
| Sound, sprite, screen, world, cutscene, buttons mapping | Drop-down list of the assets of that type in the catalog (`sound`, `sprite`, `uiscreen`, `world`, `cutscene`, `buttonsmapping`), sorted by label without regard to case, `(none)` first, a stored value that is not in the catalog marked `(missing)` and kept; a text box when the catalog has no asset of that type (a GUID text for `sound_asset_id`) |
| Other strings (`PlaySound.bus_name`, `bone`, `Event.name`, `Event.payload`, `PlayClip.clip`, `start_seconds_add`, `stop_distance_add`) | Text box |
| `ExitOnInput.inputs` | Text box: entries separated by commas, each trimmed and none empty; an empty text is an empty list |

A text that is not a GUID reads `<key> must be a GUID, but is '<text>'.`; an empty entry of a list reads `<key> must not hold an empty entry (entry <n>).`. An unreadable number shows `'<text>' is not a number.` under the row.

The fields of each action type, in the order of the Inspector:

| Action | Fields |
|---|---|
| `Wait`, `At` | `seconds` |
| `WaitFrames` | `frames` |
| `Repeat` | `count` |
| `Sequence`, `Parallel` | none (the children are the tree) |
| `Event` | `name`, `payload` |
| `MoveTo`, `NavigateTo` | `entity`, `destination`, `stopping_distance`, `timeout_seconds` |
| `FaceEntity` | `entity`, `toward`, `seconds`, `yaw_offset_degrees` |
| `MoveRelative` | `entity`, `toward`, `stop_distance`, `stop_distance_add`, `seconds`, `keep_height` |
| `MoveBy` | `entity`, `offset`, `seconds` |
| `RestoreTransform` | `entity`, `position`, `rotation`, `seconds` |
| `PlayClip` | `entity`, `clip`, `loop`, `wait`, `hold`, `speed`, `fade_seconds`, `start_seconds`, `start_seconds_add` |
| `ShowSprite` | `entity`, `sprite`, `x`, `y`, `color`, `blend_mode` |
| `HideSprite`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack` | `entity` |
| `MoveSprite` | `entity`, `x`, `y`, `speed` |
| `TintSprite` | `entity`, `color`, `duration` |
| `PlaySound` | `sound_asset_id`, `volume`, `bus_name`, `entity`, `bone`, `follow`, `lifetime` |
| `PlayMusic` | `sound_asset_id`, `fade_in_seconds`, `crossfade`, `lifetime` |
| `StopMusic` | `fade_out_seconds` |
| `FadeMusic` | `target_volume`, `duration_seconds` |
| `FadeScreen` | `Color` (`r`, `g`, `b`), `duration_seconds`, `blend_mode` |
| `FadeScreenFrames` | `from`, `to`, `frames`, `layer`, `blend_mode`, `wipe_edge`, `wipe_from`, `wipe_to` |
| `OpenScreen`, `PlayVideo` | `target` (a screen) |
| `ChangeWorld` | `target` (a world) |
| `ExitOnInput` | `mapping`, `inputs`, `next_cutscene` |

The value written for a reference is the one the runtime reads: the GUID of the asset for `sound_asset_id`; the name of the asset for `sprite`, `OpenScreen.target`, `PlayVideo.target`, `mapping` and `next_cutscene`; the file name of the world for `ChangeWorld.target`; the name of an entity (compared by ordinal) or `$role` for `entity` and `toward`.

Notes on single actions. `Event` takes no time: the timeline draws it as a marker on the `Flow` row, the preview raises the event, and nothing in the editor listens to it (the game answers it, `CutsceneDirector.EventRaised`). The four entity gestures declare their duration in `seconds`; a declared duration of 0 is a marker (a freshly added `FaceEntity` is one). The bar of a `PlayClip` lasts the duration of its clip divided by `speed` when the preview world is chosen, the entity is a plain name or a bound role, and the clip is found; a clip that is not looped with a `start_seconds` lasts (duration − `start_seconds`) / `speed`; otherwise it is the measured duration, or 1 s estimated. The clip name is the name of the clip asset of the model.

## Workflow

1. Open the cutscene from the Content Browser. Read the tree in the Hierarchy and the rows of the Cutscene Timeline.
2. Select an action in the tree or click its item in the timeline. Edit its fields in the Inspector, or drag it in the timeline.
3. Add actions with `Add`, wrap or move them from the context menu, or drag them in the tree.
4. Declare roles in the Inspector cutscene view and target them in the `entity` fields; bind them in a demonstration world with a `Cutscene Binding` component.
5. Press `Play`, click in the ruler to go to a time, and read the status lines. `Stop` goes back to the start.
6. Save with `File > Save` or Ctrl+S.

The [Cutscene tutorial](../tutorials/cutscene.md) replays steps 1, 2, 3, 5 and 6 on `Projects/SpriteCutsceneSample`.

### Command-line switches for automation

For remote validation the editor plays and edits the document without input. The switches are read by `EditorAutomationOptions` and acted on by `GameEditor`; the diagnostics file (`--diagnostics-out`) gets the state they produced.

- `--project <project.json> --open-asset <Cutscenes/name.cutscene> --keep-open --remote`: open the project and the cutscene, keep the editor open, serve remote control ([editor-remote-control.md](editor-remote-control.md)). `--activate-panel cutscenetimeline` brings the timeline to the front.
- `--cutscene-select-action <path>` selects the action at a path such as `root_action.actions[1].actions[2]`; `--cutscene-add-action <Type>` then adds an action of that type; `--cutscene-reactivate` activates the world viewport then the cutscene tab.
- `--cutscene-preview-play` starts the preview; `--cutscene-preview-seek <s[,s...]>`, `--cutscene-preview-step <n>`, `--cutscene-preview-stop`, `--cutscene-preview-resume` drive the transport one step per frame, after the play; `--cutscene-preview-sound` turns the sound on; `--cutscene-preview-input <name>` presses an armed input.
- `--cutscene-edit-ops "<operation>;<operation>;..."` applies edit operations one per frame, after `--cutscene-select-action` and `--cutscene-add-action` (or after the transport steps with `--cutscene-edit-after-transport`). Nothing is saved.

| Operation | Effect |
|---|---|
| `select:<path>` | Selects the action at the path |
| `add:<Type>` | Adds an action, as `Add` does |
| `move:<container path>:<index>` | Moves the selected action; the index counts among the children before the move |
| `up`, `down` | Moves the selected action up or down |
| `wrap:<Type>`, `ungroup`, `duplicate`, `delete` | As the menu entries |
| `copy`, `cut`, `paste` | Clipboard operations |
| `undo`, `redo` | The global undo and redo |
| `shortcut:<copy\|cut\|paste\|duplicate>` | Calls the method of the global shortcut |
| `menu` | Opens the context menu of the selection |
| `draghover:<target path>:<before\|after\|into>` | Puts the tree in the state of a drag over that zone, without the mouse |
| `place:<seconds>` | Places the selected action at that instant, as a drag released there would |
| `addat:<Type>:<seconds>`, `addat:<Type>@<entity>:<seconds>` | As `Add here` |
| `retarget:<entity>` | Moves the selected action to the row of that `$role` or entity, keeping its time |
| `resize:<seconds>` | Writes the declared duration of the selected action, as a drag of the right edge would |
| `speed:<factor>` | Sets the playback speed (`0.25`, `0.5`, `1` or `2`) |

An unknown, malformed or refused operation is written in the diagnostics and the following operations still run. The real mouse drag, the keys and the audible sound are not reached by these switches.

## Shortcuts

Global shortcuts are read in `GameEditor.Update`. They are not read while the interface captures the keyboard: a text field that is not read-only has the focus, a context menu is open, or a modal overlay is shown. With a cutscene document active, Ctrl+C, Ctrl+X, Ctrl+V and Ctrl+D act on that document and nothing else; the entries `Duplicate`, `Cut`, `Copy` and `Paste` of the `Edit` menu do the same.

| Keys | Action |
|---|---|
| Ctrl+Z | Undo |
| Ctrl+Shift+Z, Ctrl+Y | Redo |
| Ctrl+C, Ctrl+X, Ctrl+V | Copy, cut and paste the selected action (`Edit > Copy`, `Edit > Cut`, `Edit > Paste`) |
| Ctrl+D | Duplicate the selected action (`Edit > Duplicate`) |
| Ctrl+S | Save (the project save of `File > Save`) |
| F5, Shift+F5 | Start and stop the editor play mode (this refuses the cutscene edits) |

While the tree has the keyboard focus: Delete removes the selected action; Escape cancels a drag; the arrow keys, Home, End, Space and Enter belong to the tree.

While the Cutscene Timeline has the keyboard focus (it takes the focus when clicked): Space plays or pauses; Home goes to 0; End goes to the end of the timeline; Right and Left step one frame forward and back, like `+1 frame` and `-1 frame`; Alt+Right and Alt+Left move the selected placed clip by one frame; Delete and Backspace delete the selected actions. One press is one request, with no repeat while the key is held. These keys are not global.

The key presses themselves were not tried on a real keyboard; the global shortcuts and the operations behind the keys were read in the code, and the operations were replayed by `--cutscene-edit-ops`.

## Saving

- `File > Save` (or Ctrl+S) is the save of the project: it writes the active cutscene, every other modified document, then the world and the project. It is refused (with a warning in the log) while an editor play session runs and when no project is loaded.
- Only a modified document is written (an unmodified one answers `Already saved <path>`). A modified document shows ` *` after its title in the tab, and its status line reads `Modified.` (otherwise `Not modified.`) after `Validation OK.` or `N validation issue(s).`, followed by `  |  ` and the last message (the command that ran, such as `Add FadeScreen`, `Undid the last change.`, or `Saved Cutscenes\stagger.cutscene`).
- The file is written by `EditorAssetWriterService.SaveAsset`, rewritten in canonical form: default values are written explicitly, keys follow the order of the serializer, `name` takes the name of the asset catalog, and keys the engine does not know are dropped. The first save of a file may change lines that were not edited. In the replay of the tutorial, the first save of `stagger.cutscene` changed `"name": "Sprite Stagger"` to `"name": "SpriteStagger"`, wrote `35` as `35.0` and added the alpha `255` to colours.
- `CutsceneSaveGuard` refuses a save that would destroy data silently: the document status line then reads `Cannot save <path>: <action path> (<key>): <reason>` (the first case found, in the order of the tree: an unknown type, then a format error, then a load loss) and the same text is logged as a warning. A failed write reads `Failed to save <path>: <exception message>`. The cases are: an action of an unknown type; an action that still carries a format error found by the loader; a load loss (a value of the file that the loader dropped or rewrote without an error: a `target` that is not a string, an invalid `blend_mode` of `FadeScreen`, an entry of `actions` that is not an object, a `root_action` that is not an object, a `roles` value of the wrong shape, an `actions` value that is not an array; in general, a known key of the file that a save would write with another kind or another value, `CutsceneLoadFidelity`); a file that would not load back cleanly (the save is simulated and re-read, and the reason starts with `A save would write a file that loads back with a problem:`, for instance an empty `entity` of a sprite action, or an empty `sprite`, `mapping` or `next_cutscene`).
- **A save counts as a change for the preview.** After a successful write the document raises its change notification, as an edit does (`CutsceneAssetInspectorPanel`, `RaiseDocumentChanged`): the measured durations are cleared, a running play restarts from the beginning, a paused play or a seek in progress goes to the same time again and stays paused, and nothing is replayed when no play runs (see "Transport").
- A cutscene that the validator criticises (an empty container, a new action with empty required fields) can still be saved: the Inspector shows the validator messages.
- Editing the faulty field clears its error; undoing brings the error back. A faulty `actions` entry has no field: fix such a file outside the editor.
- **Closing a modified cutscene asks first.** Every user close of the tab asks `Save changes to '<name>' before closing?` in a message box titled `Close Cutscene`, with `Save`, `Don't Save` and `Cancel`. `Save` saves then closes; if the save is refused, the tab stays open and the reason is shown and logged. Text typed in a field and not yet validated is written before the question. Quitting the editor and opening another project with a modified cutscene ask too ([editor-message-boxes.md](editor-message-boxes.md)).
- The settings of the preview (world, view) go to `<project>/.casaeditor/cutscene-preview.editor.json`; the editor writes them, the runtime never reads them. The role bindings belong to the world and are saved with it, not with the cutscene.

## Undo and redo

- Undo and redo are the global commands of the editor while the cutscene tab is active: `Edit > Undo`, `Edit > Redo` (the menu label adds the description of the entry), Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y. The history context is `EditorHistoryContextKind.Cutscene`, one per document; loading a document clears it.
- Every edit is one entry that marks the document modified: a field (`Set <Type>.<key>`; the three channels of a fade colour are one entry, `Set the fade color`), `Add <Type>`, `Remove <Type>`, `Move <Type>`, `Wrap <Type> in <Container>`, `Ungroup <Type>`, cut, paste, duplicate, a role (`Add role <name>`, `Rename role <old> to <new>`, `Remove role <name>`), a placement, a resize (`Resize <Type> to <s> s`), a row change, a group move.
- The structure commands keep the same instances of the actions: undoing an insert removes the inserted action, undoing a remove puts the same action and its load losses back at their place, undoing a wrap or an ungroup puts back the same container, so an action keeps its identity across undo and redo. Undoing a field puts the old typed value back without parsing a text, and brings back the format error and the load loss that the edit had cleared.
- All edits are refused with `Cutscene edits are disabled during a play session.` while an editor play session runs.
- Saving does not clear the history; only loading a document does.
- The remote command `history.undo` does not reach a cutscene document: it answers `No open material, particle, UI screen or entity asset panel for asset <id>.` for the id of a cutscene (replayed). The `undo` operation of `--cutscene-edit-ops` does (replayed: `Undid the last change.`, `Not modified.`).

## Limitations

- A file whose first fields hold a malformed value (a text where `Wait.seconds` is a number, a `destination` without `z`, a colour channel above 255) is not opened: the loader throws, the editor logs the exception and no tab appears. Replayed with `"seconds": "abc"` on `Wait`: `System.FormatException: The input string 'abc' was not in a correct format.` and no cutscene panel. See [D2](../audits/retrodoc-review-cutscenes.md).
- A `blend_mode` of `FadeScreen` that is not an enumeration name loads as `Additive` without a format error. The editor reports a load loss that blocks the save until the field is edited. See [D1](../audits/retrodoc-review-cutscenes.md).
- An element of `actions` that is not an object, or a `root_action` that is not an object, is dropped by the loader without a message; the editor reports it as a load loss and refuses the save. See [D4](../audits/retrodoc-review-cutscenes.md).
- Saving a file with an action of an unknown type would rewrite that action with its `type` only. The editor refuses the save (replayed: `Cannot save Cutscenes\stagger.cutscene: root_action.actions[6] (type): the action type 'Pause' is unknown.`); a file with such an action can only be fixed outside the editor. See [D10](../audits/retrodoc-review-cutscenes.md).
- The play time under the transport buttons (`Playing   2.00 s  ·  120 frames`) is formatted into a new string about ten times a second while a play runs, from the `Update` of the document. See [D12](../audits/retrodoc-review-cutscenes.md).
- Loading `cutscene-preview.editor.json` drops without a message a key that is not a GUID and a view other than `"2D"` or `"3D"`. See [D13](../audits/retrodoc-review-cutscenes.md).
- A `NavigateTo` that fails (no agent, no path, timeout) ends the preview play as `Failed`, with the reason in the debug snapshot, but writes nothing to the log, unlike the other actions. See [D6](../audits/retrodoc-review-cutscenes.md).
- The binding of roles is the `CutsceneBindingComponent`, an editor-only datum stored in the world and loaded by the runtime, which never reads it to play anything. See [D11](../audits/retrodoc-review-cutscenes.md) and ADR-0313.
- The label of a property that holds a value is written with its bold markup visible: `[b]X[/b]` instead of `X` (capture in "Interface"). The Inspector row writes `[b]<name>[/b]` into a text block created with inline formatting off (`MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs`). This is [D21](../audits/retrodoc-review-materials-and-shaders.md) of the materials audit, in the MGUI submodule. Here it reaches every optional property that is not a string and that holds a value or a problem (`CutsceneDetailsPanel.ActionProperty<T>.CanResetToDefault` and `IsOverridden`): the optional numbers and integers (`MoveSprite.x`, `y`, `speed`, `ShowSprite.x`, `y`, `Repeat.count`, `frames`...), the colours and the optional enumerations, once they are set. A vector property is not optional (`CutsceneActionPropertyEditor.Vector`), so it has neither the reset button nor this label.
- The remote command `project.save` answers `saved: true` when the cutscene save was refused by `CutsceneSaveGuard` (replayed with an unknown type): `GameEditor.Remote.cs` `SaveProject` checks only the dirty state of the world, though the command is described as failing if anything could not be written. See [D15](../audits/retrodoc-review-cutscenes.md) and the `project.save` entry of [editor-remote-control.md](editor-remote-control.md).
- Remote control does not reach cutscene documents: `asset.open` refuses a `.cutscene`, `history.undo` has no context for it, and `panel.list` reports `modified: false` for a modified cutscene tab (replayed).
- Not tried by hand: the real mouse drag in the tree and in the timeline, the keys on a real keyboard, the sound (`Sound: on`), the typing in the `Roles` row and in a field of the Inspector, the choice of the preview world in the list, the 3D view, the binding rows of the `Cutscene Binding` component, and a preview played to its end (it was replayed only by seeking to a time). They were read in the code only.
- The structure is edited one action at a time in the tree, with no multiple selection, and no automatic scroll or expansion during a drag: dropping on a collapsed container adds to its end, and a row out of view cannot be reached until the tree is scrolled by hand.
- No drag of a type from a palette, and no drag from one document to another. A cutscene cannot be created from the editor.
- A load loss records the path of its action as read from the file; that path is not updated when an action changes place, is inserted or is deleted, so the path shown in a save refusal can be out of date.
- The timeline cannot scroll automatically during a drag, draw a snap guide, resize by the left edge, or resize a bar narrower than 10 px. The transport keys need the timeline focus. The playback speed is not remembered between documents.
- Several actions move together on the timeline only when none of their starts depends on another of them. A group moves in time only, never to another row.
- Measured durations are those of the first occurrence of each action during the last play.
- The preview does not supply a play parameter or bind a role without a `Cutscene Binding` in the preview world, does not play the cutscene that an `ExitOnInput` or a `ChangeWorld` leads to, and skips `OpenScreen` and `PlayVideo`. Actions at time 0 inside a `Parallel` are not shown at the first instant. An effect that outlives the last action (a sprite move still running) goes on after the end.
- A seek advances by fixed steps of 1/60 s and a play by the editor frames, so an action counted in frames (`WaitFrames`, `FadeScreenFrames`) can end one step later when reached by a seek. The cost of a seek is proportional to the number of steps: no cap, and not measured on a large world.
- A music fade started during an audible play goes on acting on the music volume of the editor until the next stopping point, where the mixer state is put back; this also cancels a mixer setting made elsewhere in between. The silent audio service writes a warning in the log for each sound it cannot play.
- A container emptied of its children, or a new action with empty required fields, is invalid but can be saved. The editor checks that a named entity exists only in the preview world list. Clicking an entity in the preview to fill a field is not done.

## Screenshots

All captures were taken with the editor on a temporary copy of `Projects/SpriteCutsceneSample`; each is listed in [../images/README.md](../images/README.md) with its commands.

| Image | Shows |
|---|---|
| [cutscenes-editor-panels.png](../images/editor/cutscenes-editor-panels.png) | `Cutscenes/stagger.cutscene` open: the Hierarchy tree, the document tab with the transport row, the Inspector on a `MoveSprite` (`Entity`, `[b]X[/b]`, `[b]Y[/b]`, `[b]Speed[/b]`) and the Cutscene Timeline with its rows |
| [cutscenes-editor-menu.png](../images/editor/cutscenes-editor-menu.png) | The context menu of the `At 0.4 s` row: `Add`, `Wrap in`, `Ungroup`, `Move up`, `Move down`, `Cut`, `Copy`, `Duplicate`, `Delete` |
| [cutscenes-editor-drag.png](../images/editor/cutscenes-editor-drag.png) | The tree in the state of a drag of `Wait` over the `Parallel` row: the row is marked as a destination inside it (set without the mouse) |
| [cutscenes-editor-preview.png](../images/editor/cutscenes-editor-preview.png) | The preview paused at 1.50 s (`Paused   1.50 s  ·  90 frames`): the playhead in the timeline, two orbs and two rings drawn in the preview, and the Inspector cutscene view (`Roles`, `Validation`, `Editor play mode`) |

Not captured: the real mouse drag, the typing in a field, the `Sound: on` state and the 3D view (manual captures to take).

## Links

- Engine guide: [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md); a guide named `cutscenes.md` is next to it in `docs/engine/` and its architecture document is `docs/architecture/cutscenes.md`.
- Tutorial: [Cutscene](../tutorials/cutscene.md). Design notes: [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md).
- Spec: [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md). Review: [retrodoc-review-cutscenes.md](../audits/retrodoc-review-cutscenes.md).
- Related editor pages: [timeline-generic.md](timeline-generic.md) (the generic timeline control), [editor-inspector.md](editor-inspector.md), [editor-remote-control.md](editor-remote-control.md), [editor-message-boxes.md](editor-message-boxes.md).
- Decisions: ADR-0134, ADR-0135, ADR-0136, ADR-0137, ADR-0138, ADR-0139, ADR-0140, ADR-0141, ADR-0142, ADR-0280, ADR-0302, ADR-0303, ADR-0310, ADR-0311, ADR-0313, ADR-0314, ADR-0315, ADR-0318 (see [docs/decisions/README.md](../decisions/README.md)).
