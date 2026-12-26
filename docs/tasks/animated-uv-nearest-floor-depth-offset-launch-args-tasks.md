# Plan agent IA — Décalage d'UV animé, sol le plus proche parmi des étages, décalage de profondeur par matériau, arguments du lanceur

Plan proposé le 2026-12-21 à partir d'une lecture du code au commit `904058b6` (`main`). **Approuvé et lancé par l'auteur le 2026-12-21**, avec ses réponses aux points ouverts O1 → O14 (consignées dans « Points ouverts ») et trois ajouts génériques A1 → A3 (décisions D21 → D25, tâches T1.4, T1.5 et T2.3 → T2.6). Les décisions D2 → D25 sont verrouillées ; celles que les réponses ont modifiées le disent.

Le 2026-12-22, l'auteur a répondu à O16 et O17 et ajouté A4 et un nettoyage (décisions D26 → D30, tâches T2.9 → T2.11, T3.5, T3.6 et T5.1). Ordre d'exécution demandé : réponses consignées, phase 3 (T3.2 → T3.6), A4 (T2.9 → T2.11), nettoyage (T5.1), puis mise à jour de la validation globale. La fusion dans `main` reste à l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le chantier donne au moteur quatre capacités génériques, indépendantes les unes des autres. Chacune a sa phase et peut être approuvée, reportée ou refusée seule.

1. **Décalage d'UV animé par matériau** (phase 1). C'est le besoin d'un jeu qui dessine un terrain ou de l'eau avec des textures qui défilent. Un matériau de modèle statique (`.staticModel` dessiné par `StaticModelComponent`) porte un décalage et une échelle d'UV, plus une vitesse de défilement. Le moteur en tire le décalage de chaque image à partir d'une horloge du monde. Le jeu peut aussi poser le décalage lui-même, par composant.
2. **Sol le plus proche d'une hauteur donnée** (phase 2). C'est une requête publique sur un `.collisionMesh` v2 aux étages superposés : parmi les triangles qui contiennent le point à l'horizontale, elle rend celui dont le plan est le plus proche de la hauteur donnée, au-dessus ou en dessous. Le contrôleur de personnage peut l'utiliser en mode `Footprint`, sur option.
3. **Décalage de profondeur par matériau** (phase 3). Une géométrie coplanaire, par exemple une route posée sur le sol, gagne le test de profondeur sans scintiller. C'est le *depth bias* ou *polygon offset* des moteurs modernes, réglé dans le matériau.
4. **Arguments de ligne de commande du lanceur** (phase 4). Les arguments qui suivent le fichier de projet sont transmis au code de jeu chargé (la DLL de gameplay), de façon générique : le moteur n'interprète aucun de ces arguments.

Trois ajouts de l'auteur, génériques, complètent les phases 1 et 2 :

- **A1** (phase 1) : défilement à l'intérieur d'un sous-rectangle de la texture, avec bouclage dans ce rectangle. C'est le besoin d'un jeu qui fait défiler une zone d'une page de texture partagée : un décalage d'UV global ne suffit pas.
- **A2** (phase 2) : désactivation d'un groupe de triangles du champ de triangles, ignoré par toutes les requêtes de sol, comme on coupe un collider dans Unity ou Godot.
- **A3** (phase 2) : priorité de repli par triangle dans la requête de l'étage le plus proche.
- **A4** (phase 2, ajouté le 2026-12-22) : pour les triangles de repli d'A3, (1) un masque par triangle des arêtes qui comptent comme « bord de repli », et (2) un départage optionnel dans l'ordre des triangles pour la requête de l'étage le plus proche.

Ce chantier ne livre pas de rotation d'UV, d'animation d'UV par os ou par clé, ni de décalcomanie projetée. Il ne change pas le format `.collisionMesh` (D24) et n'ajoute pas d'analyseur d'options en ligne de commande.

## État vérifié du dépôt (2026-12-21, `904058b6`)

Les chemins de shaders sont relatifs à `CasaEngine/Content/Shaders/`.

### Décalage d'UV

- **Aucun décalage d'UV dans les shaders des modèles.** Les coordonnées de texture sont recopiées telles quelles du sommet :
  - `UnlitTexture.fx:78` (`output.TexCoord = input.TexCoord`), lues ensuite par `PS_Textured` (`:86-93`) ;
  - `LitForward.fx:298`, `312`, `353`, `367`, `408`, `422`, `467`, `483`, `673`, `693`, lues par `SampleBaseTexture` (`:196-209`) et pour la carte de normales (`:707`, `:769`) ;
  - `LitPbr.fx:639`, `656`, `673`, `692`, lues par `SamplePbrBaseColor` (`:275`) et `ShadePbr` (`:702-743`) ;
  - `skinEffect.fx:463`, `526`, `618`, `635` (`TexureCoordinateA`).
- **Les passes de masque lisent aussi les UV.** La prépasse de profondeur (`SceneDepth.fx:57`, `:69`) et les ombres (`ShadowDepth.fx:76`, `:88`) lisent l'alpha de la texture de base pour un matériau `AlphaTest` (`MaterialBase.ShadowMaskTexture`, `MaterialBase.cs:88` ; `UnlitTextureMaterial.cs:24`). Un décalage limité aux passes de couleur décalerait donc la découpe de la couleur par rapport à celle de l'ombre et de la profondeur.
- **Le seul précédent de transformation d'UV est le carreau de détail.** `DetailTiling` multiplie les UV de la seule texture de détail (`LitForward.fx:141`, `:201` ; `LitPbr.fx:224`, `:283`). Il suit cette chaîne :
  - définition `detail_tiling` (`Definitions/BuiltInMaterialDefinitions.cs:120-130`, `:283-291`) ;
  - compilation (`Compilation/MaterialCompiler.cs:308`, `:348`) ;
  - propriété runtime (`LitDiffuseMaterial.cs:47`, `LitPbrMaterial.cs:93`) ;
  - liaison (`LitDiffuseMaterial.cs:160`, `LitPbrMaterial.cs:167`) et nom de constante (`Rendering/Shaders/ShaderParameterNames.cs:46`) ;
  - sérialisation éditeur (`CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:1125`) ;
  - tests (`CasaEngine.Tests/Rendering/LitPbrDetailTextureGpuTests.cs`, `CasaEngine.Tests/Editor/Inspector/MaterialInspectorPanelTests.cs:92-189`).

  `UnlitTextureMaterial` n'a ni carreau ni décalage (`UnlitTextureMaterial.cs:13-93`), et sa création compilée ne lit que la texture, la teinte et l'alpha (`MaterialCompiler.cs:364-376`).
- **Les propriétés de matériau acceptent un `Vector2`.** Le type existe (`Definitions/MaterialPropertyType.cs`), ainsi que sa valeur (`Runtime/MaterialValue.cs:56`) et sa sérialisation (`Serialization/MaterialValueJsonSerializer.cs:19`, `:51`). L'éditeur ne le saisit pas : l'analyse de texte de `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs:764-816` traite `Boolean`, `Float`, `Integer`, `Color`, `Texture` et `Vector3`, mais pas `Vector2`. La commande distante le traite (`CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs:159`).
- **Les surcharges de propriété d'un slot ne passent que par un bloc de propriétés.** `StaticModelMaterialOverrideResolver` (`Rendering/Models/StaticModelMaterialOverrideResolver.cs:118-188`) construit un `MaterialPropertyBlock` par `MaterialInstancePropertyBlockMapper`, qui ne connaît qu'une liste fixe de propriétés par définition (`Runtime/MaterialInstancePropertyBlockMapper.cs:107-245`). Une propriété hors de cette liste, comme `detail_tiling`, n'a aucun effet en surcharge d'instance. Le bloc n'est appliqué que dans la passe de couleur (`Rendering/Draw/RenderPass.cs:89`), ni dans la prépasse, ni dans les ombres, ni dans le chemin instancié (`InstanceBatcher.cs:117`).
- **Surcharges par instance.** `StaticModelSubMeshComponent` transmet `PropertyOverrides` et `PropertyOverridesBySlotIndex` à `StaticMeshRendererComponent.AddMesh` (`StaticModelSubMeshComponent.cs:39-51`, `:90-98`). Le parent les remplit depuis ses surcharges de slot (`StaticModelComponent.cs:270-273`). Un `MaterialPropertyBlock` est appliqué après `Bind` (`Runtime/MaterialPropertyBlock.cs:76-96`). Il range ses valeurs dans un `Dictionary<string, object>` (`:23`), donc un `Vector2` y est mis en boîte à chaque `Set`.
- **Horloges disponibles au dessin.** `RenderContext` porte le `GameTime` de MonoGame (`Rendering/RenderContext.cs:16`), qui ne s'arrête ni en pause ni quand un monde dort. `GameManager` tient un temps total mis à l'échelle (`Application/GameManager.cs:38`, `:213-216`) et le passe au monde dans un `FrameTime` (`Core/Time/FrameTime.cs:23-31`, `TotalTime` compris). `World.Update(FrameTime)` le reçoit (`Scene/World/World.cs:1045-1066`) mais ne le garde pas : aucun membre de `World` ne l'expose (recherche `TotalTime` dans `Scene/World/*.cs`). Ce temps total est celui de `GameManager`, commun à tous les mondes : il continue d'avancer pendant qu'un monde dort.
- **Chemin d'un modèle statique jusqu'au dessin.** `StaticModelSubMeshComponent.Draw` soumet son maillage par `StaticMeshRendererComponent.AddMesh` (`StaticModelSubMeshComponent.cs:79-99`) ; le composant connaît son monde. Le moteur de rendu est un composant du jeu, commun à tous les mondes ; `Flush` construit un `RenderItem` par sous-maillage (`StaticMeshRendererComponent.cs:343-413`). Les sites qui lient un matériau à partir d'un `RenderItem` sont `RenderPass.DrawItem` (`Rendering/Draw/RenderPass.cs:87`, passes opaque et transparente), `InstanceBatcher.DrawInstancedGroup` (`:117`, groupes par (tampon de sommets, matériau, réception des ombres), `StaticMeshRendererComponent.cs:441`), `SceneDepthPass.DrawItemDepth` et `ShadowPass.DrawShadowCaster`. Le chemin des modèles à squelette appelle aussi `Bind` des matériaux (`SkinnedMeshRendererComponent.cs:879`, `:972`).
- **glTF.** Le lecteur des modèles à squelette ignore `KHR_texture_transform` et l'écrit dans un avertissement (`Assets/Animations/GltfRiggedMaterialReader.cs:336-339`). Un fichier qui l'exige dans `extensionsRequired` est refusé (`CasaEngine.Tests/Animation/GltfRiggedModelReaderTests.cs:362-370`). Un test d'import statique couvre ce même cas (`CasaEngine.Tests/Graphics/StaticModelImportOutputTests.cs:338-339`). `RiggedMaterialTexture` ne garde pas de transformation (`Rendering/Models/RiggedModelMaterial.cs:57-62`).
- **Ce que font les autres moteurs** (documentation officielle lue le 2026-12-21) :
  - Unity : `Material.SetTextureOffset` pose le décalage d'une texture nommée par le shader. L'exemple de la page fait défiler une texture avec `Time.time * scrollSpeed`, écrit à chaque `Update` (<https://docs.unity.com/en-us/engine/current/script-reference/unityengine/material/settextureoffset>, redirection de `docs.unity3d.com/ScriptReference/Material.SetTextureOffset.html`).
  - Unreal : l'expression de matériau `Panner` produit des UV qui changent avec son entrée `Time`, à la vitesse de ses propriétés `SpeedX` et `SpeedY`. Une constante sur `Time` donne un décalage fixe piloté par le jeu (<https://dev.epicgames.com/documentation/en-us/unreal-engine/coordinates-material-expressions-in-unreal-engine>).
  - Godot : `BaseMaterial3D.uv1_offset` est ajouté aux `UV` et `uv1_scale` les multiplie, dans la fonction de sommet (<https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html>). L'animation dans le temps passe par le jeu ou par un shader. Que la variable `TIME` des shaders Godot serve à cela n'est **pas vérifié** : la page n'a pas été lue.
  - glTF : `KHR_texture_transform` porte `offset`, `rotation`, `scale` et `texCoord` par texture, et s'applique comme `translation * rotation * scale`. La spécification ne parle pas d'animation (<https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_texture_transform/README.md>).

### Sol le plus proche parmi des étages

- **La règle d'aujourd'hui.** `CollisionTriangleMesh.FindGround` (`Engine/Physics/CollisionTriangleMesh.cs:218-254`) est `internal`. Parmi les triangles qui contiennent le point à l'horizontale, il retient ceux où `delta = hauteur − plan` vérifie `−Tolerance ≤ delta ≤ maxDropDistance` (`:238-243`). Le plus petit `delta` l'emporte, et l'indice le plus bas départage une égalité (`:245-250`). Un étage au-dessus du point, au-delà de la tolérance, n'est jamais rendu. C'est la règle d'[ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md) (« Stacked floors »).
- **Appelants.**
  - `TriangleMeshCollisionField.Sample` (`TriangleMeshCollisionField.cs:235-254`), derrière `ICollisionField.TrySampleGround` (`:117-120`), dont le contrat refuse explicitement un sol au-dessus du point (`ICollisionField.cs:89-95`, `:105-112`).
  - `TriangleMeshCollisionField.Locate` sans indice utilisable (`TriangleMeshCollisionField.Mover.cs:59-62`).
- **Aucune requête publique** ne rend l'étage le plus proche au-dessus ou en dessous. Les membres publics du champ sont listés dans `TriangleMeshCollisionField.cs:21-216`.
- **Contrôleur en mode `Footprint`** (`CharacterFieldMoveMode.cs:6-7`, valeur par défaut de `CharacterControllerSettings.FieldMoveMode`, `CharacterControllerSettings.cs:126-127`, sérialisée en `field_move_mode`, `:245`).
  - **Blocage horizontal.** `IsHorizontalMoveBlocked` (`CharacterControllerComponent.cs:1467-1500`) sonde les quatre coins du pied à `pied + StepHeight`, avec une chute sans limite (`float.MaxValue`, `:1486`). Il bloque si un coin n'a pas de sol, si le sol n'est pas praticable, ou s'il est plus haut que `pied + StepHeight`.
  - **Pose au sol.** `TryUpdateGroundFromField` (`:1651-1710`) part d'une origine à `pied avant le pas + max(StepHeight, |Δ vertical|)` (`:1666-1668`). Hors du mode `TriangleMover`, il prend le plus haut des quatre coins (`TryProbeFieldMaxGroundHeight`, `:1719-1752`). Il accepte ce sol entre `pied après le pas − GroundSnapDistance` et l'origine (`:1690-1693`).
  - **Conséquence.** Avec deux étages dans la bande, la règle « au niveau ou en dessous de l'origine » prend l'étage le plus haut, c'est-à-dire celui qui est le plus près de `pied + StepHeight` et non du pied.
  - Le mode `TriangleMover` sonde une seule fois, sous le centre (`:1674-1680`). `ResolveTriangleMover` ne le choisit que si `FieldMoveMode == TriangleMover` (`:1277-1292`).
- **Activation et groupes, aujourd'hui** (lu le 2026-12-21 pour A2 et A3) :
  - chaque triangle a un groupe (`CollisionMeshTriangle.Group`, `CollisionMeshTriangle.cs:56-57`), un masque, une étiquette et des drapeaux libres `Flags` auxquels « le moteur ne donne aucun sens » (`:65-66`) ;
  - le champ a déjà `SetGroupActive` et `SetTriangleActive` (`TriangleMeshCollisionField.cs:137-158`). **Mais un triangle inactif reste trouvé** : « An inactive triangle still reports its ground, as not walkable, and may not be entered » (`:133-136`). `Sample` appelle `FindGround` sans filtre d'activation puis marque le sol non praticable (`:235-254`, `IsWalkableTriangle` `:165-166`). C'est l'inverse d'A2, où un groupe coupé est ignoré et laisse voir l'étage du dessous (voir O15) ;
  - l'état d'activation est capturé et restauré par `CaptureState` et `RestoreState` (`:198-215`) ;
  - le format v2 a un octet réservé (0) dans chaque triangle, après le masque (`CollisionTriangleMeshFormat.cs:19`).
- **Contenance horizontale.** `ContainsHorizontal` (`CollisionTriangleMesh.cs:312-318`) retient un point si ses trois distances signées aux droites des arêtes (`EdgeDistance`, positives à l'intérieur, `:327-328`) sont au moins `−Tolerance`.
- **Tests existants** : `CasaEngine.Tests/Physics/CollisionTriangleMeshTests.cs`, `CollisionTriangleMeshGridTests.cs`, `TriangleMeshCollisionFieldWalkTests.cs`, `CharacterFieldMoveModeTests.cs`, `CharacterControllerTriangleFieldTests.cs`, `CharacterControllerFieldAwareMoverTests.cs` et les données `TriangleMeshTestData.cs`.
- **Démo** : `CasaEngine.Demos/Demos/TriangleCollisionFieldDemo.cs` (un sol, une rampe et une plateforme ; contrôleur en `TriangleMover`, `:19-20`). Documentation : `docs/engine/triangle-collision-field.md`.

### Décalage de profondeur

- **Seule l'ombre a un biais.** Il est porté par la lumière (`ForwardLightBinder.cs:249`, `shadowLight.DepthBias`), posé dans `ShadowDepthBias` (`:75`) et soustrait dans le shader (`Lighting.fxh:289`). Aucun code C# n'utilise `RasterizerState.DepthBias` ni `SlopeScaleDepthBias` (recherche `DepthBias` dans `CasaEngine/Framework`).
- **L'état de pixellisation du matériau est un nom pris dans trois préréglages** : `CullNone`, `CullClockwise`, `CullCounterClockwise` (`Runtime/MaterialBase.cs:189-194`). Sa chaîne :
  - `MaterialAsset.RasterizerStateName`, validé contre ces noms (`Runtime/MaterialAsset.cs:9`, `:14`, `:70-73`) ;
  - sérialisation `rasterizer_state` (`Serialization/MaterialAssetJsonSerializer.cs:30`, `:72`) ;
  - compilation dans `CompiledMaterial.RasterizerState` (`Compilation/MaterialCompiler.cs:73` ; `Compilation/CompiledMaterial.cs:23`, `:45`, `:70`).

  L'Inspector de matériau n'édite pas les états de rendu (aucune occurrence de `RasterizerStateName` dans `CasaEngine.Editor`).
- **Sites qui posent l'état de pixellisation du matériau** :
  - couleur, statique : `RenderStateCache.Apply` (`Rendering/Draw/RenderStateCache.cs:65`, comparaison par référence `:82-87`) ;
  - prépasse de profondeur : `SceneDepthPass.DrawItemDepth` (`Rendering/Draw/SceneDepthPass.cs:90-92`) ;
  - ombres : `ShadowPass` (`Rendering/Draw/ShadowPass.cs:105-107`) ;
  - modèles à squelette : `SkinnedMeshRendererComponent.cs:546` (profondeur) et `:1013` (couleur) ; le chemin à double face remplace l'état par `CullNone` (`:546`, `:803`, `:1013`).
- **La prépasse dessine dans sa propre cible** (`PostProcess/SceneDepthPrepass.cs:112`, `BeginDraw`). Le test de profondeur de la passe de couleur ne dépend donc pas de la prépasse. En revanche, le SSAO et les autres lecteurs de la cible voient la profondeur de la prépasse.
- **Biais de MonoGame** (documentation officielle, <https://docs.monogame.net/api/Microsoft.Xna.Framework.Graphics.RasterizerState.html>) : `DepthBias` (défaut 0) et `SlopeScaleDepthBias`, avec `biais = m × SlopeScaleDepthBias + DepthBias`, où `m` est la pente maximale de profondeur du triangle. La page ne dit rien de l'unité de `DepthBias` selon le format de profondeur et la plateforme, ni d'une interdiction de modifier un état déjà lié : **non vérifié**, à mesurer (T3.2).
- **Ce que font les autres moteurs** (documentation officielle lue le 2026-12-21) :
  - Unity : la commande ShaderLab `Offset <factor>, <units>` pose le biais de profondeur du GPU. `factor` multiplie la pente de profondeur, `units` la plus petite valeur de profondeur résoluble ; une valeur négative rapproche le polygone de la caméra (<https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/reference/sl-reference/sl-commands/sl-offset>).
  - Godot : `BaseMaterial3D` n'a pas de propriété de biais de profondeur. `z_clip_scale` rapproche l'objet de la caméra au lieu de biaiser la profondeur (même page Godot que ci-dessus).
  - Unreal : **non vérifié**, aucune page lue.

### Arguments du lanceur

- **Le lanceur ne lit que le fichier de projet.** `CasaEngine.Launcher/Program.cs:18` lit `args[0]`, fixe `EngineEnvironment.ProjectPath` (`:20`) et crée `CasaEngineGame(projectFileName, runtimeContext)` (`:24`). Le profil de lancement passe un seul argument (`CasaEngine.Launcher/Properties/launchSettings.json`).
- **Le moteur lit aussi la ligne de commande, par position.** `CasaEngineGame.cs:520-536`, sous `#if !FINAL`, lit `Environment.GetCommandLineArgs()`. Il prend `args[1]` comme fichier de projet si `ProjectFile` est vide (`:523-526`), et `args[2]` comme dossier de contenu si `ContentPath` est vide (`:528-533`). Aucun `.csproj` ni `.props` ne définit `FINAL` (recherche `FINAL` dans `*.csproj` et `*.props`) : cette branche est toujours compilée. **Aujourd'hui, un premier argument en plus après le projet serait donc pris pour le dossier de contenu.**
- **Chargement du code de jeu.**
  - `CasaEngineGame.Initialize` appelle `ProjectSettingsHelper.Load` (`CasaEngineGame.cs:433-436`).
  - `Load` appelle `GameSettings.AssemblyManager.Load(GameplayDllName)` (`Configuration/Project/ProjectSettingsHelper.cs:58-61`).
  - `AssemblyManager.Load` charge l'assemblage, crée la première implémentation d'`IPlugin` et appelle `Initialize()` sans argument (`Engine/Plugins/AssemblyManager.cs:21-42` ; `Engine/Plugins/IPlugin.cs:3-6`).
  - Implémentations : `Projects/CasaEngine.RPGDemo/Plugin.cs:5`, `Projects/CasaEngine.WalkMeshSample/Plugin.cs:5`, `Projects/CasaEngine.PerspectiveCameraSample/Plugin.cs:5`, et le modèle d'échafaudage `CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:211`.
  - L'éditeur recharge les scripts par `EditorScriptReloadCoordinator` (`CasaEngine.EditorServices/Scripting/EditorScriptReloadCoordinator.cs:88`).
- **Contexte du runtime.** `EngineRuntimeContext` (`Application/EngineRuntimeContext.cs:14-52`) porte les réglages du projet, son chemin, les caches et les fabriques. Il n'a aucun champ d'arguments. `GameSettings` est un ensemble de statiques globaux (`Application/GameSettings.cs:8-22`).
- **Démos.** `CasaEngine.Demos` ne passe pas par le lanceur ; il lit des variables d'environnement, par exemple `CASAENGINE_DEMO_CYCLE` (`CasaEngine.Demos/DemoCycleAutomation.cs:36`, `:71`).

### Commun

- **Démos.** Elles sont enregistrées par `AddDemo(new XDemo(), Theme…)` dans `CasaEngine.Demos/DemosGame.cs` (50 appels) et listées dans `docs/engine/demos-main-menu.md`. Démos concernées : `MaterialDemo`, `StaticModelDemo`, `FogDemo`, `DepthWarpDemo`, `TriangleCollisionFieldDemo` (`CasaEngine.Demos/Demos/`). Le cycle automatique est `CASAENGINE_DEMO_CYCLE`.
- **Chaîne des shaders.** Elle est établie par le plan [fog-depth-warp-entity-shift-tasks.md](fog-depth-warp-entity-shift-tasks.md), tâche T0.1 :
  - le build de contenu compile en `DesktopGL` (branche `vs_3_0`/`ps_3_0` de `Macros.fxh`) ;
  - le rechargement à chaud de l'éditeur compile en `Windows` ;
  - commande de compilation d'un effet, depuis `CasaEngine/Content`, sous PowerShell : `dotnet mgcb /quiet /platform:<P> /outputDir:<tmp>\<P> /intermediateDir:<tmp>\obj<P> /importer:EffectImporter /processor:EffectProcessor /build:Shaders/<Name>.fx`, pour `<P>` = `DesktopGL` puis `Windows`.
- **Garde-fous des shaders.**
  - `ShaderWrapper.SetParameter` ignore en silence un paramètre absent (relevé dans le plan cité). Une constante doit donc être liée pour chaque shader qui la déclare, et un test le vérifie.
  - Des tests figent du texte de shader : `CasaEngine.Tests/Rendering/*ShaderCoverageTests.cs` (`LightingShaderCoverageTests`, `PbrShaderCoverageTests`, `FogShaderCoverageTests`, `DepthWarpShaderCoverageTests`, `SceneDepthShaderCoverageTests`…).
- **Documentation.** Un document de `docs/engine/` décrit le code présent, sous un en-tête `Status`, `Verified against`, `Summary`, `Code`. Contrôle : `python -I Tools/check_docs.py --strict` (`AGENTS.md` §11). Documents concernés : `docs/engine/materials-workflow.md`, `docs/engine/triangle-collision-field.md`, `docs/engine/walk-mesh.md`, `docs/engine/effect-file-inventory.md`.
- **ADR.** La dernière ADR de `main` est [0323](../decisions/0323-shifting-a-group-of-entities-is-an-origin-change.md). Aucune branche locale ne porte une ADR numérotée 0324 ou plus (`git ls-tree` de chaque branche, le 2026-12-21). Les numéros prévus sont **0324 à 0330** (0324 et 0325 en phase 1, 0326 à 0328 en phase 2, 0329 en phase 3, 0330 en phase 4), à revérifier au moment de l'écriture : le [README](../decisions/README.md) note des renumérotations lors des fusions.
- **Arbre de travail.** Worktree dédié, branche `chantier/animated-uv-nearest-floor-depth-offset-launch-args` créée depuis `main` = `904058b6`, sans changement préexistant.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Base du chantier : `main` = `904058b6`, qui est aussi le pointeur du sous-module dans le projet qui l'utilise (vérifié le 2026-12-21). |

Les décisions D2 → D25 ont été approuvées le 2026-12-21. Les ADR citent ces références.

### Phase 1 — Décalage d'UV

| Réf | Décision |
|---|---|
| D2 | **Données** (modifiée après lecture du code, voir D5). Propriétés additives dans les définitions `lit-diffuse`, `unlit-texture` et `lit-pbr` (`BuiltInMaterialDefinitions.cs`), groupe `Textures`, **sans** drapeau `SupportsOverrides` :<ul><li>`uv_offset` (`Vector2`, défaut `(0, 0)`) ;</li><li>`uv_scale` (`Vector2`, défaut `(1, 1)`) ;</li><li>`uv_scroll_velocity` (`Vector2`, en UV par seconde, défaut `(0, 0)`) ;</li><li>`uv_wrap_rect_min` et `uv_wrap_rect_max` (`Vector2`, défaut `(0, 0)`), le rectangle de bouclage d'A1 (D21).</li></ul>Une propriété absente prend sa valeur par défaut : les `.material` existants sont inchangés à l'octet près, et leur rendu aussi. Une valeur non finie est lue comme sa valeur par défaut. |
| D3 | **Formule.** `uv' = uv × uv_scale + o`, avec `o = uv_offset + frac(uv_scroll_velocity × t)`. La partie animée est calculée en C# en `double` et réduite à `[0, 1)` pour garder la précision sur une longue session ; la partie fixe `uv_offset` n'est pas réduite, pour qu'un décalage fixe garde son effet avec un échantillonneur `Clamp`. La réduction ne change rien avec un adressage `Wrap` ; avec `Clamp`, un défilement se répète au lieu de sortir de la texture, ce qui est documenté. C'est l'ordre « échelle puis translation » de `KHR_texture_transform`, sans rotation. La transformation s'applique aux UV du sommet (`TEXCOORD0`) dans le VS, donc à **toutes** les textures du matériau (O1 : une seule transformation par matériau) : base, normales, métal-rugosité, occlusion, émission. La texture de détail garde `DetailTiling` par-dessus : `uv' × DetailTiling`. |
| D4 | **Horloge** (O2). `t` est le temps mis à l'échelle **du monde** : `World` cumule en `double` le `FrameTime.DeltaTime` reçu par chaque `Update` dans une propriété publique en lecture seule, nouvelle et additive. Le défilement s'arrête donc avec la pause (échelle de temps nulle) et quand le monde dort, sans saut au réveil, ce que le temps total commun de `GameManager` ne garantit pas. Il n'est pas lu depuis `RenderContext.GameTime`, qui ne s'arrête jamais. **Chemin jusqu'au rendu** : le temps ne passe ni par la caméra ni par `RenderFrame`. Le composant qui soumet le maillage lit le temps de son propre monde et le passe à `AddMesh`, comme la matrice monde ; `Flush` en tire la transformation de chaque `RenderItem`. Le rendu ne dépend donc pas du monde, et deux mondes dessinés dans la même vue gardent chacun leur horloge. |
| D5 | **Surcharge par le jeu** (O3, modifiée après lecture du code). Les surcharges de propriétés d'un slot passent par un bloc de propriétés appliqué à la seule passe de couleur, avec une liste fixe de propriétés : elles ne peuvent porter ni un décalage qui dépend du temps, ni la découpe de la prépasse et des ombres. Les propriétés d'UV ne sont donc pas surchargeables par slot (pas de `SupportsOverrides`, D2). Le jeu passe par une API C# sans allocation sur `StaticModelComponent` : `SetUvOffset(int slotIndex, Vector2 offset)` et `ClearUvOffset(int slotIndex)`, stockés dans des tableaux du composant, partagés avec ses sous-maillages générés. Une surcharge **remplace** le décalage animé du matériau pour ce slot (`o = offset`, non réduit) ; l'échelle et le rectangle de bouclage restent ceux du matériau. Elle s'applique aux passes de couleur, de profondeur et d'ombres. |
| D6 | **Couverture.** Le décalage s'applique dans toutes les techniques de `LitForward`, de `LitPbr` et d'`UnlitTexture`, ainsi que dans `SceneDepth` et `ShadowDepth` pour la découpe `AlphaTest`. Restent hors du décalage, et c'est documenté : les modèles à squelette (`skinEffect.fx`, O4), `KHR_texture_transform` à l'import (O5, plus tard), les sprites, les tilemaps et les particules. |
| D7 | **Shaders et liaison.** Une constante `float4 UvTransform` (`xy` = échelle, `zw` = décalage) par shader, appliquée dans le VS par une fonction d'un include partagé `UvTransform.fxh`. Elle vaut `(1, 1, 0, 0)` par défaut : la sortie est identique au pixel près quand rien n'est réglé. Les trois `Bind` des matériaux posent l'identité, pour que tout chemin qui ne passe pas par un `RenderItem` (modèles à squelette compris) dessine sans transformation. Chaque site qui dessine un `RenderItem` pose ensuite la valeur de l'élément : `RenderPass.DrawItem`, `InstanceBatcher.DrawInstancedGroup`, `SceneDepthPass.DrawItemDepth` et `ShadowPass.DrawShadowCaster`. La transformation entre dans la clé des groupes instanciés, pour que deux éléments aux transformations différentes ne partagent pas un dessin. |
| D21 | **Bouclage dans un sous-rectangle** (A1). Le rectangle `[uv_wrap_rect_min, uv_wrap_rect_max]` est actif quand `max > min` sur les deux axes ; sinon (défaut `(0, 0)`, `(0, 0)`) il n'y a pas de bouclage. Actif, le pixel shader ramène la coordonnée transformée dans le rectangle : `uv'' = min + frac((uv' − min) / taille) × taille`, puis la borne à `[min + h, max − h]`, où `h` vaut un demi-texel de la texture de base (zéro sans texture). Le demi-texel garantit qu'aucun texel hors du rectangle n'est lu, en filtrage au plus proche (le texel choisi ne change pas) comme en filtrage linéaire (pas de mélange avec la zone voisine au bord). Le bouclage est fait au pixel, pas au sommet : un triangle qui couvre la couture boucle au milieu de lui-même. Avec un rectangle actif, la partie animée du décalage est réduite modulo la taille du rectangle au lieu de 1 (même précision, aucun effet visible puisque le shader boucle). **Limites documentées** : à la couture, la dérivée des UV saute ; avec des mipmaps ou un filtrage anisotrope, une ligne d'un texel peut apparaître et les niveaux réduits mélangent les zones voisines : une page partagée se dessine sans mipmaps. Le rectangle s'applique à toutes les textures du matériau (O1). Constantes : `UvWrapRect` (`xy` = min, `zw` = taille, taille nulle = inactif) et `UvWrapClamp` (bornes avec le demi-texel), posées avec `UvTransform`. |

### Phase 2 — Sol le plus proche

| Réf | Décision |
|---|---|
| D8 | **Requête du maillage.** `CollisionTriangleMesh.FindNearestGround(float a, float b, float height, float maxAbove, float maxBelow)`, sans allocation. Parmi les triangles qui contiennent le point à l'horizontale (même test que `FindGround`, `:231-236`), elle retient ceux où `−maxAbove ≤ delta ≤ maxBelow` et rend celui dont `|delta|` est le plus petit. À égalité, le triangle en dessous (`delta ≥ 0`) l'emporte, puis l'indice le plus bas (O6). `FindGround` et le contrat de `TrySampleGround` ne changent pas. Le filtre des groupes coupés (D22) et la règle de repli (D24, D25) s'y ajoutent. |
| D9 | **Requête publique du champ** (O7 : sur le champ de triangles seulement). `TriangleMeshCollisionField.TrySampleNearestGround(in Vector3 worldPosition, float maxAbove, float maxBelow, uint walkabilityMask, out GroundSample sample)`. Elle rend un `GroundSample` rempli comme `Sample` (`:247-252`), avec l'identifiant du triangle. `ICollisionField` ne change pas, et `HeightGridCollisionField` n'a qu'un étage. |
| D10 | **Option du contrôleur** (O8, modifiée). Nouveau réglage `CharacterControllerSettings.FieldGroundSelection`, sérialisé en `field_ground_selection` et omis quand il vaut sa valeur par défaut. Valeurs : `AtOrBelowProbe` (défaut, comportement actuel, inchangé) et `NearestToFoot`. **Seulement en mode `Footprint`**, avec `NearestToFoot` et un champ `TriangleMeshCollisionField` :<ul><li>la pose au sol (`TryProbeFieldMaxGroundHeight`) sonde chaque coin avec `TrySampleNearestGround` autour du pied après le pas, avec `maxAbove = StepHeight` et **sans borne en dessous** (`maxBelow = float.MaxValue`), puis garde le plus haut des coins comme aujourd'hui ; la bande d'acceptation actuelle de `TryUpdateGroundFromField` reste appliquée au résultat ;</li><li>le blocage horizontal (`IsHorizontalMoveBlocked`) sonde chaque coin autour du pied, avec la même borne haute, et une chute sans limite en dessous.</li></ul>Avec un autre champ ou un autre mode, l'option n'a pas d'effet et le dit une seule fois dans le journal. |
| D11 | **Débogage.** La vue de débogage du contrôleur, si elle montre déjà le sol sondé, marque l'étage retenu ; sinon, rien n'est ajouté (à établir en T2.1). |
| D22 | **Groupe coupé** (A2). Un groupe coupé est ignoré par toutes les requêtes de sol du champ de triangles : `TrySampleGround` (donc `FindGround` appelé par `Sample`), `TrySampleNearestGround`, la localisation de `Locate` et ce que le contrôleur utilise. Un étage d'un groupe coupé laisse donc voir l'étage du dessous, comme un collider désactivé. L'API runtime coupe et rétablit un groupe ; l'état est pris par `CaptureState` et `RestoreState` comme l'activation actuelle, et remis à zéro par `ResetState`. Le filtre se passe au maillage par un tableau d'état fourni par le champ, sans allocation : le maillage, partagé, ne garde aucun état. **Forme de l'API (O15, tranché le 2026-12-21)** : un nouvel état par groupe, `SetGroupCollisionEnabled(int group, bool enabled)`, distinct de l'activation ; `SetGroupActive` garde son sens. Pas de contrôle par triangle. |
| D23 | **Aucun changement de format pour A2** : le groupe existe déjà par triangle dans le `.collisionMesh` v1 et v2. |
| D24 | **Priorité de repli : propriété runtime, pas de changement de format** (A3, choix de l'agent délégué par l'auteur). Le champ garde un drapeau « repli » par triangle, faux par défaut, posé par `SetTriangleFallback(int triangle, bool fallback)`, et un utilitaire `MarkFallbackTrianglesFromFlags(uint flagMask)` marque les triangles dont les drapeaux libres croisent un masque choisi par le jeu. Justification : <ul><li>le format garde sa règle « les drapeaux sont libres, le moteur ne leur donne aucun sens » (`CollisionMeshTriangle.cs:65`), aucun fichier existant ne change de sens ;</li><li>aucune version 3 du format n'est nécessaire, donc ni convertisseur, ni double lecture, ni test d'or nouveau ;</li><li>le jeu qui a déjà un bit de repli dans ses drapeaux le donne au moteur en une ligne au chargement ; un autre jeu peut le poser par triangle ;</li><li>l'option écartée, un octet de priorité dans une version 3 (l'octet réservé de v2, `CollisionTriangleMeshFormat.cs:19`), figerait dans le format une règle de la seule requête d'étage, et devrait encore garder la lecture v1 et v2.</li></ul>L'état de repli suit `CaptureState`, `RestoreState` et `ResetState` comme les masques. |
| D25 | **« Touché sur son bord », définition.** Pour un point horizontal `(a, b)` et un triangle, soit `e` la plus petite des trois distances signées aux droites de ses arêtes (`EdgeDistance`, positive à l'intérieur). Le triangle contient le point si `e ≥ −Tolerance` (test actuel). Il est **touché sur son bord** si `−Tolerance ≤ e ≤ Tolerance`, et **touché à l'intérieur** si `e > Tolerance`. Règle de `FindNearestGround` : parmi les candidats (contenance, bornes verticales, groupe non coupé), un triangle de repli touché sur son bord n'est retenu que si **aucun autre candidat** n'existe ; s'il en existe, le choix (D8) se fait parmi les autres seulement. Un triangle de repli touché à l'intérieur est un candidat ordinaire. La règle ne concerne que la requête de l'étage le plus proche ; `FindGround` ne change pas. |
| D26 | **Arêtes de repli** (A4 (1), réponse du 2026-12-22). Chaque triangle porte un masque des arêtes qui comptent comme « bord de repli » : bit 0 = arête 0 (v0–v1), bit 1 = arête 1 (v1–v2), bit 2 = arête 2 (v2–v0). Un triangle de repli n'est **touché sur son bord** (D25) que si le point est à au plus `Tolerance` d'une arête dont le bit est mis ; sinon il est un candidat ordinaire. Par défaut, les trois arêtes : le comportement d'A3 est inchangé. **Fourniture du masque** (choix délégué à l'agent, l'auteur préfère l'additif sans changement de format) : état d'exécution du champ, comme le drapeau de repli (D24), posé par une API par triangle et par une surcharge de `MarkFallbackTrianglesFromFlags` qui lit aussi trois masques de bits d'arêtes dans les drapeaux libres ; pris par `CaptureState`, `RestoreState`, remis aux trois arêtes par `ResetState`. Aucune version 3 du format. Justification et options écartées dans l'ADR de T2.9. |
| D27 | **Départage dans l'ordre des triangles** (A4 (2), réponse du 2026-12-22). Une option du champ, désactivée par défaut (règle de D8 inchangée). Activée, elle remplace le départage de D8 (l'étage du dessous, puis l'indice le plus bas) à égalité de `|delta|` : entre candidats ordinaires, le **premier** dans l'ordre des triangles l'emporte ; quand seuls des replis touchés sur leur bord restent, le **dernier** dans l'ordre l'emporte. Le choix du plus petit `|delta|` reste. |

### Phase 3 — Décalage de profondeur

| Réf | Décision |
|---|---|
| D12 | **Données.** Deux champs additifs de `MaterialAsset`, à côté de `rasterizer_state` : `depth_bias` et `slope_scale_depth_bias` (`float`, défaut 0), sérialisés seulement quand ils ne valent pas 0. Un biais négatif rapproche le polygone de la caméra, comme le `units` d'Unity. **L'unité est d'abord mesurée** (T3.2, O9) ; si les deux backends diffèrent, la mise en œuvre passe au décalage en espace de clip dans le VS (option de repli de T3.1). |
| D13 | **Mécanisme.** Le biais passe par `RasterizerState.DepthBias` et `SlopeScaleDepthBias`, sans aucun changement de shader (sauf repli d'O9). Le matériau compilé reçoit un `RasterizerState` créé une fois à la compilation, en copiant le mode de culling du préréglage nommé et en ajoutant le biais. Il est mis en cache par triplet (culling, biais, pente) pour que des matériaux égaux partagent la même référence : `RenderStateCache` compare les états par référence (`:82`). Rien n'est alloué au dessin. **Modèles à squelette exclus** (O10) : leur chemin à double face n'est pas touché. |
| D14 | **Passes.** Le biais s'applique dans la passe de couleur et dans la prépasse de profondeur, pour que le SSAO voie la route au-dessus du sol. Il ne s'applique **pas** à la passe d'ombres (O11, confirmé), qui a son propre biais par lumière : `ShadowPass` garde le seul culling du matériau. |
| D15 | **Éditeur.** Les états de rendu ne sont pas édités dans l'Inspector (O12 : non). Le biais s'écrit donc dans le `.material` et par la commande distante (D29). |
| D28 | **Unité du biais** (O17, réponse (c) du 2026-12-22, remplace le repli en espace de clip prévu par O9). Les deux termes, constant et pente, restent dans le `RasterizerState` (D13 appliquée telle quelle). L'unité du terme constant est documentée comme **dépendante du backend** et du format de profondeur, comme celle d'`Offset` d'Unity, de `glPolygonOffset` d'OpenGL et du `DepthBias` de Direct3D ; la mesure de T3.2 est donnée comme exemple, pas comme garantie. Aucun shader n'est touché. |
| D29 | **Commande distante des états de rendu** (O16, réponse oui du 2026-12-22). Une nouvelle commande de l'éditeur, `material.set_render_states`, pose les états de rendu sérialisés d'un `.material` ouvert : `blend_state`, `depth_stencil_state`, `rasterizer_state`, `sampler_state` (un des noms autorisés de `MaterialAsset`), `depth_bias` et `slope_scale_depth_bias` (nombres finis, bornés selon ADR-0093 P5). Chaque champ est facultatif, au moins un est exigé ; l'appel est une seule entrée de l'historique du panneau du matériau (annulable). `material.get` rend en plus ces six états (`render_states`, ajout au résultat). La file, la transparence et les ombres (`queue`, `is_transparent`, `cast_shadows`, `receive_shadows`) ne sont pas couvertes. ADR de T3.5. |

### Phase 4 — Arguments du lanceur

| Réf | Décision |
|---|---|
| D16 | **Forme de la ligne de commande.** `CasaEngine.Launcher <projet.json> [arguments du jeu…]`. Tout ce qui suit le premier argument est transmis tel quel, dans l'ordre, sans interprétation. Le séparateur `--` n'a pas de sens particulier pour le moteur. |
| D17 | **Conflit avec `args[2]`.** La lecture positionnelle de `CasaEngineGame.cs:520-536` reste pour les appelants qui ne passent pas par le lanceur. Le lanceur fixe lui-même le dossier de contenu (`ContentPath`, champ public `:132`) à sa valeur par défaut, `AppContext.BaseDirectory/Content`, avant `Run`. Ainsi, un argument de jeu n'est jamais pris pour un dossier de contenu. |
| D18 | **API.** `EngineRuntimeContext.LaunchArguments` (`IReadOnlyList<string>`, vide par défaut, jamais `null`), rempli par le lanceur avant la création du jeu. Le code de jeu le lit par une nouvelle interface optionnelle `IPluginWithContext : IPlugin` avec `Initialize(PluginContext context)`, où `PluginContext` porte `LaunchArguments` et le chemin du projet. `AssemblyManager.Load` reçoit le contexte et appelle la surcharge si le plugin l'implémente, sinon `Initialize()` comme aujourd'hui. Les plugins existants ne changent pas. Voir O13. |
| D19 | **Éditeur.** En Play dans l'éditeur, `LaunchArguments` est vide. Pas de champ « arguments de Play » (O14 : non). |
| D20 | **Aucune donnée globale nouvelle.** Les arguments ne vont pas dans `GameSettings` (statiques globaux). Ils suivent le contexte du runtime, comme les autres données du lancement. |

### Nettoyage (demandé le 2026-12-22)

| Réf | Décision |
|---|---|
| D30 | Un commit `chore(...)` séparé : le commentaire de `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs` (vers `:1017`) qui cite une source de rétro-ingénierie est reformulé en gardant son information technique ; la ligne commentée de `CasaEngine.Launcher/Program.cs` qui porte un chemin local est retirée. Ensuite, une recherche des termes interdits sur tout le dépôt (hors `bin/`, `obj/` et les sous-modules `MGUI` et `NvgSharp`) est faite, et ses résultats sont listés dans le rapport, sans modification (hors périmètre). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/animated-uv-nearest-floor-depth-offset-launch-args`**, créée depuis `main` (`904058b6`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. **Tests** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- **Shaders.** Un changement de shader n'est ✅ qu'après :
  - une compilation réelle de chaque `.fx` modifié par la commande de l'état vérifié, en `DesktopGL` puis en `Windows`, sans erreur et sans nouvel avertissement, avec la taille du `.xnb` `DesktopGL` notée avant et après ;
  - une vérification à l'écran dans la démo de la phase ;
  - une passe de non-régression, fonctionnalité au repos (`StaticModelDemo`, `MaterialDemo`, `FogDemo`, `DepthWarpDemo`, `StaticShadowValidationDemo`, ou le cycle `CASAENGINE_DEMO_CYCLE` complet), sans différence visible et sans nouvel avertissement.

  Un test de texte de shader ne suffit pas.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Dépôt public** : aucun plan, ADR, commit, nom de branche, commentaire ni document ne nomme un jeu, un projet qui utilise le moteur ou une source de rétro-ingénierie. Les besoins sont décrits de façon générique. Contrôle par `rg` avant chaque commit.
- **Documentation.** Toute tâche qui crée ou modifie un document de `docs/` met à jour l'index du dossier et lance `python -I Tools/check_docs.py --strict`.
- **ADR.** Créées avec le skill `adr`, au statut `Proposed`, numéro revérifié au moment de l'écriture. Elles citent les décisions de leur phase.
- Rappel moteur :
  - pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ;
  - sérialisation additive : nouveaux champs omis quand ils valent leur valeur par défaut, assets existants inchangés à l'octet près ;
  - le runtime ne dépend pas de l'éditeur ;
  - toute nouvelle constante de shader est liée pour **chaque** shader qui la déclare, et un test le vérifie shader par shader.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, y compris les nouveaux. Ils couvrent la sérialisation des matériaux, la liaison de `UvTransform` par shader et par passe, la réduction du décalage, les requêtes d'étage, l'option du contrôleur, le cache des états biaisés et la transmission des arguments.
- Shaders modifiés (`LitForward`, `LitPbr`, `UnlitTexture`, `SceneDepth`, `ShadowDepth`) : compilés en `DesktopGL` et en `Windows`, 0 erreur.
- `python -I Tools/check_docs.py --strict` : aucun constat.
- Smoke manuel :
  - démo « UV scroll » : un sol en `lit-diffuse`, de l'eau en `lit-pbr`, un panneau en `unlit-texture` et une grille découpée en `AlphaTest` qui défilent ; l'ombre et la prépasse de la grille suivent la découpe ; la pause arrête le défilement ;
  - démo « Stacked floors » : un personnage en `Footprint` sous un balcon, avec les deux modes de sélection, dont le choix d'étage est visible ;
  - démo « Depth offset » : une route coplanaire au sol, sans scintillement avec biais et avec scintillement sans biais, en `DesktopGL` ;
  - lanceur : `CasaEngine.Launcher <projet.json> --foo bar` charge le projet et le contenu par défaut, et le plugin d'exemple écrit les deux arguments dans le journal ;
  - non-régression : cycle `CASAENGINE_DEMO_CYCLE` complet sans nouvel avertissement.
- `docs/` : documents à jour et listés, une ADR par décision de format ou d'API.

**État de la validation globale au 2026-12-22, fin de session** (phases 0 à 5 faites ; T1.6, T1.7 et T2.8 restent 🧪 pour un essai à la main) :

- ✅ Builds : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln`, 0 erreur (245 et 449 avertissements, comme en phase 2 ; un avertissement ajouté par la démo de T3.4 a été corrigé par `fix(demos)`).
- ✅ Tests : 12 423 sur 12 423 au dernier passage (après T5.1). Pendant la session, deux passages ont eu un seul échec d'allocation instable connu (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`), réussi seul. Couverts en plus d'avant : sérialisation et états partagés du biais de profondeur et choix de l'état par passe (T3.3), commande distante des états de rendu et application par l'historique du panneau (T3.6), arêtes de repli et départage dans l'ordre (T2.10).
- ✅ Shaders de la phase 1 (`LitForward`, `LitPbr`, `UnlitTexture`, `SceneDepth`, `ShadowDepth`) compilés en `DesktopGL` et `Windows` (T1.3, T1.5). Aucun shader touché en phases 2 à 5 : pas de nouvelle compilation nécessaire.
- ✅ `check-docs --strict` : 0 violation (passe complète finale).
- Smoke :
  - 🧪 démo « UV scroll » : regardée par captures, pause posée par la variable de démarrage ; touches de pause et de bouclage non pressées à la main (T1.7) ;
  - 🧪 démo « Stacked floors » : les deux modes et le plancher coupé regardés par captures ; touches G et C non pressées à la main (T2.8) ;
  - ✅ démo « Depth offset » : route coplanaire sans scintillement avec biais, avec bandes du sol sans biais, en `DesktopGL`, regardée par captures (T3.4) ; la touche B n'a pas été pressée à la main ;
  - ✅ lanceur : `CasaEngine.Launcher <…>/Projects/RPGDemo/RPGDemo.json --foo bar` charge le projet et le contenu par défaut, et le plugin d'exemple écrit les deux arguments dans le journal (T4.3) ;
  - ✅ non-régression : `CASAENGINE_DEMO_CYCLE=30` complet, `result=PASS steps=209 failedChecks=0 errors=0` (205 + « Depth offset »), les 4 mêmes avertissements qu'en T2.8 et T4.3 (`DockClose` et `[FrozenFrame] Capture unavailable`, deux fois chacun).
- 🧪 Éditeur : la saisie des propriétés `Vector2` (T1.6) et la commande `material.set_render_states` (T3.6) n'ont pas été essayées dans un éditeur lancé.
- ✅ ADR : 0324 → 0332 (0331 : commande distante des états de rendu ; 0332 : arêtes de repli et départage) ; ADR-0329 complétée par la décision D28.
- Fusion dans `main` : laissée à l'auteur.

---

## Phase 0 — Base

### ✅ T0.1 — Établir la base de build, de tests et de shaders

- Objectif : partir d'un état mesuré.
- Fichiers : ce plan (note de validation).
- Étapes :
  1. Builder les deux solutions et lancer les tests sur `904058b6` ; noter le nombre de tests et les échecs préexistants.
  2. Compiler `LitForward`, `LitPbr`, `UnlitTexture`, `SceneDepth` et `ShadowDepth` en `DesktopGL` et en `Windows` ; noter les tailles des `.xnb` `DesktopGL` et les avertissements préexistants.
  3. Capturer `StaticModelDemo`, `MaterialDemo`, `FogDemo`, `DepthWarpDemo` et `StaticShadowValidationDemo` comme références de non-régression.
  4. Revérifier le prochain numéro d'ADR libre.
- Validation : chiffres notés sous la tâche.
- Commit : `docs(tasks): record the baseline of the uv, floor, depth offset and launch work`
- **Base mesurée le 2026-12-21** sur `3191cc60` (code identique à `904058b6`) :
  - **Préparation du worktree.** Les sous-modules `MGUI` et `NvgSharp` n'étaient pas extraits : `git -c protocol.file.allow=always submodule update --init` (pointeurs inchangés, `fc6d7128` et `9c0da031`).
  - **Builds.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur, 328 avertissements. `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, 449 avertissements.
  - **Tests.** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 12 274 tests, 12 272 réussis, 2 échecs préexistants : `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (attente de 17,76 ms, test de durée) et `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (720 octets, déjà noté comme instable par le plan `fog-depth-warp-entity-shift-tasks.md`).
  - **Shaders** (commande de l'état vérifié, avec `MSYS_NO_PATHCONV=1` sous Git Bash, sinon les options `/…` sont prises pour des chemins). Tous compilent, code 0. Tailles des `.xnb` `DesktopGL` : `LitForward` 1 692 929, `LitPbr` 2 119 097, `UnlitTexture` 19 865, `SceneDepth` 6 509, `ShadowDepth` 7 473 octets. `Windows` : 1 138 525, 1 369 309, 12 993, 5 041, 5 483 octets. Avertissements préexistants : 6 `X4000` (« potentially uninitialized variable (ComputePbrAmbient) », `LitPbr.fx(352,5)`) en `Windows` seulement ; aucun ailleurs.
  - **Démos de référence** (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, délai 4 000 ms) : `Static model demo`, `Material system demo`, `Fog`, `Depth warp`, `Static shadow validation demo` sortent avec le code 0, sans avertissement ni erreur dans `log.txt`. Deux lancements de `Static model demo`, `Static shadow validation demo` et `Material system demo` donnent des images identiques au pixel près : ces trois démos servent de référence exacte. Captures gardées hors du dépôt.
  - **Documentation.** `bash Tools/check-docs.sh --strict` : 0 violation (6 à 10 minutes par passe sur cette machine).
  - **ADR.** Aucune branche locale ou distante ne porte une ADR 0324 ou plus : 0324 est libre.

---

## Phase 1 — Décalage d'UV animé par matériau

Ordre d'exécution : T1.1 → T1.7. A1 est porté par T1.4 (ADR) et T1.5 (code). **État au 2026-12-21 : phase faite** ; T1.6 et T1.7 restent 🧪 (essai à la main dans l'éditeur et dans la démo).

### ✅ T1.1 — ADR du décalage d'UV

- Objectif : enregistrer D2 → D7.
- Fichiers : `docs/decisions/0324-animated-uv-transform-per-material.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : écrire l'ADR avec le skill `adr` (`Proposed`), en citant D2 → D7, les sources Unity, Unreal, Godot et glTF de l'état vérifié, et les options écartées : horloge `GameTime`, horloge commune de `GameManager`, temps lu par la caméra, rotation, transformation par texture, surcharge par bloc de propriétés.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the animated uv transform of materials`
- **Fait le 2026-12-21** : [ADR-0324](../decisions/0324-animated-uv-transform-per-material.md) (`Proposed`), 0324 revérifié libre. `check-docs --strict` : 0 violation.

### ✅ T1.2 — Données, horloge du monde et liaison C#

- Objectif : les matériaux portent leur transformation d'UV, et chaque site de dessin la pose.
- Fichiers :
  - `CasaEngine/Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs` ;
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs` ;
  - `CasaEngine/Framework/Materials/Runtime/LitDiffuseMaterial.cs`, `LitPbrMaterial.cs`, `UnlitTextureMaterial.cs`, `MaterialBase.cs` ;
  - `CasaEngine/Framework/Rendering/Shaders/ShaderParameterNames.cs` ;
  - un utilitaire `UvTransformShaderBinder` (sur le modèle de `DepthWarpShaderBinder`) et la valeur calculée par élément ;
  - `CasaEngine/Framework/Rendering/Draw/RenderItem.cs`, `RenderPass.cs`, `InstanceBatcher.cs`, `SceneDepthPass.cs`, `ShadowPass.cs` ;
  - `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs` (temps et surcharges reçus par `AddMesh`, clé des groupes instanciés) ;
  - `CasaEngine/Framework/Scene/World/World.cs` (temps du monde cumulé) ;
  - `CasaEngine/Framework/Scene/Entities/Components/StaticModelComponent.cs`, `StaticModelSubMeshComponent.cs` (API de surcharge, soumission) ;
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` si l'écriture des propriétés y passe (comme `detail_tiling` `:1125`).
- Étapes :
  1. Ajouter les propriétés aux trois définitions (D2, sans les deux propriétés du rectangle, livrées en T1.5) et leur lecture à la compilation.
  2. Ajouter à `MaterialBase` les valeurs et le calcul de la transformation (D3), en `double`, sans allocation.
  3. Cumuler dans `World` le temps mis à l'échelle (D4), le passer de `StaticModelSubMeshComponent` à `AddMesh`, puis à chaque `RenderItem`.
  4. Poser l'identité dans les trois `Bind`, puis la valeur de l'élément dans les quatre sites de dessin (D7) ; l'ajouter à la clé des groupes instanciés.
  5. Ajouter l'API de surcharge de `StaticModelComponent` (D5), sans allocation au dessin.
- Tests (`CasaEngine.Tests`) : lecture et écriture des propriétés (absentes, puis présentes, et `.material` existant inchangé) ; réduction `frac` sur un grand `t` ; temps du monde figé à l'échelle nulle ; surcharge par slot ; liaison de `UvTransform` par chaque site ; test d'allocation de la soumission.
- Validation : builds, tests. Les shaders ne déclarent pas encore la constante : aucun effet visuel à cette étape.
- Commit : `feat(materials): add the uv offset, scale and scroll velocity of materials`
- **Fait le 2026-12-21.**
  - Code : propriétés `uv_offset`, `uv_scale`, `uv_scroll_velocity` ajoutées en fin des trois définitions (`CreateUvTransformProperties`), lues par `MaterialCompiler.ApplyUvTransform` (une définition sans ces propriétés garde l'identité) ; `MaterialBase.UvOffset`, `UvScale`, `UvScrollVelocity` et `GetUvTransform(double)` / `GetUvTransform(Vector2)` ; `MaterialUvTransform` (valeur par défaut = identité, pour tout `RenderItem` construit ailleurs) ; `World.ScaledTime` ; nouvelle surcharge `StaticMeshRendererComponent.AddMesh(…, double uvTime, MaterialUvOffsetOverrides)` (les autres surcharges passent 0 et aucune surcharge) ; `RenderItem.UvTransform` ; `UvTransformShaderBinder` posé dans les trois `Bind` (identité) puis dans `RenderPass.DrawItem`, `InstanceBatcher`, `SceneDepthPass`, `ShadowPass` ; clé des groupes instanciés étendue ; `StaticModelComponent.SetUvOffset`, `ClearUvOffset`, `TryGetUvOffset`, partagés avec les sous-maillages générés.
  - Écart au plan : `EditorAssetJsonSerializer` n'est pas touché. Son `SaveLitDiffuseMaterial` écrit l'ancien format JSON des matériaux d'exécution (`MaterialBase.Load`), pas le `.material` des définitions ; les nouvelles propriétés n'existent que dans le `.material`.
  - Constat : l'éditeur range déjà un `Vector2` dans une section « UV » avec l'indice `Vector2Editor` (`CasaEngine.EditorServices/Materials/MaterialDefinitionEditorRegistry.cs:13`, `:109`, `:173`) ; T1.6 vérifie la saisie.
  - Tests : `MaterialUvTransformTests` (21 cas : définitions, compilation avec et sans propriétés, sauvegarde sans clé `uv_` et aller-retour, valeurs non finies, formule, réduction en double sur 10⁷ s, temps du monde figé à l'échelle nulle, surcharge par slot, API du composant, zéro allocation de la résolution). Trois tests qui figent la liste des propriétés mis à jour (`MaterialDefinitionEditorRegistryTests` ×2, `LitPbrSampleMaterialTests`, `LitPbrMaterialDefinitionTests`). La liaison effective par site est vérifiée par le test GPU de T1.3, quand les shaders déclarent la constante.
  - Validation : `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Tests : 12 298, 12 297 réussis, 1 échec `EditorOverlayIconPickerTests.Pick_DoesNotAllocate`, qui passe seul (11/11) : test d'allocation instable en parallèle, sans lien avec ce code. Aucun shader touché : aucun effet visuel à cette étape.

### ✅ T1.3 — Shaders

- Objectif : appliquer `UvTransform` dans le VS des cinq shaders.
- Fichiers : `CasaEngine/Content/Shaders/UvTransform.fxh` (nouveau), `LitForward.fx`, `LitPbr.fx`, `UnlitTexture.fx`, `SceneDepth.fx`, `ShadowDepth.fx` ; un test de texte de shader ; `docs/engine/effect-file-inventory.md`.
- Étapes :
  1. Écrire l'include et l'appliquer à chaque affectation de `TexCoord` listée dans l'état vérifié.
  2. Vérifier que la texture de détail lit `uv' × DetailTiling` (D3).
  3. Ajouter un test de texte par shader (constante déclarée, fonction appelée) et un test GPU du décalage.
- Validation : compilation `DesktopGL` et `Windows` de chaque `.fx` ; tailles notées ; non-régression au repos contre les références de T0.1 (identique au pixel près pour les démos statiques).
- Commit : `feat(rendering): apply the material uv transform in the static mesh shaders`
- **Fait le 2026-12-21.**
  - Code : `UvTransform.fxh` (`ApplyUvTransform`, échelle puis décalage) inclus après `DepthWarp.fxh` ; `float4 UvTransform` déclaré dans le bloc de constantes de `LitForward.fx` et `LitPbr.fx`, en global dans les trois autres ; 10 sorties de `TexCoord` transformées dans `LitForward.fx`, 4 dans `LitPbr.fx`, 1 dans `UnlitTexture.fx`, `SceneDepth.fx` et `ShadowDepth.fx`. La texture de détail lit `texCoord * DetailTiling` dans le PS à partir de la coordonnée déjà transformée (`LitForward.fx:205`, `LitPbr.fx:287`).
  - Constat : la valeur initiale HLSL `float4(1, 1, 0, 0)` n'est pas conservée par le build DesktopGL (le paramètre lit (0, 0, 0, 0) après chargement). Sans effet ici : D7 écrit toujours la constante (identité dans `Bind`, valeur de l'élément aux quatre sites). Commentaire de `UvTransform.fxh` et inventaire mis à jour ; le test vérifie la déclaration `float4`, pas la valeur initiale.
  - Tests : `UvTransformShaderCoverageTests` (6 cas : déclaration avant l'include, nombre d'appels, aucune sortie non transformée, formule) ; `SceneDepthPrepassGpuTests.UvTransform` (GPU : déclaration dans les cinq effets ; passe couleur `UnlitTexture` avec une texture 2×1 rouge/vert en point, décalage 0,5 qui permute les couleurs puis identité restaurée par `Bind` ; découpe alpha de la pré-passe de profondeur déplacée par `RenderItem.UvTransform` : gauche 60 000, droite 20 ; `ShadowPass` écrit la transformation de l'élément).
  - Validation : compilation des cinq `.fx` en `DesktopGL` et `Windows`, code 0, seuls les 6 avertissements X4000 préexistants de `LitPbr` en `Windows`. Tailles `DesktopGL` (avant → après) : `LitForward` 1 692 929 → 1 696 657, `LitPbr` 2 119 097 → 2 119 703, `UnlitTexture` 19 865 → 20 093, `SceneDepth` 6 509 → 6 737, `ShadowDepth` 7 473 → 7 701 ; `Windows` : 1 138 525 → 1 139 107, 1 369 309 → 1 369 603, 12 993 → 13 143, 5 041 → 5 191, 5 483 → 5 633. Builds des deux solutions : 0 erreur. Tests : 12 306 réussis sur 12 306 (une première passe a eu l'échec d'allocation instable `SegmentTriggerTests.EvaluatingTheSegments_AllocatesNothing`, réussi à la passe suivante). Non-régression contre T0.1 : « Static model demo », « Material system demo », « Static shadow validation demo » identiques au pixel près ; « Fog » et « Depth warp » animées (deux passes après le changement diffèrent entre elles plus qu'avec la référence), regardées : même image. `check-docs --strict` : 0 violation.

### ✅ T1.4 — ADR du bouclage dans un sous-rectangle (A1)

- Objectif : enregistrer D21.
- Fichiers : `docs/decisions/0325-uv-scroll-wrapped-in-a-texture-sub-rectangle.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` : rectangle en UV, bouclage au pixel, borne au demi-texel, réduction du décalage modulo la taille, limites (mipmaps, anisotropie, couture). Options écartées : bouclage au sommet (faux sur un triangle qui couvre la couture), adressage `Wrap` du matériel (boucle sur la page entière), rectangle en texels (dépend de la taille de la texture), échantillonnage par dérivées explicites (`tex2Dgrad`, support non vérifié sur les deux backends).
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the uv scroll wrapped in a texture sub-rectangle`
- **Fait le 2026-12-21.** [ADR-0325](../decisions/0325-uv-scroll-wrapped-in-a-texture-sub-rectangle.md) (`Proposed`), numéro libre sur toutes les branches. Limite ajoutée à celles de D21 : le demi-texel vient de la texture de base ; une autre texture du matériau de plus basse résolution peut encore mélanger ses texels voisins au bord en filtrage linéaire. `check-docs --strict` : 0 violation.

### ✅ T1.5 — Bouclage dans un sous-rectangle (A1)

- Objectif : D21.
- Fichiers : `BuiltInMaterialDefinitions.cs`, `MaterialCompiler.cs`, `MaterialBase.cs` et les trois matériaux (texture de référence du demi-texel), `ShaderParameterNames.cs`, `UvTransformShaderBinder`, `UvTransform.fxh` et les pixel shaders des cinq `.fx` ; tests.
- Étapes :
  1. Ajouter `uv_wrap_rect_min` et `uv_wrap_rect_max` aux trois définitions et à la compilation.
  2. Calculer `UvWrapRect` et `UvWrapClamp` avec la transformation, et la réduction du décalage modulo la taille.
  3. Appliquer le bouclage au début de chaque pixel shader qui lit les UV.
- Tests : rectangle inactif par défaut et pour un rectangle vide ou inversé ; bornes au demi-texel ; réduction modulo la taille ; test GPU : une texture à deux zones, un rectangle sur l'une, un décalage qui la fait boucler, aucune lecture de l'autre zone en filtrage au plus proche et linéaire.
- Validation : builds, tests, compilation des cinq `.fx` sur les deux plateformes, non-régression au repos contre T0.1.
- Commit : `feat(rendering): wrap the uv scroll inside a texture sub-rectangle`
- **Fait le 2026-12-21.**
  - Code : propriétés `uv_wrap_rect_min` et `uv_wrap_rect_max` ajoutées à `CreateUvTransformProperties` (trois définitions) et lues par `MaterialCompiler.ApplyUvTransform` ; `MaterialBase.UvWrapRectMin`, `UvWrapRectMax`, `HasUvWrapRect`, `UvWrapReferenceTexture` (virtuelle, la texture de base dans les trois matériaux) ; `GetUvTransform` réduit le défilement modulo la taille (`ReduceScroll(velocity, time, period)`) et construit `UvWrapRect` et `UvWrapClamp` (`CreateWrapRect`, `CreateWrapClamp` : demi-texel, axe plus étroit qu'un texel borné à son centre) ; un décalage posé par le jeu garde le rectangle ; `MaterialUvTransform` porte `WrapRect`, `WrapClamp`, `Wraps` et les compare ; la clé des groupes instanciés devient la transformation entière ; `UvTransformShaderBinder` écrit les deux constantes (nulles dans `BindIdentity`). Shaders : `ApplyUvWrap` dans `UvTransform.fxh` (sélection sans branche, taille 1 dans la voie inactive pour éviter la division par zéro, coordonnée rendue telle quelle sans rectangle), appelé au début de 6 PS de `LitForward.fx` (dont `ShadePixelLightingTx`, partagé par deux PS), 6 de `LitPbr.fx`, 1 de chacun des trois autres.
  - Tests : `MaterialUvWrapTests` (21 cas : définitions, compilation, sauvegarde sans clé et aller-retour, activation pour un rectangle nul, vide ou inversé, valeurs non finies, bornes sans texture, demi-texel et axe étroit, réduction modulo la taille en double sur 10⁷ s, `ReduceScroll` avec période, décalage du jeu, égalité, zéro allocation) ; GPU : déclaration des deux constantes dans les cinq effets ; passe couleur `UnlitTexture` avec une page 4×1 (rouge, vert | bleu, bleu), rectangle sur la moitié gauche, décalage 0,3 : sans rectangle du bleu apparaît, avec rectangle bleu maximal 0 en `PointWrap`, `PointClamp`, `LinearWrap` et `LinearClamp` (21 pixels rouges et 43 verts sur 64) ; découpe de la pré-passe : 64 trous sur 64 sans rectangle, 0 avec. `UvTransformShaderCoverageTests` étendu (déclarations, nombre d'appels d'`ApplyUvWrap`, formule). Listes figées mises à jour (`MaterialDefinitionEditorRegistryTests` 18 → 20, `LitPbrSampleMaterialTests` 21 → 23, `LitPbrMaterialDefinitionTests`).
  - Validation : compilation des cinq `.fx` en `DesktopGL` et `Windows`, code 0, seuls les 6 avertissements X4000 préexistants de `LitPbr` en `Windows`. Tailles `DesktopGL` (T1.3 → T1.5) : `LitForward` 1 696 657 → 1 705 251, `LitPbr` 2 119 703 → 2 124 387, `UnlitTexture` 20 093 → 21 389, `SceneDepth` 6 737 → 7 881, `ShadowDepth` 7 701 → 8 845 ; `Windows` : 1 139 107 → 1 143 621, 1 369 603 → 1 373 501, 13 143 → 13 961, 5 191 → 6 009, 5 633 → 6 451. Builds des deux solutions : 0 erreur. Tests : 12 340 réussis sur 12 340. Non-régression contre T0.1 : les trois démos statiques identiques au pixel près ; « Fog » et « Depth warp » (animées) regardées : même image. `check-docs --strict` : 0 violation.

### 🧪 T1.6 — Éditeur

- Objectif : saisir les propriétés `Vector2` dans l'Inspector de matériau.
- Fichiers : `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` (cas `Vector2` dans l'analyse `:764-816` ; l'affichage est à vérifier dans le même fichier), `CasaEngine.Tests/Editor/Inspector/MaterialInspectorPanelTests.cs`.
- Étapes : ajouter le cas `Vector2` sur le modèle de `Vector3` (`:809-816`), avec annulation et héritage du parent.
- Tests : saisie et réinitialisation de `uv_scroll_velocity`, comme les tests de `detail_tiling`.
- Validation : build de l'éditeur, tests ; vérification à la main dans l'éditeur (sinon 🧪).
- Commit : `test(editor): cover the vector2 material properties in the material inspector` (le plan prévoyait `feat(editor): …` ; aucun code de l'éditeur n'a changé, voir ci-dessous)
- **Fait le 2026-12-21, vérification à la main non faite.**
  - Constat, écart au plan : la saisie `Vector2` existe déjà. L'Inspector crée une propriété `Vector2` (`MaterialAssetInspectorPanel.cs:366-367`) servie par l'éditeur à deux axes `InspectorVectorEditor<Vector2>` du registre MGUI (`MGUI/MGUI.Core/UI/Inspector/InspectorEditorRegistry.cs:50`) ; la saisie texte (`TryApplyPropertyValue`) passe par `TryParseTextValue`, qui lit déjà deux composantes (`:944-951`). Le cas `Vector3` de `TryCreateAutomationValue` (`:809-816`) n'a pas d'équivalent `Vector2` parce que le repli le couvre. Aucun code de l'éditeur n'est donc modifié.
  - Tests (`MaterialInspectorPanelTests`, 2 cas) : `uv_scroll_velocity` reçoit `InspectorVectorEditor`, sa valeur est posée, réinitialisée puis rétablie et annulée par l'historique ; `uv_wrap_rect_max` est lu depuis « 0.5, 1 » et une seule composante est refusée.
  - Validation : builds des deux solutions, 0 erreur ; tests de la classe : 7 sur 7 ; suite complète : 12 342 sur 12 342 (deux passes précédentes ont eu des échecs d’allocation instables, différents à chaque passe, dans la physique, réussis seuls). **Reste 🧪** : la saisie n'a pas été regardée à l'écran dans l'éditeur (pas d'interface graphique pilotable dans cette session).

### 🧪 T1.7 — Démo et documentation

- Objectif : montrer et documenter le défilement et le bouclage.
- Fichiers : `CasaEngine.Demos/Demos/UvScrollDemo.cs` (nouveau), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/demos-main-menu.md`, `docs/engine/materials-workflow.md` (ou un document voisin `material-uv-transform.md`, listé dans `docs/engine/README.md`).
- Étapes : démo décrite dans la validation globale, plus un panneau qui fait boucler une zone d'une texture partagée (A1) et un objet piloté par `SetUvOffset` ; documentation avec la formule, l'horloge, la surcharge, le bouclage, la couverture et les limites (modèles à squelette, import glTF, mipmaps à la couture).
- Validation : démo regardée à l'écran, pause comprise ; cycle `CASAENGINE_DEMO_CYCLE` ; `check_docs.py --strict`.
- Commit : `docs(materials): document the animated uv transform and add its demo`
- **Fait le 2026-12-21, sauf l'essai à la main des deux touches.**
  - Démo `UV scroll` (thème Rendering, après « Depth warp ») : `UvScrollDemo.cs` et `UvScrollDemo.Procedural.cs` (textures faites en code) ; sol `lit-diffuse`, eau `lit-pbr`, panneau `unlit-texture`, grille `AlphaTest` qui porte ombre ; deux panneaux sur la même page à deux zones, l'un avec rectangle de bouclage, l'autre sans ; une boîte pilotée par `SetUvOffset` (une image d'une bande de quatre toutes les 0,5 s du temps du monde). Actions `UvScroll.Pause` (M, manette X : échelle de temps 0 ou 1, rendue à `Clean`) et `UvScroll.Wrap` (F, manette Y) ajoutées à `demos-input.buttonsMapping`. Variable `CASAENGINE_UV_SCROLL_DEMO_PAUSED=1` : démarrage en pause, pour une vérification par captures.
  - Constat : un maillage construit depuis une primitive a `MaterialSlotIndex = -1`, donc aucune surcharge de décalage ne l'atteint ; la démo lui donne le slot 0. Documenté dans `material-uv-transform.md`.
  - Documentation : `docs/engine/material-uv-transform.md` (nouveau, listé dans `docs/engine/README.md`) ; `demos-main-menu.md` (thème Rendering, variable de pause) ; renvois dans `pbr-rendering.md` et `lit-detail-texture.md`.
  - Validation : builds des deux solutions, 0 erreur. Tests : 12 341 sur 12 342, l'échec est `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (allocation instable en parallèle, réussi seul, déjà vu en T1.6 avant la démo) ; `DemoInputConfigurationTests` et `DemoMainMenuTests` réussis. Captures de la démo à 2 s et 5 s : code 0, aucun avertissement ; images différentes (défilement) ; regardées : la grille et son ombre, le panneau bouclé qui ne montre que sa zone jaune, le panneau non bouclé qui montre le magenta, la bande à l'image 4 puis 2. En pause (`CASAENGINE_UV_SCROLL_DEMO_PAUSED=1`), captures à 2 s et 5 s identiques au pixel près. `CASAENGINE_DEMO_CYCLE=30` : `result=PASS steps=201 failedChecks=0 errors=0`. `check-docs --strict` : 0 violation.
  - **Reste 🧪** : les touches de pause et de bouclage n'ont pas été pressées à la main dans la fenêtre (la pause l'a été par la variable de démarrage, qui pose la même échelle de temps).

---

## Phase 2 — Sol le plus proche parmi des étages

Ordre d'exécution : T2.1 → T2.8. A2 est porté par T2.3 et T2.4, A3 par T2.5 et T2.6 ; le contrôleur (T2.7) vient après, pour profiter des deux. **État au 2026-12-21 : phase faite** ; T2.8 reste 🧪 (touches de la démo non pressées à la main). A4 ajouté le 2026-12-22 : T2.9 → T2.11, faites le même jour.

### ✅ T2.1 — ADR de la requête d'étage

- Objectif : enregistrer D8 → D11.
- Fichiers : `docs/decisions/0326-nearest-floor-query-of-the-triangle-field.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` qui complète [ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md) sans la remplacer : la règle de `FindGround` reste. Établir en même temps ce que montre la vue de débogage du contrôleur (D11).
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the nearest floor query of the triangle field`
- **Fait le 2026-12-21.** [ADR-0326](../decisions/0326-nearest-floor-query-of-the-triangle-field.md) (`Proposed`), 0326 revérifié libre sur toutes les branches locales et distantes. D11 établi : la vue de débogage du contrôleur est `CharacterControllerDebugSnapshot` (normale, pente, collider, déplacements) ; elle ne montre ni la hauteur ni le triangle sondés, et le contrôleur ne dessine rien : rien n'est ajouté. Réponse de l'auteur à O15 consignée (voie (a), par groupe seulement). `check-docs --strict` : 0 violation.

### ✅ T2.2 — Requête du maillage et du champ

- Objectif : `FindNearestGround` et `TrySampleNearestGround`.
- Fichiers : `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs`, `TriangleMeshCollisionField.cs`, `CasaEngine.Tests/Physics/CollisionTriangleMeshTests.cs`, `TriangleMeshTestData.cs`.
- Étapes : implémenter D8 et D9 sans allocation, en réutilisant le test d'appartenance de `FindGround`.
- Tests : deux et trois étages superposés ; point juste au-dessus de l'étage bas et loin sous l'étage haut ; point plus près de l'étage haut ; égalité exacte (l'étage du dessous l'emporte) ; bornes `maxAbove` et `maxBelow` ; triangle inactif ou masqué (même filtre que `Sample`) ; point hors du maillage ; test d'allocation.
- Validation : builds, tests.
- Commit : `feat(physics): query the nearest floor of a triangle field above or below a height`
- **Fait le 2026-12-21.**
  - Code : `CollisionTriangleMesh.FindNearestGround` (interne, comme `FindGround` ; même test d'appartenance ; comparaison écrite pour refuser un `delta` non numérique) ; `TriangleMeshCollisionField.TrySampleNearestGround` (public, lève `ArgumentOutOfRangeException` pour une borne négative ou non numérique ; échantillon construit par `CreateSample`, partagé avec `Sample`).
  - Tests : `CollisionTriangleMeshTests` (4 cas : deux étages, trois étages, égalité exacte et étages confondus, bornes, hors du maillage, hauteur non numérique) ; `TriangleMeshCollisionFieldSamplingTests` (4 cas : étage au-dessus rendu, `TrySampleGround` inchangé, triangle inactif ou masqué non praticable, bornes refusées, zéro allocation). Données : `TriangleMeshTestData.StackedSquares`.
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements). Tests : 12 349 sur 12 350 ; l'échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (240 octets, déjà vu en T1.6 et T1.7) passe seul (27 sur 27). `check-docs --strict` : aucune violation sur les fichiers du commit (les seuls constats, deux brouillons d’ADR des tâches suivantes non indexés, ne sont pas dans le commit).

### ✅ T2.3 — ADR du groupe coupé (A2)

- Objectif : enregistrer D22 et D23, une fois O15 tranché.
- Fichiers : `docs/decisions/0327-disabled-collision-groups-are-ignored-by-ground-queries.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` qui complète ADR-0282 : sens d'un groupe coupé, différence avec l'activation actuelle (sol trouvé mais non praticable), état capturé et restauré, sources Unity (`Collider.enabled`) et Godot (`CollisionShape3D.disabled`) à lire et citer. Si O15 n'a pas de réponse : ⚠️ Blocked.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the disabled collision groups of the triangle field`
- **Fait le 2026-12-21.** [ADR-0327](../decisions/0327-disabled-collision-groups-are-ignored-by-ground-queries.md) (`Proposed`), numéro revérifié libre. Sources lues le 2026-12-21 et citées : Unity `Collider.enabled` (« Enabled Colliders will collide with other Colliders, disabled Colliders won't. », <https://docs.unity.com/en-us/engine/current/script-reference/unityengine/collider/enabled>) et Godot `CollisionShape3D.disabled` (« A disabled collision shape has no effect in the world. », <https://docs.godotengine.org/en/stable/classes/class_collisionshape3d.html>). L'ADR fixe l'API de la voie (a) d'O15 (`SetGroupCollisionEnabled`, `IsGroupCollisionEnabled`, `IsTriangleCollisionEnabled`) et précise ce que « ignoré » veut dire pour chaque requête : sol et étage le plus proche sautés, localisation de `Locate` et `Move` (un indice qui finit sur un groupe coupé retombe sur la recherche spatiale), entrée refusée (`IsWalkableTriangle`, `CanEnter`) et mur dans `TriangleMeshLocator.TryWalk` ; vue de débogage. `check-docs --strict` : 0 violation.

### ✅ T2.4 — Groupe coupé ignoré par les requêtes de sol (A2)

- Objectif : D22.
- Fichiers : `CollisionTriangleMesh.cs` (filtre passé à `FindGround` et `FindNearestGround`), `TriangleMeshCollisionField.cs`, `TriangleMeshCollisionField.Mover.cs` (`Locate`), `TriangleMeshCollisionFieldState.cs` ; tests de `CasaEngine.Tests/Physics/`.
- Étapes : ajouter l'état, l'API runtime et le filtre ; garder le comportement actuel bit pour bit quand aucun groupe n'est coupé.
- Tests : un balcon d'un groupe coupé laisse voir l'étage du dessous pour `TrySampleGround`, `TrySampleNearestGround` et `Locate` ; rétablir le groupe rend le balcon ; capture et restauration ; `ResetState` ; un personnage ne se pose plus sur un groupe coupé ; test d'allocation.
- Validation : builds, tests.
- Commit : `feat(physics): ignore the disabled collision groups in the ground queries`
- **Fait le 2026-12-21.**
  - API publique : `TriangleMeshCollisionField.SetGroupCollisionEnabled(int group, bool enabled)`, `IsGroupCollisionEnabled(int group)`, `IsTriangleCollisionEnabled(int triangle)`, `CollisionDisabledTriangleColor` ; `TriangleMeshCollisionFieldState.IsGroupCollisionEnabled(int group)`.
  - Code : tableau `bool[]` des groupes coupés dans le champ, passé au maillage (paramètre optionnel `disabledGroups` de `FindGround`, `FindNearestGround` et `FindTriangle`, `null` par défaut : aucun appelant existant ne change) ; `Locate` : un indice qui finit sur un groupe coupé retombe sur la recherche spatiale, filtrée elle aussi ; `IsWalkableTriangle` (donc `CanEnter`) faux pour un groupe coupé ; `TriangleMeshLocator.TryWalk` : arête vers un groupe coupé = mur ; capture, restauration et `ResetState` ; vue de débogage (étoile violette, arêtes en mur). `SetGroupActive` inchangé.
  - Tests : `TriangleMeshCollisionFieldGroupCollisionTests` (8 cas : balcon coupé puis rétabli pour `TrySampleGround` (deux surcharges), différence avec l'activation, `TrySampleNearestGround`, `Locate` avec et sans indice, sous tous les étages, `Move` hors du champ, entrée refusée et mur de `TryWalk`, capture, restauration, `ResetState`, champs qui partagent le maillage, indices refusés, zéro allocation) ; `TriangleMeshCollisionFieldDebugTests` (1 cas) ; `CharacterControllerTriangleFieldTests` (2 cas, modes `Footprint` et `TriangleMover` : un personnage posé sur un balcon coupé tombe sur l'étage du dessous et s'y pose).
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 361 sur 12 361. `check-docs --strict` : 0 violation.

### ✅ T2.5 — ADR de la priorité de repli (A3)

- Objectif : enregistrer D24 et D25.
- Fichiers : `docs/decisions/0328-fallback-triangles-of-the-nearest-floor-query.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` avec la justification de D24 (propriété runtime, format inchangé) et l'option écartée (version 3 du format avec un octet de priorité), et la définition testable de D25.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the fallback triangles of the nearest floor query`
- **Fait le 2026-12-21.** [ADR-0328](../decisions/0328-fallback-triangles-of-the-nearest-floor-query.md) (`Proposed`), numéro revérifié libre. Format `.collisionMesh` inchangé (D24) : aucune version 3. Précisions consignées : `IsTriangleFallback(int triangle)` en lecture, `MarkFallbackTrianglesFromFlags` marque sans effacer les autres, `TriangleMeshCollisionFieldState.IsTriangleFallback`, un groupe coupé (ADR-0327) n'est pas un candidat qui fait perdre un triangle de repli, vue de débogage (`FallbackTriangleColor`). `check-docs --strict` : 0 violation.

### ✅ T2.6 — Triangles de repli (A3)

- Objectif : D24 et D25.
- Fichiers : `CollisionTriangleMesh.cs`, `TriangleMeshCollisionField.cs`, `TriangleMeshCollisionFieldState.cs` ; tests.
- Étapes : état de repli par triangle, `SetTriangleFallback`, `MarkFallbackTrianglesFromFlags`, règle de D25 dans `FindNearestGround`.
- Tests : un triangle de repli touché sur son bord perd contre un autre candidat ; il est retenu seul ; touché à l'intérieur, il est un candidat ordinaire ; le point exactement à `±Tolerance` du bord ; marquage par masque de drapeaux ; capture et restauration ; `FindGround` inchangé ; test d'allocation.
- Validation : builds, tests.
- Commit : `feat(physics): give the fallback triangles the lowest priority on their edge`
- **Fait le 2026-12-21.**
  - API publique : `TriangleMeshCollisionField.SetTriangleFallback(int triangle, bool fallback)`, `IsTriangleFallback(int triangle)`, `MarkFallbackTrianglesFromFlags(uint flagMask)`, `FallbackTriangleColor` ; `TriangleMeshCollisionFieldState.IsTriangleFallback(int triangle)`. Format `.collisionMesh` inchangé.
  - Code : tableau `bool[]` des triangles de repli dans le champ, passé à `FindNearestGround` (paramètre optionnel `fallbackTriangles`) ; `CollisionTriangleMesh.IsTouchedOnEdge` (plus petite distance signée aux arêtes au plus `Tolerance`, appelée seulement pour un triangle qui contient déjà le point) ; la requête garde deux meilleurs, l'ordinaire et le repli touché sur son bord, et ne rend le second que sans le premier ; capture, restauration, `ResetState` ; étoile cyan dans la vue de débogage. `FindGround` n'est pas touché.
  - Tests : `TriangleMeshCollisionFieldFallbackTests` (10 cas, tolérance 0,25 exacte en binaire : sans repli le plan le plus proche gagne au bord ; repli touché sur son bord perdant, y compris à exactement `+Tolerance` et `−Tolerance` de l'arête ; touché à l'intérieur (deux tolérances) candidat ordinaire ; retenu seul, ou quand l'autre candidat sort des bornes ; un groupe coupé n'est pas un candidat ; `TrySampleGround` inchangé ; marquage par masque de drapeaux sans effacement ; capture, restauration, `ResetState` ; indices refusés ; zéro allocation) ; `TriangleMeshCollisionFieldDebugTests` (1 cas).
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 372 sur 12 372. `check-docs --strict` : 0 violation.

### ✅ T2.7 — Option du contrôleur en mode `Footprint`

- Objectif : `FieldGroundSelection` (D10).
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs`, `CharacterControllerComponent.cs` (`IsHorizontalMoveBlocked` `:1467-1500`, `TryUpdateGroundFromField` `:1651-1710`, `TryProbeFieldMaxGroundHeight` `:1719-1752`), un nouvel enum, `CasaEngine.Tests/Physics/CharacterFieldMoveModeTests.cs`, `CharacterControllerSettingsTests.cs`.
- Étapes :
  1. Ajouter le réglage et sa sérialisation, omise au défaut.
  2. Brancher les deux sites sur la nouvelle requête quand l'option, le mode et le champ le permettent ; garder le chemin actuel bit pour bit sinon.
  3. Journaliser une seule fois une option sans effet.
- Tests : avec `AtOrBelowProbe`, résultats identiques aux tests existants ; avec `NearestToFoot`, un personnage sous un balcon dont le plancher est à moins de `StepHeight` au-dessus du pied reste sur l'étage bas, et sur l'étage haut il n'est pas repris par l'étage bas ; une marche normale monte comme avant ; sérialisation aller-retour.
- Validation : builds, tests.
- Commit : `feat(character): choose the nearest floor to the foot in footprint mode`
- **Fait le 2026-12-21.**
  - API publique : enum `CharacterFieldGroundSelection` (`AtOrBelowProbe` = 0, défaut ; `NearestToFoot` = 1) ; `CharacterControllerSettings.FieldGroundSelection`, lu depuis `field_ground_selection` (par son nom, refus d'un nom inconnu ou d'un nombre comme `field_move_mode`), copié par `Clone`, vérifié par `Validate`, écrit par `EditorEntityJsonSerializer` seulement quand il ne vaut pas `AtOrBelowProbe`.
  - Code (`CharacterControllerComponent`) : `ResolveNearestFloorField` (option, mode `Footprint` et `TriangleMeshCollisionField`) ; `IsHorizontalMoveBlocked` sonde chaque coin au pied avec `TrySampleNearestGround(StepHeight, float.MaxValue)` ; la pose au sol passe par `TryProbeFieldNearestGroundHeight` (coins au pied après le pas, même bornes, le plus haut des coins), puis la bande d'acceptation existante ; `ReportIgnoredGroundSelection`, appelé au début d'`Update`, écrit un seul avertissement par composant quand l'option est posée avec un autre mode ou un autre champ. Sans l'option, aucun chemin ne change.
  - Tests : `CharacterFieldMoveModeTests` (7 cas : sous un balcon bas, relevé dessus en `AtOrBelowProbe`, gardé sur l'étage bas en `NearestToFoot` ; sur le balcon, pas repris par l'étage bas ; marche sous le balcon sur l'étage bas ; une marche ordinaire montée dans les deux modes ; sans effet en `TriangleMover` avec un seul avertissement ; zéro allocation par `Update`) ; `CharacterControllerSettingsTests` (1 cas) ; `CharacterControllerComponentSerializationTests` (1 cas : clé omise au défaut, aller-retour sinon). Les tests existants (`AtOrBelowProbe`) passent sans changement.
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 381 sur 12 381. `check-docs --strict` : 0 violation.

### 🧪 T2.8 — Démo et documentation

- Objectif : montrer le choix d'étage, le groupe coupé et le repli.
- Fichiers : une variante de `TriangleCollisionFieldDemo.cs` (O8 : variante d'une démo existante), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/triangle-collision-field.md`, `docs/engine/walk-mesh.md` si concerné, `docs/engine/demos-main-menu.md`.
- Validation : démo regardée, les deux modes comparés, un groupe coupé et rétabli ; cycle `CASAENGINE_DEMO_CYCLE` ; `check_docs.py --strict`.
- Commit : `docs(physics): document the nearest floor query and add its demo`
- **Fait le 2026-12-21, sauf l'essai à la main des deux touches.**
  - Démo `Stacked floors` (`StackedFloorsDemo.cs`, thème Physics, après « Triangle collision field demo »), variante de `TriangleCollisionFieldDemo` : un sol à 0 et un plancher bas à 0,25 (groupe 1, pas de 0,3), une bande de triangles de repli au bord du plancher (drapeau libre 0x1 donné à `MarkFallbackTrianglesFromFlags`), pion en `Footprint`. Actions `StackedFloors.Selection` (G, manette X) et `StackedFloors.DeckCollision` (C, manette Y) ajoutées à `demos-input.buttonsMapping`. Variables `CASAENGINE_STACKED_FLOORS_DEMO_AUTOWALK=1`, `CASAENGINE_STACKED_FLOORS_DEMO_SELECTION=NearestToFoot`, `CASAENGINE_STACKED_FLOORS_DEMO_DECK_OFF=1` ; journal `[StackedFloorsDemo] …`.
  - Documentation : `triangle-collision-field.md` (requête de l'étage le plus proche avec exemple, triangles de repli et définition du bord, état de collision des groupes, `Locate`, option `FieldGroundSelection` et sa limite sur une rampe posée au-dessus d'un sol, vue de débogage, démo, limites ; `Verified against` mis à `10b133265`) ; `walk-mesh.md` (groupe coupé : pas trouvé par l'échantillonnage, mur pour `TryWalk`) ; `docs/engine/README.md` ; `demos-main-menu.md` (ligne Physics, où « Triangle collision field demo » manquait aussi, et variables de la démo).
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 380 sur 12 381 ; l'échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (allocation instable, vu en T1.6, T1.7 et T2.2) passe seul ; `DemoInputConfigurationTests` et `DemoMainMenuTests` réussis. Démo lancée trois fois (`CASAENGINE_START_DEMO="Stacked floors"`, marche automatique, capture à 5 s), code 0, aucun avertissement ni erreur : en `AtOrBelowProbe` le pion monte sur le plancher (hauteur 0,25, triangles de repli 5 et 4 puis plancher 3 et 2 dans le journal) ; en `NearestToFoot` il reste à 0,00 sous le plancher ; plancher coupé, il reste à 0,00, le plancher est barré de violet et ses arêtes sont rouges. Captures regardées, gardées hors du dépôt. `CASAENGINE_DEMO_CYCLE=30` : `result=PASS steps=205 failedChecks=0 errors=0` (201 étapes en T1.7, plus la nouvelle démo) ; 4 avertissements dans le journal, sans lien avec la phase (`CasaUIAssetProvider: cannot resolve UI image 'DockClose'` et `[FrozenFrame] Capture unavailable`, deux fois chacun) ; ils n'ont pas été comparés à un cycle de la base. `check-docs --strict` : 0 violation.
  - **Reste 🧪** : les touches G et C n'ont pas été pressées à la main dans la fenêtre (les deux états ont été posés par les variables de démarrage, qui appellent les mêmes méthodes).

### ✅ T2.9 — ADR des arêtes de repli et du départage dans l'ordre (A4)

- Objectif : enregistrer D26 et D27.
- Fichiers : `docs/decisions/0332-fallback-edges-and-triangle-order-tie-break.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` qui complète [ADR-0328](../decisions/0328-fallback-triangles-of-the-nearest-floor-query.md) : numérotation des arêtes, définition testable du bord avec le masque, défaut, fourniture du masque (état d'exécution, surcharge de `MarkFallbackTrianglesFromFlags`) avec sa justification et l'option écartée (version 3 du format, octet réservé de v2), règle du départage dans l'ordre et son défaut.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the fallback edges and the triangle order tie-break`
- **Fait le 2026-12-22.** [ADR-0332](../decisions/0332-fallback-edges-and-triangle-order-tie-break.md) (`Proposed`), 0332 revérifié libre sur toutes les branches locales et distantes. **Choix de la fourniture du masque : état d'exécution du champ, format inchangé** (enum à drapeaux `CollisionTriangleEdges`, `SetTriangleFallbackEdges` / `GetTriangleFallbackEdges`, surcharge `MarkFallbackTrianglesFromFlags(flagMask, edge0FlagMask, edge1FlagMask, edge2FlagMask)` qui lit les bits d'arêtes dans les drapeaux libres ; la surcharge d'ADR-0328 ne touche pas aux arêtes ; masque indépendant du drapeau de repli ; capture, restauration, `ResetState` à `All`). Justification : l'additif suffit, le jeu qui a des bits d'arêtes dans ses drapeaux les donne en un appel au chargement ; la version 3 du format (octet réservé de v2) est écartée comme pour ADR-0328. Départage : réglage `NearestGroundTieBreak` du champ (`BelowThenLowestIndex` par défaut, `TriangleOrder`), hors de l'état dynamique ; interprétation consignée : à égalité de `|delta|` seulement, le plus petit `|delta|` gagnant toujours. `check-docs --strict` : 0 violation.

### ✅ T2.10 — Arêtes de repli et départage dans l'ordre (A4)

- Objectif : D26 et D27.
- Fichiers : `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs`, `TriangleMeshCollisionField.cs`, `TriangleMeshCollisionFieldState.cs`, un nouvel enum des arêtes ; tests de `CasaEngine.Tests/Physics/`.
- Étapes : masque d'arêtes par triangle (défaut : les trois), API par triangle et surcharge de marquage depuis les drapeaux ; option de départage du champ ; règle dans `FindNearestGround` ; capture, restauration, remise à zéro.
- Tests : sans masque ni option, résultats identiques aux tests d'A3 ; point sur une arête hors masque : candidat ordinaire ; sur une arête du masque : perd ; masque vide ; marquage par bits d'arêtes ; départage activé (ordinaires : premier ; replis seuls : dernier) et désactivé ; capture, restauration, `ResetState` ; indices et valeurs refusés ; zéro allocation.
- Validation : builds, tests.
- Commit : `feat(physics): choose the fallback edges and the tie-break order of the nearest floor query`
- **Fait le 2026-12-22.**
  - API publique : enum à drapeaux `CollisionTriangleEdges` (`None`, `Edge0` = v0–v1, `Edge1` = v1–v2, `Edge2` = v2–v0, `All`) ; enum `NearestGroundTieBreak` (`BelowThenLowestIndex` = 0, défaut ; `TriangleOrder` = 1) ; `TriangleMeshCollisionField.GetTriangleFallbackEdges(int triangle)`, `SetTriangleFallbackEdges(int triangle, CollisionTriangleEdges edges)` (refuse un bit hors de `All`), `MarkFallbackTrianglesFromFlags(uint flagMask, uint edge0FlagMask, uint edge1FlagMask, uint edge2FlagMask)`, propriété `NearestGroundTieBreak` (refuse une valeur non définie) ; `TriangleMeshCollisionFieldState.GetTriangleFallbackEdges(int triangle)`.
  - Code : tableau `byte[]` des arêtes de repli dans le champ (`All` à la création et par `ResetState`, pris par la capture et la restauration), passé avec le départage à `CollisionTriangleMesh.FindNearestGround` (paramètres facultatifs : sans eux, comportement inchangé) ; surcharge interne `IsTouchedOnEdge(triangle, a, b, edges)` (distance à une arête du masque au plus `Tolerance` ; avec `All`, identique à la règle d'ADR-0328) ; en `TriangleOrder`, comparaison stricte pour les ordinaires (le premier reste) et large pour les replis seuls (le dernier remplace). `FindGround`, `TrySampleGround`, `Locate` et la vue de débogage ne changent pas.
  - Tests : `TriangleMeshCollisionFieldFallbackEdgeTests` (11 cas : défaut `All` et règle d'A3 inchangée ; arête hors masque candidat ordinaire, arête du masque perdante à ±`Tolerance` ; coin : une arête du masque suffit ; masque vide ; drapeau et masque indépendants ; marquage par bits d'arêtes, bits absents, surcharge courte qui garde les arêtes ; capture, restauration, `ResetState`, départage gardé ; valeurs refusées ; égalité ordinaire : dessous par défaut, premier en `TriangleOrder` ; replis seuls : dessous par défaut, dernier en `TriangleOrder` ; zéro allocation). Les tests d'A3 (`TriangleMeshCollisionFieldFallbackTests`) passent sans changement.
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements). Tests : 12 422 sur 12 423 ; l'échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (allocation instable connue) réussit seul (27 sur 27).

### ✅ T2.11 — Documentation des arêtes de repli et du départage (A4)

- Fichiers : `docs/engine/triangle-collision-field.md` ; la démo `Stacked floors` si un réglage y est utile.
- Validation : `check-docs --strict` ; démo lancée si elle change.
- Commit : `docs(physics): document the fallback edges and the tie-break order`
- **Fait le 2026-12-22.** `docs/engine/triangle-collision-field.md` : ADR-0332 dans la liste des décisions, arêtes de repli et départage dans « Nearest floor » avec exemple, état dynamique (arêtes capturées, restaurées, remises à `All` ; départage hors de l'état), limites (vue de débogage qui ne montre pas les arêtes), `Code` et `Verified against` (`9b5972c23`). **Démo non modifiée** (« si utile ») : la géométrie de la bande de repli de `Stacked floors` n'a pas été étudiée pour y montrer un masque ; les cas sont couverts par les tests unitaires de T2.10. `check-docs --strict` : 0 violation.

---

## Phase 3 — Décalage de profondeur par matériau

**État au 2026-12-22 : phase bloquée** à T3.2 (O17) ; T3.1 et T3.2 commitées (ADR et mesure), T3.3 et T3.4 non commencées, aucun code du moteur changé. **Débloquée le 2026-12-22** par les réponses à O17 (c, D28) et O16 (oui, D29) ; ordre : T3.2 (clôture), T3.3, T3.4, T3.5, T3.6. **Phase faite le 2026-12-22** (T3.1 → T3.6 ✅).

### ✅ T3.1 — ADR du décalage de profondeur

- Objectif : enregistrer D12 → D15.
- Fichiers : `docs/decisions/0329-material-depth-bias.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed`, avec la source Unity, la formule de MonoGame et l'option écartée : un décalage de `z` en espace de clip dans le VS, portable mais sans biais de pente et qui touche tous les shaders (à reconsidérer si T3.2 montre des unités incohérentes entre backends).
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the depth bias of materials`
- **Fait le 2026-12-21.** [ADR-0329](../decisions/0329-material-depth-bias.md) (`Proposed`), 0329 revérifié libre sur toutes les branches locales et distantes.
  - Lu dans les binaires MonoGame 3.8.5.1 (code intermédiaire lu avec ILSpy, `RasterizerState.PlatformApplyState`) : DesktopGL appelle `glPolygonOffset(SlopeScaleDepthBias, DepthBias × k)` ; WindowsDX construit une fois, au premier usage, un état Direct3D 11 avec `DepthBias = (int)(DepthBias × k)` et sans borne ; `k` vaut 32 768 en `Depth16`, 8 388 608 en `Depth24` et `Depth24Stencil8`, 0 sans profondeur, selon le format actif. Un état qui n'est pas un préréglage est lié au premier `GraphicsDevice` qui l'utilise : il n'est plus modifiable, et le lier à un autre appareil lève une exception. Le cache est donc à l'échelle du processus, comme les états de `CasaMonoGameRenderInterop`.
  - Précisions consignées dans l'ADR : une valeur non finie est refusée ; le chemin des modèles à squelette utilise le préréglage sans biais (O10) ; le format JSON d'exécution de `MaterialBase` ne porte pas le biais (comme pour les UV en T1.2).
  - Écart à D15 : la commande distante `material.set_property` n'édite que les propriétés de la définition, pas les états de rendu (elle ne pose pas `rasterizer_state` aujourd'hui) ; le biais s'écrit donc dans le `.material` seulement. Aucune commande nouvelle n'est ajoutée (voir O16).
  - Validation : `check-docs --strict` : 0 violation.

### ✅ T3.2 — Mesure du biais sur les deux backends

- Objectif : savoir ce que vaut une unité de `DepthBias` en `DesktopGL` et en `Windows`, et si MonoGame accepte un `RasterizerState` créé à la compilation puis lié plusieurs fois.
- Fichiers : un test GPU dans `CasaEngine.Tests/Rendering/` : deux quads coplanaires, un biais croissant, lecture de la profondeur ou de la couleur gagnante.
- Étapes : mesurer, noter le résultat sous la tâche, et fixer l'unité de D12. Si les deux backends ne donnent pas un résultat cohérent ou si la mesure est impossible : ⚠️ Blocked, O9.
- Validation : test vert sur le backend des tests ; résultat noté pour l'autre, ou 🧪 avec la raison.
- Commit : `test(rendering): measure the rasterizer depth bias on the graphics backend`
- **Mesure faite le 2026-12-22 ; tâche bloquée : les deux backends diffèrent sur le terme constant (O17).**
  - Méthode : `CasaEngine.Tests/Rendering/RasterizerDepthBiasProbe.cs` dessine un plan de référence rouge sans biais, puis dans chaque colonne d'une cible 64 × 8 une bande verte du même plan reculée de `colonne × pas` en profondeur de fenêtre, avec l'état mesuré et le test de profondeur par défaut (moins ou égal). Le nombre de colonnes vertes, fois le pas, borne le décalage vers la caméra à un pas près. Matrices identité : la profondeur d'espace de clip est la profondeur de fenêtre.
  - DesktopGL (backend des tests) : `RasterizerDepthBiasGpuTests`, 4 tests verts. WindowsDX : la même sonde compilée dans un programme console temporaire hors du dépôt, avec `MonoGame.Framework.WindowsDX` 3.8.5.1 (déjà dans le cache NuGet ; aucune dépendance ajoutée au dépôt). Même machine pour les deux : AMD Radeon RX 9060 XT.
  - Résultats, décalage en profondeur de fenêtre :

    | Terme | DesktopGL | WindowsDX |
    |---|---|---|
    | `DepthBias`, `Depth24` et `Depth24Stencil8` (biais −4e-3, −1e-3, −1e-5, −1e-6) | 1,97 à 2,02 par unité | 0,47 à 0,52 par unité |
    | `DepthBias`, `Depth16` (−4e-3, −1e-3) | 0,98 à 1,03 par unité | 0,47 à 0,52 par unité |
    | `SlopeScaleDepthBias` (−1 et −0,5, pente de ±0,2 sur la cible) | 1,00 à 1,06 × `m` | 1,00 à 1,06 × `m` |

  - Communs aux deux backends : un biais négatif rapproche, un positif recule, sans biais la bande coplanaire gagne seule (test moins ou égal) ; le terme de pente vaut `SlopeScaleDepthBias × m` et n'agit pas sur un plan de face ; le décalage constant est proportionnel au biais (même nombre de colonnes de −4e-3 à −1e-6) ; un état créé une fois et lié plusieurs fois, en alternance avec un préréglage, donne le même résultat ; le modifier après liaison lève `InvalidOperationException`.
  - Écart : pour le terme constant, DesktopGL donne 4 fois WindowsDX en 24 bits et 2 fois en 16 bits, et dépend du format de profondeur ; WindowsDX n'en dépend pas. Le code lu de MonoGame multiplie pourtant le biais par le même `k` sur les deux backends (T3.1) ; l'écart viendrait donc de la « plus petite différence résoluble » que chaque API applique à cette valeur, que la spécification OpenGL laisse à l'implémentation (hypothèse, non vérifiée sur une autre carte). La mesure ne couvre qu'une carte et un pilote par backend.
  - Le test ne fige que ce qui est commun aux deux backends ; l'unité est écrite dans la sortie du test, pas vérifiée.
  - Validation : `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur ; `RasterizerDepthBiasGpuTests` : 4 sur 4. ADR-0329 complétée par la mesure. `check-docs --strict` : 0 violation.
  - **Arrêt de la phase 3** : T3.3 et T3.4 ne sont pas commencées ; aucun code du moteur n'est changé.
  - **Clôture le 2026-12-22** (réponse (c) à O17, D28) : l'unité de D12 est fixée comme « dépendante du backend et du format de profondeur », la mesure restant un exemple d'une machine. [ADR-0329](../decisions/0329-material-depth-bias.md) mise à jour : décision D28, repli en espace de clip écarté par l'auteur, conséquence sur la portabilité de `depth_bias`, et citations lues le 2026-12-22 de `glPolygonOffset` (<https://registry.khronos.org/OpenGL-Refpages/gl4/html/glPolygonOffset.xhtml> : « implementation-specific value ») et du biais de Direct3D 11 (<https://learn.microsoft.com/en-us/windows/win32/direct3d11/d3d10-graphics-programming-guide-output-merger-stage-depth-bias> : `r` dépend du format de profondeur), à côté de la page d'Unity déjà citée. `check-docs --strict` : 0 violation.

### ✅ T3.3 — Données, cache des états et passes

- Objectif : D12 → D14.
- Fichiers :
  - `CasaEngine/Framework/Materials/Runtime/MaterialAsset.cs`, `MaterialBase.cs` ;
  - `CasaEngine/Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs` ;
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs`, `CompiledMaterial.cs` ;
  - un cache d'états biaisés (nouveau, dans `Rendering/Draw/`) ;
  - `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs` ;
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`:1114`).
- Étapes :
  1. Lire et écrire les deux champs, omis à 0.
  2. Créer à la compilation l'état biaisé partagé par triplet.
  3. Dans `ShadowPass`, retirer le biais du matériau (D14).
- Tests : aller-retour de sérialisation, `.material` existant inchangé à l'octet ; deux matériaux égaux partagent la même référence d'état ; la passe d'ombres reçoit un état sans biais ; test d'allocation du dessin.
- Validation : builds, tests ; démos statiques identiques au pixel près contre T0.1.
- Commit : `feat(materials): add the depth bias of materials`
- **Fait le 2026-12-22.**
  - API publique : `MaterialAsset.DepthBias` et `SlopeScaleDepthBias` (`float`, défaut 0, valeur non finie refusée par `ArgumentOutOfRangeException`), sérialisés en `depth_bias` et `slope_scale_depth_bias` seulement quand ils ne valent pas 0 ; `MaterialBase.DepthBias`, `SlopeScaleDepthBias` et `DepthBiasedRasterizerState` (lecture, recalculé quand l'état ou un terme change) ; `CompiledMaterial.DepthBiasedRasterizerState` (nouveau paramètre facultatif en fin de constructeur, `RasterizerState` par défaut) ; `DepthBiasRasterizerStateCache.Get(RasterizerState source, float depthBias, float slopeScaleDepthBias)` (statique, à l'échelle du processus, verrouillé, la source elle-même sans biais).
  - Écart de forme à D13, même effet : `RasterizerState` du matériau et du matériau compilé **reste le préréglage sans biais** (ombres, modèles à squelette, nom écrit dans le format JSON d'exécution), et l'état biaisé est une propriété à part. Les sites choisissent par `MaterialRasterizerStates` (interne) : avec biais pour `RenderStateCache.Apply(in RenderItem)` (passe de couleur et groupes instanciés des modèles statiques) et `SceneDepthPass` ; sans biais pour `ShadowPass` (D14) et les surcharges de `RenderStateCache.Apply` par matériau seul, celles du chemin à squelette (O10). Aucun shader touché.
  - Tests : `MaterialDepthBiasTests` (11 cas : sauvegarde sans clé et relecture identique, aller-retour de chaque terme écrit seul, valeurs non finies refusées par l'asset, le matériau et le cache, préréglage gardé sans biais, copie biaisée du préréglage partagée par deux matériaux égaux et distincte pour un autre biais, recalcul au changement, choix des passes, zéro allocation de la recherche) ; `MaterialDepthBiasGpuTests` (1 cas : `RenderStateCache` pose l'état biaisé pour un élément de rendu et le préréglage pour un matériau seul).
  - Validation : builds des deux solutions, 0 erreur. Tests : 12 407 sur 12 407. Non-régression des démos statiques : aucun matériau existant n'a de biais, l'état choisi est donc la même référence de préréglage qu'avant ; les captures de T0.1, gardées hors du dépôt, n'ont pas été retrouvées : la comparaison au pixel est remplacée par le cycle des démos de T3.4.

### ✅ T3.4 — Démo et documentation

- Fichiers : `CasaEngine.Demos/Demos/DepthOffsetDemo.cs` (nouveau), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/materials-workflow.md`, `docs/engine/demos-main-menu.md`.
- Étapes : une route coplanaire au sol, une touche qui active ou coupe le biais, SSAO actif pour voir la prépasse.
- Validation : démo regardée ; cycle `CASAENGINE_DEMO_CYCLE` ; `check-docs --strict`.
- Commit : `docs(materials): document the depth bias and add its demo`
- **Fait le 2026-12-22.**
  - Démo `Depth offset` (`DepthOffsetDemo.cs`, thème Rendering, après « UV scroll ») : une route et un passage piéton dans le plan du sol (autres tailles, donc autre triangulation), une boîte posée sur la route, SSAO et ombres actifs ; biais des deux matériaux de la route `-2e-05` et `-1` ; action `DepthOffset.Bias` (B, manette X) ajoutée à `demos-input.buttonsMapping` ; variable `CASAENGINE_DEPTH_OFFSET_DEMO_BIAS_OFF=1`.
  - Écart au plan : la documentation est un nouveau document en anglais, `docs/engine/material-depth-bias.md` (listé dans `docs/engine/README.md`), au lieu d'une section de `materials-workflow.md`, écrit en français ; celui-ci y renvoie dans « Documents associes ». `demos-main-menu.md` : ligne Rendering et variable.
  - Validation : build de `CasaEngine.Demos`, 0 erreur ; `DemoInputConfigurationTests` et `DemoMainMenuTests` : 25 sur 25. Démo lancée deux fois (`CASAENGINE_START_DEMO="Depth offset"`, capture à 4 s), code 0, aucun avertissement ni erreur dans `log.txt` : avec biais, la route et le passage sont entiers ; sans biais, des bandes du sol traversent la route sur toute sa longueur (z-fighting), la boîte et son ombre inchangées. Captures regardées, gardées hors du dépôt. `CASAENGINE_DEMO_CYCLE=30` : `result=PASS steps=209 failedChecks=0 errors=0` (205 + la nouvelle démo), les 4 mêmes avertissements qu'en T2.8 et T4.3. `check-docs --strict` (complet) : 0 violation.
  - **Reste à la main** : la touche B n'a pas été pressée dans la fenêtre (les deux états ont été posés par la variable de démarrage, qui appelle la même méthode).

### ✅ T3.5 — ADR de la commande distante des états de rendu (O16)

- Objectif : enregistrer D29.
- Fichiers : `docs/decisions/0331-remote-command-for-material-render-states.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` qui complète ADR-0093 (commandes de l'éditeur) et ADR-0329 : nom, paramètres, bornes, historique, lecture par `material.get`, états non couverts.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the remote command of the material render states`
- **Fait le 2026-12-22.** [ADR-0331](../decisions/0331-remote-command-for-material-render-states.md) (`Proposed`), 0331 revérifié libre sur toutes les branches locales et distantes. Bornes fixées : `depth_bias` dans [-1, 1] (une unité déplace de 0,5 à 2 la profondeur de fenêtre mesurée, donc 1 dépasse déjà toute la plage), `slope_scale_depth_bias` dans [-100, 100] ; un fichier écrit à la main peut garder des valeurs finies plus larges. Noms comparés sans casse et rangés dans leur graphie canonique ; aucun changement si un argument est refusé. `check-docs --strict` : 0 violation.

### ✅ T3.6 — Commande distante des états de rendu (O16)

- Objectif : D29.
- Fichiers : `CasaEngine.Editor/Remote/EditorRemoteMaterialCommands.cs`, `EditorRemoteControl.cs` (hôte), `CasaEngine.Editor/GameEditor.Remote.cs`, `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` (application par l'historique) ; `CasaEngine.Tests/Editor/Remote/` (`RemoteTestHost.cs`, tests de la commande), tests du panneau ; `docs/editor/editor-remote-control.md`.
- Étapes : lecture et écriture des six états par le panneau ouvert, en une entrée d'historique ; validation des noms et des bornes ; commande et ajout `render_states` à `material.get` ; documentation.
- Tests : commande (champs facultatifs, au moins un exigé, noms refusés, nombres non finis ou hors bornes refusés, mode Play refusé) ; panneau (valeurs posées, annulées et rétablies, fichier sauvegardé avec `depth_bias`).
- Validation : builds, tests, `check-docs --strict`.
- Commit : `feat(editor): set the render states of a material from the remote control`
- **Fait le 2026-12-22.**
  - Commande `material.set_render_states` : `asset` (obligatoire), `blend_state`, `depth_stencil_state`, `rasterizer_state`, `sampler_state` (chaînes, noms autorisés de `MaterialAsset`, sans casse), `depth_bias` ([-1, 1]) et `slope_scale_depth_bias` ([-100, 100]) ; au moins un état ; les autres gardent leur valeur ; rien ne change si un argument est refusé ; mode Play refusé ; une entrée d'historique « Set render states ». Elle rend `render_states`. `material.get` rend en plus `render_states`.
  - API de l'éditeur : `MaterialAssetInspectorPanel.RenderStateSnapshot` (enregistrement des six états), `GetRenderStates()`, `TryApplyRenderStates(RenderStateSnapshot, out string)` ; `IEditorRemoteHost.GetMaterialRenderStates(Guid)` et `TrySetMaterialRenderStates(Guid, RenderStateSnapshot, out string)` (hôte de l'éditeur et hôte de test) ; constantes `EditorRemoteMaterialCommands.MaxDepthBias` et `MaxSlopeScaleDepthBias`.
  - Documentation : `docs/editor/editor-remote-control.md` (ligne de la commande, `render_states` de `material.get`, ADR-0331) ; `docs/engine/material-depth-bias.md` (renvoi).
  - Tests : `EditorRemoteMaterialCommandsTests` (3 cas : fusion avec les états courants et résultat, terme omis gardé ; appel vide, nom inconnu, borne dépassée, nombre en texte et mode Play refusés sans appel à l'hôte ; `material.get` rend les états) ; `MaterialInspectorPanelTests` (2 cas : une entrée d'historique annulée puis rétablie, nom rangé dans sa graphie canonique, fichier sauvegardé avec `depth_bias` ; états refusés sans changement ni entrée d'historique).
  - Validation : builds des deux solutions, 0 erreur (246 et 449 avertissements ; le 246ᵉ venait de la démo de T3.4, corrigé par le commit `fix(demos)` qui précède, retour à 245). Tests : 12 411 sur 12 412 ; l'échec `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (allocation instable connue) réussit seul (30 sur 30). `check-docs --strict` : 0 violation. Commande non essayée dans un éditeur lancé (les tests passent par l'hôte de test et le panneau réel sans fenêtre).

---

## Phase 4 — Arguments du lanceur

**État au 2026-12-22 : phase faite** (T4.1 → T4.3 ✅).

### ✅ T4.1 — ADR des arguments de lancement

- Objectif : enregistrer D16 → D20.
- Fichiers : `docs/decisions/0330-launch-arguments-reach-the-gameplay-code.md` (numéro à revérifier), `docs/decisions/README.md`.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record how launch arguments reach the gameplay code`
- **Fait le 2026-12-22.** [ADR-0330](../decisions/0330-launch-arguments-reach-the-gameplay-code.md) (`Proposed`), 0330 revérifié libre sur toutes les branches locales et distantes. Précisions consignées : sans argument, le lanceur écrit une erreur claire dans le journal et sur la sortie d'erreur et sort avec le code 1 ; `LaunchArguments` refuse `null`, garde une copie de la liste reçue et est copié par `Clone` ; `Load(string)` garde sa signature et passe des arguments vides avec le chemin de projet d'`EngineEnvironment` ; dans l'éditeur, les arguments sont vides à l'ouverture, en Play et au rechargement des scripts. `check-docs --strict` : 0 violation.

### ✅ T4.2 — Transmission

- Objectif : D16 → D18.
- Fichiers :
  - `CasaEngine.Launcher/Program.cs` ;
  - `CasaEngine/Framework/Application/EngineRuntimeContext.cs` ;
  - `CasaEngine/Engine/Plugins/AssemblyManager.cs`, `IPlugin.cs` (ou un fichier voisin pour `IPluginWithContext` et `PluginContext`) ;
  - `CasaEngine/Framework/Configuration/Project/ProjectSettingsHelper.cs` (passage du contexte) ;
  - le chemin de rechargement de l'éditeur (`EditorScriptReloadCoordinator.cs`), qui passe un contexte aux arguments vides ;
  - `CasaEngine.Tests/Configuration/` (nouveaux tests).
- Étapes :
  1. Le lanceur vérifie qu'il a au moins un argument (message clair sinon, au lieu de l'exception d'index d'aujourd'hui), copie les suivants dans le contexte et fixe `ContentPath` (D17).
  2. `AssemblyManager.Load` reçoit le contexte et appelle la bonne surcharge.
- Tests : un plugin de test qui implémente `IPluginWithContext` reçoit les arguments dans l'ordre ; un plugin `IPlugin` est toujours initialisé ; arguments vides par défaut ; `ContentPath` n'est pas pris dans les arguments de jeu.
- Validation : builds, tests ; lancement réel du lanceur avec deux arguments en plus (journal).
- Commit : `feat(launcher): pass the launch arguments to the gameplay code`
- **Fait le 2026-12-22.**
  - API publique : `EngineRuntimeContext.LaunchArguments` (`IReadOnlyList<string>`, vide par défaut, refuse `null` et un élément `null`, garde une copie en lecture seule, copié par `Clone`) ; `PluginContext(IReadOnlyList<string> launchArguments, string projectPath)` avec `LaunchArguments` et `ProjectPath` (`null` lu comme vide) ; `IPluginWithContext : IPlugin` avec `Initialize(PluginContext context)` ; `AssemblyManager.Load(string fileName, PluginContext context)`. `Load(string fileName)` garde sa signature (arguments vides, chemin d'`EngineEnvironment`).
  - Code : `AssemblyManager.InitializePlugin` (interne) appelle `Initialize(PluginContext)` pour un `IPluginWithContext`, `Initialize()` sinon ; `ProjectSettingsHelper.Load` passe les arguments et le chemin de son contexte ; `CasaEngineGame.ResolveContentPath` (interne, extrait du bloc `#if !FINAL` sans changer son effet) : un `ContentPath` posé par l'hôte gagne, sinon `args[2]`, sinon `AppContext.BaseDirectory/Content`. Lanceur : `Main` rend un code ; sans argument, erreur claire dans le journal et sur la sortie d'erreur, code 1 (au lieu de l'exception d'index) ; `args[1..]` vont dans `LaunchArguments` ; `ContentPath` posé à `AppContext.BaseDirectory/Content` avant `Run` (D17).
  - Écart au plan : `EditorScriptReloadCoordinator` n'est pas touché. Il appelle `Load(string)`, qui passe déjà des arguments vides (D19) ; l'éditeur ouvre le projet avec son propre contexte, dont les arguments sont vides.
  - Constat hors tâche, non modifié : `CasaEngine.Launcher/Program.cs` garde une ligne commentée préexistante avec un chemin de projet local en dur.
  - Tests : `LaunchArgumentsTests` (10 cas : contexte vide par défaut, `null` refusé, copie dans l'ordre et clones ; plugin avec contexte qui reçoit arguments et chemin sans appel d'`Initialize()` ; plugin sans contexte initialisé comme avant ; `PluginContext` ; assemblage de jeu compilé à la volée, avec et sans contexte, et surcharge sans contexte qui passe des arguments vides ; chargement de projet qui transmet les arguments de son contexte ; `ContentPath` posé par l'hôte jamais remplacé par un argument de jeu ; lecture par position gardée sans lui).
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 393 sur 12 395 ; les deux échecs sont les tests d'allocation instables `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` et `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate`, réussis seuls (27 sur 27, 30 sur 30). Lancement réel : `CasaEngine.Launcher.exe <…>/Projects/RPGDemo/RPGDemo.json --foo bar` charge le projet et le contenu par défaut ; son journal (8 lignes, dont l'avertissement préexistant « No camera found in the world TitleScreenWorld ») est le même que sans les deux arguments ; sans argument : message d'usage et code 1.

### ✅ T4.3 — Exemple et documentation

- Fichiers : un des plugins d'exemple (`Projects/*/Plugin.cs`) qui écrit ses arguments dans le journal ; le modèle d'échafaudage des nouveaux projets (`CasaEngine.EditorServices/Scaffolding/EditorGameplayProjectScaffolder.cs:211`, O13 : oui) ; `docs/editor/gameplay-csproj-scaffolding.md` ou un document `docs/engine/launch-arguments.md`, listé dans son index.
- Validation : lancement réel ; `check-docs --strict`.
- Commit : `docs(launcher): document the launch arguments of the gameplay code`
- **Fait le 2026-12-22.**
  - Exemple : `Projects/CasaEngine.RPGDemo/Plugin.cs` implémente `IPluginWithContext` et écrit `[RPGDemo] Launch arguments (n): …` dans le journal. Modèle d'échafaudage (O13) : le `GamePlugin` généré implémente `IPluginWithContext`, avec `Initialize()` vide (non appelé) et `Initialize(PluginContext)` ; le commentaire en français du modèle est remplacé par des commentaires en anglais.
  - Documentation : `docs/engine/launch-arguments.md` (nouveau, listé dans `docs/engine/README.md`, section Gameplay and scripting) ; `docs/editor/gameplay-csproj-scaffolding.md` (pipeline, arborescence et code de départ ; document en français, modifié dans sa langue).
  - Tests : `EditorGameplayProjectScaffolderTests.Scaffold_GamePlugin_ImplementsThePluginWithContextAndCompiles` (le `GamePlugin.cs` généré compile avec Roslyn contre `CasaEngine.dll` et implémente `IPluginWithContext`).
  - Validation : builds des deux solutions, 0 erreur (245 et 449 avertissements, inchangés). Tests : 12 395 sur 12 396 ; l'échec `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (allocation instable) réussit seul (27 sur 27). Lancement réel : avec `--foo bar`, le journal commence par `[RPGDemo] Launch arguments (2): --foo bar`, puis le chargement habituel ; sans argument de jeu, `[RPGDemo] Launch arguments (0):`. `CASAENGINE_DEMO_CYCLE=30` : `result=PASS steps=205 failedChecks=0 errors=0`, les 4 mêmes avertissements qu'en T2.8 (`DockClose` et `[FrozenFrame] Capture unavailable`, deux fois chacun). `check-docs --strict` : 0 violation.

---

## Phase 5 — Nettoyage

### ✅ T5.1 — Commentaire et ligne commentée hors du code générique (D30)

- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs`, `CasaEngine.Launcher/Program.cs`.
- Étapes : reformuler le commentaire en gardant son information technique ; retirer la ligne commentée au chemin local ; recherche des termes interdits sur tout le dépôt (hors `bin/`, `obj/`, `MGUI/`, `NvgSharp/`), résultats notés dans le rapport sans modification.
- Validation : builds.
- Commit : `chore(engine): remove the references to other projects from two comments`
- **Fait le 2026-12-22.** Commentaire XML de `CharacterControllerComponent.GetCorners` (vers `:1016`) reformulé : la boîte de collision en virgule fixe 16.16, le bord lointain exclusif d'une unité, la dérive de l'ULP en `float32` jusqu'à environ 928 px et la correction par `MathF.BitDecrement` sont gardés ; la source et le nom d'un jeu cités dans ce même commentaire sont retirés. Ligne commentée au chemin local retirée de `CasaEngine.Launcher/Program.cs`. Builds des deux solutions : 0 erreur (245 et 449 avertissements). Recherche des termes interdits sur tout le dépôt (hors `bin/`, `obj/`, `MGUI/`, `NvgSharp/`) : résultats donnés dans le rapport de fin, rien d'autre modifié (hors périmètre).

---

## Points ouverts

### Réponses de l'auteur (2026-12-21)

| Réf | Sujet | Réponse | Effet |
|---|---|---|---|
| O1 | Transformation d'UV commune ou par texture ? | Une seule transformation par matériau. | D3, D21 |
| O2 | Horloge du défilement ? | Le temps du monde mis à l'échelle, qui s'arrête en pause. | D4 (cumulé par le monde ; chemin par la soumission du maillage) |
| O3 | API de surcharge sans allocation sur `StaticModelComponent` ? | Oui. | D5 |
| O4 | Modèles à squelette pour le décalage d'UV ? | Exclus (plus tard). | D6, D7 |
| O5 | `KHR_texture_transform` à l'import ? | Plus tard, hors plan. | Hors périmètre |
| O6 | Règle d'égalité de la requête d'étage ? | L'étage du dessous gagne, puis l'indice le plus bas. | D8 |
| O7 | Requête aussi sur `ICollisionField` ? | Non : sur le champ de triangles seulement. | D9 |
| O8 | Bornes de `NearestToFoot`, modes, démo ? | Bornée par `StepHeight` au-dessus, sans borne en dessous ; seulement en mode `Footprint` ; variante d'une démo existante. | D10, T2.8 |
| O9 | Unité du biais ? | Mesurer d'abord l'unité ; repli par décalage en espace de clip seulement si les deux backends diffèrent. | D12, T3.2 |
| O10 | Biais pour les modèles à squelette ? | Exclus. | D13 |
| O11 | La passe d'ombres ignore le biais du matériau ? | Confirmé. | D14 |
| O12 | Éditeur des états de rendu dans l'Inspector ? | Non. | D15 |
| O13 | Forme de l'API des arguments, modèle d'échafaudage ? | Liste de chaînes en lecture seule via l'interface optionnelle proposée ; le modèle d'échafaudage des nouveaux projets est mis à jour. | D18, T4.3 |
| O14 | Champ « arguments de Play » dans l'éditeur ? | Non. | D19 |
| O15 | A2 et l'activation existante (`SetGroupActive`, où un triangle inactif reste trouvé comme sol non praticable) ? | Réponse du 2026-12-21 : voie (a), un **nouvel** état par groupe, distinct de l'activation, par exemple `SetGroupCollisionEnabled(int group, bool enabled)` ; `SetGroupActive` garde son sens actuel. Seulement par groupe : le contrôle par triangle n'est pas demandé. | D22, T2.3, T2.4 ; contrôle par triangle hors périmètre |

### Réponses de l'auteur (2026-12-22)

| Réf | Sujet | Réponse | Effet |
|---|---|---|---|
| O16 | Commande distante des états de rendu ? | Oui : une commande distante de l'éditeur dédiée aux états de rendu des matériaux, au moins le biais constant et de pente, en regardant ce que D15 prévoyait et les autres états déjà sérialisés ; avec test et documentation (`docs/editor/editor-remote-control.md`), en nouvelle tâche de la phase 3. | D29, T3.5, T3.6 |
| O17 | Suite de la mesure du biais (backends différents sur le terme constant) ? | Option (c) : les deux termes restent dans le `RasterizerState` ; l'unité est documentée comme dépendante du backend, comme `Offset` d'Unity, `glPolygonOffset` d'OpenGL et le `DepthBias` de Direct3D, avec les documentations officielles citées si elles ont pu être lues, sinon « non vérifié ». T3.2 est débloquée, la phase 3 se termine selon le plan. | D28, T3.2, T3.3, T3.4 |
| A4 | Ajout | Masque par triangle des arêtes de repli (défaut : les trois) et départage optionnel dans l'ordre des triangles (premier des ordinaires, dernier des replis seuls ; désactivé par défaut). Fourniture du masque décidée et justifiée dans une ADR, l'additif sans changement de format étant préféré s'il suffit. Tests, `docs/engine/triangle-collision-field.md`, démo si utile. | D26, D27, T2.9 → T2.11 |
| — | Nettoyage | Commentaire de `CharacterControllerComponent.cs` et ligne commentée de `CasaEngine.Launcher/Program.cs`, en commit `chore(...)` séparé, puis recherche des termes interdits listée sans modification. | D30, T5.1 |

### Questions en attente

Aucune au 2026-12-22. Les deux questions suivantes sont gardées pour mémoire, avec leur réponse ci-dessus.

- **O17 (réglée le 2026-12-22, option (c) ; bloquait T3.2, puis T3.3 et T3.4, relevé le 2026-12-22).** La mesure de T3.2 montre que les deux backends diffèrent sur le terme constant du biais (DesktopGL : environ 2 par unité en 24 bits et 1 en 16 bits ; WindowsDX : environ 0,5 quel que soit le format), mais concordent sur le terme de pente, le signe et la réutilisation d'un état. La réponse à O9 prévoit le repli en espace de clip dans ce cas, mais ce repli laisse plusieurs choix ouverts. Quelle suite ?
  - (a) **Repli complet** tel qu'O9 le prévoit : un décalage de `z` en espace de clip dans le VS des shaders statiques (`LitForward`, `LitPbr`, `UnlitTexture`, `SceneDepth` ; pas `ShadowDepth`, D14), sans terme de pente. À trancher alors : l'unité de `depth_bias` (profondeur de fenêtre, ou distance de vue), le sort de `slope_scale_depth_bias` (retiré de D12 ?), le nom et la liaison de la constante, et l'ordre avec le décalage de profondeur existant (`DepthWarp.fxh`).
  - (b) **Mixte** : le terme de pente passe par `RasterizerState.SlopeScaleDepthBias` (mesuré identique sur les deux backends), le terme constant par le décalage en espace de clip de (a).
  - (c) **`RasterizerState` pour les deux termes**, en documentant l'unité mesurée sous DesktopGL, le seul backend d'exécution du moteur aujourd'hui (tous les projets référencent `MonoGame.Framework.DesktopGL`), et son écart avec WindowsDX et entre formats de profondeur.
  - (d) Autre choix de l'auteur, ou une mesure sur une autre carte avant de décider.
- **O16 (réglée le 2026-12-22 : oui ; non bloquant, relevé en T3.1).** D15 prévoyait d'écrire le biais « par la commande distante », mais `material.set_property` n'édite que les propriétés de la définition du matériau, pas ses états de rendu (`rasterizer_state` compris). Faut-il une commande distante des états de rendu (biais, culling, mélange…) ? Elle n'est pas faite dans ce chantier : ce serait une API nouvelle de l'éditeur, hors des décisions verrouillées.

## Hors périmètre

- Rotation d'UV, transformation par texture (O1), UV animées par clé ou par os.
- Modèles à squelette pour le décalage d'UV et pour le biais (O4, O10).
- Lecture de `KHR_texture_transform` à l'import (O5, plus tard).
- Changement du format `.collisionMesh` (D23, D24) ou de la règle de `FindGround` d'ADR-0282.
- Analyseur d'options de ligne de commande dans le moteur ; interprétation d'un argument de jeu par le moteur.
- Éditeur des états de rendu dans l'Inspector et des arguments de Play (O12, O14) ; la commande distante des états de rendu est dans le périmètre depuis O16 (D29).
- Coupure de la collision par triangle (O15 : seulement par groupe).
