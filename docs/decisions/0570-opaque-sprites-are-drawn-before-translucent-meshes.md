# ADR-0570: Opaque sprites are drawn before translucent meshes

- **Status**: Accepted
- **Date**: 2026-12-29
- **Source**: this chantier: `openspec/changes/draw-translucent-meshes-after-opaque-sprites/` (decisions 1 to 4 of `design.md`). Completes [ADR-0163](0163-global-transparency-across-renderer-boundaries.md): its shared order of the translucent meshes stays, the moment they are drawn changes.

## Context

- The translucent meshes of a view are drawn after the last mesh renderer and before the sprites (ADR-0163). They write no depth, so an opaque sprite behind them, drawn later, covers them. A game that uses large opaque sprites as scenery loses every translucent mesh in front of them.
- A sprite is opaque with a cut-out by default and writes depth. `Translucent` (ADR-0170) and `IgnoresDepth` (ADR-0034) entries write none. An entry with a blend mode but without `Translucent` blends and writes depth.
- The sprite renderer can already draw its sorted queue in two passes (ADR-0333), but "depth-writing entries first" moves a film, which ignores depth, in front of the sprites sorted after it.

How modern engines do it (official pages read on 2026-12-29): Unity renders `Transparent` "after Geometry and AlphaTest, in back-to-front order" ([RenderQueue](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rendering.RenderQueue.html)); the base pass of Unreal "renders opaque and masked materials" and translucency comes later ([Graphics Programming Overview](https://dev.epicgames.com/documentation/en-us/unreal-engine/graphics-programming-overview-for-unreal-engine)); in Godot "transparent materials are drawn after opaque materials" ([3D rendering limitations](https://docs.godotengine.org/en/stable/tutorials/3d/3d_rendering_limitations.html)), and a sprite chooses with `alpha_cut` ([SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html)). In Unity and Godot a sprite is translucent by default and is sorted together with the translucent meshes.

## Decision

This is a first step: opaque first. Sorting blended sprites together with translucent meshes, as Unity and Godot do, is left to a separate decision.

- **Order of a view**: opaque meshes, opaque and cut-out sprites, translucent meshes, blended sprites, particles, 3D lines.
- **The sorted sprite queue is cut at one point, never reordered.** The cut is right after the last opaque entry that precedes the first entry that ignores depth: a veil or a film keeps covering everything drawn before it.
- **The translucent meshes are drawn at the slot of the first sprite renderer that follows the last mesh renderer**, between its two parts. Without one, they stay right after the last mesh renderer. The order of the other renderers does not change.
- **No setting, no new key, no public API.** A view without a translucent mesh flushes its sprites once, as before.

Rejected:

- One back-to-front list of blended sprites and translucent meshes. It would also fix a translucent mesh in front of a blended sprite, but sort keys, draw orders and Z have no equivalent in view depth, so 2D images could change. It can follow for `translucent` sprites without a sort key.
- Moving the opaque sprites up to the mesh renderers. A renderer that a view adds between them, and that writes no depth, would then cover the sprites meant to be in front of it.

## Consequences

- A translucent mesh is visible in front of an opaque or cut-out sprite, and hidden behind one. At exactly the same depth the mesh now wins.
- A translucent mesh that writes depth no longer makes the sprite behind it disappear.
- A renderer added between the mesh renderers and the sprites is now drawn before the translucent meshes. ADR-0163 drew it after them.
- A blended sprite still covers a translucent mesh in front of it, as before.
- A blended sprite without `translucent` that is sorted before an opaque one hides a translucent mesh behind it, because it writes depth. The remedy is `translucent`, as between sprites.
- Limit: `translucent` has no effect on a sprite with a sort key (`DepthSortable2DComponent`), because the keyed draw calls do not receive it. Such a blended sprite always writes depth. Passing the flag to keyed entries is a separate change.
- A `translucent` sprite without a sort key takes the default key (`YSortedWorld`) and is sorted before an opaque sprite keyed `Foreground` or `Effects`, so it is drawn before the cut. A translucent mesh behind it now blends over it; the order was right before. Without any sort key the case does not exist.
- An opaque sprite sorted after an entry that ignores depth is still drawn after the translucent meshes, so it still covers them. A veil or a fade (`ScreenEffects`) sorts last, and a film with a smaller Z than the scenery sorts after it: the cut is right. A film with a larger Z sorts first, and a film without a key sorts before sprites keyed `Foreground`: the defect remains for the sprites after it. The sort follows world Z, not the distance to the camera. Going past the film was rejected: it would stop covering the translucent meshes.
- Editor views, both colour pipelines and off-screen images drawn through `DefaultViewPipeline.FlushRenderers` follow the same order. A view in two resolutions (ADR-0333) already did.
- Cost: no extra draw call and no allocation; one more setup of the sprite pass in a view that has translucent meshes.
