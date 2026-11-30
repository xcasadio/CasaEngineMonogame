# ADR-0170: Translucent sprites are drawn after the others, farthest first, without writing depth

- **Status**: Accepted
- **Date**: 2026-11-28
- **Source**: this chantier: `ai-agent/tasks/translucent-sprites-tasks.md` (decisions D1 to D4), branch `chantier/translucent-sprites`, executed on the autonomy the author gave on 2026-11-27. Follows ADR-0131 and ADR-0151.

## Context

- `SpriteRendererComponent.CompareSpriteDisplayData` draws the larger Z first among entries without a sort key, and every such entry tests and writes depth with `LessEqual` (`_depthStencilState`).
- Under a camera that looks towards smaller Z, the larger Z is the nearer. A blended sprite in front of other sprites is then drawn before them and writes its depth: the sprites behind fail the depth test under it, and the blended sprite has blended over the clear colour instead of over them. Measured in a game whose view is a perspective camera with sprite children placed at distances in front of it: a full-screen subtractive sprite in front of the background pictures left the screen black where it covered them.
- `docs/engine/video.md` already lists this as limit O3; data could only work around it by giving the sprites one Z.

## Decision

- **`translucent`**: an optional JSON boolean on `StaticSpriteComponent`, false by default, copied by the copy constructor. Any other JSON shape fails the load with an `InvalidDataException` naming the component, the field and the value. The editor save path writes it only when it is true.
- **Order.** In `CompareSpriteDisplayData`, for two entries without a sort key: an entry that is not translucent comes before a translucent one; among translucent entries the smaller Z is drawn first, then the smaller `DrawOrder`, then the smaller `Submission`. Keyed comparisons are unchanged; the flag of a keyed sprite has no effect.
- **Depth.** A run of translucent entries is drawn with a depth state that tests with `LessEqual` and does not write depth. `IgnoresDepth` still wins over it.
- **API.** A new public overload `DrawSprite(Sprite, in Matrix, Color, SpriteBlendMode, int drawOrder, bool translucent, Rectangle, bool drawDebug)`; the existing overload without `translucent` calls it with false. Both enqueue paths assign `Translucent` on every entry, so no pooled entry keeps it from an earlier frame.
- **Additive.** With `translucent` false, a component queues the same entries as before and the order and depth of every existing world are unchanged.

## Consequences

- A blended sprite in front of other sprites blends over them, whatever its Z, as long as it is marked translucent. Nearer opaque sprites drawn earlier still hide it.
- A translucent sprite never hides what is drawn after it, including other translucent sprites nearer than it.
- The order assumes that a smaller Z is farther, as for the cameras that look towards smaller Z: the Z compared is the one of the world transform, not a depth in the view. A camera looking towards larger Z would need a view depth; deferred.
- Deferred: the flag on `VideoSpriteComponent`, on the free PSX quads and on keyed sprites.
