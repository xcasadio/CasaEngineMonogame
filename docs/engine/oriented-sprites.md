# Oriented sprites

> **Status:** Implemented
> **Verified against:** `f79a87b32`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** A sprite component is drawn with its world transform (position, orientation, scale, parents included) or facing the camera of each view, according to its orientation mode; the document covers the modes, the depth offset, attaching a sprite to a camera, visibility and limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `AnimatedSpriteComponent.cs`, `SpriteOrientationMode.cs`, `SpriteOrientation.cs`, `CasaEngine/Framework/Rendering/SpriteDepthStep.cs`, `SpriteDepthOffset.cs`, `SceneComponent.ExpandByDrawableDescendants`, `Projects/OrientedSpriteSample`

By default a `StaticSpriteComponent` or an `AnimatedSpriteComponent` is drawn with the world transform of its component: position, orientation and scale, parents included ([ADR-0151](../decisions/0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md), [ADR-0484](../decisions/0484-an-animated-sprite-follows-the-transform-of-its-entity-by-default.md)). A turned sprite is seen turned, and a sprite follows what it is attached to. An orientation mode makes a static or an animated sprite face the camera instead ([ADR-0467](../decisions/0467-sprites-choose-how-they-face-the-camera.md)).

## Orientation modes

`StaticSpriteComponent.OrientationMode` and `AnimatedSpriteComponent.OrientationMode` take a value of `SpriteOrientationMode`. The mode can be changed at any time; the next frame uses it and the animation goes on.

| Mode | The sprite is drawn | Use it for |
|---|---|---|
| `Planar` | In the xy plane of the world; the orientation of the component is ignored. `StaticSpriteComponent` refuses it. | A 2D game whose pictures never turn. |
| `World` | With the whole world transform of its component. The default. | A panel, a sign, a picture attached to a camera. |
| `FaceCamera` | Parallel to the screen, its top along the top of the camera. | Effects, pickups, clouds, and characters seen from above. |
| `FaceCameraUpright` | Standing on the vertical axis of the world, turned about it toward the camera. | Characters and trees seen from about their own height. |

```csharp
sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;
```

In the data, the key `orientation_mode` of the component node holds the exact name of the mode:

```json
"orientation_mode": "FaceCameraUpright"
```

The key is absent when the mode is `World`, the default. An animated sprite saved without the key while `Planar` was its default now loads as `World`: add `"orientation_mode": "Planar"` to keep its drawing, which also differs by the [order of overlapping parts](#limits). Another value, a value that is not a string, or `Planar` on a static sprite, fails the load with an `InvalidDataException` that names the component, the key and the value. In the editor, the Inspector shows the mode as `OrientationMode`, with undo.

Rules of the two modes that face the camera:

- The plane is computed for each view when it is drawn, so each camera sees the sprite from the front. Nothing is written on the component: its transform, its collisions and its child components keep the pose of the entity.
- The position and the scale of the component are kept, parents included. Its orientation is ignored: turning the component, by a script or by an animation, has no visible effect.
- The sprite follows the direction of the camera, not its position: it is parallel to the screen, also near the edges of the picture.
- Both sides are drawn, so an upright sprite does not vanish under a camera that looks almost straight down. Seen from that high it looks flattened: prefer `FaceCamera` there.
- The vertical axis is the one of the simulation space policy of the world, or +Y without one.

The parts of an animated sprite keep in the plane their place, their rotation, their flips and their corners. In every mode but `Planar`, each part is a very small step nearer to the camera than the one before it, along the lines of sight, so the draw order of the animation holds at every angle.

That step is sixteen steps of a 24-bit depth buffer, so it grows with the square of the distance and shrinks with the near plane of the camera. At 460 units it is about 0.2 unit per part with a near plane of 1, but at 500 units it is about 2.4 units with a near plane of 0.1: an object closer than that in front of the sprite can then be covered by its upper parts. Keep the near plane as far as the scene allows.

## Depth offset

A sprite whose picture goes below the ground, or through a wall, is cut there. `StaticSpriteComponent.DepthOffset` and `AnimatedSpriteComponent.DepthOffset` make it nearer to the camera for the depth test only, by a distance in units of the world ([ADR-0470](../decisions/0470-a-sprite-comes-nearer-to-the-camera-by-a-distance-of-the-world.md)):

```csharp
sprite.DepthOffset = 12f;
```

```json
"depth_offset": 12.0
```

The default is 0, and the key is then absent. A negative or infinite value, or one that is not a number, is refused: `ArgumentOutOfRangeException` in code, `InvalidDataException` at load, with the component, the key and the value. In the editor, the Inspector shows it as `DepthOffset`, with undo.

- The picture on the screen does not move, and neither do the transform, the collisions, the bounds and the sort order of the sprite. Each view brings the sprite toward its own camera, in a perspective and in an orthographic projection.
- It works in the modes `World`, `FaceCamera` and `FaceCameraUpright`. It has no effect in `Planar`, where the Z and the draw order decide.
- All the parts of an animated sprite come nearer together, and keep their order.
- **The sprite covers every object that stands less than this distance in front of it**: a low wall, the feet of another character. Choose the smallest value that is enough.
- An offset larger than the room in front of the camera is reduced, without a message: the sprite stays behind the near plane, and whole.

For a flat ground and an orthographic camera that looks down by an angle `a`, when a length `s` of the picture is below the ground, the smallest offset is:

| Mode | Offset | `s` = 5, `a` = 30° |
|---|---|---|
| `FaceCamera` | `s / tan(a)` | 8.7 |
| `FaceCameraUpright` | `s / sin(a)` | 10 |

Under a perspective camera, use `s / sin(a)` in both modes, where `a` is the angle below the horizon of the line of sight that goes through the bottom of the picture: it is smaller for a distant sprite. This holds for a camera that is level or looks down. When the camera is almost level the value has no limit; raise the origin of the sprite instead.

Two sprites with the same offset keep their real order. To separate two meshes that lie in one plane, use the [depth bias of their material](material-depth-bias.md).

## What a sprite follows

- Its own transform: `coordinates` (or `local_transform`) in the data, `LocalPosition`, `LocalOrientation` and `LocalScale` in code.
- The component it is a child of (`children_component` in the data, `AddChildComponent` in code), else the root component of the parent entity of its entity.
- The quad of the sprite is sized by its source rectangle and placed by its origin, in the local xy plane, facing the local +z.

## Attaching a picture to a camera

There is no dedicated component: make the sprite a child component of the camera.

```json
"root_component": {
  "type": "PerspectiveCameraComponent",
  "fieldOfView": 0.7853982,
  "...": "...",
  "children_component": [
    {
      "type": "StaticSpriteComponent",
      "spriteDataName": "far",
      "coordinates": {
        "position": { "x": 0, "y": 0, "z": -600 },
        "scale": { "x": 1.035534, "y": 1.035534, "z": 1 },
        "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 }
      },
      "...": "..."
    }
  ]
}
```

- The camera looks down its local -z: at the local position (x, y, -d) the sprite lies in the plane z = -d of the camera and faces it, whatever the orientation of the camera, roll included.
- Several pictures at several distances occlude one another and the 3d objects between them through the depth buffer. The sprite shader discards a transparent texel, which writes no depth: a cut-out needs no blending and does not depend on the draw order.
- The picture offset of the camera (`picture_offset`, ADR-0147) shifts the pictures with everything else: scrolling a picture larger than the frame is a write of that offset.
- **The camera must be the root component of its entity.** An entity draws its root component, which goes down into its children; a camera that is not the root does not draw its children.

## One pixel of the picture per pixel of the frame

At the distance d in front of a camera of vertical field of view `fov`, the frame is `2 * d * tan(fov / 2)` world units high. A sprite whose every picture pixel must cover one pixel of a frame `H` pixels high takes the scale

```text
scale = 2 * d * tan(fov / 2) / H
```

The scale is data: the engine offers no help for it, and it does not follow a field of view or a frame height that changes at run time.

## Visibility

The world draws an entity when its bounds meet the frustum. The bounds of an entity count its drawable child components, and the bounds of a camera stand on the camera (ADR-0152): a picture attached to a camera is drawn wherever the camera stands. A child that is a physics component, and what hangs under it, do not count; what hangs under a root that is itself a physics component does.

The bounds of a sprite that faces the camera are a box around a sphere centred on its component, large enough for every direction of the camera.

## Limits

- **A sprite seen from behind is not drawn** in the modes `Planar` and `World`: the renderer culls back faces.
- **A sprite that goes through the ground is cut** by the depth test, like any other geometry. With `FaceCamera`, a sprite placed by its feet leans back when the camera looks down, and what is drawn below its origin goes under the ground. A [depth offset](#depth-offset) shows it whole.
- **A depth offset cannot tell the ground from another object**: the sprite also covers what stands less than the offset in front of it.
- **In `Planar`, the parts of an animated sprite share one depth.** Under a perspective camera that sees them at an angle, one part can flicker through another. Use another mode in a 3D world.
- **In `Planar`, without a `DepthSortable2DComponent`, overlapping parts are in the reverse order**: each part goes a little further along -z as its draw order grows, so the lowest draw order is in front under a camera that looks along -z. In the other modes, and in `Planar` with a sort key, the highest draw order is in front.
- **A sprite carried by a dynamic body follows the rotation of that body**, since the body writes the orientation of its parent: `PhysicsBaseComponent.Update` gives its `Parent` the orientation that turns the dynamic component like the body, only when the world executes physics components. In a planar simulation space the body only turns about z (the planar policy sets `angular_factor` to (0, 0, 1) when it is left at (1, 1, 1)), and the sprite turns in its own plane; elsewhere a body that tips over turns its sprite in 3d, which can end up seen from behind. A zero in `angular_factor` locks the matching axis of the body (`BepuPhysicsEngine.LockInverseInertiaAxes`). See [ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md).
- **Blended sprites are sorted by the z of the world.** Under a turned camera, two blended sprites can be sorted the wrong way round, whether they are static or animated. It does not show between two additive sprites, whose sum has no order. Opaque sprites and cut-outs do not depend on the sort.
- `VideoSpriteComponent` has no orientation mode: it ignores the orientation of its component.
- The sort key of a `DepthSortable2DComponent` is computed from the `Position` of the sprite component, where the sprite is drawn, the parents included ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- The debug border and origin of a sprite are flat: they take the place and the size the transform gives, not its rotation. The collision outline of a static sprite follows its rotation and its mirrors, as its body does ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)).

## Sample and tests

- `Projects/OrientedSpriteSample`: a tilted camera far from the origin, two pictures attached to it, a box between them, a turned sprite of the world; the arrow keys change the picture offset. Its world `FacingWorld.world`, started by `FacingWorldSample.json`, shows one animated sprite per mode and a static sprite that faces the camera, around a cube, under a camera that turns. Its world `GroundWorld.world`, started by `GroundWorldSample.json`, shows sprites whose feet are below the ground, with and without a depth offset. Its world `BlendWorld.world`, started by `BlendWorldSample.json`, shows an opaque, an alpha blended and an additive animated sprite around a cube. Its world `DirectionalWorld.world` shows a walker with one view per angle ([directional-animations.md](directional-animations.md)).
- `StaticSpriteWorldTransformTests` (corners queued on the renderer), `EntityBoundsWithChildrenTests` (visibility), `OrientedSpriteGpuTests` (pixels read back from a real device), `OrientedSpriteSampleDataTests`.
- Orientation modes: `SpriteOrientationTests` (the plane), `AnimatedSpriteOrientationTests` and `StaticSpriteOrientationTests` (what the renderer receives, bounds), `SpriteOrientationSerializationTests` (the key), `SpriteOrientationGpuTests` (pixels, and the default mode on a turned, mirrored sprite of several parts).
- Depth offset: `SpriteDepthOffsetCalculationTests` (the calculation and the near plane), `SpriteDepthOffsetTests` (what the renderer receives), `SpriteDepthOffsetGpuTests` (pixels, and the two formulas above).
