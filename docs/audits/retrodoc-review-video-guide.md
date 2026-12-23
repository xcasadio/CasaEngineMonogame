# Revue du système S21 — Vidéo MDEC

- Date : 2026-12-23
- Commit lu : `6017cfc14`
- Objet : audit de revue du système S21, Vidéo MDEC, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.39). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S21 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Video/MdecVideoAsset.cs` (270 lignes), `MdecVideoAssetLoader.cs` (18), `MdecVideoPlayer.cs` (468).
- `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs` (415), `MdecFrameDecoder.cs` (286), `MdecBitReader.cs` (79).
- `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs` (580).

**Lu en partie :**
- `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:250-359` (`TryCreateVideo`, `OnVideoDisposed`) et les lignes 21, 47-54 trouvées par `rg`.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:96-111` (sauvegarde d'entité, `is_visible`) et `504-533` (`SaveVideoSpriteComponent`).
- `CasaEngine/Framework/Audio/AudioService.cs:770-830` (`PlayStream`) et `955-1035` (`SubmitStreamBuffer`, `GetStreamPlayedFrames`, `GetPendingBufferCount`, `TryGetPlayedFrames`, `StartVoice`).
- `CasaEngine/Framework/Scene/Entities/Entity.cs:368-396` (`InitializeWithWorld`) ; `CasaEngine/Framework/Scene/World/World.cs:1175-1265` (entrée des entités en file, `RollBackFailedEntry`) et `1540-1567` (entrée immédiate de l'éditeur).
- `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:510-534` (`Update`, `Draw`) ; `CameraTrackComponent.cs:14-29` (commentaire de classe).
- `CasaEngine.Tests/Video/MdecVideoPlayerTests.cs:230-252` (test d'allocation) ; liste des `GetAllocatedBytes` de `CasaEngine.Tests/Video/` par `rg`.
- `docs/engine/video.md` : recherche par mots-clés (sections 1.3 à 1.12, 2, 3.1, 7), comme contexte.
- ADR-0128 : en-tête, contexte et décision (lignes 1-33). ADR-0130, 0162, 0281 : recherche par mots-clés (PSX, console, STR) seulement.
- `docs/audits/retrodoc-review-sprites.md` (en-tête, D1 à D3, D26 à D35, « Vu en passant »), `retrodoc-review-world-and-entities.md` (titres, D10), titres des D de `retrodoc-review-tilemaps.md`, `-animation2d.md`, `-assets.md`.

Constat sur la fiche : `CasaEngine/Framework/Video/` contient 3 fichiers `.cs` et `Video/Mdec/` 3 autres (`fd . CasaEngine/Framework/Video -e cs` : 6 au total), et non « 6 + 3 ».

## 1. Défauts de code

### D1 — L'en-tête du conteneur est lu par un seul `Stream.Read`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Video/MdecVideoAsset.cs:125-128`
- Symbole : `MdecVideoAsset.Read`
- Preuve : `if (stream.Read(header) < HeaderSize) { throw Error(fileName, "header", $"the file is {fileLength} bytes long, the header needs {HeaderSize}"); }`.
- Faits :
  - `Read(Stream, string)` est public et accepte tout flux. Un seul `Read` peut rendre moins d'octets que demandé sans que le flux soit fini.
  - La table, juste après, est lue par `stream.ReadExactly(tableData)` (ligne 200), qui boucle.
  - Un flux qui rend l'en-tête en deux morceaux est donc refusé avec un message qui parle d'un fichier trop court, alors que `fileLength` peut être suffisant.
- Hypothèses : par `MdecVideoAsset.Load` (un `FileStream`, ligne 116), une lecture partielle de 32 octets en début de fichier ne se produit pas en pratique. Les appelants de `Read` autres que `Load` n'ont pas été cherchés.

### D2 — Des champs `u32` de l'en-tête sont convertis en `int` ou en `long` sans borne
- Gravité : mineur (AGENTS.md §9.7, valider les données au chargement ; les valeurs en cause demandent des fichiers de plusieurs gigaoctets ou une durée absurde)
- Fichier : `CasaEngine/Framework/Video/MdecVideoAsset.cs:96, 159-163, 201, 237` ; `CasaEngine/Framework/Video/MdecVideoPlayer.cs:105-106` ; `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs:51-55`
- Symbole : `MdecVideoAsset.Read`, `MdecVideoAsset.GetFrameLength`, constructeur de `MdecVideoPlayer`, `MdecBitstreamDecoder.MaxWordCount`
- Preuve :
  - `MdecVideoAsset.cs:237` : `(int)frameCount` ; ligne 201 : `new uint[frameCount + 1]` (arithmétique `uint`).
  - `MdecVideoAsset.cs:96` : `(int)(_frameOffsets[index + 1] - _frameOffsets[index])`.
  - `MdecVideoPlayer.cs:106` : `_endTicks = (long)((totalTicksTimesRate + asset.FrameRateNumerator - 1) / asset.FrameRateNumerator);`, où `totalTicksTimesRate` est un `Int128` (ligne 105).
  - `MdecBitstreamDecoder.cs:54` : `streamBytes > 0 ? streamBytes * 4 : 0`.
- Faits :
  - Le nombre d'images n'est borné que par la taille du fichier (lignes 191-197) : au-delà de `int.MaxValue`, `(int)frameCount` devient négatif ; à `uint.MaxValue`, `frameCount + 1` vaut 0.
  - Une image de plus de 2 Go donne une longueur négative ; une image de plus de 512 Mo fait déborder `MaxWordCount`.
  - Le numérateur et le dénominateur de la cadence ne sont contrôlés que non nuls (lignes 165-175). Une durée `frameCount * denominator / numerator` supérieure à environ 9,2·10^11 secondes dépasse `long` : la conversion explicite de `Int128` vers `long` du constructeur n'est pas contrôlée.
  - Si `_endTicks` devient négatif, le premier `Advance` positif passe le test `_elapsedTicks >= _endTicks` (ligne 250) : la vidéo montre sa dernière image et se termine.
- Hypothèses : la conversion explicite de `Int128` vers `long` tronque hors contexte `checked` ; la documentation .NET n'a pas été relue pendant cette session.

### D3 — Le commentaire de `VideoSpriteComponent` ne cite pas la clé JSON `draw_order`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:36-39, 467`
- Symbole : `VideoSpriteComponent` (commentaire de classe), `VideoSpriteComponent.Load`
- Preuve :
  - Lignes 36-39 : « JSON: `video` (required) ...; `color` (optional) ...; `sound_bus` (optional) ...; `placement` (optional) ».
  - Ligne 467 : `DrawOrder = element.ContainsKey("draw_order") ? ReadDrawOrder(element["draw_order"]) : 0;`.
- Faits : `draw_order` est lu par `Load` et écrit par l'éditeur (`EditorEntityJsonSerializer.cs:519-522`), mais n'apparaît pas dans la liste des clés du commentaire.
- Hypothèses : aucune.

### D4 — `InitializeWithWorld` cache l'entité, et la sauvegarde de l'éditeur écrit alors `is_visible: false`
- Gravité : question (le chemin d'initialisation dans le monde édité n'a pas été lu)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:24-25, 153` ; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:103-107`
- Symbole : `VideoSpriteComponent.InitializeWithWorld`, sauvegarde d'entité de `EditorEntityJsonSerializer`
- Preuve :
  - `VideoSpriteComponent.cs:153` : `Owner.IsVisible = false;`, et le commentaire des lignes 24-25 : « The entity is made invisible by InitializeWithWorld, whatever its `is_visible` says ».
  - `EditorEntityJsonSerializer.cs:104-106` : `if (!entity.IsVisible) { node.Add("is_visible", false); }`.
- Faits :
  - Au runtime, la valeur lue de `is_visible` est toujours écrasée ; elle ne change donc rien au jeu.
  - Si l'éditeur initialise les entités de son monde avec `InitializeWithWorld`, une entité vidéo y est invisible, et une sauvegarde du monde ajoute `is_visible: false` à son nœud.
- Hypothèses : l'éditeur passe par `World.AddEntityImmediate`-like (`World.cs:1540-1557`, qui appelle `entity.InitializeWithWorld(this)`) pour ses entités ; le nom exact de la méthode et ses appelants côté éditeur n'ont pas été lus. Le diff produit dans un `.world` n'a pas été observé.

## 2. Imitations du matériel PSX

### 2.1 Établies

Source commune : ADR-0128, ligne 10 : « A project needs to play videos stored as PSX MDEC frames, the format the console's macroblock decoder reads » ; ligne 18 : « Each frame is a BS frame as the console reads it » ; ligne 20 : « Decoder written anew from psx-spx and MPEG-1 ». Le code est écrit d'après une documentation publique (psx-spx), pas d'après une décompilation : aucune ADR ni aucun commentaire lu ne parle de décompilation ou de rétro-ingénierie.

### P1 — Trame BS (versions 1 à 3) et lecteur de bits par demi-mots
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`, `CasaEngine/Framework/Video/Mdec/MdecBitReader.cs`
- Symboles : `MdecBitstreamDecoder.Decode` (en-tête), `MdecBitstreamDecoder.HeaderSize`, `FrameIdentifier`, `MaxQuantScale`, `MdecBitReader`
- Preuve :
  - `MdecBitstreamDecoder.cs:15-16` : « Written from the public psx-spx description of the BS formats (https://psx-spx.consoledev.net/cdromfileformats/, "BS Compression" sections) and of the MDEC data input ».
  - Lignes 29-31 : `FrameIdentifier = 0x3800`, `MaxQuantScale = 0x3F` ; lignes 75-92 : identifiant, échelle de quantification, version 1 à 3.
  - `MdecBitReader.cs:6-9` : « the stream is a sequence of little-endian 16-bit halfwords and the bits of each halfword are consumed from bit 15 down to bit 0 ».
- Systèmes qui en dépendent : S21 seul (lecteur, composant), et par lui l'élément vidéo de l'UI (`CasaUIAssetProvider.TryCreateVideo`), les cut-scenes (`PlayVideoSprite`, `StartVideoSprite`, S22) et `CameraTrackComponent`.
- Piste : à garder ; le format de trame est celui de la console par décision (ADR-0128).

### P2 — Codes DC et AC du flux BS, mots MDEC `(run << 10) | level` et fin de bloc `FE00`
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`
- Symboles : `MdecBitstreamDecoder.Decode`, `ReadBlockAc`, `ReadDcDifference`, `EndOfBlockWord`, tables `Row010` à `Row000000000001`
- Preuve :
  - Lignes 8-10 : « one DC word `(quantScale << 10) | (dc & 0x3FF)`, the run-length words `(run << 10) | (level & 0x3FF)` exactly as coded (an escape word is passed on unchanged), and one end-of-block word ».
  - Lignes 114-128 : trois prédicteurs DC en version 3 (Cr, Cb, Y partagé), `(predictor + difference * 4) & 0x3FF`.
  - Ligne 134 : fin de trame `raw == EndOfFrameDc` (0x1FF) en versions 1 et 2 ; lignes 361-368 : code `1111111111` en version 3.
  - Ligne 221 : « 000001 + 16 bits: escape, the word as is ».
- Systèmes qui en dépendent : comme P1.
- Piste : `docs/engine/video.md` (lignes 82, 107, 114, 150) marque plusieurs règles « engine choice » (forme du mot DC, lecture de la magnitude, repli sur 10 bits, échappement de niveau 0) : ce sont les points où l'imitation n'est pas garantie fidèle.

### P3 — Déquantification, zig-zag et saturation sur 11 bits
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`
- Symboles : `MdecFrameDecoder.ReadBlock`, `QuantRaster`, `ZagZig`, `QuantByScan`, `Clamp11`, `SignExtend10`
- Preuve :
  - Ligne 11 : « Written from the public psx-spx description of the MDEC and from the engine's own specification ».
  - Ligne 159 : `target[0] = Clamp11(scale == 0 ? dc * 2 : dc * QuantByScan[0]);` ; ligne 201 : `Clamp11((level * QuantByScan[k] * scale + 4) >> 3)`.
  - Lignes 22-32 : matrice par défaut, entrée 0 = 2.
- Faits : `docs/engine/video.md:168` dit que psx-spx écrit `/ 8` et que le moteur arrondit par décalage (choix du moteur) ; `video.md:174` dit que les entrées 1 à 63 de la matrice viennent de MPEG-1, psx-spx n'en donnant que quelques-unes.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; une matrice propre au jeu d'origine demanderait un changement de conteneur (`video.md:268`).

### P4 — IDCT entière à deux passes sur la table d'échelle de psx-spx
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`
- Symboles : `MdecFrameDecoder.Idct`, `ScaleTable`, `IdctTable`, `BuildIdctTable`
- Preuve :
  - Lignes 47-58 : `ScaleTable` « Scale table S of section 1.9, as unsigned 16-bit patterns » ; ligne 133 : `table[i] = ((short)ScaleTable[i]) >> 3;`.
  - Lignes 233 et 247 : `(sum + 0x0FFF) >> 13`.
- Faits : `video.md:210` cite `[M: IDCT]` (psx-spx) pour la table 16 bits à 14 bits de fraction, et `video.md:234` dit que la constante `0x0FFF` est celle de psx-spx, marquée « or so ». Pas de saturation entre les passes, comme le dit `video.md:236`.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; l'écart d'arrondi au matériel est assumé (ADR-0128 ligne 31).

### P5 — Conversion YCbCr vers RGB, ordre des blocs Cr, Cb, Y1 à Y4, macroblocs par colonnes et recadrage
- Fichiers : `CasaEngine/Framework/Video/Mdec/MdecFrameDecoder.cs`, `CasaEngine/Framework/Video/Mdec/MdecBitstreamDecoder.cs`
- Symboles : `MdecFrameDecoder.WriteMacroblock`, `MdecFrameDecoder.Decode`, `MacroblockColumns`, `MacroblockRows`, `MdecBitstreamDecoder.BlocksPerMacroblock`
- Preuve :
  - `MdecFrameDecoder.cs:270-276` : `91881 * crValue`, `-22525 * cbValue - 46812 * crValue`, `116130 * cbValue`, puis `(byte)(Clamp128(r) + 128)`.
  - `MdecFrameDecoder.cs:110-112` : « Column by column, each column top to bottom (section 1.11) », `originX = (macroblock / rows) * MacroblockSize`.
  - `MdecBitstreamDecoder.cs:26` : « Number of blocks of a macroblock: Cr, Cb, Y1, Y2, Y3, Y4 ».
- Faits : `video.md:243` donne les formules réelles de psx-spx (1,402, 0,3437, 0,7143, 1,772, saturation -128..127, plus 128) ; `video.md:261` cite `[M: macroblock layout]` (données « usually arranged vertically ») et fixe l'ordre par colonnes en décision du moteur ; `video.md:262` cite la section « STR Resolution » de psx-spx pour le recadrage aux multiples de 16.
- Systèmes qui en dépendent : comme P1.
- Piste : à garder ; sortie toujours en 24 bits, pas de mode 15 bits (ADR-0128 ligne 33).

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Cherché : tout avancement par image ou par appel de `Update` dans `MdecVideoPlayer` et `VideoSpriteComponent`. La cadence est au temps écoulé : `MdecVideoPlayer.cs:247` additionne `elapsed.Ticks`, l'image se calcule par `floor(elapsed * numerator / (denominator * ticksPerSecond))` (lignes 260-262), et `VideoSpriteComponent.cs:395` convertit le temps de jeu mis à l'échelle en ticks. Le conteneur `.mdecvideo` (en-tête `MDVC`, cadence en fraction) est un format du moteur (ADR-0128 ligne 18), pas un format de la console : les flux STR entrelacés et l'audio XA ne sont pas lus (`video.md:378`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux résolutions d'une vidéo du catalogue jusqu'au lecteur : `VideoSpriteComponent.CreatePlayer` et `CasaUIAssetProvider.TryCreateVideo`
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:49, 213-268` ; `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:21, 258-323`
- Symboles : `VideoSpriteComponent.CreatePlayer`, `VideoSpriteComponent.MdecVideoAssetType`, `CasaUIAssetProvider.TryCreateVideo`, `CasaUIAssetProvider.MdecVideoAssetType`
- Preuve :
  - Les deux déclarent `private static readonly string MdecVideoAssetType = Constants.FileNameExtensions.MdecVideo.TrimStart('.');` (`VideoSpriteComponent.cs:49`, `CasaUIAssetProvider.cs:21`).
  - Les deux enchaînent `Guid.TryParse(name, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Get(name)` (`VideoSpriteComponent.cs:220`, `CasaUIAssetProvider.cs:275`), le même contrôle `string.Equals(assetInfo.AssetType, MdecVideoAssetType, StringComparison.OrdinalIgnoreCase)` avec le même message « is a '...' asset, not a video » (226-228 ; 282-285), `Acquire<MdecVideoAsset>(assetInfo.Id)` (234 ; 290) et `new MdecVideoPlayer(graphicsDevice, handle.Asset, ...)` (248 ; 311).
- Faits :
  - Les politiques d'échec diffèrent : le composant lève une `InvalidDataException` ; le fournisseur journalise un avertissement par nom et renvoie `false`.
  - Le fournisseur garde une prise par nom pour tous ses lecteurs (`_videoAssetsByName`, ligne 48) ; le composant en garde une par instance.
  - Le composant refuse un lecteur dont la première image n'a pas pu être décodée (256-262) ; le fournisseur le rend tel quel.
  - Appelants : `CreatePlayer` est appelé par `VideoSpriteComponent.InitializeWithWorld` (157). `TryCreateVideo` est le membre de l'interface `IUIAssetProvider` de MGUI ; son appelant dans MGUI n'a pas été lu.
- Systèmes qui en dépendent : S21 ; l'UI des écrans pilotés par les données (`DataDrivenScreen`) ; les cut-scenes (S22) par `VideoSpriteComponent`.
- Piste : une fonction partagée de résolution et de contrôle du type, avec deux politiques d'échec ; à trancher par l'auteur.

### 3.2 Candidats

### C1 — Deux horloges « image par période » : `MdecVideoPlayer` et `CameraTrackComponent` sans horloge vidéo
- Fichiers : `CasaEngine/Framework/Video/MdecVideoPlayer.cs:22-24, 247-263` ; `CasaEngine/Framework/Scene/Entities/Components/CameraTrackComponent.cs:22-26`
- Symboles : `MdecVideoPlayer.Advance`, `CameraTrackComponent` (corps non lu)
- Preuve :
  - `MdecVideoPlayer.cs:22-23` : « the time handed to Advance is summed in integer ticks. Frame k is shown while the elapsed time is in [k, k + 1) periods ».
  - `CameraTrackComponent.cs:24-25` : « Without a clock the track counts its own time, scaled like the time of a VideoSpriteComponent, at the frame rate of the track, and ends once the last key has been shown for a whole frame ».
- Faits : les deux comptent un temps mis à l'échelle et en déduisent un index d'image à une cadence donnée ; seul le commentaire de `CameraTrackComponent` a été lu.
- Systèmes qui en dépendent : S21 ; le système qui porte `CameraTrackComponent` (caméras, S03, ou vidéo selon le rattachement retenu).
- Piste : comparer le calcul de `CameraTrackComponent` à `MdecVideoPlayer.Advance` (arrondi, fin) avant de conclure.

## 4. Réponses aux points de la fiche S21

1. Périmètre « `Video/` (6 fichiers) et `Video/Mdec/` (3 fichiers) » : corrigé, 3 + 3 fichiers `.cs` (voir Périmètre lu). Les mentions MDEC de `Constants.cs:40-41`, `AssetLoaderRegistry.cs:64` et `CasaUIAssetProvider.cs` sont confirmées par `rg`.
2. `MdecVideoAsset` « en-tête et table des offsets seulement » : confirmé (`MdecVideoAsset.cs:9-11`, lecture lignes 121-238). La section audio est lue au chargement pour son seul format (`ReadAudioFormat`, 240-266).
3. `MdecVideoPlayer` « lit les frames via `FileStream`, décode, copie dans une `Texture2D` » : confirmé (`MdecVideoPlayer.cs:117, 430-437`).
4. `MdecBitReader` « signature vue seulement » : lu en entier ; `internal ref struct`, lit par demi-mots, complète de zéros au-delà de la fin et lève à la consommation (`MdecBitReader.cs:34-53, 63-78`).
5. Mention PSX `MdecBitstreamDecoder.cs:15-16` : confirmée. Mention `MdecFrameDecoder.cs:11` : confirmée. Mention E2 « aucune décompilation ni rétro-ingénierie » : confirmée ; la source qui nomme la PSX est ADR-0128 (ligne 10). Voir P1 à P5.
6. Soupçon « `MdecVideoPlayer.cs:22-23`, ticks » : écarté comme imitation et comme avancement par image ; l'unité est le tick de `TimeSpan` (100 ns), additionné à partir du temps reçu (ligne 247). Avec un son, l'horloge devient la position jouée en échantillons, convertie en ticks (ligne 406). Rien n'avance par image ou par appel.
7. Composant d'entité `VideoSpriteComponent` (`SceneComponent`) et `MdecVideoPlayer : IUIVideo` : confirmés (`VideoSpriteComponent.cs:47`, `MdecVideoPlayer.cs:39`).
8. Outil d'éditeur : aucun relevé. L'éditeur sauvegarde le composant (`EditorEntityJsonSerializer.cs:506-533`) et propose les actions de cut-scene `PlayVideoSprite` et `StartVideoSprite` (`CutsceneActionCatalog.cs:49-50`), mais aucun éditeur de l'asset ; ADR-0128 ligne 33 le diffère.
9. Doublons candidats « aucun » : complété par X1 et C1.
10. Limite « élément UI qui utilise `MdecVideoPlayer` non vérifié » : le fournisseur est `CasaUIAssetProvider.TryCreateVideo` ; l'élément `MGVideo` de MGUI n'a pas été lu. `DataDrivenScreen.cs:237, 316` coupe le son des lecteurs par `StopSound`.
11. Décodeur, entrée par entrée (consigne) : format de flux (P1, P2), décodage des macroblocs (P2, P3, P5), IDCT (P4), couleur (P5) ; la cadence n'est pas une imitation (point 6). Règles de `AGENTS.md` §9.12 :
    - aucun commentaire d'offset ni d'adresse à garder : le code n'est pas une traduction de code machine, il suit une spec écrite (`video.md`, section 1) qui cite psx-spx section par section ;
    - tailles et signes des entiers dans le décodeur : extension de signe sur 10 bits (`SignExtend10`, `MdecFrameDecoder.cs:139`), table d'échelle lue en `short` signé puis décalée (133), saturation sur 11 bits (141) et sur 8 bits signés (143), prédicteurs DC modulo 1024 (`MdecBitstreamDecoder.cs:118-127`), mot `ushort` construit sans débordement (`quantBits` au plus `0x3F << 10`, ligne 95) ; les bornes des sommes de l'IDCT sont démontrées dans `video.md:236` ; aucun écart relevé ;
    - écarts aux tailles et signes hors du décodeur : D2 (conversions des champs `u32` du conteneur).
12. Chemin chaud (§9.3) : aucune allocation relevée à la lecture dans `Advance`, `ShowFrame`, les deux décodeurs (`stackalloc` de 448 `int`, `MdecFrameDecoder.cs:97-98`), `FeedAudio`, `PaceOnAudio`, `VideoSpriteComponent.Update` et `Draw`. Les tampons sont alloués au constructeur (`MdecVideoPlayer.cs:109-113`, 315). Les chaînes interpolées ne sont formées que sur les chemins d'erreur, une fois (`_errorLogged`, `_audioFailed`, `_audioExhausted`). `Texture2D.SetData` et la copie de `SubmitBuffer` par MonoGame (`MonoGameAudioBackend.cs:327`) ne sont pas lisibles ici ; le test `MdecVideoPlayerTests.Advance_AllocatesNothing_AfterTheFirst` (lignes 230-251) affirme 0 octet alloué sur 30 `Advance` qui décodent, sans son ; il n'a pas été lancé. Le décodage tourne sur le thread de jeu (`video.md:382`), une image en retard est sautée et non décodée.
13. `VideoSpriteComponent.Draw` et `base.Draw` : confirmé, il ne l'appelle pas (`VideoSpriteComponent.cs:415-441`), alors que `Update` appelle `base.Update` (370). Les composants enfants ne sont donc pas dessinés (`SceneComponent.cs:518-524`). Déjà consigné : D10 de `retrodoc-review-world-and-entities.md`, qui cite `VideoSpriteComponent` ; pas réécrit ici.
14. Contrôle de `asset_type` (`VideoSpriteComponent.cs:226-228`) : en cas d'écart, `CreatePlayer` lève une `InvalidDataException` « VideoSpriteComponent: invalid 'video' '<nom>': asset '<nom>' (<id>) is a '<type>' asset, not a video. », avant toute prise. Elle sort de `InitializeWithWorld`, après `Owner.IsVisible = false` et `ReleaseVideo()`. Dans l'entrée en file du monde, l'exception est journalisée (`Logs.WriteException`) et l'entité est retirée et détachée (`World.cs:1217-1223`, `RollBackFailedEntry`, ADR-0251) ; les entités suivantes entrent. Dans l'entrée immédiate de l'éditeur, le monde est remis en état et l'exception remonte (`World.cs:1559-1566`). Une action de cut-scene qui vise l'entité ne la trouve donc pas ; la réaction de l'action n'a pas été lue (S22). Un asset dont le type dit `mdecvideo` mais dont le fichier est invalide échoue plus loin, dans `Acquire`, avec le même habillage (236-239).
15. Synchronisation avec l'audio (S20) : le lecteur pilote l'horloge. Sans son, l'horloge est le temps reçu par `Advance`. Avec un son, la voix est créée et remplie à la construction et à `Restart` (`CreateAudio`, 301-348), démarrée au premier `Advance` positif (239-243), et tant qu'elle vit l'image suit la position jouée, jamais en arrière (`PaceOnAudio`, 394-419) ; le temps reçu est alors ignoré, donc l'échelle de temps du monde n'a d'effet que par la pause du composant à temps nul (`VideoSpriteComponent.cs:377-387`). Quand l'audio manque :
    - pas de service, conteneur sans audio, ou piste déjà en échec : vidéo muette, sur le temps reçu, sans message (303-306) ;
    - backend sans streaming ou voix refusée : `PlayStream` rend `None` (`AudioService.cs:791-805`, avertissement de refus seulement dans le second cas), vidéo muette (337-340) ;
    - section audio illisible à l'ouverture : une erreur journalisée, vidéo muette (322-328) ;
    - erreur de lecture en cours, fin de piste ou voix disparue : l'horloge repasse au temps reçu, à partir du dernier temps audio (374-378, 396-400, 412-416).
16. Erreurs (§9.7, §9.10) :
    - fichier absent au chargement : l'exception du `FileStream` (`MdecVideoAsset.cs:116`) ne nomme pas de champ ; le composant l'habille avec le nom et l'id de l'asset (`VideoSpriteComponent.cs:236-239`), le fournisseur d'UI journalise un avertissement (`CasaUIAssetProvider.cs:292-296`) ;
    - fichier disparu entre le chargement et la lecture : le constructeur du lecteur relance l'exception après avoir tout libéré (`MdecVideoPlayer.cs:125-133`), habillée ensuite par les deux hôtes ;
    - en-tête invalide : chaque champ lève une `InvalidDataException` qui nomme le fichier et le champ (`MdecVideoAsset.cs:125-232, 268-269`), avec les écarts de D1 et D2 ;
    - flux tronqué : un fichier raccourci lève `EndOfStreamException` dans `ReadExactly` (433) ; un flux de bits coupé lève dans `MdecBitReader.Skip` (44-48) ou dans `ReadBlockAc` (264-269) ; des mots insuffisants lèvent dans `MdecFrameDecoder.ReadBlock` (149-152, 165-168). Toutes sont rattrapées par `ShowFrame` (442-451) : la vidéo se termine, une seule erreur est journalisée, aucune exception par image ;
    - première image indécodable : le lecteur ne lève pas, le composant le refuse avec une `InvalidDataException` (`VideoSpriteComponent.cs:256-262`), le fournisseur d'UI rend un lecteur déjà fini.

## 5. Rattachements (P21)

- `CasaUIAssetProvider.TryCreateVideo` (`CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs:258-323`) crée les lecteurs vidéo de l'UI et leur donne le service audio ; il reste dans le système de l'UI, mais sa partie vidéo dépend entièrement de S21 (voir X1).
- `CameraTrackComponent` et `CameraTrackAsset` prennent une `VideoSpriteComponent` comme horloge (`CameraTrackComponent.cs:19, 305`, `CameraTrackAsset.cs:56` : « the base of `MdecVideoPlayer.CurrentFrameIndex` ») et sont testés dans `CasaEngine.Tests/Video/` ; la fiche ne les range pas dans S21. Leur système est à préciser par le coordinateur.

## 6. Limites de lecture

- MGUI (`IUIVideo`, `MGVideo`, appelant de `TryCreateVideo`) non lu : la façon dont l'élément d'UI avance et libère le lecteur n'est pas vérifiée.
- Corps de `CameraTrackComponent`, `DataDrivenScreen`, des actions de cut-scene vidéo et de `World.RegisterViewBackground` non lus.
- Le comportement de MonoGame (`Texture2D.SetData`, `DynamicSoundEffectInstance.SubmitBuffer`) et la conversion `Int128` vers `long` ne sont pas vérifiés dans leurs sources ou leur documentation.
- Le texte de psx-spx n'a pas été consulté : la conformité des tables (codes AC, DC, matrice, table d'échelle) est établie contre `docs/engine/video.md`, pas contre psx-spx.
- Tests de `CasaEngine.Tests/Video/` (26 fichiers) : un seul test lu ; aucun lancé. Ni build, ni démo, ni éditeur.
- Ni Serena ni CodeGraph n'ont servi : Read et `rg` ont suffi. L'absence d'un appelant trouvé par `rg` n'est pas une preuve absolue.

## 7. Décompte

- D : 4 (bloquant 0, majeur 0, mineur 3, question 1)
- P : 5
- H : 0
- X : 1
- C : 1

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : vérification des documents du système (tâche 4.40), par un agent `doc-verifier` en opus, en lecture seule, à `60a9022ff`. Cette partie existe sur décision de l'auteur (`design.md`, D26).
- Aucun défaut de code n'a été ajouté.
- Précision de l'audit, relevée par le vérificateur et contrôlée par le coordinateur : au point 12 de la partie 4, « `stackalloc` de 448 `int` » est le total de deux tampons, 384 `int` de coefficients (`MacroblockCoefficients`, 6 blocs de 64) et 64 `int` temporaires (`MdecFrameDecoder.cs:97-98`). Le constat (aucune allocation sur le tas) ne change pas.
