# Open a 2D animation in the editor and change its type and length

> **Status:** Partial
> **Verified against:** `9f08ec813`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** Copy `SpriteCutsceneSample`, open its `OrbPulse.anim2d` in the editor, read the preview, the Inspector and the timeline, then change the type (`Loop` to `Once`) and the time of the last keyframe (0.7 s to 1.0 s). The editor was opened and read on the replay; the clicks of the editing steps were not replayed, and the same change was replayed by editing the file and opening it again.
> **Code:** `Projects/SpriteCutsceneSample` (`Animations/OrbPulse.anim2d`), `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs`, `CasaEngine.Editor/Controls/Animation2dTimelineControl.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenAnimation2dAsset`)

> **Data loss:** any change made in the Animation2D editor erases the collision keyframes of the animation at the next save (D1). `OrbPulse.anim2d` has none, so nothing is lost here. Do not follow this tutorial on an animation that has `collision_keyframes`, such as most of the `.anim2d` files of `Projects/RPGDemo`. See [the review](../audits/retrodoc-review-animation2d.md) and the "Limitations" of [the editor guide](../editor/animation2d_editor_casaengine.md).

## Final objective

You have the animation `OrbPulse` open in the editor, you know where its three keyframes are, and you have changed it from a looping clip of 0.7 seconds to a clip that plays once over 1 second.

## Difficulty

Beginner, about 10 minutes. The editing steps that use the mouse were not replayed (see "Ordered steps"), so the time of those steps is an estimate.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- The editor built: `dotnet build CasaEngine.Editor.MonoGame.sln`.
- A POSIX shell for the copy command; `jq` for the check.
- No other tutorial is needed. The meaning of the fields is in [the engine guide](../engine/animation2d.md) and in [the composed format](../engine/animation2d-composed-format-v1.md).

## Starting project or scene

`Projects/SpriteCutsceneSample`. It was chosen because it has exactly one `.anim2d`, `Animations/OrbPulse.anim2d`, which is small (one part, one `Sprite` track of three keyframes, no collision keyframes), and because its start world `SpriteWorld.world` holds entities, so the editor automation is not blocked by an empty world. `Projects/RPGDemo` has 63 animations with collision keyframes, which the editor erases (D1); `Projects/SampleProject` has 264 `.anim2d` files and is never launched in place.

`OrbPulse` shows the sprite `orb` at 0 s, the sprite `ring` at 0.35 s and `orb` again at 0.7 s, in a `Loop` clip. The sample also uses it in `LiveWorld.world`, on an `AnimatedSpriteComponent` (see the `README.md` of the project).

Work on a copy outside the repository, so that the sample stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r Projects/SpriteCutsceneSample <copy>/
```

## Ordered steps

1. Start the editor on the copy, from the folder of the executable. After a Debug build it is `CasaEngine.Editor/bin/Debug/net9.0-windows`.

   ```bash
   cd CasaEngine.Editor/bin/Debug/net9.0-windows
   ./CasaEngine.Editor.exe --remote --project <copy>/SpriteCutsceneSample/SpriteCutsceneSample.json --open-asset Animations/OrbPulse.anim2d
   ```

   `--remote` is not needed to follow the tutorial; the replay added it to take the screenshots. The editor opens on `SpriteWorld`, and the animation opens as a tab titled `OrbPulse` next to **World Viewport**. Without `--open-asset`, open the file from the **Content Browser**, in the folder `Animations`.
2. Look at the preview in the `OrbPulse` tab. It shows the orb sprite, centred.
3. Click the **Animation2D Timeline** tab, in the bottom group next to **Content Browser** and **Logs**. The panel shows **Play**, **Pause**, **Stop**, the text `0.000s/ 0.700s`, the text `Zoom:100 %`, a lane named `Sprite` and three diamonds, at 0, 0.35 and 0.7 seconds. In the Inspector, **Type** reads `Loop` and the category **Sprite** lists the part (see [Expected result](#expected-result)).
4. Click **Play**. The preview alternates the orb and the ring every 0.35 seconds and wraps at 0.7 seconds. Click **Stop** to go back to 0.
5. Click the third diamond, at 0.7 seconds. The Inspector shows the category `Sprite / Sprite` with **Time** 0.7 and the sprite `orb`.
6. Set **Time** to `1`, then set **Type** to `Once` in the **Animation** category. The timeline text reads `0.000s/ 1.000s` and the third diamond moves to 1 second.
7. Save with `File > Save` or `Ctrl+S` (`Ctrl+S` does nothing while a text field has the keyboard focus, so click elsewhere first). The ` *` leaves the tab title.
8. Optional: click **Play**. The clip now plays once and stops at 1 second.

Not replayed, and what the replay did instead:

- Not replayed: steps 3 (the click on the tab), 4, 5, 6, 7 and 8. The editor remote control reads and captures but does not click, and no mouse or keyboard input was sent by another means.
- Instead, step 3 was replayed with the remote command `panel.activate` on `panel_animation2d_timeline`, which brings the same tab to the front. Steps 5 and 6 were replayed by their result: the editor was closed, the copy of `OrbPulse.anim2d` was edited by hand (`"animation_type": "Loop"` became `"Once"` and the last `"time_seconds": 0.7` became `1.0`, with `sed`), and the editor was started again with the command of step 1. The tab then showed what step 6 describes (see [Expected result](#expected-result)).
- The step 7 save was not run, so what the editor writes for this file was not seen. The editor rewrites the file with its own serializer, so keys and their order can differ from the sample. See [the editor guide](../editor/animation2d_editor_casaengine.md).

## Editor actions

The operations used, by their labels (the whole tool is in [the editor guide](../editor/animation2d_editor_casaengine.md)):

- **Animation2D Timeline** tab, and its buttons **Play**, **Pause**, **Stop**.
- Click on a diamond to select it; the Inspector then shows the time and the value of the keyframe.
- Inspector rows **Time** (keyframe) and **Type** (animation).
- `File > Save` or `Ctrl+S`.

Both rows are one entry each of the editor history: `Edit > Undo` or `Ctrl+Z` takes back `Update timeline item time` and `Update animation type`.

## Required C#

Not applicable: the tutorial writes no code. The animation is played in a world by an `AnimatedSpriteComponent`; the sample does it in `LiveWorld.world`, which is data only.

## Expected result

At the end of step 3, replayed on the unmodified copy (screenshot of the editor guide):

![The Animation2D document OrbPulse at start: Type Loop, the timeline with three keyframes, the text 0.000s/ 0.700s](../images/editor/animation2d-editor-document.png)

After the change of steps 5 and 6, replayed by editing the file and opening it again: the Inspector reads **Type** `Once`, the timeline text reads `0.000s/ 1.000s`, and the third diamond sits at 1 second.

![The Animation2D document OrbPulse after the change: Type Once, the text 0.000s/ 1.000s, the third keyframe at 1 second](../images/tutorials/animation2d-edited-file.png)

The preview shows the orb in both captures, because it is at time 0.

## Verification method

- Compare the editor with the two pictures above: the **Type** row, the text next to **Stop**, and the position of the third diamond.
- In the file, with `jq`, on the copy and on the sample (replayed):

  ```bash
  jq -c '.animation_type, [.tracks[].sprite_keyframes[].time_seconds]' <copy>/SpriteCutsceneSample/Animations/OrbPulse.anim2d
  ```

  The unmodified sample gives `"Loop"` and `[0.0,0.35,0.7]`. The hand-edited copy of the replay gave `"Once"` and `[0.0,0.35,1.0]`. After a save by the editor, the file should give the same two values; this was not seen.
- The editor log, **Logs** tab, holds the line `Animation2D asset saved: Animations\OrbPulse.anim2d` after step 7 (from the code of `TrySaveAnimation2dDocument`; not seen).

## Screenshots

- `../images/editor/animation2d-editor-document.png`: the start state, taken on the replay (the row is in the editor section of [../images/README.md](../images/README.md)).
- `animation2d-edited-file.png`: the state of the hand-edited copy opened in the editor. Replaying its row takes it again, but the file edit is made by hand before the launch.

Not taken, to do by hand: the Inspector with the third keyframe selected, and the preview during **Play**.

## Links

- Engine guide: [animation2d.md](../engine/animation2d.md); format: [animation2d-composed-format-v1.md](../engine/animation2d-composed-format-v1.md)
- Editor guide: [animation2d_editor_casaengine.md](../editor/animation2d_editor_casaengine.md); remote control: [editor-remote-control.md](../editor/editor-remote-control.md)
- Architecture: [animation2d.md](../architecture/animation2d.md)
- Sample: `Projects/SpriteCutsceneSample` and its `README.md`
- Review: [retrodoc-review-animation2d.md](../audits/retrodoc-review-animation2d.md). Defects that touch a step: D1 (a change in the editor erases collision keyframes at the next save, see the warning at the top), D10 (`PingPong` is listed in **Type** and plays as `Once`).
