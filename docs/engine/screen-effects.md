# CasaEngine screen effects: full-screen fade / tint

> **Status:** Implemented
> **Verified against:** `be9e9e325`; the removal of the frame ramp, the seconds ramp in `double` and the upgrade of the frame actions (ADR-0392) against `5a4351c74`; fades on a game-driven clock and independent veils (ADR-0434) against `6792c1cf8`
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** `ScreenEffectService` and `ScreenEffectComponent` draw a full-screen tint, a band anchored to an edge (wipe), or a transition through a greyscale mask, with an optional fade (in seconds, alpha, additive/subtractive blend, below or above the UI, or at an explicit order among the view's screen-space layers), and any number of independent veils (`ScreenVeil`), each over the views of its world; the document covers their use, cutscene and UI actions, the choice between them, and limits.
> **Code:** `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`, `CasaEngine/Framework/Rendering/ScreenEffects/ScreenVeil.cs`, `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`

A full-screen tint, with an optional fade: the generic mechanism whose first consumer is the fade-in of a consuming project (E10). The architecture pattern is the one of the audio system: a service without MonoGame plus a thin component. This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).

---

## 1. Overview

```text
ScreenEffectService           state: active, r/g/b (byte), SpriteBlendMode, optional ramp
        ^
ScreenEffectComponent          GameComponent: owns the 1x1 pixel, submits the quad every frame
```

Entry point from the game: `game.ScreenEffectComponent.Service`.

The veil is one of the screen-space layers of the active view, drawn at an explicit order with the 2D layer of `Renderer2DComponent` and the interface (ADR-0391); under a 2D camera, by default, it keeps its world quad. See §3.1.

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

`Update(elapsedSeconds)` advances the ramp; the elapsed time is kept in `double` and the ramp ends within 10⁻⁶ s of its duration, like a `WaitForSeconds` of the same duration ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)); with no ramp in progress it is a no-op with no allocation.

The ramp counted in calls of `Update` (`StartFadeFrames`, two overloads, ADR-0088), deprecated by [ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md), is removed by [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md): a ramp is given in seconds. Code written in frames calls `StartFade` with `durationSeconds` = frames / rate, the rate it was written for; the wipe has its own overload in seconds (§2.0). See §5.0.2.

`PoseFade(from…, to…, float progress, blend)` poses the value of a ramp at a normalized progress, without a ramp ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md)): 0 gives `from`, 1 the exact target, and between them the values `Update` gives at the same progress, rounded the same way. It has an overload for the wipe (§2.0) and one for the mask (§2.0.2). The pose activates the overlay, cancels a ramp in progress (`IsFading` stays false) and leaves `Layer` and `SortOrder`; `Update` then changes nothing until the next pose. A progress outside 0..1 or NaN throws `ArgumentOutOfRangeException`. No allocation. It is for a caller with its own clock: a cutscene director on a game-driven clock poses its fades this way (§5.0.3).

### 2.0 Wipe (`Coverage`, `WipeEdge`)

[ADR-0172](../decisions/0172-a-frame-fade-can-sweep-the-screen-from-an-edge.md). The overlay can cover only a band of the view that touches one edge, which makes a wipe: a reveal or an occlusion swept across the view.

```csharp
// Cover the view from the left in black over 0.5 s, whatever the update rate, then keep it covered.
effects.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0.5f, SpriteBlendMode.Opaque,
    ScreenWipeEdge.Left, fromCoverage: 0f, toCoverage: 1f);
```

- `Coverage` (`float`, 0 to 1, 1 by default) is the part of the view covered; `WipeEdge` (`ScreenWipeEdge`: `Left`, `Right`, `Top`, `Bottom`) is the edge the band touches.
- The wipe overload, `StartFade(fromR, fromG, fromB, fromA, toR, toG, toB, toA, durationSeconds, blend, edge, fromCoverage, toCoverage)` ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)), ramps the coverage from `fromCoverage` to `toCoverage` with the progress of the ramp, without rounding, and sets the exact target on arrival; a duration of zero (or NaN) sets the target colour and coverage at once. A coverage outside 0..1 or NaN, or an undefined edge, throws `ArgumentOutOfRangeException`. `ScreenEffectService.IsValidCoverage` gives the range.
- `SetOverlay` and the `StartFade` overloads without an edge or a mask set the coverage back to 1. `Clear` leaves it, like the colour; the next overlay sets it.
- `GetCoveredArea(width, height, out x, out y, out w, out h)` gives the covered rectangle of a view in pixels, x to the right and y down from the top-left corner: its extent along the swept axis is `Coverage` times the view size, rounded to the nearest pixel. It returns false when that rectangle is empty, and nothing is drawn. `ScreenEffectComponent.SubmitOverlay` and the overlay of the cutscene preview in the editor both draw that rectangle.
- Cutscene data reaches it through the keys `wipe_edge`, `wipe_from` and `wipe_to` of the explicit `FadeScreen` (§5.0; see [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene)).
- A band in the middle of the view, a diagonal wipe and a wipe through a fixed mask are not supported. A picture (section 2.0.1) is stretched over the band, it moves with it.

### 2.0.0 Ramp serial (`RampSerial`)

`RampSerial` is an integer incremented by every `StartFade`, `SetOverlay` and `Clear`, of any overload; advancing a ramp with `Update` does not change it. A caller that notes it when it starts a ramp knows that ramp is still the current one while the number is unchanged: the ramp is over when `IsFading` is false, or replaced when the number changed. The explicit form of the cutscene action `FadeScreen` ends this way (§5).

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
- It is set on `ScreenEffectComponent`, not on the service, which keeps no MonoGame type. `SetOverlay`, `StartFade` and `Clear` leave it; `ClearOverlayPicture()` removes it.
- The component does not own the picture and never disposes it; the game may change its pixels between frames.
- The source is drawn like any sprite of the sprite renderer: the top row of the source at the top of the covered area (`SpriteRendererComponent`, `_vertexTopLeft` at (-0.5, 0.5) takes `sourceInTexture.Top`).
- Without a picture nothing changes: the scale given to the renderer is the covered size divided by the source size, and the white pixel's source is 1x1.
- Cutscene data and the editor's cutscene preview do not set or draw a picture.
- Demo: key 3 of the tile map demo (`TileMapDemo`, action `TileMap.GradientOverlay`) subtracts a tilted grey gradient from the whole screen, above the UI.

### 2.0.2 Transition through a mask (`Mask`)

[ADR-0343](../decisions/0343-screen-fades-can-reveal-through-a-mask-texture.md). The overlay can cover the view in the order of the grey levels of a texture: the darker pixels first, the lighter ones last.

```csharp
var service = game.ScreenEffectComponent.Service;

// Opaque black, above the UI, covers the view through `maskTexture` over 0.8 s, with a soft edge of 0.15 grey levels.
service.Layer = ScreenEffectLayer.AboveUI;
service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0.8f, SpriteBlendMode.AlphaBlend,
    new ScreenTransitionMask(maskTexture), fromCoverage: 0f, toCoverage: 1f, softness: 0.15f, invert: false);
```

- `ScreenTransitionMask(texture)` takes the whole texture, `ScreenTransitionMask(texture, source)` a part of it; a source whose width or height is 0 or less throws `ArgumentOutOfRangeException`. The service keeps a reference to it (`Mask`, `MaskSoftness`, `MaskInvert`) and never disposes the texture.
- `Coverage` carries the advance of the mask, ramped in seconds with the colour: 0 covers nothing, 1 the whole view. `IsFading` is true during the ramp, so a reader of `IsFading` waits for it as for a fade. A coverage or a softness outside 0..1 or NaN throws `ArgumentOutOfRangeException`, a null mask `ArgumentNullException`.
- Formula, for a pixel of grey `m` (0 to 1, `1 - m` with `invert`), the coverage `c` and the softness `s`: `w = max(s, 1/255) / 2`, `x = saturate((c * (1 + 2w) - m) / (2w))`, and the alpha of the overlay is multiplied by `x * x * (3 - 2x)`. `ScreenTransitionMask.Cover` is that formula in C#; the shader `ScreenTransitionMask.fx` holds the same one. The mask is read with linear filtering, from its red channel.
- `Additive` and `Subtractive` ignore the alpha of what they draw: their colour is multiplied by the cover too. `Opaque` shows the overlay where the cover is above the discard threshold.
- A ramp that arrives at a coverage of 1 removes the mask: the plain overlay covers the whole view, and no longer depends on the texture. A ramp that ends between 0 and 1 keeps the mask until `SetOverlay`, another `StartFade` or `Clear` removes it.
- The mask is stretched over the whole view, whatever its aspect ratio (P11); the covered area of §2.0 is then the whole view. A texture that is null or disposed draws nothing.
- Demo: key 4 of the tile map demo (`TileMapDemo`, action `TileMap.MaskTransition`) covers the screen in black through a grainy diagonal mask made by its code, then reveals it the same way.

### 2.0.3 Independent veils (`ScreenVeil`)

[ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md) D6. Next to its main overlay the service holds any number of veils: a flash over a held tint needs two.

```csharp
ScreenVeil night = game.ScreenEffectComponent.Service.AddVeil(world);
night.Color = new Vector3(0.04f, 0.05f, 0.2f); // display colours, 0 to 1
night.Opacity = 0.65f;                         // 0 by default: nothing is drawn

ScreenVeil flash = game.ScreenEffectComponent.Service.AddVeil(world);
flash.Blend = SpriteBlendMode.Additive;
flash.SortOrder = ScreenLayerOrder.Veil + 10;  // over the night, still under the interface

// ...
game.ScreenEffectComponent.Service.RemoveVeil(flash);
```

- **World.** A veil belongs to a world and covers every view of that world, whatever its camera, and no other view. It goes away with `RemoveVeil` or when its world is cleared. The veil of a sleeping world is kept and drawn again when the world resumes.
- **Opacity.** It weighs the veil in the three blends: `lerp(picture, colour, opacity)` in alpha, `picture + colour × opacity` in additive, `picture − colour × opacity` in subtractive. A veil with an opacity of 0 costs nothing; the others cost one full-view fill each.
- **Order.** `Layer` and `SortOrder` have the meaning they have on the overlay (§3.1): under the interface at order 100 by default, `AboveUI` over the interface, or an explicit order. Veils of the same order draw in the order they were added, after the main overlay when it has that order. A veil at the default order does not change how the main overlay is drawn.
- **Render clock.** `AddVeil(world, clock)` draws the colour and the opacity by step, with the bodies drawn on that `RenderInterpolationClock` (ADR-0378).
- **No ramp.** A veil has no clock of its own: its owner sets its values. In data, the `screen_veil` element of a `.vfx` effect does it with tracks ([visual-effects.md](visual-effects.md#screen-veil)).
- **No wipe, no mask, no picture.** Those stay on the main overlay.
- Demo: « Screen veils » ([demos-check-notes.md](demos-check-notes.md#screen-veils)).

**Which one to use.** `FadeScreen` is for a transition whose state outlives the cutscene: a fade to black that the next world or the game ends. `screen_veil` is for a veil that belongs to an effect: it goes away with it, several can overlap, and it is drawn with the interpolated bodies of its step.

### 2.1 Alpha channel (`A`, byte)

`ScreenEffectService` also carries an alpha channel, `A` (byte, default `255`, fully opaque). Two overloads take it explicitly; the R/G/B-only `SetOverlay`/`StartFade` overloads delegate to them with `a = 255` (the colour-only form of the cutscene `FadeScreen` action in `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` uses the R/G/B-only `StartFade`):

```csharp
effects.SetOverlay(r: 0, g: 0, b: 0, a: 128, SpriteBlendMode.AlphaBlend);

effects.StartFade(fromR: 0, fromG: 0, fromB: 0, fromA: 0,
    toR: 0, toG: 0, toB: 0, toA: 255,
    durationSeconds: 0.5f, SpriteBlendMode.AlphaBlend);
```

`Update` interpolates `A` exactly like `R`/`G`/`B`. `Clear()` leaves `A` untouched, exactly as it already leaves `Layer`/`R`/`G`/`B` untouched: it is a rendering setting the overlay carries between activations, not fade state.

There are two ways to fade the screen:

- **Alpha fade** (`SpriteBlendMode.AlphaBlend`, i.e. `BlendState.NonPremultiplied`): a modern fade toward an arbitrary target colour, blending `lerp(scene, Color(R,G,B), A/255)`. `ScreenEffectComponent.SubmitOverlay` draws the overlay quad with `new Color(Service.R, Service.G, Service.B, Service.A)` (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`) over an opaque white 1x1 pixel (`GetOrCreatePixelTexture`), so the sprite shader's non-premultiplied output (`texel * Color`, see the doc comment of `SpriteBlendMode.AlphaBlend`, `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`) is exactly `Color`, and `BlendState.NonPremultiplied` (`SourceAlpha`/`InverseSourceAlpha`) blends it against the destination with no premultiplication anywhere on this path.
- **Additive / subtractive** (`SpriteBlendMode.Additive` / `.Subtractive`, section 4): the PSX-accurate colour math where the fade intensity is carried by the colour itself, not by alpha; this only works because these blend states ignore the alpha of the overlay for the colour output. A consuming project depends on `Subtractive` to reproduce the original PlayStation fade and keeps using it unchanged.

---

## 3. `ScreenEffectComponent`: the render slot and the placement formula

> **PSX imitation:** this feature reproduces a behaviour of the original game (a fade drawn above the interface, so that it darkens the interface too: a warp fade darkening its life gauge, as the comment of `ScreenEffectLayer.AboveUI` says). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

`RenderPass2D.ScreenEffects = 750`, between `Effects` (500) and `UI` (1000): above all the scene/effects, below the UI **by default** (`ScreenEffectService.Layer == ScreenEffectLayer.BelowUI`, the default value). When `Layer == ScreenEffectLayer.AboveUI`, the component no longer submits the quad in its `Update` but registers as a post-interface overlay (`IPostUIOverlay`, default order `PostUIOverlayOrder.Default`) on the active view, as long as `Service.Active` is true (unregistered as soon as the layer changes, the effect turns off or the active view changes): `DefaultUICompositionService.Compose` draws it after `UIView.Draw()`, submitting to the sprite renderer then flushing it at once, never leaving a queue from one frame to the next (ADR-0033). No view pipeline and no pass is modified by this mode.

The component owns the 1x1 pixel (created lazily against the real `GraphicsDevice`; bypassed without exception if none is available) and submits the full-viewport quad (with `ignoresDepth: true`, ADR-0034: the veil darkens every pixel, whatever the depth already written) in its own `Update`, not in `Draw`: `CasaEngineGame.Update` runs `GameManager.UpdateWorld` (where the DLL pushes the state of the frame to the service) **before** all `GameComponent.Update`, so the state read here is already the one of the current frame.

```csharp
public void SubmitOverlay(SpriteRendererComponent renderer, Vector3 cameraPosition,
    int viewportWidth, int viewportHeight, Texture2D overlayTexture = null,
    Rectangle? scissorRectangle = null)
```

All the inputs are supplied by the caller: no `GraphicsDevice`, no read of `ScreenSizeWidth/Height` or `ActiveView` in this method, so it can run without a device, with an explicit texture in a test. The placement formula is **exactly** the one of the tint block of `BackdropRenderer.Draw` (consuming project, outside this repository): the quad is positioned at `cameraPosition - half viewport` (with the Y flip from world +Y up to screen +Y down), which cancels the camera's own transform and always makes it cover the whole screen, wherever the camera is. The quad is submitted at `z = cameraPosition.Z`: the fade thus follows the depth of the camera exactly like the tint of the scrolling layers (`ScrollingLayerComponent.Submit`, `cameraTarget.Z`, see [scrolling-layers.md](scrolling-layers.md) section 4), which has no observable effect as long as the camera stays at its default distance from the z = 0 plane (the consuming project's case) but prevents a fade from being rejected by depth behind a receded background layer if the camera ever moved away from z = 0.

`Update` resolves the only camera source: `ViewManager.ActiveView.Camera` (cast to `Camera2dComponent`; without a 2D camera the centre is the origin). The 2D camera is placed by its transform (ADR-0150): the centre of the quad is its world position in x and y, and its depth is the z of the camera minus `Camera2dComponent.DefaultDistance` (`ScreenEffectComponent.ResolveOverlayCentre`). The view size passed to `SubmitOverlay` is not `ScreenSizeWidth/Height` in pixels by default: the pure seam `TryGetCameraViewSize(camera, out width, out height)`, testable without a device, computes `(Viewport.Width / Zoom, Viewport.Height / Zoom)` in **world units** when the camera and its viewport are valid (for example, 320 x 236 in a consuming project), and `Update` falls back to `ScreenSizeWidth/Height` (pixels) only if it returns false (null camera, empty viewport); the overlay never stops being submitted for that. This size is therefore not in parity with the full-screen tint block of the scrolling layers (see [scrolling-layers.md](scrolling-layers.md), whose configuration carries its own 320x240 view size pushed by the DLL): the two mechanisms resolve their view size independently.

The scissor rectangle is resolved by `Update` under the same guard as the 1x1 pixel (`GraphicsDevice.ScissorRectangle`, or `(0, 0, viewportWidth, viewportHeight)` otherwise) and passed as the last optional parameter of `SubmitOverlay`. When the surface of the active view is not the back buffer (buffered virtual resolution, ADR-0087), the scissor is the `ViewportRect` of that surface (`ResolveOverlayScissor`), because the device scissor read at update belongs to the back buffer. In `AboveUI` mode, `Draw(graphicsDevice, view, frame)` uses the camera of the view it receives and the current device scissor, then flushes the sprite renderer at once.

### 3.1 Paths and order among the screen-space layers (ADR-0391)

A view draws its screen-space layers (`IScreenLayer`) in the order of an integer, as Godot's `CanvasLayer.layer` or Unity's `Canvas.sortingOrder` do: a higher order draws later, above. The interface is an entry of that order (`RenderView.InterfaceOrder`). The composition of the view (`DefaultUICompositionService.ComposeScreen`) draws the layers below the interface order, then the interface, then the other layers, then the post-interface overlays (`IPostUIOverlay`: the frozen frame at -100, the `AboveUI` veil at 0), which stay above every screen-space layer.

| Layer | Order | Default |
|---|---|---|
| Screen effect veil | `ScreenEffectService.SortOrder` (`int?`) | null: the order follows from `Layer` |
| 2D layer of `Renderer2DComponent` (`DrawSprite`, `DrawText`, `DrawLine`) | `Renderer2DComponent.ScreenLayerOrder` | `ScreenLayerOrder.Screen2D` = 200 |
| Interface | `RenderView.InterfaceOrder` | `ScreenLayerOrder.Interface` = 1000 |

`ScreenLayerOrder.Veil` = 100 is the order of the veil when it is a screen-space layer without an explicit order. The defaults keep today's look: veil, then 2D layer, then interface.

`Update` chooses the path of the veil on the active view each frame:

| `SortOrder` | `Layer` | Camera of the active view | Path |
|---|---|---|---|
| set | any | any | screen-space layer at `SortOrder` |
| null | `AboveUI` | any | post-interface overlay, as before |
| null | `BelowUI` | not a `Camera2dComponent` | screen-space layer at 100 |
| null | `BelowUI` | `Camera2dComponent`, every other screen-space layer of the view (interface included) above 100 | world quad queued at pass 750, as before (§3) |
| null | `BelowUI` | `Camera2dComponent`, another layer at 100 or below | screen-space layer at 100, so the order asked for holds |

An independent veil (§2.0.3) never takes the world quad: it is a screen-space layer of each view of its world, at its `SortOrder` or 100, or a post-interface overlay with `AboveUI`. The table above is about the main overlay only.

As a screen-space layer the veil, its wipe band, its picture and its mask cover the rectangle of the view (`RenderFrame.ViewportRect`, in pixels of its target), drawn through the screen frame of `ScreenEffectComponent.ResolveScreenSpaceFrame` at that size, with the scissor of the device, without depth. It is drawn after the whole scene, particles and 3D lines included. When the view is composed after the tonemapping of the linear HDR pipeline (`RenderFrame.ComposedAfterTonemap`), the destination holds display colours and the veil is drawn with `LinearColorActive` false, so its colour is the colour asked for; a pipeline that composes in the HDR target (the editor's `OverlayViewPipeline`) keeps the frame's colour settings and tonemaps the veil with the scene. The `AboveUI` veil uses the same colour rule, and the view rectangle under a camera that is not 2D; under a 2D camera it keeps the camera centre and view size.

Under a 2D camera, by default, nothing changes: the veil stays under particles and 3D lines. A game that wants it above them, or above the 2D layer, gives it an order:

```csharp
var effects = game.ScreenEffectComponent.Service;
effects.SortOrder = 300;                 // above the 2D layer (200), under the interface (1000)
effects.StartFade(0, 0, 0, 0, 0, 0, 0, 255, 0.5f, SpriteBlendMode.AlphaBlend);

game.Renderer2DComponent.ScreenLayerOrder = 50; // or: the 2D layer under the default veil (100)
```

`SortOrder` is a rendering setting like `Layer`: `Clear` leaves it. A UI `fade_screen` always sets it (§5.1). The 2D layer is registered on every view just before the view is drawn and drawn by the first view that composes it; a queue no view drew is drawn by the fallback after the render pipeline, with one warning when a view was drawn during the frame but none composed the layer. A view the pipeline skips (drawn on demand, throttled or disabled) does not count.

---

## 4. Blending: `SpriteBlendMode.Additive` / `.Subtractive`

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the additive and subtractive blend modes of the PSX GPU, which the original fades use, saturated per channel). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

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

The `from` of the ramp is the current colour of the service when the instruction is created (`FadeScreenInstruction`); the alpha is 255 and the layer is not set. The action `FadeScreenFrames`, counted in frames, is removed ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)); a version 1 file that uses it is upgraded to the explicit form below (§5.0.2). `FadeScreen` is in the add menu of the cutscene editor (`CutsceneActionCatalog`, screen category).

### 5.0 Explicit form of `FadeScreen` (ADR-0340)

[ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md). `FadeScreen` also has an explicit form, in seconds, with a start colour, a layer and a wipe:

```json
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "duration_seconds": 0.5,
  "layer": "AboveUI", "blend_mode": "AlphaBlend" }
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 255], "duration_seconds": 0.75,
  "layer": "AboveUI", "blend_mode": "AlphaBlend", "wipe_edge": "Left", "wipe_from": 0, "wipe_to": 1 }
```

- The action is in the explicit form as soon as it has `from`, `to`, `layer`, `sort_order`, `wipe_edge`, `wipe_from` or `wipe_to` (or a key of §5.0.1). `from` and `to` are then required (`[r, g, b]`, opaque, or `[r, g, b, a]`, integers 0 to 255); `layer` (`BelowUI`, `AboveUI`) defaults to `BelowUI`; `sort_order` is any signed 32-bit integer, read, saved and validated like the `sort_order` of `fade_screen` (§5.2, ADR-0391: a value that is not a whole number in that range is a validation error, equal orders are accepted and warned once per view and order when drawn), and is not written when it is absent; with a `wipe_edge`, `wipe_from` and `wipe_to` are required, each from 0 to 1, and without one neither is accepted; `r`, `g` or `b` together with these keys is a validation error. Without any of them the action is the colour-only form above, read, saved and played as before: it sets neither `Layer` nor `SortOrder` and keeps those a previous explicit fade left (ADR-0392).
- The explicit form sets `SortOrder` (the value, or null without `sort_order`), then `Layer`, and starts the ramp in the update in which the action is reached, so the first value drawn belongs to the ramp and the result does not depend on a previous fade. It ends when the service's ramp it started is over (`IsFading` false) or replaced (`RampSerial` changed): it keeps no clock of its own, the service is advanced by whatever draws it. A duration of 0 applies the target and runs the next action in the same update.
- On a director whose clock the game advances it is posed at the steps, like the colour-only form (§5.0.3).
- `Projects/TimedScreenSample` uses it: fades in and out above the UI, and a wipe from the left in `second.cutscene`.

### 5.0.1 Transition through a mask in `FadeScreen` (ADR-0343)

[ADR-0343](../decisions/0343-screen-fades-can-reveal-through-a-mask-texture.md). The explicit form also takes the keys of a transition through a mask (§2.0.2):

```json
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 255], "duration_seconds": 1,
  "layer": "AboveUI", "blend_mode": "AlphaBlend",
  "mask": "diagonal-mask", "mask_from": 1, "mask_to": 0, "mask_softness": 0.15 }
```

| Key | Value | Default |
|---|---|---|
| `mask` | The catalogue name or the GUID of a `.texture` asset (catalogue type `texture`) | none: no mask |
| `mask_from`, `mask_to` | The coverage at the start and at the end, 0 to 1 | required with `mask` |
| `mask_softness` | The width of the soft edge, in grey levels, 0 to 1 | 0.1 |
| `mask_invert` | `true` covers the lighter pixels first | `false` |

- Any of these keys puts the action in the explicit form. The validator refuses a `mask_*` key without `mask`, `mask` without `mask_from` or `mask_to`, a value outside 0..1, and `mask` together with `wipe_edge`: a fade is either a wipe or a transition through a mask.
- The texture is found when the action starts. An unknown name, an asset that is not a texture, a texture without an image, or a world without a running game fails the play with the reason.
- Texture lifetime: the action holds the texture asset from its start to its end, stop and failure included. The asset manager then keeps it until it collects the assets nobody holds, at the next world change (ADR-0036). A mask ramp that ends at 1 removes the mask (§2.0.2); one that ends between 0 and 1 and is left in place across a world change is not drawn once its texture is freed.
- The editor offers the five keys in the Inspector, `mask` as a list of the project's textures, and its preview draws the mask ([cutscene-editor.md](../editor/cutscene-editor.md)).
- `Projects/TimedScreenSample` uses it: `first.cutscene` reveals the first screen from opaque black through `Images/diagonal-mask.png`, above the UI; `third.cutscene` does the same below the UI (`layer` `BelowUI`), so the text of the screen shows from the start and only the world is revealed.


### 5.0.2 Upgrade of the frame actions (ADR-0392)

[ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md). `WaitFrames`, `FadeScreenFrames` and the two overloads of `ScreenEffectService.StartFadeFrames`, deprecated by [ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md), are removed: a frame has no fixed duration, its length depends on the rate the game runs at. A `.cutscene` file of version 1 still loads: it is upgraded to version 2 on load, before it is read (see [the cutscene format](cutscene_commandes_sequentielles_async_coroutine.md#version-2-and-the-upgrade-of-version-1-files-adr-0392)).

| Version 1 | Version 2, written by the upgrade |
|---|---|
| `{ "type": "WaitFrames", "frames": N }` | `{ "type": "Wait", "seconds": N / R }` |
| `{ "type": "FadeScreenFrames", "from": …, "to": …, "frames": N, "layer": …, "blend_mode": …, "wipe_edge": …, "wipe_from": …, "wipe_to": … }` | `{ "type": "FadeScreen", "from": …, "to": …, "duration_seconds": N / R, "layer": …, "blend_mode": …, "wipe_edge": …, "wipe_from": …, "wipe_to": … }`: the explicit form (§5.0), with the same keys |

- R is `CutsceneAsset.Version1FramesPerSecond`, 60, unless the version 1 file declares another rate with its root key `frames_per_second`: at 60, 30 frames are 0.5 s. The seconds are written as the `float` the loader reads; every other key of the action is copied as it is, and none is added.
- A frame action that the version 1 validator refused (for example a missing `frames` or `layer`) is not converted: it reads as an unknown type, and the validator gives the cause and the expected conversion.
- In a version 2 file, `WaitFrames` and `FadeScreenFrames` are unknown types: the error names the replacement in seconds and the version 1 upgrade. `frames_per_second` is an error there.
- Code is not upgraded: a call of `StartFadeFrames(…, frames, blend)` becomes `StartFade(…, durationSeconds: frames / rate, blend)`, and the wipe overload `StartFade(…, durationSeconds: frames / rate, blend, edge, fromCoverage, toCoverage)`.
- On a clock the game advances (ADR-0304), a `Wait` of N / `StepsPerSecond` seconds lasts exactly N steps (`CutsceneDirector.StepsFor`), up to 3 × 10⁶ steps. A version 1 `WaitFrames` that never ends (`int.MaxValue`) becomes a `Wait` of 35 791 394 s; the form that holds a sequence until the game releases it is a `WaitSignal` (ADR-0344).
- The coroutine instruction `WaitForFrames` and the counter `CutsceneDirector.PlayElapsedFrames` are kept.

### 5.0.3 On a game-driven clock (ADR-0434)

[ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md). A director whose clock the game advances (ADR-0304) plays `FadeScreen` in all its forms: it starts no ramp, and poses the value of each step with `PoseFade` (§2).

- **Steps.** F is `CutsceneDirector.StepsFor(duration_seconds)`, 0 for a duration of 0. The first step of the action sets `SortOrder` then `Layer` (explicit form) and poses 1 / F of the way; step k poses k / F, step F the exact target, and the next action runs on step F + 1. F = 0 poses the target and the next action runs on the same step.
- **One step ahead, and `from` is never drawn.** These are the values the director of the world draws. A gesture or an effect key of the same duration, started on the same step, reaches its target one step later. Where a flash must match a character, use a `screen_veil`.
- **Between two steps nothing moves**, whatever the frame rate, and several steps in one frame show the value of the last one. The fade is drawn as posed, without render interpolation.
- **Stop.** A play that ends before the last step (`Stop`, a replacing `Play`, a failure, a cleared world) poses the target at once.
- **A flash in two fades.** The first one lasts one step and poses the full colour on the step it starts; the second one goes back to black, which adds nothing:

```json
{ "type": "FadeScreen", "from": [0, 0, 0], "to": [170, 165, 140], "duration_seconds": 0.066667, "blend_mode": "Additive" },
{ "type": "FadeScreen", "from": [170, 165, 140], "to": [0, 0, 0], "duration_seconds": 0.333333, "blend_mode": "Additive" }
```

At 15 steps per second that is 1 step then 5. A first fade with a duration of 0 followed by another fade is not seen: both pose on the same step. `CutsceneManualClockDemo` flashes this way on its hit.

### 5.1 UI screens: the `fade_screen` action

A project with no DLL reaches the same service from a `.uiscreen` (ADR-0081, [data-driven-screens.md](data-driven-screens.md#fades)). `fade_screen` sets `SortOrder` (null without `sort_order`, ADR-0391), then `Layer`, then calls `StartFade`, and `wait_fade` holds the rest of the list while `IsFading` is true.

| | Cutscene `FadeScreen` (colour-only form) | UI `fade_screen` |
|---|---|---|
| Waiting | The action blocks | A separate `wait_fade` action |
| Layer | Not set | `layer`, required |
| Order | Not set | `sort_order`, optional; null when left out |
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

- **No dedicated editor panel for the service itself**: the editor reaches it through the cutscene action `FadeScreen` (`CutsceneActionCatalog`); a version 1 `FadeScreenFrames` opens upgraded to the explicit `FadeScreen` (ADR-0392). The UI action `fade_screen` is written by hand in the JSON: the editor has no panel for UI screen actions (ADR-0078). Checked by reading: in `CasaEngine.Editor` and `CasaEngine.EditorServices`, `UIScreenCommandData`, `UIScreenActionData` and the `ui_commands` key appear only in `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (the writer of the asset); `UIScreenInspectorPanel` and `UIScreenHierarchyPanel` do not reference them (`UICommandStack` there is the undo stack).
- **Camera that is not 2d.** Fixed by ADR-0391: below or above the UI, the veil of a view without a `Camera2dComponent` covers the rectangle of the view in screen space (§3.1).
- **Equal orders.** Two screen-space layers of the same order draw in an order that is not guaranteed; the engine writes one warning per view and order. Use distinct orders.
- **The 2D layer's order is read when the view is drawn.** The veil chooses its path in `Update`, before the views are drawn, and keeps it for the frame: under a 2D camera, a change of `Renderer2DComponent.ScreenLayerOrder` across 100, in either direction, takes effect on the veil one frame later. The frame in between keeps the look of the previous order; it never loses the veil.
- **Composition service provided by the host.** An `IUICompositionService` passed to `EngineRuntimeContext`, or a view pipeline of the host, draws the screen-space layers only if it calls `DefaultUICompositionService.ComposeScreen`; otherwise the veil as a screen-space layer is not drawn and the 2D layer is drawn after the render pipeline. Each case writes one warning (`[ScreenEffect]`, `[Renderer2D]`).
- **`Renderer2DComponent` is no longer a renderer of the view** (breaking, ADR-0391). It implements neither `IViewFlushableRenderer` nor `IPostTonemapRenderer`, and `FlushPostTonemap` is removed. A host with its own `RenderPipeline` leaves it out of the renderer list, calls `Renderer2DComponent.RegisterOn(view)` for each view from `BeforeViewRender`, and lets `DefaultUICompositionService.ComposeScreen` draw it; `Flush` still draws the queue at once.
- **Editor views.** `OverlayViewPipeline` composes after the world grid and the gizmos: the 2D layer and the screen-space veil pass above them, and in the linear HDR pipeline they are tonemapped with the scene.
- **One main overlay**: the ramps, the wipe, the mask and the picture belong to the one main overlay of the service. Several veils at once are independent veils (§2.0.3), which have none of them. Several directors that pose the main overlay are not arbitrated: the last pose wins.
- **An overlay stays active on its target.** A fade that ends on an additive black, as a flash does, leaves an invisible quad drawn each frame; `Clear` is left to the game or to a later action.
- **A step made after `ScreenEffectComponent.Update`** shows its fade one frame later when the overlay is below the interface.
- **No picture in data.** A picture (section 2.0.1) is set only by code: no cutscene or UI action sets one, and the editor's cutscene preview draws the plain colour.
- **Mask stretched over the view.** A transition through a mask (§2.0.2) stretches its texture over the whole view; no crop keeps its aspect ratio. Gradients generated without a texture, and a mask in the UI action `fade_screen`, are not provided (ADR-0343, "Out of this record").
- **Active view only, for the main overlay.** Only `ViewManager.ActiveView` receives it; an independent veil covers every view of its world (§2.0.3). With the main overlay, in a split screen, the other views are not veiled, and the veil does not spill over them.
- All the PSX fidelity (16.16, channel swap, truncating division, persistence locks, tick cadence) is a problem of the consuming DLL, not of this engine mechanism: it is wired on the game side (outside this engine repository).
- **The frozen frame** (keeping the last image of the game and showing it under the veil) is another engine mechanism, described in [frozen-frame.md](frozen-frame.md) (ADR-0086); it is a post-UI overlay of order -100 against 0, so it draws under a veil placed above the interface; being opaque, it covers the interface and a veil placed below it.
- **The veil below the interface is submitted once per `Update` on the world path (D3, open question).** This holds for the world quad under a 2D camera (§3.1); the screen-space veil is drawn once, by the composition of the view. `ScreenEffectComponent.Update` queues the quad at every call and the queue is emptied at the flush of the view; with several updates before one draw (fixed time step) the copies pile up and, for a mode other than opaque or an alpha below 255, each blends with the previous. The veil above the interface is drawn in `Draw` and is not concerned. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D3.
- **The scissor of the veil below the interface on the world path** (under a 2D camera, §3.1) is taken from the surface of the view for a view drawn into its own target (`ResolveOverlayScissor`), the correction that the other overlay-like components (scrolling layers, cellular layers, effect quads) did not receive: see D4 in [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md).
