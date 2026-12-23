# Passe transverse — doublons entre systèmes et code non couvert par les revues

- Date : 2026-12-23
- Commit lu : `d4d20212a`
- Objet : passe transverse du chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 6.1). Elle cherche les doublons entre systèmes à partir des 34 audits de revue (`retrodoc-review-<slug>.md`), et liste le code qu'aucun audit ne couvre, comparé aux périmètres revus et aux rattachements de la proposition P21 de `design.md`.
- Méthode : deux agents `general-purpose` en opus, en lecture seule, lancés en parallèle. Le premier a reçu un condensé des 226 entrées de doublons des audits, étiquetées `Sxx-Xn` (constaté) et `Sxx-Cn` (candidat), et a relu le code des emplacements qu'il cite (parties 1 et 2). Le second a reçu les sections « Périmètre lu », « 5. Rattachements (P21) » et « 6. Limites de lecture » des 34 audits, recopiées par script, et les a comparées à la liste des fichiers suivis par git (parties 3 à 6). Le coordinateur a assemblé leurs deux rapports par script, sans en changer le fond : seuls les titres et les renvois entre parties sont renumérotés. Il a écrit cet en-tête et la partie 7. La passe n'a lancé ni build ni test.
- Lecture : `Rn` est un recoupement entre des entrées d'audits différents ; `Tn` un doublon entre systèmes constaté à la lecture, absent des audits ; `TCn` un candidat. Le « je » des parties 1 à 6 et de la partie 8 est celui de l'agent qui a écrit le passage.
- Portée : rien n'est corrigé par ce chantier. Les doublons sont repris dans le rapport global des doublons, tâche 6.3. La ligne « Piste » d'une entrée propose ; la décision reste à l'auteur.

## 1. Recoupements entre audits

### R1 — Sauvegarde et restauration de l'état du GPU écrites à la main
- Entrées : S03-X4, S10-X1, S11-X7 (et S18-X5 pour la copie de `RenderPipeline.PresentWithWindowFeedback`).
- Emplacements : `VirtualResolutionPresenter.cs:113`, `ViewBackgroundRendererComponent.cs:113`, `RenderPipeline.cs:741` (S03-X4) ; `BloomRenderer.cs:97`, `SsaoRenderer.cs:70`, `FxaaRenderer.cs:34`, `SceneDepthPrepass.cs:122`, `ViewTransparentQueue.cs:59` (S10-X1) ; `SkyCubemapRenderer.cs:53`, `IblCubeGenerator.cs:348`, `LensFlareRendererComponent.cs:292, 356` (S11-X7) ; contre `CasaEngine/Framework/Rendering/GraphicsStateGuard.cs` et `GraphicsStateSnapshot.cs`.
- Ce que le recoupement apprend : les trois audits décrivent la même famille, chacun dans son périmètre, et S10-X1 et S11-X7 se citent. La famille est plus large que leur réunion. `rg "= (_?graphicsDevice|device)\.BlendState"` trouve aussi `SpriteRendererComponent.cs:248, 515` (S15), `SkinnedMeshRendererComponent.cs:312` (S13, qui utilise aussi `GraphicsStateGuard`), `ParticleRendererComponent.cs:174` (S19), `ScreenFeedbackPass.cs:95` (S18), `Line3dRendererComponent.cs:146` et `CasaEngine.Editor/Controls/TileMapEditorPanel.cs:575` (S17). À l'inverse, `GraphicsStateGuard` sert déjà dans `RenderPipeline.cs`, `ShadowPass.cs`, `TileMapSurfaceComponent.cs`, `WorldUIComponent.cs`, `CasaEngineGame.cs` et six overlays de l'éditeur. Je n'ai pas relu chaque bloc pour savoir quels états il restaure.

### R2 — Trois recherches de « la caméra du monde »
- Entrées : S01-X2, S30-X1, S03-C1.
- Emplacements : A = `DefaultRuntimeViewBootstrapper.BootstrapViews` (`DefaultRuntimeViewBootstrapper.cs:51-56`, `world.Entities.Select(static entity => entity.GetComponent<CameraComponent>())…`, puis `world.CreateDefaultCamera()`) ; B = `WorldViewportPanel.BindPlayWorldCamera` (`WorldViewportPanel.cs:674-685`, boucle `for` sur `world.Entities`, `GetComponent<CameraComponent>()`, puis `??= world.CreateDefaultCamera()`) ; C = `ActiveCameraSearch.FindFirstActiveCamera` (`ActiveCameraSearch.cs:15`), utilisée par `GameManager.cs:280` pour remplacer une caméra.
- Ce que le recoupement apprend : A et B appliquent la même règle (première caméra des entités de `world.Entities`, sans test d'activité, sinon caméra par défaut), écrite deux fois sous deux formes (LINQ contre boucle). C est la troisième règle, avec test d'activité.
- Tension entre pistes : la piste de S01-X2 fait passer A par C ; ADR-0018, cité par S30-X1, exige que B suive « the same rule as `DefaultRuntimeViewBootstrapper` ». Changer A seul casserait cette égalité.

### R3 — Trois pilotes « aller vers un point » sur le contrôleur de personnage
- Entrées : S06-X1, S25-X5, S22-X4.
- Emplacements : `CharacterMotionSystem.CharacterMoveToRequest` (`CharacterMotionSystem.cs:27, 98, 127`) ; `CharacterControllerMoveToDriverComponent` (`[Browsable(false)]` ligne 8, liste `_legacyMoveToDrivers` de `CharacterMotionSystem.cs:22, 339-341`) ; `CasaEngine/Framework/AI/Navigation/CharacterControllerNavigationDriverComponent.cs` ; côté cutscene, `MoveToCutsceneActionData` et `NavigateToCutsceneActionData`.
- Ce que le recoupement apprend : S06-X1 voit deux pilotes, S25-X5 en ajoute un troisième et le dit. S22-X4 montre que les deux actions de cutscene choisissent chacune un pilote différent pour les mêmes données. Le besoin est donc porté par trois composants et deux types d'action, répartis sur S06, S22 et S25.

### R4 — Appartenance par contrôleur aux régions et aux segments
- Entrées : S02-X3, S06-C1.
- Emplacements : `GroundRegionSystem.Evaluate` / `EvaluateController` (`GroundRegionSystem.cs:188, 217`) ; `SegmentTriggerSystem.Evaluate` / `EvaluateController` (`CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs:235, 261`).
- Ce que le recoupement apprend : même paire vue deux fois. S02 la range en constaté, S06 en candidat de forme (« le corps de B n'a pas été relu ligne à ligne »). Les signatures diffèrent : B reçoit en plus les deux axes horizontaux et le maillage de marche.

### R5 — États de fusion additif et soustractif « PSX »
- Entrées : S15-X1, et la note de S13 (« Doublon déjà consigné »).
- Emplacements : `SpriteRendererComponent.cs:135-157` ; `SkinnedMaterialCoverage.cs:18-41`.
- Ce que le recoupement apprend : même paire, vue des deux côtés. La famille compte deux copies de plus, que les audits n'ont pas : voir T1.

### R6 — Coordonnée de tri 2D recopiée dans `TileMapComponent`
- Entrées : S15-X5, et la note de S17 (relue par S17, « pas réécrite »).
- Emplacements : `DepthSortable2DComponent.cs:13` (`SortPrecision = 100f`) et `:101` (`ComputeSortCoordinate`) ; `TileMapComponent.cs:712` (`DynamicSortedTileSortPrecision = 100f`) et `:742` (`ComputeDynamicSortedTileSortCoordinate`).
- Ce que le recoupement apprend : même paire, sans contradiction. S17 ajoute la divergence sur `DepthSortMode2D.None`.

### R7 — Répartition PSX en deux entrées
- Entrées : S15-X7, S18-X6.
- Emplacements : les trois `DrawSprite` / `DrawPsxQuadCore` de `SpriteRendererComponent` (S15-X7) ; `ScrollingLayerComponent.Submit` (`ScrollingLayerComponent.cs:261-291`) et `CellularLayerComponent.Submit` (`CellularLayerComponent.cs:243-273`) (S18-X6).
- Ce que le recoupement apprend : S18-X6 montre que l'aiguillage de S15-X7 est refait par chaque appelant, parce que la surcharge à mode ignore `Blend` pour `None` (`SpriteRendererComponent.cs:1192-1208`, cité par S18). Cinq copies du même choix au total, sur deux systèmes.

### R8 — Placement d'un volume de collision de sprite
- Entrées : S15-X3, S34-X1, S34-X3.
- Emplacements : `SpriteCollisionHelper.UpdateBodyTransformation` (`SpriteCollisionHelper.cs:29`) et `GetShapeHalfExtents` (`:45`) ; trois dessins de S15-X3 ; `Tools/migrate-sprite-collisions-to-keyframes.py` : `build_fixtures_for_sprite` (ligne 152) et `load_sprites` (ligne 118).
- Ce que le recoupement apprend : S15 compte quatre copies C# ; S34 en ajoute une cinquième en Python, plus une relecture du `.sprite`. Une correction de D1 de S15 (cercle de l'overlay) ne toucherait pas le script.

### R9 — Scène d'aperçu d'un asset écrite deux fois, côté panneau et côté vignette
- Entrées : S15-X6, S31-X3, S19-X1 (partie C).
- Emplacements : `SpritePreviewViewport.EnsurePreviewSceneCreated` (`SpritePreviewViewport.cs:191`) contre `SpriteSceneThumbnailRenderer.EnsurePreviewSceneCreated` (`SpriteSceneThumbnailRenderer.cs:215`) et `CacheSpriteAsset` (`:280`) ; `ParticleSceneThumbnailRenderer` (S31-X3) ; `ParticleSceneThumbnailRenderer.TryLoadParticleAsset` (S19-X1).
- Ce que le recoupement apprend : S31-X3 compare les deux renderers de vignettes entre eux ; S15-X6 compare celui du sprite à son panneau. Le même couple existe pour les particules, sans audit : voir T7. Le motif est donc « un panneau d'aperçu et une vignette qui bâtissent chacun leur monde d'aperçu », pour deux types d'asset au moins.

### R10 — Soumission d'un élément ou d'un sous-maillage dans chaque passe
- Entrées : S10-X2, S13-X6, S13-X3.
- Emplacements : `RenderPass.DrawItem`, `ShadowPass.DrawShadowCaster`, `SceneDepthPass.DrawItemDepth` (S10-X2) ; `SkinnedMeshRendererComponent.DrawSceneDepthMesh`, `DrawRiggedMesh`, `DrawRiggedMeshShadowCaster` (S13-X6) ; `RiggedModel.Draw` / `DrawImmediateMesh` (S13-X3).
- Ce que le recoupement apprend : même découpage par passe (couleur, ombre, profondeur), écrit une fois pour les maillages statiques et une fois pour les maillages skinnés. S13-X6 le dit lui-même. Six méthodes de soumission au total, plus le chemin hérité de `RiggedModel`.

### R11 — Ordre des transparents calculé par plusieurs règles
- Entrées : S10-X5, S19-C1, S13-X3.
- Emplacements : `SortKeyGenerator.Generate` (`SortKeyGenerator.cs:44`) ; `ViewTransparentQueue.CompareOrder` (`ViewTransparentQueue.cs:127`) ; `RenderItemOrder.Compare` (`RenderItemOrder.cs:56`) ; `ParticleRenderPacketSorter.Compare` (`ParticleRenderPacketSorter.cs:26-45` : file de rendu, puis couche, puis `DistanceToCameraSquared` décroissante) ; les deux tris de S13-X3.
- Ce que le recoupement apprend : S19-C1 laissait la comparaison ouverte faute d'avoir lu `SortKeyGenerator`. La lecture de `ParticleRenderPacketSorter.Compare` montre une troisième mesure (distance au carré, après la couche), à côté des deux de S10-X5. Je n'ai pas vérifié si les paquets de particules passent ensuite par `ViewTransparentQueue`.

### R12 — Files de priorité
- Entrées : S25-X3, S26-X2, S26-C1, S27-X1.
- Emplacements : `CasaEngine/Core/Collections/PriorityQueue.cs`, `UniquePriorityQueue.cs:14-15`, `IndexedPriorityQueue.cs` ; `AStarSearch.cs:21, 105` et `DijkstraSearch.cs:17, 99` (`IndexedPriorityQueue<double>`) ; `GridPathfinder2D.cs:55` (`PriorityQueue<int, float>` de .NET) ; `ScheduledMessageQueue.cs:5-6` (`PriorityQueue<Message, ScheduledMessagePriority>` de .NET et `MessageComparer`) ; `WorldMessageBus.cs:10, 122, 139` (`List<ScheduledMessage>` triée par `BinarySearch`).
- Ce que le recoupement apprend : cinq structures pour un même besoin, dans trois systèmes. S27-X1 répond à S26-C1 : `UniquePriorityQueue<Message>` n'est créée que par `CollectionBehaviorTests.cs:64, 81`. `ScheduledMessageQueue` suit déjà la consigne de l'`[Obsolete]` de `UniquePriorityQueue.cs:14` (file de .NET et dédoublonnage explicite).
- Précision : le titre de S26-C1 (« `UniquePriorityQueue<Message>` avec `MessageComparer` ») associe les deux, mais le code ne le fait pas. `UniquePriorityQueue<T>` est générique (`UniquePriorityQueue.cs:15`) et `MessageComparer` est le champ `_duplicateComparer` de `ScheduledMessageQueue` (`ScheduledMessageQueue.cs:5`).

### R13 — Bornage des réglages lus d'un monde
- Entrées : S10-C1, S11-X6.
- Emplacements : `ShadowSettings.NormalizeNonNegative` / `NormalizeRange`, `ColorPipelineSettings.NormalizeNonNegative` (S10-C1) ; `EnvironmentLightingSanitizer.NormalizeNonNegative` (`EnvironmentLightingSanitizer.cs:20-28`, S11-X6).
- Ce que le recoupement apprend : S11-X6 étend lui-même S10-C1 et y ajoute un écart de règle (`+Infinity` passe dans l'environnement, pas dans le pipeline de couleur). Trois copies, deux règles. Les écritures JSON de ces mêmes fichiers forment une famille plus large : voir T2.

### R14 — Conversions entre quaternion et angles d'Euler
- Entrées : S27-X4, S29-C1, S03-X5.
- Emplacements : `QuaternionExtension.GetYawPitchRoll` (`QuaternionExtension.cs:7`, utilisée par `TransformComponentEditor`) ; `MatrixExtensions.DecomposeYawPitchRoll` (`MatrixExtensions.cs:11-44`, sans appelant d'après S27) ; `PhysicsComponentEditor.ToEulerDegrees` / `FromEulerDegrees` (`PhysicsComponentEditor.cs:202-217`) ; `OrbitCameraComponent.ComputeOrientation` et `ViewportCameraNavigation.ComputeForward` (S03-X5).
- Ce que le recoupement apprend : S29-C1 laissait les formules de B « non vérifiées ». `ToEulerDegrees` calcule `Asin(-M32)`, `Atan2(M31, M33)`, `Atan2(M12, M22)` (`PhysicsComponentEditor.cs:205-207`). C'est le « cas commun » de `DecomposeYawPitchRoll` (`MatrixExtensions.cs:40-42`), sans les deux cas limites `|M32| = 1` (lignes 20-35). La formule « sans appelant » de S27 existe donc aussi en copie dans l'éditeur, moins sûre au blocage de cardan. L'aller-retour avec `Quaternion.CreateFromYawPitchRoll` (ligne 213) n'est pas vérifié par un test que j'aurais lu.

### R15 — Héritage de l'échantillonnage d'animation dans `RiggedModel`
- Entrées : S13-C2, S14-X3.
- Emplacements : `RiggedAnimation.Interpolate` et `SetAnimationFpsCreateFrames` (`RiggedModel.cs:1310-1562`) ; `RiggedModel.Update` (branche `AnimationController`) et `UpdateModelAnimations` (331-405) ; `SkinnedMeshAnimationRuntime.Update`.
- Ce que le recoupement apprend : S13-C2 renvoyait à S14 ; S14-X3 confirme le doublon de boucle et signale l'ancien chemin par frames précalculées. Les deux audits voient les deux moitiés d'un même reste.

### R16 — Arbre d'entités du monde et d'un asset d'entité
- Entrées : S02-C3, S29-X7.
- Emplacements : `EntitiesPanel.cs:34-41` et `EntityAssetHierarchyPanel.cs:15-23` : mêmes champs `_itemToEntity`, `_entityToItem`, `_expandedEntityIds`, `_observedEntities`, `MGTreeView`.
- Ce que le recoupement apprend : le candidat de S02 est établi par S29-X7, et les champs le confirment. `UIScreenHierarchyPanel` a la même forme pour les nœuds d'écran : voir TC1.

### R17 — L'éditeur relit lui-même les fichiers d'asset
- Entrées : S12-X1, S24-X2, S19-X1 (partie B), S09-X4.
- Emplacements : `GameEditor.TryLoadMaterialAsset` (`GameEditor.cs:7544`) et `MaterialAssetInspectorPanel.TryLoadMaterialAsset` (`:822`) ; `GameEditor.TryLoadUIScreenAsset` (`GameEditor.cs:7507`) ; `ParticleAssetInspectorPanel.TryLoadAsset` (`:393`) ; les loaders JSON de S09-X4.
- Ce que le recoupement apprend : chaque audit voit son type. Le motif est le même dans au moins six autres panneaux : `JObject.Parse(File.ReadAllText(fullPath))`, puis `Load`, puis `FileName` relatif, puis la double recherche dans le catalogue, puis `AssetId`. Je l'ai relu dans `SoundAssetInspectorPanel.cs:125-148` (S20), `ParticleAssetInspectorPanel.cs:405-415` (S19), `CutsceneAssetInspectorPanel.cs:2422-2428` (S22), `AudioMixerPanel.cs:182-194` (S20), `Animation2dAssetInspectorPanel.cs:588-593` (S16) et `EntityAssetEditorPanel.cs:254-264` (S02). `rg` trouve dix méthodes `TryLoadAsset` dans `CasaEngine.Editor/Controls/`. Ce chemin double celui des loaders de S09. La double recherche est traitée en T11.

### R18 — Chemin du projet vers l'entrée du catalogue
- Entrées : S29-X6, S31-C1.
- Emplacements : `EntitiesPanel.TryGetProjectRelativePath` / `NormalizeAssetPath` (`EntitiesPanel.cs:705-709`) ; `WorldViewportPanel` (`:1720-1724`) ; `AssetPreviewPanel.FindCatalogEntry` (`AssetPreviewPanel.cs:685-686`) ; `FileOperationService.RegisterAssetFile` (`FileOperationService.cs:1194-1195`) ; `SpriteAssetInspectorPanel` (611-613).
- Ce que le recoupement apprend : S31-C1 rattache lui-même ses copies à S29-X6. Une troisième copie de `NormalizeAssetPath`, avec la même boucle de repli sur `AssetCatalog.AssetInfos`, est dans `GameEditor.cs:11240-11269` (S28), absente des deux audits. La famille complète est en T11.

### R19 — Contrôle « catalogué comme tel type »
- Entrées : S21-X1, S22-X2.
- Emplacements : `VideoSpriteComponent.cs:49, 226` et `CasaUIAssetProvider.cs:21, 282` (`MdecVideoAssetType`) ; `CutsceneActionCoroutineFactory.cs:25, 1796` (`SpriteAssetType = "sprite"`) ; `GameManager.cs:21-26, 549` (`IsCataloguedAs`).
- Ce que le recoupement apprend : les deux audits décrivent la même opération sur deux types. `rg` montre une famille plus large, avec deux façons de déclarer le type. Six constantes sont dérivées de `Constants.FileNameExtensions.*.TrimStart('.')` : `CasaUIAssetProvider.cs:18-21`, `VideoSpriteComponent.cs:49`, `CameraTrackComponent.cs:34`, `CollisionMeshComponent.cs:33` (qui ajoute `ToLowerInvariant()`). D'autres sont des littéraux : `GameManager.cs:21-26`, `CutsceneActionCoroutineFactory.cs:25`, `"material"` dans `MaterialDependencyIndex.cs:52, 84, 103`, `"sprite"` dans `Animation2dAssetInspectorPanel.cs:4145`, `"world"` dans `CutsceneAssetInspectorPanel.cs:1759`. Le test lui-même est recopié à chaque endroit.

### R20 — Fondu d'écran de l'UI et de la cutscene
- Entrées : S22-C2, S24-C2.
- Emplacements : `DataDrivenScreen.CheckFade` (`DataDrivenScreen.cs:508-521`) puis `_context.StartFade(action)` (`:1036`) puis `effects.StartFade(…)` (`GameManager.cs:474`) ; cutscene : `StartFadeFrames` (`CutsceneActionCoroutineFactory.cs:174, 185`) et `_service.StartFade` (`:1999`).
- Ce que le recoupement apprend : S24-C2 demandait si les deux fondus « dessinent par le même chemin ». Oui : tous finissent dans `ScreenEffectService`. Seul le départ diffère (secondes pour l'UI et `FadeScreen`, frames pour `FadeScreenFrames`). Le doublon est donc à l'entrée, et rejoint l'écart de S22-C2 entre `FadeScreen` et `FadeScreenFrames`.

### R21 — Trois journaux `ILogger`
- Entrées : S01-X3, S28-X4.
- Emplacements : `FileLogger : ILogger` (`CasaEngine/Core/Logging/FileLogger.cs:4`, horodatage `DateTime.Now:T`, ligne 29) ; `DebugLogger : ILogger` (`DebugLogger.cs:5`, `yyyy-MM-dd HH:mm:ss.fff`, ligne 19) ; `LoggerEditor : ILogger` (`CasaEngine.Editor/Log/LoggerEditor.cs:35`, `Append(LogVerbosity, msg)`, lignes 51-55) ; `EditorDiagnosticsBuffer` (statique, `EditorDiagnosticsBuffer.cs:9`).
- Ce que le recoupement apprend : S01-X3 voit deux sorties du moteur, S28-X4 deux journaux de l'éditeur. `LoggerEditor` est une troisième implémentation d'`ILogger`, avec ses propres niveaux. Les deux horodatages du moteur diffèrent déjà entre eux.

### R22 — Duplication d'entité et nom du duplicata
- Entrées : S28-C2, S29-C2.
- Emplacements : `EntitiesPanel.cs:813` (`duplicate.Name = GenerateUniqueEntityName($"{entity.Name} Copy")`, méthode lignes 919-945) ; `EditorRemoteEditCommands.cs:202` (`EditorRemoteValidation.ValidateEntityName(TruncateName(source.Name + " Copy"))`, validation et troncature, sans contrôle d'unicité à cette ligne) ; `EditorComponentNames.CreateUniqueName` (`EntityDetailsPanel.cs:1456`, `WorldViewportPanel.cs:1765`, `EditorRemoteEntityAssetCommands.cs:154`).
- Ce que le recoupement apprend : S28-C2 liste les cinq duplications sans doublon de code hors X2 ; S29-C2 compare les règles de nom. Lus ensemble : la même duplication d'entité donne un nom unique par la Hierarchy (S29) et un nom peut-être en double par le pilotage (S32). S29-C2 laissait C « non lu en entier » ; la ligne 202 et `ValidateEntityName` (`EditorRemoteValidation.cs:292-299`, longueur seulement) confirment qu'il n'y a pas de contrôle d'unicité sur ce chemin.

### R23 — Panneaux autour des timelines
- Entrées : S16-X3, S28-C3.
- Emplacements : `Animation2dInspectorView.cs` et `Animation2dTimelinePanel.cs` (S16-X3, même corps) ; `Animation2dTimelinePanel.cs` et `CutsceneTimelinePanel.cs` (S28-C3, non lus par S28).
- Ce que le recoupement apprend : S16 a lu `Animation2dTimelinePanel` et le trouve identique à `Animation2dInspectorView`. Le candidat de S28 reste ouvert pour `CutsceneTimelinePanel`, que je n'ai pas lu.

### R24 — Décodage d'image en dehors de `Texture2DLoader`
- Entrées : S09-X5, S13-C1.
- Emplacements : `TextureAssetDocumentPanel.cs:425` et `AssetPreviewPanel.cs:482` (`Texture2D.FromStream`) ; `RiggedModelMaterial.cs:99` (`ImageResult.FromMemory`, StbImageSharp) ; contre `Texture2DLoader.cs:20`.
- Ce que le recoupement apprend : deux audits relèvent, chacun de son côté, une lecture d'image hors du chargeur d'assets. Je compte trois chemins de décodage d'image source hors de S09, sur deux systèmes : deux panneaux de l'éditeur et le matériau glTF. `PanoramaEnvironmentGenerator.cs:282` décode aussi une image avec StbImageSharp (S11), pour un autre usage. Les listes d'extensions de ces chemins divergent : voir T17.

### R25 — Marche sur un maillage de triangles
- Entrées : S05-C1, S33-C3.
- Emplacements : `TriangleMeshCollisionField.Mover.cs:10-230` et `TriangleMeshLocator.cs:81-152` (S05-C1) ; `TriangleCollisionFieldDemo.cs:80-84` et `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs` (S33-C3).
- Ce que le recoupement apprend : S33-C3 renvoie à S05-C1. Les deux restent candidats : je n'ai pas lu le script du sample.

### Candidats d'un seul audit établis à la lecture
Ce ne sont pas des recoupements. Ces deux candidats d'un audit relèvent de deux systèmes et la lecture a suffi à les établir.

- S03-C2 (pools de render targets) : `RenderTargetPool` (`CasaEngine/Framework/Rendering/RenderTargetPool.cs:18-21`, clé `(int, int, SurfaceFormat, DepthFormat)`, `Queue<RenderTarget2D>`, `Acquire` ligne 59, `Release` 93, `Trim` 115) et `CasaRenderTargetPool` (`CasaEngine/Framework/UI/Backend/MonoGame/CasaRenderTargetPool.cs:15-84`, clé avec usage et multiéchantillon, `Stack<RenderTarget2D>`, plafonds `MaxTotalPooledTargets = 16` et `MaxTargetsPerKey = 4`, format fixé à `Color` et `Depth24`) font la même chose, réutiliser une cible par clé, pour S03/S10 et pour S24. Différences : la clé, les plafonds, le vidage (`Trim`, `TrimFree` contre destruction au retour), le format fixe de l'UI.
- S16-C1 (découpage des fixtures par profil) : `AnimatedSpriteComponent.BuildFixtureGroups` (`AnimatedSpriteComponent.cs:844-882`) et `PhysicsBaseComponent.BuildFixtureGroups` (`PhysicsBaseComponent.cs:282-317`) font le même regroupement, dans l'ordre des fixtures, avec la même exception pour une forme absente. Différences : le profil par défaut d'une fixture sans nom (`CollisionProfileIds.Trigger` contre `ResolveProfileId(PhysicsDefinition)`) ; le stockage (`List<List<ColliderFixture>>` vidées et réutilisées, contre `new FixtureGroup(profileId)` à chaque construction).

## 2. Doublons entre systèmes absents des audits

### 2.1 Constatés à la lecture

### T1 — États de fusion additif et soustractif : deux copies de plus
- Fichiers et symboles : A = `CasaEngine/Framework/Application/Components/SpriteRendererComponent.cs` `AdditiveBlendState`, `SubtractiveBlendState`, `GetBlendState` ; B = `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs` `AdditiveBlendState`, `SubtractiveBlendState`, `OpaqueBlendState`, `GetBlendState` ; C = `CasaEngine/Framework/UI/Backend/MonoGame/CasaMonoGameRenderInterop.cs` `BlendMap[BlendType.Subtractive]`
- Systèmes et audits : A relève de S15 (`retrodoc-review-sprites.md`), B de S22 (`retrodoc-review-cutscenes.md`, qui cite le fichier dans ses recherches, ligne 29), C de S24 (`retrodoc-review-ui-screens.md`)
- Preuve : A `SpriteRendererComponent.cs:135-157`, `ColorBlendFunction = BlendFunction.ReverseSubtract` (150) et `GetBlendState` (437-443) ; B `CutsceneScreenFadeOverlay.cs:38-59`, « Copy of SpriteRendererComponent.AdditiveBlendState » (37) et « Copy of SpriteRendererComponent.SubtractiveBlendState » (48), `GetBlendState` (82-91) ; C `CasaMonoGameRenderInterop.cs:37-48`, `ColorBlendFunction = BlendFunction.ReverseSubtract`, `AlphaSourceBlend = Blend.Zero`, `AlphaDestinationBlend = Blend.One`
- Ce qu'ils font en commun : le soustractif « dst - src » sur la couleur, alpha de la cible gardé (`Add`, `Zero`, `One`) ; A et B ont aussi le même additif et la même table `SpriteBlendMode` vers `BlendState`
- Différences : B est une copie déclarée, qu'un test compare champ par champ (remarque de `CutsceneScreenFadeOverlay.cs:18-19`, test non lu) ; C n'a pas d'additif de cette forme et n'est pas rattaché à `SpriteBlendMode` mais à `BlendType`. Avec S13 (`SkinnedMaterialCoverage.cs:18-41`, R5), il y a quatre définitions du soustractif.
- Qui appelle A : `SpriteRendererComponent` lui-même. Qui appelle B : `CutsceneScreenFadeOverlay.Draw` (ligne 121), créé par `CutsceneAssetInspectorPanel.cs:1382`. Qui appelle C : `CasaDrawStateController.cs:47` (`rg`)
- Systèmes qui en dépendent : S15, S18 (voile et couches), S22 (aperçu de cutscene), S24 (UI), S13
- Piste : une source unique des états « PSX » visible de l'éditeur et du backend UI, à confirmer avec R5 ; la décision reste à l'auteur.

### T2 — Écriture JSON de `Vector3` et `Color` recopiée dans sept systèmes, avec deux formats de couleur
- Fichiers et symboles : A = `CasaEngine/Framework/Rendering/Environment/WorldEnvironmentSettings.cs` `SaveColor`, `SaveVector3` ; B = `CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs` `SaveColor`, `SaveVector3` ; C = `CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs` `SaveColor`, `SaveVector3` ; D = `CasaEngine/Framework/Materials/Serialization/MaterialValueJsonSerializer.cs` `SaveColor`, `SaveVector3` ; E = `CasaEngine/Framework/Assets/Animations/AnimationAuthoringJsonSerialization.cs` `SaveVector3` (public) ; F = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerStateSnapshot.cs` `SaveVector3`
- Systèmes et audits : A relève de S11 (`retrodoc-review-environment-and-sky.md`), B de S22 (`retrodoc-review-cutscenes.md`), C de S19 (`retrodoc-review-particles.md`), D de S12 (`retrodoc-review-materials-and-shaders.md`), E de S14 (`retrodoc-review-skeletal-animation.md`), F de S06 (`retrodoc-review-character-motion.md`)
- Preuve : A `WorldEnvironmentSettings.cs:303-322` ; B `CutsceneAssetJsonSerializer.cs:994-997` (`return new JArray(color.R, color.G, color.B, color.A);`) et `1091-1099` ; C `ParticleEffectAssetJsonSerializer.cs:466-481` ; D `MaterialValueJsonSerializer.cs:77-99` ; E `AnimationAuthoringJsonSerialization.cs:10-18` ; F `CharacterControllerStateSnapshot.cs:109-117` ; tous `["x"] = value.X, ["y"] = value.Y, ["z"] = value.Z` pour le vecteur et `["r"]…["a"]` pour la couleur, sauf B
- Ce qu'ils font en commun : écrire un vecteur en objet `{x, y, z}` et une couleur en objet `{r, g, b, a}`, la forme que lit `JsonHelper.GetVector3` / `GetColor` (`CasaEngine/Core/Serialization/JsonHelper.cs:92-133`, S09)
- Différences : B écrit la couleur en tableau `[r, g, b, a]`, comme `EditorAssetJsonSerializer.SaveFadeColor` (`EditorAssetJsonSerializer.cs:697`) ; `JsonHelper` (S09) n'a que des lecteurs, aucun écrivain ; E est public et appelé hors de son fichier (`AnimationClipAsset.cs:202`), les autres sont privés. S11-X6 a vu les copies de S11 seulement.
- Qui appelle A à F : les méthodes `Save` de chaque fichier (`rg`, par exemple `CharacterControllerStateSnapshot.cs:35, 39, 50, 52`, `AnimationAuthoringJsonSerialization.cs:35, 37`)
- Systèmes qui en dépendent : S06, S10 (`ColorPipelineSettings.cs`, `ShadowSettings.cs` portent aussi `["x"] = …`, d'après `rg -l`), S11, S12, S14, S19, S22
- Piste : des écrivains symétriques des lecteurs de `JsonHelper`, si l'auteur veut une seule forme ; le format tableau des couleurs de cutscene est un format d'asset, à ne pas changer sans note de migration (AGENTS.md §9.7).

### T3 — Lecture d'une valeur JSON avec valeur par défaut : trois règles
- Fichiers et symboles : A = `CasaEngine/Engine/Physics/PhysicsDefinition.cs` `GetSingleOrDefault`, `GetBooleanOrDefault`, `GetVector3OrDefault` ; B = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` `ReadSingle`, `ReadUInt32`, `ReadBoolean` ; C = `CasaEngine/Framework/Scene/Entities/Components/DepthSortable2DComponent.cs` `ReadInt32`, `ReadSingle`, `ReadVector2`
- Systèmes et audits : A relève de S05 (`retrodoc-review-physics-and-collision.md`), B de S06 (`retrodoc-review-character-motion.md`), C de S15 (`retrodoc-review-sprites.md`)
- Preuve : A `PhysicsDefinition.cs:79-92`, `return element[key] is { } token ? token.GetSingle() : defaultValue;` ; B `CharacterControllerSettings.cs:355-368`, `return element[propertyName]?.Value<float>() ?? defaultValue;` ; C `DepthSortable2DComponent.cs:158-186`, entier ou flottant JSON, sinon `float.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, …)`, sinon valeur par défaut
- Ce qu'ils font en commun : lire une clé optionnelle d'un `JObject`, ou rendre la valeur par défaut si elle manque
- Différences : sur une valeur du mauvais type, A et B lèvent (conversion de `JsonHelper` ou de `Value<T>`), C accepte une chaîne numérique et retombe sinon sur la valeur par défaut, sans rien signaler. Aucun ne journalise. `TileMapDepthSettings.ReadInt32` / `ReadBoolean` (`TileMapDepthSettings.cs:262-292`, S17) applique une quatrième règle (texte des propriétés Tiled, avertissement `WarnInvalidValue`).
- Qui appelle A : `PhysicsDefinition.cs:61-68` (`rg`). Qui appelle B : `CharacterControllerSettings.cs:211-222` et suivantes (`rg`). Qui appelle C : `DepthSortable2DComponent.cs:89-94` (`rg`)
- Systèmes qui en dépendent : S05, S06, S15, S17
- Piste : une aide commune dans `CasaEngine/Core/Serialization` changerait la tolérance de l'un des trois ; choisir d'abord la règle, à trancher par l'auteur.

### T4 — Choix de l'axe haut : une quatrième copie, avec un autre repli, dans le contrôleur de personnage
- Fichiers et symboles : A = `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs` `AxisIndexOf`, `Component` ; B = `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` `AxisIndexOf`, `AxisVector`, `ResolveHorizontalAxes` ; C = `CasaEngine.EditorServices/AssetPreview/CollisionMeshPreviewRasterizer.cs` `Component` et le calcul d'axes de `Render`
- Systèmes et audits : A relève de S05 (`retrodoc-review-physics-and-collision.md`, X1), B de S06 (`retrodoc-review-character-motion.md`), C n'est rattaché à aucun système (`retrodoc-audit-systems.md:1209`, « Classifieur `AssetPreview` … lu par recherche seulement »)
- Preuve : A `CollisionTriangleMesh.cs:330-365`, lève `ArgumentException` hors de ±X/Y/Z ; B `CharacterControllerComponent.cs:792-813`, « Unknown/non-axis-aligned up: default to Y » (lignes 804-805), et `ResolveHorizontalAxes` (775-790), axes dans l'ordre X, Y, Z ; C `CollisionMeshPreviewRasterizer.cs:54-56` (`CodeFromUp(mesh.Up) / 2`, puis `(upAxis + 1) % 3` et `(upAxis + 2) % 3`) et `183-188`
- Ce qu'ils font en commun : trouver l'indice de l'axe haut et en déduire les deux axes horizontaux
- Différences : B ne lève pas et prend Y pour un axe inconnu ; B range les horizontaux en X puis Z pour Y haut, C en Z puis X ; C passe par le code du format de fichier et non par `AxisIndexOf`
- Qui appelle A : `CollisionTriangleMesh`, `HeightGridCollisionField` (S05-X1). Qui appelle B : `ResolveHorizontalAxes`, depuis `ResolveUp()` (`CharacterControllerComponent.cs:767-769`). Qui appelle C : `AssetPreviewReader.cs:658` (`rg`)
- Systèmes qui en dépendent : S05, S06, l'aperçu d'assets de l'éditeur
- Piste : S05-X1 propose déjà les aides internes de A ; B pourrait les rejoindre si l'auteur accepte une exception à la place du repli sur Y.

### T5 — Mesure du temps écoulé en millisecondes recopiée dans cinq systèmes
- Fichiers et symboles : A = `CasaEngine/Framework/Application/CasaEngineGame.cs` `GetElapsedMilliseconds` ; B = `CasaEngine/Framework/Rendering/DefaultViewPipeline.cs` `GetElapsedMilliseconds` ; C = `CasaEngine/Framework/Rendering/RenderPipeline.cs` `GetElapsedMilliseconds` ; D = `CasaEngine/Framework/AI/Navigation/SteeringPerformanceDiagnostics.cs` `GetElapsedMilliseconds` (public) ; E = trois copies de S19 (`ParticleSystemComponent.cs:419`, `ParticleRuntimeInstance.cs:279`, `ParticleRendererComponent.cs:363`)
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S03 (`retrodoc-review-cameras-and-views.md` ; `retrodoc-review-render-pipeline.md:65` le dit « S03, déjà revu »), C de S10 (`retrodoc-review-render-pipeline.md`), D de S25 (`retrodoc-review-ai-navigation.md`), E de S19 (`retrodoc-review-particles.md`, X4, qui ne voit que les copies internes)
- Preuve : A `CasaEngineGame.cs:1469-1471`, B `DefaultViewPipeline.cs:170-172`, C `RenderPipeline.cs:1449-1451`, D `SteeringPerformanceDiagnostics.cs:321-323`, E aux lignes citées ; tous `(Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency`
- Ce qu'ils font en commun : convertir un écart de `Stopwatch.GetTimestamp()` en millisecondes
- Différences : aucune dans la formule. `Line3dRendererComponent.cs:122` l'écrit en ligne. `IblCubeGenerator.cs:241, 283` et `IblCache.cs:235` (S11) utilisent l'API de .NET `Stopwatch.GetElapsedTime(start).TotalMilliseconds`, qui fait la même chose.
- Qui appelle A à E : les compteurs de diagnostic de chaque fichier (`rg "GetElapsedMilliseconds("`, non détaillé)
- Systèmes qui en dépendent : S01, S03, S10, S11, S19, S25
- Piste : `Stopwatch.GetElapsedTime` de .NET, déjà utilisé par S11, rendrait les sept copies inutiles ; c'est un doublon de bas risque.

### T6 — Orientation vers une direction : une copie dans l'éditeur, à côté de l'aide du socle
- Fichiers et symboles : A = `CasaEngine.Editor/Runtime/PreviewWorldLightRig.cs` `CreateOrientationFromForward` ; B = `CasaEngine.Demos/DemoSceneLightRig.cs` `CreateOrientationFromForward` (et quatre autres copies de démo, S33-X1) ; C = `CasaEngine/Core/Math/Extensions/Geometry3D.cs` `TryGetRotationBetween`
- Systèmes et audits : A n'est rattaché à aucun système par `retrodoc-audit-systems.md` (fichier de `CasaEngine.Editor/Runtime/`, appelé par des aperçus de S02, S12, S13, S14, S19 et S31) ; B relève de S33 (`retrodoc-review-demos-and-samples.md`, X1) ; C de S27 (`retrodoc-review-core-utilities.md`, X5)
- Preuve : A `PreviewWorldLightRig.cs:123-140` ; B `DemoSceneLightRig.cs:64-87` ; C `Geometry3D.cs:92-133` ; tous `Vector3.Cross(…)` puis `Quaternion.CreateFromAxisAngle(axis, MathF.Acos(dot))`, identité près de `dot = 1`, demi-tour près de `dot = -1`
- Ce qu'ils font en commun : la rotation qui amène `Vector3.Forward` sur une direction donnée
- Différences : A ne teste pas un vecteur nul avant `Normalize`, B le fait (`LengthSquared() <= 0.0001f`) ; A et B prennent `Vector3.Up` comme axe du demi-tour, C le calcule par `Cross(from, Vector3.Up)`, avec un repli sur `Right` ; les seuils diffèrent (`0.9999f` contre `MathUtils.Epsilon`)
- Qui appelle A : `PreviewWorldLightRig.cs:53, 112` ; `AddDefaultLights` est appelé par `AnimationClipPreviewPanel.cs:558`, `EntityAssetEditorPanel.cs:307`, `ModelPreviewViewport.cs:225`, `MaterialPreviewViewport.cs:121`, `ParticlePreviewViewport.cs:359`, `ParticleSceneThumbnailRenderer.cs:245`. Qui appelle B : `DemoSceneLightRig.AddDirectionalLight`. Qui appelle C : aucun appelant dans `CasaEngine/`, `CasaEngine.Editor/`, `CasaEngine.Demos/` (`rg "TryGetRotationBetween"`)
- Systèmes qui en dépendent : tous les aperçus 3D de l'éditeur, les démos, S27
- Piste : C est la version la plus robuste (S27-X5) et n'a pas d'appelant ; A et les cinq copies de S33 pourraient l'appeler, sur décision de l'auteur.

### T7 — Scène d'aperçu des particules écrite deux fois : panneau et vignette
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs` `EnsurePreviewSceneCreated`, `HasLoopingEmitter` ; B = `CasaEngine.Editor/ContentBrowser/Services/ParticleSceneThumbnailRenderer.cs` `EnsurePreviewSceneCreated`, `HasLoopingEmitter`
- Systèmes et audits : A relève de S19 (`retrodoc-review-particles.md`), B de S31 (`retrodoc-review-content-browser.md`)
- Preuve : A `ParticlePreviewViewport.cs:350-377` et `575-586` ; B `ParticleSceneThumbnailRenderer.cs:236-263` et `383-394` ; même `_previewWorldDriver.Rebuild(world => { PreviewWorldLightRig.AddDefaultLights(world); … new ParticleSystemComponent { PlayOnStart = false, … SimulateInEditor = true, … ColorTint = Color.White } … })`, même boucle `if (particleAsset.Emitters[emitterIndex].Looping) return true;`
- Ce qu'ils font en commun : bâtir le monde d'aperçu d'un `.particle` (lumières, une entité, un `ParticleSystemComponent` racine) et dire si un émetteur boucle
- Différences : le nom de l'entité ; A prend `Looping` et `SimulationSpeed` de ses réglages, B force `Looping = true` et `SimulationSpeed = 1.0f` ; A appelle `ResetPreviewTransform()` après la construction
- Qui appelle A : `ParticlePreviewViewport.cs:204` pour `HasLoopingEmitter` (`rg`). Qui appelle B : `ParticleSceneThumbnailRenderer.cs:175` et `EnsureRenderViewCreated` (`rg`)
- Systèmes qui en dépendent : S19 (document de particule), S31 (vignettes)
- Piste : c'est le pendant pour les particules de S15-X6 (sprites) ; un constructeur de scène d'aperçu partagé par type servirait aux deux couples (R9).

### T8 — Analyse d'une couleur « r, g, b[, a] » tapée dans l'éditeur, écrite trois fois
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` `TryParseColor` ; B = `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs` `TryParseColor` ; C = `CasaEngine.EditorServices/Cutscenes/CutsceneActionProperty.cs` `TryParseColor`
- Systèmes et audits : A relève de S12 (`retrodoc-review-materials-and-shaders.md`), B de S19 (`retrodoc-review-particles.md`), C de S22 (`retrodoc-review-cutscenes.md`)
- Preuve : A `MaterialAssetInspectorPanel.cs:863-884` (`value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)`, `tokens.Length is not 3 and not 4`, `byte.TryParse(…, NumberStyles.Integer, CultureInfo.InvariantCulture, …)`) ; B `ParticleAssetInspectorPanel.cs:1425-1450` (même découpage, même contrôle, `stackalloc byte[4]`) ; C `CutsceneActionProperty.cs:353-376` (`trimmed.Split(',')`, `parts.Length is 3 or 4`, `TryParseChannel`)
- Ce qu'ils font en commun : lire 3 ou 4 octets séparés par des virgules, alpha 255 par défaut
- Différences : A ne rend pas de message, B et C en rendent un, avec deux formulations ; A et B retirent les entrées vides (`RemoveEmptyEntries`), C non (« 1,,2,3 » est refusé par C, accepté par A et B comme trois canaux) ; l'écriture inverse est dans `GameEditor.FormatColor` (`GameEditor.cs:11778-11779`, `"{R},{G},{B},{A}"`) et `CutsceneReadOnlyDocumentBuilder.FormatColor` (`:234-238`, avec des espaces)
- Qui appelle A : `MaterialAssetInspectorPanel.cs:792`. Qui appelle B : `ParticleAssetInspectorPanel.cs:1391, 1530`. Qui appelle C : `CutsceneActionProperty.cs:310` (`rg`)
- Systèmes qui en dépendent : S12, S19, S22, et S32 par les commandes `material.set` et `particle.set` (S32-C2 relève les contrôles de valeurs, pas ce doublon)
- Piste : un analyseur partagé dans `CasaEngine.EditorServices`, avec une seule règle sur les entrées vides, à trancher par l'auteur.

### T9 — Échappement du balisage MGUI : quinze copies et quatre règles
- Fichiers et symboles : A = `EscapeMarkup` avec `Replace("[", "\\[").Replace("]", "\\]")` dans `AnimationClipPreviewPanel`, `AudioMixerPanel`, `EditorPreferencesPanel`, `MaterialAssetInspectorPanel`, `ParticlePreviewViewport`, `ParticleAssetInspectorPanel`, `UIScreenToolboxPanel`, `UIScreenHierarchyPanel`, `UIScreenPreviewPanel` ; B = `EscapeMarkup` avec `Replace("[", "[[").Replace("]", "]]")` dans `CutsceneAssetInspectorPanel`, `MaterialHierarchyPanel`, `TileMapHierarchyPanel`, `TileMapEditorPanel` ; C = `EntityDetailsPanel.EscapeMarkup`, `Replace("[", "[[")` seulement ; D = `Animation2dAssetInspectorPanel.EscapeMarkup`, `Replace("[", "[[]").Replace("]", "[]]")`
- Systèmes et audits : A relève de S14 (`retrodoc-review-skeletal-animation.md`), S20 (`retrodoc-review-audio.md`), S28 (`retrodoc-review-editor-shell.md`), S12, S19 (`retrodoc-review-particles.md`) et S24 (`retrodoc-review-ui-screens.md`) ; B de S22 (`retrodoc-review-cutscenes.md`), S12 (`retrodoc-review-materials-and-shaders.md`) et S17 (`retrodoc-review-tilemaps.md`) ; C de S29 (`retrodoc-review-world-editing.md`) ; D de S16 (`retrodoc-review-animation2d.md`)
- Preuve : `AnimationClipPreviewPanel.cs:984-985`, `MaterialAssetInspectorPanel.cs:993-994`, `UIScreenPreviewPanel.cs:1011-1014` (A) ; `CutsceneAssetInspectorPanel.cs:2575-2580`, `TileMapEditorPanel.cs:1022-1027` (B) ; `EntityDetailsPanel.cs:1568-1571` (C) ; `Animation2dAssetInspectorPanel.cs:4159-4164` (D)
- Ce qu'ils font en commun : protéger un texte affiché dans un `MGTextBlock` contre l'interprétation des crochets
- Différences : quatre syntaxes d'échappement pour le même analyseur de MGUI. Au moins trois sont fausses pour lui, et je ne sais pas lesquelles : je n'ai pas lu la grammaire de MGUI (sous-module hors périmètre ; ses tests `MGUI.Tests/Text/FormattedText*` n'ont pas été ouverts au-delà d'une recherche). `MaterialAssetInspectorPanel` (A) et `MaterialHierarchyPanel` (B) sont dans le même système et n'échappent pas de la même façon. S29 cite la règle C (`retrodoc-review-world-editing.md:212`) sans la comparer.
- Qui appelle : de 2 à 13 appels par fichier (`rg -c "EscapeMarkup("`), pour des noms d'asset, d'entité, de piste ou des messages
- Systèmes qui en dépendent : S12, S14, S16, S17, S19, S20, S22, S24, S28, S29
- Piste : vérifier dans MGUI la syntaxe d'échappement réelle, puis une seule aide partagée ; c'est sans doute le doublon le plus utile à traiter, car il cache peut-être des affichages faux. La décision reste à l'auteur.

### T10 — Chemin relatif au projet calculé deux fois à l'identique
- Fichiers et symboles : A = `CasaEngine.EditorServices/EditorAssetImportService.cs` `GetRelativeProjectPath` ; B = `CasaEngine.Editor/ContentBrowser/Services/FileOperationService.cs` `GetRelativeProjectPath`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S31 (`retrodoc-review-content-browser.md`)
- Preuve : A `EditorAssetImportService.cs:1147-1155`, B `FileOperationService.cs:1014-1022` ; même texte : `throw new InvalidOperationException("Project path is not configured.");` puis `return Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);`
- Ce qu'ils font en commun : tout
- Différences : aucune relevée. D'autres endroits font `Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath)` en ligne, sans le contrôle (`SoundAssetInspectorPanel.cs:139`, `MaterialAssetInspectorPanel.cs:840`)
- Qui appelle A : `EditorAssetImportService.cs:103, 196, 206, 523, 539, 563, 577, 603, 762, 963, 1006`. Qui appelle B : `FileOperationService.cs:1193` (`rg`)
- Systèmes qui en dépendent : S09 (import), S31 (catalogue après opération de fichier)
- Piste : une aide unique côté `EditorServices`, avec T11 ; bas risque.

### T11 — Double recherche dans le catalogue par nom de fichier, recopiée dans une quinzaine de fichiers
- Fichiers et symboles : A = `CasaEngine.Editor/GameEditor.cs` (18 occurrences, dont `TryResolveProjectAsset…` lignes 11240-11252 et `NormalizeAssetPath` 11265-11269) ; B = `CasaEngine.Editor/Controls/AudioMixerPanel.cs` `TryLoadAsset` ; C = `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` `TryLoadMaterialAsset` ; D = `CasaEngine.Editor/Remote/EditorRemoteAssets.cs` ; contre `CasaEngine/Framework/Assets/AssetCatalog.cs` `GetByFileName`
- Systèmes et audits : A relève de S28 (`retrodoc-review-editor-shell.md`), B de S20 (`retrodoc-review-audio.md`), C de S12 (`retrodoc-review-materials-and-shaders.md`), D de S32 (`retrodoc-review-remote-control-and-automation.md`), le catalogue de S09 (`retrodoc-review-assets.md`)
- Preuve : `AssetCatalog.cs:11` (`new Dictionary<string, AssetInfo>()`, comparateur par défaut, donc exact et sensible à la casse) et `:44-48` ; A `GameEditor.cs:11240-11241` `AssetCatalog.GetByFileName(relativePath) ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))` ; B `AudioMixerPanel.cs:193-194` ; C `MaterialAssetInspectorPanel.cs:842-843`, même texte ; D `EditorRemoteAssets.cs:61` `GetByFileName(relative) ?? AssetCatalog.GetByFileName(relative.Replace('/', '\\'))`
- Ce qu'ils font en commun : retrouver l'entrée d'un fichier en essayant les deux séparateurs, parce que la clé du catalogue est exacte
- Différences : D remplace `/` par `\`, les autres font l'inverse (séparateur natif vers `/`) ; sous Windows, D et les autres ne se rattrapent donc pas sur les mêmes cas. A, `EntitiesPanel` et `WorldViewportPanel` ajoutent une troisième passe sur tout le catalogue (`OrdinalIgnoreCase`). `rg -c` compte la double recherche dans `GameEditor.cs` (18), `ParticleAssetInspectorPanel.cs` (4), `SpriteAssetInspectorPanel.cs` (4), `WorldViewportPanel.cs` (4), `FileOperationService.cs`, `Animation2dAssetInspectorPanel.cs`, `AssetPreviewPanel.cs`, `AudioMixerPanel.cs`, `CutsceneAssetInspectorPanel.cs`, `EntitiesPanel.cs`, `EntityAssetEditorPanel.cs`, `MaterialAssetInspectorPanel.cs`, `SoundAssetInspectorPanel.cs`, `GameEditor.Remote.cs` (2 chacun), `EditorAssetImportService.cs`, `EditorRemoteAssets.cs` (1)
- Qui appelle : chaque ouverture de document, dépôt, vignette et commande distante (`rg "GetByFileName("`)
- Systèmes qui en dépendent : S02, S12, S15, S16, S19, S20, S22, S28, S29, S31, S32, S09
- Piste : une recherche normalisée dans `AssetCatalog` rendrait les replis inutiles. S29-X6 et S31-C1 n'en voient qu'une partie. C'est un changement de comportement du runtime (S09), à décider par l'auteur.

### T12 — Parcours récursif des entités et des composants, recopié entre le moteur, l'éditeur et le pilotage
- Fichiers et symboles : A = `CasaEngine/Framework/Application/CasaEngineGame.cs` `EnumerateEntities` ; B = `CasaEngine.Editor/GameEditor.cs` `EnumerateEntities`, `EnumerateComponents`, `EnumerateSceneComponents` ; C = `CasaEngine.Editor/Controls/EntitiesPanel.cs` `EnumerateEntities` ; D = `CasaEngine.Editor/Remote/EditorRemoteWorldModel.cs` `EnumerateEntities`, `EnumerateComponents`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S28 (`retrodoc-review-editor-shell.md`), C de S29 (`retrodoc-review-world-editing.md`), D de S32 (`retrodoc-review-remote-control-and-automation.md`)
- Preuve : A `CasaEngineGame.cs:1474-1484` et B `GameEditor.cs:11803-11813`, même texte (`yield return entity; foreach (var child in EnumerateEntities(entity.Children))`) ; C `EntitiesPanel.cs:770-779`, même corps ; D `EditorRemoteWorldModel.cs:19-31`, racines `root.Parent == null` et `HashSet<Entity> visited` ; composants : B `GameEditor.cs:11816-11848` contre D `EditorRemoteWorldModel.cs:48-71`
- Ce qu'ils font en commun : énumérer une entité et tous ses descendants ; énumérer l'arbre de scène de la racine puis la liste des composants
- Différences : D se protège des cycles et part des seules racines ; pour une `SceneComponent` de la liste, B rend la composante puis ses enfants par `SelectMany` (LINQ), D passe par `EnumerateSceneTree`. Je n'ai pas vérifié si les deux ordres coïncident. Le monde (S02) n'expose pas ce parcours : S03-X1 note déjà qu'il n'a pas de recherche par nom.
- Qui appelle A : `CasaEngineGame.cs:1170, 1318, 1380` (parcours de rechargement de S01-X1). Qui appelle B : `GameEditor.cs:11330, 11350-11351` (automation). Qui appelle C : `EntitiesPanel.cs:754, 926`. Qui appelle D : `EditorRemoteWorldModel.cs:36, 76, 105`, `EditorRemoteReadCommands.cs:37, 55`, `EditorRemoteEntityAssetCommands.cs:68` (`rg`)
- Systèmes qui en dépendent : S01, S02, S28, S29, S32
- Piste : un parcours exposé par `World` ou `Entity`, sans allocation pour les chemins chauds de S01 (AGENTS.md §9.3) ; à trancher par l'auteur.

### T13 — Lecture d'une dimension de résolution virtuelle, copiée du projet vers le monde
- Fichiers et symboles : A = `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs` `ReadPositiveDimension` ; B = `CasaEngine/Framework/Scene/World/WorldVirtualResolutionReader.cs` `ReadPositiveDimension`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S02 (`retrodoc-review-world-and-entities.md`)
- Preuve : A `ProjectSettingsHelper.cs:115-126`, B `WorldVirtualResolutionReader.cs:67-78` ; même test `token is JValue { Type: JTokenType.Integer, Value: int or long } ? token.Value<long>() : null` puis `value is not (> 0 and <= int.MaxValue)` ; B le dit : « Same rule as the project setting » (ligne 69)
- Ce qu'ils font en commun : tout, sauf le message
- Différences : le message d'erreur (B nomme le monde)
- Qui appelle A : `ProjectSettingsHelper.cs:84-85`. Qui appelle B : `WorldVirtualResolutionReader.cs:48-49`, appelé par `World.cs:1484` (`rg`)
- Systèmes qui en dépendent : S01, S02, S03 (résolution virtuelle)
- Piste : une aide commune qui prend le contexte du message ; copie déclarée, bas risque.

### T14 — Résolution de conception de l'UI calculée deux fois, avec un garde de plus côté éditeur
- Fichiers et symboles : A = `CasaEngine/Framework/Application/GameManager.cs` `DesignResolutionOf` ; B = `CasaEngine.EditorServices/ScreenEditor/Preview/UIScreenPreviewLayout.cs` `DesignResolutionOf`
- Systèmes et audits : A relève de S01 (`retrodoc-review-application-and-game-loop.md`), B de S24 (`retrodoc-review-ui-screens.md`, éditeur d'écrans)
- Preuve : A `GameManager.cs:481-482` `virtualResolution is { ScaleUI: true } ? new Point(virtualResolution.Width, virtualResolution.Height) : null` ; B `UIScreenPreviewLayout.cs:67-70` `virtualResolution is { ScaleUI: true, Width: > 0, Height: > 0 } ? …`
- Ce qu'ils font en commun : la taille de conception de l'UI quand `ScaleUI` est actif
- Différences : B refuse une largeur ou une hauteur nulle, A la rend telle quelle ; l'aperçu de l'éditeur et le jeu peuvent donc diverger pour une résolution `0 x 0` avec `ScaleUI`. Je n'ai pas vérifié si le chargement des réglages laisse passer un zéro : T13 refuse un zéro à la lecture du JSON, mais pas forcément pour une valeur posée par code.
- Qui appelle A : `GameManager.cs:459`. Qui appelle B : `UIScreenPreviewLayout.cs:47` (`rg`)
- Systèmes qui en dépendent : S01, S24
- Piste : l'éditeur peut appeler A (`internal`, il faudrait l'exposer) pour que l'aperçu suive le jeu ; la décision reste à l'auteur.

### T15 — Découverte des types de composants refaite par l'éditeur à côté d'`ElementFactory`
- Fichiers et symboles : A = `CasaEngine/Framework/Assets/ElementFactory.cs` `BuildDerivedTypes`, `GetLoadableTypes`, `GetDerivedTypesFrom<T>` ; B = `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` `CreateComponentTypeLookup`, `GetLoadableTypes`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S29 (`retrodoc-review-world-editing.md`)
- Preuve : A `ElementFactory.cs:422-440`, `catch (ReflectionTypeLoadException exception) { return exception.Types.Where(type => type != null)!; }` ; B `EditorWorldOperations.cs:537-566`, `AppDomain.CurrentDomain.GetAssemblies().SelectMany(GetLoadableTypes)…`, même `catch` ; ce sont les deux seuls `catch (ReflectionTypeLoadException` du dépôt hors tests (`rg`)
- Ce qu'ils font en commun : lister les classes concrètes, non génériques, dérivées d'un type, en tolérant les assemblys à dépendances manquantes
- Différences : A parcourt `GetCandidateAssemblies()` et garde un cache que `InvalidateCaches` vide (`ElementFactory.cs:406-407`) ; B parcourt tout l'`AppDomain` et fige le résultat dans un `Lazy` (`EditorWorldOperations.cs:37`). `EntityDetailsPanel.BuildAddableComponentTypes` passe par A (`EntityDetailsPanel.cs:1526`). C'est la cause de la divergence que S29-X1 décrit : S29 compare A' (le panneau) et B, sans remonter à `ElementFactory`.
- Qui appelle A : `EntityDetailsPanel.cs:1526` (`GetDerivedTypesFrom<EntityComponent>`), et les résolutions de type d'`ElementFactory`. Qui appelle B : `EditorWorldOperations.ComponentTypes` (`:44`) (`rg`)
- Systèmes qui en dépendent : S09, S29, S32 (commandes `component.add`), S07 (rechargement des scripts)
- Piste : B sur `ElementFactory.GetDerivedTypesFrom<EntityComponent>()`, qui suit déjà l'invalidation ; prolonge S29-X1.

### T16 — Voile d'écran dessiné deux fois : le jeu et l'aperçu de cutscene
- Fichiers et symboles : A = `CasaEngine/Framework/Application/Components/ScreenEffectComponent.cs` `SubmitOverlay`, `GetOrCreatePixelTexture` ; B = `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs` `Draw`
- Systèmes et audits : A relève de S18 (`retrodoc-review-backdrop-layers-and-screen-effects.md`), B de S22 (`retrodoc-review-cutscenes.md`)
- Preuve : A `ScreenEffectComponent.cs:313-354`, `Service.GetCoveredArea(…)`, `new Color(Service.R, Service.G, Service.B, Service.A)`, `renderer.DrawSprite(…, Service.Blend, ignoresDepth: true)` ; B `CutsceneScreenFadeOverlay.cs:93-130`, `_effect.GetCoveredArea(viewport.Width, viewport.Height, …)`, pixel blanc créé ligne 112, `GetBlendState(_effect.Blend)`, `new Color(_effect.R, _effect.G, _effect.B, _effect.A)`
- Ce qu'ils font en commun : dessiner le voile d'un `ScreenEffectService` (zone couverte, couleur, mode de fusion) avec un pixel blanc étiré
- Différences : voulue et écrite (`CutsceneScreenFadeOverlay.cs:15-20`, « the preview camera is not a 2D camera, so the formula of the game does not apply ») : A passe par la file triée du `SpriteRendererComponent` en coordonnées monde 2D, B par un `SpriteBatch` en coordonnées écran sous `GraphicsStateGuard` ; B ne gère ni `OverlayPicture` ni le ciseau
- Qui appelle A : `ScreenEffectComponent.cs:126, 198`. Qui appelle B : la vue de l'aperçu, en overlay post-UI (`CutsceneAssetInspectorPanel.cs:1382`) (`rg`)
- Systèmes qui en dépendent : S18, S22, S30 (Play)
- Piste : séparer le calcul du voile (zone, couleur, fusion) de sa mise en file permettrait de n'avoir qu'une règle ; une image de voile (`OverlayPicture`) ne se verrait pas dans l'aperçu, à signaler à l'auteur.

### T17 — Listes d'extensions d'image divergentes entre le chargeur et l'éditeur
- Fichiers et symboles : A = `CasaEngine/Framework/Assets/Loaders/Texture2DLoader.cs` `_extensionSupported` ; B = `CasaEngine.Editor/ContentBrowser/Models/ContentItem.cs` `ExtensionMap` ; C = `CasaEngine.EditorServices/AssetPreview/AssetPreviewClassifier.cs` `Classify`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B de S31 (`retrodoc-review-content-browser.md`), C n'est rattaché à aucun système (`retrodoc-audit-systems.md:1209`)
- Preuve : A `Texture2DLoader.cs:8` `{ ".png", ".gif", ".jpg", ".jpeg", ".bmp", ".tga" }` ; B `ContentItem.cs:205-212` `.png .jpg .jpeg .bmp .tga .dds` en `ContentItemType.Texture` ; C `AssetPreviewClassifier.cs:69-77` `.png .jpg .jpeg .bmp .gif .tga` en image, `.dds` en cube
- Ce qu'ils font en commun : dire quels fichiers sont des images
- Différences : `.gif` est une texture pour A et C, pas pour B ; `.dds` est une texture pour B, un cube pour C (et pour `TextureCubeLoader`, d'après `retrodoc-audit-systems.md:288`), et n'est pas lu par A. `ThumbnailCache.IsGdiDecodableImage` (`ThumbnailCache.cs:251-258`) restreint à `.png .jpg .jpeg .bmp`, avec sa raison écrite (« GDI+ cannot decode .tga or .dds »).
- Qui appelle A : `Texture2DLoader.IsFileSupported` (`:32`). Qui appelle B : `ContentItem` (`:267`). Qui appelle C : `AssetPreviewReader.cs:34` (`rg`)
- Systèmes qui en dépendent : S09, S31, l'aperçu d'assets
- Piste : une liste exposée par le chargeur, lue par l'éditeur ; il faut d'abord confirmer que `Texture2D.FromStream` décode `.gif` et `.tga` (non vérifié ici).

### T18 — Description d'une entité et d'un composant pour les traces, recopiée dans trois panneaux
- Fichiers et symboles : A = `CasaEngine.Editor/GameEditor.cs` `DescribeEntity`, `DescribeComponent` ; B = `CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs` `DescribeEntity`, `DescribeComponent` ; C = `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` `DescribeEntity`, `DescribeComponent`
- Systèmes et audits : A relève de S28 (`retrodoc-review-editor-shell.md`), B de S02 (`retrodoc-review-world-and-entities.md`, qui couvre l'asset d'entité), C de S29 (`retrodoc-review-world-editing.md`)
- Preuve : A `GameEditor.cs:11879-11894` et B `EntityAssetEditorPanel.cs:456-471`, même texte (`entity == null ? "<null>" : $"'{entity.Name}'"`, `$"'{component.GetType().Name}' owner={DescribeEntity(component.Owner)}"`) ; C `EntityDetailsPanel.cs:1573-1595`, `$"'{GetComponentLabel(component)}' owner=…"`
- Ce qu'ils font en commun : formater une entité et un composant pour un message de trace
- Différences : C nomme le composant par `GetComponentLabel` ; `EditorRemoteWorldModel.DescribeEntity` (`:102`) est un homonyme qui construit un résumé de protocole, sans rapport
- Qui appelle : les traces de chaque fichier (`rg`, non détaillé)
- Systèmes qui en dépendent : S02, S28, S29
- Piste : doublon de diagnostic, bas risque ; à garder tel quel ou à partager selon l'auteur.

### T19 — Copie des propriétés personnalisées Tiled écrite deux fois
- Fichiers et symboles : A = `CasaEngine.EditorServices/Tiled/TiledMapImporter.cs` `CopyCustomProperties` ; B = `CasaEngine.EditorServices/EditorAssetImportService.cs` `CopyCustomProperties`
- Systèmes et audits : A relève de S17 (`retrodoc-review-tilemaps.md`), B de S09 (`retrodoc-review-assets.md`)
- Preuve : A `TiledMapImporter.cs:726-732`, B `EditorAssetImportService.cs:368-374` ; même boucle `destination[customProperty.Key] = customProperty.Value;`
- Ce qu'ils font en commun : tout
- Différences : aucune relevée
- Qui appelle A : `TiledMapImporter.cs:79, 175`. Qui appelle B : `EditorAssetImportService.cs:297, 319, 331, 342, 357` (`rg`)
- Systèmes qui en dépendent : S17, S09 (import d'une carte Tiled)
- Piste : quatre lignes, bas risque ; à garder tel quel si l'auteur le préfère.

### 2.2 Candidats

### TC1 — Arbre de la Hierarchy du monde et arbre de la Hierarchy d'écran
- Fichiers et symboles : A = `CasaEngine.Editor/Controls/EntitiesPanel.cs` `_itemToEntity`, `_entityToItem`, `BuildTreeItem`, `BuildEntityHeader` ; B = `CasaEngine.Editor/Controls/UIScreenHierarchyPanel.cs` `_itemToNode`, `_nodeToItem`, `BuildTreeItem`, `BuildNodeHeader`
- Systèmes et audits : A relève de S29 (`retrodoc-review-world-editing.md`), B de S24 (`retrodoc-review-ui-screens.md`)
- Preuve : A `EntitiesPanel.cs:34-41, 71` ; B `UIScreenHierarchyPanel.cs:27, 41-42, 92, 307, 329`
- Ce qu'ils font en commun : un `MGTreeView` avec deux dictionnaires élément ↔ objet et un constructeur d'élément et d'en-tête
- Différences : les objets (entités contre `DocumentNodeId`) ; non comparé au-delà des déclarations
- Qui appelle A : le shell de l'éditeur. Qui appelle B : l'éditeur d'écrans (non vérifié)
- Systèmes qui en dépendent : S29, S24, et S02 par `EntityAssetHierarchyPanel` (R16)
- Ce qui manque pour conclure : lire les deux `BuildTreeItem`, la mémoire des nœuds dépliés et le dépôt. `MaterialHierarchyPanel` (89 lignes) et `TileMapHierarchyPanel` (151 lignes) ne déclarent pas de `MGTreeView` et sont écartés. Ce sont les « cinq panneaux de hiérarchie » de `retrodoc-audit.md` §8.
- Piste : un constructeur d'arbre générique n'est utile que si les corps se recouvrent ; à trancher après lecture.

### TC2 — Deux listes des types de propriétés pris en charge
- Fichiers et symboles : A = `CasaEngine/Core/Serialization/SerializedProperties.cs` `IsSupportedType` ; B = `CasaEngine.Editor/Runtime/EditorPropertyRules.cs` `IsSupportedType`
- Systèmes et audits : A relève de S09 (`retrodoc-review-assets.md`), B n'est rattaché à aucun système ; il sert l'Inspector de S29 (`EditorInspectorOptions.cs:54`) et le pilotage de S32 (`EditorRemoteWorldModel.cs:127` par `GetEditableProperties`) ; S03 le cite (`retrodoc-review-cameras-and-views.md`)
- Preuve : A `SerializedProperties.cs:43-47` (bool, int, float, double, string, Guid, enum, Vector2, Vector3, Vector4, Quaternion, Color) ; B `EditorPropertyRules.cs:37-49` (string, bool, int, float, double, Vector3, Color, Guid, enum, avec `Nullable.GetUnderlyingType`)
- Ce qu'ils font en commun : une liste blanche de types de propriété
- Différences : B n'a pas `Vector2`, `Vector4`, `Quaternion` ; B accepte les types nullables, A non
- Qui appelle A : `SerializedProperties` et `SerializedPropertyAttribute` (doc, ligne 8). Qui appelle B : `EditorInspectorOptions.cs:54` (`rg`)
- Systèmes qui en dépendent : S09, S29, S32
- Ce qui manque pour conclure : savoir si une propriété `[SerializedProperty]` de type `Vector2` doit être éditable dans l'Inspector. Les deux listes servent deux usages, sérialisation et édition, et l'écart peut être voulu.
- Piste : question à l'auteur avant toute fusion.

### TC3 — Construction d'une piste d'animation par clés, en deux exemplaires
- Fichiers et symboles : A = `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` `CreateVector3Track`, `CreateQuaternionTrack` ; B = `CasaEngine/Framework/Assets/Animations/AnimationAssetDataConverter.cs` `CreateVector3Track`, `CreateQuaternionTrack`
- Systèmes et audits : A relève de S13 (`retrodoc-review-models.md`), B de S14 (`retrodoc-review-skeletal-animation.md`)
- Preuve : A `RiggedModel.cs:1002-1036` (`List<double> times`, `List<Vector3> values`, `Math.Min` des deux comptes) ; B `AnimationAssetDataConverter.cs:167-199` (`IReadOnlyList<Vector3AnimationKeyframeAsset>`)
- Ce qu'ils font en commun : un tableau d'`AnimationKeyframe<T>` puis `new Vector3AnimationTrack(…)` / `QuaternionAnimationTrack(…)`, `null` si vide
- Différences : les entrées (deux listes parallèles contre une liste d'assets) ; A tronque au plus court
- Qui appelle A : `RiggedModel.BuildAnimationClip` (967-1036, d'après S13-C2). Qui appelle B : le convertisseur d'asset (non relu)
- Systèmes qui en dépendent : S13, S14
- Ce qui manque pour conclure : c'est un doublon de forme, pas de code ; il ne vaut d'être traité qu'avec R15 (chemin hérité de `RiggedModel`).
- Piste : à laisser avec R15.

### 2.3 Doublon interne à un système, absent de son audit
- S12 : `CompiledEffectCacheFile` (`CasaEngine/Framework/Assets/Loaders/CompiledEffectCacheFile.cs:18-20, 33-40, 144-148`) recopie les constantes `.cache`, `effects`, `.cfx`, `GetCachePath` et `HashFile` de `ProjectEffectCache` (`CasaEngine.Shaders/ProjectEffectCache.cs:24-26, 37-46, 239-243`). La copie est voulue (le runtime ne référence pas `CasaEngine.Shaders`, et un test d'aller-retour est annoncé ligne 14), mais elle manque à la partie 3 de `retrodoc-review-materials-and-shaders.md`, qui revendique le fichier (ligne 302).

## 3. Table de couverture du code par les revues

- Unité de compte : fichier de code suivi par git (`git ls-files`, extensions `.cs`, `.fx`, `.fxh`, `.py`, `.sh`) dans les douze dossiers demandés. Sous-modules `MGUI/`, `NvgSharp/` et `CasaEngine.Tests/` exclus. Les fichiers suivis non-code (`.csproj`, `.xaml`, `.json`, `.mgcb`, assets) ne sont pas comptés (voir partie 8).
- Méthode : pour chaque fichier, recherche de son nom dans `perimeters.md` (nom de fichier entier, puis nom de type), rattachement de la mention à la sous-partie de l'audit (« Lu en entier », « Lu en partie », « Non lu », partie 5, partie 6), puis relecture à la main des cas ambigus et des phrases qui couvrent un dossier entier (« les 21 fichiers », « les 52 fichiers directs », « 55 fichiers », « 51 fichiers, tous lus en entier sauf… »). Les homonymes (`Program.cs`, `Plugin.cs`, `GlobalUsings.NamespaceCleanup.cs`, `InternalsVisibleTo.Tests.cs`, `Controller.cs`, `AIController.cs`) sont départagés par le chemin cité.

Légende des états :
- `lu` : un audit le dit lu en entier (fichier nommé, ou dossier dit lu en entier).
- `lu en partie` : un audit le dit lu par extraits (lignes, en-tête, déclarations, signatures). Sous-cas noté `rg` : un audit dit ne l'avoir vu que par une recherche `rg` (motifs, techniques, lignes trouvées).
- `non couvert (b)` : cité seulement comme « non lu », « non ouvert », « pas lu » ou « laissé à un autre système ».
- `non couvert (a)` : jamais cité par aucun audit.

Colonnes : dossier ; fichiers de code suivis ; systèmes dont l'audit le dit lu ; état ; détail. Un dossier dont tous les sous-dossiers ont le même état est donné sur une ligne.

### CasaEngine/ (1 146 fichiers de code, 1 208 fichiers suivis)

| Dossier | Fichiers | Lu par | État | Détail |
|---|---|---|---|---|
| `CasaEngine/` (racine) | 5 | aucun | non couvert (a) | `GlobalUsings.cs`, `GlobalUsings.NamespaceCleanup.cs`, `InternalsVisibleTo.AposShapes.cs`, `InternalsVisibleTo.EditorServices.cs`, `InternalsVisibleTo.Tests.cs` |
| `CasaEngine/Content/Shaders/` | 24 | S12, S11, S15, S13 | lu en partie | 10 lus (S12 : `UnlitTexture.fx`, `Macros.fxh`, `SkyCubemap.fx`, `DebugPrimitiveColor.fx`, `LegacySkyCube.fx`, `DebugSolidColor.fx`, `ColorPipeline.fxh` ; S15 : `SpriteBatch.fx`, `PsxQuad.fx`, `ScreenTexelSprite.fx`) ; 3 par extraits (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`) ; 10 en `rg` seulement (S12 : `Bloom`, `Fxaa`, `IblConvolution`, `SceneDepth`, `ShadowDepth`, `Ssao`, `TexturedPrimitive`, `Tonemap`, `Lighting.fxh`, `Pbr.fxh`) ; `Structures.fxh` non lu (S12) |
| `CasaEngine/Core/Collections/` | 5 | S27, S25 | lu en partie | `IPriorityQueue`, `UniquePriorityQueue` lus ; `PriorityQueue`, `IndexedPriorityQueue` par extraits ; `DensePool` non lu (S27) |
| `CasaEngine/Core/Design/` | 1 | S27 | lu | |
| `CasaEngine/Core/Inspection/` | 3 | S27 | lu en partie | `InspectorRangeAttribute` 1-12 ; `InspectorStepAttribute`, `InspectorAdvancedAttribute` non lus |
| `CasaEngine/Core/Logging/` | 5 | S01, S28 (`Logs.cs`) | lu | |
| `CasaEngine/Core/Math/` (racine) | 5 | S27 | lu en partie | `Size`, `Size2F` par extraits ; `DualQuaternion`, `LocalTransform`, `RectangleF` non lus |
| `CasaEngine/Core/Math/Extensions/` | 5 | S27 | lu en partie | 4 lus ; `Geometry2D` par signatures seulement |
| `CasaEngine/Core/Math/Geometry/` | 4 | S27, S05, S03 | lu en partie | `RayHelper` lu ; `LineHelper`, `BoundingBoxHelper`, `BoundingSphereExtensions` par extraits ou signatures |
| `CasaEngine/Core/Packing/` | 5 | S27 | lu en partie | 4 packers par extraits ; `OutOfSpaceException` non lu |
| `CasaEngine/Core/Randomization/`, `Text/`, `Time/` | 4 | S27, S07 (`FrameTime`) | lu | |
| `CasaEngine/Core/Serialization/` | 4 | S09, S08 | lu | |
| `CasaEngine/Engine/Environment/` | 1 | S01 | lu | |
| `CasaEngine/Engine/Geometry/` | 16 | S27 | lu en partie | `Box`, `Shape3d`, `Shape3dType`, `ShapeLoader` lus ; `Cone` 1-30 ; 11 non lus (famille `Shape2d` 7 fichiers, `Sphere`, `Capsule`, `Cylinder`, `Shape3dCompound`) |
| `CasaEngine/Engine/Input/` (avec `Providers/`, `Sequences/`) | 20 | S04 | lu | |
| `CasaEngine/Engine/Physics/` | 28 | S05 | lu | |
| `CasaEngine/Engine/Plugins/` | 3 | S01, S07 | lu | |
| `CasaEngine/Engine/Primitives/2D/` | 3 | S27 | lu en partie | `LinePrimitive` lu ; `Primitive2D` 1-40 et signatures ; `PrimitiveEffectParameterNames` non lu |
| `CasaEngine/Engine/Primitives/3D/` | 10 | S27 | lu en partie | `BoxPrimitive`, `GeometricPrimitive` par extraits ; `Cone`, `Capsule`, `Sphere` en `rg` ; `Bezier`, `Cylinder`, `Plane`, `Teapot`, `Torus` non lus |
| `CasaEngine/Framework/AI/` (racine) | 1 | S26 | lu | `AIException.cs` |
| `CasaEngine/Framework/AI/Algorithms/` `BehaviourTree/`, `FuzzyLogic/`, `Goals/`, `Probability/` | 19 | S26 | lu | |
| `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/` (et sous-dossiers) | 38 | S26 | lu en partie | 5 lus (racine) ; 5 par extraits ; 27 en `rg` seulement (`Crossover/` 5, `Mutation/` 9, `Replacement/` 5, `Scaling/` 5, `TournamentSelection`, `NewStepEventHandler`, `EvolutionObjective`) ; `Selection/SelectionMethod.cs` jamais cité |
| `CasaEngine/Framework/AI/Algorithms/NeuralNets/` | 4 | S26 | lu en partie | `NeuralNetworkLayer` 150-180, `Hopfield` 120-145 |
| `CasaEngine/Framework/AI/Algorithms/ReinforcementLearning/QLearning/` | 4 | S26 | lu en partie | `QPolicy` 1-81 |
| `CasaEngine/Framework/AI/Graphs/` | 11 | S25 | lu | |
| `CasaEngine/Framework/AI/Messaging/` | 10 | S26 | lu | |
| `CasaEngine/Framework/AI/Navigation/` (racine) | 51 | S25 | lu en partie | 50 lus ; `SteeringPerformanceDiagnostics.cs` par extraits |
| `CasaEngine/Framework/AI/Navigation/SteeringsBehaviors/`, `AI/Pathfinding/` | 24 | S25 | lu | `WidthFirstSearch` lu « par différence ligne à ligne » avec `DepthFirstSearch` |
| `CasaEngine/Framework/AI/StateMachines/` | 4 | S26 | lu | |
| `CasaEngine/Framework/Animations/` | 55 | S14 | lu | « 55 fichiers, 6 008 lignes » |
| `CasaEngine/Framework/Application/` (racine) | 21 | S01 | lu | |
| `CasaEngine/Framework/Application/Components/` | 14 | S01, S11, S13, S15, S18, S19, S20 | lu en partie | 13 lus ; `Line3dRendererComponent.cs` non lu (S01) |
| `CasaEngine/Framework/Application/Components/Physics/` | 5 | S01, S05 | lu | lu deux fois |
| `CasaEngine/Framework/Assets/` (racine), `Loaders/`, `Textures/` | 37 | S09 (+ S11, S13, S14, S19, S20, S22, S23 pour leurs chargeurs) | lu | |
| `CasaEngine/Framework/Assets/Animations/` | 25 | S14, S16, S13 | lu en partie | 23 lus ; `AnimationAuthoringJsonSerialization.cs`, `AnimationEventAssetJsonSerializer.cs` non lus (S14) |
| `CasaEngine/Framework/Assets/Fonts/` | 2 | S23 | lu | |
| `CasaEngine/Framework/Assets/Sprites/` | 6 | S15 | lu | |
| `CasaEngine/Framework/Assets/TileMap/` | 26 | S17 | lu | |
| `CasaEngine/Framework/Audio/` racine, `Backends/`, `Decoding/`, `Mixing/`, `Output/`, `Psx/` | 52 | S20 | lu | |
| `CasaEngine/Framework/Audio/Effects/` | 8 | S20 | lu en partie | `CompressorEffect` 140-187, `ReverbEffect` 1-104 |
| `CasaEngine/Framework/Audio/Output/OpenAl/` | 7 | S20 | lu en partie | `OpenAlNative.cs` en `rg` seulement |
| `CasaEngine/Framework/Audio/Software/` | 7 | S20 | lu en partie | `MixerVoice.cs` « champs, par `rg` » |
| `CasaEngine/Framework/Audio/Spatial/` | 9 | S20 | lu en partie | `AudioDistanceModel`, `AudioSpatialMode`, `AudioParameterTarget` « non ouverts » |
| `CasaEngine/Framework/Audio/Streaming/` | 8 | S20 | lu en partie | `MusicTrackHandle` « non ouvert » |
| `CasaEngine/Framework/Common/` | 1 | S25 | lu en partie | `ObjectBase.cs:55-62` (S25) ; S27 le dit non lu |
| `CasaEngine/Framework/Configuration/` (avec `Project/`) | 4 | S01 | lu | |
| `CasaEngine/Framework/Cutscenes/` (avec `Serialization/`) | 53 | S22 | lu | « les 52 fichiers directs et `Serialization/…` » |
| `CasaEngine/Framework/Debug/` | 1 | aucun | non couvert (b) | `OctreeVisualizer.cs`, non lu (S27) |
| `CasaEngine/Framework/Dialogue/` (6 sous-dossiers) | 15 | S23 | lu | |
| `CasaEngine/Framework/Gameplay/` | 21 | S02 | lu | « les 21 fichiers (696 lignes en tout) » |
| `CasaEngine/Framework/Input/` | 18 | S04 | lu | |
| `CasaEngine/Framework/Materials/` sauf `Definitions/` | 23 | S12 | lu | |
| `CasaEngine/Framework/Materials/Definitions/` | 9 | S12 | lu en partie | `MaterialPropertyGroup`, `MaterialPropertyType`, `MaterialPropertyOption` « non ouverts » |
| `CasaEngine/Framework/Particles/` (5 sous-dossiers) | 19 | S19 | lu | |
| `CasaEngine/Framework/Physics/` (avec `Bepu/`) | 15 | S05 | lu | |
| `CasaEngine/Framework/Rendering/` (racine) | 63 | S03, S10, S11, S13, S17, S18 | lu en partie | 62 lus ; `ScreenTexelGrid.cs` non lu (S03 le laisse à S15, S15 le dit non lu) |
| `CasaEngine/Framework/Rendering/CellularLayers/`, `EffectQuads/`, `FrozenFrames/`, `ScreenEffects/`, `ScreenFeedback/`, `ScrollingLayers/` | 31 | S18 | lu | |
| `CasaEngine/Framework/Rendering/Depth/`, `Draw2D/` | 7 | S15 | lu | |
| `CasaEngine/Framework/Rendering/Draw/`, `PostProcess/`, `Shadows/` | 21 | S10 | lu | table du périmètre de S10 |
| `CasaEngine/Framework/Rendering/Environment/` | 35 | S11 (31), S10 (4) | lu | |
| `CasaEngine/Framework/Rendering/Models/` | 20 | S13 | lu | |
| `CasaEngine/Framework/Rendering/Shaders/` | 13 | S12 | lu | |
| `CasaEngine/Framework/SaveGames/` | 14 | S08 | lu | |
| `CasaEngine/Framework/Scene/Cameras/` | 2 | S03 | lu | |
| `CasaEngine/Framework/Scene/CharacterMotion/` | 9 | S06 | lu | |
| `CasaEngine/Framework/Scene/Entities/` (racine) | 6 | S02 | lu | |
| `CasaEngine/Framework/Scene/Entities/Components/` | 58 | S02, S03, S05, S06, S10, S11, S13, S15, S16, S17, S19, S20, S21, S22, S25 | lu en partie | 49 lus ; 5 par extraits (S06 : `CharacterControlMode`, `CharacterFieldMoveMode`, `MoveIntentSource`, `CharacterControllerDebugSnapshot`, `CharacterControllerInputSnapshot`) ; `LightComponent` en `rg` (S10) ; 3 non lus (`CharacterMovementState`, `RenderProjectionComponent`, `VideoPlacement`) |
| `CasaEngine/Framework/Scene/` `Regions/`, `Solids/`, `Spatial/Octree/`, `Transform/`, `WalkMeshes/`, `World/` | 20 | S02, S06 | lu | |
| `CasaEngine/Framework/Scripting/` (avec `Coroutines/`) | 15 | S07 | lu | |
| `CasaEngine/Framework/UI/` (avec `Backend/MonoGame/*`, `MGUI/`) | 48 | S24 | lu | |
| `CasaEngine/Framework/Video/` (avec `Mdec/`) | 6 | S21 | lu | |

### CasaEngine.Editor/ (258 fichiers de code, 556 fichiers suivis)

| Dossier | Fichiers | Lu par | État | Détail |
|---|---|---|---|---|
| `CasaEngine.Editor/` (racine) | 18 | S28, S32, S22, S30, et extraits de presque tous | lu en partie | 6 lus (`Program.cs`, `EditorAutomationOptions.cs`, `EditorAutomationOutcome.cs`, `GameEditor.Remote.cs`, `GameEditor.DocumentUndoSmoke.cs`, `CutsceneEditOperation.cs`) ; 2 par extraits (`GameEditor.cs`, `EditorSelection.cs`) ; 10 jamais cités |
| `CasaEngine.Editor/ContentBrowser/` (4 sous-dossiers) | 18 | S31 | lu | |
| `CasaEngine.Editor/Controls/` (racine) | 62 | S02, S09, S12, S13, S14, S15, S16, S17, S19, S20, S22, S24, S28, S29, S31 | lu en partie | 27 lus ; 14 par extraits ; 10 non lus ; 11 jamais cités |
| `CasaEngine.Editor/Controls/ComponentEditors/` | 10 | S29 | lu | |
| `CasaEngine.Editor/Controls/ContextualPanels/` | 4 | aucun | non couvert (a) | |
| `CasaEngine.Editor/Controls/Cutscenes/` | 6 | S22, S16, S28 | lu en partie | 3 par extraits, 2 en `rg`, `CutsceneTextCommitBinding.cs` jamais cité |
| `CasaEngine.Editor/Controls/Timeline/` (racine) | 15 | S28 | lu en partie | 3 lus (`TimelineModel`, `TimelineViewState`, `TimelineTickCalculator`) ; 3 par extraits (`TimelineControl`, `TimelineRuler`, `TimelineViewport`) ; 9 non lus (S28) |
| `CasaEngine.Editor/Controls/Timeline/` `Editing/`, `Menu/`, `Playback/`, `Rendering/` | 13 | aucun | non couvert (b) | S28 : « les dossiers `Editing/`, `Menu/`, `Playback/` et `Rendering/` (357 lignes) » non lus |
| `CasaEngine.Editor/Diagnostics/` | 1 | aucun | non couvert (a) | |
| `CasaEngine.Editor/Docking/`, `Log/`, `ProjectLauncher/`, `Workspaces/` | 8 | S28 (S32 pour `EditorDiagnosticsBuffer`) | lu | |
| `CasaEngine.Editor/History/` | 13 | S28 | lu | |
| `CasaEngine.Editor/Inspector/` | 13 | S29, S28 | lu en partie | 3 lus ; `EditorSliderValueEditor` 60-100 (S28) ; 9 non lus (S29) |
| `CasaEngine.Editor/PlayMode/` | 1 | S30 | lu | |
| `CasaEngine.Editor/Remote/` | 20 | S32 (+ S02, S12, S19, S20 pour leurs commandes) | lu | |
| `CasaEngine.Editor/Runtime/` (racine) | 30 | S09, S12, S15, S20, S28, S29, S02, S22, S30 | lu en partie | 11 lus ; 7 par extraits ; 2 non lus (`EditorViewportViewStateSerializer`, `HiddenEntitiesViewRules`, S29) ; 10 jamais cités |
| `CasaEngine.Editor/Runtime/DebugTools/` | 5 | S29 | lu en partie | `TransformGizmoComponent`, `GizmoTransformableAdapter` lus ; `AxisComponent`, `GridComponent` non lus (S29) ; `GridPlacement.cs` jamais cité |
| `CasaEngine.Editor/Runtime/Overlays/` | 18 | S15, S19, S22 | lu en partie | 3 lus (`EditorParticleOverlayCollector`, `EditorParticleWireOverlayRenderer`, `EditorSpriteOverlayRenderer`) ; `CutsceneScreenFadeOverlay` en `rg` ; 14 non lus (S29 : « `Runtime/Overlays/` … les collecteurs de surcouches : non lus ») |
| `CasaEngine.Editor/Runtime/Rendering/` | 1 | S29 | lu en partie | `OverlayViewPipeline.cs` 40-140 |
| `CasaEngine.Editor/Runtime/Rendering/Environment/` | 1 | aucun | non couvert (a) | `PreviewEnvironmentFactory.cs` |
| `CasaEngine.Editor/Styling/` | 1 | aucun | non couvert (a) | `EditorThemePalette.cs` |

### CasaEngine.EditorServices/ (144 fichiers de code, 145 fichiers suivis)

| Dossier | Fichiers | Lu par | État | Détail |
|---|---|---|---|---|
| `CasaEngine.EditorServices/` (racine) | 20 | S09, S29, S07, S28 | lu en partie | 12 lus (S09 : 10 sérialiseurs et services ; S29 : `EditorWorldEditingService`, `EntityWorldPlacement`) ; `EditorProjectAuthoringService` par extraits ; `EditorProjectAudioMixerSync`, `EditorProjectAudioMuteSync` non lus (S20) ; 5 jamais cités |
| `CasaEngine.EditorServices/AssetPreview/` | 6 | S23 | lu en partie | `AssetPreviewClassifier` 30-45 (S23) ; 5 non lus (S09 dit le dossier non lu ; S31 L6 : `AssetPreviewReader` non lu) |
| `CasaEngine.EditorServices/Audio/` | 6 | aucun | non couvert (b) | S20 : « `CasaEngine.EditorServices/Audio/*` (1638 lignes) » non lu |
| `CasaEngine.EditorServices/Cutscenes/` | 43 | S22 | lu en partie | 4 lus, `CutsceneLoadFidelity` 1-80, 4 en `rg`, 34 non lus (S22 : « le reste … 39 autres fichiers ») |
| `CasaEngine.EditorServices/History/` | 7 | S28 | lu en partie | 3 lus ; 4 jamais cités |
| `CasaEngine.EditorServices/Import/` | 2 | S13, S09 | lu en partie | `AssimpToGltfConverter` lu (S13) ; `RiggedModelToStaticModelConverter` 245-285 (S09) et `rg` (S13) |
| `CasaEngine.EditorServices/Materials/` | 3 | S12 | lu en partie | `MaterialDefinitionEditorRegistry` lu ; 2 descripteurs non ouverts |
| `CasaEngine.EditorServices/Particles/` | 1 | S19 | lu | |
| `CasaEngine.EditorServices/Physics/` | 2 | aucun | non couvert (b) | S05 : non lus « `CollisionTriangleMeshWriter` (EditorServices) ; l'importeur OBJ » |
| `CasaEngine.EditorServices/PlayMode/` | 6 | S30, S07 | lu | |
| `CasaEngine.EditorServices/Scaffolding/`, `Scripting/` | 5 | S07, S01 | lu | |
| `CasaEngine.EditorServices/ScreenEditor/` (13 sous-dossiers) | 40 | S24 | lu en partie | 6 lus (`Session/` 2, `AddNodeCommand`, `SetPropertyCommand`, `UICommandStack`, `UIScreenValidator`) ; 3 par extraits ; `UIScreenPreviewBuilder` en `rg` ; 16 non lus (S24) ; 14 jamais cités (`DocumentModel/` 8, `Factory/`, `Selection/`, racine 2, `Preview/` 2) |
| `CasaEngine.EditorServices/StaticModels/` | 1 | S13 | lu en partie | `StaticModelAssetDocument.cs:33-43` |
| `CasaEngine.EditorServices/Textures/` | 1 | S09 | lu | |
| `CasaEngine.EditorServices/Tiled/` | 1 | S17 | lu | |

### Autres projets

| Dossier | Fichiers | Lu par | État | Détail |
|---|---|---|---|---|
| `CasaEngine.Compiler/` (racine, `Errors/`, `Results/`) | 10 | S07 | lu | |
| `CasaEngine.Compiler/Dialogue/` | 3 | S23 | lu | |
| `CasaEngine.DotNetCompiler/` (avec `CSharp/`) | 12 | S07 | lu | |
| `CasaEngine.Shaders/` (23 fichiers suivis) | 9 | S12 | lu en partie | 7 lus ; `TargetPlatform.cs` 60-97 ; `InternalsVisibleTo.Tests.cs` non ouvert ; `mgfxc/` (11 fichiers non-code) non examiné |
| `GizmoTool/` | 9 | S29, S27, S04 | lu en partie | `TransformationEventArgs`, `ITransformable` (S29), `GizmoRay` (S27) lus ; `Gizmo.cs` par extraits ; `Geometry`, `GizmoAxis`, `GizmoMode`, `PivotType`, `TransformSpace` non ouverts (S29) |
| `Tools/` (racine, `CasaEngine.Editor.Cli/`, `.Mcp/`, `.Remote.Protocol/`) | 16 | S32, S34 | lu | |
| `CasaEngine.Demos/` (racine ; 436 fichiers suivis dans le projet) | 13 | S33 | lu | |
| `CasaEngine.Demos/Content/Shaders/` | 1 | aucun | non couvert (a) | `ScreenFeedbackProof.fx` |
| `CasaEngine.Demos/Demos/` (racine) | 58 | S33, S08, S18, S04, S14, S19, S23, S25 | lu en partie | `SaveGameDemo` lu (S08) ; 45 démos lues par leur fiche et des passages (S33) ; `AudioDemo.Stress.cs` 180-219 ; 11 fichiers d'aide jamais cités |
| `CasaEngine.Demos/Demos/DemoUI/` | 5 | S33 | lu en partie | 4 lus ; `BlendingControlsScreen.cs` non lu (S33) |
| `CasaEngine.Demos/Demos/TileMapDemo/`, `UIOverlay/` | 3 | aucun | non couvert (b) | S33 « Pas lu » |
| `Projects/CasaEngine.RPGDemo/` (10 dossiers) | 47 | S26, S05, S17, S04, S07 | lu en partie | S33 : « les 47 `.cs` … » pas lus. `Controllers/Controller.cs` lu (S26) ; 5 par extraits ; 22 en `rg` (S26 : états `Controllers/*State/*.cs`, trois contrôleurs, `ScriptEnemy`) ; 19 non lus |
| `Projects/CasaEngine.PerspectiveCameraSample/`, `CasaEngine.WalkMeshSample/` | 4 | S07 | lu en partie | `Plugin.cs` par extraits (S07) ; `PictureOffsetKeys.cs`, `WalkMeshSampleScript.cs` non lus (S33) |
| `Projects/SandBoxGame/` | 3 | S33 | lu en partie | `SandBoxGame.cs`, `Program.cs` lus ; `GlobalUsings.NamespaceCleanup.cs` jamais cité |
| `Projects/RPGDemo/Shaders/`, `Projects/SourceEffectSample/Effects/` | 5 | aucun | non couvert (a) | effets `.fx`/`.fxh` de projets d'exemple |
| `CasaEngine.AposShapes/` | 1 | aucun | non couvert (b) | S24 : « `CasaEngine.AposShapes/` (183 lignes) n'a pas été lu » |
| `CasaEngine.Launcher/` | 2 | S01, S33 | lu en partie | `Program.cs` lu ; `GlobalUsings.NamespaceCleanup.cs` jamais cité |

## 4. Code non couvert

286 fichiers : 88 jamais cités (a), 198 cités seulement comme non lus (b). Le système proposé est une proposition, d'après les noms et l'en-tête des fichiers ; aucun de ces fichiers n'a été revu ici.

### 4.1 Jamais cités dans le périmètre d'un audit (88 fichiers, 5 392 lignes)

- `CasaEngine/` racine, 5 fichiers (35 lignes) : `using` globaux et attributs `InternalsVisibleTo`. Proposition : S27 (P21 nomme les « fichiers racine du socle »).
- `CasaEngine/Framework/AI/Algorithms/EvolutionaryComputing/Selection/SelectionMethod.cs` (3 lignes, sans déclaration de type visible à l'en-tête). Proposition : S26.
- `CasaEngine.Editor/` racine, 10 fichiers (332 lignes) : `CutsceneTimelineAutomationOperations.cs` (opérations `resize` et `speed` de l'option `--cutscene-edit-ops`, ADR-0280), `EditorContextService.cs`, `EditorDocumentContext.cs`, `EditorDocumentKind.cs`, `EditorSelectionKind.cs`, `EditorSelectionState.cs` (contexte de document et état de sélection), `EditorIcons.cs` (icônes préchargées), `GlobalUsings.NamespaceCleanup.cs`, `InternalsVisibleTo.Tests.cs`, `InternalsVisibleTo.SimpleEditor.cs`. Proposition : S28 ; `CutsceneTimelineAutomationOperations` irait en S32 ou S22.
- `CasaEngine.Editor/Controls/` racine, 11 fichiers (1 118 lignes) : contrôles de saisie (`AssetSelector`, `ColorEditor`, `NumericField`, `Vector3Editor`, `Vector3ColorEditor`), boîtes de dialogue (`EditorMessageBoxQueue`, `EditorMessageBoxes`, `EditorModalDialogHelper`, ADR-0041 cité par l'en-tête), `MGElementPropertyApplier` (applique une propriété XAML à un élément vivant de l'aperçu d'écran), `PendingGameModeEdits` (modes de jeu modifiés depuis l'inspecteur du monde, ADR-0077), `WaveformEnvelopeSource` (dessin de `AudioEnvelopeControl`). Proposition : S29 pour les contrôles de saisie et `PendingGameModeEdits`, S28 pour les boîtes de dialogue, S24 pour `MGElementPropertyApplier`, S20 pour `WaveformEnvelopeSource`.
- `CasaEngine.Editor/Controls/ContextualPanels/`, 4 fichiers (181 lignes) : `ContextualToolPanelRegistry` (« Maps editor document kinds to the specialized tool panels »), hôte, définition, rôle. Proposition : S28 (P21).
- `CasaEngine.Editor/Controls/Cutscenes/CutsceneTextCommitBinding.cs` (71 lignes) : validation d'une zone de texte à Entrée ou à la perte du focus. Proposition : S22.
- `CasaEngine.Editor/Diagnostics/EditorPerformanceProbe.cs` (196 lignes). Proposition : S28 (P21).
- `CasaEngine.Editor/Styling/EditorThemePalette.cs` (48 lignes). Proposition : S28 (P21).
- `CasaEngine.Editor/Runtime/` racine, 10 fichiers (831 lignes) : caméras de l'éditeur et aperçu de la caméra sélectionnée (`EditorCameraFactory`, `EditorCameraPreviewRules`, `EditorCameraPreviewView`), `EditorPropertyRules` (propriétés modifiables, partagé avec les commandes distantes, ADR-0092), `EditorViewContext`, `EditorViewType`, `GridViewRules`, `PreviewWorldLightRig`, `ViewportForeignPressFilter`, `ViewportUpAxisResolver` (ADR-0273). Proposition : S29 (P21 range `CasaEngine.Editor/Runtime/` en S29) ; `EditorPropertyRules` touche aussi S32.
- `CasaEngine.Editor/Runtime/DebugTools/GridPlacement.cs` (32 lignes, ADR-0275) et `Runtime/Rendering/Environment/PreviewEnvironmentFactory.cs` (20 lignes). Proposition : S29 (P21).
- `CasaEngine.EditorServices/` racine, 5 fichiers (123 lignes) : `EditorComponentNames` (noms par défaut des composants ajoutés), `EditorProjectSession` (P21 le range en S28), `EntityActivationFlags` (ADR-0252), `GlobalUsings.NamespaceCleanup.cs`, `InternalsVisibleTo.Tests.cs`. Proposition : S29 pour les deux premiers types d'entité, S28 pour le reste.
- `CasaEngine.EditorServices/History/`, 4 fichiers (66 lignes) : `IEditorCommand` (« Represents a reversible editor operation »), `EditorDelegateCommand`, `EditorHistoryStackChangeKind`, `EditorHistoryStackChangedEventArgs`. Proposition : S28 (P21 ; S28 a lu les trois autres fichiers du dossier).
- `CasaEngine.EditorServices/ScreenEditor/`, 14 fichiers (1 079 lignes) : modèle de document (`DocumentModel/` 8 : `UIScreenDocument`, `UIScreenNode`, `DocumentNodeId`…), `Factory/UIScreenNodeFactory`, `Selection/UIScreenSelectionService`, `UIDesignModeContext`, `UIScreenMockDataContext`, `Preview/UIScreenPreviewFonts`, `Preview/UIScreenPreviewLayout` (ADR-0277). Proposition : S24 (P21).
- `CasaEngine.Demos/Demos/`, 11 fichiers d'aide (979 lignes) : parties `AnimationBlendDemo.Hud.cs`, `AudioDemo.Hud.cs`, `MaterialDemo.Procedural.cs` ; `AnimationHudText`, `AudioHudText` ; écrans `ColorPipelinePanelScreen`, `FrozenFrameGaugeScreen`, `ScreenFeedbackMarkerScreen`, `SplitScreenOffsetViewScreen` ; `ColorPipelineIblScene` (scène de mesure IBL) ; `SoldierLocomotionModelFactory`. Proposition : S33.
- `CasaEngine.Demos/Content/Shaders/ScreenFeedbackProof.fx` (81 lignes, ADR-0288). Proposition : S33 (sujet S18).
- `CasaEngine.Launcher/GlobalUsings.NamespaceCleanup.cs` et `Projects/SandBoxGame/GlobalUsings.NamespaceCleanup.cs`. Proposition : S33.
- `Projects/RPGDemo/Shaders/` (`axisComponent.fx`, `simple.fx`, `spritebatch.fx`, 132 lignes) et `Projects/SourceEffectSample/Effects/` (`Ripple.fx`, `Ripple.fxh`, 50 lignes ; ADR-0288 et ADR-0297 cités par l'en-tête). Proposition : S33 (sujet S12). S33 écrit seulement : « `Projects/` : aucun monde, écran ni asset ouvert ».

### 4.2 Cités seulement comme non lus (198 fichiers, 23 436 lignes)

Moteur (`CasaEngine/`, 40 fichiers) :
- `Content/Shaders/Structures.fxh` (123 lignes) : S12 « non lu ». Système : S12.
- `Core/Collections/DensePool.cs`, `Core/Inspection/InspectorStepAttribute.cs`, `InspectorAdvancedAttribute.cs`, `Core/Math/DualQuaternion.cs`, `LocalTransform.cs`, `RectangleF.cs`, `Core/Packing/OutOfSpaceException.cs` (7 fichiers) : S27 « Non lus, sauf par la recherche PSX ». Système : S27.
- `Engine/Geometry/` 11 fichiers (736 lignes : famille `Shape2d` 7, `Sphere`, `Capsule`, `Cylinder`, `Shape3dCompound`) : S27, même phrase. Système : S27, ou S05 selon la partie 5 de S27.
- `Engine/Primitives/2D/PrimitiveEffectParameterNames.cs` et `Engine/Primitives/3D/` 5 fichiers (`Bezier`, `Cylinder`, `Plane`, `Teapot`, `Torus`) : S27. Système : S27, ou S13/S10 selon la partie 5 de S27.
- `Framework/Application/Components/Line3dRendererComponent.cs` (258 lignes) : S01 « Non lus : … `Line3dRendererComponent` ». Système : S10 (P21) ; aucun audit ne s'est prononcé.
- `Framework/Assets/Animations/AnimationAuthoringJsonSerialization.cs`, `AnimationEventAssetJsonSerializer.cs` (149 lignes) : S14 « Non lus ». Système : S14 (partagé avec S16 d'après S14 et S16, partie 5).
- `Framework/Audio/Spatial/AudioDistanceModel.cs`, `AudioSpatialMode.cs`, `AudioParameterTarget.cs`, `Streaming/MusicTrackHandle.cs` : S20 « non ouverts ». Système : S20.
- `Framework/Debug/OctreeVisualizer.cs` (93 lignes) : S27 non lu. Système : S02 selon S27, partie 5.
- `Framework/Materials/Definitions/MaterialPropertyGroup.cs`, `MaterialPropertyType.cs`, `MaterialPropertyOption.cs` : S12 « Non ouverts ». Système : S12.
- `Framework/Rendering/ScreenTexelGrid.cs` (299 lignes, grille du snap texel écran, ADR-0301) : S03 « Non lus (frontière avec … S15) », S15 « Non lus : … `ScreenTexelGrid` ». Système : S15.
- `Framework/Scene/Entities/Components/CharacterMovementState.cs` (enum) : S02 « Laissé aux autres systèmes » (S06) ; S06 ne le cite pas. Système : S06.
- `Framework/Scene/Entities/Components/RenderProjectionComponent.cs` (125 lignes, point d'attache des visuels quand l'espace de rendu diffère de l'espace de simulation) : S02 « non lu », S05 « Non lus ». Système : S03 (P21) ; aucun audit ne s'est prononcé.
- `Framework/Scene/Entities/Components/VideoPlacement.cs` (enum de `VideoSpriteComponent`) : S02 le laisse à S21 ; S21 ne le cite pas. Système : S21.

Éditeur (`CasaEngine.Editor/`, 59 fichiers) :
- `Controls/` : `AudioEnvelopeControl`, `AudioLevelHistory`, `AudioMixerGestureTracker`, `SoundAssetInspectorPanel` (S20 « Non lu ») ; `CutsceneOutlinerPanel.cs`, `.Automation.cs`, `.Drag.cs` (S22 « `CutsceneOutlinerPanel*.cs` » non lu) ; `MaterialHierarchyPanel`, `MaterialInspectorView` (S12 « Non ouverts ») ; `UIScreenToolboxPanel` (S24 « Éditeur, fichiers non lus »). 10 fichiers, 2 727 lignes. Systèmes : S20, S22, S12, S24.
- `Controls/Timeline/` : 9 fichiers de la racine et 13 des sous-dossiers `Editing/`, `Menu/`, `Playback/`, `Rendering/` (22 fichiers, 1 248 lignes) : S28 partie 6. Système : S28.
- `Inspector/` 9 fichiers (1 121 lignes) : `CutsceneChoiceValueEditor`, `DocumentInspectorSettings`, `EditorAssetValueEditor`, `EditorInspectorSettings`, `EditorOptionalNumberValueEditor`, `IntChoiceValueEditor`, `MaterialInspectorProperties`, `ScriptValueEditor`, `SoundBusValueEditor` : S29 « `Inspector/` : non lus » (aussi S22, S12, S20 pour leur éditeur de valeur). Système : S29.
- `Runtime/EditorViewportViewStateSerializer.cs`, `Runtime/HiddenEntitiesViewRules.cs`, `Runtime/DebugTools/AxisComponent.cs`, `GridComponent.cs` : S29 partie 6. Système : S29.
- `Runtime/Overlays/` 14 fichiers (1 400 lignes : surcouches des caméras, des lumières, des entités cachées, sélecteur d'icône) : S29 « `Runtime/Overlays/` … les collecteurs de surcouches : non lus ». Système : S29 (P21).

Services d'édition (`CasaEngine.EditorServices/`, 67 fichiers) :
- racine : `EditorProjectAudioMixerSync.cs`, `EditorProjectAudioMuteSync.cs` (S20 « Non lu »). Système : S20.
- `AssetPreview/` 5 fichiers (1 232 lignes : `AssetPreviewReader`, `AssetPreviewKind`, `AssetPreviewInfo`, `AssetPreviewGrayscale`, `CollisionMeshPreviewRasterizer`) : S09 « les dossiers `Import/`, `Tiled/`, `AssetPreview/` … ne sont pas lus », S31 « `AssetPreviewReader` » non lu. Système : S09 (P21) ; voir partie 6.
- `Audio/` 6 fichiers (1 876 lignes) : S20. Système : S20 (P21).
- `Cutscenes/` 34 fichiers (5 450 lignes : catalogue des actions, commandes d'insertion, déplacement, suppression, enveloppe, dégroupage, projection et mise en page de la ligne de temps, presse-papiers, aperçu) : S22 « le reste de `CasaEngine.EditorServices/Cutscenes/` (39 autres fichiers) » non lu. Système : S22.
- `Materials/MaterialPropertyDescriptor.cs`, `MaterialPropertySectionDescriptor.cs` : S12 « Non ouverts ». Système : S12.
- `Physics/CollisionTriangleMeshWriter.cs`, `ObjCollisionMeshImporter.cs` (388 lignes) : S05 partie 6. Système : S05 (P21).
- `ScreenEditor/` 16 fichiers (1 547 lignes) : 7 commandes (`ApplyConstraint`, `Composite`, `IUIScreenCommand`, `MoveChild`, `PasteNode`, `RemoveNode`, `RenameNode`), `Inspector/` 2, `Layout/`, `Naming/`, `Templates/`, `Toolbox/` 2, `Xaml/UIScreenXamlSerializer.cs`, `UIScreenXamlSourceWriter.cs` : S24 partie 6. Système : S24.

Autres (32 fichiers) :
- `CasaEngine.Shaders/InternalsVisibleTo.Tests.cs` : S12 « Non ouverts ». Système : S12.
- `GizmoTool/Geometry.cs`, `GizmoAxis.cs`, `GizmoMode.cs`, `PivotType.cs`, `TransformSpace.cs` : S29 « non ouverts ». Système : S29.
- `CasaEngine.AposShapes/…/CasaAposShapeRenderer2D.cs` (184 lignes) : S24 partie 6. Système : S24.
- `CasaEngine.Demos/Demos/DemoUI/BlendingControlsScreen.cs`, `Demos/TileMapDemo/ScreenEffectSmokeHudScreen.cs`, `Demos/UIOverlay/HudScreen.cs`, `PauseMenuScreen.cs` : S33 « Pas lu ». Système : S33.
- `Projects/CasaEngine.RPGDemo/` 19 fichiers (`Components/SampleAnnotatedComponent`, `Controllers/AIController`, `Character2dDirection`, `CharacterAnimation`, `CharacterType`, `GameModes/RPGActionGameMode`, `GlobalUsings.NamespaceCleanup`, `Scripts/HitParameters`, `IScriptCharacter`, `ScriptEnemySpawner`, `ScriptEnemyWeapon`, `ScriptTitleScreenWorld`, `ScriptWorld`, `Scripts/Screens/` 3, `Weapons/` 3) : S33 « les 47 `.cs` de `Projects/CasaEngine.RPGDemo/` » pas lus. Système : S33.
- `Projects/CasaEngine.PerspectiveCameraSample/PictureOffsetKeys.cs` (133 lignes), `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs` (406 lignes) : S33 « Pas lu ». Système : S33.

## 5. Code lu en partie

204 fichiers : 131 par extraits, 73 par `rg` seulement. Les gros fichiers et leurs citations :

- `CasaEngine.Editor/GameEditor.cs` (12 191 lignes) : lu par extraits par S02, S07, S09, S12, S14, S16, S17, S19, S22, S24, S28, S29, S30, S31, S32. S28 : « `GameEditor.cs` n'est pas lu en entier. Restent non lus : 892-1198 … ; 1610-1951 et 1987-2320 … ; 3860-4000 … ; 4160-4404 et 4467-4611 … ; 4708-5395 … ; 5580-6566 … ; 7505-7902 … ; 8362-8880 et 8939-10880 (automation, S32) ; 11060-11355 et 11447-11895. » S32 : « Non lu : le reste de l'automation de `GameEditor.cs` (cutscenes 9469-10290, dock 8951-9240, texture et modèle statique 10449-10607, particule 10738-10816, instantanés 10880-10992, rechargements 11058-11354) ». Union des plages citées par les quinze audits (numéros relevés à des commits différents) : environ 7 100 lignes vues, environ 5 090 jamais citées, dont les blocs 893-1198, 1611-1951, 2034-2310, 3861-4000, 4161-4404, 4861-5395, 6226-6343, 7776-7902, 8940-10293, 10448-10607, 11061-11354, 11448-11790.
- `CasaEngine.Editor/Controls/Animation2dAssetInspectorPanel.cs` (4 164) : S16 « lu en partie seulement … Les éditeurs de keyframe, l'insertion et la suppression de pistes (2000-3150), la validation (3150-3170) et la fin du fichier ne sont pas lus en détail ».
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (3 232) : S29 « environ 1 300 lignes sur 3 232 lues … non lus, entre autres, la construction de la vue et des surfaces, les modes 2D et front-2D, l'aperçu de caméra, `FocusEntity`, `IsPointerInputRoutedToView`, la plus grande part de la barre d'outils ». Extraits aussi par S04, S09, S30.
- `CasaEngine.Editor/Controls/CutsceneAssetInspectorPanel.cs` (2 584) : S22 « lignes 1180-1400, 1522-1562, 2302-2342, plus tous les `catch` par `rg` » ; partie 6 : « la majeure partie de `CutsceneAssetInspectorPanel.cs` et `CutsceneTimelinePanel.cs` ne sont pas lus ».
- `CasaEngine.Editor/Controls/ParticleAssetInspectorPanel.cs` (1 836) : S19 « la construction des champs (lignes 1-199, 460-989, 1507-1836) n'est vue que par `rg` ».
- `CasaEngine.Editor/Controls/AudioMixerPanel.cs` (1 661), `AudioMixerBusDetailView.cs` (1 224), `AudioProfilerModel.cs` (650), `AudioMeterControl.cs` (160) : S20 « Éditeur lu en partie … L'undo/redo du mixeur et la sauvegarde des sons ne sont donc pas revus ».
- `CasaEngine.Editor/Controls/Timeline/TimelineControl.cs` (1 484), `TimelineViewport.cs` (751), `TimelineRuler.cs` (290) : S28 « `TimelineControl.cs` 300-1060 et 1180-1390 ; `TimelineViewport.cs` hors 81-170 et 668-700 (en particulier `DrawItems`) ; `TimelineRuler.cs` hors 55-170 » non lus.
- `GizmoTool/Gizmo.cs` (1 476) : S29 « non lus les lignes 30-163, 200-330 (construction de la géométrie, pool) et 790-990 (`SelectAxis`) ».
- `CasaEngine.Editor/Controls/UIScreenPreviewPanel.cs` (1 281), `UIScreenInspectorPanel.cs` (662) : S24 « l.30-370 et 700-1099 lues. Les l.370-700 et 1100-1281 ne l'ont pas été, dont le dessin de la surcouche » ; inspecteur « l.360-395 et 629-661 ». `UIScreenHierarchyPanel.cs` (518) : S24 le dit non lu, S28 en lit les lignes 355-362 comme preuve d'usage.
- `CasaEngine.Editor/Controls/CutsceneTimelinePanel.cs` (1 279) : S22 « lignes 22-126 (en-têtes), 230-360 ». `CutsceneDetailsPanel.cs` (1 093) : S22 « en-tête (lignes 1-60) ».
- `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs` (902) : S22 « lignes 560-901 ».
- `CasaEngine.Editor/Controls/ParticlePreviewViewport.cs` (589) : S19 « lignes 1-209 et 530-589 non lues ».
- `CasaEngine.Editor/Runtime/EditorViewportCameraController.cs` (350), `EditorViewport2dCameraController.cs` (263) : S29 « 1-225 et … 1-110 non lus ».
- `CasaEngine.Editor/Runtime/EditorProjectEffectService.cs` (339) : S12 « lignes 100-249 » ; `ProjectEffectSet.cs` (253) : « lignes 1-40 et 140-179, plus `rg` ».
- `CasaEngine.EditorServices/Import/RiggedModelToStaticModelConverter.cs` (566) : S09 lignes 245-285 ; S13 « Non lus : `RiggedModelToStaticModelConverter.cs` (seules les lignes trouvées par `rg`) ».
- `CasaEngine.EditorServices/Cutscenes/CutsceneLoadFidelity.cs` (218) : S22 « lignes 1-80 ».
- `CasaEngine/Framework/AI/Navigation/SteeringPerformanceDiagnostics.cs` (666) : S25 « lignes 1-88, 199-309 et 541-666 non lues ligne à ligne, seulement par `rg` ».
- `CasaEngine/Content/Shaders/LitForward.fx` (809), `LitPbr.fx` (746), `skinEffect.fx` (745), `Lighting.fxh` (615), `Pbr.fxh` (474) : S12 « Les gros `.fx` et `.fxh` … ne sont lus qu'en partie : aucune affirmation sur leurs calculs d'éclairage » ; S11 : `IblConvolution.fx` et les parties IBL de `LitPbr.fx`, `Pbr.fxh`, `Lighting.fxh` non lus.
- `CasaEngine.Demos/Demos/` 45 démos : S33 « pour chacune, le bloc de fiche (`Title`, `Description`, `Highlights`, `Controls`, `DocumentationPath`) lu par `awk`/`rg` » ; « Pas lu : les corps des 46 démos au-delà de ce qui est cité ». `Layers2dDemo.cs` (390 lignes) est lu aux lignes 1-280 par S18.
- Lu par `rg` seulement (73 fichiers) : `EvolutionaryComputing/` 27 (S26), `Projects/CasaEngine.RPGDemo/` 22 (S26 : « les états `Controllers/*State/*.cs` ne sont lus que par `rg`. `HumanPlayerController`, `EnemyController` et `CpuPlayerController` aussi »), 10 effets de `Content/Shaders/` (S12), `Engine/Primitives/3D/` 3 (S27), `EditorServices/Cutscenes/` 4 et `Controls/Cutscenes/` 2 et `Runtime/Overlays/CutsceneScreenFadeOverlay.cs` (S22, recherche ciblée sans résultat), `ScreenEditor/Preview/UIScreenPreviewBuilder.cs` (S24), `OpenAlNative.cs` et `MixerVoice.cs` (S20), `LightComponent.cs` (S10).

## 6. Rattachements P21

### 6.1 Lignes de la table P21

| Élément P21 | Système proposé | Réponse de l'audit |
|---|---|---|
| `DepthSortable2DComponent`, `Renderer2DComponent` | S15 | `DepthSortable2DComponent` confirmé : « rattachement confirmé à S15 ». `Renderer2DComponent` signalé mal placé : « Ce n'est pas un renderer de sprites du monde mais une file `SpriteBatch` à l'écran … Il irait mieux dans un système « dessin 2D d'écran / debug draw », à nommer par l'auteur. » (S15, partie 5). `Rendering/Draw2D/` suit (même partie 5). |
| `RenderProjectionComponent` | S03 | Sans réponse. S03 n'en parle pas ; S02 : « `RenderProjectionComponent` : non lu, pas de proposition » ; S05 le dit non lu. Le fichier n'est lu par personne. |
| `Line3dRendererComponent` | S10 | Sans réponse. S10 n'en parle pas ; S01 : « la fiche ne dit pas dans quel système il va », non lu ; S14 : « `SkeletonDebugVisualizer` dépend de `Line3dRendererComponent` (debug draw) : il reste en S14 ». Le fichier n'est lu par personne. |
| `ObjCollisionMeshImporter`, `CasaEngine.EditorServices/Physics/` | S05 | Sans réponse en partie 5. Partie 6 : « Non lus : … `CollisionTriangleMeshWriter` (EditorServices) ; l'importeur OBJ ». |
| `RiggedModelToStaticModelConverter`, `CasaEngine.EditorServices/StaticModels/` | S13 | Convertisseur confirmé avec réserve : « `retrodoc-review-assets.md` (section 5) les propose en S13. Je ne les ai pas lus en entier. Le convertisseur lit `RiggedModelMaterial.BaseColorFactor` et `EmissiveFactor` …, ce qui va dans le sens de S13. » `StaticModels/` : sans réponse en partie 5 ; `StaticModelAssetDocument.cs` lu aux lignes 33-43 seulement. |
| `CasaEngine.EditorServices/Materials/` | S12 | Sans réponse en partie 5. Le dossier figure au périmètre d'éditeur de S12 (`MaterialDefinitionEditorRegistry.cs` lu en entier) ; les deux descripteurs sont « non ouverts ». |
| `CasaEngine.EditorServices/Particles/` | S19 | Pas d'objection : partie 5 « Rien à signaler ». Le fichier du dossier est lu en entier. |
| `CasaEngine.EditorServices/Textures/`, `AssetPreview/` | S09 | `Textures/` lu en entier, sans mention en partie 5. `AssetPreview/` écarté par S09 dans son périmètre : « les dossiers `Import/`, `Tiled/`, `AssetPreview/` … ne sont pas lus : ils relèvent des systèmes de leurs formats ». Contradiction : S31 (partie 5) écrit qu'`AssetPreviewReader` et `AssetPreviewKind` sont « revus en partie par `retrodoc-review-assets.md` », ce que le périmètre de S09 dément. |
| `CasaEngine.EditorServices/Audio/` | S20 | Sans réponse en partie 5. Partie 6 : non lus « `CasaEngine.EditorServices/Audio/*` (dont `EditorAudioMixerAssetJsonWriter` et `AudioMixerDocument`) ». |
| `CasaEngine.EditorServices/Cutscenes/` | S22 | Confirmé : « Le dossier entier relève de S22 (outil d'éditeur). » Mais 34 de ses 43 fichiers ne sont pas lus. |
| `CasaEngine.EditorServices/ScreenEditor/` | S24 | Sans réponse en partie 5. Lu en partie (périmètre) ; 30 de ses 40 fichiers non lus ou jamais cités. |
| `CasaEngine.EditorServices/PlayMode/` | S30 | Sans réponse en partie 5, mais le dossier est lu en entier (« dossier que la fiche déclarait non lu »). S07 va dans le même sens pour `EditorWorldPlaySnapshot` : « c'est un type du Play dans l'éditeur. Il reste hors S07. » |
| `CasaEngine.EditorServices/History/`, `EditorProjectSession.cs` ; `CasaEngine.Editor/Styling/`, `Diagnostics/`, `Controls/ContextualPanels/` | S28 | Sans réponse. S28 lit 3 des 7 fichiers de `History/` ; `EditorProjectSession.cs`, `Styling/`, `Diagnostics/`, `ContextualPanels/` ne sont cités par aucun audit. |
| `EditorWorldWriter.cs`, `EditorEntityWriter.cs` ; `CasaEngine.Editor/Runtime/` (`DebugTools/AxisComponent.cs`, `Overlays/`, `Rendering/`) | S29 | Sans réponse. Les deux writers sont lus en entier par S09, pas par S29. S29 partie 6 : « `Runtime/Overlays/`, `GridComponent`, `AxisComponent`, `HiddenEntitiesViewRules`, les collecteurs de surcouches : non lus ». `Runtime/Rendering/OverlayViewPipeline.cs` lu aux lignes 40-140. |
| `Core/Design/`, `Core/Inspection/`, `Core/Randomization/`, `Core/Text/`, `Core/Time/`, `Framework/Debug/`, fichiers racine du socle | S27 | En partie. `Design/`, `Randomization/`, `Text/`, `Time/` lus ; `Inspection/` en partie. `Framework/Debug/` signalé mal placé : « `CasaEngine/Framework/Debug/OctreeVisualizer.cs` : son seul appelant est `OctreeWorldSpatialIndex.cs:65` (`rg`). Il irait mieux dans S02 ». Les fichiers racine de `CasaEngine/` ne sont pas cités. |
| `Licences/` | aucun | Cohérent : S27 « `Licences/` à la racine n'est pas ouvert ». |
| `CasaEngine.Compiler/` et `CasaEngine.DotNetCompiler/`, fichiers non lus | S07, sauf `Dialogue/` en S23 | À trancher par l'auteur : « Leur place dans S07 ne tient qu'au mot « script ». À l'auteur de dire s'ils relèvent d'un ancien système (graphe de flux) ou s'ils sont à supprimer. » (S07). S07 ajoute que le projet `CasaEngine.Compiler/` porte les deux parties et que sa seule référence sert la partie dialogue. S23 lit `Compiler/Dialogue/` en entier, sans mention en partie 5. |

Bilan : 2 lignes confirmées (`EditorServices/Cutscenes/`, `DepthSortable2DComponent`), 1 confirmée avec réserve (convertisseur de S13), 3 contestées ou à trancher (`Renderer2DComponent`, `Framework/Debug/`, compilateurs dynamiques), 1 écartée par le périmètre d'un audit (`AssetPreview/` par S09), le reste sans réponse en partie 5.

### 6.2 Éléments signalés mal placés ou à trancher dans les parties 5 (toutes lignes, hors table P21 comprise)

- S01 : `Framework/Application/Components/Physics/` (5 fichiers) compté en S01 et en S05, « irait mieux dans S05 seul » ; `AudioSystemComponent` → S20 (confirmé par S20) ; rechargement à chaud de `CasaEngineGame` (lignes 953-1467) et `MaterialHotReloadMetrics`, `ShaderHotReloadMetrics`, `SpriteHotReloadMetrics` : « Le système qui les porte est à choisir par l'auteur » ; `GraphicsSettings` suit `Renderer2DComponent`.
- S02 : `ArrowComponent` → S13 (confirmé par S13) ; `SolidRegistry` → S06 (confirmé par S06) ; `SegmentTriggerSystem` et `GroundRegionSystem` → S06 (S06 : « Je laisse la décision au coordinateur »).
- S03 : `ActiveCameraSearch` → S03 ; `ScriptArcBallCamera` → S03 (confirmé par S07) ; `ViewBackgroundRendererComponent` → S21 ou S10 (S11 : « Système à nommer par l'auteur ») ; `ColorSpace` → S10 ou S12 (S10 : « Il irait mieux en S10 ») ; `GraphicsStateGuard`, `GraphicsStateSnapshot` → S10 ou S27 ; `VirtualResolutionRuntime` et `DefaultRuntimeViewBootstrapper` « à examiner pour S03 ».
- S04 : `ProjectedMouseInputSource` → système d'UI dans le monde « si un tel système existe ; sinon il reste en S04 » ; `ButtonsMapping.RepeatInitialDelayMs` et `RepeatIntervalMs` appartiennent à la navigation UI (le type reste en S04).
- S05 : `IMovementObstacleProbe` → S06 ; `SolidCylinderComponent` → S06 ou S05 avec renvoi, « à trancher par l'auteur » (S06 le place en S06) ; registres `Solids`, `SegmentTriggers`, `GroundRegions` dessinés par `PhysicsDebugViewRendererComponent` : « Il faut leur trouver un système, S05 ou S06 ».
- S06 : `Scene/Regions/` et `Scene/WalkMeshes/` « seraient aussi à leur place dans S06 » (décision au coordinateur).
- S07 : `CasaEngine.DotNetCompiler/` et partie scripts de `CasaEngine.Compiler/` à trancher par l'auteur (voir 4a).
- S09 : `SoundEffectLoader`, `AudioClipLoader` → S20 (confirmé par S20) ; `LegacyMaterialImportProfile`, `LegacyImportedMaterialPresentation`, `StaticModelImportResult` → S13 (S13 cite, sans les lire en entier) ; `ScriptTypeResolutionException`, `ScriptTypeResolutionTolerance` et la partie « script objects » d'`ElementFactory` (lignes 42-307) → S07 (S07 n'en parle pas) ; `CompiledEffectCacheFile` → S12 (confirmé par S12).
- S10 : `StaticMeshRendererComponent` → S13 (confirmé par S13 avec réserve : « c'est un point central de S10 ») ; `FrozenFrames/` et `ScreenFeedback/` : « Leur système est à nommer par l'auteur » (S18 les revoit comme S18) ; `Skinning*.cs` → S13 et `OpenGlSeamlessCubeMaps.cs` → S11, « à confirmer » (confirmés par S13 et S11).
- S11 : `ColorPipelineSettings`, `TonemapOperator`, `ColorPipelineMode`, `AntiAliasingMode` → S10 ; `EnvironmentAssetLoader` → S11 ; `ViewBackgroundRendererComponent` : « Système à nommer par l'auteur ».
- S12 : `ForwardLightBinder`, `ShaderBindCache` → S10 ou système d'éclairage ; `EnvironmentShaderBinder` → S11 ; `MaterialDependencyIndex`, `MaterialAuthoringAssetCache` servent l'éditeur mais vivent dans `CasaEngine` (§9.9) ; `ShaderDependencyIndex` utilisé seulement par l'éditeur.
- S13 : `GltfRiggedModelReader` et `GltfRiggedMaterialReader` rangés dans `Assets/Animations/` : « Le dossier `Assets/Loaders/` ou `Rendering/Models/` leur irait mieux ; le système reste S13 » ; `RiggedAnimation` en S13 « sous réserve de C2 ».
- S14 : partie tampon GPU de `Morph*` → S13, « Le choix revient à l'auteur » ; `SkinnedMeshAnimationRuntime` « à cheval entre S13 et S14 » ; `SkinnedMeshAsset` → S13.
- S15 : `Renderer2DComponent` et `Rendering/Draw2D/` → système « dessin 2D d'écran / debug draw », à nommer par l'auteur ; `RenderPassDepthOffset` → S17 (confirmé par S17).
- S16 : `AnimationData.cs` (code mort) « sans appartenir ni à S14 ni à S16 ; pas de rattachement à proposer ».
- S17 : `TileCollisionManager`, `TileMapLayer`, `TileMapChunk`, `TileMapCollisionChunk` (état d'exécution rangé dans `Assets/TileMap/`) → à côté de `TileMapComponent`, ou sous la physique (S05) ; `TileMapSurfaceComponent` en S17 avec un nom trompeur.
- S18 : `FrameCapturePlanner.Plan` → S10, « ou S10 doit le citer comme sa règle » ; `RenderPipeline.PresentWithWindowFeedback` : « code S18 logé dans S10 » ; `ScreenEffectComponent.ResolveScreenSpaceFrame` « à citer par S03 ».
- S20 : `BoundedReadStream` → S20 avec lien vers S21, ou S21 : « À trancher avec X4 ».
- S21 : `CameraTrackComponent` et `CameraTrackAsset` : « Leur système est à préciser par le coordinateur ».
- S22 : `CutsceneAssetLoader.cs` → S22, « ou reste dans S10 (assets) selon le découpage des chargeurs. À trancher par le coordinateur » (le tableau des systèmes donne S09 pour les assets, pas S10).
- S23 : `DialogueAssetLoader.cs` → S23, « ou reste dans S01 où X4 de `retrodoc-review-assets.md` le cite déjà » (`retrodoc-review-assets.md` est l'audit de S09, pas de S01).
- S24 : `UINavigationInput.cs` pourrait aller en S04 ; `UIScaler.cs` et les métriques de vue pourraient relever de S03 : « Le rattachement n'a pas été tranché ».
- S25 : `NavigationEdge` → `AI/Pathfinding/` ; `MovingObject` et `AI/Navigation/SteeringsBehaviors/` → avec `AI/Graphs/` et `AI/Pathfinding/`, « séparés du steering runtime ».
- S26 : `AI/Messaging/` « irait aussi bien avec le monde et les entités. À trancher par l'auteur » ; valeurs du sample `RPGDemo` dans `MessageType` → le sample.
- S27 : `Engine/Geometry/` → S05 ; `Engine/Primitives/3D/` → S13 ou S10 ; `Framework/Debug/OctreeVisualizer.cs` → S02.
- S28 : `GameEditor.cs:5038-5395` (création d'assets de particules et presets) → S19 ; `GameEditor.cs:12000-12044` et `12052-12177` → éditeur d'écrans (S24).
- S29 : `Runtime/EditorWorldOperations.cs`, `Runtime/DebugTools/TransformGizmoComponent.cs`, `GizmoTransformableAdapter.cs` → S29 plutôt que S32 ; espace de noms runtime de `TransformGizmoComponent` dans `CasaEngine.Editor`.
- S31 : `GameEditor.CreateParticleAssetInFolder`, `CreateSoundAssetInFolder`, `CreateAudioMixerAssetInFolder` → S19 et systèmes audio.
- S33 : `CasaEngine.Launcher/` → S01, « Décision à l'auteur » ; `CasaEngine.Demos/PlayerComponent.cs` → `Demos/TileMapDemo/` ; `GpuDeviceHost` et harnais sans GPU de `CasaEngine.Tests/` → S34 (non lu, proposé seulement).
- S08, S19, S32, S34 : rien à signaler.

## 7. Contrôles du coordinateur

Contrôles faits par le coordinateur sur les deux rapports, à `d4d20212a`. Ce sont des sondages : le reste des deux rapports n'a pas été relu contre le code.

- Total des fichiers (partie 9.2) : `git ls-files` sur les douze dossiers, filtré sur `.cs`, `.fx`, `.fxh`, `.py` et `.sh`, rend 1 749 fichiers, le total de la table.
- Fichiers « jamais cités » (partie 4.1) : le second agent n'a lu que les périmètres des audits, pas leurs constats, et le dit en partie 8.2. J'ai cherché par `rg` 60 noms de type de la partie 4.1 dans le texte complet des 34 audits. Douze y sont cités.
  - Six fichiers sont cités avec un numéro de ligne dans un constat, donc lus au moins à cet endroit : `MGElementPropertyApplier.cs:57-63`, `UIScreenNode.cs:109-112`, `UIScreenNodeFactory.cs:80-81` et `UIDesignModeContext.cs:23` (audit des écrans d'UI), `EditorPropertyRules.cs:37-48` (audit des caméras et des vues), `EditorComponentNames.cs:8, 43` (audit de l'édition du monde).
  - Six types sont nommés dans un constat sans que leur fichier soit cité : `EditorIcons`, `EntityActivationFlags` et `EditorDelegateCommand` (édition du monde, et shell de l'éditeur pour le dernier), `EditorMessageBoxes` (Content Browser), `EditorCameraPreviewView` (caméras et vues), `DocumentNodeId` (écrans d'UI).
  - « Jamais cités » veut donc dire « absents des périmètres ». Le compte de 88 fichiers est un maximum : au moins 6 d'entre eux ont été lus en partie. Aucun des 12 n'est dit lu en entier par un audit.
- Preuves des doublons relues : T1 (`CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs:37-48`, les deux commentaires « Copy of SpriteRendererComponent… »), T4 (`CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:804-806`, repli sur Y), T10 (les deux corps de `GetRelativeProjectPath` sont identiques), T11 (`CasaEngine.Editor/Remote/EditorRemoteAssets.cs:61` remplace `/` par `\`, `CasaEngine.Editor/GameEditor.cs:11240-11241` fait l'inverse). Les citations sont exactes.
- T9, décompte : `rg "EscapeMarkup\(string"` dans `CasaEngine.Editor` trouve 15 méthodes, réparties comme l'entrée le dit : 9 avec `\[` et `\]`, 4 avec `[[` et `]]`, 1 avec `[[` seul, 1 avec `[[]` et `[]]`.
- T9, syntaxe de MGUI : l'agent n'a pas lu le sous-module. Lu par le coordinateur, sans rien y modifier : `MGUI/MGUI.Core/UI/Text/FormattedTextTokenizer.cs:115-118` déclare `EscapeOpenTagChar = '\\'` et `OpenTagChar = '['`, avec le commentaire « If this character is immediately followed by `OpenTagChar`, then this character instructs the tokenizer to treat the […] `OpenTagChar` literally » ; `MGUI/MGUI.Core/UI/MGTextBox.cs:266` écrit que `@"Hello\[b]World"` s'affiche « Hello[b]World ». La barre oblique inverse devant `[` est donc l'échappement que MGUI documente : c'est la règle A pour le crochet ouvrant. Non vérifié : ce que le tokenizer affiche pour `\]`, `[[` et `[[]` (son expression régulière n'a pas été lue en entier, aucun test n'a été lancé). Les règles B, C et D ne correspondent à aucune ligne lue.

## 8. Limites

### 8.1 Recherche des doublons (parties 1 et 2)

#### Ce qui n'a pas été cherché ou lu
- Les sous-modules `MGUI/` et `NvgSharp/` (hors périmètre). Je n'ai donc pas pu dire quelle syntaxe d'échappement de T9 est juste, ni comparer `CasaDrawTransaction` au `DrawTransaction` de MGUI (S24-C1).
- `CasaEngine.Tests/` n'a pas été parcouru. Les tests cités (`CutsceneScreenFadeOverlay`, `CompiledEffectCacheFile`, `CollectionBehaviorTests`) le sont d'après les commentaires ou les audits, pas lus.
- Je n'ai pas relu chaque bloc de R1 pour savoir quels états il restaure.
- Pour R11, je n'ai pas vérifié l'ordre réel des paquets de particules dans `ViewTransparentQueue`. Pour T12, je n'ai pas comparé l'ordre des deux énumérations de composants. Pour T14, je n'ai pas vérifié si une résolution nulle peut atteindre `GameManager`. Pour T17, je n'ai pas vérifié ce que décode `Texture2D.FromStream`.
- `CutsceneTimelinePanel` (R23), `WalkMeshSampleScript` (R25) et les corps de `UIScreenHierarchyPanel` (TC1) n'ont pas été lus.
- Serena n'a pas été utilisé : tous les appelants viennent de `rg`, textuels. Un appel par réflexion ou par délégué peut manquer.
- Les candidats de `retrodoc-audit.md` §8 non repris par le digest sont internes à un système et n'ont pas leur place ici : `FzSet`/`FuzzySet` (S26), `ScreenStack`/`GameScreenManager` (S24), `AudioMixer`/`SoftwareMixer` et `PsxSpuReverb`/`ReverbEffect` (S20), `AssemblyManager`/`ScriptAssemblyHost` (S01, tous deux dans `CasaEngine/Engine/Plugins/`), `CharacterController`/`CharacterMotionSystem` (S06). Les « cinq panneaux de hiérarchie » sont en TC1 et les « trois timelines » en R23.
- Pistes de la consigne suivies sans résultat qui tienne : minuteries et compteurs de frames (aucune copie entre systèmes hors S07-X1, S22-C1 et S17-X1, déjà consignés) ; files et pools (R12 et S03-C2) ; validation d'un chemin d'asset (S24-X1 et S32-X3, internes) ; messages d'erreur recopiés (seulement « Project path is not configured. » en T10).

#### Recherches lancées (motifs principaux)
- Types de même nom : `rg -o "^\s*(public|internal|private|protected)?\s*(static |sealed |abstract |partial |readonly )*(class|struct|enum|record|interface) (\w+)"` sur les douze dossiers de la consigne, dédoublonné par nom avec `awk`.
- Méthodes statiques de même nom dans des dossiers différents : `rg "^\s*(private|internal|public)\s+static\s+[\w<>\[\]?,. ]+\s+(\w+)\s*\("` (3 302 lignes), regroupé par nom et par dossier de troisième niveau ; noms présents dans deux dossiers ou plus.
- Cibles : `BlendFunction.ReverseSubtract` ; `= (_?graphicsDevice|device)\.BlendState` et `GraphicsStateGuard` ; `"x"\] = .*\.X` ; `static \w+ (Read|Get)\w*\(JObject \w+, string \w+, \w+ defaultValue` ; `GetByFileName\(` et `?? AssetCatalog.GetByFileName(.*Replace` ; `string.Equals(\w+.AssetType, ` ; `const string \w*AssetType` ; `catch (ReflectionTypeLoadException` ; `Stopwatch.GetTimestamp() - \w+) * 1000` ; `new Texture2D(\w+, 1, 1` ; `ImageResult.From|Texture2D.FromStream|FromFile` ; `".glb"|".png"` ; `static string EscapeMarkup\(`.

#### Homonymies écartées
- `CreateLitDiffuseMaterial` et `CreateLitPbrMaterial` dans `EditorAssetImportService` (S09, crée un `MaterialAsset`) et `MaterialCompiler` (S12, crée le matériau runtime) : sens inverses.
- `GetColor`, `GetBoolean`, `GetVector3` de `JsonHelper` (JSON) et de `MaterialCompiler` (`MaterialValue`).
- `Graph` (`AI/Graphs/Graph.cs` et la classe imbriquée de `AudioMixerAssetValidator`), `Controller` (`Gameplay` et RPGDemo), `Entry`, `Slot`, `Key`, `Parameters`, `ValueKind` : types imbriqués ou homonymes sans rapport.
- `FormatSize` (`AssetPreviewReader` et `ContentItemDisplay`, deux présentations différentes), `BuildBasis` (`GroundRegion` et `EditorLightWireOverlayRenderer`, deux constructions différentes), `NormalizeDirection`, `Lerp` (octet contre `Color`), `ComputeCoefficients`, `ReadBool` / `ReadFloat` (préférences de l'éditeur contre `NavigationGrid2D`).
- `StopwatchSeconds` (`EditorPreferencesStore`, S28, et `EditorRemoteDispatcher`, S32) : identiques mais d'une ligne. Je ne les compte pas.
- `CreateGround`, `CreateMarker`, `CreateAsset` des démos : internes à S33, déjà en S33-C2 et S33-X2.

### 8.2 Couverture du code (parties 3 à 6)

- Le décompte repose sur `cross/perimeters.md`, recopie des trois sections de chaque audit. Les autres parties des audits (constats, tableaux D, X, C) n'ont pas été lues : un fichier lu par un audit mais nommé seulement dans ses constats serait compté ici comme non couvert. Les audits complets n'ont pas été rouverts.
- « Lu » est pris tel que l'audit le dit. Aucune affirmation de lecture n'est vérifiée contre le code. Les phrases qui couvrent un dossier entier sont prises au mot quand leur nombre de fichiers correspond à `HEAD` : `Gameplay/` (21), `Cutscenes/` (52 directs), `Animations/` (55), `AI/Navigation/` (51), `EditorServices/Cutscenes/` (43), `Remote/` (20).
- Les audits ont lu des commits différents (de `1fe3538d0` à `HEAD`). Les numéros de ligne cités, et donc l'union calculée pour `GameEditor.cs`, sont approximatifs. Un fichier ajouté après la revue de son système ne serait vu par aucun audit ; les dates d'ajout n'ont pas été vérifiées.
- Le classement « lu par `rg` seulement » est rangé ici dans « lu en partie ». S'il doit compter comme non lu, le non couvert passe à 359 fichiers.
- Les 45 démos lues par leur seule fiche (S33) sont comptées « lu en partie ». S33 écrit aussi « Pas lu : les corps des 46 démos au-delà de ce qui est cité ».
- Les cas limites tranchés ici : `ICollideableComponent.cs` compté lu (S05 « en entier, 11 lignes » dans sa liste « Lu en partie ») ; les trois énumérations de S06 comptées en partie (« Noms seuls : … (énumérations relues) ») ; `UIScreenHierarchyPanel.cs` compté en partie (S24 le dit non lu, S28 en cite les lignes 355-362) ; `ObjCollisionMeshImporter.cs` compté cité comme non lu d'après « l'importeur OBJ » (S05) ; `CutsceneOutlinerPanel.Automation.cs` et `.Drag.cs` comptés cités d'après le motif `CutsceneOutlinerPanel*.cs` (S22). Ce sont des lectures de phrases, à confirmer par le coordinateur.
- Fichiers suivis non-code exclus du décompte : par exemple `.xaml` (S23 : `DialogueScreen.xaml` non lu), `.csproj`, `.mgcb`, `CasaEngine.Shaders/mgfxc/` (11 fichiers, « non examiné » par S12), et les assets de `CasaEngine.Demos/` (356 fichiers non-code) et de `Projects/` (1 630 fichiers non-code), dont S33 dit qu'aucun monde, écran ni asset n'a été ouvert.
- Les descriptions de la partie 2 viennent des noms de fichiers et de la première ligne de documentation ou de déclaration de chaque fichier ; ce n'est pas une revue.
- Écarts de numérotation relevés dans les audits, sans correction : S22 écrit « S10 (assets) » et S23 « S01 où X4 de `retrodoc-review-assets.md` le cite », alors que le tableau des systèmes donne S09 pour les assets ; S18 écrit « `SpriteRendererComponent.cs` (S07) », que la fiche range en S15.

## 9. Décompte

### 9.1 Doublons

- Recoupements : 25 (R1 à R25), plus 2 candidats d'un seul audit établis à la lecture (S03-C2, S16-C1).
- Doublons entre systèmes constatés : 19 (T1 à T19).
- Candidats : 3 (TC1 à TC3).
- Doublon interne à un système, absent de son audit : 1 (partie 2.3).

### 9.2 Fichiers de code suivis des douze dossiers

| Dossier | Total | lu | en partie (extraits) | en partie (`rg`) | non couvert (b) | non couvert (a) |
|---|---|---|---|---|---|---|
| `CasaEngine/` | 1 146 | 1 020 | 37 | 43 | 40 | 6 |
| `CasaEngine.Editor/` | 258 | 125 | 31 | 3 | 59 | 40 |
| `CasaEngine.EditorServices/` | 144 | 41 | 8 | 5 | 67 | 23 |
| `CasaEngine.Compiler/` | 13 | 13 | 0 | 0 | 0 | 0 |
| `CasaEngine.DotNetCompiler/` | 12 | 12 | 0 | 0 | 0 | 0 |
| `CasaEngine.Shaders/` | 9 | 7 | 1 | 0 | 1 | 0 |
| `GizmoTool/` | 9 | 3 | 1 | 0 | 5 | 0 |
| `Tools/` | 16 | 16 | 0 | 0 | 0 | 0 |
| `CasaEngine.Demos/` | 80 | 18 | 46 | 0 | 4 | 12 |
| `Projects/` | 59 | 3 | 7 | 22 | 21 | 6 |
| `CasaEngine.AposShapes/` | 1 | 0 | 0 | 0 | 1 | 0 |
| `CasaEngine.Launcher/` | 2 | 1 | 0 | 0 | 0 | 1 |
| Total | 1 749 | 1 259 | 131 | 73 | 198 | 88 |

- Couvert (lu) : 1 259 fichiers (72 %), 193 174 lignes.
- Lu en partie : 204 fichiers (11,7 %), 75 345 lignes (dont `GameEditor.cs`, 12 191 lignes).
- Non couvert : 286 fichiers (16,4 %), 28 828 lignes (198 cités comme non lus, 23 436 lignes ; 88 jamais cités, 5 392 lignes).
- Sur `CasaEngine/` seul, 46 fichiers ne sont pas couverts, dont 40 cités comme non lus ; le code non couvert est surtout côté éditeur : 189 fichiers sur 286 sont dans `CasaEngine.Editor/` et `CasaEngine.EditorServices/`.
