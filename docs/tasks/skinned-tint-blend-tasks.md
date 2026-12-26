# Plan agent IA — Teinte animable et mode de mélange par composant des modèles à squelette

Plan proposé le 2026-12-07, **approuvé par l'auteur le 2026-12-08** (« Approuvé »). Les décisions D1 → D8 ci-dessous sont verrouillées. Pour le point P1, l'auteur a choisi l'option (a) : une primitive importée déjà en `BLEND` garde son mode, et `BlendModeOverride` ne change que les primitives `OPAQUE` et `MASK`.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un jeu peut changer, entité par entité et image par image, l'aspect d'un modèle à squelette (`SkinnedMeshComponent`) sans toucher à l'asset partagé :

- **teinte animable** : la couleur finale du pixel tend vers une couleur donnée, `couleur = lerp(couleur, TintColor, TintAmount)`, avec `TintAmount` de 0 (aucun effet) à 1 (couleur pleine) ;
- **mode de mélange par composant** : toutes les primitives du composant passent dans la file transparente en mélange alpha, additif ou soustractif (les modes d'ADR-0292), avec une opacité.

C'est l'équivalent des effets de « flash » de dégâts, de gel ou de disparition des moteurs courants (paramètres de matériau par instance animés par le jeu, par exemple un `MaterialPropertyBlock` de Unity ou un paramètre d'instance de shader de Godot), obtenu ici par le shader de skinning existant. Le moteur n'imite aucun matériel : la teinte est un mélange linéaire de couleurs dans le shader.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-07)

- `main` est à `7a6792bb` (`git rev-parse main`), le commit épinglé par le projet qui utilise ce moteur. Branche `chantier/skinned-tint-blend` créée depuis `main`.
- **Soumission.** `SkinnedMeshComponent.Draw` appelle `SkinnedMeshRendererComponent.AddMesh` à 8 arguments (`SkinnedMeshComponent.cs:273-295`, seul site d'appel hors tests). La surcharge à 7 arguments renvoie à celle à 8 (`SkinnedMeshRendererComponent.cs:69-77`) ; celle à 8 crée une `SkinnedMeshInfo` (`:80-105`), classe interne (`:924-939`) rangée dans la liste réutilisée `_meshInfos` (`:18`).
- **Matériau par composant.** `SkinnedMeshComponent.Material` (`LitDiffuseMaterial`) et `PbrMaterial` (`LitPbrMaterial`) sont publics, non sérialisés (`SkinnedMeshComponent.cs:78-91`). `LitDiffuseMaterial.Bind` pose `DiffuseColor` et `EmissiveColor` (`LitDiffuseMaterial.cs:124-156`) ; `DiffuseColor` multiplie l'albédo et `EmissiveColor` s'ajoute (`Lighting.fxh:17-26`, `:340-343`) : aucun des deux ne fait tendre la couleur vers une autre couleur.
- **Teintes existantes.** `LitDiffuseMaterial.TintColor` et `TintStrength` (`LitDiffuseMaterial.cs:34-35`) ne sont lus par aucun chemin des modèles à squelette ; `TintStrength` n'est lu par aucun fichier `.cs`. `MaterialPropertyBlock` ne sert qu'aux maillages statiques (`StaticMeshRendererComponent`, `StaticModelSubMeshComponent`). `skinEffect.fx` n'a que `ShadowTintColor` (`:153`), qui est autre chose.
- **Dessin.** `DrawRiggedMesh` (`SkinnedMeshRendererComponent.cs:632-642`) a trois sites d'appel : `Flush` sans file transparente (`:273-275`), `DrawTransparent` appelé par `ViewTransparentQueue.Draw` (`:330-332`), `DrawRiggedModel` pour les maillages non mélangés (`:587-588`). Les maillages mélangés sont mis dans `_transparentMeshes` (`:578-584`) ; `TransparentMesh` (`:916-922`) porte la `SkinnedMeshInfo`, et le mélange est recalculé au dessin (`:684`).
- **Couverture.** `SkinnedMaterialCoverage.Resolve(mesh, diffuseOverride, pbrOverride)` (`SkinnedMaterialCoverage.cs:85-143`) est appelée à `SkinnedMeshRendererComponent.cs:443` (pré-passe de profondeur), `:578` (file transparente), `:606` (projeteurs d'ombre), `:684` (dessin), et à `RiggedModel.cs:520` et `:550` (dessin immédiat, sans surcharge). `IsBlend` = source ou surcharge en `Blend` (`:48`). `SourceBlendState` rend l'état additif ou soustractif en cache statique privé (`:16-39`), sinon `BlendState.AlphaBlend` (`:52-62`). `Bind` pose `SkinnedSourceCoverage`, `SkinnedOverrideCoverage` et `OpacityTexture` (`:145-157`).
- **Choix du mélange.** `SkinnedMeshRendererComponent.cs:690-703` : un maillage mélangé prend l'état propre du matériau de surcharge si la source n'est pas `BLEND` et que cet état n'est ni `Opaque` ni `NonPremultiplied`, sinon `coverage.SourceBlendState` ; profondeur `DepthRead`. **Une primitive source `BLEND` ignore donc l'état de mélange de la surcharge** (ADR-0292 : les surcharges par composant gardent leur mélange). Prémultiplication : `SkinnedPremultiplyOutput` = 1 si `coverage.IsSourceBlend` ou si l'état est l'instance `BlendState.AlphaBlend` (`:776-781`) ; le dessin immédiat utilise `coverage.IsBlend` (`RiggedModel.cs:587`).
- **Exclusions.** La pré-passe de profondeur (`:443-447`) et les projeteurs d'ombre (`:606-610`) sautent tout maillage `IsBlend`.
- **Garde des paramètres.** `supportsCoverage` exige cinq paramètres dans le shader (`:685-689`), et `RiggedModel.cs:475-479` répète la même liste : un nouveau paramètre ajouté à cette garde couperait tout le chemin de couverture d'un shader qui ne le déclare pas.
- **Remise à zéro.** Le `finally` de `Flush` (`:296-308`) rend les états du device et remet `SkinnedSourceCoverage`, `SkinnedDoubleSided` et `SkinnedPremultiplyOutput` ; `ClearTransparentMeshes` (`:335-342`) fait les mêmes trois remises.
- **Shader.** `CasaEngine/Content/Shaders/skinEffect.fx`, compilé par MGCB (`CasaEngine/Content/Content.mgcb:88-92`), modèles `vs_5_0`/`ps_5_0`, ou `vs_3_0`/`ps_3_0` sous `OPENGL` (`Macros.fxh:8-15`). Constantes récentes non épinglées (`:160-169`). Shaders de pixels éclairés : `PixelShaderRiggedModelDraw` (`:454-484` ; couleur composée `:468`, spéculaire `:469-476`, `ApplyShadowTint` `:477`, prémultiplication `:478-481`) pour `RiggedModelDraw` et sa variante à quaternions doubles (`:486`, `:506`) ; `PixelShaderRiggedModelDrawPbr` (`:518-563` ; somme `:555`, `ApplyShadowTint` `:556`, prémultiplication `:557-560`) pour `RiggedModelDrawPbr` et sa variante (`:565-566`). Les autres techniques (ombre `:611-612`, profondeur `:669-670`, normales `:690`, débogage `:725`) ne sortent pas de couleur éclairée. `DecodeColor` (`ColorPipeline.fxh:18`) convertit une couleur de matériau dans l'espace du pipeline.
- **Sérialisation.** `SkinnedMeshComponent.Load` ne lit que `skinned_mesh_id` et `skinning_mode_selection` (`:331-359`) ; l'éditeur écrit ces clés dans `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:844`. Des propriétés d'exécution sont cachées de la grille de l'éditeur par `[Browsable(false)]` ailleurs (`LightComponent.cs:60-72`).
- **Tests et démo existants.** `CasaEngine.Tests/Rendering/SkinnedMeshBlendModeGpuTests.cs` (cible 32 × 32 `SurfaceFormat.Color`, `[GpuFact]`, tolérance d'un pas de 1/255, renderer et file de la vue, deux modes de skinning, diffus et PBR, états du device rendus) ; `SceneDepthPrepassGpuTests.TransparentOverrides_PreserveAdditiveAndPremultipliedBlendExceptForImportedBlend` (`:1121-1176`) ; `GltfModelPreviewRuntimeParityGpuTests`. Démo `CasaEngine.Demos/Demos/MeshBlendModesDemo.cs` (contenu `Content/SkinnedMesh/blend_discs.gltf`, enregistrée sous le thème Rendering dans `DemosGame.cs:221`, entrées par `DemoInput` et `demos-input.buttonsMapping`, automatisation par `CASAENGINE_START_DEMO` et `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, `DemosGame.cs:237`, `:265`, `:1166`), test de données `CasaEngine.Tests/Animation/MeshBlendModesDemoDataTests.cs`.
- **ADR.** Dernière ADR : 0294 (`docs/decisions/README.md:306`). **ADR-0295 est libre** (aucun fichier `0295*`, aucune mention dans les branches locales).
- Changements préexistants de l'auteur dans l'arbre de travail : `Projects/PixelUiSample/.casaeditor/` et `Projects/SpriteCutsceneSample/.casaeditor/`, non suivis ; ne jamais les indexer.

## Décisions proposées

| Réf | Décision |
|---|---|
| D1 | **API publique, additive, sur `SkinnedMeshComponent`** : `Vector3 TintColor` (défaut `Vector3.One`), `float TintAmount` (défaut 0, borné à [0, 1] à l'affectation), `RiggedMaterialBlendMode? BlendModeOverride` (défaut `null`), `float Opacity` (défaut 1, borné à [0, 1]). Propriétés d'exécution, posées par le code du jeu : **non sérialisées** (ni `Load` ni `EditorEntityJsonSerializer`), cachées de la grille de l'éditeur par `[Browsable(false)]`. Aucun format d'asset ne change. |
| D2 | **Teinte dans le shader** : deux constantes `SkinnedTintColor` (float3) et `SkinnedTintAmount` (float), non épinglées, à côté de `SkinnedPremultiplyOutput`. Préfixe `Skinned` pour ne jamais croiser `TintColor` des autres matériaux. La couleur est convertie par `DecodeColor`, comme `DiffuseColor` et `EmissiveColor`. |
| D3 | **Place de la teinte** : dans les deux shaders de pixels éclairés, sur la couleur finale (après éclairage, émissive, spéculaire et `ApplyShadowTint`), juste avant la prémultiplication : `color.rgb = lerp(color.rgb, DecodeColor(SkinnedTintColor), SkinnedTintAmount)`. L'alpha n'est pas touché. À `SkinnedTintAmount` = 0 le résultat est identique au bit près. Les techniques d'ombre, de profondeur, de normales et de débogage ne sont pas teintées. |
| D4 | **Mode par composant** : si `BlendModeOverride` est posé, chaque primitive du composant est mélangée (`IsBlend`), passe par la file transparente en `DepthRead`, et prend l'état d'ADR-0292 du mode demandé (`AlphaBlend`, additif ou soustractif), avec une sortie prémultipliée (`SkinnedPremultiplyOutput` = 1). L'opacité multiplie la couverture de la surcharge : pour `Additive` et `Subtractive`, elle pondère l'apport (`dst ± rgb · a · Opacity`). Le cas des primitives déjà `BLEND` dans l'asset est le point **P1**. |
| D5 | **Cohérence des passes** : chaque appel de `Resolve` du renderer (`:443`, `:578`, `:606`, `:684`) reçoit le mode et l'opacité du composant. Un composant mis en mélange sort donc de la pré-passe de profondeur et des projeteurs d'ombre, comme tout maillage mélangé aujourd'hui (règle existante, documentée). |
| D6 | **Transport sans allocation de plus** : les quatre valeurs voyagent dans `SkinnedMeshInfo` par une nouvelle surcharge publique d'`AddMesh` (les deux surcharges existantes gardent leur signature et passent les valeurs neutres). Les constantes de teinte sont posées à chaque dessin de maillage (valeurs neutres comprises) et remises au neutre dans le `finally` de `Flush` et dans `ClearTransparentMeshes`. Elles n'entrent **pas** dans la garde `HasParameter` (`:685-689`, `RiggedModel.cs:475-479`) : un shader qui ne les déclare pas garde son chemin de couverture. |
| D7 | **Dessin immédiat** (`RiggedModel.Draw`, sans composant, appelé seulement par des tests) : il remet `SkinnedTintAmount` à 0 avant de dessiner et ne prend pas de mode par composant. |
| D8 | **ADR-0295**, « Per-component tint and blend mode override for skinned meshes », écrite pendant T0.1, `Status: Proposed` jusqu'à la recette de l'auteur. Elle cite ADR-0292 et la règle retenue pour P1. |

## Point validé par l'auteur

| Réf | Question | Options | Recommandation |
|---|---|---|---|
| P1 | **Tranché le 2026-12-08 : option (a).** Une primitive importée déjà en `BLEND` (avec son mode : alpha, additif ou soustractif, ADR-0292) garde-t-elle son mode quand `BlendModeOverride` est posé sur le composant ? | (a) **Elle garde son mode** et reçoit seulement la teinte et l'opacité ; `BlendModeOverride` ne change que les primitives `OPAQUE` et `MASK`. (b) `BlendModeOverride` remplace le mode de toutes les primitives. | **(a)**. C'est la règle déjà en vigueur pour les surcharges de matériau : une source `BLEND` ignore l'état de mélange de la surcharge (`SkinnedMeshRendererComponent.cs:690-699`, ADR-0292). Une primitive mélangée par l'auteur de l'asset (ombre soustractive, halo additif) a un mode qui fait partie de son sens : le changer produirait un résultat que ni l'asset ni le jeu n'ont voulu (une ombre soustractive dessinée en additif éclaircirait le sol). Avec (a), un jeu qui veut un autre mode pour cette primitive le déclare dans l'asset. (b) reste possible plus tard par une option additive, sans casser (a). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skinned-tint-blend`**, créée depuis `main` (`7a6792bb`). Si `main` diffère, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`Draw`, `Flush`, `DrawRiggedMesh`) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; API additive, sans renommage.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau dans les fichiers touchés ; `skinEffect.fx` compile pour chaque plateforme que ces builds produisent (dont le profil `OPENGL`, `ps_3_0`).
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux ; `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests` et `GltfModelPreviewRuntimeParityGpuTests` restent verts sans changement de leurs attentes. Un échec connu pour instable dans la suite parallèle doit passer seul (comme noté dans `mesh-material-blend-modes-tasks.md`).
- `python -I Tools/check_docs.py --strict` : 0 violation.
- Démo « Skinned tint and blend » : sur un fond connu, un modèle teinté par paliers, puis en mélange additif, puis caché ; les captures montrent les valeurs attendues (T2.1).

---

## Phase 0 — API et ADR

### ✅ T0.1 — ADR-0295, propriétés du composant et transport

- Objectif : l'API de D1 existe et ses valeurs atteignent `DrawRiggedMesh`, sans effet visible encore.
- Fichiers : `docs/decisions/0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md` (nouveau, modèle `docs/decisions/template.md`) et l'index `docs/decisions/README.md` ; `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (`SkinnedMeshInfo`, nouvelle surcharge d'`AddMesh`) ; tests dans `CasaEngine.Tests/Animation/` ou `CasaEngine.Tests/Rendering/` selon le voisinage.
- Étapes :
  1. Écrire l'ADR-0295 : D1 à D7, la règle retenue pour P1, le renvoi à ADR-0292, les équivalents des moteurs cités dans l'Objectif ; `Status: Proposed`.
  2. Ajouter les quatre propriétés (D1), avec bornage à [0, 1] de `TintAmount` et `Opacity`, une doc XML courte et `[Browsable(false)]`.
  3. Ajouter quatre champs à `SkinnedMeshInfo` et une surcharge publique d'`AddMesh` qui les reçoit ; les deux surcharges existantes passent les valeurs neutres (blanc, 0, `null`, 1). `SkinnedMeshComponent.Draw` appelle la nouvelle surcharge.
  4. Tests sans GPU : valeurs par défaut, bornage, composant non sérialisé (un `Load` d'un JSON sans les clés laisse les défauts ; l'écriture de l'éditeur n'ajoute pas de clé).
- Validation : build des deux solutions et tests verts ; aucun test existant modifié.
- Commit : `feat(rendering): add tint and blend mode override properties to skinned meshes`
- Validation (2026-12-08) : ✅ `dotnet build` des deux solutions, 0 erreur ; tests hors GPU : 10 566 réussis sur 10 567, dont les 9 nouveaux (`SkinnedMeshComponentTintBlendTests`) ; `CharacterControllerWalkMeshTests.WalkMeshStep_DoesNotAllocate` échoue dans la suite parallèle (240 octets) et passe seul (test d'allocation instable, sans lien avec le chantier). Les tests GPU n'ont pas été lancés ici (un autre outil tenait le verrou de fenêtres) : ils le sont au début de T1.1, avant tout changement de rendu. Aucun test existant modifié. ADR-0295 écrite (`Proposed`), indexée.

## Phase 1 — Rendu

### ✅ T1.1 — Teinte dans le shader de skinning

- Objectif : `TintColor` et `TintAmount` changent la couleur rendue selon D2 et D3, sur tous les chemins du renderer.
- Fichiers : `CasaEngine/Content/Shaders/skinEffect.fx` ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (pose dans `DrawRiggedMesh`, remise dans le `finally` de `Flush` et dans `ClearTransparentMeshes`) ; `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` (D7) ; noms de paramètres à l'endroit où le renderer garde déjà `SkinnedPremultiplyOutput` ; nouveau `CasaEngine.Tests/Rendering/SkinnedMeshTintGpuTests.cs`.
- Étapes :
  1. Déclarer `SkinnedTintColor` et `SkinnedTintAmount` près de `SkinnedPremultiplyOutput` (`skinEffect.fx:169`), sans registre épinglé.
  2. Insérer le lerp de D3 entre `ApplyShadowTint` et la prémultiplication dans `PixelShaderRiggedModelDraw` (`:477`/`:478`) et `PixelShaderRiggedModelDrawPbr` (`:556`/`:557`).
  3. Poser les deux constantes pour chaque maillage dans `DrawRiggedMesh` à partir de `SkinnedMeshInfo` (les trois sites d'appel passent l'info), remettre le neutre dans le `finally` de `Flush` et dans `ClearTransparentMeshes` ; ne pas toucher à la garde `HasParameter`.
  4. `RiggedModel.Draw` remet `SkinnedTintAmount` à 0 (D7).
  5. Tests GPU (même harnais que `SkinnedMeshBlendModeGpuTests` : cible 32 × 32, couleur de sortie connue sous ambiante seule) : pour `TintAmount` ∈ {0 ; 0,5 ; 1} et une couleur de teinte connue, le pixel central vaut `lerp(couleur, teinte, montant)` à un pas de 1/255 près ; deux modes de skinning ; matériau diffus et PBR ; renderer seul et file de la vue ; un composant teinté n'altère pas le composant suivant non teinté (remise par maillage) ; `TintAmount` = 0 donne le même octet qu'avant le chantier ; états du device rendus.
- Validation : build des deux solutions (compilation du shader comprise) et tests verts ; tests GPU existants inchangés et verts.
- Commit : `feat(rendering): tint skinned meshes per component`
- Validation (2026-12-08) : ✅ build des deux solutions, 0 erreur ; `skinEffect.fx` compile au profil de MGCB (`Content/bin/DesktopGL`, `OPENGL`, `ps_3_0`) : **O1 levé**, aucune erreur de constantes ; aucun avertissement dans les fichiers touchés. Tests : suite complète 10 982 réussis, 2 échecs d'instabilité de la suite parallèle (`CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, 240 octets ; `EditorScriptBuildServiceTests.Build_SyntaxError_ReportsDiagnostics`, `Logs` modifié pendant l'énumération), tous deux réussis seuls ; dont 4 nouveaux tests GPU (`SkinnedMeshTintGpuTests`, exécutés, non ignorés) : `lerp` au pas de 1/255 pour 0 / 0,5 / 1, deux modes de skinning, diffus et PBR, maillages legacy, opaque et mélangé, renderer seul et file de la vue ; teinte avant la prémultiplication ; montant 0 = mêmes octets que sans teinte ; un composant teinté n'altère pas le suivant ; dessin immédiat non teinté même sur un effet laissé teinté ; états du device rendus. `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests`, `GltfModelPreviewRuntimeParityGpuTests` inchangés et verts (dans la suite complète).

### ✅ T1.2 — Mode de mélange et opacité par composant

- Objectif : `BlendModeOverride` et `Opacity` placent le composant dans la file transparente avec l'état de D4, selon la règle tranchée en P1, et les passes restent cohérentes (D5).
- Fichiers : `CasaEngine/Framework/Rendering/Models/SkinnedMaterialCoverage.cs` (surcharge de `Resolve` qui reçoit le mode et l'opacité ; l'existante garde sa signature) ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (`:443`, `:578`, `:606`, `:684`, choix de l'état `:690-703`, prémultiplication `:776-781`) ; nouveau `CasaEngine.Tests/Rendering/SkinnedMeshBlendOverrideGpuTests.cs`.
- Étapes :
  1. Dans `Resolve`, quand un mode de composant est posé : mode de surcharge `Blend`, facteur de couverture de la surcharge multiplié par `Opacity`, mode de mélange = le mode demandé. Primitive source `BLEND` : règle de P1.
  2. Le choix de l'état (`:690-703`) prend, pour un mode de composant, l'état en cache d'ADR-0292 (`AlphaBlend`, additif, soustractif) avant l'état propre d'un matériau de surcharge ; la prémultiplication vaut 1 dans ce cas. Les cas existants (sans mode de composant) gardent exactement leur résultat.
  3. Les quatre appels de `Resolve` du renderer passent les valeurs de la `SkinnedMeshInfo`.
  4. Tests GPU, fond uni connu, couleur et alpha connus : `Alpha`, `Additive` et `Subtractive` donnent `fond·(1 − a·o) + rgb·a·o`, `fond + rgb·a·o` borné à 1, `fond − rgb·a·o` borné à 0 (o = opacité), à un pas près ; alpha de la cible attendu selon l'état de D4 : `a·o + dstA·(1 − a·o)` en `Alpha` (état `AlphaBlend` sur sortie prémultipliée), `dstA` inchangé, égal à l'octet, en `Additive` et `Subtractive` (ADR-0292) ; avec le fond du harnais existant (alpha 64), le cas `Alpha` attend `a·o + 64/255·(1 − a·o)` ; un maillage opaque de l'asset devient mélangé ; une primitive source `BLEND` suit P1 ; un composant mélangé n'écrit pas la pré-passe de profondeur et ne projette pas d'ombre ; `BlendModeOverride` = `null` donne le résultat d'avant (cas de `SceneDepthPrepassGpuTests.TransparentOverrides_…` inchangé) ; teinte et mélange combinés (teinte appliquée avant la prémultiplication) ; états du device rendus.
- Validation : build et tests verts ; `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests`, `GltfModelPreviewRuntimeParityGpuTests` inchangés et verts ; vérificateur indépendant (rendu, chemin chaud) avant ✅.
- Commit : `feat(rendering): override the blend mode of a skinned mesh per component`
- Validation (2026-12-08) : 🧪 build des deux solutions, 0 erreur, mêmes nombres d'avertissements qu'avant la tâche (156 et 4) ; suite complète 10 989 réussis, 0 échec, 0 ignoré (dont 5 nouveaux tests GPU de `SkinnedMeshBlendOverrideGpuTests`, exécutés) : `Alpha`, `Additive` et `Subtractive` donnent `fond·(1 − a·o) + rgb·a·o`, `fond + rgb·a·o` borné à 1, `fond − rgb·a·o` borné à 0 à un pas de 1/255 près, alpha de la cible attendu (`a·o + 64/255·(1 − a·o)` en `Alpha`, octet du fond conservé en additif et soustractif), pour des primitives legacy, `OPAQUE` et `MASK`, deux modes de skinning, diffus et PBR, renderer seul et file de la vue, opacité 1 et 0,5 ; une primitive source `BLEND` garde son mode (P1 (a)) pour les 9 couples source/composant et ne prend que l'opacité ; sans mode, l'opacité ne change rien (mêmes octets) ; teinte et mode combinés (teinte avant la prémultiplication) ; un composant mélangé ne dessine pas dans la pré-passe de profondeur et ne projette pas d'ombre (témoin non mélangé : il le fait) ; états du device rendus. Contrôle de mutation : une attente faussée dans le test fait échouer 3 tests. `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests` et `GltfModelPreviewRuntimeParityGpuTests` inchangés et verts. Le contrôle de teinte de T1.1 passe sur la scène partagée `SkinnedGpuScene` (les assistants de test y sont déplacés). **Manque : le vérificateur indépendant (rendu, chemin chaud) que le plan exige avant ✅** : l'agent d'exécution ne délègue pas, la passe reste à lancer par la session principale ; la tâche reste 🧪 jusqu'à son verdict.
- Vérification indépendante (2026-12-08) : **CONFIRMED** sur `ad0fb3d8`. Builds des deux solutions sans `--incremental` : 0 erreur, aucun avertissement introduit (ceux des fichiers touchés datent de commits antérieurs). Tests ciblés : 86 réussis, 0 échec, 0 ignoré (GPU exécutés). Suite complète : 10 990 réussis, 1 échec, `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`, instable aussi sur `main` = `7a6792bb` (reproduit), sans lien avec le chantier. Mutations (lerp après la prémultiplication, P1 violé, opacité supprimée, fuite de la teinte au composant suivant) : chacune fait échouer au moins un test. Shader compilé pour DesktopGL et pour Windows (DirectX) ; l'exécution sous DirectX n'est pas vérifiée. Démo : les cinq états redonnent au pixel près les valeurs de `demos-check-notes.md`. Restent, P4 : un matériau de surcharge en `AlphaTest` ou avec son propre état de mélange sous un mode de composant, et la teinte en pipeline linéaire, sans test.

## Phase 2 — Démo et docs

### ✅ T2.1 — Démo « Skinned tint and blend »

- Objectif : une démo minimale visible (règle des samples, `AGENTS.md` §6).
- Fichiers : `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs` (nouveau), enregistrée en dernier dans `CasaEngine.Demos/DemosGame.cs` sous le thème Rendering (aucun index existant ne bouge) ; réutilise `Content/SkinnedMesh/blend_discs.gltf` si son plan opaque suffit, sinon un `.gltf` minimal de formes simples écrit par du code jetable non versionné (aucune donnée tierce), avec ses entrées `AssetInfos.json` et `Content.mgcb` ; test de données sur le modèle de `MeshBlendModesDemoDataTests`.
- Étapes :
  1. Sur un fond de couleur connue, un modèle à squelette opaque ; une touche (liée par `demos-input.buttonsMapping`, lue par `DemoInput`) fait défiler : sans effet, teinte à 0,5, teinte à 1, mélange additif d'opacité 1 avec une teinte qui décroît image par image, modèle caché (`Entity.IsVisible`).
  2. Une étiquette affiche l'état courant ; l'aide F1 cite la touche.
  3. Captures par `CASAENGINE_START_DEMO` et `CASAENGINE_CAPTURE_SCREENSHOT_PATH` : valeurs attendues au centre du modèle pour chaque état.
- Validation : la démo se lance ; captures jointes à la note de validation ; 🧪 jusqu'à ce que l'auteur la voie.
- Commit : `feat(samples): show per-component tint and blend on a skinned mesh`
- Validation (2026-12-08) : 🧪 en attente de l'auteur. Build des deux solutions, 0 erreur ; l'asset est `blend_discs.gltf` (son plan opaque suffit : aucun `.gltf` nouveau, aucune entrée `AssetInfos.json` ni `Content.mgcb` de plus) ; touche `SkinnedTintBlend.Next` (Space, manette A) dans `demos-input.buttonsMapping`, lue par `DemoInput`, citée par l'aide F1 ; variable `CASAENGINE_SKINNED_TINT_STATE` (0 à 4) pour les captures. Tests : 2 nouveaux tests de données (`SkinnedTintBlendDemoDataTests` : le centre du modèle est le plan opaque seul, les disques sont mélangés par leur asset et s'arrêtent à 0,3 du centre ; l'action est dans la configuration) et `DemoInputConfigurationTests` verts. La démo s'est lancée et fermée seule pour chaque état (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, délai 5 000 ms), puis `CASAENGINE_DEMO_CYCLE=30` (toutes les démos, code de sortie 0). Valeurs lues au centre de la capture 1024 × 768 (fond (20, 20, 20)) : état 0 (128, 128, 128) ; état 1 (191, 64, 64) ; état 2 (255, 0, 0) ; état 3, additif, teinte décroissante réglée à 0,25 (179, 116, 116) ; état 4, caché, (20, 20, 20) : toutes égales aux valeurs calculées. Disques (gardent leur mode, P1 (a)) : état 0 gauche (0, 128, 128) droite (128, 128, 255) ; état 1 gauche (64, 64, 64) droite (255, 64, 128) ; état 2 gauche (128, 0, 0) droite (255, 0, 0) ; état 3 gauche (51, 116, 116) droite (211, 116, 212), tous égaux aux calculs. Manque : la vue de l'auteur, et l'appui sur la touche (aucune entrée n'est envoyée aux fenêtres : les états ont été choisis par la variable d'environnement).
- Recette de l'auteur (2026-12-08) : à la question « Après avoir vu la démo, fusionner dans main du moteur ? », l'auteur répond « Oui, fusionner ». ADR-0295 passe en `Accepted`.

### ✅ T2.2 — Documentation du moteur

- Objectif : les docs décrivent ce que le code contient.
- Fichiers : `docs/engine/pbr-rendering.md` (sections `Transparency` et `Skinned meshes`), `docs/engine/skinned-mesh-animation.md`, `docs/engine/demos-check-notes.md` (section de la nouvelle démo), `docs/engine/demos-main-menu.md` (liste des démos) ; en-têtes `Verified against` mis à jour ; ADR-0295 relue.
- Étapes :
  1. Décrire l'API, la place de la teinte (D3), la règle des primitives `BLEND` (P1), les exclusions de pré-passe et d'ombre (D5), les limites (hors périmètre).
  2. `bash Tools/check-docs.sh --strict`.
- Validation : 0 violation de `check-docs.sh` ; liens et chemins valides.
- Commit : `docs(rendering): document per-component tint and blend on skinned meshes`
- Validation (2026-12-08) : ✅ `bash Tools/check-docs.sh --strict` : 0 violation (lancé sur tout `docs/`, environ 20 minutes sous Git Bash). Docs mises à jour : `pbr-rendering.md` (Transparency, Skinned meshes), `skinned-mesh-animation.md` (section Tint and blend mode per component), `demos-check-notes.md` (section de la démo, valeurs mesurées), `demos-main-menu.md` (liste du thème Rendering, variable `CASAENGINE_SKINNED_TINT_STATE`) ; `Verified against` = `55cb5d45` ; ADR-0295 relue (limites ajoutées, O1 levé), toujours `Proposed` jusqu'à la recette de l'auteur.

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| P1 | Règle des primitives source `BLEND` sous `BlendModeOverride` : **tranché par l'auteur le 2026-12-08, option (a)** (voir « Point validé par l'auteur »). L'ADR-0295 la porte. | T0.1, T1.2 |
| O1 | Budget de constantes du profil `OPENGL` (`ps_3_0`) : les constantes de pixel ajoutées (un float3 et un float) ne sont pas mesurées. Si la compilation échoue sur ce profil, s'arrêter (⚠️) et remonter l'erreur. | T1.1 |
| O2 | Teinte d'un modèle dessiné par `RiggedModel.Draw` (dessin immédiat sans composant) : hors périmètre par D7 ; aucun appelant hors tests aujourd'hui. | T1.1 |

## Hors périmètre

- Les modèles statiques (`StaticMeshRendererComponent`, `MaterialPropertyBlock`) : même besoin possible, chantier à part.
- La sérialisation des quatre propriétés et leur édition dans l'éditeur : propriétés d'exécution seulement (D1).
- La teinte des techniques d'ombre, de profondeur, de normales et de débogage, et une teinte par primitive ou par os.
- Une pré-passe de profondeur ou des ombres pour un composant mélangé (règle existante des maillages mélangés, D5).
- Les modes multiplicatifs ou au quart, comme pour ADR-0292.
- Le dessin immédiat de `RiggedModel` : aucun mode par composant (D7).
