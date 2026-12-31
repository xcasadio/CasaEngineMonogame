# CasaEngine cellular layers (mechanism)

> **Status:** Implemented
> **Verified against:** `4696b8f74`; the loader failures of the backdrop layers against `447c438ed` with the change that catches them; the submission at draw against `91dfda85c` + this change (code, tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** `CellularLayerService` and `CellularLayerComponent` implement cellular background layers (up to 200 independent sprite cells per layer with drift, period, parallax and wave motion); the document covers cell types, per-tick rules, depth, blending and limits.
> **Code:** `CasaEngine/Framework/Rendering/CellularLayers/CellularLayerService.cs`, `CasaEngine/Framework/Application/Components/CellularLayerComponent.cs`

> **PSX imitation:** this feature reproduces a behaviour of the original game (the cellular mode of its backdrop layers: cell routines, the C library `rand()` of the original binary, the fixed 320 x 240 screen) and a PlayStation hardware behaviour (the four semi-transparency modes of the GPU, applied to a layer). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

The engine mechanism behind the **cellular** mode of the backdrops: the second of the two background rendering modes of the original (`Mode == 2`). Unlike the scrolling mode ([scrolling-layers.md](scrolling-layers.md)), a cellular layer is not one tiled full texture but up to 200 independent rectangles, each its own sprite, each with its own drift, its own period, its own camera parallax. **A parallel pair, not an extension**: the two mechanisms share only the pure functions and the existing sort/merge plumbing (`RenderSortKey2D`/`SpriteBlendMode`/`RenderPass2D`); `ScrollingLayerService` is not distorted. This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).

**Engine = mechanism, DLL = policy**: the service does not know what a `.backdrop.json` companion file is nor how to build the layers; that translation stays in the consuming DLL, exactly as for the sibling mechanism.

---

## 1. Overview

```text
CellularLayerService          layer/cell definitions, WaveLut of the map, per-tick state, push contract
        ^
CellularLayerComponent        DrawableGameComponent: resolves the sheets, advances, submits every visible cell
```

Entry point from the game: `game.CellularLayerComponent.Service`. A complete use (one `FallRespawn` layer, a `RandomSource`, a layer switched off by id) is `Layers2dDemo` in `CasaEngine.Demos/Demos/Layers2dDemo.cs`.

## 2. Four cell types

`CellularCellType`, deliberately non contiguous, no value 3:

| Type | Behaviour |
|---|---|
| `Normal` (0) | drift (`DX`/`DY`) + period step, camera parallax, wrap on both axes in the 320 x 240 screen |
| `ScriptTrack` (1) | empty-body `case` in the original: **draws nothing, advances no state** (frozen, see section 8) |
| `FallRespawn` (2) | same drift and same X wrap as `Normal`, but **no wrap on Y**: a cell that leaves the bottom of the screen comes back at the top at a random abscissa |
| `WaveX` (4) | **stateless**, ignores the camera parallax completely, never moves on Y: its X position comes from two samples of a per-map `WaveLut` table, combined by a fixed formula |

## 3. The push contract and the consumption of ticks

Same contract as the sibling mechanism:

```csharp
service.SetFrame(cameraX, cameraY, ticks, cameraTarget);
```

`SetFrame` **arms** a pending frame without advancing anything; a second push before the next `Advance()` **overwrites** the first. `Advance(nextRandomUInt32)` **consumes** the frame: for each of the `ticks`: first the wave counter of the **service** (one byte for all layers, +1 per tick before the layer loop as soon as `SetLayers` has been called since the last `Clear`, even with an empty list; `SetLayers`, `Clear` and `ResetLayerRuntimeState` never set it back to 0 and the mask does not freeze it, ADR-0052), then, for each layer, the V cadence (`AnimFrameTimer`/`AnimFrameCounter`), then each cell in definition order. `nextRandomUInt32` is called only if a `FallRespawn` cell really respawns this tick (see section 5).

One integer clock; `ticks = 0` advances nothing. As for the scrolling layers, the conversion of time into ticks is the game's: `Layers2dDemo.Update` pushes one tick per `Update` (`SetFrame(0, 0, 1, _cameraTarget)`), so the cells advance one step per call, whatever the duration of the frame.

## 4. `Normal`: drift, period, wrap

```
posX += DX ; posY += DY
if PeriodX != 0 : stepX = ComputePeriodStepOr(DX, PeriodX) ; if tickX++ > |PeriodX| { posX += stepX ; tickX = 0 }
   (same on Y with PeriodY/DY/tickY)
baseX = CamXDen != 0 ? cameraX * (CamXNum / CamXDen) : 0   (idem baseY ; the factor is truncated once, signed
                                                            integer division, ADR-0052: 1/2 is 0)
sx = posX - baseX ; drawX = sx ; minX = U0 - U1
   if sx < minX       : posX += 320 - minX
   else if sx > 319   : posX += -320 + minX
(same on Y, 240 and minY = V0 - V1)
```

**Period.** The step applies when `|P|` is below the counter value from **before** its increment, then the counter returns to 0: one step every `|P| + 2` ticks (`0x8005CC64`/`0x8005CCBC` for type 0, `0x8005D218`/`0x8005D278` for type 2). The auto-scroll of `ScrollingLayerService` keeps its own rhythm, `|P|` ticks (`0x8005C7E0`).

**Drawn position.** The cell is drawn at the position computed **before** the wraps (`0x8005CCFC`/`0x8005CD00` written at `0x8005CDF0`/`0x8005CDF4`): the wraps move only the stored position, so on the tick of a wrap the cell is off screen and appears at its new place on the next tick (ADR-0050).

**The period step is an OR of signs, recomputed every tick**: `ComputePeriodStepOr(delta, period) = (delta < 0 || period < 0) ? -1 : 1`. It is **not** the exclusive OR computed once at load that `ScrollingLayerService` uses for its own auto-scroll. The two differ only when `delta` and `period` are **both negative** (OR gives -1, exclusive OR would give +1); that case is pinned by `CellularLayerServiceTests.Advance_NormalCell_BothDxAndPeriodXNegative_UsesOrOfSigns_NotTheSiblingsXor`.

## 5. `FallRespawn`: same drift, no wrap on Y

Same drift and same X wrap as `Normal`. On Y, in place of the wrap:

```
drawY = sy
if sy > 239 {
    posX = (int)nextRandomUInt32() / 102        (signed division, truncated toward 0)
    posY += -240 + (V0 - V1)
}
```

The parallax of `FallRespawn` keeps the formula run at every tick, `cameraX * CamXNum / CamXDen` (type 2 of the original, ADR-0052), unlike `Normal`. The drawn position (`drawX`, `drawY`) is the one from before the X wrap and before the respawn (`0x8005D2C0`/`0x8005D2C4` written at `0x8005D3AC`/`0x8005D3B0`), as for `Normal`.

**It draws the C library `rand()` of the original** (ADR-0050; `0x80081E6C`, `s = s * 0x41C64E6D + 0x3039`, returns `(s >> 16) & 0x7FFF`): `CellularLayerService` owns no generator; `Advance` receives the next value of that `rand()` (0 to 0x7FFF) through an injected delegate, called **once** per respawn and **only** when a cell really respawns this tick. The drawn abscissa goes from 0 to 321 (`0x8005D324`..`0x8005D340`); 320 and 321 are off screen, and the cell wraps on the next tick. `CellularLayerComponent.RandomSource` is the point where the DLL must plug its copy of the generator (a settable property; if it is called without being wired, it warns once and returns 0). `Layers2dDemo` plugs a small fixed-seed generator there so that the snow is the same at every run.

## 6. `WaveX`: stateless, fixed formula

```
idxA1 = (Y0 * AWaveY) & 0xFF
idxA2 = (WaveTick * AWavePhase) & 0xFF
aW    = WaveLut[idxA1] * WaveLut[idxA2] * AWaveAmp ;  if aW < 0 : aW += 0x7F
idxB  = (Y0 * BWaveY + WaveTick * BWavePhase) & 0xFF
bW    = WaveLut[idxB] * BWaveWeight
tSum  = (aW >> 7) + bW ;                              if tSum < 0 : tSum += 0x7F
x     = X0 + (tSum >> 7) - 8   ;   y = Y0
```

The two `+= 0x7F` are the rounding correction of the PSX signed division (an arithmetic shift of a negative rounds toward minus infinity; the correction brings it back to a truncation toward zero): **not noise, do not simplify them**. `Y0` never moves. `CellularLayerService.ComputeWaveDraw` is the pure function that carries this formula, tested with hand-computed values for both correction branches (`CellularLayerServicePureFunctionsTests`).

**If the `WaveLut` of the map is empty, the `WaveX` cell is skipped, that cell alone.** The guard of the original is a `break` **inside a `switch` case** (`GraphicManager.cs:1190-1193`): it leaves the `switch`, not the loop. A layer that mixes `WaveX` cells with `Normal` or `FallRespawn` cells therefore keeps advancing and drawing the latter (`Advance_WaveXCell_WithEmptyWaveLut_SkipsOnlyItself_AndLaterCellsStillAdvance`).

## 7. The source window is animated

The row sampled in the 256 x 256 sheet is not `V0` alone but `(V0 + phase) & 0xFF`, with `phase = (AnimFrameCounter << 8) / AnimNum`, computed when the layer state is read (`TryGetLayerState`), from `AnimFrameCounter` (which advances per layer, per tick, before the cell loop; the phase is 0 when `AnimNum <= 0`), and read by `CellularLayerComponent.Submit` through `CellularLayerService.ComputeSourceV`. The source rectangle height is `V1 - V0 + 1` and is not wrapped (see the limits).

## 8. `ScriptTrack`: frozen

Empty-body `case` in the original: draws nothing, advances no state. Transcribed as an explicit `case` (`CellularLayerService.AdvanceLayerOneTick`) that only sets `ShouldDraw = false`.

> **Unverified:** the claim of zero `ScriptTrack` cells in the shipped corpus (8360 cells measured) concerns the converted data of the game, which is not in this repository. Question left open: confirm it against the game's data.

## 9. Depth

`CellularLayerComponent.Submit` derives the render pass from `CellularLayerDefinition.Ground`, the same policy as the layers of the scrolling mode (the DLL translates `Ground` into a pass): `Ground = true` gives `RenderPass2D.Effects` (foreground, under the UI); `Ground = false` gives `RenderPass2D.Background`, with the same setback on Z by `CellularLayerConfiguration.BackgroundDepth` as `ScrollingLayerConfiguration.BackgroundDepth` (see [scrolling-layers.md](scrolling-layers.md) section 4). `Layers2dDemo` uses `Ground = true`.

> **Unverified:** that all 92 shipped cellular layers have `Ground = true` (so the `Background` branch is unused by the corpus) concerns the converted data of the game, which is not in this repository. Question left open: confirm it against the game's data.

## 10. Texture sheets

`CellularLayerDefinition.SheetTextureAssetIds` carries one texture id per `PalDex` really used by the cells of the layer (up to 8 per map, according to the converter of the game): the whole decoded 256 x 256 sheet, with no UV remapping. `CellularLayerComponent.ResolveTextures` resolves them in the same style as the sibling mechanism resolves its V-animation frames, except that there is no fallback chain: each `PalDex` is independent, a nil id or a texture that loads as null disables only the cells that reference it, never the whole layer. A warning is logged for a sheet that loads as null.

## 11. Scissor and blending

Same rule as the sibling mechanism: `Submit` never reads `GraphicsDevice`; the scissor rectangle is a parameter resolved once per drawn frame by `Draw`. Each layer carries its own `SpriteBlendMode`/tint (DLL policy), read directly from `CellularLayerDefinition.Blend`/`Tint`; no extra resolution here.

A layer that carries a `PsxSemiTransparency` other than `None` (ADR-0053, which extends ADR-0051 to the background layers) ignores its `Blend`: each cell is submitted as two entries of the same key (the per-cell key of ADR-0052 is kept) on two disjoint raw-alpha windows, the opaque texels in the opaque state then the STP texels in the state of the mode; see [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md). A mode `None` (default) keeps one entry per cell with the `Blend` of the layer.

## 12. Known limits

- **No editor, no serialization**: the `.backdrop.json` format is still read by the DLL.
- **`CellularLayerComponent.RandomSource` must be wired by the DLL** before a `FallRespawn` layer reaches `Advance()`; otherwise the default delegate warns once (a static flag, once per process) and returns 0 (the cells respawn at abscissa 0). A map without `FallRespawn` cell never reaches that path.
- **One active camera at a time**, like the sibling mechanism.
- **`Submit` submits nothing without a received push** (`FramesPushed == 0`).
- The two dead bytes of the original (`Unused0`/`Unused1`) are not represented in `CellularCellDefinition`.

  > **Unverified:** that the 8 `Cellular` fields and 16 `Cell` fields of the converter are copied 1:1 (and "up to 8 sheets per map" in section 10) concerns the converter of the game, which is not in this repository. Question left open: confirm it against the converter.
- **A texture id missing from the catalog** is logged once for each resolution, with the cause, and the cells that use it are skipped, like a texture that loads as null (section 10).
- **The cells are submitted once per drawn frame** (`Draw`), however many updates ran before ([ADR-0581](../decisions/0581-the-backdrop-layers-and-effect-quads-are-submitted-at-draw.md)). **The scissor is the device scissor read outside any render pass (D4, open question)**: see [the overview](backdrop-layers-and-screen-effects.md#limitations) and [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D4.
- **A public `ResolveTextures` is overwritten by the next `Update` (D6).** Only `Update` records the version, and the resolution resets the state of every layer (`ResetLayerRuntimeState`). See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D6.
- **An empty `SetLayers` makes the wave counter run (D10, open question).** `SetLayers` sets `_hasBackdrop = true` whatever the length of the array, and the counter advances while it is set. Whether the original does the same for a map without cellular layer is not known. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D10.
- **The source row wraps on 256, not the source height (D11, open question).** With `v + height > 256` the source rectangle goes past the bottom of the 256-row sheet. What the sampler reads there is not checked. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D11.

## 13. Layer mask (ADR-0049)

`SetLayerActive(layerId, active)` switches off or on every layer whose `LayerId` is `layerId` (the identifier given by the game, not the position in the array; an absent identifier has no effect). A layer that is off is **frozen**: `Advance` touches neither its cadence, nor the positions of its cells, and draws no value of the random stream for it (the wave counter, being the one of the service, keeps counting: ADR-0052 amends ADR-0049 on this point); `CellularLayerComponent.Submit` submits none of its cells. `SetLayers` and `Clear` make all layers active again. `IsLayerActive(index)` reads the state of a layer by its position. `Layers2dDemo` switches its snow layer by this id.

## 14. Draw order of the cells (ADR-0052)

Each cell has its own sort key, `LocalSortOffset = -index`: cell 0 is drawn last, on top, as in the original, which inserts each cell at the head of the same slot of its ordering table. The order therefore does not depend on the stability of the queue sort. The fields of the layer (pass, `SortingLayer`, `OrderInLayer`) compare first: the order between layers of distinct values does not change; two layers that share these three fields would see their cells interleaved by index.

Decisions: see [ADR-0049](../decisions/0049-background-layers-can-be-switched-off-by-identifier.md), [ADR-0052](../decisions/0052-cellular-wave-counter-truncated-type-0-parallax-and-cell-order.md) and [ADR-0050](../decisions/0050-cellular-layers-follow-the-originals-period-drawn-position-and-c-rand.md).
