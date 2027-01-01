# Parallax layers

> **Status:** Implemented
> **Verified against:** `028c5e470`
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** `ParallaxLayerComponent` makes a layer of the static sprite of its entity: it keeps a share of the movement of the view, scrolls alone and repeats over the whole view, in 2D and in perspective; the document covers its keys, the placement rule, the cutscene action, the editor and the limits.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/ParallaxLayerComponent.cs`, `StaticSpriteComponent.cs`, `CasaEngine/Framework/Rendering/ParallaxLayers/`, `CasaEngine/Content/Shaders/LayerSprite.fx`, `CasaEngine.EditorServices/Rendering/EditorParallaxLayerService.cs`, `CasaEngine.Editor/Runtime/ParallaxLayersViewRules.cs`, `CasaEngine.Editor/Controls/ComponentEditors/ParallaxLayerComponentEditor.cs`

A sky that stays in front of the camera, hills that move slower than the ground, clouds that pass alone, leaves that go by faster than the scene: each is a static sprite with a `ParallaxLayerComponent` next to it ([ADR-0612](../decisions/0612-a-parallax-layer-component-moves-the-sprite-of-its-entity-for-each-view.md)). The component has no picture. The image, the distance, the blend, the tint and the order stay those of the [static sprite](static-sprite-component.md), so a layer can stand between two models or two sprites, and the sprite actions of a cutscene work on it.

Use it for every new layer. [ScrollingLayerService](scrolling-layers.md) is the older mechanism, fed by the game at each step; it stays for the games that use it.

![The parallax layers demo: a sky with clouds, far hills under a mist, an orange box over the ground and bushes in front](../images/engine/parallax-layers-demo.png)

## Usage

One entity, one image, one layer: **the static sprite must be the root component of the entity.**

```json
{
  "name": "ParallaxLayerComponent",
  "type": "ParallaxLayerComponent",
  "view_share": { "x": 0.3, "y": 1.0 },
  "scroll_speed": { "x": -12.0, "y": 0.0 },
  "offset": { "x": 0.0, "y": 0.0 },
  "repeat_size": { "x": 512.0, "y": 0.0 }
}
```

| Key | Default | Meaning |
|---|---|---|
| `view_share` | (1, 1) | The share of the movement of the view the layer keeps on the screen. 1: moves as the world. 0: stays in front of the view. Between the two: looks farther. Above 1: looks closer. Below 0: goes the other way |
| `scroll_speed` | (0, 0) | How fast the layer moves alone, in world units per second |
| `offset` | (0, 0) | Moves the layer from the place of its sprite, in world units; the share does not multiply it |
| `repeat_size` | (0, 0) | The distance between two copies of the image, in world units; 0 or less: no repetition on that axis |

- The axes are those of the sprite: x towards its right, y towards its top, its rotation included. **The scale of the sprite does not change these four values**: an image of 256 units drawn at a scale of 1.5 closes on itself with a `repeat_size` of 384.
- With the default values the sprite is drawn as without the component.
- A value that is not finite is refused.
- Adding, removing, enabling or disabling the component acts on the next draw, in the editor too.

In code:

```csharp
var sky = new Entity { Name = "sky", RootComponent = new StaticSpriteComponent { SpriteAssetId = skyId } };
var layer = new ParallaxLayerComponent { ViewShare = Vector2.Zero, RepeatSize = new Vector2(512f, 0f) };
sky.AddComponent(layer);

layer.ScrollSpeed = new Vector2(-12f, 0f);      // at once, the layer goes on from where it is
layer.StartScrollSpeed(Vector2.Zero, 1.5f);     // slows down to a stop in 1.5 s
layer.ResetScroll();                            // back to where it was before it scrolled
```

`Scroll` tells how far the layer has scrolled. It is not saved.

## Where a layer is drawn

**A layer is at the place of its sprite when the middle of the view is over it.** When the view moves away, the layer keeps `view_share` times the movement that an object of the world has on the screen, at the same place.

- "Over it" is measured straight from the camera to the plane of the sprite, then corrected by the picture offset of the projection. The zoom changes nothing.
- It works with any camera, without a case per type: a 2D camera, a perspective camera that moves, and a perspective camera that stays while its picture is shifted ([`PictureOffset`](perspective-camera-component.md)). In the last case a layer parallel to the picture moves by exactly its share of the shift, whatever its distance.
- The place is computed for each view, from that view alone. Two views of one world each show their own, and a cut or a teleport is right from the first frame. A scene capture ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)) taken from the camera of a view shows the layer where that view does.
- The layer moves inside the plane of its sprite: its distance to the camera and its place in the draw order do not change.
- **A camera shake is not a movement of the view.** During a shake (ADR-0417), a layer with a share of 0 shakes with the scene, like a sprite. A picture that must not shake belongs to the interface.

For a share of 0, moving the entity inside its plane changes nothing on the screen: use `offset`. `MoveSprite` moves a layer by `view_share` times the distance asked.

### A layer made of several images

Write one entity per image, each with its component and the same settings. Their scrolls stay equal when they start together. Images placed at the same point need nothing more: an opaque image and an additive one that move together are two entities with two `draw_order`. Images placed apart see their gap multiplied by the share; to keep it, give each one `offset = (its place - common place) x (1 - view_share)`.

## Repetition

The copies cover all that the view sees of the plane, at any window size and any zoom: there is no number of copies to set. The layer is one draw with four vertices, whatever the number of copies, and there is no seam between two copies. An image taken from a sheet repeats without its neighbours.

- A distance above the size of the image leaves a gap. A distance below it cuts the image; the log says it once.
- The [screen texel snap](static-sprite-component.md), the billboard mode, the blend modes and the two-resolution views work as for a sprite.
- The draw order reads the place of the sprite's own copy. Two blended layers of the same plane need two `draw_order`.

## Scrolling

The layer advances with the time of the world: a pause stops it, and the time scale applies. The result does not depend on the frame rate. Changing the speed never makes the layer jump. A hidden entity goes on scrolling; a disabled component does not.

In a cutscene, `ScrollLayer` changes the speed ([fields](cutscene_commandes_sequentielles_async_coroutine.md#sprite-repeat-and-exit-on-input-actions-adr-0129)):

```json
{ "type": "ScrollLayer", "entity": "sky", "speed": { "x": 0.0, "y": 0.0 }, "duration": 1.5 }
```

It ends at once, and the layer keeps its speed after the cutscene. Showing, hiding and tinting a layer are done with `ShowSprite`, `HideSprite` and `TintSprite`.

## In the editor

- **Inspector.** The four settings, with undo. A message at the top of the component says when the layer cannot act as its settings say: the root of the entity is not a static sprite, the entity has another static sprite, or it has a second `ParallaxLayerComponent` (only the first one is applied). The log gives the same warning when the component becomes active.

![The inspector of a parallax layer whose entity has no static sprite as its root: the Setup message above the settings, and the Parallax button in the toolbar of the view](../images/engine/parallax-layers-inspector.png)

- **World viewport.** A layer is shown at its place, `offset` and copies included, so that it can be posed with the gizmo. The "Parallax" toolbar button makes the layers move with the camera of the view, as in the game; it is off by default and kept in the [editor preferences](../editor/editor-preferences.md). Play, the piloted camera, the camera preview and the cutscene preview always show the movement. The view of the entity editor follows the same button.
- **Selection.** A click takes the copy at the place of the sprite, not the others.

## Limits

- A camera that turns without moving does not slide the layer, even with a share of 0.
- `Position` stays the place in the world, and so do the collision bodies of the sprite: neither follows the picture.
- The gizmo and the selection box stay at the place of the sprite, while `offset` and the movement of the view move the picture. A click takes the whole placed image, even the part that a smaller `repeat_size` cuts.
- A plane seen at an angle stops repeating just before its horizon: the copies are drawn up to 1000 times the distance from the camera to the plane. A camera inside the plane sees nothing of it.
- A layer beyond the far plane of the camera, or closer than the near one, is not drawn, like any object.
- Two opaque planes almost at the same depth may flicker, like two sprites. Move them apart.
- Changing `repeat_size` while the game runs moves every copy except the placed one.
- A game that writes `Offset` at its steps sees the layer move by steps. Use the speed.
- Only the shakes of the engine are left out, and they need a perspective camera. A game that shakes by moving the camera, or its `PictureOffset`, moves the view.
- There is no frame animation of a layer, and a cutscene changes only its speed.

## Demo

`ParallaxLayersDemo` ("Parallax layers", theme 2D and tile maps): see [demos-check-notes.md](demos-check-notes.md#parallax-layers).
