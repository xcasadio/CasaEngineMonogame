# Effets d'écran CasaEngine — fondu / teinte plein écran

> **Status:** Implemented
> **Verified against:** `177dd38e3`
> **Summary:** `ScreenEffectService` and `ScreenEffectComponent` draw a full-screen tint, a band anchored to an edge (wipe), or a transition through a greyscale mask, with an optional fade (seconds or frames, alpha, additive/subtractive blend, below or above the UI, or at an explicit order among the view's screen-space layers); the document covers their use, cutscene and UI actions, and limits.
> **Code:** `CasaEngine/Framework/Rendering/ScreenEffects/ScreenEffectService.cs`, `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`

Une teinte plein écran, avec fondu optionnel : le mécanisme générique dont le premier consommateur
est le fondu d'entrée d'Alundra (E10). Le patron d'architecture est celui du système audio :
service sans MonoGame + composant mince.

---

## 1. Vue d'ensemble

```text
ScreenEffectService           état : actif, r/g/b (byte), SpriteBlendMode, rampe optionnelle
        ↑
ScreenEffectComponent          GameComponent : possède le pixel 1x1, soumet le quad chaque frame
```

Point d'entrée depuis le jeu : `game.ScreenEffectComponent.Service`.

The veil is one of the screen-space layers of the active view, drawn at an explicit order with the 2D layer of `Renderer2DComponent` and the interface (ADR-0391); under a 2D camera, by default, it keeps its world quad. See §3.1.

`ScreenEffectService` ne contient **aucun type MonoGame** (pas de `Color`, pas de `Game`) : c'est ce
qui rend la rampe testable sans périphérique graphique, exactement comme `AudioService`.

**Moteur = mécanisme, DLL = politique** : toutes les bizarreries de fidélité PSX — 16.16, échange de
canaux, division tronquante, verrou de persistance, cadence par tick logique — restent dans la DLL du
jeu, qui calcule ses propres machines et pousse `(r, g, b, blend, actif)` au service chaque frame. Le
service lui-même ne sait rien de tout cela ; sa propre commodité `StartFade` est une rampe linéaire
générique, sans mémoire au-delà de la dernière couleur reçue.

---

## 2. `ScreenEffectService`

```csharp
var effects = game.ScreenEffectComponent.Service;

// Teinte immédiate, sans rampe.
effects.SetOverlay(r: 0, g: 0, b: 0, SpriteBlendMode.Subtractive);

// Rampe : "from" et "to" sont fournis par l'appelant (le service ne mémorise rien de sa propre
// machine de couleur - c'est au consommateur, ici la DLL, de suivre son état courant).
effects.StartFade(fromR: 255, fromG: 255, fromB: 255, toR: 0, toG: 0, toB: 0,
    durationSeconds: 0.32f, SpriteBlendMode.Subtractive);

// Désactive : plus rien n'est soumis tant que SetOverlay/StartFade n'est pas rappelé.
effects.Clear();

// Couche : par défaut BelowUI (comportement inchangé). AboveUI dessine le quad après la composition
// de l'interface MGUI, pour qu'un fondu assombrisse une jauge dessinée en MGUI avec la scène - voir
// ADR-0033. `Clear()` ne touche jamais à `Layer` : c'est un réglage de rendu, pas un état de fondu.
effects.Layer = ScreenEffectLayer.AboveUI;
```

Sémantique de la rampe, calquée sur `AudioService.FadeVoice` : cible atteinte exactement à la fin de
la durée, aucun dépassement sur une frame longue, `durationSeconds` à 0 (ou `NaN`) applique la cible
immédiatement. Un second `StartFade` appelé pendant une rampe en cours redémarre proprement dès lors
que l'appelant passe la valeur courante comme nouveau `from` — le service ne fait aucune magie
supplémentaire, il ne fait que ramper entre les deux valeurs qu'on lui donne.

`Update(elapsedSeconds)` avance la rampe ; sans rampe en cours, c'est un no-op sans allocation.

`StartFadeFrames(…, int frames, blend)` ajoute une rampe comptée en appels d'`Update` : le pas k donne l'interpolation par k / `frames`, le pas `frames` pose la cible exacte, quel que soit le temps écoulé. `StartFade`, `SetOverlay` et `Clear` l'annulent. Elle sert l'action de cutscene `FadeScreenFrames` ; voir [data-driven-screens.md](data-driven-screens.md#timed-screens-from-a-cutscene) (ADR-0088).

> **Deprecated** ([ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md)): the two overloads of `StartFadeFrames` carry `[Obsolete]` (a compiler warning, CS0618) and keep their behaviour until they are removed. A frame has no fixed duration: use `StartFade` with `durationSeconds` = frames / rate, the rate the code was written for; the wipe has its own `StartFade` overload in seconds (§2.0). See the migration note in §5.0.2.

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
- The ramp in seconds has the same wipe ([ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md)): `StartFade(fromR, fromG, fromB, fromA, toR, toG, toB, toA, durationSeconds, blend, edge, fromCoverage, toCoverage)` ramps the coverage with the progress of the ramp, without rounding, and sets the exact target on arrival; a duration of zero (or NaN) sets the target colour and coverage at once. It validates like the frame overload. The cutscene action `FadeScreen` reaches it through the same `wipe_*` keys (§5).
- A band in the middle of the view, a diagonal wipe and a wipe through a fixed mask are not supported. A picture (§2.0.1) is stretched over the band, it moves with it.

```csharp
// The same wipe over 0.5 s, whatever the update rate.
effects.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0.5f, SpriteBlendMode.Opaque,
    ScreenWipeEdge.Left, fromCoverage: 0f, toCoverage: 1f);
```

### 2.0.0 Ramp serial (`RampSerial`)

`RampSerial` is an integer incremented by every `StartFade`, `StartFadeFrames`, `SetOverlay` and `Clear`, of any overload; advancing a ramp with `Update` does not change it. A caller that notes it when it starts a ramp knows that ramp is still the current one while the number is unchanged: the ramp is over when `IsFading` is false, or replaced when the number changed. The explicit form of the cutscene action `FadeScreen` ends this way (§5).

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

- `SetOverlayPicture(picture, source)` stretches `source` of `picture` over the covered area (`GetCoveredArea`, §2.0), multiplied by the colour of the service, with its blend, its layer and `ignoresDepth`. A null picture throws `ArgumentNullException`, a source whose width or height is 0 or less throws `ArgumentOutOfRangeException`. `OverlayPicture` (null by default) and `OverlayPictureSource` read the setting.
- It is set on `ScreenEffectComponent`, not on the service, which keeps no MonoGame type. `SetOverlay`, `StartFade`, `StartFadeFrames` and `Clear` leave it; `ClearOverlayPicture()` removes it.
- The component does not own the picture and never disposes it; the game may change its pixels between frames.
- The source is drawn like any sprite of the sprite renderer: the top row of the source at the top of the covered area (`SpriteRendererComponent`, `_vertexTopLeft` at (-0.5, 0.5) takes `sourceInTexture.Top`).
- Without a picture nothing changes: the scale given to the renderer is the covered size divided by the source size, and the white pixel's source is 1×1.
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
- A ramp that arrives at a coverage of 1 removes the mask: the plain overlay covers the whole view, and no longer depends on the texture. A ramp that ends between 0 and 1 keeps the mask until `SetOverlay`, another `StartFade`, `StartFadeFrames` or `Clear` removes it.
- The mask is stretched over the whole view, whatever its aspect ratio (P11); the covered area of §2.0 is then the whole view. A texture that is null or disposed draws nothing.
- Demo: key 4 of the tile map demo (`TileMapDemo`, action `TileMap.MaskTransition`) covers the screen in black through a grainy diagonal mask made by its code, then reveals it the same way.

### 2.1 Alpha channel (`A`, byte)

`ScreenEffectService` also carries an alpha channel, `A` (byte, default `255`, fully opaque). Two overloads take it
explicitly; the R/G/B-only `SetOverlay`/`StartFade` overloads delegate to them with `a = 255` (the cutscene `FadeScreen`
action in `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs` uses the R/G/B-only `StartFade`):

```csharp
effects.SetOverlay(r: 0, g: 0, b: 0, a: 128, SpriteBlendMode.AlphaBlend);

effects.StartFade(fromR: 0, fromG: 0, fromB: 0, fromA: 0,
    toR: 0, toG: 0, toB: 0, toA: 255,
    durationSeconds: 0.5f, SpriteBlendMode.AlphaBlend);
```

`Update` interpolates `A` exactly like `R`/`G`/`B`. `Clear()` leaves `A` untouched, exactly as it
already leaves `Layer`/`R`/`G`/`B` untouched: it is a rendering setting the overlay carries between
activations, not fade state.

There are two ways to fade the screen:

- **Alpha fade** (`SpriteBlendMode.AlphaBlend`, i.e. `BlendState.NonPremultiplied`): a modern fade
  toward an arbitrary target colour, blending `lerp(scene, Color(R,G,B), A/255)`.
  `ScreenEffectComponent.SubmitOverlay` draws the overlay quad with `new Color(Service.R, Service.G,
  Service.B, Service.A)`
  (`CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs`) over an opaque white
  1×1 pixel (`GetOrCreatePixelTexture`), so the sprite
  shader's non-premultiplied output (`texel * Color`, see `SpriteBlendMode.AlphaBlend`'s doc comment,
  `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`) is exactly `Color`, and
  `BlendState.NonPremultiplied` (`SourceAlpha`/`InverseSourceAlpha`) blends it against the
  destination with no premultiplication anywhere on this path.
- **Additive / subtractive** (`SpriteBlendMode.Additive` / `.Subtractive`, §4): the PSX-accurate
  colour math where the fade intensity is carried by the colour itself, not by alpha — this only
  works because these blend states ignore the overlay's alpha for the colour output. The Alundra
  port depends on `Subtractive` to reproduce the original PlayStation fade and keeps using it
  unchanged.

---

## 3. `ScreenEffectComponent` — le cran de rendu et la formule de placement

`RenderPass2D.ScreenEffects = 750`, entre `Effects` (500) et `UI` (1000) : au-dessus de toute la
scène/des effets, sous l'UI **par défaut** (`ScreenEffectService.Layer == ScreenEffectLayer.BelowUI`,
la valeur par défaut). Quand `Layer == ScreenEffectLayer.AboveUI`, le composant ne soumet plus le
quad dans son `Update` mais s'enregistre comme surcouche post-interface (`IPostUIOverlay`, ordre par défaut
`PostUIOverlayOrder.Default`) sur la vue active, tant que `Service.Active` est vrai (désenregistré dès que la couche change, que
l'effet s'éteint ou que la vue active change) : `DefaultUICompositionService.Compose` la dessine après `UIView.Draw()`, en soumettant au
renderer de sprites puis en le vidant immédiatement, sans jamais laisser de file d'une image à
l'autre (ADR-0033). Aucun pipeline de vue ni aucune passe n'est modifié par ce mode.

Le composant possède le pixel 1×1 (créé paresseusement contre le `GraphicsDevice` réel ; contourné
sans exception si aucun n'est disponible) et soumet le quad plein viewport (avec `ignoresDepth: true`, ADR-0034 : le voile
assombrit tous les pixels, quelle que soit la profondeur déjà écrite) dans son propre `Update` —
pas dans `Draw` : `CasaEngineGame.Update` exécute `GameManager.UpdateWorld` (où la DLL pousse l'état
de la frame au service) **avant** tous les `GameComponent.Update`, donc l'état lu ici est déjà celui
de la frame courante.

```csharp
public void SubmitOverlay(SpriteRendererComponent renderer, Vector3 cameraPosition,
    int viewportWidth, int viewportHeight, Texture2D overlayTexture = null,
    Rectangle? scissorRectangle = null)
```

Tous les intrants sont fournis par l'appelant — aucun `GraphicsDevice`, aucune lecture de
`ScreenSizeWidth/Height` ou d'`ActiveView` dans cette méthode — ce qui la rend exerçable sans
périphérique, avec une texture explicite en test. La formule de placement est **exactement** celle
du bloc teinte de `BackdropRenderer.Draw` (dépôt Alundra) : le quad est positionné à
`cameraPosition - demi-viewport` (avec le flip Y du monde +Y-haut vers l'écran +Y-bas), ce qui annule
la propre transformation caméra et fait toujours couvrir tout l'écran, où que soit la caméra. Le quad
est soumis à `z = cameraPosition.Z` : le fondu suit ainsi
la profondeur de la caméra exactement comme la teinte des couches défilantes
(`ScrollingLayerComponent.Submit`, `cameraTarget.Z` — voir [scrolling-layers.md](scrolling-layers.md)
§4), ce qui reste sans effet observable tant que la caméra reste à sa distance par défaut du plan z = 0 (le cas d'Alundra)
mais évite qu'un fondu se retrouve rejeté en profondeur derrière une couche d'arrière-plan reculée si
la caméra s'éloignait un jour de z = 0.

`Update` résout la seule source caméra : `ViewManager.ActiveView.Camera` (casté
en `Camera2dComponent` ; sans caméra 2D, le centre est l'origine). La caméra 2D est posée par sa transformation (ADR-0150) : le centre du quad
est sa position monde en x et y, et sa profondeur est le z de la caméra moins `Camera2dComponent.DefaultDistance`
(`ScreenEffectComponent.ResolveOverlayCentre`). La taille de vue passée à
`SubmitOverlay` n'est pas `ScreenSizeWidth/Height` en pixels par défaut : la couture pure `TryGetCameraViewSize(camera, out width, out height)` — testable sans
périphérique — calcule `(Viewport.Width / Zoom, Viewport.Height / Zoom)` en **unités monde** quand la
caméra et son viewport sont valides (320 × 236 côté Alundra), et `Update` ne replie sur
`ScreenSizeWidth/Height` (pixels) que si elle renvoie faux (caméra nulle, viewport vide) — l'overlay
ne cesse jamais d'être soumis pour autant. Cette taille n'est donc pas en parité avec le bloc
teinte plein écran des couches défilantes (voir [scrolling-layers.md](scrolling-layers.md), dont la
configuration porte sa propre taille de vue 320×240 poussée par la DLL) : les deux mécanismes
résolvent leur taille de vue indépendamment. Le rectangle de ciseaux est résolu par `Update` sous la
même garde que le pixel 1×1 (`GraphicsDevice.ScissorRectangle`, ou `(0, 0, viewportWidth,
viewportHeight)` à défaut) et passé en dernier paramètre optionnel de `SubmitOverlay`. Quand la surface de la vue active n'est pas le back-buffer (résolution
virtuelle à tampon, ADR-0087), le ciseau est le `ViewportRect` de cette surface (`ResolveOverlayScissor`), car le ciseau du périphérique lu à
l'update appartient au back-buffer. En mode `AboveUI`, `Draw(graphicsDevice, view, frame)` utilise la caméra de la vue reçue, le ciseau courant du
périphérique, puis vide immédiatement le renderer de sprites.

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

## 4. Fusion : `SpriteBlendMode.Additive` / `.Subtractive`

Formules exactes de la GPU PSX (par canal, saturées), en plus des états `Opaque`/`AlphaBlend`
existants :

| Mode | `ColorBlendFunction` | Facteurs couleur | Facteurs alpha |
|---|---|---|---|
| `Additive` | `Add` | `One` / `One` | `Add`, `Zero` / `One` |
| `Subtractive` | `ReverseSubtract` (**pas** `Subtract`, qui calculerait src − dst) | `One` / `One` | `Add`, `Zero` / `One` |

`GetBlendState` (dans `SpriteRendererComponent`) rend des instances **en cache**, jamais allouées par
appel/run — le même contrat anti-allocation que les états existants.

---

## 5. Cutscenes : l'action `FadeScreen`

Action de cutscene (`FadeScreenCutsceneActionData`, type `FadeScreen`), calquée sur `FadeMusic` :

| Action | Bloquante ? | Champs |
|---|---|---|
| `FadeScreen` | **oui** | `r`, `g`, `b`, `duration_seconds`, `blend_mode` |

Bloquante parce que l'action suivante doit démarrer une fois l'écran arrivé à la couleur cible,
exactement pour la même raison que `FadeMusic` attend la fin de sa rampe. L'exécution passe par la
fabrique de coroutines, qui appelle la commodité `StartFade` du service au premier tick puis attend
`duration_seconds` avant de laisser passer la suite — la rampe elle-même est avancée par
`ScreenEffectService.Update`, pas par la coroutine.

Le `from` de la rampe est la couleur courante du service au moment de la création de l'instruction (`FadeScreenInstruction`) ; l'alpha est
255 et la couche n'est pas posée. Une seconde action, `FadeScreenFrames`, est décrite au §2 (rampe comptée en images).

### 5.0 Explicit form of `FadeScreen` (ADR-0340)

[ADR-0340](../decisions/0340-cutscene-screen-fades-in-seconds-match-frame-fades.md). `FadeScreen` also takes the keys of `FadeScreenFrames`, in seconds:

```json
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 0], "duration_seconds": 0.5,
  "layer": "AboveUI", "blend_mode": "AlphaBlend" }
{ "type": "FadeScreen", "from": [0, 0, 0, 255], "to": [0, 0, 0, 255], "duration_seconds": 0.75,
  "layer": "AboveUI", "blend_mode": "AlphaBlend", "wipe_edge": "Left", "wipe_from": 0, "wipe_to": 1 }
```

- The action is in the explicit form as soon as it has `from`, `to`, `layer`, `wipe_edge`, `wipe_from` or `wipe_to` (or a key of §5.0.1). `from` and `to` are then required (`[r, g, b]`, opaque, or `[r, g, b, a]`, integers 0 to 255); `layer` (`BelowUI`, `AboveUI`) defaults to `BelowUI`; the wipe keys follow the rules of `FadeScreenFrames`; `r`, `g` or `b` together with these keys is a validation error. Without any of them the action is the colour-only form above, read, saved and played as before.
- The explicit form sets the layer and starts the ramp in the update in which the action is reached, like `FadeScreenFrames`, so the first value drawn belongs to the ramp and the result does not depend on a previous fade. It ends when the service's ramp it started is over (`IsFading` false) or replaced (`RampSerial` changed): it keeps no clock of its own, the service is advanced by whatever draws it. A duration of 0 applies the target and runs the next action in the same update.
- Like the colour-only form, it is refused on a director whose clock the game advances (ADR-0304).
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
Les deux figurent dans le catalogue d'actions de l'éditeur de cutscene (`CutsceneActionCatalog`, catégorie écran).

### 5.0.2 Migration from the frame actions (ADR-0341)

[ADR-0341](../decisions/0341-frame-counted-cutscene-and-fade-apis-are-deprecated.md). `WaitFrames`, `FadeScreenFrames` and `ScreenEffectService.StartFadeFrames` are deprecated: a frame has no fixed duration, its length depends on the rate the game runs at. Files that use them still load, save and play as before; the validator adds a warning to each of these actions, and the editor no longer offers them in its add menu, though an existing action stays editable. They will be removed in a later step, once the projects that use them have migrated.

| Deprecated | Replacement |
|---|---|
| `{ "type": "WaitFrames", "frames": N }` | `{ "type": "Wait", "seconds": N / rate }` |
| `{ "type": "FadeScreenFrames", "from": …, "to": …, "frames": N, "layer": …, "blend_mode": …, "wipe_edge": …, "wipe_from": …, "wipe_to": … }` | `{ "type": "FadeScreen", "from": …, "to": …, "duration_seconds": N / rate, "layer": …, "blend_mode": …, "wipe_edge": …, "wipe_from": …, "wipe_to": … }`: the explicit form (§5.0), with the same keys |
| `StartFadeFrames(…, frames, blend)` | `StartFade(…, durationSeconds: frames / rate, blend)` |
| `StartFadeFrames(…, frames, blend, edge, fromCoverage, toCoverage)` | `StartFade(…, durationSeconds: frames / rate, blend, edge, fromCoverage, toCoverage)` |

- The rate is the one the content was written for; only its author knows it, so no converter is provided. At MonoGame's default rate of 60 updates a second (§5.2), 30 frames are 0.5 s.
- On a clock the game advances (ADR-0304), a `Wait` of N / `StepsPerSecond` seconds lasts exactly N steps (`CutsceneDirector.StepsFor`). A `WaitFrames` that never ends (`int.MaxValue`), used to hold a sequence, becomes a `WaitSignal` that no one signals (ADR-0344).
- The coroutine instruction `WaitForFrames` and the counter `CutsceneDirector.PlayElapsedFrames` are not deprecated.

### 5.1 UI screens: the `fade_screen` action

A project with no DLL reaches the same service from a `.uiscreen` (ADR-0081, [data-driven-screens.md](data-driven-screens.md#fades)). `fade_screen` sets `SortOrder` (null without `sort_order`, ADR-0391), then `Layer`, then calls `StartFade`, and `wait_fade` holds the rest of the list while `IsFading` is true.

| | Cutscene `FadeScreen` | UI `fade_screen` |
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

Limits:

- A step is only exact when it divides 255. 16 per frame over 16 frames gives values that are not all multiples of 16, ending on 255.
- A duration rounded up ends one frame late: 0.8501 instead of 0.85 finishes on frame 52, not 51.
- The first step shows on the frame of the action, not the next one, when the fade starts from the UI: the UI updates before `ScreenEffectComponent`. Against a target that draws its first step one frame after the input, this is one frame early.
- A fade started when a world starts shows `from` on its first frame and its first step on the second, because a world's time starts at its first frame (ADR-0082). It reaches `to` on frame N + 1 for N steps, one frame later than a fade started from the UI: 255, 250, then 5 by 5 down to 0 on frame 52 for the fade above. A screen opened by `open_screen` during a world counts like the UI. A `BelowUI` fade stacks two quads on that first frame, see [data-driven-screens.md](data-driven-screens.md#limits).
- The last value is `to`. A target whose last visible value is lower ends higher here.
- A late frame loses steps. Under a fixed step MonoGame replays the time as Updates with no `Draw`, up to `Game.MaxElapsedTime`, which reads 500 ms, so 29 Updates at this rate. The fade advances on each of them, so a frame 4 steps late draws 255, 250, then 225. Only the first two frames of a world are protected, by `LoadTimeDiscard` (ADR-0082).

---

## 6. Limites connues (V1)

- **No dedicated editor panel for the service itself**: the editor reaches it through the cutscene action `FadeScreen` (`CutsceneActionCatalog`), and edits an existing `FadeScreenFrames`, which its add menu no longer offers (ADR-0341). The UI action `fade_screen` is written by hand in the JSON: the editor has no panel for UI screen actions (ADR-0078).

  > **Unverified:** "no panel for UI screen actions" rests on ADR-0078; the only editor-side `fade_screen` code found is the asset serializer `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`.
- **Camera that is not 2d.** Fixed by ADR-0391: below or above the UI, the veil of a view without a `Camera2dComponent` covers the rectangle of the view in screen space (§3.1).
- **Equal orders.** Two screen-space layers of the same order draw in an order that is not guaranteed; the engine writes one warning per view and order. Use distinct orders.
- **The 2D layer's order is read when the view is drawn.** The veil chooses its path in `Update`, before the views are drawn, and keeps it for the frame: under a 2D camera, a change of `Renderer2DComponent.ScreenLayerOrder` across 100, in either direction, takes effect on the veil one frame later. The frame in between keeps the look of the previous order; it never loses the veil.
- **Composition service provided by the host.** An `IUICompositionService` passed to `EngineRuntimeContext`, or a view pipeline of the host, draws the screen-space layers only if it calls `DefaultUICompositionService.ComposeScreen`; otherwise the veil as a screen-space layer is not drawn and the 2D layer is drawn after the render pipeline. Each case writes one warning (`[ScreenEffect]`, `[Renderer2D]`).
- **`Renderer2DComponent` is no longer a renderer of the view** (breaking, ADR-0391). It implements neither `IViewFlushableRenderer` nor `IPostTonemapRenderer`, and `FlushPostTonemap` is removed. A host with its own `RenderPipeline` leaves it out of the renderer list, calls `Renderer2DComponent.RegisterOn(view)` for each view from `BeforeViewRender`, and lets `DefaultUICompositionService.ComposeScreen` draw it; `Flush` still draws the queue at once.
- **Editor views.** `OverlayViewPipeline` composes after the world grid and the gizmos: the 2D layer and the screen-space veil pass above them, and in the linear HDR pipeline they are tonemapped with the scene.
- **Une seule couche** : le service ne gère qu'un overlay, plein écran ou en bande ancrée à un bord (volet, §2.0), pas une pile d'effets.
- **No picture in data.** A picture (§2.0.1) is set only by code: no cutscene or UI action sets one, and the editor's cutscene preview draws the plain colour.
- **Mask stretched over the view.** A transition through a mask (§2.0.2) stretches its texture over the whole view; no crop keeps its aspect ratio. Gradients generated without a texture, and a mask in the UI action `fade_screen`, are not provided (ADR-0343, "Out of this record").
- **Active view only.** Only `ViewManager.ActiveView` receives the veil: in a split screen the other views are not veiled, and the veil does not spill over them.
- Toute la fidélité PSX (16.16, échange de canaux, division tronquante, verrous de persistance,
  cadence par tick) est un problème de la DLL consommatrice, pas de ce mécanisme moteur — câblée
  côté jeu (hors de ce dépôt moteur).
- **L'image figée** (garder la dernière image du jeu et la montrer sous le voile) est un autre mécanisme moteur,
  décrit dans [frozen-frame.md](frozen-frame.md) (ADR-0086) ; elle se dessine sous ce voile (ordre -100 contre 0).
