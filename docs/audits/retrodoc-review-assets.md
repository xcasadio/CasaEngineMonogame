# Revue du système S09 — assets : catalogue, chargement, sérialisation

- Date : 2026-12-23
- Commit lu : `766750000`
- Objet : audit de revue du système S09, assets : catalogue, chargement, sérialisation, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.17). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S09 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Assets/` (fichiers directs) : `AssetCatalog.cs` (252 lignes), `AssetContentManager.cs` (346), `AssetHandle.cs` (51), `AssetInfo.cs` (106), `AssetLoader.cs` (29), `AssetLoaderRegistry.cs` (67), `ElementFactory.cs` (453), `IAssetable.cs` (8), `IAssetLoader.cs` (6), `ScriptTypeResolutionException.cs` (73), `ScriptTypeResolutionTolerance.cs` (58).
- `CasaEngine/Framework/Assets/Loaders/` (25 fichiers) : `AnimationClipLoader.cs` (45), `AudioClipLoader.cs` (56), `AudioMixerAssetLoader.cs` (28), `BitmapFontLoader.cs` (52), `CameraTrackAssetLoader.cs` (17), `CollisionTriangleMeshLoader.cs` (17), `CompiledEffectCacheFile.cs` (156), `CursorLoader.cs` (34), `CutsceneAssetLoader.cs` (26), `DialogueAssetLoader.cs` (26), `EffectLoader.cs` (41), `EnvironmentAssetLoader.cs` (26), `LegacyImportedMaterialPresentation.cs` (37), `LegacyMaterialImportProfile.cs` (75), `MaterialAssetLoader.cs` (26), `MipmapChain.cs` (196), `ModelLoader.cs` (30), `ParticleEffectAssetLoader.cs` (26), `RetargetProfileLoader.cs` (54), `SkeletonDefinitionLoader.cs` (26), `SoundAssetLoader.cs` (28), `SoundEffectLoader.cs` (124), `StaticModelImportResult.cs` (117), `Texture2DLoader.cs` (71), `TextureCubeLoader.cs` (236).
- `CasaEngine/Framework/Assets/Textures/Texture.cs` (250).
- `CasaEngine/Core/Serialization/` : `JsonHelper.cs` (191), `SerializedProperties.cs` (167), `SerializedPropertyAttribute.cs` (21), `ISerializable.cs` (8).
- `CasaEngine.EditorServices/` : `EditorAssetCatalogService.cs` (111), `EditorAssetImportService.cs` (1186), `EditorAssetImportOptions.cs` (21), `EditorAssetJsonSerializer.cs` (1168), `EditorAssetWriterService.cs` (106), `EditorEntityJsonSerializer.cs` (925), `EditorEntityWriter.cs` (13), `EditorJsonSaveHelper.cs` (187), `EditorSerializedPropertyWriter.cs` (66), `EditorWorldWriter.cs` (44), `Textures/TextureAssetDocument.cs` (239).
- Outil d'éditeur : `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs` (497), `Controls/TexturePreviewWorld.cs` (87), `Runtime/EditorTexturePreviewComponent.cs` (105).
- ADR-0037, section « Decision » (lignes 59-94).

**Lu en partie :**
- `CasaEngine.Editor/Controls/AssetPreviewPanel.cs` (932) : lignes 1-60 et 434-495, plus la liste de ses méthodes par `rg`.
- `CasaEngine.Editor/GameEditor.cs` : 3000-3025, 5792-5830, 5897-5902, 6963-6977.
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs` : 850-885, 1430-1440, 1462-1470, 1490-1520, 1565-1575, 1980-1992, 2685-2689, 3030-3040, et tous les usages de `UseFront2dCamera` (`rg`).
- `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs` : 218-235.
- `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` : 385-442.
- `CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs` : 245-285.
- `CasaEngine/Framework/Assets/TileMap/TileData.cs` : 25-39 ; `Fonts/BitmapFontDescriptor.cs` : 69-74 ; `Engine/Environment/EngineEnvironment.cs` : 5-13 ; `Configuration/Project/ProjectSettingsHelper.cs` : 55-80 ; `StaticSpriteComponent.cs` : 514-518 ; `CutsceneBindingComponent.cs` : 23-27 et 51-54.
- ADR-0036 et ADR-0118 : recherche par mots-clés seulement.
- Catalogues `Projects/*/AssetInfos.json` : contrôlés par `rg` et `jq` (séparateurs, noms en double), pas lus.

**Non lus (hors périmètre de la fiche, rangés ailleurs) :** `Assets/Animations/` (S14, S16), `Assets/Fonts/` (S23) sauf les lignes citées, `Assets/Sprites/` (S15), `Assets/TileMap/` (S17) sauf les lignes citées. Dans `CasaEngine.EditorServices/`, les dossiers `Import/`, `Tiled/`, `AssetPreview/` et les autres sérialiseurs (`MaterialAssetJsonSerializer`, `CutsceneAssetJsonSerializer`, `EditorAudioMixerAssetJsonWriter`, etc.) ne sont pas lus : ils relèvent des systèmes de leurs formats.

## 1. Défauts de code

### D1 — `JsonHelper` ne peut pas nommer la clé absente : c'est la cause commune des « clés absentes sans contexte »
- Gravité : majeur (AGENTS.md §9.7, « signaler les champs manquants ou invalides avec du contexte », et §9.10)
- Fichier : `CasaEngine/Core/Serialization/JsonHelper.cs:12-15, 17-26, 29-52, 54-62, 135-145, 173-179, 182-185, 187-190`
- Symbole : `JsonHelper.GetString`, `GetGuid`, `GetSingle`, `GetInt32`, `GetBoolean`, `GetRectangle`, `GetVector2`, `GetViewPort`, `GetSamplerState`, `GetLocalTransform`, `GetElements`, `GetEnum`
- Preuve :
  - toutes les méthodes prennent le jeton déjà extrait, `this JToken element`, et non l'objet parent et la clé ; l'appelant écrit `element["clé"].GetXxx()` ;
  - les scalaires lisent sans test : `return element.Value<string>();` (ligne 14), `return element.Value<float>();` (31) ;
  - les composites indexent le jeton : `X = element["x"].GetInt32(),` (58), `c.Position = element["position"].GetVector3();` (176) ;
  - `GetGuid` teste le jeton nul, mais par `ArgumentNullException.ThrowIfNull(element);` (19), qui nomme le paramètre `element` ;
  - `GetEnum` fait `Enum.Parse<T>(element.GetString(), true)` (189) ; `GetElements` fait `element[arrayName].Select(loadElementFunc)` (184).
- Faits :
  - Une clé absente rend `null` à l'indexeur de Newtonsoft. Le jeton nul arrive donc dans le helper, qui n'a ni le nom de la clé ni celui du fichier. Un composite (`GetRectangle`, `GetVector2`, `GetViewPort`, `GetSamplerState`, `GetLocalTransform`) lève une `NullReferenceException` sur `element["x"]`.
  - C'est le mécanisme commun de D6 dans `retrodoc-review-sprites.md`, de D5 dans `retrodoc-review-world-and-entities.md` (qui cite `JsonHelper.cs:176`), de D5 dans `retrodoc-review-cameras-and-views.md` (qui cite `JsonHelper.cs:29-32, 135-145`) et de D5 dans `retrodoc-review-input.md` (qui cite `JsonHelper.cs:12-15, 187-190`). Ces quatre entrées ne sont pas réécrites ici.
  - Dans S09, le même schéma touche `Texture.Load` : `PreferredSamplerState = element["sampler_state"].GetSamplerState();` et `_texture2dAssetId = element["texture_asset_id"].GetGuid();` (`Texture.cs:242-243`). L'éditeur s'en accommode en attrapant `NullReferenceException` dans `TextureAssetDocument.TryLoad` (`TextureAssetDocument.cs:64`). Le message rendu est `$"Cannot read texture '{fullPath}': {exception.Message}"` (ligne 66) : il nomme le fichier, mais pas la clé.
  - Il existe un contre-exemple dans le même dossier. `SerializedProperties.Load` teste la présence par `element.TryGetValue(member.JsonName, out var token) || token.Type == JTokenType.Null` (`SerializedProperties.cs:63`) et journalise le type, la clé et l'objet (lignes 77-78).
- Hypothèses : le type exact de l'exception levée par `Value<T>()` sur un jeton nul (probablement `ArgumentNullException`) n'a pas été vérifié dans les sources de Newtonsoft. Dans tous les cas, le message ne contient pas la clé.

### D2 — L'index par nom du catalogue écrase les noms en double, et une suppression ou un renommage peut retirer l'entrée d'un autre asset
- Gravité : bloquant (résultat faux : `AssetCatalog.Get(name)` rend un asset arbitraire parmi les homonymes, ou `null` pour un asset toujours présent)
- Fichier : `CasaEngine/Framework/Assets/AssetCatalog.cs:10, 28, 38-42, 193, 208-211, 225-227, 235-237`
- Symbole : `AssetCatalog.AddEntry`, `Get(string)`, `RemoveInternal`, `RenameInternal`, `CanRenameInternal`
- Preuve :
  - `_assetInfosByName[assetInfo.Name] = assetInfo;` (28) : un deuxième asset de même nom remplace le premier dans l'index, sans journal ;
  - `_assetInfosByName.Remove(assetInfo.Name);` (193) et `_assetInfosByName.Remove(oldName);` (225, 235) retirent la clé, quel que soit l'asset vers lequel elle pointe ;
  - `CanRenameInternal` compare avec `StringComparison.InvariantCultureIgnoreCase` (210), alors que le dictionnaire est déclaré sans comparateur (`new()`, ligne 10), donc sensible à la casse.
- Faits :
  - Les catalogues réels ont des homonymes. Dans `Projects/SampleProject/AssetInfos.json`, `jq` trouve 6 noms en double, dont `ryu` pour `Spritesheets\ryu.png` et `Spritesheets\ryu.texture`, `checkboard` pour `.png` et `.texture`, et `Box` pour `.entity` et `.staticModel`.
  - La recherche par nom sert au runtime : `StaticSpriteComponent.cs:516` (`AssetCatalog.Get(spriteDataName)`), `World.cs:379`, `GameManager.cs:546`, `VideoSpriteComponent.cs:220` et `CasaUIAssetProvider.cs:168, 275, 354`.
  - Si deux assets A et B portent le même nom et que B a été ajouté en dernier, la suppression de A (`RemoveInternal`) retire la clé qui pointe vers B. `Get(name)` rend alors `null` alors que B est toujours au catalogue. Le renommage de A fait de même.
  - `EditorAssetCatalogService.Add` ne vérifie pas l'unicité du nom (`EditorAssetCatalogService.cs:16-34`).
- Hypothèses : dans `SampleProject`, `Get("ryu")` rend l'entrée lue en dernier dans le fichier, selon l'ordre de `asset_infos`.

### D3 — `AssetCatalog.Load` vide le catalogue puis peut échouer sans nommer le fichier, et ignore en silence un `asset_infos` mal formé
- Gravité : majeur (§9.7, « valider les données au chargement et signaler … avec du contexte »)
- Fichier : `CasaEngine/Framework/Assets/AssetCatalog.cs:27, 50-58, 88-92, 129-133`
- Symbole : `AssetCatalog.Load`, `ParseAssetInfos`, `ReadAssetInfo`, `AddEntry`
- Preuve :
  - `ClearInternal();` (52) avant l'analyse du fichier ;
  - `_assetInfos.Add(assetInfo.Id, assetInfo);` (27), qui lève sur un id en double ;
  - `id = Guid.Parse(reader.GetString() ?? string.Empty);` (132) ;
  - `if (reader.TokenType != JsonTokenType.StartArray) { return 0; }` (89-92).
- Faits :
  - Un id en double lève l'`ArgumentException` du dictionnaire, et un id illisible la `FormatException` de `Guid.Parse`. Aucun des deux messages ne nomme le fichier du catalogue. Seuls le cas « root must be a JSON object » (77) et l'id absent (158) le nomment.
  - Après une exception, le catalogue garde les entrées déjà lues et `IsLoaded` vaut `false`.
  - Un `asset_infos` qui n'est pas un tableau donne un catalogue vide, sans journal ni exception.
  - L'appelant `ProjectSettingsHelper.cs:69` n'attrape rien.
- Hypothèses : aucune.

### D4 — Le cache des types de composants choisit au hasard parmi les noms courts en double et casse sur une assembly incomplète
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/ElementFactory.cs:394-398, 429-440`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:368`
- Symbole : `ElementFactory.BuildTypeCache`, `FindTypeByName`, `EditorEntityJsonSerializer.SaveEntityComponent`
- Preuve :
  - `.SelectMany(x => x.GetTypes()).GroupBy(x => x.Name, StringComparer.InvariantCultureIgnoreCase).ToDictionary(g => g.Key, g => g.First(), …)` (395-398) ;
  - l'éditeur écrit le nom court : `node.Add("type", component.GetType().Name);` (`EditorEntityJsonSerializer.cs:368`) ;
  - `BuildDerivedTypes` passe par `GetLoadableTypes`, qui attrape `ReflectionTypeLoadException` (« An assembly whose dependencies do not all resolve still lists the types that load », 429-440), ce que `BuildTypeCache` ne fait pas.
- Faits :
  - Un composant est retrouvé par son nom court, sans tenir compte de la casse, parmi tous les types de toutes les assemblies non collectibles (376-392). En cas d'homonymes, le premier type du groupe gagne. L'ordre dépend de `AppDomain.GetAssemblies()`.
  - Si le type gagnant n'est pas un `EntityComponent`, `LoadComponent` le remplace par un `UnresolvedComponent` (319-331). Les données sont gardées, mais le composant ne fait plus rien.
  - Une assembly dont une dépendance manque fait lever `GetTypes()` pendant la construction du cache, et tout chargement de composant échoue.
  - Aucun homonyme de classe de composant n'a été trouvé dans les sources du dépôt (`rg` sur les déclarations `class`, hors tests ; le seul doublon trouvé, `CharacterControllerComponent`, est une classe `partial`).
- Hypothèses : les assemblies tierces chargées (MonoGame, bepu, MGUI, .NET) n'ont pas été examinées pour des homonymes.

### D5 — Les caches de `ElementFactory` sont écrits sans verrou alors que le code prévoit des lectures concurrentes
- Gravité : question
- Fichier : `CasaEngine/Framework/Assets/ElementFactory.cs:22, 133, 370-374, 407-414, 420, 442-451`
- Symbole : `ElementFactory.GetDerivedTypesFrom`, `InvalidateComponentCaches`
- Preuve : les commentaires « Register/UnregisterScriptAssembly null the field while another thread resolves » (133) et « InvalidateCaches can null the field from an AssemblyLoad event while another thread resolves a type » (407-408), alors que `cache[type] = derived;` (449) écrit dans un `Dictionary` partagé, sans verrou.
- Faits : les copies locales protègent les deux champs contre la mise à `null`. Elles ne protègent pas `_derivedTypesCache` contre deux écritures simultanées, que `Dictionary` ne supporte pas.
- Hypothèses : qu'un second thread appelle réellement `GetDerivedTypesFrom` (par exemple un chargement en arrière-plan de l'éditeur) n'a pas été vérifié.

### D6 — Le sérialiseur d'entités de l'éditeur perd en silence les réglages d'un composant qui n'a pas sa branche
- Gravité : mineur (risque de perte de données ; aucun composant actuel touché hors du cas que le code documente)
- Fichier : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:340-342, 365-369, 704-715, 733-739, 785-790`
- Symbole : `EditorEntityJsonSerializer.SaveComponentCore`, `SaveEntityComponent`
- Preuve :
  - `default: SaveEntityComponent(component, node);` (340-342), qui n'écrit que `id`, `name` et `type` (365-369) ;
  - la doc de deux branches raconte deux pertes passées : « its settings and control mode were silently dropped on every save » (737) et « every depth-sort setting was dropped on save » (789-790) ;
  - `StaticModelSubMeshComponent` : « its own cast_shadows and receive_shadows are never written » (708-709).
- Faits :
  - J'ai cherché par `rg` les classes de `CasaEngine/Framework` qui surchargent `Load(JObject`. Toutes ont une branche dans le `switch`, sauf `StaticModelSubMeshComponent` (le cas documenté, jugé inatteignable) et `PrimitiveComponent`, dont les dérivées ont leur branche.
  - Un nouveau composant qui lit des clés dans son `Load` sans les déclarer `[SerializedProperty]` (ADR-0118) les perd à la première sauvegarde, sans journal.
- Hypothèses : aucune.

### D7 — Trois sauvegardes lisent un champ privé par réflexion et écrivent une valeur vide si le champ disparaît
- Gravité : mineur (latent : les trois champs existent aujourd'hui)
- Fichier : `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:29, 1091`, `EditorEntityJsonSerializer.cs:20-21, 214, 468`
- Symbole : `EditorAssetJsonSerializer.SaveTexture`, `EditorEntityJsonSerializer.GetEntityReferences`, `SaveStaticSpriteComponent`
- Preuve :
  - `typeof(Texture).GetField("_texture2dAssetId", …)` (29), puis `TextureAssetIdField?.GetValue(texture) as Guid? ?? Guid.Empty` (1091) ;
  - `WorldEntityReferencesField?.GetValue(world) as IReadOnlyList<EntityReference> ?? Array.Empty<EntityReference>()` (214) ;
  - `StaticSpriteDataField?.GetValue(component) as SpriteData` (468).
- Faits :
  - Les champs existent : `Texture.cs:14`, `World.cs:31`, `StaticSpriteComponent.cs:22`.
  - Si l'un est renommé, la sauvegarde ne lève rien. Un `.texture` serait écrit avec `texture_asset_id` à `Guid.Empty`, et un monde sans aucune entité.
  - Un test fixe l'aller-retour du `.texture` (`CasaEngine.Tests/EditorServices/TextureAssetDocumentTests.cs:89`). Je n'ai pas cherché de test équivalent pour le monde.
- Hypothèses : aucune.

### D8 — Le catalogue et les documents sont réécrits sur place, sans fichier temporaire
- Gravité : question (perte de données possible si l'écriture est interrompue)
- Fichier : `CasaEngine.EditorServices/EditorAssetCatalogService.cs:93-95`, `EditorAssetWriterService.cs:69-73`
- Symbole : `EditorAssetCatalogService.Save`, `EditorAssetWriterService.SaveDocument`
- Preuve : `using StreamWriter file = File.CreateText(fileName);` puis `root.WriteTo(writer);`.
- Faits : `File.CreateText` tronque le fichier existant avant d'écrire. Le JSON est déjà construit en mémoire, mais l'écriture n'est ni faite dans un fichier temporaire ni suivie d'un remplacement.
- Hypothèses : un arrêt pendant l'écriture (plantage, disque plein) laisserait `AssetInfos.json` tronqué, donc un projet sans catalogue lisible.

### D9 — L'ordre des entrées écrites dans `AssetInfos.json` n'est pas fixé
- Gravité : mineur (§9.7, « ordre stable, données identiques d'une exécution à l'autre »)
- Fichier : `CasaEngine/Framework/Assets/AssetCatalog.cs:15`, `CasaEngine.EditorServices/EditorAssetCatalogService.cs:84-89`
- Symbole : `AssetCatalog.AssetInfos`, `EditorAssetCatalogService.Save`
- Preuve : `public static IEnumerable<AssetInfo> AssetInfos => _assetInfos.Values;`, énuméré tel quel par `Save`.
- Faits : le fichier suit l'ordre d'énumération d'un `Dictionary<Guid, AssetInfo>`. Aucun tri n'est appliqué.
- Hypothèses : la documentation de .NET ne garantit pas cet ordre (non relue pendant la session). Dans l'implémentation actuelle, une entrée ajoutée après une suppression prend la place libérée. Le fichier change alors d'ordre sans changement de contenu.

### D10 — `Texture2DLoader` et `EffectLoader` ouvrent l'asset en lecture-écriture
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs:19`, `EffectLoader.cs:26`
- Symbole : `Texture2DLoader.LoadAsset`, `EffectLoader.LoadAsset`
- Preuve : `using var fileStream = new FileStream(fileName, FileMode.Open);`, alors que `CompiledEffectCacheFile.cs:67` et `TextureAssetDocumentPanel.cs:424` passent `FileAccess.Read` et un partage explicite.
- Faits : le constructeur à deux arguments ne précise ni l'accès ni le partage.
- Hypothèses : d'après la documentation de .NET (non relue pendant la session), ce constructeur ouvre en `FileAccess.ReadWrite` avec `FileShare.Read`. Une image en lecture seule, ou ouverte en écriture par un autre programme, ne se chargerait donc pas.

### D11 — `TextureCubeLoader` : messages sans fichier, test mort et texture non libérée sur erreur
- Gravité : mineur (§9.7, contexte des erreurs d'assets)
- Fichier : `CasaEngine/Framework/Assets/Loaders/TextureCubeLoader.cs:37-40, 52-71, 82, 88, 106, 123-126, 204-218`
- Symbole : `TextureCubeLoader.LoadTextureCube`, `ReadHeader`, `DdsHeader.Create`
- Preuve :
  - `throw new InvalidDataException("The DDS header magic is missing.");` (82), et de même aux lignes 88, 106 et 125 : aucun nom de fichier ;
  - `DdsHeader.Create` passe toujours `true` pour `IsCubeMap` (204-218), donc `if (!header.IsCubeMap)` (37) ne peut pas être vrai ;
  - `var textureCube = new XnaTextureCube(...)` (52), puis `throw new EndOfStreamException(...)` (60), sans `Dispose`.
- Faits :
  - Un DDS qui n'est pas un cubemap est refusé à la ligne 125, par « Only DDS cubemaps with all six faces are supported. », sans nom de fichier. Le message « is not a cubemap » de la ligne 39 n'est jamais produit.
  - Un fichier tronqué laisse un `TextureCube` alloué et non libéré.
- Hypothèses : aucune.

### D12 — `CursorLoader` est du code mort
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Loaders/CursorLoader.cs:15-19, 22-28`, `AssetLoaderRegistry.cs:40`
- Symbole : `CursorLoader.LoadAsset`
- Preuve : `IntPtr? handle = LoadCursorFromFile(fileName); if (handle == null)`, puis `return null;` ; et dans le registre `//assetContentManager.RegisterAssetLoader(typeof(Cursor), new CursorLoader());`.
- Faits :
  - Un `IntPtr` converti en `IntPtr?` n'est jamais nul. Le test d'échec est donc mort, et la méthode rend toujours `null`.
  - Le handle Win32 obtenu n'est jamais libéré.
  - La classe est `internal` et n'est pas enregistrée.
- Hypothèses : aucune.

### D13 — `Acquire<T>` lève une `InvalidCastException` sans contexte quand le type ne correspond pas
- Gravité : mineur (§9.10, échouer tôt avec un message utile)
- Fichier : `CasaEngine/Framework/Assets/AssetContentManager.cs:76-79, 131-140`
- Symbole : `AssetContentManager.Acquire<T>`, `Replace<T>`
- Preuve : `asset = (T)cached;` (78) ; `Replace<T>` fait `_assets[id] = asset;` (135) sans contrôler le type de l'instance déjà présente.
- Faits :
  - Acquérir un id déjà en cache sous un autre `T`, ou après un `Replace` par un objet d'un autre type, lève la `InvalidCastException` du runtime, sans l'id ni les deux types.
  - Le cas le plus proche est le couple `Texture2D` (image) / `Texture` (document `.texture`), deux types enregistrés (`AssetLoaderRegistry.cs:32, 48`), mais sous des ids différents dans les imports (`EditorAssetImportService.cs:965-969`).
- Hypothèses : aucun appelant fautif n'a été trouvé. C'est un défaut de diagnostic, pas un plantage constaté.

### D14 — Une instance remplacée par `Replace` sort du collecteur et n'est jamais libérée par le gestionnaire
- Gravité : question
- Fichier : `CasaEngine/Framework/Assets/AssetContentManager.cs:124-140, 149-191`, ADR-0037:73-75
- Symbole : `AssetContentManager.Replace<T>`, `CollectUnreferenced`
- Preuve : la doc dit « the old instance is not disposed: its users are refreshed by whoever replaces it » (127-128). `CollectUnreferenced` ne libère que ce qui est dans `_assets` (178-182).
- Faits :
  - Après `Replace`, l'ancienne instance n'est plus dans `_assets`. Le collecteur ne la libère donc jamais, ni ses prises sur ses dépendances (un `Texture` tient son `Texture2D` par une prise, `Texture.cs:94`).
  - Seul celui qui remplace peut la libérer. Le cas de `Texture.AcquireCurrentImage` (153) remplace une instance déjà libérée par la perte du device.
  - Lié à D17 de `retrodoc-review-sprites.md` (une vignette remplace l'instance d'un sprite).
- Hypothèses : je n'ai pas vérifié, pour chaque appelant de `Replace` dans l'éditeur, que l'ancienne instance est libérée.

### D15 — Une énumération sérialisée accepte un nombre ou une valeur non définie
- Gravité : mineur (§9.7)
- Fichier : `CasaEngine/Core/Serialization/SerializedProperties.cs:114`, `JsonHelper.cs:189`
- Symbole : `SerializedProperties.ReadValue`, `JsonHelper.GetEnum`
- Preuve : `if (type.IsEnum) return Enum.Parse(type, token.GetString(), ignoreCase: true);` et `Enum.Parse<T>(element.GetString(), true)`.
- Faits :
  - Aucun `Enum.IsDefined` n'est appelé.
  - À l'inverse, `TextureAssetDocument.TryParseEnum` refuse les nombres (« A number would parse as an undefined member; only the names are accepted. », `TextureAssetDocument.cs:229-230`).
  - Même famille que D16 de `retrodoc-review-sprites.md` (`psx_semi_transparency`).
- Hypothèses : d'après la documentation de .NET (non relue pendant la session), `Enum.Parse` accepte une chaîne numérique, même hors des membres définis.

### D16 — Un modèle que le lecteur refuse reste copié et catalogué
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/EditorAssetImportService.cs:45, 59-67`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:421-432`
- Symbole : `EditorAssetImportService.ImportFile`, `FileOperationService.Import`
- Preuve :
  - `bool catalogChanged = EnsureFileAssetRegistered(destinationFilePath);` (45), avant toute lecture ;
  - le commentaire « A file that reader refuses is not imported » (60), puis `if (riggedModel == null) { return catalogChanged; }` (64-67) ;
  - côté appelant, `File.Copy(externalPath, destinationFile);`, puis `assetCatalogChanged |= …ImportFile(...)` et `EditorAssetCatalogService.Save();` (`FileOperationService.cs:422-431`).
- Faits :
  - Le fichier source refusé est copié dans le projet, entre au catalogue et le catalogue est sauvegardé. Seuls les assets dérivés ne sont pas écrits.
  - Une exception au milieu d'un import laisse dans le catalogue en mémoire les entrées déjà ajoutées par `EnsureAssetInfo` (`EditorAssetImportService.cs:1131`), sans sauvegarde (le `catch` de `FileOperationService.cs:437-441`).
- Hypothèses : ces entrées sont écrites par la sauvegarde suivante du catalogue, alors que leurs fichiers ne sont peut-être pas tous écrits.

### D17 — Les vues d'image de l'éditeur annoncent « pan » et « F », mais n'ont que le zoom à la molette
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs:125-136`, `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:461-472`, `WorldViewportPanel.cs:865, 880, 1492-1519, 2687`, `EditorViewportCameraController.cs:221-233`
- Symbole : `TextureAssetDocumentPanel.CreateContent`, `AssetPreviewPanel.CreateTextureViewport`
- Preuve :
  - `// ADR-0307: the image is a quad of the preview world, shown in the standard front 2D viewport (pan, zoom, F).` (`TextureAssetDocumentPanel.cs:125`) ;
  - `// A click selects the picture, so F frames it again; it cannot be moved.` (`AssetPreviewPanel.cs:461`) ;
  - les deux vues règlent `UseFront2dCamera = true` et appellent `SetWorldOverride(...)`.
- Faits :
  - `UsesCamera2d => _is2dViewMode && !HasWorldOverride` (`WorldViewportPanel.cs:2687`) vaut `false` avec un monde de remplacement. C'est donc le contrôleur 3D qui tourne, avec `!UseFront2dCamera` pour `allowFreeCameraMovement` (865).
  - Avec `allowFreeCameraMovement` à `false`, le contrôleur sort tout de suite et rend `null` (`EditorViewportCameraController.cs:221, 233`). Le cadrage par F exige `navigationResult.HasValue && …FocusRequested` (`WorldViewportPanel.cs:880`). Il n'y a donc ni panoramique ni cadrage par F.
  - Seul `OnViewportScrolled` agit : zoom à la molette (1492-1519). Le cadrage n'a lieu qu'à l'ouverture et au rechargement de l'image, par `FocusEntity` (`TextureAssetDocumentPanel.cs:444`, `AssetPreviewPanel.cs:472`).
  - C'est le même mécanisme que D35 de `retrodoc-review-sprites.md`, relevé là pour `SpritePreviewViewport`. Il touche ici deux autres fichiers.
- Hypothèses : aucune.

### D18 — Sérialiser un monde modifie ses références d'entités
- Gravité : question
- Fichier : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:35-40`, `EditorAssetWriterService.cs:48-51`
- Symbole : `EditorEntityJsonSerializer.SaveWorld`, `EditorAssetWriterService.TrySerializeAsset`
- Preuve : `entityReference.InitialLocalTransform.CopyFrom(entityReference.Entity.RootComponent.LocalTransform);` dans la boucle d'écriture. La doc de `TrySerializeAsset` dit : « The editor takes it as a snapshot of a document, for its history ».
- Faits : écrire ou capturer un monde recopie la pose courante de chaque entité dans `InitialLocalTransform`. C'est un effet de bord d'une opération de lecture.
- Hypothèses : je ne sais pas si une capture pour l'historique peut avoir lieu pendant que les entités sont déplacées par une simulation (Play) : appelants non lus.

### D19 — L'éditeur de texture alloue un `SamplerState` par modification, sans libérer les précédents
- Gravité : mineur
- Fichier : `CasaEngine.EditorServices/Textures/TextureAssetDocument.cs:76-82, 107, 168-184`, `CasaEngine/Core/Serialization/JsonHelper.cs:158`, `Texture.cs:242`
- Symbole : `TextureAssetDocument.TryApply`, `Clone`, `JsonHelper.GetSamplerState`
- Preuve : `SamplerState copy = Clone(source);` (107) puis `Texture.PreferredSamplerState = updated;` (81). `GetSamplerState` fait `var samplerState = new SamplerState();` à chaque chargement d'un `.texture`.
- Faits :
  - Ni l'ancien état ni l'état intermédiaire refusé (ligne 107, quand le parsing échoue après le clone) n'est libéré.
  - Le choix de ne jamais modifier l'état précédent est voulu et documenté (14-18).
- Hypothèses : `SamplerState` est une ressource graphique libérable de MonoGame (non relu dans ses sources). Le coût est faible : une instance par modification.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. J'ai cherché `psx`, `playstation`, `ps1`, `decomp`, `alundra`, `original binary`, `per frame` et `frame count` par `rg` dans tout le périmètre lu. Seul résultat : `EditorAssetJsonSerializer.cs:466-468`, qui écrit le `SpritePsxSemiTransparency` d'un `.sprite`. C'est la sérialisation de P1 de `retrodoc-review-sprites.md`, déjà établie là, et non une imitation propre à S09.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Plancher d'ambiante à 128/255 des matériaux importés « legacy »
- Fichiers : `CasaEngine/Framework/Assets/Loaders/LegacyImportedMaterialPresentation.cs:15-17, 25-29`, `LegacyMaterialImportProfile.cs:4-10, 45-75`
- Symboles : `LegacyImportedMaterialPresentationResolver.BrightAmbientFloor`, `AlphaCutoutCutoff`, `LegacyMaterialImportHint.BrightAmbient`
- Preuve : `private const float BrightAmbientFloor = 128f / 255f;`, `private const float AlphaCutoutCutoff = 0.35f;`, puis `ambientColor = Vector3.Max(ambientColor, brightAmbientFloor);`.
- Ce que la feature ferait : relever l'ambiante d'un matériau marqué « bright ambient » à 128/255, et couper l'alpha à 0,35 pour un matériau « alpha cutout ».
- Pourquoi c'est seulement une hypothèse : aucune source ne nomme la PSX ni la décompilation. La doc dit même « the contract itself stays generic and does not encode any game-specific naming rules » (`LegacyMaterialImportProfile.cs:36-38`), et les commits d'origine (`20c466fed`, `df6b1df85`, `e1ce96ae8`, du 2026-04-07) disent « generic ». La valeur 128 rappelle la convention « couleur neutre à 128 » relevée en H1 de `retrodoc-review-sprites.md`.
- Règle du temps écoulé : sans objet (calcul fait à l'import).
- Systèmes qui en dépendent : S12 (matériaux), S13 (modèles statiques importés), `RiggedModelToStaticModelConverter.cs:266-280`.
- Piste : demander à l'auteur d'où viennent « legacy », 128/255 et 0,35.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Chaîne de mipmaps construite par deux copies du même code
- Fichiers et symboles : A = `Texture2DLoader.CreateMipmappedTexture` ; B = `Texture.CreateMipmappedTexture`.
- Preuve : `Texture2DLoader.cs:36-70` et `Texture.cs:120-143`. Les deux font le même enchaînement :
  - test `Format != SurfaceFormat.Color` ;
  - `var level0Pixels = new Color[... Width * ... Height]; ...GetData(level0Pixels);` ;
  - `new Texture2D(device, w, h, true, SurfaceFormat.Color)` ;
  - `MipmapChain.UploadChain(mipmapped, level0Pixels)` avec `Dispose` sur échec.
- Ce qu'ils font en commun : copier le niveau 0 dans une texture qui a toute la chaîne. A libère en plus la source.
- Qui appelle A : `Texture2DLoader.LoadAsset` quand `GenerateMipmaps` vaut vrai, ce que seuls `StaticShadowValidationDemo.cs:320` et les tests règlent (`rg`). Le loader du registre a la valeur par défaut, `false`. Qui appelle B : `Texture.LoadMipmapped` et `Texture.OnDeviceReset` (ADR-0124).
- Systèmes qui en dépendent : S09, S12 (matériaux), la démo d'ombres.
- Piste : une méthode de `MipmapChain` qui prend une `Texture2D` source.

### X2 — Deux lecteurs d'une entrée du catalogue, dont l'un n'a pas d'appelant direct
- Fichiers et symboles : A = `AssetCatalog.ReadAssetInfo` (System.Text.Json) ; B = `AssetInfo.Load(JObject)` (Newtonsoft).
- Preuve : `AssetCatalog.cs:119-167` et `AssetInfo.cs:67-88`. Les deux lisent `id`, `name`, `file_name` et `asset_type`, et déduisent un nom ou un type manquant.
- Ce qu'ils font en commun : lire une entrée `asset_infos`. La règle « nom absent → nom du fichier sans extension ; type absent → extension » est écrite trois fois de plus : `AssetCatalog.NormalizeAssetInfo` (242-252), `EditorAssetImportService.EnsureAssetInfo` (1124-1128) et `EditorJsonSaveHelper.SaveAssetInfo` (22-24).
- Qui appelle A : `AssetCatalog.Load`, depuis `ProjectSettingsHelper.cs:69`. Qui appelle B : Serena ne trouve que des appels par l'interface `ISerializable` (`ElementFactory.Load<T>`, `AssetLoader<T>.LoadAsset`), et aucun `AssetLoader<AssetInfo>` n'est enregistré (`AssetLoaderRegistry.cs`).
- Systèmes qui en dépendent : S09.
- Piste : B semble être un reste d'avant le commit `78f875bfe` (« Stream-parse the asset catalog »), à confirmer.

### X3 — Deux loaders de son, dont l'un est obsolète et sans appelant
- Fichiers et symboles : A = `SoundEffectLoader` (`[Obsolete]`) ; B = `AudioClipLoader`.
- Preuve : `SoundEffectLoader.cs:23` (« Use AudioClipLoader, which produces a backend neutral PcmAudioClip (ADR-0055). »). Les deux ont le même `IsSoundFile` en boucle `foreach` (`SoundEffectLoader.cs:110-123`, `AudioClipLoader.cs:42-55`).
- Ce qu'ils font en commun : charger un `.wav` comme `IAudioClip`.
- Qui appelle A : seulement `CasaEngine.Tests/Audio/SoundEffectLoaderTests.cs` (`rg`). Qui appelle B : le registre (`AssetLoaderRegistry.cs:35`).
- Systèmes qui en dépendent : S20 (audio).
- Piste : supprimer A et son test, sur décision de l'auteur.

### X4 — Sept loaders JSON refont `AssetLoader<T>`
- Fichiers et symboles : A = `AssetLoader<T>.LoadAsset` ; B = `AudioMixerAssetLoader`, `CutsceneAssetLoader`, `DialogueAssetLoader`, `EnvironmentAssetLoader`, `MaterialAssetLoader`, `ParticleEffectAssetLoader` et `SoundAssetLoader`.
- Preuve : `AssetLoader.cs:9-24` (`JObject.Parse(File.ReadAllText(fileName)); var asset = new T(); asset.Load(jsonDocument);`, avec `catch` qui journalise et rend `null`). Les sept B ont le même corps (par exemple `MaterialAssetLoader.cs:12-26`). Les sept types dérivent de `ObjectBase : ISerializable` (`rg` sur leurs déclarations, `ObjectBase.cs:6`), donc remplissent la contrainte de A.
- Ce qu'ils font en commun : tout. Seuls le préfixe du message d'erreur et `IsFileSupported` diffèrent (A rend toujours `false`, `AssetLoader.cs:26-29`).
- Qui appelle A et B : `AssetLoaderRegistry.RegisterLoaders` (lignes 42-62).
- Systèmes qui en dépendent : S11, S12, S19, S20, S22, S23.
- Piste : un `AssetLoader<T>` qui reçoit l'extension.

### X5 — Vue d'image construite deux fois dans l'éditeur, et décodage de l'image hors du gestionnaire d'assets
- Fichiers et symboles : A = `TextureAssetDocumentPanel.CreateContent` et `RefreshImage` ; B = `AssetPreviewPanel.CreateTextureViewport` et `TryLoadImage`.
- Preuve :
  - `TextureAssetDocumentPanel.cs:126-135` contre `AssetPreviewPanel.cs:460-470` : même `new TexturePreviewWorld(...)` et même `WorldViewportPanel` avec `EnablePreviewSelection = true, EnablePreviewGizmo = false, ShowEditorOverlays = false, UseFront2dCamera = true`, puis `SetWorldOverride` ;
  - `TextureAssetDocumentPanel.cs:424-431` contre `AssetPreviewPanel.cs:481-490` : même `new FileStream(..., FileMode.Open, FileAccess.Read, FileShare.ReadWrite)`, même `Texture2D.FromStream`, même filtre d'exceptions et même message « The image cannot be shown: … could not be decoded ».
- Ce qu'ils font en commun : décoder un fichier image et le montrer en quad dans la vue de face 2D. Les deux décodent l'image eux-mêmes, en dehors de `AssetContentManager` et de `Texture2DLoader`, qui a son propre chemin (`Texture2DLoader.cs:19-21`).
- Qui appelle A : `GameEditor.TryOpenTextureAsset` (`GameEditor.cs:5792-5815`). Qui appelle B : le document d'aperçu générique (appelant non relu).
- Systèmes qui en dépendent : S09 (document de texture), S31 (Content Browser, aperçu).
- Piste : un helper partagé de vue d'image. Le commentaire faux sur F est le même dans les deux (D17).

### 3.2 Candidats

### C1 — Deux bibliothèques JSON pour le catalogue
- Fichiers et symboles : A = `AssetCatalog.ParseAssetInfos` (System.Text.Json, `Utf8JsonReader`) ; B = `EditorAssetCatalogService.Save` (Newtonsoft, `JObject`, `JsonTextWriter`).
- Preuve : `AssetCatalog.cs:1-2, 68-73` et `EditorAssetCatalogService.cs:2-3, 81-95`.
- Ce qu'ils font en commun : le même fichier `AssetInfos.json`, lu par A et écrit par B. Tous les autres assets sont lus avec Newtonsoft (`JsonHelper`, `AssetLoader<T>`).
- Qui appelle A : `ProjectSettingsHelper.cs:69`. Qui appelle B : `GameEditor.cs:3023` et `FileOperationService.cs:431`, entre autres (`rg`, 19 sites).
- Systèmes qui en dépendent : S09, S28, S31.
- Piste : complémentaires plutôt que doublons. Le commit `78f875bfe` a remplacé la lecture par un parseur en flux pour la vitesse. À trancher par l'auteur.

## 4. Réponses aux points de la fiche S09

1. Périmètre (96 fichiers, `Constants.FileNameExtensions.*` « non vérifié ») : les 11 fichiers directs, les 25 de `Loaders/` et `Textures/Texture.cs` sont lus. Les valeurs de `Constants.FileNameExtensions` ne sont toujours pas lues. Reste ouvert.
2. `ElementFactory.LoadComponent<T>` (« corps non lu ») : lu (`ElementFactory.cs:315-332`). Un type inconnu ou du mauvais type est journalisé avec le nom et l'id du composant, puis remplacé par un `UnresolvedComponent` (ADR-0119). Voir D4 pour la résolution du nom.
3. `JsonHelper` (« lu lignes 9-30 ») : lu en entier. C'est la cause commune des clés absentes sans contexte (D1).
4. `SerializedProperties` (ADR-0118) : lu. Le cache est un `ConditionalWeakTable` (ligne 31). Voir D15.
5. `EditorAssetImportService` (« détail non vérifié ») : lu en entier. Il écrit `.texture` (enveloppes), `.material`, `.staticModel`, `.skeleton`, clips d'animation, `.model` (maillage skinné), tilesets et tilemaps (Tiled), et copie les images et les `.dds`. Je n'ai vu dans ce fichier aucune écriture de `.anim2d` ni de `.sprite` : la fiche est corrigée sur ce point.
6. `EditorAssetCatalogService` (« AssetInfos.json à la racine du projet, ligne 80 ») : confirmé (`EditorAssetCatalogService.cs:80`). Voir D8 et D9.
7. Partiel `AssetContentManager.cs:69-73` (`InvalidOperationException` pour `Entity`) : confirmé, par conception (ADR-0037).
8. Partiel `TextureCubeLoader.cs:44, 49, 125, 207, 221` : confirmé. S'y ajoute le test mort de la ligne 37 (D11).
9. Partiel `CursorLoader` non enregistré : confirmé, et sa méthode rend toujours `null` (D12).
10. Partiel `SerializedProperties` (`InvalidOperationException`, doc lignes 19-20) : confirmé, aux lignes 34-35 et 146-159 (propriété non publique, type non supporté, clé en double).
11. E6, aucun marqueur dans `CasaEngine.EditorServices/` : confirmé pour les fichiers lus (`rg "TODO|FIXME|XXX|HACK|NotImplemented"`, aucun résultat).
12. Mentions PSX établies (« rien ») : confirmé, rien de propre à S09 (section 2.1).
13. Soupçons PSX (« rien ») : un soupçon faible est ajouté, H1.
14. Doublon candidat System.Text.Json / Newtonsoft : laissé ouvert, C1. S'y ajoute X2 (deux lecteurs d'une entrée).
15. Doublon candidat `Texture2DLoader` / `AssetLoader<Texture>` : écarté comme doublon. Le premier décode une image (`Texture2D`). Le second lit le document `.texture` (sampler, mipmaps, id de l'image), qui tient son image par une prise (`Texture.cs:94`). Les deux sont complémentaires. En revanche, la génération des mipmaps est dupliquée (X1).
16. Doublon candidat `EditorAssetImportService.cs:948-956, 960, 1003` : écarté. `File.WriteAllBytes` (956) sert le mode « contenu » (octets d'une image intégrée ou fournie par `readImage`), et `File.Copy` (960, 1003) le mode « fichier ». Ce sont deux sources, pas deux fois la même chose. Autre constat : tous les appelants passent `avoidExistingDestinationFileCollisions` à `true` (lignes 186, 645, 655, 711). La branche `false` de `ImportTexture` et `ImportTextureCube` est donc morte.
17. Doublon candidat `AssetPreviewPanel` / `TextureAssetDocumentPanel` : confirmé en partie, X5 (même vue et même décodage). Les deux panneaux restent distincts par leur rôle : aperçu en lecture seule contre édition du sampler avec historique.
18. Constats déjà consignés à citer : D6 de `retrodoc-review-sprites.md` (cause établie en D1), D17 du même audit (lié à D14), D32 du même audit (le sérialiseur écrit le viewport tel quel : `EditorEntityJsonSerializer.cs:405-409`, relu, conforme à D32), et les D5 des audits `world-and-entities`, `cameras-and-views` et `input` (cause commune en D1).
19. Point « vu en passant » (`TextureAssetDocumentPanel.cs:125`, « pan, zoom, F ») : infirmé. La vue n'a ni panoramique ni touche F, seulement le zoom à la molette et un cadrage à l'ouverture (D17). Le même commentaire faux est dans `AssetPreviewPanel.cs:461`.
20. Outil d'éditeur (undo/redo, sauvegarde) : confirmé. `TryApplySamplerEdit` passe par `DocumentInspectorHistory` (`TextureAssetDocumentPanel.cs:294`). `SaveDirtyTextureDocuments` n'écrit que les documents modifiés (`GameEditor.cs:6965-6969`). Rouvrir un `.texture` déjà ouvert ne relit pas le fichier (`GameEditor.cs:5803-5816`) : le défaut D24 des sprites n'existe pas ici.

## 5. Rattachements (P21)

- `SoundEffectLoader` et `AudioClipLoader` : ils dépendent de `Framework/Audio` (décodeurs, `PcmAudioClip`, `MonoGameAudioClip`) et iraient mieux en S20 (audio). Le registre peut rester en S09.
- `LegacyMaterialImportProfile.cs`, `LegacyImportedMaterialPresentation.cs` et `StaticModelImportResult.cs` : ce sont des types d'import de modèles 3D. Ils ne servent qu'à `RiggedModelToStaticModelConverter` et à `EditorAssetImportService` (S13 pour le modèle, S12 pour les matériaux). Ils seraient mieux en S13.
- `ScriptTypeResolutionException` et `ScriptTypeResolutionTolerance`, et la partie « script objects » d'`ElementFactory` (lignes 42-307, ADR-0075) : ils résolvent les types de scripts de gameplay et iraient mieux en S07 (scripts et coroutines).
- `CompiledEffectCacheFile` (ADR-0297) : c'est le format du cache des effets compilés, qu'écrit `CasaEngine.Shaders`. Il serait mieux en S12 (matériaux et shaders).
- `EditorEntityJsonSerializer` : il sérialise les composants de tous les systèmes. Le garder en S09 se tient, mais chaque branche relève du système de son composant.

## 6. Limites de lecture

- Je n'ai lu ni les sérialiseurs de format délégués (`MaterialAssetJsonSerializer`, `ParticleEffectAssetJsonSerializer`, `CutsceneAssetJsonSerializer`, `SkeletonAssetJsonSerializer`, `AnimationClipAssetJsonSerializer`, `SkinnedMeshAssetJsonSerializer`, `EditorAudioMixerAssetJsonWriter`, `MaterialSlotOverrideJsonSerializer`), ni `CasaEngine.EditorServices/Import/` (sauf 245-285), `Tiled/` et `AssetPreview/`.
- Je n'ai pas relu les `Load` des formats en face de chaque écriture de `EditorAssetJsonSerializer` : l'aller-retour n'est contrôlé que pour `.texture` (tests) et `TileData` (« collision » écrit `"null"` et relu par `ToString() != "null"`, `TileData.cs:32-33`).
- `AssetPreviewPanel.cs` n'est lu qu'en partie, `GameEditor.cs` et `WorldViewportPanel.cs` par extraits.
- Les comportements de .NET (D9, D10, D15) et de Newtonsoft (D1) viennent de leur documentation, que je n'ai pas relue pendant la session.
- Les appelants ont été cherchés par `rg` et, pour `AssetInfo.Load`, par Serena. CodeGraph n'a pas servi. L'absence d'un appelant n'est pas une preuve absolue.
- Je n'ai pas cherché d'homonymes de composants dans les assemblies tierces (D4), ni vérifié que les appelants de `Replace` libèrent l'ancienne instance (D14), ni lu les appelants de `TrySerializeAsset` (D18).
- Aucun build, aucun test, aucun lancement de l'éditeur.

## 7. Décompte

- Défauts (D) : 19 (1 bloquant, 2 majeurs, 12 mineurs, 4 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 5
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D20 à D27) : 8 (1 bloquant, 2 majeurs, 5 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.18), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `14837dac0`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D20 — L'index du catalogue par nom de fichier écrase les doublons, et une suppression retire la clé d'un autre asset
- Gravité : mineur (latent : aucun catalogue du dépôt n'a de `file_name` en double, et `EnsureAssetInfo` réutilise l'entrée existante)
- Fichier : `CasaEngine/Framework/Assets/AssetCatalog.cs:11, 29, 44-48, 194`
- Symbole : `AssetCatalog.AddEntry`, `GetByFileName`, `RemoveInternal`
- Preuve : `_assetInfosByFileName[assetInfo.FileName] = assetInfo;` (29) ; `_assetInfosByFileName.Remove(assetInfo.FileName);` (194).
- Faits :
  - Même mécanisme que D2, sur un autre dictionnaire et avec d'autres appelants ; D2 ne cite que l'index par nom (lignes 28, 193, 225, 235). Ce n'est donc pas le même défaut.
  - `GetByFileName` sert au chargement d'un monde (`GameManager.cs:151`), aux pages d'une police (`AssetContentManager.cs:327`) et à l'import (`EditorAssetImportService.cs:1116`).
  - La clé est sensible à la casse et au séparateur.
- Hypothèses : aucune.

### D21 — `AssetContentManager.RootDirectory` est écrit mais jamais lu
- Gravité : mineur (réglage mort qui fait croire à une racine de résolution)
- Fichier : `CasaEngine/Framework/Assets/AssetContentManager.cs:30, 36`, `CasaEngine/Framework/Application/CasaEngineGame.cs:538`
- Symbole : `AssetContentManager.RootDirectory`, `ResolveAssetPath`, `ProjectRoot`
- Preuve : `AssetContentManager.RootDirectory = ContentPath;` (CasaEngineGame.cs:538). La résolution passe par `RuntimeContext.GetAssetPath` ou `ProjectRoot` (AssetContentManager.cs:294-302, 312-314). `rg RootDirectory` ne trouve aucun lecteur de cette propriété ; les lignes 541 et 565 portent sur `Content.RootDirectory`, la propriété du ContentManager de MonoGame.
- Faits : les fichiers d'assets sont toujours résolus contre le chemin du projet.
- Hypothèses : aucune.

### D22 — Un dossier importé dans le Content Browser est copié sans que ses fichiers entrent au catalogue
- Gravité : mineur (les fichiers copiés n'ont pas d'id et ne peuvent pas être acquis)
- Fichier : `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:414-418, 1292-1307`
- Symbole : `FileOperationService.Import`, `CopyDirectory`, `TryImportOperation`
- Preuve : `if (Directory.Exists(externalPath)) { … CopyDirectory(externalPath, destinationDirectory); }`, sans `ImportFile` ni `EnsureFileAssetRegistered`. Par contraste, la copie interne appelle `RegisterAssetsUnderPaths(createdPaths)` (l. 193).
- Faits :
  - `TryImportOperation` (l. 221-238) ne fait que relever les entrées ajoutées.
  - Le dialogue d'import ne choisit que des fichiers (`ContentBrowserPanel.cs:1127-1132`). Un dossier n'arrive que par un dépôt de l'OS (l. 1146-1168, 1209-1227).
  - L'opération d'historique « Import » ne retient alors aucune entrée de catalogue (`GetAddedAssetEntries`, `FileOperationService.cs:1267-1279`), et aucune carte Tiled ni aucun modèle du dossier n'est converti (la branche fichier, l. 419-424, appelle `EditorAssetImportService.ImportFile`, la branche dossier non).
- Hypothèses : aucune autre voie n'enregistre plus tard ces fichiers (seuls appelants de `EnsureFileAssetRegistered` : l'import et le collage, par `rg`).

### D23 — Une propriété non publique marquée `[SerializedProperty]` est ignorée sans erreur
- Gravité : mineur (§9.10, échouer tôt sur un usage développeur invalide ; la doc du code promet une exception)
- Fichier : `CasaEngine/Core/Serialization/SerializedProperties.cs:34-35, 136, 146-149`
- Symbole : `SerializedProperties.BuildMembers`, `GetMembers`
- Preuve :
  - `declaringType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)` (136) ne rend que les propriétés qui ont un accesseur public ;
  - la doc annonce « A marked property is not public read-write … a developer error reported » (34-35).
- Faits :
  - Une propriété `internal` ou `private` marquée n'est ni lue ni écrite, car `EditorSerializedPropertyWriter.cs:19` passe aussi par `GetMembers`. Elle ne lève rien.
  - Le test ne couvre que le setter privé (`SerializedPropertiesTests.cs:76-77, 253`).
- Hypothèses : aucune.

### D24 — L'import d'un modèle peut réécrire l'enveloppe `.texture` d'une autre image de même nom de base
- Gravité : bloquant (perte de données et résultat faux : le `.texture` existant est réécrit et désigne une autre image ; déclenchement étroit)
- Fichier : `CasaEngine.EditorServices/EditorAssetImportService.cs:948-951, 963-972, 1059-1072, 1114-1120`, `CasaEngine.EditorServices/EditorAssetWriterService.cs:68-73`
- Symbole : `EditorAssetImportService.ImportTexture`, `CreateUniqueImportedFileName`, `EnsureAssetInfo`
- Preuve :
  - l'unicité ne teste que le nom de l'image (`IsExistingDifferentPath(Path.Combine(targetDirectory, candidate), …)`, 1066) ;
  - l'enveloppe est `Path.ChangeExtension(copiedTextureRelativePath, ".texture")` (967) ;
  - `EnsureAssetInfo` renvoie l'entrée existante de ce chemin (1116-1119) ;
  - `SaveDocument` ouvre avec `File.CreateText` (EditorAssetWriterService.cs:69).
- Faits :
  - Si `wood.jpg` est importée dans un dossier qui contient déjà `wood.png` et `wood.texture`, ou si deux matériaux d'un même modèle citent `wood.png` et `wood.jpg`, `wood.texture` est réécrit avec l'id de la nouvelle image. Son sampler est perdu, et ses utilisateurs affichent l'autre image.
  - Le dossier des textures est celui du modèle (l. 620).
- Hypothèses : non reproduit par un test.

### D25 — Après une annulation ou un rétablissement, la ligne d'état du document de texture donne l'état modifié d'avant
- Gravité : mineur (seul le message est faux ; le ` *` de l'onglet est mis à jour ensuite et reste juste)
- Fichier : `CasaEngine.Editor/Controls/TextureAssetDocumentPanel.cs:469-475`
- Symbole : `TextureAssetDocumentPanel.OnDocumentChanged`, `DocumentInspectorHistory.Apply<T>`, `EditorHistoryStack.Undo` et `Redo`
- Preuve :
  - `SetStatus(IsModified ? "Sampler changed (not saved)" : "Sampler is as saved");` (474), appelé depuis la commande : `set(before); _changed(true);` (`DocumentInspectorHistory.cs:169-173`) et `set(after); _changed(...)` (165-166) ;
  - `EditorHistoryStack.cs:88-91` : `entry.Command.Undo();` puis seulement `OnStackChanged(...)` (de même 103-106 pour Redo) ;
  - la révision courante n'est mise à jour que sur cet événement (`EditorDirtyStateService.cs:71-83`).
- Faits : `IsModified` est lu avant que l'état modifié suive l'annulation. Après une modification puis une annulation, la ligne dit « Sampler changed (not saved) » alors que le document est revenu à l'état sauvegardé. Après le rétablissement, elle dit « Sampler is as saved » alors qu'il est modifié. Le titre de l'onglet, mis à jour par `GameEditor.cs:7334-7338` sur le même événement, est juste.
- Hypothèses : non rejoué dans l'éditeur. Les autres panneaux qui lisent `IsModified` dans leur rappel de `DocumentInspectorHistory` n'ont pas été examinés.

### D26 — L'import d'une carte Tiled peut réécrire le `.tileMap` et les `.tileset` d'une autre carte du même dossier
- Gravité : majeur (résultat faux : une autre carte, qui garde les mêmes ids, charge les tiles de la nouvelle ; déclenchement plus étroit que D24)
- Fichier : `CasaEngine.EditorServices/EditorAssetImportService.cs:167-168, 173, 194-200, 205-210, 376-384, 1029-1042, 1114-1120`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:419-423, 683-699`
- Symbole : `EditorAssetImportService.ImportTiledMapDocument`, `CreateTileSetFileName`, `CreateUniqueImportedFileName(string, HashSet<string>)`, `EnsureAssetInfo` ; `FileOperationService.GetUniqueDestinationPath`
- Preuve :
  - `var tileMapFullPath = Path.ChangeExtension(destinationFilePath, Constants.FileNameExtensions.TileMap);` (205) ;
  - `return CreateUniqueImportedFileName(mapBaseName + Constants.FileNameExtensions.TileSet, usedTileSetFileNames);` (380) et `SanitizeFileName(tiledTilesetName) + …TileSet` (383) : la surcharge des l. 1029-1042 ne teste que l'ensemble `usedTileSetFileNames`, créé neuf à chaque import (173) ;
  - `EnsureAssetInfo` rend l'entrée existante du chemin (1116-1119), puis `SaveDocument` réécrit le fichier (200, 210) ;
  - l'unicité de la copie compare le nom avec son extension (`GetUniqueDestinationPath`, l. 687-690).
- Faits :
  - Si l'on importe `level.tmj` dans un dossier où `level.tmx` a déjà été importé, la copie garde le nom `level.tmj` (l'extension diffère), puis `level.tileMap` et, avec un seul tileset, `level.tileset` sont réécrits sous les ids de la première carte.
  - Une carte à plusieurs tilesets écrit `<tileset>.tileset` dans le dossier de la carte (168, 195). Un tileset de même nom, venu d'une autre carte du dossier, est réécrit avec les données et la texture de la nouvelle.
  - Les images passent par `ImportTexture` avec `true` (180-187) : elles ne sont pas écrasées, mais leur enveloppe est exposée à D24.
- Hypothèses : non reproduit par un test ni dans l'éditeur. Que le cas d'un tileset partagé entre cartes (réécrit avec le même contenu) soit voulu n'est pas établi.

### D27 — L'image intégrée d'un modèle réécrit le fichier `<modèle>-image-<n>` déjà présent dans le dossier
- Gravité : majeur (résultat faux : un autre modèle, qui garde les mêmes ids, affiche la nouvelle image, ou bien un fichier de l'auteur est écrasé ; le déclenchement est étroit, comme pour D26)
- Fichier : `CasaEngine.EditorServices/EditorAssetImportService.cs:633-646, 948-949, 952-956, 965-972, 1059-1078, 1114-1120`, `CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs:186-211`, `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs:683-699`
- Symbole : `EditorAssetImportService.ImportTextureAssets` (fonction locale `ImportModelTexture`), `ImportTexture`, `CreateUniqueImportedFileName(string, string, string, HashSet<string>)`, `IsExistingDifferentPath`, `EnsureAssetInfo` ; `RiggedModelToStaticModelConverter.ResolveTexturePath`
- Preuve :
  - Le chemin d'une image intégrée est `<dossier du modèle>/<modèle>-image-<index><ext>` (`RiggedModelToStaticModelConverter.cs:207-209`). Il est passé comme `sourceTexturePath` avec `texturesDirectory` = ce même dossier (`EditorAssetImportService.cs:620, 640-641`).
  - `IsExistingDifferentPath` renvoie `false` quand le candidat est le chemin source (l. 1076-1077). Le nom n'est donc jamais changé.
  - `File.WriteAllBytes` écrase le fichier (l. 956, commentaire « an existing file is overwritten »).
  - `EnsureAssetInfo` renvoie l'entrée déjà présente de l'image et de `<modèle>-image-<n>.texture` (l. 965, 969, 1116-1119), puis le `.texture` est réécrit (l. 972).
  - `GetUniqueDestinationPath` ne distingue que le nom complet, extension comprise (`FileOperationService.cs:687-690`) : `hero.glb` importé à côté de `hero.gltf` garde le nom de base `hero`.
- Faits : importer un modèle dont une image est intégrée, dans un dossier qui contient déjà un fichier `<modèle>-image-<index>.<ext>`, réécrit ce fichier et son `.texture` sous les ids déjà présents. Ce fichier peut venir d'un modèle de même nom de base et d'une autre extension, ou être un fichier de l'auteur. Aucun test ne reproduit ce cas.
- Hypothèses : un `.gltf` dont les images sont en data URI produit lui aussi des images intégrées (`SourcePath` vide, l. 195). C'est peut-être aussi le cas d'un `.fbx` converti, ce que je n'ai pas vérifié. Ce défaut est voisin de D24, mais ici c'est le fichier image lui-même qui est écrasé, et pas seulement le `.texture`.
