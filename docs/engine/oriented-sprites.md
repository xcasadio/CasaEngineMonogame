# Oriented sprites

> **Status:** Implemented
> **Verified against:** `a01c8b470`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** A sprite component is drawn with its world transform (position, orientation, scale, parents included) or facing the camera of each view, according to its orientation mode; the document covers the modes, attaching a sprite to a camera, visibility and limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `AnimatedSpriteComponent.cs`, `SpriteOrientationMode.cs`, `SpriteOrientation.cs`, `CasaEngine/Framework/Rendering/SpriteDepthStep.cs`, `SceneComponent.ExpandByDrawableDescendants`, `Projects/OrientedSpriteSample`

By default a `StaticSpriteComponent` is drawn with the world transform of its component: position, orientation and scale, parents included ([ADR-0151](../decisions/0151-a-sprite-is-drawn-with-the-world-transform-of-its-component.md)). A turned sprite is seen turned, and a sprite follows what it is attached to. An orientation mode makes a static or an animated sprite face the camera instead ([ADR-0391](../decisions/0391-sprites-choose-how-they-face-the-camera.md)).

## Orientation modes

`StaticSpriteComponent.OrientationMode` and `AnimatedSpriteComponent.OrientationMode` take a value of `SpriteOrientationMode`. The mode can be changed at any time; the next frame uses it and the animation goes on.

| Mode | The sprite is drawn | Use it for |
|---|---|---|
| `Planar` | In the xy plane of the world; the orientation of the component is ignored. Default of `AnimatedSpriteComponent`; `StaticSpriteComponent` refuses it. | A 2D game. |
| `World` | With the whole world transform of its component. Default of `StaticSpriteComponent`. | A panel, a sign, a picture attached to a camera. |
| `FaceCamera` | Parallel to the screen, its top along the top of the camera. | Effects, pickups, clouds, and characters seen from above. |
| `FaceCameraUpright` | Standing on the vertical axis of the world, turned about it toward the camera. | Characters and trees seen from about their own height. |

```csharp
sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;
```

In the data, the key `orientation_mode` of the component node holds the exact name of the mode:

```json
"orientation_mode": "FaceCameraUpright"
```

The key is absent when the mode is the default of the component. Another value, a value that is not a string, or `Planar` on a static sprite, fails the load with an `InvalidDataException` that names the component, the key and the value. In the editor, the Inspector shows the mode as `OrientationMode`, with undo.

Rules of the two modes that face the camera:

- The plane is computed for each view when it is drawn, so each camera sees the sprite from the front. Nothing is written on the component: its transform, its collisions and its child components keep the pose of the entity.
- The position and the scale of the component are kept, parents included. Its orientation is ignored: turning the component, by a script or by an animation, has no visible effect.
- The sprite follows the direction of the camera, not its position: it is parallel to the screen, also near the edges of the picture.
- Both sides are drawn, so an upright sprite does not vanish under a camera that looks almost straight down. Seen from that high it looks flattened: prefer `FaceCamera` there.
- The vertical axis is the one of the simulation space policy of the world, or +Y without one.

The parts of an animated sprite keep in the plane their place, their rotation, their flips and their corners. In every mode but `Planar`, each part is a very small step nearer to the camera than the one before it, along the lines of sight, so the draw order of the animation holds at every angle.

That step is sixteen steps of a 24-bit depth buffer, so it grows with the square of the distance and shrinks with the near plane of the camera. At 460 units it is about 0.2 unit per part with a near plane of 1, but at 500 units it is about 2.4 units with a near plane of 0.1: an object closer than that in front of the sprite can then be covered by its upper parts. Keep the near plane as far as the scene allows.

## What a sprite follows

- Its own transform: `coordinates` (or `local_transform`) in the data, `LocalPosition`, `LocalOrientation` and `LocalScale` in code.
- The component it is a child of (`children_component` in the data, `AddChildComponent` in code), then the root component of the parent entity of its entity.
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
- **A sprite that goes through the ground is cut** by the depth test, like any other geometry. With `FaceCamera`, a sprite placed by its feet leans back when the camera looks down, and what is drawn below its origin goes under the ground.
- **In `Planar`, the parts of an animated sprite share one depth.** Under a perspective camera that sees them at an angle, one part can flicker through another. Use another mode in a 3D world.
- **A sprite carried by a dynamic body follows the rotation of that body**, since the body writes the orientation of its parent: `PhysicsBaseComponent.Update` copies the world rotation of the dynamic body into the local orientation of its `Parent`, only when the world executes physics components. In a planar simulation space the body only turns about z (the planar policy sets `angular_factor` to (0, 0, 1) when it is left at (1, 1, 1)), and the sprite turns in its own plane; elsewhere a body that tips over turns its sprite in 3d, which can end up seen from behind. A zero in `angular_factor` locks the matching axis of the body (`BepuPhysicsEngine.LockInverseInertiaAxes`). `PhysicsBaseComponent.Update` writes the world pose of the body into the local transform of the parent as it is; a `TODO bug` comment in the code says so. See [the review](../audits/retrodoc-review-sprites.md) (D34).
- **Blended sprites are sorted by the z of the world.** Under a turned camera, two blended sprites attached to the camera can be sorted the wrong way round. Opaque sprites and cut-outs do not depend on the sort.
- `VideoSpriteComponent` has no orientation mode: it ignores the orientation of its component.
- The sort key of a `DepthSortable2DComponent` is computed from the summed position of the sprite.
- The debug shapes of a sprite (border, origin, collisions) are flat: they take the place and the size the transform gives, not its rotation.

## Sample and tests

- `Projects/OrientedSpriteSample`: a tilted camera far from the origin, two pictures attached to it, a box between them, a turned sprite of the world; the arrow keys change the picture offset. Its world `FacingWorld.world`, started by `FacingWorldSample.json`, shows one animated sprite per mode and a static sprite that faces the camera, around a cube, under a camera that turns. Its world `DirectionalWorld.world` shows a walker with one view per angle ([directional-animations.md](directional-animations.md)).
- `StaticSpriteWorldTransformTests` (corners queued on the renderer), `EntityBoundsWithChildrenTests` (visibility), `OrientedSpriteGpuTests` (pixels read back from a real device), `OrientedSpriteSampleDataTests`.
- Orientation modes: `SpriteOrientationTests` (the plane), `AnimatedSpriteOrientationTests` and `StaticSpriteOrientationTests` (what the renderer receives, bounds), `SpriteOrientationSerializationTests` (the key), `SpriteOrientationGpuTests` (pixels).
