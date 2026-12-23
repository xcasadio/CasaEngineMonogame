# CasaEngine screen effects: full-screen fade / tint

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, manual check missing
> **Summary:** `ScreenEffectService` and `ScreenEffectComponent` draw a full-screen tint, or a band anchored to an edge (wipe), with an optional fade (seconds or frames, alpha, additive/subtractive blend, below or above the UI); the document covers their use, cutscene and UI actions, and limits.
> **Code:** `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`, `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`

A full-screen tint, with an optional fade: the generic mechanism whose first consumer is the fade-in of Alundra (E10). The architecture pattern is the one of the audio system: a service without MonoGame plus a thin component. This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).

---

## 1. Overview

```text
ScreenEffectService           state: active, r/g/b (byte), SpriteBlendMode, optional ramp
        ^
ScreenEffectComponent          GameComponent: owns the 1x1 pixel, submits the quad every frame
```

Entry point from the game: `game.ScreenEffectComponent.Service`.

`ScreenEffectService` contains **no MonoGame type** (no `Color`, no `Game`): that is what makes the ramp testable without a graphics device, exactly like `AudioService`.

**Engine = mechanism, DLL = policy**: all the PSX fidelity oddities (16.16, channel swap, truncating division, persistence lock, tick-vs-frame cadence) stay in the game DLL, which computes its own state machines and pushes `(r, g, b, blend, active)` to the service every frame (`ScreenEffectService` says so in its own remarks). The service knows none of it; its own `StartFade` convenience is a generic linear ramp, with no memory beyond the last colour received.

---

## 2. `ScreenEffectService`

```csharp
var effects = game.ScreenEffectComponent.Service;

// Immediate tint, no ramp.
effects.SetOverlay(r: 0, g: 0, b: 0, SpriteBlendMode.Subtractive);

// Ramp: "from" and "to" are given by the caller (the service remembers nothing of its own colour
// machine: the consumer, here the DLL, tracks its current state).
effects.StartFade(fromR: 255, fromG: 255, fromB: 255, toR: 0, toG: 0, toB: 0,
    durationSeconds: 0.32f, SpriteBlendMode.Subtractive);

// Deactivate: nothing is submitted until SetOverlay/StartFade is called again.
effects.Clear();

// Layer: BelowUI by default (unchanged behaviour). AboveUI draws the quad after the MGUI interface
// is composed, so that a fade darkens a gauge drawn in MGUI together with the scene - see
// ADR-0033. `Clear()` never touches `Layer`: it is a rendering setting, not fade state.
effects.Layer = ScreenEffectLayer.AboveUI;
```

The snippets of this section are the ones the page carried before this review (the effect calls were not compiled by this review; the signatures were read in `ScreenEffectService`).

Semantics of the ramp, modelled on `AudioService.FadeVoice`: the target is reached exactly at the end of the duration, no overshoot on a long frame, `durationSeconds` at 0 (or `NaN`) applies the target at once. A second `StartFade` called during a ramp restarts cleanly as long as the caller passes the current value as the new `from`: the service does nothing more, it only ramps between the two values it is given.

`Update(elapsedSeconds)` advances the ramp; with no ramp in progress it is a no-op with no allocation.

`StartFadeFrames(..., int frames, blend)` adds a ramp counted in calls of `Update`: step k gives the interpolation by k / `frames`, step `frames` sets the exact target, whatever the elapsed time. `StartFade`, `SetOverlay` and `Clear` cancel it. It serves the cutscene action `FadeScreenFrames`; see [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene) (ADR-0088). The ramp advances one step per call of `ScreenEffectService.Update`, which `ScreenEffectComponent.Update` calls once per game update.

### 2.0 Wipe (`Coverage`, `WipeEdge`)

[ADR-0172](../decisions/0172-a-frame-fade-can-sweep-the-screen-from-an-edge.md). The overlay can cover only a band of the view that touches one edge, which makes a wipe: a reveal or an occlusion swept across the view.

```csharp
// Cover the view from the left in black over 30 updates, then keep it covered.
effects.StartFadeFrames(0, 0, 0, 255, 0, 0, 0, 255, frames: 30, SpriteBlendMode.Opaque,
    ScreenWipeEdge.Left, fromCoverage: 0f, toCoverage: 1f);
```

- `Coverage` (`float`, 0 to 1, 1 by default) is the part of the view covered; `WipeEdge` (`ScreenWipeEdge`: `Left`, `Right`, `Top`, `Bottom`) is the edge the band touches.
- The wipe overload of `StartFadeFrames` ramps the coverage from `fromCoverage` to `toCoverage` by k / `frames`, with the colour, and sets the exact target on the last step; with `frames` at 0 or less it sets the target at once. A coverage outside 0..1 or NaN, or an undefined edge, throws `ArgumentOutOfRangeException`. `ScreenEffectService.IsValidCoverage` gives the range.
- `SetOverlay`, `StartFade` and the `StartFadeFrames` overload without an edge set the coverage back to 1. `Clear` leaves it, like the colour; the next overlay sets it.
- `GetCoveredArea(width, height, out x, out y, out w, out h)` gives the covered rectangle of a view in pixels, x to the right and y down from the top-left corner: its extent along the swept axis is `Coverage` times the view size, rounded to the nearest pixel. It returns false when that rectangle is empty, and nothing is drawn. `ScreenEffectComponent.SubmitOverlay` and the overlay of the cutscene preview in the editor both draw that rectangle.
- Cutscene data reaches it through the keys `wipe_edge`, `wipe_from` and `wipe_to` of `FadeScreenFrames` (see [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene)).
- A band in the middle of the view, a diagonal wipe and a wipe through a fixed mask are not supported; the ramp in seconds (`StartFade`) has no wipe. A picture (section 2.0.1) is stretched over the band, it moves with it.

### 2.0.1 Picture (`SetOverlayPicture`)

[ADR-0284](../decisions/0284-the-screen-overlay-can-draw-a-picture.md). The overlay can draw a picture supplied by the game's code instead of the white pixel, for instance a gradient it computes on every update.

```csharp
var screenEffects = game.ScreenEffectComponent;

// Draw the 64x32 top-left part of `gradient` over the covered area, multiplied by the overlay colour.
screenEffects.SetOverlayPicture(gradient, new Rectangle(0, 0, 64, 32));
screenEffects.Service.SetOverlay(r: 255, g: 255, b: 255, SpriteBlendMode.Subtractive);

// Back to the plain colour overlay.
screenEffects.ClearOverlayPicture();
```

- `SetOverlayPicture(picture, source)` stretches `source` of `picture` over the covered area (`GetCoveredArea`, section 2.0), multiplied by the colour of the service, with its blend, its layer and `ignoresDepth`. A null picture throws `ArgumentNullException`, a source whose width or height is 0 or less throws `ArgumentOutOfRangeException`. `OverlayPicture` (null by default) and `OverlayPictureSource` read the setting.
- It is set on `ScreenEffectComponent`, not on the service, which keeps no MonoGame type. `SetOverlay`, `StartFade`, `StartFadeFrames` and `Clear` leave it; `ClearOverlayPicture()` removes it.
- The component does not own the picture and never disposes it; the game may change its pixels between frames.
- The source is drawn like any sprite of the sprite renderer: the top row of the source at the top of the covered area (`SpriteRendererComponent`, `_vertexTopLeft` at (-0.5, 0.5) takes `sourceInTexture.Top`).
- Without a picture nothing changes: the scale given to the renderer is the covered size divided by the source size, and the white pixel's source is 1x1.
- Cutscene data and the editor's cutscene preview do not set or draw a picture.
- Demo: key 3 of the tile map demo (`TileMapDemo`, action `TileMap.GradientOverlay`) subtracts a tilted grey gradient from the whole screen, above the UI.

### 2.1 Alpha channel (`A`, byte)

`ScreenEffectService` also carries an alpha channel, `A` (byte, default `255`, fully opaque). Two overloads take it explicitly; the R/G/B-only `SetOverlay`/`StartFade` overloads delegate to them with `a = 255` (the cutscene `FadeScreen` action in `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` uses the R/G/B-only `StartFade`):

```csharp
effects.SetOverlay(r: 0, g: 0, b: 0, a: 128, SpriteBlendMode.AlphaBlend);

effects.StartFade(fromR: 0, fromG: 0, fromB: 0, fromA: 0,
    toR: 0, toG: 0, toB: 0, toA: 255,
    durationSeconds: 0.5f, SpriteBlendMode.AlphaBlend);
```

`Update` interpolates `A` exactly like `R`/`G`/`B`. `Clear()` leaves `A` untouched, exactly as it already leaves `Layer`/`R`/`G`/`B` untouched: it is a rendering setting the overlay carries between activations, not fade state.

There are two ways to fade the screen:

- **Alpha fade** (`SpriteBlendMode.AlphaBlend`, i.e. `BlendState.NonPremultiplied`): a modern fade toward an arbitrary target colour, blending `lerp(scene, Color(R,G,B), A/255)`. `ScreenEffectComponent.SubmitOverlay` draws the overlay quad with `new Color(Service.R, Service.G, Service.B, Service.A)` (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`) over an opaque white 1x1 pixel (`GetOrCreatePixelTexture`), so the sprite shader's non-premultiplied output (`texel * Color`, see the doc comment of `SpriteBlendMode.AlphaBlend`, `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`) is exactly `Color`, and `BlendState.NonPremultiplied` (`SourceAlpha`/`InverseSourceAlpha`) blends it against the destination with no premultiplication anywhere on this path.
- **Additive / subtractive** (`SpriteBlendMode.Additive` / `.Subtractive`, section 4): the PSX-accurate colour math where the fade intensity is carried by the colour itself, not by alpha; this only works because these blend states ignore the alpha of the overlay for the colour output. The Alundra port depends on `Subtractive` to reproduce the original PlayStation fade and keeps using it unchanged.

---

## 3. `ScreenEffectComponent`: the render slot and the placement formula

> **PSX imitation:** this feature reproduces a behaviour of the original game (a fade drawn above the interface, so that it darkens the interface too: the warp fade of Alundra darkening its life gauge, as the comment of `ScreenEffectLayer.AboveUI` says). See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md).

`RenderPass2D.ScreenEffects = 750`, between `Effects` (500) and `UI` (1000): above all the scene/effects, below the UI **by default** (`ScreenEffectService.Layer == ScreenEffectLayer.BelowUI`, the default value). When `Layer == ScreenEffectLayer.AboveUI`, the component no longer submits the quad in its `Update` but registers as a post-interface overlay (`IPostUIOverlay`, default order `PostUIOverlayOrder.Default`) on the active view, as long as `Service.Active` is true (unregistered as soon as the layer changes, the effect turns off or the active view changes): `DefaultUICompositionService.Compose` draws it after `UIView.Draw()`, submitting to the sprite renderer then flushing it at once, never leaving a queue from one frame to the next (ADR-0033). No view pipeline and no pass is modified by this mode.

The component owns the 1x1 pixel (created lazily against the real `GraphicsDevice`; bypassed without exception if none is available) and submits the full-viewport quad (with `ignoresDepth: true`, ADR-0034: the veil darkens every pixel, whatever the depth already written) in its own `Update`, not in `Draw`: `CasaEngineGame.Update` runs `GameManager.UpdateWorld` (where the DLL pushes the state of the frame to the service) **before** all `GameComponent.Update`, so the state read here is already the one of the current frame.

```csharp
public void SubmitOverlay(SpriteRendererComponent renderer, Vector3 cameraPosition,
    int viewportWidth, int viewportHeight, Texture2D overlayTexture = null,
    Rectangle? scissorRectangle = null)
```

All the inputs are supplied by the caller: no `GraphicsDevice`, no read of `ScreenSizeWidth/Height` or `ActiveView` in this method, so it can run without a device, with an explicit texture in a test. The placement formula is **exactly** the one of the tint block of `BackdropRenderer.Draw` (Alundra repository, outside this one): the quad is positioned at `cameraPosition - half viewport` (with the Y flip from world +Y up to screen +Y down), which cancels the camera's own transform and always makes it cover the whole screen, wherever the camera is. The quad is submitted at `z = cameraPosition.Z`: the fade thus follows the depth of the camera exactly like the tint of the scrolling layers (`ScrollingLayerComponent.Submit`, `cameraTarget.Z`, see [scrolling-layers.md](scrolling-layers.md) section 4), which has no observable effect as long as the camera stays at its default distance from the z = 0 plane (the Alundra case) but prevents a fade from being rejected by depth behind a receded background layer if the camera ever moved away from z = 0.

`Update` resolves the only camera source: `ViewManager.ActiveView.Camera` (cast to `Camera2dComponent`; without a 2D camera the centre is the origin). The 2D camera is placed by its transform (ADR-0150): the centre of the quad is its world position in x and y, and its depth is the z of the camera minus `Camera2dComponent.DefaultDistance` (`ScreenEffectComponent.ResolveOverlayCentre`). The view size passed to `SubmitOverlay` is not `ScreenSizeWidth/Height` in pixels by default: the pure seam `TryGetCameraViewSize(camera, out width, out height)`, testable without a device, computes `(Viewport.Width / Zoom, Viewport.Height / Zoom)` in **world units** when the camera and its viewport are valid (320 x 236 on the Alundra side), and `Update` falls back to `ScreenSizeWidth/Height` (pixels) only if it returns false (null camera, empty viewport); the overlay never stops being submitted for that. This size is therefore not in parity with the full-screen tint block of the scrolling layers (see [scrolling-layers.md](scrolling-layers.md), whose configuration carries its own 320x240 view size pushed by the DLL): the two mechanisms resolve their view size independently.

The scissor rectangle is resolved by `Update` under the same guard as the 1x1 pixel (`GraphicsDevice.ScissorRectangle`, or `(0, 0, viewportWidth, viewportHeight)` otherwise) and passed as the last optional parameter of `SubmitOverlay`. When the surface of the active view is not the back buffer (buffered virtual resolution, ADR-0087), the scissor is the `ViewportRect` of that surface (`ResolveOverlayScissor`), because the device scissor read at update belongs to the back buffer. In `AboveUI` mode, `Draw(graphicsDevice, view, frame)` uses the camera of the view it receives and the current device scissor, then flushes the sprite renderer at once.

---

## 4. Blending: `SpriteBlendMode.Additive` / `.Subtractive`

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the additive and subtractive blend modes of the PSX GPU, which the original fades use, saturated per channel). See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md).

Exact formulas of the PSX GPU (per channel, saturated), in addition to the existing `Opaque`/`AlphaBlend` states:

| Mode | `ColorBlendFunction` | Colour factors | Alpha factors |
|---|---|---|---|
| `Additive` | `Add` | `One` / `One` | `Add`, `Zero` / `One` |
| `Subtractive` | `ReverseSubtract` (**not** `Subtract`, which would compute src - dst) | `One` / `One` | `Add`, `Zero` / `One` |

`GetBlendState` (in `SpriteRendererComponent`) returns **cached** instances, never allocated per call or run: the same anti-allocation contract as the existing states.

---

## 5. Cutscenes: the `FadeScreen` action

Cutscene action (`FadeScreenCutsceneActionData`, type `FadeScreen`), modelled on `FadeMusic`:

| Action | Blocking? | Fields |
|---|---|---|
| `FadeScreen` | **yes** | `r`, `g`, `b`, `duration_seconds`, `blend_mode` |

Blocking because the next action must start once the screen has reached the target colour, exactly for the same reason `FadeMusic` waits for the end of its ramp. Execution goes through the coroutine factory, which calls the `StartFade` convenience of the service on the first tick then waits `duration_seconds` before letting the rest through; the ramp itself is advanced by `ScreenEffectService.Update`, not by the coroutine.

The `from` of the ramp is the current colour of the service when the instruction is created (`FadeScreenInstruction`); the alpha is 255 and the layer is not set. A second action, `FadeScreenFrames`, is described in section 2 (ramp counted in frames). Both appear in the action catalog of the cutscene editor (`CutsceneActionCatalog`, screen category).

### 5.1 UI screens: the `fade_screen` action

A project with no DLL reaches the same service from a `.uiscreen` (ADR-0081, [data-driven-screens.md](data-driven-screens.md#fades)). `fade_screen` sets `Layer`, then calls `StartFade`, and `wait_fade` holds the rest of the list while `IsFading` is true.

| | Cutscene `FadeScreen` | UI `fade_screen` |
|---|---|---|
| Waiting | The action blocks | A separate `wait_fade` action |
| Layer | Not set | `layer`, required |
| Start color | The current color | `from`, required |
| Alpha | 255 | Fourth value of `from` and `to`, 255 when left out |
| A missing or invalid field | Default value | Refused when the screen opens |

### 5.2 Exact steps per frame

The service has no step of its own: it interpolates from the elapsed time and rounds. A project that wants an exact step per frame gets it from data:

- it sets `"IsFixedTimeStep": true` in its project file;
- it writes `duration_seconds` as a number of frames over the rate.

The engine does not set `TargetElapsedTime`, so the rate is MonoGame's default: 166667 ticks, read from `new Game().TargetElapsedTime`, about 60 updates a second. A subtractive fade from 255 to 0 by 5 per frame lasts 51 frames, so `duration_seconds` is 51 / 60, written as `0.85`. `ScreenEffectServiceTests.AFadeInFrames_StepsExactly_WhenTheStepDivides255` proves the values on that step, for steps of 5, 15, 17 and 51.

> **Unverified:** the MonoGame figures of this section (default `TargetElapsedTime` of 166667 ticks, `Game.MaxElapsedTime` of 500 ms) come from the MonoGame package, which this review did not read; `LoadTimeDiscard.cs` of this repository names `Game.MaxElapsedTime`. Question left open: confirm the two values against the MonoGame version in use.

Limits:

- A step is only exact when it divides 255. 16 per frame over 16 frames gives values that are not all multiples of 16, ending on 255.
- A duration rounded up ends one frame late: 0.8501 instead of 0.85 finishes on frame 52, not 51.
- The first step shows on the frame of the action, not the next one, when the fade starts from the UI: the UI updates before `ScreenEffectComponent`. Against a target that draws its first step one frame after the input, this is one frame early.
- A fade started when a world starts shows `from` on its first frame and its first step on the second, because a world's time starts at its first frame (ADR-0082). It reaches `to` on frame N + 1 for N steps, one frame later than a fade started from the UI: 255, 250, then 5 by 5 down to 0 on frame 52 for the fade above. A screen opened by `open_screen` during a world counts like the UI. A `BelowUI` fade stacks two quads on that first frame, see [data-driven-screens.md](data-driven-screens.md#limits).
- The last value is `to`. A target whose last visible value is lower ends higher here.
- A late frame loses steps. Under a fixed step MonoGame replays the time as Updates with no `Draw`, up to `Game.MaxElapsedTime`, which reads 500 ms, so 29 Updates at this rate. The fade advances on each of them, so a frame 4 steps late draws 255, 250, then 225. Only the first two frames of a world are protected, by `LoadTimeDiscard` (ADR-0082).

---

## 6. Known limits (V1)

- **No dedicated editor panel for the service itself**: the editor reaches it through the cutscene actions `FadeScreen` and `FadeScreenFrames` (`CutsceneActionCatalog`) and through the overlay of its cutscene preview. The UI action `fade_screen` is written by hand in the JSON: the editor has no panel for UI screen actions (ADR-0078). Checked by reading: in `CasaEngine.Editor` and `CasaEngine.EditorServices`, `UIScreenCommandData`, `UIScreenActionData` and the `ui_commands` key appear only in `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (the writer of the asset); `UIScreenInspectorPanel` and `UIScreenHierarchyPanel` do not reference them (`UICommandStack` there is the undo stack).
- **Camera that is not 2d.** Above the UI, the overlay of a view without a `Camera2dComponent` (a perspective camera, for instance) is drawn through its own orthographic frame and covers the whole view. Below the UI it is still drawn through the frame of the view, and covers only a part of the screen under a perspective camera.
- **One layer only**: the service handles one overlay, full screen or a band anchored to an edge (wipe, section 2.0), not a stack of effects.
- **No picture in data.** A picture (section 2.0.1) is set only by code: no cutscene or UI action sets one, and the editor's cutscene preview draws the plain colour.
- **No camera other than `ViewManager.ActiveView` is consulted.** A game with several simultaneously active views would receive one camera position only for the overlay.
- All the PSX fidelity (16.16, channel swap, truncating division, persistence locks, tick cadence) is a problem of the consuming DLL, not of this engine mechanism: it is wired on the game side (outside this engine repository).
- **The frozen frame** (keeping the last image of the game and showing it under the veil) is another engine mechanism, described in [frozen-frame.md](frozen-frame.md) (ADR-0086); it is a post-UI overlay of order -100 against 0, so it draws under a veil placed above the interface; being opaque, it covers the interface and a veil placed below it.
- **The veil below the interface is submitted once per `Update` (D3, open question).** `ScreenEffectComponent.Update` queues the quad at every call and the queue is emptied at the flush of the view; with several updates before one draw (fixed time step) the copies pile up and, for a mode other than opaque or an alpha below 255, each blends with the previous. The veil above the interface is drawn in `Draw` and is not concerned. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D3.
- **The scissor of the veil below the interface** is taken from the surface of the view for a view drawn into its own target (`ResolveOverlayScissor`), the correction that the other overlay-like components (scrolling layers, cellular layers, effect quads) did not receive: see D4 in [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md).
- The ramp counted in updates (`StartFadeFrames`) advances one step per call of `Update` and ignores the elapsed time; this is the documented contract (ADR-0088), as a fact of the service.
