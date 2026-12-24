# Directional animations

> **Status:** Implemented
> **Verified against:** `a3dc5e75e`
> **Verification:** code, tests, build, demo
> **Summary:** How to give an animated sprite one view per angle around its entity: the `.directionalAnim2d` asset, how `AnimatedSpriteComponent` loads and plays it, how the angle is measured and the view chosen, mirrored views, and what stays the same whatever the camera.
> **Code:** `CasaEngine/Framework/Assets/Animations/DirectionalAnimation2d.cs`, `DirectionalAnimation2dData.cs`, `DirectionalAnimation2dDirection.cs`, `DirectionalAnimation2dAngles.cs`, `CasaEngine/Framework/Assets/Loaders/DirectionalAnimation2dDataLoader.cs`, `CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs`, `DirectionalSpriteView.cs`, `Projects/OrientedSpriteSample`

## Objective

A character drawn as sprites in a 3D world needs several drawings: its face, its sides, its back. A directional animation groups them in one asset. The game plays one name, such as `walk`, and the engine shows the view that matches the side the camera sees.

The decision is [ADR-0468](../decisions/0468-directional-animations-are-an-asset-led-by-their-first-direction.md).

## Concepts

- **Set** (`DirectionalAnimation2dData`): the asset, a named list of directions. The extension is `.directionalAnim2d`.
- **Direction** (`DirectionalAnimation2dDirection`): an angle, the `.anim2d` shown from that angle, and an optional mirror. A set has any number of directions, at any angles.
- **Angle**: measured around the vertical axis of the world, from the forward of the entity (its local -Z) to the camera, in degrees.

| Angle | The camera is | The drawing shows |
|---|---|---|
| 0 | in front of the entity | its face |
| 90 | on its left | its left side |
| 180 | behind it | its back |
| 270 | on its right | its right side |

- **First direction**: the first of the list. It drives the time, the events and the collisions, whatever the camera shows.

## Features

### Choice of the view

At each draw, for each view of the frame, the component measures the angle and shows the nearest direction (`DirectionalSpriteView.ComputeAngleDegrees`, `DirectionalAnimation2dAngles.FindNearest`). Two directions equally near, within 0.001 degree: the first of the list wins. There is no margin and no memory of the previous frame, so two cameras that draw the same entity each see their own view.

- With a perspective camera, the position of the camera counts. With an orthographic camera, its look direction counts.
- Only the horizontal part counts: a camera that rises above the entity keeps the same view.
- The pose is the one of the component, parents included. Turn the entity and the view changes.
- The vertical axis is the one of the simulation space policy of the world, or +Y without one.
- The choice does not depend on the [orientation mode](oriented-sprites.md#orientation-modes) of the sprite.

### One time for every view

A change of view never restarts the animation: the new view is shown at the current time. The first direction alone raises the authored events, `AnimationFinished` and `AnimationLooped`, follows the [logical clock](animation2d.md#logical-clock-of-animation-ends) and owns the collision volumes. A game therefore runs the same with another camera, with several cameras or with none.

A direction shorter than the first one holds its last image; a longer one is cut. When a set is loaded, a warning is logged once for each direction that differs from the first one in duration or in animation type.

### Mirror

`flip_x` mirrors the whole composed animation around the origin of the sprite: the positions, rotations, flips and corners of every part. Five drawings are then enough for eight directions.

## Prerequisites

- One `.anim2d` per drawn view, in the asset catalog (see [animation2d.md](animation2d.md)). Give all of them the same duration and the same animation type.
- An `AnimatedSpriteComponent`. In a 3D world, give it the orientation mode `FaceCameraUpright` or `FaceCamera`, or its image stays in the xy plane of the world.

## Configuration

A set, from `Projects/OrientedSpriteSample/Images/walker.directionalAnim2d` (shortened: the file has eight directions):

```json
{
  "id": "1f918747-94d3-5ea7-b829-6558f067c30d",
  "name": "walker",
  "directions": [
    { "angle_degrees": 0.0, "animation_id": "a1b0281c-0bfb-54f6-947e-ce4f08eafd4d" },
    { "angle_degrees": 45.0, "animation_id": "186977fc-83c5-50e8-a080-b7ed0785df18" },
    { "angle_degrees": 315.0, "animation_id": "186977fc-83c5-50e8-a080-b7ed0785df18", "flip_x": true }
  ]
}
```

| Key | Meaning |
|---|---|
| `angle_degrees` | A finite number. Values outside 0 to 360 are accepted and mean the same angle modulo 360. |
| `animation_id` | The id of a `.anim2d` asset of the catalog. |
| `flip_x` | Optional, `false` when absent. |

The component lists its sets under `directional_animations`, an optional key next to `animations`:

```json
"animations": [],
"directional_animations": [ "1f918747-94d3-5ea7-b829-6558f067c30d" ],
"orientation_mode": "FaceCameraUpright"
```

`directional_animations` is written only when it holds an id, so existing files do not change.

## Required components

`AnimatedSpriteComponent`, on any entity. It does not draw its child components, whatever it plays (see [animation2d.md](animation2d.md#limitations), D16): hang the sprite and the other visible parts of the entity below a common parent.

## Visible lifecycle

1. When the component enters a world, it loads its plain animations, then its sets with every animation and every sprite of their directions.
2. The first plain animation starts. Without a plain animation, the first set starts.
3. `Update` advances the first direction only.
4. `Draw` chooses the direction for the view being drawn and shows it at the current time.

## C# usage

Play a set by its name, as a plain animation. The component looks among its plain animations first, then among its sets:

```csharp
animatedSprite.SetCurrentAnimation("walk", forceReset: false);
```

It returns `false` when the component has neither. Playing the set that already plays does nothing, unless `forceReset` is true. `PlayAnimation` takes a loop, a speed and a start for one playback, and a cutscene plays a set with `PlaySpriteAnimation` (ADR-0477): see [animation2d.md](animation2d.md).

- `CurrentDirectionalAnimation` is the set being played, or null while a plain animation plays. `CurrentAnimation` is then the animation of its first direction.
- `DirectionalAnimations` lists the sets of the component.
- `AddDirectionalAnimation` adds a set built in code: a `DirectionalAnimation2d`, made of a `DirectionalAnimation2dData` and of the `Animation2dData` of each direction, in the same order.

These members are exercised by `CasaEngine.Tests/Animation` and by `CasaEngine.Tests/Scene/DirectionalSpriteViewTests.cs`.

## Verified examples

- `Projects/OrientedSpriteSample/DirectionalWorldSample.json`: two walkers with eight directions, three of them mirrored, under a camera that turns; one of them turns too. Its [README](../../Projects/OrientedSpriteSample/README.md) says what to look at. It was run on 2026-12-23 for about twenty seconds: in sixteen captures of the window, each walker showed its face, side or back as its place and the camera asked, turned toward its cube, mirrored views included. The author tried it and approved it on 2026-12-23.
- `OrientedSpriteSampleDataTests` loads the data of this world and checks that one turn of the camera shows each direction exactly once.

## Editor integration

The asset has its own document, with a preview and an angle slider, and the Inspector of an animated sprite chooses its sets: see [directional-animations-editor.md](../editor/directional-animations-editor.md).

## Constraints

- A set has a name of its own among the animations of a component: a set that shares its name with a plain animation or with another set is refused when the component enters the world.
- Put in the first direction collision volumes that are valid for every view.
- A mirrored view swaps left and right: an item held in one hand, a scar or a text changes side. Draw that view when it matters.

## Limitations

- No vertical directions: a view from above needs its own handling in the game.
- No margin at the border between two views. When the camera stays exactly on a border and trembles, the view can change back and forth. The turning cameras of the sample do not cause it: their angle never goes back, and one turn shows each view once.
- The bounds of a component that plays a set are a cube that holds every direction at every time: a sprite just outside the screen can be submitted.
- The images of every direction are loaded together.
- A set that is changed on disk while the game or the editor holds it in memory is not read again, even by a component that starts to use it later: assets are shared.
- With a 2D camera that looks along -Z, an entity that is not turned is seen from behind, so it shows its 180 degree view.

## Performance

- The choice of the view and its display allocate nothing (covered by a test).
- Each component keeps one sampler per direction of each of its sets. The state of a view is sampled again only when its time changes.
- The memory cost of the images of a real set was not measured.

## Common errors

Loading a set fails with an `InvalidDataException` that names the file, the set and the direction when:

- the list of directions is empty;
- an angle is missing or is not a finite number;
- two directions have the same angle, within 0.001 degree, modulo 360;
- `animation_id` is missing, is not an id, or is not a `.anim2d` of the catalog;
- `flip_x` is not a boolean.

Two animations with the same name, one of them a set: `InvalidOperationException`, which names the component and the animation.

The wrong side is shown: check the forward of the entity (local -Z), then the angles of the set.

## Links

- Editor guide: [directional-animations-editor.md](../editor/directional-animations-editor.md).
- [animation2d.md](animation2d.md), [oriented-sprites.md](oriented-sprites.md), [sprites.md](sprites.md), [physics-and-collision.md](physics-and-collision.md).
- ADR: [0468](../decisions/0468-directional-animations-are-an-asset-led-by-their-first-direction.md), [0467](../decisions/0467-sprites-choose-how-they-face-the-camera.md), [0046](../decisions/0046-a-logical-tick-clock-for-2d-animation-ends.md).
