# Show a sprite, set its draw order and its blend mode

> **Status:** Implemented
> **Verified against:** `be615027a`; the removal of the `view_distance` key against `a49813c42` + this change (tests); the camera viewport kept by an editor save against `cc11d9b38` + this change (tests of the engine, the tutorial was not replayed)
> **Verification:** code, build, demo, editor, manual check missing
> **Summary:** Run `SpriteDrawOrderSample` from a temporary copy, read the starting stack of three translucent discs, change a `draw_order` and a `blend_mode` in `DrawOrderWorld.world`, and see the result; the same two changes are shown through the editor Inspector.
> **Code:** `Projects/SpriteDrawOrderSample`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` (`Load`, `DrawOrder`, `BlendMode`), `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`, `CasaEngine.Launcher/Program.cs`

## Final objective

You have a window with three overlapping discs. You made the green disc cover the other two by changing its `draw_order`, then turned it into an additive disc by changing its `blend_mode`.

## Difficulty

Beginner, about 15 minutes with the hand-edit path. The editor path adds about 10 minutes.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- The Launcher built: `dotnet build CasaEngine.MonoGame.sln` builds it with the engine.
- A text editor. For the editor path, the editor built from `CasaEngine.Editor.MonoGame.sln`.
- No other tutorial is needed. The fields used here are explained in [static-sprite-component.md](../engine/static-sprite-component.md#json).

## Starting project or scene

`Projects/SpriteDrawOrderSample` (its `README.md` describes it). The project has no gameplay DLL (`GameplayDllName` is empty). Its world `DrawOrderWorld.world` holds a 2D camera and three `StaticSpriteComponent` entities, `disc-red`, `disc-green` and `disc-blue`, at x -24, 0 and 24, all at Z 0 and all in `AlphaBlend` mode, with `draw_order` 2, 1 and 0.

Work on a copy outside the repository, so that the sample stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r Projects/SpriteDrawOrderSample <copy>/
```

## Ordered steps

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the additive blend mode of the PSX GPU). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S15.

1. Run the sample on the copy, from the repository root.

   ```bash
   dotnet run --project CasaEngine.Launcher -- <copy>/SpriteDrawOrderSample/SpriteDrawOrderSample.json
   ```

   A window titled `Sprite Draw Order Sample` opens. A game does not close by itself: close the window when you have looked at it.
2. Look at the starting stack (see [Expected result](#expected-result)). The red disc covers the green one, which covers the blue one.
3. Open `<copy>/SpriteDrawOrderSample/DrawOrderWorld.world` in a text editor.
4. Find the entity named `disc-green`. In its `root_component`, change `"draw_order": 1` to `"draw_order": 3`. The red disc has 2, the blue one 0: the green disc now has the largest value, so it is drawn last.
5. Save the file and run the command of step 1 again. The green disc now covers the red one. Its overlap with the blue disc is unchanged, because it already covered it.
6. In the same entity, change `"blend_mode": "AlphaBlend"` to `"blend_mode": "Additive"`. The accepted names are `Opaque`, `AlphaBlend`, `Additive` and `Subtractive` ([SpriteBlendMode](../engine/static-sprite-component.md#json)).
7. Save the file and run the command again. The green disc is now white over the grey background, yellow over the red disc and cyan over the blue disc.
8. Optional, the editor path: [Editor actions](#editor-actions) makes the same two changes in the Inspector and saves them.

Replay of the steps: 1 to 7 on a fresh copy, 8 on a second fresh copy. The command of step 1 was replayed once as written, after the build, and opened the window with its title; the runs that gave the three pictures started the built `CasaEngine.Launcher.exe` directly, with the same argument. The file edits of steps 4 and 6 were made with a line-numbered `sed` on the copy, which gives the same file as a text editor.

## Editor actions

The editor tool for the `.sprite` file itself is in [sprites-editor.md](../editor/sprites-editor.md). The two properties of this tutorial belong to the entity, not to the `.sprite`, so they are edited on the entity in the world.

1. Build `CasaEngine.Editor.MonoGame.sln`, then start the editor on the copy: `CasaEngine.Editor.exe --project <copy>/SpriteDrawOrderSample/SpriteDrawOrderSample.json`. After a Debug build the executable is `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe`. Add `--remote` only for the check of [Verification method](#verification-method).
2. In the `Hierarchy` panel, click `disc-green`. The `Inspector` panel lists its component, `Static Sprite`; click it.
3. In the `Properties` group of the Inspector, set `DrawOrder` to `3` and `BlendMode` to `Additive`. The property names are those of `StaticSpriteComponent` (`DrawOrder`, `BlendMode`); `BlendMode` is a list of the four `SpriteBlendMode` names.
4. Save with `File > Save` (or Ctrl+S; Ctrl+S does nothing while a text field has the keyboard focus, so click elsewhere first). The tab of the viewport shows a `*` while the world has unsaved changes.
5. Run the Launcher on the copy as in step 1: the picture is the one of step 7.

Not replayed, and what the replay did instead:

- Not replayed: clicking in the `Hierarchy` panel, editing the fields of the Inspector with the mouse and the keyboard, `File > Save` and Ctrl+S.
- Instead, the replay started the editor with `--remote --project`, not with the command of step 1, and drove the same properties through the editor remote control ([editor-remote-control.md](../editor/editor-remote-control.md)): `selection.set` on the entity and its component, `property.set` for `DrawOrder` (3) and `BlendMode` (`Additive`), `entity.get` to read both values back, `history.undo` then `history.redo`, and `project.save`, which answered `{"saved": true}`. The undo restored `AlphaBlend`, the redo `Additive`; the history entry was `Edit Static Sprite BlendMode`.
- Not seen: the `DrawOrder` field is below the visible part of the Inspector in the window of the replay. The `2D` button of the viewport toolbar was not used: the replay could not frame the discs in the viewport (see [Screenshots](#screenshots)).

What the save wrote, seen by comparing the copy after the save with `Projects/SpriteDrawOrderSample` (replay on a copy of the sample):

- Three files differ: `DrawOrderWorld.world`, `AssetInfos.json` and `SpriteDrawOrderSample.json`. The two JSON files hold the same content apart from line endings (1058 and 543 bytes instead of 1060 and 545). The sprites, the texture, the PNG and the `README.md` are identical.
- `DrawOrderWorld.world` is written in the format of the editor, not in the form of the sample: it grows from 5144 to 7467 bytes. Among other changes, `coordinates` becomes `local_transform`, `flow_graph` disappears, `game_mode_asset_id` becomes `gameplay_mode_asset_id`, fields such as `mobility`, `policy_source`, `tick_policy`, `spatial_policy` and `render_dynamic_policy` appear, and the environment block is rewritten. The camera `viewport` went from 320x180 to 1600x900 (the editor now writes the size of the file) and `view_distance`, which the editor still wrote then, from 0 to 999 (the key is no longer written, ADR-0529). The Launcher drew the picture of step 7. The hand-edited file of the first path has none of these differences.
- No `.casaeditor/` folder was present in the compared copy. The editor writes `.casaeditor/viewport.editor.json` in the project when it closes, and `layout.editor.json` on `Save Layout`, so expect the folder to appear in your copy.

Use one path per copy. The save writes the whole world from the editor's memory, so a hand edit of `DrawOrderWorld.world` made while the editor is open does not reach that memory (not tried).

## Required C#

Not applicable: the sample has no gameplay DLL and the tutorial writes no code. The fields are read by `StaticSpriteComponent.Load` (`draw_order` as a JSON integer, `blend_mode` as an exact `SpriteBlendMode` name).

## Expected result

Replayed result, on the Launcher window (976x579 including the title bar; the game area is 960x540 in `SpriteDrawOrderSample.json`). The captures show black bands on the left, on the right and at the bottom; their origin was not checked:

- Step 2, the starting stack: ![The three discs at start: red over green over blue](../images/tutorials/sprites-start.png)
- Step 5, `draw_order` 3 on the green disc: the lens shared by the red and the green discs turns green, the green and blue lens is unchanged. ![The green disc over the red one](../images/tutorials/sprites-draw-order.png)
- Step 7, `Additive` on the green disc: ![The green disc additive: white, yellow over red, cyan over blue](../images/tutorials/sprites-additive.png)

The additive result is white over the grey clear colour (235, 235, 235) because the sum of the two saturates. A `blend_mode` that is not an exact name makes the world fail to load with an error that names the component, the field and the value ([Malformed fields](../engine/static-sprite-component.md#malformed-fields)); this was not tried.

## Verification method

- Compare the window with the three pictures above after each run.
- `draw_order`: the sprite of the largest value is drawn last, so it is on top; with equal values the order of submission decides within a frame, and it can change from one frame to the next (limit O1 in [Draw order of sprites of equal depth](../engine/static-sprite-component.md#draw-order-of-sprites-of-equal-depth)). To check by data, change only `draw_order` values and keep Z and `blend_mode` as they are.
- For the editor path, read the saved `DrawOrderWorld.world`: it holds `"draw_order": 3` and `"blend_mode": "Additive"` on `disc-green`. This needs nothing else.
- Optional, on the running editor: remote control is off by default, so start the editor with `--remote` or tick `Tools > Remote Control`. `world.entities` gives the id of `disc-green`; `entity.get` takes it as `entity_id` and returns `DrawOrder` and `BlendMode` in the `Static Sprite` component. The syntax of the calls is in [editor-remote-control.md](../editor/editor-remote-control.md).

## Screenshots

The three pictures above are real captures of the Launcher window, taken on the replay. They were taken by a script that starts the Launcher, waits 8 seconds and copies the window; the Launcher has no capture option of its own. The script is kept outside the repository: the rows of the table of [../images/README.md](../images/README.md) describe the scenario of each capture but do not replay it.

Not taken, to do by hand: the world viewport of the editor with the three discs readable. The viewport opens on a 3D camera that looks at one sprite, the `2D` button of the toolbar has no remote command, and the replay's attempt to frame the view did not work. The editor reads `.casaeditor/viewport.editor.json` of the project at start only when `.casaeditor/layout.editor.json` exists and loads (`GameEditor.TryLoadPersistedDockLayout`), and ignores, without a message, a content it refuses; the cause of the failed attempt was not established. The Inspector with `DrawOrder` and `BlendMode` is a second capture to do by hand.

## Links

- Engine guide: [sprites.md](../engine/sprites.md) and [static-sprite-component.md](../engine/static-sprite-component.md) (JSON keys, draw order, blend modes).
- Editor guide: [sprites-editor.md](../editor/sprites-editor.md); remote control: [editor-remote-control.md](../editor/editor-remote-control.md); 2D view: [editor-2d-viewport.md](../editor/editor-2d-viewport.md).
- Architecture: [sprites.md](../architecture/sprites.md).
- Sample: `Projects/SpriteDrawOrderSample` and its `README.md`.
- Defects of [the review](../audits/retrodoc-review-sprites.md) that touch a step of this tutorial: D31 (the editor writes `viewport.editor.json` at each close but reads it only when `layout.editor.json` exists, see "Screenshots").
