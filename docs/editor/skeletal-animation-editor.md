# Animation clip preview editor

> **Status:** Implemented
> **Verified against:** `cc50101d0`; the direction of the root motion and the last event against `93f59cb71` with the changes that fix them; the warnings for missing asset values against `dadaad7cc` with the change that adds them; the warning for an unreadable model against `7ad7b1181` with the change that adds it; the warning for a clip that does not open (D23) against `b16bd4010` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The document of a `.skeletonAnim` asset: the clip plays on a skinned character in the standard viewport, with Mode (clip or blend with a second clip) above the view, the playback controls in the read-only Clip Timeline and the settings in the Inspector. The tool previews; it edits nothing in the asset and saves nothing.
> **Code:** `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs`, `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs`, `CasaEngine.Editor/EditorAutomationOptions.cs` (`AnimationClipBlend`), `CasaEngine.Editor/GameEditor.cs` (`TryOpenAnimationClipAsset`, `TryLoadAnimationClipAsset`, `ActivateAnimationClipDocument`, `TryApplyAutomationAnimationClipBlend`)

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

There is one tab per clip. Opening a clip that is already open activates its tab and loads the clip again (`AnimationClipPreviewPanel.LoadAsset`): the playback settings go back to their defaults (see "Editable properties") and the undo entries of the tab are dropped. No question is asked, because nothing of the tab is saved.

## Interface

The clip opens as a document tab in the central dock group, next to the **World Viewport** tab. The tab is titled with the name of the asset in the asset catalog (the file name when the clip has no name) and never shows ` *`: the title of this tab is not marked as modified (`GameEditor.GetAnimationClipDocumentTitle`).

- Central tab: a toolbar with one button, **Mode: Clip** (or **Mode: Blend**), above the viewport.
- The viewport is the standard one of the editor (ADR-0307): the editor camera, the grid, and the preview world of the tool with default lights, which have no icon and no helper. The character is framed when the tab opens, on the posed joints widened by a margin. The character cannot be moved with a gizmo. The code comment says a click selects it so that `F` frames it again; this was not driven here.
- Right side, **Inspector** tab, while the clip tab is the active document:
  - the title line, **Animation Clip Preview**, followed by the name of the clip;
  - the source line: the project-relative path of the file, then `Preview mesh: <name>` (or `<no compatible mesh>`);
  - the status line;
  - the metrics line, which shows only what the playback bar does not;
  - a search box and one category, **Playback**.
- Left side: the **Hierarchy** tab reads "No hierarchy is available for the active editor." and the **Toolbox** tab reads "No contextual tools are available for the active editor.", because no view is registered for this document kind (`GameEditor.GetOrCreateHierarchyContent`, `GetOrCreateToolboxContent`).
- Bottom, **Clip Timeline**, shown when the clip opens ([ADR-0551](../decisions/0551-a-document-shows-its-timeline-and-leaves-a-detached-one-alone.md)): the [playback bar](timeline-playback.md), then a `Duration` row and, when the clip has events, an `Events` row with one diamond per event. It is read only: nothing can be moved or deleted. Press or drag in the ruler to go to a time.

![The clip tab Soldier_Walk: the soldier in the viewport, the Mode button, the Inspector with the clip information and the Playback category, and the Clip Timeline with its playback bar](../images/editor/skeletal-animation-clip-preview.png)

## Panels

| Panel | What it shows for a clip | Code |
|---|---|---|
| Document tab (clip name) | The Mode toolbar and the viewport with the character. | `AnimationClipPreviewPanel.CreateContent` |
| Clip Timeline | The playback bar, the duration and the events of the clip, read only. | `AnimationClipTimelinePanel` |
| Inspector | Title, source, status, metrics and the **Playback** category. | `AnimationClipPreviewPanel.CreateInspectorContent`, `GameEditor.RefreshAnimationClipViews` |
| Hierarchy | The fallback text above. | `GameEditor.GetOrCreateHierarchyContent` |
| Toolbox | The fallback text above. | `GameEditor.GetOrCreateToolboxContent` |

The status line says one of the following:

| Text | When |
|---|---|
| `Blend partner: <clip>.` | A mesh was found and it has a second clip. |
| `No secondary clip available for blend preview.` | A mesh was found and it has no other clip. |
| `No compatible skinned mesh asset was found for this clip skeleton.` | No `.model` has the skeleton of the clip. |
| `Preview load failed: <message>` | An exception was raised while the clip or the mesh was acquired; it is also written to the log. |
| `Blend preview unavailable because no second clip was found on the compatible mesh.` | The blend mode was asked and there is no second clip. |
| `The 3D preview needs the editor window input, which is not available.` | The tool was built without the window input of the editor. |
| `Open a .skeletonAnim asset from the Content Browser.` | The panel exists and no clip has been loaded. |

The metrics line reads `Root Motion Δ: <value>  Last Event: <name>`; the time and the duration of the clip are in the playback bar. The root motion has three decimals and is formatted with the culture of the machine (a decimal comma in the capture). **Root Motion Δ** is the length of the root translation of the last frame; it is shown whether or not **Apply Root Motion** is ticked. **Last Event** is `<none>` until the playback passes the time of an event of the clip, a new loop turn included; it then keeps that name until another event is passed or another asset is loaded. The tool finds it from the time of the clip, because a graph raises no event (ADR-0444): a game that plays the clip as a graph receives none. As at run time, an event at time 0 is never passed, and one step longer than a whole loop can miss an event. In **Mode: Blend**, the events are those of the clip of the tab.

The partner of the blend mode is the default clip of the mesh when it differs from the opened clip, otherwise the first other clip in the clip list of the mesh (`AnimationClipPreviewPanel.ResolveBlendReferenceClip`).

## Actions

| Action | Where | Effect |
|---|---|---|
| **Start**, **Previous image**, **Play or Pause**, **Next image**, **End**, **Loop**, time and speed | Playback bar of the Clip Timeline | See [timeline-playback.md](timeline-playback.md). An image is 1/60 s. **Start** also puts the character back at its start position. A clip that does not loop pauses at its end. |
| **Mode: Clip** / **Mode: Blend** | Toolbar | Switches between playing the opened clip alone and mixing it with the blend partner. The label shows the current mode. The switch restarts the playback at time 0 and puts the character back at its start position. Disabled when the mesh has no second clip (unless the mode is already Blend). |
| Edit a **Playback** row | Inspector | See "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |

The playback bar and the mode switch are covered by tests (`AnimationClipTimelinePanelTests`) or read in the code; the starting state was seen on screen, and **Mode: Blend** after the start-up option below (see "Screenshots").

A start-up option exists for automation: `--animation-clip-blend` switches the opened clip to **Mode: Blend** once and logs `[Automation] Animation clip blend: done`, or `refused` when the mesh has no second clip. It saves nothing. Like any automation option, it makes the launch an automated one: without `--keep-open` the editor closes by itself once the launch is done (`EditorAutomationOptions.ExitAfterCapture` is true by default, `--keep-open` sets it to false) and it writes `editor-diagnostics.txt` in the project folder. The option is listed with the others in [asset-documents.md](asset-documents.md).

## Editable properties

> **PSX imitation:** the loop of a clip runs on its loop period, which can be longer than the last keyframe (the case of clips made of PSX frames, such as 18 frames keyed 0..17/30 s). Entry S14-P2 establishes the PSX origin of that data, not an imitation of the console hardware. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), entry S14-P2.

The two settings are the rows of the **Playback** category. They are settings of the preview, not data of the asset. A tab starts with the defaults each time its clip is loaded. **Loop** (on at opening) and the speed (x0.25, x0.5, x1 at opening, x2) are in the playback bar: they are not saved and not in the history. In **Mode: Blend**, the partner clip follows the time, the loop and the speed of the opened clip.

| Row label | Default | Range | History label | Effect |
|---|---|---|---|---|
| Apply Root Motion | unticked | | Set Apply Root Motion | Ticked: the character moves with the root motion of the clip, along the path and with the posture it has when the row is unticked (ADR-0495). Changing the row restarts the playback at time 0 and puts the character back at its start. |
| Blend Weight | 0.5 | slider, 0 to 1, step 0.05 | Set Blend Weight | In the blend mode: 0 shows the partner clip, 1 shows the opened clip. Enabled only in the blend mode with a partner; greyed out otherwise. |

The row labels come from `AnimationClipPreviewPanel.BuildInspectorTree`. The reset button of a row, shown when the value differs from its default, writes the default back; it is the reset button of the Inspector control, see [editor-inspector.md](editor-inspector.md). A slider drag is one history entry, as in the other Inspectors.

## Workflow

1. Open the `.skeletonAnim` from the Content Browser. The tab and the Inspector appear and the character plays the clip in a loop.
2. Read the source and status lines to check which mesh was found and which clip is the blend partner.
3. In the bar of the Clip Timeline, click **Play or Pause**, then move through the clip with **Previous image**, **Next image** or the ruler.
4. Change the speed to watch the clip slower. Turn **Loop** off to see it play once.
5. Tick **Apply Root Motion** to see the clip move the character; click **Start** to bring it back.
6. Click **Mode: Clip** to switch to **Mode: Blend**, then move **Blend Weight** between the partner (0) and the opened clip (1).
7. Use `Edit > Undo` or `Ctrl+Z` to step the settings back.

Seen on screen (see "Screenshots"): the tab opened by the start-up option, the clip playing, and the blend mode set by `--animation-clip-blend`. Steps 3 to 7 come from the code and the tests only: they were not driven on screen.

## Shortcuts

The tool has no shortcut of its own. It uses the editor-wide ones, handled in `GameEditor.Update`:

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo |
| `Ctrl+Shift+Z`, `Ctrl+Y` | Redo |

The camera of the viewport is the standard one: see [viewport-camera-controls.md](viewport-camera-controls.md).

## Saving

Not applicable: the tool writes nothing. It does not change the asset, so `GameEditor.SaveCurrentProject` has no step for the animation clip tab, and a clip tab never asks a question when it is closed or when the editor quits ([editor-message-boxes.md](editor-message-boxes.md)). `File > Save` leaves the `.skeletonAnim` file as it is.

## Undo and redo

Each setting changed in the Inspector is one entry of the editor history, in the history context of the clip tab (`DocumentInspectorHistory`, kind `AnimationClip`; see [editor-history.md](editor-history.md)). The entry stores the value before and after; undo and redo put the value back and the preview follows.

- Undoable: **Apply Root Motion** and **Blend Weight**. Writing the value the row already has records no entry.
- Not undoable: the playback bar (playing, time, **Loop**, speed), **Mode** and the camera of the viewport.
- The Edit menu shows `Undo` or `Redo` followed by the label of the entry: `Set Apply Root Motion`, `Set Blend Weight`.
- Loading the clip again (opening the same clip once more) drops the entries of the tab.
- The editor marks the `AnimationClip` context as modified after a setting changes (`EditorDirtyStateService`), but nothing displays it: the tab title is not decorated, and the clip tab asks no question when it closes. This is read in the code, not seen on screen.
- A remote `history.undo` cannot reach this history: its `context` accepts the asset id of an open material, particle, UI screen or entity panel only, and answered `not_found` for the id of the open clip (seen from the editor).

## Limitations

- **Unreadable models.** The search for a preview mesh skips a `.model` that is missing or malformed and logs one warning that names it, each time a clip is loaded. The status line still reads "No compatible skinned mesh asset was found" when no other model fits. Each time a clip is loaded, every `.model` of the catalog is read and parsed again from the disk.
- **D19.** **Time** wraps on the duration of the clip, while the playback loops on its loop period. For a clip whose period is longer than its duration, the displayed time goes back near 0 between the last keyframe and the real return to the start. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- **Missing values.** A keyframe without `value` is ignored. Any other missing field of a `.skeletonAnim` takes its default. The log gets one warning per file that names the file and the fields. A key without `time_seconds` takes 0; when it is not the first one the track constructor throws "Keyframes must be sorted", and the status line reads `Preview load failed: <message>`.
- **D10.** The clip is played as a graph, and a graph plays no morph target: the preview shows the skeleton only. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- A `.skeletonAnim` that cannot be read, or that lacks `skeleton_asset_id` or `joint_tracks`, does not open from the Content Browser: `GameEditor.TryLoadAnimationClipAsset` logs a warning with the file and the cause (**D23**, corrected), and nothing shows on screen outside the log. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- **D24.** With **Apply Root Motion** ticked, the root motion delta of a step is the difference of two sampled root poses (`AnimationController.UpdateRootMotionDelta`), and no code handles the return to the start of the loop (`AnimationClipNode.Advance` wraps the time with `%=` on the loop period). The effect on screen was not observed: `Soldier_Walk`, the clip of the replay, gives a zero delta. See [the review](../audits/retrodoc-review-skeletal-animation.md).
- The preview plays the clip alone or mixed with one partner chosen by the tool: you cannot pick the partner or the preview mesh.
- Not verified on screen: a click on **Mode** and on the buttons of the bar, a change of each Playback row, the undo and redo entries, the search box and the `F` key. `manual check missing`: a manual session should confirm them, and the direction of the move with **Apply Root Motion**, which was tested on the translation alone (`AnimationClipPreviewPanelTests`). The posture with the box ticked was seen in the editor on a copy of the sample, with a clip written for the trial (ADR-0495).

## Screenshots

Both captures were taken on a copy of `Projects/SkinnedAnimationSample`, with `--screenshot-out` (see [../images/README.md](../images/README.md)).

- `skeletal-animation-clip-preview.png` (shown above): the `Soldier_Walk` tab opened by `--open-asset`, 1600x900. The soldier is in the viewport under the **Mode: Clip** button, the Inspector shows the title, `Models\Soldier_Walk.skeletonAnim`, `Preview mesh: Soldier`, the blend partner, the metrics line and the **Playback** category, and the Clip Timeline shows its playback bar and the `Duration` row.
- `skeletal-animation-blend-mode.png`: the same tab with `--animation-clip-blend`: the button reads **Mode: Blend** and **Blend Weight** is no longer greyed out.

Not taken: a capture after a click on the bar or in the Inspector, and one of the undo menu. They are manual captures to take.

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
- ADR: [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md)
