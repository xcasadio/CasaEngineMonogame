# Cutscene

> **Status:** Implemented
> **Verified against:** `512461fb2`; smooth and eased paths (ADR-0638) against `be594a370`
> **Verification:** code, editor, manual check missing
> **Summary:** Open an existing cutscene in the editor, read its action tree, change a wait, add an action, undo, play the preview, and save, on a copy of `Projects/SpriteCutsceneSample`. The steps that need typing or the mouse are written from the code and marked not replayed.
> **Code:** `Projects/SpriteCutsceneSample/Cutscenes/stagger.cutscene`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenCutsceneAsset`), `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs`, `CutsceneOutlinerPanel.cs`, `CutsceneTimelinePanel.cs`, `CasaEngine.Editor/CutsceneEditOperation.cs`, `CasaEngine.EditorServices/Cutscenes/CutsceneSaveGuard.cs`

## Final objective

A copy of `stagger.cutscene` in which the last `Wait` lasts 2 seconds and a `FadeScreen` follows it, checked in the preview and saved to the file. You also know where the roles of a cutscene are declared and bound.

## Difficulty

Beginner. About 15 minutes by hand (estimated: the tutorial was replayed by automation, not timed by a person). The start-up of the editor takes about 14 seconds on the replay machine.

## Prerequisites

- The editor and the remote tool built: `dotnet build CasaEngine.Editor.MonoGame.sln` (the executables are `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe` and `Tools/CasaEngine.Editor.Cli/bin/Debug/net9.0/casa-editor.exe`).
- Some knowledge of the editor window: [the editor workspace](../editor/editor-workspace-layouts.md).
- No gameplay code is needed: the sample has none.

## Starting project or scene

`Projects/SpriteCutsceneSample`: a project with four sprite entities and cutscenes driven by data ([README](../../Projects/SpriteCutsceneSample/README.md)). The cutscene of this tutorial, `Cutscenes/stagger.cutscene` (asset name `SpriteStagger`), shows the four sprites, runs a `Parallel` of four `At` actions (0, 0.4, 0.8 and 1.2 s) that each move one sprite, then a `Wait` of 1 s. No world starts it or binds it: it is opened in the editor, and its preview world is chosen there (step 1).

Copy the project outside the repository and work on the copy only. The editor writes in the folder it opens (settings, and the files of a save), so never open `Projects/SpriteCutsceneSample` itself:

```bash
cp -r Projects/SpriteCutsceneSample <copy>/SpriteCutsceneSample
```

## Ordered steps

`<copy>` is the folder that holds the copy. In the commands below, `CasaEngine.Editor.exe` stands for the full path above. Most steps are replayed by a start-up switch of the editor or by the remote tool, because the automation cannot click or type: the replay line of a step says which. A step with no replay line is marked "Not replayed".

1. **Start the editor on the copy and open the cutscene.** Start the editor and open the copy with `File > Open Project`, then in the Content Browser open the `Cutscenes` folder and double-click `stagger.cutscene`. A tab `SpriteStagger` opens in the centre, the Hierarchy shows the tree and the `Cutscene Timeline` tab comes to the front of the bottom group. Then, in the `Preview world` list of the document, which reads `Automatic (neutral world)`, choose `SpriteWorld.world`: `stagger` is linked to no world, so its preview starts in an empty neutral world, without the sprites it moves. The editor remembers the choice for this cutscene, in `.casaeditor/cutscene-preview.editor.json` of the project.
   Replayed with: `CasaEngine.Editor.exe --remote --keep-open --project <copy>/SpriteCutsceneSample/SpriteCutsceneSample.json --open-asset Cutscenes/stagger.cutscene`. The double-click in the Content Browser was not replayed: `--open-asset` reaches the same route (`TryOpenCutsceneAsset`). `--remote` lets the `casa-editor` tool drive the editor (it is used in step 7) and `--keep-open` stops the editor from closing by itself. No switch chooses the preview world, so the choice in the list was not replayed: before the first command, the replay wrote the file the choice writes (cutscene id, then the id of `SpriteWorld` in the asset catalog). The commands of the following steps rely on it.

   ```bash
   mkdir -p <copy>/SpriteCutsceneSample/.casaeditor
   echo '{"worlds":{"7d2f4b1e-6a93-5c08-8e51-3b9d0f27a4c6":"b13d6927-7b17-5c79-b4b9-731f1fe43f8c"}}' > <copy>/SpriteCutsceneSample/.casaeditor/cutscene-preview.editor.json
   ```

2. **Read the action tree.** In the Hierarchy, the root `Sequence` holds six actions: four `ShowSprite`, a `Parallel` of four `At` (each holds one `MoveSprite`) and a `Wait 1 s`. Click `At 0.4 s`: the Inspector shows `At`, its path `root_action.actions[4].actions[1]` and a `Seconds` field (`0.4`); the `Messages` category reads `No validation message for this action.`. In the Cutscene Timeline, each sprite has its own row; `Wait 1 s` is on the `Flow` row.
   Replayed with the same command as step 1 plus `--cutscene-select-action "root_action.actions[4].actions[1]"` (the selection by a click was not replayed). The result is the capture below.

   ![The stagger cutscene open: the tree, the At 0.4 s action selected, the timeline](../images/tutorials/cutscenes-open.png)

3. **Change a duration.** Click `Wait 1 s` in the tree, type `2` in the `Seconds` field of the Inspector and press Enter. The tree row reads `Wait 2 s`, the bar on the `Flow` row is twice as long, the tab title gets ` *` and the status line of the document reads `Modified.`. You can also drag the right edge of the bar in the timeline.
   Replayed with the command of step 1 plus `--cutscene-edit-ops "select:root_action.actions[5];resize:2"`. The operation `resize` writes the duration as a drag of the bar would (history entry `Resize Wait to 2 s`); typing in the Inspector writes the same value as `Set Wait.seconds`. The typing was not replayed.

4. **Add an action.** With `Wait 2 s` selected, choose `Screen / FadeScreen` in the drop-down list of the Hierarchy (the list starts on `Flow / Sequence`) and press `Add`. A `FadeScreen` is inserted right after the selected action, in the same parent, and selected. Its Inspector shows `Color` (`#000000FF`), `Duration (s)` (`0`) and `Blend mode` (`Opaque`), and `No validation message for this action.`. The status line reads `Validation OK. Modified. 1 wait delays an action: use Wrap in > At on that action instead.  |  Add FadeScreen`: the `Wait` of step 3 now comes before an action, and the editor says so ([Delays](../editor/cutscene-editor.md#delays-at-and-wait-for-an-end)). The tutorial keeps it that way; to follow the advice, wrap the `FadeScreen` in an `At`, give the `At` the 2 seconds of the `Wait`, then remove the `Wait` (not replayed). In the timeline a diamond appears on a new `Screen` row: a duration of 0 is an instant.
   Replayed with the command of step 1 plus `--cutscene-edit-ops "select:root_action.actions[5];resize:2;add:FadeScreen"`. Choosing in the drop-down list and pressing the button were not replayed.

   ![After the wait is set to 2 s and a FadeScreen added](../images/tutorials/cutscenes-edited.png)

5. **Undo, then redo.** Press Ctrl+Z, or `Edit > Undo`. The last change is the `FadeScreen` of step 4: it leaves the tree, which now ends with `Wait 2 s`, and the status line reads `Undid the last change.`. Then press Ctrl+Y (or Ctrl+Shift+Z), or `Edit > Redo`: the same `FadeScreen` is back after `Wait 2 s`, which the next steps need (redoing an insert puts the same action back: `InsertCutsceneActionCommand`).
   Remote replay: the suite `resize:2;undo` was replayed (command of step 1 plus `--cutscene-edit-ops "select:root_action.actions[5];resize:2;undo"`, no `add`): the undo reversed the resize, the tree read `Wait 1 s` again and the status line `Validation OK. Not modified.  |  Undid the last change.`. After the undo of the `FadeScreen` the sentence about the wait leaves the status line, and the redo brings it back (written from the code). The undo and the redo of the added `FadeScreen`, the tree after each of them and the keys were not replayed: they are written from the code. The remote command `history.undo` does not reach a cutscene document.

6. **Play the preview.** In the bar of the Cutscene Timeline, press **Play**. The four sprites move in one after the other. Click in the ruler of the Cutscene Timeline to go to a time: the preview stays paused there, and the time field of the bar reads, for example, `2.500`. **Start** goes back to the start (not replayed).
   Replayed with the command of step 1 plus `--cutscene-edit-ops "select:root_action.actions[5];resize:2;add:FadeScreen" --cutscene-preview-play --cutscene-preview-seek 2.5`. The seek stands for the click in the ruler. The sprites at 2.5 s are in place (two orbs on the upper row, two rings on the lower row), the playhead is at 2.5 s, and the tab is still marked modified. The `FadeScreen` is at 3.2 s, after the capture.

   ![The preview paused at 2.5 s](../images/tutorials/cutscenes-preview.png)

7. **Save.** Press Ctrl+S or `File > Save`. The tab loses its ` *`, and the status line reads `Not modified. 1 wait delays an action: use Wrap in > At on that action instead.  |  Saved Cutscenes\stagger.cutscene`.
   Replayed with the command of step 1 plus `--cutscene-edit-ops "select:root_action.actions[5];resize:2;add:FadeScreen"`, then `casa-editor --pid <pid of the editor> call project.save` (the answer is `"saved": true`). `<pid>` is the process id of the editor that `casa-editor targets` lists for the copy. `project.save` runs the same save as `File > Save`.
   Observed on the replay:
   - The file `<copy>/SpriteCutsceneSample/Cutscenes/stagger.cutscene` now has `"seconds": 2.0` on the `Wait` and a `FadeScreen` entry (`"r": 0, "g": 0, "b": 0, "duration_seconds": 0.0, "blend_mode": "Opaque"`).
   - The first save rewrote the whole file in canonical form: `"name"` changed from `Sprite Stagger` to `SpriteStagger` (the name of the asset catalog), numbers such as `35` became `35.0`, and colours gained an alpha of `255`. See "Saving" in [the editor guide](../editor/cutscene-editor.md).
   - `File > Save` saves the whole project: `SpriteWorld.world` was rewritten too (new keys such as `policy_source` and `tick_policy`), and `AssetInfos.json` and the project file lost their final newline. The other cutscenes, the mapping, `EndWorld.world` and `LiveWorld.world` were byte-identical.

   ![The cutscene saved](../images/tutorials/cutscenes-saved.png)

8. **Declare and bind a role.** If you followed the steps, no action is selected since step 5: the undo removed the selected `FadeScreen`, and the redo selects nothing (`CutsceneAssetInspectorPanel.RaiseDocumentChanged`). The Inspector then already shows the cutscene view with a `Roles` category. If an action is selected, right-click in the tree where there is no row, then close the menu that opens: that right click clears the selection (`CutsceneOutlinerPanel`). A left click does not clear it, and the empty area of the panel under the status line of the tree is not part of the tree: a right click there opens no menu. Type a name such as `orb` in the empty row and press `Add` (or Enter). Then, in the `entity` field of an action, choose `$orb`. A role has no entity yet: the binding is the `Cutscene Binding` component of an entity of a demonstration world (its `Roles` rows list the entity names of that world), and the preview uses the first binding of the cutscene found in the preview world.
   Not replayed: the automation cannot type in the `Roles` row, and `SpriteCutsceneSample` declares no role. The text comes from the code (`CutsceneDetailsPanel.AddRolesCategory`, `CutsceneBindingComponentEditor`). An existing example with roles and a binding is `Projects/SkinnedAnimationSample` (`Cutscenes/Approach.cutscene` and `DemoWorld.world`), which was read but not opened here.

**Moving an entity in the preview.** The steps above use no movement action. To trace one, add a `FollowPath` in the Hierarchy, choose its `entity` in the Inspector, press `Go to action start` then `Start at the entity`, turn `Add points: on` and click on the ground for each point. See [Paths in the preview](../editor/cutscene-editor.md#paths-in-the-preview). These steps were replayed on a copy of `Projects/WalkMeshSample`, not on the sample of this tutorial. To round the corners of the path and soften its start and stop, set `Shape` to `Smooth` and `Ease` to `InOut`; `Projects/WalkMeshSample/Cutscenes/stroll.cutscene` is an example.

## Editor actions

Opening a cutscene from the Content Browser, selecting a row of the Hierarchy, the `Seconds` field and the other fields of the Inspector, the drop-down list and the `Add` button of the Hierarchy, the right edge of a bar in the Cutscene Timeline, `Edit > Undo`, **Play**, **Start** and the ruler, `File > Save`, the `Roles` category of the Inspector. Their labels were found in the code and, for those visible in the captures, on the screen. See [the cutscene editor guide](../editor/cutscene-editor.md).

## Required C#

Not applicable: the sample has no gameplay code. `SpriteWorld.world` starts `Cutscenes/loop.cutscene` through its `startup_cutscene_asset_id` key; the cutscene of this tutorial is opened in the editor only.

## Expected result

After steps 3 to 7, `Cutscenes/stagger.cutscene` of the copy holds a `Wait` of 2 seconds followed by a `FadeScreen` (black, opaque, 0 s). In the preview, the four sprites reach their places, one after the other; the screen then goes black at the end of the wait (not observed: the preview was not played to its end on the replay, see "Verification method"; it follows from the `FadeScreen` of the file). The tab has no ` *`.

## Verification method

- In the editor: the Hierarchy reads `Wait 2 s` then `FadeScreen → #000000 over 0 s`, the status line of the document reads `Not modified.` followed by the sentence about the wait, and the Cutscene Timeline has a `Screen` row with a diamond at 3.2 s.
- In the file: `grep -n '"seconds": 2.0' <copy>/SpriteCutsceneSample/Cutscenes/stagger.cutscene` and `grep -n FadeScreen <copy>/SpriteCutsceneSample/Cutscenes/stagger.cutscene`.
- Against the sample: `diff Projects/SpriteCutsceneSample/Cutscenes/stagger.cutscene <copy>/SpriteCutsceneSample/Cutscenes/stagger.cutscene` shows the changes of step 7; `Projects/` is not changed.
- The preview was not played to its end on the replay: the final black screen was not seen. The `FadeScreen` of the capture sits after the paused time.

## Screenshots

All were taken with the commands of the steps on a copy of `Projects/SpriteCutsceneSample`, by the `capture.window` command of `casa-editor`; replaying the row of [../images/README.md](../images/README.md) takes the capture again.

| Image | Shows |
|---|---|
| [cutscenes-open.png](../images/tutorials/cutscenes-open.png) | The cutscene open, `At 0.4 s` selected: its `Seconds` field `0.4` in the Inspector, the rows of the timeline |
| [cutscenes-edited.png](../images/tutorials/cutscenes-edited.png) | `Wait 2 s` and a `FadeScreen` added: the tab `SpriteStagger *`, the status `Validation OK. Modified. 1 wait delays an action: use Wrap in > At on that action instead.  |  Add FadeScreen`, the `Screen` row of the timeline |
| [cutscenes-preview.png](../images/tutorials/cutscenes-preview.png) | The preview paused at 2.50 s: two orbs and two rings in place, the playhead in the timeline, the time field `2.500` |
| [cutscenes-saved.png](../images/tutorials/cutscenes-saved.png) | After the save: no ` *`, the status `Not modified.`, the sentence about the delaying wait, then `Saved Cutscenes\stagger.cutscene` |

The `[b]X[/b]` labels of the Inspector on a `MoveSprite` (see the limitations of the editor guide) are not in these captures.

## Links

- Engine guide: [cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md) and [cutscenes.md](../engine/cutscenes.md).
- Editor guide: [cutscene-editor.md](../editor/cutscene-editor.md). Architecture: [cutscenes.md](../architecture/cutscenes.md).
- Spec: [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md).
- Sample: [Projects/SpriteCutsceneSample](../../Projects/SpriteCutsceneSample/README.md).
- Review: [retrodoc-review-cutscenes.md](../audits/retrodoc-review-cutscenes.md).
