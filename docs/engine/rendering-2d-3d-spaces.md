# Espaces de rendu 2D / 3D

> **Status:** Implemented
> **Verified against:** `cdb36a13e`
> **Summary:** How 2D data (tilemaps, sprites) reaches the screen: screen-space UI, orthographic `Camera2dComponent`, rotated 3D tilemaps, render-to-texture surfaces, pixel-perfect checks and virtual resolutions.
> **Code:** `Camera2dComponent`, `TileMapComponent`, `TileMapSurfaceComponent`, `PixelPerfectDiagnostics`, `VirtualResolutionLayout`, `VirtualResolutionPresenter`, `LayeredViewPipeline`, `LayeredViewTargets`

Ce document décrit comment une donnée 2D (tilemap, sprite) arrive à l'écran dans CasaEngine, et
quel mode choisir selon le rendu voulu.

Decisions: see [ADR-0011](../decisions/0011-tilemap-render-spaces.md).

## Règle de projection

> Une tilemap est un objet world-space. Son espace d'affichage est décidé exclusivement par la
> caméra de la vue (ortho = 2D pixel-perfect, perspective = objet 3D) ou par un render target
> intermédiaire. Aucune logique d'espace ou de projection ne doit entrer dans `TileMapComponent`
> ni dans les assets TileMap.

Conséquence pratique : on ne « met pas une tilemap en 2D », on assigne une caméra orthographique à
la `RenderView`. Le même asset, le même composant et le même renderer servent les quatre modes
ci-dessous.

```text
TileMapData / TileSetData / TileMapComponent   données         (indépendantes de l'espace)
CameraComponent                                projection      (décide l'espace d'affichage)
SpriteRendererComponent                        interprétation  (consomme RenderFrame)
RenderPipeline / RenderView                    ordre des passes
```

---

## Mode 1 — Screen-space 2D (UI / HUD)

`Renderer2DComponent` et MGUI dessinent en coordonnées écran (pixels, `ZOrder` de 0 à 1), sans
matrice vue/projection de scène.

The queue of `Renderer2DComponent` is a screen-space layer of each view (ADR-0391): the composition of the view draws it at `Renderer2DComponent.ScreenLayerOrder`, 200 by default, above the screen effect veil (100) and under the interface (`RenderView.InterfaceOrder`, 1000). See [screen-effects.md](screen-effects.md) §3.1.

Réservé à l'UI et au HUD. **Ne pas y router une tilemap** : la map perdrait le culling, les chunks
statiques, la profondeur par layer et la cohabitation avec les entities du monde.

---

## Mode 2 — World-space 2D pixel-perfect

Mode nominal d'un jeu 2D. La vue utilise `Camera2dComponent`
([Camera2dComponent.cs](../../CasaEngine/Framework/Scene/Entities/Components/Camera2dComponent.cs)) :
les unités monde sont des pixels, +Y vers le haut, la caméra regarde le long de −Z.

La caméra est posée par la transformation de son composant (ADR-0150) : sa vue est l'inverse de
`WorldMatrixNoScale`, parents compris. Un composant créé par code part à `LocalPosition = (0, 0, DefaultDistance)`
(`DefaultDistance` = 500) ; `CentreOn(point)` écrit la position locale `(point.X, point.Y, point.Z + 500)` (c'est une
position monde seulement sans parent) et ne change pas l'orientation. Une rotation fait tourner l'image.

Propriétés :

- `Zoom` — facteur de grossissement, clampé à `MinimumZoom` (`0.0001`). Le volume orthographique
  vaut `viewport / Zoom` ;
- `PixelSnap` — arrondit X et Y de la caméra sur la grille texel (pas `1 / Zoom`) **au calcul de la view
  matrix uniquement**. La transformation du composant n'est jamais modifiée.

Projection : `Matrix.CreateOrthographic(viewport.Width / Zoom, viewport.Height / Zoom,
viewport.MinDepth, viewport.MaxDepth)`, recalculée au resize. Avec les valeurs par défaut de
`CameraComponent.InitializeWithWorld` (near `1`, far `1000`) et une caméra posée par `CentreOn` (500 devant le point),
la fenêtre de profondeur utile est **`[Z du point − 500, Z du point + 499]`**. Les `zOffset` de
layers d'une map en pixels y tiennent largement ; du contenu hors de cette plage est clippé.

À `Zoom = 1`, un point du plan situé à `DefaultDistance` devant la caméra se projette au même pixel qu'avec une caméra
perspective (reculée à `z = (hauteur de vue / 2) / tan(FOV / 2)`) — mais **sans déformation
perspective** sur les layers placés à un autre Z, ce qui est l'intérêt décisif du mode.

```csharp
// CasaEngine.Demos/Demos/TileMapDemo.cs
var entity = new Entity();
var camera = new Camera2dComponent();
// Posed by its transform (ADR-0150): CentreOn places the camera 500 units in front of the point.
camera.CentreOn(new Vector3(game.Window.ClientBounds.Size.X / 2f,
                            game.Window.ClientBounds.Size.Y / 2f,
                            0.0f));
entity.AddComponent(camera);
entity.Initialize();
game.GameManager.CurrentWorld.AddEntity(entity);
```

---

## Mode 3 — World-space 3D (tilemap orientable)

Sous caméra perspective, la tilemap est un objet 3D de plein droit : elle peut être posée au sol,
dressée en mur, tournée librement. `TileMapComponent.Draw` choisit son chemin **une fois par draw**
selon `IsAxisAlignedWorldMatrix(WorldMatrixWithScale)` (6 comparaisons sur les termes hors-diagonale).

- **Fast path axis-aligned** — rotation identité : chemin historique inchangé (arithmétique
  position/échelle, culling par plage de tiles via `TryGetVisibleTileRange`). Aucun coût ajouté.
- **Chemin rotation** — la géométrie locale des chunks est transformée par la matrice monde
  complète ; le culling se fait chunk par chunk, `BoundingBox` monde contre un `BoundingFrustum`
  réutilisé (une seule instance, réaffectée par draw).

### Sémantique du `zOffset` de layer

Les deux chemins ne l'appliquent pas dans le même espace :

| Chemin | Application du Z de layer |
| --- | --- |
| axis-aligned | `worldZ = position.Z + layerZ` — **Z monde, non scalé** |
| rotation | `Matrix.CreateTranslation(0, 0, layerZ) * worldMatrix` — **espace local, donc scalé** |

`layerZ` vaut `zOffset`, auquel s'ajoute le décalage de la passe de rendu (`RenderPassDepthOffset.DeriveDepthOffset`) pour
un layer qui porte des métadonnées de profondeur, reste en chunks statiques et n'est pas trié dynamiquement
(`TileMapComponent.GetLayerRenderZOffset`).

Même asset, séparation de layers différente selon le chemin. À `LocalScale = 0.05` (cas de
`TileMap3dDemo`), un `zOffset` de 1 ne sépare plus les layers que de 0.05 unité monde : risque de
z-fighting. Contourner en augmentant les `zOffset` de l'asset ou l'échelle du composant.

### Tri des tiles dynamiques

`SpriteRendererComponent` trie les sprites dynamiques par clé de tri explicite quand ils en portent une, sinon par
`WorldMatrix.Translation.Z` monde (puis `DrawOrder`, ADR-0131), ce qui
n'est **pas corrélé à la profondeur caméra dès que la map est tournée** (une map au sol a tous ses
quads à Z monde quasi constant). Sans conséquence en opaque — le depth buffer tranche — mais des
artefacts d'ordre sont possibles sur des tiles réellement alpha-blended. Le chemin statique (batches
indexés) n'est pas concerné.

### Collisions

Les corps de collision suivent la transformation monde complète : le centre de la tuile, exprimé en
pixels locaux, est transformé par `WorldMatrixWithScale`, l'orientation venant de
`WorldMatrixNoScale`. Le debug physique coïncide donc avec le rendu, map tournée ou mise à l'échelle
comprise.

```csharp
// CasaEngine.Demos/Demos/TileMap3dDemo.cs — la même map posée au sol puis dressée en mur
var groundTileMap = new TileMapComponent();
groundEntity.RootComponent = groundTileMap;
groundTileMap.TileMapData = tileMapData;
groundTileMap.LocalScale = new Vector3(MapScale);
groundTileMap.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);

var wallTileMap = new TileMapComponent();
wallEntity.RootComponent = wallTileMap;
wallTileMap.TileMapData = tileMapData;
wallTileMap.LocalScale = new Vector3(MapScale);
// Les quads de tiles sont simple face (normale vers +Z local, CullCounterClockwise) :
// +90° autour de Y tourne cette normale vers +X monde, face à la caméra par défaut.
wallTileMap.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
```

---

## Mode 4 — Render-to-texture (`TileMapSurfaceComponent`)

Pour mixer une map 2D pixel-perfect avec une scène 3D (écran d'arcade, minimap, affichage
in-game), la map est peinte offscreen dans son espace ortho naturel, et c'est la *texture résultat*
qui vit en 3D.

`TileMapSurfaceComponent`
([TileMapSurfaceComponent.cs](../../CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs))
suit le modèle exact de `WorldUIComponent` : ce n'est **pas** un `SceneComponent`, il n'est ni
attaché à une entity ni sérialisé. C'est un objet `IDisposable` enregistré sur le monde via
`World.RegisterTileMapSurface` / `UnregisterTileMapSurface` ; sa passe est déclenchée par
`World.DrawTileMapSurfacesToTextures()`, appelée dans `RenderPipeline.Render` juste à côté de
`DrawWorldUIToTextures()`, donc avant la passe monde. `World.Clear()` dispose les surfaces.

Déroulé de la passe : `GraphicsStateGuard` → `Surface.Apply` → clear → installation d'une
`RenderFrame` ortho cadrant la map (`World.SetCurrentRenderFrame`, restaurée en `finally`) →
`TileMapComponent.DrawTileMap()` → `SpriteRendererComponent.Flush(in frame)` (le flush vide aussi
les files pour ne pas empoisonner la passe monde).

Taille du render target : taille de la map en pixels × `Zoom` (entier, ≥ 1), réduite uniformément
au-delà de `MaximumSurfaceSize` (4096).

### Opt-in et compteurs

`TileMapComponent.SkipMainPassDraw` (bool runtime, non sérialisé, recopié par le constructeur de
copie) fait sortir `Draw` immédiatement : la map n'est plus dessinée dans la passe monde. La surface
appelle `DrawTileMap()`, qui ignore le flag.

Attention aux compteurs : quand `SkipMainPassDraw` est actif, `Draw` sort **avant** la remise à zéro
des compteurs, donc `LastVisitedTileCount`, `LastDrawnTileCount` et `LastStaticBatch*` décrivent la
dernière passe offscreen, pas la passe monde (valeurs figées sur une map statique).

### Invalidation

La surface ne repeint que si nécessaire. Prédicat `ShouldRedraw` : jamais rendue, `Invalidate()`
explicite, tiles animées présentes, autotiles sales, ou `TileMapComponent.TileRevision` différente
de la dernière rendue. Une map statique déjà rendue coûte **une comparaison d'entiers par frame et
zéro travail GPU**.

`TileRevision` n'est incrémentée que par les mutations passant par le composant (`SetTileReference`
et compagnie, refresh d'autotiles dans `Update`, `InitializeWithWorld`).

> **Limitation** — une écriture directe sur l'asset (`TileMapData.SetTile*`) contourne le composant :
> les chunks ne sont pas invalidés et la surface reste sur son dernier rendu. Appeler
> `TileMapSurfaceComponent.Invalidate()` explicitement dans ce cas.

> **Limitation** — la frame ortho est construite à partir de la position et de l'échelle de la map
> uniquement : la map routée vers une surface doit être **axis-aligned** (rotation identité). Pour un
> affichage orienté, tourner le quad qui consomme la texture, pas la map.

Le consommateur doit poser `SamplerState.PointClamp` sur son matériau : la surface n'expose que la
texture, la politique d'échantillonnage appartient au matériau.

```csharp
// CasaEngine.Demos/Demos/TileMapSurfaceScreenDemo.cs
var tileMapComponent = new TileMapComponent
{
    TileMapData = tileMapData,
    SkipMainPassDraw = true,
};

var screenMaterial = new UnlitTextureMaterial
{
    Tint = Color.White,
    Alpha = 1.0f,
    SamplerState = SamplerState.PointClamp,
};

_tileMapSurface = new TileMapSurfaceComponent(game.GraphicsDevice, tileMapComponent)
{
    ClearColor = Color.Black,
};
_tileMapSurface.BindToMaterial(screenMaterial);
world.RegisterTileMapSurface(_tileMapSurface);
```

`Clean()` doit désenregistrer puis disposer la surface.

---

## Checklist pixel-perfect

Pour qu'un texel de tileset couvre exactement un pixel écran :

1. `Camera2dComponent` sur la vue (jamais une caméra perspective) ;
2. `PixelSnap = true` ;
3. `Zoom` entier (×1, ×2, ×3…) — avec une résolution virtuelle, le moteur le pose (voir ci-dessous) ;
4. `RenderView.ResolutionScale = 1` ;
5. `SamplerState.PointClamp` sur les matériaux affichant des textures de tiles.

### Diagnostic

`PixelPerfectDiagnostics`
([PixelPerfectDiagnostics.cs](../../CasaEngine/Framework/Rendering/PixelPerfectDiagnostics.cs))
évalue le contrat et renvoie un `PixelPerfectDegradation` (`ResolutionScale`, `NonIntegerZoom`).

- `RenderPipeline` appelle `WarnOnce(view)` : un avertissement est loggé **une seule fois par vue**
  (flag `RenderView.PixelPerfectWarningLogged`), jamais par frame.
- `DebugOverlay` ajoute une ligne `PixelPerfect: OK` / `PixelPerfect: degraded (raison)` quand la
  caméra de la vue est une `Camera2dComponent`. Les chaînes de cette ligne sont des constantes précomposées (`PixelPerfectDiagnostics.DescribeOverlayLine`).

> Note : le diagnostic ne s'applique qu'aux caméras avec `PixelSnap` actif. Une `Camera2dComponent`
> avec `PixelSnap = false` affiche donc `PixelPerfect: OK` dans l'overlay — la ligne signale « le
> contrat n'est pas rompu », pas « l'image est snappée ».

---

## Résolution virtuelle à facteur entier

Un jeu 2D à image logique fixe (par exemple 320 × 240) la déclare dans le fichier de projet :

```json
"VirtualResolution": { "Width": 320, "Height": 240, "Mode": "IntegerFit" }
```

(`ProjectSettings.VirtualResolution`, `VirtualResolutionSettings`). Réglage absent : la vue unique couvre toute la fenêtre,
comme avant. L'éditeur (gestion externe des vues) n'applique jamais ce réglage.

Avec le réglage, hors éditeur, le moteur calcule `VirtualResolutionLayout.Compute(fenêtre, résolution)` :

- `k = max(1, floor(min(L / largeur, H / hauteur)))` ;
- l'image fait `largeur·k × hauteur·k`, centrée avec des décalages arrondis par défaut, puis rognée par la fenêtre (une
  fenêtre plus petite que l'image montre son centre à l'échelle 1) ;
- 1280 × 960 → ×4 sans bande ; 1920 × 1080 → ×4, image (320, 60, 1280, 960) ; 1280 × 944 → ×3, image (160, 112, 960, 720).

Ce qu'il en fait (`DefaultRuntimeViewBootstrapper.CreateDefaultView`, `CasaEngineGame.OnScreenResized`) :

- `ViewportRect` de la vue unique = le rectangle de l'image ;
- sa `Camera2dComponent` reçoit `Zoom = k` **et un viewport de la taille du rectangle rogné**, posé après
  `World.OnScreenResized` (qui a mis toutes les caméras à la taille de la fenêtre) : sans cela la projection
  `viewport / Zoom` serait calculée sur la fenêtre entière et l'image serait écrasée. La caméra cadre exactement
  `largeur × hauteur` unités du monde ;
- le moteur s'abonne à `Window.ClientSizeChanged` : un redimensionnement de l'utilisateur ne fait que changer le
  back-buffer (il ne réinitialise pas le périphérique), donc la mise en page est refaite à chaque changement. Une fenêtre
  réduite à rien garde la dernière mise en page ;
- quand l'image ne couvre pas la fenêtre, tout le back-buffer est effacé en noir avant les vues, à chaque image ;
- le jeu ne pose plus le zoom de la caméra : le moteur le possède.

Le contenu en unités du monde (fonds, couches cellulaires, fondus) est dimensionné par la vue de la caméra et ne change
pas. L'interface MGUI est locale à la vue, découpes comprises : `CasaDrawTransaction` décale chaque rectangle de découpe par l'origine de la
vue quand il l'écrit dans le ciseau du périphérique (en pixels absolus du tampon) et le ramène à la relecture, et le ciseau du
périphérique est remis au tampon entier à chaque `ClientSizeChanged` (ADR-0054) ; un écran XAML qui place sa fenêtre d'après les bornes de son bureau les
recalcule dans `XamlUIScreenBase.OnScreenBoundsChanged(Rectangle)`, appelé par `UIRoot.Update` (via
`ScreenStack.NotifyScreenBounds`, écrans gelés sous un modal compris) quand ces bornes changent.

Limites : `IntegerFit` dessine droit dans le viewport du back-buffer (pas de cible de rendu) ; les modes qui passent par une
cible sont décrits plus bas ; l'abonnement à `ClientSizeChanged` et l'effacement des bandes demandent un
périphérique graphique et se vérifient dans un jeu qui tourne. Decisions: see ADR-0048, ADR-0054.

## Résolution par monde et rendu dans un buffer (ADR-0087)

Un monde peut déclarer sa propre résolution virtuelle dans son `.world`. Sans ce bloc, celle du projet s'applique :

```json
"virtual_resolution": { "width": 200, "height": 150, "mode": "BufferedFit" }
```

`mode` est facultatif (`IntegerFit` par défaut). Le `Mode` du projet accepte les mêmes valeurs. Le `ScaleUI` d'un monde qui
a un bloc vient du projet, faux si le projet n'a pas de `VirtualResolution`. La résolution est fixée au chargement du monde,
quand ses vues sont reconstruites (`WorldVirtualResolutionState`) ; la fenêtre ne change jamais de taille.

| Mode | Rendu | Présentation |
|---|---|---|
| `IntegerFit` | Droit dans la fenêtre, caméra au zoom `k` (section précédente) | Facteur entier, bandes noires |
| `BufferedIntegerFit` | Dans une cible de la taille virtuelle, caméra au zoom 1 | Facteur entier `k`, échantillonnage au plus proche, bandes noires |
| `BufferedFit` | Dans une cible de la taille virtuelle, caméra au zoom 1 | Facteur `min(L / largeur, H / hauteur)`, taille arrondie par défaut, échantillonnage linéaire, bandes noires |
| `NativeFit` | Dans une cible de la taille de l'image présentée, en pixels de la fenêtre, qui suit la fenêtre ; caméra à cette taille | Image de `BufferedFit`, copiée 1:1 (au plus proche), bandes noires (ADR-0300) |
| `LayeredIntegerFit` | Couches 2D dans une cible de la taille virtuelle, passes 3D dans une cible de la taille de l'image présentée qui suit la fenêtre ; caméra perspective à cette taille | Image de `BufferedIntegerFit`, copiée 1:1, bandes noires (ADR-0333, section suivante) ; `.world` seulement |

Un monde peut aussi écarter la résolution du projet : `"virtual_resolution": { "mode": "Window" }`, sans taille. Il n'a
alors aucune résolution active, sa vue prend toute la fenêtre et suit ses redimensionnements (ADR-0300).

Pour les modes buffer (`DefaultRuntimeViewBootstrapper.CreateDefaultView`, `VirtualResolutionPresenter`) :

- la vue rend dans une `RenderTargetSurface` de la taille virtuelle (de l'image présentée en `NativeFit`, redimensionnée avec
  la fenêtre), sans `Host` ; ses écrans MGUI et le fondu d'écran s'y dessinent, et lier la cible met le ciseau du
  périphérique à ses bornes. Leurs bornes sont celles de la cible : à l'échelle 1 en `BufferedIntegerFit` et `BufferedFit` ;
  en `NativeFit`, un écran piloté par données d'un projet `ScaleUI` prend le facteur entier de la cible pour sa résolution
  de conception, placé depuis le coin haut gauche (`DataDrivenScreen.ApplyDesignScale` : 4 pour 320 x 240 dans une cible
  de 1440 x 1080, soit 1280 x 960), et sans `ScaleUI` il est dessiné 1:1 en pixels de la cible ;
- `VirtualResolutionPresenter` efface tout le back-buffer en noir, puis y dessine la cible dans `PresentedRect`
  (`VirtualResolutionLayout.ComputePresentation`, non rogné par la fenêtre). Il n'alloue rien par image et remet les états
  qu'il change ;
- à chaque redimensionnement, après `World.OnScreenResized`, la caméra revient au viewport de la cible au zoom 1 ; seul le
  rectangle présenté change, et la cible avec lui en `NativeFit` ;
- `PresentedRect` est la seule source du pointeur : `ViewManager.ScreenToView`, `InputRouter` et `ViewRenderHost` trouvent la
  vue dans toute l'image et donnent des positions en pixels de la cible (`WindowToVirtual`) ; un point dans une bande n'a pas
  de vue ;
- la vue par défaut possède sa cible : elle est libérée quand la vue est retirée, par exemple au changement de monde.

Exemple : `Projects/BufferedResolutionSample`. `BufferedIntegerFit` à `k` donne les mêmes pixels que `IntegerFit` à `k` pour
un contenu sur des pixels virtuels entiers (`BufferedPresentationGpuTests`).

Limites : `BufferedFit` est lissé, donc pas exact au pixel ; les composants dessinés après le pipeline (`Line3d`,
`PhysicsDebug`, `Axis`) restent en coordonnées de fenêtre, par-dessus l'image présentée ; l'éditeur ignore le bloc du monde
comme le réglage du projet, et ne l'affiche pas encore dans l'inspecteur ; l'effet des ombres sur une vue buffer n'est pas
vérifié ; modes Fill et Stretch et couleur des bandes toujours reportés. Decision: see ADR-0087, ADR-0300.

---

## Migration d'un monde portant `Camera3dIn2dAxisComponent`

`Camera3dIn2dAxisComponent` n'existe plus dans le moteur ; `Camera2dComponent` la remplace (ADR-0011). Un monde
sérialisé qui porte encore `"type": "Camera3dIn2dAxisComponent"` échoue au chargement : `ElementFactory` résout les
composants par nom de type et lève `Unknown type`. Il faut le migrer à la main : remplacer le `type` et le `name` par
`Camera2dComponent`, retirer `fieldOfView`, ajouter les clés que lit `Camera2dComponent.Load`, et écrire la position de la
caméra dans `coordinates` : le point à centrer, reculé de 500 en z (ADR-0150).

```json
"zoom": 1.0,
"pixel_snap": false
```

`Camera2dComponent.Load` ne lit plus de clé `target` (ADR-0150). Un monde qui la porte encore s'ouvre, la clé est signalée
au journal (`Logs.WriteError`), et la caméra prend sa transformation enregistrée. Pour le migrer : écrire
(cible.x, cible.y, cible.z + 500) dans `coordinates.position` de la caméra, puis retirer `target`.

Le cadrage X/Y est équivalent à `Zoom = 1` ; seule la fenêtre de profondeur change (voir mode 2).

---

## Caméra 3D sans plan lointain (éditeur)

Les caméras 3D de l'éditeur (caméra d'édition de la vue du monde, aperçus de modèle, matériau, sprite,
particules et clip d'animation) n'ont pas de plan lointain : `EditorCameraFactory` leur donne
`FarPlane = float.PositiveInfinity` (ADR-0121).

- **Projection** : `Matrix.CreatePerspectiveFieldOfView(…, near, +∞)` donne la perspective à lointain infini
  exacte (`M33 = M34 = -1`, `M43 = -near`). La précision de profondeur dépend du plan proche ; dans les 1 000
  premières unités, c'est celle d'un lointain de 1 000.
- **Ce qui lit la profondeur du viewport de la caméra** (`MinDepth`, `MaxDepth`, donc `NearPlane`, `FarPlane`,
  `ViewDistance`) : la projection et l'enregistrement. `ViewDistance` vaut `+∞`, et l'enregistrement d'une
  caméra de scène à lointain infini n'est pas pris en charge ; les caméras de l'éditeur ne sont jamais
  enregistrées.

  > **Unverified:** the sentence on camera registration (what "enregistrement" refers to) could not be matched to a code path; `CameraComponent.IsValidDepthRange` accepts an infinite far plane and `CameraComponent.Load` reads `viewport`, but no writer was found in the camera class.
- **Culling** : le frustum de `RenderFrame.ViewProjection` a un plan lointain indéfini (NaN), mais ses cinq autres
  plans cullent comme avant. Ses coins lointains ne sont pas finis : la plage de tuiles d'une tilemap alignée
  (`TileMapComponent.TryGetFrustumSlabBounds`) garde alors toute la plage.
- **Rayons de sélection** : `RayHelper.CalculateRayFromScreenCoordinate` (et `GizmoRay.FromScreen` pour le gizmo)
  déprojette les profondeurs de clip 0 et 0,5 en espace vue, puis passe l'origine et la direction en monde. Le
  rayon ne lit que la position et la taille du viewport, reste défini sans plan lointain, et garde sa précision
  quand la caméra est loin de l'origine, en perspective comme en orthographique.
- **Ciel par cubemap** : `SkyCubemap.fx` calcule `normalize(worldPosition.xyz - EyePosition * worldPosition.w)`,
  la même direction qu'avant pour une projection finie, et définie à l'infini.
- Les caméras du mode Play et du runtime gardent leur plan lointain.

## Couches 2D à la taille virtuelle, 3D à la taille native (ADR-0333)

Un monde dont le décor est fait de couches 2D basse résolution (sprites devant une caméra perspective) et dont les
personnages 3D doivent être nets déclare `"mode": "LayeredIntegerFit"` :

```json
"virtual_resolution": { "width": 320, "height": 224, "mode": "LayeredIntegerFit" }
```

Une seule vue, un seul `World.Draw`, deux résolutions (`LayeredViewPipeline`, branché par la vue par défaut) :

1. la cible couleur de la taille virtuelle (`LayeredViewTargets.Color`, `Depth24`) est liée et vidée ; le monde est dessiné
   avec un cadre sur le viewport virtuel (clés de tri 2D et dessins directs du monde en pixels virtuels) ; le fond de vue et
   les entrées de `SpriteRendererComponent` qui écrivent la profondeur y sont vidés ;
2. la cible `Single` de la taille virtuelle (`LayeredViewTargets.Depth`, vidée à 1) reçoit la profondeur de fenêtre de ces
   mêmes entrées, dessinées une seconde fois avec la technique `Depth` de leur effet (`SpriteBatch.fx`, `PsxQuad.fx`,
   `ScreenTexelSprite.fx` : mêmes texels gardés, même choix de texel) ;
3. un quad sur toute la cible native (`LayeredComposite.fx`, technique `ColourAndDepth`) copie la couleur et écrit la
   profondeur depuis le pixel shader (`DEPTH0`), toutes deux agrandies du facteur entier `k` au plus proche : les bords de
   profondeur sont ceux de la couleur, en pixels virtuels ;
4. les autres renderers sont vidés dans la cible native avec le cadre natif et la même projection (une projection
   perspective ne dépend que du rapport largeur/hauteur, que le facteur entier garde) : maillages et leur file
   transparente, puis, à la place des sprites, leurs entrées translucides (ADR-0170) et `IgnoresDepth` (ADR-0034), à la
   résolution native, puis particules, lignes 3D, halos et tout renderer ajouté par un projet ;
5. l'interface est composée dans la cible native, au-dessus de la 3D, avec les couches d'écran de la vue dans leur ordre, dont la couche 2D de `Renderer2DComponent` (ADR-0391) ; la passe plein écran (portées `View` et `Window`) et
   la présentation sont celles de `NativeFit`.

Un maillage derrière une couche 2D opaque est caché par elle, coupé sur ses pixels virtuels ; devant une couche de fond, il
la couvre avec ses bords natifs. `TargetWidth`, `TargetHeight`, la caméra et `WindowToVirtual` sont en pixels de la cible
native ; `VirtualResolutionPresenter.LayeredScale` donne `k`. Un écran `ScaleUI` dessiné à la taille virtuelle prend
exactement `k`.

Refus : le réglage du projet refuse le mode (il vaut dans un `.world` seulement) ; un monde de ce mode dont
`environment.color_pipeline` demande `LinearHdr`, la SSAO ou la FXAA échoue au chargement, en nommant le monde et la clé ;
une caméra qui n'est pas une `PerspectiveCameraComponent` échoue quand la vue la cadre. Une demande `LinearHdr` faite à
l'exécution (surcharge d'environnement de la vue) est ignorée, avec un avertissement par vue.

Coût par image : deux cibles de la taille virtuelle, un second dessin des entrées 2D qui écrivent la profondeur, un quad
plein à la taille native qui écrit la profondeur depuis le pixel shader ; la cible native est recréée à chaque
redimensionnement, comme en `NativeFit`.

Limites : facteur entier et caméra perspective seulement ; pas de pipeline de couleur HDR, de SSAO ni de FXAA ; les entrées
translucides et `IgnoresDepth` sont rastérisées à la résolution native et dessinées après toute la 3D, même une entrée
`IgnoresDepth` dont la clé de tri la placerait avant d'autres sprites ; les lots statiques des tilemaps
(`TileMapComponent`), dessinés pendant `World.Draw`, vont dans la couleur virtuelle mais pas dans la profondeur reportée,
donc ne cachent pas la 3D ; un effet de sprite d'un projet sans technique `Depth` est signalé une fois et ses entrées ne
cachent pas la 3D ; l'écriture de la profondeur depuis le pixel shader est mesurée sur une seule carte
(`PixelDepthOutputGpuTests`), et `PerLayerResolutionGpuTests` la refait sur chaque machine de test. Exemple :
`Projects/BufferedResolutionSample`, monde `LayeredWorld`. Decision: see ADR-0333.

---

## Sprites calés sur la grille de l'écran (ADR-0301)

Un décor fait de couches de `StaticSpriteComponent` à des profondeurs différentes, chacune mise à l'échelle de sa profondeur pour couvrir le même rectangle de l'écran, montre des liserés d'un pixel à une échelle non entière : à un pixel dont le centre tombe sur un bord de texel, deux couches ne choisissent pas le même texel. `"screen_texel_snap": true` sur chaque couche fait choisir le texel par la position du pixel à l'écran, sur une grille commune (`ScreenTexelGrid`, effet `ScreenTexelSprite.fx`).

```json
{ "type": "StaticSpriteComponent", "spriteDataName": "backdrop-layer-1", "screen_texel_snap": true }
```

- La grille est recalculée à chaque image depuis la matrice monde de l'entrée, la vue, la projection et le viewport : elle suit la taille de la fenêtre. Pour un composant, la chaîne des matrices locales (quad, composant, parents, racine de l'entité parente) est multipliée en double précision, et la vue est refaite en double précision depuis la caméra de l'image (`RenderFrame.Camera`) : loin de l'origine du monde, la vue inversée en simple précision écartait d'un quart de pixel la grille d'une couche proche de la caméra.
- Origine arrondie au quart de pixel, taille du texel au 1/1024 : l'image peut bouger d'un huitième de pixel.
- Un sprite tourné autour de l'axe de vue, incliné ou derrière la caméra n'a pas de grille : il est dessiné sans le calage, avec un avertissement unique.

## Ce qu'il ne faut pas faire

```text
- Ne pas ajouter de logique d'espace ou de projection dans TileMapComponent ou les assets TileMap.
- Ne pas router une tilemap vers Renderer2DComponent / MGUI (screen-space).
- Ne pas router une tilemap tournée vers TileMapSurfaceComponent.
- Ne pas compter sur les compteurs de draw d'une map en SkipMainPassDraw pour mesurer la passe monde.
- Ne pas attendre un rendu pixel-perfect d'une caméra perspective.
```

## Voir aussi

- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) — modèle de profondeur 2D entre tilemap et entities.
- [../editor/editor-2d-viewport.md](../editor/editor-2d-viewport.md) — mode 2D du viewport de l'éditeur.
