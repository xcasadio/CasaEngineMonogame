# PerspectiveCameraSample

A world whose camera is a `PerspectiveCameraComponent` (ADR-0147): a perspective camera posed by the transform of its component, with a picture offset that scrolls the picture without moving the point of view.

## Objective

1. `CameraWorld.world` declares the camera with no code: its position is the transform of the component (0, 0, 289.7056), it looks down -Z with no rotation, and its vertical field of view is 45 degrees. At that distance the picture is 240 world units high on the plane Z = 0: one unit per pixel of the backdrop.
2. `backdrop` is a 640x240 sprite on the plane Z = 0, twice as wide as what a 4:3 window shows. Four coloured columns of 160 pixels tell how far the picture has scrolled.
3. `box` is a 30 unit box (a static model with an unlit material) that stands on the yellow square drawn in the backdrop, at (100, -40).
4. The camera entity names the script `CasaEngine.PerspectiveCameraSample.PictureOffsetKeys`, from the small gameplay DLL `Projects/CasaEngine.PerspectiveCameraSample`. The script only writes `PictureOffset` from the arrow keys and `PictureScale` from Page Up and Page Down: no data-only sample can read the keyboard to act on a component.
5. `Images/backdrop.png` and `Images/box.png` are generated, no external image is involved. The generator is `CasaEngine.Tests/Scene/PerspectiveCameraSampleImages.cs`, and `PerspectiveCameraSampleDataTests` checks that the committed pixels equal its output and that the data hangs together.

6. `FollowWorld.world`, opened by the second project file `PictureFollowSample.json`, is a larger view of the same backdrop where the picture follows an entity (ADR-0609): see [Picture follow](#picture-follow).

## Run

Build the solution first, so that the gameplay DLL is copied next to the project file, then, from the repository root:

```bash
dotnet build CasaEngine.MonoGame.sln
dotnet run --project CasaEngine.Launcher -- Projects/PerspectiveCameraSample/PerspectiveCameraSample.json
```

## Controls

- Right / Left: move the picture to the right / to the left (`PictureOffset.X`, half a viewport per second, from -0.5 to 0.5).
- Down / Up: move the picture down / up (`PictureOffset.Y`).
- Page Up / Page Down: stretch / squash the picture vertically about the camera axis (`PictureScale.Y`, half a unit per second, from 0.5 to 2; ADR-0169).
- Space: no offset, a scale of one.

## What to look at

- With no key pressed, the two middle columns of the backdrop fill a 4:3 window, and the box stands on the yellow square, right of the centre.
- Hold Left: the picture slides to the left and the two right columns come into view. The box slides with the backdrop and stays on the yellow square.
- The box keeps the same faces visible during the whole scroll: the point of view does not move, only the window through which the picture is seen. Moving the camera itself would turn the box and slide it against the backdrop.
- At an offset of 0.5 the point that was in the centre of the window is on its edge.
- Hold Page Down: the backdrop and the box are squashed together towards the point where the camera axis is drawn (the centre of the window with no offset); the box stays on the yellow square and keeps its width. Scroll, then squash: the point that does not move is the one the offset moved the axis to.
- Change `picture_offset` or `fieldOfView` in `CameraWorld.world` and reload: the framing follows. Add a rotation to the camera `coordinates` and the view turns, roll included; the backdrop sprite then no longer faces the camera: it is a sprite of the world, with its own transform. `Projects/OrientedSpriteSample` shows pictures attached to a tilted camera.

## Picture follow

```bash
dotnet run --project CasaEngine.Launcher -- Projects/PerspectiveCameraSample/PictureFollowSample.json
```

The camera of `FollowWorld.world` has a `PictureFollowCameraComponent`: it follows `hero` and stays inside the edges of the backdrop, with no code. The script `PictureFollowTour` only moves the hero and changes the target. Until a key is pressed it plays a tour of 24 seconds.

| Time | What to see |
|---|---|
| 0 to 7 s | The hero walks round the backdrop and stays in the middle of the window; near an edge the picture stops and the hero goes on towards the side. Nothing outside the backdrop is ever shown. |
| 7 s | The picture goes to the friend in 1.5 s, without a jump. |
| 14 s | It comes back to the hero, who kept walking. |
| 18 s, 19.5 s | A cut to the friend, then to the hero. |
| 21 s | A camera shot of 2 s on the friend, framed by the cutscene alone. At its end the camera is back where it was and the picture follows the hero again. |

Keys: the arrows walk the hero; 1 and 2 frame the hero and the friend at once, 3 and 4 in 1.5 s; C plays the shot; T starts the tour again.

Resize the window: the picture still stops at the edges of the backdrop, whatever the shape of the window.
