# ADR-0612: A parallax layer component moves the sprite of its entity for each view

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-parallax-layer/` (decisions 1 to 9 of `design.md`, questions O1 to O6).

## Context

- A layer that scrolls on its own, follows a share of the view or stays fixed in front of it cannot be placed in a world: a sprite stays where it is, once. A game moves sprites from its code on every frame, and the editor shows nothing.
- `ScrollingLayerService` scrolls layers on whole steps, for one camera, from values the game pushes on every frame, without editor or file.
- A material can scroll its texture (ADR-0324), but knows nothing of the view.

How modern engines do it (official pages read on 2027-01-01). Godot has a node of its own, [Parallax2D](https://docs.godotengine.org/en/stable/classes/class_parallax2d.html), that moves the sprites under it: `scroll_scale`, `autoscroll`, `scroll_offset`, `repeat_size`. Its [tutorial](https://docs.godotengine.org/en/stable/tutorials/2d/2d_parallax.html) asks for an image as large as the view or a repeat count, and for one copy of the nodes per view. In the pages read, Unity and Unreal have no such component but its parts: a [tiled sprite](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/SpriteDrawMode.Tiled.html) and a [texture offset](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Material-mainTextureOffset.html), a [Panner](https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine) in a material.

They differ on camera shakes. In Godot the shake is the `offset` of the camera, which its [source](https://github.com/godotengine/godot/blob/4.5-stable/scene/2d/camera_2d.cpp) counts in the position given to the layers: a layer with a scale of 0 does not shake. Unity applies it [to the transform of the camera](https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineImpulseListener.html) and keeps the raw position beside it; the script of the layer chooses. Unreal adds it [to the final view](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Engine/APlayerCameraManager), as [ADR-0417](0417-camera-shakes-offset-the-view.md) does.

## Decision

- **D1. A component beside the sprite.** `ParallaxLayerComponent` has `view_share`, `scroll_speed`, `offset` and `repeat_size`, and no image. It acts on the static sprite that is the root component of its entity: one entity, one image, one layer, the rule the sprite actions of cutscenes already have. Without such a root it does nothing, and the inspector says so; it also says when the entity holds another static sprite or a second layer component. A layer made of several images is one entity per image, with the same settings. The three lengths are in world units along the axes of the sprite, its scale left out. With the defaults, the sprite is drawn as without the component.
- **D2. The share of the view.** For each view, the layer is drawn at `O + C × (1 − view_share) + offset + scroll`. `O` is the origin of the sprite. `C` is the foot of the camera on the plane of the sprite, plus the shift of the picture read in the projection at that distance, measured from `O`. A layer is thus in its place when the middle of the view passes over it. 1 follows the world, 0 stays fixed in front of the view, a negative value is allowed. The view and projection of the frame are the only input: no case per camera type, nothing kept from one frame to the next.
  The view is read **without the shakes of the camera** (`RenderFrame.UnshakenView`). A shake is then not a motion of the view: the shaken picture draws the layer as an ordinary sprite at its place, whatever its share, so a fixed layer shakes with the scenery.
  An image captured from the camera of a view ([ADR-0568](0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)) crops the projection, so it also hands over the unshaken view and the whole projection of that view for this calculation.
- **D3. No order of its own.** The entry follows [ADR-0571](0571-blended-sprites-and-translucent-meshes-share-one-order.md), with the blend, the sort key and the draw order of the sprite. The layer moves in its plane, so the distance of a layer parallel to the picture does not change. A repeated layer is sorted by its placed copy, not by the centre of the repeated quad.
- **D4. One quad, repeated by the shader.** On a repeated axis the quad covers the part of the plane the view can show, and the pixel shader brings each pixel back into one cell, inside the rectangle of the image. A cell larger than the image leaves a gap; a smaller one cuts the image, with a warning.
  The quad is finite in every view. In perspective the repeat stops at the far plane or at 1,000 times the distance from the camera to the plane, whichever is nearer, because the 3D camera of the editor has an infinite far plane. A plane that faces the camera is covered whole; a tilted one stops a few pixels before its horizon; one seen edge-on queues nothing.
- **D5. Every view draws the entity of an active layer**, as an "Always Visible" effect ([ADR-0584](0584-the-effect-decides-its-loop-and-emitter-flags-take-effect.md)). A view that cannot show the plane queues nothing.
- **D6. Scroll.** The scroll is the integral of the speed over the scaled time of the world. Changing the speed never moves the layer at once. `StartScrollSpeed` ramps the speed linearly over seconds, with the exact integral.
- **D7. Cutscenes.** `ScrollLayer` (`entity`, `speed`, `duration`) changes the speed and returns at once; the speed stays after the cutscene. On a game-driven clock it is refused with a duration, which follows the time of the world.
- **D8. Editor.** The view that edits a world shows the layer in its place, with its repeat. A "Parallax" button, off by default, applies the share with the camera of that view. Camera preview, piloted view, cutscene preview and Play always show the motion. A click takes the copy placed by the author only.
- **D9. `ScrollingLayerService` stays as it is** and receives nothing new. Its removal is a separate change, which the author decides.

Rejected:

- properties on the static sprite: every sprite of every world would show them;
- every sprite of the entity: a sprite does not draw its children, so the root would have to be another component, out of reach of the sprite actions of cutscenes;
- a component with its own image: a second copy of the sprite settings, out of reach of the sprite actions of cutscenes;
- the world origin as the reference of the share, as in Godot: a layer placed elsewhere is drawn away from its place;
- a shake counted as a motion of the view, as in Godot: a fixed sky would stay still behind scenery that shakes;
- one entry per copy: hundreds of entries for a small image in a large window;
- a wrapping sampler: it repeats a whole texture, not an image of a sheet, and leaves no gap;
- a flat model with a scrolling material: no share of the view, and two ways to make the same layer.

## Consequences

- A sky, far hills or a fixed mist need no game code and are set in the inspector. Split views are right without copies.
- A layer costs one entry per sprite and view whatever the size of the window, with no allocation, and one more shader.
- Additive: no file to convert; a world without the component is drawn and saved as before.
- With a share other than 1, the layer is not drawn at the position of its entity. With a share of 0, moving the entity in its plane changes nothing: `offset` does. `MoveSprite` moves it by the share of the distance.
- A camera that turns without moving does not slide the layer, even with a share of 0: a sky box or a sprite facing the camera does that.
- Two images of one layer placed apart are drawn closer by the share: each takes `offset = (its place − common place) × (1 − view_share)` to keep the gap. The world origin of Godot would keep it without an offset.
- On a plane that is not parallel to the picture, the share is not an exact percentage of pixels.
- Only the shakes of the engine are left out. A game that shakes by moving the camera or its `PictureOffset` moves the view.
- The collision bodies of the sprite stay at its place in the world. The scroll is not saved with a game.
