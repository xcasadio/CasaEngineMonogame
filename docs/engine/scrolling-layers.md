# Couches défilantes CasaEngine (mécanisme)

> **Status:** Implemented
> **Verified against:** `bf5aa3c2`
> **Summary:** `ScrollingLayerService` and `ScrollingLayerComponent` implement scrolling background layers (camera parallax, auto-scroll, frame animation per integer logic tick, optional full-screen tint); the document covers the push contract, placement, depth, blending and limits.
> **Code:** `CasaEngine/Framework/Rendering/ScrollingLayers/ScrollingLayerService.cs`, `CasaEngine/Framework/Application/Components/ScrollingLayerComponent.cs`

Le mécanisme moteur derrière les fonds défilants d'Alundra :
parallaxe caméra, auto-défilement et cadence de V-animation, par tick logique entier, pour un jeu de
couches et une teinte plein écran optionnelle. Patron d'architecture identique aux effets d'écran
([screen-effects.md](screen-effects.md)) et à l'audio : service sans type GPU + composant mince.

**Moteur = mécanisme, DLL = politique** : ce service ne sait pas ce qu'est un compagnon `.backdrop.json`,
un mode `Tiles`/`Cellular`, ni comment traduire `Ground`/`BlendMode` en passe/fusion/teinte — cette
traduction reste dans la DLL consommatrice (`AlundraBackdropStage.BuildDefinitions`), exactement comme
le fondu E10 sépare le mécanisme moteur de la fidélité PSX.

---

## 1. Vue d'ensemble

```text
ScrollingLayerService          définitions de couches/teinte, état par tick, contrat de poussée
        ↑
ScrollingLayerComponent        GameComponent : résout les textures, avance, soumet les quads
```

Point d'entrée depuis le jeu : `game.ScrollingLayerComponent.Service`.

## 2. Le contrat de poussée et la consommation des ticks

Chaque frame, l'appelant (la DLL) pousse l'état de défilement de la frame :

```csharp
service.SetFrame(scrollX, scrollY, ticks, cameraTarget);
```

`SetFrame` **arme** une frame en attente (`HasPendingFrame`, `PendingTicks`) sans rien avancer ; une
seconde poussée avant l'`Advance()` suivant **écrase** la précédente (jamais de cumul — la dernière
poussée fait foi). `Advance()` **consomme** la frame en attente : pour chacun des `PendingTicks`
ticks, pour chaque couche, dans l'ordre de l'original — cadence V (`++AnimFrameTimer > AnimTimer` puis
`++AnimFrameCounter`) puis auto-défilement accumulé (`OffsetX += Speed`, `+= Dir` tous les `|Period|`
ticks) — puis remet `PendingTicks` à 0. Le décalage final par couche (`LayerOffsetX/Y`, lu par
`TryGetLayerState`) est recalculé après chaque `Advance()`, **même à zéro tick** : une nouvelle
poussée doit se refléter immédiatement, exactement comme l'original recalcule à chaque frame quel que
soit le nombre de ticks.

Une seule horloge, entière, aucune forme close : `ticks = 0` n'avance rien, `ticks = 4` avance quatre
fois — fidèle à l'original sur une frame de rattrapage, identique bit à bit à une frame nominale.

## 3. Formule de placement et origines couvrantes

Vue et toile poussées en configuration (Alundra : toile 640×480, vue 320×240 — la taille du
framebuffer original, pas celle de la fenêtre). Coin haut-gauche de la vue en espace monde :
`cameraTarget + (−vue.Largeur/2, +vue.Hauteur/2)`. Les origines couvrantes sont calculées sans
allocation par la paire `CoveringOriginStart`/`CoveringOriginCount` (bornes entières, boucle sur
entiers, au plus 2×2 quads par couche pour une toile 640×480 contre une vue 320×240) ; aucune liste n'est allouée.

## 4. Politique de Z

Une couche de passe `RenderPass2D.Background` est soumise à `cameraTarget.Z - configuration.BackgroundDepth`
(`ScrollingLayerConfiguration.BackgroundDepth`, défaut 1 : avec une cible caméra à Z = 0, un fond est à z = -1). Toute
autre passe, et le quad de teinte, restent à `cameraTarget.Z`, tout comme le fondu plein écran
(`ScreenEffectComponent.SubmitOverlay`, `cameraPosition.Z`).

Dans ce moteur un Z monde plus petit est plus loin de la caméra : reculer le fond fait perdre son écriture de profondeur contre le
lot statique de tuiles (Z monde 0, dessiné en premier par `SpriteRendererComponent.DrawStaticBatch`) et contre les sprites triés
(Z monde 0, dessinés après dans le même flush), au lieu de les recouvrir à profondeur égale.

## 5. Ciseaux

`Submit` ne lit jamais le `GraphicsDevice` : le rectangle de ciseaux est un **paramètre**, résolu une
fois par frame par `ScrollingLayerComponent.Update` (`GraphicsDevice.ScissorRectangle` sous garde,
repli `(0, 0, ScreenSizeWidth, ScreenSizeHeight)` en pixels si aucun périphérique) puis passé à la
surcharge `DrawSprite` à ciseaux explicite. Ce qui rend `Submit` exerçable headless en passant un
rectangle de test.

## 6. Fusion et résolution des textures

Chaque couche porte son propre `SpriteBlendMode`/teinte (politique DLL) ; la teinte plein écran est
soumise en `SpriteBlendMode.AlphaBlend` sauf si elle porte un `PsxSemiTransparency` (ADR-0066) : une seule entrée,
fenêtre neutre, à l'état du mode (`Mode0` `AlphaBlend` en (R, G, B, 128), `Mode1` additif et `Mode2` soustractif en (R, G, B, 255),
`Mode3` additif de chaque canal × 64/255) ; sans mode, la couleur telle quelle. Une couche qui porte un `PsxSemiTransparency` autre que
`None` (ADR-0053, qui étend ADR-0051 aux couches de fond) ignore son `Blend` : chaque quad couvrant est
soumis en deux entrées de même clé sur deux fenêtres d'alpha brut disjointes, les texels opaques (alpha
255) à l'état opaque puis les texels STP (alpha 128) à l'état du mode (`Mode0` moyenne, `Mode1` additif,
`Mode2` soustractif, `Mode3` additif de couleur (64, 64, 64)) ; voir `sprite-psx-semi-transparency.md`.
Un mode `None` (défaut) garde une entrée au `Blend` de la couche. Les textures sont résolues par
`ScrollingLayerComponent.ResolveTextures(loader)`, appelé par `Update` seulement quand
`Service.LayersVersion` change (jamais par frame) — un id nul (`Guid.Empty`) donne une trame nulle
sans appeler le délégué ; trame 0 nulle → couche ignorée ; trame `f ≥ 1` nulle → repli sur `[frame0]`
seule, jamais un tableau partiel ; un avertissement est journalisé dans les deux cas d'échec (`ResolveLayerFrames`). Les handles de
texture sont acquis par `AssetContentManager.Acquire` et libérés à chaque nouvelle résolution et au `Dispose`.
`ResolveTextures` remet aussi à zéro l'état par tick de chaque couche (`ResetLayerRuntimeState`) : un simple `SetTint`, qui
incrémente `LayersVersion` sans reconstruire les couches, relance donc les compteurs.

## 7. Note — cadence RAW

`ScrollingLayerService.AdvanceLayerOneTick` fait boucler `AnimFrameCounter` modulo la longueur **RAW**
de `ScrollingLayerDefinition.FrameTextureAssetIds` (le tableau d'ids poussé par la DLL, avant tout
repli de chargement), pas modulo la longueur résolue des textures. Le rendu est le même dans les trois cas : la longueur
résolue vaut 0 (couche ignorée), 1 (repli : `ScrollingLayerComponent.Submit` clampe l'index
de trame à `frames.Length - 1`, donc la trame 0 est toujours dessinée quel que soit le compteur) ou N (pas de repli).

**Le compteur brut diffère de la trame dessinée en cas de repli** : avec 4 ids et un repli en trame 1, le service
compte 0,1,2,3,0,... (modulo 4) alors que la trame dessinée reste la trame 0. Un test qui compare la **valeur** de `AnimFrameCounter` à un
compteur modulo la longueur résolue verrait une divergence sur une couche dégradée ; il doit comparer la **texture soumise** (ou l'index de
trame après clamp).

## 8. Limites connues

- **Pas d'éditeur, pas de sérialisation** : le format `.backdrop.json` reste lu par la DLL: zéro
  changement convertisseur.
- **Aucune vue autre que celle qui pousse `SetFrame`** : une seule caméra active à la fois.
- **`Submit` ne soumet rien sans poussée reçue** (`FramesPushed == 0`) : l'aperçu éditeur, qui ne fait
  jamais tourner la DLL (`UpdateGameplayScripts = false`), ne dessine donc aucun fond — même limite que [screen-effects.md](screen-effects.md).
- Les comportements jamais portés par la DLL (décalage scripté, marcheur de teinte, mode cellulaire) restent
  hors de ce mécanisme.

## 9. Masque d'une couche (ADR-0049)

`SetLayerActive(stableId, active)` éteint ou rallume toute couche dont `StableId` vaut `stableId` (l'identifiant
donné par le jeu, pas la position dans le tableau ; un identifiant absent est sans effet). Une couche éteinte est
**figée** : `Advance` ne touche ni sa cadence d'animation, ni ses accumulateurs de défilement, ni ses décalages
enroulés ; `ScrollingLayerComponent.Submit` n'en soumet aucun quad. `SetLayers` et `Clear` remettent toutes les
couches actives. `IsLayerActive(index)` lit l'état d'une couche par sa position.
