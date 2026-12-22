# Revue du système S15 — sprites

- Date : 2026-12-22
- Commit lu : `3a5867fcd`
- Objet : audit de revue du système S15, sprites, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 2.1). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S15 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md), de la spec `sprite-rendering` et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier.
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Assets/Sprites/` : `Collision2d.cs` (39 lignes), `Socket.cs` (17), `Sprite.cs` (45), `SpriteData.cs` (81), `SpriteDataBoundsCalculator.cs` (27), `SpritePsxSemiTransparency.cs` (26).
- `CasaEngine/Framework/Rendering/Depth/` : `DepthSortMode2D.cs` (10), `RenderPass2D.cs` (23), `RenderPassDepthOffset.cs` (29), `RenderSortKey2D.cs` (107), `SpriteBlendMode.cs` (40).
- `CasaEngine/Framework/Rendering/Draw2D/` : `Line2D.cs` (8), `Line2DRenderer.cs` (24).
- `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` (1482), `Renderer2DComponent.cs` (495).
- `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` (650), `SpriteCollisionHelper.cs` (98), `DepthSortable2DComponent.cs` (217).
- `CasaEngine/Content/Shaders/SpriteBatch.fx` (75), `PsxQuad.fx` (101), `ScreenTexelSprite.fx` (106).
- `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs` (740), `SpritePreviewViewport.cs` (253), `Runtime/EditorSpritePreviewComponent.cs` (102), `Runtime/Overlays/EditorSpriteOverlayRenderer.cs` (214), `ContentBrowser/Services/SpriteSceneThumbnailRenderer.cs` (387).
- `openspec/specs/sprite-rendering/spec.md` (187), `docs/engine/static-sprite-component.md` (107), `docs/engine/sprite-psx-semi-transparency.md` (94), la fiche S15 de `docs/audits/retrodoc-audit-systems.md` (lignes 487-526).

**Lu en partie :**
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:453-480` (`SaveSpriteData`) et `EditorEntityJsonSerializer.cs:448-503` (sauvegarde des composants sprite).
- `CasaEngine/Core/Serialization/JsonHelper.cs:17-23, 54-60, 83-89`.
- `CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs:14-44`.
- `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs:37-69` et `Particles/Rendering/ParticleRenderPacketSorter.cs` (signatures et comparaisons).
- `TileMapComponent.cs:712-748`, `AnimatedSpriteComponent.cs:600-645`, `DocumentInspectorHistory.cs:85-135`, `CasaEngine.Tests/Physics/SimulationSpaceLoweringTests.cs:225-258`.
- `docs/engine/oriented-sprites.md` : recherche par mots-clés seulement.
- ADR-0034, 0051, 0053, 0068, 0131, 0151, 0170, 0171, 0301 : en-têtes et contexte, recherche par mots-clés.

## 1. Défauts de code

### D1 — Le cercle de collision affiché par l'éditeur n'est pas à la place du corps physique
- Gravité : bloquant (l'éditeur affiche un résultat faux)
- Fichier : `CasaEngine.Editor/Runtime/Overlays/EditorSpriteOverlayRenderer.cs:157-159`, comparé à `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs:34-36, 54-56`
- Symbole : `EditorSpriteOverlayRenderer.DrawCircle`, comparé à `SpriteCollisionHelper.UpdateBodyTransformation`
- Preuve :
  - le calque de l'éditeur place le centre en `spritePosition.X + (localPosition.X - origin.X) * spriteScale.X` ;
  - la physique le place en `position.X + (collision2d.LocalPosition.X - origin.X + halfWidth) * scale.X`, avec `halfWidth = circle.Radius`.
- Faits :
  - Pour la physique, `LocalPosition` est le coin haut-gauche du carré qui englobe le cercle. Le test `SimulationSpaceLoweringTests.SpriteCircleVolume_IsCreatedAndPlacedByItsRadius` (lignes 255-256) le fixe.
  - Le calque de l'éditeur prend `LocalPosition` pour le centre du cercle. Le cercle dessiné est donc décalé d'un rayon sur X et sur Y par rapport au corps.
  - Le rectangle, lui, est cohérent entre les deux (lignes 122-123 du calque).
- Hypothèses : aucune.

### D2 — L'aperçu de sprite de l'éditeur ne libère jamais son `Sprite`
- Gravité : majeur (contraire à ADR-0037)
- Fichier : `CasaEngine.Editor/Runtime/EditorSpritePreviewComponent.cs:87-102`
- Symbole : `EditorSpritePreviewComponent.RebuildSprite`
- Preuve :
  - `_sprite = null;` (ligne 89), puis `_sprite = Sprite.Create(_spriteData, assetContentManager);` (ligne 101) ;
  - la doc de `Sprite.cs:6-7` dit : « whoever creates a sprite disposes it ».
- Faits :
  - Le composant n'appelle jamais `Dispose` sur l'ancien sprite et ne surcharge pas `Detach`.
  - Chaque `SetSpriteData` prend donc une nouvelle prise sur la texture de la planche sans rendre la précédente.
  - `SpriteSceneThumbnailRenderer.StartNextRequest` appelle `SetSpriteData` à chaque vignette (`SpriteSceneThumbnailRenderer.cs:157`).
- Hypothèses : les compteurs de prise des textures augmentent sans fin pendant une session d'éditeur, et les textures ne sont jamais libérées.

### D3 — `Renderer2DComponent` change l'état du GPU sans le restaurer
- Gravité : majeur (AGENTS.md §9.4)
- Fichier : `CasaEngine/Framework/Application/Components/Renderer2DComponent.cs:139-147, 252`
- Symbole : `Renderer2DComponent.FlushQueues`
- Preuve : `Game.GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;` et `Game.GraphicsDevice.DepthStencilState = depthTest ? DepthStencilState.Default : DepthStencilState.None;`, puis `SpriteBatch.Begin(...)` / `End()`.
- Faits :
  - Aucun état n'est lu avant le changement ni remis après.
  - À l'inverse, `SpriteRendererComponent.Flush` sauve et restaure ces mêmes états (lignes 244-257).
- Hypothèses : l'état laissé par le `SpriteBatch` (blend, sampler, depth) est visible par le renderer suivant.

### D4 — `SpriteRendererComponent.DrawDirectly` laisse l'état du GPU modifié et alloue à chaque appel
- Gravité : majeur (§9.4 et §9.3)
- Fichier : `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:450-490`
- Symbole : `SpriteRendererComponent.DrawDirectly`
- Preuve :
  - `graphicsDevice.BlendState = BlendState.AlphaBlend;` (ligne 460), sans restauration ;
  - `var vertices = new VertexPositionColorTexture[] {...}` (ligne 474) et `new short[] { 0, 2, 1, 0, 3, 2 }` (ligne 487) ;
  - `return;` à la ligne 465, après le changement d'état, quand la caméra est nulle.
- Faits : `rg` ne trouve aucun appelant hors du test `SpriteRendererComponentPsxSemiTransparencyTests.cs:109`.
- Hypothèses : c'est une API publique morte.

### D5 — `DepthSortable2DComponent.Load` remplace en silence les valeurs invalides par les valeurs par défaut
- Gravité : majeur (§9.7 « signaler les champs manquants ou invalides avec du contexte », §9.10)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs:158-169, 196-216`
- Symbole : `DepthSortable2DComponent.ReadInt32`, `ReadEnum`, `ReadSingle`
- Preuve : `? value : defaultValue;`, et pour les énumérations `Enum.IsDefined(...) ? ... : defaultValue`.
- Faits :
  - Un `render_pass` inconnu ou un `sorting_layer` de type chaîne non numérique est lu comme la valeur par défaut, sans journal.
  - `token.Value<int>()` (ligne 163) lève une `OverflowException` sans contexte pour un entier hors de la plage `int`.
  - `StaticSpriteComponent`, à l'inverse, refuse toute valeur invalide par une `InvalidDataException`.
- Hypothèses : aucune.

### D6 — Une clé absente dans un `.sprite` produit une `NullReferenceException` sans contexte
- Gravité : majeur (§9.7)
- Fichiers :
  - `CasaEngine/Framework/Assets/Sprites/SpriteData.cs:57-59`
  - `Collision2d.cs:28-29`
  - `Socket.cs:14-15`
  - `CasaEngine/Core/Serialization/JsonHelper.cs:58, 87`
- Symbole : `SpriteData.Load`, `Collision2d.Load`, `Socket.Load`
- Preuve : `PositionInTexture = element["location"].GetRectangle();`, et dans le helper `X = element["x"].GetInt32(),`.
- Faits :
  - `GetRectangle` et `GetVector2` indexent le jeton sans tester s'il est nul.
  - Une clé `location`, `hotspot`, `orientation` ou `position` absente lève donc une `NullReferenceException`, sans nom de fichier ni nom de champ.
  - `GetGuid` vérifie le jeton nul (ligne 19), mais par une `ArgumentNullException` qui ne dit pas non plus quel champ manque.
- Hypothèses : aucune.

### D7 — `SpriteAssetInspectorPanel.TryLoadAsset` avale toutes les exceptions
- Gravité : majeur (§9.10 « ne jamais avaler une exception en silence »)
- Fichier : `CasaEngine.Editor/Controls/SpriteAssetInspectorPanel.cs:294-299, 319-322`
- Symbole : `SpriteAssetInspectorPanel.TryLoadAsset`
- Preuve : `catch { return false; }`. Une clé `sprite_sheet_asset_id`, `location` ou `hotspot` absente renvoie aussi `false`, sans journal.
- Faits :
  - Cette méthode est aussi le chargeur des vignettes (`SpriteSceneThumbnailRenderer.cs:148`).
  - Un `.sprite` corrompu donne une vignette en échec et un document qui ne s'ouvre pas, sans aucun message.
- Hypothèses : aucune.

### D8 — Au runtime, le debug draw ne dessine que les collisions rectangulaires
- Gravité : majeur (§9.6, « debug draw pour toute nouvelle feature de collision »)
- Fichier : `SpriteRendererComponent.cs:1056-1078`, `Renderer2DComponent.cs:435-451`
- Symbole : `SpriteRendererComponent.DrawCollision`, `Renderer2DComponent.DrawCollision`
- Preuve : `case Shape2dType.Circle: break;` dans les deux méthodes, et `default: throw new ArgumentOutOfRangeException();` dans un chemin de dessin.
- Faits :
  - Les cercles sont créables dans l'éditeur (« Add Circle », `SpriteAssetInspectorPanel.cs:441`) et sont simulés par la physique (`SpriteCollisionHelper.cs:54-56`).
  - Le debug draw du runtime ne les montre pas. Seul le calque de l'éditeur les dessine, et mal placés (D1).
- Hypothèses : aucune.

### D9 — La file de sprites de `Renderer2DComponent` place et coupe faux, sur un chemin sans appelant
- Gravité : mineur (le résultat est faux, mais Serena et `rg` ne trouvent aucun appelant externe)
- Fichier : `Renderer2DComponent.cs:152-167, 230-232, 416-421`
- Symbole : `Renderer2DComponent.FlushQueues`, `DrawRectangle`
- Preuve :
  - `case SpriteEffects.FlipVertically: break;` : `hotspot` garde alors la valeur du sprite précédent de la boucle ;
  - `SpriteBatch.Draw(..., 0.0f, hotspot, ...)` : `Rotation` est stockée mais ignorée ;
  - `//GraphicsDevice.ScissorRectangle = sprite.ScissorRectangle;` : le scissor est ignoré ;
  - `DrawRectangle(..., Rectangle scissorRectangle)` passe `GraphicsDevice.ScissorRectangle` au lieu de son paramètre.
- Faits :
  - Serena `find_referencing_symbols` sur `DrawSprite[5]` ne rend que les surcharges internes, et `DrawSprite[0]` n'a aucune référence.
  - Les seuls usages externes de la classe sont `DrawText` (`ColorPipelineDemo.cs:546`), `DrawRectangle` et `DrawLine` (`NavigationDebugDraw2D.cs:41, 69`), et la propriété `SpriteBatch` (démos).
- Hypothèses : les surcharges `DrawSprite[1..4]` n'ont pas non plus d'appelant externe. Ce n'est vérifié que par `rg`.

### D10 — `StaticSpriteComponent.SpriteEffect` est une propriété publique morte
- Gravité : mineur
- Fichier : `StaticSpriteComponent.cs:107`
- Symbole : `StaticSpriteComponent.SpriteEffect`
- Preuve : `public SpriteEffects SpriteEffect { get; set; }`.
- Faits :
  - `Submit` (lignes 369-382) passe par les surcharges à transformée monde, qui forcent `SpriteEffects.None` (`SpriteRendererComponent.cs:1285-1286`).
  - `Load` ne lit pas la propriété, le constructeur de copie ne la copie pas, et `SaveStaticSpriteComponent` ne l'écrit pas.
  - `AnimatedSpriteComponent`, lui, lit et écrit `sprite_effect`.
- Hypothèses : un miroir posé par le code sur un sprite statique est sans effet.

### D11 — `StaticSpriteComponent` ignore `SpriteData.PsxSemiTransparency`
- Gravité : question
- Fichier : `StaticSpriteComponent.cs:369-382`
- Symbole : `StaticSpriteComponent.Submit`
- Preuve : aucune surcharge appelée ne reçoit le mode PSX. Le chemin opaque utilise `_blendState` (One / Zero, `SpriteRendererComponent.cs:185-193`).
- Faits :
  - Un `.sprite` qui porte `psx_semi_transparency` et que dessine un `StaticSpriteComponent` est rendu entièrement opaque : ses texels STP (alpha 128) sont opaques.
  - La spec et `sprite-psx-semi-transparency.md` ne parlent que des parties animées, donc ce n'est pas une violation de la spec.
- Hypothèses : il reste à savoir si c'est voulu ou si c'est un manque.

### D12 — Références conservées indéfiniment par `SpriteRendererComponent`
- Gravité : mineur
- Fichier : `SpriteRendererComponent.cs:104, 113, 1005, 1456-1469`
- Symbole : `_screenTexelWarnedOwners`, `_freeSpriteDatas`, `Clear`, `GetSpriteDisplayData`
- Preuve : `_screenTexelWarnedOwners.Add(owner)` n'est jamais vidé. `Clear()` pousse chaque `SpriteDisplayData`, qui est une struct contenant `Texture` et `ScreenTexelOwner`, dans une pile qui n'est jamais réduite.
- Faits :
  - Un pool de structs ne réutilise rien : `Pop()` rend une copie, et tous les champs sont réassignés de toute façon.
  - Il garde en revanche des références vers des textures et des composants des frames passées.
- Hypothèses : les composants et les textures d'un monde déchargé restent atteignables, au moins jusqu'au prochain remplissage de la pile.

### D13 — `QueuePsxQuad` n'assigne pas tous les champs, contrairement à son commentaire
- Gravité : mineur
- Fichier : `SpriteRendererComponent.cs:905-946`
- Symbole : `SpriteRendererComponent.QueuePsxQuad`
- Preuve : la doc dit « every field of the entry is assigned », mais `QuadMatrix` n'est pas assigné.
- Faits : c'est sans effet aujourd'hui, car `ScreenTexelOwner = null` (ligne 939) et `QuadMatrix` n'est lu que pour une entrée qui a un propriétaire.
- Hypothèses : aucune.

### D14 — Des `BlendState` statiques partagés entre plusieurs `GraphicsDevice`
- Gravité : question
- Fichier : `SpriteRendererComponent.cs:136-156`
- Symbole : `AdditiveBlendState`, `SubtractiveBlendState`
- Preuve : `private static readonly BlendState AdditiveBlendState = new() {...}`.
- Faits : ces états sont statiques, donc partagés par toutes les instances du composant, quel que soit le device.
- Hypothèses : MonoGame refuse peut-être de lier un même état à un second device (tests GPU successifs, plusieurs hôtes). Je ne l'ai pas vérifié dans les sources de MonoGame.

### D15 — Les ressources GPU ne sont pas libérées
- Gravité : mineur
- Fichier : `SpriteRendererComponent.cs:1471-1482`, `Line2DRenderer.cs:12`
- Symbole : `SpriteRendererComponent.Dispose`, `Line2dRenderer.Initialize`
- Preuve : `Dispose` ne fait que `Game.RemoveGameComponent<SpriteRendererComponent>()`. `_vertexBuffer`, `_indexBuffer`, `_depthStencilState`, `_translucentDepthStencilState` et `_blendState` ne sont pas libérés, ni la texture 1x1 de `Line2dRenderer`.
- Faits : voir la preuve.
- Hypothèses : aucune.

### D16 — `psx_semi_transparency` accepte aussi un nombre écrit en chaîne
- Gravité : mineur
- Fichier : `SpriteData.cs:44`
- Symbole : `SpriteData.ReadPsxSemiTransparency`
- Preuve : `Enum.TryParse<SpritePsxSemiTransparency>(text, out var mode) && Enum.IsDefined(mode)`.
- Faits : la spec dit « par son nom ». Or `Enum.TryParse` (comportement documenté de .NET) accepte aussi une chaîne numérique : `"2"` est lu `Mode1` sans journal.
- Hypothèses : aucune.

### D17 — Une vignette remplace l'instance d'asset du gestionnaire
- Gravité : question
- Fichier : `SpriteSceneThumbnailRenderer.cs:280-294`, `SpriteAssetInspectorPanel.cs:603-626`
- Symbole : `SpriteSceneThumbnailRenderer.CacheSpriteAsset`
- Preuve : `_editorRuntime.AssetContentManager.Replace(assetInfo.Id, spriteAsset);`, avec un `SpriteData` relu du disque.
- Faits : l'inspecteur fait le même `Replace` avec son instance en cours d'édition.
- Hypothèses : une vignette produite pendant qu'un document est ouvert et modifié remplace son instance dans le gestionnaire par la version du disque. Les entités qui résolvent ensuite le sprite ne verraient alors plus les modifications non sauvegardées.

### D18 — `ReloadSpriteAsset` reconnaît un sprite par son nom et peut garder un sprite périmé
- Gravité : question
- Fichier : `StaticSpriteComponent.cs:557-561, 580-585`
- Symbole : `StaticSpriteComponent.ReloadSpriteAsset`
- Preuve :
  - `|| string.Equals(_spriteData.Name, spriteData.Name, StringComparison.Ordinal)` ;
  - `if (assetContentManager != null) { _sprite?.Dispose(); _sprite = Sprite.Create(...); }`.
- Faits :
  - Deux assets différents de même nom se confondent.
  - Sans gestionnaire, `_spriteData` est remplacé mais `_sprite` garde l'ancienne `SpriteData`, et le dessin passe par `_sprite.SpriteData`.
- Hypothèses : aucune.

### D19 — Code mort
- Gravité : mineur
- Fichier : `Line2D.cs:5-9`, `SpriteAssetInspectorPanel.cs:325-336`
- Symbole : `Line2d`, `SpriteAssetInspectorPanel.SaveLoadedAsset`, `ReloadLoadedAsset`
- Preuve :
  - `Line2d` n'a que des champs privés et aucun usage (`rg`) ;
  - `if (TrySaveLoadedAsset(out string? errorMessage) && !string.IsNullOrWhiteSpace(errorMessage))` : la condition est inversée, donc l'erreur n'est jamais journalisée ;
  - les deux méthodes privées n'ont aucun appelant dans le fichier.
- Faits : voir la preuve.
- Hypothèses : aucune.

### D20 — Recherche des paramètres d'effet par chaîne, pour chaque entrée et chaque frame
- Gravité : mineur (§9.3, « préférer … données précalculées » ; aucune allocation)
- Fichier : `SpriteRendererComponent.cs:383-385, 984-991, 1027-1031`
- Symbole : `Draw`, `DrawScreenTexelEntry`, `DrawPsxQuadEntry`
- Preuve : `_effect.Parameters["Texture"].SetValue(...)`.
- Faits : seul `AlphaWindow` est mis en cache (`_alphaWindowParameter`, lignes 421-425).
- Hypothèses : aucune.

### D21 — L'inspecteur de sprite ne permet de modifier ni le mode PSX ni la planche
- Gravité : mineur (fonctionnalité partielle)
- Fichier : `SpriteAssetInspectorPanel.cs:351-356`
- Symbole : `SpriteAssetInspectorPanel.RefreshInspector`
- Preuve : quatre catégories seulement : Texture Rectangle, Origin, Sockets, Collisions.
- Faits :
  - `PsxSemiTransparency` et `SpriteSheetAssetId` ne sont pas modifiables.
  - Ils sont conservés par la sauvegarde : l'instantané passe par `EditorAssetWriterService.TrySerializeAsset`, et `SaveSpriteData` écrit le mode.
- Hypothèses : aucune.

### D22 — Le comparateur mélange entrées triées par clé et entrées sans clé
- Gravité : question
- Fichier : `SpriteRendererComponent.cs:637-666`
- Symbole : `CompareSpriteDisplayData`
- Preuve : `if (x.HasSortKey || y.HasSortKey) return x.SortKey.CompareTo(y.SortKey);`. Une entrée sans clé porte `RenderSortKey2D.Default`.
- Faits : si une clé réelle vaut exactement `Default` (300, 0, 0, 0, 0, 0, 0), elle est équivalente à toutes les entrées sans clé. Or celles-ci ne sont pas équivalentes entre elles (tri par Z). L'ordre n'est alors plus un ordre faible strict.
- Hypothèses : c'est rare. `SortingLayer` vaut 300 par défaut dans `DepthSortable2DComponent`, et `StableId` vient d'un hachage.

### D23 — `DrawStaticBatch` vide le vertex buffer au lieu de restaurer le précédent
- Gravité : mineur
- Fichier : `SpriteRendererComponent.cs:542`
- Symbole : `SpriteRendererComponent.DrawStaticBatch`
- Preuve : `graphicsDevice.SetVertexBuffer(null);`. Les index sont, eux, restaurés (ligne 543).
- Faits : voir la preuve.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Semi-transparence PSX par texel en deux entrées sur des fenêtres d'alpha disjointes
- Fichiers : `SpritePsxSemiTransparency.cs`, `SpriteData.cs:23-60`, `SpriteRendererComponent.cs:79-84, 802-836, 1041-1049`, `SpriteBatch.fx:18-22, 53-57`
- Symboles : `SpritePsxSemiTransparency`, `SpriteData.PsxSemiTransparency`, `SpriteRendererComponent.DrawSprite(..., SpritePsxSemiTransparency)`, `GetPsxBlendMode`, `AlphaWindow`
- Preuve :
  - `SpritePsxSemiTransparency.cs:4-8` : « the PSX "STP" texels of the sheet … the four values of the PSX GPU's semi-transparency rate (ABR) » ;
  - ADR-0051:11 : « The sprite sheets of the Alundra port carry the PSX semi-transparency … the primitive's ABR bits in the original binary ».
- Ce que la feature reproduit : les quatre taux ABR, appliqués aux texels STP stockés à l'alpha 128.
- Systèmes qui en dépendent : S16 (`AnimatedSpriteComponent`), S18 (couches défilantes et cellulaires), les quads libres d'effets (`EffectQuadComponent.cs:167`).
- Piste : ce chemin n'est pas branché sur `StaticSpriteComponent` (D11).

### P2 — Mode 3 avec la couleur (64, 64, 64), sans teinte par entité
- Fichiers : `SpriteRendererComponent.cs:86-88, 820, 898, 1210`
- Symbole : `Mode3FrontColor`
- Preuve : `SpriteRendererComponent.cs:86-87` : « The PSX GPU's mode 3 draws the front colour at a quarter: the binary has no tint per entity ».
- Ce que la feature reproduit : `back + front/4`, par un mélange additif d'un quart de la couleur. La couleur du composant est ignorée.
- Systèmes qui en dépendent : ceux de P1.
- Piste : la règle « le binaire n'a pas de teinte » vaut pour le jeu d'origine. Elle s'applique pourtant à tout sprite en Mode3 du moteur.

### P3 — Quad PSX libre (POLY_FT4) avec la règle de texel de la PS1
- Fichiers : `SpriteRendererComponent.cs:41-45, 90-95, 838-946, 1012-1039`, `PsxQuad.fx` (en entier)
- Symboles : `DrawPsxQuad`, `QueuePsxQuad`, `PsxQuadTexelShift`, `PosePsxQuadFrame`, `PsxQuad.fx`
- Preuve :
  - `SpriteRendererComponent.cs:90-92` : « half a texel (the PS1 reads the texel floor(u + 1/2)) plus 1/4096 of a texel » ;
  - `PsxQuad.fx:9` : « Free PSX quad (ADR-0068) » ;
  - ADR-0068:12 : « The original binary draws every entity and effect image as one `POLY_FT4` ».
- Ce que la feature reproduit :
  - quatre sommets libres, découpés selon la diagonale TR-BL, sans élimination de faces ;
  - couverture par la règle du coin haut-gauche ;
  - texel `floor(u + 1/2)` choisi dans le shader, au facteur entier k.
- Systèmes qui en dépendent : S16 (`AnimatedSpriteComponent.cs:588, 594`), les quads d'effets (`EffectQuadComponent.cs:167`).
- Piste : la fiche classait la constante `PsxQuadTexelShift` en soupçon. Elle est établie (commentaire et ADR-0068).

### P4 — Modes de fusion « PSX » de `SpriteBlendMode`
- Fichiers : `SpriteBlendMode.cs:13-39`, `SpriteRendererComponent.cs:133-156, 437-446`
- Symboles : `SpriteBlendMode.AlphaBlend`, `Additive`, `Subtractive`, `AdditiveBlendState`, `SubtractiveBlendState`
- Preuve :
  - `SpriteBlendMode.cs:18` : « (the PSX "Average" blend mode) » ;
  - `SpriteBlendMode.cs:25` : « PSX GPU additive blend » ;
  - `SpriteBlendMode.cs:34` : « PSX GPU subtractive blend » ;
  - `SpriteRendererComponent.cs:146` : « what the PSX GPU's subtractive mode does » ;
  - ADR-0034:58 : « the Alundra port's reproduction of the PlayStation ».
- Ce que la feature reproduit :
  - moyenne 0,5 / 0,5 à l'alpha 0,5 ;
  - addition et soustraction saturées ;
  - alpha de destination préservé.
- Systèmes qui en dépendent : `StaticSpriteComponent.blend_mode`, le fondu d'écran (`ScreenEffectComponent`), les couches de fond (S18), les actions de cutscène (S22, `CutsceneActionPropertyEditor.cs:156-192`).
- Piste : ce sont aussi des modes génériques. Seul le nommage « PSX » les rattache à la PSX.

### P5 — Semi-transparence PSX des couches de fond
- Fichiers : `SpriteRendererComponent.cs:1192-1218`
- Symbole : surcharge interne `DrawSprite(Texture2D, …, SpritePsxSemiTransparency)`
- Preuve : ADR-0053:6-7 : « the author's rule "the binary decides": the backdrops render the per-texel semi-transparency like the original ».
- Ce que la feature reproduit : les deux entrées de P1 sur les quads de couverture et sur les cellules. Le `Blend` de la couche est ignoré.
- Systèmes qui en dépendent : S18 (`ScrollingLayerComponent`, `CellularLayerComponent`, non audités ici).
- Piste : aucune.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — `color_scale` de 0 à 2, avec la convention « couleur sur 128 »
- Fichiers : `SpriteRendererComponent.cs:1333-1358`, `StaticSpriteComponent.cs:87-105`, `docs/engine/static-sprite-component.md:85`
- Symboles : `MaxColorScale`, `ToShaderColor`, `StaticSpriteComponent.ColorScale`
- Preuve :
  - `SpriteRendererComponent.cs:1336` : « as a hardware blend of texture × colour / 128 » ;
  - ADR-0171:10 : « Hardware that multiplies a texture by a colour over 128 (128 being neutral) ».
- Ce que la feature reproduit : une modulation de texture qui peut éclaircir jusqu'à environ deux fois.
- Pourquoi c'est un soupçon : ni le code ni l'ADR ne nomment la PSX. C'est la modulation de texture de la PS1, mais le texte ne dit que « hardware ».
- Systèmes qui en dépendent : `StaticSpriteComponent`.
- Piste : demander à l'auteur si ce « hardware » est la PS1.

### H2 — Choix du texel à l'écran avec une marge de 1/4096
- Fichiers : `ScreenTexelSprite.fx:77`, `SpriteRendererComponent.cs:953-1010`
- Symboles : `ScreenTexelSprite.fx` (PS), `TryComputeScreenGrid`, `DrawScreenTexelEntry`
- Preuve :
  - `ScreenTexelSprite.fx:77` : `floor((centre - GridOrigin) / GridTexelSize + 1.0f / 4096.0f)` ;
  - ADR-0301:9 : « 4.5 at 1920 x 1080 for 240 design lines ».
- Ce que la feature reproduit : des pixels de texel identiques entre des couches à des profondeurs différentes.
- Pourquoi c'est un soupçon :
  - la marge de 1/4096 reprend celle de `PsxQuadTexelShift` (P3) ;
  - 240 lignes est la hauteur PS1 ;
  - mais ADR-0301 parle seulement d'« un projet consommateur » et ne nomme pas la PSX.
- Systèmes qui en dépendent : `StaticSpriteComponent.screen_texel_snap`.
- Piste : demander à l'auteur si le projet consommateur est le portage d'Alundra.

Aucune feature du périmètre n'avance par frame : le mouvement et la teinte de `StaticSpriteComponent` avancent avec le temps reçu (`StaticSpriteComponent.cs:284-332`), ce qui respecte la règle « moteur moderne ».

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — États de fusion additif et soustractif définis deux fois
- Fichiers et symboles :
  - A = `SpriteRendererComponent.AdditiveBlendState` et `SubtractiveBlendState` ;
  - B = `SkinnedMaterialCoverage.AdditiveBlendState` et `SubtractiveBlendState`.
- Preuve : `SpriteRendererComponent.cs:136-156`, `SkinnedMaterialCoverage.cs:18-39`. Les valeurs sont identiques (Add ou ReverseSubtract, One/One, alpha Add/Zero/One), avec le même commentaire sur ReverseSubtract.
- Ce qu'ils font en commun : les mêmes deux états de fusion « PSX ».
- Qui appelle A : `SpriteRendererComponent.GetBlendState` (lignes 442-443). Qui appelle B : `SkinnedMaterialCoverage` (lignes 77-78), atteint par `SkinnedMeshRendererComponent` et `RiggedModel` via `Resolve`.
- Systèmes qui en dépendent : S15, les maillages skinnés (S13 ou S18).
- Piste : une seule source pour les états de fusion de `SpriteBlendMode` / `RiggedMaterialBlendMode`.

### X2 — Logique de pixel triplée dans les shaders de sprite
- Fichiers et symboles : A = `SpriteBatch.fx` PS, B = `PsxQuad.fx` PS, C = `ScreenTexelSprite.fx` PS.
- Preuve : `SpriteBatch.fx:53-65`, `PsxQuad.fx:80-91`, `ScreenTexelSprite.fx:85-96`. Les trois font `if (sampled.a <= AlphaWindow.x || sampled.a > AlphaWindow.y) discard;`, puis `* Color`, puis un rejet à `0.01f`, puis `DecodeColor4`.
- Ce qu'ils font en commun : la fenêtre d'alpha de P1, le seuil de rejet et le décodage de couleur. Seul le choix du texel diffère.
- Qui appelle A, B, C : `SpriteRendererComponent.Draw` (respectivement `_effect`, `GetPsxQuadEffect`, `GetScreenTexelEffect`).
- Systèmes qui en dépendent : S15, et S16 par P3.
- Piste : une fonction commune dans un `.fxh`.

### X3 — Placement d'une collision de sprite écrit quatre fois, avec une divergence
- Fichiers et symboles :
  - A = `SpriteCollisionHelper.UpdateBodyTransformation` ;
  - B = `SpriteRendererComponent.DrawCollision` ;
  - C = `Renderer2DComponent.DrawCollision` ;
  - D = `EditorSpriteOverlayRenderer.DrawRectangle` et `DrawCircle`.
- Preuve :
  - A : `SpriteCollisionHelper.cs:34-36`, `(LocalPosition - origin + half) * scale` ;
  - B : `SpriteRendererComponent.cs:1064-1070` ;
  - C : `Renderer2DComponent.cs:443`, `position + LocalPosition * scale` (repère y vers le bas) ;
  - D : `EditorSpriteOverlayRenderer.cs:122-123, 157-159`.
- Ce qu'ils font en commun : le passage du repère local du sprite au monde pour un volume `Collision2d`. Le cercle de D diverge de A (D1).
- Qui appelle A : `StaticSpriteComponent.Update` et `AddCollisions` (lignes 336, 611). B : les surcharges `DrawSprite` et `DrawCollisions`. C : `Renderer2DComponent.DrawSprite[1]` uniquement, sans appelant externe. D : `SpritePreviewViewport.DrawSpriteOverlay`.
- Systèmes qui en dépendent : S15, la physique (S05), l'éditeur.
- Piste : un calcul de pose unique dans `SpriteCollisionHelper`, réutilisé par les trois dessins.

### X4 — Deux renderers de sprites avec les mêmes drapeaux de debug
- Fichiers et symboles : A = `SpriteRendererComponent` (file 3D triée), B = `Renderer2DComponent` (file `SpriteBatch`).
- Preuve : `SpriteRendererComponent.cs:118-122` et `Renderer2DComponent.cs:50-54` déclarent tous deux `IsDrawSpriteOriginEnabled`, `IsDrawSpriteBorderEnabled`, `IsDrawSpriteSheetEnabled`, `IsDrawCollisionsEnabled` et `SpriteSheetTransparency = 124`. Les deux ont une file `DrawSprite(Sprite, …)` avec un pool de structs.
- Ce qu'ils font en commun : mettre en file un sprite et ses overlays de debug.
- Qui appelle A : `StaticSpriteComponent`, `AnimatedSpriteComponent`, `TileMapComponent`, les couches de fond, `ScreenEffectComponent`, l'éditeur. Qui appelle B : aucun appelant externe de `DrawSprite` (Serena, `rg`) ; ses textes et ses lignes servent aux démos et à `NavigationDebugDraw2D`.
- Systèmes qui en dépendent : S15, le debug de navigation (IA), les démos.
- Piste : la partie sprite de B semble être un reste (D9).

### X5 — Calcul de la coordonnée de tri 2D recopié dans `TileMapComponent`
- Fichiers et symboles :
  - A = `DepthSortable2DComponent.ComputeSortCoordinate` / `SortPrecision` ;
  - B = `TileMapComponent.ComputeDynamicSortedTileSortCoordinate` / `DynamicSortedTileSortPrecision` (S17).
- Preuve : `DepthSortable2DComponent.cs:13, 101-113, 131-132`, et `TileMapComponent.cs:712, 742-748`. Le commentaire de B dit « matching DepthSortable2DComponent's … formulas exactly ».
- Ce qu'ils font en commun : `Round(±Y × 100)` selon `DepthSortMode2D`.
- Divergence : pour `DepthSortMode2D.None`, A rend 0 (ligne 105) et B rend `-Y × 100`, alors que le commentaire de B (ligne 738) affirme suivre A.
- Qui appelle A : `StaticSpriteComponent.Submit` (ligne 374), `AnimatedSpriteComponent.BuildComposedAnimationBaseSortKey` (ligne 607). Qui appelle B : `TileMapComponent.BuildDynamicSortedTileKey`.
- Systèmes qui en dépendent : S15, S16, S17.
- Piste : exposer le calcul de A en statique.

### X6 — Scène d'aperçu et mise en cache de l'asset dupliquées dans l'éditeur
- Fichiers et symboles :
  - A = `SpritePreviewViewport.EnsurePreviewSceneCreated` et `SpriteAssetInspectorPanel.CacheLoadedSpriteAsset` ;
  - B = `SpriteSceneThumbnailRenderer.EnsurePreviewSceneCreated` et `CacheSpriteAsset`.
- Preuve : `SpritePreviewViewport.cs:191-209` contre `SpriteSceneThumbnailRenderer.cs:215-233` (même entité et même `EditorSpritePreviewComponent` en composant racine), et `SpriteAssetInspectorPanel.cs:603-626` contre `SpriteSceneThumbnailRenderer.cs:280-294` (même `AssetCatalog` puis `Replace`).
- Ce qu'ils font en commun : bâtir le monde d'aperçu d'un sprite et pousser l'instance dans le gestionnaire d'assets.
- Qui appelle A : `SpriteAssetInspectorPanel` (`CreateDocumentContent`, `LoadAsset`, `RefreshPreviewState`). Qui appelle B : `SpriteSceneThumbnailRenderer.StartNextRequest`.
- Systèmes qui en dépendent : l'éditeur (navigateur de contenu, document sprite).
- Piste : un helper partagé. Lié à D17.

### X7 — Répartition PSX en deux entrées écrite trois fois dans `SpriteRendererComponent`
- Fichiers et symboles : A = `DrawSprite(Sprite, …, SpritePsxSemiTransparency)`, B = `DrawPsxQuadCore`, C = `DrawSprite(Texture2D, …, SpritePsxSemiTransparency)` (interne).
- Preuve : `SpriteRendererComponent.cs:808-836`, `879-903`, `1200-1218`. Les trois font `var stpColor = psxSemiTransparency == SpritePsxSemiTransparency.Mode3 ? Mode3FrontColor : color;`, puis une entrée opaque `(0.75 ; 1]` et une entrée STP `(0.25 ; 0.75]` avec `GetPsxBlendMode`.
- Ce qu'ils font en commun : la règle de P1.
- Qui appelle A : `AnimatedSpriteComponent` (S16). Qui appelle B : `AnimatedSpriteComponent`, `EffectQuadComponent`. Qui appelle C : `ScrollingLayerComponent`, `CellularLayerComponent` (S18, d'après la doc et les commentaires ; appels non relus).
- Systèmes qui en dépendent : S16, S18.
- Piste : une seule fonction de répartition, paramétrée par la façon de mettre une entrée en file.

### 3.2 Candidats

### C1 — Deux shaders qui choisissent eux-mêmes leur texel
- Fichiers et symboles : A = `PsxQuad.fx` (règle PS1 au facteur entier), B = `ScreenTexelSprite.fx` (grille à l'écran, perspective).
- Preuve : `PsxQuad.fx:78-79` (`floor(t)` puis lecture au centre du texel), `ScreenTexelSprite.fx:77-84`. ADR-0301:14 cite `PsxQuad.fx` comme précédent.
- Ce qu'ils font en commun : ils ne laissent pas l'échantillonneur décider du texel, avec la même marge de 1/4096.
- Qui appelle A : `SpriteRendererComponent.DrawPsxQuadEntry`. Qui appelle B : `SpriteRendererComponent.DrawScreenTexelEntry`.
- Systèmes qui en dépendent : S15, S16.
- Piste : les règles diffèrent (orthographique contre perspective). C'est un doublon de besoin, pas de code : à trancher par l'auteur.

## 4. Réponses aux points de la fiche S15

1. Marqueurs (TODO, FIXME, etc.) : aucun dans le périmètre (`rg` sans résultat). Écarté.
2. « Fonctionnalité partielle : rien relevé » : contredit. Voir D8 (debug draw des cercles), D9 (chemin sprite de `Renderer2DComponent`) et D21 (inspecteur).
3. `SpriteRendererComponent.cs:41` (ADR-0068, entrée de quad PSX libre) : confirmé, P3.
4. `SpriteRendererComponent.cs:86` (mode 3 au quart) : confirmé, P2.
5. `SpriteRendererComponent.cs:90` (« the PS1 reads the texel ») : confirmé, P3.
6. `SpriteRendererComponent.cs:146` (soustractif PSX) : confirmé, P4.
7. `SpriteRendererComponent.cs:839` (quad PSX libre, doc) : confirmé, P3.
8. `StaticSpriteComponent.cs:63` (`SpritePsxSemiTransparency`) : écarté comme imitation. C'est un simple `cref` de doc, et le composant n'utilise pas le mode (D11).
9. `SpriteBlendMode.cs:18` (« PSX Average ») : confirmé, P4.
10. `SpriteBlendMode.cs:25` (additif PSX) : confirmé, P4 (le soustractif, ligne 34, aussi).
11. `PsxQuad.fx:9` : confirmé, P3.
12. `SpriteData.cs:24` : confirmé, P1.
13. `SpritePsxSemiTransparency.cs:4` : confirmé, P1.
14. `EditorAssetJsonSerializer.cs` (ligne non relevée) : la ligne est la 466, `if (spriteData.PsxSemiTransparency != SpritePsxSemiTransparency.None)`, avec l'écriture à la ligne 468. Confirmé, P1. C'est conforme à la spec (écrit seulement si différent de `None`).
15. `SpriteDataPsxSemiTransparencyTests.cs:10` : preuve d'usage, non auditée. Ligne non relue.
16. `SpriteRendererComponentPsxQuadTests.cs` et `SpriteRendererComponentPsxSemiTransparencyTests.cs` (lignes non relevées) : mentions aux lignes 14-15 et 28 du premier (« free PSX quad », « PS1 quad »). Preuve d'usage de P3. Le second n'a pas été relu pour ses mentions.
17. Soupçon `SpriteRendererComponent.cs:91-92` (`PsxQuadTexelShift`) : établi par le commentaire et par ADR-0068:15, P3. Ce n'est plus un soupçon.
18. Doublon candidat `RenderSortKey2D` / `SortKeyGenerator` : écarté. `SortKeyGenerator.Generate` (`SortKeyGenerator.cs:44-69`) emballe une clé 64 bits de regroupement d'état pour la liste de dessin 3D (file, distance, shader, matériau, maillage ; appelant `RenderItemOrder.cs:53`). `RenderSortKey2D` est un ordre de peintre 2D lexicographique. Les besoins diffèrent.
19. Troisième tri `ParticleRenderPacketSorter` : hors de S15 (S19). Il compare file, couche et distance (`ParticleRenderPacketSorter.cs:26-42`), ce qui le rapproche du tri 3D plutôt que de `RenderSortKey2D`. Reste ouvert pour S19.
20. Le type `Sprite` (« corps non lu ») : lu. Prise comptée sur la texture (ADR-0037), sans défaut propre. Voir D2 pour un appelant fautif.
21. Le type `Collision2d` (« corps non lu ») : lu. Voir D6.
22. `SpriteRendererComponent`, « base non vérifiée » : vérifié, `DrawableGameComponent, IViewFlushableRenderer` (ligne 16).

## 5. Rattachements (P21)

- `DepthSortable2DComponent` : rattachement confirmé à S15. Il ne produit que la `RenderSortKey2D` des sprites, et ses seuls consommateurs sont `StaticSpriteComponent.cs:150` et `AnimatedSpriteComponent.cs:176`. La spec `sprite-rendering` le cite.
- `Renderer2DComponent` : mal placé. Ce n'est pas un renderer de sprites du monde mais une file `SpriteBatch` à l'écran, dessinée après le tonemap (`IPostTonemapRenderer`). Ses usages réels sont le texte, les lignes et les rectangles de debug (`NavigationDebugDraw2D`, démos, `ColorPipelineDemo`), et sa partie sprite n'a pas d'appelant (D9, X4). Il irait mieux dans un système « dessin 2D d'écran / debug draw », à nommer par l'auteur.
- `Rendering/Draw2D/` (`Line2dRenderer`, `Line2d`) : utilisés seulement par `Renderer2DComponent`. Même rattachement que lui.
- `RenderPassDepthOffset` et `DepthSortMode2D` : `RenderPassDepthOffset` n'est utilisé que par `TileMapDepthSettings` et `TileMapComponent` (S17). `DepthSortMode2D` est partagé par S15 et S17. `RenderPassDepthOffset` serait mieux en S17.
- `RenderPass2D.ScreenEffects` : la doc renvoie à `ScreenEffectComponent` (fondu d'écran). Le type reste en S15, mais cette valeur est consommée par le système des effets d'écran.
- `SpriteRendererComponent` : c'est aussi le renderer des tuiles (`DrawStaticBatch`, S17), des couches de fond (S18), des vidéos (S21) et du fondu d'écran. Le rattacher à S15 se tient, mais il faut savoir que c'est un point central partagé.

## 6. Limites de lecture

- Non lus : `AnimatedSpriteComponent` (S16) au-delà des lignes 600-645, `ScrollingLayerComponent` et `CellularLayerComponent` (S18), `EffectQuadComponent`, `ScreenTexelGrid`, `ScreenEffectComponent`, `ColorPipeline.fxh`, `TileMapComponent` hors des lignes 712-748, `GameEditor.cs` (`TryOpenSpriteAsset`).
- Tests : lus seulement comme preuve d'usage ponctuelle (`SimulationSpaceLoweringTests`, en-tête de `SpriteRendererComponentPsxQuadTests`). Les autres tests de sprites ne sont pas relus.
- `docs/engine/oriented-sprites.md` : seulement par mots-clés. ADR : seulement les en-têtes et le contexte.
- L'exigence `is_visible` de la spec vit dans `Entity`, que je n'ai pas lu : elle n'est pas vérifiée.
- Le comportement de MonoGame sur les états liés à un device (D14) n'est pas vérifié dans ses sources.
- Que les surcharges `Renderer2DComponent.DrawSprite[1..4]` n'aient aucun appelant externe n'est vérifié que par `rg`. Serena n'a été interrogé que sur `[0]` et `[5]`.
- Je n'ai pas utilisé CodeGraph. `rg` et Serena ont suffi pour les appelants, mais l'absence d'un appelant dans `rg` n'est pas une preuve absolue.
- Le serveur MCP `casa-editor` n'a pas réussi à se connecter. Il n'était pas nécessaire à cette revue.
- Aucun build ni test n'a été lancé, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 23 (1 bloquant, 7 majeurs, 10 mineurs, 5 questions)
- Imitations PSX établies (P) : 5
- Hypothèses PSX (H) : 2
- Doublons constatés (X) : 7
- Doublons candidats (C) : 1
