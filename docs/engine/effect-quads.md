# Effect quads

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests
> **Summary:** `EffectQuadService` and `EffectQuadComponent` draw, every frame, a list of free PS1 quads pushed by the game through `SpriteRendererComponent.DrawPsxQuad`; the document covers the quad value, the service, the component and limits.
> **Code:** `CasaEngine/Framework/Rendering/EffectQuads/EffectQuadService.cs`, `EffectQuad.cs`, `CasaEngine/Framework/Application/Components/EffectQuadComponent.cs`

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free textured quad of the PS1, drawn through `SpriteRendererComponent.DrawPsxQuad`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

The engine side of the effects of a consuming project (ADR-0071): a game pushes, every drawn frame, a list of **free PS1 quads** with their
sheet, raw texture window, four world corners, PSX mode and sort key, and the engine draws them through
`SpriteRendererComponent.DrawPsxQuad` ([sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md), ADR-0068). **Engine = mechanism,
game DLL = policy**: the service knows nothing of what an effect is, how its quads are built or where its sheets come from.

```text
EffectQuadService      sheet texture ids + the last pushed frame of EffectQuad values, no GPU type
        ^
EffectQuadComponent    GameComponent: resolves the sheets, submits every quad of the frame
```

Entry point from the game: `game.EffectQuadComponent.Service`.

## `EffectQuad`

A plain value (`CasaEngine.Framework.Rendering.EffectQuads.EffectQuad`):

| Field | Meaning |
|---|---|
| `SheetIndex` | Index into the sheets given to `SetSheets`. |
| `Window` | The raw texture window of the PS1 data (`u, v, w, h`, texels). A mirrored axis names its window one texel back, so the origin may be -1: the clamped sampler reads it as column or row 0. |
| `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight` | World positions (units = PS1 pixels, **y up**), in the order of the PS1 data. The mirror is in the corners, the window is never flipped. |
| `Mode` | `SpritePsxSemiTransparency`: `None` is opaque; `Mode0` to `Mode3` draw the opaque texels, then the STP texels with the blend of the mode (ADR-0051). |
| `SortKey` | `RenderSortKey2D` of the quad in the sprite pass. |

## `EffectQuadService`

No GPU type, so it is tested headless.

- `SetSheets(ReadOnlySpan<Guid>)` copies the texture asset ids, `Guid.Empty` for a sheet the producer does not have, and raises
  `SheetsVersion` (even for the same ids: the caller decides when its sheets change).
- `SetFrame(ReadOnlySpan<EffectQuad>)` copies the quads (the internal array only grows). **The frame persists** until the next `SetFrame` or
  `Clear`: a frame in which the game pushes nothing draws the previous one again, so a producer that wants nothing drawn pushes an empty frame.
- `Clear()` empties the sheets and the frame and raises `SheetsVersion`.
- Reads: `SheetsVersion`, `SheetCount`, `GetSheetId(i)`, `QuadCount`, `GetQuad(i)`.

## `EffectQuadComponent`

Same house pattern as `CellularLayerComponent`; `ComponentUpdateOrder.EffectQuads` comes right after `CellularLayers`.

- Each `Update` (a drawn frame submits only when `QuadCount` is above 0): if `SheetsVersion` changed, the sheets are resolved through `AssetContentManager.Acquire<Texture>` (the counted handles are
  released at the next resolution and at `Dispose`, ADR-0037); then every quad of the frame is submitted.
- The submission is from `Update`, not `Draw`: the game pushes from `GameManager.UpdateWorld`, which runs before every component `Update`. The
  frame persists, so each drawn frame submits it once; a fixed time step that ran several updates per drawn frame would queue it several
  times (the code comment of `EffectQuadComponent` says the game of this repository does not use one; `IsFixedTimeStep` is a project setting, see the limits).
- `ResolveTextures(Func<Guid, Texture2D>)` is the public seam of a demo or a test. It **records the version it resolves**, so the next `Update`
  does not resolve that version again through the catalog (the synthetic texture is not overwritten).
- A sheet that fails to load (a null texture or an exception of the loader, a missing catalog entry included) is logged once at resolution and
  its quads are skipped. A sheet index out of range, an absent sheet (`Guid.Empty`) or a failed one: the quad is skipped, silently.
- `Submit(SpriteRendererComponent, Rectangle scissor)` calls `DrawPsxQuad(texture, window, TL, TR, BL, BR, Color.White, 0f, in key, mode,
  scissor)` for each quad, in the order of the frame: `Color.White` and z = 0 because the polygon of the original is drawn raw, the corners
  go through unchanged (no flip). The scissor is the device scissor, resolved like `CellularLayerComponent`, never read inside `Submit`.
- **The component does not sort.** The order is the one of the sprite pass, from `RenderSortKey2D`: the producer fixes it with the key (the
  consuming DLL gives image `k` of `N` the local offset `N - 1 - k`, so that image 0 is drawn last, on top).

## Tests

No demo shows this feature. `EffectQuadServiceTests` and `EffectQuadComponentSubmissionTests` (`CasaEngine.Tests/Rendering/EffectQuads/`) cover the service and the component; they check what is submitted, not the pixels drawn.

## Limits

- Like every free quad, the quads are resampled at the output resolution (ADR-0068): exact at k = 1 and for 1:1 quads at any factor.
- The service holds one frame and one list of sheets; several producers would need several services.
- **Several updates before one draw queue the frame several times (D3, open question).** `Update` submits the persistent frame at every call and the queue is emptied only by the flush of the view. With `IsFixedTimeStep` on, copies of one quad with the same key and depth pile up; for a mode other than opaque each copy blends with the previous. Whether the engine must support that is not decided. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D3.
- **The scissor is read in `Update` (D4, open question).** `ResolveScissorRectangle` returns `GraphicsDevice.ScissorRectangle` outside any render pass, while the comment of `Submit` says the device scissor is never used. Whether the rasterizer states of the sprite renderer apply it is not checked. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D4.
- This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).
