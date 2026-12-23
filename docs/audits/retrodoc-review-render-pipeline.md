# Revue du système S10 — pipeline de rendu 3D

- Date : 2026-12-23
- Commit lu : `27943db1c`
- Objet : audit de revue du système S10, pipeline de rendu 3D, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.19). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S10 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `fef8d7e74`. Aucun build ni test lancé. Critères : correction, `AGENTS.md` §9 (surtout §9.3, §9.4, §9.7, §9.10), règle par chemin `.claude/rules/rendering.md`. Aucune spec OpenSpec n'existe pour ce système (`openspec/specs/` ne contient que `sprite-rendering` parmi les specs de rendu).

Table des fichiers du périmètre (nombre de lignes) :

| Fichier | Lignes | Lecture |
|---|---|---|
| `CasaEngine/Framework/Rendering/RenderPipeline.cs` | 1495 | en entier |
| `ForwardRenderPipeline.cs` | 130 | en entier |
| `IRenderPipeline3D.cs` | 29 | en entier |
| `ColorPipelinePlanner.cs` | 74 | en entier |
| `HdrTargetEviction.cs` | 73 | en entier |
| `LightingContext.cs` | 223 | en entier |
| `WorldLightCollector.cs` | 84 | en entier |
| `DirectionalLight.cs` | 24 | en entier |
| `PointLight.cs` | 26 | en entier |
| `SpotLight.cs` | 43 | en entier |
| `IRenderLightSource.cs` | 10 | en entier |
| `ISceneDepthQueryRenderer.cs` | 18 | en entier |
| `IPostTonemapRenderer.cs` | 19 | en entier |
| `RenderContext.cs` | 44 | en entier |
| `RenderFrame.cs` | 81 | en entier |
| `RenderFrameFactory.cs` | 74 | en entier |
| `RenderStats.cs` | 71 | en entier |
| `Draw/RenderPass.cs` | 115 | en entier |
| `Draw/OpaqueAndTransparentPasses.cs` | 135 | en entier |
| `Draw/ShadowPass.cs` | 374 | en entier |
| `Draw/SceneDepthPass.cs` | 136 | en entier |
| `Draw/SkyPass.cs` | 31 | en entier |
| `Draw/RenderItem.cs` | 106 | en entier |
| `Draw/RenderItemOrder.cs` | 61 | en entier |
| `Draw/SortKeyGenerator.cs` | 89 | en entier |
| `Draw/RenderStateCache.cs` | 112 | en entier |
| `Draw/InstanceBatcher.cs` | 161 | en entier |
| `Draw/InstanceData.cs` | 49 | en entier |
| `Draw/ViewTransparentQueue.cs` | 185 | en entier |
| `PostProcess/BloomRenderer.cs` | 222 | en entier |
| `PostProcess/FxaaRenderer.cs` | 59 | en entier |
| `PostProcess/SceneDepthPrepass.cs` | 160 | en entier |
| `PostProcess/SsaoRenderer.cs` | 125 | en entier |
| `Shadows/ShadowSettings.cs` | 462 | en entier |
| `Shadows/ForwardShadowResources.cs` | 32 | en entier |
| `Shadows/ShadowLight.cs` | 60 | en entier |
| `Shadows/ShadowMode.cs` | 19 | en entier |
| `Shadows/ShadowProjection.cs` | 19 | en entier |
| `Environment/ColorPipelineSettings.cs` | 411 | en entier |
| `Environment/TonemapOperator.cs` | 18 | en entier |
| `Environment/ColorPipelineMode.cs` | 19 | en entier |
| `Environment/AntiAliasingMode.cs` | 14 | en entier |

**Lu en entier :** les 42 fichiers de la table ci-dessus (5 989 lignes). `RenderPipeline.cs` a été lu de la ligne 1 à la ligne 1495, y compris les lignes déjà revues par `retrodoc-review-cameras-and-views.md`.

**Lu en partie (preuve d'usage ou frontière) :**
- `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs` : lignes 295-581 (`Flush`, instanciation, `DrawTransparent`, `ApplyShadowSettings`). Le reste est vu seulement par une recherche `rg` (lignes 18, 30, 41, 51, 68, 135-138, 173, 231).
- `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs` : lignes 95-174 (S03, déjà revu).
- `CasaEngine/Framework/Rendering/Shaders/RenderFeatureResolver.cs` : lignes 40-170 (S12).
- `CasaEngine/Framework/Rendering/Shaders/ShaderWrapper.cs` : recherche `rg` des lignes 14, 41, 59, 67, 71-81, 118-120 (S12).
- `CasaEngine/Framework/Rendering/RenderTargetPool.cs` : lignes 1-70 (S03, déjà revu).
- `CasaEngine/Framework/Rendering/FrozenFrames/FrameCapturePlanner.cs` et `FrameCapturePlan.cs` : recherche `rg` de `UseSceneRt` et des entrées (lignes 11-39 et 4-14).
- `CasaEngine/Framework/Scene/Entities/Entity.cs` : lignes 860-880 et 1000-1024 ; `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs` : recherche `rg` (lignes 32, 102-106, 148, 174-215).
- `CasaEngine/Core/Serialization/JsonHelper.cs` : lignes 187-190 (`GetEnum`).
- ADR, titre et statut seulement : 0105, 0106, 0107, 0108, 0110, 0113, 0114 ; ADR-0116 : recherche par mots-clés.
- Fiche S10 de `docs/audits/retrodoc-audit-systems.md` (lignes 322-348) ; `docs/audits/retrodoc-review-cameras-and-views.md` (périmètre, titres des défauts et des doublons, ligne 367) ; modèle `retrodoc-review-sprites.md`.

## 1. Défauts de code

### D1 — LINQ, lambdas et ensemble temporaire à chaque frame dans `RenderPipeline.Render`
- Gravité : majeur (AGENTS.md §9.3)
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:369, 384-386`
- Symbole : `RenderPipeline.Render`
- Preuve :
  - ligne 369 : `foreach (var world in views.Select(static view => view.World).Distinct())` ;
  - lignes 384-386 : `var orderedViews = views.Where(v => v.Enabled && IsViewPresented(v) && !v.Surface.IsBackBuffer).Concat(views.Where(...))`.
- Faits :
  - `Render` est appelé une fois par frame. `Distinct` construit un ensemble à chaque appel ; `Where` et `Concat` allouent leurs itérateurs, et les deux lambdas de la ligne 385-386 ne sont pas `static`.
  - La revue des caméras l'a vu en passant (`retrodoc-review-cameras-and-views.md:367`) et l'a laissé à S10 : il est consigné ici.
- Hypothèses : aucune.

### D2 — La cible de scène partagée est recréée à chaque frame quand deux vues de tailles différentes la prennent
- Gravité : majeur (AGENTS.md §9.3 et `rendering.md` « aucune allocation pendant le rendu »)
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:43, 477-479, 1294-1296, 1459-1477`
- Symbole : `RenderPipeline.EnsureSceneRt`
- Preuve :
  - un seul champ `private RenderTarget2D _sceneRt;` (ligne 43) ;
  - `if (_sceneRt != null && ... && _sceneRt.Width == width && _sceneRt.Height == height) return _sceneRt; _sceneRt?.Dispose(); _sceneRt = new RenderTarget2D(...)` (lignes 1461-1476).
- Faits :
  - `EnsureSceneRt` est appelé pour chaque vue qui passe par la cible de scène, avec la taille de son viewport (lignes 479 et 1296).
  - La cible de scène est prise par toute vue du back buffer qui a les ombres et un effacement de couleur (`FrameCapturePlanner.cs:11-14`, `ShadowsEnabled && ClearColorBuffer && InitialTargetIsBackBuffer && SurfaceIsBackBuffer`).
  - Avec deux vues de ce type de tailles différentes, la cible est détruite et recréée deux fois par frame. Les cibles HDR, elles, passent par le pool (`AcquireHdrTarget`).
- Hypothèses : une mise en page d'écran partagé à vues de tailles inégales (trois vues, par exemple) avec les ombres allumées déclenche ce cas. Non vérifié en exécution.

### D3 — `ShadowPass.Execute` parcourt la liste par `foreach` sur une interface
- Gravité : majeur (AGENTS.md §9.3, « `foreach` sur un type qui alloue »)
- Fichier : `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:85`
- Symbole : `ShadowPass.Execute`
- Preuve : `foreach (var item in items)`, où `items` est un `IReadOnlyList<RenderItem>` (ligne 28).
- Faits :
  - Sur une interface, `foreach` appelle `IEnumerable<T>.GetEnumerator()` : l'énumérateur de `List<T>` (le type passé par `StaticMeshRendererComponent.cs:501`, `_renderItems`) est alors une boîte allouée.
  - Les autres passes du même dossier parcourent la même liste par `for` (`OpaqueAndTransparentPasses.cs:25, 78`, `SceneDepthPass.cs:57`).
  - La passe tourne pour chaque vue et chaque frame où les ombres sont allumées.
- Hypothèses : aucune.

### D4 — La création ratée de l'atlas d'ombres est avalée sans journal, et retentée à chaque frame
- Gravité : majeur (AGENTS.md §9.10, « ne jamais avaler une exception en silence », « ne pas lever d'exception à chaque frame »)
- Fichier : `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:50-55, 162-190` ; `CasaEngine/Framework/Rendering/Shadows/ShadowSettings.cs:434-435`
- Symbole : `ShadowPass.EnsureShadowMapAtlas`, `ShadowPass.TryAcquireShadowMapAtlas`, `ShadowSettings.NormalizeResolution`
- Preuve :
  - `catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or NotSupportedException) { return null; }` (lignes 186-189) ;
  - `EnsureShadowMapAtlas(context.Device, resolution); if (_shadowMapAtlas is null) { return; }` (lignes 51-55) ;
  - `private static int NormalizeResolution(int value) => Math.Max(1, value);` : aucune borne haute.
- Faits :
  - Quand aucun des deux formats (`Single`, puis `Color`) ne peut être créé, l'ombre disparaît sans aucun message.
  - `_shadowMapAtlas` reste nul, donc chaque frame retente deux créations et attrape deux exceptions.
  - Une `resolution` trop grande lue du fichier n'est pas bornée et mène à ce cas.
  - À l'inverse, `RenderPipeline` journalise chaque repli de format une fois (`AcquireSceneDepthTarget`, lignes 854-865).
- Hypothèses : le type exact de l'exception levée par MonoGame pour une taille refusée n'est pas vérifié ; si ce n'est pas l'un des trois types filtrés, l'exception remonte et arrête le rendu.

### D5 — `ViewTransparentQueue.Add` lève une exception dans le chemin de dessin
- Gravité : majeur (AGENTS.md §9.10, « ne pas lever d'exception … à chaque frame dans les chemins runtime »)
- Fichier : `CasaEngine/Framework/Rendering/Draw/ViewTransparentQueue.cs:41-46`
- Symbole : `ViewTransparentQueue.Add`
- Preuve : `if (!float.IsFinite(entry.Depth)) { throw new InvalidOperationException("A transparent mesh has a non-finite view-space depth."); }`
- Faits :
  - La profondeur vient de `GetViewDepth(center, item.World, frame.View)` (`StaticMeshRendererComponent.cs:515`), calculée à chaque frame.
  - Un transform non fini sur un seul maillage transparent lève donc à chaque frame, pendant le `Flush` du renderer (`DefaultViewPipeline.cs:132`), et le message ne nomme ni le maillage ni l'entité.
- Hypothèses : l'exception n'est attrapée nulle part entre `Flush` et `RenderPipeline.Render` (les `try` de `DefaultViewPipeline.cs:130-137` n'ont qu'un `finally`) ; au-delà de `RenderPipeline`, non vérifié.

### D6 — Le chargement des réglages d'ombre et de couleur corrige en silence ou lève sans contexte
- Gravité : majeur (AGENTS.md §9.7, « signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Rendering/Shadows/ShadowSettings.cs:206-299, 424-461` ; `CasaEngine/Framework/Rendering/Environment/ColorPipelineSettings.cs:202-289, 364-410` ; `CasaEngine/Core/Serialization/JsonHelper.cs:187-190`
- Symbole : `ShadowSettings.Load`, `ColorPipelineSettings.Load`
- Preuve :
  - `Resolution = resolutionNode.Value<int>();`, `DepthBias = depthBiasNode.Value<float>();`, `Mode = modeNode.GetEnum<ShadowMode>();` ;
  - `GetEnum<T>` : `return Enum.Parse<T>(element.GetString(), true);` ;
  - normalisation : `if (float.IsNaN(value) || float.IsInfinity(value)) { return 0.0f; } return MathF.Max(0.0f, value);`.
- Faits :
  - Une valeur hors bornes (biais négatif, exposition négative, luminosité au-delà de 8, etc.) est ramenée à la borne ou à la valeur par défaut, sans journal.
  - Un mode inconnu fait lever `Enum.Parse` sans le nom de la clé ni du monde. `Enum.Parse` accepte aussi une chaîne numérique hors de l'énumération.
  - Aucun `try` dans les deux `Load` ; aucun message ne cite la clé fautive.
  - Même famille de défaut que `retrodoc-review-sprites.md` D5 et D6 et `retrodoc-review-cameras-and-views.md` D5, pour d'autres fichiers.
- Hypothèses : le type de l'exception de Newtonsoft pour `Value<float>()` sur une chaîne n'est pas vérifié.

### D7 — Le temps d'effacement de chaque vue est toujours 0 dans les statistiques
- Gravité : mineur (mesure fausse)
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:568, 574, 594, 690`
- Symbole : `RenderPipeline.Render`, `RenderStats.ClearCpuMilliseconds`
- Preuve : `view.RenderStats.ClearCpuMilliseconds = GetElapsedMilliseconds(clearStartTimestamp);` (ligne 568), puis `view.RenderStats.Reset();` (ligne 574), qui remet `ClearCpuMilliseconds = 0.0` (`RenderStats.cs:60`).
- Faits :
  - La valeur mesurée est effacée six lignes plus loin.
  - De même, `TotalCpuMilliseconds += ...` (ligne 594) est écrasé par `TotalCpuMilliseconds = ...` (ligne 690).
  - `rg ClearCpuMilliseconds` ne trouve aucun lecteur hors de ces deux fichiers.
- Hypothèses : aucune.

### D8 — Le chemin d'instanciation matérielle est mort, et faux s'il était allumé
- Gravité : mineur (défaut latent)
- Fichier : `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:437-501` ; `CasaEngine/Framework/Rendering/Draw/InstanceBatcher.cs:17-23, 104-130` ; `Draw/OpaqueAndTransparentPasses.cs:36-39` ; `Draw/SceneDepthPass.cs:67`
- Symbole : `InstanceBatcher.DrawInstancedGroup`, `OpaquePass.Execute`, `StaticMeshRendererComponent.Flush`
- Preuve :
  - aucun producteur de `ShaderFeature.Instanced` : `rg "ShaderFeature.Instanced|IsInstanced\s*=|AddInstancedFeature"` ne trouve, hors des tests, que `RenderFeatureResolver.cs:68` (sur `input.IsInstanced`) et `:164`, sans appelant qui passe `IsInstanced = true` (les seuls appels de `Resolve` et `ResolveSkinned` hors des tests, `MaterialBase.cs:103` et `SkinnedMeshRendererComponent.cs:804`, ne le passent pas) ; `ResolveForMesh` (`RenderFeatureResolver.cs:85-88`) ne le passe pas ; rien dans `CasaEngine/Framework/Materials/` ;
  - groupe trop petit : `if (group.Count < _instanceBatcher.MinInstanceThreshold) { continue; // too small → handled by regular path }` (lignes 477-479), alors que `OpaquePass` saute tout élément instancié : `if ((item.Features & ShaderFeature.Instanced) != 0) { continue; }` ;
  - ordre : les groupes sont dessinés (ligne 495) avant `_pipeline.Render(...)` (ligne 501), donc avant la passe d'ombre, le ciel et la pré-passe de profondeur ;
  - `InstanceBatcher` ignore `SubMesh` : `primitiveCount: primCount` avec `startIndex: 0` et `IndexCount / 3` (lignes 120-130) ;
  - la doc de la classe cite `BeginFrame` et `Flush`, qui n'existent pas, et un `GroupBy` LINQ (lignes 16-19).
- Faits :
  - En production, aucun élément n'est instancié : le chemin ne tourne pas.
  - S'il tournait : un groupe de moins de 4 éléments ne serait dessiné par personne ; les groupes ne recevraient pas les ombres de la frame (atlas vidé à la ligne 323, rempli après) ; ils manqueraient à la pré-passe de profondeur (donc au SSAO) ; deux sous-maillages d'un même maillage et matériau seraient dessinés en entier.
  - Le commentaire « Items that go through instancing are removed from the regular draw list » (ligne 438) est faux : rien n'est retiré, `OpaquePass` les filtre.
- Hypothèses : `_device.SetVertexBuffers(new VertexBufferBinding(...), new VertexBufferBinding(...))` alloue un tableau `params` par appel ; la signature MonoGame n'est pas vérifiée.

### D9 — Les ombres ne gèrent qu'une lumière directionnelle ; `CastShadows` des lumières ponctuelles et spots n'a aucun effet
- Gravité : mineur (fonctionnalité partielle exposée)
- Fichier : `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:9-12, 44-48, 212-223` ; `Shadows/ShadowLight.cs:5-10` ; `Shadows/ForwardShadowResources.cs:8-9` ; `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs:32, 189-214`
- Symbole : `ShadowPass.FindShadowCastingDirectionalLightIndex`, `ShadowLightType.Spot`, `ShadowLightType.Point`
- Preuve :
  - « V1 only supports the first visible shadow-casting directional light » (ligne 11) ;
  - `ShadowLightType { Directional, Spot, Point }` ; la liste de `ForwardShadowResources` est dimensionnée pour les trois types ;
  - `LightComponent` passe `CastShadows` aux `PointLight` et `SpotLight` (lignes 195, 214).
- Faits :
  - Seule la première lumière directionnelle `CastShadows` produit une ombre ; `Spot` et `Point` ne sont jamais construits : `rg "ShadowLightType\."` dans `CasaEngine/` ne trouve que `ShadowPass.cs:267` (construction `Directional`) et deux tests `== Directional` / `!= Directional` (`ForwardLightBinder.cs:244`, `SkinnedMeshRendererComponent.cs:436`).
  - Le champ `CastShadows` d'une lumière ponctuelle ou spot est donc lu, copié et sans effet.
- Hypothèses : l'éditeur montre ce champ pour tous les types de lumière (non vérifié dans l'inspecteur).

### D10 — Ressources GPU non libérées par le pipeline et les passes
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/RenderPipeline.cs:43, 199-201, 296-300` ; `PostProcess/BloomRenderer.cs:48-56` ; `PostProcess/SsaoRenderer.cs:34-42` ; `Draw/ShadowPass.cs:18, 192-210`
- Symbole : `RenderPipeline.Dispose`, `BloomRenderer`, `SsaoRenderer`, `ShadowPass`
- Preuve : `public void Dispose() { _iblCache.Dispose(); _iblCubeGenerator?.Dispose(); }`.
- Faits :
  - `Dispose` ne libère ni `_sceneRt`, ni `_pixel` (`new Texture2D(graphicsDevice, 1, 1)`), ni les `BlendState` créés par `BloomRenderer` et `SsaoRenderer`.
  - `ShadowPass` n'a pas de `Dispose` : son atlas reste pris dans le pool jusqu'à un changement de résolution.
  - `RenderPipeline.Dispose` est appelé par `CasaEngineGame.cs:900`.
- Hypothèses : sans effet visible tant qu'un seul pipeline vit par device ; dans l'éditeur, où plusieurs jeux partagent le device (hypothèse de `retrodoc-review-cameras-and-views.md` D6), les fuites s'additionnent.

### D11 — Abstractions et valeurs sans usage, documentation contraire au code
- Gravité : mineur (AGENTS.md §9.2, « pas d'abstraction pour un système simple »)
- Fichier : `CasaEngine/Framework/Rendering/IRenderPipeline3D.cs:15-29` ; `ForwardRenderPipeline.cs:90-94` ; `Draw/RenderPass.cs:12-21` ; `RenderPipeline.cs:167-173, 1480-1494`
- Symbole : `IRenderPipeline3D`, `ForwardRenderPipeline.Initialize`, `RenderPassType.DepthPrePass`, `RenderPassType.OverlayPass`, `RenderPipeline.ValidateStatePerView`
- Preuve :
  - `public void Initialize(GraphicsDevice device) { // Nothing to initialise for the basic forward pipeline. }` ;
  - `/// <summary>Renders opaque geometry front-to-back.</summary> OpaquePass,` contre `SortKeyGenerator.cs:16` « depth is not encoded » ;
  - `ValidateDeviceState` : le commentaire parle de « Blend/Depth/Rasterizer », le code ne teste que `BlendState` (lignes 1486-1492).
- Faits (recherche `rg` sur `*.cs`) :
  - `IRenderPipeline3D` n'a qu'une implémentation et n'est utilisé comme type nulle part ; `Initialize` n'est jamais appelé.
  - `DepthPrePass` n'est cité que par un test (`SceneDepthShaderCoverageTests.cs:119`) ; sa doc le dit inutilisé (`RenderPass.cs:26`). `OverlayPass` : aucune utilisation trouvée.
  - `ValidateStatePerView` n'est affecté nulle part.
- Hypothèses : aucune.

### D12 — La clé de tri des transparents sature à 409,5 unités et mesure depuis l'origine du maillage
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Rendering/Draw/SortKeyGenerator.cs:58-59` ; `StaticMeshRendererComponent.cs:360, 395`
- Symbole : `SortKeyGenerator.Generate`
- Preuve : `var distBits = (uint)Math.Clamp((int)(distance * 10f), 0, 0xFFF);` ; `float dist = Vector3.Distance(meshInfo.World.Translation, frame.CameraPosition);`.
- Faits :
  - 12 bits au dixième d'unité : au-delà de 409,5 unités tous les transparents ont la même distance, et l'ordre retombe sur shader, matériau et maillage, non sur la profondeur.
  - La distance est euclidienne depuis l'origine du transform, alors que `ViewTransparentQueue` trie par la profondeur de vue du centre de dessin (`StaticMeshRendererComponent.cs:514-515`). Voir X6.
  - Ce tri ne sert que quand le renderer est vidé sans file de vue (`deferTransparency` faux, `ForwardRenderPipeline.cs:115`) ; `DefaultViewPipeline` donne toujours une file (`DefaultViewPipeline.cs:129`).
- Hypothèses : les pipelines de vue qui appellent `Flush` sans file (éditeur ?) ne sont pas identifiés.

### D13 — Deux règles différentes pour savoir si un élément est transparent
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:88` ; `Draw/RenderItem.cs:98-99` ; `StaticMeshRendererComponent.cs:483`
- Symbole : `ShadowPass.Execute`, `RenderItem.Queue`
- Preuve : la passe d'ombre teste `item.Material.Queue >= RenderQueue.Transparent` ; les autres passes testent `item.Queue`, qui vaut `CompiledMaterial?.Queue ?? Material?.Queue ?? RenderQueue.Opaque`.
- Faits : quand `CompiledMaterial.Queue` diffère de `Material.Queue`, la passe d'ombre et les passes de couleur ne classent pas l'élément pareil.
- Hypothèses : je n'ai pas vérifié si un matériau compilé peut avoir une file différente de son matériau source (S12).

### D14 — Le nombre de primitives suppose partout une liste de triangles
- Gravité : question
- Fichier : `Draw/RenderPass.cs:102` ; `Draw/ShadowPass.cs:134` ; `Draw/SceneDepthPass.cs:122` ; `Draw/InstanceBatcher.cs:120`
- Symbole : `RenderPass.DrawItem`, `ShadowPass.DrawShadowCaster`, `SceneDepthPass.DrawItemDepth`, `InstanceBatcher.DrawInstancedGroup`
- Preuve : `int primCount = item.Mesh.IndexBuffer!.IndexCount / 3;` puis `DrawIndexedPrimitives(item.Mesh.PrimitiveType, 0, 0, primCount)`.
- Faits : le type de primitive est lu sur le maillage, mais le compte est toujours `IndexCount / 3`. Pour une `TriangleStrip` ou une liste de lignes le compte est faux.
- Hypothèses : je ne sais pas si un `StaticModelMesh` peut avoir un autre type que `TriangleList` (S13).

Défauts déjà consignés ailleurs, cités sans être réécrits :
- `RenderPipeline.ApplyResolutionScale` (lignes 396, 1417-1442) : `retrodoc-review-cameras-and-views.md` D2. Relu, rien à ajouter.
- `GraphicsStateGuard` lit les cibles à chaque capture, appelé à la ligne 454 pour chaque vue et dans `ShadowPass.cs:69` : `retrodoc-review-cameras-and-views.md` D14. `ShadowPass` en est un appelant de plus, par vue et par frame.
- Le pool de cibles jamais vidé : `retrodoc-review-cameras-and-views.md` D6 ; `RenderPipeline` utilise `RenderTargetPool.Shared` sans test de nullité (lignes 814, 843, 909, 1085).

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg "(?i)\bpsx\b|playstation|\bps1\b|decompil|alundra"` dans `CasaEngine/Framework/Rendering/` : 13 fichiers trouvés, tous hors du périmètre S10 (`ScrollingLayers/`, `ScreenEffects/`, `CellularLayers/`, `EffectQuads/`, `Depth/SpriteBlendMode.cs`, `Models/RiggedModel.cs`). Aucun ADR cité par le code lu ne nomme la PSX.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Éviction des cibles HDR comptée en appels de `Render`, non en temps
- Fichiers : `CasaEngine/Framework/Rendering/HdrTargetEviction.cs:12-22` ; `RenderPipeline.cs:362, 1029-1037`
- Symboles : `HdrTargetEviction.MaxIdleRenders`, `HdrTargetEviction.IsStale`, `RenderPipeline._renderIndex`
- Preuve : `public const int MaxIdleRenders = 4;` et `return currentRender - lastUsedRender > maxIdleRenders;`, avec `_renderIndex++` à chaque `Render`.
- Faits : une cible inutilisée est détruite après quatre appels de `Render`, quelle que soit la durée écoulée. Le commentaire donne la raison : « so that a view throttled to a lower rate keeps its target between its renders » (lignes 13-15).
- Systèmes qui en dépendent : S10 (cibles HDR, bloom, FXAA, pré-passe, SSAO).
- Piste : rien ne relie cette règle à la PSX ; je la relève seulement parce qu'elle avance par appel et non par temps (règle du dépôt). Une vue limitée à moins d'un quart de la cadence d'affichage (`ViewUpdateMode.Throttled`) perd sa cible entre deux rendus : à trancher par l'auteur.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Sauvegarde et restauration de l'état du GPU écrites à la main dans cinq classes
- Fichiers et symboles : `BloomRenderer.Render` (`BloomRenderer.cs:96-100, 173-178`), `SsaoRenderer.Render` (`SsaoRenderer.cs:69-74, 104-111`), `FxaaRenderer.Draw` (`FxaaRenderer.cs:34-37, 53-56`), `SceneDepthPrepass.BeginDraw` et `EndDraw` (`SceneDepthPrepass.cs:119-126, 145-158`), `ViewTransparentQueue.Draw` (`ViewTransparentQueue.cs:59-63, 100-104`), contre `GraphicsStateGuard`.
- Preuve : chacun lit `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` (et parfois `[1]`, le viewport, la cible), puis les remet. `SceneDepthPrepass.cs:48-49` donne la raison : « GraphicsStateGuard allocates one array per capture ».
- Ce qu'ils font en commun : le même instantané d'état, avec des listes d'états différentes (le scissor seulement dans `SceneDepthPrepass`, le sampler 1 seulement dans `SsaoRenderer`, `SceneDepthPrepass` et `ViewTransparentQueue`).
- Qui appelle : `RenderPipeline.ApplyBloom`, `ApplySsao`, `RenderHdrView` ; `SceneDepthPass` et les renderers de maillages ; `DefaultViewPipeline.cs:160`. `GraphicsStateGuard` : `RenderPipeline.cs:454`, `ShadowPass.cs:69`.
- Systèmes qui en dépendent : S10, S13.
- Piste : même constat que `retrodoc-review-cameras-and-views.md` X4 pour `PresentWithWindowFeedback` ; un instantané sans allocation remplacerait les deux formes.

### X2 — Le dessin d'un `RenderItem` écrit trois fois
- Fichiers et symboles : `RenderPass.DrawItem` (`RenderPass.cs:75-108`), `ShadowPass.DrawShadowCaster` (`ShadowPass.cs:101-140`), `SceneDepthPass.DrawItemDepth` (`SceneDepthPass.cs:88-128`).
- Preuve : les trois posent `SetVertexBuffer` et `Indices`, puis `if (item.SubMesh is { } sub) { for (passes) DrawIndexedPrimitives(..., sub.VertexOffset, sub.IndexStart, sub.PrimitiveCount) } else { IndexCount / 3 ... }`. Les deux derniers résolvent aussi le rasterizer et le sampler par la même chaîne `item.CompiledMaterial?.RasterizerState ?? item.Material.RasterizerState ?? RasterizerState.CullCounterClockwise` (`ShadowPass.cs:103-115`, `SceneDepthPass.cs:90-99`), déjà écrite dans `RenderStateCache.cs:65-66`.
- Ce qu'ils font en commun : la soumission d'un élément, entier ou sous-maillage, pour chaque passe du shader.
- Qui appelle : `OpaquePass`, `TransparentPass` ; `ShadowPass.Execute` ; `SceneDepthPass.Execute`.
- Systèmes qui en dépendent : S10.
- Piste : D14 se corrigerait à un seul endroit si la soumission était commune.

### X3 — Prise d'une cible dans le pool, avec tampon et compteur, écrite cinq fois
- Fichiers et symboles : `RenderPipeline.AcquireHdrTarget` (lignes 1083-1113), `AcquireSceneDepthTarget` (836-877), `AcquireSsaoTarget` (902-942), `AcquireFxaaTarget` (812-827), `BloomRenderer.AcquireTarget` (`BloomRenderer.cs:201-221`).
- Preuve : chacun fait `int countBefore = pool.TotalCount; ... pool.Acquire(...); _hdrLastUsedRender[(w, h, format, depth)] = _renderIndex; if (pool.TotalCount != countBefore) { ...Count++; Logs.WriteDebug(...) }`. Trois d'entre eux ajoutent une boucle de repli de format.
- Ce qu'ils font en commun : prendre une cible, la marquer pour `HdrTargetEviction`, compter sa création.
- Qui appelle : `Render`, `RenderHdrView`, `BeginSceneDepth`, `ApplySsao`, `BloomRenderer.Render`.
- Systèmes qui en dépendent : S10.
- Piste : la classification inverse, par format, dans `ReleaseUnusedHdrTargets` (lignes 1039-1075) dépend de ces cinq copies et le commentaire des lignes 1044-1047 admet qu'un atlas d'ombres de même clé serait mal compté.

### X4 — Quatre méthodes `Set…Effect` identiques
- Fichiers et symboles : `RenderPipeline.SetTonemapEffect`, `SetBloomEffect`, `SetFxaaEffect`, `SetSsaoEffect` (lignes 208-274).
- Preuve : même corps `ArgumentNullException.ThrowIfNull(effect); if (_x == null) { _x = new ShaderWrapper(effect); } else { _x.ReplaceEffect(effect); }`.
- Ce qu'ils font en commun : poser ou remplacer un effet intégré.
- Qui appelle : le jeu au chargement et `TryReloadBuiltInShader` (lignes 306-342).
- Systèmes qui en dépendent : S10, S12 (rechargement à chaud).
- Piste : doublon de forme, bas risque.

### X5 — Deux tris des transparents, avec deux mesures de distance
- Fichiers et symboles : A = `SortKeyGenerator.Generate` (bits de distance, `SortKeyGenerator.cs:53-63`) lu par `TransparentPass.Execute` ; B = `ViewTransparentQueue.Draw` et `CompareOrder` (`ViewTransparentQueue.cs:66, 127-151`).
- Preuve : A trie par `0xFFF - distBits` sur la distance euclidienne de l'origine (`StaticMeshRendererComponent.cs:360`) ; B trie par la profondeur de vue du centre de dessin (`GetViewDepth`, ligne 124-125), puis par ordre de soumission.
- Ce qu'ils font en commun : l'ordre de l'arrière vers l'avant des éléments transparents.
- Qui appelle : A quand le renderer est vidé sans file (`ForwardRenderPipeline.cs:113-121`, `deferTransparency` faux) ; B depuis `DefaultViewPipeline.cs:160`, pour les maillages statiques et skinnés ensemble.
- Systèmes qui en dépendent : S10, S13.
- Piste : les deux ordres peuvent différer pour la même scène (D12).

### X6 — Insertion par score des lumières ponctuelles et spots écrite deux fois
- Fichiers et symboles : `LightingContext.InsertPointLight` (lignes 147-174) et `InsertSpotLight` (lignes 176-203) ; `AddPointLight` et `AddSpotLight` (lignes 86-117).
- Preuve : même corps, seul le tableau change (`PointLights`/`_pointLightScores` contre `SpotLights`/`_spotLightScores`).
- Ce qu'ils font en commun : garder les huit meilleures lumières locales, triées par score.
- Qui appelle : `LightComponent.AppendPointLight` et `AppendSpotLight` (`LightComponent.cs:189, 205`).
- Systèmes qui en dépendent : S10, les shaders éclairés (S12).
- Piste : doublon de forme, bas risque.

### X7 — Construction de la direction de la lumière recopiée dans `ShadowPass`
- Fichiers et symboles : `ShadowPass.BuildDirectionalShadowViewProjection` (lignes 308-322) et `BuildPerspectiveShadowViewProjection` (lignes 353-364).
- Preuve : le même bloc `if (direction.LengthSquared() <= 0.0001f) { direction = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f)); } else { direction.Normalize(); }` et le même choix du vecteur haut `MathF.Abs(Vector3.Dot(direction, Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up`.
- Ce qu'ils font en commun : la base de la caméra de la lumière.
- Qui appelle : `ShadowPass.CreateDirectionalShadowLight` (lignes 243-264).
- Systèmes qui en dépendent : S10 et le shader de réception des ombres.
- Piste : doublon local, bas risque.

### 3.2 Candidats

### C1 — Lecture et normalisation des réglages de rendu, sur le même gabarit
- Fichiers et symboles : A = `ShadowSettings` (`Load`, `NormalizeNonNegative`, `NormalizeRange`, lignes 206-299, 424-461) ; B = `ColorPipelineSettings` (`Load`, `NormalizeNonNegative`, lignes 202-289, 402-410).
- Preuve : `NormalizeNonNegative` est identique dans les deux fichiers ; les deux `Load` répètent `if (element.TryGetValue("…", StringComparison.OrdinalIgnoreCase, out var node)) { X = node.Value<float>(); }`.
- Ce qu'ils font en commun : lire un objet de réglages optionnels d'un monde et borner chaque valeur.
- Qui appelle : `WorldEnvironmentSettings` (S11, non relu ; cité par la doc de `ColorPipelineSettings.cs:9`).
- Systèmes qui en dépendent : S10, S11.
- Piste : à trancher par l'auteur ; c'est aussi le lieu où D6 se corrigerait.

## 4. Réponses aux points de la fiche S10

1. `ForwardRenderPipeline.cs:90-94`, `Initialize` vide : confirmé. De plus, `Initialize` n'est appelé nulle part et `IRenderPipeline3D` n'est utilisé comme type nulle part (D11).
2. `LightingContext.cs:9`, « Fully implemented in Phase 5 » : lu en entier. La collecte, les plafonds (8 directionnelles, 8 ponctuelles, 8 spots), le classement par score et `CopyFrom` sont présents ; rien n'est vide. La phrase n'est pas contredite par le code, c'est un repère de phase périmé. Même chose pour `RenderContext.cs:21`, « Null until Phase 5 » : `StaticMeshRendererComponent.cs:313` remplace une lumière nulle par `DefaultLighting`.
3. Marqueurs (`NotImplementedException`, `[Obsolete]`, `TODO`, `FIXME`, `HACK`, `XXX`) : aucun dans les 42 fichiers (recherche `rg` sur `CasaEngine/Framework/Rendering/`, 13 fichiers trouvés, tous hors périmètre). Confirmé. La fiche manquait d'autres fonctionnalités partielles : D8 (instanciation morte), D9 (ombres des lumières locales).
4. Mentions PSX établies : aucune, confirmé (partie 2.1).
5. Soupçons PSX : aucun soupçon d'imitation. H1 est relevé seulement pour la règle du temps écoulé.
6. Doublons candidats « aucun » : contredit, voir X1 à X7 et C1.
7. Renvoi à S11 (ciel) : `SkyPass` (31 lignes) ne fait que déléguer à `SkyCubemapRenderer.Draw` (`SkyPass.cs:24-29`) ; le renderer, `SkyBackgroundViewPipeline` et `IblCache` restent en S11 et ne sont pas relus. Pas de doublon constaté côté S10.
8. Renvoi à S15 (clés de tri) : écarté, comme `retrodoc-review-sprites.md` §4 point 18. `SortKeyGenerator` est une clé 64 bits de regroupement d'état 3D, `RenderSortKey2D` un ordre de peintre 2D. Le doublon réel est à l'intérieur de S10 (X5).
9. Types d'entrée : tous confirmés à la lecture. Ordre fixe Shadow, SceneDepth, Sky, Opaque, Transparent : `ForwardRenderPipeline.cs:29-33`. `ShadowPass` V1 : ligne 11 et D9. `SceneDepthPass` et ADR-0116 : `SceneDepthPass.cs:9`. `BloomRenderer` et ADR-0108 : `BloomRenderer.cs:9`. `SsaoRenderer` et ADR-0116 : `SsaoRenderer.cs:8`. Le tri « fait en amont » est fait par `StaticMeshRendererComponent.cs:435` avec `RenderItemOrder.Comparison`.
10. Limites de lecture de la fiche (`RenderStateCache`, `ViewTransparentQueue`, `SortKeyGenerator`, `RenderItemOrder`, `InstanceData`, `ColorPipelinePlanner`, `HdrTargetEviction`) : tous lus en entier. Rôle de `ColorPipelinePlanner` : décision pure, sans GPU, de passer ou non une vue par la cible HDR et de choisir où écrire le tonemap (`InitialTarget`, `SceneRt`, `RetainedTarget`, `ViewSurface`) ; en `Legacy`, avec un rectangle vide ou sans effacement de couleur, la réponse est « pas de HDR » (`ColorPipelinePlanner.cs:49-73`).
11. `LightComponent` comme seul composant exposé : confirmé par `WorldLightCollector` (`IRenderLightSource`, lignes 58-60, 73-76). Voir D9 pour son champ `CastShadows`.
12. Outil d'éditeur : rien trouvé dans le périmètre lu ; non cherché dans `CasaEngine.Editor/`.
13. Tests GPU : non lancés (consigne). Lus seulement comme preuve d'usage par `rg` (`ShadowPipelineCoverageTests.cs:14, 55`, `SceneDepthShaderCoverageTests.cs:119, 260`, `SceneDepthPrepassGpuTests.cs:168`).

## 5. Rattachements (P21)

- `StaticMeshRendererComponent` (`CasaEngine/Framework/Application/Components/`) : il possède le `ForwardRenderPipeline` (ligne 51), le `RenderStateCache` (ligne 30), l'`InstanceBatcher` (ligne 173), construit et trie la liste des `RenderItem` et lance les passes (lignes 300-522). C'est le constructeur de frame du pipeline 3D. Il est hors de la fiche S10 et a sa place naturelle en S13 (modèles) ; la frontière retenue ici : S10 = passes et tri, S13 = production des éléments par maillage. Sa partie lue est citée comme preuve (D8, D12).
- `ViewTransparentQueue` et `RenderSubmissionOrder` (`Draw/ViewTransparentQueue.cs`) : dans S10 par leur dossier, mais nourris par les renderers statique et skinné (S13). Rattachement à S10 confirmé.
- `SkyPass` : la passe est S10, son `SkyCubemapRenderer` est S11.
- `IblCache` et `IblCubeGenerator` : possédés et vidés par `RenderPipeline` (lignes 58-63, 366-367), mais S11 par la fiche. Frontière gardée.
- `ColorSpace.cs` : lu par la revue des caméras, utilisé par le pipeline couleur (`RenderPipeline.cs:531`). Il irait mieux en S10.
- `IPostTonemapRenderer` et `ISceneDepthQueryRenderer` : contrats du pipeline couleur (S10) ; leurs implémentations sont `Renderer2DComponent` (rattachement discuté par `retrodoc-review-sprites.md` §5) et l'occlusion du lens flare (S11, ADR-0262 cité par `ISceneDepthQueryRenderer.cs:4`).
- `FrozenFrames/` (`FrameCapturePlanner`, `FrameRetention`) et `ScreenFeedback/` (`ScreenFeedbackPass`) : appelés par `RenderPipeline.Render` (lignes 410-421, 426-441, 601-612, 680-687), hors de la fiche S10 et non lus au-delà des signatures. Leur système est à nommer par l'auteur.
- `Skinning*.cs` et `OpenGlSeamlessCubeMaps.cs` : rangés en S10 par la revue des caméras, non lus ici. Par leur nom, le premier irait en S13 et le second en S11 (la fiche S11 le nomme) : à confirmer.
- `ShaderWrapper`, `ShaderBindCache`, `RenderShaderSelector`, `RenderFeatureResolver` : S12, cités seulement.

## 6. Limites de lecture

- `StaticMeshRendererComponent.cs` n'est lu qu'aux lignes 295-581 ; son chargement des shaders et sa durée de vie (disposition de l'`InstanceBatcher`) ne sont pas vérifiés.
- `SkinnedMeshRendererComponent` (injection des ombres par `PostShadowPassCallback`, pré-passe skinnée) : non lu (S13).
- `FrameCapturePlanner`, `FrameRetention`, `ScreenFeedbackPass` : seulement les lignes trouvées par `rg`.
- `WorldLightCollector` visite `RootComponent` puis `ComponentList` (lignes 43-62). Une lumière comptée deux fois n'est possible que si la racine est aussi dans `_components` ; `Entity.cs:873` et `1347-1353` suggèrent que non, sans preuve complète (S01). Non relevé comme défaut.
- Le comportement de MonoGame (énumérateur boxé, `SetVertexBuffers` à `params`, `Vector3.Normalize` d'un vecteur nul, type d'exception d'une cible refusée) n'est pas vérifié dans ses sources ; les entrées qui en dépendent le disent.
- Les ADR 0105 à 0116 ne sont lues que par leur titre et leur statut (toutes `Proposed`) ; ADR-0116 par mots-clés. Aucune contradiction code contre ADR n'est donc affirmée.
- Recherche des appelants faite par `rg` seulement ; je n'ai utilisé ni CodeGraph ni Serena. L'absence d'un appelant n'est pas une preuve absolue.
- Aucun build, test, démo (`StaticShadowValidationDemo`, `ColorPipelineDemo`, `PbrMaterialDemo`) ni éditeur lancé.

## 7. Décompte

- Défauts (D) : 14 (0 bloquant, 6 majeurs, 6 mineurs, 2 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 1
- Doublons constatés (X) : 7
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D15 à D16) : 2 (1 bloquant, 1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.20), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `19ac21338`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D15 — Un caster hors du frustum de la caméra n'est pas dessiné dans la shadow map
- Gravité : bloquant (résultat faux : l'ombre d'un objet hors champ, par exemple derrière la caméra mais dans la carte, disparaît et réapparaît quand la caméra tourne)
- Fichier : `CasaEngine/Framework/Scene/World/World.cs:1323-1324` ; `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:85`
- Symbole : `World.Draw`, `ShadowPass.Execute`, `SkinnedMeshRendererComponent.DrawShadowCasters`
- Preuve : `var boundingFrustum = new BoundingFrustum(frame.ViewProjection); SpatialServices.WorldIndex.Query(boundingFrustum, _entitiesVisible);` ; seuls ces `Entity.Draw` appellent `AddMesh` (`StaticModelSubMeshComponent.cs:90`, `SkinnedMeshComponent.cs:417`) ; `StaticMeshRendererComponent.Flush` construit les `RenderItem` à partir de `_meshInfos` seulement (`StaticMeshRendererComponent.cs:329`) et la passe d'ombre parcourt cette liste (`ShadowPass.cs:85`) ; même chose côté skinné (`SkinnedMeshRendererComponent.cs:457-460`).
- Faits : aucun autre chemin ne soumet de caster à la passe d'ombre. La carte orthographique couvre un carré de demi-côté `MaxDistance` (100 par défaut) autour de la caméra, plus grand que le frustum, mais seuls les objets du frustum y sont écrits.
- Hypothèses : non vérifié en exécution.

### D16 — `RegisterPostShadowCallback` remplace le rappel existant au lieu de l'ajouter
- Gravité : mineur (piège latent d'une API publique ; aucun autre appelant dans le dépôt)
- Fichier : `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:67-68`
- Symbole : `StaticMeshRendererComponent.RegisterPostShadowCallback`, `ForwardRenderPipeline.PostShadowPassCallback`
- Preuve : `public void RegisterPostShadowCallback(Action<RenderContext> callback) => _pipeline.PostShadowPassCallback = callback;` ; le renderer skinné l'occupe (`SkinnedMeshRendererComponent.cs:188`) ; `CasaEngineGame.MeshRendererComponent` est public (`CasaEngineGame.cs:71`).
- Faits : le nom dit « Register », mais un second appel efface le premier. Si un jeu l'appelle, les casters skinnés ne sont plus écrits qu'au début du flush skinné (`SkinnedMeshRendererComponent.cs:309`), après la passe opaque statique : les maillages statiques ne reçoivent plus l'ombre des maillages skinnés.
- Hypothèses : aucune.
