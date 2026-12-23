# Revue du système S11 — Environnement, ciel et lens flare

- Date : 2026-12-23
- Commit lu : `e8e399abb`
- Objet : audit de revue du système S11, Environnement, ciel et lens flare, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.21). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S11 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `27943db1c` au départ de la session (`HEAD` est passé à `cd06e20b1` pendant la lecture, par d'autres sessions ; aucun fichier du périmètre n'a été relu après ce changement). Aucun build, test, démo ni éditeur lancé. Critères : correction, `AGENTS.md` §9 (surtout §9.2, §9.3, §9.4, §9.7, §9.10), règle par chemin `.claude/rules/rendering.md` (« aucune allocation pendant le rendu », « logs uniquement au chargement »). Aucune spec OpenSpec n'existe pour ce système. ADR lues : 0110 (en-tête et décision, recherche par mots-clés) ; 0106, 0261, 0262, 0319 citées par le code, lues par leur nom de fichier seulement.

**Lu en entier :**

| Fichier | Lignes |
|---|---|
| `CasaEngine/Framework/Rendering/Environment/` : 31 des 35 fichiers (`AcquiredAssetHandleCache`, `AmbientSource`, `BrdfLookupTable`, `EnvironmentAsset`, `EnvironmentAssetJsonSerializer`, `EnvironmentAssetLookup`, `EnvironmentBackgroundMode`, `EnvironmentLightingResolver`, `EnvironmentLightingSanitizer`, `EnvironmentResolver`, `EnvironmentShaderBinder`, `EnvironmentType`, `GeneratedAssetHandleCache`, `IblCache`, `IblCubeGenerator`, `PanoramaEnvironmentGenerator`, `PhysicalAtmosphereEnvironmentGenerator`, `PhysicalAtmosphereSettings`, `PhysicalAtmosphereSettingsJsonSerializer`, `ProceduralSkyEnvironmentGenerator`, `ProceduralSkySettings`, `ProceduralSkySettingsJsonSerializer`, `ReflectionProbe`, `ReflectionProbeCollection`, `ReflectionProbeResolver`, `ReflectionProbeSelector`, `ResolvedEnvironmentCache`, `ResolvedEnvironmentSettings`, `ResolvedReflectionProbe`, `SkyCubemapRenderer`, `WorldEnvironmentSettings`) | 3 491 |
| `CasaEngine/Framework/Rendering/SkySettings.cs` | 37 |
| `CasaEngine/Framework/Rendering/ProceduralSkyCubeFactory.cs` | 107 |
| `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs` | 218 |
| `CasaEngine/Framework/Rendering/LensFlareLayout.cs` | 151 |
| `CasaEngine/Framework/Rendering/LensFlareOcclusion.cs` | 275 |
| `CasaEngine/Framework/Rendering/OpenGlSeamlessCubeMaps.cs` | 48 |
| `CasaEngine/Framework/Rendering/Draw/SkyPass.cs` | 31 |
| `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs` | 538 |
| `CasaEngine/Framework/Scene/Entities/Components/LensFlareComponent.cs` | 323 |
| `CasaEngine/Framework/Scene/Entities/Components/LensFlareElement.cs` | 44 |
| `CasaEngine/Framework/Assets/Loaders/EnvironmentAssetLoader.cs` | 27 |
| `CasaEngine/Content/Shaders/SkyCubemap.fx` | 53 |
| `CasaEngine/Content/Shaders/LegacySkyCube.fx` | 41 |

Total : 5 384 lignes.

**Lu en partie (preuve d'usage ou frontière) :**
- `Environment/ColorPipelineSettings.cs`, `TonemapOperator.cs`, `ColorPipelineMode.cs`, `AntiAliasingMode.cs` : lus en entier par `retrodoc-review-render-pipeline.md` (S10) ; ici seulement `ColorPipelineSettings.cs:200-208` (`Load` accepte `null`). Non relus.
- `CasaEngine/Framework/Rendering/Shadows/ShadowSettings.cs:204-212` (`Load` accepte `null`).
- `CasaEngine/Content/Shaders/ColorPipeline.fxh` : lignes 6, 18-27 (`DecodeColor`) par `rg`.
- `CasaEngine/Core/Serialization/JsonHelper.cs:15-40, 92-130` (`GetGuid`, `GetSingle`, `GetInt32`, `GetVector3`, `GetColor`).
- `CasaEngine/Framework/Application/CasaEngineGame.cs:427-456, 478-492, 1030-1050` (création du renderer de flare, `BeginView`, `OpenGlSeamlessCubeMaps.Enable`, rechargement de `SkyCubemap`).
- `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:290-330` (contexte de rendu, `SkipSky`) ; lignes 26, 133, 230 par `rg`.
- `CasaEngine/Framework/Scene/World/World.cs:189-190, 1431-1440, 1474-1485`.
- `CasaEngine.Editor/Controls/EntityDetailsPanel.cs:1190-1240, 1320-1349` (inspecteur de l'environnement du monde).
- `CasaEngine/Framework/Rendering/ViewBackgroundRendererComponent.cs:1-20`.
- `CasaEngine/Framework/Rendering/RenderPipeline.cs` : lignes 60, 63, 197, 285-299, 367, 495, 505-506 par `rg` (S10, déjà revu).
- `CasaEngine.Tests/Rendering/ColorPipelineShaderCoverageTests.cs:220-230` (preuve d'usage de `LegacySkyCube.fx`).
- `git log` et `git show --stat 850f2cb2d` (origine de `LegacySkyCube.fx`, `SkyBackgroundViewPipeline`, `ProceduralSkyCubeFactory`, `SkySettings`).
- Modèles et sources : fiche S11 (`docs/audits/retrodoc-audit-systems.md:349-375`), `retrodoc-review-render-pipeline.md` (en entier), `retrodoc-review-sprites.md` (titres, lignes 270-300), `.claude/rules/rendering.md`.

**Non lu :** `CasaEngine/Content/Shaders/IblConvolution.fx` (228 lignes ; seuls son rôle et ses techniques sont vus depuis `IblCubeGenerator.cs:43-51`) ; les parties IBL de `LitPbr.fx`, `Pbr.fxh` et `Lighting.fxh` (S12) ; les démos `EnvironmentShowcaseDemo`, `LensFlareDemo`, `MaterialDemo`, `ColorPipelineDemo` (seulement les lignes trouvées par `rg MarkDirty` et `rg ProceduralSkyCubeFactory`).

## 1. Défauts de code

### D1 — `SkyBackgroundViewPipeline` ne rend pas l'état du GPU qu'il change
- Gravité : majeur (AGENTS.md §9.4, « toujours restaurer l'état du `GraphicsDevice` après un changement temporaire »)
- Fichier : `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:36-38, 104-108, 146-151`
- Symbole : `SkyBackgroundViewPipeline.DrawBackground`, `SkyBackgroundViewPipeline.DrawSun`
- Preuve :
  - `_spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);` (ligne 104) ;
  - `_spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone);` (ligne 146), puis `_spriteBatch.End();` (ligne 151) ;
  - `DrawBackground(in frame); _inner.RenderView(graphicsDevice, view, in frame, renderers);` (lignes 37-38).
- Faits :
  - Aucune des deux méthodes ne lit ni ne remet `BlendState`, `DepthStencilState`, `RasterizerState` ou `SamplerStates[0]` ; le pipeline enveloppé démarre donc après le dessin du soleil.
  - Les autres dessinateurs du système sauvent et remettent ces états : `SkyCubemapRenderer.Draw` (`SkyCubemapRenderer.cs:53-56, 85-91`), `LensFlareRendererComponent.DrawRegistered` (`LensFlareRendererComponent.cs:356-359, 379-382`).
- Hypothèses : que `SpriteBatch.Begin`/`End` de MonoGame laisse ces états posés sur le device n'est pas vérifié dans les sources de MonoGame ; que le pipeline enveloppé (`DefaultViewPipeline`) repose tous ses états n'est pas vérifié. Si `End` laisse `BlendState.Additive` et `DepthStencilState.None`, un renderer qui ne pose pas lui-même ces états dessine en additif et sans profondeur.

### D2 — Chargement de l'environnement du monde et des réglages de ciel sans validation ni contexte
- Gravité : majeur (AGENTS.md §9.7, « valider les données au chargement et signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Rendering/Environment/WorldEnvironmentSettings.cs:103-188` ; `ProceduralSkySettingsJsonSerializer.cs:23-62` ; `PhysicalAtmosphereSettingsJsonSerializer.cs:33-117` ; `EnvironmentAssetJsonSerializer.cs:28-48` ; `CasaEngine/Core/Serialization/JsonHelper.cs:17-37`
- Symbole : `WorldEnvironmentSettings.Load`, `ProceduralSkySettingsJsonSerializer.Load`, `PhysicalAtmosphereSettingsJsonSerializer.Load`, `EnvironmentAssetJsonSerializer.Load`
- Preuve :
  - `Type = typeNode.GetEnum<EnvironmentType>();`, `EnvironmentAssetId = environmentAssetIdNode.GetGuid();` (lignes 111, 126) ; `GetGuid` fait `return Guid.Parse(element.Value<string>()!);` (`JsonHelper.cs:26`) ;
  - `ProceduralSky = ProceduralSkySettingsJsonSerializer.Load(proceduralSkyNode as JObject);` (ligne 131), et `Load` fait `if (element is null) { return settings; }` (`ProceduralSkySettingsJsonSerializer.cs:26-29`) ;
  - `settings.AtmosphereDensity = atmosphereDensityNode.GetSingle();` (`PhysicalAtmosphereSettingsJsonSerializer.cs:73`), `GetSingle` = `element.Value<float>()`.
- Faits :
  - Une énumération inconnue ou un GUID mal formé lève l'exception de `Enum.Parse` ou de `Guid.Parse`, sans le nom de la clé ni du monde ; `WorldEnvironmentSettings.Load` n'a aucun `try` et `World.Load` l'appelle directement (`World.cs:1478-1481`).
  - Un nœud `procedural_sky`, `physical_atmosphere`, `shadows` ou `color_pipeline` qui n'est pas un objet est remplacé en silence par les valeurs par défaut (`as JObject` donne `null`, et les quatre `Load` acceptent `null` : `ShadowSettings.cs:208-212`, `ColorPipelineSettings.cs:204-208`).
  - Les nombres de l'atmosphère et du ciel procédural ne sont ni bornés ni testés : un `NaN` lu passe dans `EvaluateColor` et dans l'identifiant de cache.
  - Pour un asset `.environment`, `EnvironmentAssetLoader` attrape et journalise avec le nom du fichier (`EnvironmentAssetLoader.cs:21-24`) ; le contexte manque seulement pour le bloc `environment` d'un monde.
  - Même famille que `retrodoc-review-render-pipeline.md` D6 (`ShadowSettings`, `ColorPipelineSettings`), non réécrite ici.
- Hypothèses : aucune.

### D3 — Le cache de l'environnement résolu dépend d'un `MarkDirty` manuel, et un monde relu en place garde son ancienne version
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/Environment/WorldEnvironmentSettings.cs:19-74, 80-101, 233-242` ; `ResolvedEnvironmentCache.cs:7-37` ; `CasaEngine/Framework/Scene/World/World.cs:1431-1436, 1478-1481`
- Symbole : `WorldEnvironmentSettings` (accesseurs), `WorldEnvironmentSettings.ResetToDefaults`, `ResolvedEnvironmentCache.TryGet`
- Preuve :
  - aucun accesseur ne touche `_version` ni `IsDirty` ; seul `MarkDirty` fait `IsDirty = true; _version++;` ;
  - `ResetToDefaults` finit par `IsDirty = false;` (ligne 100), sans changer la version ;
  - le commentaire du cache : « Versions alone do not tell two settings apart: a world just read from its file has version 0 and is clean » (`ResolvedEnvironmentCache.cs:7-8`), d'où le test `ReferenceEquals(_worldSettings, view.World.EnvironmentSettings)` (ligne 29).
- Faits :
  - Tout appelant qui modifie les réglages doit appeler `MarkDirty` lui-même : l'inspecteur le fait (`EntityDetailsPanel.cs:1345-1346`), chaque démo aussi (`rg MarkDirty\(\)` : 29 appels dans `CasaEngine.Demos`). Une modification sans cet appel n'est pas vue par les vues déjà résolues.
  - `World.EnvironmentSettings` est une instance unique (`{ get; } = new();`, `World.cs:189`). Si le même `World` est relu par `Load`, version et drapeau restent ceux d'avant (ou reviennent à « propre ») et la référence ne change pas : le cache d'une vue qui montrait ce monde rend l'ancien environnement.
- Hypothèses : `rg "[wW]orld\.Load\("` ne trouve de relecture d'un monde existant que dans les tests (`DemoWorldTests.cs:66-69`, `WorldVirtualResolutionTests.cs:88-91`). Qu'un chemin de production relise un monde affiché en place n'est pas établi : à trancher par l'auteur.

### D4 — Les cubes procéduraux et d'atmosphère, et leur IBL, ne sont jamais libérés
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/Environment/ProceduralSkyEnvironmentGenerator.cs:24-38, 101-118` ; `PhysicalAtmosphereEnvironmentGenerator.cs:24-38, 148-178` ; `GeneratedAssetHandleCache.cs:6-21, 51-75` ; `IblCache.cs:16-17, 273-301` ; `IblCubeGenerator.cs:32-41`
- Symbole : `ProceduralSkyEnvironmentGenerator.GetOrCreateCubemap`, `PhysicalAtmosphereEnvironmentGenerator.GetOrCreateCubemap`, `GeneratedAssetHandleCache<T>.Acquire`, `IblCache.ReleaseDisposedSources`
- Preuve :
  - l'identifiant d'un cube est un hachage de tous les réglages (`HashCode.Combine((int)settings.ZenithColor.PackedValue, ...)`, lignes 103-108) ;
  - « a generator's first build of an id ... keeps the hold for the whole game » (`GeneratedAssetHandleCache.cs:8-9`) ;
  - « a source that is never disposed keeps its entry until the cache is disposed (bounded by the number of distinct cubes of the game) » (`IblCache.cs:16-17`).
- Faits :
  - Chaque jeu de réglages distinct produit un nouvel identifiant, donc un nouveau cube `Vector4` (128 texels par face par défaut, jusqu'à 512), tenu jusqu'à la fin du jeu. L'ancien cube n'est pas libéré, donc pas « disposed », donc `IblCache` garde aussi son cube d'irradiance et son atlas (512 x 1536 `Vector4`, `IblCubeGenerator.cs:32-41`).
  - La borne « nombre de cubes distincts du jeu » de `IblCache` n'est donc pas bornée quand du code modifie le ciel procédural ou l'atmosphère au cours du jeu (cycle jour et nuit, par exemple).
- Hypothèses : l'inspecteur de l'éditeur n'expose pas ces réglages (`rg "ProceduralSky|PhysicalAtmosphere" CasaEngine.Editor` : aucun résultat) et aucune démo ne les modifie (`rg` sur `CasaEngine.Demos`) ; la fuite ne se produit donc aujourd'hui que par du code de jeu. La taille mémoire n'est pas mesurée.

### D5 — Les cubes de panorama, procédural et d'atmosphère sont construits sur le processeur pendant le rendu d'une vue
- Gravité : mineur (`rendering.md`, « aucune allocation pendant le rendu » ; ADR-0110, arbitrage P9, pour l'IBL seulement)
- Fichier : `CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs:39-47` ; `PanoramaEnvironmentGenerator.cs:56-92, 168-193, 271-284` ; `ProceduralSkyEnvironmentGenerator.cs:33-64` ; `PhysicalAtmosphereEnvironmentGenerator.cs:33-64` ; `CasaEngine/Framework/Rendering/RenderPipeline.cs:495`
- Symbole : `EnvironmentResolver.Resolve`, `PanoramaEnvironmentGenerator.BuildCubemap`, `ProceduralSkyEnvironmentGenerator.BuildCubemap`, `PhysicalAtmosphereEnvironmentGenerator.BuildCubemap`
- Preuve :
  - `XnaTextureCube panoramaCubemap = ... PanoramaEnvironmentGenerator.GetOrCreateCubemap(view, panoramaAssetId, panoramaCubemapSize)` (lignes 39-41), appelé par `var resolvedEnvironment = EnvironmentResolver.Resolve(view);` (`RenderPipeline.cs:495`) ;
  - `var panorama = PanoramaImageData.Load(panoramaPath);` (lecture du fichier et décodage `StbImageSharp`, lignes 79, 271-284) puis un tableau `Vector4[cubemapSize * cubemapSize]` par face (ligne 174) ;
  - `GeneratedAssetHandleCache<XnaTextureCube>.Acquire(..., () => BuildCubemap(assetContentManager, settings), ...)` : une fermeture allouée à chaque appel (lignes 33-37), et `byte[] bytes = new byte[16];` dans `CreateGeneratedCubemapAssetId` (ligne 109).
- Faits :
  - La construction a lieu au premier `Resolve` d'une vue qui demande ce cube, dans la boucle des vues de `RenderPipeline.Render`, puis à chaque échec du cache de la vue (réglages changés, couleur d'effacement changée). Le panorama par défaut fait 256 texels par face (`DefaultCubemapSize`), jusqu'à 1024.
  - L'IBL, elle, est volontairement reportée hors de la boucle des vues (`IblCache.cs:12-16`, ADR-0110 ligne 20) ; les cubes sources ne suivent pas cette règle.
  - Le chemin du panorama sorti du cache n'alloue rien (identifiant sur la pile, `PanoramaEnvironmentGenerator.cs:126-133`) ; les chemins procédural et atmosphère allouent fermeture et tableau à chaque échec du cache.
- Hypothèses : le coût réel (une pause à l'ouverture d'un monde) n'est pas mesuré.

### D6 — `SkyCubemapRenderer` ne vérifie pas sa technique et cherche ses paramètres par nom à chaque frame
- Gravité : mineur (AGENTS.md §9.10, « échouer tôt sur un usage développeur invalide » ; §9.3)
- Fichier : `CasaEngine/Framework/Rendering/Environment/SkyCubemapRenderer.cs:32-36, 65-83`
- Symbole : `SkyCubemapRenderer..ctor`, `SkyCubemapRenderer.Draw`
- Preuve :
  - `_effect.CurrentTechnique = _effect.Techniques[TechniqueName];` sans test (ligne 35) ;
  - `_effect.Parameters[InverseViewProjectionParameter]?.SetValue(...)` et quatre autres recherches par nom (lignes 66-70), puis `foreach (var pass in _effect.CurrentTechnique.Passes)` (ligne 72).
- Faits :
  - Un effet sans technique `SkyCubemap` n'est pas refusé à la construction ; l'erreur viendra au premier `Draw`. `IblCubeGenerator` refuse au contraire un effet incomplet avec un message (`IblCubeGenerator.cs:91-94`).
  - Cinq recherches de paramètre par chaîne à chaque frame où le ciel est dessiné ; les autres classes du rendu gardent leurs `EffectParameter` (`IblCubeGenerator.cs:73-78, 95-100`).
- Hypothèses : que `Techniques[name]` rende `null` (et non une exception) pour un nom absent, et que l'énumérateur de `EffectPassCollection` n'alloue pas, n'est pas vérifié dans MonoGame.

### D7 — `SkyBackgroundViewPipeline` possède des ressources GPU sans `Dispose` et les recrée à chaque nouvelle valeur de `Sky`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs:11, 28, 64-86, 111-114`
- Symbole : `SkyBackgroundViewPipeline.EnsureResources`, `SkyBackgroundViewPipeline.Sky`
- Preuve : `public sealed class SkyBackgroundViewPipeline : IViewRenderPipeline, IScenePhaseViewPipeline` (pas d'`IDisposable`) ; `_spriteBatch = new SpriteBatch(graphicsDevice); _gradientTexture = CreateGradientTexture(graphicsDevice, Sky, 256); _sunTexture = CreateSunTexture(graphicsDevice, 128);` dès que `!ReferenceEquals(_resourceSkySettings, Sky)`.
- Faits :
  - Le `SpriteBatch` et les trois textures ne sont libérés que par la recréation suivante ; jamais à la fin du pipeline.
  - `Sky` a un accesseur public : chaque nouvelle instance de `SkySettings` recrée, dans `RenderView`, un `SpriteBatch`, deux textures (et la troisième au premier rendu linéaire), soit des allocations pendant le rendu.
- Hypothèses : le seul appelant hors tests est `MaterialDemo.cs:388` (`_skyPipeline ??= new SkyBackgroundViewPipeline(StudioSky);`), qui ne change pas `Sky` ; sans effet visible aujourd'hui.

### D8 — La texture résultat de l'IBL fuit quand la génération échoue
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/Environment/IblCubeGenerator.cs:209-239, 256-280` ; `IblCache.cs:243-270`
- Symbole : `IblCubeGenerator.GenerateIrradiance`, `IblCubeGenerator.GeneratePrefiltered`
- Preuve : `var result = new TextureCube(_graphicsDevice, IrradianceSize, false, SurfaceFormat.Vector4);` avant le `try` ; le `finally` ne fait que `EndGeneration()` ; `IblCache.Generate` attrape (`catch (Exception exception) { entry.Failed = true; ReleaseEntry(entry); ... }`).
- Faits : si la création de la cible, le dessin ou `GetData` lève, `result` n'est ni rendu ni libéré. `ReleaseEntry` ne libère que ce qui a été affecté à l'entrée. La perte est d'une texture par source en échec (la source n'est jamais retentée, `IblCache.cs:266`).
- Hypothèses : aucune.

### D9 — Les sondes de réflexion n'ont ni sérialisation, ni composant, ni éditeur ; la version de leur collection n'est lue par personne
- Gravité : mineur (fonctionnalité partielle exposée)
- Fichier : `CasaEngine/Framework/Rendering/Environment/ReflectionProbe.cs:5-8` ; `ReflectionProbeCollection.cs:3-11` ; `ReflectionProbeResolver.cs:16-17` ; `CasaEngine/Framework/Scene/World/World.cs:190`
- Symbole : `ReflectionProbe`, `ReflectionProbeCollection.Version`, `ReflectionProbeResolver.Resolve`
- Preuve :
  - « V1 keeps the model intentionally small so probes can be selected without baking or editor authoring » (`ReflectionProbe.cs:7`) ;
  - « with a lightweight version counter for caches » (`ReflectionProbeCollection.cs:4`) ;
  - `ReflectionProbeSelector.Select(view.Camera.Position, view.World.ReflectionProbes, ...)` (`ReflectionProbeResolver.cs:17`).
- Faits :
  - `World.ReflectionProbes` n'est ni lu ni écrit par `World.Load`/`Save` (`rg ReflectionProbe World.cs` : seule la ligne 190) ; aucun fichier de `CasaEngine.Editor` ni de `CasaEngine.EditorServices` ne la cite (`rg`). Les sondes ne viennent que du code.
  - `Version` n'est lu nulle part (`rg "ReflectionProbes\.Version"` : aucun résultat) ; ADR-0110 ligne 42 dit que le cache ne la regarde pas et que le mélange est recalculé à chaque appel.
  - Le mélange est choisi à la position de la caméra, une fois pour toute la vue : tous les objets d'une vue reçoivent les mêmes sondes, où qu'ils soient.
- Hypothèses : la sélection par caméra est un choix de V1 ; que ce soit voulu au-delà de V1 n'est pas écrit.

### D10 — `LegacySkyCube.fx` est compilé mais aucun code ne le charge
- Gravité : mineur (code mort)
- Fichier : `CasaEngine/Content/Shaders/LegacySkyCube.fx` ; `CasaEngine/Content/Content.mgcb:58-62`
- Symbole : technique `SkyCube`
- Preuve : `rg "LegacySkyCube|SkyCubeScale|SkyTintColor|\"SkyCube\""` hors `bin/` et `obj/` ne trouve que le shader, `Content.mgcb:58, 62` et deux tests de source (`ColorPipelineShaderCoverageTests.cs:38, 227-228`). Commentaire : « The race world is already converted to CasaEngine's Y-up space. Keep cubemap sampling in runtime world axes instead of replaying the legacy Z-up swap. » (lignes 30-31).
- Faits : le shader vient du commit `850f2cb2d` (« add sky background pipelines »), qui modifiait aussi `ai-agent/racinggame-casaengine-migration-plan.md` ; aucun chargeur C# n'y fait référence. Il est construit avec le contenu et vérifié seulement par lecture de source.
- Hypothèses : il sert peut-être à un projet de jeu hors de ce dépôt (portage de RacingGame) : à confirmer par l'auteur.

### D11 — Les mesures d'occlusion d'un flare ne sont jamais vidées quand une vue disparaît
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs:32-45, 133-149, 260-266`
- Symbole : `LensFlareRendererComponent.QuerySceneDepth`, `LensFlareRendererComponent.RemovePairs`
- Preuve : `pair = new OcclusionPair(component, view); _occlusionPairs.Add(pair);` ; les paires ne sont retirées que par `Unregister` du composant ou quand `Occlusion` passe à faux (lignes 133-137, 219-227).
- Faits : chaque couple (composant, `RenderView`) garde jusqu'à deux `OcclusionQuery` GPU (`LensFlareOcclusionState`, `LensFlareOcclusion.cs:136-138`) et sa référence à la vue, tant que le composant reste actif, même si la vue n'est plus rendue. `FindPair` parcourt toute la liste à chaque flare et chaque vue.
- Hypothèses : que des `RenderView` soient recréées au cours d'une partie (éditeur, écran partagé qui change) n'est pas vérifié ; sinon la liste reste petite.

### D12 — Deux conventions opposées pour la direction du soleil
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/SkySettings.cs:21-25` ; `ProceduralSkyCubeFactory.cs:76` ; `SkyBackgroundViewPipeline.cs:123` ; `CasaEngine/Framework/Rendering/Environment/PhysicalAtmosphereSettings.cs:10` ; `PhysicalAtmosphereEnvironmentGenerator.cs:102, 115-117`
- Symbole : `SkySettings.SunDirection`, `PhysicalAtmosphereSettings.SunDirection`
- Preuve :
  - `SkySettings` : « Direction pointing from the sun towards the scene, matching DirectionalLight.Direction. The visible sun position is the opposite of this vector. » ; utilisé par `-settings.GetNormalizedSunDirection()` ;
  - `PhysicalAtmosphereSettings.SunDirection = Vector3.Normalize(new Vector3(0.25f, 0.85f, -0.45f))` (vers le haut), utilisé tel quel : `float mu = Math.Clamp(Vector3.Dot(direction, sunDirection), ...)` et `sunHeight = (sunDirection.Y * 0.5f) + 0.5f`.
- Faits : dans l'atmosphère, `SunDirection` pointe vers le soleil ; dans `SkySettings`, il pointe du soleil vers la scène. `PhysicalAtmosphereSettings` n'a aucun commentaire qui le dise.
- Hypothèses : qu'une lumière directionnelle doive être alignée sur le soleil de l'atmosphère (ce qui demanderait d'inverser le vecteur) n'est pas vérifié : à trancher par l'auteur.

### D13 — `OpenGlSeamlessCubeMaps` n'appelle que `opengl32.dll`
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/OpenGlSeamlessCubeMaps.cs:20, 23-37, 42-47`
- Symbole : `OpenGlSeamlessCubeMaps.Enable`
- Preuve : `private const string Library = "opengl32.dll";` ; `catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException) { Logs.WriteWarning(...); }`.
- Faits : le moteur dépend de `MonoGame.Framework.DesktopGL` (`CasaEngine.csproj:22`), multiplate-forme. Hors Windows le nom de bibliothèque ne correspond pas ; l'exception est attrapée et un avertissement est écrit, sans filtrage sans couture des cubes (lignes du ciel et des reflets, selon la doc de la classe, lignes 7-10).
- Hypothèses : que Linux ou macOS soient des cibles du moteur n'est pas établi : à trancher par l'auteur.

Défauts déjà consignés ailleurs, cités sans être réécrits :
- `RenderPipeline.Dispose` ne libère que `_iblCache` et `_iblCubeGenerator` : `retrodoc-review-render-pipeline.md` D10 ; relu ici, `IblCache.Dispose` libère bien ses entrées et la table BRDF (`IblCache.cs:207-225`).
- Normalisation silencieuse de `ColorPipelineSettings` et `ShadowSettings`, appelées par `WorldEnvironmentSettings.Load` (lignes 179-187) : `retrodoc-review-render-pipeline.md` D6.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg "(?i)\bpsx\b|playstation|\bps1\b|decompil|alundra"` sur `Environment/`, `Sky*.cs`, `ProceduralSkyCubeFactory.cs`, `LensFlare*.cs`, `OpenGlSeamlessCubeMaps.cs`, `LensFlareRendererComponent.cs`, `LensFlareComponent.cs`, `SkyCubemap.fx`, `LegacySkyCube.fx`, `IblConvolution.fx` : aucun résultat. Deux origines de jeu sont nommées, toutes deux hors PSX : `LensFlareLayout` reprend « the lens flare of the original RacingGame (`LensFlare.Render`, `BaseGame.Convert3DPointTo2D`) » (`LensFlareLayout.cs:28-30`), et `LegacySkyCube.fx` parle du « race world » (ligne 30) ; RacingGame est un jeu XNA, non une décompilation PSX.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Recherché : tout ce qui avance par frame ou par appel plutôt que par le temps écoulé. Le fondu d'occlusion avance par `gameTime.ElapsedGameTime` (`LensFlareRendererComponent.cs:186-192`, `LensFlareOcclusion.Advance`) ; le délai d'un ou deux frames avant le premier résultat d'occlusion (`LensFlareRendererComponent.cs:22-23`) et la frame de retard de l'IBL (ADR-0110 ligne 27) sont des latences de requête GPU, pas des compteurs de logique.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux ciels procéduraux en dégradé, avec deux types de réglages et deux formules
- Fichiers et symboles : A = `SkySettings` + `ProceduralSkyCubeFactory.CreateReflectionCube` / `EvaluateColorVector` (`ProceduralSkyCubeFactory.cs:11-87`) ; B = `ProceduralSkySettings` + `ProceduralSkyEnvironmentGenerator.BuildCubemap` / `EvaluateColor` (`ProceduralSkyEnvironmentGenerator.cs:40-99`).
- Preuve :
  - A : `Vector3.Lerp(horizon, sky, MathHelper.SmoothStep(0.0f, 1.0f, t))` avec `t = Pow(y, 0.55f)`, plus une lueur d'horizon et un soleil ; cube `SurfaceFormat.Color`, directions aux coins des texels (`u = x / (float)(cubeSize - 1)`, ligne 27) ;
  - B : `Vector3.Lerp(settings.HorizonColor.ToVector3(), settings.ZenithColor.ToVector3(), skyFactor)` avec `skyFactor = Pow(y, SkyExponent)` ; cube `Vector4`, directions aux centres des texels (`(2.0f * (x + 0.5f) / size) - 1.0f`, ligne 53).
- Ce qu'ils font en commun : un cube de ciel zénith, horizon et sol, calculé sur le processeur. Les deux ont leur propre table de faces (`GetDirection`, lignes 89-106, contre `PanoramaEnvironmentGenerator.GetDirectionForFace`), identiques au signe près.
- Qui appelle : A par `MaterialDemo.cs:115` et par `SkyBackgroundViewPipeline.EvaluateGradientColor` (ligne 167) ; B par `EnvironmentResolver.Resolve` (ligne 43) pour `EnvironmentType.Procedural`, donc par les mondes sérialisés.
- Systèmes qui en dépendent : S11, S10 (cubes d'environnement et IBL), démos.
- Piste : A ne sert qu'à `MaterialDemo` et à `SkyBackgroundViewPipeline` (X2) ; B est le chemin des mondes. Couleurs par défaut différentes (`SkySettings.cs:13-19` contre `ProceduralSkySettings.cs:8-12`).

### X2 — Deux façons de dessiner un fond de ciel avant la scène
- Fichiers et symboles : A = `SkyBackgroundViewPipeline` (dégradé en écran par `SpriteBatch` et soleil en sprite, `SkyBackgroundViewPipeline.cs:88-152`) ; B = `SkyPass` + `SkyCubemapRenderer` (quadrilatère plein écran qui lit le cube du monde, `SkyPass.cs:17-30`, `SkyCubemapRenderer.cs:44-92`).
- Preuve : A dessine avant `_inner.RenderView(...)` (ligne 38) ; B est une passe du `ForwardRenderPipeline` dessinée avant l'opaque (`retrodoc-review-render-pipeline.md` §4 point 9).
- Ce qu'ils font en commun : remplir le fond de la vue par un ciel avant la géométrie.
- Qui appelle : A par `MaterialDemo.cs:388` seulement (hors tests) ; B par `StaticMeshRendererComponent.cs:133, 230` via `ForwardRenderPipeline.SetSkyRenderer`, pour tout monde dont le fond est `EnvironmentBackgroundMode.Environment` avec un cube.
- Systèmes qui en dépendent : S11, S03 (pipelines de vue), S10.
- Piste : A ignore l'environnement du monde (`WorldEnvironmentSettings`) et n'est pas sérialisable ; avec un monde qui a aussi un fond `Environment`, B redessinerait par-dessus A. Confirme le doublon candidat de la fiche.

### X3 — La boucle « six faces, un texel par direction » écrite quatre fois, avec quatre tables `Faces`
- Fichiers et symboles : `PanoramaEnvironmentGenerator.CreateCubemap` (lignes 168-193), `ProceduralSkyEnvironmentGenerator.BuildCubemap` (lignes 40-64), `PhysicalAtmosphereEnvironmentGenerator.BuildCubemap` (lignes 40-64) ; tableaux `Faces` identiques dans ces trois fichiers et dans `IblCubeGenerator.cs:53-61`.
- Preuve : les trois corps sont `new XnaTextureCube(..., SurfaceFormat.Vector4)`, puis `for face { new Vector4[size * size]; for y { faceV = 1 - 2(y + 0.5)/size; for x { faceU = ...; direction = GetDirectionForFace(...); pixels[i++] = <couleur>(direction) } } cubemap.SetData(face, pixels); }`. Seule la fonction de couleur change. Les deux générateurs procédural et atmosphère ont aussi le même `NormalizeCubemapSize`, la même `IsCubemapDisposed` et le même `GetOrCreateCubemap` (lignes 24-38 et 66-76 des deux fichiers).
- Ce qu'ils font en commun : construire un cube `Vector4` à partir d'une fonction direction vers couleur.
- Qui appelle : `EnvironmentResolver.Resolve` (lignes 40, 43, 46) et `ReflectionProbeResolver.ResolveCubemap` (ligne 112, panorama).
- Systèmes qui en dépendent : S11.
- Piste : doublon de forme ; un seul gabarit porterait aussi la correction de D5 (fermeture et tableau).

### X4 — Deux caches d'asset par gestionnaire, de même structure
- Fichiers et symboles : `AcquiredAssetHandleCache<T>` (`AcquiredAssetHandleCache.cs:18-49`) et `GeneratedAssetHandleCache<T>` (`GeneratedAssetHandleCache.cs:22-76`).
- Preuve : les deux déclarent `ConditionalWeakTable<AssetContentManager, Dictionary<Guid, AssetHandle<T>>> HandlesByManager` et `ConditionalWeakTable<AssetContentManager, HashSet<Guid>> FailedIdsByManager`, avec `HasFailed` et `RememberFailure` identiques mot pour mot.
- Ce qu'ils font en commun : tenir une prise par identifiant et par gestionnaire pour toute la partie, et retenir les échecs.
- Qui appelle : A par `EnvironmentAssetLookup.TryLoadAsset` (assets du catalogue) ; B par les trois générateurs de cube (assets générés).
- Systèmes qui en dépendent : S11, gestion des assets.
- Piste : la seule différence est la reconstruction d'un cube périmé (`isStale`), absente de A : un cube du catalogue libéré par ailleurs serait rendu tel quel par `TryGetCached` (non vérifié, voir §6).

### X5 — Environnement du monde et asset d'environnement : mêmes champs, deux lectures
- Fichiers et symboles : `WorldEnvironmentSettings` (champs lignes 15-74, `Load` lignes 103-188) et `EnvironmentAsset` (`EnvironmentAsset.cs:8-42`) + `EnvironmentAssetJsonSerializer.Load` (lignes 28-48).
- Preuve : mêmes clés `procedural_sky`, `physical_atmosphere`, `panorama_asset_id`, `panorama_cubemap_size`, `background_cubemap_asset_id`, `specular_cubemap_asset_id`, `ambient_color`, `ambient_intensity`, `specular_intensity` ; mêmes accesseurs `EnvironmentLightingSanitizer.NormalizeAmbientColor` / `NormalizeIntensity` ; même couleur par défaut `new Vector3(0.05f, 0.05f, 0.05f)`. Les deux lectures diffèrent : `TryGetValue(..., OrdinalIgnoreCase, ...)` d'un côté, `node["..."]` sensible à la casse de l'autre ; type par défaut `None` contre `Cubemap`.
- Ce qu'ils font en commun : décrire un environnement (ciel, cubes, ambiance).
- Qui appelle : `World.Load` (ligne 1480) et `EnvironmentAssetLoader.LoadAsset` (ligne 18) ; `EnvironmentResolver.Resolve` fusionne les deux (lignes 28-89).
- Systèmes qui en dépendent : S11, S01 (monde), éditeur (inspecteur du monde).
- Piste : la fusion de `ResolveAmbientColor` (lignes 172-188, teinte = couleur du monde / 0,05) dépend de cette double source ; à documenter tel quel.

### X6 — Sérialisation de `Color` et de `Vector3` recopiée dans quatre fichiers ; normalisation non négative recopiée avec une règle différente
- Fichiers et symboles : `SaveColor` dans `WorldEnvironmentSettings.cs:303-312`, `ProceduralSkySettingsJsonSerializer.cs:64-73`, `PhysicalAtmosphereSettingsJsonSerializer.cs:119-128` ; `SaveVector3` dans `WorldEnvironmentSettings.cs:314-322`, `EnvironmentAssetJsonSerializer.cs:50-58`, `PhysicalAtmosphereSettingsJsonSerializer.cs:130-138` ; `EnvironmentLightingSanitizer.NormalizeNonNegative` (`EnvironmentLightingSanitizer.cs:20-28`) contre `NormalizeNonNegative` de `ColorPipelineSettings` et `ShadowSettings`.
- Preuve : corps identiques `new JObject { ["r"] = value.R, ["g"] = ..., ["b"] = ..., ["a"] = ... }` ; pour la normalisation, `if (float.IsNaN(value)) { return 0.0f; } return Math.Max(value, 0.0f);` ici, contre `if (float.IsNaN(value) || float.IsInfinity(value)) { return 0.0f; }` dans `ColorPipelineSettings` (citation de `retrodoc-review-render-pipeline.md` D6).
- Ce qu'ils font en commun : écrire un vecteur ou une couleur ; borner une valeur à zéro.
- Qui appelle : les `Save` des réglages ; les accesseurs `AmbientColor`, `AmbientIntensity`, `SpecularIntensity`.
- Systèmes qui en dépendent : S11, S10.
- Piste : la normalisation de l'environnement laisse passer `+Infinity`, celle du pipeline de couleur non. Étend `retrodoc-review-render-pipeline.md` C1.

### X7 — Sauvegarde et restauration de l'état du GPU écrites à la main, trois appelants de plus
- Fichiers et symboles : `SkyCubemapRenderer.Draw` (lignes 53-56, 85-91), `IblCubeGenerator.StateScope` (lignes 333-371), `LensFlareRendererComponent.DrawQuerySquare` (lignes 292-325) et `DrawRegistered` (lignes 356-382).
- Preuve : chacun lit `BlendState`, `DepthStencilState`, `RasterizerState` (et `SamplerStates[0]`, sauf `DrawQuerySquare`), puis les remet ; `StateScope` ajoute les cibles et le viewport.
- Ce qu'ils font en commun : le même instantané que `retrodoc-review-render-pipeline.md` X1.
- Qui appelle : `SkyPass.Execute` ; `IblCache.Generate` ; `QuerySceneDepth` et `Flush`/`FlushPostTonemap`.
- Systèmes qui en dépendent : S10, S11.
- Piste : cité pour compléter X1 de S10, pas un doublon nouveau ; `SkyBackgroundViewPipeline` est le seul du système à ne pas le faire (D1).

### 3.2 Candidats

### C1 — Deux projections du soleil sur l'écran
- Fichiers et symboles : A = `SkyBackgroundViewPipeline.DrawSun` (`viewport.Project(sunWorldPosition, frame.Projection, frame.View, Matrix.Identity)`, lignes 123-139) ; B = `LensFlareLayout.TryComputeSourcePoint` (`Vector4.Transform(new Vector4(sourcePosition, 1f), viewProjection)`, lignes 40-59).
- Preuve : les deux placent un point à l'infini (`frame.CameraPosition + visibleSunDirection * 2048.0f` pour A ; `source += frame.CameraPosition` quand `CameraRelative` pour B, `LensFlareRendererComponent.cs:241-244`) et refusent un point derrière la caméra.
- Ce qu'ils font en commun : la position écran d'un soleil.
- Qui appelle : A par `DrawBackground` ; B par `QuerySceneDepth` et `CollectSprites`.
- Systèmes qui en dépendent : S11.
- Piste : arrondis différents (B suit RacingGame) ; à trancher par l'auteur, bas risque.

## 4. Réponses aux points de la fiche S11

1. Périmètre (« 35 fichiers, 6 ouverts ») : les 35 fichiers sont comptés ; 31 lus en entier ici, les 4 du pipeline de couleur (`ColorPipelineSettings`, `TonemapOperator`, `ColorPipelineMode`, `AntiAliasingMode`) sont lus par S10 et cités (§5).
2. `IblCache`, clé = instance du cube source (ADR-0110) : confirmé (`Dictionary<TextureCube, Entry>`, `IblCache.cs:22` ; ADR-0110 ligne 27). Génération reportée au `Flush` de début de frame : confirmé (lignes 12-16, 160-205).
3. `IblCubeGenerator`, « atlas à 5 bandes de rugosité » : écarté. L'atlas a **six** bandes (`RoughnessBandCount = 6`, `IblCubeGenerator.cs:37-38`), la bande `n` portant la rugosité `n / 5` ; ADR-0110 ligne 22 dit de même (« six latitude-longitude bands »).
4. `SkyCubemapRenderer` : confirmé (`SkyCubemapRenderer.cs:8-9`). Voir D6.
5. `PhysicalAtmosphereEnvironmentGenerator`, `DefaultCubemapSize = 128` : confirmé (ligne 10). Lu en entier ; voir D4, D5, D12.
6. `ProceduralSkyEnvironmentGenerator` (« signature seulement ») : lu en entier ; dégradé zénith, horizon, sol par exposants, cube `Vector4` de 128 texels par défaut (lignes 10, 78-99).
7. `ReflectionProbe`, « V1 keeps the model intentionally small » : confirmé (ligne 7). Fonctionnalité partielle : D9.
8. `EnvironmentResolver` (« signature seulement ») : lu en entier. Il fusionne la surcharge de vue, les réglages du monde et l'asset d'environnement, construit ou charge les cubes, décide du fond et de l'ambiance, met le résultat en cache par vue, puis recalcule le mélange des sondes à chaque appel quand le monde en a (lignes 14-149). Voir D3, D5, X5.
9. `SkyBackgroundViewPipeline : IViewRenderPipeline, IScenePhaseViewPipeline` : confirmé (ligne 11). Voir D1, D7, X2.
10. `LensFlareLayout` (statique) et `LensFlareSprite` (readonly struct), ADR-0261 : confirmé (`LensFlareLayout.cs:6-7, 26-32`).
11. `LensFlareOcclusion`, `LensFlareOcclusionState`, `GpuVisibilityQuery : IVisibilityQuery` (internes), « not available in the Reach profile » : confirmé (`LensFlareOcclusion.cs:10, 23-24, 48, 134`).
12. `LensFlareComponent` (`SceneComponent`) : confirmé (`LensFlareComponent.cs:22`). `LensFlareRendererComponent`, « base non vérifiée » : `DrawableGameComponent, IViewFlushableRenderer, IPostTonemapRenderer, ISceneDepthQueryRenderer` (`LensFlareRendererComponent.cs:29`), créé par `CasaEngineGame.cs:452`.
13. `EnvironmentAsset : ObjectBase` est un asset, pas un composant : confirmé (`EnvironmentAsset.cs:6`), chargé par `EnvironmentAssetLoader`.
14. Autres types nommés : `WorldEnvironmentSettings` (lu, D2, D3), `SkySettings` (lu, D12, X1), `OpenGlSeamlessCubeMaps` (lu, D13 ; ADR-0319 citée par sa doc, ligne 8).
15. Outil d'éditeur « rien relevé » : contredit en partie. L'inspecteur du monde édite l'environnement (`EntityDetailsPanel.cs:1190-1240, 1320-1349`, dont un bouton « Rebuild Environment » qui appelle `MarkDirty`) ; il n'expose ni ciel procédural ni atmosphère (`rg`). Le composant `LensFlareComponent` est écrit par un cas propre de l'éditeur (`LensFlareComponent.cs:17-19`), non lu.
16. Démos et tests : non lancés (consigne). Usages vus par `rg` : `MaterialDemo.cs:75, 115, 388` ; `EnvironmentShowcaseDemo.cs:134, 171` et `ColorPipelineDemo.cs:497, 596, 662` (`MarkDirty`) ; tests `LensFlareWorldTests`, `LensFlareRendererGpuTests`, `ResolvedEnvironmentCacheTests`, `ScenePhaseViewPipelineTests`, `ColorPipelineShaderCoverageTests`.
17. Fonctionnalité partielle « rien relevé » : contredit, voir D9 (sondes sans sérialisation ni éditeur) et D10 (shader compilé sans chargeur).
18. Marqueurs : `rg "TODO|FIXME|HACK|XXX|NotImplementedException|Obsolete"` sur le périmètre : aucun. Confirmé.
19. Mentions PSX établies « rien » : confirmé (§2.1).
20. Soupçons PSX « rien » : confirmé (§2.2).
21. Doublon candidat `SkyPass` / `SkyBackgroundViewPipeline` : confirmé, X2.
22. Doublon candidat `LegacySkyCube.fx` / `SkyCubemap.fx` : écarté comme doublon de feature. `LegacySkyCube.fx` dessine un cube mis à l'échelle (`SkyCubeScale`) avec une teinte, `SkyCubemap.fx` un quadrilatère plein écran par la matrice inverse ; surtout, le premier n'est chargé par aucun code (D10). « Legacy » vient du portage de RacingGame (commentaire lignes 30-31, commit `850f2cb2d`).
23. Doublon candidat `ProceduralSkyEnvironmentGenerator` / `ProceduralSkyCubeFactory` : confirmé, X1.
24. Limites de lecture de la fiche : levées pour tout `Environment/` (31 fichiers lus en entier, 4 lus par S10).

## 5. Rattachements (P21)

- `ColorPipelineSettings`, `TonemapOperator`, `ColorPipelineMode`, `AntiAliasingMode` : dans `Environment/` par leur dossier, mais réglages du pipeline de couleur, revus par S10 (`retrodoc-review-render-pipeline.md`, table du périmètre). Ils iraient mieux en S10 ; `WorldEnvironmentSettings.ColorPipeline` (ligne 49) en est le seul propriétaire.
- `ShadowSettings` : possédé par `WorldEnvironmentSettings.Shadows` (ligne 43) et sérialisé avec lui (lignes 179-182, 217-219), mais revu en S10. Frontière gardée.
- `OpenGlSeamlessCubeMaps` : rangé en S10 par la revue des caméras (cité par `retrodoc-review-render-pipeline.md` §5) ; il ne sert que les cubes (doc lignes 6-17) : rattachement à S11 confirmé, comme le fait la fiche.
- `LensFlareComponent` et `LensFlareElement` (`CasaEngine/Framework/Scene/Entities/Components/`) : composants d'entité, dans S11 par la fiche ; leur cycle de vie suit ADR-0255 (S01).
- `EnvironmentAssetLoader` (`CasaEngine/Framework/Assets/Loaders/`) : hors du dossier, propre à `EnvironmentAsset` ; à rattacher à S11.
- `SkyPass` : la passe est S10, son `SkyCubemapRenderer` est S11 (déjà dit par S10 §5). Le ciel cube n'est dessiné que par le `ForwardRenderPipeline` de `StaticMeshRendererComponent` (`StaticMeshRendererComponent.cs:133, 230, 319`) : le ciel d'une vue dépend donc du renderer des maillages statiques (S13). Constat de frontière, non vérifié pour une vue sans maillage statique.
- `ViewBackgroundRendererComponent` : fond vidéo d'une vue (`ViewBackgroundRendererComponent.cs:7-18`), lié au ciel par `SkipSky` ; hors fiche, non lu au-delà de l'en-tête. Système à nommer par l'auteur.

## 6. Limites de lecture

- `IblConvolution.fx` et les parties IBL de `LitPbr.fx`, `Pbr.fxh`, `Lighting.fxh` ne sont pas lus : la justesse de la convolution, de l'échantillonnage GGX et de la lecture de l'atlas n'est pas vérifiée (S12). Seules la doc de `IblCubeGenerator` et ADR-0110 en parlent ici.
- Le comportement de MonoGame n'est pas vérifié dans ses sources : états laissés par `SpriteBatch.End` (D1), `Techniques[name]` pour un nom absent et énumérateur de `EffectPassCollection` (D6), disposition d'un asset remplacé par `AssetContentManager.Replace` (X4).
- `AcquiredAssetHandleCache.TryGetCached` ne teste pas `IsDisposed` (lignes 23-34) ; qu'un `TextureCube` du catalogue puisse être libéré pendant la partie (rechargement à chaud) n'est pas vérifié : non relevé comme défaut.
- Recherche des appelants par `rg` seulement ; ni CodeGraph ni Serena n'ont été utilisés. L'absence d'un appelant (D10, `ReflectionProbes.Version`, éditeur des ciels) n'est donc pas une preuve absolue.
- ADR 0106, 0261, 0262, 0319 : lues par leur titre seulement ; aucune contradiction code contre ADR n'est affirmée pour elles.
- `HEAD` a avancé pendant la session (`27943db1c` vers `cd06e20b1`) ; les fichiers du périmètre n'ont pas été relus au nouveau commit.
- Aucun build, test, démo (`EnvironmentShowcaseDemo`, `LensFlareDemo`, `MaterialDemo`, `ColorPipelineDemo`) ni éditeur lancé.

## 7. Décompte

- Défauts (D) : 13 (0 bloquant, 2 majeurs, 8 mineurs, 3 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 7
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D14 à D17) : 4 (1 bloquant, 1 majeur, 2 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.22), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `82f80707d`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D14 — Les drapeaux « cube linéaire » sont calculés par la résolution mais jamais affectés
- Gravité : bloquant (résultat faux : un cube issu d'un panorama `.hdr` est décodé comme une image d'affichage)
- Fichier : `CasaEngine/Framework/Rendering/Environment/EnvironmentResolver.cs:72-74, 104-144`
- Symbole : `EnvironmentResolver.Resolve`, `ResolvedEnvironmentSettings.BackgroundCubemapIsLinear`, `ResolvedEnvironmentSettings.SpecularEnvironmentCubemapIsLinear`
- Preuve : `bool backgroundCubemapIsLinear = panoramaIsLinear && ReferenceEquals(backgroundCubemap, panoramaCubemap);` et `specularEnvironmentCubemapIsLinear` sont calculés (l. 73-74) ; l'initialiseur de `new ResolvedEnvironmentSettings { ... }` (l. 104-144) n'affecte ni l'un ni l'autre. Ils sont lus par `SkyCubemapRenderer.cs:70`, `EnvironmentShaderBinder.cs:13, 76` et `SkyCubemap.fx:45-48` (`if (EnvironmentCubeIsLinear < 0.5f) color = DecodeColor(color);`).
- Faits : en dehors de la résolution, ces propriétés `init` ne sont écrites que par des tests (`IblCacheTests.cs:42`, `LitPbrIblGpuTests.cs:54`, `LitPbrClearCoatGpuTests.cs:141`, `ReflectionProbeIblGpuTests.cs:177`). Pour tout environnement résolu, elles valent `false`. Un panorama `.hdr` est donc décodé par `pow(abs(c), 2.2)` dans le ciel en pipeline linéaire, et dans la génération IBL (`IblConvolution.fx:100-102`). Le commentaire des l. 70-71 (ADR-0106, O2) annonce le contraire.
- Hypothèses : l'ampleur visuelle n'a pas été mesurée (aucun panorama `.hdr` dans les démos).

### D15 — Les assets `.environment` ont un chargeur mais aucun écrivain hors tests
- Gravité : mineur (fonctionnalité partielle exposée)
- Fichier : `CasaEngine/Framework/Rendering/Environment/EnvironmentAssetJsonSerializer.cs:9` ; `CasaEngine/Framework/Assets/AssetLoaderRegistry.cs:56`
- Symbole : `EnvironmentAssetJsonSerializer.Save`, `EnvironmentAssetLoader`
- Preuve : `EnvironmentAssetJsonSerializer.Save` n'est appelé que par `EnvironmentLightingSanitizationTests.cs:110`. `new EnvironmentAsset` n'apparaît hors tests que dans `EnvironmentAssetLoader.cs:17`. Aucun fichier `*.environment` n'existe dans le dépôt.
- Faits : l'inspecteur du monde référence un `.environment` (`EntityDetailsPanel.cs:1116-1120`) et le résolveur le lit, mais aucun outil ne le crée : il s'écrit à la main.
- Hypothèses : qu'un écrivain d'éditeur soit prévu n'est pas établi. À trancher par l'auteur.

### D16 — `EnvironmentLightingResolver` n'a aucun appelant
- Gravité : mineur (code mort public)
- Fichier : `CasaEngine/Framework/Rendering/Environment/EnvironmentLightingResolver.cs:3-20`
- Symbole : `EnvironmentLightingResolver.Resolve`, `EnvironmentLightingResolver.ApplyLegacyLighting`
- Preuve : une recherche de `EnvironmentLightingResolver` sur tous les `*.cs` du dépôt ne trouve que sa déclaration. `WorldLightCollector.cs:23` lit directement `environment.EffectiveAmbientColor`.
- Faits : la règle `UsesLegacyLighting ? LegacyAmbientColor : EffectiveAmbientColor` de `Resolve` n'est appliquée nulle part. La résolution met déjà `AmbientColor = LegacyAmbientColor` quand `usesLegacyLighting` (`EnvironmentResolver.cs:123`).
- Hypothèses : abandon voulu ou branchement en attente, non établi. À trancher par l'auteur.

### D17 — Un fichier de panorama absent échoue sans message
- Gravité : majeur (AGENTS.md §9.7, « signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Rendering/Environment/PanoramaEnvironmentGenerator.cs:45-50, 66-70`
- Symbole : `PanoramaEnvironmentGenerator.BuildCubemap`
- Preuve : `if (!File.Exists(panoramaPath)) { GeneratedAssetHandleCache<XnaTextureCube>.RememberFailure(assetContentManager, generatedAssetId); return null; }`. Seul le `catch` (l. 86-90) écrit `Logs.WriteException`. Le commentaire de la l. 45 dit « not logged again », ce qui suppose un premier log.
- Faits : un panorama catalogué dont le fichier manque ne donne aucun cube, aucun message, et l'échec reste retenu pour toute la vie du gestionnaire de contenu. Le fond retombe sur la couleur d'effacement sans que rien n'en dise la cause.
- Hypothèses : aucune.
