# ADR-0301: A sprite may pick its texel from its position on the screen

- **Status**: Accepted
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/screen-texel-snap-tasks.md` (decisions D1 to D5; D2 adjusted by the measure of T1.2 and by T1.3)

## Context

A consumer project draws a backdrop as several layers of `StaticSpriteComponent` at different depths in front of a perspective camera. Each layer is scaled by its depth, so all of them project to the same rectangle of the screen with the same texel size. At a non-integer number of pixels per texel (4.5 at 1920 x 1080 for 240 design lines), one-pixel seams appear along tile edges: at a pixel whose centre falls on a texel edge, two layers do not pick the same texel, and a pixel of a back layer that should stay hidden shows through.

Facts of the code at `main` (`17a61fe3`):

- A sprite entry is a unit quad scaled to its source rectangle, with texture coordinates equal to the source rectangle over the texture size and no offset, drawn by `SpriteBatch.fx` with point sampling (`SpriteRendererComponent.DrawSprite`, `Draw`). The texel is the one the rasterizer's interpolated coordinate falls in. That coordinate carries the rounding of each layer's own matrices.
- `PsxQuad.fx` already picks its texel itself (floor, then a read at the texel centre), because Direct3D 11 only guarantees 8 sub-texel bits (ADR-0068). Its rule assumes an orthographic projection at a constant factor.
- The engine runs on DesktopGL: built-in effects compile as `vs_3_0` / `ps_3_0`.

## Decision

- **D1. The property.** `StaticSpriteComponent.ScreenTexelSnap` (`bool`, default `false`), key `"screen_texel_snap"`. It is read at load (a non-boolean value fails, naming the component and the key), copied by the copy constructor, and written by the editor only when `true`.
- **D2. The grid.** At each `Flush`, for an entry with the property, the CPU projects onto the viewport of the target the top-left corner of the source rectangle and its neighbours one texel away (world, view, projection, in double precision). From them it takes the origin of the grid and the number of pixels per texel in x and y (`ScreenTexelGrid`). The origin is rounded to a quarter of a pixel, the texel size to 1/1024 of a pixel. The plan first chose 1/256 and 1/4096. The GPU test measured origins 0.04 pixel apart for two layers of a camera far from the origin of the world, because the scene matrices are single precision; the coarser steps absorb that. A real backdrop showed more (T1.3): with the camera 421 units from the origin of the world, the layer 0.125 unit in front of it got a texel of 4.5009766 pixels and an origin a quarter of a pixel away from the six others. The view, inverted in single precision, rounds its translation to about 3e-5 units; that error is the same in units for every layer, but not in pixels for a layer that close. So, for an entry owned by a `SceneComponent`:
  - the world is the product, in double precision, of the single-precision local matrices, which are exact: the quad of the entry, the component, its parents and the root of its parent entity (the order of `WorldMatrixWithScale`);
  - the view is the inverse, in double precision, of the camera's world matrix without scale, built the same way from its local matrices. The camera comes with the frame: `RenderFrame.Camera`, a new property set by `RenderFrameFactory`. The rebuilt view is used only if it is the frame's view up to single-precision rounding (relative 1e-4); otherwise, as for a camera whose view is built another way, or a frame without a camera, the frame's view is kept;
  - the projection is the frame's.
  Another owner keeps the entry's world matrix and the frame's view. If the projected quad is not an axis-aligned rectangle with a constant texel size (rotation about the view axis, tilt, a point behind the camera), the entry is drawn on the plain path, with one warning per component.
- **D3. The effect.** A new built-in effect, `ScreenTexelSprite.fx`:
  - The vertex shader passes its clip position as a plain varying.
  - The pixel shader rebuilds the screen position from it (pixels of the viewport, y down) and snaps it to the exact pixel centre (`floor + 0.5`).
  - It picks `texel = floor((centre - origin) / size + 1/4096)` and adds the corner of the source rectangle.
  - It reads that texel at its centre with `tex2Dlod`.
  - A texel outside the source rectangle is discarded.
  - The rest is the pixel logic of `SpriteBatch.fx`: raw-alpha window, rejection at alpha ≤ 0.01, `Color`, `DecodeColor4`.
  - No system value is read: `VPOS` has its own vertical convention under OpenGL.
- **D4. The rest is unchanged.** Same blend, depth, culling and scissor as a plain entry; only the effect differs. The plain path and `DrawPsxQuad` are unchanged.
- **D5. This record.** ADR-0068 is not rewritten; it points here with a "See also" line.

## Consequences

- Layers that share a screen grid pick the same texel at every pixel, at any window size. Measured by `ScreenTexelSnapGpuTests`, the witness pixels without and with the property are:

  | Size | Pixels per texel | Without | With |
  |---|---|---|---|
  | 1440 x 1080 | 4.5 | 6016 | 0 |
  | 1092 x 819 | 3.4125 | 371 | 0 |

- The picture may move by up to an eighth of a pixel, and the texel size may differ from the exact one by up to 1/2048 of a pixel: about a quarter of a pixel at the far edge of a 512-texel layer.
- Limit: two layers whose exact origin lies, within the remaining error (far below a hundredth of a pixel in double precision), at the middle of a quarter-pixel step may still round apart. A backdrop whose layers share their hotspot and lie on a picture centred in a whole number of pixels is far from that case.
- One more effect switch per snapped entry, and, per entry on the CPU, a few double-precision projections and one double-precision matrix product per level of its transform chain. No allocation, except the first warning of a component without a grid.
- `RenderFrame` gains the `Camera` property (additive): null for a frame built from matrices only.
- The property is honoured on both submission paths of `StaticSpriteComponent`: by z and draw order, and by sort key.
