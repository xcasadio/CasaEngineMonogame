# Sprites editor

> **Status:** Implemented
> **Verified against:** `be615027a`
> **Verification:** code, build, editor, manual check missing
> **Summary:** The document of a `.sprite` asset: a preview of the sprite with its hotspot and collision shapes drawn over it, and an Inspector to edit the texture rectangle, the origin, the sockets and the collision shapes, with undo, redo and save.
> **Code:** `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/SpritePreviewViewport.cs`, `CasaEngine.Editor/Runtime/EditorSpritePreviewComponent.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorSpriteOverlayRenderer.cs`, `CasaEngine.Editor/ContentBrowser/Services/SpriteSceneThumbnailRenderer.cs`, `CasaEngine.Editor/Inspector/DocumentInspectorHistory.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenSpriteAsset`, `SaveDirtySpriteInspectors`, `TrySaveSpriteDocument`)

## Objective

Edit one sprite asset without leaving the editor. A sprite is a rectangle cut from a sprite sheet, with an origin (the hotspot), sockets (named points) and collision shapes. The tool shows the sprite as the engine draws it, shows the hotspot and the collision shapes over it, and lets you change the rectangle, the origin, the sockets and the collision shapes. The `.sprite` format and how the engine uses it are in the [engine guide](../engine/sprites.md).

## Prerequisites

- A project is open in the editor.
- A `.sprite` file of the project. The file must hold the keys `sprite_sheet_asset_id`, `location` and `hotspot`; otherwise the editor does not open it (`SpriteAssetInspectorPanel.TryLoadAsset`).
- Saving needs a loaded project and no running Play session (`GameEditor.SaveCurrentProject`).

## Access

- Content Browser: open a `.sprite` file. The content browser raises its file-opened event and `GameEditor.TryOpenEditorAsset` routes the `.sprite` extension to `TryOpenSpriteAsset`.
- Startup option: `CasaEngine.Editor.exe --project <project>.json --open-asset <path of the .sprite>` takes the same route. The remote-control command `asset.open` does not open sprites. See [editor-remote-control.md](editor-remote-control.md).

Opening the same sprite again activates its existing tab. The file is read again and replaces the sprite in that tab, unless the panel carries its own "dirty" flag (`TryOpenSpriteAsset` tests `SpriteAssetInspectorPanel.IsDirty`). That flag is raised only by a change that the editor history did not record; the history records nothing while a Play session runs (`DocumentInspectorHistory.Apply`). A change made outside Play is recorded, so it does not raise the flag: the tab shows ` *` and the history holds the entries, but opening the sprite again loads the file over the edits. The ` *` then leaves the tab title and the old undo entries stay in the history. `IsModified` would be the test that sees both kinds of change; `ReloadFromDisk` uses it. See "Limitations".

## Interface

The sprite opens as a document tab in the central dock group. The tab is titled with the name of the asset, followed by ` *` when the document is modified (`GameEditor.GetSpriteDocumentTitle`). The other panels of the editor shell follow the active document.

- Central tab: a toolbar with two check boxes, **Collisions** and **Hotspot**, above the preview (`SpritePreviewViewport.CreateContent`).
- Right side, **Inspector** tab: a search box and four categories, **Texture Rectangle**, **Origin**, **Sockets (n)** and **Collisions (n)**.
- Left side: the **Hierarchy** and **Toolbox** tabs show only a text.

![The sprite document of disc-red: the preview with the hotspot cross, the Collisions and Hotspot check boxes, and the Inspector with its four categories](../images/editor/sprites-editor-panel.png)

## Panels

| Panel | What it shows for a sprite | Code |
|---|---|---|
| Document tab (sprite name) | The preview of the sprite and the **Collisions** and **Hotspot** check boxes. | `SpritePreviewViewport.CreateContent` |
| Inspector | The four categories above, with a search box. Without an active sprite it reads "No sprite asset selected.". | `SpriteAssetInspectorPanel.CreateContent`, `GameEditor.RefreshSpriteViews` |
| Hierarchy | "Sprite assets do not expose a hierarchy tree. Use Inspector to edit the active sprite asset." | `GameEditor.GetOrCreateSpriteHierarchyContent` |
| Toolbox | "Sprite assets do not use toolbox controls. Use the preview to inspect the rendered sprite and Inspector to edit authoring data." | `GameEditor.GetOrCreateSpriteToolboxContent` |

The preview is a 2D front view of a small preview world that holds one entity with the sprite (`SpritePreviewViewport`, `EditorSpritePreviewComponent`). The sprite is drawn by the shared sprite renderer of the engine. The view is framed on the sprite when the sprite object changes: on open, on reload, and on undo and redo, because those replace the sprite by a new object (`SpriteAssetInspectorPanel.RestoreSnapshot`, `SpritePreviewViewport.LoadAsset`). Framing sets the zoom again, so the zoom set with the mouse wheel is lost at each undo and redo. An edit of a field does not frame the view.

Over the preview, the editor draws (`EditorSpriteOverlayRenderer`):

- **Hotspot**: a yellow cross at the position of the sprite entity. Its arm length grows with the sprite size, between 4 and 12 sprite units.
- **Collisions**: the outline of each rectangle and each circle shape, in the colour given by `SpriteCollisionHelper.GetDebugColor`.

Unticking a box hides that overlay. Both boxes start ticked; the choice lasts as long as the tab (`SpritePreviewViewport`).

## Actions

| Action | Where | Effect |
|---|---|---|
| **Add Socket** | Sockets category | Appends a socket named `Socket<n>` (n = number of sockets after the add) at position (0, 0). |
| **Remove Socket** | End of each socket group | Removes that socket. |
| **Add Rectangle** | Collisions category, "Collision Tools" row | Appends a rectangle collision of 16 x 16. |
| **Add Circle** | Collisions category, "Collision Tools" row | Appends a circle collision of radius 8. |
| **Remove Collision** | End of each collision group | Removes that collision shape. |
| Edit a field | Inspector | Changes the value; see "Editable properties". |
| Search | Inspector search box | The search box of the Inspector control, described in [editor-inspector.md](editor-inspector.md); its filtering was not driven here. |
| **Collisions**, **Hotspot** check boxes | Toolbar of the tab | Show or hide the overlays. |
| Mouse wheel over the preview | Preview | Zooms the 2D view by a factor 1.1 per wheel step (`WorldViewportPanel.OnViewportScrolled`), between 0.01 and 1024 pixels per world unit. |

The view has no pan and no `F` key; only the wheel acts. The code settles it: `SpritePreviewViewport` sets `WorldViewportPanel.UseFront2dCamera`, `WorldViewportPanel` then passes `allowFreeCameraMovement: false` to `EditorViewportCameraController.Update`, which then returns without any navigation, and `F` is read only from that result. The preview world is a world override, so the orthographic `Camera2d` view is not used either. This contradicts the class comment of `SpritePreviewViewport` ("pan, zoom, F"). The same words are in [asset-documents.md](asset-documents.md) for this document; they are not corrected here.

## Editable properties

Numbers, whole or decimal, are brought back into their range when typed. The column "Row label" is what the Inspector shows; the history label is the name of the entry in the Edit menu (see "Undo and redo").

| Category | Row label | History label | Type and range |
|---|---|---|---|
| Texture Rectangle | X | Location X | integer, -32768 to 32768 |
| Texture Rectangle | Y | Location Y | integer, -32768 to 32768 |
| Texture Rectangle | Width | Location Width | integer, 1 to 32768 |
| Texture Rectangle | Height | Location Height | integer, 1 to 32768 |
| Origin | X | X | integer, -32768 to 32768 |
| Origin | Y | Y | integer, -32768 to 32768 |
| Sockets, per socket (group `Socket <n>`) | Name | Socket Name | text |
| | X | Socket X | integer, -32768 to 32768 |
| | Y | Socket Y | integer, -32768 to 32768 |
| Collisions, per shape (group `Collision <n>`) | Profile | Collision Profile | text |
| | Tag | Collision Tag | text |
| | X | Collision X | float, -32768 to 32768 |
| | Y | Collision Y | float, -32768 to 32768 |
| | Width (rectangle) | Collision Width | float, 0.01 to 32768 |
| | Height (rectangle) | Collision Height | float, 0.01 to 32768 |
| | Radius (circle) | Collision Radius | float, 0.01 to 32768 |
| | Shape | none | read-only: `Rectangle` or `Circle` |
| | Rotation | Collision Rotation | float, -360 to 360; saved, but not used (see "Limitations") |

The name, the profile, the tag and the rotation have a reset button, shown when the value differs from its default, which writes an empty text (name, profile, tag) or 0 (rotation) back; it is the reset button of the Inspector control, see [editor-inspector.md](editor-inspector.md). It is not the value of a new entry: **Add Socket** names the socket `Socket<n>`. The category folding and the width of the label column are remembered under the key `sprite`; this is also described in that document.

The Inspector rows are built in `SpriteAssetInspectorPanel` (`BuildTextureRectangleCategory`, `BuildOriginCategory`, `BuildSocketsCategory`, `BuildCollisionsCategory`). A shape of another type shows the line "Unsupported collision shape: <type>" in place of its size rows: its size cannot be edited, the other rows stay. When a category has no entry it shows "No sockets in asset." or "No collision shapes in asset.".

The sprite sheet and the PSX semi-transparency mode of the sprite are not editable here; see "Limitations".

## Workflow

1. Open the `.sprite` from the Content Browser. The tab and the Inspector appear.
2. Check the sprite in the preview. Tick or untick **Hotspot** and **Collisions** to read the overlays.
3. Change **Texture Rectangle** and **Origin** until the preview shows the wanted part of the sheet around the wanted hotspot.
4. Click **Add Socket**, then set its Name, X and Y.
5. Click **Add Rectangle** or **Add Circle**, then set the Profile, Tag, position and size or radius of the shape. Rotation can be typed, but it has no effect (see "Limitations").
6. Use `Edit > Undo` or `Ctrl+Z` to step back, `Edit > Redo` or `Ctrl+Y` to step forward.
7. Save with `File > Save` or `Ctrl+S`. The ` *` leaves the tab title and the content browser refreshes the thumbnail.

Only the opened document was seen on the screen (see "Screenshots"), and it was opened by the start-up option, not from the Content Browser. Every other step comes from the code only.

## Shortcuts

The tool has no shortcut of its own. It uses the editor-wide ones, handled in `GameEditor.Update`:

| Shortcut | Action |
|---|---|
| `Ctrl+Z` | Undo |
| `Ctrl+Shift+Z`, `Ctrl+Y` | Redo |
| `Ctrl+S` | Same as `File > Save` |

They are ignored while the editor shell captures the keyboard (for example while a text field is being typed in).

## Saving

`File > Save` and `Ctrl+S` run `GameEditor.SaveCurrentProject`, which saves every modified document, among them every modified sprite (`SaveDirtySpriteInspectors`, then `TrySaveSpriteDocument`), then the project and the asset catalog. There is no per-sprite save command in the menu.

A modified sprite tab also asks the question "Save changes to '<name>' before closing?" (title `Close Sprite`) when it is closed, and the sprite is listed in the question asked when the editor quits or another project is opened. Answering Save runs the same `TrySaveSpriteDocument`. The dialogs are described in [editor-message-boxes.md](editor-message-boxes.md).

For a modified sprite, `GameEditor.TrySaveSpriteDocument` calls `SpriteAssetInspectorPanel.TrySaveLoadedAsset`, which writes the `.sprite` file through `EditorAssetWriterService.SaveAsset` at the path it was opened from and marks the document saved. `TrySaveSpriteDocument` then refreshes the tab title and logs `Sprite asset saved: <path>`. A failed write is logged twice: the exception by `TrySaveLoadedAsset`, then the message as a warning by `TrySaveSpriteDocument`; the document stays modified. A sprite that is not modified is not written.

A save raises the asset-saved event, handled by `GameEditor.HandleSavedSpriteAsset`, which:

- makes the open sprite tab of the file read it again when the file was saved by another source than this tool, unless that tab is modified (`RefreshSavedSpriteInspectorPanels`, `ReloadFromDisk`); a save from this tool reads nothing again;
- refreshes the open Animation 2D previews that use the sprite (`RefreshAnimation2dPreviewPanelsForSavedSprite`);
- invalidates the thumbnail of the sprite in the Content Browser (`InvalidateSavedSpriteThumbnail`);
- reloads the sprite components of the current world and of the views (`CasaEngineGame.ReloadSpriteAsset`, described in [the architecture document](../architecture/sprites.md)).

The reload of the world components and of the Animation 2D previews is triggered by the save. Before the save, a sprite component that was loaded before the edit keeps the instance it acquired: each edit replaces the instance held by `AssetContentManager` (`Replace`), and existing holders keep the one they were given. Such a component therefore shows the saved file until the save reloads it. This is read in the code; it was not seen on screen.

The Content Browser draws a rendered thumbnail for each `.sprite` file, made by `SpriteSceneThumbnailRenderer` from the file as it is on disk.

## Undo and redo

Each change made outside a Play session is one entry of the editor history, in the history context of the sprite tab (`DocumentInspectorHistory`, kind `Sprite`; see [editor-history.md](editor-history.md)). The entry stores a snapshot of the sprite before and after the change; undo and redo put the snapshot back and rebuild the Inspector rows.

- Undoable: every field edit, **Add Socket**, **Remove Socket**, **Add Rectangle** (history label "Add Rectangle Collision"), **Add Circle** (label "Add Circle Collision"), **Remove Collision**.
- Not undoable: a change made while a Play session runs. The history is suspended then (`GameEditor.OnPlaySessionStarted`), the change is applied and marks the panel "dirty", and it records no entry.
- The Edit menu shows `Undo` or `Redo` followed by the label of the entry (`GameEditor.BuildHistoryMenuLabel`). The label comes from the history label of the change (column "History label" above, or the names of the buttons): `DocumentInspectorHistory.DescribeChange` keeps a label that starts with `Add `, `Remove ` or `Set ` (any letter case), gives `Edit` to an empty one, and puts `Set ` in front of any other. Examples: `Undo Add Socket`, `Undo Set Location X`, `Undo Set Collision Profile`, `Undo Set X` for the origin.
- A change that leaves the sprite identical records no entry.
- The overlay check boxes and the zoom are not part of the history. Undo and redo frame the view again (see "Panels").

## Limitations

- **D1.** The circle of a collision is drawn at a wrong place. The overlay takes the position of the shape as the centre of the circle, while the physics takes it as the top-left corner of the square that holds the circle (`EditorSpriteOverlayRenderer.DrawCircle`, `SpriteCollisionHelper.UpdateBodyTransformation`). The drawn circle is one radius off on X and on Y from the physics body. The rectangle matches. See [the review](../audits/retrodoc-review-sprites.md).
- **D7.** A `.sprite` that cannot be read does not open and nothing says why: `SpriteAssetInspectorPanel.TryLoadAsset` catches every exception and returns `false`. A double-click in the Content Browser ignores the result; only the startup option `--open-asset` logs a warning. The same method loads the thumbnails, so such a file gets no thumbnail. See [the review](../audits/retrodoc-review-sprites.md).
- **D21.** The Inspector shows only four categories. The sprite sheet (`sprite_sheet_asset_id`) and the PSX semi-transparency mode cannot be changed in this tool. Both are kept when the sprite is saved. See [the review](../audits/retrodoc-review-sprites.md).
- **D17.** The thumbnail renderer and the panel both replace the asset instance held by the editor asset manager (`CacheSpriteAsset`, `CacheLoadedSpriteAsset`), the renderer with a copy read from disk. A thumbnail made while a sprite holds unsaved changes may replace the edited instance by the saved version for the entities that resolve the sprite. This is a question in the review, not a confirmed result. See [the review](../audits/retrodoc-review-sprites.md).
- **D2.** The preview component never disposes its previous sprite when it rebuilds it (`EditorSpritePreviewComponent.RebuildSprite`), once per edit and once per thumbnail. The review expects the texture hold counts to grow during a session. See [the review](../audits/retrodoc-review-sprites.md).
- **Reopening a modified sprite loses its changes.** `GameEditor.TryOpenSpriteAsset` keeps the open sprite only when `SpriteAssetInspectorPanel.IsDirty` is true. A change recorded by the history raises `IsModified` (and the ` *`) but not `IsDirty`, so the file is read again by `LoadAsset`. The changes are dropped without a question, the ` *` disappears (`LoadAsset` marks the document saved) and the undo entries stay in the history. Only the changes made during a Play session survive. See [the review](../audits/retrodoc-review-sprites.md) (D24).
- **Rotation of a collision has no effect.** It is saved (`orientation`, `Collision2d.Load`, `EditorEntityJsonSerializer.SaveCollision2d`) and edited by the Inspector, but `EditorSpriteOverlayRenderer` does not draw it and `SpriteCollisionHelper.UpdateBodyTransformation` places the body with the rotation of the entity, not with `Collision2d.Rotation`. The only references to the field are `Load`, `SaveCollision2d`, the Inspector row and two tests. See [the review](../audits/retrodoc-review-sprites.md) (D25).
- The class comment of `SpritePreviewViewport` says "pan, zoom, F"; the view has the wheel zoom only (see "Actions"). See [the review](../audits/retrodoc-review-sprites.md) (D35).
- Not checked: the effect of a click on **Add Socket**, **Add Rectangle**, **Add Circle**, **Remove** and of a typed value, which were read in the code but not driven. A sprite with a socket or a collision was not captured: the sample that has collisions (`Projects/RPGDemo`) did not finish an automated launch, and no other sample outside `Projects/SampleProject` holds a collision.
- `manual check missing`: a manual session should confirm the overlays against a sprite with collisions, and the undo and redo entries after a click on each button.

## Screenshots

- `sprites-editor-panel.png`: the sprite document of `disc-red` (shown above). It has no socket and no collision, so **No sockets in asset.** and **No collision shapes in asset.** show. At the width of the Inspector in this capture, the "Collision Tools" row is cut: the label of **Add Rectangle** reads "Add Rectangl" and **Add Circle** is not visible. In the code the two buttons are 120 pixels wide each in one row of the value column (`SpriteAssetInspectorPanel.CreateButton`, `BuildCollisionsCategory`); whether a wider Inspector shows both was not seen on screen. See [the review](../audits/retrodoc-review-sprites.md) (D33). No screenshot shows a sprite with sockets or collision shapes: the automation did not reach one (see "Limitations").

## Links

- Engine guide: [sprites.md](../engine/sprites.md)
- Architecture: [sprites.md](../architecture/sprites.md)
- Tutorial: [sprites.md](../tutorials/sprites.md)
- Editor history: [editor-history.md](editor-history.md)
- Editor workspace and panels: [editor-workspace-layouts.md](editor-workspace-layouts.md)
- Save questions on close, quit and project change: [editor-message-boxes.md](editor-message-boxes.md)
- Inspector control (search, reset button, folding): [editor-inspector.md](editor-inspector.md)
- Remote control and start-up options: [editor-remote-control.md](editor-remote-control.md)
- Review of the sprite system: [retrodoc-review-sprites.md](../audits/retrodoc-review-sprites.md)
- ADR: [ADR-0307](../decisions/0307-a-viewable-asset-opens-in-the-standard-viewport-with-its-details-in-the-inspector.md), [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md)
