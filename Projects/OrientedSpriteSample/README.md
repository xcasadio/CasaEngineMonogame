# OrientedSpriteSample

A world that shows what a `StaticSpriteComponent` is drawn with: the full world transform of its component, position, orientation and scale, parents included (ADR-0151). A sprite that is a child component of a `PerspectiveCameraComponent` follows the camera and faces it.

## Objective

1. `camera` is an entity whose **root component** is a `PerspectiveCameraComponent`: vertical field of view of 45 degrees, no picture offset, posed at (800, 300, 650) with yaw, pitch and roll, so that no axis of the camera is an axis of the world. It is far from the origin of the world, which is outside its field of view (ADR-0152: the bounds of a camera and of its children stand on the camera).
2. `FarPicture` and `NearPicture` are two sprites in the `children_component` of the camera, at the local positions (0, 0, -600) and (0, 0, -240). They face the camera and follow it, whatever its orientation. Both are 960x720 pixels, larger than the 640x480 frame. `far.png` is a grid with markers; `near.png` is an opaque frame with a transparent cut-out in its middle (alpha 0, no blending: the sprite shader discards a transparent texel).
3. `box` is a 60 unit static model standing 400 units in front of the camera along its viewing axis, between the two pictures. It shows through the cut-out and hides part of the far picture.
4. `turned-sprite` is a sprite that is the root component of its own entity, with no link to the camera. Its transform holds a rotation, and it is drawn turned: the general case. It stands 330 units in front of the camera and is oriented to be seen from the front, in three quarter view.
5. `CasaEngine.PerspectiveCameraSample.PictureOffsetKeys` (the gameplay DLL of `Projects/CasaEngine.PerspectiveCameraSample`, reused: its post-build step copies the DLL next to this project file) writes `PictureOffset` of the camera from the arrow keys. The pictures, the box and the turned sprite all shift together: the offset is in the projection.
6. The images are generated, no external image is involved. The generator is `CasaEngine.Tests/Scene/OrientedSpriteSampleImages.cs`, and `OrientedSpriteSampleDataTests` checks that the committed pixels equal its output and that the data hangs together.

## Run

Build the solution first, so that the gameplay DLL is copied next to the project file, then, from the repository root:

```bash
dotnet build CasaEngine.MonoGame.sln
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/OrientedSpriteSample.json"
```

Give the Launcher an absolute path: it refuses a relative one for a project that has a gameplay DLL.

The project asks for a 640x480 window. The scale of the pictures is computed for that height (see below): resize the window and the pictures no longer cover one pixel per pixel.

## The distant world

`DistantWorld.world` is the same scene fifty times farther from its camera and fifty times larger: the pictures stand 12 000 and 30 000 units in front of the camera, the box 20 000, the turned sprite 16 500. Its camera writes its own near and far planes in its data, 100 and 40 000 (`viewport.min_depth`, `viewport.max_depth`), and keeps them when it joins the world (ADR-0153). With the default planes, 1 and 1000, the frame would be empty: everything stands beyond the far plane.

The project starts on `OrientedWorld.world`. To see the distant world, set `FirstWorldLoaded` to `DistantWorld.world` in a copy of `OrientedSpriteSample.json` kept in this folder, and give that copy to the Launcher. The frame must be the same as the one of `OrientedWorld.world`.

## The sprites that face the camera

`FacingWorld.world` shows the orientation modes of the sprites (ADR-0467), around a cube, under a camera that turns by itself. It has its own project file:

```bash
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/FacingWorldSample.json"
```

The camera is driven by `CasaEngine.PerspectiveCameraSample.TurningCamera`, which turns the `OrbitCameraComponent` of its entity. Up and Down tilt the camera; the turn stops while Space is held.

The four figures play the same animation, `Images/figure.anim2d`: two steps, and a badge that is a second part in front of the body. Their colour tells the mode.

| Sprite | Mode | What to see |
|---|---|---|
| White figure | `Planar` | Always in the xy plane of the world: seen from the side it narrows, from behind it disappears. Its badge flickers when it is seen at an angle: the parts of this mode share one depth, it is meant for a 2D camera. |
| Blue figure | `World` | Turned by its entity: seen from the side it narrows, from behind it disappears. |
| Green figure | `FaceCamera` | Always parallel to the screen, straight up on the screen, and as tall whatever the tilt of the camera. |
| Orange figure | `FaceCameraUpright` | Turns with the camera but stays vertical in the world: it leans on the screen near the edges, and gets shorter when the camera looks down. |
| Teal tile | `FaceCamera`, static sprite | As the green figure. |

What must hold at every moment of the turn: no image is mirrored (the eye is on the right of the head, the red half of the badge and the red square are on the left), the badge of the blue, green and orange figures is always whole, and the cube hides what stands behind it.

## The walker seen from eight angles

`DirectionalWorld.world` shows a directional animation (ADR-0468): one 2D animation per angle around the entity. It has its own project file:

```bash
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/DirectionalWorldSample.json"
```

The two walkers play the same set, `Images/walker.directionalAnim2d`: eight directions for five drawings, the three views of the right side being mirrors. Each walker looks at the cube in front of it. The camera turns by itself, as in the world above: Up and Down tilt it, and it stops while Space is held.

- The white walker never turns: the view changes with the camera only.
- The green walker turns on itself (`CasaEngine.PerspectiveCameraSample.TurningEntity`), so its view changes more or less often than the one of the white walker.

What must hold at every moment: the face is seen when the camera is on the side of the cube, the back when it is on the other side; the profile looks toward the cube; the step of the walk goes on when the view changes; and no view flickers when it changes.

## Sprites below the ground

`GroundWorld.world` shows the depth offset of the sprites (ADR-0470). It has its own project file:

```bash
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/GroundWorldSample.json"
```

Four figures stand around a large cube with their feet 12 units below the ground, each with a small cube beside it. The camera turns by itself, as in the worlds above: Up and Down tilt it, and it stops while Space is held.

| Figure | Mode | `depth_offset` |
|---|---|---|
| `cut-FaceCamera` (green) | `FaceCamera` | none |
| `whole-FaceCamera` (green) | `FaceCamera` | 60 |
| `cut-FaceCameraUpright` (orange) | `FaceCameraUpright` | none |
| `whole-FaceCameraUpright` (orange) | `FaceCameraUpright` | 60 |

What must hold at every moment of the turn, without touching the tilt:

- the ground cuts the legs of the figures without an offset, and never the legs of the two others;
- the large cube hides the figures that stand behind it, with or without an offset;
- a figure with an offset covers its small cube even when the cube is in front of it: the cube is nearer than the offset. This is the price of the setting. A figure without an offset is hidden by its small cube.

Tilt the camera to the level (Down): the figures with an offset are cut too, because the offset they need grows without limit.

## Blended sprites

`BlendWorld.world` shows the blending of the animated sprites (ADR-0471). It has its own project file:

```bash
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/BlendWorldSample.json"
```

Three figures stand on a ground around a large cube. They play the same animation and differ by two keys only. The camera turns by itself, as in the worlds above: Up and Down tilt it, and it stops while Space is held.

| Figure | `blend_mode` | `translucent` | What to see |
|---|---|---|---|
| `opaque` | none | none | Hides what is behind it. |
| `alpha` (colour with an alpha of 128) | `AlphaBlend` | `true` | Lets half of the ground, of the cube and of the other figures through. |
| `additive` (dark orange) | `Additive` | `true` | Lights up what is behind it, like a glow: the darker a texel, the less it shows. |

What must hold at every moment of the turn: the cube hides the figures that stand behind it, and a blended figure never cuts a hole in what stands behind it.

## The cutscene of the walker

`CutsceneWorld.world` starts `Cutscenes/walker.cutscene`, which plays the animations of a directional sprite, changes its colour and moves it along keys, without a line of game code (ADR-0477, ADR-0478). It has its own project file:

```bash
dotnet run --project CasaEngine.Launcher -- "$PWD/Projects/OrientedSpriteSample/CutsceneWorldSample.json"
```

The camera is the one of the worlds above. The cutscene repeats for ever:

1. The walker walks (`walker`, which loops, `"wait": "none"`) along `Tracks/walker-path.transformtrack`, whose keys are relative to the turned box `stage`: down one side of the box, a quarter turn, then across. It shrinks at the end of the second side, jumps to its start (a `"step"` key) and grows back.
2. It turns orange in 0.6 s while it greets: `walker-greet` raises its lantern twice, once through, and the cutscene waits for its end.
3. It turns white again and greets a second time, twice as fast.

What must hold: the greeting is seen from the side the camera is on, and goes on when the view changes; the walk starts again as soon as the second greeting ends; the path is parallel to the sides of the box, although the box is turned by 30 degrees; and the jump is a cut, with no image between its two places.

## Controls

- Right / Left: move the picture to the right / to the left (`PictureOffset.X`, half a viewport per second, from -0.5 to 0.5).
- Down / Up: move the picture down / up (`PictureOffset.Y`).
- Space: no offset.

## What to look at

- With no key pressed, the frame shows the near picture (an orange checker) with the box and the turned sprite in its cut-out, and the far picture (a blue grid, with a white cross at its centre and a coloured square in each corner) behind them.
- The pictures are tilted on the screen like the camera, roll included: they are attached to it, so they never leave their place in the frame.
- The box is a world object: it shows several faces, since the camera looks at it from the side. The turned sprite shows a yellow arrow on a teal tile, seen in three quarter view; the red square marks its top-left corner.
- Hold an arrow key: everything slides together, and the box and the turned sprite stay at the same place against the pictures.

## How the scale of the pictures was computed

At the distance d in front of a camera whose vertical field of view is `fov`, the frame is `2 * d * tan(fov / 2)` world units high. To give one pixel of the picture per pixel of the frame, a sprite of the height of the frame in pixels (480) must cover exactly that, so every unit of the sprite (one picture pixel) is scaled by

```text
scale = 2 * d * tan(fov / 2) / frame height
```

With `fov` = 0.7853982 and a frame height of 480: d = 600 gives 1.035534 (far picture), d = 240 gives 0.4142136 (near picture). The origin of each sprite is the centre of its image (the hotspot), so that it is centred on the viewing axis. The scale is data, written once in `OrientedWorld.world`: the engine offers no help for it, and it does not follow a field of view that changes at run time or a frame of another height.

## Limits

- A sprite seen from behind is not drawn, unless its mode faces the camera: the renderer culls the back faces. The turned sprite is oriented so that it is seen from the front.
- The camera must be the root component of its entity. The pictures hang below it; a camera that is not the root component does not draw its children.
- Blended sprites that are children of a turned camera can be sorted the wrong way round (the sort uses the z of the world). This sample uses opaque sprites and a cut-out, which do not depend on the sort.
- The pictures cover the frame only for small offsets: at an offset of 0.5 the edge of the pictures comes into view.
