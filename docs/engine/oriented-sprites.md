# Oriented sprites

> **Status:** Implemented
> **Verified against:** `be615027a`; camera-facing mode against `084e17dd3`
> **Verification:** code, build, tests
> **Summary:** A `StaticSpriteComponent` is drawn with its full world transform (position, orientation, scale, parents included), so a sprite can be turned, attached to a camera or drawn facing the camera of each view; the document covers usage, visibility and limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs`, `SpriteBillboardMode`, `SpriteRendererComponent.GetFaceCameraWorld`, `SceneComponent.ExpandByDrawableDescendants`, `Projects/OrientedSpriteSample`

A `StaticSpriteComponent` is drawn with the world transform of its component: position, orientation and scale, parents included (ADR-0151). A turned sprite is seen turned, and a sprite follows what it is attached to.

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

## Facing the camera of each view

A sprite that is not a child of a camera can still face it: `"billboard": "FaceCamera"` (`StaticSpriteComponent.Billboard`, `SpriteBillboardMode.FaceCamera`, ADR-0452), like Godot's `SpriteBase3D.billboard`.

```json
{
  "type": "StaticSpriteComponent",
  "spriteDataName": "marker",
  "billboard": "FaceCamera"
}
```

- When the queue is flushed for a view, the rotation of the world matrix of the sprite is replaced by the world rotation of the camera of that view (the inverse of the rotation of the view matrix); its world position, the lengths of its world axes (its scale) and the mirrors of the scales are kept, and the quad and the origin of the sprite are applied in front, as without the mode. With split screen, each view sees the sprite face it.
- A negative X or Y scale, of the sprite or of a parent, mirrors the facing picture on that axis; two negatives on one axis cancel, mirrors on X and Y together show a half turn, a negative Z changes nothing. The rotations are dropped, those of a mirrored parent too.
- The sprite follows its parents in position: under an entity that turns, or under a bone attachment (ADR-0426, ADR-0402), it moves with them and keeps its orientation on the screen.
- Only the drawing changes. `LocalOrientation`, the world matrices, `Position`, the collision bodies and the sort key (the z of the translation of the entry) are those of the component.
- Every path of the renderer that draws a static sprite uses the facing matrix: the plain draw, the screen texel snap (ADR-0301), whose grid is then computed from the drawn matrix, and the depth draw of a view drawn in two resolutions (ADR-0333).
- The bounding box in the mode is a cube that holds the quad in any orientation: centred on the world position of the component, of half side the distance from it to the farthest corner of the local box at world scale. A view does not cull a sprite whose own orientation would put it out of the frustum.
- Absent, or `None`, the sprite is drawn by its world transform as before.

## One pixel of the picture per pixel of the frame

At the distance d in front of a camera of vertical field of view `fov`, the frame is `2 * d * tan(fov / 2)` world units high. A sprite whose every picture pixel must cover one pixel of a frame `H` pixels high takes the scale

```text
scale = 2 * d * tan(fov / 2) / H
```

The scale is data: the engine offers no help for it, and it does not follow a field of view or a frame height that changes at run time.

## Visibility

The world draws an entity when its bounds meet the frustum. The bounds of an entity count its drawable child components, and the bounds of a camera stand on the camera (ADR-0152): a picture attached to a camera is drawn wherever the camera stands. A child that is a physics component, and what hangs under it, do not count; what hangs under a root that is itself a physics component does.

## Limits

- **A sprite seen from behind is not drawn**: the renderer culls back faces.
- **A sprite carried by a dynamic body follows the rotation of that body**, since the body writes the orientation of its parent: `PhysicsBaseComponent.Update` gives its `Parent` the orientation that turns the dynamic component like the body, only when the world executes physics components. In a planar simulation space the body only turns about z (the planar policy sets `angular_factor` to (0, 0, 1) when it is left at (1, 1, 1)), and the sprite turns in its own plane; elsewhere a body that tips over turns its sprite in 3d, which can end up seen from behind. A zero in `angular_factor` locks the matching axis of the body (`BepuPhysicsEngine.LockInverseInertiaAxes`). See [ADR-0431](../decisions/0431-dynamic-body-driven-in-world-coordinates.md).
- **Blended sprites are sorted by the z of the world.** Under a turned camera, two blended sprites attached to the camera can be sorted the wrong way round. Opaque sprites and cut-outs do not depend on the sort.
- `AnimatedSpriteComponent` and `VideoSpriteComponent` are not oriented: they still ignore the orientation of their component.
- The sort key of a `DepthSortable2DComponent` is computed from the `Position` of the sprite component, where the sprite is drawn, the parents included ([ADR-0432](../decisions/0432-world-pose-follows-the-matrices.md)).
- The debug border and origin of a sprite are flat: they take the place and the size the transform gives, not its rotation. The collision outline of a static sprite follows its rotation and its mirrors, as its body does ([ADR-0443](../decisions/0443-a-rectangle-collision-volume-turns-around-its-centre.md)).
- **Facing the camera** (`billboard`): the gizmo of the editor shows the orientation of the component, not the drawn one; the rotation is replaced as a whole, with no roll of the sprite in the plane of the image; there is no mode with a fixed axis (Godot `BILLBOARD_FIXED_Y`) and no billboard for 3D models; the scales of the bones of a skeleton pose do not mirror it; the sort key and the debug shapes use the plain matrix, so two overlapping translucent facing sprites whose origin is off centre can sort differently from what the screen shows; with the screen texel snap, the grid of a facing sprite is computed in single precision from its drawn matrix, not along the chain in double precision (ADR-0301), so two layers far from the origin of the world can disagree by a texel.

## Sample and tests

- `Projects/OrientedSpriteSample`: a tilted camera far from the origin, two pictures attached to it, a box between them, a turned sprite of the world; the arrow keys change the picture offset.
- `StaticSpriteWorldTransformTests` (corners queued on the renderer, facing matrix), `EntityBoundsWithChildrenTests` (visibility), `OrientedSpriteGpuTests` (pixels read back from a real device), `OrientedSpriteSampleDataTests`, `StaticSpriteBillboardTests` (key and bounds of the facing mode), `FaceCameraSpriteGpuTests` and `PerLayerResolutionGpuTests.AFacingLayerTurnedEdgeOn_HidesTheMeshBehindIt_InTheDepthDraw` (facing mode on a real device).
