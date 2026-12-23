# Edit a UI screen

> **Status:** Implemented
> **Verified against:** `6ca39ee7d`
> **Verification:** code, build, editor, manual check missing
> **Summary:** Open the Main Menu screen of the SampleProject sample in the editor, add a text block from the Toolbox, change its text in the Inspector, undo and redo, save, and read the XAML the save wrote. Steps replayed in the editor on a temporary copy are marked as such; the others are marked as not replayed.
> **Code:** `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs`, `UIScreenHierarchyPanel.cs`, `UIScreenInspectorPanel.cs`, `UIScreenToolboxPanel.cs`, `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.EditorServices/ScreenEditor/Session/UIScreenDocumentFileWriter.cs`

## Final objective

You have a Main Menu screen with a fifth line, a text block named `lbl1` that reads "Credits", saved in `main-menu.xaml`, and you know what the save wrote and what it did not write.

## Difficulty

Beginner, about 15 minutes.

## Prerequisites

- The editor built (`CasaEngine.Editor.MonoGame.sln`, output `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe`).
- Nothing else: this tutorial does not need C#.
- Read the [UI screen editor guide](../editor/ui-screens-editor.md) for the meaning of each panel.

## Starting project or scene

Work on a copy of `Projects/SampleProject`, outside the repository, so the sample is not modified. The screen is `Screens/main-menu.uiscreen`, which names `main-menu.xaml`:

```xml
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
        Left="0" Top="0" Width="640" Height="360" TitleText="Main Menu" IsCloseButtonVisible="False" CanCloseWindow="False">
  <StackPanel Orientation="Vertical" Spacing="8" Padding="16">
    <TextBlock Text="Hello UIScreen" />
    <Button Name="btnPlay" CommandName="Play" Content="Play" />
    <Button Name="btnOptions" CommandName="Options" Content="Options" />
    <Button Name="btnQuit" CommandName="Quit" Content="Quit" />
  </StackPanel>
</Window>
```

Copy the project folder, for example with `cp -r Projects/SampleProject "$TEMP/ui-screen-tutorial/SampleProject"`. Replayed.

## Ordered steps

1. Start the editor on the copy: `CasaEngine.Editor.exe --remote --project "<copy>/SampleProject.json"`. Without `--remote` the replay's remote commands do not work; a person doing the tutorial by hand can leave it out. Replayed (with `--remote`).
2. Open the screen: in the Content Browser, open the `Screens` folder and double-click `main-menu.uiscreen`. Not replayed: the replay opened it with the remote command `asset.open`, which opens the same document. The tab **Main Menu** appears with the preview, and the status line reads `Loaded main-menu.xaml. Preview: 1920×1080, UI ×1, zoom 100%`. Replayed through `asset.open`.
3. Read the hierarchy: in the **Hierarchy** tab, the tree is `Window` and `StackPanel`; if `StackPanel` is collapsed (it is in the picture), expand it to see a `TextBlock` and three `Button` lines with their names in italics (`btnPlay`, `btnOptions`, `btnQuit`). Click the `StackPanel` line. The Inspector shows its properties. Replayed.

   ![The Main Menu screen opened, StackPanel selected](../images/editor/ui-screens-editor-panels.png)

4. Add a control: with the `StackPanel` selected, click the **Toolbox** tab, then **Text Block** in the **Controls** category. A new `TextBlock` named `lbl1` is added as the last child of the `StackPanel` and selected. The tab title becomes **Main Menu \***, and the status line reads `Preview rebuilt.`. If you select a control that cannot hold children, the new node goes into its parent instead; with nothing selected, into the root. Replayed.

   ![lbl1 added at the end of the StackPanel, selected, with the Inspector open](../images/tutorials/ui-screens-added.png)

5. Edit a property: in the Inspector, type `Text` in the **Search** box to keep the text rows, click the **Text** row, replace `Text` by `Credits`, and validate by clicking another field (Enter or leaving the field commits). The preview shows `Credits`. Replayed; the replay committed by clicking another row.

   ![The Text row set to Credits and shown in the preview](../images/tutorials/ui-screens-edited.png)

6. Undo and redo: press Ctrl+Z, or use **Edit > Undo**. Not replayed with the keyboard: the replay used the remote commands `history.undo` and `history.redo` on the screen history. Replayed through the remote commands, with one observation. The first undo reported `Add Text Block` and changed nothing visible; the second undo reported `Set Text = Credits` and the text went back to `Text`; one redo restored `Credits`. The cause is in the code: while the Inspector text transaction is open, the undo does nothing but still reports the last entry, and the refresh that follows closes the transaction and records the text edit (D13 in [the editor shell review](../audits/retrodoc-review-editor-shell.md)). Why the transaction was still open after the click on another row is not established. Do not rely on undoing the add and redoing it: redo of an add creates a new node with a new id, and property edits made after the add refer to the first node (D1 in [the review](../audits/retrodoc-review-ui-screens.md)). That path, undoing the add and redoing it, was not replayed.
7. Look at the preview at another size: click **375×667** (or **1280×720**, **768×1024**) above the drawing; click **Grid** and **Snap** to show a 32-pixel grid and snap drags to it. Not replayed. The sizes only change this panel and are written nowhere.
8. Save: **File > Save** or Ctrl+S. The tab loses its ` *`. Not replayed with the menu: the replay called the remote command `project.save`, which saves the same project (the modified screens are written first, then the world and the asset catalog). Replayed through `project.save`.

   ![After the save: the tab has no star](../images/tutorials/ui-screens-saved.png)

   Notice that in this picture, taken after the save, the preview shows `(btnPlay)`, `(btnOptions)` and `(btnQuit)` on the buttons instead of `Play`, `Options`, `Quit`. This is the design-time sample text of the preview, which replaces the label of a button in every preview built after the first rebuild of the session. The save does not cause it: it rebuilds nothing, and the labels change from the second rebuild on (the edits, the undo and the redo of steps 4 to 6). Also, the files on disk are not changed by it (D28 in [the review](../audits/retrodoc-review-ui-screens.md), see the [guide](../editor/ui-screens-editor.md#limitations)).

9. Check what the save wrote. Compare the copy with the sample:

   ```text
   diff Projects/SampleProject/Screens/main-menu.xaml "<copy>/SampleProject/Screens/main-menu.xaml"
   7a8
   >     <TextBlock Name="lbl1" Text="Credits" />
   ```

   Only one line is new, written after `btnQuit`, with `Name` first. The formatting of every other tag is untouched. The `main-menu.uiscreen` file is identical to the sample: the screen editor writes it only when the attachments to the world changed (ADR-0399). Replayed.

10. Close the editor. If you quit with an unsaved screen, the editor asks `Save changes to the modified documents before quitting?` with the list of the documents and the buttons **Save**, **Don't Save**, **Cancel** (closing the tab of the screen instead asks `Save changes to '<title>' before closing?` under the title `Close Screen`). Not replayed.

Steps replayed by another means than the one written: the open (step 2), undo and redo (step 6) and the save (step 8) used the remote control; the mouse clicks of steps 3, 4 and 5 were sent to the editor window by a script outside the repository.

## Editor actions

Used here: opening a `.uiscreen`, the Hierarchy tree, the Toolbox buttons, the Inspector rows and its Search box, Edit > Undo and Redo, File > Save, the preview presets and the **Grid** and **Snap** toggles. Their labels and behavior are in the [UI screen editor guide](../editor/ui-screens-editor.md).

## Required C#

Not applicable: the tutorial edits a screen and writes no code. Loading a screen in a game is in the [engine guide](../engine/ui-screens.md).

## Expected result

After step 8 the copy of `main-menu.xaml` has a new `<TextBlock Name="lbl1" Text="Credits" />` as the last child of the `StackPanel`, the tab shows **Main Menu** without a star, and the `.uiscreen` file is unchanged.

## Verification method

Run the `diff` of step 9 between the sample and your copy, and check that the only difference is the added line. Observed on replay.

## Screenshots

Taken by automation (capture of the editor window through the remote control after the step), listed in [../images/README.md](../images/README.md): `../images/tutorials/ui-screens-added.png`, `ui-screens-edited.png`, `ui-screens-saved.png`. Replaying the row takes the screenshot again. The first picture of the tutorial is `../images/editor/ui-screens-editor-panels.png`, recorded for the editor guide.

## Links

- Editor guide: [ui-screens-editor.md](../editor/ui-screens-editor.md)
- Engine guide: [ui-screens.md](../engine/ui-screens.md)
- Architecture: [ui-screens.md](../architecture/ui-screens.md)
- Sample: `Projects/SampleProject/Screens/main-menu.uiscreen`
- Next: an element that follows the world, such as a name over a character. Set it in the [World attachment section of the Inspector](../editor/ui-screens-editor.md), then attach it from code ([Elements attached to the world](../engine/ui-screens.md#elements-attached-to-the-world)). This one writes to the `.uiscreen` file too.
- Review of the system: [retrodoc-review-ui-screens.md](../audits/retrodoc-review-ui-screens.md)
