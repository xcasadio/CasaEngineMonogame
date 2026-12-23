# Revue du système S12 — Matériaux et shaders

- Date : 2026-12-23
- Commit lu : `1c2f9255d`
- Objet : audit de revue du système S12, Matériaux et shaders, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.23). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S12 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

HEAD au début de la revue : `766750000` ; HEAD à la fin : `1c2f9255d` (commits de documentation seulement, aucun fichier du périmètre touché à ma connaissance). Outils : Read, `rg`, `fd`, `sed`, `wc`. CodeGraph et Serena non utilisés : les appelants ont été cherchés avec `rg` sur `--glob "*.cs"`, hors `bin/` et `obj/`.

### Lu en entier

- `CasaEngine/Framework/Materials/` (32 fichiers ; la fiche ne cite que Runtime, Compilation et Definitions, il existe aussi `Authoring/` et `Serialization/`) : `MaterialCompiler.cs` (518), `BuiltInMaterialDefinitions.cs` (404), `MaterialAsset.cs` (383), `MaterialValue.cs` (360), `MaterialBase.cs` (282), `MaterialInstancePropertyBlockMapper.cs` (263), `LitDiffuseMaterial.cs` (240), `MaterialPropertyDefinition.cs` (239), `LitPbrMaterial.cs` (200), `CompiledMaterial.cs` (198), `MaterialDependencyIndex.cs` (174), `MaterialDefinition.cs` (153), `MaterialInstanceData.cs` (131), `MaterialDefinitionRegistry.cs` (130), `MaterialRenderStateResolver.cs` (125), `MaterialCache.cs` (113), `MaterialValueJsonSerializer.cs` (108), `MaterialPropertyBlock.cs` (105), `MaterialAssetJsonSerializer.cs` (92), `UnlitTextureMaterial.cs` (92), `MaterialInstanceDataJsonSerializer.cs` (51), `MaterialSlotOverrideJsonSerializer.cs` (49), `MaterialShaderCapabilities.cs` (45), `MaterialRuntimeResolver.cs` (42), `CompiledMaterialTextureBinding.cs` (42), `MaterialAuthoringAssetCache.cs` (38), `MaterialSlotOverride.cs` (37), `ScopedRegistration.cs` (17), `MaterialPropertyFlags.cs` (13).
- `CasaEngine/Framework/Rendering/Shaders/` (13 fichiers, tous) : `ShaderVariantLibrary.cs` (365), `ForwardLightBinder.cs` (357), `ShaderParameterNames.cs` (261), `RenderFeatureResolver.cs` (200), `ShaderManager.cs` (142), `ShaderWrapper.cs` (139), `EffectiveShaderResolver.cs` (114), `BuiltInShaderCatalog.cs` (104), `RenderShaderSelector.cs` (86), `ShaderBindCache.cs` (46), `SkinningModeShaderResolver.cs` (45), `ShaderVariantKey.cs` (35), `ShaderFeature.cs` (29).
- `CasaEngine.Shaders/` : `ProjectEffectCache.cs` (342), `ShaderCompiler.cs` (173), `ShaderDependencyIndex.cs` (169), `ProcessLauncher.cs` (100), `ProjectEffectCompileResult.cs` (46), `CasaEngine.Shaders.csproj` (44), `EffectProcessorDebugMode.cs` (26), `ShaderCompiled.cs` (15), `Content.mgcb` (15).
- `CasaEngine/Content/Shaders/` : `UnlitTexture.fx` (83), `Macros.fxh` (59), `SkyCubemap.fx` (52), `DebugPrimitiveColor.fx` (48), `LegacySkyCube.fx` (40), `DebugSolidColor.fx` (40), `ColorPipeline.fxh` (31).
- Éditeur : `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` (1011), `MaterialPreviewViewport.cs` (246), `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs` (271), `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs` (298), `CasaEngine.EditorServices/Materials/MaterialDefinitionEditorRegistry.cs` (182).
- Hors périmètre, pour preuve : `MaterialAssetLoader.cs`, `docs/decisions/` ADR-0299 (jusqu'aux notes d'implémentation), `.claude/rules/rendering.md`, `.claude/skills/shader-variant-workflow/SKILL.md`.

### Lu en partie

- `CasaEngine.Shaders/TargetPlatform.cs` (97) : lignes 60-97.
- `LitForward.fx` (809) : `rg` des `technique`, lignes 774-809. `LitPbr.fx` (746) : `rg` des `technique`, lignes 99-129 et 738-746. `skinEffect.fx` (745) : lignes 1-30 et 150-260, `rg` des `technique`.
- `SceneDepth.fx` (66), `TexturedPrimitive.fx` (73), `ShadowDepth.fx` (79), `Tonemap.fx` (99), `Bloom.fx` (161), `Fxaa.fx` (187), `IblConvolution.fx` (228), `Ssao.fx` (245) : `rg` des techniques seulement.
- `Lighting.fxh` (615), `Pbr.fxh` (474) : `rg` de mots-clés seulement. `Structures.fxh` (122) : non lu.
- `CasaEngine.Editor/Runtime/EditorProjectEffectService.cs` (339) : lignes 100-249. `ProjectEffectSet.cs` (253) : lignes 1-40 et 140-179, plus `rg`.
- `GameEditor.cs` : lignes 855-886, 5666-5722, 6803-6821, 7544-7584, 8045-8068.
- Pour preuve : `StaticMeshRendererComponent.cs` (110-259, 340-419, 560-600), `RenderPass.cs` (55-114), `CasaEngineGame.cs` (542-546, 1005-1200, 1448-1467), `SkinnedMeshRendererComponent.cs` (170-180, 255-268), `AssetContentManager.cs` (55-114 et `Replace`), `EditorAssetJsonSerializer.cs` (40-72, 705-720, 1095-1170), ADR-0297 (lignes 1-40).

### Non ouverts

`MaterialPropertyGroup.cs` (9), `MaterialPropertyType.cs` (14), `MaterialPropertyOption.cs` (17), `CasaEngine.Shaders/InternalsVisibleTo.Tests.cs` (2), les 11 fichiers de `CasaEngine.Shaders/mgfxc/` (binaires et xml), et côté éditeur `MaterialInspectorView` (63), `MaterialHierarchyPanel` (89), `MaterialInspectorProperties` (210), `MaterialPropertyDescriptor` (33), `MaterialPropertySectionDescriptor` (25).

## 1. Défauts de code

### D1 — Résolution de variante : délégués et chaînes alloués à chaque draw

- Gravité : majeur (`AGENTS.md` §9.3 ; skill `shader-variant-workflow` : pas de lookup coûteux par frame)
- Fichier : `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs:132-151`, `:353-361`
- Symbole : `ShaderVariantLibrary.Get`, `GetOrResolve`, `ApplyTechnique`, `BuildTechniqueName` ; `LitDiffuseMaterial.GetTechniqueName`, `LitPbrMaterial.GetTechniqueName`
- Preuve : `RenderPass.DrawItem` appelle `shaderSelector.Resolve` pour chaque élément (`RenderPass.cs:72`) ; `RenderShaderSelector.Resolve` appelle `_variantLibrary.Get(new ShaderVariantKey(...))` (`RenderShaderSelector.cs:64`). `Get` passe à `GetOrResolve` le groupe de méthode `ResolveShader` et la lambda `(shader, resolvedKey) => ApplyTechnique(...)` (lignes 132-137) ; sur un succès de cache, `applySelection` est rappelé (lignes 146-151). `BuildTechniqueName` fait `+= "_VertexColor"` et `+= "_Instanced"` (lignes 353-361). `LitDiffuseMaterial.GetTechniqueName` concatène aux lignes 63, 72, 77, 88 ; `LitPbrMaterial.GetTechniqueName` aux lignes 108, 118.
- Faits : chaque draw crée deux délégués (conversion de groupe de méthode et lambda capturant `this`, règle du compilateur C#) et, pour un maillage à couleurs de sommet ou un matériau dont le nom est composé, une chaîne. Le cache par `ShaderVariantKey` ne mémorise pas le nom de technique choisi.
- Hypothèses : coût non mesuré ; selon la version du compilateur, la conversion de groupe de méthode statique pourrait être mise en cache, celle-ci est une méthode d'instance.

### D2 — Un shader introuvable est recherché et journalisé à chaque draw

- Gravité : majeur (`AGENTS.md` §9.10 : pas de log à chaque frame)
- Fichier : `CasaEngine/Framework/Rendering/Shaders/ShaderManager.cs:58-67` ; `RenderShaderSelector.cs:76-82` ; `ShaderVariantLibrary.cs:162`, `:272-274` ; `ShaderWrapper.cs:127`
- Symbole : `ShaderManager.GetShader`, `RenderShaderSelector.Resolve`, `ShaderVariantLibrary.ApplyTechnique`, `ShaderWrapper.SelectTechnique`
- Preuve : `GetShader` attrape l'exception de `Acquire`, fait `Logs.WriteException` puis `return null` sans mémoriser l'échec (lignes 58-67) ; `AssetContentManager.Acquire` lève pour un id absent du catalogue (`AssetContentManager.cs:64-66`). La bibliothèque met le null en cache (`resolved[key] = result`, ligne 162), mais `RenderShaderSelector.Resolve` retombe alors sur `_shaderManager.GetShader(effectiveShaderId)` (lignes 76-82), à chaque appel. `ApplyTechnique` journalise un avertissement interpolé quand aucune technique ne correspond (lignes 272-274) ; `ShaderWrapper.SelectTechnique` journalise à chaque appel infructueux (ligne 127). Le code le reconnaît : « A missing one would otherwise only show up as a warning per draw » (`StaticMeshRendererComponent.cs:239-240`), mais seule la liste LitPbr est validée au chargement.
- Faits : un `shader_asset_id` invalide dans un `.material` produit une exception attrapée et un log par draw et par frame ; une technique manquante, un avertissement par draw.
- Hypothèses : aucune.

### D3 — L'aperçu et le résolveur sans cache ne rendent jamais leurs prises de texture

- Gravité : majeur (ADR-0037 : poignées comptées ; `AGENTS.md` §9.2 : propriété explicite)
- Fichier : `CasaEngine/Framework/Materials/MaterialCompiler.cs:35-45`, `:421-427`, `:447-453` ; `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs:201` ; `MaterialRuntimeResolver.cs:34`
- Symbole : `MaterialCompiler.CompileRuntimeMaterial` (surcharge sans prises), `ResolveTextureResource`, `ResolveTextureCubeResource`, `MaterialPreviewViewport.RefreshMaterial`, `MaterialRuntimeResolver`
- Preuve : la surcharge sans liste de prises les jette ; sa doc dit qu'elle « keeps every resolved image loaded for as long as the process runs » (lignes 38-45). `ResolveTextureResource` pose `textureHandle = null` sans libération (lignes 421-427) ; `ResolveTextureCubeResource` ne rend pas la prise si `holds` est null (lignes 447-453). `MaterialPreviewViewport.RefreshMaterial` appelle cette surcharge (ligne 201) ; elle est atteinte à chaque modification de propriété (`RefreshEditedProperty` → `RefreshMaterialAsset`, `MaterialAssetInspectorPanel.cs:579`) et à chaque `RefreshInspector` et `LoadAsset` (lignes 143, 320). `MaterialRuntimeResolver` sans cache emprunte le même chemin (ligne 34).
- Faits : chaque recompilation de l'aperçu prend une prise de plus sur chaque texture du matériau, sans jamais la rendre.
- Hypothèses : le compteur grandit à chaque modification et ces textures ne sont jamais collectées par `CollectUnreferenced` pendant la session ; non observé à l'exécution. Même famille que le D2 de `retrodoc-review-sprites.md`.

### D4 — Exceptions avalées sans log dans la compilation et l'ouverture des matériaux

- Gravité : majeur (`AGENTS.md` §9.10 : ne jamais avaler une exception en silence ; §9.7 : erreurs d'assets avec contexte)
- Fichier : `CasaEngine/Framework/Materials/MaterialCompiler.cs:142-145`, `:431-435`, `:455-458` ; `MaterialDependencyIndex.cs:170` ; `CasaEngine.Editor/GameEditor.cs:7544-7584` ; `MaterialAssetInspectorPanel.cs:540-544`, `:822-861` ; `EditorRemoteMaterialCommands.cs:258`
- Symbole : `MaterialCompiler.ResolveParent`, `ResolveTextureResource`, `ResolveTextureCubeResource`, `GameEditor.TryLoadMaterialAsset`, `MaterialAssetInspectorPanel.TryLoadMaterialAsset` et `ResolveMaterialAsset`
- Preuve : `ResolveParent` : `catch { cachedMaterial = null; }` (lignes 142-145) ; idem pour les textures (431-435, 455-458) ; `GameEditor.TryLoadMaterialAsset` : `catch { return false; }` (7544-7584). La commande `material.get` répond « could not be opened: see logs.read » (`EditorRemoteMaterialCommands.cs:258`) alors que le chemin d'échec ne journalise rien.
- Faits : un parent ou une texture introuvable donne un matériau sans texture ou aux valeurs par défaut, sans aucune trace ; l'agent distant est renvoyé vers un journal vide.
- Hypothèses : aucune.

### D5 — Les renderers statique, skinné et le pipeline disposent un effet appartenant à `Game.Content` (extension du D30 des sprites)

- Gravité : majeur (`AGENTS.md` §9.2 : propriété explicite des objets)
- Fichier : `CasaEngine/Framework/Rendering/Shaders/ShaderWrapper.cs:23`, `:48-51` ; `StaticMeshRendererComponent.cs:128-136`, `:196`, `:203`, `:210`, `:216`, `:222`, `:232` ; `SkinnedMeshRendererComponent.cs:175`, `:265` ; `CasaEngineGame.cs:542-546`
- Symbole : `ShaderWrapper.ReplaceEffect(Effect, bool disposePreviousEffect = true)`, `StaticMeshRendererComponent.TryReloadBuiltInShader`, `SkinnedMeshRendererComponent`, `RenderPipeline.Set…Effect`
- Preuve : `StaticMeshRendererComponent.LoadContent` charge LitForward, UnlitTexture, LitPbr, ShadowDepth, SkyCubemap et SceneDepth par `Game.Content.Load` sans `Clone` (lignes 128-136) ; `TryReloadBuiltInShader` appelle `ReplaceEffect(effect)`, qui dispose l'effet précédent par défaut (`ShaderWrapper.cs:23, 48-51`), aux lignes 196, 203, 210, 216, 222, et fait `previousSkyEffect.Dispose()` ligne 232. `SkinnedMeshRendererComponent` : `_effect = Game.Content.Load…` (ligne 175) puis `_shader.ReplaceEffect(effect)` (ligne 265). `RenderPipeline` reçoit des effets chargés par `Content.Load` sans clone (`CasaEngineGame.cs:542-546`) et les remplace par `ReplaceEffect` (lignes 218, 236, 254, 272 du fichier du pipeline, voir X4 de `retrodoc-review-render-pipeline.md`).
- Faits : réponse à la question de la fiche : oui, les autres renderers font de même. Clonent correctement : `Line3dRendererComponent.cs:69`, `ViewBackgroundRendererComponent.cs:49`, `ParticleRendererComponent.cs:60`, `LensFlareRendererComponent.cs:117`. Le jeu passe un clone au rechargement (`CasaEngineGame.cs:1450-1467`, `TryReloadBuiltInShaderClone`, `using var baseEffect` ligne 1032) : seul le premier rechargement dispose l'instance partagée du `ContentManager`.
- Hypothèses : un `Content.Load<Effect>` ultérieur du même nom rendrait l'instance disposée (cache du `ContentManager` de MonoGame supposé, non vérifié dans ses sources).

### D6 — Un effet de projet recompilé n'atteint jamais les matériaux

- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/Shaders/ShaderManager.cs:53-56`, `:69-71` ; `CasaEngine.Editor/Runtime/ProjectEffectSet.cs:164-174`
- Symbole : `ShaderManager.Invalidate`, `ShaderManager.Clear`, `ShaderVariantLibrary.InvalidateAll`, `ProjectEffectSet.Apply`
- Preuve : `ShaderManager` garde un `ShaderWrapper` et sa prise par id (lignes 53-56, 69-71). `Invalidate`, `Clear` et `InvalidateAll` n'ont aucun appelant hors `CasaEngine.Tests` (`rg`). `ProjectEffectSet.Apply` remplace l'instance par `_assetContentManager.Replace` (ligne 172) ; `Replace` ne touche pas les prises existantes. ADR-0297 (ligne 38) met hors périmètre « replacing an effect already held by a handle (it takes the new code at the next acquisition) ».
- Faits : `ShaderManager` ne refait jamais d'acquisition pour un id déjà servi ; le null mis en cache par la bibliothèque (ligne 162) est lui aussi permanent.
- Hypothèses : un matériau qui pointe un effet de projet par `shader_asset_id` garde l'ancien code jusqu'à un changement de monde qui recrée `ShaderManager` ; non vérifié. À l'auteur : la « prochaine acquisition » de l'ADR-0297 est-elle censée couvrir les matériaux ?

### D7 — Code mort et ancien format de matériau illisible

- Gravité : mineur
- Fichier : `CasaEngine/Framework/Materials/MaterialPropertyFlags.cs` ; `MaterialDefinition.cs` (`LegacyTypeNames`) ; `MaterialDefinitionRegistry.cs` (`TryGetByRuntimeType`) ; `MaterialBase.Load`, `LitDiffuseMaterial.Load`, `UnlitTextureMaterial.Load` ; `CasaEngine.EditorServices/…/EditorAssetJsonSerializer.cs:56-62`, `:1103-1170` ; `MaterialAssetJsonSerializer.cs:53-56` ; `CasaEngine/Content/Shaders/Content.mgcb` (entrée `LegacySkyCube.fx`)
- Symbole : `SupportsOverrides`, `AffectsShaderCompilation`, `AffectsRenderState`, `Hidden` ; `SaveLitDiffuseMaterial`, `SaveUnlitTextureMaterial`, `SaveMaterialBase`
- Preuve : `rg` ne trouve aucune lecture de ces quatre flags (seuls `Required`, `AssetReference`, `AffectsTransparency` sont lus). `LegacyTypeNames` et `TryGetByRuntimeType` ne sont appelés que par des tests. L'ancien format (champ `type`) est encore écrit par `EditorAssetJsonSerializer` (lignes 56-62, 1103-1170) et lu par les `.Load` des classes runtime, mais `MaterialAssetJsonSerializer.Load` lève si `definition_id` manque (lignes 53-56). Les 10 `.material` du dépôt ont tous `definition_id`, aucun `"type": "LitDiffuseMaterial"` (`rg`, `fd`). `LegacySkyCube.fx` est compilé mais aucun code C# hors tests ne le charge (`rg`).
- Faits : un fichier écrit par `SaveLitDiffuseMaterial` ne serait pas relisible par le chargeur actuel.
- Hypothèses : ces écrivains n'ont plus d'appelant de production ; non tranché (appelants cherchés par `rg` seulement sur les noms de méthode).

### D8 — Une seule valeur invalide rend tout le matériau illisible

- Gravité : mineur (`AGENTS.md` §9.7)
- Fichier : `CasaEngine/Framework/Materials/MaterialAssetJsonSerializer.cs:83-90` ; `MaterialAsset.cs:112` ; `MaterialValue.cs:325-337`, `:350` ; `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:188`
- Symbole : `MaterialAssetJsonSerializer.Load`, `MaterialAsset.SetPropertyValue`, `MaterialValue` (validation)
- Preuve : une propriété inconnue ou hors bornes lève dans la boucle de lecture (lignes 83-90 ; `SetPropertyValue` lève ligne 112) ; `MaterialAssetLoader` journalise puis rend null. Les contrôles de bornes laissent passer NaN (`MaterialValue.cs:325-337`). Les options d'enum se comparent en `OrdinalIgnoreCase` (`MaterialValue.cs:350`) mais en `Ordinal` dans la commande distante (`EditorRemoteMaterialCommands.cs:188`).
- Faits : une propriété retirée d'une définition intégrée rend illisibles tous les `.material` qui la portent ; la commande distante refuse une casse que le runtime accepte.
- Hypothèses : aucune.

### D9 — L'inspecteur de matériau ne modifie que les propriétés de la définition

- Gravité : mineur (analogue au D21 de `retrodoc-review-sprites.md`)
- Fichier : `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:329-339`
- Symbole : `MaterialAssetInspectorPanel`
- Preuve : les lignes de l'inspecteur sont construites sur les seules `PropertyDefinitions` de la définition (329-339). `rg` ne trouve dans le code d'éditeur aucune écriture de `BlendStateName`, `Queue`, `IsTransparent`, `CastShadows`, `ReceiveShadows`, `ShaderAssetId`, `ParentMaterialAssetId`, des états depth, raster et sampler, ni de `DefinitionId`.
- Faits : ces champs du `.material` ne se modifient qu'à la main dans le JSON.
- Hypothèses : les cinq petits fichiers non ouverts (`MaterialInspectorProperties`, etc.) n'en exposent pas non plus ; la recherche `rg` les couvre, leur lecture non.

### D10 — `UnlitTextureMaterial` : repli vers des techniques d'un autre effet, couleurs de sommet ignorées

- Gravité : question
- Fichier : `CasaEngine/Framework/Materials/UnlitTextureMaterial.cs:32-33` ; `CasaEngine/Content/Shaders/UnlitTexture.fx:82-83`
- Symbole : `UnlitTextureMaterial.GetFallbackTechniqueName`
- Preuve : le repli renvoie « LitForward_Texture » ou « LitForward » (lignes 32-33), noms de techniques de `LitForward.fx`. `UnlitTexture.fx` n'a pas de technique `_VertexColor` (lignes 82-83) ; les alias de `ShaderVariantLibrary` ramènent tout vers `Unlit_*`. ADR-0299 ne vise que `LitForward.fx` et `LitPbr.fx`.
- Faits : un maillage à couleurs de sommet avec un matériau non éclairé est rendu sans ses couleurs, sans avertissement.
- Hypothèses : à l'auteur : le repli `LitForward*` est-il voulu (cas où l'effet non éclairé manque) ou un reste ?

### D11 — Compilation des shaders : fichier temporaire, encodage et exceptions

- Gravité : mineur
- Fichier : `CasaEngine.Shaders/ShaderCompiler.cs:39` ; `ProcessLauncher.cs:68`, `:77` ; `ProjectEffectCache.cs:107` ; `TargetPlatform.cs:89`
- Symbole : `ShaderCompiler.Compile`, `ProcessLauncher`, `ProjectEffectCache.Compile`, `IsUpToDate`, `GetProfileForPlatform`
- Preuve : `File.Delete` du fichier temporaire seulement sur le chemin normal, pas de `finally` (ligne 39). stdout et stderr décodés en ASCII (lignes 68, 77), donc les chemins non ASCII des lignes « Dependency: » de mgfxc sont corrompus. `ProjectEffectCache.Compile` n'attrape que `InvalidOperationException` (ligne 107). `GetProfileForPlatform` renvoie `platform.ToString()` pour une plateforme inconnue (ligne 89). `IsUpToDate` prend `DesktopGL` par défaut, l'éditeur de shaders `Windows`.
- Faits : un chemin de projet accentué casse le suivi des dépendances des effets de projet.
- Hypothèses : une `Win32Exception` de `Process.Start` (mgfxc absent) ou une `FileNotFoundException` de `HashFile` sur une dépendance supprimée remonterait non attrapée ; non exécuté.

### D12 — Rechargement des shaders intégrés compilé de façon synchrone sur le thread du jeu

- Gravité : question
- Fichier : `CasaEngine.Editor/GameEditor.cs:8058` ; `EditorShaderSourceHotReloadService.cs` (`ProcessPendingChanges`) ; `CasaEngine.Shaders/ShaderCompiler.cs` (`WaitForExit`) ; `EditorProjectEffectService.cs:183`
- Symbole : `EditorShaderSourceHotReloadService.ProcessPendingChanges`
- Preuve : l'update de l'éditeur appelle `ProcessPendingChanges` (ligne 8058), qui appelle `ShaderCompiler.Compile`, qui attend la fin de mgfxc. Les effets de projet, eux, compilent par `Task.Run` (`EditorProjectEffectService.cs:183`).
- Faits : deux politiques de thread pour la même opération.
- Hypothèses : gel de l'éditeur pendant la compilation ; non mesuré. À l'auteur : voulu ?

### D13 — Commandes distantes : `material.get` déclarée en lecture seule ouvre un panneau

- Gravité : mineur
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:63-71`, `:253-262`, `:111-143`
- Symbole : enregistrement de `material.get`, `component.material_override`
- Preuve : `material.get` est enregistrée `readOnly: true` (63-71) mais son exécution ouvre le document de matériau (253-262). Le fichier enregistre une cinquième commande, `component.material_override` (111-143), que la fiche ne cite pas.
- Faits : une commande « lecture seule » change l'état de l'interface.
- Hypothèses : aucune.

### D14 — `DebugSolidColor.fx` ne suit pas le pipeline couleur linéaire

- Gravité : question (ADR-0106)
- Fichier : `CasaEngine/Content/Shaders/DebugSolidColor.fx` ; `DebugPrimitiveColor.fx`
- Symbole : `SolidColor`
- Preuve : `DebugPrimitiveColor.fx` décode sa couleur par `DecodeColor4` de `ColorPipeline.fxh` ; `DebugSolidColor.fx` renvoie `SolidColor` sans décodage et redéfinit ses macros de modèle en `vs_4_0` au lieu d'inclure `Macros.fxh` (`vs_5_0`).
- Faits : en pipeline linéaire, la couleur de debug unie n'est pas décodée.
- Hypothèses : écart visible ou non selon l'usage ; non lancé.

### D15 — Déclaration de sommets relue à chaque draw

- Gravité : mineur (hypothèse d'allocation)
- Fichier : `CasaEngine/Framework/Rendering/Shaders/RenderFeatureResolver.cs:166-199` ; `StaticMeshRendererComponent.cs:375`, `:410`, `:584`
- Symbole : `RenderFeatureResolver.HasVertexColor`, `HasTangents`, `ResolveForMesh`
- Preuve : quand le drapeau du maillage est faux, ces méthodes appellent `VertexDeclaration.GetVertexElements()` et parcourent le tableau (166-199) ; `ResolveForMesh` est appelé par draw (lignes 375, 410, 584).
- Faits : relecture à chaque frame d'une donnée constante du maillage.
- Hypothèses : `GetVertexElements` de MonoGame copie son tableau (non vérifié dans ses sources) : ce serait une allocation par draw, §9.3.

### D16 — `MaterialCache.Invalidate` rend des textures encore utilisées (complément du D7 du game loop)

- Gravité : question
- Fichier : `CasaEngine/Framework/Materials/MaterialCache.cs:85` ; `MaterialAuthoringAssetCache.cs` ; `CasaEngineGame.cs:1157-1195`
- Symbole : `MaterialCache.Invalidate`, `RefreshLoadedStaticModelMaterials`
- Preuve : `Invalidate` rend les prises de texture du matériau compilé (ligne 85). `RefreshLoadedStaticModelMaterials` ne rafraîchit que les modèles statiques du monde courant (1157-1195) ; `MaterialAuthoringAssetCache` n'invalide que le matériau modifié.
- Faits : un renderer non rafraîchi (skinné, autre monde) garde un matériau runtime dont les textures ne sont plus tenues.
- Hypothèses : la texture peut être collectée et disposée sous ce renderer au prochain `CollectUnreferenced` ; non observé. Constat principal déjà consigné : D7 de `retrodoc-review-application-and-game-loop.md`.

### D17 — `MaterialPropertyBlock` : boxing et recherche de paramètre par chaîne à chaque draw

- Gravité : mineur (`AGENTS.md` §9.3 : pas de boxing)
- Fichier : `CasaEngine/Framework/Materials/MaterialPropertyBlock.cs:23-36`, `:81-96`
- Symbole : `MaterialPropertyBlock.Set…`, `Apply`
- Preuve : valeurs stockées dans un `Dictionary<string, object>` (23-36), donc les `float`, `Vector3` et `Vector4` sont mis en boîte à chaque `Set` ; `Apply` cherche chaque paramètre par nom (81-96).
- Faits : boxing à chaque écriture d'une surcharge d'instance.
- Hypothèses : fréquence par frame dépendante du mapper ; non mesurée.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche : `rg -i "psx|ps1|playstation|alundra|dither|affine|decomp|original binary|4096"` sur tout le périmètre ; résultats limités à des faux positifs (`TargetPlatform.cs:70`, `:75` : `PlayStation4`, `PlayStation5` ; `specular_power` borné à 128). Aucun shader du périmètre ne lit de temps ni n'avance par frame.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. `LegacySkyCube.fx` parle d'un « race world » et d'un « legacy Z-up swap » (lignes 30-31) : c'est une convention d'axes d'un ancien contenu, pas une imitation matérielle.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Ouverture d'un `.material` écrite deux fois

- Fichiers : `CasaEngine.Editor/GameEditor.cs:7544-7584` ; `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:822-861`, `:495-545`
- Symboles : `GameEditor.TryLoadMaterialAsset`, `MaterialAssetInspectorPanel.TryLoadMaterialAsset`, `ResolveMaterialAsset`
- Preuve : mêmes étapes (chemin, lecture, `MaterialAssetJsonSerializer`, `catch` muet) dans les deux classes ; `ResolveMaterialAsset` relit le fichier de la même façon.
- Dépendants : éditeur de matériaux, commandes distantes `material.*`.
- Piste : une seule méthode de chargement d'éditeur qui journalise (voir D4).

### X2 — Deux formats et deux sérialisations de matériau

- Fichiers : `MaterialBase.cs`, `LitDiffuseMaterial.cs`, `UnlitTextureMaterial.cs` (`.Load`, champ `type`) et `EditorAssetJsonSerializer.cs:1103-1170` ; `MaterialAsset.cs` et `MaterialAssetJsonSerializer.cs` (champ `definition_id`)
- Symboles : `MaterialBase.Load`, `SaveMaterialBase` ; `MaterialAssetJsonSerializer.Load` ; tables d'états de `MaterialBase` recopiées par `MaterialAsset.Allowed*`
- Preuve : voir D7 ; les deux jeux de noms d'états (blend, depth, raster, sampler) sont deux dictionnaires indépendants.
- Dépendants : S12, S8 (assets), éditeur.
- Piste : retirer l'ancien chemin après confirmation qu'aucun fichier ne l'utilise ; une table d'états unique.

### X3 — Deux suivis de dépendances et deux surveillances de shaders

- Fichiers : `CasaEngine.Shaders/ShaderDependencyIndex.cs` ; `ProjectEffectCache.cs` ; `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs` ; `EditorProjectEffectService.cs`
- Symboles : `ShaderDependencyIndex` (regex sur `#include`), `ProjectEffectCache` (lignes « Dependency: » de mgfxc)
- Preuve : deux méthodes de calcul des inclusions, deux `FileSystemWatcher`, deux politiques de thread (D12). ADR-0297 garde les shaders intégrés hors de son périmètre (ligne 38).
- Dépendants : rechargement à chaud de l'éditeur.
- Piste : un seul suivi des dépendances, celui de mgfxc étant le plus exact.

### X4 — Noms de techniques LitForward et LitPbr codés à quatre endroits

- Fichiers : `ShaderVariantLibrary.cs:219-243` ; `LitPbrMaterial.cs` ; `LitDiffuseMaterial.cs` ; `StaticMeshRendererComponent.cs:241-258`
- Symboles : `ResolveLitPbrTechnique`, `ResolveLitForwardTechnique`, `LitPbrMaterial.GetTechniqueName`, `LitDiffuseMaterial.GetTechniqueName`, `ValidateLitPbrTechniques`
- Preuve : mêmes suffixes et noms composés dans chaque fichier ; la liste de validation est écrite en dur.
- Dépendants : S10 (pipeline), S13 (modèles).
- Piste : une table unique des techniques par effet, consommée aussi par la validation (lien avec D1 et D2).

### X5 — `CompiledMaterial` recopie les états de rendu de `MaterialBase`

- Fichiers : `CompiledMaterial.cs` ; `MaterialBase.cs` ; `MaterialCompiler.cs:62-78`
- Symboles : `MaterialCompiler.CompileBoth`
- Preuve : blend, depth, raster, sampler, transparence, queue, ombres existent sur les deux objets, produits ensemble par `CompileBoth`.
- Dépendants : S10 : D13 de `retrodoc-review-render-pipeline.md` (`item.Material.Queue` contre `item.Queue`).
- Piste : une seule source des états de rendu.

### X6 — Transparence déduite à trois endroits

- Fichiers : `MaterialRenderStateResolver.cs` ; `MaterialBase.cs` et `MaterialShaderCapabilities.cs` ; `MaterialInstancePropertyBlockMapper.cs:232`
- Symboles : `MaterialRenderStateResolver.Resolve` (`>= Transparent`), `MaterialBase.IsEffectivelyTransparent` (`DiffuseColor.A`, `BaseColor.A`, `Alpha`), `CanApplyUnlitAlphaOverride` (`Queue == RenderQueue.Transparent`)
- Preuve : la troisième comparaison est une égalité, les deux autres un seuil : `Overlay` diverge.
- Dépendants : S10.
- Piste : une seule règle, rattachée au D13 du pipeline.

### X7 — Deux registres pour les mêmes wrappers de shaders intégrés

- Fichiers : `StaticMeshRendererComponent.cs:156-159`, `:167-170` ; `EffectiveShaderResolver.cs` ; `BuiltInShaderCatalog.cs:9-12`
- Symboles : `ShaderManager.RegisterShader`, `RenderShaderSelector.RegisterShader`
- Preuve : les quatre wrappers sont enregistrés deux fois ; les noms de contenu sont des constantes dupliquées entre `EffectiveShaderResolver` et `BuiltInShaderCatalog`.
- Dépendants : S10, S13.
- Piste : un seul registre.

Déjà consignés, non réécrits : X2 et C1 de `retrodoc-review-sprites.md` (shaders de sprites) ; X4 de `retrodoc-review-render-pipeline.md` (quatre `Set…Effect`) ; X1 de `retrodoc-review-application-and-game-loop.md` (parcours de rechargement) ; X des loaders de `retrodoc-review-assets.md`, dont `MaterialAssetLoader`.

### 3.2 Candidats

### C1 — `LegacySkyCube.fx` et `SkyCubemap.fx`

- Fichiers : `CasaEngine/Content/Shaders/LegacySkyCube.fx`, `SkyCubemap.fx`
- Preuve : deux ciels cubiques ; le premier n'est chargé par aucun code C# hors tests (`rg`), son commentaire parle d'un « race world » (lignes 30-31).
- Dépendants : S11 (environnement) si un contenu l'utilise encore.
- Piste : demander à l'auteur si un contenu en dépend, sinon le retirer du `Content.mgcb`.

### C2 — Macros de modèle de shader redéfinies

- Fichiers : `DebugSolidColor.fx`, `DebugPrimitiveColor.fx`, `Macros.fxh`
- Preuve : les deux shaders de debug redéfinissent leurs propres macros de modèle au lieu d'inclure `Macros.fxh` (voir D14).
- Dépendants : outils de debug.
- Piste : inclure `Macros.fxh`.

Candidats de la fiche écartés : `MaterialPropertyBlock` contre `MaterialInstancePropertyBlockMapper` (le mapper produit le bloc : deux couches) ; `MaterialRuntimeResolver` contre `MaterialCache` (le résolveur est une façade sur le cache).

## 4. Réponses aux points de la fiche S12

1. `MaterialBase.SelectTechnique` vide : redéfini dans `LitDiffuseMaterial` (lignes 119-125), `LitPbrMaterial` (131-132) et `UnlitTextureMaterial` (35-47) ; la version de base sert de défaut, pas un oubli.
2. `MaterialCompiler.cs:264` : `NotSupportedException` pour une définition enregistrée sans fabrique runtime ; c'est un usage développeur invalide, conforme à §9.10.
3. `SharpDX.xml` (dans `CasaEngine.Shaders/mgfxc/`) : documentation XML livrée avec mgfxc, hors code ; non examiné.
4. Constructeurs vides : sans problème relevé.
5. `ProcessLauncher` : lanceur de processus de MonoGame recopié, utilisé par `ShaderCompiler` ; défauts d'encodage en D11.
6. `TargetPlatform` : `PlayStation4` et `PlayStation5` sont des faux positifs PSX (énumération de MonoGame).
7. Nombre de fichiers : confirmé pour `Rendering/Shaders/` (13) ; `Materials/` compte 32 fichiers avec les sous-dossiers `Authoring/` et `Serialization/`, absents de la fiche.
8. Commandes distantes : les quatre `material.*` sont confirmées, plus `component.material_override` dans le même fichier (D13).
9. D30 des sprites : oui, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent` et le pipeline font de même (D5) ; les renderers de lignes, de fond, de particules et de lens flare clonent.
10. Démos et éditeur : non lancés (lecture seule).

## 5. Rattachements (P21)

- `ForwardLightBinder`, `ShaderBindCache` : liaison de l'éclairage par draw, iraient mieux en S10 (pipeline) ou dans le système d'éclairage.
- `EnvironmentShaderBinder` : S11 (environnement et ciel).
- `MaterialSlotOverride`, `MaterialInstanceData`, `MaterialInstancePropertyBlockMapper` : consommés par `StaticModelComponent` et `StaticModelMaterialOverrideResolver`, donc partagés avec S13.
- `MaterialDependencyIndex`, `MaterialAuthoringAssetCache` : ne servent que le rechargement à chaud de l'éditeur mais vivent dans `CasaEngine` (lien avec D6 de `retrodoc-review-application-and-game-loop.md`, §9.9).
- `ShaderDependencyIndex` : dans `CasaEngine.Shaders`, utilisé seulement par l'éditeur (`rg`).
- `CompiledEffectCacheFile` : appartient à S12, comme l'indique le P21 de `retrodoc-review-assets.md`.

## 6. Limites de lecture

- Les gros `.fx` et `.fxh` (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`, `Lighting.fxh`, `Pbr.fxh`, `Structures.fxh`, effets de post-traitement) ne sont lus qu'en partie : aucune affirmation sur leurs calculs d'éclairage.
- Non vérifié dans les sources de MonoGame : que `ContentManager.Load<Effect>` renvoie l'instance en cache (D5) et que `VertexDeclaration.GetVertexElements` copie son tableau (D15).
- Cinq petits fichiers d'inspecteur de matériau et trois petits enums de `Materials/` non ouverts ; `mgfxc/` non examiné.
- Absences d'appelants établies par `rg` seulement (D6, D7, C1), sans Serena.
- Rien n'a été exécuté : les effets à l'exécution (croissance des prises en D3, gel en D12, textures disposées en D16) restent des hypothèses.

## 7. Décompte

- Défauts : 17 (bloquant 0, majeur 5 : D1 à D5 ; mineur 7 : D7, D8, D9, D11, D13, D15, D17 ; question 5 : D6, D10, D12, D14, D16).
- Imitations PSX : établies 0, hypothèses 0.
- Doublons : constatés 7 (X1 à X7), candidats 2 (C1, C2).
- Rattachements : 6.
- Défauts ajoutés le 2026-12-23, partie 8 (D18 à D25) : 8 (5 mineurs, 3 questions)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.24), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `b254d97dd`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D18 — `MaterialCache.Clear`, `ShaderManager.Clear` et `ShaderManager.Dispose` sans appelant de production
- Gravité : mineur (ADR-0037 : les poignées comptées doivent être rendues ; `AGENTS.md` §9.2 : propriété explicite)
- Fichier : `CasaEngine/Framework/Materials/Runtime/MaterialCache.cs:89-102` ; `CasaEngine/Framework/Rendering/Shaders/ShaderManager.cs:116-141`
- Symbole : `MaterialCache.Clear`, `ShaderManager.Clear`, `ShaderManager.Dispose`
- Preuve : `rg "(?i)materialcache\??\.Clear\("` ne trouve que `CasaEngine.Tests/Rendering/MaterialCacheTests.cs:90`. Les deux seules constructions de production de `ShaderManager` (`StaticMeshRendererComponent.cs:154`, `SkinnedMeshRendererComponent.cs:229`) ne sont jamais suivies d'un `Clear` ni d'un `Dispose` : `rg "hader[Mm]anager\??\.(Dispose|Clear|Invalidate)"` ne trouve rien. Seuls les tests GPU l'utilisent avec `using`.
- Faits : les prises de texture de `MaterialCache` et les prises d'effet acquises par `ShaderManager.GetShader` ne sont rendues qu'entrée par entrée (`Invalidate`, `Recompile`), jamais en bloc. Un `ShaderManager` remplacé par un nouveau `LoadContent` garde ses prises.
- Hypothèses : `LoadContent` d'un renderer peut s'exécuter plusieurs fois dans une session (non vérifié) ; rien n'a été observé à l'exécution.

### D19 — Rechargement à chaud des shaders intégrés compilé en DirectX_11 pour un runtime DesktopGL (complément de D11)
- Gravité : question (le refus éventuel du bytecode par MonoGame ne se tranche pas par le code du dépôt)
- Fichier : `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs:20`, `:52`, `:121-125`, `:273-296` ; `CasaEngine/Content/Content.mgcb:6` ; `CasaEngine.Shaders/ShaderCompiler.cs:24`, `:76-79` ; `CasaEngine/Framework/Application/CasaEngineGame.cs:1032`
- Symbole : `EditorShaderSourceHotReloadService.ResolveTargetPlatform`, `ReloadRootShader`, `CasaEngineGame.ReloadBuiltInShader`
- Preuve : la plateforme vient de `/platform:Windows` dans `Content.mgcb` et donne `/Profile:DirectX_11`. Le bytecode est chargé par `new Effect(GraphicsDevice, …)`. Or `CasaEngine` et l'éditeur référencent `MonoGame.Framework.DesktopGL` (`CasaEngine.csproj:22`, `CasaEngine.Editor.csproj:17`), et les effets de projet sont compilés en `DesktopGL` (`ProjectEffectSet.cs:52`, `EditorProjectEffectService.cs:83`) puis vérifiés contre `DesktopGLProfile` (`EffectLoader.cs:22`).
- Faits : les deux chemins de compilation de l'éditeur n'utilisent pas le même profil. Celui des shaders intégrés ne correspond pas au framework chargé.
- Hypothèses : MonoGame DesktopGL refuserait ce bytecode, ce qui rendrait le rechargement des shaders intégrés inopérant, avec un avertissement « Shader hot reload failed » (`:151-155`). Le dossier local `CasaEngine/Content/bin/DesktopGL/` laisse penser que `MonoGame.Content.Builder.Task` construit les effets de démarrage en DesktopGL malgré `/platform:Windows`. Rien n'a été exécuté.

### D20 — Le dernier repli de technique perd `AlphaTest`, `Transparent` et `Skinned` sans avertissement
- Gravité : question (le repli est voulu, mais la découpe alpha ou le mélange disparaissent en silence)
- Fichier : `CasaEngine/Framework/Rendering/Shaders/ShaderVariantLibrary.cs:277-306`
- Symbole : `ShaderVariantLibrary.BuildTechniqueFallbackCandidates`, `ApplyTechnique`
- Preuve : après le retrait de `Instanced` et `VertexColor`, les candidats sont `BasColorTexture` ou `None` (lignes 295-303), soit `Opaque_Textured` ou `Opaque`. Si l'un d'eux existe, `ApplyTechnique` le choisit sans rien journaliser (lignes 265-268).
- Faits : un effet de projet aux noms canoniques auquel il manque `AlphaTest*` ou `Transparent*` est dessiné avec sa technique opaque, sans message. Les effets intégrés ne sont pas touchés : leurs tables d'alias couvrent tous les noms canoniques.
- Hypothèses : à l'auteur, ce repli vers une technique opaque est-il voulu ?

### D21 — Libellé surchargé de l'Inspector affiché avec ses balises `[b]…[/b]` (sous-module MGUI)
- Gravité : mineur (affichage faux, sans perte de données)
- Fichier : `MGUI/MGUI.Core/UI/Inspector/InspectorRow.cs:79`, `:92`, `:372` ; `MGUI/MGUI.Core/UI/MGTextBlock.cs:1807`
- Symbole : constructeur et rafraîchissement de `InspectorRow`, `MGTextBlock(…, bool AllowsInlineFormatting = true)`
- Preuve : l'étiquette d'une ligne de propriété est créée avec `AllowsInlineFormatting` = `node.Kind == Decorator || _IsHeader && node.Kind == Category`, donc `false` (l. 79). `_OverriddenLabelText = "[b]" + DisplayName + "[/b]"` (l. 92) est affecté quand `IsOverridden` est vrai (l. 372), ce qui arrive dès que le matériau fixe la valeur (`CasaEngine.Editor/Inspector/MaterialInspectorProperties.cs:47`). Les captures `materials-and-shaders-unlit-material.png` et `materials-and-shaders-pbr-modified.png` montrent `[b]Metallic[/b]`.
- Faits : le défaut est dans le dépôt du sous-module `MGUI/`, pas dans CasaEngine ; il est visible dans l'inspecteur de matériau.
- Hypothèses : toute autre vue de l'Inspector dont une propriété déclare `IsOverridden` affiche les mêmes balises ; non vérifié.

### D22 — `material.set_property` contrôle une texture par l'extension `texture`, sans regarder le type d'asset demandé par la définition
- Gravité : mineur (refus d'une valeur valide, acceptation d'une valeur que le sélecteur exclut)
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:25`, `:176-179` ; `CasaEngine/Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs:52` ; `CasaEngine.Editor/Inspector/MaterialInspectorProperties.cs:193-196` ; `CasaEngine/Framework/Assets/AssetInfo.cs:98-106`
- Symbole : `EditorRemoteMaterialCommands.Validate`, `MaterialTextureValueEditor.OnBound`
- Preuve : `Validate` exige `InferAssetType(texture.FileName) == "texture"`, et `InferAssetType` renvoie l'extension (`.dds` donne `dds`). La définition de **Reflection Cubemap** demande `assetKind: "dds"`, et le sélecteur filtre sur `AssetType == assetKind`.
- Faits : la commande refuse tout `.dds` pour `reflection_texture` et accepte un `.texture` que le sélecteur ne propose pas. Elle lit le type par l'extension, le sélecteur par `AssetType`.
- Hypothèses : un `.texture` posé sur `reflection_texture` échouerait au chargement du cube, sans trace (D4) ; non exécuté.

### D23 — L'aperçu de matériau est figé sur la sphère : le cube et le plan sont du code mort
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs:23-28`, `:39`, `:157-158`, `:172-173`
- Symbole : `PreviewPrimitiveKind`, `_activeShape`
- Preuve : la seule affectation de `_activeShape` est son initialisation à `Sphere` (l. 39) ; `rg "_activeShape\s*=" CasaEngine.Editor` ne trouve que cette ligne. Les branches `Cube` et `Plane` ne sont jamais atteintes.
- Faits : aucune commande ni aucun contrôle ne change la forme.
- Hypothèses : aucune.

### D24 — MaterialDemo : le cube de verre et le panneau alpha-test ne se voient pas comme le code les décrit
- Gravité : question (observé sur une seule capture, cause non établie)
- Fichier : `CasaEngine.Demos/Demos/MaterialDemo.cs:158-168`, `:265-273`, `:316-327` ; `MaterialDemo.Procedural.cs:56-85` ; `CasaEngine/Content/Shaders/UnlitTexture.fx:73-77`
- Symbole : `MaterialDemo.Initialize` (`AlphaTestPanel`, `GlassCube`)
- Preuve : ce que le code prévoit est décrit en E3 (disque vert découpé sur un plan de 2,3, cube bleu clair d'opacité ≈ 0,35). Le plan d'indices importés, avec la même texture, apparaît bien en disque (`MaterialDemo.cs:253`, `:261`, `CullNone` sous condition). La capture `docs/images/tutorials/materials-material-demo.png` montre 12 objets, un seul bloc blanc opaque à droite, aucun disque vert, aucun cube translucide.
- Faits : sur cette capture, ni la découpe ni la transparence des objets d'indices 4 et 5 ne se voient.
- Hypothèses : le panneau, vu de dos, serait éliminé par le culling par défaut (seul le plan d'indices importés passe en `CullNone`), et le bloc blanc serait le cube rendu opaque et sans teinte ; non établi, un seul lancement.

### D25 — MaterialDemo : les textes affichés par la démo contredisent son code
- Gravité : mineur
- Fichier : `CasaEngine.Demos/Demos/MaterialDemo.cs:46-49`, `:59-60`
- Symbole : `MaterialDemo.Description`, `MaterialDemo.Highlights`
- Preuve :
  - « on a row of spheres and panels » : la démo pose un anneau de 13 objets (`:282`, `:459-462`).
  - « Cutout and transparent panels » : l'objet transparent est un cube (`:322-327`).
  - « The reflection on the glossy spheres » : les deux sphères teintées (`sphereMat`, `:149-156`) n'activent pas le reflet (`use_scene_reflection_cube` vaut `false` par défaut, `BuiltInMaterialDefinitions.cs:137`) ; seule `ReflectionSphere` a un reflet (`:181-189`).
- Faits : le texte montré au joueur décrit une scène différente de celle construite.
- Hypothèses : aucune.
