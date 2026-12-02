# Gestion moderne de la profondeur des TileMaps

> **Status:** Partial
> **Verified against:** `2c6f8cae`
> **Summary:** How 2D depth is ordered between TileMap layers and entities: `RenderSortKey2D`, `RenderPass2D`, `DepthSortable2DComponent`, `depth.*` layer properties, dynamically sorted layers, the sorted tile overlay and the per-sprite blend mode. The object-layer-to-entity part and the 2D render queue are not built and live in the design notes.
> **Code:** `CasaEngine/Framework/Rendering/Depth/`, `CasaEngine/Framework/Assets/TileMap/TileMapDepthSettings.cs`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs`, `DepthSortable2DComponent`, `SpriteRendererComponent`

Les elements non construits (resolution d'elevation, objets sortables issus des object layers, `SortingGroup2D`, queue de rendu 2D par vue, cas pratiques cibles, etapes restantes) sont dans [tilemaps-gestion-profondeur-design-notes.md](tilemaps-gestion-profondeur-design-notes.md).

## Objectif

Ce document decrit comment CasaEngine gere la profondeur visuelle dans les mondes 2D, top-down, 2.5D ou isometriques, pour faire cohabiter :

- les layers de TileMap fixes ;
- les chunks statiques performants ;
- les personnages, PNJ et ennemis ;
- les props, objets interactifs et effets ;
- les foregrounds comme toits, feuillages, arches et plafonds.

La regle centrale est la suivante :

```text
La TileMap fournit le decor, les zones, les objets places et les contraintes.
Les entities restent des entities du monde.
Le rendu 2D fournit l'ordre visuel commun entre TileMap et entities.
```

Un personnage n'est pas "integre" dans `TileMapComponent` au sens ownership ou rendu special : il est rendu dans le meme espace visuel que la TileMap, avec les memes regles de profondeur (`RenderSortKey2D`).

---

## Rendu de la TileMap

`TileMapComponent.DrawTileMap` (chemin axis-aligned) parcourt les layers de `TileMapData.Layers` dans leur ordre ; `Layers` n'est jamais reordonne (l'index de layer reste une cle d'adressage stable). Un layer dont `Depth.ShouldRenderTiles` est faux (roles `CollisionOnly` et `ObjectSource`) ne dessine rien. Pour les autres :

- les tiles statiques sont regroupees en chunks, envoyes a `SpriteRendererComponent.DrawStaticBatch` ;
- les tiles non statiques d'un chunk repassent par `Tile.Draw`, donc par la file du chemin sprite, videe apres les lots statiques de la vue ;
- un layer en tri dynamique (voir plus bas) quitte les chunks et soumet chaque tile avec sa propre `RenderSortKey2D`.

Donnees disponibles : `TileMapData.CustomProperties`, `TileMapLayerData.CustomProperties`, `TileMapObjectLayerData.CustomProperties`, `TileMapObjectData.CustomProperties`, `TileData.CustomProperties`, `TileMapLayerData.zOffset` (cle JSON `z_offset`) et `TileMapObjectLayerData.zOffset`. Seules les cles `depth.*` des layers de tiles et des object layers sont interpretees (`TileMapDepthSettings`) ; celles d'un layer de tiles pilotent le rendu, celles d'un object layer sont parsees mais non consommees au rendu.

Le monde dessine avec un `RenderFrame` : pendant `World.Draw(in RenderFrame frame)` il expose `World.CurrentRenderFrame`. Les renderers implementent `IViewFlushableRenderer` (`Flush(in RenderFrame, RenderStats)`) et sont flushes par vue ; le tri de profondeur 2D s'integre a ce pipeline (le `SpriteRendererComponent` trie sa liste par `RenderSortKey2D`/Z au flush).

---

## Probleme resolu

Dans un RPG 2D ou 2.5D, une entity doit passer naturellement devant ou derriere des elements de decor (arbre, arche, coffre, pont, toit, canopee). Un simple `z_offset` par layer ne suffit pas pour ces cas ; trier chaque tile avec chaque entity serait trop couteux et rendrait les chunks statiques inutiles. Le moteur separe donc deux familles :

```text
Rendu fixe / chunkable
    sol, details plats, foregrounds massifs, grandes zones statiques

Rendu sortable
    personnages, PNJ, ennemis, props hauts, objets interactifs, effets lies aux entities
```

---

## Cle de tri 2D

Chaque element rendu sur le chemin trie porte une `RenderSortKey2D` (`CasaEngine/Framework/Rendering/Depth/RenderSortKey2D.cs`) : une `readonly struct` (`IComparable`, `IEquatable`, operateurs `==` et `!=`) de sept entiers, comparee dans l'ordre :

```text
RenderPass, SortingLayer, OrderInLayer, Elevation, SortCoordinate, LocalSortOffset, StableId
```

Aucun packing en `long` : la comparaison est lexicographique champ par champ. `RenderSortKey2D.Default` vaut `RenderPass = YSortedWorld` (300) et tous les autres champs a 0.

### RenderPass2D

`RenderPass2D` (`CasaEngine/Framework/Rendering/Depth/RenderPass2D.cs`) :

| Valeur | Entier |
|---|---|
| `Background` | 0 |
| `Ground` | 100 |
| `GroundDetails` | 200 |
| `YSortedWorld` | 300 |
| `Foreground` | 400 |
| `Effects` | 500 |
| `ScreenEffects` | 750 |
| `UI` | 1000 |

`ScreenEffects` est l'overlay plein ecran de fade/tint (`ScreenEffectComponent`), au-dessus de tout layer monde/effects et sous l'UI. Les passes fixes restent rapides et peuvent contenir des chunks ; `YSortedWorld` contient les entities et les props tries dynamiquement.

### SortingLayer et OrderInLayer

`SortingLayer` est un entier. Pour un layer de TileMap, `depth.sortingLayer` accepte un entier ou une chaine : une chaine est hachee par `TileMapDepthSettings.GetStableSortingLayerId` (FNV-1a insensible a la casse, resultat positif ; une chaine vide ou blanche donne 0). Le defaut est l'entier de la passe (`(int)RenderPass`). Le moteur ne definit pas de liste de noms de layers : ils sont choisis par le projet. `OrderInLayer` donne les ordres locaux stables.

### Elevation

`Elevation` est le niveau logique (ponts, plateformes), pas la position verticale a l'ecran. Le moteur la compare dans la cle ; il ne la deduit d'aucune zone de la map (la resolution est dans les notes de conception).

### SortCoordinate et SortAnchor

La coordonnee de tri n'est pas `Entity.Position.Y` : `DepthSortable2DComponent` la calcule a partir d'un `SortAnchorLocal` (decalage local en X/Y ajoute a la position monde) et de son `SortMode` (`DepthSortMode2D`), en `(int)MathF.Round(valeur * 100)` :

| `DepthSortMode2D` | Coordonnee |
|---|---|
| `None` | 0 |
| `TopDownYDown` | `Y` du point d'ancrage |
| `TopDownYUp` | `-Y` du point d'ancrage (defaut du composant) |
| `IsometricAxis` | `X - Y` |
| `ScreenProjected` | Y ecran du point d'ancrage projete par `RenderFrame.ViewProjection` ; sans frame, repli sur `-Y` |

Une valeur non reconnue retombe sur `-Y`.

### LocalSortOffset et StableId

`LocalSortOffset` regle un detail visuel sans changer la position logique. `StableId` departage deux items de meme cle : `DepthSortable2DComponent.StableId` s'il est different de 0, sinon un hash FNV-1a de l'`Id` de l'entity calcule a l'`Attach` ; pour une tile d'un layer trie, c'est l'index de la tile dans son layer.

---

## DepthSortable2DComponent

`DepthSortable2DComponent` (`[DisplayName("2D Depth Sortable")]`, `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs`) donne a une entity sa profondeur sans dependance a `TileMapComponent`. Proprietes et defauts :

| Propriete | Cle JSON | Defaut |
|---|---|---|
| `RenderPass` | `render_pass` | `YSortedWorld` |
| `SortingLayer` | `sorting_layer` | `(int)YSortedWorld` (300) |
| `OrderInLayer` | `order_in_layer` | 0 |
| `Elevation` | `elevation` | 0 |
| `SortAnchorLocal` | `sort_anchor` (`{x, y}`), `sort_anchor_x`, `sort_anchor_y` | `(0, 0)` |
| `LocalSortOffset` | `local_sort_offset` | 0 |
| `SortMode` | `sort_mode` | `TopDownYUp` |
| `StableId` | `stable_id` | 0 (hash de l'`Id` de l'entity) |

`BuildSortKey(Vector3 worldPosition[, RenderFrame? frame])` produit la `RenderSortKey2D`. `StaticSpriteComponent` et `AnimatedSpriteComponent` retrouvent ce composant sur leur entity (`GetComponent<DepthSortable2DComponent>()`) pour ordonner leurs sprites. `EditorEntityJsonSerializer.SaveDepthSortable2DComponent` ecrit les cles du composant. Une entity sans ce composant ou hors TileMap reste rendable.

---

## Roles de layer et proprietes `depth.*`

Un layer de tiles declare sa profondeur par les cles `depth.*` de ses `custom_properties`, lues par `TileMapDepthSettings.FromCustomProperties` (appelee par `TileMapLayerData.Load` avec le role par defaut `Ground`, et par `TileMapObjectLayerData` avec `ObjectSource`). `z_offset` reste lu.

`TileMapDepthRole` : `Background`, `Ground`, `GroundDetails`, `YSortedSource`, `Foreground`, `CollisionOnly`, `ObjectSource`, `Debug`. Passe par defaut selon le role : `Background` vers `Background`, `Ground` vers `Ground`, `GroundDetails` vers `GroundDetails`, `YSortedSource` et `ObjectSource` vers `YSortedWorld`, `Foreground` vers `Foreground`, `CollisionOnly` vers `Ground`, `Debug` vers `Effects`. Mode de tri par defaut : `TopDownYUp` pour `YSortedSource` et `ObjectSource`, `None` sinon ; `SpawnAsEntity` vaut vrai par defaut pour `ObjectSource`.

Les douze cles lues (`TileMapDepthSettings`) :

```text
depth.role              depth.renderPass         depth.sortingLayer     depth.orderInLayer
depth.elevation         depth.sortAnchor ("x,y") depth.sortAnchorX      depth.sortAnchorY
depth.localSortOffset   depth.sortMode           depth.ySort            depth.spawnAsEntity
```

`depth.sortAnchorX` et `depth.sortAnchorY` l'emportent sur `depth.sortAnchor` ; `depth.ySort = true` donne `TopDownYUp` si `depth.sortMode` n'est pas pose (ou vaut `None`). Les enumerations acceptent le nom (insensible a la casse) ou l'entier ; les booleens acceptent `true`/`false`/`1`/`0`.

Exemples :

```text
depth.role = Ground
depth.sortingLayer = Ground
depth.orderInLayer = 0
depth.elevation = 0

depth.role = Foreground
depth.sortingLayer = ForegroundCanopy
depth.orderInLayer = 10
```

`Projects/RPGDemo/Maps/map_1_1.tileMap` porte des `depth.role`, `depth.renderPass`, `depth.orderInLayer` et `depth.elevation` sur ses layers.

### Validation au chargement

`TileMapDepthSettings.FromCustomProperties` (surcharge prenant le nom de layer, appelee par `TileMapLayerData.Load`) emet un `Logs.WriteWarning` pour : une cle `depth.*` non reconnue ; une cle d'enumeration (`role`, `renderPass`, `sortMode`) avec une valeur hors enumeration ; une cle entiere (`orderInLayer`, `elevation`, `localSortOffset`) avec une valeur non entiere ; une cle booleenne (`ySort`, `spawnAsEntity`) avec une valeur non booleenne. Dans chaque cas le defaut s'applique, jamais d'echec de chargement. `depth.sortingLayer` est exempte (toute chaine est hachee). Les valeurs non numeriques de `depth.sortAnchor`, `depth.sortAnchorX` et `depth.sortAnchorY` sont ignorees sans avertissement. La surcharge sans nom de layer reste silencieuse (utilisee par `TileMapObjectLayerData`).

Il n'existe pas d'erreur d'import pour une valeur invalide : chaque lecteur retombe sur son defaut. Faire echouer un chemin de chargement partage par l'import editeur et les cartes existantes demanderait une decision de mecanisme qu'aucun chantier n'a prise.

---

## Layers chunkes et passe de rendu

Un layer **porte des metadonnees de profondeur** (`TileMapLayerData.HasDepthMetadata`) si au moins une cle de ses `CustomProperties` commence par `depth.`. Le test porte sur la cle brute, pas sur la valeur parsee (les reglages sont une structure sans indicateur de presence : `depth.role = Ground` explicite et absence de cle donneraient des reglages identiques). `HasDepthMetadata` est calcule au chargement et transporte par `CreateWorldWorkingCopy` ; c'est cette copie de travail que le composant dessine. Un layer sans aucune cle `depth.*` dessine a `worldZ = translation.Z + layer.zOffset`.

Pour un layer qui porte des metadonnees, dont le role garde le chunking (`KeepsStaticChunking` : `Background`, `Ground`, `GroundDetails`, `Foreground`, `Debug`) et qui n'est pas `UsesDynamicSort` (`GetLayerRenderZOffset`) :

```text
worldZ = translation.Z + DeriveDepthOffset(layer.Depth.RenderPass) + layer.zOffset
```

`RenderPassDepthOffset.DeriveDepthOffset` (`CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs`) est pure et monotone dans l'ordre de `RenderPass2D` : `Background` -3, `Ground` -2, `GroundDetails` -1, `YSortedWorld` 0 (le plan coplanaire des sprites Y-tries), `Foreground` 1, `Effects` 2, `ScreenEffects` 3, `UI` 4 ; toute autre valeur donne 0. Le pas de 1 domine tout `zOffset` de contenu existant (tous inferieurs a 1), qui garde son role de separateur fin entre layers d'une meme passe. Le meme calcul alimente la plage de Z du dessin et `GetBoundingBox` (index spatial du monde), pour ne jamais eliminer un layer que le dessin place ailleurs.

**`SortingLayer`, `OrderInLayer` et `Elevation` ne sont pas consommes pour un layer chunke** : seuls la passe (via `DeriveDepthOffset`) et `zOffset` l'ordonnent. Raison : les tiles non statiques d'un layer chunke sont mises en file et videes apres tous les lots statiques de la vue ; a Z egal elles gagneraient toujours contre un lot statique, et seul un Z distinct par layer ordonne correctement des lots dessines a des moments differents du flush.

Un layer dont le role ne garde pas le chunking (`YSortedSource`) sans tri dynamique dessine a `translation.Z + zOffset`.

---

## Layers en tri dynamique

`TileMapDepthSettings.UsesDynamicSort` (`SortMode != None`) est vrai quand `depth.sortMode` est pose, ou quand `depth.ySort = true`, quel que soit le role (`YSortedSource` et `ObjectSource` ont `TopDownYUp` par defaut). Un tel layer quitte le chemin chunke (`DrawDynamicSortedLayerTiles`) : chaque tile visible est soumise a `SpriteRendererComponent.DrawSprite(texture, ..., in RenderSortKey2D, SpriteEffects, Rectangle)` au Z coplanaire `translation.Z`, avec ses `TileCellFlags` reportes en `SpriteEffects` (meme mapping que `StaticTile`/`AnimatedTile`). La cle d'une tile est construite par `BuildDynamicSortedTileKey` : passe, `SortingLayer`, `OrderInLayer`, `Elevation` et `LocalSortOffset` du layer, `StableId` = index de la tile, `SortCoordinate` = `Y` monde de la tile arrondi a 1/100 (`TopDownYDown`) ou `-Y` pour tout autre mode (`IsometricAxis` et `ScreenProjected` ne sont pas distingues et retombent sur `-Y`). C'est le meme chemin trie que l'overlay runtime et les entities Y-triees.

Sur le chemin tourne `DrawWithWorldMatrix` (rotation appliquee), un tel layer dessine a plat par le chemin chunke, avec un avertissement unique par layer : la surcharge `DrawSprite` a cle sur `Texture2D` qu'utilise le composant n'accepte pas de transformee monde.

---

## Overlay runtime de tuiles triees

`TileMapComponent` expose un overlay additif, runtime seulement : `AddSortedOverlayTile(TileMapTileReference, gridX, gridY, in RenderSortKey2D)` et `ClearSortedOverlayTiles()` (`SortedOverlayTileCount` donne le nombre d'entrees). Il permet au gameplay (typiquement un world proxy, au chargement) de soumettre une tuile avec une `RenderSortKey2D` explicite, afin qu'elle se trie avec les entities Y-sorted au lieu de dessiner a plat avec le reste de la map. Le composant ne retire pas lui-meme la tuile du layer d'origine ; `RemoveTile(layer, x, y)` existe pour cela.

Points cles :

- **Runtime seulement** : jamais ecrit par `TileMapComponent.Load` ni par `EditorEntityJsonSerializer` ; vide a chaque `InitializeWithWorld`. `AddSortedOverlayTile` leve `ArgumentException` pour une reference de tuile vide.
- **Politique de Z** : chaque tuile est soumise au Z monde du composant (`translation.Z`), jamais au `zOffset` d'un layer. Tous les participants tries (overlay, layers en tri dynamique, sprites Y-tries) partagent ce Z coplanaire, de sorte que le test de profondeur `LessEqual` ne puisse jamais l'emporter sur l'ordre de la cle.
- **Chemin de rendu** : chaque tuile passe par `SpriteRendererComponent.DrawSprite(..., in RenderSortKey2D, ...)`, en reutilisant la resolution tileset/texture ; les tuiles animees sont mises en cache par reference.
- **Culling** : reutilise la plage de tuiles visibles du chemin axis-aligned. Le chemin avec rotation (`DrawWithWorldMatrix`) ne dessine pas l'overlay.

---

## Blend mode par sprite sur le chemin trie

`SpriteRendererComponent` accepte un `SpriteBlendMode` (`CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`) par sprite sur son chemin trie (celui de l'overlay, des layers en tri dynamique et des sprites Y-tries) :

```csharp
public enum SpriteBlendMode
{
    Opaque = 0,       // etat fixe du composant : ColorSourceBlend = One, ColorDestinationBlend = Zero
    AlphaBlend = 1,   // BlendState.NonPremultiplied (SourceAlpha / InverseSourceAlpha)
    Additive = 2,     // dst' = dst + src, sature par canal : Add, One/One, alpha Add Zero/One (alpha destination preserve)
    Subtractive = 3   // dst' = dst - src, sature a zero : ReverseSubtract (pas Subtract, qui calculerait src - dst), memes facteurs
}
```

`Additive` et `Subtractive` sont utilises par l'overlay de fade/tint (`ScreenEffectComponent`), par les layers de backdrop marques additifs (`ScrollingLayerComponent`) et par la semi-transparence PSX (`SpritePsxSemiTransparency` : `Mode0` donne `AlphaBlend`, `Mode2` `Subtractive`, les autres `Additive`).

Points cles :

- **Pourquoi `NonPremultiplied`** : le shader sprite calcule `texel * Color` sans premultiplier l'alpha. Avec un alpha de sommet de 0.5, `BlendState.NonPremultiplied` donne `0.5 * src + 0.5 * dest` (le mode "Average" du PSX) ; l'equivalent premultiplie (`Blend.One` / `Blend.InverseSourceAlpha`) donnerait `src + 0.5 * dest`, faux avec ce shader.
- **Ou le declarer** : les surcharges `DrawSprite` avec `SpriteBlendMode` (chemin `Texture2D` brut avec cle, chemin `Sprite` avec cle, chemin `Sprite` avec transformee monde). Toute surcharge sans blend route vers `Opaque`.
- **Commutation par RUN** : la liste triee (`_spriteDatas`) n'est jamais reordonnee pour le blend. La boucle de dessin n'applique le `BlendState` que lorsque le mode du sprite courant differe du precedent : au plus un changement d'etat par run contigu de sprites de meme mode. La correction de l'ordre de la cle prevaut sur la minimisation des changements d'etat.
- **Depth stencil** : `DepthStencilState` est fixe pour le chemin trie, avec une seule variante par sprite, le drapeau `IgnoresDepth` (overlay plein ecran, ADR-0034), applique par run comme le blend. L'ecriture de profondeur d'un sprite alpha ne clippe pas un dessin ulterieur car tous les participants tries partagent un Z coplanaire et dessinent en ordre peintre sous `LessEqual`.
- **Aucune allocation par frame** : `GetBlendState` renvoie une instance en cache (etat opaque du composant, `BlendState.NonPremultiplied` de MonoGame, ou les deux etats statiques `Additive` et `Subtractive`).
- `SpriteRendererComponent.Flush` sauvegarde et restaure `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` et `BlendState` du `GraphicsDevice`.

---

## Ce qu'il ne faut pas faire

```text
- Ne pas mettre les personnages dans TileMapComponent.
- Ne pas trier toute la TileMap tile par tile.
- Ne pas utiliser Entity.Position comme cle de tri universelle.
- Ne pas confondre z_offset, elevation logique et SortAnchor.
- Ne pas creer un renderer 2D parallele ignorant RenderFrame.
- Ne pas utiliser Action/closures par item de rendu dans Draw.
- Ne pas melanger collision et ordre visuel.
```

---

## Etat par rapport a la cible

| Element | Etat |
|---|---|
| Donnees `depth.*` (`TileMapDepthSettings`) et avertissements de chargement | Construit ; pas d'erreur d'import pour une valeur invalide |
| `RenderSortKey2D` | Construit |
| `DepthSortable2DComponent` | Construit |
| Tri des layers par passe (layers chunkes) et tri dynamique par tile | Construit, par les mecanismes ci-dessus et non par une queue 2D par vue |
| Overlay runtime de tuiles triees, blend mode par sprite | Construit |
| Object layers vers entities/props sortables, resolution d'elevation, `SortingGroup2D`, queue 2D par vue, scene d'exemple | Non construit, voir les notes de conception |

> **Unverified:** le document d'origine affirmait que les 483 cartes d'un portage Alundra ne portent qu'une propriete `depth.role = CollisionOnly` ; ces cartes ne sont pas dans ce depot. Le comportement garanti (un layer sans cle `depth.*` dessine a `translation.Z + zOffset`) est verifie dans `GetLayerRenderZOffset`.
