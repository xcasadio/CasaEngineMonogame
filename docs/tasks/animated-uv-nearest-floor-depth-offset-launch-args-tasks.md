# Plan agent IA — Décalage d'UV animé, sol le plus proche parmi des étages, décalage de profondeur par matériau, arguments du lanceur

Plan proposé le 2026-12-21 à partir d'une lecture du code au commit `904058b6` (`main`). Il n'est **pas approuvé** : les décisions D2 → D20 ci-dessous sont des propositions de l'agent, à arbitrer avec l'auteur avant toute modification de code. Les points ouverts O1 → O12 sont les questions à trancher en même temps.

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

Ce chantier ne livre pas de rotation d'UV, d'animation d'UV par os ou par clé, ni de décalcomanie projetée. Il ne change pas le format `.collisionMesh` et n'ajoute pas d'analyseur d'options en ligne de commande.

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
- **Surcharges par instance.** `StaticModelSubMeshComponent` transmet `PropertyOverrides` et `PropertyOverridesBySlotIndex` à `StaticMeshRendererComponent.AddMesh` (`StaticModelSubMeshComponent.cs:39-51`, `:90-98`). Le parent les remplit depuis ses surcharges de slot (`StaticModelComponent.cs:270-273`). Un `MaterialPropertyBlock` est appliqué après `Bind` (`Runtime/MaterialPropertyBlock.cs:76-96`). Il range ses valeurs dans un `Dictionary<string, object>` (`:23`), donc un `Vector2` y est mis en boîte à chaque `Set`.
- **Horloges disponibles au dessin.** `RenderContext` porte le `GameTime` de MonoGame (`Rendering/RenderContext.cs:16`), qui ne s'arrête ni en pause ni quand un monde dort. `GameManager` tient un temps total mis à l'échelle (`Application/GameManager.cs:38`, `:213-216`) et le passe au monde dans un `FrameTime` (`Core/Time/FrameTime.cs:23-31`, `TotalTime` compris). `World.Update(FrameTime)` le reçoit (`Scene/World/World.cs:1045-1066`) mais ne le garde pas : aucun membre de `World` ne l'expose (recherche `TotalTime` dans `Scene/World/*.cs`).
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
- **Documentation.** Un document de `docs/engine/` décrit le code présent, sous un en-tête `Status`, `Verified against`, `Summary`, `Code`. Contrôle : `bash Tools/check-docs.sh --strict` (`AGENTS.md` §11). Documents concernés : `docs/engine/materials-workflow.md`, `docs/engine/triangle-collision-field.md`, `docs/engine/walk-mesh.md`, `docs/engine/effect-file-inventory.md`.
- **ADR.** La dernière ADR de `main` est [0323](../decisions/0323-shifting-a-group-of-entities-is-an-origin-change.md). Aucune branche locale ne porte une ADR numérotée 0324 ou plus (`git ls-tree` de chaque branche, le 2026-12-21). Les numéros proposés sont **0324 à 0327**, à revérifier au moment de l'écriture : le [README](../decisions/README.md) note des renumérotations lors des fusions.
- **Arbre de travail.** Worktree dédié, branche `chantier/animated-uv-nearest-floor-depth-offset-launch-args` créée depuis `main` = `904058b6`, sans changement préexistant.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Base du chantier : `main` = `904058b6`, qui est aussi le pointeur du sous-module dans le projet qui l'utilise (vérifié le 2026-12-21). |

## Décisions proposées (à arbitrer avant le code)

Chaque proposition devient une décision verrouillée une fois approuvée par l'auteur. Les ADR citent ces références.

### Phase 1 — Décalage d'UV

| Réf | Proposition |
|---|---|
| D2 | **Données.** Trois propriétés additives dans les définitions `lit-diffuse`, `unlit-texture` et `lit-pbr` (`BuiltInMaterialDefinitions.cs`), groupe `Textures`, drapeau `SupportsOverrides` :<ul><li>`uv_offset` (`Vector2`, défaut `(0, 0)`) ;</li><li>`uv_scale` (`Vector2`, défaut `(1, 1)`) ;</li><li>`uv_scroll_velocity` (`Vector2`, en UV par seconde, défaut `(0, 0)`).</li></ul>Une propriété absente prend sa valeur par défaut : les `.material` existants sont inchangés à l'octet près, et leur rendu aussi. |
| D3 | **Formule.** `uv' = uv × uv_scale + o`, avec `o = frac(uv_offset + uv_scroll_velocity × t)`, calculé en C# en `double` puis réduit à `[0, 1)` pour garder la précision sur une longue session. C'est l'ordre « échelle puis translation » de `KHR_texture_transform`, sans rotation. La transformation s'applique aux UV du sommet (`TEXCOORD0`) dans le VS, donc à **toutes** les textures du matériau : base, normales, métal-rugosité, occlusion, émission. La texture de détail garde `DetailTiling` par-dessus : `uv' × DetailTiling`. Voir O1. |
| D4 | **Horloge.** `t` est le temps total mis à l'échelle du monde dessiné, celui que `GameManager` passe dans `FrameTime.TotalTime`. `World` le garde à chaque `Update` dans une propriété publique en lecture seule, nouvelle et additive. Le défilement s'arrête donc avec la pause, l'échelle de temps et le sommeil d'un monde. Il n'est pas lu depuis `RenderContext.GameTime`, qui ne s'arrête jamais. Voir O2. |
| D5 | **Surcharge par le jeu.** Le jeu peut poser `uv_offset` par composant et par slot avec les surcharges de propriétés qui existent déjà (`MaterialSlotOverride`, puis `PropertyOverridesBySlotIndex`). Il peut aussi passer par une API C# sans allocation sur `StaticModelComponent` : `SetUvOffset(int slotIndex, Vector2 offset)` et `ClearUvOffset(int slotIndex)`, stockés dans un tableau du composant plutôt que dans un `MaterialPropertyBlock`, qui met en boîte. Voir O3. |
| D6 | **Couverture.** Le décalage s'applique dans les techniques de couleur de `LitForward` (`LitForward_PixelLighting_*`, les seules atteintes, d'après le plan cité), de `LitPbr` et d'`UnlitTexture`, ainsi que dans `SceneDepth` et `ShadowDepth` pour la découpe `AlphaTest`. Restent hors du décalage, et c'est documenté : les modèles à squelette (`skinEffect.fx`), `KHR_texture_transform` à l'import, les sprites, les tilemaps et les particules. Voir O4 et O5. |
| D7 | **Shaders.** Une constante `float4 UvTransform` (`xy` = échelle, `zw` = décalage) par shader, appliquée dans le VS par une fonction d'un include partagé `UvTransform.fxh`. Elle vaut `(1, 1, 0, 0)` par défaut : la sortie est identique au pixel près quand rien n'est réglé. Chaque site qui lie un matériau la pose : `UnlitTextureMaterial.Bind`, `LitDiffuseMaterial.Bind`, `LitPbrMaterial.Bind`, `SceneDepthPass.DrawItemDepth` et `ShadowPass`. |

### Phase 2 — Sol le plus proche

| Réf | Proposition |
|---|---|
| D8 | **Requête du maillage.** `CollisionTriangleMesh.FindNearestGround(float a, float b, float height, float maxAbove, float maxBelow)`, sans allocation. Parmi les triangles qui contiennent le point à l'horizontale (même test que `FindGround`, `:231-236`), elle retient ceux où `−maxAbove ≤ delta ≤ maxBelow` et rend celui dont `|delta|` est le plus petit. À égalité, le triangle en dessous (`delta ≥ 0`) l'emporte, puis l'indice le plus bas. `FindGround` et le contrat de `TrySampleGround` ne changent pas. Voir O6. |
| D9 | **Requête publique du champ.** `TriangleMeshCollisionField.TrySampleNearestGround(in Vector3 worldPosition, float maxAbove, float maxBelow, uint walkabilityMask, out GroundSample sample)`. Elle rend un `GroundSample` rempli comme `Sample` (`:247-252`), avec l'identifiant du triangle. La requête vit sur le champ de triangles seulement : `ICollisionField` ne change pas, et `HeightGridCollisionField` n'a qu'un étage. Voir O7. |
| D10 | **Option du contrôleur.** Nouveau réglage `CharacterControllerSettings.FieldGroundSelection`, sérialisé en `field_ground_selection` et omis quand il vaut sa valeur par défaut. Valeurs : `AtOrBelowProbe` (défaut, comportement actuel, inchangé) et `NearestToFoot`. En mode `Footprint` avec `NearestToFoot` et un champ `TriangleMeshCollisionField` :<ul><li>la pose au sol (`TryProbeFieldMaxGroundHeight`) sonde chaque coin avec `TrySampleNearestGround` autour du pied après le pas, avec `maxAbove = StepHeight` et `maxBelow = GroundSnapDistance + |Δ vertical|` (les bornes de la bande d'aujourd'hui), puis garde le plus haut des coins comme aujourd'hui ;</li><li>le blocage horizontal (`IsHorizontalMoveBlocked`) sonde chaque coin autour du pied, avec la même borne haute, et une chute sans limite en dessous.</li></ul>Avec un autre champ, l'option n'a pas d'effet et le dit une seule fois dans le journal. Voir O8. |
| D11 | **Débogage.** La vue de débogage du contrôleur, si elle montre déjà le sol sondé, marque l'étage retenu ; sinon, rien n'est ajouté (à établir en T2.1). |

### Phase 3 — Décalage de profondeur

| Réf | Proposition |
|---|---|
| D12 | **Données.** Deux champs additifs de `MaterialAsset`, à côté de `rasterizer_state` : `depth_bias` et `slope_scale_depth_bias` (`float`, défaut 0), sérialisés seulement quand ils ne valent pas 0. Un biais négatif rapproche le polygone de la caméra, comme le `units` d'Unity. La valeur de `depth_bias` est exprimée dans une unité indépendante du backend, fixée par la mesure de T3.2. Voir O9. |
| D13 | **Mécanisme.** Le biais passe par `RasterizerState.DepthBias` et `SlopeScaleDepthBias`, sans aucun changement de shader. Le matériau compilé reçoit un `RasterizerState` créé une fois à la compilation, en copiant le mode de culling du préréglage nommé et en ajoutant le biais. Il est mis en cache par triplet (culling, biais, pente) pour que des matériaux égaux partagent la même référence : `RenderStateCache` compare les états par référence (`:82`). Rien n'est alloué au dessin. Le chemin à double face des modèles à squelette, qui remplace l'état par `CullNone`, reçoit la même règle. Voir O10. |
| D14 | **Passes.** Le biais s'applique dans la passe de couleur et dans la prépasse de profondeur, pour que le SSAO voie la route au-dessus du sol. Il ne s'applique **pas** à la passe d'ombres, qui a son propre biais par lumière : `ShadowPass` garde le seul culling du matériau. Voir O11. |
| D15 | **Éditeur.** Les états de rendu ne sont pas édités dans l'Inspector aujourd'hui. Le biais s'écrit donc dans le `.material` et par la commande distante. Un champ d'Inspector est hors périmètre, sauf demande (O12). |

### Phase 4 — Arguments du lanceur

| Réf | Proposition |
|---|---|
| D16 | **Forme de la ligne de commande.** `CasaEngine.Launcher <projet.json> [arguments du jeu…]`. Tout ce qui suit le premier argument est transmis tel quel, dans l'ordre, sans interprétation. Le séparateur `--` n'a pas de sens particulier pour le moteur. |
| D17 | **Conflit avec `args[2]`.** La lecture positionnelle de `CasaEngineGame.cs:520-536` reste pour les appelants qui ne passent pas par le lanceur. Le lanceur fixe lui-même le dossier de contenu (`ContentPath`, champ public `:132`) à sa valeur par défaut, `AppContext.BaseDirectory/Content`, avant `Run`. Ainsi, un argument de jeu n'est jamais pris pour un dossier de contenu. |
| D18 | **API.** `EngineRuntimeContext.LaunchArguments` (`IReadOnlyList<string>`, vide par défaut, jamais `null`), rempli par le lanceur avant la création du jeu. Le code de jeu le lit par une nouvelle interface optionnelle `IPluginWithContext : IPlugin` avec `Initialize(PluginContext context)`, où `PluginContext` porte `LaunchArguments` et le chemin du projet. `AssemblyManager.Load` reçoit le contexte et appelle la surcharge si le plugin l'implémente, sinon `Initialize()` comme aujourd'hui. Les plugins existants ne changent pas. Voir O13. |
| D19 | **Éditeur.** En Play dans l'éditeur, `LaunchArguments` est vide. Un champ « arguments de Play » est hors périmètre, sauf demande (O14). |
| D20 | **Aucune donnée globale nouvelle.** Les arguments ne vont pas dans `GameSettings` (statiques globaux). Ils suivent le contexte du runtime, comme les autres données du lancement. |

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
- **Documentation.** Toute tâche qui crée ou modifie un document de `docs/` met à jour l'index du dossier et lance `bash Tools/check-docs.sh --strict`.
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
- `bash Tools/check-docs.sh --strict` : aucun constat.
- Smoke manuel :
  - démo « UV scroll » : un sol en `lit-diffuse`, de l'eau en `lit-pbr`, un panneau en `unlit-texture` et une grille découpée en `AlphaTest` qui défilent ; l'ombre et la prépasse de la grille suivent la découpe ; la pause arrête le défilement ;
  - démo « Stacked floors » : un personnage en `Footprint` sous un balcon, avec les deux modes de sélection, dont le choix d'étage est visible ;
  - démo « Depth offset » : une route coplanaire au sol, sans scintillement avec biais et avec scintillement sans biais, en `DesktopGL` ;
  - lanceur : `CasaEngine.Launcher <projet.json> --foo bar` charge le projet et le contenu par défaut, et le plugin d'exemple écrit les deux arguments dans le journal ;
  - non-régression : cycle `CASAENGINE_DEMO_CYCLE` complet sans nouvel avertissement.
- `docs/` : documents à jour et listés, une ADR par décision de format ou d'API.

---

## Phase 0 — Base

### ⏳ T0.1 — Établir la base de build, de tests et de shaders

- Objectif : partir d'un état mesuré.
- Fichiers : ce plan (note de validation).
- Étapes :
  1. Builder les deux solutions et lancer les tests sur `904058b6` ; noter le nombre de tests et les échecs préexistants.
  2. Compiler `LitForward`, `LitPbr`, `UnlitTexture`, `SceneDepth` et `ShadowDepth` en `DesktopGL` et en `Windows` ; noter les tailles des `.xnb` `DesktopGL` et les avertissements préexistants.
  3. Capturer `StaticModelDemo`, `MaterialDemo`, `FogDemo`, `DepthWarpDemo` et `StaticShadowValidationDemo` comme références de non-régression.
  4. Revérifier le prochain numéro d'ADR libre.
- Validation : chiffres notés sous la tâche.
- Commit : `docs(tasks): record the baseline of the uv, floor, depth offset and launch work`

---

## Phase 1 — Décalage d'UV animé par matériau

### ⏳ T1.1 — ADR du décalage d'UV

- Objectif : enregistrer D2 → D7.
- Fichiers : `docs/decisions/0324-animated-uv-transform-per-material.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : écrire l'ADR avec le skill `adr` (`Proposed`), en citant D2 → D7, les sources Unity, Unreal, Godot et glTF de l'état vérifié, et les options écartées : horloge `GameTime`, rotation, bloc de propriétés en boîte.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record the animated uv transform of materials`

### ⏳ T1.2 — Données, horloge du monde et liaison C#

- Objectif : les matériaux portent leur transformation d'UV, et chaque site de dessin la pose.
- Fichiers :
  - `CasaEngine/Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs` ;
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs` ;
  - `CasaEngine/Framework/Materials/Runtime/LitDiffuseMaterial.cs`, `LitPbrMaterial.cs`, `UnlitTextureMaterial.cs`, `MaterialBase.cs` ;
  - `CasaEngine/Framework/Rendering/Shaders/ShaderParameterNames.cs` ;
  - un utilitaire `UvTransformShaderBinder` (sur le modèle de `DepthWarpShaderBinder`) ;
  - `CasaEngine/Framework/Rendering/Draw/SceneDepthPass.cs`, `ShadowPass.cs` ;
  - `CasaEngine/Framework/Scene/World/World.cs` (temps total gardé) ;
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (écriture des nouvelles valeurs, comme `detail_tiling` `:1125`).
- Étapes :
  1. Ajouter les trois propriétés aux trois définitions (D2) et leur lecture à la compilation.
  2. Ajouter à `MaterialBase` les trois valeurs et le calcul de `UvTransform` (D3), en `double`, sans allocation.
  3. Garder dans `World` le temps total mis à l'échelle reçu par `Update` (D4) ; le rendre lisible au dessin à partir du `RenderContext`, par un chemin à établir dans le code (caméra de la vue, puis son monde), sans dépendance nouvelle du rendu vers le gameplay. Si ce chemin n'existe pas proprement : ⚠️ Blocked, O2.
  4. Poser `UvTransform` dans les trois `Bind`, dans `SceneDepthPass` et dans `ShadowPass` (D7).
  5. Ajouter l'API de surcharge de `StaticModelComponent` (D5), sans allocation au dessin.
- Tests (`CasaEngine.Tests`) : lecture et écriture des propriétés (absentes, puis présentes, et `.material` existant inchangé) ; réduction `frac` sur un grand `t` ; liaison de `UvTransform` par chaque shader qui la déclare (test GPU, sur le modèle de `LitPbrDetailTextureGpuTests`) ; l'arrêt du temps du monde fige le décalage ; test d'allocation du dessin.
- Validation : builds, tests.
- Commit : `feat(materials): add the uv offset, scale and scroll velocity of materials`

### ⏳ T1.3 — Shaders

- Objectif : appliquer `UvTransform` dans le VS des cinq shaders.
- Fichiers : `CasaEngine/Content/Shaders/UvTransform.fxh` (nouveau), `LitForward.fx`, `LitPbr.fx`, `UnlitTexture.fx`, `SceneDepth.fx`, `ShadowDepth.fx` ; les tests de texte touchés (`*ShaderCoverageTests.cs`) ; `docs/engine/effect-file-inventory.md`.
- Étapes :
  1. Écrire l'include et l'appliquer à chaque affectation de `TexCoord` listée dans l'état vérifié.
  2. Vérifier que la texture de détail lit `uv' × DetailTiling` (D3).
  3. Mettre à jour les tests de texte et en ajouter un par shader (constante déclarée, fonction appelée).
- Validation : compilation `DesktopGL` et `Windows` de chaque `.fx` ; tailles notées ; non-régression au repos contre les références de T0.1 (identique au pixel près pour les démos statiques).
- Commit : `feat(rendering): apply the material uv transform in the static mesh shaders`

### ⏳ T1.4 — Éditeur

- Objectif : saisir les propriétés `Vector2` dans l'Inspector de matériau.
- Fichiers : `CasaEngine.Editor/Controls/MaterialAssetInspectorPanel.cs` (cas `Vector2` dans l'analyse `:764-816` ; l'affichage est à vérifier dans le même fichier), `CasaEngine.Tests/Editor/Inspector/MaterialInspectorPanelTests.cs`.
- Étapes : ajouter le cas `Vector2` sur le modèle de `Vector3` (`:809-816`), avec annulation et surcharge héritée.
- Tests : saisie, réinitialisation et surcharge héritée de `uv_scroll_velocity`, comme les tests de `detail_tiling`.
- Validation : build de l'éditeur, tests ; vérification à la main dans l'éditeur (sinon 🧪).
- Commit : `feat(editor): edit vector2 material properties in the material inspector`

### ⏳ T1.5 — Démo et documentation

- Objectif : montrer et documenter le défilement.
- Fichiers : `CasaEngine.Demos/Demos/UvScrollDemo.cs` (nouveau), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/demos-main-menu.md`, `docs/engine/materials-workflow.md` (ou un document voisin `material-uv-transform.md`, listé dans `docs/engine/README.md`).
- Étapes : démo décrite dans la validation globale ; documentation avec la formule, l'horloge, la couverture et les limites (modèles à squelette, import glTF).
- Validation : démo regardée à l'écran, pause comprise ; cycle `CASAENGINE_DEMO_CYCLE` ; `check-docs --strict`.
- Commit : `docs(materials): document the animated uv transform and add its demo`

---

## Phase 2 — Sol le plus proche parmi des étages

### ⏳ T2.1 — ADR de la requête d'étage

- Objectif : enregistrer D8 → D11.
- Fichiers : `docs/decisions/0325-nearest-floor-query-of-the-triangle-field.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed` qui complète [ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md) sans la remplacer : la règle de `FindGround` reste. Établir en même temps ce que montre la vue de débogage du contrôleur (D11).
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the nearest floor query of the triangle field`

### ⏳ T2.2 — Requête du maillage et du champ

- Objectif : `FindNearestGround` et `TrySampleNearestGround`.
- Fichiers : `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs`, `TriangleMeshCollisionField.cs`, `CasaEngine.Tests/Physics/CollisionTriangleMeshTests.cs`, `TriangleMeshTestData.cs`.
- Étapes : implémenter D8 et D9 sans allocation, en réutilisant le test d'appartenance de `FindGround`.
- Tests : deux et trois étages superposés ; point juste au-dessus de l'étage bas et loin sous l'étage haut ; point plus près de l'étage haut ; égalité exacte (l'étage du dessous l'emporte) ; bornes `maxAbove` et `maxBelow` ; triangle inactif ou masqué (même filtre que `Sample`) ; point hors du maillage ; test d'allocation.
- Validation : builds, tests.
- Commit : `feat(physics): query the nearest floor of a triangle field above or below a height`

### ⏳ T2.3 — Option du contrôleur en mode `Footprint`

- Objectif : `FieldGroundSelection` (D10).
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs`, `CharacterControllerComponent.cs` (`IsHorizontalMoveBlocked` `:1467-1500`, `TryUpdateGroundFromField` `:1651-1710`, `TryProbeFieldMaxGroundHeight` `:1719-1752`), un nouvel enum, `CasaEngine.Tests/Physics/CharacterFieldMoveModeTests.cs`, `CharacterControllerSettingsTests.cs`.
- Étapes :
  1. Ajouter le réglage et sa sérialisation, omise au défaut.
  2. Brancher les deux sites sur la nouvelle requête quand l'option et le champ le permettent ; garder le chemin actuel bit pour bit sinon.
  3. Journaliser une seule fois une option sans effet.
- Tests : avec `AtOrBelowProbe`, résultats identiques aux tests existants ; avec `NearestToFoot`, un personnage sous un balcon dont le plancher est à moins de `StepHeight` au-dessus du pied reste sur l'étage bas, et sur l'étage haut il n'est pas repris par l'étage bas ; une marche normale monte comme avant ; sérialisation aller-retour.
- Validation : builds, tests.
- Commit : `feat(character): choose the nearest floor to the foot in footprint mode`

### ⏳ T2.4 — Démo et documentation

- Objectif : montrer le choix d'étage.
- Fichiers : une démo nouvelle ou une variante de `TriangleCollisionFieldDemo.cs` (O8), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/triangle-collision-field.md`, `docs/engine/walk-mesh.md` si concerné, `docs/engine/demos-main-menu.md`.
- Validation : démo regardée, les deux modes comparés ; cycle `CASAENGINE_DEMO_CYCLE` ; `check-docs --strict`.
- Commit : `docs(physics): document the nearest floor query and add its demo`

---

## Phase 3 — Décalage de profondeur par matériau

### ⏳ T3.1 — ADR du décalage de profondeur

- Objectif : enregistrer D12 → D15.
- Fichiers : `docs/decisions/0326-material-depth-bias.md` (numéro à revérifier), `docs/decisions/README.md`.
- Étapes : ADR `Proposed`, avec la source Unity, la formule de MonoGame et l'option écartée : un décalage de `z` en espace de clip dans le VS, portable mais sans biais de pente et qui touche tous les shaders (à reconsidérer si T3.2 montre des unités incohérentes entre backends).
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record the depth bias of materials`

### ⏳ T3.2 — Mesure du biais sur les deux backends

- Objectif : savoir ce que vaut une unité de `DepthBias` en `DesktopGL` et en `Windows`, et si MonoGame accepte un `RasterizerState` créé à la compilation puis lié plusieurs fois.
- Fichiers : un test GPU dans `CasaEngine.Tests/Rendering/` : deux quads coplanaires, un biais croissant, lecture de la profondeur ou de la couleur gagnante.
- Étapes : mesurer, noter le résultat sous la tâche, et fixer l'unité de D12. Si les deux backends ne donnent pas un résultat cohérent ou si la mesure est impossible : ⚠️ Blocked, O9.
- Validation : test vert sur le backend des tests ; résultat noté pour l'autre, ou 🧪 avec la raison.
- Commit : `test(rendering): measure the rasterizer depth bias on the graphics backend`

### ⏳ T3.3 — Données, cache des états et passes

- Objectif : D12 → D14.
- Fichiers :
  - `CasaEngine/Framework/Materials/Runtime/MaterialAsset.cs`, `MaterialBase.cs` ;
  - `CasaEngine/Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs` ;
  - `CasaEngine/Framework/Materials/Compilation/MaterialCompiler.cs`, `CompiledMaterial.cs` ;
  - un cache d'états biaisés (nouveau, dans `Rendering/Draw/`) ;
  - `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs` ;
  - `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (`:546`, `:803`, `:1013`) ;
  - `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` (`:1114`).
- Étapes :
  1. Lire et écrire les deux champs, omis à 0.
  2. Créer à la compilation l'état biaisé partagé par triplet.
  3. Dans `ShadowPass`, retirer le biais du matériau (D14).
  4. Appliquer la règle au chemin à double face des modèles à squelette.
- Tests : aller-retour de sérialisation, `.material` existant inchangé à l'octet ; deux matériaux égaux partagent la même référence d'état ; la passe d'ombres reçoit un état sans biais ; test d'allocation du dessin.
- Validation : builds, tests ; démos statiques identiques au pixel près contre T0.1.
- Commit : `feat(materials): add the depth bias of materials`

### ⏳ T3.4 — Démo et documentation

- Fichiers : `CasaEngine.Demos/Demos/DepthOffsetDemo.cs` (nouveau), `CasaEngine.Demos/DemosGame.cs`, `docs/engine/materials-workflow.md`, `docs/engine/demos-main-menu.md`.
- Étapes : une route coplanaire au sol, une touche qui active ou coupe le biais, SSAO actif pour voir la prépasse.
- Validation : démo regardée ; cycle `CASAENGINE_DEMO_CYCLE` ; `check-docs --strict`.
- Commit : `docs(materials): document the depth bias and add its demo`

---

## Phase 4 — Arguments du lanceur

### ⏳ T4.1 — ADR des arguments de lancement

- Objectif : enregistrer D16 → D20.
- Fichiers : `docs/decisions/0327-launch-arguments-reach-the-gameplay-code.md` (numéro à revérifier), `docs/decisions/README.md`.
- Validation : `check-docs --strict`.
- Commit : `docs(decisions): record how launch arguments reach the gameplay code`

### ⏳ T4.2 — Transmission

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

### ⏳ T4.3 — Exemple et documentation

- Fichiers : un des plugins d'exemple (`Projects/*/Plugin.cs`) qui écrit ses arguments dans le journal ; le modèle d'échafaudage si l'auteur le veut (O13) ; `docs/editor/gameplay-csproj-scaffolding.md` ou un document `docs/engine/launch-arguments.md`, listé dans son index.
- Validation : lancement réel ; `check-docs --strict`.
- Commit : `docs(launcher): document the launch arguments of the gameplay code`

---

## Points ouverts

À trancher avec l'auteur avant l'approbation, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Transformation d'UV commune à toutes les textures du matériau (comme `uv1` de Godot, D3), ou par texture (comme `KHR_texture_transform` et `_ST` d'Unity) ? Par texture coûte une constante et un calcul par texture. | T1.2, T1.3 |
| O2 | Horloge du défilement : le temps mis à l'échelle du monde (D4, qui s'arrête en pause et quand le monde dort), ou le temps réel ? Et si le rendu n'a pas de chemin propre vers le monde dessiné : faut-il passer le temps dans `RenderFrame` ? | T1.2 |
| O3 | Surcharge par le jeu : l'API sans allocation de `StaticModelComponent` (D5) est-elle voulue, ou les surcharges de slot existantes suffisent-elles ? | T1.2 |
| O4 | Faut-il couvrir aussi les modèles à squelette (`skinEffect.fx`, matériaux glTF) dans ce chantier ? Le plan les exclut (D6). | T1.3 |
| O5 | À l'import en `.staticModel`, faut-il lire `offset` et `scale` de `KHR_texture_transform` dans `uv_offset` et `uv_scale` (la rotation restant refusée), au lieu de l'avertissement d'aujourd'hui ? | hors plan, ou T1.6 à ajouter |
| O6 | Règle d'égalité de la requête d'étage : l'étage du dessous d'abord (D8), ou seulement l'indice le plus bas comme `FindGround` ? | T2.2 |
| O7 | La requête doit-elle aussi exister sur `ICollisionField` (méthode par défaut) pour d'autres champs, ou seulement sur le champ de triangles (D9) ? | T2.2 |
| O8 | Bornes de `NearestToFoot` (D10) : `StepHeight` au-dessus et la bande de pose en dessous, ou sans borne au-dessus (« le plus proche, au-dessus ou en dessous », sans limite) ? Sans borne, un personnage peut être posé sur un balcon plus haut que sa marche. Faut-il aussi l'option en mode `TriangleMover` et `HeadingDeflect` ? Démo nouvelle ou variante de `TriangleCollisionFieldDemo` ? | T2.3, T2.4 |
| O9 | Unité du biais exposée dans le `.material` : unités brutes de MonoGame, ou unité normalisée fixée par la mesure de T3.2 ? Si les backends diffèrent, faut-il passer au décalage en espace de clip (option écartée en T3.1) ? | T3.2, T3.3 |
| O10 | Le biais doit-il aussi s'appliquer aux modèles à squelette dès ce chantier (D13), ou seulement aux modèles statiques ? | T3.3 |
| O11 | La passe d'ombres ignore le biais du matériau (D14) : confirmé ? | T3.3 |
| O12 | Faut-il un éditeur des états de rendu du matériau (culling, biais) dans l'Inspector ? | hors plan |
| O13 | Forme de l'API des arguments : interface `IPluginWithContext` (D18), ou propriété lue depuis le contexte global du runtime ? Faut-il mettre à jour le modèle d'échafaudage des nouveaux projets ? | T4.2, T4.3 |
| O14 | Faut-il un champ « arguments de Play » dans l'éditeur (D19) ? | hors plan |

## Hors périmètre

- Rotation d'UV, transformation par texture (sauf réponse contraire à O1), UV animées par clé ou par os.
- Modèles à squelette pour le décalage d'UV et pour le biais (sauf réponse contraire à O4 et O10).
- Changement du format `.collisionMesh` ou de la règle de `FindGround` d'ADR-0282.
- Analyseur d'options de ligne de commande dans le moteur ; interprétation d'un argument de jeu par le moteur.
- Éditeur des états de rendu et des arguments de Play (O12, O14).
