# PerspectiveCameraComponent

> **Status:** Implemented
> **Verified against:** `766750000`; the removal of the `view_distance` key against `a49813c42` + this change (tests); the viewport a save writes against `984095ee5` (code)
> **Verification:** code, build, tests, manual check missing
> **Summary:** `PerspectiveCameraComponent` is the engine's 3D camera, posed by its component transform, with a vertical field of view and an optional picture offset and picture scale; the document covers view, projection, data keys, limits and migration from removed cameras.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/PerspectiveCameraComponent.cs`, `CameraComponent`

A perspective camera posed by the transform of its component (ADR-0147). A world declares it with no code: where the component is, the camera is; how the component is turned, the camera looks, roll included.

It is the 3d camera of the engine (ADR-0149); there is no arc ball, look-at, targeted 2d or abstract `Camera3dComponent` class any more. The 2d camera is `Camera2dComponent`. Orbit and 2d follow are components that write the transform of this camera: see [camera-behaviour-components.md](camera-behaviour-components.md).

## View

- The view matrix is the inverse of `WorldMatrixNoScale`: the local transform of the component, the transform of its parent component, or else the root transform of the parent entity. The scale is ignored: under a scaled parent the eye is not at `Position`, and the camera position of a frame is the eye.
- With no rotation the camera looks down -Z with +Y up, like `Matrix.CreateLookAt`.
- The view follows the transform with no call to `Update`: each read of `ViewMatrix` composes the world matrix and compares it with the one of the last computation (two matrices, no allocation). Moving a parent entity is seen the same way.
- `SetPositionAndTarget(position, target)` writes the local position and a local orientation aimed at the target with `Vector3.Up` for up, without roll. For a camera with no parent this equals `Matrix.CreateLookAt(position, target, Vector3.Up)`. Under a parent both values are in the parent's frame. A target at the position, or straight above or below it, throws `ArgumentException`.

## Projection

- `FieldOfView` is the vertical angle in radians, kept whatever the shape of the viewport (ADR-0095). Default: 45 degrees (`DefaultFieldOfView`). The setter clamps it to 0.1 .. pi - 0.1.
- `PictureOffset` (a `Vector2`) shifts the picture without moving the point of view; the projection becomes off-centre. It is in fractions of the whole width and height of the viewport: a point drawn at pixel `p`, y down, is drawn at `p + (X * width, Y * height)`. A positive X moves the picture to the right, a positive Y moves it down. It can be changed at any time; the projection is recomputed at the next read.
- `PictureScale` (a `Vector2`, default (1, 1)) stretches the picture about the point where the camera axis is drawn, for pixels that are not square (ADR-0169): a point drawn n pixels right of and m pixels below that point is drawn n * X pixels right of and m * Y pixels below it. A Y of 0.9 makes the vertical focal length 0.9 times the horizontal one. The field of view applies before the scale, the offset after it, unscaled. Each component must be positive and finite, otherwise `ArgumentOutOfRangeException`.
- With an offset of (0, 0) and a scale of (1, 1) the projection is the one of every 3d camera, bit for bit.
- Measured on a 320x240 viewport: every offset from -320 to 320 whole pixels moves the picture by the number of pixels asked, to less than 0.01 pixel, at depths 2, 50 and 900.
- Measured on the same viewport: with a scale of (1.25, 0.9333), at depths 2, 50 and 900, with and without an offset, every point is drawn at its distance from the axis times the scale, to less than 0.01 pixel; the axis does not move.
- The culling frustum comes from the view and the projection, so it follows the offset and the scale.
- Everything the camera draws is scaled, its child sprites included: a picture that must keep its size divides its own scale by the picture scale.

## Data

```json
{
  "name": "PerspectiveCameraComponent",
  "type": "PerspectiveCameraComponent",
  "coordinates": {
    "position": { "x": 0, "y": 0, "z": 289.7056 },
    "scale": { "x": 1, "y": 1, "z": 1 },
    "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 }
  },
  "children_component": [],
  "viewport": { "x": 0, "y": 0, "w": 960, "h": 720, "min_depth": 1, "max_depth": 1000 },
  "fieldOfView": 0.7853982,
  "picture_offset": { "x": 0, "y": 0 },
  "picture_scale": { "x": 1, "y": 1 }
}
```

- `picture_offset` is optional: a missing key means (0, 0). `picture_scale` is optional: a missing key means (1, 1). Both are read and written through `[SerializedProperty]` (ADR-0118).
- `viewport` is expected, as for every camera: without it the default is used, with a warning. When the camera joins a world, the size of the viewport becomes the size of the screen, whatever the file says. The depths of the file, `min_depth` and `max_depth`, are kept when they are valid (the near plane above 0, the far plane above the near plane); otherwise the camera gets 1 and 1000, with a warning in the log unless both are 0 (ADR-0153). A scene must fit between the two planes; a large ratio between them lowers the precision of the depth buffer.
- The editor offers the class in the Add Component dialog as "Perspective Camera", and its inspector shows the field of view and the two depths.

## Limits

- A static sprite is drawn with its world transform (ADR-0151): a sprite of the world faces the camera only if its own orientation makes it. To keep a picture facing the camera whatever its orientation, make the sprite a child component of the camera: see [oriented-sprites.md](oriented-sprites.md).
- No cutscene action drives the offset or the scale.
- **Inspector, D20 (open question).** The inspector does not show the offset nor the scale: `PictureOffset` and `PictureScale` carry `[InspectorAdvanced]`, but `EditorPropertyRules` does not accept `Vector2` and `EditorInspectorOptions` keeps only the properties it accepts. They are set in the file or by code. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- A negative scale (a mirrored picture) is refused: it would reverse the winding of the triangles.
- `KeptTarget` (read-only) is the last target posed by `SetPositionAndTarget` or by a `CameraShot` (ADR-0355); a camera track that poses the camera clears it. A direct write of `LocalOrientation` by the game does not clear it: the next shot starts its focus from the old target. See "CameraShot" in [the cutscene document](cutscene_commandes_sequentielles_async_coroutine.md#camerashot-adr-0355). `KeptTarget` is also the aimed point of the camera occluders: marked scenery between the eye and it gives way ([camera-occluders.md](camera-occluders.md)).
- The offset shifts the whole picture: it is not a per-layer parallax. A sprite with a `ParallaxLayerComponent` keeps its own share of that shift ([parallax-layers.md](parallax-layers.md)).
- **Loading, D5.** `PerspectiveCameraComponent.Load` reads `fieldOfView` into the field, so the clamp of the setter does not apply: a value above pi - 0.1 is kept, and a value of 0 or less becomes 45 degrees at world entry without a log. A missing `fieldOfView` or `viewport` key takes the default, with a warning that names the camera, its entity and the key. See [the review](../audits/retrodoc-review-cameras-and-views.md).
- **View distance, D15 and D32.** It is not stored: `CameraComponent.Load` computes it as `max_depth - min_depth`. The `view_distance` key of older files is not read, and an editor save drops it ([ADR-0529](../decisions/0529-old-keys-of-the-project-files.md)). An editor save writes the authored position and size of the viewport, not the window size. See [the review](../audits/retrodoc-review-cameras-and-views.md) and [the sprite review](../audits/retrodoc-review-sprites.md) (D32).
- Not checked in the 2026-12-23 pass: the editor statement (the "Perspective Camera" entry of the Add Component dialog; the absence of the offset and the scale in the inspector was read in the code only) and the measured figures of "Projection" (the tests named in "Tests" ran and passed; their values were not compared with the figures). The rest of the page was read against `PerspectiveCameraComponent` and `CameraComponent`.

## Sample

`Projects/PerspectiveCameraSample`: a backdrop wider than the window, a box standing on it, the arrow keys scrolling the picture under a camera that never moves, and Page Up / Page Down stretching it vertically.

## Migrating a file that names an old camera

The loader has no translation path (ADR-0149): a component whose `type` is an old camera is reported in the log and kept as an unresolved component, and the entity has no camera. Edit the file once.

An arc ball camera:

```json
"root_component": { "type": "ArcBallCameraComponent", "fieldOfView": 0.7853982, "target": { "x": 0, "y": 1, "z": 0 }, "distance": 12, "yaw": 3.1415927, "pitch": -0.4, "...": "..." },
"components": []
```

becomes a posed camera and an orbit, with the same four values:

```json
"root_component": { "type": "PerspectiveCameraComponent", "fieldOfView": 0.7853982, "...": "..." },
"components": [
  { "id": "<a new guid>", "name": "OrbitCameraComponent", "type": "OrbitCameraComponent", "target": { "x": 0, "y": 1, "z": 0 }, "distance": 12, "yaw": 3.1415927, "pitch": -0.4 }
]
```

A look-at camera becomes a `PerspectiveCameraComponent` whose `coordinates` hold its position and its orientation.

## Tests

`PerspectiveCameraComponentTests`, `PerspectiveCameraSampleDataTests`.
