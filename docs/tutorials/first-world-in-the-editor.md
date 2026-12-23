# First world in the editor

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** Open a copy of `EmptyProject` in the editor, add an entity, rename it, give it a visible component, move it, undo and redo, save, and read what the save wrote in the world file. The steps were replayed through the remote control on a temporary copy; the pointer gestures are marked as not replayed.
> **Code:** `CasaEngine.Editor/Controls/EntitiesPanel.cs`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Editor/Controls/ComponentEditors/TransformComponentEditor.cs`, `CasaEngine.Editor/Runtime/EditorWorldOperations.cs`, `CasaEngine.Editor/GameEditor.cs` (`SaveCurrentProject`), `CasaEngine.EditorServices/EditorProjectAuthoringService.cs`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`

## Final objective

You have a world with one entity named `Crate` that shows an arrow at the position 3, 0, 1, saved in `DefaultWorld.world`, and you know what the file holds and what the save also changed.

## Difficulty

Beginner, about 15 minutes.

## Prerequisites

- The editor built: `dotnet build CasaEngine.Editor.MonoGame.sln`, output `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe`. The command-line tool `casa-editor` (`Tools/CasaEngine.Editor.Cli`) is only needed to replay the steps by remote control.
- Nothing else: no C#. For the meaning of each panel, read [the world editing guide](../editor/world-editing.md).
- Two gestures of the editor lose work, and the steps below avoid them. Do not hold the Delete key in the viewport (D4). Do not use Ctrl+D, Ctrl+X or Ctrl+V on the world: they act on a UI screen, not on entities (D9). Both are in [the review](../audits/retrodoc-review-world-editing.md).

## Starting project or scene

Work on a copy of `Projects/EmptyProject`, outside the repository, so that the sample is not modified. It holds `empty.json` (the project file), `AssetInfos.json` and `DefaultWorld.world`, a world with an empty `entity_references` list:

```text
cp -r Projects/EmptyProject "$TEMP/retrodoc-world-editing/EmptyProject"
```

Replayed.

## Ordered steps

1. Start the editor on the copy: `CasaEngine.Editor.exe --remote --project "<copy>/empty.json"`. Without `--remote` the remote commands of the replay do not work; a person following the tutorial by hand can leave it out. Replayed (with `--remote`). The window opens with the panels `Hierarchy`, `Toolbox`, `World Viewport`, `Inspector`, `Content Browser` and `Logs`; the Hierarchy shows the row `DefaultWorld` and the line `0 entities`, and the Inspector reads `Select an entity or the world to inspect its properties.`

   ![The empty world](../images/tutorials/world-editing-empty-world.png)

   This picture was taken at the end of the replay, after undoing everything, so its tab reads `World Viewport *`. At the start the tab has no star.

2. Add an entity. In the Hierarchy, click the row `DefaultWorld` first, then the first button of the Hierarchy toolbar (the one with the plus on a page). The row `DefaultWorld` matters: with an entity selected, the button creates a child, and a child is not saved (D5). Not replayed with the pointer: the replay called the remote command `entity.create` with the name `Entity`, which makes the same entry. The entity `Entity` appears in the Hierarchy and the tab becomes `World Viewport *`.
3. Rename it. Right-click the line `Entity`, choose `Rename`, type `Crate` in the `Name` box, click `OK`. Not replayed with the pointer: the replay called `entity.rename`, which answered `changed: true`. The Hierarchy shows `Crate`.
4. Give it a component you can see. Select `Crate`, click the add-component button to the right of the name box of the Inspector, choose `Arrow` in the list `Add Component`, click `Add`. Not replayed with the pointer: the replay called `component.add` with the type `Arrow`, which answered `placement: root`. The component tree of the Inspector shows `Arrow` and, under it, `Sub Mesh [Root]`; the viewport shows a dark arrow at the origin with the move gizmo on it. The `Arrow` component draws a generated model and needs no asset, which is why this tutorial uses it. Replayed through `component.add`.

   ![Crate with its Arrow component: Hierarchy, viewport with the gizmo, Inspector](../images/editor/world-editing-main-window.png)

5. Move it. Click `Arrow` in the component tree, then in the `Transform` category type 3, 0 and 1 in the three boxes of `Position`; or drag a handle of the gizmo. Do not type in the `Rotation` boxes: they write a rotation other than the one shown (D26 of [the review](../audits/retrodoc-review-world-editing.md)). Not replayed with the pointer: the replay called `property.set` on the property `LocalPosition` with `[3, 0, 1]`, which answered `changed: true`. Typed by hand, each box makes its own history entry, so that step makes two (`Edit Arrow Position`, for the first and for the third box; a box typed with the value it already shows makes none). The arrow moves, and the Inspector shows 3, 0, 1. The `Rotation` row shows values that are not zero (the boxes start with `1.`) although the saved rotation is the identity (step 8); the code comment of the row says the angles read back from the identity are not zero, and typing in those boxes would turn the entity (D26). Replayed through `property.set`.

   ![The arrow moved to 3, 0, 1 after the redo of step 6](../images/tutorials/world-editing-moved.png)

6. Undo and redo. Press Enter after the last value, so that the box commits it. If you typed the position by hand, press Ctrl+Z twice, or use `Edit > Undo` twice: one undo only takes back the last box, and `Position` then reads 3, 0, 0; after the second one the arrow is back at the origin and `Position` reads 0, 0, 0. Press Ctrl+Y as many times: it comes back. After Enter the box keeps the keyboard, and the editor ignores Ctrl+Z, Ctrl+Y and Ctrl+S while an editable text box has the focus (`GameEditor.IsEditorShellCapturingKeyboard` reads `ShouldCaptureGameplayInput`): click in the World Viewport before the shortcuts, or use the `Edit` and `File` menu entries, which also release the focus. This comes from the code and was not tried with the keyboard in the editor. Not replayed with the keyboard: the replay called `history.undo`, which answered `Edit Arrow LocalPosition`, then `history.redo`, which answered the same. The replay set the position with one `property.set`, hence one entry, named `Edit Arrow LocalPosition`. The history keeps one entry per edit, named by what it did: here `Add Entity`, `Rename Entity`, `Add Component` and, from the replay, `Edit Arrow LocalPosition` (by hand: `Edit Arrow Position`, twice). Replayed through the remote commands.

   ![After the undo: the arrow is back at the origin](../images/tutorials/world-editing-undone.png)

7. Save. Use `File > Save` or Ctrl+S. The star leaves the tab. Not replayed with the menu: the replay called `project.save`, which answered `saved: true`; `editor.status` went from `unsaved_changes: true` to `false`, and the log got `Project saved: <copy>/empty.json`. Replayed through `project.save`.

   ![After the save: the tab has no star](../images/tutorials/world-editing-saved.png)

8. Look at what changed on disk. Compare the copy with the sample (`diff Projects/EmptyProject/DefaultWorld.world "<copy>/DefaultWorld.world"`). The entity is written in `entity_references`:

   ```json
   "entity_references": [
     {
       "asset_id": "00000000-0000-0000-0000-000000000000",
       "entity": {
         "id": "cf4661af-eae2-4ac2-a373-f63643214fa3",
         "name": "Crate",
         "root_component": {
           "type": "ArrowComponent",
           "local_transform": { "position": { "x": 3.0, "y": 0.0, "z": 1.0 }, "rotation": { "x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0 } },
           "children_component": []
         },
         "components": []
       }
     }
   ]
   ```

   The excerpt keeps the keys that matter; the file also has the policy keys, the scale and the shadow flags of the entity. `asset_id` is all zeros because the entity is written inline, not as a reference to a `.entity` asset. The `Sub Mesh` child that the tree shows is not in the file (`children_component` is empty): the `Arrow` component builds it again when it loads. Replayed.

9. Notice the other changes of the save. On the replay the same save also rewrote the rest of the world file and two other files of the copy, none of them touched by hand:

   - `DefaultWorld.world`: new keys after `script_class_name`: `space_policy`, `player_startup_settings_asset_id`, `gameplay_mode_asset_id` and the whole `environment` block (about 100 lines); the key `game_mode_asset_id` of the sample is gone.
   - `AssetInfos.json`: the entry of the world gained `name` and `asset_type`.
   - `empty.json`: the keys were reordered, `VSyncEnabled` appeared and `ExternalToolsDirectory`, already in the sample, moved to the place the new writer puts it, and the key `ProjectFileOpened`, which held a path of the author's machine in the sample, is no longer written.

   Replayed (read from the files).

10. Check the file by loading it again. The remote command `world.open` with `DefaultWorld.world` reloaded the world: `world.entities` listed `Crate` with the components `Arrow` (root) and `Sub Mesh` (child). Replayed through `world.open`; a person can instead close the editor and start it again on the copy.
11. Close the editor. If the world is modified, the editor asks `Save changes to the modified documents before quitting?` with the list of documents. Not replayed.

Steps replayed by another means than the one written: steps 2, 3, 4, 5, 6, 7 and 10 used the remote control (`entity.create`, `entity.rename`, `component.add`, `property.set`, `history.undo`, `history.redo`, `project.save`, `world.open`); every click, key and dialog of the text was read from the code, not performed.

## Editor actions

Used here: the world row and the toolbar of the Hierarchy, `Rename` and its dialog, the add-component button and the `Add Component` dialog, the component tree, the `Position` row of the `Transform` category, the gizmo, `Edit > Undo` and `Edit > Redo`, `File > Save`. Their labels and behaviour are in [the world editing guide](../editor/world-editing.md).

## Required C#

Not applicable: the tutorial edits a world and writes no code. To load the saved world in a game, see [the engine guide](../engine/world-and-entities.md).

## Expected result

`DefaultWorld.world` of the copy holds one entity, `Crate`, with an `ArrowComponent` at the position 3, 0, 1. The tab reads `World Viewport` without a star, the Hierarchy reads `1 entity - 1 selected`, and the viewport shows the arrow away from the origin.

## Verification method

Run the `diff` of step 8 between the sample and your copy and look for the entity `Crate` and the `position` 3.0, 0.0, 1.0. Or reload the world (step 10) and check that `Crate` is there. Observed on replay.

## Screenshots

Taken by automation (capture of the editor window by the remote control, `capture.window`, after the step) and listed in [../images/README.md](../images/README.md): `../images/tutorials/world-editing-empty-world.png`, `world-editing-moved.png`, `world-editing-undone.png`, `world-editing-saved.png`. The picture of step 4 is `../images/editor/world-editing-main-window.png`, recorded for the editor guide. Replaying the rows takes the pictures again. Manual captures to take: the `Add Component` dialog and the context menu of the Hierarchy, which the remote control does not reach.

## Links

- Editor guide: [world-editing.md](../editor/world-editing.md)
- Engine guide: [world-and-entities.md](../engine/world-and-entities.md)
- Architecture: [world-editing.md](../architecture/world-editing.md)
- Sample: `Projects/EmptyProject`
- Review of the system: [retrodoc-review-world-editing.md](../audits/retrodoc-review-world-editing.md)
