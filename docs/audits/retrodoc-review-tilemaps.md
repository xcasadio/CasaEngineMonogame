# Revue du système S17 — Cartes de tuiles

- Date : 2026-12-23
- Commit lu : `235b6ef75`
- Objet : audit de revue du système S17, Cartes de tuiles, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.31). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S17 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `14837dac0` (HEAD de la branche). Aucun build, aucun test, aucun lancement.

**Lu en entier :**
- `CasaEngine/Framework/Assets/TileMap/` (26 fichiers) : `AnimatedTile.cs` (130 lignes), `AnimatedTileData.cs` (43), `AnimatedTileFrameData.cs` (15), `AutoTile.cs` (308), `AutoTileData.cs` (27), `AutoTileSetData.cs` (18), `AutoTileTileSetData.cs` (19), `EmptyTile.cs` (28), `StaticTile.cs` (88), `StaticTileData.cs` (19), `Tile.cs` (97), `TileCellFlags.cs` (10), `TileCollisionManager.cs` (81), `TileCollisionType.cs` (7), `TileData.cs` (38), `TileMapChunk.cs` (281, avec `TileMapStaticChunkBatch`), `TileMapCollisionChunk.cs` (114), `TileMapData.cs` (239), `TileMapDepthRole.cs` (13), `TileMapDepthSettings.cs` (340), `TileMapLayer.cs` (18), `TileMapLayerData.cs` (222), `TileMapObjectLayerData.cs` (54), `TileMapTileReference.cs` (34), `TileSetData.cs` (87), `TileType.cs` (7).
- `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs` (2151 lignes, lu de la ligne 1 à la ligne 2151).
- `CasaEngine/Framework/Rendering/TileMapSurfaceComponent.cs` (355).
- `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` (1389).
- `CasaEngine.Editor/Controls/TileMapEditorPanel.cs` (1027), `TileMapHierarchyPanel.cs` (151), `TileMapInspectorPanel.cs` (179).
- La fiche S17 de `docs/audits/retrodoc-audit-systems.md` (lignes 565-594).

**Lu en partie :**
- `CasaEngine.Editor/GameEditor.cs` : 2311-2319 (`GetOrCreateTileMapToolboxContent`), 6455-6516 (`TryOpenTileMapAsset`), plus la liste `rg -n "TileMap"` du fichier.
- `CasaEngine.EditorServices/EditorAssetImportService.cs` : 160-334 (`ImportTiledMapDocument`, `CreateTileSetData`, `CreateTileMapData`).
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` : 501-557, 719-777, 888-955 (sauvegarde des cartes, couches, tuiles).
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` : 316-318, 535-539.
- `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs` : 508-524.
- `CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs` : 1-29.
- `CasaEngine/Framework/Assets/Sprites/Collision2d.cs` : lignes 16, 19, 29-30, 37 (par `rg`).
- `CasaEngine/Framework/Assets/AssetContentManager.cs` : 67-89 (`Acquire`).
- `CasaEngine/Framework/Scene/Entities/EntityPolicyResolver.cs` : 115-130.
- `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayerWeapon.cs` : 35-65 (preuve d'usage).
- `CasaEngine.Tests/TileMap/TileMapBreakableTileTests.cs` : 18-45, 395-445 ; `TileMapCollisionLifecycleTests.cs` : 150-170 (preuve d'usage).
- `Projects/RPGDemo/TileSets/baton.json` (en-tête) ; `Projects/RPGDemo/Maps/tile1.tileset` (comptage `rg` des types et collisions).
- ADR-0011, 0023, 0085, 0240, 0241 : en-tête, contexte, décision, conséquences (40 premières lignes de chacune).
- Audits déjà écrits : `retrodoc-review-sprites.md` (en-tête, parties 1 à 8 en partie, « Vu en passant »), recherche `rg` « tile » dans `retrodoc-review-assets.md`, `retrodoc-review-physics-and-collision.md`, `retrodoc-review-render-pipeline.md`, `retrodoc-review-character-motion.md`, `retrodoc-review-world-and-entities.md`.

Aucune spec `openspec/specs/` ne porte sur les cartes de tuiles (`ls openspec/specs | rg -i tile` sans résultat).

## 1. Défauts de code

### D1 — Le collisionneur d'un rectangle de collision fusionné ne connaît que sa cellule en haut à gauche
- Gravité : bloquant (résultat faux : la tuile retirée ou lue n'est pas celle qui est touchée)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1308, 1579-1600`, `CasaEngine/Framework/Assets/TileMap/TileCollisionManager.cs:52, 58, 72-79`
- Symbole : `TileMapComponent.CreateCollisionObject(int, Rectangle, TileCollisionType)`, `RebuildCollisionChunkForType`, `TileCollisionManager.RemoveTile`, `TileCollisionManager.GetTileData`
- Preuve :
  - `TileMapComponent.cs:1308` : `var tileCollisionManager = new TileCollisionManager(this, layerIndex, tileBounds.X, tileBounds.Y);`, où `tileBounds` est le rectangle fusionné (ligne 1600, `rectangles[rectangleIndex]`).
  - `TileMapComponent.cs:1579` : une cellule entre dans la fusion si `tileData?.CollisionType == collisionType`, sans autre critère.
  - `TileCollisionManager.cs:52` et `:72` : `...tiles[_x + _y * ...MapSize.Width]` ; ligne 58 : `_tileMapComponent.RemoveTile(_layer, _x, _y);`.
- Faits :
  - `TileMapCollisionChunk.BuildMergedTileRectangles` fusionne les cellules voisines en rectangles (`TileMapCollisionChunk.cs:38-104`). Un seul corps et un seul `TileCollisionManager` portent tout le rectangle.
  - `RemoveTile` retire donc toujours la cellule du coin haut-gauche du rectangle, quelle que soit la cellule touchée.
  - `GetTileData` lit la donnée de cette même cellule. La fusion ne compare ni l'id de tuile ni `IsBreakable` : une cellule cassable et une cellule non cassable, toutes deux `Blocked`, peuvent partager un rectangle, et `IsBreakable` est lu sur la première seule.
  - L'appelant établi est `ScriptPlayerWeapon.HitWithGrass` (`ScriptPlayerWeapon.cs:54-58`), qui appelle `GetTileData()` puis `RemoveTile()`. Le commentaire du test `TileMapBreakableTileTests.cs:23` parle bien d'un « merged grass rectangle ».
  - Les tests visent tous la première cellule d'herbe (`FirstGrassTileIndex`, `TileMapBreakableTileTests.cs:395-399, 416-419`), c'est-à-dire le cas où le coin haut-gauche est la cellule touchée.
- Hypothèses : une épée qui touche la partie droite d'une touffe d'herbe de plusieurs cellules retire la cellule de gauche. Non observé en jeu.

### D2 — `TileCollisionManager.GetTileData` lit toujours le premier tileset
- Gravité : bloquant (résultat faux sur une carte à plusieurs tilesets)
- Fichier : `CasaEngine/Framework/Assets/TileMap/TileCollisionManager.cs:78`, `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1133-1136, 1159-1177`
- Symbole : `TileCollisionManager.GetTileData`, `TileMapComponent.TileSetData`
- Preuve :
  - `TileCollisionManager.cs:78` : `_tileMapComponent.TileSetData.TryGetTileData(tileId, out var tileData);`.
  - `TileMapComponent.cs:1133-1135` : `if (tileSetIndex == 0) { TileSetData = tileSetData; }`.
  - Le composant lui-même résout la donnée par la source de la cellule : `TryGetTileData(layerData.GetTileSourceIndex(tileIndex), tileId, out tileData)` (ligne 1168).
- Faits :
  - Sur une cellule dont `tile_sources` vaut 1 ou plus, `GetTileData` cherche l'id dans le tileset 0. Il rend la donnée d'une autre tuile qui porte le même id, ou `null`.
  - L'importeur Tiled produit des cartes à plusieurs tilesets (`EditorAssetImportService.cs:177-203, 314-317`).
- Hypothèses : aucune.

### D3 — Une auto-tuile sur une couche à tri dynamique lève une exception à chaque dessin
- Gravité : bloquant (plantage du dessin, levé à chaque frame ; contraire aussi à `AGENTS.md` §9.10, pas d'exception par frame dans un chemin runtime)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:476-479, 657-665, 1196-1203`, `CasaEngine/Framework/Assets/TileMap/AutoTile.cs:151-156`
- Symbole : `TileMapComponent.DrawDynamicSortedLayerTiles`, `AutoTile.GetCurrentSourceRectangle`
- Preuve :
  - `TileMapComponent.cs:665` : `var sourceRectangle = layer.Tiles[tileIndex].GetCurrentSourceRectangle();`.
  - `AutoTile.cs:155` : `throw new NotSupportedException($"{nameof(AutoTile)} does not support {nameof(GetCurrentSourceRectangle)}: ...");`.
- Faits :
  - `CreateRuntimeTile` crée une `AutoTile` sur n'importe quelle couche (1196-1203). La boucle de `DrawDynamicSortedLayerTiles` ne saute que les cellules vides (657).
  - Le chemin du recouvrement trié refuse, lui, les auto-tuiles dès l'ajout (`CreateOverlayTile`, 1266-1267). Le chemin des couches à tri dynamique n'a pas ce garde-fou, ni au chargement ni au dessin.
  - Le commentaire de `AutoTile.cs:154` dit « Not supported as a sorted overlay tile » et ne parle pas des couches à tri dynamique.
- Hypothèses : aucune carte du dépôt ne combine aujourd'hui `depth.sortMode`/`depth.ySort` et une auto-tuile ; ce n'est pas vérifié (le tileset de RPGDemo a une auto-tuile, `tile1.tileset`, mais les `depth.*` de ses couches n'ont pas été lus).

### D4 — L'importeur Tiled donne aux couches un `zOffset` qui atteint 1 dès la onzième couche
- Gravité : majeur (contraire à ADR-0241, E3 : « any `zOffset` of the content being below 1 », ADR au statut `Proposed`)
- Fichier : `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:96, 103, 203, 218`, `CasaEngine/Framework/Rendering/Depth/RenderPassDepthOffset.cs:7-10, 17-27`, `TileMapComponent.cs:1891-1899`
- Symbole : `TiledMapImporter.ImportTmx`, `TiledMapImporter.ImportJson`, `TileMapComponent.GetLayerRenderZOffset`
- Preuve :
  - `TiledMapImporter.cs:96` : `new TiledTileLayer(layerName, layerIndex * 0.1f, ...)` (même formule ligne 203, et lignes 103 et 218 pour les couches d'objets).
  - `RenderPassDepthOffset.cs:9-10` : « a step of 1 between neighbouring passes - well above any per-layer `zOffset` in existing content, which stays below 1 ».
  - `TileMapComponent.cs:1895` : `return RenderPassDepthOffset.DeriveDepthOffset(layerData.Depth.RenderPass) + layerData.zOffset;`.
- Faits :
  - La couche d'indice 10 reçoit `zOffset = 1.0`. Sur une couche qui porte des `depth.*` et reste en chunks, sa profondeur rejoint celle de la passe suivante (par exemple `Ground` -2 + 1 = -1, la valeur de `GroundDetails`).
  - L'importeur ne borne pas le nombre de couches et ne prévient pas.
- Hypothèses : l'effet visible (ordre de dessin inversé entre deux passes) n'est pas observé. Les cartes du portage importées par ce chemin n'ont pas été comptées.

### D5 — `TileMapComponent.Draw` ne dessine pas les composants enfants
- Gravité : question (comme D26 de `retrodoc-review-sprites.md` : aucune spec ni ADR lu ne dit si une carte doit dessiner ses enfants)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:392-400, 346`, `SceneComponent.cs:518-524`
- Symbole : `TileMapComponent.Draw`, `SceneComponent.Draw`
- Preuve :
  - `TileMapComponent.cs:392-400` : `if (SkipMainPassDraw) { return; } DrawTileMap();`, sans `base.Draw`. `rg -n "base\.Draw"` sur le fichier ne renvoie rien.
  - `SceneComponent.cs:520-523` : `for (int i = 0; i < Children.Count; i++) { Children[i].Draw(elapsedTime); }`.
- Faits :
  - Le point « Vu en passant » de `retrodoc-review-sprites.md` (ligne 724) est confirmé pour S17. Le mécanisme est décrit par D26 de cet audit et par `retrodoc-review-world-and-entities.md:202`, qui ne sont pas réécrits ici.
  - `Update`, lui, appelle `base.Update(elapsedTime)` (ligne 346) : les enfants sont mis à jour mais pas dessinés.
  - `World.cs:445` (cité par `retrodoc-review-world-and-entities.md:323`) dit que le portage place la carte en composant racine. Une carte racine qui porte des enfants les cacherait donc.
- Hypothèses : aucune.

### D6 — Les drapeaux de rotation diagonale et hexagonale sont importés et enregistrés mais jamais rendus
- Gravité : mineur (l'importeur prévient une fois par couche)
- Fichier : `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:952-956, 985-993`, `TileMapComponent.cs:1779-1787, 691-705`, `StaticTile.cs:74-88`, `AnimatedTile.cs:116-130`, `TileMapEditorPanel.cs:1006-1020`
- Symbole : `TiledMapImporter.GetTileCellFlags`, `TileMapComponent.AddStaticTileQuad`, les quatre `GetSpriteEffects`
- Preuve :
  - `TiledMapImporter.cs:987` : `flags |= TileCellFlags.FlipDiagonal;` ; ligne 954 : « horizontal and vertical static-tile flips are rendered, diagonal rotation remains limited ».
  - Les chemins de dessin ne testent que `FlipHorizontal` et `FlipVertical` (`TileMapComponent.cs:1779, 1784`, `StaticTile.cs:77, 82`).
- Faits : une tuile tournée de 90° dans Tiled est rendue sans rotation, ou seulement retournée. `HexagonalRotation` n'est lu par aucun chemin de dessin (recherche `rg` sur le périmètre).
- Hypothèses : aucune.

### D7 — Une collision de tuile non rectangulaire devient une boîte de la taille de la tuile, sans message
- Gravité : mineur (`AGENTS.md` §9.7, signaler les données invalides avec du contexte)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1579-1592`
- Symbole : `TileMapComponent.RebuildCollisionChunkForType`
- Preuve : `if (tileData.CollisionShape?.Shape is ShapeRectangle) { ...CreateCollisionObject(...) } else { solidCells[x + y * tileBounds.Width] = true; }`.
- Faits :
  - Une `CollisionShape` cercle d'un `.tileset` est traitée comme une tuile pleine et fusionnée avec ses voisines.
  - L'éditeur affiche de même une case pleine pour une forme non rectangulaire (`TileMapEditorPanel.cs:701-713`), donc rien ne signale l'écart.
- Hypothèses : aucune.

### D8 — Les collisions de tuile ignorent le profil et la rotation de leur `Collision2d`
- Gravité : question (le commentaire de l'importeur annonce ce choix, mais aucun ADR lu ne le fixe)
- Fichier : `TileMapComponent.cs:1311-1324, 1370-1383, 1335-1344`, `CasaEngine.EditorServices/EditorAssetImportService.cs:286-292`, `CasaEngine/Framework/Assets/Sprites/Collision2d.cs:16, 19, 29-30`
- Symbole : `TileMapComponent.CreateCollisionObject` (les deux surcharges), `ComputeTileCollisionWorldPosition`
- Preuve :
  - `EditorAssetImportService.cs:288` : « The tile runtime picks its own profile from the tile collision type. », puis `ProfileName = string.Empty`.
  - `TileMapComponent.cs:1321` : `new PhysicsDefinition { Friction = 0f }` ; ligne 1315 : `ProfileName = CollisionProfileNames.Trigger`.
  - `Collision2d.cs:29-30` lit `orientation` et `collision_profile`, que `TileMapComponent` ne lit jamais (`rg "ProfileName|Rotation"` sur le fichier).
- Faits :
  - D27 de `retrodoc-review-sprites.md` (profil inconnu qui lève une exception) ne s'applique donc pas à S17 : les tuiles ne passent jamais le nom de profil de leur volume.
  - En contrepartie, un `collision_profile` ou une `orientation` écrit dans un `.tileset` est sans effet, sans message.
- Hypothèses : aucune.

### D9 — Les corps de collision ne suivent pas un déplacement de la carte
- Gravité : question (une carte est d'ordinaire immobile ; aucun document lu ne le dit)
- Fichier : `TileMapComponent.cs:1298-1305, 1362-1364, 295-303`
- Symbole : `TileMapComponent.CreateCollisionObject`, `OnEnable`
- Preuve : la position du corps est calculée une fois, à la création, depuis `WorldMatrixWithScale` et `WorldMatrixNoScale` (1298-1305).
- Faits : les corps ne sont recréés que par `OnEnable` (301), `SetTileReference` (956) et `InitializeWithWorld` (276). Le fichier, lu en entier, ne surcharge aucune réaction à un changement de transform.
- Hypothèses : une carte déplacée en jeu garde ses collisions à l'ancienne place. Le mécanisme de notification de transform de `SceneComponent` n'a pas été lu.

### D10 — Des réglages lus et sauvegardés n'ont aucun consommateur dans le dépôt
- Gravité : question (un projet consommateur hors du dépôt peut les lire)
- Fichier : `TileMapDepthSettings.cs:55, 61, 73, 120, 123`, `TileMapObjectLayerData.cs:12, 19, 41, 53`, `AnimatedTileData.cs:9, 19`, `AutoTileData.cs:9, 18`, `TileMapComponent.cs:721-733`
- Symbole : `TileMapDepthSettings.SortAnchor`, `SpawnAsEntity`, `EmitsSortableObjects`, `TileMapObjectLayerData.Depth`, `TileMapObjectData.Depth`, `AnimatedTileData.Animation2dId`, `AutoTileData.AutoTileIndex`
- Preuve :
  - `rg "Animation2dId|AutoTileIndex|SpawnAsEntity|EmitsSortableObjects|SortAnchor\b"` hors tests ne trouve que les déclarations, les `Load` et `EditorAssetJsonSerializer.cs:916, 933-935`.
  - `BuildDynamicSortedTileKey` (721-733) passe `RenderPass`, `SortingLayer`, `OrderInLayer`, `Elevation`, `LocalSortOffset`, mais pas `SortAnchor`.
- Faits : `depth.sortAnchor`, `depth.spawnAsEntity`, les `depth.*` des couches d'objets, `animation_2d_id` et `auto_tile_index` sont reconnus, chargés et pour certains sauvegardés, sans effet dans le moteur. ADR-0241 E5 dit que le trio `sortAnchor*` est « recognized but not validated in value ».
- Hypothèses : le portage d'Alundra lit peut-être les couches d'objets et `SpawnAsEntity` ; rien dans le dépôt ne le montre.

### D11 — Code mort dans le périmètre
- Gravité : mineur
- Fichier : `AutoTileSetData.cs`, `AutoTileTileSetData.cs`, `AutoTile.cs:37, 62-65`, `TileMapLayer.cs:8`, `TileMapChunk.cs:49`, `TileMapLayerData.cs:172-185`, `TileMapComponent.cs:138, 152, 236, 1126, 1156, 1406-1407`, `TileCollisionManager.cs:25`
- Symbole : `AutoTileSetData`, `AutoTileTileSetData`, `AutoTile.Hidden`, `AutoTile.RemovedTileFromLayer`, `TileMapLayer.CollisionObjects`, `TileMapChunk.ContainsAnimatedTiles`, `TileMapLayerData.IsInside/GetTileIndex`, `TileMapComponent._tileSetTexture`, `PhysicsType`
- Preuve :
  - `rg "RemovedTileFromLayer|AutoTileSetData|AutoTileTileSetData"` ne trouve que les déclarations.
  - `TileMapLayer.CollisionObjects` ne reçoit que `null` (`TileMapComponent.cs:271, 1407`) ; `RemoveCollisionObject(null)` sort aussitôt (2115-2117).
  - `_tileSetTexture` est écrit (236, 1126, 1156) et jamais lu ; `ContainsAnimatedTiles` n'est ni écrit ni lu ailleurs (`rg`).
  - `PhysicsType { get; }` n'est jamais assigné (`TileMapComponent.cs:152`, `TileCollisionManager.cs:25`).
- Faits : voir la preuve. `TileMapLayerData.GetTileIndex(x, y, w, h)` n'a pas d'appelant externe (`rg`).
- Hypothèses : aucune.

### D12 — Des erreurs de données de tileset sortent sans contexte, ou pas du tout
- Gravité : mineur (`AGENTS.md` §9.7 et §9.10)
- Fichier : `TileSetData.cs:72, 86`, `TileData.cs:32-33`, `AutoTileData.cs:20-25`, `AnimatedTile.cs:32-34`
- Symbole : `TileSetData.Load`, `TileSetData.AddTile`, `TileData.Load`, `AutoTileData.Load`, constructeur `AnimatedTile`
- Preuve :
  - `TileSetData.cs:72` : `default: throw new Exception($"TileSetData.Load() : TileSetData, tile type {type} not supported");` (type générique, sans nom de tileset).
  - `TileSetData.cs:86` : `_tileById.Add(tileData.Id, tileData);` lève l'exception du dictionnaire sur un id en double, sans nommer le tileset.
  - `TileData.cs:33` : `if (collisionNode.ToString() != "null")` : une clé `collision` absente donne `null.ToString()`.
  - `AutoTileData.cs:23` : `Locations[index] = ...` sur un tableau de 6 : une septième entrée lève `IndexOutOfRangeException`, moins de six laisse des rectangles vides sans message.
  - `AnimatedTile.cs:32-34` : un `tile_id` de frame inconnu retombe sur `tileData.Location` sans message.
- Faits : voir la preuve. `retrodoc-review-assets.md:372` note l'aller-retour `"null"` de `collision` sans en faire un défaut.
- Hypothèses : aucune.

### D13 — `ChunkTileSize` n'a pas de borne haute alors que les index du chunk sont sur 16 bits
- Gravité : mineur (seuls les tests changent la valeur)
- Fichier : `TileMapComponent.cs:187-199, 1796-1801`, `TileMapChunk.cs:187, 258`
- Symbole : `TileMapComponent.ChunkTileSize`, `AddStaticTileQuad`, `TileMapStaticChunkBatch.UploadStaticGeometry`
- Preuve : le setter ne refuse que `value <= 0` (192) ; `indices[indexCount++] = (short)baseVertex;` (1796) ; `new IndexBuffer(graphicsDevice, typeof(short), ...)` (`TileMapChunk.cs:258`).
- Faits : un chunk de N x N tuiles a 4N² sommets. À partir de N = 128, 65 536 sommets ne tiennent plus dans un index de 16 bits.
- Hypothèses : le GPU lit les index 16 bits comme non signés, ce qui place la limite à 65 535 et non à 32 767 ; non vérifié dans MonoGame.

### D14 — L'importeur Tiled ignore des couches sans prévenir et valide peu ses entrées
- Gravité : mineur (`AGENTS.md` §9.7, valider et signaler avec du contexte)
- Fichier : `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:66-69, 83, 101, 188-192, 215-220, 577-585, 638-646, 922, 1119`
- Symbole : `ImportTmx`, `ImportJson`, `ReadTileAnimations`, `ReadTileAnimationsJson`, `ReadLayerTilesJson`, `ReadOptionalInt(JObject, ...)`
- Preuve :
  - `ImportTmx` ne parcourt que `mapElement.Elements("layer")` (83) et `Elements("objectgroup")` (101), enfants directs de `<map>`. `ImportJson` saute en silence tout type autre que `tilelayer` (189-192) et `objectgroup` (216).
  - `ReadRequiredInt(mapElement, "width")` (66) accepte 0 ou un négatif.
  - Le `tileid` d'une frame d'animation (577, 638) n'est pas comparé à `tilecount`.
  - `data[index]!.Value<long>()` (922) et `token.Value<int>()` (1119) lèvent l'exception de Newtonsoft sur une valeur non entière ou hors plage, sans nom de couche ni de propriété.
- Faits :
  - Les couches d'un groupe Tiled et les couches d'image disparaissent de l'import sans avertissement, alors que l'importeur a une liste `Warnings`.
  - Une carte de taille nulle s'importe ; l'erreur sort seulement au chargement, par `TileMapData.Validate` (`TileMapData.cs:131-134`).
  - Le parsing est par ailleurs déterministe et d'ordre stable : listes dans l'ordre du fichier, tilesets dans l'ordre de déclaration, premier tileset dont la plage contient le gid (958-967), `CultureInfo.InvariantCulture` partout.
- Hypothèses : aucune.

### D15 — Le format XML de Tiled exige un attribut `gid` sur chaque `<tile>`
- Gravité : question (la convention de Tiled sur les cellules vides n'a pas été lue dans sa documentation)
- Fichier : `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs:876-884`
- Symbole : `TiledMapImporter.ReadLayerTiles`
- Preuve : `ConvertGid(ParseGid(ReadRequiredString(tileElement, "gid")), ...)` (880) ; `ReadRequiredString` lève `InvalidDataException` si l'attribut manque (1018-1021).
- Faits : aucun test du dépôt n'importe une couche sans `encoding` (`rg "encoding=" CasaEngine.Tests` ne trouve que `csv`).
- Hypothèses : Tiled écrirait les cellules vides en `<tile/>`, sans `gid` ; une telle carte ne s'importerait pas. À vérifier dans la documentation de Tiled.

### D16 — L'aperçu de l'éditeur ne rend pas la carte comme le runtime
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/TileMapEditorPanel.cs:629-656, 770-773`, `TileMapDepthSettings.cs:65`
- Symbole : `TileMapEditorPanel.DrawTileLayers`, `TryGetTileRenderData`
- Preuve :
  - `TileMapEditorPanel.cs:772` : `sourceRectangle = autoTileData.Locations[0];`.
  - `DrawTileLayers` ne teste que `IsLayerVisible(layerIndex)` (631) ; le runtime saute les couches `CollisionOnly` et `ObjectSource` (`ShouldRenderTiles`, `TileMapDepthSettings.cs:65`, `TileMapComponent.cs:467`).
- Faits : l'éditeur montre une auto-tuile par son premier rectangle, sans les quatre quarts que compose `AutoTile`. Il dessine les couches de collision seule que le jeu ne dessine pas. L'ordre suit l'index des couches, sans la profondeur de passe de `GetLayerRenderZOffset`.
- Hypothèses : aucune.

### D17 — Le document de carte se redessine à chaque frame dès qu'une cellule est animée
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/TileMapEditorPanel.cs:290-296, 553-564, 277-280`
- Symbole : `TileMapEditorPanel.DrawViewport`, `HasAnimatedCells`
- Preuve : `if (!_needsRender && !HasAnimatedCells()) { ...; return; } RenderTileMap();`.
- Faits :
  - `Update` lève déjà `_needsRender` quand une frame change (277-280). Le second test rend donc toute la carte à chaque frame, même entre deux changements de frame.
  - `HasAnimatedCells` parcourt tout le tableau `couches x cellules` à chaque appel (555-561).
- Hypothèses : aucune.

### D18 — La copie d'un `TileMapComponent` partage la `TileMapData` de l'original
- Gravité : question (la copie est remplacée à `InitializeWithWorld` quand `TileMapDataAssetId` est renseigné)
- Fichier : `TileMapComponent.cs:206-212, 238-248`, `TileMapData.cs:14-28`
- Symbole : constructeur de copie `TileMapComponent(TileMapComponent)`, `Clone`
- Preuve : `TileMapData = other.TileMapData; TileSetData = other.TileSetData;` (208-209).
- Faits : pour un composant sans id d'asset, l'original et sa copie écrivent dans la même `TileMapData`, ce que `CreateWorldWorkingCopy` veut justement éviter (`TileMapData.cs:14-22`).
- Hypothèses : les composants sans id d'asset ne viennent que des tests et des démos ; les appelants de `Clone` n'ont pas été lus.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg -i "psx|playstation|alundra|decomp|original|binary|port\b"` sur tout le périmètre : seules `TileMapData.cs:18` (« The Alundra port moves wall and floor tiles out of the base layers ») et `TileMapComponent.cs:55` (« as they are in the original renderer ») sortent. La première décrit une copie de travail par monde, qui n'imite aucun matériel.

Aucune feature du périmètre n'avance par frame :
- `AnimatedTile.Update` ajoute `elapsedTime * 1000f` et compare à des durées en millisecondes (`AnimatedTile.cs:31, 47-56`, `AnimatedTileFrameData.cs:9, 14` : `duration_ms`).
- L'aperçu de l'éditeur fait de même avec `gameTime.ElapsedGameTime.TotalSeconds` (`TileMapEditorPanel.cs:51-63, 267`).
- `AutoTile.Update` ne dépend pas du temps : il recalcule le masque des voisins, seulement pour les tuiles marquées sales (`TileMapComponent.cs:332-342`).

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Phase d'animation partagée entre les tuiles d'une même référence dans le recouvrement trié
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:45-60, 96-122, 989-1018`
- Symboles : `SortedOverlayTile.Tile`, `_overlayTileCache`, `CachedOverlayTile`, `AddSortedOverlayTile`
- Preuve : `TileMapComponent.cs:52-55` : « every live entry with the same TileReference holds the very same instance ... what keeps sibling entries of one reference in phase with each other, as they are in the original renderer ».
- Ce que la feature reproduit : toutes les tuiles animées d'une même référence avancent ensemble, et gardent leur phase quand le recouvrement est reconstruit.
- Pourquoi c'est un soupçon : « the original renderer » renvoie au moteur d'origine d'un jeu porté, sans nommer la PSX ni le jeu. Le partage de phase est un comportement de rendu du jeu d'origine, pas du matériel. La feature avance avec le temps écoulé, donc la règle « tout avance avec le temps écoulé » est respectée.
- Systèmes qui en dépendent : S17 seul (appelants de `AddSortedOverlayTile` : les tests, et selon la doc de la méthode, un proxy de monde du jeu).
- Piste : demander à l'auteur si « original renderer » désigne Alundra, et si c'est une fidélité au jeu à classer avec les imitations.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Avance des frames d'une tuile animée écrite deux fois
- Fichiers et symboles : A = `AnimatedTile.Update` (`AnimatedTile.cs:40-57`) ; B = `TileMapEditorPanel.AnimatedCellState.Update` / `ResolveCurrentSourceRectangle` (`TileMapEditorPanel.cs:44-90`).
- Preuve : A : `_elapsedFrameMilliseconds += elapsedTime * 1000f; while (_elapsedFrameMilliseconds >= _frameDurations[_currentFrameIndex])` ; B : `_elapsedMilliseconds += elapsedSeconds * 1000f; while (_elapsedMilliseconds >= GetCurrentDuration())`. Les deux retombent sur `Location` quand le `tile_id` de frame est inconnu (`AnimatedTile.cs:32-34`, `TileMapEditorPanel.cs:87-89`).
- Ce qu'ils font en commun : durées en millisecondes bornées à 1, avance en boucle, résolution du rectangle par `TryGetTileSourceRectangle`.
- Qui appelle A : `TileMapComponent.Update` (328). Qui appelle B : `TileMapEditorPanel.Update` (271).
- Systèmes qui en dépendent : S17 (runtime et éditeur).
- Piste : l'éditeur pourrait instancier des `AnimatedTile` sans renderer, comme le fait déjà `CreateOverlayTile` (1270-1274).

### X2 — Conversion des drapeaux de cellule en `SpriteEffects` écrite quatre fois
- Fichiers et symboles : `StaticTile.GetSpriteEffects` (`StaticTile.cs:74-88`), `AnimatedTile.GetSpriteEffects` (`AnimatedTile.cs:116-130`), `TileMapComponent.GetTileSpriteEffects` (`TileMapComponent.cs:691-705`), `TileMapEditorPanel.GetSpriteEffects` (`TileMapEditorPanel.cs:1006-1020`).
- Preuve : les quatre corps sont identiques (`FlipHorizontal` vers `FlipHorizontally`, `FlipVertical` vers `FlipVertically`). Le commentaire de `TileMapComponent.cs:688-690` le dit : « Same flags-to-effects mapping StaticTile/AnimatedTile use ».
- Ce qu'ils font en commun : voir la preuve. `AddStaticTileQuad` fait la même chose en permutant les UV (1779-1787).
- Qui appelle : les `Draw` de `StaticTile` et `AnimatedTile`, `DrawDynamicSortedLayerTiles` (682), `DrawTileLayers` de l'éditeur (654).
- Systèmes qui en dépendent : S17.
- Piste : une méthode statique sur `TileCellFlags`. Lié à D6 (le diagonal manque aux cinq endroits).

### X3 — Création d'un corps de tuile écrite deux fois
- Fichiers et symboles : A = `CreateCollisionObject(int, Rectangle, TileCollisionType)` (`TileMapComponent.cs:1288-1329`) ; B = `CreateCollisionObject(int, int, int, Collision2d, TileCollisionType)` (`TileMapComponent.cs:1346-1388`).
- Preuve : lignes 1310-1328 et 1369-1387 identiques, commentaire « A trigger tile is a static sensor » compris.
- Ce qu'ils font en commun : choisir capteur ou statique selon `TileCollisionType`, appeler `AddStaticObject`, enregistrer le corps et son `TileCollisionManager`.
- Qui appelle A : `RebuildCollisionChunkForType` (1600, rectangles fusionnés). Qui appelle B : `RebuildCollisionChunkForType` (1583, volume propre de la tuile).
- Systèmes qui en dépendent : S17, S05 (physique).
- Piste : un seul helper qui reçoit la position et la taille.

### X4 — Lecture TMX et lecture JSON écrites en parallèle dans l'importeur
- Fichiers et symboles : `ImportTmx` / `ImportJson` (`TiledMapImporter.cs:46-113` / `140-229`), `ReadTilesetReference` / `ReadTilesetJsonObject` (256-324 / 414-469), `ReadTileAnimations` / `ReadTileAnimationsJson` (562-595 / 597-656), `ReadTileCollisionShapes` / `ReadTileCollisionShapesJson` (734-781 / 783-843), `ReadObjectLayer` / `ReadObjectLayerJson` (658-675 / 677-704), `ReadLayerTiles` / `ReadLayerTilesJson` (845-897 / 899-940).
- Preuve : le calcul de `columns` et `tileCount` est le même aux lignes 290-303 et 435-448 ; les messages d'avertissement sont identiques (581 et 642, 754 et 816, 767 et 829).
- Ce qu'ils font en commun : toute la validation et la construction du modèle d'import ; seule la lecture des attributs diffère.
- Qui appelle : `Import` (`.tmx`) pour les uns, `ImportTmj` et `ImportJson` (ADR-0085) pour les autres.
- Systèmes qui en dépendent : S17, S09 (import d'assets).
- Piste : séparer la lecture du format de la construction du modèle. Une divergence future entre les deux est le risque.

### X5 — Chargement des tilesets et de leurs textures écrit deux fois
- Fichiers et symboles : A = `TileMapComponent.LoadTileSets` (`TileMapComponent.cs:1122-1157`) ; B = `TileMapEditorPanel.LoadTileSets` (`TileMapEditorPanel.cs:460-484`).
- Preuve : les deux font `Acquire<TileSetData>` puis `Acquire<Texture>(tileSetData.SpriteSheetAssetId)` et `texture.Load(...)`.
- Divergence : A refuse des tailles de tuile différentes (1137-1140) ; B ne le fait pas mais refuse une texture sans ressource (476-479), ce que A ne fait pas.
- Qui appelle A : `InitializeWithWorld` (256). Qui appelle B : `TileMapEditorPanel.LoadAsset` (247).
- Systèmes qui en dépendent : S17 (runtime et éditeur).
- Piste : un helper commun qui porte les deux contrôles.

### X6 — Index de cellule calculé par deux types
- Fichiers et symboles : A = `TileMapData.IsInside` / `GetTileIndex` (`TileMapData.cs:69-82`) ; B = `TileMapLayerData.IsInside` / `GetTileIndex(x, y, mapWidth, mapHeight)` (`TileMapLayerData.cs:172-185`).
- Preuve : même formule `x + y * width`, même message d'exception.
- Qui appelle A : `TileMapComponent` (908, 932, 1181, 1462, 1467, 1489, 1520) et `TileMapData` lui-même. Qui appelle B : personne hors de `TileMapLayerData` (`rg`).
- Systèmes qui en dépendent : S17.
- Piste : B est mort (D11).

Le doublon « coordonnée de tri 2D recopiée dans `TileMapComponent` » est déjà consigné par X5 de `retrodoc-review-sprites.md`, avec sa divergence sur `DepthSortMode2D.None`. Relu ici (`TileMapComponent.cs:735-748`), il n'est pas réécrit.

### 3.2 Candidats

### C1 — Deux calculs de plage de tuiles visibles
- Fichiers et symboles : A = `TileMapComponent.TryGetVisibleTileRange` (`TileMapComponent.cs:1823-1877`) ; B = `TileMapEditorPanel.GetVisibleTileRange` (`TileMapEditorPanel.cs:803-824`).
- Preuve : les deux bornent une plage de tuiles avec une marge de 1 de chaque côté (`- 1` / `+ 1`, lignes 1858-1861 et 820-823) puis la ramènent dans la carte par `Math.Clamp`.
- Ce qu'ils font en commun : le découpage de la carte à la vue.
- Différence : A part du frustum coupé par une tranche de Z, en Y vers le haut ; B part d'une vue 2D écran, en Y vers le bas.
- Qui appelle A : `DrawTileMap` (450). Qui appelle B : `DrawTileLayers` et `DrawCollisionOverlay` de l'éditeur.
- Systèmes qui en dépendent : S17.
- Piste : la partie « rectangle monde vers plage de tuiles » pourrait être commune ; à trancher par l'auteur.

### C2 — Deux structures de tileset
- Fichiers et symboles : A = `TileSetData` (`TileSetData.cs`) ; B = `AutoTileSetData` et `AutoTileTileSetData` (`AutoTileSetData.cs`, `AutoTileTileSetData.cs`).
- Preuve : B porte une liste de `TileData` et une recherche par id (`AutoTileTileSetData.cs:6-18`), comme A (`TileSetData.cs:13-28`).
- Qui appelle A : `TileMapComponent`, l'éditeur, l'importeur. Qui appelle B : personne (`rg`).
- Systèmes qui en dépendent : S17.
- Piste : B semble un reste d'un ancien format d'auto-tuiles (D11).

## 4. Réponses aux points de la fiche S17

1. Périmètre (26 fichiers dans `TileMap/`) : confirmé, 26 fichiers lus en entier.
2. Types d'entrée : tous confirmés. `TileCollisionManager : ICollideableComponent` est bien à la ligne 8, et `TileMapComponent` à la ligne 24, avec en plus `IConditionalEntityUpdateSource`. `TileMapChunk.cs` contient bien `TileMapChunk` et `TileMapStaticChunkBatch` (lignes 6 et 184).
3. `TileMapSurfaceComponent` « porte Component dans son nom sans dériver d'un composant » : confirmé (`TileMapSurfaceComponent.cs:28`, `sealed class TileMapSurfaceComponent : IDisposable`). ADR-0011 le décrit comme objet possédé, enregistré par `World.RegisterTileMapSurface`. Voir la partie 5.
4. Refus de l'importeur : confirmés aux lignes 35, 58, 63, 89, 244, 282, 856, 888, 910 (`NotSupportedException`). Il y en a deux autres : 198 (taille de couche JSON) et 914 (données JSON qui ne sont pas un tableau). Les tailles de tileset différentes sont refusées aussi (278, 385, 425).
5. Outil d'éditeur : libellés « Collisions » (`TileMapEditorPanel.cs:183`) et « No TileMap layer selected. » (`TileMapInspectorPanel.cs:142`) confirmés. Ouverture `TryOpenTileMapAsset` (`GameEditor.cs:6455`) et route (5412) confirmées.
   - Undo/redo : sans objet. Le document est en lecture seule : « Nothing is edited from here, so nothing is written to the history » (`TileMapInspectorPanel.cs:14`), et `TileMapEditorPanel` n'expose ni ne modifie aucune cellule (lu en entier).
   - Sauvegarde : sans objet pour la même raison. L'absence de `SaveDirtyTileMap...` n'est pas un défaut.
   - Raccourcis : aucun. Le panneau n'abonne que la souris (glisser, molette, `TileMapEditorPanel.cs:201-204`). Le panneau « Toolbox » de la carte est vide (`GameEditor.cs:2311-2318`).
6. Démos et tests : les trois démos existent (`CasaEngine.Demos/Demos/TileMapDemo.cs`, `TileMap3dDemo.cs`, `TileMapSurfaceScreenDemo.cs`). Le dossier de tests compte 16 fichiers. Correction : les `Projects/RPGDemo/TileSets/*.json` (baton, octopus, player, rock) ne sont pas des tilesets du moteur mais des descriptions d'armes et de personnages (`baton.json` : `"weapon": { "tile_set": "Epee_en_bois.png", ...`). Les assets de carte de RPGDemo sont `Projects/RPGDemo/Maps/map_1_1.tileMap` et `Maps/tile1.tileset` (96 tuiles statiques, 1 auto-tuile, 17 `Blocked`, 1 `NoContactResponse`, 1 cassable).
7. `AutoTile.cs:155` (`GetCurrentSourceRectangle` non supporté, « volontaire ») : confirmé, mais le cas est atteignable par une couche à tri dynamique. Voir D3.
8. `NotSupportedException` de l'importeur (« délibérées ») : confirmé. L'importeur reste partiel sur d'autres points qui ne lèvent pas d'exception (D6, D14, D15).
9. « Mentions PSX ou décompilation établies : rien » : confirmé pour le matériel. Deux mentions d'un projet porté sont relevées : `TileMapData.cs:18` (Alundra, sans imitation) et `TileMapComponent.cs:55` (H1).
10. Soupçon `AnimatedTile.cs:11`, `_frameDurations` en entiers : écarté. Ce sont des millisecondes (`AnimatedTileFrameData.DurationMilliseconds`, clé `duration_ms`), avancées par le temps écoulé (`AnimatedTile.cs:47-56`). La règle « tout avance avec le temps écoulé » est respectée.
11. Doublon candidat « `TileMapData` avec `TileSetData`, et `TileMapLayerData` avec `TileData` » : écarté. Ce ne sont pas des types homonymes, et chacun a un rôle distinct (carte, tileset, couche, tuile). Les paires données/runtime réelles sont `TileMapLayerData`/`TileMapLayer` et `TileData`/`Tile` ; elles séparent la donnée sérialisée de l'état d'exécution, sans doublon de traitement. Les vrais doublons sont X1 à X6.
12. Limites de lecture de la fiche (« types lus par déclaration », « rôle exact de `TileMapComponent` non lu », « types écrits par l'importeur non vérifiés ») : levées. `TileMapComponent` est lu en entier. L'importeur écrit un `.tileset` par tileset Tiled (tuiles `StaticTileData` ou `AnimatedTileData`, jamais `AutoTileData`) et un `.tileMap` (`EditorAssetImportService.cs:177-210, 228-334`).
13. Consigne, « Vu en passant » de `retrodoc-review-sprites.md` (`TileMapComponent.Draw` sans `base.Draw`) : confirmé, voir D5.
14. Consigne, D27 de `retrodoc-review-sprites.md` (profil de collision inconnu) : écarté pour S17. Les tuiles ne transmettent jamais le nom de profil de leur volume : voir D8.
15. Consigne, tuiles animées au temps écoulé : confirmé (partie 2.1).
16. Consigne, importeur déterministe et d'ordre stable : confirmé (D14, Faits). La validation des entrées est incomplète (D14, D15).

## 5. Rattachements (P21)

- `RenderPassDepthOffset` (`CasaEngine/Framework/Rendering/Depth/`) : son seul consommateur est `TileMapComponent.GetLayerRenderZOffset` (`rg -l RenderPassDepthOffset`). Le rattachement à S17 proposé par `retrodoc-review-sprites.md` (partie 5) est confirmé. Correction : `TileMapDepthSettings` ne l'utilise pas ; il n'utilise que `RenderPass2D` et `DepthSortMode2D`.
- `TileCollisionManager` (`Assets/TileMap/`) : ce n'est pas une donnée d'asset mais le collisionneur runtime de chaque corps de tuile (`ICollideableComponent`, créé par `TileMapComponent.cs:1308, 1367`). Il irait mieux à côté de `TileMapComponent`, dans `Scene/Entities/Components/`, ou sous la physique (S05). Même remarque pour `TileMapLayer`, `TileMapChunk` et `TileMapCollisionChunk`, qui sont de l'état d'exécution rangé dans `Assets/`.
- `TileMapSurfaceComponent` (`Rendering/`) : appartient bien à S17 (il ne sert qu'à `TileMapComponent`). Son nom en « Component » prête à confusion (point 3 de la partie 4).
- `NavigationGrid2D` (IA) lit `TileMapData` et les propriétés `navigation.*` des tuiles (ADR-0023) : c'est un consommateur de S17, à garder dans son système.

## 6. Limites de lecture

- `GameEditor.cs` n'est lu qu'aux lignes citées. `World.cs` (enregistrement des surfaces, `World.cs:445`) et `RenderPipeline.cs` (appel de `DrawTileMapSurfacesToTextures`) ne sont pas lus.
- `SpriteRendererComponent.DrawStaticBatch` et `DrawSprite` ne sont pas relus ; la restauration d'état de `DrawStaticBatch` est consignée par D23 de `retrodoc-review-sprites.md`.
- `AssetContentManager.LoadNew` n'est pas lu : je ne sais pas si un tileset ou une texture absent lève une exception avec contexte ou rend `null`, d'où l'absence d'entrée sur `LoadTileSets` (`TileMapComponent.cs:1130-1148`).
- Le mécanisme de notification de transform de `SceneComponent` n'est pas lu (D9).
- Les démos et les tests ne sont lus qu'aux lignes citées, comme preuve d'usage. Les `depth.*` des couches de `map_1_1.tileMap` ne sont pas lus (D3).
- La documentation de Tiled n'est pas lue (D15) ; le comportement des index 16 bits de MonoGame n'est pas vérifié (D13).
- Les appelants sont cherchés par `rg` ; CodeGraph et Serena n'ont pas servi. L'absence d'un appelant dans `rg` (D10, D11, X6, C2) n'est pas une preuve absolue, notamment pour un projet consommateur hors du dépôt.
- Chemins chauds (`AGENTS.md` §9.3) : `DrawTileMap`, `DrawDynamicSortedLayerTiles`, `DrawSortedOverlayTiles`, `TryDrawStaticChunkBatch` et `Update` ont été relus sans trouver d'allocation par frame (boucles `for`, structs, avertissements journalisés une seule fois). Seul D3 lève par frame.

## 7. Décompte

- Défauts (D) : 18 (3 bloquants, 1 majeur, 8 mineurs, 6 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 6
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D19 à D23) : 5 (4 mineurs, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.32), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `3488c77ec`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Précision de l'audit : D23 a été trouvé pendant la tâche 4.52 (documents du shell de l'éditeur), par la seconde passe du vérificateur sur `docs/editor/editor-message-boxes.md`, et sa preuve a été relue dans le code à `0d0ff91b6`.

### D19 — Changer `ChunkTileSize` après l'initialisation désaligne le marquage des chunks
- Gravité : mineur (le setter est public, mais seuls les tests changent la valeur, D13)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:187-199, 275, 1420-1422, 1500-1502, 1531-1533`
- Symbole : `TileMapComponent.ChunkTileSize`, `BuildChunks`, `MarkChunkDirty`, `RebuildCollisionChunkForTile`
- Preuve : le setter ne fait que `_chunkTileSize = value;` (197). `BuildChunks` n'est appelé que depuis `InitializeWithWorld` (275) et fige `layer.ChunkColumns` (1421). `MarkChunkDirty` et `RebuildCollisionChunkForTile` calculent `x / ChunkTileSize + (y / ChunkTileSize) * layer.ChunkColumns` (1500-1502, 1531-1533), donc la nouvelle taille avec l'ancien nombre de colonnes.
- Faits : après un changement de taille, une mutation (`SetTileReference`, `RemoveTile`) marque le mauvais chunk visuel, ou aucun quand l'indice sort de la liste. Elle reconstruit aussi le mauvais chunk de collision, ou aucun. Le lot statique du chunk réel n'est pas reconstruit, et ses corps restent ceux d'avant la mutation. Un nouvel `InitializeWithWorld` remet tout en ordre.
- Hypothèses : une tuile retirée reste dessinée et garde sa collision. Non observé.

### D20 — Une auto-tuile ignore les drapeaux de retournement de sa cellule
- Gravité : mineur (l'importeur Tiled ne produit jamais d'auto-tuile, le cas ne vient que d'un `.tileset` ou d'un `SetTileFlags` écrit à la main)
- Fichier : `CasaEngine/Framework/Assets/TileMap/Tile.cs:39-42`, `CasaEngine/Framework/Assets/TileMap/AutoTile.cs:108-149`
- Symbole : `Tile.Draw(float, float, float, Vector2, TileCellFlags)`, `AutoTile.Draw`
- Preuve : `Tile.cs:41` : `Draw(x, y, z, scale);`, les drapeaux sont perdus. `AutoTile` ne surcharge pas cette méthode, et sa surcharge à matrice monde passe `SpriteEffects.None` (`AutoTile.cs:145`).
- Faits : `TileMapComponent.cs:530-531` passe les drapeaux de la cellule à `Tile.Draw`. Une auto-tuile retournée est pourtant dessinée sans retournement, sans message. D6 ne vise que le diagonal et l'hexagonal.
- Hypothèses : il n'est pas établi que le retournement d'une auto-tuile soit voulu. À confirmer par l'auteur.

### D21 — Correction de D13 : 128 cellules par côté tiennent dans les index 16 bits
- Gravité : question (le sens dans lequel MonoGame lit les index n'est pas prouvé dans le dépôt)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:1763-1801`, `CasaEngine/Framework/Assets/TileMap/TileMapChunk.cs:187, 258`, `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs:537`
- Symbole : `AddStaticTileQuad`, `TileMapStaticChunkBatch.UploadStaticGeometry`
- Preuve : quatre sommets par tuile ; `indices[...] = (short)(baseVertex + k)` (1796-1801) ; `new IndexBuffer(graphicsDevice, typeof(short), ...)` (258) ; tracé en `PrimitiveType.TriangleList` (537).
- Faits :
  - Un chunk de N x N tuiles d'un seul tileset a 4N² sommets, d'indice maximal 4N² − 1.
  - Pour N = 128 : 65 536 sommets, indice maximal 65 535. `(short)65535` vaut −1, de motif 0xFFFF, que GPU et API lisent comme 65 535 si les index sont non signés. Le chunk tient.
  - Pour N = 129 : 66 564 sommets. L'indice 65 536 se tronque en 0 et 66 563 en 1 027 : c'est le premier dépassement.
  - L'affirmation de D13, « À partir de N = 128, 65 536 sommets ne tiennent plus », est donc fausse sous sa propre hypothèse (limite 65 535 sur l'indice). Sous une lecture signée, la limite serait N = 91 (4·91² = 33 124 > 32 768, alors que 4·90² = 32 400 tient), et non 128.
  - `docs/engine/tilemaps.md` (« above 128 cells per side ») est juste.
- Hypothèses : MonoGame lit les index `SixteenBits` comme non signés. 0xFFFF ne sert de coupure de primitive qu'en topologie strip, pas en liste. Aucune des deux n'est vérifiée dans le dépôt.

### D22 — Un import Tiled refusé laisse dans le dossier la copie de la carte et les fichiers déjà écrits, sans entrée d'historique
- Gravité : mineur (§9.7 et §9.10 : l'erreur est signalée, mais l'état partiel reste et aucune annulation ne le retire)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:221-234, 419-441`, `CasaEngine.EditorServices/EditorAssetImportService.cs:45, 177-210, 364`
- Symbole : `FileOperationService.Import`, `FileOperationService.TryImportOperation`, `EditorAssetImportService.ImportTiledMapDocument`, `CreateTileMapData`
- Preuve : `File.Copy(externalPath, destinationFile);` (`FileOperationService.cs:422`) précède `ImportFile` (`:423`) ; le `catch` (`:437-441`) ne fait que `ReportError` ; `if (!Import(...)) { return false; }` (`:231-234`), donc `ContentBrowserPanel.OnImportRequested` (`ContentBrowserPanel.cs:1141-1145`) n'appelle pas `ExecuteHistoryOperation` ; `tileMapData.Validate();` (`EditorAssetImportService.cs:364`) s'exécute après l'écriture des `.tileset` et des textures (`:177-203`).
- Faits : tout refus de `TiledMapImporter` (orientation, carte infinie, encodage, compression, taille de tuile) laisse la copie `.tmx` ou `.tmj` dans le dossier, et son entrée dans le catalogue en mémoire (`EnsureFileAssetRegistered`, `:45`). Un refus qui survient pendant la boucle des tilesets (image manquante, `:189-191` : seuls les tilesets des tours précédents restent) ou après elle (carte de taille nulle, `Validate`, `TileMapData.cs:131-134`) laisse en plus les `.tileset`, les images et les `.texture` déjà écrits. Aucune entrée « Import » n'est créée, donc l'annulation ne retire rien. Une carte de taille nulle est donc refusée à l'import, et non au chargement comme le dit D14.
- Hypothèses : aucune.

### D23 — Rouvrir une carte déjà ouverte relit le fichier et remet à zéro la vue du document
- Gravité : mineur (aucune donnée perdue, le document est en lecture seule ; seul l'état de vue choisi par l'utilisateur est perdu)
- Fichier : `CasaEngine.Editor/GameEditor.cs:6466-6474`
- Symbole : `GameEditor.TryOpenTileMapAsset`, `TileMapEditorPanel.LoadAsset`
- Preuve : `GameEditor.cs:6474` appelle `tileMapEditorPanel.LoadAsset(tileMapAsset, fullPath);` même quand le panneau existe déjà (`:6466-6470`), sans le `if (createdPanel)` des autres routes (`:5687, 6191, 6365`). `TileMapEditorPanel.cs:245-252` remplace `_tileMapData`, recharge les tilesets, remet toutes les couches visibles (`RebuildLayerVisibility`, `:506-513`), sélectionne la couche 0 et remet `_cameraOffset = new Vector2(24f, 24f)` et `_zoom = 1.0f`.
- Faits : un double-clic sur une carte déjà ouverte réaffiche les couches cachées depuis la hiérarchie (`TileMapHierarchyPanel.cs:110`) et perd le zoom, la position et la couche sélectionnée. Aucune donnée de carte n'est perdue : le panneau n'a ni drapeau de modification, ni historique, ni enregistrement.
- Hypothèses : la remise à zéro n'est peut-être pas voulue. Les autres documents gardent leur état à la réouverture.
