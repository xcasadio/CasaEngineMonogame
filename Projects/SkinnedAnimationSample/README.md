# SkinnedAnimationSample

An editor sample with a rigged character and its animation clips, to see a `.skeletonAnim` document in the standard viewport (ADR-0300). It has no gameplay DLL, no screen and no camera: it is meant to be opened in the editor, not run.

## Content

- `Models/Soldier.glb`: a rigged soldier with four clips (`Idle`, `Run`, `TPose`, `Walk`), a copy of `CasaEngine.Demos/Content/SkinnedMesh/Soldier.glb`.
- `Models/Soldier.skeleton`, `Models/Soldier.model` and `Models/Soldier_<clip>.skeletonAnim`: the assets the editor import writes for that file (`EditorAssetImportService.ImportFile`, ADR-0298), one clip asset per animation.
- `DefaultWorld.world`: one entity, `Soldier`, whose `SkinnedMeshComponent` shows `Soldier.model` in its bind pose. The editor automation needs a world with an entity.

## Open

From the repository root, after building `CasaEngine.Editor.MonoGame.sln`:

```bash
CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe --project Projects/SkinnedAnimationSample/SkinnedAnimationSample.json --open-asset Models/Soldier_Walk.skeletonAnim
```

Or open the project in the editor and double-click a `.skeletonAnim` file in `Models` in the Content Browser.

## What to check

- The soldier plays the clip in the standard viewport, framed when the tab opens; the editor camera orbits, pans and zooms during playback.
- The toolbar above the view has Pause, `Mode: Clip` / `Mode: Blend` and Reset. Blend mixes the clip with the default clip of the model, `Soldier_Idle`; for `Soldier_Idle` itself, with the first other clip of the model.
- The Inspector shows the source, Loop, Apply Root Motion, Speed, Blend Weight, the status and the duration and time of the clip.
