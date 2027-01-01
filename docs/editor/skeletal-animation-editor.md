# Animation clip preview editor

> **Status:** Implemented
> **Verified against:** `cc50101d0`; the direction of the root motion and the last event against `93f59cb71` with the changes that fix them; the warnings for missing asset values against `dadaad7cc` with the change that adds them; the warning for an unreadable model against `7ad7b1181` with the change that adds it; the warning for a clip that does not open (D23) against `b16bd4010` + this change; the root motion across the loop (D24) against `9b622ac57`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.skeletonAnim` asset: the clip plays on a skinned character in the standard viewport, with Mode (clip or blend with a second clip), Root Motion and Blend Weight above the view, the playback controls in the Clip Timeline and, in the Inspector, the selected event or the clip. Of the asset, only the events can change and be saved: they are edited in the Clip Timeline.
> **Code:** `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs` (and `.Inspector.cs`), `CasaEngine.Editor/Inspector/PreviewJointProperty.cs`, `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs`, `CasaEngine.Editor/EditorAutomationOptions.cs` (`AnimationClipBlend`), `CasaEngine.Editor/GameEditor.cs` (`TryOpenAnimationClipAsset`, `TryLoadAnimationClipAsset`, `ActivateAnimationClipDocument`, `TryApplyAutomationAnimationClipBlend`)

## Objective

Look at an animation clip on a character before using it in a game. A `.skeletonAnim` asset holds the keyframes of one animation for one skeleton. The tool finds a skinned mesh of the project that uses the same skeleton, plays the clip on it, and lets you pause it, loop it, slow it down, apply its root motion, or mix it with a second clip of the same mesh. What the engine does with clips at run time is in the [skinned mesh guide](../engine/skinned-mesh-animation.md); the loop period of a clip is in [animation-clip-loop-period.md](../engine/animation-clip-loop-period.md).

## Prerequisites

- A project is open in the editor.
- A `.skeletonAnim` file of the project. The file must hold the keys `skeleton_asset_id` and `joint_tracks`; otherwise the editor does not open it (`GameEditor.TryLoadAnimationClipAsset`).
- For a character to appear: a `.model` asset in the asset catalog of the project whose skeleton is the skeleton of the clip. The tool reads every `.model` of the catalog and keeps the first one that lists the clip (as its default clip or in its clip list); without such a model it keeps the first one that has the same skeleton (`AnimationClipPreviewPanel.ResolvePreviewMeshAsset`). With none, the status line reads "No compatible skinned mesh asset was found for this clip skeleton." and no character is drawn.
- The editor imports a rigged model as a `.skeleton`, one `.skeletonAnim` per clip and a `.model` ([assets-editor.md](assets-editor.md)). `Projects/SkinnedAnimationSample` has all of them for a soldier with four clips; the [tutorial](../tutorials/skinned-character.md) uses it.

## Access

- Content Browser: open a `.skeletonAnim` file. The content browser raises its file-opened event and `GameEditor.TryOpenEditorAsset` routes the `.skeletonAnim` extension to `TryOpenAnimationClipAsset`. A file that cannot be read or lacks the two keys does not open, and the log says the file and the cause.
- Startup option: `CasaEngine.Editor.exe --project <project>.json --open-asset <path of the .skeletonAnim>`. A file that does not open is logged as a warning, "Unable to open startup asset ...".
- The remote-control command `asset.open` refuses a `.skeletonAnim`: "only material, particle, uiscreen, sound and entity assets open here" (answer seen from the editor). See [editor-remote-control.md](editor-remote-control.md).

There is one tab per clip. Opening a clip that is already open activates its tab. A clip without unsaved changes is loaded again (`AnimationClipPreviewPanel.LoadAsset`): the preview settings go back to their defaults (see "Preview settings"). A modified one keeps its changes.

## Interface

The clip opens as a document tab in the central dock group, next to the **World Viewport** tab. The tab is titled with the name of the asset in the asset catalog (the file name when the clip has no name) and shows ` *` while its events have unsaved changes (`GameEditor.GetAnimationClipDocumentTitle`).

- Central tab: a toolbar above the viewport, with the **Mode: Clip** (or **Mode: Blend**) button, the **Root Motion** check box and, in the blend mode, **Blend Weight** with its value. The toolbar wraps when it lacks room.
- The viewport is the standard one of the editor (ADR-0307): the editor camera, the grid, and the preview world of the tool with default lights, which have no icon and no helper. The character is framed when the tab opens, on the posed joints widened by a margin. The character cannot be moved with a gizmo. The code comment says a click selects it so that `F` frames it again; this was not driven here.
- Right side, **Inspector** tab, while the clip tab is the active document:
  - the title line, **Animation Clip Preview**, followed by the name of the clip;
  - the **Back to the clip** button while an event is selected, then **Save** and **Reload**;
  - the status line;
  - a search box and the rows of the selected event, or of the clip (see "The Inspector").
- Left side: the **Hierarchy** tab reads "No hierarchy is available for the active editor." and the **Toolbox** tab reads "No contextual tools are available for the active editor.", because no view is registered for this document kind (`GameEditor.GetOrCreateHierarchyContent`, `GetOrCreateToolboxContent`).
- Bottom, **Clip Timeline**, shown when the clip opens ([ADR-0551](../decisions/0551-a-document-shows-its-timeline-and-leaves-a-detached-one-alone.md)): the [playback bar](timeline-playback.md), then a `Duration` row and an `Events` row with one diamond per event (see "Events"). Press or drag in the ruler to go to a time.

![The clip tab Soldier_Walk: the soldier in the viewport, the toolbar, the Inspector with the clip information, and the Clip Timeline with its playback bar](../images/editor/skeletal-animation-clip-preview.png)

## Panels

| Panel | What it shows for a clip | Code |
|---|---|---|
| Document tab (clip name) | The toolbar (Mode, Root Motion, Blend Weight) and the viewport with the character. | `AnimationClipPreviewPanel.CreateContent` |
| Clip Timeline | The playback bar with the speaker button and **+ Event**, the duration (read only) and the events of the clip. | `AnimationClipTimelinePanel` |
| Inspector | Title, commands, status and the selected event, or the clip. | `AnimationClipPreviewPanel.CreateInspectorContent`, `GameEditor.RefreshAnimationClipViews` |
| Hierarchy | The fallback text above. | `GameEditor.GetOrCreateHierarchyContent` |
| Toolbox | The fallback text above. | `GameEditor.GetOrCreateToolboxContent` |

The status line says one of the following:

| Text | When |
|---|---|
| Nothing (the line is hidden) | A mesh was found and it has a second clip, which the **Blend clip** row names. |
| `No secondary clip available for blend preview.` | A mesh was found and it has no other clip. |
| `No compatible skinned mesh asset was found for this clip skeleton.` | No `.model` has the skeleton of the clip. |
| `Preview load failed: <message>` | An exception was raised while the clip or the mesh was acquired; it is also written to the log. |
| `Blend preview unavailable because no second clip was found on the compatible mesh.` | The blend mode was asked and there is no second clip. |
| `The 3D preview needs the editor window input, which is not available.` | The tool was built without the window input of the editor. |
| `Open a .skeletonAnim asset from the Content Browser.` | The panel exists and no clip has been loaded. |

The partner of the blend mode is the default clip of the mesh when it differs from the opened clip, otherwise the first other clip in the clip list of the mesh (`AnimationClipPreviewPanel.ResolveBlendReferenceClip`).

## Actions

| Action | Where | Effect |
|---|---|---|
| **Start**, **Previous image**, **Play or Pause**, **Next image**, **End**, **Loop**, time and speed | Playback bar of the Clip Timeline | See [timeline-playback.md](timeline-playback.md). An image is 1/60 s. **Start** also puts the character back at its start position. A clip that does not loop pauses at its end. |
| **Mode: Clip** / **Mode: Blend** | Toolbar | Switches between playing the opened clip alone and mixing it with the blend partner. The label shows the current mode. The switch restarts the playback at time 0 and puts the character back at its start position. Disabled when the mesh has no second clip (unless the mode is already Blend). |
| **Root Motion**, **Blend Weight** | Toolbar | See "Preview settings". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

## Events

The **Events** row of the Clip Timeline is always there, a clip without events included. The gestures are those of the Animation2D timeline; the **Duration** row is read only.

| Action | Gesture |
|---|---|
| Add | Double-click on the empty part of the row; right-click, `Add event at cursor` or `Add event at playhead`; **+ Event** in the bar and `Insert`, at the playhead |
| Select | Click; `Ctrl`+click adds or removes. `Escape` or a click on an empty part selects nothing |
| Move | Drag; the time and the image number follow the cursor. `Escape` cancels |
| Delete | `Delete`, `Backspace` or the menu |
| Duplicate | `Ctrl+D` at the playhead, `Ctrl` while dragging |
| Copy, paste | `Ctrl+C`, `Ctrl+V` at the playhead; in the menu, at the cursor |

- A new event is named `NewEvent` and is selected. A paste into the timeline of another clip works.
- With several events, the gestures apply to all of them and keep their distances; the first one goes to the asked time. A group stops as a block at the limits.
- A placed or moved event lands on an image of 1/60 s, attracted by the playhead and the other events within 8 pixels. It cannot go before the first image nor after the end of the clip; a time of 0 can be typed in the Inspector, and the game fires that event.
- A pasted event may name a bone that the skeleton of the clip lacks. Its other fields stay writable, the **Bone** row says which bone is missing, and saving is refused until another one is chosen. A surface that cannot be added or removed is explained under **Add surface**.
- Events at one instant cover each other: the tooltip names them all and the right-click menu offers `Select <name>` for each.
- Two events equal in everything are refused, with a message in the Inspector.

The playback bar and the mode switch are covered by tests (`AnimationClipTimelinePanelTests`) or read in the code; the starting state was seen on screen, and **Mode: Blend** after the start-up option below (see "Screenshots").

A start-up option exists for automation: `--animation-clip-blend` switches the opened clip to **Mode: Blend** once and logs `[Automation] Animation clip blend: done`, or `refused` when the mesh has no second clip. It saves nothing. Like any automation option, it makes the launch an automated one: without `--keep-open` the editor closes by itself once the launch is done (`EditorAutomationOptions.ExitAfterCapture` is true by default, `--keep-open` sets it to false) and it writes `editor-diagnostics.txt` in the project folder. The option is listed with the others in [asset-documents.md](asset-documents.md).

## The Inspector

The Inspector follows the selection of the timeline ([ADR-0557](../decisions/0557-the-events-of-a-skeletal-clip-are-edited-in-its-timeline.md)). A value being typed is written before the selection changes.

| Selection | Rows |
|---|---|
| Nothing | **Clip**, read only: File, Skeleton, Preview model, Blend clip, Loop period (only when it is longer than the duration), Root Motion Δ, Last event, and a sentence on how to add an event |
| One event | **Event** (Time, Name), **Sound** and, with a sound, **Surfaces** |
| Several events | Their number and what can be done with them |

**Back to the clip**, `Escape` in the timeline, or a click on an empty part of the timeline go back to the clip. The button and `Escape` leave the playhead where it is.

| Field | Note |
|---|---|
| Time | In seconds, between 0 and the end of the clip. At 0 the row warns that the game never fires the event. |
| Sound | A `.sound` asset. Without one, this is the only row of the category; emptying it removes the whole sound, surfaces included. |
| Volume, Follow, Group | As in the file format. |
| Bone | A list of the joints of the skeleton of the clip; `(none)` plays at the root. A stored name the skeleton lacks is shown marked `(missing)`. |
| Surfaces | **Add surface** adds an entry with a free tag (`surface`, `surface2`, ...) and the sound of the event; **Remove** removes it. |

Each written field is one entry of the history. A value the game would refuse (an empty name, two surfaces with one tag) is not written, and the reason is shown under the row.

**Root Motion Δ** is the length of the root translation of the last frame, with three decimals; it is shown whether or not **Root Motion** is ticked. **Last event** is `<none>` until the playback passes the time of an event, a new loop turn included; it then keeps that name until another event is passed or another asset is loaded. The tool finds it from the time of the clip, because a graph raises no event (ADR-0444): a game that plays the clip as a graph receives none. As at run time, an event at time 0 is passed when the playback leaves the start and when the loop starts again, and one step longer than a whole loop can miss an event. In **Mode: Blend**, the events are those of the clip of the tab.

The rows are covered by `AnimationClipEventInspectorTests`; they were not driven on screen.

## Event sounds

The speaker button of the bar turns the sounds of the events on; it is off each time a clip is loaded, and its icon and tool tip say its state. While it is on and the clip plays, the sound of each event the playback passes is heard, at each loop turn:

- on the Editor bus of the mixer, at the volume of the `.sound` times the volume of the event;
- one sound at a time: a new one stops the one playing, and when one step passes several events the last one with a sound plays;
- nothing while the preview is paused or the playhead moved, while an event is dragged, or while another document is the active one.

An event added or changed counts at once, without saving. **Play sound**, in the **Sound** rows of the Inspector, plays the default sound of the selected event, whether the speaker is on or not. The bone, **Follow**, the group and the surfaces have no effect on this preview. A `.sound` marked as streaming is not played. The sounds are given back when the clip is closed or loaded again.

Covered by `AnimationClipEventSoundPreviewTests` with a test audio backend; nothing was listened to.

## Preview settings

> **PSX imitation:** the loop of a clip runs on its loop period, which can be longer than the last keyframe (the case of clips made of PSX frames, such as 18 frames keyed 0..17/30 s). Entry S14-P2 establishes the PSX origin of that data, not an imitation of the console hardware. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S14-P2.

**Root Motion** and **Blend Weight** are view settings of the preview, not data of the asset ([ADR-0558](../decisions/0558-the-clip-preview-settings-are-view-settings-above-the-viewport.md)): they are not saved, not in the history, and they never mark the clip as modified. A tab starts with the defaults each time its clip is loaded. **Loop** (on at opening) and the speed (x0.25, x0.5, x1 at opening, x2) are in the playback bar and follow the same rule. In **Mode: Blend**, the partner clip follows the time, the loop and the speed of the opened clip.

| Setting | Default | Range | Effect |
|---|---|---|---|
| Root Motion | unticked | | Ticked: the character moves with the root motion of the clip, along the path and with the posture it has when the box is unticked (ADR-0495). Changing the box restarts the playback at time 0 and puts the character back at its start. |
| Blend Weight | 0.5 | slider, 0 to 1 | 0 shows the partner clip, 1 shows the opened clip. Shown in the blend mode only. |

## Workflow

1. Open the `.skeletonAnim` from the Content Browser. The tab and the Inspector appear and the character plays the clip in a loop.
2. Read the **Clip** rows of the Inspector to check which mesh was found and which clip is the blend partner.
3. In the bar of the Clip Timeline, click **Play or Pause**, then move through the clip with **Previous image**, **Next image** or the ruler.
4. Change the speed to watch the clip slower. Turn **Loop** off to see it play once.
5. Tick **Root Motion** to see the clip move the character; click **Start** to bring it back.
6. Click **Mode: Clip** to switch to **Mode: Blend**, then move **Blend Weight** between the partner (0) and the opened clip (1).

Seen on screen (see "Screenshots"): the tab opened by the start-up option, the clip playing, and the blend mode set by `--animation-clip-blend`. Steps 3 to 6 come from the code and the tests only: they were not driven on screen.

## Shortcuts

On the Events track of the Clip Timeline: `Insert`, `Delete` or `Backspace`, `Ctrl+D`, `Ctrl+C` and `Ctrl+V`, and `Escape` to go back to the clip (see the table of the gestures above). The keys of the playback bar are in [timeline-playback.md](timeline-playback.md). The camera of the viewport is the standard one: see [viewport-camera-controls.md](viewport-camera-controls.md).

## Saving

The clip is saved like the other documents: **Save** in its Inspector, `File > Save`, and the question asked when its tab is closed, when the editor quits or when the project changes ([editor-message-boxes.md](editor-message-boxes.md)).

- Only the `events` key of the `.skeletonAnim` is replaced. The file is read again first, so the motion and the keys the editor does not know stay, even when the file changed since it was opened ([ADR-0557](../decisions/0557-the-events-of-a-skeletal-clip-are-edited-in-its-timeline.md)).
- Every event is checked as the game loads it: a name, a sound with its asset, a volume of zero or more, a bone of the skeleton of the clip, surfaces that differ. When one is refused, nothing is written and the message names the event and the key.
- The file is the one the catalogue names at the time of the save, so a renamed asset is followed. A deleted file is not written back.
- After a save, the models open in the editor take the new events; during Play, they take them when the session ends.
- **Reload** reads the events of the file again and drops the changes of the tab and their history.
- A reimport of the model is refused while the clip is modified; it keeps the saved events.

## Undo and redo

An edit of the events is one entry of the editor history, in the context of the clip tab; undo and redo put back the events and the selection. One gesture is one entry, a group included. The preview settings, the playback bar, **Mode** and the camera are view settings and are not in the history ([ADR-0558](../decisions/0558-the-clip-preview-settings-are-view-settings-above-the-viewport.md)).

## Limitations

- **Unreadable models.** The search for a preview mesh skips a `.model` that is missing or malformed and logs one warning that names it, each time a clip is loaded. The status line still reads "No compatible skinned mesh asset was found" when no other model fits. Each time a clip is loaded, every `.model` of the catalog is read and parsed again from the disk.
- **D19.** **Time** wraps on the duration of the clip, while the playback loops on its loop period. For a clip whose period is longer than its duration, the displayed time goes back near 0 between the last keyframe and the real return to the start. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- **Missing values.** A keyframe without `value` is ignored. Any other missing field of a `.skeletonAnim` takes its default. The log gets one warning per file that names the file and the fields. A key without `time_seconds` takes 0; when it is not the first one the track constructor throws "Keyframes must be sorted", and the status line reads `Preview load failed: <message>`.
- **D10.** The clip is played as a graph, and a graph plays no morph target: the preview shows the skeleton only. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- A `.skeletonAnim` that cannot be read, or that lacks `skeleton_asset_id` or `joint_tracks`, does not open from the Content Browser: `GameEditor.TryLoadAnimationClipAsset` logs a warning with the file and the cause (**D23**, corrected), and nothing shows on screen outside the log. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- **D24 (corrected).** With **Root Motion** ticked, the move goes on across the return to the start of the loop: the clip is played as a graph, and the clip node gives the move of its clip over the time played ([ADR-0579](../decisions/0579-root-motion-of-a-looping-clip-and-events-of-the-layers.md)). Covered by tests; not observed on screen. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- The preview plays the clip alone or mixed with one partner chosen by the tool: you cannot pick the partner or the preview mesh.
- The author tried the editing of the events on 2026-12-31 on a copy of the sample: selecting, adding, moving, deleting, undo, copy and paste between clips, the speaker button, the blend mode with its two settings, saving and reopening, and the sounds in the game. Not verified on screen: the search box, the `F` key, and the direction of the move with **Root Motion**. `manual check missing`: a manual session should confirm them. The direction of that move was tested on the translation alone (`AnimationClipPreviewPanelTests`). The posture with the box ticked was seen in the editor on a copy of the sample, with a clip written for the trial (ADR-0495).

## Screenshots

Both captures were taken on a copy of `Projects/SkinnedAnimationSample`, with `--screenshot-out` (see [../images/README.md](../images/README.md)).

- `skeletal-animation-clip-preview.png` (shown above): the `Soldier_Walk` tab opened by `--open-asset`, 1600x900. The soldier is in the viewport under the toolbar, the Inspector shows the **Clip** rows, and the Clip Timeline shows its playback bar (with the speaker button and **+ Event**), the `Duration` row and the two events.
- `skeletal-animation-blend-mode.png`: the same tab with `--animation-clip-blend`: the button reads **Mode: Blend** and **Blend Weight** is shown in the toolbar.

Not taken: a capture with an event selected, or after a click on the bar or in the toolbar (no start-up option or remote command selects an event). They are manual captures to take.

## Links

- Engine guide: [skeletal-animation.md](../engine/skeletal-animation.md), [skinned-mesh-animation.md](../engine/skinned-mesh-animation.md), [animation-clip-loop-period.md](../engine/animation-clip-loop-period.md)
- Tutorial: [skinned-character.md](../tutorials/skinned-character.md)
- Asset documents and the `--animation-clip-blend` option: [asset-documents.md](asset-documents.md)
- Import of a rigged model into `.skeleton`, `.skeletonAnim` and `.model`: [assets-editor.md](assets-editor.md)
- Editor history: [editor-history.md](editor-history.md)
- Inspector control (search, reset button): [editor-inspector.md](editor-inspector.md)
- Viewport camera: [viewport-camera-controls.md](viewport-camera-controls.md)
- Remote control and start-up options: [editor-remote-control.md](editor-remote-control.md)
- Save questions on close and quit: [editor-message-boxes.md](editor-message-boxes.md)
- Architecture: [skeletal-animation.md](../architecture/skeletal-animation.md)
- Review of the skeletal animation system: [retrodoc-review-skeletal-animation.md](../audits/retrodoc-review-skeletal-animation.md)
- ADR: [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md), [ADR-0558](../decisions/0558-the-clip-preview-settings-are-view-settings-above-the-viewport.md)
