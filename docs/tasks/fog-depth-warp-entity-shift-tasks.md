# Plan agent IA — Brouillard moderne, déformation de hauteur selon la profondeur, décalage d'un groupe d'entités

Plan proposé le 2026-12-07 à partir d'une lecture du code au commit `80b850df` (`main`), puis révisé après une relecture adversariale du même jour. Les décisions D1 → D4 ont été arbitrées avec l'auteur le 2026-12-07. Les propositions P1 → P7 de l'agent ont été approuvées par l'auteur le même jour et sont devenues les décisions D5 → D11 : **ce plan les applique, il ne les rediscute pas**. Les ADR citent ces références.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Le chantier donne au moteur trois capacités génériques, indépendantes l'une de l'autre :

1. **Brouillard moderne** (phase 1). C'est un bloc de réglages par monde, et donc par vue grâce à `RenderView.EnvironmentOverride` :
   - trois modes : linéaire, exponentiel, exponentiel carré ;
   - une couleur, gérée par le pipeline de couleur linéaire ;
   - un début et une fin, ou une densité ;
   - une atténuation en hauteur, en option.

   Il s'applique par pixel dans les chemins 3D éclairés, PBR, skinnés et non éclairés, et il est éditable dans l'éditeur.
2. **Déformation de hauteur selon la profondeur** (phase 2). Elle ne touche que le rendu : `y' = y0 + (y − y0) × clamp(1 − k × d, 0, 1)`, où `d` est la profondeur de vue du sommet avant déformation, mesurée depuis la caméra de la vue. Elle est appliquée de façon identique dans les passes de couleur (statique, PBR, non éclairé, skinné), la prépasse de profondeur et la passe d'ombres. Les collisions et la physique n'en voient rien.
3. **Décalage d'un groupe d'entités** (phase 3). Une opération déplace d'un vecteur, en une frame, un ensemble d'entités choisi par le jeu. Elle se comporte comme un changement d'origine, sans effet parasite :
   - le contrôleur de personnage garde son triangle de sol et ses déplacements en cours ;
   - les corps physiques gardent leur vitesse et ont des AABB à jour ;
   - l'audio ne produit pas de pic Doppler ;
   - les particules en espace monde et les pieds verrouillés suivent.

Ce chantier ne livre ni monde périodique, ni streaming, ni brouillard volumétrique.

## État vérifié du dépôt (2026-12-07, `80b850df`)

Les chemins de shaders sont relatifs à `CasaEngine/Content/Shaders/`.

- **Aucun brouillard.** Une recherche insensible à la casse de `fog` dans `*.cs`, `*.fx` et `*.fxh` (hors `bin`/`obj`) ne trouve rien. [ADR-0236](../decisions/0236-backfill-skeletal-animation-blending-port.md) E14 a reporté un brouillard linéaire, avec ses constantes dans `ForwardLightBinder`. [ADR-0235](../decisions/0235-backfill-shader-files.md) E2 mentionne un ancien système de brouillard supprimé.
- **Données d'environnement** (`CasaEngine/Framework/Rendering/Environment/`).
  - `WorldEnvironmentSettings.cs:12-301` n'a pas de champ de brouillard.
  - Le précédent d'un bloc optionnel propre au monde est `ColorPipelineSettings` : `IsDefault`, bloc omis à l'enregistrement quand il vaut sa valeur par défaut (`ColorPipelineSettings.cs:48-362` ; `WorldEnvironmentSettings.cs:190-231`).
  - `EnvironmentResolver.Resolve` fusionne `view.EnvironmentOverride ?? world.EnvironmentSettings` et met le résultat en cache par vue (`EnvironmentResolver.cs:14-148` ; `ResolvedEnvironmentCache.cs:14-48`).
  - `EnvironmentShaderBinder.Bind` pose les constantes d'environnement. Son seul appelant est `ShaderBindCache.BindGlobals` (`CasaEngine/Framework/Rendering/Shaders/ShaderBindCache.cs:21-42`), qui pose aussi `EyePosition` (`:31`) et ne refait rien pour un shader déjà lié dans la frame (`:23`).
  - Une couleur d'affichage est décodée en C# quand `LinearColorActive` est vrai (`ResolvedEnvironmentSettings.cs:114-120`), et ce drapeau est posé après la lecture du cache (`CasaEngine/Framework/Rendering/RenderPipeline.cs:466-473`).
- **Invalidation du cache.** `ResetToDefaults`, `Load` et `CopyFrom` d'une source propre n'incrémentent pas `_version` (`WorldEnvironmentSettings.cs:80-101`, `103-188`, `293-300`). `Load` commence par `ResetToDefaults`, qui remet `IsDirty` à faux. Le cache est réutilisé tant que la source n'est pas sale et que sa version n'a pas changé (`ResolvedEnvironmentCache.cs:22-27`). Charger dans le même objet un monde sans brouillard après un monde avec brouillard garderait donc l'ancienne résolution. Un test fixe la convention « changement puis `MarkDirty` » (`CasaEngine.Tests/Rendering/ColorPipelineSettingsTests.cs:208-222`).
- **Chaînes de compilation des shaders.**
  - `Macros.fxh:9-26` compile en `vs_3_0`/`ps_3_0` sous `OPENGL` et en `vs_5_0`/`ps_5_0` sinon, avec un seul `cbuffer` en `b0`. Les annotations `_vs`/`_ps`/`_cb` sont vides : aucun registre n'est à attribuer.
  - Le moteur référence `MonoGame.Framework.DesktopGL` (`CasaEngine/CasaEngine.csproj:22`), mais `CasaEngine/Content/Content.mgcb:6` porte `/platform:Windows`. `CasaEngine.Shaders/Content/Content.mgcb` porte `/platform:DesktopGL`.
  - Le compilateur du dépôt, `CasaEngine.Shaders/ShaderCompiler.cs:19-24` et `:72-87`, fait correspondre Windows à DirectX_11 et DesktopGL à OpenGL. Le rechargement à chaud de l'éditeur compile en `TargetPlatform.Windows` (`CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs:20`) et surveille les `.fxh` (`:240`).
  - Un test GPU compile déjà un `.fx` sous DesktopGL : `CasaEngine.Tests/Rendering/SceneDepthTargetGpuTests.cs:401`.
  - Quel profil est réellement exécuté par les démos reste à établir (T0.1).
- **Tests de texte des shaders.** Des tests figent du texte de shader : `LightingShaderCoverageTests.cs:122`, `:147`, `:209`, `:248-301` ; `PbrShaderCoverageTests.cs:330`, `:351-378`, `:389-416` ; `ColorPipelineShaderCoverageTests.cs:52-67` ; `SceneDepthShaderCoverageTests.cs:39` ; `ClearCoatShaderCoverageTests.cs:174`.
- **Composition de la couleur transparente.**
  - `LitPbr.fx` produit une sortie déjà prémultipliée par construction : seuls les termes diffus sont multipliés par l'opacité, le spéculaire et l'émissif ne le sont pas (`:575-588`), l'ambiant du matériau est ajouté ensuite (`:600-609`), et le retour est `float4(color, baseColor.a)` (`:612`). Il n'y a pas d'étape de prémultiplication séparée. Le commentaire `:595-600` signale qu'un branchement près de la teinte change le code compilé.
  - `skinEffect.fx` prémultiplie par une étape séparée (`:477-481`, `:556-560`).
- **Techniques LitForward atteignables.** Seules les techniques `LitForward_PixelLighting_*` le sont depuis `LitDiffuseMaterial` et la table d'alias (`CasaEngine/Framework/Materials/Runtime/LitDiffuseMaterial.cs:56-82`, `116-121` ; `ShaderVariantLibrary.cs`). Les techniques vertex-lit ne sont choisies par aucun code C#. `UnlitTextureMaterial` retombe sur `LitForward`/`LitForward_Texture` seulement si le shader n'a pas de technique `Unlit_*`.
- **`UnlitTexture.fx`.** Il déclare `WorldViewProj`, `World`, `TintColor`, `Alpha`, `AlphaCutoff` et `ColorPipelineIsLinear` (`:18-25`), mais ni `EyePosition` ni position monde en sortie du VS (`:41-45`).
- **Position de clip.** Elle vient d'un `WorldViewProj` calculé en C# :
  - dans les shaders : `Lighting.fxh:53`, `585`, `605` ; `SceneDepth.fx:39-47` ; `ShadowDepth.fx:57-65` ; `skinEffect.fx:435-452`, `489-504`, `569-599`, `631-661` ;
  - côté C# : `LitDiffuseMaterial.cs:124-132`, `LitPbrMaterial.cs:137-142`, `UnlitTextureMaterial.cs:49-55`, `CasaEngine/Framework/Rendering/Draw/SceneDepthPass.cs:110`, `CasaEngine/Framework/Rendering/Draw/ShadowPass.cs:119-121`, `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs:530`, `872`.

  `RenderFrame` porte déjà `View`, `Projection`, `ViewProjection` et `CameraPosition` (`RenderFrame.cs:14-17`).
- **Ordre des liaisons dans le rendu skinné.** `SkinnedMeshRendererComponent` appelle `ResetFrame` (`:223-224`), dessine les ombres puis la profondeur (`:242-243`), et seulement ensuite les couleurs. La boucle de couleur est le seul appelant de `BindGlobals` (`:732`). Les dessins de profondeur (`:527-533`) et d'ombre (`:869-876`) ne posent ni `World` ni `EyePosition`, alors que `skinEffect.fx` déclare `World` dans le `cbuffer` partagé (`:171`). `SceneDepthPass` et `ShadowPass` n'appellent pas `BindGlobals`. Une constante posée seulement par `BindGlobals` serait donc périmée dans toutes les passes de profondeur et d'ombre.
- **Chemins de rendu hors du périmètre.**
  - `RiggedModel.DrawImmediateMesh` (`CasaEngine/Framework/Rendering/Models/RiggedModel.cs:568-599`) pose directement ses paramètres et ne passe pas par `BindGlobals`. Son seul appelant trouvé est un test GPU (`SceneDepthPrepassGpuTests.cs:1418`).
  - Le chemin instancié de `StaticMeshRendererComponent` (`:173`, `:433-491`) n'est atteint que par un élément qui porte `ShaderFeature.Instanced`, et aucun producteur ne pose ce drapeau aujourd'hui (`:579-580` ; `RenderFeatureResolver.cs:163`). `SceneDepthPass.cs:67` ignore déjà les éléments instanciés.
  - Les tilemaps sont dessinées par le chemin des sprites (`CasaEngine/Framework/Scene/Entities/Components/TileMapComponent.cs:531`, `:593`, `:787-799`, `:1615-1618`).
- **Culling.** Il se fait en CPU, avec le frustum non déformé. `World` construit et range lui-même les boîtes des entités dans l'index spatial, puis le parcourt avec le frustum (`CasaEngine/Framework/Scene/World/World.cs:1246`, `1292-1321`). L'occlusion des halos lit la profondeur (`LensFlareRendererComponent.cs:239-276` ; `CasaEngine/Framework/Rendering/LensFlareOcclusion.cs:96-107`).
- **Décalage d'entités : aucune API d'ensemble.**
  - Contrôleur (`CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent*.cs`) : `Teleport` ne vide ni `_groundInfo` ni `GroundRegionMemberships`. `UpdateOnWalkMesh` reprend `_segmentStepStart` au début de chaque pas (`CharacterControllerComponent.WalkMesh.cs:337-340`). `_externalMove` (`:66`) référence l'objet du déplacement externe en cours ; `SetExternalPlacement` (`:152`) place le personnage sur un triangle donné.
  - Déplacements en cours, hors du contrôleur (`CasaEngine/Framework/Scene/CharacterMotion/`) : `CharacterMotionSystem` garde les demandes `MoveTo` et leurs destinations absolues (`CharacterMotionSystem.cs:19-27`, `85`, `108`, `531`, `547`), ainsi que les agents de navigation et de pilotage (`CasaEngine/Framework/AI/Navigation/`). Les déplacements externes gardent des positions absolues et des indices de triangle, en lecture seule : `JumpMove` (`Start`, `Target`, `ArrivalTriangleId`, `JumpMove.cs:21-42`), `LadderMove` (`From`, `To` et deux triangles, `LadderMove.cs:36-68`).
  - Physique : un corps `Dynamic` réécrit la transformation de la scène depuis sa pose. Un corps `Kinetic` se resynchronise depuis la scène et rafraîchit son AABB (`PhysicsBaseComponent.cs:176-208`). Un corps `Static` est piloté par le gameplay (`:196`), et sa pose est écrite à part (`CasaEngine/Framework/Physics/Bepu/BepuBodyBackend.cs:195`, `296-300`). Une pose posée à la main demande `RefreshAabb` (`:186-203`, `276-287`). Un corps à translation verrouillée est ramené à `_lockedPosition` après chaque pas (`:90`, `189`, `310`, `321-334` ; `BepuPhysicsEngine.cs:742`, `761`).
  - Audio : la vitesse Doppler vient du delta de position (`CasaEngine/Framework/Audio/AudioService.cs:1703-1747`, `2407-2428`), avec un ratio borné (`AudioDoppler.cs:24-78`).
  - Les particules en espace monde gardent leur position absolue (`ParticleRuntimeModuleInterfaces.cs:26-45`).
  - `FootLockController.TranslateLockedPositions` (`CasaEngine/Framework/Animations/FootLockController.cs:259`) n'a aucun appelant dans le moteur. Seule la démo `SkeletalAnimationBlendingDemo.cs:299` l'appelle. Le contrôleur est porté par `SkinnedMeshComponent` (`:27`, `:106`).
  - Ni la physique ni la projection de rendu n'interpolent (`BepuPhysicsEngine.cs:731-763`). Ni `World.Update` (`World.cs:864-937`), ni la boucle de pas de la physique, ni le pas fixe de `CharacterMotionSystem` n'exposent d'état « en cours de mise à jour ». Tout le code de gameplay (modes, systèmes, composants, scripts) s'exécute dans `World.Update`, appelé par `GameManager` (`GameManager.cs:196`). Le pas de la physique s'exécute à part, dans `PhysicsSystemComponent` (`CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs:56-95`).
- **Démos.** Une démo est enregistrée par `AddDemo(new XDemo(), Theme…)` dans `CasaEngine.Demos/DemosGame.cs`, dans l'ordre du parcours d'apprentissage (`:159-178`). Sa fiche vient des surcharges `Title`, `Description`, `Controls`, `Highlights` et `DocumentationPath` (`CasaEngine.Demos/Demo.cs:14-29`), et elle est listée dans `docs/engine/demos-main-menu.md`. Aucune démo n'a de README. `CASAENGINE_DEMO_CYCLE` fait défiler les démos (`CasaEngine.Demos/DemoCycleAutomation.cs:71`).
- **Documentation.** Un document de `docs/engine/` décrit le code présent, sous un en-tête `Status`, `Verified against`, `Summary`, `Code`. Une note de conception va dans un voisin `<nom>-design-notes.md`. Tout document est listé dans le `README.md` de son dossier. Contrôle : `bash Tools/check-docs.sh --strict` (`AGENTS.md:144-147`). L'inventaire des shaders est `docs/engine/effect-file-inventory.md`.
- **ADR.** La dernière est 0287. Les prochaines numérotations sont à revérifier au moment de l'écriture ([README](../decisions/README.md) : renumérotations passées lors des fusions). Une décision n'est jamais réécrite : une ADR qui en remplace une autre change le statut de l'ancienne.
- **Arbre de travail.** Worktree dédié, branche `chantier/fog-depth-warp-entity-shift` créée depuis `80b850df`, sans changement préexistant.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Base du chantier : `main` = `80b850df` (réponse de l'auteur, 2026-12-07). |
| D2 | Pas de monde périodique dans le moteur. Un monde qui boucle est obtenu côté jeu, par des copies de décor et un décalage du groupe d'entités du joueur à la couture. Le moteur fournit seulement le décalage d'un groupe d'entités (phase 3). |
| D3 | Le brouillard est un brouillard moderne, par pixel, réglé par monde et par vue. Pas de sélection de jeu de paramètres par sommet. |
| D4 | La déformation couvre les modèles statiques (LitForward, LitPbr, Unlit), les modèles skinnés, la prépasse de profondeur et la passe d'ombres. Elle ne touche que le rendu : collisions et physique gardent la géométrie réelle. Particules, sprites (et donc tilemaps), lignes 3D et ciel en sont exclus, et c'est documenté. |
| D5 | **Données du brouillard.** Bloc `fog` propre au monde dans `WorldEnvironmentSettings`, sur le modèle de `ColorPipelineSettings` : omis quand il vaut sa valeur par défaut, brouillard désactivé par défaut. Il n'entre pas dans `EnvironmentAsset`, comme `ColorPipeline` et `AmbientSource`. Champs : `mode` (`Off`, `Linear`, `Exponential`, `ExponentialSquared`), `color` (couleur d'affichage, décodée en C# comme `EffectiveAmbientColor`), `start`, `end`, `density`, `height_falloff_enabled`, `height`, `height_falloff`, `max_opacity`. Chaque `Load`, `ResetToDefaults` et `CopyFrom` incrémente la version, quel que soit le contenu. |
| D6 | **Distance et composition du brouillard.** La distance sphérique à l'œil, `length(PositionWS − EyePosition)`. L'atténuation en hauteur suit une exponentielle de `PositionWS.y` intégrée le long du rayon. Dans `LitPbr`, dans `ShadePbr`, juste avant le retour : `color = lerp(color, FogColor × diffuseOpacity, f)`, avec le facteur qui prémultiplie déjà les termes diffus (1 pour les techniques opaques et à test alpha, qui gardent donc le `lerp` simple). Partout ailleurs, `skinEffect` compris : `color = lerp(color, FogColor, f)`, appliqué avant l'étape de prémultiplication quand elle existe. Avec le mode `Off`, `f = 0` et la sortie est identique au pixel près. |
| D7 | **Couverture du brouillard.** `LitForward_PixelLighting_*`, toutes les techniques de couleur de `LitPbr`, les techniques de couleur de `skinEffect` et `UnlitTexture` (qui reçoit `EyePosition` et une position monde). Restent hors du brouillard et c'est documenté : les techniques vertex-lit de `LitForward`, que rien n'atteint ; `RiggedModel.DrawImmediateMesh`, atteint seulement par un test ; le chemin instancié, qu'aucun producteur n'active ; particules, sprites, tilemaps, lignes 3D et arrière-plan image. Le ciel cubemap reçoit en option un mélange vers la couleur du brouillard près de l'horizon (T1.4). |
| D8 | **Calcul de la déformation dans les shaders**, avec un include partagé `DepthWarp.fxh` :<ul><li>la position monde vient de `World` ;</li><li>`d = dot(PositionWS − WarpEye, WarpForward)`, avec l'œil et la direction de la **caméra de la vue** ;</li><li>`Δy = (y0 − y) × (1 − clamp(1 − k × d, 0, 1))` ;</li><li>la position de clip est corrigée par `clip += Δy × ViewProjRowY`, la ligne Y de la matrice vue-projection **de la passe** : celle de la caméra pour les couleurs et la prépasse, celle de la lumière pour les ombres ;</li><li>`PositionWS` est déformée elle aussi, pour que l'éclairage et la lecture des ombres soient faits sur la géométrie dessinée ; les normales ne sont pas corrigées, c'est une approximation documentée.</li></ul>`WorldViewProj` reste tel quel, et chaque passe ajoute trois `float4`. **Liaison :** chaque site de dessin pose lui-même `World`, `WarpEye`, `WarpForward`, les paramètres et `ViewProjRowY` de la passe, à partir du `RenderFrame` courant. Rien ne dépend de `BindGlobals`, qui n'est pas appelé avant les passes de profondeur et d'ombre. Restent hors de la déformation, comme pour le brouillard : `RiggedModel.DrawImmediateMesh` et le chemin instancié. |
| D9 | **Données de la déformation.** Bloc `depth_warp` propre au monde dans `WorldEnvironmentSettings` (`enabled`, `pivot_height`, `strength`), omis quand il vaut sa valeur par défaut, désactivé par défaut, versionné comme D5. Quand il est actif, la requête de dessin de `World` élargit le volume testé vers `y0` (T2.4), et le halo place sa source à la position déformée, calculée par un utilitaire C# qui reprend la formule. |
| D10 | **Décalage d'un groupe d'entités.** API `World.ShiftEntities(IReadOnlyList<Entity> entities, Vector3 offset)`. Appelée hors de toute mise à jour, elle s'applique tout de suite. Appelée pendant `World.Update` (le cas normal, depuis le gameplay), la demande est mise en file et appliquée à la fin de `World.Update`, après la boucle des entités, donc avant le pas suivant de la physique et avant le rendu. Appelée pendant le pas de la physique, elle est refusée par une exception. Deux drapeaux internes portent ces états. Pour chaque entité et ses composants :<ul><li>la transformation est translatée et l'index spatial mis à jour ;</li><li>le contrôleur de personnage translate ses états et retrouve son triangle sans événement de sol ni de région ;</li><li>les déplacements en cours sont traités selon D11 ;</li><li>les corps physiques `Dynamic`, `Kinetic` et `Static` sont translatés en gardant leurs vitesses, avec `_lockedPosition` et `RefreshAabb` ;</li><li>les positions précédentes de l'écouteur et des voix audio sont translatées ;</li><li>les particules vivantes d'un émetteur en espace monde sont translatées ;</li><li>`FootLockController.TranslateLockedPositions` est appelé.</li></ul>Les entités hors du groupe ne bougent pas. Un composant participe par une méthode interne appelée par `World`, sans nouvelle interface publique de service. |
| D11 | **Déplacements en cours pendant un décalage.** Les destinations de `MoveTo` (`CharacterMotionSystem`) des entités du groupe sont translatées avec elles : le décor qu'elles visent est dupliqué. Un déplacement externe en cours (`JumpMove`, `LadderMove`) est translaté par une méthode interne de `CharacterExternalMove` (ses propriétés sont en lecture seule aujourd'hui), et ses indices de triangle sont recherchés à nouveau aux positions translatées, par la même requête que le contrôleur. Si aucun triangle n'est trouvé, le déplacement est annulé. Le chemin en cours d'un agent de navigation ou de pilotage du groupe est abandonné et redemandé, car le maillage de navigation n'est pas décalé. Voir O6. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/fog-depth-warp-entity-shift`**, créée depuis `main` (`80b850df`). Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et, si l'éditeur est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- **Shaders.** Un changement de shader n'est ✅ qu'après :
  - une compilation réelle de chaque `.fx` modifié par la commande établie en T0.1, pour chaque profil exécuté ;
  - une vérification à l'écran dans la démo de la phase ;
  - une passe de non-régression, fonctionnalité désactivée : `StaticModelDemo`, `MaterialDemo`, `SkinnedMeshDemo`, `LensFlareDemo` et `EnvironmentShowcaseDemo`, ou le cycle `CASAENGINE_DEMO_CYCLE` complet, sans différence visible et sans nouvel avertissement.

  Un test de texte ne suffit pas : `Pbr.fxh:42-44` documente une panne du compilateur OpenGL causée par une petite expression.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- **Documentation.** Toute tâche qui crée ou modifie un document de `docs/` met à jour l'index du dossier et lance `bash Tools/check-docs.sh --strict`. Un document de `docs/engine/` n'est créé qu'une fois le code présent, avec son en-tête complet.
- **ADR.** Créées avec le skill `adr`, au statut `Proposed`. Elles citent les décisions D5 → D11.
- Rappel moteur :
  - pas d'allocation, de LINQ ni de closure dans les chemins chauds ; restaurer tout état GPU modifié ;
  - sérialisation additive : nouveaux blocs omis quand ils valent leur valeur par défaut, mondes existants inchangés à l'octet près ;
  - le runtime ne dépend pas de l'éditeur ;
  - toute nouvelle constante de shader est liée pour **chaque** shader qui la déclare, car `ShaderWrapper.SetParameter` ignore en silence un paramètre absent (`ShaderWrapper.cs:71-81`), et un test le vérifie shader par shader.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, y compris les nouveaux (sérialisation, résolution, liaison des constantes par shader et par passe, utilitaire de déformation, décalage d'entités).
- `bash Tools/check-docs.sh --strict` : aucun constat.
- Smoke manuel :
  - démo « Fog » : les quatre modes et la hauteur, en éclairé, PBR (opaque et transparent), skinné et non éclairé, avec le ciel ;
  - démo « Depth warp » : un terrain et un personnage skinné ; leurs ombres restent posées sur le sol déformé, et la prépasse et le SSAO sont cohérents, y compris avec deux vues de caméras différentes ;
  - démo « Entity shift » : un personnage en `MoveTo`, un véhicule physique, un corps verrouillé et une source sonore décalés d'une grande distance ; aucun saut visible, aucun pic sonore, aucune perte de sol ;
  - non-régression : cycle `CASAENGINE_DEMO_CYCLE` complet, brouillard et déformation désactivés, sans nouvel avertissement ;
  - éditeur : le bloc Brouillard et le bloc Déformation s'éditent, s'annulent et s'enregistrent.
- `docs/` : une page par fonctionnalité, listée dans `docs/engine/README.md` ; `docs/engine/effect-file-inventory.md` et `docs/engine/demos-main-menu.md` à jour ; une ADR par décision de format ou d'API.

---

## Phase 0 — Socle

### ✅ T0.1 — Établir la base de build et la chaîne de shaders

- Objectif : partir d'un état mesuré. Savoir quel profil est réellement compilé et exécuté (OpenGL `vs_3_0`/`ps_3_0`, SM5, ou les deux selon la chaîne), et connaître le budget d'instructions et de constantes de `LitForward`, `LitPbr` et `skinEffect`.
- Sources : `CasaEngine/Content/Content.mgcb`, `CasaEngine.Shaders/Content/Content.mgcb`, `CasaEngine/CasaEngine.csproj`, `CasaEngine/Content/Shaders/Macros.fxh`, `CasaEngine.Shaders/ShaderCompiler.cs`, `CasaEngine.Editor/Runtime/EditorShaderSourceHotReloadService.cs`, `CasaEngine.Tests/Rendering/SceneDepthTargetGpuTests.cs`, sortie de build.
- Étapes :
  1. Lancer `dotnet build` sur les deux solutions et `dotnet test`. Noter les résultats et les échecs préexistants.
  2. Établir le profil de chaque chaîne : build de contenu, `ShaderCompiler` au runtime, rechargement à chaud de l'éditeur. Établir lequel les démos exécutent.
  3. Définir la commande de compilation d'un `.fx` utilisée par les tâches suivantes, sur le modèle de `SceneDepthTargetGpuTests`, et noter la taille ou le nombre d'instructions des trois shaders.
  4. Noter le constat dans la note de validation de cette tâche, ici même, avec ses preuves. Aucun document de `docs/engine/` n'est créé à ce stade.
- Validation : constat écrit avec ses preuves. Si la chaîne ne peut pas être établie : ⚠️ et question dans les Points ouverts.
- Note de validation (2026-12-07) :
  - **Prérequis du worktree.** Les sous-modules `MGUI` (`466b7c7a`) et `NvgSharp` (`9c0da031`) doivent être initialisés (`git submodule update --init`), sinon les deux solutions échouent (MSB3202).
  - **Builds.** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
  - **Tests.** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10 915 réussis, 2 échecs préexistants, sans rapport avec ce chantier : `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, deux tests d'allocation.
  - **Profil réellement compilé et exécuté.** La cible MSBuild `MonoGame.Content.Builder.Task` appelle `dotnet mgcb … /platform:DesktopGL`, ce qui remplace le `/platform:Windows` de `CasaEngine/Content/Content.mgcb:6` (journal de build). Les effets chargés par `Content.Load<Effect>` (`StaticMeshRendererComponent.cs:128-130`, `SkinnedMeshRendererComponent.cs:109`) sont donc compilés en OpenGL, soit la branche `vs_3_0`/`ps_3_0` de `Macros.fxh`. Les `.xnb` sont dans `CasaEngine/Content/bin/DesktopGL/Content/Shaders/`. Le rechargement à chaud de l'éditeur compile en `TargetPlatform.Windows`, donc en DirectX_11 (`vs_5_0`/`ps_5_0`).
  - **Commande de compilation d'un effet**, à lancer depuis `CasaEngine/Content` sous PowerShell, pour `<P>` = `DesktopGL` puis `Windows`. Les deux profils compilent sur cette machine (essai sur `SceneDepth.fx`).

    ```powershell
    dotnet mgcb /quiet /platform:<P> /outputDir:<tmp>\<P> /intermediateDir:<tmp>\obj<P> /importer:EffectImporter /processor:EffectProcessor /build:Shaders/<Name>.fx
    ```

    Sous Git Bash, les arguments `/x:` sont convertis en chemins : utiliser PowerShell.
  - **Budget de référence (taille des `.xnb` OpenGL, techniques comprises)** : `LitForward` 1 627 889 octets, `LitPbr` 2 067 323, `skinEffect` 563 855, `UnlitTexture` 7 171, `SceneDepth` 4 771, `ShadowDepth` 5 757, `SkyCubemap` 4 953. `mgfxc` ne publie pas de compte d'instructions ; un dépassement des limites `ps_3_0` se manifeste comme une erreur de compilation de la chaîne OpenGL, qui reste le critère.
  - **Vérification à l'écran sans intervention.** `CASAENGINE_START_DEMO="<titre>"`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH=<png>` et `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS` lancent une démo, enregistrent une capture et ferment le jeu (`DemosGame.cs:229`, `1135-1152`). Les cinq démos de non-régression se lancent et se ferment avec le code 0, sans avertissement. Seule `Lens flare demo` est identique au pixel près d'un lancement à l'autre ; les autres sont animées, donc la comparaison est visuelle.
- Commit : `docs(rendering): record the shader build profile and budget baseline`

---

## Phase 1 — Brouillard moderne

### ✅ T1.1 — Données du brouillard et résolution par vue

- Objectif : le bloc `fog` de D5, chargé, enregistré, cloné et résolu par vue, sans aucun effet visuel pour l'instant.
- Fichiers (sous `CasaEngine/Framework/Rendering/Environment/`) : `FogSettings.cs` (nouveau), `WorldEnvironmentSettings.cs`, `ResolvedEnvironmentSettings.cs` (champs, `EffectiveFogColor`, valeurs neutres dans `CreateLegacy`), `EnvironmentResolver.cs` ; `docs/decisions/<n>-fog-settings-are-a-world-environment-block.md`, `docs/decisions/0236-backfill-skeletal-animation-blending-port.md` (statut seulement), `docs/decisions/README.md` ; tests.
- Étapes :
  1. ADR au statut `Proposed` : bloc propre au monde, clés, valeurs par défaut, distance sphérique, composition prémultipliée, exclusions (D5 → D7). Elle cite ADR-0236 E14 comme la décision qu'elle remplace en partie. Le statut d'ADR-0236 et sa ligne d'index deviennent « Proposed (E14 superseded by ADR-<n>) ».
  2. `FogSettings` sur le modèle de `ColorPipelineSettings` : `IsDefault`, normalisation des valeurs non finies et négatives, `Load`/`Save`/`CopyFrom`.
  3. Intégration dans `Load`, `Save` (bloc omis quand il vaut sa valeur par défaut), `Clone`, `CopyFrom` et `ResetToDefaults`. Chaque `Load`, `ResetToDefaults` et `CopyFrom` incrémente la version, quel que soit le contenu.
  4. Résolution : copie dans `ResolvedEnvironmentSettings` ; la couleur est décodée après le positionnement de `LinearColorActive`.
- Validation :
  - tests de sérialisation : aller-retour, omission par défaut, clés insensibles à la casse, valeurs invalides ;
  - tests de résolution : surcharge de vue, invalidation après `MarkDirty`, et « charger un monde avec brouillard, résoudre, charger un monde sans bloc `fog` dans le même objet : le brouillard résolu est `Off` » ;
  - un monde existant est enregistré à l'identique ;
  - build, tests et `check-docs.sh --strict` verts.
- Note de validation (2026-12-07) :
  - **Livré.** `FogMode.cs` et `FogSettings.cs` (nouveaux, sous `CasaEngine/Framework/Rendering/Environment/` ; l'énumération a son propre fichier, comme `ColorPipelineMode`), bloc `Fog` de `WorldEnvironmentSettings` (`Load`, `Save` omis par défaut avec retrait d'une clé périmée, `Clone`, `CopyFrom`, `ResetToDefaults`), champs `Fog*` et `EffectiveFogColor` dans `ResolvedEnvironmentSettings` (valeurs neutres dans `CreateLegacy`), copie dans `EnvironmentResolver.Resolve`. `ResetToDefaults` (donc `Load`) et `CopyFrom` incrémentent maintenant `_version` quel que soit le contenu.
  - **ADR-0288** (`Proposed`) : numéro vérifié au moment de l'écriture (la dernière était 0287). ADR-0236 : statut et ligne d'index passés à « Proposed (E14 superseded by ADR-0288) ».
  - **Choix locaux, consignés dans l'ADR** (D5 ne les fixait pas) : couleur écrite en objet `{x, y, z}` comme `ambient_color`, composantes bornées à [0, 1] ; valeurs par défaut hors mode : couleur (0,5 ; 0,5 ; 0,5), `start` 10, `end` 100, `density` 0,01, `height` 0, `height_falloff` 0,1, `max_opacity` 1 ; valeur non finie ramenée à la valeur par défaut du champ, valeur négative ramenée à 0 ; aucune contrainte entre `start` et `end` dans les données (le shader de T1.2 devra gérer `end <= start`).
  - **Tests.** `CasaEngine.Tests/Rendering/FogSettingsTests.cs` (32 tests) : valeurs par défaut, normalisation, omission par défaut, retrait d'une clé périmée, aller-retour, un seul champ qui diffère, clés insensibles à la casse, clés absentes du bloc, valeurs invalides, `Clone`/`CopyFrom` dans les deux sens, incrément de version, surcharge de vue, `MarkDirty`, « charger un monde avec brouillard, résoudre, charger un monde sans bloc `fog` dans le même objet : `Off` », `ResetToDefaults` et `CopyFrom` aussi, `EffectiveFogColor`, `CreateLegacy`, monde existant enregistré à l'identique (`JToken.DeepEquals` après un aller-retour).
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché ; sa solution n'a pas été reconstruite). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 10 949 réussis, 0 échec (les deux tests d'allocation préexistants ont passé cette fois). `bash Tools/check-docs.sh --strict` : 0 violation. Aucun shader touché, donc ni compilation d'effet ni capture : aucun effet visuel à cette étape.
- Commit : `feat(rendering): add world fog settings and their per-view resolution`

### ✅ T1.2 — Brouillard dans les shaders éclairés, PBR et skinnés, et démo minimale

- Objectif : le brouillard visible dans `LitForward_PixelLighting_*`, `LitPbr` et les techniques de couleur de `skinEffect`. Une démo minimale permet la vérification à l'écran dès cette tâche.
- Fichiers :
  - shaders (`CasaEngine/Content/Shaders/`) : `Fog.fxh` (nouveau), `Lighting.fxh`, `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx` ;
  - `CasaEngine/Content/Content.mgcb` et `CasaEngine.Shaders/Content/Content.mgcb` s'il faut déclarer l'include ;
  - `ShaderParameterNames.cs`, `EnvironmentShaderBinder.cs` ;
  - `CasaEngine.Demos/Demos/FogDemo.cs` (nouveau, minimal), `CasaEngine.Demos/DemosGame.cs` (`AddDemo` sous `ThemeRendering`, après `EnvironmentShowcaseDemo`) ;
  - `docs/engine/effect-file-inventory.md` ;
  - tests de texte concernés et nouveau test de liaison.
- Étapes :
  1. Écrire `ApplyFog(color, positionWS, fogColorScale)`, où `fogColorScale` vaut `diffuseOpacity` dans `ShadePbr` et 1 ailleurs (D6) : les trois modes, l'atténuation en hauteur et l'opacité maximale, sans branchement dynamique coûteux. Quand le mode est `Off`, la couleur sort inchangée.
  2. Déclarer les constantes de façon identique dans les `cbuffer` partagés, comme l'exige `PbrShaderCoverageTests.cs:389-416`.
  3. Appliquer le brouillard :
     - dans `LitPbr.fx`, dans `ShadePbr`, après l'ajout de l'ambiant du matériau (`:600-609`) et avant le retour (`:612`), avec le facteur `diffuseOpacity` (D6) ;
     - dans `skinEffect.fx`, avec le `lerp` simple, avant l'étape de prémultiplication (`:477-481`, `:556-560`) ;
     - dans `Lighting.fxh`/`LitForward.fx`, sur la couleur finale.
  4. Lier les constantes dans `EnvironmentShaderBinder.Bind`. Ce chemin suffit pour les passes de couleur, qui appellent `BindGlobals` ; vérifier que `ShaderBindCache.ResetFrame` est appelé à chaque vue.
  5. Mettre à jour les tests de texte qui cassent, et ajouter un test qui vérifie que chaque shader déclare et reçoit les constantes du brouillard.
  6. Démo minimale : un sol, un modèle éclairé, un modèle PBR opaque et un transparent, un modèle skinné, et une touche qui fait défiler les modes.
  7. Inventaire des shaders : ajouter `Fog.fxh` et ses consommateurs, mettre à jour `Verified against`.
- Validation : chaque `.fx` modifié compilé par la commande de T0.1, sans dépasser le budget mesuré ; build et tests verts ; démo vérifiée à l'écran, transparent compris, et un matériau PBR opaque dont la texture a un alpha inférieur à 1 reçoit le même brouillard qu'un matériau d'alpha 1 ; non-régression des démos existantes, brouillard désactivé (sinon 🧪).
- Note de validation (2026-12-07) :
  - **Livré.** `Fog.fxh` (nouveau) : `ApplyFog(color, positionWS, fogColorScale)`, avec retour anticipé quand `FogMode` vaut 0 (sortie identique bit à bit), distance sphérique à `EyePosition`, trois modes sans branchement coûteux (sélection par comparaisons de la constante), opacité maximale, atténuation en hauteur par la forme fermée de l'intégrale de `exp(-falloff × max(y − height, 0))` le long du segment œil-surface (moyenne qui met à l'échelle la distance). Quatre constantes déclarées à l'identique, sans emplacement imposé, dans le `cbuffer` de `LitForward`, `LitPbr` et `skinEffect` : `FogMode`, `FogColor`, `FogDistanceParameters` (début, fin, densité, opacité maximale), `FogHeightParameters` (actif, hauteur, atténuation). `Lighting.fxh` n'est pas modifié (l'include est fait par chaque `.fx`) et aucun `.mgcb` n'est touché (les `.fxh` du dossier sont trouvés sans déclaration).
  - **Application.** `LitPbr.fx` : dans `ShadePbr`, après l'ambiant du matériau et avant le retour, avec `diffuseOpacity` (D6). `LitForward.fx` : fin des huit pixel shaders `PSBasicPixelLighting*` (les techniques vertex-lit, `PSBasic` et `PSBasicTx` n'en reçoivent pas, D7). `skinEffect.fx` : `PixelShaderRiggedModelDraw` et `PixelShaderRiggedModelDrawPbr`, avant l'étape de prémultiplication ; les techniques de normales et de débogage n'en reçoivent pas.
  - **Liaison.** `ShaderParameterNames` (quatre noms), `EnvironmentShaderBinder.BindFog` appelé par `Bind` donc par `ShaderBindCache.BindGlobals` : le mode est écrit à chaque liaison, les autres constantes seulement quand il n'est pas `Off`. `ShaderBindCache.ResetFrame` est appelé au début de chaque `Flush` (donc de chaque vue) dans `StaticMeshRendererComponent` et `SkinnedMeshRendererComponent`. Les passes de profondeur et d'ombre ne lisent pas le brouillard.
  - **Démo.** `FogDemo` (titre « Fog », thème Rendering, après « Environment showcase », touche `M` : action `Fog.Mode` ajoutée à `demos-input.buttonsMapping`) : un sol et six colonnes sur quatre rangées en profondeur (sphère éclairée, sphère PBR opaque, sphère PBR alpha-test dont la texture a un alpha de 0,5, sphère PBR transparente, personnage skinné Blinn-Phong et PBR). Variables de banc : `CASAENGINE_FOG_DEMO_MODE`, `CASAENGINE_FOG_DEMO_HEIGHT=1`. Inventaire des shaders et liste des démos mis à jour.
  - **Compilation réelle** (commande de T0.1, sans le `.` final de l'énoncé : `/build:Shaders/<Name>.fx` suffit) : `LitForward`, `LitPbr` et `skinEffect` compilent pour `DesktopGL` et `Windows`, 0 erreur. Les 6 avertissements `X4000` de `LitPbr` pour `Windows` sont préexistants (même nombre sur le fichier d'origine). Budget (`.xnb` OpenGL) : `LitForward` 1 627 889 → 1 668 593 octets, `LitPbr` 2 067 323 → 2 106 133, `skinEffect` 563 855 → 574 883 (+2 % chacun). O4 ne se pose pas.
  - **Tests.** `FogShaderCoverageTests.cs` : texte des trois shaders (constantes, include après le `cbuffer`, position de l'appel dans chaque pixel shader, avant la prémultiplication pour `skinEffect`, dernier terme pour `ShadePbr`, exclusions) ; `FogShaderBindingGpuTests` : sur les trois effets compilés réellement, les quatre constantes existent, reçoivent les valeurs résolues, la couleur est décodée en vue linéaire et le mode retombe à 0 pour une vue sans brouillard. Aucun test existant n'a eu besoin d'être modifié.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché ; `CasaEngine.Tests` n'est pas dans cette solution et se construit à part). `dotnet test` : 10 972 tests, 1 à 2 échecs selon la passe, tous dans `CasaEngine.Tests.Audio` (`OpenAlCallbackDeviceLossTests`, `SoftwareAudioBackendTests`, tests de délai sensibles à la charge de la machine, sans lien avec ce chantier) ; les deux classes passent seules (18 tests). Les deux tests d'allocation préexistants ont passé. `bash Tools/check-docs.sh --strict` : 0 violation.
  - **Vérification à l'écran** (captures de la démo « Fog » : quatre modes et mode linéaire avec hauteur, regardées une à une). Sans brouillard, l'image est celle d'une scène éclairée ordinaire ; en `Linear`, `Exponential` et `ExponentialSquared`, les rangées lointaines se fondent dans la couleur du fond pour toutes les colonnes : éclairé, PBR opaque, PBR alpha-test, PBR transparent (la sphère de verre reste translucide et prend la couleur du brouillard) et les deux personnages skinnés. Avec l'atténuation en hauteur, le brouillard s'éclaircit nettement (l'œil est à 5 m, la densité y vaut exp(−1,75)). Le PNG de capture porte un canal alpha : la sphère alpha-test s'y affiche pâle dans une visionneuse, mais ses pixels valent ceux de la sphère opaque (par exemple (28, 67, 123) contre (27, 64, 117) sans brouillard, (68, 99, 145) contre (68, 99, 141) en linéaire), donc le même brouillard.
  - **Non-régression, brouillard désactivé** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près (0 pixel différent) ; `Skinned mesh demo` (animée) et `Environment showcase` (caméra différente d'un lancement à l'autre, y compris entre deux références) comparées visuellement, sans différence visible ; la `PBR material demo` (profil de banc de validation) lancée et regardée : rendu normal. Aucun avertissement ni erreur dans les journaux, code de sortie 0.
  - **Limites constatées.** La couleur du brouillard n'a pas été regardée à l'écran en pipeline `LinearHdr` (le décodage est couvert par le test de liaison) ; l'éditeur, le ciel et `UnlitTexture` relèvent de T1.3 à T1.5.
- Commit : `feat(rendering): apply fog in lit, PBR and skinned shaders`

### ✅ T1.3 — Brouillard dans le shader non éclairé

- Objectif : `UnlitTexture` reçoit le brouillard.
- Fichiers : `CasaEngine/Content/Shaders/UnlitTexture.fx` (déclaration de `EyePosition` et des constantes du brouillard, position monde en sortie du VS), `UnlitTextureMaterial.cs` si une liaison manque, `FogDemo.cs` (un modèle non éclairé), `docs/engine/effect-file-inventory.md`, tests.
- Étapes : ajouter `UnlitTexture` au test de liaison par shader de T1.2.
- Validation : comme T1.2.
- Note de validation (2026-12-08) :
  - **Livré.** `UnlitTexture.fx` déclare `EyePosition` et les quatre constantes du brouillard (variables globales, avant `#include "Fog.fxh"`, car cet effet n'utilise pas les macros de `cbuffer`), le VS écrit la position monde (`PositionWS : TEXCOORD1`, calculée avec `World`) et les deux pixel shaders (`PS_Textured`, `PS_Colored`) appellent `ApplyFog(color.rgb, input.PositionWS, 1.0f)` après le test alpha. `UnlitTextureMaterial.cs` n'est pas modifié : `World` y est déjà posé, et `EyePosition` ainsi que les constantes du brouillard arrivent par `ShaderBindCache.BindGlobals` (le chemin `RenderPass.DrawItem` l'appelle pour tout shader).
  - **Démo.** `FogDemo` : septième colonne, une sphère non éclairée (`UnlitTextureMaterial`, teinte rouge) ; espacement des colonnes ramené de 3,6 à 3,2 m pour que la dernière reste dans le cadre. Inventaire des shaders mis à jour (`UnlitTexture.fx`, `Fog.fxh`, `Verified against`).
  - **Compilation réelle** (commande de T0.1) : `UnlitTexture` compile pour `DesktopGL` et `Windows`, 0 erreur, 0 avertissement. Taille du `.xnb` OpenGL : 7 171 → 18 521 octets (le shader reste très petit ; la taille vient du code de `Fog.fxh`). O4 ne se pose pas.
  - **Tests.** `FogShaderCoverageTests` : un test de texte pour `UnlitTexture` (déclarations avant l'include, position monde, `ApplyFog` après le test alpha dans les deux pixel shaders) ; `UnlitTexture` ajouté aux deux tests de liaison par shader sur effet compilé (`FogShaderBindingGpuTests`), qui vérifient aussi que `EyePosition` existe sur les quatre effets. `dotnet build CasaEngine.MonoGame.sln` : 0 erreur ; `dotnet test` : 10 975 réussis, 0 échec, 0 ignoré. `bash Tools/check-docs.sh --strict --only <fichiers modifiés>` : 0 violation (le contrôle complet dure près de 8 minutes sur cette machine).
  - **Vérification à l'écran** (captures de la démo « Fog », regardées une à une) : sans brouillard la sphère non éclairée est rouge uni ; en `Linear`, `Exponential`, `ExponentialSquared` et linéaire avec hauteur, les rangées lointaines se fondent dans la couleur du fond comme les autres colonnes (la sphère proche reste rouge, la plus lointaine devient presque invisible).
  - **Non-régression, brouillard désactivé** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près (0 pixel différent) ; `Skinned mesh demo` (animée, 0,05 % de pixels) et `Environment showcase` (caméra différente d'un lancement à l'autre) regardées : rendu normal. Aucun avertissement ni erreur, code de sortie 0.
  - **Couverture du non éclairé.** La `Material system demo` dessine un cube de verre `UnlitTextureMaterial` (`MaterialDemo.cs:264-267`) : son image est identique au pixel près à la référence avec le brouillard désactivé, ce qui vérifie `UnlitTexture` sans brouillard à l'écran en plus de la sphère de la démo « Fog » en mode `Off`.
- Commit : `feat(rendering): apply fog in the unlit shader`

### ⚠️ T1.4 — Horizon du ciel (optionnel, selon O1)

- **Bloquée : attend la réponse de l'auteur à O1** (le ciel reçoit-il le brouillard près de l'horizon, ou reste-t-il intact ?). Rien n'est implémenté.

- Objectif : si l'auteur le retient, le ciel cubemap est mélangé à la couleur du brouillard près de l'horizon, selon l'élévation de la direction de vue, avec un réglage `sky_blend` (0 par défaut).
- Fichiers : `CasaEngine/Content/Shaders/SkyCubemap.fx`, `SkyCubemapRenderer.cs`, `FogSettings.cs`, `FogDemo.cs`, `docs/engine/effect-file-inventory.md`, tests.
- Validation : build, tests, vérification à l'écran ; le ciel est inchangé quand `sky_blend` vaut 0.
- Commit : `feat(rendering): blend the sky toward the fog colour at the horizon`

### 🧪 T1.5 — Éditeur, démo complète et documentation du brouillard

- Objectif : régler le brouillard dans l'éditeur, compléter la démo, documenter.
- Fichiers :
  - `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` : bloc « Fog » dans `BuildWorldPropertyEditors`, avec `ApplyWorldEnvironmentChange` pour l'annulation et `MarkDirty` ;
  - `FogDemo.cs` : réglages en direct de tous les champs, et les surcharges `Title`, `Description`, `Controls`, `Highlights`, `DocumentationPath` ;
  - `docs/engine/demos-main-menu.md` (ligne de la démo) ;
  - `docs/engine/fog.md` (nouveau, statut `Implemented`), `docs/engine/README.md` (section rendu), `docs/engine/environment-system-v1.md`.
- Étapes : refaire la vérification à l'écran de T1.2 → T1.4 restées en 🧪, et mettre à jour leur statut dans le même commit.
- Validation : build des deux solutions ; démo lancée, avec les quatre modes et la hauteur vus à l'écran ; dans l'éditeur, modifier, annuler et enregistrer, puis vérifier le JSON ; `check-docs.sh --strict` vert.
- Note de validation (2026-12-08) :
  - **Livré.** Éditeur : section « Fog » de `EntityDetailsPanel.BuildWorldPropertyEditors` (mode, couleur, début, fin, densité, atténuation en hauteur, hauteur, atténuation, opacité maximale), chaque champ passant par `ApplyWorldEnvironmentChange` (historique, annuler/rétablir, `MarkDirty`), placée entre la grille de l'environnement et celle des ombres. Démo « Fog » : tous les champs se règlent en direct (`M` mode, `H` hauteur, `F` champ suivant, `Page Haut`/`Page Bas` ou pavé numérique `+`/`-` pour changer le champ choisi, la couleur parcourt quatre teintes et le fond la suit), quatre nouvelles actions `Fog.*` dans `demos-input.buttonsMapping`, texte des valeurs courantes dans le coin, surcharges `Controls`, `Highlights`, `DocumentationPath`. Documentation : `docs/engine/fog.md` (nouveau, `Implemented`), lignes ajoutées à `docs/engine/README.md` et `docs/engine/environment-system-v1.md`. La ligne de la démo dans `docs/engine/demos-main-menu.md` citait déjà « Fog » et n'a pas changé.
  - **Statut des tâches précédentes.** T1.2 et T1.3 étaient déjà ✅, aucune n'était restée en 🧪 : rien à rejouer. T1.4 est bloquée sur O1 (pas de ciel à vérifier).
  - **Build et tests.** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur. `dotnet test` : 10 975 réussis, 0 échec (dont `DemoInputConfigurationTests`, qui relie les actions du code au fichier d'entrées). `bash Tools/check-docs.sh --strict --only` sur les quatre documents touchés : 0 violation.
  - **Démo à l'écran** (captures de la démo « Fog », regardées une à une) : `Off` (aucun brouillard), `Linear`, `Exponential`, `ExponentialSquared` et `Linear` avec atténuation en hauteur : les rangées lointaines se fondent dans la couleur du fond selon le mode, le texte du coin donne le mode, la case d'atténuation et les sept valeurs. Les touches de réglage en direct n'ont pas été pressées dans une session interactive (les captures partent des variables de banc) : le chemin `AdjustField` n'est vérifié que par la compilation et la lecture.
  - **Non-régression** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près ; `Skinned mesh demo` (animée, 0,37 % de pixels) et `Environment showcase` (caméra différente d'un lancement à l'autre) regardées : rendu normal. Aucun avertissement ni erreur, code de sortie 0.
  - **Manque (raison du statut 🧪).** La vérification dans l'éditeur (modifier un champ de brouillard, annuler, enregistrer, lire le JSON `fog`) n'a pas été faite : l'éditeur est une application native qui ne peut pas être pilotée depuis cette session (pas d'accès GUI), et la commande distante `property.set` n'atteint pas les réglages du monde. Le code compile et la sérialisation est couverte par `FogSettingsTests`, mais l'affichage de la section, l'historique et l'enregistrement restent à contrôler à la main : sélectionner la racine du monde, changer le mode et la couleur, Ctrl+Z, enregistrer, vérifier le bloc `fog` du `.world`.
- Commit : `feat(editor): edit world fog and complete the fog demo`

---

## Phase 2 — Déformation de hauteur selon la profondeur

### ✅ T2.1 — Données de la déformation et utilitaire C#

- Objectif : le bloc `depth_warp` de D9 et un utilitaire C# `DepthWarp.Apply(Vector3 position, in DepthWarpView view)` qui reprend exactement la formule des shaders.
- Fichiers : `CasaEngine/Framework/Rendering/Environment/DepthWarpSettings.cs` (nouveau), `WorldEnvironmentSettings.cs`, `ResolvedEnvironmentSettings.cs`, `EnvironmentResolver.cs`, `CasaEngine/Framework/Rendering/DepthWarp.cs` (nouveau), ADR `<n>-render-only-depth-based-height-warp.md` (`Proposed`, D4 et D8 → D9), `docs/decisions/README.md`, tests.
- Validation :
  - tests de sérialisation et de résolution comme T1.1, y compris le chargement successif avec puis sans bloc ;
  - tests de l'utilitaire : k = 0 donne l'identité, profondeur ≤ 0 donne l'identité, `y = y0` est fixe, clamp à 0 au-delà de 1/k ;
  - build, tests et `check-docs.sh --strict` verts.
- Note de validation (2026-12-08) :
  - **Livré.** `DepthWarpSettings.cs` (nouveau, sous `CasaEngine/Framework/Rendering/Environment/`), bloc `DepthWarp` de `WorldEnvironmentSettings` (`Load`, `Save` omis par défaut avec retrait d'une clé périmée, `Clone`, `CopyFrom`, `ResetToDefaults`), champs `DepthWarpEnabled`, `DepthWarpPivotHeight` et `DepthWarpStrength` dans `ResolvedEnvironmentSettings` (valeurs neutres dans `CreateLegacy`), copie dans `EnvironmentResolver.Resolve`. `CasaEngine/Framework/Rendering/DepthWarp.cs` (nouveau) : `DepthWarpView` (œil, direction avant, hauteur du pivot, force), `DepthWarpView.Create` (force à 0 quand la déformation est désactivée) et `DepthWarp.Apply`, `DeltaY`, `Depth`, `HeightScale`, qui reprennent la formule de D8.
  - **ADR-0289** (`Proposed`) : numéro vérifié au moment de l'écriture (la dernière était 0288, et `main` s'arrête à 0287). Elle consigne D4, D8 et D9.
  - **Choix locaux, consignés dans l'ADR** (D9 ne les fixait pas) : valeurs par défaut `enabled` faux, `pivot_height` 0, `strength` 0,01 ; valeur non finie ramenée à la valeur par défaut du champ, `strength` négative ramenée à 0, `pivot_height` quelconque si finie ; clés `enabled`, `pivot_height`, `strength` lues sans tenir compte de la casse.
  - **Tests.** `CasaEngine.Tests/Rendering/DepthWarpTests.cs` (35 tests) : valeurs par défaut, normalisation, omission par défaut, retrait d'une clé périmée, aller-retour, un seul champ qui diffère, clés insensibles à la casse, `Clone`/`CopyFrom`, surcharge de vue, `MarkDirty`, « charger un monde avec déformation, résoudre, charger un monde sans bloc dans le même objet : désactivée », `ResetToDefaults` et `CopyFrom` aussi, `CreateLegacy`, monde existant enregistré à l'identique ; utilitaire : k = 0 et vue neutre donnent l'identité, profondeur ≤ 0 donne l'identité, `y = y0` est fixe à toute profondeur, valeur exacte à mi-chemin, position sous le pivot, clamp à 0 à partir de 1/k, profondeur mesurée le long de la direction avant seulement.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 008 réussis, 2 échecs, ceux des deux tests d'allocation préexistants (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`). `bash Tools/check-docs.sh --strict` : 0 violation. Aucun shader touché, donc ni compilation d'effet ni capture : aucun effet visuel à cette étape.
- Commit : `feat(rendering): add render-only depth warp settings and helper`

### ✅ T2.2 — Déformation dans les passes de couleur, et démo minimale

- Objectif : `DepthWarp.fxh` (D8) appliqué dans `Lighting.fxh` (`ComputeCommonVSOutput*`), `LitPbr.fx`, `UnlitTexture.fx` et les VS de couleur de `skinEffect.fx`. `PositionWS` est déformée avec la position de clip.
- Fichiers :
  - shaders cités et `DepthWarp.fxh` (nouveau) ;
  - `LitDiffuseMaterial.cs`, `LitPbrMaterial.cs`, `UnlitTextureMaterial.cs`, `SkinnedMeshRendererComponent.cs` (boucle de couleur), `ShaderParameterNames.cs` : chaque site pose `World`, les constantes de la caméra de la vue et `ViewProjRowY` depuis le `RenderFrame` courant ;
  - `CasaEngine.Demos/Demos/DepthWarpDemo.cs` (nouveau, minimal : grand terrain, personnage skinné), `CasaEngine.Demos/DemosGame.cs` (`AddDemo` sous `ThemeRendering`) ;
  - `docs/engine/effect-file-inventory.md` ;
  - tests.
- Validation : avec la déformation désactivée, le rendu est identique (les constantes neutres donnent `Δy = 0`) ; compilation réelle ; test de liaison par shader ; démo vérifiée à l'écran ; non-régression des démos existantes (sinon 🧪).
- Note de validation (2026-12-08) :
  - **Livré.** `DepthWarp.fxh` (nouveau) : `ComputeDepthWarpDeltaY(positionWS)` (`d = dot(PositionWS - WarpEye, WarpForward)`, `Δy = (y0 - y) × (1 - saturate(1 - k × d))`) et `ApplyDepthWarpToClip(clip, Δy)` (`clip + Δy × WarpViewProjRowY`). Les trois constantes tiennent dans trois `float4` : `WarpEyeStrength` (œil, force), `WarpForwardPivot` (direction avant, hauteur du pivot) et `WarpViewProjRowY` (ligne Y de la vue-projection de la passe). Avec la force à 0, `Δy` vaut exactement 0 et la position de clip sort inchangée.
  - **Shaders.** `Lighting.fxh` : les trois `ComputeCommonVSOutput*` corrigent la position de clip, et `PixelLighting` et `WithLighting` éclairent la position monde déformée. `LitForward.fx`, `LitPbr.fx` et `skinEffect.fx` déclarent les constantes dans leur `cbuffer` et incluent `DepthWarp.fxh` avant `Lighting.fxh`. `LitPbr` passe par `ComputeCommonVSOutputPixelLighting` (donc aucune autre modification), comme les deux VS tangente. `skinEffect.fx` : `VertexShaderRiggedModelDraw` et sa variante dual quaternion, partagés par les techniques Blinn-Phong, PBR et de normales ; les VS d'ombre, de profondeur et de débogage sont laissés à T2.3. `UnlitTexture.fx` : constantes en globaux, VS corrigé, `PositionWS` déformée lue par le brouillard.
  - **Liaison.** `DepthWarpShaderBinder` (nouveau, `CasaEngine/Framework/Rendering/`) : `Bind(shader, in RenderContext)` pour les passes de couleur et `Bind(shader, in RenderFrame, in ResolvedEnvironmentSettings, in Matrix passViewProjection)` pour T2.3 (lumière pour les ombres) ; il écrit les trois constantes à chaque appel, sans dépendre de `BindGlobals`. La direction avant vient de la matrice de vue (`-M13, -M23, -M33`). `LitDiffuseMaterial.Bind`, `LitPbrMaterial.Bind` et `UnlitTextureMaterial.Bind` l'appellent après avoir posé `World` ; `SkinnedMeshRendererComponent` n'a pas eu besoin de modification, sa boucle de couleur passe par ces `Bind` (y compris `BindPbrMaterial`). Trois noms ajoutés à `ShaderParameterNames`.
  - **Démo.** `DepthWarpDemo` (titre « Depth warp », thème Rendering, après « Fog », touche `M` : action `DepthWarp.Toggle` ajoutée à `demos-input.buttonsMapping`) : un terrain de 400 m, 84 piliers de hauteurs différentes en douze rangées (éclairé, PBR et non éclairé en alternance) et deux personnages skinnés, un proche et un lointain. Variable de banc : `CASAENGINE_DEPTH_WARP_DEMO_ENABLED=0` démarre sans déformation. `DocumentationPath` n'est pas surchargé : `docs/engine/depth-warp.md` n'existe pas avant T2.5 (`check-docs.sh --strict` le réclamerait). Inventaire des shaders et liste des démos mis à jour.
  - **Compilation réelle** (commande de T0.1) : `LitForward`, `LitPbr`, `skinEffect` et `UnlitTexture` compilent pour `DesktopGL` et `Windows`, 0 erreur ; les 6 avertissements `X4000` de `LitPbr` pour `Windows` sont préexistants. Budget (`.xnb` OpenGL) : `LitForward` 1 668 593 → 1 686 335 octets, `LitPbr` 2 106 133 → 2 108 411, `skinEffect` 574 883 → 577 117, `UnlitTexture` 19 865. O4 ne se pose pas.
  - **Tests.** `DepthWarpShaderCoverageTests.cs` : texte des quatre effets (constantes, include avant `Lighting.fxh`, VS corrigés, `ComputeCommonVSOutput*`, lighting sur la position déformée, include sans constante propre), la correction de clip `clip + Δy × ligne Y` égale à la projection de la position que renvoie `DepthWarp.Apply`, la direction avant lue dans la matrice de vue égale à celle de `CreateLookAt` ; `DepthWarpShaderBindingGpuTests` : sur les quatre effets compilés réellement, les trois constantes existent, reçoivent l'œil, la direction, le pivot et la force de la vue, la ligne Y de la matrice de passe donnée, pour deux caméras différentes dans le même effet, et la force retombe à 0 pour une vue sans déformation. Un test du brouillard (`FogShaderCoverageTests`) fixait la ligne `output.PositionWS = mul(...)` de `UnlitTexture.fx` : mis à jour.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 027 réussis, 1 échec, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (préexistant) ; une première passe avait aussi échoué sur `CharacterControllerMovementObstacleTests.Move_ProbeIntroducesNoAllocation`, un test d'allocation sensible à la charge de la machine, qui passe seul et à la passe suivante. `bash Tools/check-docs.sh --strict` : 0 violation.
  - **Vérification à l'écran** (démo « Depth warp », captures regardées avec et sans déformation). Avec la déformation, les piliers lointains (éclairé, PBR, non éclairé) s'aplatissent vers l'horizon, le personnage lointain est écrasé et le proche est inchangé ; sans elle, les mêmes piliers et personnages gardent leur hauteur réelle. L'éclairage des faces reste cohérent sur la géométrie déformée.
  - **Non-régression, déformation désactivée** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près (0 pixel différent) ; `Skinned mesh demo` (animée, 0,95 % de pixels différents) et `Environment showcase` (caméra différente d'un lancement à l'autre) comparées visuellement, sans différence visible. Aucun avertissement ni erreur dans les journaux, code de sortie 0.
  - **Limites constatées.** Les passes de profondeur et d'ombre ne sont pas déformées (T2.3) : la démo n'active donc ni ombre ni SSAO, et les ombres des objets déformés seraient fausses avec la déformation active. Le test de liaison vérifie les constantes écrites, pas l'image produite par chaque shader : celle-ci est vérifiée à l'écran sur la démo, y compris `LitForward`, `LitPbr`, `UnlitTexture` et le skinné. La hauteur d'un modèle à sommets peu nombreux (un cube) est déformée par interpolation entre ses sommets, pas par pixel : documenté en T2.5.
- Commit : `feat(rendering): apply the depth warp in colour passes`

### ✅ T2.3 — Déformation dans la prépasse de profondeur et la passe d'ombres

- Objectif : `SceneDepth.fx`, `ShadowDepth.fx` et les techniques de profondeur et d'ombre de `skinEffect.fx` déforment avec la caméra de la vue. La position de clip est corrigée par la ligne Y de la vue-projection **de la passe** (D8).
- Fichiers : shaders cités (ajout de `World` là où il manque) ; `SceneDepthPass.cs` (dessin de profondeur), `ShadowPass.cs` (dessin d'un projeteur), `SkinnedMeshRendererComponent.cs` (dessins de profondeur `:527-533` et d'ombre `:869-876`) ; `DepthWarpDemo.cs` (ombres, SSAO activable, deuxième vue) ; `docs/engine/effect-file-inventory.md` ; tests de texte (`SceneDepthShaderCoverageTests.cs:39`).
- Étapes :
  1. Chaque dessin de profondeur et d'ombre pose lui-même `World`, `WarpEye`, `WarpForward` et les paramètres de la vue courante, ainsi que `ViewProjRowY` de la passe (caméra pour la profondeur, lumière pour les ombres), sans dépendre de `BindGlobals`.
  2. Test à deux vues de caméras différentes : les dessins de profondeur et d'ombre skinnés et statiques reçoivent les constantes de la vue courante.
- Validation : démo — les ombres d'un personnage restent sous lui sur un sol déformé, et le SSAO ne montre ni halo ni décalage, avec une et deux vues ; non-régression des démos existantes ; build et tests verts.
- Note de validation (2026-12-08) :
  - **Livré.** Shaders : `SceneDepth.fx` et `ShadowDepth.fx` déclarent `World` et les trois constantes de `DepthWarp.fxh` (en globaux) et corrigent la position de clip dans `VS_Main` avant de lire la profondeur de vue ou la profondeur d'ombre ; les quatre VS de profondeur et d'ombre de `skinEffect.fx` (linéaire et dual quaternion) font de même avec `World` du `cbuffer`. Le VS de débogage reste hors de la déformation. Liaison : `SceneDepthPass`, `ShadowPass`, `DrawSceneDepthMesh` et `DrawRiggedMeshShadowCaster` posent eux-mêmes `World` et appellent `DepthWarpShaderBinder.Bind` avec la vue courante, la matrice vue-projection de la caméra pour les profondeurs et celle de la lumière pour les ombres (`ShadowPass.DrawShadowCaster` reçoit désormais le `RenderContext`). Aucune de ces passes ne dépend de `BindGlobals`.
  - **Démo « Depth warp ».** Soleil qui projette des ombres (résolution 2048, `MaxDistance` 64), piliers et personnages skinnés qui projettent, `CASAENGINE_DEPTH_WARP_DEMO_SHADOWS=0` coupe les ombres, `CASAENGINE_DEPTH_WARP_DEMO_SECOND_VIEW=1` partage la fenêtre en deux vues de deux caméras. Le SSAO s'active avec les variables communes (`CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr`, `CASAENGINE_DEMO_SSAO=1`).
  - **Compilation réelle** (commande de T0.1) : `SceneDepth`, `ShadowDepth` et `skinEffect` compilent pour `DesktopGL` et `Windows`, 0 erreur. Budget (`.xnb` OpenGL) : `SceneDepth` 4 771 → 6 509 octets, `ShadowDepth` 5 757 → 7 473, `skinEffect` 577 117 → 582 271. O4 ne se pose pas.
  - **Tests.** `SceneDepthPrepassGpuTests.DepthWarp.cs` (classe rendue `partial`, tests sur effets compilés et vrai périphérique) : un mur face à la caméra couvre 22 lignes sans déformation et 12 avec (`k` = 0,01 à 50 unités, échelle 0,5), pour la profondeur statique et skinnée (deux modes), avec une profondeur écrite inchangée ; le même mur dans la carte d'ombre de la lumière couvre 20 lignes puis 10 pour l'ombre statique (`ShadowPass`) et skinnée (deux modes) ; un test à deux vues de caméras différentes vérifie, pour les quatre sites (profondeur statique, profondeur skinnée, ombre statique, ombre skinnée), que l'œil, la direction avant, le pivot et la force sont ceux de la vue courante, que la ligne Y est celle de la matrice de la passe (lumière pour les ombres, différente de celle de la caméra) et que `World` est celle du dessin. `DepthWarpShaderCoverageTests` : texte des deux effets statiques et des quatre VS skinnés.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 037 réussis, 2 échecs, ceux des deux tests d'allocation préexistants (`CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` et `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`). `bash Tools/check-docs.sh --strict` : 0 violation.
  - **Vérification à l'écran** (démo « Depth warp », captures regardées). Avec la déformation, les ombres des piliers et du personnage proche restent posées sous eux sur le sol, plus courtes que sans déformation, comme les objets ; le SSAO (LinearHdr, `CASAENGINE_DEMO_SSAO=1`) n'ajoute ni halo ni décalage, déformation active ou non ; avec deux vues (`SECOND_VIEW=1`), chaque vue est déformée depuis sa propre caméra, ombres comprises.
  - **Correction après vérification (deux vues, pipeline Legacy).** Avec `SECOND_VIEW=1` seul, la première vue était noire et le HUD absent (ombres actives, pipeline de couleur Legacy), déformation active ou non : ce n'est pas la déformation. Cause : sur le pipeline Legacy, chaque vue avec ombres est dessinée dans une cible de scène puis recopiée sur le back buffer ; relier le back buffer (`SetRenderTarget`) à la fin de la deuxième vue l'efface (`RenderTargetUsage.DiscardContents`), donc seule la dernière vue reste. Le chemin LinearHdr relie le back buffer avec `PreserveContents` pour ce seul appel, et l'ADR-0105 précise que le chemin Legacy ne le fait jamais : le moteur n'est donc pas modifié. La démo met le monde en `LinearHdr` quand elle démarre avec deux vues et des ombres (`ConfigureSceneLighting`) ; sa documentation de classe dit que, avec `CASAENGINE_DEMO_COLOR_PIPELINE=Legacy` explicite, seule la dernière vue reste visible sauf si les ombres sont coupées. Recontrôle (captures regardées, `SECOND_VIEW=1` seul) : les deux moitiés sont rendues avec leurs ombres et le HUD, déformation active et coupée ; avec `SHADOWS=0`, les deux vues restent rendues ; une vue seule, inchangée. Essai de contrôle de la cause : relier le back buffer avec `PreserveContents` dans le chemin Legacy rendait aussi les deux vues (essai annulé, hors périmètre). Limite connue du moteur, hors périmètre : sur le pipeline Legacy, une division d'écran de vues avec ombres ne garde que la dernière vue.
  - **Non-régression, déformation désactivée** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près (0 pixel différent) ; `Skinned mesh demo` (animée, ombres de personnages, 1,04 % de pixels différents) et `Environment showcase` (caméra différente d'un lancement à l'autre) comparées visuellement, sans différence visible. Aucun avertissement ni erreur dans les journaux, code de sortie 0.
  - **Limites constatées.** Le test de liaison lit `World` comme un ensemble de valeurs (le compilateur OpenGL réduit la matrice à 4x3 dans `SceneDepth` et `ShadowDepth`). La passe d'ombre n'est pas déformée pour les projeteurs hors de ces quatre sites (aucun autre n'existe) ; les normales ne sont toujours pas corrigées (documenté en T2.5).
- Commit : `feat(rendering): apply the depth warp in depth and shadow passes`

### ✅ T2.4 — Culling et halos avec la déformation

- Objectif : aucun objet visible une fois déformé ne doit être éliminé par le culling. Le halo est placé et testé à sa position déformée.
- Fichiers : `World.cs` (requête de dessin : volume testé élargi vers `y0` quand la déformation est active), `LensFlareRendererComponent.cs`, `LensFlareOcclusion.cs`, tests. Les tilemaps ne sont pas touchées : elles passent par les sprites, exclus par D4.
- Validation : test d'une entité au-dessus du frustum non déformé mais visible une fois déformée, qui doit être dessinée ; test de non-régression du culling sans déformation ; build et tests verts.
- Note de validation (2026-12-08) :
  - **Livré.** `World.Draw` : quand la déformation est active pour la vue (`DepthWarpView.Create(in frame).IsActive`, force positive), la requête testée n'est plus le frustum mais `DepthWarp.GetCullingBounds` (nouveau) : l'étendue horizontale (x, z) des huit coins du frustum, avec une hauteur non bornée. Sans déformation, ou avec une déformation désactivée ou de force nulle, la requête reste le frustum, comme avant. `LensFlareRendererComponent` : `QuerySceneDepth` (requête d'occlusion et profondeur du carré de test) et `CollectSprites` (placement des sprites) passent la source par `DepthWarp.Apply` avec la vue déformée du `RenderFrame` (nouveau `DepthWarpView.Create(in RenderFrame)`). `LensFlareOcclusion` et `LensFlareLayout` ne changent pas. L'ADR-0289 (`Proposed`) dit désormais ce que fait la requête de dessin.
  - **Choix local, consigné dans l'ADR.** D9 dit « élargir le volume testé vers `y0` ». Un volume borné en hauteur n'est pas sûr : la déformation n'est pas inversible (à partir de la profondeur `1 / k` toute hauteur s'écrase sur le pivot), et une caméra qui regarde vers le haut replie les hauteurs au-dessus du pivot, donc aucune hauteur ne peut être exclue à partir du frustum seul. La seule borne démontrable est horizontale, puisque la déformation ne change ni `x` ni `z`. Conséquence assumée : avec la déformation active, le culling est horizontal seulement (boîte englobante du frustum en x, z), donc plus d'entités sont soumises au rendu, jamais moins qu'il n'en faut. Un frustum dont un coin n'est pas fini (plan lointain infini des caméras de l'éditeur) donne une boîte non bornée sur les trois axes.
  - **Limite constatée.** Une source de halo relative à la caméra (soleil) est déformée comme les autres (D9 ne prévoit pas d'exception) alors que le ciel ne l'est pas (D4) : à grande profondeur, la source s'écrase vers la hauteur du pivot. À revoir avec la documentation de T2.5 si l'auteur veut une exception.
  - **Tests.** `DepthWarpCullingTests.cs` (nouveau, 11 tests, vrai `World` et vraie requête de l'octree) : une entité au-dessus du frustum n'est pas dessinée sans déformation et l'est avec ; une entité sous le frustum, avec un pivot à 10, aussi ; avec la déformation, une entité hors de l'étendue horizontale (côté, derrière, au-delà du plan lointain) reste éliminée ; sans déformation (désactivée, ou force 0, ou vue par défaut), le culling est celui du frustum (dedans, dessus, côté, derrière) ; plan lointain infini ; `GetCullingBounds` (étendue horizontale, hauteur non bornée, coins non finis) ; propriété sur 4 caméras (inclinées vers le haut et vers le bas, pivot à 5) et 20 000 points tirés au hasard : tout point dont la position déformée est dans le frustum est dans la boîte. `LensFlareRendererGpuTests` (trois tests GPU ajoutés, dans les deux flux, legacy et linéaire ; l'aide `Rig.Render`/`Measure` reçoit un environnement optionnel) : source à (0, 10, -10), pivot 0, force 0,05 : le carré de test et le halo sont à (24, 8, 16, 16) et non sur le bord haut ; une scène qui couvre ce carré, devant la source, donne une visibilité 0 ; la même scène sans déformation ne touche pas la source (visibilité 1).
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 054 réussis, 0 échec (les deux tests d'allocation préexistants ont aussi passé cette fois). `bash Tools/check-docs.sh --strict` : 0 violation (l'exécution a pris près de 10 minutes sur cette machine). Aucun shader touché, donc pas de compilation d'effet.
  - **Vérification à l'écran.** Démo « Depth warp » (déformation active) lancée et regardée : même image que T2.3, aucune entité manquante, aucun avertissement. Non-régression, déformation désactivée (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près (0 pixel différent) ; `Skinned mesh demo` (animée, 0,11 % de pixels différents) et `Environment showcase` (caméra et ciel animés, même scène) comparées visuellement, sans différence visible. Aucun avertissement ni erreur dans les journaux, code de sortie 0.
- Commit : `fix(rendering): keep culling and lens flares consistent with the depth warp`

### 🧪 T2.5 — Éditeur, démo complète et documentation de la déformation

- Objectif : bloc « Depth warp » dans l'éditeur ; démo complète ; documentation.
- Fichiers : `EntityDetailsPanel.cs` ; `DepthWarpDemo.cs` (réglages en direct et surcharges de fiche) ; `docs/engine/demos-main-menu.md` ; `docs/engine/depth-warp.md` (nouveau, statut `Implemented`, avec la liste des exclusions : particules, sprites, tilemaps, lignes 3D, ciel, `RiggedModel.DrawImmediateMesh`, chemin instancié, normales non corrigées) ; `docs/engine/README.md`.
- Étapes : refaire la vérification à l'écran de T2.2 → T2.4 restées en 🧪, et mettre à jour leur statut dans le même commit.
- Validation : smoke de la validation globale pour cette phase ; `check-docs.sh --strict` vert.
- Note de validation (2026-12-08) :
  - **Livré.** Éditeur : section « Depth Warp » de `EntityDetailsPanel.BuildWorldPropertyEditors` (case activée, hauteur du pivot, force), placée après la section « Fog », chaque champ passant par `ApplyWorldEnvironmentChange` (historique, annuler/rétablir, `MarkDirty`). Démo « Depth warp » : la hauteur du pivot et la force se règlent en direct (`F` champ suivant, `Page Haut`/`Page Bas` ou pavé numérique `+`/`-` pour changer le champ choisi, `M` active ou coupe la déformation), trois actions `DepthWarp.*` ajoutées à `demos-input.buttonsMapping`, texte du coin avec le champ choisi, surcharges `Controls`, `Highlights` et `DocumentationPath` (`docs/engine/depth-warp.md`). Documentation : `docs/engine/depth-warp.md` (nouveau, `Implemented`, avec la liste des exclusions : particules, sprites, tilemaps, lignes 3D, ciel, `RiggedModel.DrawImmediateMesh`, chemin instancié, techniques de débogage de `skinEffect`, normales non corrigées), lignes ajoutées à `docs/engine/README.md` et `docs/engine/environment-system-v1.md`. La ligne de la démo dans `docs/engine/demos-main-menu.md` citait déjà « Depth warp » et n'a pas changé.
  - **Statut des tâches précédentes.** T2.2, T2.3 et T2.4 étaient déjà ✅, aucune n'était restée en 🧪 : rien à rejouer.
  - **Build et tests.** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 053 réussis, 1 échec, `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` (préexistant) ; `DemoInputConfigurationTests` passe avec les nouvelles actions. `bash Tools/check-docs.sh --strict --only` sur les quatre documents touchés : 0 violation.
  - **Démo à l'écran** (capture de la démo « Depth warp » regardée) : déformation active, piliers lointains aplatis, personnage lointain écrasé, ombres sous les objets proches ; le texte du coin donne la touche et le champ choisi (`> Pivot height: 0.0`, `Strength: 0.010 (flat at depth 100)`). Les touches de réglage en direct n'ont pas été pressées dans une session interactive (la capture part des variables de banc) : le chemin `AdjustField` n'est vérifié que par la compilation et la lecture.
  - **Non-régression** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près ; `Skinned mesh demo` (animée, 0,48 % de pixels différents) et `Environment showcase` (caméra animée) comparées, sans différence visible. Aucun avertissement ni erreur, code de sortie 0. Aucun shader touché.
  - **Manque (raison du statut 🧪).** La vérification dans l'éditeur (modifier un champ de la déformation, annuler, enregistrer, lire le JSON `depth_warp`) n'a pas été faite : l'éditeur est une application native qui ne peut pas être pilotée depuis cette session, et la commande distante `property.set` n'atteint pas les réglages du monde. La sérialisation est couverte par `DepthWarpTests`, mais l'affichage de la section, l'historique et l'enregistrement restent à contrôler à la main : sélectionner la racine du monde, activer la déformation et changer la force, Ctrl+Z, enregistrer, vérifier le bloc `depth_warp` du `.world`. Idem pour les touches de réglage de la démo.
- Commit : `feat(editor): edit the depth warp and complete its demo`

---

## Phase 3 — Décalage d'un groupe d'entités

### ✅ T3.1 — API de décalage, transformations et démo minimale

- Objectif : `World.ShiftEntities(entities, offset)` (D10). Il translate les transformations racines et met l'index spatial à jour pour les entités statiques comme dynamiques. Le modèle d'appel de D10 : application immédiate hors mise à jour, file appliquée à la fin de `World.Update`, refus pendant le pas de la physique.
- Fichiers : `World.cs`, `PhysicsSystemComponent.cs` (drapeau du pas), ADR `<n>-shifting-a-group-of-entities-is-an-origin-change.md` (`Proposed`, D10 → D11), `docs/decisions/README.md`, `CasaEngine.Demos/Demos/EntityShiftDemo.cs` (nouveau, minimal), `CasaEngine.Demos/DemosGame.cs` (`AddDemo` sous `ThemeSceneAndViews`), tests.
- Validation : tests (positions translatées, index spatial à jour, entités hors groupe immobiles, demande faite depuis l'`Update` d'un composant appliquée à la fin de `World.Update` et jamais au milieu, appel refusé pendant le pas de la physique) ; build et tests verts.
- Note de validation (2026-12-08) :
  - **Livré.** `World.ShiftEntities(IReadOnlyList<Entity>, Vector3)` (`World.cs`), trois modes portés par deux drapeaux internes :
    - hors `World.Update`, application immédiate ;
    - pendant `World.Update`, demande mise en file (la liste est copiée) puis appliquée à la fin de `Update`, après la boucle des entités et le proxy de gameplay du monde, dans l'ordre des demandes. Le corps historique de `Update` est devenu `UpdateBody`, appelé dans un `try/finally` qui baisse le drapeau ;
    - pendant le pas de la physique, `InvalidOperationException`.
  - **Ce que fait un décalage (T3.1).** Il ajoute le vecteur à la position locale du composant racine de chaque entité du groupe : les composants fils et les entités filles suivent, car `SceneComponent.Position` est additive. Une entité listée avec un de ses ancêtres n'est pas translatée deux fois ; une entité répétée l'est une fois. L'index spatial est mis à jour explicitement (`Move`, état « sale » remis à zéro, `ApplyPendingMoves`), donc aussi pour une entité statique, que la boucle de `Update` ne déplace pas. Les arguments sont validés (liste ou entité nulle, vecteur non fini, entité d'un autre monde) avant toute application ; une liste vide ou un vecteur nul ne fait rien.
  - **Écart au plan.** Le drapeau du pas de la physique est dans `PhysicsWorld.Update` (`IsStepping`, interne, remis à faux dans un `finally`) et non dans `PhysicsSystemComponent.cs` : `PhysicsWorld.Update` est le passage de tous les pas, y compris celui du pilote de prévisualisation de l'éditeur (`PreviewWorldDriver`), que `PhysicsSystemComponent` ne couvre pas. `World` le lit par `PhysicsWorld is PhysicsWorld { IsStepping: true }`, sans modifier l'interface `IPhysicsWorld`.
  - **ADR-0290** (`Proposed`) : numéro vérifié à l'écriture (la dernière était 0289). Elle consigne D10 et D11 ; D11 et les parties de D10 autres que les transformations sont appliquées par T3.2 → T3.5. `docs/decisions/README.md` mis à jour.
  - **Démo.** `EntityShiftDemo` (titre « Entity shift », thème Scene and views, après « Render-to-texture demo », action `EntityShift.Shift` ajoutée à `demos-input.buttonsMapping`, touche `M` en position physique) : une colonne orange avec une boule jaune en composant fils, un bloc bleu (le groupe), un bloc vert et une colonne rouge statique (hors groupe). Une touche décale le groupe de 18 unités en X, puis le ramène. Variable de banc : `CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED=1` démarre avec le groupe décalé. `DocumentationPath` n'est pas surchargé (`docs/engine/entity-shift.md` est créé en T3.5). Liste des démos de `docs/engine/demos-main-menu.md` mise à jour.
  - **Tests.** `CasaEngine.Tests/Scene/WorldEntityShiftTests.cs`, 13 tests : groupe translaté et rien d'autre ; index mis à jour pour une entité dynamique et pour une statique ; entité hors groupe qui reste dans l'index ; entité fille qui suit son parent et n'est pas décalée deux fois ; entité répétée ; demande faite depuis l'`Update` d'un composant appliquée après la boucle (l'appelant et l'entité mise à jour après lui voient l'ancienne position, la mise à jour suivante voit la nouvelle) ; ordre des demandes ; demande d'un membre pour lui-même ; liste vide et vecteur nul ; arguments refusés sans rien appliquer ; liste copiée ; appel depuis un callback de la physique (un vrai `PhysicsWorld.Update` avec une collision) refusé, puis accepté une fois le pas terminé.
  - **Validation.** `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (l'éditeur n'est pas touché). `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 11 066 réussis, 1 échec, `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (préexistant). `bash Tools/check-docs.sh --strict` : 0 violation.
  - **Vérification à l'écran** (démo « Entity shift », captures regardées, avec et sans la variable de banc) : groupe à gauche (colonne, boule, bloc bleu) sans décalage ; avec décalage, le groupe est à droite de 18 unités, le texte lit les nouvelles positions (colonne `(9, 1.5, 0)`) et le bloc vert et la colonne rouge n'ont pas bougé. Aucun avertissement ni erreur dans les journaux, code de sortie 0.
  - **Non-régression** (cinq démos par défaut, comparées à la référence de T0.1) : `Lens flare demo`, `Material system demo` et `Static model demo` identiques au pixel près ; `Skinned mesh demo` (animée, 0,01 % de pixels différents) et `Environment showcase` (scène animée, étape différente d'un lancement à l'autre) comparées visuellement, mêmes éléments. Aucun avertissement ni erreur, code de sortie 0.
  - **Défaut préexistant relevé, non corrigé.** Un `StaticModelComponent` racine d'une entité fille n'est pas dessiné au bon endroit : `SceneComponent.WorldMatrixWithScale` multiplie par la matrice monde de la racine de l'entité parente à chaque niveau de la chaîne de composants (`SceneComponent.cs:33-50`), et le sous-maillage généré est un composant fils de la racine, donc la transformation du parent est appliquée deux fois (la boule, entité fille de la colonne en `x = -9`, sortait de l'écran vers `x = -18`, alors que `Position`, additive, rapporte `x = -9`). La démo attache donc la boule comme composant fils, et le test d'entité fille vérifie les positions, pas le dessin. À traiter hors de ce chantier.
- Commit : `feat(scene): shift a group of entities as an origin change`

### ⏳ T3.2 — Contrôleur de personnage et déplacements en cours

- Objectif : pendant un décalage, le contrôleur translate son état (`_groundInfo`, `_segmentStepStart`) et retrouve son triangle de sol à la nouvelle position. Les déplacements en cours suivent D11. Aucun événement `GroundChanged`, `Landed` ni de région n'est émis (O3).
- Fichiers :
  - `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs`, `CharacterControllerComponent.WalkMesh.cs`, `CharacterControllerComponent.Regions.cs` ;
  - `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`, `CharacterExternalMove.cs` (méthode interne de translation), `JumpMove.cs`, `LadderMove.cs` ;
  - les composants de `CasaEngine/Framework/AI/Navigation/` qui gardent un chemin ou une cible en coordonnées monde (à lister au début de la tâche) ;
  - tests.
- Validation : tests sur un champ de triangles dupliqué (décalage d'une période) : même triangle relatif, aucun événement, vitesse conservée ; `MoveTo` actif qui arrive à la destination translatée ; saut en cours qui atterrit à la cible translatée avec `ArrivalTriangleId` égal au triangle de la copie ; échelle en cours sur le champ dupliqué ; déplacement annulé quand aucun triangle n'existe à la position translatée ; agent de navigation qui redemande son chemin.
- Commit : `feat(character): keep the controller and moves in progress across an entity shift`

### ⏳ T3.3 — Physique

- Objectif : les corps du groupe sont translatés avec leurs vitesses conservées, `_lockedPosition` translatée et `RefreshAabb`, pour les mobilités `Dynamic`, `Kinetic` et `Static`.
- Fichiers : `PhysicsBaseComponent.cs`, `CasaEngine/Framework/Physics/Bepu/BepuBodyBackend.cs` (méthode de translation de pose), `EntityShiftDemo.cs` (véhicule physique, corps verrouillé), tests.
- Validation : tests (pose translatée, vitesse inchangée, corps verrouillé qui reste à sa position translatée après un pas, collisionneur statique trouvé par un balayage au nouvel endroit) ; debug draw vérifié dans la démo.
- Commit : `feat(physics): translate bodies during an entity shift`

### ⏳ T3.4 — Audio

- Objectif : l'écouteur et les voix du groupe gardent une vitesse continue : leurs positions précédentes sont translatées. Les sources hors du groupe ne subissent pas de pic, car leur vitesse relative est recalculée sans le saut de l'écouteur.
- Fichiers : `AudioService.cs`, `AudioListenerComponent.cs`, `SoundEmitterComponent.cs`, `EntityShiftDemo.cs` (source sonore), tests.
- Validation : tests (ratio Doppler égal à 1 pour un écouteur et une source fixes après le décalage ; atténuation correcte).
- Commit : `feat(audio): keep listener and voice velocities continuous across an entity shift`

### ⏳ T3.5 — Particules, pieds verrouillés, démo complète et documentation

- Objectif : les particules vivantes d'un émetteur en espace monde du groupe sont translatées ; `SkinnedMeshComponent` appelle `FootLockController.TranslateLockedPositions` ; démo complète et documentation.
- Fichiers : `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs`, `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`, `EntityShiftDemo.cs` (surcharges de fiche), `docs/engine/demos-main-menu.md`, `docs/engine/entity-shift.md` (nouveau, statut `Implemented`), `docs/engine/README.md`.
- Étapes : refaire la vérification à l'écran de T3.1 → T3.4 restées en 🧪, et mettre à jour leur statut dans le même commit.
- Validation : smoke de la validation globale ; build, tests et `check-docs.sh --strict` verts.
- Commit : `feat(scene): shift particles and locked feet, complete the entity shift demo`

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Question | Tâche |
|---|---|---|
| O1 | Le ciel doit-il recevoir le brouillard près de l'horizon (T1.4), ou rester intact ? | T1.4 |
| O2 | Les particules, sprites 3D, tilemaps et lignes 3D restent-ils hors du brouillard et de la déformation après la v1 ? | T1.2, T2.2 |
| O3 | Pendant un décalage, faut-il émettre des événements de région quand le groupe arrive dans une région différente, ou tout garder silencieux ? | T3.2 |
| O4 | Si T0.1 montre un budget `ps_3_0` trop juste pour `LitPbr` ou `skinEffect`, faut-il un variant de technique avec brouillard plutôt qu'une constante de mode ? | T1.2 |
| O5 | Les numéros d'ADR sont à revérifier au moment de l'écriture, car `main` a déjà été renuméroté lors de fusions. | T1.1, T2.1, T3.1 |
| O6 | ✅ Tranché par l'approbation de D11 (2026-12-07) : les destinations en cours sont translatées. | T3.2 |
| O7 | ✅ Tranché par l'approbation de D10 (2026-12-07) : file appliquée à la fin de `World.Update`. | T3.1 |

## Hors périmètre

- Monde périodique dans le moteur (D2), streaming, origine flottante automatique.
- Brouillard volumétrique, brouillard par sommet, brouillard dans les post-effets.
- Correction des normales pour la déformation.
- Techniques vertex-lit de `LitForward`, que rien n'atteint ; `RiggedModel.DrawImmediateMesh`, atteint seulement par un test ; chemin instancié de `StaticMeshRendererComponent`, atteint seulement par `ShaderFeature.Instanced`, qu'aucun producteur ne pose. Brouillard et déformation n'y sont pas appliqués, et c'est documenté.
- Défauts préexistants relevés à la lecture (`SceneComponent.Orientation` additive en lecture, `World.Load` sans garde sur deux clés) : ils sont signalés, pas corrigés.
