# Cutscene editor

> **Status:** Implemented
> **Verified against:** `738f78376`; durations in seconds, the removed frame actions and the gap between a play and a seek (ADR-0392) against `5a4351c74`; the `FollowPath` action against `6d3ac4676`; the format errors of a malformed value against `e249e3dc2 + this change`; the random branches and delays (ADR-0544) against `a533e0905`; `SetTextureFlipbook` against `d3107dd65 with the change add-held-flipbook-image`; the editing of the points of a `FollowPath` and of the movement keys of the timeline (ADR-0638) against `fb082193e`; the paths edited in the preview against `2aed80cb9`; smooth and eased paths (ADR-0638) against `be594a370`; the `SetParticleParameter` action and its warning (ADR-0657) against `b261046c0` + this change (tests, editor)
> **Verification:** manual check missing
> **Summary:** The editor for `.cutscene` assets: an action outliner, typed Inspector fields, structure editing, a timeline projection with a row per role, placement in time, row change, multiple selection, the roles, the `Event` and `WaitSignal` actions, the dialogue boxes, the entity gestures, the presence actions and the `FollowPath` action of a cutscene, the movement keys of the timeline, a transport-driven preview in an isolated world, and the editing of the `FollowPath` and `AnimateTransform` positions in that preview.
> **Code:** `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CutsceneOutlinerPanel*.cs`, `CutsceneDetailsPanel.cs`, `CutsceneTimelinePanel.cs`, `Controls/Cutscenes/`, `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`, `CasaEngine.Editor/Controls/ComponentEditors/CutsceneBindingComponentEditor.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenCutsceneAsset`, `TrySaveCutsceneDocument`), `CutsceneSaveGuard`, `WorldViewportPanel.SetLookThroughCamera`, `CutsceneDirector`

Decisions: see ADR-0134, ADR-0135, ADR-0136, ADR-0137, ADR-0138, ADR-0139, ADR-0140, ADR-0141, ADR-0142, ADR-0280, ADR-0302, ADR-0303, ADR-0310, ADR-0311, ADR-0313, ADR-0314, ADR-0346, ADR-0351, ADR-0381 and ADR-0401.

This guide is the editor page of the cutscene system. It describes the tool as it is in the editor. The playback model, the action types and their fields are in [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md), and the file format and the validation rules are in the [cutscene-actions spec](../../openspec/specs/cutscene-actions/spec.md). Planned work is in [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md). A step-by-step walk-through is in [the Cutscene tutorial](../tutorials/cutscene.md).

## Objective

Build and adjust a cutscene without editing its JSON: add, move and delete actions in a tree, set their fields, place them in time on a timeline, give a role to an entity, and see the result play in an isolated copy of a world of the project. The action tree (`CutsceneAsset.RootAction`) is the only model: the timeline, the Hierarchy and the Inspector are views of it.

### Summary

Opening a `.cutscene` asset from the Content Browser shows a document tab and fills two dock panels: the **Hierarchy** panel shows the action tree, and the **Inspector** panel edits the properties of the selected action in typed fields. Values and structure (add, duplicate, delete, move, wrap, ungroup, cut, copy, paste) can be edited, undone, redone and saved. The action tree (`CutsceneAsset.RootAction`) is the only source of truth: there is no separate editing model. The file format has one action type, `At`, that places a group of actions in time (see "Placing actions in time").

The document itself keeps the choice of the preview world and of the view, a status line and a preview of an isolated copy of a world to play the cutscene being edited (see "Preview"). The preview draws the screen fades, can simulate the input of an `ExitOnInput`, can send the signals a `WaitSignal` waits for and can play the sound on demand (see "Drawn fades", "Simulated input" and "Sound"). A **Cutscene Timeline** panel holds the [playback bar](timeline-playback.md), shows the tree in time, and lets an action be dragged to another instant and the bar of an action with a declared duration be stretched, with snapping to the other items and to the playhead and a few keys (see "Timeline", "Placing actions in time" and "Resizing, snapping and keys"). The structure is edited by mouse in the Hierarchy tree and from a context menu shared with the timeline (see "Structure editing").

## Prerequisites

- A project is open and it holds a `.cutscene` asset in its asset catalog. A cutscene is created outside the editor: the context menu of a content browser folder registers only `Create Particle Effect`, `Create Sound`, `Create Audio Mixer` and three particle presets (`GameEditor.cs`).
- The preview needs no world asset: without a suitable world, **Automatic** uses an empty neutral preview world (see "Preview").
- A project with a play session running (`F5`) refuses every edit and every save: see "Undo and redo" and "Saving".

## Access

- Open a `.cutscene` file from the Content Browser. The route for the extension is `GameEditor.TryOpenCutsceneAsset`.
- Start-up option of the editor: `--open-asset Cutscenes/<name>.cutscene` (see "Automation"). The remote command `asset.open` does not open a cutscene: it answers that only material, particle, uiscreen, sound and entity assets open there.
- A document tab appears, titled with the asset name from the asset catalog; when the catalog does not know the file, with the `name` stored in the file; when that is empty, with the file name without extension (`GameEditor.TryOpenCutsceneAsset`, `CutsceneAssetInspectorPanel.LoadAsset`). The three panels listed in "Panels" fill with the cutscene. A file that cannot be read opens nothing: the exception is written to the log.
- Opening a cutscene that is already open brings its tab to the front and keeps the document as it is, with its unsaved changes and its history.
- Each cutscene document has its own history. Loading a document clears its history.

## Interface

![The cutscene document, the Hierarchy tree, the Inspector and the Cutscene Timeline](../images/editor/cutscenes-editor-panels.png)

The editor window of the capture above has the project `SpriteCutsceneSample` open on `Cutscenes/stagger.cutscene`, with the action `MoveSprite` of `At 0.4 s` selected:

- **Left, `Hierarchy`:** a drop-down list of action types (`Flow / Sequence`), the buttons `Add`, `Duplicate` and `Delete`, the action tree and a status line (`15 actions`).
- **Centre, the document tab `SpriteStagger`:** the row `Preview world`, the row `View: 2D` and `World camera: off`, a status line (`Validation OK. Not modified.`), the preview status line and the preview of the world. The playback bar is in the Cutscene Timeline below.
- **Right, `Inspector`:** the type and the path of the selected action (`root_action.actions[4].actions[1].actions[0]`), a `Search` box, a `Properties` category and a `Messages` category.
- **Bottom, `Cutscene Timeline`:** a tab next to `Content Browser` and `Logs`, rows named `Flow`, `orb-left`, `orb-right`, `ring-left` and `ring-right` (the first is the flow row, the others are one per entity), with the ruler on top. Other rows (`Screen`, `Audio`, ...) appear when an action uses them: see "Timeline".

In the same capture three labels read `[b]X[/b]`, `[b]Y[/b]` and `[b]Speed[/b]`: see "Limitations" (the label of a property that holds a value is written with its bold markup visible).

## Panels

| Panel | Title in the editor | Shows |
|---|---|---|
| Hierarchy | `Hierarchy` (contextual: the content of the cutscene when a cutscene document is active) | The action tree, the type list, `Add`, `Duplicate`, `Delete`, and the status line of the tree |
| Document | The asset name, with ` *` when modified | The preview world and view rows, the status line of the document, the preview |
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

### Document: preview world, view and preview

The document shows, from top to bottom: the `Preview world` list, the `View: 2D` or `View: 3D` button with the `World camera`, `Add points` and `Add key at playhead` buttons, the status line of the document, the status line of the preview, and the world preview on the whole remaining area. When no preview world can be loaded, a message replaces the preview. The playback controls are in the [Cutscene Timeline](#timeline).

## Actions

### Action tree

- **Hierarchy bar.** A flat drop-down lists the creatable action types (`CutsceneActionCatalog.Kinds`; every duration is in seconds, and `WaitFrames` and `FadeScreenFrames` are removed, [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)), each prefixed by its category (`Sprites / MoveSprite`); the categories are Flow, Timing, Movement, Animation, Entity, Sprites, Camera, Audio, Dialogue, Screen and World and input. The list starts on `Flow / Sequence`. Buttons: `Add`, `Duplicate`, `Delete`; `Add` is enabled when a cutscene is shown, `Duplicate` and `Delete` only when an action other than the root is selected. A right click on a row opens the structure menu (see "Structure editing"). The status line under the tree shows `1 action` or `N actions` (`No cutscene loaded.` without a document); a refusal message replaces it until the tree is next rebuilt.
- **Add.** If the selected action is a `Sequence`, `Parallel`, `Repeat`, `RandomChoice` or `At`, the new action becomes its last child. Otherwise it is inserted right after the selection, in the same parent. With no selection it is appended to the root when the root is a container. The new action is selected. A `Wait` that would be followed there by an action other than a `Wait`, in a `Sequence`, a `Repeat` or an `At`, is not added: `A Wait only holds an end. To delay the next action, select it and use Wrap in > At.` (see "Delays").
- **Defaults.** A created action has the default values of its class, except `Repeat.count` = 1. It can therefore be invalid until its required fields are filled: the Inspector lists the validator messages. A save is still allowed, as for any cutscene the validator criticises (only the cases of "Save" below refuse it).
- **Duplicate.** Inserts a deep copy right after the source and selects it. The copy goes through the serializer, so it is refused, with a message, for a subtree that holds a format error, a load loss or an unknown action type: the copy would lose those marks.
- **Delete.** Removes the action and its children. A load loss that belongs to the removed subtree is removed with it and comes back at its original place on undo. The root action can be neither deleted nor duplicated.
- **Selection and expansion.** The tree is rebuilt only when the document changes. The selection and the expanded nodes are kept by action. On first opening the root and every container that holds at least one child are expanded; an empty container is collapsed. Selecting an action (from the tree, the timeline or a command) expands its collapsed ancestors and scrolls its row into view. A selection that is no longer in the tree after an undo, a redo or a reload is cleared; the Inspector then shows the cutscene view.
- Add, duplicate and delete are history entries that mark the document modified. They are refused with `No action is selected.` (duplicate, delete), with `The root action cannot be duplicated.` or `The root action cannot be removed.`, and with `The root action is a <type>, which cannot hold actions.` (add with no target). A change of the document clears the measured durations and replays the preview: a running play restarts from the beginning, a paused play or a seek in progress goes to the same time again and stays paused, and nothing is replayed when no play runs.
- **Set a field.** See "Editable properties". Each commit that changes the value is one history entry.

### Structure editing

The structure of the tree is edited one action at a time: there is no multiple selection. To group several actions, wrap one, then drag the others into the container. The file format does not change, and every operation below is one history entry that can be undone and redone, marks the document modified and replays the preview like any other edit. An operation that is refused (rules below) shows its reason on the status line under the tree and changes nothing.

![The context menu of an At action in the Hierarchy tree](../images/editor/cutscenes-editor-menu.png)

#### Drag and drop in the tree

Press the left button on a row and drag it; the selection does not change when the drag starts. The root and the expander arrow of a row cannot be dragged, and neither can a drag started with the right button. Releasing the button moves the action to the marked destination. The action keeps its identity (it is moved, not copied), and after a move it is the selected action, whether it was selected before or not.

The pointer position gives the destination. The band of a row runs from its top to the top of the next visible row, so the gap between two rows belongs to the row above, and the band of the last row ends at its bottom.

| Row under the pointer | Zone of its band | Destination | Marker |
|---|---|---|---|
| Leaf | Top half | Before the row, in its container | A line at the indentation of the row |
| Leaf | Bottom half | After the row, in its container | A line at the indentation of the row |
| Container (`Sequence`, `Parallel`, `Repeat`, `RandomChoice`, `At`) | Top quarter | Before the row | A line at the indentation of the row |
| Container | Middle half | Inside it, as its last child (also when it is collapsed or empty) | A frame around the row |
| Container | Bottom quarter | After the row; for an expanded container that has children, as its first child | A line at the indentation of the destination |
| Root | Middle half | Inside it, as its last child | A frame around the row |
| Root | Top and bottom quarters | Refused: the root has no side | None |
| Under the last row, inside the visible area of the tree | | The end of the root | A line at the indentation of the children of the root |
| Above the first row, or outside the visible area of the tree (right of it, below it, over the status line) | | None | None |

![A drag over the Parallel row: the marker of a drop inside it](../images/editor/cutscenes-editor-drag.png)

A refused destination shows no marker, and releasing there does nothing. The refusals are: the root as the dragged action, a container dropped into itself or into one of its own descendants, a destination that is not a container, and a move that would change nothing (the action would stay where it is).

Escape cancels the drag. A rebuild of the tree, which any change of the document causes (an undo in the middle of a drag, for example), or a change of the document shown, also cancels it: releasing the button afterwards does nothing. The marker is drawn by the tree itself and bounded to its visible area.

#### Context menu

A right click on a row of the Hierarchy tree selects it and opens the menu; a right click on an item of the Cutscene Timeline selects its action and opens the same menu. A right click on a track header opens nothing; a right click on the empty part of a track opens `Add here` when a `Parallel` can receive the action (see the placement in time), and nothing otherwise. A right click on the empty part of the tree clears the selection, and the menu then only offers `Add` and `Paste`, which insert at the end of the root.

| Entry | Effect |
|---|---|
| `Add` | Sub-menu per category, then per type; inserts with the rule of the `Add` button; `Wait` is not offered where it would come before an action |
| `Wrap in` | `Sequence`, `Parallel`, `Repeat`, `RandomChoice` or `At`: the action is replaced by a new container that holds it. The root can be wrapped: the container becomes the root. A new `Repeat` runs once; a new `At` waits 0 s |
| `Ungroup` | Replaces a container that is not the root by its children, in order, at its place; an empty container is simply removed. The count of a `Repeat` and the delay of an `At` are lost, and come back on undo. Refused for a branch of a `RandomChoice` that holds several actions (see "Random branches and delays") |
| `Move up`, `Move down` | Swap the action with its neighbour in the same container; an action never leaves its container this way. Absent for the first child (up) and the last child (down) |
| `Cut`, `Copy`, `Paste` | See "Clipboard" |
| `Duplicate` | Inserts a deep copy right after the action |
| `Delete` | Removes the action and its children |

The menu is built when it opens, and an entry whose operation would be refused is not shown: no `Ungroup` on a leaf, no `Paste` with an empty clipboard, no `Cut` or `Delete` on the root, no `Cut`, `Copy` or `Duplicate` on an action that holds a load loss, a format error or an unknown type. Separators never follow each other and never end the menu.

After an operation the selection follows: the moved action stays selected; a wrap selects the new container; an ungroup selects the first freed child (nothing when the container was empty); a paste selects the copy; a cut selects nothing. A container that appears in the tree, by a wrap, a paste or an undo, is shown expanded; selecting a container that is already there and collapsed does not expand it.

#### Clipboard

The clipboard is an object of the editor, shared by every cutscene document: copy in one document, paste in another. It holds one deep copy of one action, with its whole subtree. It is not the clipboard of the system.

- Every paste inserts a new copy, at the place the `Add` rule gives for the selection: the end of the selected container, otherwise right after the selected action, otherwise the end of the root.
- Cut is a copy followed by a delete, in one history entry. The root can be copied but not cut.
- Copy and cut are refused for a subtree that holds an unknown type, a format error or a load loss: the copy would lose them silently.
- An action that names an entity absent from the world of the preview is pasted as it is, and the validator reports it.

#### Keyboard

- Ctrl+C, Ctrl+X, Ctrl+V and Ctrl+D, and the `Cut`, `Copy`, `Paste` and `Duplicate` entries of the `Edit` menu, go through the global shortcuts of the editor (`GameEditor`). When the active document is a cutscene they act on that document and nothing else; otherwise they keep their behaviour for screen documents. The reason of a refusal is shown on the status line of the tree. The global shortcuts (these and Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y, Ctrl+S, F5) are not read while a text field that is not read-only has the keyboard focus, while a context menu is open, or while a modal overlay is shown. Ctrl+S is the exception for a text field: without Alt it saves from the field, whose typed value is applied first, and the field loses the focus (MGUI ADR-0070).
- Delete removes the selected action only while the tree has the keyboard focus. It is not a global shortcut. The arrow keys, Home, End, Space and Enter belong to the tree. There is no keyboard move.

#### Limits of the structure editing

- One action at a time; no multiple selection.
- Only some timeline items can be resized or moved: see "Placing actions in time".
- No automatic scroll near the edges and no automatic expansion of a collapsed container during a drag: dropping on a collapsed container adds to its end, and a row out of view cannot be reached until the tree is scrolled by hand (scroll before the drag, or use the menu).
- No drag of a type from a palette, and no drag from one document to another.
- A load loss records the path of its action as read from the file. That path is not updated when an action changes place, is inserted or is deleted: the path shown in a save refusal can be out of date.
- The keys themselves are checked only by hand; the automation reaches the same methods without the keyboard (see `shortcut:` below).

### Delays: At, and Wait for an end

Write a delay with `At`, and keep `Wait` to make an end last ([Writing delays](../engine/cutscenes.md#writing-delays), [ADR-0542](../decisions/0542-cutscene-delays-are-written-with-at.md)). The editor reports the `Wait` actions that are before an action, meaning that, in the same list of a `Sequence`, an `At` or a `Repeat`, something other than a `Wait` comes after them.

- **Status line.** `1 wait delays an action: use Wrap in > At on that action instead.`, with the number of such waits; nothing when there is none. It is recounted when the document is opened or changed.
- **Inspector.** The selected `Wait` that delays an action says so: `This Wait delays an action. Use Wrap in > At on the next action, give the At the Seconds of this Wait, then remove this Wait.`
- **No conversion.** The editor never rewrites a `Wait`, on opening, on saving or by a command: it is not a validation message either, the file is valid. A version 1 file, whose frame waits become `Wait` when it is opened, is reported the same way.
- **Adding.** A `Wait` is added only where it holds an end: the `Add` button refuses it before an action and the context menu does not offer it there. Inside a `Parallel` it is always offered, and `Add here` puts it in its own `At`, where it is an end. Adding another action after an ending `Wait` is accepted, and that `Wait` is then reported. Paste, move, duplicate and drag refuse nothing: the report is enough.
- **To correct one by hand:** right-click the next action and `Wrap in > At`, type the duration of the `Wait` in the `Seconds` of the `At`, then delete the `Wait`. Each gesture is one undo step.

![A Wait that delays an action: the status line and the Inspector](../images/editor/cutscenes-editor-waits.png)

### Random branches and delays

A cutscene that never plays twice the same way ([Random branches and delays](../engine/cutscenes.md#random-branches-and-delays), [ADR-0544](../decisions/0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md)): a flickering light, a puff of smoke now and then.

- **A random branch.** Add a `RandomChoice` (category `Flow`), or wrap an action with `Wrap in > RandomChoice`. Each of its children is a branch; a branch of several actions is a `Sequence` or a `Parallel`. The Inspector of a branch has a `Weight` field, and `Picked` gives its share of the draws in percent. A branch that does nothing is an empty `Sequence`.
- **A random delay.** `Random extra (s)` of a `Wait` or an `At` adds from 0 to that number of seconds to its `Seconds`, drawn each time the action runs.
- **The weight stays with the branch.** Wrapping a branch gives its weight to the new container; ungrouping a branch of one action gives it back to the action. A branch of several actions cannot be ungrouped, since each action would become a branch. A weight that is not a number in the file is reported, and its branch stays in its choice until it is fixed.
- **The timeline.** The `RandomChoice` is a range of the Loops row, `Random: 2 of 3 (25 %)`. The branch that is picked is drawn as usual; the others start at the same time, dimmed. They can be selected and edited, but count neither in the duration, nor in what follows, nor as a time to snap to. The bar of a varying `Wait` has the drawn length, and its tooltip gives the two bounds. Dragging or resizing changes `Seconds` by the same amount and leaves the random part.
- **The same draws until `Restart`.** The preview plays from a seed, 0 when the document opens. `Play`, a seek, a step back, a resume, **Start** and an edit keep it, so the same moment looks the same each time. `Restart` takes the next seed: other branches and other delays, in the preview and on the timeline, and other seeds for the effects with `random_seed`. The seed is not shown and not saved; in the game each play draws its own unless the code gives one.
- **Endless loops.** The timeline shows the first lap only, and the next laps draw again. The playhead then stays at the end of that lap (or of the whole drawing when several loops run side by side) instead of looping back, and the status line says `The loop goes on with other draws: the timeline shows its first lap.`
- **Limits.** After a counted `Repeat` that draws, what follows is placed as if every lap lasted as long as the first. An effect without `random_seed` keeps the seed of its file: `Restart` does not change its particles.

![A random choice in the timeline: one branch picked, the other dimmed, and the weight of a branch in the Inspector](../images/editor/cutscenes-editor-random.png)

### Roles

A role lets one asset be played by different entities (see the roles section of [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md)). The editor edits the role list of the asset and the actions that target a role.

- **Where.** The `Roles` section of the cutscene view of the Inspector, the view shown when no action is selected: it holds what belongs to the whole asset. It has one row per declared role and, last, a row to declare a new one.
- **Add.** Type a name in the last row and press Enter or the `Add` button. A name is trimmed, then must be made of ASCII letters, digits, `-` and `_`, at most 64 characters (the limit of the text box), and differ from the other roles (`A role name must not be empty.`, `Role name 'a b' is not an identifier: use ASCII letters, digits, '-' and '_'.`, `Role 'x' is already declared.`).
- **Rename.** Edit the name of a row and press Enter or leave the field. The `$name` references of every action that targets the role are rewritten in the same history entry (`Rename role attacker to striker`). A name that is refused puts the old text back and shows the reason under the row.
- **Remove.** The `x` button of a row. It is refused while an action targets the role: `Role 'target' is used by 2 action(s), the first at root_action.actions[1]: target another entity first.` Point the actions elsewhere first.
- **History.** Each add, rename and remove is one entry that Undo and Redo reverse, references included. Like every edit, they are refused while an editor play session runs.
- **`toward` and `follow`.** The `toward` field of `FaceEntity` and `MoveRelative`, and the `follow` field of `PlayCameraTrack` (ADR-0347), count as a use of a role, like `entity`: a rename rewrites them in the same history entry, and a remove is refused while it uses the role (the `used by N action(s)` count includes it). The `entity` of `PlayClip`, `MoveBy`, `RestoreTransform`, `PlaySound`, `SetVisible` and `FadeEntity` is covered like that of the older actions.
- **Targeting a role.** The `entity` field of an action offers `$role` for each declared role, before the entities of the preview world, as a drop-down list when a preview world is chosen; without one it is a text box where `$attacker` is typed. A `$name` that is not a declared role is a validation error of the action. The timeline has one row per declared role, named after it, that holds the actions of that role (see "Rows"); a `$name` that is not declared gets an entity row `$name (undeclared)`.
- **Bind a role to an entity.** The binding is not part of the cutscene file. It is the `Cutscene Binding` component of an entity of a demonstration world: the entity Inspector shows a `Cutscene Binding` category with a `Cutscene` choice, then a `Roles` category (one drop-down list of the entity names of the world per role of the chosen cutscene, `(none)` first) and a `Play parameters` category (one number per parameter that the actions read). The roles are read from the saved `.cutscene` file. The preview plays with the first binding of the cutscene found in the preview world (see "Preview").
- **Load fidelity.** A `roles` value of a file that a save would not write back as it is (not a list, an item that is not a text, null) is reported as a load loss named `roles`, which blocks the save like any load loss until the role list is edited; the edit clears it and Undo brings it back.

### Event

`Event` is created from the `Flow` category of the add list. Its Inspector has two text fields, `Name` (required: `Event.name is required.`) and `Payload` (any text, empty included), and its summary reads `Event  impact`. It takes no time: the timeline draws it as a marker on the Flow row at its instant, it has no duration to stretch, and the read-only document of the cutscene shows its `name` and `payload`. The preview raises the event but nothing in the editor listens to it: the game answers it (`CutsceneDirector.EventRaised`).

### WaitSignal

`WaitSignal` ([ADR-0344](../decisions/0344-a-cutscene-can-wait-for-a-signal-from-the-game.md)) is created from the `Timing` category of the add list. Its Inspector has a text field `Name` (required: `WaitSignal.name is required.`) and a nullable number `Timeout (s)`, above 0 when given. Its summary reads `WaitSignal  answered`, followed by `  timeout 10 s` when a delay is given, and the read-only document shows its `name` and `timeout_seconds`. How long it waits is known only once played: the timeline draws it on the Flow row as an estimated bar of 1 s until a play has measured it, like `MoveTo`, and the next action of the sequence starts at its end. The preview sends its signals with buttons (see "Simulated input").

### ShowDialogue and CloseDialogue

`ShowDialogue` shows a line in a named box and `CloseDialogue` closes that box ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)). Both are in the `Dialogue` category of the add list.

- **The line.** Either `text`, a direct text with its markup, or `dialogue` and `line`: a `.dialogue` asset, then one of its lines. The list of `line` shows the id and the start of the text of each line (`line:hurry  Hurry up!`). It follows the asset picked, and a line the asset does not have stays as `(missing)`. `line` is a text box until the asset is found. Giving both forms is an error.
- **The place.** `x`, `y`, `width` and `height`, in pixels of the design resolution, go together. Without them the box has its default place.
- **Waiting.** With `accepts_input` (on by default) the action waits for the player: the timeline draws a bar on the Screen row, which lasts the typing of the line, with its `speed` and `pause` marks, plus one second. Without it the action is a marker. The bar cannot be resized; it is estimated (1 s) while the line is not found.
- **Speed.** An empty `characters_per_second` takes the speed of the default options of the world, 0 at first: the line shows at once.
- **Validation.** The box is required, the line must be given once, the place is complete with a size above zero, the speed is 0 or more, and the markup is read as the game reads it. The document also reports a dialogue asset or a line that does not exist.
- **Summary.** `ShowDialogue  left: Hello`, `ShowDialogue  right: bridge / line:hurry`, followed by `, no wait` when the action does not wait, and `CloseDialogue  left`.
- **Limit.** The substitutions of a line of an asset (`{0}`) are shown as they are written: only a running dialogue gives them.

### Entity gestures

Five actions of the runtime act on an entity (see the entity gestures section of [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md)). The editor creates, edits and saves each of them like `Event`, with no loss on a file that holds them.

- **Add list.** `FaceEntity`, `MoveRelative`, `MoveBy` and `RestoreTransform` are in the `Movement` category, after `NavigateTo`; `PlayClip` is in the `Animation` category.
- **Properties.** One typed row per field of the file: `PlayClip` has `entity`, `clip`, `loop`, `wait` (a drop-down list, `end` or `none`), `hold`, `speed` (above 0), `fade_seconds` (0 or more), `start_seconds` (0 or more) and `start_seconds_add` (a plain text box, like `stop_distance_add`, ADR-0305); `FaceEntity` has `entity`, `toward`, `seconds` (0 or more) and `yaw_offset_degrees`; `MoveRelative` has `entity`, `toward`, `stop_distance` (0 or more), `stop_distance_add`, `seconds` and `keep_height`; `MoveBy` has `entity`, `offset` (the three fields `X`, `Y`, `Z`), `seconds` and `turn_degrees` (a number without bounds, in degrees, after `seconds`, ADR-0354); `RestoreTransform` has `entity`, `position`, `rotation` and `seconds`. `entity` and `toward` are entity fields (the `$role` choices, the entities of the preview world); `PlaySound` gains an optional `entity`, then `bone` (a joint list, see "Typed fields") and `follow` (a check box), ADR-0317; `PlayCameraTrack` has `entity`, then `track` (a drop-down list of the `.cameratrack` assets of the catalog, `(none)` first, the current value marked `(missing)` when absent, a blank value writes no key, ADR-0353), then `follow` (an entity field, like `toward`: the `$role` choices, the entities of the preview world; a blank text writes no key) and `bone` (a joint list of the `follow` entity), ADR-0347; `StartCameraTrack` has `entity` and the same `track` row. `stop_distance_add` is a plain text box: the editor knows no list of play parameters.
- **Summary.** `PlayClip  entity: clip`, `FaceEntity  entity → toward`, `MoveRelative  entity → toward`, `MoveBy  entity`, `RestoreTransform  entity`, and `PlaySound ... at entity` only when the sound has an entity, `at entity:bone` with a bone, followed by `(follow)` when it follows; `PlayCameraTrack  entity` is followed by `  plays <track>` when `track` is given, then `  follows entity` or `  follows entity:bone` when `follow` is given; `StartCameraTrack  entity` is followed by `  plays <track>` when `track` is given.
- **Read-only document and load fidelity.** The read-only document of the cutscene shows every field of the five actions and the `entity`, `bone` and `follow` of a `PlaySound` the `track` of a `PlayCameraTrack` or a `StartCameraTrack`, the `follow` and `bone` of a `PlayCameraTrack`, and the `turn_degrees` of a `MoveBy` (only when it is not zero), each when it is given. A value of a file that a save would not write back as it is (a text where a number is expected, `offset` that is not an object, and so on) is reported as a load loss with its key, which blocks the save until it is edited.
- **Declared durations.** `FaceEntity`, `MoveRelative`, `MoveBy` and `RestoreTransform` declare their duration in `seconds`. The timeline draws a solid bar of that length on the row of their entity, the sequence waits for it, and the right edge of the bar can be dragged (one history entry, `Resize MoveRelative to 2.5 s`, aligned on 1/60 s). A declared duration of **0 is a marker**, a diamond: a freshly added `FaceEntity` is one, it cannot be stretched with the mouse, and its `seconds` is set in the Inspector.
- **The bar of a `PlayClip`.** When the preview world is chosen, the entity is a plain name of an entity of that world, or a role that the preview world binds, and it has the clip, the bar lasts the duration of the clip divided by `speed`, and it is solid. A clip that is not looped with a `start_seconds` lasts (duration − `start_seconds`) / `speed`, 0 at least; `start_seconds_add` is not known in the editor and does not shorten the bar. Otherwise (no world, an unbound `$role`, an empty name, an absent clip, a speed of 0 or less) the duration is the one a play measured, or 1 s estimated. The sequence waits for the bar only with `wait: "end"`. The bar of a `PlayClip` cannot be resized: changing the speed by dragging comes with a later editor plan. The timeline is rebuilt when the preview world is chosen or cleared.
- **Presence (ADR-0346).** `SetVisible` and `FadeEntity` are in the `Entity` category of the add list, after `Animation`. `SetVisible` has `entity`, `group` (a render group in place of the entity, ADR-0463; giving both is an error) and `visible` (a check box that can be cleared, because the file must give it: `SetVisible.visible is required.`); its summary reads `SetVisible  entity → hidden` (or `visible`), `SetVisible  group scenery → hidden` for a group, and the timeline draws it as a marker on the row of its entity, or on the row Render groups. `FadeEntity` has `entity`, `opacity` (0 to 1, required), `seconds` (0 or more), `blend` and `layering` (drop-down lists that can be cleared: left empty they are `Alpha` and `NearestLayer` and are not saved); its summary reads `FadeEntity  entity → 0.5 over 2 s`, and, like the gestures, it declares its duration in `seconds`: a solid bar on the row of its entity that the sequence waits for, resizable by its right edge. The read-only document shows every field of both. The editor draws entities that are hidden, so a `SetVisible` that hides an entity shows in the game view of the preview and not in the world view of the editor; a fade shows in both.
- **Flipbook image (ADR-0648).** `SetTextureFlipbook` is in the `Animation` category of the add list. Its rows are `entity`, `texture`, `image` (the two offered from the flipbooks of the entity of the preview world) and `play`; its summary reads `SetTextureFlipbook  entity texture → image` (or `play`).
- **Particle parameter (ADR-0657).** `SetParticleParameter` is in the `Entity` category of the add list. Its rows are `entity`, `parameter`, `value`, `duration` and `wait`. The timeline draws a bar of its `duration` on the row of the entity, which the right edge resizes; with `wait: false` the next action starts at the start of the bar. The validation warns, without blocking, about a change that is not waited for and lasts past the end of the cutscene, where the value jumps to its final value. It stays silent when the end cannot be known before playing (an endless `Repeat`, a random branch or delay, an action of unknown length that runs beside or after the change) and when a later action takes the same parameter of the same entity over. It does not check that the entity or the parameter exists: a renamed parameter fails at play.
- **Visual effect (ADR-0351).** `PlayEffect` is in the `Entity` category of the add list. Its rows are `effect` (a drop-down list of the `vfx` assets of the catalog, the value written as a GUID, like the sound of `PlaySound`), `entity` (an entity field, like `toward`), `bone` (a joint list of `entity`), `offset` (the three fields `X`, `Y`, `Z`), `follow` and `wait` (check boxes; both default to true and are not written then); its summary reads `PlayEffect  <first 8 characters of the id>  at entity:bone`, and the read-only document shows `effect`, `entity`, `bone`, `follow` and `wait`. The effects themselves are edited in their own document, see [../engine/visual-effects.md](../engine/visual-effects.md).
- **Render group tint (ADR-0436).** `TintGroup` has `group` (required), `color` (three numbers) and `amount` (0 to 1), each of which can be left empty to keep the current value, `seconds` and `interpolation`. It declares its duration in `seconds`: a solid bar on the row Render groups, resizable by its right edge. See [../engine/render-groups.md](../engine/render-groups.md).
- **Keyed transform (ADR-0437).** `AnimateTransform` is in the `Entity` category of the add list. Its rows are `entity`, `axes` and `at_end`, then a category **Tracks**: a button per property that can be animated (position, rotation, scale), then one group per track with its interpolation, its parameter and bounds, and one group per key with its time, its value and the curve to the next key (**Track** keeps the interpolation of the track). They are the rows of the [effect inspector](../engine/visual-effects.md). Each edit is one history entry; a refused value shows its reason under the row. Its duration is the time of its last key: the timeline draws a solid bar of that length on the row of the entity, which is not resizable with the mouse.
- **Camera shake (ADR-0417).** `CameraShake` is in the `Camera` category of the add list. Its rows are `entity` (the entity of the camera), `seconds`, the two amplitudes, `frequency`, `waveform`, `seed`, the two fades, `half_life_seconds` and `wait`. The timeline draws a solid bar of its `seconds` on the row of the camera, which the right edge resizes; with `wait: false` the next action starts at the start of the bar. The preview shows the shake through the camera of the preview world; the world open in the editor does not change.
- **Preview.** Without a `Cutscene Binding` in the preview world, an asset that targets `$role` entities does not play there (see "Preview").

### FollowPath

`FollowPath` ([ADR-0401](../decisions/0401-a-cutscene-can-move-an-entity-along-a-timed-path.md)) moves an entity along timed points (see the FollowPath section of [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md)). The editor creates, edits and saves it with no loss on a file that holds it: the positions of its points are edited in the preview (see "Paths in the preview") or in the Inspector, and their times in the timeline or in the Inspector ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)).

- **Add list.** `FollowPath` is in the `Movement` category, after `MoveBy`. A new one has no entity and two points: the origin at 0 s and one unit along +X at 1 s.
- **Properties.** `entity` (an entity field: the `$role` choices, the entities of the preview world), `seconds` (a nullable number, 0 or more; empty means the time of the last point), `orient` (a nullable drop-down list, `None` or `Path`), `yaw_offset_degrees` (a nullable number), `shape` (`Linear` or `Smooth`), `ease` (`None`, `In`, `Out` or `InOut`) and `turn_seconds` (0 or more), then a category **Points**. What the last three do is in the [FollowPath reference](../engine/cutscene_commandes_sequentielles_async_coroutine.md); a file keeps them out at their default.
- **Points.** One group per point with `Time (s)`, `Position`, `Event` (empty: no event) and `Event payload` (refused with `Name the event first.` on a point with no event), and `Remove point`; `Add point` appends a point one second after the last one and one unit further along +X. Times stay strictly increasing and not negative: a time outside its neighbours is refused under its row. The last point cannot be removed (`A FollowPath keeps at least one point.`). Each change is one history entry. Points that the file holds malformed are not shown as rows (`The points cannot be edited: <reason>`).
- **Summary.** `FollowPath  entity  3 points  2 s`, the duration being `seconds` or the time of the last point (`1 point` for a single one).
- **Read-only document and load fidelity.** The read-only document shows `entity`, `points` (their number), `seconds` (the duration), `orient` and `yaw_offset_degrees`, then one line per point, `points[1]=0.5 s at 1, 0, -2.5  event step: left`. The points are compared like a field: a value of a point that a save would not write back (an unknown key, for example) is a load loss with the key `points`, `points [0] speed is 2 in the file, but a save writes nothing.`, which blocks the save. Integer times and coordinates are not losses.
- **Declared duration.** The action declares its duration: `seconds`, or the time of the last point. The timeline draws a solid bar of that length on the row of its entity and the sequence waits for it. Dragging the right edge writes `seconds` (one history entry, aligned on 1/60 s), and is refused below the time of the last point: `A FollowPath lasts at least the time of its last point (2 s): move its last point to shorten the path.` A path whose last point is at 0 and has no `seconds` is a marker.
- **Preview.** The preview plays it like any action: the entity of the preview world follows the points, and the events of the points are raised.
- **Orientation.** With `orient` `Path`, when the entity of the preview world cannot be turned along the path (its forward axis, -Z, is vertical), the Inspector says so under the action with the reason of the engine. A character whose controller has `orient_to_heading` in a Z-up world is in that case: no setting of the action changes it.
- **Curve.** With `shape` `Smooth` the preview draws the curve that the game plays, also while a point is dragged, and `Add key at playhead` puts the new point on it. A position track of an `AnimateTransform` with a `smooth` curve is drawn the same way. The curve turns about the vertical axis of the preview world: without one, or in the neutral world, it is drawn with +Y up, which differs from the game of a Z-up world.
- **Regular speed.** `Distribute times by distance`, in the `Path` category, rewrites the times of the points between the first and the last one by the distance travelled, as one history entry: positions and both end times are kept. It is refused when two points in a row are at the same place (`The points 1 and 2 are at the same place: they would get the same time.`), and for a `Smooth` path without a preview world or in the neutral world (`Choose the preview world of the cutscene first: ...`).

![A smooth path in the 3D view of the preview](../images/editor/cutscene-smooth-path.png)

Replayed with `input.replay` on a copy of `Projects/WalkMeshSample` (`Cutscenes/stroll.cutscene`, 2027-01-01): choosing the preview world, the action and the 3D view, changing `Shape` from `Smooth` to `Linear`, then `Distribute times by distance`.

### Timeline

The **Cutscene Timeline** panel is a contextual tool panel: it appears in the bottom tab group only while a cutscene document is active, like the Animation2D timeline, and it comes to the front when a cutscene is opened. It is a **projection of the action tree**: the tree stays the only model and the timeline has no data of its own. The edits it offers are to place an action at another instant, to move it to another role or entity row (see "Placing actions in time"), to stretch the bar of an action with a declared duration or of a clip, to delete the selected actions (see "Resizing, snapping and keys"), and to move or delete several actions together (see "Selection"); tracks cannot be added, renamed or removed. It can be docked, resized and maximised like any panel.

The panel is attached to the active cutscene document and detached when that document closes. The model is rebuilt when the document changes, never per frame. A new measured duration writes only the times of the items (start, duration, room of the labels) into the same model while the projection keeps the same items and rows; it rebuilds the model otherwise ([ADR-0310](../decisions/0310-the-cutscene-timeline-updates-its-times-apart-from-its-structure.md)). The track headers are kept while the tracks are the same. Items are drawn up to the edges of the view, so an item scrolling in shows as soon as it enters. Per frame only the playhead moves. The corner of the row headers reads `Rows`.

#### Rows

Rows are created only when something uses them, in this order:

| Row | Content |
|---|---|
| Loops | The ranges of `Repeat` and `RandomChoice` |
| Flow | `Wait`, `WaitSignal`, and `Event` as a marker (it takes no time) |
| One row per declared role | The actions whose `entity` is `$role`, one row for each role of the `roles` list of the asset, in declaration order, even when no action targets it yet ([ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md)). The row is named after the role (`self`); when the preview world binds the role, it also names the entity (`self → Actor`) |
| One row per entity | `ShowSprite`, `HideSprite`, `MoveSprite`, `TintSprite`, `ScrollLayer`, `MoveTo`, `NavigateTo`, `PlayVideoSprite`, `StartVideoSprite`, `PlayCameraTrack`, `StartCameraTrack`, `PlayClip`, `FaceEntity`, `MoveRelative`, `MoveBy`, `AnimateTransform`, `RestoreTransform`, `SetVisible`, `FadeEntity`, `CameraShake`, `FollowPath`, `SetParticleParameter`, in order of first appearance; `(no entity)` when the name is empty; `$x (undeclared)` for a `$x` that is not a declared role |
| Screen | `FadeScreen`, `OpenScreen`, `PlayVideo`, `ShowDialogue`, `CloseDialogue` |
| Render groups | `TintGroup`, and `SetVisible` with a `group` |
| Audio | `PlaySound`, `StopSound`, `PlayMusic`, `StopMusic`, `FadeMusic` |
| World and input | `ChangeWorld`, `ExitOnInput` |
| Other | Actions of an unknown type, as markers |

The `role → Entity` name of a role row, and the clip lengths of the actions of a role, come from the binding of the preview world, read when the world is loaded: after a binding is edited in the Inspector, they follow once the preview world is chosen again or reloaded (a play launched before that uses the new binding). `Sequence`, `Parallel` and `At` have no item of their own. Two bars or ranges of a row that overlap are spread over sub-rows (only the first sub-row carries the row label); a marker stays on the first sub-row.

#### Reading the shapes

| Shape | Meaning |
|---|---|
| Solid bar | A known duration given in seconds: `Wait`, `FadeScreen`, `FadeMusic`, `TintSprite`, `ScrollLayer`, `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`, `FadeEntity`, `CameraShake`, `FollowPath`, an `AnimateTransform` (until its last key), a `PlayClip` whose clip the preview world knows, a `MoveSprite` whose start position the cutscene gives (see below), the fade of `PlayMusic`, `StopMusic` and `StopSound`, a `ShowDialogue` that waits for the player; an action whose duration was measured by a play. A zero duration gives a diamond instead |
| Dashed outline, lighter fill | An **estimated** duration: one that only a play can measure (a `MoveSprite` effect from an unknown position, `MoveTo`, `NavigateTo`, `WaitSignal`, `PlayVideo`, `PlayVideoSprite`, `PlayCameraTrack`, shown as 1 s) |
| Bar open on the right | `ExitOnInput`: it lasts until the end of the cutscene |
| Range | The span of a `Repeat` or a `RandomChoice`, on the Loops row |
| Dimmed | An action of a branch that the preview does not pick (see "Random branches and delays") |
| Diamond with its label | An instant: an action with no duration |

After a play, the measured durations replace the estimates (the bar becomes solid). Any change of the document clears them, and a play in progress restarts and measures again.

Time on the ruler is in seconds. The time field of the playback bar shows the play time, in seconds or in frames (see [timeline-playback.md](timeline-playback.md)); the preview status line of the document gives the state word (see "Transport").

#### How time is laid out

- A `Parallel` starts all its children at the same instant and lasts as long as its longest branch. The one-update shift the runtime adds to each branch is not drawn.
- An `At` holds its sequence for `seconds`, then its children follow one after the other from that instant: the children are drawn at the start of the `At` plus `seconds`, and what follows the `At` is placed after the children.
- A `Repeat` is drawn as **one lap** under a range `Repeat ×N` or `Repeat forever`. For a count above 1, a second range `×(N-1) more` covers the other laps and what follows is placed after them. A `Repeat` with no count is drawn as `Repeat ×?`, one lap.
- The durations that move the sequence on are those of `Wait`, `FadeScreen` and `FadeMusic` (their value), `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform` and `FadeEntity` (`seconds`), `FollowPath` (`seconds`, else the time of its last point), a `PlayClip` with `wait: "end"` (the clip duration divided by `speed` when known, else measured, else 1 s estimated), a `ShowDialogue` that waits for the player (the typing plus one second), and `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite` and `PlayCameraTrack` (measured, else 1 s estimated). Every other action takes no time in the sequence; a `MoveSprite`, a `TintSprite` or a `ScrollLayer` does not block it.

#### Playhead

- The playhead always shows the play time of the preview session, whether a play runs or not (`CutsceneDirector.PlayElapsedSeconds` and `PlayElapsedFrames`, advanced after the coroutines are updated, so the first step of a play always sees time 0). The view scrolls to keep it visible while the preview plays or seeks, not while it is paused.
- When the cutscene ends with an endless `Repeat`, the playhead loops back on the drawn lap: it shows the play time minus the length of the laps already played. With an `ExitOnInput` before the loop, the time before the loop is not folded. When the loop draws random branches or delays, the playhead stays at the end of the drawn lap (see "Random branches and delays").
- At rest, before any play and after **Start**, the playhead is at 0. When a play ends by itself, the playhead stays at the end time.
- A click in the ruler, or in the empty space of the track area, moves the preview to that time and leaves it paused (see "Transport"). The time is limited to `[0, duration of the projection]`. Holding the left button down in the ruler and moving the mouse moves the playhead continuously (the `rulerDragScrub` option of the generic timeline, enabled for this panel only; see [timeline-generic.md](timeline-generic.md)). If the document has no preview, the click moves nothing and the playhead goes back to the play time.

#### Selection

A click on an item selects its action in the tree and in the Inspector; selecting an action in the tree highlights its item and scrolls its row into view. A click in empty space does not change the document selection. A `Repeat` is selected through its drawn lap. When items overlap under the cursor, the most precise one is picked: a marker before a bar, and the shorter of two bars or ranges.

**Several actions** ([ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md)). Ctrl+click adds an item to the selection or takes it out; the last one clicked is the action of the tree and of the Inspector. A click without Ctrl, or a selection made in the tree, comes back to one action. The selection is kept by action when the timeline is rebuilt.

- **Moving them.** Dragging one of the selected items moves them all in time by the same offset, as one history entry (`Move 2 actions by 0.5 s`). While the drag goes on, every selected item is drawn moved by that offset. The targets are computed on the timeline as it is before the move; the change is then tried on the tree outside the history and kept only if each action starts at its old start plus the offset, within half a frame. Otherwise nothing changes and the reason names the action: an action that no drag places (`... cannot be placed in time`), two actions placed by the same `At` or node, an action that contains another selected one, or a start that another moved action changes (`... would start at 2 s, not 1.5 s`), as when two actions follow each other in a sequence. A group does not change row.
- **Deleting them.** Delete or Backspace removes all of them as one entry; an action inside another selected one goes with it.
- The tooltip of an item gives the summary of its action; its label is the clip of a `PlayClip`, the name of an `Event`, and the summary for the others.

#### Scrolling

The ruler stays fixed while the row headers and the rows scroll together vertically; a vertical bar appears only when the rows do not fit. The mouse wheel over the time area zooms, and over the row headers it scrolls. The bottom tab group is about 250 px high in the default layout, which shows only the first rows of a long cutscene: scroll, resize the group or maximise the tab to see the others. Labels never overlap: when a label does not fit, the type of the action is shown, then a truncated type; a marker has no label when it sits on a bar or too close to the next item of its row.

#### Timeline limits

- An action that a drag can place moves in time and to another row; an action that no drag places but that has an `entity` field changes row only, with its time locked (see "Changing row"), and only some items can be resized (see "Resizing, snapping and keys"). Ctrl+D, Ctrl+C, Ctrl+X and Ctrl+V do nothing in the control itself: they act through the global shortcuts of the editor. The rest of the structure is edited in the tree and from the context menu.
- Measured durations are those of the **first occurrence** of each action during the last play. The duration of a `MoveSprite` effect ends when its sprite arrives, or when the next `ShowSprite`, `HideSprite` or `MoveSprite` of the same sprite starts and stops it.
- **The duration of a `MoveSprite` before any play** ([ADR-0311](../decisions/0311-the-cutscene-timeline-computes-the-duration-of-a-sprite-move-from-its-distance.md)). The actions of each sprite are read in the order of their starts, then of the tree: a `ShowSprite` with `x` and `y` gives the position of the sprite; a `MoveSprite` lasts the distance from that position to its target divided by its `speed`, and the next `ShowSprite`, `HideSprite` or `MoveSprite` of the same sprite stops it where it is. Before the cutscene places a sprite, it is where the preview world puts it at the start of a play (the entity of that exact name whose root is a sprite; a `$role` is not resolved). A `Repeat` plays its actions again on every lap: the timeline follows the laps in time, so a move of the first lap is stopped by the next lap, and an action after the `Repeat` starts from where the last lap left the sprite. At the same instant, actions follow the order in which the play reaches them: every lap of a `Repeat` before what follows it. An action after an endless `Repeat` (or after a `Parallel` with such a branch) never runs: it stops nothing and keeps the estimate. A move of zero distance is a marker. A move from an unknown position (no preview world and no `ShowSprite` with `x` and `y` before it, a `$role`, or after a move from an unknown position) keeps the 1 s estimate, as does a sprite inside a looping `Repeat` whose lap takes no time. A measured duration replaces the computed one.
- In the preview a `FadeMusic` waits for its duration, as in the game, whether the sound is on or off (see "Sound"): its bar and the play agree.
- For an endless loop whose lap holds an action of unknown duration that is not yet measured, the loop-back of the playhead becomes exact only after a first lap.
- A `MoveSprite`, a `TintSprite` or a `ScrollLayer` notifies its end right after its start: the length of its bar is not the length of its action in the director.

#### Placing actions in time

Free placement is carried by one action of the format, **`At`**, and by nothing else: the tree stays the saved model, and the timeline reads and changes it.

```json
{ "type": "At", "seconds": 1.5, "actions": [ { "type": "MoveSprite", "...": "..." } ] }
```

- **Meaning.** An `At` waits `seconds`, counted from the instant it starts, then plays its children one after the other, as a `Sequence` does. It is exactly `Sequence[Wait(seconds), ...]`, with the delay as an explicit value that the timeline can read and change. In a `Parallel`, all the `At` start together, so `seconds` is the instant of each clip inside that block.
- **Values.** A missing `seconds` is 0. A negative value, or one that is not a number, is a validation error; an `At` without children gives the warning that every empty container gives. `At` does not raise the schema version (`CutsceneAsset.CurrentVersion`): an older engine loads `At` as an unknown action type and refuses the cutscene with an error, instead of playing it wrongly.
- **In the editor.** `At` is a container: it is in the `Flow` category of the add list (created at 0 s), in `Wrap in`, `Ungroup`, drag and drop in the tree, copy and paste. The tree shows `At  1.5 s`, and the `Seconds` field of the Inspector sets an exact instant. An `At` has no item of its own on the timeline.
- **What can be dragged.** Only the main item of an action can be dragged: not the "more" range of a `Repeat`. The rule starts from the action of the item and goes up, and the first parent met decides:
  1. the parent is an `At` and the node is its first child: the drag changes the `seconds` of that `At`; if the node is not the first child, nothing can be dragged;
  2. the parent is a `Parallel`: the drag wraps the node in a new `At`, in one history entry;
  3. the parent is a `Sequence` or a `Repeat` and the node is its first child: the rule starts again with that parent as the node; if it is not the first child, nothing can be dragged;
  4. at the root, nothing can be dragged.

  Why only these: in a `Sequence` the start of an action is the end of the previous one, so moving it alone would mean changing the previous action; the delay in front of a first child, on the other hand, belongs to its group. For example, in `Parallel > Sequence > [X, Y]`, dragging X wraps the `Sequence` in an `At`; after that, dragging X changes that `At`; Y can never be dragged.
- **How a drop is converted.** By difference: the new `seconds` is the current one (0 for a wrap) plus the drop instant minus the current start of the item. The result is aligned on frames (1/60 s) and cannot go below 0: during the drag, the item stops at the instant where `seconds` would be 0. A bar keeps the place where it was grabbed (the `keepGrabOffset` option of the generic timeline, enabled for this panel; see [timeline-generic.md](timeline-generic.md)): the gap between the cursor and the start of the bar, measured when the bar is grabbed and limited to the length of the bar, stays the same during the drag, so a bar grabbed in its middle moves by the distance of the cursor and does not jump. A marker has no length: its instant goes under the cursor. A drop that leaves the value unchanged does nothing.
- **Recognising a draggable item.** Its left edge is drawn lighter and its tooltip says what the drag does (`Drag in time: changes the delay of its At (now 0.4 s).` or `Drag in time: wraps it in an At.`). Other items keep their usual drawing.
- **Room after the end.** When at least one item of the cutscene can be dragged, the timeline is longer than the cutscene by the larger of a quarter of its duration and 2 s, so that a clip can be dragged later than the current end; a cutscene with no draggable item shows its real duration, since the room would serve nothing. The zoom fit reads the displayed duration (room included), so that all the content fits the visible width and no horizontal scroll bar appears when a document is opened. The playhead, the seeks and the open bars keep the real duration.
- **Ctrl and the keyboard.** Ctrl + drag, which the generic control turns into a duplication, does nothing; duplicate from the menu or with Ctrl+D. Ctrl+D, Ctrl+C, Ctrl+X and Ctrl+V are not wired to the control: only the global shortcuts of the editor act, so that nothing runs twice. Delete and Backspace are described in "Resizing, snapping and keys".
- **Add here.** A right click on the empty space of a track row, with a `Parallel` selected (or an action inside one), offers `Add here`, then a category, then a type. The action is created inside a new `At` placed at the end of that `Parallel`, at the instant of the cursor counted from the start of the `Parallel` (aligned on frames, not below 0). On a role row or an entity row, the new action targets that row: its `entity` is `$role` or the name of the entity, in the same history entry, when its type has an `entity` field (ADR-0314). On any other row, or for a type without `entity`, it keeps its default. It is selected. With no target `Parallel`, the entry is not offered. The menu of an item is the one of the structure editing.
- **Changing row** ([ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md)). A draggable item dropped on another role row or entity row takes the `entity` of that row (`$role`, or the name of the entity) and the instant of the drop, as one history entry (`Retarget PlayClip to $target`) that one undo reverts; a drop at the same instant changes the row only. The row under the cursor is highlighted during the drag. A drop on a row of a kind (Flow, Screen, Audio, World and input, Loops, Other) is refused (`Only a role row or an entity row can receive an action, not 'Flow'.`), as is an action without an `entity` field. A refusal changes nothing; the time is not applied either. An action that no drag places in time (not the first of its sequence, for example) but that has an `entity` field is dragged vertically only: its time stays whatever the cursor does, the release on another role or entity row changes its `entity` alone, and its tooltip says `Drag to another row: changes its entity, keeps its time.`
- **Preview.** Placing an action is a change of the document: the measured durations are cleared and the preview replays under the usual rules. Until the next play, items whose duration is measured use their estimated duration again and can move by as much. A branch of a `Parallel` starts one update after it, so a clip at 0.5 s starts one frame later in the preview than its bar says.
- **Refusals.** A drag that cannot be applied changes nothing and the item returns to its place; the reason is kept for the diagnostics and is not shown on the status line.
- **Sample.** `Projects/SpriteCutsceneSample/Cutscenes/stagger.cutscene`: four sprites are shown, then a `Parallel` of four `At` (0, 0.4, 0.8 and 1.2 s) each move one sprite, then a `Wait` of 1 s. No world starts it: open it in the editor.

##### Resizing, snapping and keys

- **What can be resized.** The bar of the main item of an action with a declared duration, by its **right edge** only: `Wait` (`seconds`), `FadeScreen` and `FadeMusic` (`duration_seconds`), `TintSprite` and `ScrollLayer` (`duration`), `PlayMusic` (`fade_in_seconds`), `StopMusic` and `StopSound` (`fade_out_seconds`), `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`, `FadeEntity`, `TintGroup`, `CameraShake` and `FollowPath` (`seconds`, never below the time of the last point of a `FollowPath`), all in seconds. The bar of an `AnimateTransform` ends at its last key: its keys change it, not a drag of its edge. The left edge cannot be dragged, since it would change the instant and the duration at once. Bars of a measured duration (`MoveSprite`, `MoveTo`, `NavigateTo`, `PlayVideo`, `PlayVideoSprite`), the open bar of an `ExitOnInput`, the ranges of a `Repeat` and markers (a zero duration) cannot be resized: set the duration in the Inspector first. A resizable bar shows a light band at its right edge.
- **A clip.** The bar of a `PlayClip` that does not loop can also be stretched by its right edge, once the length of its clip is known (a preview world, a bound role): the released duration, aligned on 1/60 s, writes `speed` = (length of the clip minus `start_seconds`) / duration, as one entry. A looping clip has no right edge. A release before the length is known is refused (`The length of the clip is not known ...`) and changes nothing.
- **What follows.** Resizing a `Wait`, `FadeScreen`, `FadeMusic`, `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform`, `FadeEntity` or `FollowPath` moves what follows it in the sequence; resizing a `TintSprite`, a `ScrollLayer`, a `PlayMusic`, a `StopMusic` or a `StopSound` does not.
- **How the duration is written.** The released duration is aligned on 1/60 s, at least 1/60 s, and written in seconds (`CutsceneActionDuration`; 60 is a rate of snapping and display only). A duration that does not change after the alignment creates no history entry. One gesture is one entry, `Resize <type> to <s> s`, that an undo reverts. A refusal changes nothing and is kept for the diagnostics, as for a drop.
- **Grabbing the edge.** In the timeline of this panel, within 5 px of the end of a resizable bar the resize of that bar wins over the body of a neighbouring bar and over a marker, so the right edge of a bar is grabbable even when the next bar of the row touches it. A bar narrower than 10 px has no resize zone: it is moved if it can be dragged, and its duration is set in the Inspector or after a zoom. This rule applies only to items that can resize their end: the Animation2D timeline is unchanged.
- **Snapping.** While an item is dragged or resized, the edge that moves snaps to the nearest candidate within 8 px (read at the current zoom). For a move, both the start and the end of the item are compared. Candidates are the start and the end of the other items, and the playhead when it is at rest: the document has no preview, no play runs (before any play, after **Start**, after a play that ended), or the play is paused, which is where a click in the ruler, a seek or a frame step leaves it. While the preview plays or seeks, the playhead moves and is not a candidate. Excluded: the item itself; for a move, every item of the subtree that moves with it; for a resize, the items placed after the action in its sequences, the ranges of the `Repeat` that contain it and the open bar, which all move with its edge; and the end of a measured bar that has no measure yet. No guide line is drawn and no key turns the snapping off.
- **Half a frame.** The snap chooses, then the alignment has the last word: the value written stays a delay or a duration aligned on 1/60 s and never goes below the lowest instant. When the container does not start on a frame, the edge can therefore stay up to half a frame away from the neighbour aimed at.
- **Keyboard focus.** The timeline of this panel takes the keyboard focus when it is clicked, and is a step of the Tab navigation of the interface. The Animation2D timeline does not.
- **Keys.** With the timeline focused: Delete and Backspace delete the selected action, through the operation the tree uses (a refusal is kept for the diagnostics); Space plays or pauses; Home goes to 0; End goes to the end of the timeline; Right and Left move one frame forward and back, like **Next image** and **Previous image** (before any play, Right goes to the first frame); Home does what **Start** does; Escape also stops a seek in progress; Alt+Right and Alt+Left move the selected placed clip by one frame, by a placement, in one history entry (nothing is called, and the refusal is kept, if the start would go below the lowest instant or the action cannot be dragged). A key of this list is always taken, whether the document accepts or refuses the request, so the timeline keeps the focus; one press is one action, with no repeat while the key is held. The panel keeps the last request made by the keyboard (kind, target, accepted or refused with the reason) and writes it in the diagnostics.
- **Global shortcuts.** F5, Shift+F5, Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V and Ctrl+S are unchanged: they still act whatever has the focus. The routing of the global keys did not change.

##### Movement keys

Under the row of an entity, the timeline has one row of diamonds per kind of movement key that its actions hold: **points** (the points of a `FollowPath`), **position**, **rotation** and **scale** (the keys of the tracks of an `AnimateTransform`). A key is drawn at its time in the cutscene; inside a `Repeat`, that of the first lap. The button **Keys: on / off** of the playback bar shows or hides these rows; they are shown when the editor starts.

- **Choosing.** A click on a diamond selects its action and its point or key. The Inspector opens its group and scrolls to it, once the mouse button is released. A path of more than 4 points starts with its groups folded; a group opened by a choice folds again when another one is chosen, and the groups you opened stay open.
- **Dragging** changes the time of that point or key only: on frames of 1/60 s counted from the start of its action, not before that start, and at least 1/60 s from the keys around it. One gesture is one history entry (`Move a point of FollowPath`, `Move a key of AnimateTransform.position`). Moving the last key changes the length of the action, so what follows moves; a `seconds` shorter than the new time of the last point is raised to it.
- **Deleting.** Delete or Backspace with the key selected, or `Delete key` of its context menu. The key that takes its place (the one before it at the end) is then chosen, so that the next press deletes another key, not the action.

![A FollowPath and an AnimateTransform with their rows of keys, a key just dragged](../images/editor/cutscene-movement-keys.png)

Replayed with `input.replay` on a copy of `Projects/WalkMeshSample`: adding a `FollowPath`, choosing its entity, changing a position, dragging a point in the timeline, undoing everything, redoing, saving, reopening, then dragging a key of an `AnimateTransform` and undoing it.

##### Limits of the placement

- Only the right edge of the bar of an action with a declared duration can be stretched, and not a bar narrower than 10 px; the duration can still be set in the Inspector.
- The snapping has no guide line and no key to turn it off; it never changes a value away from the 1/60 s alignment (see "Resizing, snapping and keys").
- The keys act only while the timeline has the focus, and do not repeat when held.
- An action that no drag places but that has an `entity` field changes row by a vertical drag with its time locked, or with the `retarget:` operation. A group of selected actions moves in time only.
- Several actions move together only when none of their starts depends on another of them (see "Selection").
- An existing cutscene is not converted to placed clips: only the `At` actions it holds can be dragged, plus the first child of a `Parallel`, which a drag wraps.
- `Add here` is offered only on a track row: the control does not ask for a menu below the last row.
- The real drag with the mouse can only be checked by hand: the automation reaches the same operation without the mouse (`place` and `addat` below), and the unit tests simulate the drag.

### Preview

The preview loads a copy of a world of the project in the document: the world open in the editor is never touched. `Play` runs the real cutscene director on a copy of the asset as it currently is, unsaved edits included; nothing is written to disk.

![The preview paused at 1.50 s: the playhead in the timeline, the sprites in place](../images/editor/cutscenes-editor-preview.png)

The document shows a world choice, the `View: 2D` / `View: 3D`, `World camera`, `Add points` and `Add key at playhead` buttons, a status line and the preview status line, then the world preview on the whole remaining area. When no preview world can be loaded, a message replaces the preview. The playback controls are the [playback bar](timeline-playback.md) of the Cutscene Timeline: **Start**, **Previous image**, **Play or Pause**, **Next image**, **End**, **Loop** (off when the document opens), the time, the duration of the timeline and the speed, then the `Sound: off` / `Sound: on` button and the input buttons. A play that completes while **Loop** is on starts again from the beginning, with or without the timeline open; a seek or a frame step that reaches the end stays there. None of this is saved, undone or marks the document as modified.

- **Isolated copy.** The preview loads a copy of a world of the project. The world open in the editor is never touched.
- **What is played.** `Play` runs the real cutscene director on a copy of the asset as it currently is in the editor, unsaved edits included. Nothing is written to disk.
- **Roles.** In a demo world that binds the cutscene (a `CutsceneBindingComponent` whose cutscene is this one, ADR-0313), the preview plays the copy with the roles and play parameters of the first such binding, found entities first then their children in the order of the world; each entity name is resolved to the first entity of that name. The status line adds `Bindings: '<entity>'.`, the entity that holds the binding, and says how many bindings of the cutscene the world holds when there are several (the first is used). An entity name the world lacks starts nothing: the state is `Invalid` and the line names the role and the entity. A role or a parameter the binding does not give leaves the play `Invalid`, with the message that names it followed by `The Cutscene Binding of the preview world does not bind this role.` (or `does not give this play parameter.`). Without a binding, the copy is played without roles, as before: a cutscene that declares a role is `Invalid`, and the line ends with `The preview does not bind roles to entities.`; nothing is raised as an error. A cutscene without a role is played as before.
- **View.** The `View` button switches the preview between the front 2D camera and the orbit camera in 3D. The choice is remembered per cutscene in `<project>/.casaeditor/cutscene-preview.editor.json` (key `views`, written only once a choice exists); without one, the preview opens in 3D when its world binds the cutscene and in 2D otherwise. Entering a world frames the entities bound to the roles when there is a binding, every entity with a root component otherwise.
- **World camera.** The `World camera` button shows the preview through the first camera of the entities of the preview world, the one the game takes in play mode; the button reads `World camera: <entity>`, or `World camera: none` when the world has no camera. The camera is only looked through: the editor neither moves nor resizes it, and the image keeps the aspect of its viewport inside the panel, with bands. A cutscene that moves the camera (a camera track) is seen as the game would show it. A rebuilt world looks through its own camera again.
- **Dialogue boxes.** `ShowDialogue` draws the real box over the preview, in the design resolution the project or the world gives the game (see "Dialogue boxes in the preview").
- **Play parameters.** Without a `Cutscene Binding` that gives it, the preview supplies no play parameter either. An asset whose `MoveRelative` names one (`stop_distance_add`) is refused by the director as `Invalid`, and the preview status line reads `Preview: Invalid.` followed by the message `Play parameter 'reach' of cutscene '<name>' is not supplied, and MoveRelative reads it.` and `The preview does not supply play parameters.` Roles and parameters can both be reported, the roles first. Nothing is raised as an error.
- **Rebuilt when needed.** `Play` from the start, **Start** and every move backwards rebuild the preview world from its asset (see "Transport"). The world a play leaves behind is kept until one of these.
- **Preview world choice.** A remembered world still in the catalogue takes priority. Otherwise **Automatic** uses a demo that binds the cutscene (ADR-0313), then a world that starts with it, then an empty neutral preview world (ADR-0364). The neutral world is rebuilt for playback and seeking, even in a project without any world assets. The game's first loaded world is not used as a fallback. The list still offers every catalogued world, and an unreadable selection reports an error. A manual selection is remembered per cutscene in `<project>/.casaeditor/cutscene-preview.editor.json`; choosing **Automatic** forgets that association without changing the cutscene or any world.
- **Camera.** In the 2D view, the preview uses the editor's front 2D camera, framed on all entities of the world. It does not use the camera of the world itself. `Play` from the start frames the entities again; going to a time, **Previous image**, **Start**, and a `Play` or **Next image** that leaves the first instant (see "Time 0") rebuild the world but keep the camera as you left it.
- **Status line.** The preview status line does not repeat what the playback bar shows (playing, paused, seeking, stopped). It starts with `Preview: <state>.` only after a play that ended by itself (`Completed`, `Failed` or `Invalid`). It is rewritten only when what it shows changes.

#### Paths in the preview

![A walk with a turn, traced by clicks in the 2D view of the preview](../images/editor/cutscene-preview-path.png)

The preview draws the path of the chosen movement action and edits it ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)): the points of a `FollowPath`, or the keys of the position track of an `AnimateTransform`. Other movement actions (`MoveTo`, `MoveBy`, `MoveRelative`, `MoveSprite`) draw nothing.

- **What is drawn.** A handle per point or key, the line between them, and a mark every 0.1 s (the interval doubles past 200 marks): close marks are a slow part, spread ones a fast part.
- **Choosing an action from the view.** A click on an entity chooses the action that moves it: the one running at the playhead, else the last one before it, else the first one after it. The movement actions are those named above. The click chooses no entity of the world, and does nothing while the preview plays. With no such action the status line says `No action moves '<entity>'.`
- **Moving a point.** Click a handle, then drag the gizmo. The handle, the row of keys of the timeline and the group in the Inspector follow each other. The drag changes a draft that the drawing follows; the release writes it as one history entry. Only the coordinates that moved are rounded, to four decimals.
- **Adding points.** `Add points: on` makes each click beside the handles add a point to the chosen `FollowPath`, one second after the last one: on the surface under the pointer, else on the grid, the entity standing on it by the bottom of its box (the entity of the path and its children count as no surface; the side of a wall or of a step is one); in the 2D view, in the plane of the last point. A click with nothing in reach adds nothing and says so. No gizmo is shown in this mode, so that it takes no click of the ground. Escape, or choosing another action, ends the mode.
- **Adding a key at the playhead.** `Add key at playhead` inserts a point or a position key at the time of the playhead, where the path already is at that time. It is refused outside the action (`The playhead is outside this action.`) and on a time that already has one.
- **Deleting.** Delete, with the keyboard in the view and a handle chosen, removes the point or key, not the action.
- **Path buttons.** For these two actions the Inspector has a `Path` category. `Go to action start` moves the preview just after the start of the action. For a `FollowPath`, `Start at the entity` then moves the whole path so that its first point is where the entity is at that start, as one history entry.
- **Start pose of an `AnimateTransform`.** Its keys are offsets from where the entity is when the action starts, which the file does not hold: the path is drawn only once the preview has played that start. Until then, and when a replay cannot reach it again after an edit, the status line says `Go to the start of this action to see its path: the preview has not played it.` The axes of the action (entity or parent) and the turn and scale of the parent are applied.
- **Positions that cannot be dragged.** A position track with a bound or a `Multiply by parameter` draws its keys but does not move them: `These positions are bounded or multiplied: edit them in the Inspector.` A path with a format error is corrected in the Inspector or in the file.
- **What the preview cannot show.** The engine refuses an `AnimateTransform` on an entity whose transform another system writes, such as one with a character controller: the play ends as `Failed`, no path is drawn and the status line gives the reason.

#### Dialogue boxes in the preview

![The preview of a cutscene with two dialogue boxes at their places](../images/editor/cutscenes-editor-dialogue.png)

A `ShowDialogue` opens the box of the game in the view of the preview, and in no other view of the editor ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)).

- **Waiting.** Nobody presses a key: the preview goes on by itself at the end of the bar, once the line is typed and one more second has passed. A play and a move of the playhead do the same, so a given time always shows the same boxes. The project needs no `UIInputMapping` here, although the game does.
- **Time.** The typing follows the preview: it stops in pause, follows the speed and advances with **Next image**. After a move of the playhead the open lines are shown whole.
- **Keys.** A box of the preview never takes a key of the editor.
- **Place.** The interface of the preview has the design resolution of the game: the one of the project when its `ScaleUI` is on, or of the world. It is laid out in the area of the preview, whose shape may differ from the window of the game.
- **Values.** Gameplay scripts do not run: a `[value=name/]` that nothing sets shows its name, and default options set by the code of the game are not known.
- **End.** The boxes close at the end of the play, with **Start** and with the document.

#### A live preview world

The preview world is alive: while it advances, **sprite animations play, particle systems simulate and physics runs**. A pause freezes all three, and going back in time rebuilds the world and replays them. `Projects/SpriteCutsceneSample` has a world for this, `LiveWorld.world`, with the cutscene `Cutscenes/live.cutscene` (see its README).

- **How.** The preview world runs under its own execution policy, `GameplayExecutionPolicies.EditorLivePreview`, set on the copy before it is loaded; the policy of the editor game is not changed, and no other world of the editor is affected (see `docs/engine/world-execution-policy.md`). The preview itself steps the physics of its world after each update of the world, with the same step as the update (the time of the transport step, without the game `TimeScale`). As in the game, an entity shows the pose of its body with one step of delay.
- **Particles.** They simulate even when the `SimulateInEditor` box of a particle system is unchecked.
- **Scripts.** Gameplay scripts are not updated, `BeginPlay` does not run and no player controller is created: the status line says `Gameplay scripts are not updated in the preview.` What a script already did in the preview is unchanged: it is initialised when its entity is, its `OnEndPlay` runs when the world is cleared and its `Draw` runs.
- **No game code is called by the simulation.** A collision does not call `OnHit` or `OnHitEnded` of the entity script, and a sprite animation does not raise `AnimationFinished`, `AnimationLooped` or `AnimationEventTriggered`; the collision lists of the components are still kept up to date. So a script cannot be reached through the physics or the animations, even though its update is off.
- **Not covered.** Other previews of the editor (material, sprite, particles, Animation2D, model) and the world being edited are not given this policy.

- **Skeletal animation.** Measured on `Projects/SkinnedAnimationSample` (2026-12-12): in the preview, a `PlayClip` plays the clip of a skinned model (the walking soldier at 1 s of `Cutscenes/Approach.cutscene`), and an entity that no action plays keeps its bind pose. The clip name is the name of the clip asset of the model (`Soldier_Walk`), not the name of the animation in the source file.
- **Outside a play.** The world lives whenever no play runs (see "After the end" in "Transport"): after **Start**, which rebuilds the world, the start state is shown and then lives (an animation loops, a body falls). `Play`, **Start**, a move backwards and any seek started while no play runs rebuild the world from its asset, so the state of a play does not depend on the time spent stopped. A seek forward during a play that has not been edited goes on from the current state, except from the start state of time 0, where it launches the play again.
- **Cost of a seek.** Each replayed step also steps the physics, so the cost of a seek is proportional to the number of steps. On the sample, a seek to 1 s makes 60 steps (30 for 0.5 s, 1 for 0), each one an update of the world plus one physics step of 1/60 s, on a world of six entities and one dynamic body. The duration of a seek was not measured (the diagnostics give a step count, not a time), and nothing was measured on a large world; there is no cap.

Limits of the live world:

- A play advances at the time of the editor frames and a seek by fixed steps of 1/60 s, so the state of an animated sprite, of a particle or of a body at a given instant can differ between a play and a seek.
- Only a seek that launches the play again (a move backwards, a changed document, no play running) gives a reproducible state: two such seeks to the same instant give the same state. A seek forward during a play continues from the state of that play and is not reproducible in that sense.
- The physics advances by fixed steps of 1/60 s, one per update, as in the game: an editor frame that lasts two steps or more makes one step and the physics falls behind the clock of the cutscene. The first step after a rebuild, bounded to 1/30 s, is in that case. A seek does not have this defect: each of its steps is one physics step.

#### Transport

The state word and the icon of the **Play or Pause** button follow this table, read from top to bottom, first true line:

| Condition | Word | Button | What the button does |
|---|---|---|---|
| A play runs and the preview is seeking | `Seeking` | `Pause` | Abandons the seek and stays paused |
| A play runs and the preview is paused | `Paused` | `Play` | Resumes |
| A play runs | `Playing` | `Pause` | Pauses |
| No play runs, and the state is `Completed` or `Failed`, or `Stopped` after a world change | `Ended` | `Play` | Plays again from the start |
| Otherwise (before any play, after **Start**, invalid asset, no world) | `Stopped` | `Play` | Plays from the start |

- **Pause.** A pause freezes the preview world: it stops advancing and nothing else changes. It is done in the editor; the runtime has no pause.
- **Next image and Previous image.** **Next image** pauses a play and advances the world by one step of 1/60 s; when no play runs, it goes to the current time plus 1/60 s, except after a play has ended, where it does nothing. **Previous image** goes to the current time minus 1/60 s (not below 0), even after a play has ended.
- **Playback speed.** The speed list of the playback bar offers x0.25, x0.5, x1 and x2; x1 when a document opens, not remembered. The document keeps the chosen speed and gives it to the preview. It applies to every step of the running mode, whether a play runs or the world only lives: at x0.25 and x0.5 the step is multiplied by the speed; at x2 the preview makes two steps of the editor frame time instead of one double step, so the physics of the preview world loses no time, and the second step is made even if the play ends at the first. A seek and the frame steps do not read the speed.
- **Time 0.** Going to time 0 (or back from the first frame) shows the first instant of the cutscene: after the rebuild the world receives one update of zero duration, so the actions placed at time 0 (a `ShowSprite`, for example) have played and their sprites are visible. That update is not counted in the frames shown (`0 frames`). This start state is only for display: a play continued from it would be one frame ahead of the clock for everything that follows. So any action that leaves it (a seek to another time, `Play` during the pause, **Next image**) launches the play again, without the zero-duration update, and then does what it usually does. The state shown at a time therefore never depends on the path followed. **Start** shows the state before the cutscene. Limit: actions at time 0 inside a `Parallel` are not shown, because its branches only start at the next update.
- **After the end.** The pause and the seek exist only while a play runs. As soon as no play runs, however its end was reached (by itself, or during a seek), the transport goes back to `Running`: the preview world advances with the editor frames, like the game world after a cutscene.
- **Going to a time.** A click or a drag in the timeline ruler, or the `--cutscene-preview-seek` switch, replays the cutscene to that time and leaves the preview paused. The play time and the target agree to within one step. If the play ends before the target (a `ChangeWorld` skipped, a failure, a shorter cutscene), the seek stops there, the state is `Ended` and the transport goes back to `Running`.
- **How a seek runs.** The preview world advances by fixed steps of 1/60 s until the play time reaches the target. When the target is after the current time, the play still runs and the document has not changed since it started, the world goes on from its current state. Otherwise the world is rebuilt from its asset and the cutscene starts again from the beginning. A seek spends about 8 ms of steps per editor frame at most (and always at least one step), so the editor stays responsive; the state is `Seeking` meanwhile and the viewport shows the advance.
- **`Restart`** (button of the Cutscene Timeline, after the sound; its tool tip says `Restart: play from the start with new random draws`). Plays from the start with other random draws (see "Random branches and delays"); without a random action it does what `Play` from the start does.
- **`Start`.** Rebuilds the preview world from its asset and puts the playhead back at 0: the state is `Stopped`, and the screen veil and the skipped actions of the previous play are forgotten.
- **End of a play.** When a play ends by itself, the world keeps its final state, the playhead stays at the end time and the state is `Ended`.
- **Editing while paused.** Any change of the document replays up to the same time and stays paused (the target time during a seek, the play time during a pause). During a play, a change restarts the play from the beginning. When no play runs, nothing is replayed. Saving counts as a change, so a save during a pause replays to the same time.
- **Measured durations.** Seeking and **Start** keep the durations measured so far, as long as the document does not change, so the bars of the timeline do not go back to "estimated" when you go back in time. `Play` from the start measures again from an empty record.

#### Reported effects

Effects that would leave the preview world are neutralised and reported in the status line:

- A world change (`ChangeWorld`), a screen (`OpenScreen`), a video (`PlayVideo`) and the chaining of `ExitOnInput` are skipped and listed as skipped actions (type and target); the playback continues. When a `ChangeWorld` is skipped, the playback ends on the next step, as the game would replace the world. The `ExitOnInput` that is skipped is also remembered as the armed input (see "Simulated input").
- Sound is off when the document opens: the sound actions run, with their durations, but nothing is heard until the speaker button of the playback bar is turned on (see "Sound").
- Screen fades are drawn over the preview image (see "Drawn fades"), and the status line also says so in text.
- A `MoveTo` that cannot run (missing entity, entity without a character controller, timeout) ends the play as `Failed` with a reason, in the preview as in the game.

#### Drawn fades

A `FadeScreen` darkens, lightens or tints the image of the preview, at the instant of the playhead, with the same blend as the game: opaque, alpha, additive or subtractive.

- **How it is drawn.** An overlay registered on the render view of the preview viewport draws one white pixel stretched over the whole current viewport of the graphics device, coloured with the `rgba` of the screen effect of the play, after the interface of the view. It is drawn in screen coordinates because the preview camera is not a 2D camera, so the placement formula of the game does not apply. Every graphics device state it changes is restored.
- **Blend states.** The four blend states are copies of the private ones of the engine sprite renderer, which are not reachable from the editor; a test compares them field by field with the engine ones, so a divergence shows.
- **Nothing is drawn** when the effect is inactive or when its alpha is 2 or less, as the sprite shader of the engine discards those texels.
- **Same effect, same instance.** The screen effect of the preview is one object for the whole life of the document; the start of a play, **Start** and a change of preview world put it back in its first state (black, alpha 255, default blend, inactive), so a fade of a previous play never shows in the next one.
- **Status line.** It keeps the text mention (`Screen fade in progress.` or `Screen overlay rgba(r,g,b,a).`), which says what the image shows even when the veil is faint. An overlay that does not cover the whole view also gives how it is cut and its coverage: `Screen overlay rgba(0,0,0,255) through a mask, coverage 0.5.`, `… wiped from Top, coverage 0.25.`, and `… through a mask, coverage 0: nothing is covered.` once a mask has fully revealed the view.
- **Veils of effects.** The `screen_veil` elements of the effects a `PlayEffect` plays are drawn too, over or under the fade by their order ([screen-effects.md](../engine/screen-effects.md#203-independent-veils-screenveil)).
- An `OpenScreen` does not open a screen in the preview, so the order between the veil and a screen does not arise.

#### Simulated input

In the game, an `ExitOnInput` arms a watch: the next press of one of its inputs plays another cutscene. The preview cannot press a key, so it simulates the press with a button.

- **Armed input.** While a play runs, the last `ExitOnInput` the play went through is the armed input; a new one replaces the previous one, and the same one met again in a loop does not change it. The armed input is dropped at the end of every play, by **Start** and a change of preview world.
- **Buttons.** The playback bar of the Cutscene Timeline shows one `Press "<name>"` button per input of the armed action. There is none while nothing is armed. It is rebuilt, on the following frame, only when the armed action changes, never from the click itself.
- **What a press does.** The play ends, the state is `Ended`, the world keeps its state and the playhead stays where it was. The status line says `Input "<name>": the game would play <cutscene>. The play ends here.` (`no cutscene` when the action has none). The next cutscene is not played in the preview.
- **When it acts.** Only while a play runs or is paused, not while it seeks, and only for an armed name. It goes through no device: it is a button, not a key.
- **Moves in progress.** A `MoveSprite` started before the press goes on to its end after the play has stopped, as in the game, because the move does not belong to the cutscene director; only the clock of the play is frozen.
- **Signals.** In the game, the code calls `CutsceneDirector.Signal(name)` to release a `WaitSignal`. The same bar shows one `Signal "<name>"` button for each distinct name of the `WaitSignal` actions of the cutscene, in tree order, read at each launch of a play; these buttons are there when the cutscene has such a name, even with nothing armed. A click sends the signal to the play of the preview, as the game would: it is kept until a `WaitSignal` of that name consumes it, and forgotten at the end of the play. It acts only while a play runs or is paused, not while it seeks.
- **Signals and seeking.** A seek replays the play from its start ([ADR-0138](../decisions/0138-the-cutscene-preview-pauses-steps-and-seeks-by-replay.md)) without the signals sent by the buttons: the replayed play waits at its first `WaitSignal` (until its delay, if it has one).

#### Sound

The sound button is in the playback bar, after the speed: a speaker, struck through while the sound is off; its tool tip says the state and what a click does. It is off whenever a document opens and its state is not remembered, so no preview makes a noise unless asked.

- **Durations are those of the game.** The sound actions always have an audio service: the preview owns a silent one, built on the silent backend of the engine and recreated at every start of a play. So `FadeMusic` waits for its duration whether the sound is on or off, and a seek replays exactly the course of a play.
- **When it is heard.** The audio service of the editor (the one of the sound inspector, shared with the play mode of the editor) is given to the cutscene only when the sound is on **and** the step is a normal play step: a step made while the transport is `Running` at speed x1. At any other speed no sound is given, and the status line says so; when the speed leaves x1 during a play, the audio service is given back to the editor as a pause does, so a music started at x1 does not go on outside the time of the preview. It is not given for the steps of a seek, for a frame step, nor for the zero-duration step of the first instant (see "Time 0"), which use the silent service: nothing is heard during a seek, or every sound of the path would start at once. A music started before the instant reached by a seek is not heard afterwards: use **Start** and then play. A held sound (a `PlaySound` with a `name`) follows the same rule.
- **Stop, not pause.** The preview gives the audio service of the editor back clean at every stopping point: `Pause`, **Start**, a seek that goes on from the current state, a frame step, the end of a play, turning the button off, a change of preview world, deactivating the tab and closing the document. It stops the voices owned by the preview world, stops the music, and puts the mixer back in the state captured at the start of the play. Resuming after a pause does not restart a music, nor a held sound.
- **Mixer state.** The state of the editor mixer is captured once per play, just after the previous play is cleaned, whether the sound is on or not; turning the button on never captures. A music fade writes the volume of the music bus, which is the one of the whole editor: that is why the state is put back.
- **Tab in the background.** When the tab of the document is no longer the active document, the sound is turned off, and the button goes back to the struck speaker.
- **Master bus.** If the project mutes the `Master` bus of its mixer, the sound stays inaudible even when the button is on. The diagnostics say whether the master bus is muted.

Limits of the sound:

- A music fade started during an audible play goes on acting on the music volume of the editor while the button is turned off, or during a seek or frame steps that follow, until the next stopping point, where the state is put back.
- Putting the mixer state back also cancels a mixer setting made elsewhere between the start of the play and that stopping point.
- The silent audio service writes a warning in the log for each sound it cannot play.
- Stopping the music acts on the music player shared by the editor; `StopMusic` and a `PlayMusic` with a crossfade played by a cutscene act on it too. The voices are stopped only for the preview world.
- No sample plays a sound: the sound is checked by tests with a fake audio backend, and by ear.

#### Companion cutscenes

A camera cutscene often moves no actor itself: the actors are moved by another cutscene that the game plays at the same time, on another director (ADR-0302). The binding of the cutscene in the demo world can list such cutscenes as **companions** (key `companions` of the `CutsceneBindingComponent`, ADR-0383), and the preview plays them with the opened cutscene.

- **Which.** The companions of the binding the preview already uses for the opened cutscene (see "Roles"). Each companion is played with its own binding in the same world, found by the same rule, with its roles and play parameters; without a binding it plays without roles, and a companion that declares a role is then `Invalid`. The companions of a companion's binding are not played (one level), and the status line says so.
- **Directors.** The opened cutscene stays on the director of the world. Each companion gets an extra director of the world (`WorldRuntimeSystems.CreateCutsceneDirector()`), created at every launch and released before the world is rebuilt, when the preview stops and when the document closes. All advance on the time of the world, so a `CameraShot` of the opened cutscene that follows a bone animated by a companion reads the bone of the same update.
- **Start.** `start_seconds` is the instant of the clock of the opened cutscene where the companion starts, rounded to the step: a companion is launched before the step where the clock reaches its start, give or take half a step (1/120 s). At 0, the companions are launched before the opened cutscene, in the order of the list. A positive start launches the companion at its instant, so a `RestoreTransform` of the companion goes back to the pose of that instant, as in the game. A negative start is a pre-roll: at each launch, before the opened cutscene starts, the world advances by fixed steps of 1/60 s, without sound and without counting them in the play time, until the earliest companion has played for the length of its offset; the timeline keeps its 0.
- **Transport.** Play, pause, frame steps, loop, speed and seeks act on the whole set, since everything advances with the world. Every replay from the start replays the companions from their start.
- **End.** The state, the time and the end of the preview are those of the opened cutscene. When it ends, the companions still running are stopped; a stopped companion leaves its entities in their pose of that instant, and a clip it started goes on.
- **Effects.** A companion's sounds, music, fades and its `ChangeWorld` act as in the opened cutscene. Its `ExitOnInput` is not armed: the simulated input stays the one of the opened cutscene, and the status line says that the companion's watch is not armed.
- **Failures.** A companion whose asset is missing or cannot be loaded, whose binding names an entity the world lacks, or whose play is `Invalid` or `Failed` does not stop the opened cutscene.
- **Status line.** After `Bindings: ...`, the line reads `Companions: '<name>' from <start> s, <state>` for each companion, separated by `;`: the state of its director (`Playing`, `Completed`, `Stopped` when the opened cutscene ended first, `Invalid`, `Failed`), `waiting` before its start, `not started` when the play ended before its start, `not played` when it cannot play, followed by the message of a failure.
- **Not in the timeline.** Only the opened cutscene has rows and measured durations; the companions are only named in the status line.
- **Sample.** `Projects/SkinnedAnimationSample`, `Cutscenes/ApproachCamera.cutscene`: its binding `CameraBindings` plays `Approach` as a companion; with `World camera` on, the camera follows the head of `Hero` while `Approach` walks it to `Enemy` and back.

Limits of the companions:

- The pre-roll of a negative start is made at once, at every launch, without the per-frame budget of a seek: its cost grows with the offset.
- A stopped companion is not put back: the pose of its entities depends on the instant the opened cutscene ended.
- The preview plays on the time of the editor world, while the game may play a cutscene on a game clock with fixed steps (ADR-0304). Compared with the game, the camera may be up to half a step of the game clock ahead or behind what it follows (about 33 ms at 15 steps per second), a wait or a gesture may end one game step earlier or later (about 67 ms at 15 steps per second), `damp` follows a close but not identical curve, and an action the game refuses under a stepped director is played without notice. The preview shows that the camera follows the motion; it is not a measuring tool and is not compared frame by frame with the game.

#### Limits

- Gameplay scripts are not updated in the preview (see "A live preview world"). A video played on a sprite does play.
- The transport keys (Space, arrows, Home, End, Escape) act only while the timeline has the keyboard focus (see "Resizing, snapping and keys"); they are not global shortcuts. The seek and the frame steps do not read the playback speed.
- Going back in time replays from the start, so each move backwards rebuilds the world from its asset. On a large world a drag backwards in the ruler rebuilds it at every mouse move; this cost has not been measured on a large world.
- A seek advances by fixed steps of 1/60 s (`CutscenePreviewTransport.StepSeconds`), a play by one step of the editor frame time (times the speed below x1, two such steps at x2). A duration in seconds ends on the first step at which the time it has counted reaches it, within 10⁻⁶ s ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)): a multiple of 1/60 s in a seek, the time of an editor frame in a play. The same action can therefore end at a slightly different time in a play and in a seek, by up to one step of the longer kind, and what follows it moves as much.
- The first instant (time 0) does not show the actions placed at time 0 inside a `Parallel`.
- An effect that outlives the last action (a sprite move still running) goes on after the end in the preview whatever the way the end was reached, since the world is live again.
- The cutscene that an `ExitOnInput` or a `ChangeWorld` leads to is announced, never played.
- Pausing the sound and resuming it is not offered: a pause stops it (see "Sound").
- The preview does not use the camera of the world, unless `World camera` is on, nor its virtual resolution, except for the dialogue boxes, so the framing can differ from the game.
- Editing the cutscene is disabled while a play session of the editor is running.
- The state of the editor's own world in play mode is shown in the Inspector cutscene view under "Editor play mode"; it is not the state of the preview.

## Editable properties

The fields of the selected action are the `Properties` category of the Inspector, one row per key of the file, in the order the serializer writes them. A value is committed with Enter or by leaving the field; a refused value puts the old value back and the reason is shown under the row. Text typed and not yet validated is written to the action it was typed for when the selection changes or the document is replaced. Enter writes the value again even when the text is unchanged if the field holds a format error or a load loss, so that the write clears that problem. The reset button of a row appears only on an optional number, integer, flag, enumeration, colour or vector property that holds a value (or a format error or load loss): it clears the property ("no value"). Its label is then meant to be bold (see "Limitations").

### Typed fields

| Property | Field |
|---|---|
| Number, integer, byte | Text field, limited by the bounds declared for the property (`>= 0` for durations, distances, `At.seconds` and the integer `Repeat.count`; `[0, 1]` for `PlaySound.volume`, `FadeMusic.target_volume`, `wipe_from` and `wipe_to`; `> 0` for `MoveSprite.speed` and `PlayClip.speed`; none for `MoveSprite.x`, `y`, `ShowSprite.x`, `y` and `yaw_offset_degrees`). There are no `-` and `+` buttons. A typed value outside the bounds is refused with `<key> must be at least <n>.`, `<key> must be greater than <n>.` or `<key> must be at most <n>.`. An optional number shows empty while unset; an empty text clears it. An unreadable number shows `'<text>' is not a number.` under the row. `Repeat.count` = 0 repeats without end. |
| Boolean | Check box |
| Enumeration | Drop-down list of the names, with `(none)` first when the property is nullable (`ShowSprite.blend_mode`); choosing a name writes it, `(none)` writes "no value" |
| Colour (`ShowSprite.color`, `TintSprite.color`) | Colour row with a swatch and a hex text (`#000000FF`) |
| `FadeScreen.r`, `g`, `b` | One row labelled `Color` with a colour editor: one validation writes the three bytes in one history entry (`Set the fade color`); the alpha is not edited. They belong to the colour-only form: setting them keeps the file in that form |
| `FadeScreen.from`, `to`, `layer`, `sort_order`, `wipe_edge`, `wipe_from`, `wipe_to` | The explicit form ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)): two nullable colours with their alpha, two nullable drop-down lists (`ScreenEffectLayer`, `ScreenWipeEdge`) which show `(none)` while the key is unset (picking `(none)` clears it), a nullable whole number for `sort_order` ([ADR-0391](../decisions/0391-a-views-screen-space-layers-are-drawn-in-an-explicit-order.md); empty clears it), and two nullable numbers in `[0, 1]`. Setting one of them stops `r`, `g`, `b` from being written, since a fade with `from` or `to` gives its target colour in `to`; the validator reports a file that mixes the two forms. The summary of an explicit fade reads `FadeScreen  0.5 s  #000000 → #00000000`, or `FadeScreen  0.5 s  order 150  #000000 → #00000000` with a `sort_order`, duration and order first so that a narrow tree cuts the colours, not the duration (the alpha is written when it is not 255) |
| `FadeScreen.mask`, `mask_from`, `mask_to`, `mask_softness`, `mask_invert` | A transition through a mask ([ADR-0343](../decisions/0343-screen-fades-can-reveal-through-a-mask-texture.md)), part of the explicit form: `mask` is a drop-down list of the `texture` assets of the project, written as the catalogue name (a GUID is found too), and a text field when the project has none; three nullable numbers in `[0, 1]` and a nullable flag. Emptying `mask` removes the mask, so that the save writes no `mask` key. The summary gives the duration then `mask <name>` before the colours, `FadeScreen  1 s  mask diagonal-mask  #000000 → #000000`, so that a narrow tree still shows the mask; the read-only document shows the five keys, with the default softness 0.1 and `false` when they are unset. The preview draws the mask through the overlay of the panel |
| Vector (`MoveTo.destination`, `NavigateTo.destination`, `MoveBy.offset`, and `ScrollLayer.speed`, which has two numbers) | A vector row, without bounds |
| Entity name | Drop-down list: `(none)` (writes the empty string), a `$role` for each role of the cutscene, the entity names of the preview world, then the current value marked `(missing)` if it is not there. Text box when no preview world is loaded or it has no named entity or role: type the entity name, or `$role` for a role (see "Roles") |
| Sound, sprite, screen, world, cutscene, button mapping, camera track, dialogue | Drop-down list of the assets of that type in the catalog (catalog types `sound`, `sprite`, `uiscreen`, `world`, `cutscene`, `buttonsmapping`, `dialogue`, `cameratrack` for `track`, whose value is the name of the asset and which is found by name, then by GUID), sorted by label without regard to case, with `(none)` first (the empty text, or the empty GUID for a sound) and the current value marked `(missing)` last when absent. Text box (a GUID text for `sound_asset_id`) when the catalog holds no asset of that type |
| Line of a dialogue (`ShowDialogue.line`) | Drop-down list of the lines of the asset picked in `dialogue`, sorted by id: `(none)`, each line as its id and the first 40 characters of its text, then the current value marked `(missing)` if the asset lacks it. Text box while the asset is not found |
| Joint (`PlaySound.bone`, `PlayEffect.bone`, `PlayCameraTrack.bone`, `bone` of the `CameraShot` points) | Drop-down list of the joints of the entity the action names in the preview world (ADR-0381): `(none)`, each bone by name, each attach point as `name (point)`, then the current value marked `(missing)` if the model lacks it; the value written is the name alone. Text box when the preview cannot know the joints (no preview world, entity missing, no skinned mesh or pose, a `CameraShot` point with `targets`). The cited joints are highlighted in the preview. See [world-viewport-joints-and-attach-points.md](world-viewport-joints-and-attach-points.md) |
| `PlaySound.bus_name`, `ExitOnInput.inputs`, `Event.name`, `Event.payload`, `WaitSignal.name` | Text box; the entries of `ExitOnInput.inputs` are separated by commas |
| `PlayClip.wait` | Drop-down list: `end`, `none` |
| Other strings | Text box |

An optional number, integer, flag or colour is cleared with the reset button of its row. A nullable enumeration also has its `(none)` entry, and a string has no "no value". The properties that the validator requires (`Repeat.count`, `MoveSprite.x`, `y`, `speed`, `TintSprite.color`, `duration`) are nullable in the editor: clearing one is allowed and the validator then reports it.

A label is the key with spaces and a capital: `blend_mode` reads `Blend mode`, a trailing `_seconds` becomes ` (s)` (`Fade in (s)`), and `stopping_distance` reads `Stop distance`.

The fields of each action type, in the order of the Inspector:

| Action | Fields |
|---|---|
| `Wait`, `At` | `seconds`, `random_extra_seconds` |
| `RandomChoice` | none; each of its children has a `weight` |
| `Repeat` | `count` |
| `Sequence`, `Parallel` | none (the children are the tree) |
| `Event` | `name`, `payload` |
| `WaitSignal` | `name`, `timeout_seconds` |
| `MoveTo`, `NavigateTo` | `entity`, `destination`, `stopping_distance`, `timeout_seconds` |
| `FaceEntity` | `entity`, `toward`, `seconds`, `yaw_offset_degrees` |
| `MoveRelative` | `entity`, `toward`, `stop_distance`, `stop_distance_add`, `seconds`, `keep_height` |
| `MoveBy` | `entity`, `offset`, `seconds`, `turn_degrees` |
| `RestoreTransform` | `entity`, `position`, `rotation`, `seconds` |
| `AnimateTransform` | `entity`, `axes`, `at_end`, then the **Tracks** category |
| `PlayClip` | `entity`, `clip`, `loop`, `wait`, `hold`, `speed`, `fade_seconds`, `start_seconds`, `start_seconds_add` |
| `ShowSprite` | `entity`, `sprite`, `x`, `y`, `color`, `blend_mode` |
| `HideSprite`, `PlayVideoSprite`, `StartVideoSprite` | `entity` |
| `PlayCameraTrack` | `entity`, `track`, `follow`, `bone` |
| `StartCameraTrack` | `entity`, `track` |
| `CameraShot` | `entity`, the `eye.*` rows, the `focus.*` rows, `wait` |
| `CameraShake` | `entity`, `seconds`, `position_amplitude`, `rotation_amplitude_degrees`, `frequency`, `waveform`, `seed`, `fade_in_seconds`, `half_life_seconds`, `fade_out_seconds`, `wait` |
| `SetVisible` | `entity`, `group`, `visible` |
| `FadeEntity` | `entity`, `opacity`, `seconds`, `blend`, `layering` |
| `SetParticleParameter` | `entity`, `parameter`, `value`, `duration`, `wait` |
| `TintGroup` | `group`, `color`, `amount`, `seconds`, `interpolation` |
| `PlayEffect` | `effect`, `entity`, `bone`, `offset`, `follow`, `wait` |
| `MoveSprite` | `entity`, `x`, `y`, `speed` |
| `TintSprite` | `entity`, `color`, `duration` |
| `ScrollLayer` | `entity`, `speed`, `duration` |
| `PlaySound` | `sound_asset_id`, `volume`, `bus_name`, `entity`, `bone`, `follow`, `lifetime`, `name` |
| `StopSound` | `name`, `fade_out_seconds` |
| `PlayMusic` | `sound_asset_id`, `fade_in_seconds`, `crossfade`, `lifetime` |
| `StopMusic` | `fade_out_seconds` |
| `FadeMusic` | `target_volume`, `duration_seconds` |
| `FadeScreen` | `Color` (`r`, `g`, `b`), `duration_seconds`, `blend_mode`, `from`, `to`, `layer`, `sort_order`, `wipe_edge`, `wipe_from`, `wipe_to`, `mask`, `mask_from`, `mask_to`, `mask_softness`, `mask_invert` |
| `ShowDialogue` | `box`, `text`, `dialogue`, `line`, `x`, `y`, `width`, `height`, `accepts_input`, `blocks_player`, `characters_per_second` |
| `CloseDialogue` | `box` |
| `OpenScreen`, `PlayVideo` | `target` (a screen) |
| `ChangeWorld` | `target` (a world) |
| `ExitOnInput` | `mapping`, `inputs`, `next_cutscene` |

#### Written form of references

The value written is the one the runtime reads:

| Property | Written value |
|---|---|
| `sound_asset_id` | the GUID of the sound asset |
| `sprite` | the name of the sprite in the catalog |
| `OpenScreen.target`, `PlayVideo.target` | the name of the screen asset |
| `ChangeWorld.target` | the **file name** of the world |
| `mapping`, `next_cutscene`, `dialogue` | the name of the asset |
| `line` | the id of the line in its asset |
| `entity` | the name of an entity of the world (compared by ordinal), or `$role` for a role of the cutscene |

A stored value that is not in the catalog is kept as it is, shown as `(missing)`, and never rewritten unless the user picks another one. Where the runtime accepts a name or a GUID, a stored GUID is found in the list.

### Text formats

Text boxes, and the text of a numeric field, use the invariant culture.

| Kind | Text | Example |
|---|---|---|
| Number | finite decimal number | `1.5` |
| Integer | whole number | `30` |
| Byte | whole number from `0` to `255` | `255` |
| Boolean | `true` or `false`, in any letter case | `true` |
| GUID | standard GUID text | `0f8fad5b-d9cb-469f-a165-70867728950e` |
| Colour | `r, g, b, a`, or `r, g, b` for an opaque colour; each channel a whole number from 0 to 255 | `255, 255, 255, 255` |
| Vector | `x, y, z`, three finite numbers | `5, 0.5, 0` |
| Enumeration | a defined name of the enumeration, with the case of the definition | `Additive` |
| String | any text, kept as typed (not trimmed); the empty string is accepted by the field | `orb-right` |
| List | entries separated by commas, each trimmed and none empty; an empty text is an empty list | `Submit, Cancel` |

`NaN`, `Infinity` and an overflow such as `1e40` are refused. A number is not accepted for an enumeration. A list entry cannot contain a comma.

Except for a string and a list, the text is trimmed first. An empty text sets a nullable property that is not a string back to "no value", and is refused with `<key> cannot be empty.` for a property that is not nullable. The other refusals read `<key> must be a finite number, but is '<text>'.`, `... must be an integer, but is ...`, `... must be an integer from 0 to 255, ...`, `... must be true or false, ...`, `... must be a GUID, ...`, `... must be r, g, b, a, each an integer from 0 to 255, ...`, `... must be x, y, z, each a finite number, ...`, `... must be one of <names>, ...`, `... must not hold an empty entry (entry <n>).`

## Workflow

1. Open the cutscene from the Content Browser. Read the tree in the Hierarchy and the rows of the Cutscene Timeline.
2. Select an action in the tree or click its item in the timeline. Edit its fields in the Inspector, or drag it in the timeline.
3. Add actions with `Add`, wrap or move them from the context menu, or drag them in the tree.
4. Declare roles in the Inspector cutscene view and target them in the `entity` fields; bind them in a demonstration world with a `Cutscene Binding` component.
5. Press `Play`, click in the ruler to go to a time, and read the status lines. **Start** goes back to the start.
6. Save with `File > Save` or Ctrl+S.

The [Cutscene tutorial](../tutorials/cutscene.md) replays steps 1, 2, 3, 5 and 6 on `Projects/SpriteCutsceneSample`.

### Usage

1. Open a `.cutscene` file from the Content Browser. Clicking its tab again makes it the active document, so undo and redo target its history.
2. **Hierarchy** shows one row per action: its type, then a short summary (`MoveSprite  orb-left → (-60, 35) @ 120`, `Wait  1.5 s`, `Repeat  forever` for a count of 0, `Repeat  ×3`; a missing value shows `?`, an empty name `(none)`; a `Sequence` or a `Parallel` shows `2 actions`). Select a row to edit that action.
3. **Inspector** shows the type and path of the selected action (`root_action.actions[2]`, or `(not in the cutscene)`), a `Properties` category with one row per property (a label and a field of the right kind, see "Typed fields"), then a `Messages` section: the validator messages of that action (`Error: ...`, `Warning: ...`), its format errors (`Format error: <key> - ...`) and its load losses (`Load loss: <key> - ...`), or `No validation message for this action.`. A `Sequence` or a `Parallel` shows `This action has no property of its own.`; an action of an unknown type shows `Unknown action type: it cannot be edited and a save is refused.`. Without a selection it shows the cutscene view: the asset name, the file path (`No source path.` when none), a `Roles` section (see "Roles"), a `Validation` section (one line per validator message as `<Severity>: <path> - <message>`, one per load loss as `Load loss: <path> (<key>) - ...`, or `No validation warnings or errors.`) and an `Editor play mode` section (runtime state, number of coroutines and, while an action runs, its type, entity, state and stop reason).
4. Commit a value with Enter, or by leaving the field. A check box, a drop-down list and the colour editor commit when their value changes. Each commit that changes the value is one history entry; writing the value the action already holds makes none, except for a field that holds a format error or a load loss, which Enter writes even unchanged so that the problem is cleared. A refused value puts the old value back and the reason is shown under the field. All edits are refused with `Cutscene edits are disabled during a play session.` while an editor play session runs.
5. Text typed in a field and not yet committed is committed when another action is selected, to the action it was typed for.
6. Undo and redo with the editor's global commands while the cutscene tab is active: `Edit > Undo` and `Edit > Redo`, Ctrl+Z, Ctrl+Shift+Z or Ctrl+Y. Each cutscene document has its own history, which starts empty when the asset is loaded.
7. A modified document shows ` *` after its title in the tab, and its status line reads `Modified.` (otherwise `Not modified.`) after `Validation OK.` or `N validation issue(s).`, followed by `  |  ` and the last message (the description of the last command such as `Add Wait`, `Set Wait.seconds`, `Remove Wait`, `Move Wait`, `Wrap Wait in Sequence`, `Ungroup Sequence`, `Cut Wait`, or `Undid the last change.`, `Redid the last change.`, `Saved <path>`). Save it with `File > Save` or Ctrl+S: this is the save of the project, which writes the active cutscene, then every other modified document, then the world and the project; it is refused while an editor play session runs and when no project is loaded.

### Automation

The switches are read by `EditorAutomationOptions` and acted on by `GameEditor`; the diagnostics file (`--diagnostics-out`) gets the state they produced. `--project <project.json> --open-asset <Cutscenes/name.cutscene> --keep-open --remote` opens the project and the cutscene, keeps the editor open and serves remote control ([editor-remote-control.md](editor-remote-control.md)). The real mouse drag, the keys and the audible sound are not reached by these switches.

For remote validation the editor can play the preview without any input: `--project <project.json> --open-asset <Cutscenes/name.cutscene> --cutscene-preview-play --screenshot-out <file.png> --capture-delay <seconds>`. With this switch the capture delay counts from the start of the playback, and the diagnostics file gets the preview state, the skipped actions, the name and position of each preview entity and the name of the editor's current world.

The line of each entity of the preview world, `Preview entity '<name>': x= y= z=`, also ends with `animation '<component>' time=<seconds> s` for each animated sprite of the entity (the time of its current animation) and `particles '<component>' alive=<n>` for each particle system (its living particles); an entity with neither has no such suffix. A seek list such as `--cutscene-preview-seek 1,0.5` replays from the start for the backward move, so its final values equal those of `--cutscene-preview-seek 0.5`.

Three more switches drive the transport, after the play and the edits above, one step per frame; the capture delay counts from the end of the last step:

- `--cutscene-preview-seek <seconds[,seconds...]>` goes to each time in turn, the next one starting when the previous seek has finished. Numbers use the invariant culture. A list holding an unreadable or negative value is ignored as a whole.
- `--cutscene-preview-step <n>` then advances by `n` frames, or goes back `|n|` times by one frame when `n` is negative, each step waiting for the end of the previous seek (a non-zero integer; zero, a decimal or text is ignored).
- `--cutscene-preview-stop` then stops the preview, as the **Start** button does.

Two more switches change the order or add a step:

- `--cutscene-edit-after-transport` applies the edits (`--cutscene-select-action`, `--cutscene-add-action`, see below) after the seeks, steps and stop instead of before. The automation then waits for the replay that the edit triggers to finish before the capture delay starts counting.
- `--cutscene-preview-resume` resumes the play after all other steps, as `Play` does during a pause. It acts only when the state is `Paused` at that moment; otherwise the diagnostics note it as refused. When `--cutscene-preview-stop` is also given, only the stop is applied and the diagnostics say so.

Two more switches drive the simulated input and the sound:

- `--cutscene-preview-sound` turns the sound of the document on before any play, seek, step or edit; those steps, and the capture, wait for it.
- `--cutscene-preview-input <name>` is the last step of the transport, after the resume and the edits; the capture delay counts from it. Without a play it is refused at once. With a play it waits for the preview to have made a step and for an input to be armed, for 120 editor frames at most (a seek in progress is waited for without counting), then presses the input, or is refused and noted. A name that starts with `--` is not taken for a name. With `--cutscene-preview-stop` it is ignored and the transport options line says so, as for the resume.

The diagnostics also give the screen veil (active, `rgba`, blend, fading), the armed inputs and their cutscene, the simulated input and its cutscene, the sound (button label, on or off, presence of the editor audio service, master bus muted or not, editor audio service lent since the launch) and the step count since the launch: normal play steps, other steps, and the nature of the last step. The transport options line also gives the sound and input switches and their result (`done` or `refused (...)`).

The timeline part of the diagnostics also writes the last resize (`Last resize: <seconds> s; refusal: <message>`), the last keyboard request (`Last key request: <kind>; target: <seconds> s; accepted: <True|False>; refusal: <message>`) and the last delete refusal, each `<none>` when there is nothing, then whether the playhead is a snap target now (`Playhead is a snap target: <True|False>`). The diagnostics add the transport options and the last transport step, the state, the transport mode, the seek target, the pending frame steps, the play time, the label of the `Play` / `Pause` button, the playback speed (`Preview speed: x<speed>`), the last seek requested from the timeline ruler and the number of play launches since the document opened (each successful world rebuild followed by a launch of the cutscene; `Stop` and a world that fails to load are not counted).

`--cutscene-edit-ops "<operation>;<operation>;..."` applies the structure operations, one per frame, after `--cutscene-select-action` and `--cutscene-add-action` (or after the transport steps with `--cutscene-edit-after-transport`), with the same wait. Operations are separated by `;`. A name runs to the first `:`, except for `move`, `draghover` and `addat`, whose last `:` separates the final argument; a path never contains `:` or `;`. Seconds are a finite number in the invariant culture with a decimal point (`1.6`, not `1,6` or `1.6 s`). Nothing is saved.

| Operation | Effect |
|---|---|
| `select:<path>` | Selects the action at the path |
| `add:<Type>` | Adds an action, as the `Add` button does |
| `move:<container path>:<index>` | Moves the selected action to the container; the index counts among the children **before** the move |
| `up`, `down` | Moves the selected action up or down |
| `wrap:<Type>` | Wraps the selected action in `Sequence`, `Parallel`, `Repeat`, `RandomChoice` or `At` |
| `ungroup`, `duplicate`, `delete` | As the menu entries |
| `copy`, `cut`, `paste` | Clipboard operations on the selection |
| `undo`, `redo` | The global undo and redo |
| `shortcut:<copy\|cut\|paste\|duplicate>` | Calls the method of the global shortcut; refused when the active document is not a cutscene |
| `menu` | Opens the context menu of the selection, at its row; the menu is not closed when the real mouse is far away, so a capture can show it |
| `draghover:<target path>:<before\|after\|into>` | Puts the tree in the state of a drag of the selected action over that zone of the target row, without the mouse; the marker stays for the capture |
| `place:<seconds>` | Places the selected action at that instant of the timeline, as a drag released there would; refused for an action with no main item on the timeline, such as a container, and when the value does not change |
| `addat:<Type>:<seconds>`, `addat:<Type>@<entity>:<seconds>` | As `Add here` at that instant: adds a new action of that type, in an `At`, at the end of the target `Parallel` of the selection; with `@<entity>` (`$role` or an entity name), as `Add here` on that row |
| `retarget:<entity>` | Moves the selected action to the row of that `$role` or entity, keeping its time, as a drop on that row would; refused for an action without `entity` and when nothing changes |
| `resize:<seconds>` | Writes the declared duration of the selected action, as a drag of the right edge of its bar would (in seconds, aligned on 1/60 s, at least 1/60 s), or the `speed` of a `PlayClip` that does not loop; refused when no action is selected, for an action with no declared duration and when the value does not change |
| `speed:<factor>` | Sets the playback speed of the preview, one of `0.25`, `0.5`, `1` and `2`; refused for any other value |

An unknown, malformed or refused operation is written in the diagnostics, and the following operations still run. The diagnostics give the result of each operation (`done` or `refused: <reason>`), the type held by the clipboard, the tree plan (one line per action: path, type, summary), the drag marker (dragged action, zone, reference row, container, index, marker depth, accepted or refusal) and the status line of the tree.

`--activate-panel cutscenetimeline` brings the timeline to the front. The diagnostics also give the timeline: play time in seconds and frames, playhead, total duration, transport text, number of tracks and items, one line per item (track, label, start, duration, shape, exact, estimated or measured, then its drag rule: `drag: none`, `drag: changes the At <path> (seconds ...); lowest ... s` or `drag: wraps <path> in an At (in the Parallel <path>); lowest ... s`), one line per `Parallel` with its start, the last drop and its refusal, the last row change and its refusal, the number of other selected actions and the refusal of the last group move, the selected item, and the visible and content heights of the track area with the state of the vertical bar.

Three more switches act on the document after it opens, one step per frame, and save nothing: `--cutscene-reactivate` activates the world viewport panel then the cutscene tab, as a click on the tab does; `--cutscene-select-action <path>` selects the action at a path such as `root_action.actions[1].actions[2]`; `--cutscene-add-action <Type>` then adds an action of that type. The diagnostics also give the selected action, the number of actions, the modified state, the active document and history context, and the document the tree and the Inspector are linked to.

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

While the preview of a cutscene has the keyboard focus (a click in it): Delete removes the chosen point or key; Escape ends `Add points`, else cancels a drag, else deselects the handle.

While the tree has the keyboard focus: Delete removes the selected action; Escape cancels a drag; the arrow keys, Home, End, Space and Enter belong to the tree.

While the Cutscene Timeline has the keyboard focus (it takes the focus when clicked): Space plays or pauses; Home goes to 0; End goes to the end of the timeline; Right and Left move one frame forward and back, like **Next image** and **Previous image**; Escape also stops a seek in progress; Alt+Right and Alt+Left move the selected placed clip by one frame; Delete and Backspace delete the selected actions. One press is one request, with no repeat while the key is held. These keys are not global.

The key presses themselves were not tried on a real keyboard; the global shortcuts and the operations behind the keys were read in the code, and the operations were replayed by `--cutscene-edit-ops`.

## Saving

- `File > Save` (or Ctrl+S) is the save of the project: it writes the active cutscene, every other modified document, then the world and the project. It is refused (with a warning in the log) while an editor play session runs and when no project is loaded.
- Only a modified document is written (an unmodified one answers `Already saved <path>`). A modified document shows ` *` after its title in the tab, and its status line reads `Modified.` (otherwise `Not modified.`) after `Validation OK.` or `N validation issue(s).`, followed by `  |  ` and the last message (the command that ran, such as `Add FadeScreen`, `Undid the last change.`, or `Saved Cutscenes\stagger.cutscene`).

### Save

- Saving rewrites the file in canonical form: default values are written explicitly, keys follow the order of the serializer, `name` takes the name of the asset catalog, and keys the engine does not know are dropped. The first save of a file may therefore change lines that were not edited.
- **A version 1 file is upgraded on open** ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). Its frame actions are converted in memory, as the runtime converts them, and the file is not changed. The document opens modified, and its status line adds `Upgraded from version 1 at <R> frames per second (<source>); save to write version 2.`, where the source is `the version 1 default` (60) or `declared by frames_per_second`. Undoing every edit leaves it modified. Nothing is written until the author saves; the save writes version 2 and clears the notice, and a reopened file has none. The load losses are found against the upgraded JSON, so a conversion is no loss; a frame action the upgrade could not convert is an unknown type in version 2 and refuses the save. Cutscenes read for the bindings (`CutsceneBindingSlots`) are upgraded in memory and never written. There is no bulk rewrite.
- A save writes only a modified document (an unmodified one answers `Already saved <path>`). A save never destroys data silently. It is refused when the cases below hold: the document status line then reads `Cannot save <path>: <action path> (<key>): <reason>` (the first case found, in the order of the tree: an unknown type, then a format error, then a load loss) and the same text is logged as a warning. A failed write reads `Failed to save <path>: <exception message>`. The cases are:
  - the tree holds an action of an unknown type;
  - an action still carries a format error found by the loader;
  - a *load loss* remains: a value of the file that the loader dropped or rewrote without an error (a `target` that is not a string, an entry of `actions` that is not an object, an `actions` value that is not an array, a `root_action` that is not an object). The loader's reading and the save are compared for each known key present in the file: a key that a save would write with another kind (number, string, boolean, object, array) or another value (strings compared without regard to case), or would not write, is a load loss; unknown keys and the default values a save adds are not;
  - the file about to be written would not load back cleanly: the save is simulated and re-read, and the reason then starts with `A save would write a file that loads back with a problem:`. The loader refuses an empty or blank string for `entity` (the sprite actions: `ShowSprite`, `HideSprite`, `PlayVideoSprite`, `StartVideoSprite`, `MoveSprite`, `TintSprite`), `sprite`, `mapping` and `next_cutscene`, so an empty value left in one of them refuses the save; the `entity` of `MoveTo` and `NavigateTo` and the `target` of `OpenScreen`, `PlayVideo` and `ChangeWorld` may be empty (the validator reports the latter).
- Editing the faulty field clears its error; undoing brings the error back. A faulty `actions` entry has no field: fix such a file outside the editor.
- Format errors and load losses are listed in the `Validation` section of the Inspector cutscene view (the loader's format errors come through the validator messages), and in the `Messages` section for the selected action.
- **Closing a modified cutscene asks first.** Every user close of the tab (its close button, `Close`, `Close Others` and `Close All` of the tab menu, the close of a floating window) asks "Save changes to '<name>' before closing?" in a message box titled `Close Cutscene`, with the buttons `Save`, `Don't Save` and `Cancel`. `Save` saves then closes; if the save is refused, the tab stays open and the reason is shown on the document status line and logged. `Don't Save` closes and drops the changes. `Cancel` keeps the tab. Text typed in a field of the Inspector and not yet validated is written before the question, so it counts as a change. Nothing is asked while an automation switch runs.
- The file is written by `EditorAssetWriterService.SaveAsset`. In the replay of the tutorial, the first save of `stagger.cutscene` changed `"name": "Sprite Stagger"` to `"name": "SpriteStagger"`, wrote `35` as `35.0` and added the alpha `255` to colours.
- The refusal is made by `CutsceneSaveGuard`; the load losses are found by `CutsceneLoadFidelity`, and a `roles` value of the wrong shape is one of them.
- **A save counts as a change for the preview.** After a successful write the document raises its change notification, as an edit does (`CutsceneAssetInspectorPanel`, `RaiseDocumentChanged`): the measured durations are cleared, a running play restarts from the beginning, a paused play or a seek in progress goes to the same time again and stays paused, and nothing is replayed when no play runs (see "Transport").
- A cutscene that the validator criticises (an empty container, a new action with empty required fields) can still be saved: the Inspector shows the validator messages.
- The settings of the preview (world, view) go to `<project>/.casaeditor/cutscene-preview.editor.json`; the editor writes them, the runtime never reads them. The role bindings belong to the world and are saved with it, not with the cutscene.

## Undo and redo

- Undo and redo are the global commands of the editor while the cutscene tab is active: `Edit > Undo`, `Edit > Redo` (the menu label adds the description of the entry), Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y. The history context is `EditorHistoryContextKind.Cutscene`, one per document; loading a document clears it.
- Every edit is one entry that marks the document modified: a field (`Set <Type>.<key>`; the three channels of a fade colour are one entry, `Set the fade color`), `Add <Type>`, `Remove <Type>`, `Move <Type>`, `Wrap <Type> in <Container>`, `Ungroup <Type>`, cut, paste, duplicate, a role (`Add role <name>`, `Rename role <old> to <new>`, `Remove role <name>`), a placement, a resize (`Resize <Type> to <s> s`), a row change, a group move.
- The structure commands keep the same instances of the actions: undoing an insert removes the inserted action, undoing a remove puts the same action and its load losses back at their place, undoing a wrap or an ungroup puts back the same container, so an action keeps its identity across undo and redo. Undoing a field puts the old typed value back without parsing a text, and brings back the format error and the load loss that the edit had cleared.
- All edits are refused with `Cutscene edits are disabled during a play session.` while an editor play session runs.
- Saving does not clear the history; only loading a document does.
- The remote command `history.undo` does not reach a cutscene document: it answers `No open material, particle, UI screen or entity asset panel for asset <id>.` for the id of a cutscene (replayed). The `undo` operation of `--cutscene-edit-ops` does (replayed: `Undid the last change.`, `Not modified.`).

## Limitations

- A malformed value of an action (a text where `Wait.seconds` is a number, a `destination` without `z`, a colour channel above 255, an unknown `blend_mode`) does not stop the file from opening: the field takes its default, the validator reports a format error that names the key, and the save is refused until the field is edited.
- An element of `actions` that is not an object, or a `root_action` that is not an object, is dropped by the loader without a message; the editor reports it as a load loss and refuses the save. See [D4](../audits/retrodoc-review-cutscenes.md).
- Saving a file with an action of an unknown type would rewrite that action with its `type` only. The editor refuses the save (replayed: `Cannot save Cutscenes\stagger.cutscene: root_action.actions[6] (type): the action type 'Pause' is unknown.`); a file with such an action can only be fixed outside the editor. See [D10](../audits/retrodoc-review-cutscenes.md).
- Loading `cutscene-preview.editor.json` drops without a message a key that is not a GUID and a view other than `"2D"` or `"3D"`. See [D13](../audits/retrodoc-review-cutscenes.md).
- A `NavigateTo` that fails (no agent, no path, timeout) ends the preview play as `Failed`, with the reason in the debug snapshot, but writes nothing to the log, unlike the other actions. See [D6](../audits/retrodoc-review-cutscenes.md).
- The binding of roles is the `CutsceneBindingComponent`, an editor-only datum stored in the world and loaded by the runtime, which never reads it to play anything. See [D11](../audits/retrodoc-review-cutscenes.md) and ADR-0313.
- The label of a property that holds a value is written with its bold markup visible: `[b]X[/b]` instead of `X` (capture in "Interface"). The Inspector row writes `[b]<name>[/b]` into a text block created with inline formatting off (`MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs`). This is [D21](../audits/retrodoc-review-materials-and-shaders.md) of the materials audit, in the MGUI submodule. Here it reaches every optional property that is not a string and that holds a value or a problem (`CutsceneDetailsPanel.ActionProperty<T>.CanResetToDefault` and `IsOverridden`): the optional numbers and integers (`MoveSprite.x`, `y`, `speed`, `ShowSprite.x`, `y`, `Repeat.count`, `frames`...), the colours and the optional enumerations, once they are set. A vector property built by `CutsceneActionPropertyEditor.Vector` (`destination`, `offset`) is not optional, so it has neither the reset button nor this label.
- Remote control does not reach cutscene documents: `asset.open` refuses a `.cutscene`, `history.undo` has no context for it, and `panel.list` reports `modified: false` for a modified cutscene tab (replayed).
- Not tried by hand: the real mouse drag in the tree and in the timeline, the keys on a real keyboard, the sound (turned on), the typing in the `Roles` row and in a field of the Inspector, the choice of the preview world in the list, the 3D view, the binding rows of the `Cutscene Binding` component, and a preview played to its end (it was replayed only by seeking to a time). They were read in the code only.
- The structure is edited one action at a time in the tree, with no multiple selection, and no automatic scroll or expansion during a drag: dropping on a collapsed container adds to its end, and a row out of view cannot be reached until the tree is scrolled by hand.
- No drag of a type from a palette, and no drag from one document to another. A cutscene cannot be created from the editor.
- A load loss records the path of its action as read from the file; that path is not updated when an action changes place, is inserted or is deleted, so the path shown in a save refusal can be out of date.
- The timeline cannot scroll automatically during a drag, draw a snap guide, resize by the left edge, or resize a bar narrower than 10 px. The transport keys need the timeline focus. The playback speed is not remembered between documents.
- Several actions move together on the timeline only when none of their starts depends on another of them. A group moves in time only, never to another row.
- Measured durations are those of the first occurrence of each action during the last play.
- The preview does not supply a play parameter or bind a role without a `Cutscene Binding` in the preview world, does not play the cutscene that an `ExitOnInput` or a `ChangeWorld` leads to, and skips `OpenScreen` and `PlayVideo`. Actions at time 0 inside a `Parallel` are not shown at the first instant. An effect that outlives the last action (a sprite move still running) goes on after the end.
- A seek advances by fixed steps of 1/60 s and a play by the editor frames, so a duration in seconds can end up to one step later when reached by a seek ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). The cost of a seek is proportional to the number of steps: no cap, and not measured on a large world.
- A music fade started during an audible play goes on acting on the music volume of the editor until the next stopping point, where the mixer state is put back; this also cancels a mixer setting made elsewhere in between. The silent audio service writes a warning in the log for each sound it cannot play.
- A container emptied of its children, or a new action with empty required fields, is invalid but can be saved. The editor checks that a named entity exists only in the preview world list. A click on an entity in the preview chooses the action that moves it, and fills no field.
- Quitting the editor or opening another project with a modified cutscene asks too: see [editor-message-boxes.md](editor-message-boxes.md).
- `ExitOnInput.inputs` and `PlaySound.bus_name` stay text boxes.
- Without a `Cutscene Binding` that gives it, the preview does not supply a play parameter: a cutscene whose `MoveRelative` names one is reported as `Invalid` and does not play there.
- The entity list offers the roles only when a preview world is chosen; otherwise `$role` is typed.
- The categories of the add list are a prefix, not a menu: the drop-down list cannot group.
- Long summaries in the Hierarchy panel are cut at the right edge; a horizontal scroll bar reads them.
- An action of an unknown type cannot be edited, and blocks the save.
- The preview draws no path for `MoveTo`, `MoveBy`, `MoveRelative` or `MoveSprite`, and no handle for the rotation or scale keys of an `AnimateTransform`.
- A plugin that provides viewport handles has to be recompiled: the handle contracts were split for the preview.
- In a narrow Inspector the fields of a vector show only the start of a long value (`-6` for `-6.5`).

## Screenshots

The captures were taken with the editor on a temporary copy of `Projects/SpriteCutsceneSample` (`cutscene-movement-keys.png` and `cutscene-preview-path.png`: of `Projects/WalkMeshSample`); each is listed in [../images/README.md](../images/README.md) with its commands.

| Image | Shows |
|---|---|
| [cutscenes-editor-panels.png](../images/editor/cutscenes-editor-panels.png) | `Cutscenes/stagger.cutscene` open: the Hierarchy tree, the document tab, the Inspector on a `MoveSprite` (`Entity`, `[b]X[/b]`, `[b]Y[/b]`, `[b]Speed[/b]`) and the Cutscene Timeline with its rows |
| [cutscenes-editor-menu.png](../images/editor/cutscenes-editor-menu.png) | The context menu of the `At 0.4 s` row: `Add`, `Wrap in`, `Ungroup`, `Move up`, `Move down`, `Cut`, `Copy`, `Duplicate`, `Delete` |
| [cutscenes-editor-drag.png](../images/editor/cutscenes-editor-drag.png) | The tree in the state of a drag of `Wait` over the `Parallel` row: the row is marked as a destination inside it (set without the mouse) |
| [cutscenes-editor-random.png](../images/editor/cutscenes-editor-random.png) | `Cutscenes/random.cutscene` open: a picked and a dimmed branch in the timeline, and the `Weight` of a branch in the Inspector |
| [cutscenes-editor-dialogue.png](../images/editor/cutscenes-editor-dialogue.png) | The preview paused on two dialogue boxes placed in a 320x180 design resolution, one with a live value that nothing sets, and their bars in the timeline |
| [cutscenes-editor-preview.png](../images/editor/cutscenes-editor-preview.png) | The preview paused at 1.50 s (time field `1.500`): the playhead in the timeline, two orbs and two rings drawn in the preview, and the Inspector cutscene view (`Roles`, `Validation`, `Editor play mode`) |
| [cutscene-preview-path.png](../images/editor/cutscene-preview-path.png) | The preview with the path of a `FollowPath` traced by clicks, its handles and time marks |
| [cutscene-smooth-path.png](../images/editor/cutscene-smooth-path.png) | The smooth path of `stroll.cutscene` in the 3D view, with the `Shape`, `Ease` and `Turn (s)` fields |
| [cutscene-movement-keys.png](../images/editor/cutscene-movement-keys.png) | A `FollowPath` and an `AnimateTransform` of `player`, the `points` and `position` rows of the timeline, and the key just dragged |

Not captured: the real mouse drag, the typing in a field and the state with the sound on (manual captures to take).

## Links

- Engine guide: [cutscenes.md](../engine/cutscenes.md); reference of the actions: [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md). Architecture: [cutscenes.md](../architecture/cutscenes.md).
- Tutorial: [Cutscene](../tutorials/cutscene.md). Design notes: [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md).
- Spec: [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md). Review: [retrodoc-review-cutscenes.md](../audits/retrodoc-review-cutscenes.md).
- Related editor pages: [timeline-generic.md](timeline-generic.md) (the generic timeline control), [editor-inspector.md](editor-inspector.md), [editor-remote-control.md](editor-remote-control.md), [editor-message-boxes.md](editor-message-boxes.md).
- Decisions: ADR-0134, ADR-0135, ADR-0136, ADR-0137, ADR-0138, ADR-0139, ADR-0140, ADR-0141, ADR-0142, ADR-0280, ADR-0302, ADR-0303, ADR-0310, ADR-0311, ADR-0313, ADR-0314, ADR-0315, ADR-0318, ADR-0346, ADR-0351, ADR-0381, ADR-0437, ADR-0417 (see [docs/decisions/README.md](../decisions/README.md)).

### Code

- `CasaEngine.EditorServices/Cutscenes/`: `CutsceneActionPropertyEditor` and `CutsceneActionProperty` (editable properties, typed access, text, meaning and bounds), `CutsceneEditSession` (asset and load losses), `SetCutsceneActionPropertyCommand` (undoable change), `CutsceneLoadFidelity` (load losses), `CutsceneSaveGuard` (save refusal).
- `CasaEngine.EditorServices/Cutscenes/`: also `CutsceneActionCatalog` (creatable types, categories, defaults), `CutsceneActionSummary` (one-line text), `CutsceneActionTree` (parent, index, path, insertion target), `CutsceneReferenceOptions` (choices and written value of a reference), `InsertCutsceneActionCommand` and `RemoveCutsceneActionCommand` (undoable structure edits).
- `CasaEngine.EditorServices/Cutscenes/`: also `CutsceneRoleEditing` (the add, rename and remove commands of the roles, their refusals, the `$role` entity choice and the actions that target a role), `SetCutsceneRolesCommand` (the one undoable command behind them) and `CutscenePreviewRoleReport` (the text the preview shows for an unbound role).
- `CasaEngine.EditorServices/Cutscenes/`: also `CutsceneActionDuration` (the declared durations, now fifteen types), `SetCutsceneActionTracksCommand` (the undoable edit of the tracks of an `AnimateTransform`, with `EffectTrackEditing` of `CasaEngine.EditorServices/Effects/`), `CutsceneClipDurations` (the clip duration lookup that the timeline gives to `PlayClip`) and, in `CutscenePreviewRoleReport`, the text for a missing play parameter.
- `CasaEngine.EditorServices/Cutscenes/`: also `CutscenePreviewWorldResolver`, `CutscenePreviewSettings` and `CutscenePreviewEffectHost` (preview world choice, remembered choice, reported effects).
- `CasaEngine/Framework/Cutscenes/ICutsceneEffectHost.cs`: the runtime injection point, set through `CutsceneDirector.EffectHost`.
- `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`: loads the world copy and plays the cutscene in it; it implements `ICutscenePreviewStepper` and exposes `Pause`, `Resume`, `StepFrames`, `Seek` and `Rewind`.
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`: the document panel. It owns the selection, the edit operations (`SetProperty`, `SetProperties`, `AddAction`, `DuplicateSelectedAction`, `RemoveSelectedAction`) and the `SelectionChanged` and `DocumentChanged` events.
- `CasaEngine.EditorServices/Cutscenes/CutscenePreviewDialogues.cs`: gives the boxes of the preview world the view of the preview, its time and the design resolution of the game.
- `CasaEngine.EditorServices/Cutscenes/`: also `CutscenePreviewTransport`, with `ICutscenePreviewStepper`, `CutscenePreviewTransportMode` and `CutscenePreviewStatus` (the pause, step and seek logic, testable without the editor, and `GetStatus`, which gives the state word), and `CutscenePlayTimings.Continue` (keeps the measured durations across replays).
- `CasaEngine.EditorServices/Cutscenes/`: also `CutsceneTimelineProjection` and `CutsceneTimelineLayout` (the pure projection of the tree on rows and times, and the playhead mapping `MapPlayTime`), `CutscenePlayTimings` (measured durations, mapped from the played copy back to the edited actions by `CutsceneActionTree.MapByShape`).
- `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`: `PlayElapsedSeconds`, `PlayElapsedFrames`, and the events `ActionStarted` and `ActionEnded` (`CutsceneActionNotification`); without a subscriber they do nothing.
- `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs` and `Controls/Cutscenes/CutsceneTimelineItemRenderer.cs`: the Cutscene Timeline panel (`EditorPanelIds.CutsceneTimeline`) and the drawing of its items. The preview session exposes `ElapsedSeconds`, `ElapsedFrames`, `Timings` and `TimingsVersion`.
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`: also `Roles`, `AddRole`, `RenameRole`, `RemoveRole` and `GetEntityChoices`; `CutsceneDetailsPanel` shows the role rows (`RoleRow`) in the cutscene view.
- `CasaEngine.Editor/Controls/CutsceneOutlinerPanel.cs`: the action tree in the Hierarchy panel. `CasaEngine.Editor/Controls/CutsceneDetailsPanel.cs`, with `Controls/Cutscenes/CutsceneTextCommitBinding.cs`: the typed fields in the Inspector panel. Both are registered as contextual panels for the cutscene document kind in `GameEditor`.
- `CasaEngine.EditorServices/Cutscenes/`: also `MoveCutsceneActionCommand`, `WrapCutsceneActionCommand` and `UngroupCutsceneActionCommand` (undoable structure edits, each with a static `GetRefusal`), `CutsceneClipboard` (the clipboard) and `CutsceneDropTargetResolver` (the pure calculation of the destination of a drop from the visible rows and the pointer).
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`: also `MoveAction`, `MoveSelectedActionUp`, `MoveSelectedActionDown`, `WrapSelectedAction`, `UngroupSelectedAction`, `CopySelectedAction`, `CutSelectedAction` and `PasteAction`, each with a `Get...Refusal` query that changes nothing, and the `Clipboard` property that `GameEditor` shares between documents.
- `CasaEngine/Framework/Cutscenes/AtCutsceneActionData.cs`: the `At` action (`Seconds`, `Actions`); its serialization, validation and playing are with those of the other containers in the same folder.
- `CasaEngine.EditorServices/Cutscenes/CutscenePlacement.cs`: the pure rule of what can be dragged (`Resolve`), the conversion of a drop (`ConvertDrop`, `LowestInstant`), the undoable placement and add commands (`TryCreatePlace`, `TryCreateAdd`) and the target `Parallel` of a selection (`FindTargetParallel`). `CutsceneTimelineLayout.TryGetContainerStart` gives the start of a container.
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`: also `PlaceActionAt` and `AddActionAt`, with their `GetPlaceActionRefusal` and `GetAddActionAtRefusal` queries. `CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineEditPolicy.cs`: the edit policy of the timeline (snapping to the frames and to the other items and the playhead, resize of the right edge of the bars with a declared duration, no insertion). `CasaEngine.Editor/Controls/Cutscenes/CutsceneTimelineControl.cs`: the timeline control of the panel (keyboard focus, navigation actions and the Space, Home and End keys). `CasaEngine.EditorServices/Cutscenes/CutsceneActionDuration.cs` (which property carries the duration of which action, and the undoable resize command) and `CutsceneTimelineSnap.cs` (the pure snap and its candidates, without allocation per call). `CasaEngine.Editor/CutsceneTimelineAutomationOperations.cs`: the `resize:` and `speed:` operations.
- `CasaEngine.Editor/ViewportHandles/Cutscenes/`: `CutsceneViewportHandles` (the handles of the preview), `FollowPathHandleContent` and `AnimateTransformHandleContent`. `CasaEngine.EditorServices/Cutscenes/`: `CutsceneStartPoses` (the measured start poses) and `CutsceneMovementSearch` (the action chosen by a click on an entity). `CasaEngine/Framework/Cutscenes/CutscenePath.cs`: the path of timed points that the drawing evaluates.
- `CasaEngine.Editor/Controls/CutsceneOutlinerPanel.Drag.cs` (drag and drop, Delete and Escape keys) and `CutsceneOutlinerPanel.Automation.cs` (`menu` and `draghover`); `Controls/Cutscenes/CutsceneActionMenu.cs` (the context menu, used by the tree and by `CutsceneTimelinePanel`); `CasaEngine.Editor/CutsceneEditOperation.cs` (the parsing of `--cutscene-edit-ops`).
- `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs`: the overlay that draws the screen veil (`IPostUIOverlay`), set on the preview viewport by `WorldViewportPanel.SetPostUiOverlay`. `CutscenePreviewEffectHost` also holds the armed input, the silent audio service, the audio service lent by the editor and the captured mixer state; `CutscenePreviewSession` exposes `SimulateInput`, `SetSound`, `EndedByInput` and the armed inputs; the document exposes `SimulatePreviewInput` and `SetPreviewSound`.
- History context: `EditorHistoryContextKind.Cutscene`. Save source: `EditorAssetSaveSource.CutsceneEditorPanel`.

### Next

Planned work is in [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md).
