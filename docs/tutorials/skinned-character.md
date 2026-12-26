# Skinned character: look at a character and its animation clips

> **Status:** Implemented
> **Verified against:** `cc50101d0`; the reimport of a model against the change that adds it (tests, not replayed in the editor)
> **Verification:** code, build, demo, editor, manual check missing
> **Summary:** Copy `Projects/SkinnedAnimationSample`, open it in the editor, see the soldier and the assets the import wrote for its `.glb` file (`.model`, `.skeleton`, `.skeletonAnim`), play a clip in the clip preview, then run the sample in the Launcher and see what it does and does not play.
> **Code:** `Projects/SkinnedAnimationSample`, `CasaEngine.Editor/Controls/AnimationClipPreviewPanel.cs`, `CasaEngine.Editor/GameEditor.cs` (`TryOpenAnimationClipAsset`), `CasaEngine.Launcher/Program.cs`

## Final objective

You have the soldier of `SkinnedAnimationSample` in front of you three ways: in the world of the editor, in the clip preview playing `Soldier_Walk`, and in the Launcher window. You know which asset is which, and that the sample, run in the Launcher, shows the soldier but starts no clip by itself.

## Difficulty

Beginner, about 15 minutes. The Launcher step adds 2 minutes.

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- The editor and the Launcher built: `dotnet build CasaEngine.Editor.MonoGame.sln` builds the editor; `dotnet build CasaEngine.MonoGame.sln` builds the Launcher. After a Debug build the executables are `CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe` and `CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe`.
- No other tutorial is needed. The tool of step 5 is described in [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md).

## Starting project or scene

`Projects/SkinnedAnimationSample` (its `README.md` describes it). It has no gameplay DLL (`GameplayDllName` is empty) and no screen. Its content:

- `Models/Soldier.glb`: a rigged soldier with four clips, `Idle`, `Run`, `TPose` and `Walk`.
- `Models/Soldier.skeleton`, `Models/Soldier.model` and `Models/Soldier_<clip>.skeletonAnim`: the assets the editor import writes for that file, one clip asset per animation.
- `DefaultWorld.world`: one entity, `Soldier`, with a `SkinnedMeshComponent` that shows `Soldier.model`. The Launcher starts on this world (`FirstWorldLoaded`).
- `DemoWorld.world` and `Cutscenes/Approach.cutscene`: a cutscene demo, not used here.

Work on a copy outside the repository, so that the sample stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r Projects/SkinnedAnimationSample <copy>/
```

## Ordered steps

1. Start the editor on the copy, from the repository root:

   ```bash
   CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --remote --keep-open --project <copy>/SkinnedAnimationSample/SkinnedAnimationSample.json --content-folder Models
   ```

   `--content-folder Models` opens the Content Browser on the `Models` folder. It is an automation option, so the launch is an automated one and the editor closes by itself when it ends, unless `--keep-open` is given (`EditorAutomationOptions.ExitAfterCapture` is true by default; `--keep-open` sets it to false). `--keep-open` is therefore required with `--content-folder`. `--remote` is there for the capture of the window. A start without any option was not replayed.
2. Look at the world. The entity `Soldier` is selected because of the automated launch of step 1 (`GameEditor.TryApplyAutomationSelection`); a start without automation option was not replayed. The **Hierarchy** shows `DefaultWorld` with one entity, `Soldier`, and the line `1 entity - 1 selected`. The **Inspector** shows the entity with one component, **Skinned Mesh**. The viewport shows the soldier as a dark silhouette with its arms out, which is its bind pose, in front of the grid.
3. Look at the **Content Browser**. In the `Models` folder you see seven files: `Soldier.glb` and `Soldier.model` (with a cube icon), `Soldier.skeleton`, and `Soldier_Idle`, `Soldier_Run`, `Soldier_TPose` and `Soldier_Walk` (`.skeletonAnim`).

   ![The Models folder in the Content Browser, the Soldier entity selected in the world](../images/tutorials/skinned-character-models-folder.png)

4. Read what each file is:
   - `Soldier.glb` is the source file with the rigged geometry and the four animations; `Soldier.model` names it as its geometry asset (`geometry_asset_id`).
   - `Soldier.skeleton` is the bones of the character.
   - `Soldier_<clip>.skeletonAnim` is one animation clip, for that skeleton.
   - `Soldier.model` is the skinned mesh asset: it names the skeleton, the geometry, the default clip and the list of the four clips. The world entity shows this asset, not the `.glb`.

   The editor only reads them here.
5. Open the clip `Soldier_Walk` by double-clicking it in the Content Browser. A tab named `Soldier_Walk` opens next to **World Viewport**, with the button **Mode: Clip**; the Inspector shows **Animation Clip Preview** and the **Clip Timeline** opens at the bottom. The soldier plays the walk clip in the viewport.

   Not replayed: the double-click. The replay opened the same clip with the start-up option `--open-asset Models/Soldier_Walk.skeletonAnim`, which takes the same route (`GameEditor.TryOpenEditorAsset`). The command was `CasaEngine.Editor.exe --remote --project <copy>/SkinnedAnimationSample/SkinnedAnimationSample.json --open-asset Models/Soldier_Walk.skeletonAnim`, on a copy that had not been used.

   ![The Soldier_Walk tab: the soldier mid-stride, the toolbar and the Inspector](../images/editor/skeletal-animation-clip-preview.png)

6. In the Inspector, read the lines under the title:
   - `Models\Soldier_Walk.skeletonAnim` and `Preview mesh: Soldier`: the file and the `.model` found for it;
   - `Preview mesh: Soldier. Blend partner: Soldier_Idle.`: the second clip the blend mode will use (the default clip of `Soldier.model`);
   - `Duration: 1,03s  Time: ...  Root Motion Δ: 0,000  Last Event: <none>`: the length of the clip, the time of the playback, the length of the last root motion step (0,000 in the replay) and the last animation event (`<none>`). The separator of the decimals follows the language of your system.
7. In the [playback bar](../editor/timeline-playback.md) of the Clip Timeline, click **Play or Pause**: the soldier freezes. Click it again to resume. Choose the speed x0.5 and turn **Loop** off to see the clip play once and hold its last pose.

   Not replayed: the clicks of this step; they are described from the code in [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md).
8. Click **Mode: Clip**. The button reads **Mode: Blend** and the **Blend Weight** row, greyed out until now, becomes active. At 0 you see the partner clip, `Soldier_Idle`; at 1 the opened clip; 0.5 is the default.

   Not replayed: the click. The replay switched the mode by the start-up option `--animation-clip-blend`, with the command of step 5 plus `--keep-open --animation-clip-blend`; the log read `[Automation] Animation clip blend: done`, the button read **Mode: Blend**, and **Blend Weight** was active. Moving the weight was not replayed.

   ![The same tab in the blend mode: the button reads Mode: Blend and Blend Weight is active](../images/editor/skeletal-animation-blend-mode.png)

9. Close the editor. The clip tab saves nothing and asks nothing: the preview never changes the `.skeletonAnim`. Closing was not replayed with the window: the replay ended each editor by its process id.
10. Run the sample in the Launcher, on the same copy:

    ```bash
    CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe <copy>/SkinnedAnimationSample/SkinnedAnimationSample.json
    ```

    A window titled `Skinned Animation Sample` opens (`WindowTitle` in the project file). It shows the soldier as a dark silhouette with its arms out, as in step 2, on a blue background. A game does not close by itself: close the window when you have looked at it.

    ![The Launcher window: the soldier as a dark silhouette with arms out, on a blue background](../images/tutorials/skinned-character-launcher.png)

## Editor actions

The operations of the editor used here, by their labels:

- Content Browser: the folder `Models`, a double-click on a `.skeletonAnim` file (replayed by `--open-asset`).
- Clip tab: **Mode: Clip** and **Mode: Blend**; Clip Timeline: **Play or Pause**, **Loop** and the speed; Inspector category **Playback** with **Apply Root Motion** and **Blend Weight**.

The tool, its settings, its limits and its undo are in [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md). Two limits matter for this tutorial: **Last Event** stays `<none>` for every clip (review D3), and **Apply Root Motion** was not tried (review D4).

To bring a changed source into the project, right-click `Soldier.model` or `Soldier.glb` in the Content Browser and choose **Reimport** (or **Reimport From...**): the model and its clips keep their ids ([assets-editor.md](../editor/assets-editor.md)). Not replayed in this tutorial.

## Required C#

Not applicable: the sample has no gameplay DLL and the tutorial writes no code. Nothing in the sample plays a clip while the game runs: the world holds no script, and the clip preview is a tool of the editor. To play a clip from code, see the playback calls in [skinned-mesh-animation.md](../engine/skinned-mesh-animation.md) and `SkinnedMeshComponent.PlayAnimation` as `CasaEngine.Demos/Demos/SkinnedMeshDemo.cs` uses it.

## Expected result

Replayed result:

- Step 2 and step 3: the capture of the editor above. The soldier is almost black in the viewport; the world of the sample holds only the `Soldier` entity: no light entity and no environment key (`DefaultWorld.world`), and the default ambient colour is 0.05 (`WorldEnvironmentSettings`, `EnvironmentResolver.LegacyAmbientColor`). The shader was not read.
- Steps 5 and 8: the clip tab, in clip mode then in blend mode (captures above).
- Step 10: the Launcher window, 1040x807 including the title bar, with the soldier in its bind pose, black, on a blue background. The capture was taken once, 8 seconds after the start: whether the soldier stays still over time was read from the sample (no code plays a clip) and not measured.

Files the replay changed in the copy: the editor wrote `editor-diagnostics.txt` in the project folder, and in one run a `.casaeditor` folder. The Launcher changed nothing. `Projects/SkinnedAnimationSample` is unchanged.

## Verification method

- In the editor, compare the Inspector of the clip tab with the lines of step 6: the path, the preview mesh, the blend partner and a duration of about 1 second for `Soldier_Walk`.
- Open another clip, for example `Soldier_Idle`, and read its `Blend partner`: for the default clip of the model itself, the tool takes the first other clip of the model (code: `AnimationClipPreviewPanel.ResolveBlendReferenceClip`; not replayed).
- Optional, on a running editor started with `--remote`: `casa-editor call panel.list --pid <pid>` lists the clip tab with the id `panel_animation_clip_<asset id>` and the title `Soldier_Walk`, `modified` false. `casa-editor call asset.open` refuses a `.skeletonAnim`. The syntax of the calls is in [editor-remote-control.md](../editor/editor-remote-control.md).
- For the Launcher, the title of the window and the picture of step 10.

## Screenshots

- `skinned-character-models-folder.png`: the editor window, 1600x900, taken by `capture.window` on the editor of step 1. It shows the world with the entity `Soldier` selected, the Inspector with its Skinned Mesh component, and the seven files of `Models` in the Content Browser. Four file names are cut by the width of the tiles (for example `Soldier_Idl-e.skeletonA-`).
- `skinned-character-launcher.png`: the Launcher window, 1040x807, copied 8 seconds after the start by a PowerShell script kept outside the repository (it starts the exe on the copy, copies the window with the Win32 call `PrintWindow`, and stops the process by its id). The Launcher has no capture option of its own; the script is not in the repository, so the row of [../images/README.md](../images/README.md) describes the scenario without a file that replays it.
- The two captures of the clip tab are in [the editor guide](../editor/skeletal-animation-editor.md#screenshots), which describes what each shows.

Not taken, to do by hand: the clip tab after a click on **Play or Pause**, after **Apply Root Motion** and after a move of a slider; the Edit menu showing `Undo Set Blend Weight`.

## Links

- Engine guide: [skeletal-animation.md](../engine/skeletal-animation.md); [skinned-mesh-animation.md](../engine/skinned-mesh-animation.md); loop period: [animation-clip-loop-period.md](../engine/animation-clip-loop-period.md).
- Editor guide: [skeletal-animation-editor.md](../editor/skeletal-animation-editor.md); asset import: [assets-editor.md](../editor/assets-editor.md); remote control: [editor-remote-control.md](../editor/editor-remote-control.md).
- Sample: `Projects/SkinnedAnimationSample` and its `README.md`.
- Architecture: [skeletal-animation.md](../architecture/skeletal-animation.md).
- Defects of [the review](../audits/retrodoc-review-skeletal-animation.md) that touch a step of this tutorial: D3 (**Last Event** stays `<none>`), D4 (root motion without the orientation of the character), D5 (a `.model` that fails to load is skipped without a message).
