# ADR-0571: Blended sprites and translucent meshes share one order

- **Status**: Proposed
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/sort-blended-sprites-with-translucent-meshes/` (decisions 2 to 6 of `design.md`; questions Q1 to Q3 are open). Would amend [ADR-0131](0131-sprites-of-equal-depth-follow-a-draw-order.md), [ADR-0163](0163-global-transparency-across-renderer-boundaries.md), [ADR-0170](0170-translucent-sprites-are-drawn-after-the-others-farthest-first.md) and [ADR-0570](0570-opaque-sprites-are-drawn-before-translucent-meshes.md).

## Context

- ADR-0570 draws the opaque sprites before the translucent meshes and leaves every blended sprite after them: a blended sprite covers a translucent mesh in front of it.
- Translucent meshes are sorted by view depth, `translucent` sprites by world Z, which is wrong for a camera that does not look towards smaller Z (ADR-0170).
- `translucent` has no effect on a sprite with a sort key, and a sprite with a `blend_mode` but without `translucent` writes depth.

How modern engines do it (excerpts of official pages, 2026-12-31). Unity sorts all renderers of the transparent queue by sorting layer, order in layer, queue, then distance ([2D renderer sorting](https://docs.unity3d.com/6000.2/Documentation/Manual/2d-renderer-sorting.html)). Godot sorts a blended sprite with the other transparent objects, `render_priority` first ([SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html), [3D rendering limitations](https://docs.godotengine.org/en/stable/tutorials/3d/3d_rendering_limitations.html)). An Unreal sprite is masked by default ([Paper 2D Sprites](https://dev.epicgames.com/documentation/en-us/unreal-engine/paper-2d-sprites?application_version=4.27)); with a translucent material it is sorted by `Translucency Sort Priority`, then back to front ([PaperSpriteComponent](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/PaperSpriteComponent?application_version=5.2)).

## Decision

- **One order** for the translucent sprites and the translucent meshes of a view: meshes of the `Overlay` queue last, then the sort key, then `draw_order`, then the view depth, the farthest first. At equal values the mesh is drawn before the sprite, then the submission decides. A mesh and a sprite without a key have the default key; a mesh has the draw order 0.
- **The depth of a sprite** is the view depth of the centre of its quad as it is drawn.
- **`draw_order` is a priority for a translucent sprite**, compared before the distance. For the other sprites it still separates equal Z only.
- **A sprite without a key that has a `blend_mode` other than `Opaque` is translucent**, with or without the flag.
- **`translucent` works with a sort key**: the sprite writes no depth and takes the place of its key.
- **The sprite queue is still not reordered for the meshes.** The meshes are merged with the run of translucent entries that starts at the cut of ADR-0570 and ends at the first entry that is not translucent or ignores depth. An empty run gives the order of ADR-0570.
- **Particles, beams and trails stay after this order.** Their renderer receives one packet per particle, without its system; the three engines sort a particle system as one object. Bringing them in is a separate change.

Rejected:

- Every blended entry in the shared order, tiles and free quads included: they rely on their place in the queue.
- `draw_order` after the distance: seen at an angle, two sprites of one plane have different depths, so it would no longer order them.

## Consequences

- A translucent mesh in front of a blended sprite is seen over it, for any camera.
- No new key, format, public API or setting, no extra draw call and no allocation. Alternating sprites and meshes costs state changes: at most `2 × min(sprites, meshes) + 1` runs.
- Data that changes: a blended sprite without the flag (it no longer hides what is behind it, it is drawn over a film, and at the native size in a view of two resolutions); a keyed sprite that already carries the flag; translucent sprites with different `draw_order` and different distances. Six worlds of the sample projects have blended sprites without the flag; none has a translucent mesh. One picture may change: in `SpriteCutsceneSample/LiveWorld` a blended sprite crosses an opaque one at the same Z, and is now always over it instead of following the submission.
- A keyed sprite with the default `sorting_layer` is over every translucent mesh, as with a sorting layer above the default one.
- Limits that stay: a translucent sprite sorted before an opaque sprite of a larger key is drawn before the meshes; opaque sprites sorted after a film are drawn after the meshes; objects that cross each other are not split.
