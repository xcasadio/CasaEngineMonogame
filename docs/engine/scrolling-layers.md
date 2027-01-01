# CasaEngine scrolling layers (mechanism)

> **Status:** Implemented
> **Verified against:** `4696b8f74`; the loader failures of the backdrop layers against `447c438ed` with the change that catches them; the scrolling layers without a configuration against `99874affb` with the change that holds them; the submission at draw against `91dfda85c` + this change (code, tests); the ticks of the demo over the elapsed time against `c8eb3e76f + this change` (tests); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`
> **Verification:** code, build, tests, demo
> **Summary:** `ScrollingLayerService` and `ScrollingLayerComponent` implement scrolling background layers (camera parallax, auto-scroll, frame animation per integer logic tick, optional full-screen tint); the document covers the push contract, placement, depth, blending and limits.
> **Code:** `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs`, `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs`

> **PSX imitation:** this feature reproduces a behaviour of the original game (its scrolling backdrop layers: integer parallax, auto-scroll and V-animation cadence, all advanced one logic tick at a time) and a PlayStation hardware behaviour (the four semi-transparency modes of the GPU, applied to a layer and to its tint). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

The engine mechanism behind the scrolling backgrounds: camera parallax, auto-scroll and V-animation cadence, per integer logic tick, for a set of layers and an optional full-screen tint. The architecture pattern is the same as the screen effects ([screen-effects.md](screen-effects.md)) and the audio: a service without GPU type plus a thin component. This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).

**For a new layer, use `ParallaxLayerComponent`** ([parallax-layers.md](parallax-layers.md), ADR-0612): it is set in the editor, placed for each view and repeated at any window size. This service is kept unchanged for the games that use it; what it still has of its own is the frame animation of a layer, the full-screen tint and the four semi-transparency modes.

**Engine = mechanism, DLL = policy**: the service does not know what a `.backdrop.json` companion file is, what a `Tiles`/`Cellular` mode is, nor how to translate `Ground`/`BlendMode` into pass, blend and tint. That translation stays in the consuming project's DLL, outside this repository, exactly as the fade separates the engine mechanism from the PSX fidelity rules.

---

## 1. Overview

```text
ScrollingLayerService          layer/tint definitions, per-tick state, push contract
        ^
ScrollingLayerComponent        DrawableGameComponent: resolves the textures, advances, submits the quads
```

Entry point from the game: `game.ScrollingLayerComponent.Service`. A complete use (configuration, layers, push each update, `Clear`) is `Layers2dDemo` in `CasaEngine.Demos/Demos/Layers2dDemo.cs`.

## 2. The push contract and the consumption of ticks

Each frame, the caller (the DLL) pushes the scroll state of the frame:

```csharp
service.SetFrame(scrollX, scrollY, ticks, cameraTarget);
```

`SetFrame` **arms** a pending frame (`HasPendingFrame`, `PendingTicks`) without advancing anything; a second push before the next `Advance()` **overwrites** the first (never accumulated: the last push counts). `Advance()` **consumes** the pending frame: for each of the `PendingTicks` ticks, for each layer, in the order of the original, the V cadence (`++AnimFrameTimer > AnimTimer` then `++AnimFrameCounter`) then the accumulated auto-scroll (`OffsetX += Speed`, `+= Dir` every `|Period|` ticks); then it sets `PendingTicks` back to 0. The final offset of each layer (`LayerOffsetX/Y`, read by `TryGetLayerState`) is recomputed after every `Advance()`, **even for zero ticks**: a new push must show at once, as the original recomputes every frame whatever the number of ticks.

One integer clock, no closed form: `ticks = 0` advances nothing, `ticks = 4` advances four times, identical bit for bit to four nominal frames. The conversion from elapsed time to ticks is the game's: the engine never does it. `Layers2dDemo.Update` turns the elapsed time into 60 ticks per second with `Layers2dTickClock` (`SetFrame(_scrollX, 0, ticks, _cameraTarget)`), keeping the part of a tick for the next update and giving four ticks at most in one update, so its layers and its camera scroll the same at every frame rate.

## 3. Placement formula and covering origins

The view and the canvas are pushed in the configuration (`ScrollingLayerConfiguration`; for example, a project with canvas 640 x 480, view 320 x 240, the size of the original framebuffer, not the size of the window). The top-left corner of the view in world space is `cameraTarget + (-view.Width/2, +view.Height/2)`. The covering origins are computed without allocation by the pair `CoveringOriginStart`/`CoveringOriginCount` (integer bounds, loop on integers, at most 2 x 2 quads per layer for a 640 x 480 canvas against a 320 x 240 view); no list is allocated.

## 4. Z policy

A layer of pass `RenderPass2D.Background` is submitted at `cameraTarget.Z - configuration.BackgroundDepth` (`ScrollingLayerConfiguration.BackgroundDepth`, default 1: with a camera target at Z = 0 a background is at z = -1). Every other pass, and the tint quad, stay at `cameraTarget.Z`, as does the full-screen fade (`ScreenEffectComponent.SubmitOverlay`, `cameraPosition.Z`).

In this engine a smaller world Z is farther from the camera: moving the background back makes it lose its depth write against the static tile batch (world Z 0, drawn first by `SpriteRendererComponent.DrawStaticBatch`) and against the sorted sprites (world Z 0, drawn after in the same flush), instead of covering them at equal depth.

## 5. Scissor

`Submit` never reads the `GraphicsDevice`: the scissor rectangle is a **parameter**, resolved once per drawn frame by `ScrollingLayerComponent.Draw` (`GraphicsDevice.ScissorRectangle` under a guard, falling back to `(0, 0, ScreenSizeWidth, ScreenSizeHeight)` in pixels when there is no device) then passed to the scissor-explicit `DrawSprite` overload. This lets `Submit` run headless with a test rectangle. See the limits for what this means at update time.

## 6. Blending and texture resolution

Each layer carries its own `SpriteBlendMode`/tint (DLL policy). The full-screen tint is submitted as `SpriteBlendMode.AlphaBlend` unless it carries a `PsxSemiTransparency` (ADR-0066): one entry, neutral window, with the state of the mode (`Mode0` `AlphaBlend` at (R, G, B, 128), `Mode1` additive and `Mode2` subtractive at (R, G, B, 255), `Mode3` additive of each channel x 64/255); without a mode, the colour as is.

A layer that carries a `PsxSemiTransparency` other than `None` (ADR-0053, which extends ADR-0051 to the background layers) ignores its `Blend`: each covering quad is submitted as two entries of the same key on two disjoint raw-alpha windows, the opaque texels (alpha 255) in the opaque state then the STP texels (alpha 128) in the state of the mode (`Mode0` average, `Mode1` additive, `Mode2` subtractive, `Mode3` additive of colour (64, 64, 64)); see [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md). Mode `None` (default) keeps one entry with the `Blend` of the layer.

Textures are resolved by `ScrollingLayerComponent.ResolveTextures(loader)`, called by `Update` only when `Service.LayersVersion` changes (never per frame). A nil id (`Guid.Empty`) gives a null frame without calling the delegate; a null frame 0 skips the layer; a null frame `f >= 1` falls back to `[frame0]` alone, never to a partial array; a warning is logged in both failure cases (`ResolveLayerFrames`). The texture handles are acquired by `AssetContentManager.Acquire` and released at each new resolution and at `Dispose`. `ResolveTextures` also resets the per-tick state of each layer (`ResetLayerRuntimeState`): a bare `SetTint`, which increments `LayersVersion` without rebuilding the layers, therefore restarts the counters.

## 7. Note: raw cadence

`ScrollingLayerService.AdvanceLayerOneTick` wraps `AnimFrameCounter` modulo the **raw** length of `ScrollingLayerDefinition.FrameTextureAssetIds` (the array of ids pushed by the DLL, before any load fallback), not modulo the resolved length of the textures. The rendering is the same in the three cases: the resolved length is 0 (layer skipped), 1 (fallback: `ScrollingLayerComponent.Submit` clamps the frame index to `frames.Length - 1`, so frame 0 is always drawn whatever the counter) or N (no fallback).

**The raw counter differs from the drawn frame on a fallback**: with 4 ids and a fallback on frame 1, the service counts 0,1,2,3,0,... (modulo 4) while the drawn frame stays frame 0. A test that compares the **value** of `AnimFrameCounter` with a counter modulo the resolved length would see a divergence on a degraded layer; it must compare the **submitted texture** (or the frame index after the clamp).

## 8. Known limits

- **No editor, no serialization**: the `.backdrop.json` format is still read by the DLL; zero converter change.
- **No view other than the one that pushes `SetFrame`**: one active camera at a time.
- **`Submit` submits nothing without a received push** (`FramesPushed == 0`). The editor preview, which never runs the DLL (`UpdateGameplayScripts = false`), therefore draws no backdrop.
- The behaviours never ported by the DLL (scripted shift, tint walker, cellular mode) stay out of this mechanism; the cellular mode is [cellular-layers.md](cellular-layers.md).
- **A texture id missing from the catalog** is logged once for each resolution, with the layer and the cause; the layer is skipped, or falls back to frame 0, like a texture that loads as null.
- **Without `SetConfiguration`, the layers are held.** While the canvas width or height is zero or less, `Advance` consumes the pending frame without moving a layer, the component draws no layer, and one warning is logged, armed again by `SetConfiguration` (also the one of the session reset). The only caller of `SetConfiguration` outside tests is `Layers2dDemo`.
- **The layers are submitted once per drawn frame** (`Draw`), at the state of the last update, however many updates ran before ([ADR-0581](../decisions/0581-the-backdrop-layers-and-effect-quads-are-submitted-at-draw.md)).
- **The scissor rectangle is the device scissor read outside any render pass (D4, open question)**, although the comment of `Submit` says the device scissor is never used. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D4.
- **A public `ResolveTextures` is overwritten by the next `Update` (D6).** Only `Update` records the resolved version, so textures supplied through `ResolveTextures(loader)` by a test or a demo are replaced by a catalog resolution at the next `Update`, which also resets the per-tick state. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D6.
- **Texture handles of truncated frames stay held (D9).** When frame `f >= 1` fails, the layer falls back to frame 0 alone, but the handles of frames 1 to `f` (the failing one included) were already acquired and stay held until the next change of `LayersVersion` or `Dispose`. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D9.
- The covering quads of a layer with a PSX mode all share one sort key, in two entries each. They are drawn in the order of their submission ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)).

## 9. Layer mask (ADR-0049)

`SetLayerActive(stableId, active)` switches off or on every layer whose `StableId` is `stableId` (the identifier given by the game, not the position in the array; an absent identifier has no effect). A layer that is off is **frozen**: `Advance` touches neither its animation cadence, nor its scroll accumulators, nor its wrapped offsets; `ScrollingLayerComponent.Submit` submits none of its quads. `SetLayers` and `Clear` make all layers active again. `IsLayerActive(index)` reads the state of a layer by its position.
