# Animation2D editor

> **Status:** Partial
> **Verified against:** `9f08ec813`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.anim2d` asset: a preview of the composed animation, an Inspector for the animation type and for the part, keyframe or event selected, a timeline panel with Play, Pause and Stop, and keyframe and event editing with undo, redo and save. Corner tracks and collision keyframes are not shown or editable.
> **Code:** `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/Animation2dTimelineControl.cs`, `CasaEngine.Editor/Controls/Animation2dTimelinePanel.cs`, `CasaEngine.Editor/Controls/Animation2dInspectorView.cs`, `CasaEngine.Editor/Controls/Animation2dTimelineEditPolicy.cs`, `CasaEngine.Editor/Controls/Animation2dTimelinePlaybackController.cs`, `CasaEngine.Editor/Controls/Timeline/TimelineControl.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`SaveAnimation2dData`), `CasaEngine.Editor/GameEditor.cs` (`TryOpenAnimation2dAsset`, `TrySaveAnimation2dDocument`)

> **Data loss:** any change made in this editor erases the collision keyframes of the animation at the next save. Do not edit an animation that has `collision_keyframes` here. See "Limitations" (D1).

The format of the `.anim2d` file and how the engine plays it are in the [engine guide](../engine/animation2d.md) and in [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md). The conceptual model that the code does not contain (sprite library, clips, interpolation modes, validation panel, later versions) is in [animation2d_editor_casaengine-design-notes.md](animation2d_editor_casaengine-design-notes.md). Decision: [ADR-0015](../decisions/0015-animation2d-editor-v1.md). Requirements of the system: [the animation2d spec](../../openspec/specs/animation2d/spec.md).

## Objective

Edit one composed 2D animation without leaving the editor. An animation is made of parts (sprites), each with a position, a rotation, a visibility, a draw order and two flips; property tracks change these values over time in seconds; events fire at a time. The tool shows the animation as the engine draws it, lists the keyframes and events on a timeline, and lets you change them.

## Prerequisites

- A project is open in the editor.
- A `.anim2d` file of the project. The file must exist, have the extension `.anim2d` and parse as JSON that `Animation2dData.Load` accepts; otherwise the editor does not open it (`Animation2dAssetInspectorPanel.TryLoadAsset`).
- The sprites that the animation references are sprite assets of the project. A sprite that cannot be loaded is logged and counted; the part is not drawn in the preview.
- Saving needs a loaded project and no running Play session (`GameEditor.SaveCurrentProject`).

## Access

- Content Browser: open a `.anim2d` file. The browser raises its file-opened event, `GameEditor.TryOpenEditorAsset` finds the route of the `.anim2d` extension and calls `TryOpenAnimation2dAsset`.
- Startup option: `CasaEngine.Editor.exe --project <project>.json --open-asset <path of the .anim2d>` takes the same route. The remote-control command `asset.open` does not open an Animation2D (`EditorRemoteAssets` accepts material, particle, uiscreen, sound and entity). See [editor-remote-control.md](editor-remote-control.md).

Opening an animation that is already open only activates its tab: the panel is loaded from the file when it is created, not on a later open (`TryOpenAnimation2dAsset`, `LoadAsset` only when `createdPanel` is true). Unsaved changes are kept, and a change of the file on disk is not read. No code of the editor reloads an open Animation2D tab from its file (`ReloadFromDisk` has no caller outside the panel).

A file that cannot be read does not open and nothing says why. See "Limitations" (D4).

## Interface

The animation opens as a document tab in the central dock group, next to **World Viewport**. The tab is titled with the name of the asset (the name of the catalog entry, else the name in the file, else the file name), followed by ` *` when the document is modified (`GameEditor.GetAnimation2dDocumentTitle`). The other panels follow the active document:

- Central tab: the preview, a front 2D view of an isolated preview world.
- Right side, **Inspector** tab: a search box, the **Animation** category, then the category of the selected part or keyframe, or **Selection** when nothing is selected.
- **Animation2D Timeline** tab: in the default layout it is a tab of the bottom group, with **Content Browser** and **Logs**, and it was not the active tab when the animation opened. Its content shows the active Animation2D document (`Animation2dTimelinePanel`).
- **Hierarchy** tab: reads "No hierarchy is available for the active editor.".

![The Animation2D document OrbPulse: the orb in the preview, the Inspector with Type Loop and the part Sprite, and the Animation2D Timeline with one lane and three keyframes](../images/editor/animation2d-editor-document.png)

The capture is the document of `OrbPulse` at time 0 with the **Animation2D Timeline** tab brought to the front. The preview shows the orb sprite. The Inspector shows **Type** = `Loop` and the category **Sprite**, the part, with its rows. The timeline shows the buttons **Play**, **Pause**, **Stop**, the text `0.000s/ 0.700s`, the text `Zoom:100 %`, a ruler graduated in seconds (0 to 14 at this width and zoom), one lane labelled `Sprite` and three diamonds at 0, 0.35 and 0.7 seconds.

## Panels

| Panel | What it shows for an animation | Code |
|---|---|---|
| Document tab (animation name) | The preview. Without a selection, gizmo or editor overlay. | `Animation2dAssetInspectorPanel.CreateContent`, `WorldViewportPanel` |
| Inspector | The **Animation** category with **Type**, then either the part of the selected lane, or the selected keyframe or event. With no selection it shows a **Selection** category that reads "Select a keyframe or a track to inspect it." ("Timeline is empty. Use Insert or right click in the timeline to add an item." with an **Add track** button when the timeline has no lane). Without an active animation it reads "No Animation2D selected.". | `CreateInspectorContent`, `Animation2dInspectorView` |
| Animation2D Timeline | **Play**, **Pause**, **Stop**, the time text, the zoom text and the timeline control. Without an active animation it reads "No Animation2D timeline available.". | `CreateTimelineContent`, `Animation2dTimelinePanel`, `Animation2dTimelineControl` |

The preview (`RebuildPreviewState`) rebuilds a composition from the animation, resolves the sprites it references, centres the animation on the middle of its bounds, and puts one entity with an `AnimatedSpriteComponent` in the preview world. The entity carries the name of the animation, or "Animation2D Preview" when the name is empty. The playback is paused until **Play**; the panel advances the time itself (`Animation2dAssetInspectorPanel.Update`), because the preview world runs under the editor-preview execution policy where the component does not advance on its own.

### Timeline lanes and items

- One lane per part, in the order of `parts`; then one lane per part id that a track or an event names but `parts` does not declare; then, if some events have no target part, one lane named by the event track name of the animation.
- Each keyframe of the tracks `Sprite`, `Position`, `Visible`, `DrawOrder`, `FlipX`, `FlipY` and `Rotation` is an instant item (a diamond). Each persisted event is an item as well. Item labels are `attachment`, `localPositionOffset`, `visible`, `flipX`, `flipY`, `rotation`, `drawOrder` for the keyframes, and the event name for an event. The tooltip of an item reads `Track:`, `Type:`, `Time:` and, for a sprite keyframe followed by another, `Duration:`.
- The `Corners` track and the `collision_keyframes` are not shown. They stay in the animation.
- The timeline starts at zoom 100 % (96 pixels per second). The zoom goes from 50 % to 500 %; the mouse wheel over the time area zooms ([timeline-generic.md](timeline-generic.md)). Items cannot be resized: all are instants. The snap is off.

## Actions

| Action | Where | Effect |
|---|---|---|
| **Play** | Timeline panel | Starts the preview. A clip that is not looping and stopped at its end restarts from 0. Enabled when the clip has a duration and is not playing. |
| **Pause** | Timeline panel | Stops the preview where it is. Enabled while playing. |
| **Stop** | Timeline panel | Stops and goes back to 0. Enabled while playing or when the time is not 0. |
| Click in the ruler | Timeline | Moves the playhead and the preview to that time (the drag in the ruler is not enabled in this timeline). |
| Click an item or a lane | Timeline | Selects it; the Inspector shows its category. A click in an empty area of a lane also moves the playhead and the preview to that time. |
| Drag an item | Timeline | Moves it in time (a keyframe dropped on another keyframe of the same track replaces it). |
| `Add at cursor`, `Add at playhead` | Right-click menu of a lane | Sub-menu with `attachment`, `localPositionOffset`, `visible`, `flipX`, `flipY`, `rotation`, `drawOrder` (a keyframe) and `custom event`, at the time of the click or at the playhead. A keyframe takes the value that the part has at that time. A custom event is named `NewEvent`. On the event lane the sub-menu offers only `custom event`. |
| `Copy <item>`, `Paste <item> at cursor`, `Delete <item>` | Right-click menu of an item | Copy, paste on a lane, delete. |
| `Add new track` | Right-click menu of a lane header | Adds a part named `Track <n>` (id `track_<n>`, visible). |
| `Delete track` | Right-click menu of a lane header | Removes the part of the lane with its tracks and events. Offered for lanes that come from parts, not for the event lane. |
| Double-click a lane header | Timeline | Renames the lane: the name of the part, or the event track name for the event lane. An empty name clears the part name. |
| **Add track** | Inspector, when the animation has no lane | Same as `Add new track`. |
| Edit a field | Inspector | Changes the value; see "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

An insert that cannot proceed, or an identical event at the same time, is refused with a message of the panel; see "Limitations" (the message is not shown).

## Editable properties

Every row is one entry of the editor history; the history label is the text that follows `Undo` or `Redo` in the Edit menu (see "Undo and redo"). The panel sets no range on any row except **Time** (minimum 0).

| Category | Row label | History label | Type |
|---|---|---|---|
| Animation | Type | Update animation type | list: `Once`, `PingPong`, `Loop` |
| Part (title = lane label) | Name | Update part name | text, trimmed |
| | Sprite | Update part sprite | sprite asset selector |
| | Position X, Position Y | Update part X position, Update part Y position | float |
| | Rotation | Update part rotation | float |
| | Draw Order | Update part draw order | integer |
| | Visible, Flip X, Flip Y | Update part visibility, Update part flip X, Update part flip Y | check box |
| Keyframe (title = `<lane> / <property>`) | Time | Update timeline item time | float, minimum 0 |
| | Sprite (track `Sprite`) | Update timeline item sprite | sprite asset selector |
| | Pos X, Pos Y (track `Position`) | Update position X, Update position Y | float |
| | Value (tracks `Visible`, `FlipX`, `FlipY`) | Update Visible value, Update FlipX value, Update FlipY value | check box |
| | Value (track `DrawOrder`) | Update draw order | integer |
| | Value (track `Rotation`) | Update rotation | float |
| Event (title = `<lane> / <event name>`) | Time | Update timeline item time | float, minimum 0 |
| | Type | Update event type | text (the event name) |
| | Sprite (only for `changeSprite` and `attachment`) | Update timeline item sprite | sprite asset selector |

The **Type** list shows every value of `AnimationType`, in declaration order (`InspectorEnumEditor`, which lists the declared values). `PingPong` is offered but plays as `Once`; see "Limitations" (D10). The part category starts with a dimmed line holding the part id, and ends with a dimmed line `index=<n>`. The unit of **Rotation** and the other fields of a part are those of the format ([composed format](../engine/animation2d-composed-format-v1.md)).

A new animation entry takes these values: a keyframe, the value that the part has at its time; a track, the name `Track <n>`; an event, the name `NewEvent`.

The keyframes that the editor changes are sorted by time again. A file written by another tool is not checked; see "Limitations" (D6).

## Workflow

1. Open the `.anim2d` from the Content Browser. The tab and the Inspector appear; bring the **Animation2D Timeline** tab to the front.
2. Read the preview and the lanes. Click a diamond: the Inspector shows its time and value.
3. Click **Play** to watch the clip, **Stop** to go back to 0. Click in the ruler to look at one instant.
4. Change **Type** in the Inspector, or a value of the part or of the selected keyframe.
5. Right-click a lane, choose `Add at playhead`, then a property, to add a keyframe at the playhead. Drag it, or set its **Time** in the Inspector.
6. Use `Edit > Undo` or `Ctrl+Z` to step back.
7. Save with `File > Save` or `Ctrl+S`. The ` *` leaves the tab title.

Only the opened document was seen on the screen (see "Screenshots"), opened by the startup option. Every other step comes from the code only: the editor remote control does not click, and no click was sent by another means.

## Shortcuts

The timeline control handles these keys when it has the keyboard focus (`TimelineControl.HandleShortcut`):

| Shortcut | Action |
|---|---|
| `Insert` | Inserts an item on the selected lane at the playhead. The property is that of the selected keyframe, else that of the first track of the part, else `Sprite`. |
| `Delete`, `Backspace` | Deletes the selected item. |
| `Ctrl+C`, `Ctrl+V` | Copies the selected item; pastes on the selected lane at the playhead. |
| `Ctrl+D` | Duplicates the selected item at the playhead. |
| `Escape` | Clears the item selection. |

The editor-wide shortcuts are handled in `GameEditor.Update`, ignored while the editor shell captures the keyboard (for example while a text field is being typed in): `Ctrl+Z` undo, `Ctrl+Shift+Z` and `Ctrl+Y` redo, `Ctrl+S` the same as `File > Save`. `Ctrl+C`, `Ctrl+D` and `Ctrl+V` also reach editor-wide handlers, which have a branch for cutscene and screen documents and none for an Animation2D.

## Saving

`File > Save` and `Ctrl+S` run `GameEditor.SaveCurrentProject`. It saves the active document if it is an Animation2D (`SaveSelectedAnimation2dInspector`), then every modified document, Animation2D ones included (`SaveDirtyAnimation2dInspectors`), then the project and the asset catalog. There is no per-animation save command in the menu.

`TrySaveAnimation2dDocument` writes only a modified document; it then calls `TrySaveLoadedAsset` with `force`, which writes the file through `EditorAssetWriterService.SaveAsset` at the path it was opened from, using `EditorAssetJsonSerializer.SaveAnimation2dData`. That serializer writes `animation_type`, `event_track_name`, `parts`, `tracks` and `events` (omitted when empty), never an event named `restart`, and `collision_keyframes` when the in-memory list is not empty. The file is rewritten in this form, so its keys and their order can differ from a hand-written file. Then the document is marked saved, the ` *` leaves the title, and `Animation2D asset saved: <path>` is logged. A failed write is logged and warned; the document stays modified.

A modified tab asks "Save changes to '<name>' before closing?" (title `Close Animation2D`) when closed, and the animation is listed in the question asked when the editor quits or another project is opened. See [editor-message-boxes.md](editor-message-boxes.md).

A save of a sprite that the animation uses refreshes the preview of every open Animation2D that references it (`GameEditor.RefreshAnimation2dPreviewPanelsForSavedSprite`). A save of the animation itself triggers no reload: `GameEditor.OnEditorAssetSaved` has branches for sprites, particles, audio mixers and materials, and none for `.anim2d`. Whether an open world shows the saved animation without being reloaded was not driven.

## Undo and redo

Each change is one entry of the editor history, in the context of the tab (`EditorHistoryContextKind.Animation2d`; see [editor-history.md](editor-history.md)). The entry stores a snapshot of the animation before and after the change (the animation as JSON, the preview time, the selected lane and the selected item). Undo and redo load the animation again from the snapshot, rebuild the preview and the Inspector, and select the same item. A change that leaves the snapshots identical records no entry.

- Undoable: every row of "Editable properties", and every timeline operation of "Actions" (insert, add, paste, duplicate, move, delete, rename, add and delete track).
- Not undoable: the playback and the zoom. Copy only fills the clipboard of the panel.
- The Edit menu shows `Undo` or `Redo` followed by the history label (`GameEditor.BuildHistoryMenuLabel`), for example `Undo Update animation type`.
- A change recorded by the history does not raise the own flag of the panel: the ` *` follows the history and its save point.
- The remote command `history.undo` is documented for the world and for material, particle, UI screen and entity panels. It was not tried on this document.

## Limitations

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the `Corners` track draws a part as a free four-vertex textured quad, POLY_FT4, of the GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S16.

- **Any change erases the collision keyframes (D1, blocking).** After the first change recorded by the history, the animation in memory is reloaded from a snapshot (`ApplyHistorySnapshot`), and the snapshot (`SerializeAnimationData`) has no `collision_keyframes`. The next save writes the file without them. 63 of the 64 `.anim2d` files of `Projects/RPGDemo` have a non-empty `collision_keyframes` (counted with `jq`), so they are exposed to it. Established by reading the code; not run on a file that has collision keyframes. See [the review](../audits/retrodoc-review-animation2d.md).
- **The `Corners` track and the collision keyframes are not editable and not shown.** The `Corners` track is kept by the snapshot and the save; it exists only through an import ([ADR-0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md)).
- **The status line is not shown.** The panel builds a text for its messages (`SetStatus`: "Saved <path>", "Unsaved changes kept for <path>", "An identical event already exists at this time.", "Select a track lane to choose the target part for the new keyframe.", the count of unresolved sprites) but never puts it in a panel; no message of this kind appears on screen (D23). See [the review](../audits/retrodoc-review-animation2d.md).
- **A file that cannot be read does not open, and nothing says why (D4).** `TryLoadAsset` catches every exception. See [the review](../audits/retrodoc-review-animation2d.md).
- **`PingPong` is offered and plays as `Once` (D10).** See [the review](../audits/retrodoc-review-animation2d.md).
- **A `Once` clip is stopped by the preview when its time reaches the duration (D2, X1).** The runtime sampler declares it finished only at a later update; the preview is not the runtime in this. See [the review](../audits/retrodoc-review-animation2d.md).
- **At the end of a `Loop` clip the playhead shows the last keyframes (D15).** A click in the ruler at the duration seeks the sampler, which keeps the end state until the next update. See [the review](../audits/retrodoc-review-animation2d.md).
- **An event at 0 s never fires (D14).** The timeline lets you insert one at 0. See [the review](../audits/retrodoc-review-animation2d.md).
- **A `lane_id` of a track that differs from its part id is lost at the first save (D12).** The editor creates tracks with the part id as `lane_id`, so only a file written elsewhere is concerned. See [the review](../audits/retrodoc-review-animation2d.md).
- **Keyframes out of order in a file are not detected (D6).** See [the review](../audits/retrodoc-review-animation2d.md).
- **A part without a resolved sprite logs an error at every frame (D3).** A part whose sprite id is empty, or whose sprite failed to load, makes the preview log at each draw. See [the review](../audits/retrodoc-review-animation2d.md).
- **Two texts of the timeline panel are rebuilt at every update (D18)**: the time text and the zoom text. See [the review](../audits/retrodoc-review-animation2d.md).
- **The validation messages are never shown.** `BuildValidationMessages` has no caller, and neither have `SaveLoadedAsset`, `ReloadLoadedAsset` and `AddAnimationEvent` (D24); the design notes keep the idea. See [the review](../audits/retrodoc-review-animation2d.md).
- Not checked: every mouse and keyboard operation of this document (selection, drag, menus, **Play**, **Insert**, the Inspector fields, `File > Save`, undo and redo), the effect of the shortcuts `Ctrl+C`, `Ctrl+D` and `Ctrl+V` when the timeline has the focus, and the preview of a sprite that cannot be loaded.
- `manual check missing`: a manual session should confirm the operations above on a copy of a sample, and the D1 loss on a copy of an animation that has collision keyframes.

## Screenshots

- `animation2d-editor-document.png`: the document of `OrbPulse` from `Projects/SpriteCutsceneSample`, with the **Animation2D Timeline** tab brought to the front (shown above). The timeline panel is short in this layout: the lane header and the diamonds are readable, and nothing below the first lane shows.

No screenshot shows a keyframe or an event selected in the Inspector, a context menu, or the preview during playback: the remote control does not click and does not reach a context menu. These are manual captures to do.

## Links

- Engine guide: [animation2d.md](../engine/animation2d.md); format: [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md)
- Architecture: [animation2d.md](../architecture/animation2d.md)
- Tutorial: [animation2d.md](../tutorials/animation2d.md)
- Design notes: [animation2d_editor_casaengine-design-notes.md](animation2d_editor_casaengine-design-notes.md)
- Generic timeline control: [timeline-generic.md](timeline-generic.md)
- Editor history: [editor-history.md](editor-history.md)
- Inspector control: [editor-inspector.md](editor-inspector.md)
- Save questions on close, quit and project change: [editor-message-boxes.md](editor-message-boxes.md)
- Remote control and startup options: [editor-remote-control.md](editor-remote-control.md)
- Sprite documents: [sprites-editor.md](sprites-editor.md)
- Spec: [animation2d](../../openspec/specs/animation2d/spec.md)
- Review of the system: [retrodoc-review-animation2d.md](../audits/retrodoc-review-animation2d.md)
- ADR: [ADR-0015](../decisions/0015-animation2d-editor-v1.md), [ADR-0069](../decisions/0069-anim2d-corner-track-draws-a-part-as-a-free-psx-quad.md), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md)
- Tests: `CasaEngine.Tests/Editor/Inspector/Animation2dInspectorPanelTests.cs`, `CasaEngine.Tests/Editor/TimelineEditingTests.cs`, `CasaEngine.Tests/EditorServices/Animation2dCornerTrackSerializationTests.cs`, `CasaEngine.Tests/Animation/`
