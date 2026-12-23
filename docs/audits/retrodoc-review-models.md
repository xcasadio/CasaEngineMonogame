# Revue du système S13 — Modèles 3D statiques et skinnés

- Date : 2026-12-23
- Commit lu : `d84eb2106`
- Objet : audit de revue du système S13, Modèles 3D statiques et skinnés, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.25). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S13 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `6bbd00fef` (HEAD de la branche `xcasadio/docs-retrodocumentation-workflow-review`).

**Lu en entier :**
- `CasaEngine/Framework/Rendering/Models/` (20 fichiers) : `RiggedModel.cs` (1593 lignes), `RiggedModelMaterial.cs` (265), `RiggedModelPoseProvider.cs` (32), `ISkinnedMeshPoseProvider.cs` (16), `SkinnedBlendLayering.cs` (17), `SkinnedMaterialCoverage.cs` (213), `SkinnedMesh.cs` (137), `SkinnedMeshBounds.cs` (171), `StaticModel.cs` (212), `StaticModelMaterialOverrideResolver.cs` (216), `StaticModelMaterialResolver.cs` (134), `StaticModelMaterialSlot.cs` (215), `StaticModelMesh.cs` (434), `StaticModelNode.cs` (48), `SubMesh.cs` (45), `VertexElementByteOffset.cs` (16), `VertexPositionNormalTextureColor.cs` (29), `VertexPositionNormalTextureTangent.cs` (27), `VertexPositionNormalTextureTangentColor.cs` (32), `VertexPositionTextureNormalTangentWeights.cs` (30).
- `CasaEngine/Framework/Assets/Loaders/ModelLoader.cs` (30).
- `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs` (886) et `GltfRiggedMaterialReader.cs` (441), en entier (la part animation des lignes 684-848 lue pour ce qui touche la lecture, sans juger le système d'animation, S14).
- `CasaEngine.EditorServices/Import/AssimpToGltfConverter.cs` (408).
- `CasaEngine.Editor/Controls/StaticModelAssetDocumentPanel.cs` (592), `ModelPreviewViewport.cs` (227), `GltfModelPreview.cs` (43).
- Composants : `Scene/Entities/Components/StaticModelComponent.cs` (615), `StaticModelSubMeshComponent.cs` (153), `SkinnedMeshComponent.cs` (1022), `PrimitiveComponent.cs` (45), `ArrowComponent.cs` (84) ; `Application/Components/StaticMeshRendererComponent.cs` (612), `SkinnedMeshRendererComponent.cs` (1108).
- `CasaEngine/Framework/Rendering/SkinningMode.cs` (6), `SkinningModeSelection.cs` (7), `SkinningModeSelectionResolver.cs` (31), `Rendering/Shaders/SkinningModeShaderResolver.cs` (45).
- La fiche S13 de `docs/audits/retrodoc-audit-systems.md` (lignes 410-447).

**Lu en partie :**
- `CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs` : lignes 48-49 (taille de la palette), 605-625 (`UpdateSkinningPalette`), 655 (S14, preuve seulement).
- `CasaEngine/Content/Shaders/skinEffect.fx` : lignes 190-191 (`Bones[128]`, `BonesDualQuaternion[256]`) par `rg`.
- `CasaEngine/Framework/Scene/Entities/Entity.cs:302-326` (copie d'entité), `EntityComponent.cs:243-248` (`CloneWithName`), `SceneComponent.cs:226-299`, `World.cs:377-390, 910-931`.
- `CasaEngine.Editor/Controls/EntitiesPanel.cs:805-815`, `Remote/EditorRemoteEditCommands.cs:195-206`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:880-891`, `CasaEngine.EditorServices/StaticModels/StaticModelAssetDocument.cs:33-43`, `CasaEngine.Editor/Controls/MaterialPreviewViewport.cs:84-104`, `AssetPreviewPanel.cs` (lignes citant `_model`).
- `CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs:84-90`, `CasaEngine.Tests/Graphics/StaticModelImportReadTests.cs:60-66`, `CasaEngine.Tests/Animation/SkinnedMeshComponentPlaybackTests.cs:103-117` (preuve d'usage).
- ADR-0037 (lignes 1-60). Titres seulement : ADR-0290, 0291, 0292, 0299, 0307.
- Audits voisins, pour ne pas réécrire leurs constats : `retrodoc-review-render-pipeline.md` (D8, D10-D14, X1-X5), `retrodoc-review-assets.md` (D1, D6, D15, D16), `retrodoc-review-sprites.md` (D30, X1), `retrodoc-review-world-and-entities.md` (D10, section 5), `retrodoc-review-application-and-game-loop.md` (D7).

## 1. Défauts de code

### D1 — La copie d'un `SkinnedMeshComponent` perd `SkinnedMeshAssetId` : une entité dupliquée dans l'éditeur est sauvée sans son maillage
- Gravité : bloquant (perte de données à la sauvegarde ; résultat faux à l'instanciation)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:318-349`
- Symbole : `SkinnedMeshComponent(SkinnedMeshComponent other)`
- Preuve :
  - le constructeur de copie recopie `_rootMotionMode`, les matériaux, les teintes, les contraintes, puis `SkinnedMesh = other.SkinnedMesh;` (ligne 348), mais jamais `SkinnedMeshAssetId` (déclaré ligne 48) ;
  - `rg "SkinnedMeshAssetId"` hors des tests ne trouve que la déclaration (48), la lecture `InitializeWithWorld` (359-361), `Load` (489) et la sauvegarde `node.Add("skinned_mesh_id", component.SkinnedMeshAssetId);` (`EditorEntityJsonSerializer.cs:890`) ;
  - la copie d'une entité passe par `CloneWithName()` → `Clone()` (`Entity.cs:312, 319` ; `EntityComponent.cs:243-247`).
- Faits :
  - L'éditeur duplique une entité par `entity.Clone()` (`EntitiesPanel.cs:812`, et la commande distante `EditorRemoteEditCommands.cs:201`). Le double partage l'instance `SkinnedMesh` de l'original, sans prise comptée, et a un `SkinnedMeshAssetId` vide : il s'affiche, mais la sauvegarde écrit `skinned_mesh_id` à `Guid.Empty`. Après rechargement, le double n'a plus de maillage.
  - `World.SpawnEntity` et `EntityReference` instancient par `LoadCopy<Entity>(id).Clone()` (`World.cs:380, 387` ; `EntityReference.cs:58, 75`). La copie chargée n'est pas encore entrée dans un monde, son `SkinnedMesh` est null : le clone n'a ni maillage ni id et ne dessine rien.
  - Le seul test du constructeur de copie (`SkinnedMeshComponentPlaybackTests.cs:104-117`) vérifie la vitesse de lecture, pas l'id.
  - Aucune `.entity` des projets ne contient de `SkinnedMeshComponent` (`rg -l` sur `*.entity` : seuls `Projects/SkinnedAnimationSample/DemoWorld.world` et `DefaultWorld.world` le citent) : le second chemin n'est pas atteint par les données actuelles. Le premier l'est dès qu'un auteur duplique une entité skinnée.
  - `StaticModelComponent` recopie bien son id (`StaticModelComponent.cs:55`).
- Hypothèses : quand l'original est supprimé, sa prise est rendue (`Detach`, ligne 375) ; si c'était la dernière, le `SkinnedMesh` partagé par le double est libéré pendant que le double le dessine encore (contraire à ADR-0037). Le gestionnaire d'assets n'a pas été relu pour le confirmer.

### D2 — `SkinnedMesh.Initialize` réécrit les clips et le squelette du `RiggedModel` partagé
- Gravité : majeur (AGENTS.md §9.2, « propriété explicite des objets », et ADR-0037 : un asset partagé est modifié par l'un de ses détenteurs) ; résultat faux latent
- Fichier : `CasaEngine/Framework/Rendering/Models/SkinnedMesh.cs:33-37, 89-117` ; `RiggedModel.cs:813-855`
- Symbole : `SkinnedMesh.ApplySeparatedAnimationAssets`, `RiggedModel.OverrideRuntimeAnimationAssets`
- Preuve :
  - `_riggedModelHandle = assetContentManager.Acquire<RiggedModel>(RiggedModelAssetId);` (35) : le modèle est l'instance partagée du gestionnaire ;
  - puis `RiggedModel.OverrideRuntimeAnimationAssets(skeletonDefinition, animationClips);` (115), qui fait `SkeletonDefinition = skeletonDefinition;` et `_animationClips.Clear(); … _animationClips.Add(...)` (`RiggedModel.cs:839-848`).
- Faits :
  - Deux assets `.model` qui nomment la même géométrie et des clips différents écrivent tour à tour dans le même `RiggedModel`. Le dernier initialisé gagne.
  - `SkinnedMeshComponent.EnsureAnimationRuntime` recrée son runtime quand le nombre de clips du modèle change (`SkinnedMeshComponent.cs:882-893`) : un composant du premier asset joue alors les clips du second. À nombre égal, il garde les siens.
  - Les quatre `.model` du dépôt (`CasaEngine.Demos/Content/SkinnedMesh/*.model`, `Projects/SkinnedAnimationSample/Models/Soldier.model`) ont des géométries différentes (`jq`) : les données actuelles ne le déclenchent pas.
- Hypothèses : aucune.

### D3 — Aucun contrôle du nombre d'os : au-delà de 127 articulations, le modèle refuse de charger par une `IndexOutOfRangeException` sans contexte
- Gravité : majeur (AGENTS.md §9.10, « valider avant d'exécuter », « signaler les erreurs d'assets avec du contexte »)
- Fichier : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:147-148, 358-367` ; `RiggedModel.cs:55, 146, 1075-1091` ; `ModelLoader.cs:18-29`
- Symbole : `GltfRiggedModelReader.BuildNodeRecursive`, `RiggedModel.ApplyModernPoseToNodes`
- Preuve :
  - `public readonly int MaxGlobalBones = 128;` et `GlobalShaderMatrixs = new Matrix[MaxGlobalBones];` (55, 146) ; le shader déclare `float4x4 Bones[128];` (`skinEffect.fx:190`) ;
  - le lecteur donne à chaque os `BoneShaderFinalTransformIndex = model.FlatListToBoneNodes.Count;` (364), l'index 0 étant l'os factice (148), sans borne : `rg "MaxGlobalBones"` ne trouve que `RiggedModel.cs` ;
  - au chargement, `InitializeRuntimeAnimation` → `OverrideRuntimeAnimationAssets` → `ResetModernPoseToBindPose` → `ApplyModernPoseToNodes` écrit `GlobalShaderMatrixs[node.BoneShaderFinalTransformIndex]` (1090) ;
  - `ModelLoader.LoadAsset` attrape toute exception, la journalise et rend `null` (24-29).
- Faits :
  - Un glTF dont les peaux ont 128 articulations ou plus lève une `IndexOutOfRangeException` dans le lecteur. Le journal ne nomme ni le fichier ni la limite.
  - Le runtime d'animation a, lui, un message clair (`SkinnedMeshAnimationRuntime.cs:620-623`), mais il n'est jamais atteint.
- Hypothèses : aucune.

### D4 — Allocations à chaque frame dans les renderers de maillages et dans les bornes d'un sous-maillage
- Gravité : majeur (AGENTS.md §9.3, chemins chauds)
- Fichier : `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:111, 308` ; `SkinnedMeshRendererComponent.cs:152, 292, 441` ; `CasaEngine/Framework/Scene/Entities/Components/StaticModelSubMeshComponent.cs:108-119`
- Symbole : `StaticMeshRendererComponent.AddMesh`, `SkinnedMeshRendererComponent.AddMesh`, `Flush`, `DrawShadowCasters`, `StaticModelSubMeshComponent.GetBoundingBox`
- Preuve :
  - `_meshInfos.Add(new MeshInfo { … })` (statique, 111), où `MeshInfo` est une classe (598) ; `_meshInfos.Add(new SkinnedMeshInfo { … })` (skinné, 152), classe (1068) ;
  - `stats ??= new RenderStats();` (308 et 292) ;
  - `using var guard = new GraphicsStateGuard(context.Device);` (441) ;
  - `foreach (var v in ModelMesh.GetVertices())` (`StaticModelSubMeshComponent.cs:112`), où `GetVertices()` rend un `IReadOnlyList<VertexPositionNormalTexture>` (`StaticModelMesh.cs:75`).
- Faits :
  - Chaque `Draw` d'un sous-maillage ou d'un composant skinné alloue un objet par frame.
  - Le `foreach` sur l'interface alloue un énumérateur. `GetBoundingBox` transforme chaque sommet ; le monde l'appelle pour une entité dynamique dont la boîte est marquée (`World.cs:925-928`).
  - L'allocation de `GraphicsStateGuard` est déjà décrite par `retrodoc-review-render-pipeline.md` X1 (« GraphicsStateGuard allocates one array per capture ») ; elle n'est citée ici que pour son occurrence dans S13.
- Hypothèses : `RenderStats` n'est null que quand l'appelant n'en donne pas ; les appelants de `Flush` n'ont pas été relus.

### D5 — Les tampons GPU d'un `StaticModel` ne sont libérés par personne au runtime
- Gravité : mineur (même classement que `retrodoc-review-render-pipeline.md` D10)
- Fichier : `CasaEngine/Framework/Rendering/Models/StaticModel.cs:96-102` ; `StaticModelMesh.cs:136-168` ; `CasaEngine/Framework/Scene/Entities/Components/ArrowComponent.cs:19-71`
- Symbole : `StaticModel.Dispose`, `StaticModelMesh.Initialize`, `ArrowComponent.InitializePrivate`
- Preuve :
  - `StaticModel.Dispose` n'appelle que `mesh.ReleaseTextureHandle();` (100) ; son commentaire dit « Gives back the texture handles » ;
  - `StaticModelMesh.Initialize` crée `VertexBuffer` et `IndexBuffer` sans libérer les précédents (152, 162, 166) ;
  - `rg "VertexBuffer\??\.Dispose"` ne trouve pour les maillages statiques que deux classes de l'éditeur : `StaticModelAssetDocumentPanel.ReleaseModel` (566-567) et `MaterialPreviewViewport.Dispose` (95-96).
- Faits :
  - Un `StaticModel` libéré par le gestionnaire d'assets garde ses tampons.
  - `ArrowComponent` construit un `StaticModel` neuf par instance (66-70), sans id ni prise ; ni `Detach` ni rien d'autre ne libère ses tampons.
  - Un second appel de `StaticModelMesh.Initialize` (hors de la garde `_isInitialized` de `StaticModel`) perdrait les tampons précédents.
- Hypothèses : les tampons restent jusqu'au finaliseur de MonoGame, s'il y en a un (non vérifié).

### D6 — `StaticMeshRendererComponent.TryReloadBuiltInShader` dispose l'effet du ciel chargé par `Game.Content`
- Gravité : majeur (AGENTS.md §9.2, « propriété explicite des objets ») ; même défaut que `retrodoc-review-sprites.md` D30, dans un autre fichier
- Fichier : `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs:132, 226-233`
- Symbole : `StaticMeshRendererComponent.LoadContent`, `TryReloadBuiltInShader`
- Preuve : `_skyEffect = Game.Content.Load<Effect>(BuiltInShaderCatalog.SkyCubemapContentName);` (132), puis au rechargement `Effect previousSkyEffect = _skyEffect; … previousSkyEffect.Dispose();` (228-232).
- Faits : au premier rechargement du ciel, l'effet disposé est celui que le `ContentManager` a rendu. Les autres effets du même renderer ne sont pas disposés (`ReplaceEffect`, 196-222). L'ancien `SkyCubemapRenderer` n'est pas libéré non plus (230).
- Hypothèses : celles de D30 (cache du `ContentManager` non vérifié dans les sources de MonoGame).

### D7 — Les plages d'indices d'un `.staticModel` ne sont pas validées au chargement : l'erreur sort dans le dessin, à chaque frame, et la file du renderer grossit
- Gravité : majeur (AGENTS.md §9.7, « valider les données au chargement », et §9.10, « ne pas lever d'exception … à chaque frame »)
- Fichier : `CasaEngine/Framework/Rendering/Models/StaticModelMesh.cs:229-258, 260-311` ; `SubMesh.cs:32-44` ; `StaticMeshRendererComponent.cs:503-521`
- Symbole : `StaticModelMesh.Load`, `StaticModelMesh.GetDrawCenter`, `StaticMeshRendererComponent.Flush`
- Preuve :
  - `Load` lit `vertices`, `indices` et les `sub_meshes` sans contrôler que les indices et les plages tiennent dans les tableaux (229-258) ;
  - `GetDrawCenter` lève `InvalidOperationException` « has an invalid sub-mesh index range » ou « a sub-mesh index outside its vertex buffer » (286-299) ;
  - il est appelé dans `Flush` pour chaque élément transparent (514), avant `_meshInfos.Clear();` (521), sans `try`/`finally`.
- Faits :
  - Un sous-maillage transparent mal formé fait lever `Flush` à chaque frame. Comme `_meshInfos.Clear()` n'est pas atteint, les `MeshInfo` ajoutés par `AddMesh` à chaque frame s'accumulent.
  - Le centre n'étant pas mis en cache en cas d'erreur, le calcul est refait à chaque frame.
  - `Guid.Parse(matToken.Value<string>()!)` (`StaticModelMesh.cs:239`, `SubMesh.cs:42`) lève une `FormatException` qui ne nomme ni le maillage ni la clé. Les clés absentes (`name`, `primitive_type`, `material_index`) relèvent de `retrodoc-review-assets.md` D1 et ne sont pas réécrites.
- Hypothèses : l'exception est avalée et journalisée par la boucle de jeu (`retrodoc-review-application-and-game-loop.md` D5), ce qui n'a pas été relu ici.

### D8 — Les bornes d'un maillage glTF incluent toujours l'origine
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:658-678`
- Symbole : `GltfRiggedModelReader.BuildBounds`
- Preuve : `var min = Vector3.Zero; var max = Vector3.Zero;` (660-661), puis seulement des comparaisons `<` et `>`.
- Faits : un maillage tout entier du côté positif d'un axe a un `Min` à 0 sur cet axe. `Centroid` est juste. `SkinnedMeshComponent.GetBoundingBox` n'utilise `Min`/`Max` que pour un maillage sans boîtes de skinning (461).
- Hypothèses : les autres lecteurs de `RiggedModelMesh.Min`/`Max` (convertisseur vers modèle statique, éditeur) n'ont pas été recherchés.

### D9 — Un nœud animé écrit en matrice non décomposable fait échouer tout le chargement
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:318-334, 746-747`
- Symbole : `GltfRiggedModelReader.TryReadSourceTransform`, `BuildAnimatedNode`
- Preuve : `TryReadSourceTransform` attrape `InvalidOperationException` de `gltfNode.LocalTransform.GetDecomposed()` (321-328) ; `BuildAnimatedNode` appelle `var bindTransform = gltfNode.LocalTransform.GetDecomposed();` (747) sans garde.
- Faits : le commentaire des lignes 348-350 dit qu'une matrice sans forme TRS « still loads ». C'est vrai pour le nœud, faux dès qu'une animation le vise : l'exception remonte et `ModelLoader` rend `null`.
- Hypothèses : aucune.

### D10 — Le rendu skinné n'utilise du matériau glTF que l'alpha, les deux faces, la coupure et le filtre
- Gravité : question
- Fichier : `CasaEngine/Framework/Rendering/Models/RiggedModelMaterial.cs:232-265` ; `SkinnedMaterialCoverage.cs:144-197` ; `SkinnedMeshRendererComponent.cs:786-808`
- Symbole : `RiggedModelMaterial`, `SkinnedMeshRendererComponent.DrawRiggedMesh`
- Preuve :
  - le lecteur remplit `BaseColorFactor`, `MetallicFactor`, `RoughnessFactor`, `EmissiveFactor`, les textures normale, occlusion, émissive, spéculaire, et `AddressU`/`AddressV`/`MinFilter`/`MagFilter` (`GltfRiggedMaterialReader.cs:101-197, 341-389`) ;
  - `rg` hors des deux fichiers du matériau : `BaseColorFactor` n'est lu que par `SkinnedMaterialCoverage.cs:171` (sa composante `W`) et `RiggedModelToStaticModelConverter.cs:139-142` ; `EmissiveFactor` seulement par ce convertisseur ; `AddressU` et `MinFilter` de `RiggedMaterialTexture` par personne ;
  - sans matériau de composant, le renderer dessine avec `_defaultMaterial` (blanc, `AnisotropicClamp`, 26-40) et la texture de couleur.
- Faits : un glTF à couleur de base rouge sans texture est dessiné blanc ; un échantillonneur `CLAMP_TO_EDGE` ou `MIRRORED_REPEAT` est dessiné en `Clamp` ; les cartes normale et PBR ne sont pas dessinées. ADR-0290 dit que l'aperçu « draws the model the runtime loads » : il hérite de ces limites.
- Hypothèses : c'est peut-être voulu (« default rendering of the runtime », `GltfModelPreview.cs:12`). À trancher par l'auteur : limite à documenter ou défaut.

### D11 — Code mort et état global dans `RiggedModel` et autour
- Gravité : mineur (AGENTS.md §9.2, pas d'état global mutable ; §9.11)
- Fichier : `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:11-37, 52, 81, 104, 136-139, 246-267, 318-457, 463-626, 660-669, 1102-1109, 1154-1156, 1240-1248, 1291, 1310-1562` ; `GltfRiggedModelReader.cs:25-29` ; `ModelLoader.cs:20` ; `AssimpToGltfConverter.cs:361-374` ; `StaticModelSubMeshComponent.cs:127-130`
- Symbole : `RiggedModel.Draw`, `RiggedModel.Update` (chemin hérité), `UpdateModelAnimations`, `IterateUpdate`, `UpdateMeshTransforms`, `CreateStaticAnimationLookUpFrames`, `RiggedAnimation.SetAnimationFpsCreateFrames`, `Interpolate`, `GetInterpolationTimeRatio`, `AssimpToGltfConverter.EnsureGltf`
- Preuve :
  - `rg` sur `model.Draw(`, `riggedModel.Update`, `BeginAnimation(` : seuls des tests appellent `RiggedModel.Draw` (`SceneDepthPrepassGpuTests.cs:1064, 1376, 1418`, `SkinnedMeshBlendModeGpuTests.cs:122`, `SkinnedMeshTintGpuTests.cs:208`, `SkinnedMeshBaseTintGpuTests.cs:290`) et `RiggedModel.Update`/`BeginAnimation` (`SkinnedMeshAnimationRuntimeTests.cs:96-97`) ;
  - `Effect` n'est jamais assigné hors des tests : `ModelLoader` passe `Effect defaultEffect = null; //assetContentManager.LoadDirectly<Effect>(…)` (20), et `Draw` déréférence `Effect.Parameters` sans test (474-490) ;
  - le chemin hérité ne tourne que si `AnimationController` est null et `AnimationRunning` vrai (318-321), or `BeginAnimation` exige un squelette (671-676, 901-911) ; `UseStaticGeneratedFrames` est `readonly … = false` (136) ;
  - `GetInterpolationTimeRatio` lève une `Exception` nue (1556-1559) ; `Interpolate` lit `Rotation[0]`, `Position[0]`, `Scale[0]` sans test de liste vide (1361-1366) ;
  - `CreateStaticAnimationLookUpFrames` et `EnsureGltf` : aucun appelant (`rg`) ;
  - champs sans lecteur (`rg`) : `FirstRealBoneInTree` (« unused as of yet », 104), `IsTheFirstBone`, `IsThisTheFirstMeshNode` (`readonly … = false`), `TextureNormalMapName`, `TextureHeightMapName`, `LinkedNodesOffsetMg`, `TargetNodeConsoleName` ;
  - blocs commentés : `SetEffect` (246-267), traces (1536-1544) ; le bloc `TODO` (11-37) parle d'Assimp, que le runtime n'utilise plus (`GltfRiggedModelReader.cs:35`) ;
  - la doc du lecteur cite `<see cref="RiggedModelLoader"/>` (25-26), classe absente (`rg "class RiggedModelLoader"` vide) ;
  - `public static Texture2D DefaultTexture { get; set; }` (81), posé par `SkinnedMeshRendererComponent.LoadContent` (196-199) « for the direct draw of RiggedModel » : état global mutable pour un chemin de tests ;
  - `StaticModelSubMeshComponent.Load` ne fait qu'appeler `base.Load` (127-130).
- Faits : environ 400 lignes de `RiggedModel` ne servent qu'aux tests ou à rien. Le dessin immédiat planterait (`NullReferenceException`) sur un modèle chargé par le runtime.
- Hypothèses : aucune.

### D12 — `StaticModel.RefreshResolvedMaterials` marque le modèle initialisé sans créer ses tampons
- Gravité : mineur (latent)
- Fichier : `CasaEngine/Framework/Rendering/Models/StaticModel.cs:66-89, 175-178`
- Symbole : `StaticModel.RefreshResolvedMaterials`, `StaticModel.Initialize`
- Preuve : `if (refreshedAnyMaterial) { _isInitialized = true; }` (175-178), alors que seul `Initialize` appelle `mesh.Initialize(assetContentManager.GraphicsDevice)` (77), et le saute quand `_isInitialized` est vrai (68-71).
- Faits : un modèle rafraîchi avant son premier `Initialize` n'aura jamais de tampons, donc ne sera jamais dessiné (`StaticModelSubMeshComponent.Draw`, ligne 82). Les deux appelants actuels (`StaticModelAssetDocumentPanel.cs:532-534`, après `ShowModel` ; `StaticModelComponent.cs:153`, sur un modèle entré dans un monde) initialisent d'abord.
- Hypothèses : aucune.

### D13 — Les ombres des maillages skinnés sont peut-être dessinées deux fois par frame
- Gravité : question
- Fichier : `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:188, 309, 426-483`
- Symbole : `SkinnedMeshRendererComponent.LoadContent`, `Flush`, `DrawShadowCasters`
- Preuve : `_staticMeshRendererComponent.RegisterPostShadowCallback(context => DrawShadowCasters(in context));` (188), et `Flush` appelle aussi `DrawShadowCasters(in context);` (309) sur les mêmes `_meshInfos`.
- Faits : si le renderer statique est vidé avant le skinné dans la même vue, les casters skinnés sont écrits dans l'atlas par le rappel, puis une seconde fois par `Flush`, après que le sol l'a lu.
- Hypothèses : l'ordre des `Flush` est fixé par le pipeline de vue (S10), non relu ici. À trancher : double coût, ou cas nécessaire quand le renderer statique ne tourne pas.

### D14 — Déclaration de sommet bâtie par un compteur statique mutable, et tangentes déclarées comme normales
- Gravité : mineur (AGENTS.md §9.2, état global mutable)
- Fichier : `CasaEngine/Framework/Rendering/Models/VertexElementByteOffset.cs:6-16` ; `VertexPositionTextureNormalTangentWeights.cs:20-29`
- Symbole : `VertexElementByteOffset.CurrentByteSize`, `VertexPositionTextureNormalTangentWeights.VertexDeclaration`
- Preuve : `public static int CurrentByteSize = 0;` modifié par chaque méthode ; `Tangent` et `BiTangent` déclarés `VertexElementUsage.Normal, 1` et `Normal, 2` (25-26).
- Faits : l'exactitude des décalages repose sur l'ordre d'évaluation de l'initialiseur statique et sur l'absence de tout autre appelant concurrent. Les usages `Normal 1/2` doivent correspondre aux sémantiques du shader (non vérifiées dans `skinEffect.fx`).
- Hypothèses : aucune.

### D15 — Plusieurs peaux : la première matrice inverse de liaison d'une articulation gagne pour toutes
- Gravité : question
- Fichier : `CasaEngine/Framework/Assets/Animations/GltfRiggedModelReader.cs:133-145`
- Symbole : `GltfRiggedModelReader.PopulateModel`
- Preuve : « Collect every skin joint and its inverse-bind matrix (first occurrence wins). », `if (joint != null && !inverseBindByJoint.ContainsKey(joint))`.
- Faits : glTF permet à deux peaux de partager une articulation avec deux matrices inverses différentes. La palette n'a qu'un emplacement par nœud (`BoneShaderFinalTransformIndex`), donc le second maillage est skinné avec la matrice de la première peau.
- Hypothèses : je ne sais pas si les fichiers visés ont plusieurs peaux.

Défauts déjà consignés ailleurs, cités sans être réécrits :
- `SkinnedMeshComponent.Draw` (404-433) n'appelle pas `base.Draw` : ses composants enfants ne sont pas dessinés. C'est un cas de `retrodoc-review-world-and-entities.md` D10.
- `SkinnedMeshComponent.Load` (497-508) : `Enum.TryParse` sur la chaîne accepte un nombre écrit en chaîne, cas de `retrodoc-review-assets.md` D15.
- `StaticModelMesh.Load` et `StaticModelNode.Load` (`element["name"].GetString()`, `element["children"]`) échouent sans nommer la clé absente : `retrodoc-review-assets.md` D1.
- `StaticModelSubMeshComponent` : `cast_shadows`/`receive_shadows` propres jamais écrits, `retrodoc-review-assets.md` D6.
- Compte de primitives `IndexCount / 3` dans les passes : `retrodoc-review-render-pipeline.md` D14 (voir aussi la section 4, point 15). Le renderer skinné fait de même en dur (`PrimitiveType.TriangleList`, `NumberOfIndices / 3`, 634-640, 944-950, 1039-1045), ce qui est juste puisque le lecteur ne produit que des listes de triangles (`GltfRiggedModelReader.cs:538-545`).
- Chemin d'instanciation mort de `StaticMeshRendererComponent.Flush` : `retrodoc-review-render-pipeline.md` D8 ; clé de tri des transparents : D12.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Filtrage au plus proche demandé par l'échantillonneur glTF
- Fichiers : `RiggedModel.cs:1130-1134`, `GltfRiggedModelReader.cs:606-623`, `SkinnedMeshRendererComponent.cs:547, 802, 1012`, `RiggedModel.cs:555, 565`
- Symboles : `RiggedModelMesh.UseNearestFiltering`, `GltfRiggedModelReader.IsNearestFilter`
- Preuve : `RiggedModel.cs:1131` : « True when the glTF base-color sampler requests NEAREST filtering (pixel-art / PSX textures) ».
- Ce que la feature reproduit : l'absence de filtrage bilinéaire des textures de la PS1, par `SamplerState.PointClamp` au lieu de l'anisotrope.
- Faits : la règle est `magNearest || minNearest` (622), donc un `MIN` seul au plus proche suffit ; le mode d'adressage du fichier est ignoré (toujours `Clamp`, voir D10).
- Systèmes qui en dépendent : S13 (rendu couleur, profondeur et ombres skinnés) ; le dessin immédiat (tests).
- Piste : c'est aussi une feature glTF générique ; seul le commentaire la rattache à la PSX.

### P2 — « Drapeaux de matériau PSX » : deux faces, coupure alpha et filtre
- Fichiers : `GltfRiggedModelReader.cs:590-608`, `SkinnedMeshRendererComponent.cs:801-802, 896-899, 1011`
- Symboles : `GltfRiggedModelReader.ApplyMaterialFlags`, `RiggedModelMesh.IsDoubleSided`, `RiggedModelMesh.AlphaCutoff`
- Preuve : `GltfRiggedModelReader.cs:591` : « Fills the PSX-style material flags used by the renderer to disable back-face culling, alpha-test cutout meshes, and pick a point-sampled texture filter. »
- Ce que la feature reproduit : des polygones dessinés sans élimination de faces arrière (`RasterizerState.CullNone`) et des découpes par seuil d'alpha, comme les exports de jeux PS1.
- Faits : les trois valeurs sont recopiées de `ImportedMaterial` (601-604), qui les porte déjà (X2).
- Systèmes qui en dépendent : S13.
- Piste : comme P1, ce sont les champs standard `doubleSided` et `alphaMode = MASK` de glTF.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Recherche `rg -i "\bpsx\b|playstation|\bps1\b|decompil|alundra|aya-section"` sur tout le périmètre lu : trois occurrences, toutes en P1, P2 ou en section 4 (point 4).

Aucune feature du périmètre n'avance par frame : `RiggedModel.Update` et le runtime avancent avec le temps reçu (`RiggedModel.cs:284-335`), `CurrentFrame` est déduit du temps (`RiggedModel.cs:309-312, 357`), ce qui respecte la règle « tout avance avec le temps écoulé ».

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Le test « est-ce un glTF » écrit quatre fois
- Fichiers et symboles : A = `ModelLoader.IsFileSupported` (`ModelLoader.cs:9-14`) ; B = `GltfRiggedModelReader.IsFileSupported` (`GltfRiggedModelReader.cs:64-69`) ; C = `AssimpToGltfConverter.RequiresConversion` (`AssimpToGltfConverter.cs:42-47`) ; D = `AssimpToGltfConverter.EnsureGltf` (365-370).
- Preuve : les quatre comparent `Path.GetExtension` à `.gltf` et `.glb` avec `OrdinalIgnoreCase`.
- Ce qu'ils font en commun : reconnaître un fichier que le lecteur SharpGLTF lit directement.
- Qui appelle : A, le gestionnaire d'assets (`AssetContentManager.cs:52`) ; B, `EditorAssetImportService.cs:404, 429` ; C, `EditorAssetImportService.cs:404` ; D, aucun appelant (D11).
- Systèmes qui en dépendent : S13, S09 (import).
- Piste : une seule fonction statique, à côté du lecteur.

### X2 — Les drapeaux d'un sous-maillage glTF stockés deux fois
- Fichiers et symboles : A = `RiggedModelMesh.IsDoubleSided`, `AlphaCutoff`, `UseNearestFiltering` (`RiggedModel.cs:1119-1134`) ; B = `RiggedModelMaterial.DoubleSided`, `AlphaMode`/`AlphaCutoff`, `BaseColorTexture.MinFilter`/`MagFilter` (`RiggedModelMaterial.cs:252-264`, 61-62).
- Preuve : `mesh.IsDoubleSided = mesh.ImportedMaterial.DoubleSided;` et `mesh.AlphaCutoff = … mesh.ImportedMaterial.AlphaCutoff` (`GltfRiggedModelReader.cs:601-604`) ; `IsNearestFilter` relit l'échantillonneur SharpGLTF (606-623) alors que `GltfRiggedMaterialReader` a déjà lu `MinFilter` et `MagFilter` (343-344).
- Ce qu'ils font en commun : la même information du matériau source.
- Qui lit A : `SkinnedMeshRendererComponent` (534, 546-547, 801-802, 896, 1011-1012), `RiggedModel.Draw`, `SkinnedMaterialCoverage.Resolve` (145, 151). Qui lit B : `SkinnedMaterialCoverage.Resolve` (152-157, 171, 191), `RiggedModelToStaticModelConverter`.
- Systèmes qui en dépendent : S13.
- Piste : `SkinnedMaterialCoverage.Resolve` lit déjà les deux (`imported?.AlphaCutoff ?? mesh.AlphaCutoff`, 191) ; une source suffirait.

### X3 — Le dessin d'un modèle skinné écrit deux fois, avec deux tris des transparents
- Fichiers et symboles : A = `RiggedModel.Draw` et `DrawImmediateMesh` (`RiggedModel.cs:463-626`) ; B = `SkinnedMeshRendererComponent.Flush`, `DrawRiggedModel`, `DrawRiggedMesh` (277-379, 685-957).
- Preuve : les deux sauvent `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` et `[1]` (A 513-517, B 312-316), résolvent `SkinnedMaterialCoverage.Resolve`, mettent de côté les maillages `IsBlend` avec leur profondeur, trient, puis choisissent `CullNone` / `PointClamp` par maillage.
- Divergence : A trie par `clip.Z / clip.W` décroissant (`CompareImmediateTransparentMeshes`, 620-624) ; B trie par profondeur de vue croissante (`CompareTransparentMeshes`, 1054-1058, et `ViewTransparentQueue.GetViewDepth`, 701).
- Qui appelle A : seulement des tests (D11). Qui appelle B : `SkinnedMeshComponent.Draw` par `AddMesh`, puis le pipeline de vue.
- Systèmes qui en dépendent : S13, S10.
- Piste : A sert de référence de test ; sa suppression ou son alignement est à trancher par l'auteur.

### X4 — La règle « même emplacement de matériau » écrite trois fois, avec une divergence
- Fichiers et symboles : A = `StaticModelMaterialSlots.FindMatchingOverride` (`StaticModelMaterialSlot.cs:108-137`) ; B = `StaticModelMaterialSlots.FindOrphanOverrides` (155-157) ; C = `StaticModelComponent.IsMatchingSlot` (`StaticModelComponent.cs:592-601`).
- Preuve : les trois comparent `SlotName` sans casse, puis `SlotIndex`.
- Divergence : A cherche d'abord un nom sur toute la liste, puis un index ; C accepte le premier qui correspond par l'un ou l'autre. `SetMaterialOverride` (C, 173-180) peut donc modifier une entrée trouvée par index alors que le rendu (A, via `StaticModelMaterialOverrideResolver.cs:121`) en lit une autre trouvée par nom. `RemoveDuplicateOverrides` (575-590) retire ensuite les autres entrées qui correspondent par C, ce qui limite le cas.
- Qui appelle A : `StaticModelMaterialOverrideResolver.ResolveSlot`, `StaticModelComponent` (100, 523, 564). B : `StaticModelComponent.GetOrphanMaterialOverrides`. C : `SetMaterialOverride`, `ClearMaterialOverride`, `RemoveDuplicateOverrides`.
- Systèmes qui en dépendent : S13, S12 (matériaux par emplacement), l'éditeur.
- Piste : C pourrait appeler A.

### X5 — La libération des tampons d'un modèle statique écrite dans deux classes de l'éditeur
- Fichiers et symboles : A = `StaticModelAssetDocumentPanel.ReleaseModel` (`StaticModelAssetDocumentPanel.cs:562-571`) ; B = `MaterialPreviewViewport.Dispose` (`MaterialPreviewViewport.cs:93-97`).
- Preuve : les deux font `mesh.VertexBuffer?.Dispose(); mesh.IndexBuffer?.Dispose();` sur chaque maillage.
- Ce qu'ils font en commun : ce que `StaticModel.Dispose` ne fait pas (D5).
- Qui appelle A : `LoadAsset`, `Dispose` du panneau. B : la fermeture de l'aperçu de matériau.
- Systèmes qui en dépendent : l'éditeur (documents de modèle et de matériau).
- Piste : se réglerait avec D5.

### X6 — Le dessin d'un sous-maillage skinné écrit trois fois dans `SkinnedMeshRendererComponent`
- Fichiers et symboles : A = `DrawSceneDepthMesh` (579-648) ; B = `DrawRiggedMesh` (754-957) ; C = `DrawRiggedMeshShadowCaster` (984-1052).
- Preuve : les trois font `mesh.Initialize(context.Device, vertexDeclaration)`, `poseProvider.GetVertexBufferOverride(...) ?? mesh.VertexBuffer`, `world * poseProvider.GetMeshNodeTransform(mesh)`, le choix `BonesDualQuaternion` / `Bones`, puis la boucle des passes avec `DrawIndexedPrimitives(TriangleList, 0, 0, NumberOfVertices, 0, NumberOfIndices / 3)`.
- Ce qu'ils font en commun : la soumission d'un sous-maillage skinné avec sa palette.
- Qui appelle : A, `DrawSceneDepth` ; B, `DrawRiggedModel`, `DrawNearestLayerDepth`, `DrawTransparent` ; C, `DrawRiggedModelShadowCasters`.
- Systèmes qui en dépendent : S13, S10.
- Piste : même constat que `retrodoc-review-render-pipeline.md` X2 pour les passes statiques.

Doublon déjà consigné : les états de fusion additif et soustractif de `SkinnedMaterialCoverage` (18-39) et de `SpriteRendererComponent`, `retrodoc-review-sprites.md` X1.

### 3.2 Candidats

### C1 — Deux cycles de vie de texture : `RiggedMaterialImage` et les textures d'asset
- Fichiers et symboles : A = `RiggedMaterialImage` et `TrackedTexture` (`RiggedModelMaterial.cs:65-226`), qui décodent l'image (StbImageSharp), suivent la perte du device et rebranchent les emplacements de texture ; B = `Assets.Textures.Texture`, prise par handle dans `StaticModelMesh.LoadTexture` (`StaticModelMesh.cs:209-219`), et `Materials/Runtime/*` (S12).
- Preuve : `TrackedTexture.Restore` réaffecte `GraphicsDevice.Textures[slot]` « MonoGame caches texture references even when their native handles have changed » (204-218) ; `RiggedModel.OnDeviceReset` remappe les textures des maillages (176-222).
- Ce qu'ils font en commun : charger une image en `Texture2D` et la garder valide.
- Qui appelle A : `GltfRiggedMaterialReader.TryReadTexture` (351-372), `RiggedModel.OnDeviceReset`. Qui appelle B : les modèles statiques et les matériaux.
- Systèmes qui en dépendent : S13, S12, S09.
- Piste : je n'ai pas lu `Assets.Textures.Texture` ni `Materials/Runtime/` : à comparer pendant la revue S12.

### C2 — Échantillonnage d'animation hérité dans `RiggedModel.RiggedAnimation`
- Fichiers et symboles : A = `RiggedAnimation.Interpolate` et `SetAnimationFpsCreateFrames` (`RiggedModel.cs:1310-1562`) ; B = les pistes `Vector3AnimationTrack` / `QuaternionAnimationTrack` de `AnimationClip` (S14), construites depuis les mêmes clés par `BuildAnimationClip` (967-1036).
- Preuve : A interpole position, rotation et échelle à un temps donné (1348-1552) ; `BuildAnimationClip` recopie les mêmes listes `PositionTime`, `Position`, etc. dans des pistes du système moderne.
- Ce qu'ils font en commun : la pose locale d'un nœud à un instant.
- Qui appelle A : le chemin hérité, joint seulement par les tests (D11). Qui appelle B : `AnimationController` (S14).
- Systèmes qui en dépendent : S13, S14.
- Piste : à confirmer par la revue S14.

## 4. Réponses aux points de la fiche S13

1. Marqueur `RiggedModel.cs:11-17` (bloc `/* TODO`) : confirmé, il va jusqu'à la ligne 37. Il est obsolète : il parle d'Assimp et de « the effect file », alors que le runtime ne lit plus que du glTF par SharpGLTF (`GltfRiggedModelReader.cs:35`). Le point « b) add in the normal mapping to the shader » reste vrai pour le chemin skinné sans matériau (D10). Voir D11.
2. `AssimpToGltfConverter.cs:84`, `NotSupportedException` : confirmé, délibéré (le format d'export `glb2` absent d'AssimpNetter). Pas de défaut.
3. Mention `RiggedModel.cs:1131` (NEAREST, « pixel-art / PSX textures ») : confirmée, P1.
4. Mention `GltfRiggedModelReader.cs:556` (NORMAL absent, « common in PSX-style glTF exports ») : la mention de la PSX est établie, mais ce n'est pas une imitation du matériel. La feature tolère des exports sans normales en générant des normales lisses pondérées par l'aire (560-588) ; elle ne reproduit aucun comportement de la PS1. Elle est consignée ici, pas en partie 2.
5. Mention `GltfRiggedModelReader.cs:591` (« PSX-style material flags ») : confirmée, P2.
6. Mention `GltfRiggedModelReaderTests.cs:86` (« matches the Aya-section18.glb case ») : preuve d'usage de la réponse 4, non auditée. Le fichier `Aya-section18.glb` n'a pas été cherché.
7. Mention `StaticModelImportReadTests.cs:65` : même formulation, même réponse (4).
8. Soupçon `GltfRiggedModelReader.cs:701` (`TotalFrames = (int)(animation.Duration * DefaultAnimatedFramesPerSecondLod)`) : écarté. C'est la table de frames précalculées du code d'origine (`https://github.com/willmotil/MonoGameUtilityClasses`, `RiggedModel.cs:39`), à 24 images par seconde (ligne 41), sans lien avec la PSX. La lecture n'avance pas par frame : `CurrentFrame` est déduit du temps (`RiggedModel.cs:309-312, 357`), et `TotalFrames` ne sert qu'au chemin `UseStaticGeneratedFrames`, toujours faux (D11). `SkinnedMeshAnimationRuntime.cs:655` ne lit que `SecondsPerFrame`.
9. Doublon candidat `StaticModelMaterialResolver` / `StaticModelMaterialOverrideResolver` : écarté. Le premier résout le matériau propre de l'asset (`material_asset_id`, puis la texture de repli, puis le magenta « Missing », `StaticModelMaterialResolver.cs:11-57`) ; le second résout les surcharges par emplacement d'un composant et leurs blocs de propriétés (`StaticModelMaterialOverrideResolver.cs:31-192`). Ils ne partagent que l'appel à `MaterialRuntimeResolver.TryLoadRuntimeMaterial`. Le vrai doublon de cette zone est la règle d'emplacement, X4.
10. Doublon candidat `RiggedModelMaterial` / `Materials/Runtime/*` (textures) : laissé ouvert, C1. `Materials/Runtime/` n'a pas été lu (S12).
11. Doublon candidat `GltfModelPreview` / `ModelPreviewViewport` : écarté. `GltfModelPreview` (43 lignes) lit un glTF par `ModelLoader` et fabrique un `SkinnedMeshComponent` ; `ModelPreviewViewport.ShowSkinnedModel` l'appelle (113) pour le placer dans son monde d'aperçu. C'est un assistant du second, pas une copie.
12. « `RiggedModel.cs` non lu au-delà des 12 premières lignes » : lu en entier (D1 à D3, D11, X3, C2).
13. « `GltfRiggedModelReader` et `GltfRiggedMaterialReader` : corps non lus » : lus en entier (D3, D8, D9, D15, P1, P2, X1, X2).
14. « Composants de dessin de `Application/Components/` (base non vérifiée) » : vérifié, `StaticMeshRendererComponent : DrawableGameComponent, IViewFlushableRenderer` (ligne 14) et `SkinnedMeshRendererComponent : DrawableGameComponent, IViewFlushableRenderer` (ligne 16).
15. Question laissée par `retrodoc-review-render-pipeline.md` D14 (« je ne sais pas si un `StaticModelMesh` peut avoir un autre type que `TriangleList` ») : oui. `PrimitiveType` est lu du fichier sans restriction (`StaticModelMesh.cs:234`), et `GetDrawCenter` traite `TriangleStrip`, `LineList` et `LineStrip` (277-284). Un `.staticModel` en `TriangleStrip` passerait donc par le compte faux `IndexCount / 3` de D14. Je n'ai pas cherché si l'import en produit.
16. « Undo/redo : oui », « Raccourcis : aucun vu », « Partiel : aucun vu » (outil « Static model ») : confirmés par la lecture du panneau. L'annulation passe par `DocumentInspectorHistory` (`StaticModelAssetDocumentPanel.cs:76, 382-386`). Les seules commandes sont Save et Reload (194-195). Un clic dans la vue sélectionne le modèle pour que F le recadre (129-134). Le panneau ne modifie que le matériau des maillages et sous-maillages : la géométrie est sauvée telle qu'elle a été lue (doc des lignes 34-35).
17. Démos et tests de la fiche : non audités, preuve d'usage seulement (consigne).

## 5. Rattachements (P21)

- `ArrowComponent` : rattachement à S13 confirmé (proposition de `retrodoc-review-world-and-entities.md`, section 5). Il dérive de `StaticModelComponent` (`ArrowComponent.cs:10`) et construit son propre `StaticModel` (54-70). Voir D5.
- `StaticMeshRendererComponent` : rattachement à S13 confirmé, avec la réserve de `retrodoc-review-render-pipeline.md` (section 5). Il reçoit les `StaticModelMesh` (`AddMesh`, 90-124) et construit les `RenderItem` par sous-maillage et emplacement de matériau (329-417) : c'est du S13. Mais il possède aussi le `ForwardRenderPipeline` (51), les ombres partagées avec le renderer skinné (`ShadowResources`, 60 ; `RegisterPostShadowCallback`, 67-68) et le ciel (132-138) : c'est un point central de S10, comme `SpriteRendererComponent` l'est pour S15.
- `SkinnedMeshRendererComponent` : S13 confirmé.
- `SkinnedMaterialCoverage`, `SkinnedBlendLayering`, `SkinnedMeshBounds` (`Rendering/Models/`) : S13 confirmé. Ce sont des états et des bornes du seul renderer skinné.
- `SkinningMode`, `SkinningModeSelection`, `SkinningModeSelectionResolver` (`Rendering/`) et `SkinningModeShaderResolver` (`Rendering/Shaders/`) : nommés par la fiche, ils ne servent qu'aux maillages skinnés (`RiggedModel.cs:127, 162`, `SkinnedMeshRendererComponent.cs:222-225, 326-329`). S13 se tient, bien qu'ils soient rangés dans les dossiers de S10 et S12.
- `GltfRiggedModelReader` et `GltfRiggedMaterialReader` : rangés dans `Assets/Animations/` (namespace `CasaEngine.Framework.Assets.Animations`), alors qu'ils lisent la géométrie, le squelette et les matériaux. Seule la conversion des canaux d'animation (`BuildOriginalAnimations`, 684-848) touche S14. Le dossier `Assets/Loaders/` ou `Rendering/Models/` leur irait mieux ; le système reste S13.
- `RiggedAnimation` et `RiggedAnimationNodes` (types imbriqués de `RiggedModel`) : données intermédiaires d'import vers les clips de S14 (`BuildAnimationClip`, 967-1000), plus le chemin hérité mort (D11). Rattachement à S13 confirmé, sous réserve de C2.
- `RiggedModelToStaticModelConverter`, `StaticModelImportResult`, `LegacyMaterialImportProfile`, `LegacyImportedMaterialPresentation` : `retrodoc-review-assets.md` (section 5) les propose en S13. Je ne les ai pas lus en entier. Le convertisseur lit `RiggedModelMaterial.BaseColorFactor` et `EmissiveFactor` (`RiggedModelToStaticModelConverter.cs:139-143`, vu par `rg`), ce qui va dans le sens de S13.

## 6. Limites de lecture

- Non lus : `RiggedModelToStaticModelConverter.cs` (seules les lignes trouvées par `rg`), `EditorAssetImportService.cs` (lignes 404-432 par `rg` seulement), `StaticModelAssetDocument.cs` au-delà de `TryLoad`, `SkinnedMeshAnimationRuntime.cs` hors des lignes citées (S14), `Materials/Runtime/*` et `ShaderWrapper` (S12), `ViewTransparentQueue`, `DefaultViewPipeline` et l'ordre des `Flush` (S10), `skinEffect.fx` hors des lignes 190-191.
- `DefaultColorProcessors.ZeroTransparentPixels` (`RiggedModelMaterial.cs:118`) n'est pas défini dans le dépôt (`rg` sur `*.cs`) : il vient d'une bibliothèque externe, non lue. Son effet sur la texture « legacy » n'est pas vérifié.
- La présence d'un finaliseur sur les ressources GPU de MonoGame (D5) et le cache des effets du `ContentManager` (D6) ne sont pas vérifiés dans les sources de MonoGame.
- Les appelants ont été cherchés par `rg` (sur `*.cs`, dans `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices` et `CasaEngine.Tests`). Je n'ai utilisé ni CodeGraph ni Serena. L'absence d'un appelant (D11 : `RiggedModel.Draw`, `EnsureGltf`, `CreateStaticAnimationLookUpFrames`) repose donc sur une recherche textuelle seulement. Un appel par réflexion ou par un nom construit échapperait à `rg`.
- Données : seules les `.model` (`jq`) et la présence de `SkinnedMeshComponent` dans les `.entity`/`.world` (`rg -l`) ont été vérifiées. Les `.staticModel` (D7, point 15) n'ont pas été examinés.
- Les ADR 0290, 0291, 0292, 0299 et 0307 ne sont connus que par leur titre ; l'ADR-0037 seulement par ses lignes 1-60.
- Aucun build, aucun test, aucun lancement, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 15 (1 bloquant, 5 majeurs, 6 mineurs, 3 questions)
  - bloquant : D1 ;
  - majeurs : D2, D3, D4, D6, D7 ;
  - mineurs : D5, D8, D9, D11, D12, D14 ;
  - questions : D10, D13, D15.
- Imitations PSX établies (P) : 2
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 6
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D16 à D17) : 2 (1 majeur, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.26), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `b254d97dd`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D16 — `skinning_mode_selection` est lu par `SkinnedMeshComponent.Load` mais jamais écrit : le mode de skinning d'un composant est perdu à la sauvegarde
- Gravité : majeur (AGENTS.md §9.7, format lu et écrit de façon asymétrique ; un réglage modifiable est perdu à la sauvegarde. Classé majeur et non bloquant parce que l'édition dans la grille n'a pas été vue à l'écran)
- Fichier : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:885-891`
- Symbole : `EditorEntityJsonSerializer.SaveSkinnedMeshComponent`, `SkinnedMeshComponent.Load`, `SkinnedMeshComponent.SkinningModeSelection`
- Preuve : `SaveSkinnedMeshComponent` n'écrit que `SaveSceneComponent`, `SavePrimitiveComponentFlags` et `node.Add("skinned_mesh_id", …)` (lignes 887-890). `SkinnedMeshComponent.Load` lit `skinning_mode_selection`, en entier ou en nom (`SkinnedMeshComponent.cs:492-510`). `rg "skinning_mode_selection"` hors de `docs/` et `openspec/` ne trouve que `SkinnedMeshComponent.cs`. La propriété n'a pas `[SerializedProperty]` (`rg` : 0), donc `EditorSerializedPropertyWriter` ne l'écrit pas non plus.
- Faits : la propriété est publique et modifiable, avec `[DefaultValue]` et sans `[Browsable(false)]` (`SkinnedMeshComponent.cs:78-83`). Le constructeur de copie la recopie (ligne 321). Aucun fichier `.world` ni `.entity` du dépôt ne contient la clé. Après une sauvegarde, puis un rechargement, le composant revient à `RiggedModelDefault`.
- Hypothèses : la propriété apparaît dans la section générique de `TransformComponentEditor` (`ComponentEditorRegistry.cs:18`) ; cela n'a pas été vu à l'écran.

### D17 — `RootMotionMode` d'un `SkinnedMeshComponent` n'est ni lu ni écrit dans un fichier de monde ou d'entité
- Gravité : question (le code ne dit pas si ce réglage doit être une donnée du monde ou rester posé par le code)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs:64-76, 483-511`
- Symbole : `SkinnedMeshComponent.RootMotionMode`, `SkinnedMeshComponent.Load`, `EditorEntityJsonSerializer.SaveSkinnedMeshComponent`
- Preuve :
  - `Load` ne lit que `skinned_mesh_id` et `skinning_mode_selection` (lignes 487-510).
  - `SaveSkinnedMeshComponent` n'écrit pas ce réglage (`EditorEntityJsonSerializer.cs:885-891`).
  - `rg "root_motion"` ne trouve aucune clé dans les sources.
  - Les seuls écrivains de `RootMotionMode` sont du code : `AnimationBlendDemo.cs:323, 367, 515`, `AnimationClipPreviewPanel.cs:763`, `CharacterControllerRootMotionBridgeComponent.cs:63-65`.
- Faits : la propriété est publique, sans `[Browsable(false)]`, et le constructeur de copie la recopie (ligne 320). Un composant rechargé repart en `Observe` (ligne 27). `retrodoc-review-skeletal-animation.md` n'a pas d'entrée sur ce point (D4 et X4 portent sur l'application du root motion, pas sur sa sauvegarde).
- Hypothèses : le réglage est visible et modifiable dans la grille générique de l'éditeur, ce qui en ferait une perte à la sauvegarde comme D16 ; non vérifié à l'écran.
