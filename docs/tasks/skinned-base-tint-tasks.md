# Plan agent IA — Teinte de couleur de base par composant des modèles à squelette

Plan proposé le 2026-12-08, **en attente d'approbation de l'auteur**. Les décisions D1 → D9 ci-dessous ont été arbitrées avec l'auteur le 2026-12-08 : **ce plan les applique, il ne les rediscute pas**. Les points P1 et P2 sont à trancher par l'auteur avant la tâche qui les porte.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Un jeu peut, entité par entité et image par image, faire tendre la **couleur de base** d'un modèle à squelette (`SkinnedMeshComponent`) vers une couleur donnée **avant** le produit avec la texture. C'est la « teinte de modulation » des moteurs courants (couleur de sommet ou de matériau multipliée par la texture, `_Color` d'un matériau Unity, `modulate` d'un matériau Godot) : un pixel texturé devient `texel × lerp(m, cible, montant)`, où `m` est la couleur de modulation que le shader reçoit.

C'est une seconde teinte, **indépendante** de celle d'ADR-0291. Celle d'ADR-0291 reste une teinte de la couleur finale : `lerp(couleur finale, TintColor, TintAmount)` après l'éclairage. Elle ne peut pas reproduire une teinte de modulation sur une surface texturée : elle mélange le résultat vers la cible au lieu de multiplier le texel par elle (à `TintAmount` = 1 la texture disparaît), et elle ne peut pas éclaircir une texture au-delà de la couleur finale, alors qu'une cible de modulation supérieure à 1 multiplie le texel d'un gain. L'ADR-0292 le démontre.

Ce que le chantier ne livre pas est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-08)

- `main` est à `ff4f9340` (`git rev-parse main`, `git rev-parse HEAD`). Branche `chantier/skinned-base-tint` créée depuis `main`, arbre de travail propre à la rédaction de ce plan (`git status --short`).
- **Teinte existante (ADR-0291, `Accepted`).** Propriétés `TintColor` / `TintAmount` sur `SkinnedMeshComponent` (`SkinnedMeshComponent.cs:96-111`, champ `_tintAmount` `:40`, copie `:241-242`), `[Browsable(false)]`, non sérialisées : `Load` ne lit que `skinned_mesh_id` et `skinning_mode_selection` (`:383-385`), l'éditeur n'écrit que ces clés (`EditorEntityJsonSerializer.cs:844`).
- **Soumission.** `SkinnedMeshComponent.Draw` appelle `AddMesh` à 12 arguments (`SkinnedMeshComponent.cs:330-342`). `SkinnedMeshRendererComponent.AddMesh` a trois surcharges publiques : 7 arguments (`:69`), 8 (`:80`, qui renvoie à celle à 12 avec les valeurs neutres `Vector3.One, 0f, null, 1f`, `:89`) et 12 (`:95-125`, qui crée la `SkinnedMeshInfo`). Elle est aussi appelée par les tests avec 8 et 12 arguments (`SkinnedMeshTintGpuTests.cs:67,108`, `SkinnedMeshBlendOverrideGpuTests.cs:78,127,174,…`) : étendre la surcharge à 12 casserait ces appelants, ajouter une surcharge à 14 non (`AGENTS.md` §9.8, API additive).
- **Transport.** `SkinnedMeshInfo` (classe interne, `SkinnedMeshRendererComponent.cs:971-…`) porte `TintColor` (`:988`) et `TintAmount` (`:991`). `DrawRiggedMesh` (`:670-684`) les reçoit en paramètres et a trois sites d'appel : `Flush` sans file transparente (`:296-299`), `DrawTransparent` (`:355-358`, appelé par `ViewTransparentQueue.Draw`) et `DrawRiggedModel` pour les maillages non mélangés (`:622-624`) ; les maillages mélangés vont dans `_transparentMeshes` et reprennent leur `SkinnedMeshInfo` au dessin, donc le même transport.
- **Pose et remise à zéro.** `DrawRiggedMesh` pose `SkinnedTintColor` et `SkinnedTintAmount` pour chaque maillage, valeurs neutres comprises (`:828-830`). `ResetTint` (`:371-375`) les remet à `Vector3.One` et 0 ; elle est appelée par le `finally` de `Flush` (`:330`) et par `ClearTransparentMeshes` (`:361-369`). Le dessin immédiat `RiggedModel.Draw` remet `SkinnedTintAmount` à 0 (`RiggedModel.cs:475-476`). Les noms sont des constantes `internal` (`ShaderParameterNames.cs:39-40`).
- **Garde des paramètres.** `supportsCoverage` exige cinq paramètres (`SkinnedMeshRendererComponent.cs:727-731`) et `RiggedModel.cs:478-482` répète la liste ; les constantes de teinte n'y sont pas, et les nouvelles n'y entreront pas non plus (un shader qui ne les déclare pas garde son chemin de couverture).
- **Shader.** `CasaEngine/Content/Shaders/skinEffect.fx`, compilé par MGCB (`CasaEngine/Content/Content.mgcb:88-92`), modèles `vs_5_0`/`ps_5_0`, ou `vs_3_0`/`ps_3_0` sous `OPENGL` (`Macros.fxh:8-15`). Constantes de teinte actuelles non épinglées (`skinEffect.fx:170-173`). **Shader diffus** `PixelShaderRiggedModelDraw` (`:458-489`) : `texel = SAMPLE_TEXTURE(...)` (`:460`), `texelColor = DecodeColor4(texel * input.Color)` (`:461`), alpha de couverture à part (`:462`), éclairage et `ComposeLitSurfaceColor` (`:464-472`), teinte finale (`:482`), prémultiplication (`:483-486`). **Shader PBR** `PixelShaderRiggedModelDrawPbr` (`:523-569`) : `baseColor = BaseColor` (`:525`), `baseColor *= texel` si texture (`:530`), `baseColor *= input.Color` (`:535`), couverture (`:537-543`), `linearBaseColor = DecodeColor(baseColor.rgb)` (`:545`), teinte finale (`:562`). Techniques éclairées : `RiggedModelDraw` (`:491`) et sa variante à quaternions doubles (`:511`), `RiggedModelDrawPbr` et sa variante (`:571-572`). Les techniques d'ombre (`:617-618`), de profondeur de scène (`:675-676`), de normales (`:696`, `texelColor` `:690`) et de débogage (`:731`, `:727`) ne produisent pas la couleur éclairée.
- **Espace de la couleur de modulation.** Dans le shader diffus, `m` = `input.Color.rgb`, la couleur de sommet telle que l'asset la stocke (le sommet est recopié par le vertex shader sans calcul, `:447`) : pour un glTF, `COLOR_0` linéaire encodé en couleur d'affichage par `ColorSpace.Encode`, ou blanc sans `COLOR_0` (`GltfRiggedModelReader.cs:412-416`). La couleur du matériau lit-diffuse (`DiffuseColor`) n'y entre pas : elle multiplie le terme d'éclairage (`MaterialDiffuseColor`, `Lighting.fxh:17-20`, utilisé par `ComputeSkinnedAmbientContribution`, `skinEffect.fx:198-207`). Le facteur `BaseColorFactor` importé ne sert qu'à l'alpha de couverture (`SkinnedMaterialCoverage.cs:161`). Dans le shader PBR, `m` = `BaseColor.rgb × input.Color.rgb`, `BaseColor` étant la couleur d'affichage 8 bits du `LitPbrMaterial` (`LitPbrMaterial.cs:25`, posée par `Bind` `:144`). **Dans les deux cas `m` est une couleur d'affichage, avant `DecodeColor`** : le texel est lui aussi une valeur d'affichage (il est multiplié par la couleur de sommet avant le décodage, `:461`, `:545`), et `DecodeColor` (`ColorPipeline.fxh:18-22`) vaut l'identité quand `ColorPipelineIsLinear` est 0, `pow(abs(c), 2,2)` quand il vaut 1.
- **Pipelines de couleur.** `ColorPipelineMode.Legacy` est la valeur par défaut des réglages (`ColorPipelineSettings.cs:48`) : les couleurs sont éclairées et écrites en espace d'affichage (`ColorPipelineMode.cs:8-12`). En `LinearHdr`, `RenderPipeline` met `LinearColorActive` à vrai seulement quand la vue passe vraiment par la cible HDR (`RenderPipeline.cs:496-502`) ; les couleurs d'affichage sont alors décodées en lumière linéaire, éclairées, tonemappées (`AcesApprox` par défaut, `ColorPipelineSettings.cs:167-168`, `TonemapOperator.cs`) puis réencodées par `pow(c, 1/2,2)` (`Tonemap.fx:58`). Conséquence pour la teinte de base : le jeu donne toujours la cible **en couleur d'affichage**, la même valeur dans les deux pipelines, comme il donne une couleur de sommet ou une couleur de matériau ; la teinte de couleur finale d'ADR-0291, elle, décode sa cible puis mélange après l'éclairage (`skinEffect.fx:482`, `:562`). Le mélange de la teinte de base se fait donc en espace d'affichage, avant le décodage, et celui d'ADR-0291 en espace du pipeline.
- **Tests existants.** `CasaEngine.Tests/Rendering/SkinnedMeshTintGpuTests.cs` (cible 32 × 32 `SurfaceFormat.Color`, `[GpuFact]`, renderer seul et file de la vue, deux modes de skinning, diffus et PBR, maillages legacy, opaque et mélangé, pas de lumière sauf un ambiant blanc, tolérance d'un pas de 1/255) sur la scène partagée `CasaEngine.Tests/Rendering/SkinnedGpuScene.cs` (`MeshColor` (0,8 ; 0,4 ; 0,2) `:20`, `Quad` `:54`, `Pose` `:97`). Ces tests n'attachent aucune texture au maillage (le renderer prend sa texture blanche, `RiggedModel.ResolveMeshTexture`, `RiggedModel.cs:76-89`) : aucun test n'exerce aujourd'hui un texel connu. Le champ `RiggedModelMesh.Texture` est public (`RiggedModel.cs:1069`), le test du dessin immédiat l'utilise (`SkinnedMeshTintGpuTests.cs`, `mesh.Texture = white`). Un `LitPbrMaterial` sans texture propre reçoit la texture du maillage (`SkinnedMeshRendererComponent.BindPbrMaterial`, `:866-885`).
- **Démo.** `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs` (modèle `blend_discs.gltf`, cinq états, action `SkinnedTintBlend.Next` Space / manette A dans `Content/demos-input.buttonsMapping`, variable `CASAENGINE_SKINNED_TINT_STATE`, enregistrée sous le thème Rendering `DemosGame.cs:224`), test de données `CasaEngine.Tests/Animation/SkinnedTintBlendDemoDataTests.cs`. Le plan opaque du modèle n'a **pas de coordonnées de texture** (attributs `POSITION`, `NORMAL`, `COLOR_0` seulement, vérifié dans `blend_discs.gltf`) : tous ses sommets lisent le texel (0, 0).
- **ADR.** Dernière ADR : 0291 (`Accepted`). **ADR-0292 est libre** (aucun fichier `0292*` dans `docs/decisions/`, aucune dans les branches locales ni distantes).
- Aucune modification préexistante de l'auteur dans l'arbre de travail de cette branche.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **API publique, additive, sur `SkinnedMeshComponent`** : `Vector3 BaseTintColor` (défaut `Vector3.One`, composantes ramenées à ≥ 0 à l'affectation, **sans borne haute** : une cible supérieure à 1 éclaircit la texture) et `float BaseTintAmount` (défaut 0, borné à [0, 1] à l'affectation). Propriétés d'exécution posées par le code du jeu, comme celles d'ADR-0291 : **non sérialisées** (ni `Load` ni `EditorEntityJsonSerializer`), cachées de la grille de l'éditeur par `[Browsable(false)]`, copiées par le constructeur de copie. Aucun format d'asset ne change. Le traitement d'une composante non finie est le point **P1**. |
| D2 | **Teinte de modulation, pas de couleur finale.** Elle remplace la couleur de modulation `m` par `lerp(m, BaseTintColor, BaseTintAmount)` **avant** son produit avec le texel : `texel × lerp(m, cible, montant)`. `m` = `input.Color.rgb` (shader diffus) ou `BaseColor.rgb × input.Color.rgb` (shader PBR). Elle n'agit que sur le RGB : l'alpha (couverture, alpha de sommet, alpha du texel) n'est pas touché. |
| D3 | **Espace.** `m` et la cible sont des couleurs d'affichage, avant `DecodeColor` : la cible n'est **pas** décodée avant le mélange, `DecodeColor` s'applique au produit comme aujourd'hui (`skinEffect.fx:461`, `:545`). Le jeu passe la couleur d'affichage voulue pour le facteur de modulation, la même valeur en `Legacy` (le défaut) et en `LinearHdr` ; en `LinearHdr` l'image finale passe ensuite par l'éclairage, le tonemapping (`AcesApprox` par défaut) et l'exposition, que cette teinte ne commande pas. L'ADR et la documentation le disent mot pour mot. |
| D4 | **Deux constantes de shader** `SkinnedBaseTintColor` (float3) et `SkinnedBaseTintAmount` (float), non épinglées, à côté de `SkinnedTintColor` / `SkinnedTintAmount` (`skinEffect.fx:170-173`). Préfixe `SkinnedBase` pour ne jamais croiser les constantes de la teinte finale ni le `BaseColor` du matériau PBR. Seuls les deux shaders de pixels éclairés (`PixelShaderRiggedModelDraw`, `PixelShaderRiggedModelDrawPbr`, donc les quatre techniques éclairées) les lisent ; ombre, profondeur de scène, normales et débogage ne sont pas teintés. |
| D5 | **Neutre identique au bit près.** À `BaseTintAmount` = 0 la sortie est identique à celle d'avant le chantier : les produits existants (`texel * input.Color`, `BaseColor * texel * input.Color`) restent écrits tels quels, dans le même ordre, et la teinte s'y ajoute sous la forme d'un terme de correction `montant × texel × (cible − m)` (mathématiquement `texel × lerp(m, cible, montant)`), nul quand le montant est nul. Les tests existants ne changent pas. |
| D6 | **Deux teintes ensemble.** Elles sont indépendantes et cumulables, dans cet ordre : teinte de base d'abord (modulation, avant le décodage et l'éclairage), teinte finale d'ADR-0291 en dernier (`skinEffect.fx:482`, `:562`, inchangés). |
| D7 | **Portée.** Toutes les primitives du composant, mélangées (`BLEND`) comprises, comme la teinte d'ADR-0291. Le mélange, la couverture, la profondeur et les passes d'ombre ne changent pas : aucun appel de `SkinnedMaterialCoverage.Resolve` n'est modifié. |
| D8 | **Transport et remise à zéro comme ADR-0291.** Deux champs `BaseTintColor` / `BaseTintAmount` dans `SkinnedMeshInfo` ; **une nouvelle surcharge publique d'`AddMesh` à 14 arguments** (les 12 précédents puis `Vector3 baseTintColor, float baseTintAmount`) ; les surcharges à 7, 8 et 12 arguments gardent leur signature, celle à 12 renvoie à la nouvelle avec `Vector3.One, 0f`. `SkinnedMeshComponent.Draw` appelle la nouvelle. `DrawRiggedMesh` reçoit les deux valeurs de ses trois sites d'appel et pose les constantes pour chaque maillage, valeurs neutres comprises ; `ResetTint` les remet à `Vector3.One` et 0 dans le `finally` de `Flush` et dans `ClearTransparentMeshes`. Elles **n'entrent pas** dans la garde `HasParameter` (`:727-731`, `RiggedModel.cs:478-482`). Le dessin immédiat `RiggedModel.Draw` remet `SkinnedBaseTintAmount` à 0 avant de dessiner et ne prend pas de teinte par composant. |
| D9 | **ADR-0292**, « Per-component base colour tint for skinned meshes », `Status: Proposed` jusqu'à la recette de l'auteur, écrite pendant T0.1. Elle cite ADR-0291 et explique pourquoi un mélange de la couleur finale ne peut pas reproduire une teinte de modulation sur une surface texturée (gain du texel). |

## Points à trancher par l'auteur

| Réf | Question | Options | Recommandation |
|---|---|---|---|
| P1 | Que devient une composante non finie de `BaseTintColor` (NaN, ±infini) ? Le plan borne déjà à ≥ 0 sans borne haute (D1), mais avec une cible infinie le terme `montant × texel × (cible − m)` de D5 vaut NaN même à `montant` = 0 (0 × ∞), ce qui casse l'identité au bit près. `TintAmount` d'ADR-0291 n'est protégé que par `Math.Clamp`, qui laisse passer un NaN. | (a) Une composante NaN ou infinie est remplacée par 0 à l'affectation, comme `ColorPipelineSettings.NormalizeNonNegative` (`ColorPipelineSettings.cs:402-410`) et `NormalizeColorOffset` (`:379-385`). (b) Les composantes sont bornées à `[0, float.MaxValue]`, une infinie devenant `float.MaxValue`. (c) Aucune protection (usage développeur invalide non vérifié). | **(a)**, la convention du dépôt pour une valeur de réglage non finie : le résultat reste défini, aucune exception dans un chemin de dessin (`AGENTS.md` §9.10), le neutre à 0 reste exact. Le même traitement est appliqué à `BaseTintAmount` (NaN → 0), sans toucher à `TintAmount` d'ADR-0291. Pas d'exception à l'affectation : un setter qui lève dans une boucle de jeu est pire qu'une valeur ramenée à 0. |
| P2 | Forme de la démo et source du texel. Une teinte de base ne se distingue de la teinte finale que sur une surface **texturée avec un texel non blanc** ; le plan opaque de `blend_discs.gltf` n'a ni texture ni coordonnées de texture (texel (0, 0) pour tous ses sommets). Étendre la démo existante change donc les couleurs de ses cinq états déjà relevées et validées dans `demos-check-notes.md`. | (a) **Étendre** `SkinnedTintBlendDemo` : à l'initialisation, le plan reçoit à l'exécution une texture 1 × 1 de texel connu (par exemple (0,5 ; 1 ; 0,5)) posée sur `RiggedModelMesh.Texture` ; une seconde action (touche à choisir parmi celles libres de `demos-input.buttonsMapping`) fait piloter la teinte rouge des états 2 à 4 par la teinte de base au lieu de la teinte finale ; les valeurs des cinq états sont recalculées, remesurées et réécrites dans la doc et le test. (b) **Démo sœur** « Skinned base tint » (même modèle, même texel) : les valeurs de la démo validée ne bougent pas ; un fichier, une inscription, un test de données et une section de doc de plus. (c) Étendre la démo existante, texel posé seulement quand la touche est active : valeurs existantes intactes à touche inactive, mais la comparaison entre teintes mélange deux changements. | **(a)**, comme demandé : une seule démo montre côte à côte les deux teintes sur le même modèle, avec un texel exact (pas d'asset de plus, aucun fichier tiers). Le coût est la mise à jour des cinq valeurs déjà relevées, calculables par les formules du plan. Si l'auteur préfère ne pas toucher aux valeurs validées : (b). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/skinned-base-tint`**, créée depuis `main` (`ff4f9340`). Si `main` diffère, s'arrêter et demander la base à l'auteur. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur (dont les dossiers non suivis `.casaeditor/` des projets d'exemple s'ils apparaissent) : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`Draw`, `Flush`, `DrawRiggedMesh`) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; API additive, sans renommage.
- **Dépôt public.** Ni le plan, ni l'ADR, ni un message de commit, ni un commentaire de code, ni une doc ne nomme le jeu, le projet ou le matériel qui motive le besoin : parler en termes de moteur (« un jeu », « un effet de dégâts ou de disparition », « une modulation de couleur de style rétro »). Contrôler le diff avant chaque commit.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur, aucun avertissement nouveau dans les fichiers touchés ; `skinEffect.fx` compile pour chaque plateforme que ces builds produisent (dont le profil `OPENGL`, `ps_3_0` : trois constantes de plus, un `float3` et un `float`, plus les calculs ajoutés, sans dépasser le budget de ce profil).
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont les nouveaux ; `SkinnedMeshTintGpuTests`, `SkinnedMeshBlendOverrideGpuTests`, `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests` et `GltfModelPreviewRuntimeParityGpuTests` restent verts **sans changement de leurs attentes**. Un échec connu pour instable dans la suite parallèle (test d'allocation du pas de marche) doit passer seul, comme noté dans `skinned-tint-blend-tasks.md`.
- `bash Tools/check-docs.sh --strict` : 0 violation.
- Démo « Skinned tint and blend » : sur un fond connu, un modèle texturé de texel connu, les états du cycle avec la teinte finale puis avec la teinte de base ; les captures donnent les valeurs calculées (T2.1).

---

## Phase 0 — ADR et plan

### ⏳ T0.1 — ADR-0292

- Objectif : la décision est écrite avant le code, avec la démonstration du gain du texel.
- Fichiers : `docs/decisions/0292-per-component-base-colour-tint-for-skinned-meshes.md` (nouveau, modèle `docs/decisions/template.md`) et l'index `docs/decisions/README.md` (ligne après ADR-0291, `:307`).
- Étapes :
  1. Écrire l'ADR-0292 en anglais, `Status: Proposed`, `Date: 2026-12-08`, `Source: this chantier: skinned-base-tint-tasks.md`. Contexte : la teinte d'ADR-0291 est un mélange de la couleur finale (`skinEffect.fx:482`, `:562`) ; sur une surface texturée, `lerp(texel × m, T, a)` n'est pas `texel × lerp(m, T, a)` (exemple chiffré à un texel et un `m` donnés), et une cible de modulation supérieure à 1 éclaircit un texel, ce qu'aucun mélange vers une couleur finale ne fait. Décision : D1 à D8 (propriétés, espace d'affichage avant `DecodeColor`, constantes, formulation du neutre identique au bit près, ordre avec la teinte finale, portée, transport, dessin immédiat) et la règle de P1 / P2 retenue. Conséquences : deux teintes cumulables ; ce que le jeu passe pour un résultat donné en `Legacy` et en `LinearHdr` (D3) ; mélange de la teinte de base en espace d'affichage contre espace du pipeline pour la teinte finale ; limites (voir « Hors périmètre »).
  2. Ajouter la ligne d'index `| [ADR-0292](…) | Per-component base colour tint for skinned meshes | Proposed | 2026-12-08 |`.
  3. Relire l'ADR : aucun nom de jeu, de projet ni de matériel.
- Validation : `bash Tools/check-docs.sh --strict` (au moins sur `docs/decisions/`) sans violation ; relecture du diff pour les noms (règle « Dépôt public »).
- Commit : `docs(adr): propose the per-component base colour tint for skinned meshes`

## Phase 1 — API, transport et rendu

### ⏳ T1.1 — Propriétés du composant et transport

- Objectif : l'API de D1 existe et ses valeurs atteignent `DrawRiggedMesh` (D8), sans effet visible encore.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs` (propriétés `:96-111` voisines, champ, constructeur de copie `:241`, appel d'`AddMesh` `:330`) ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (nouvelle surcharge d'`AddMesh`, la surcharge à 12 arguments `:95` renvoie à elle ; deux champs de `SkinnedMeshInfo` `:988`) ; `CasaEngine/Framework/Rendering/Shaders/ShaderParameterNames.cs` (deux constantes `internal`, `:39-40`) ; nouveau `CasaEngine.Tests/Animation/SkinnedMeshComponentBaseTintTests.cs` (les tests d'ADR-0291 ne sont pas modifiés).
- Étapes :
  1. Ajouter `BaseTintColor` et `BaseTintAmount` (D1) avec la règle de P1, une doc XML courte (la forme `texel × lerp(m, cible, montant)`, l'espace d'affichage, le défaut neutre) et `[Browsable(false)]`; les copier dans le constructeur de copie.
  2. Ajouter les deux champs à `SkinnedMeshInfo` et la surcharge publique à 14 arguments d'`AddMesh` ; la surcharge à 12 arguments y renvoie avec `Vector3.One, 0f` ; `SkinnedMeshComponent.Draw` appelle la nouvelle. Ajouter `SkinnedBaseTintColor` et `SkinnedBaseTintAmount` à `ShaderParameterNames`.
  3. Faire passer les deux valeurs de `SkinnedMeshInfo` aux trois sites d'appel de `DrawRiggedMesh` (`:296`, `:355`, `:622`) et à sa signature, **sans les poser encore** (la pose et la remise à zéro sont en T1.2, avec le shader qui les déclare).
  4. Tests sans GPU : valeurs par défaut (`Vector3.One`, 0), bornage de `BaseTintAmount` à [0, 1], composantes de `BaseTintColor` ramenées à ≥ 0 sans borne haute (une valeur de 3 reste 3), valeurs non finies selon P1, copie par le constructeur de copie, composant non sérialisé (un `Load` d'un JSON sans les clés laisse les défauts ; l'écriture de l'éditeur n'ajoute aucune clé, sur le modèle de `SkinnedMeshComponentTintBlendTests.cs`).
- Validation : build des deux solutions et tests verts ; aucun test existant modifié ; les appelants existants d'`AddMesh` (tests, 8 et 12 arguments) compilent sans changement.
- Commit : `feat(rendering): add base tint properties to skinned meshes`

### ⏳ T1.2 — Teinte de base dans le shader de skinning

- Objectif : `BaseTintColor` et `BaseTintAmount` changent la couleur rendue selon D2 à D7 sur tous les chemins du renderer, avec un neutre identique au bit près (D5).
- Fichiers : `CasaEngine/Content/Shaders/skinEffect.fx` ; `CasaEngine/Framework/Application/Components/SkinnedMeshRendererComponent.cs` (pose à côté de `:828-830`, remise dans `ResetTint` `:371`) ; `CasaEngine/Framework/Rendering/Models/RiggedModel.cs` (remise à 0 du montant, à côté de `:475-476`) ; nouveau `CasaEngine.Tests/Rendering/SkinnedMeshBaseTintGpuTests.cs` (assistants sur la scène partagée `SkinnedGpuScene`).
- Étapes :
  1. **Avant toute modification du shader**, lancer les tests GPU existants (`SkinnedMeshTintGpuTests`, `SkinnedMeshBlendOverrideGpuTests`, `SkinnedMeshBlendModeGpuTests`, `SceneDepthPrepassGpuTests`, `GltfModelPreviewRuntimeParityGpuTests`) : verts de référence. Écrire le test d'identité du neutre (étape 6) et en relever les octets attendus **avec le shader d'avant** (pour chaque combinaison, un texel non trivial et une couleur de sommet qui exposent un réordonnancement des produits), puis les figer en constantes dans le test.
  2. Déclarer `SkinnedBaseTintColor` (float3) et `SkinnedBaseTintAmount` (float) près de `SkinnedTintAmount` (`skinEffect.fx:173`), sans registre épinglé, avec un commentaire qui cite ADR-0292 et l'espace d'affichage.
  3. **Shader diffus** (`:460-461`) : garder `texel * input.Color` tel quel, puis ajouter le terme de correction de D5 sur le RGB avant `DecodeColor4`, c'est-à-dire `modulated.rgb + SkinnedBaseTintAmount * texel.rgb * (SkinnedBaseTintColor - input.Color.rgb)` ; l'alpha de couverture (`:462`) ne change pas. **Shader PBR** (`:525-535`) : garder `baseColor = BaseColor`, `baseColor *= texel`, `baseColor *= input.Color` dans le même ordre, avec `texel.rgb` valant 1 quand `HasBaseColorTexture` est faux, puis ajouter à `baseColor.rgb` le terme `SkinnedBaseTintAmount * texelRgb * (SkinnedBaseTintColor - BaseColor.rgb * input.Color.rgb)` avant `DecodeColor` (`:545`) et avant le calcul de couverture, qui lit `baseColor.a` seulement. Les teintes finales (`:482`, `:562`) restent à leur place, après l'éclairage.
  4. Poser les deux constantes pour chaque maillage dans `DrawRiggedMesh`, valeurs neutres comprises ; étendre `ResetTint` (appelée par le `finally` de `Flush` et par `ClearTransparentMeshes`) ; `RiggedModel.Draw` remet `SkinnedBaseTintAmount` à 0 ; ne pas toucher aux gardes `HasParameter`.
  5. Tests GPU (même harnais que `SkinnedMeshTintGpuTests` : cible 32 × 32, ambiant blanc, pas de lumière). **Le maillage porte un texel connu** : `mesh.Texture` = texture 1 × 1 d'octets (128, 204, 102, 255), cible de test au moins une composante > 1 (par exemple (1,5 ; 0,1 ; 0,9)). Pour `BaseTintAmount` ∈ {0 ; 0,5 ; 1} : pixel central = `texel × lerp(m, cible, montant)` à un pas de 1/255 près, avec `m` = couleur de sommet (diffus) et `m` = `BaseColor × couleur de sommet` (PBR, avec un `LitPbrMaterial { BaseColor = … }` non blanc) ; deux modes de skinning ; diffus et PBR ; maillages legacy, opaque et mélangé (pour le mélangé, prémultiplication par l'alpha comme `AssertColour` de `SkinnedMeshTintGpuTests`) ; renderer seul et file de la vue. Autres cas : la cible > 1 donne un pixel plus clair que `texel × m` (le gain qu'un mélange de couleur finale ne produit pas) ; **teinte de base et teinte finale ensemble** : `lerp(texel × lerp(m, Tb, ab), Tf, af)`, donc la teinte finale en dernier, y compris sur un maillage mélangé (teinte finale avant la prémultiplication) ; la teinte de base seule ne change pas l'alpha de la cible ; un composant à teinte de base n'altère pas le suivant (deux quads dans le même `Flush`, comme `ATintedComponent_DoesNotChangeTheNextOne`) ; après un `Flush` et après `ClearTransparentMeshes`, les constantes sont neutres ; dessin immédiat non teinté même sur un effet laissé teinté (comme `TheImmediateDraw_IsNotTinted_…`) ; états du device rendus.
  6. Test d'identité du neutre : `BaseTintAmount` = 0 (cible quelconque, y compris grande) donne exactement les octets figés à l'étape 1, et les mêmes octets qu'un maillage soumis par la surcharge à 12 arguments. Contrôle de mutation : en lisant `texel × m` au lieu de `texel × lerp`, ou en inversant l'ordre des deux teintes, au moins un test échoue.
- Validation : build des deux solutions (compilation du shader comprise, profil `OPENGL`) et tests verts ; tests GPU existants inchangés et verts ; **vérificateur indépendant (rendu, chemin chaud) avant ✅** : l'agent d'exécution ne délègue pas, la passe est lancée par la session principale ; la tâche reste 🧪 jusqu'à son verdict.
- Commit : `feat(rendering): tint the base colour of skinned meshes per component`

## Phase 2 — Démo, docs et recette

### ⏳ T2.1 — Démo : teinte de base contre teinte finale

- Objectif : une démo minimale visible (règle des samples, `AGENTS.md` §6), selon P2.
- Fichiers : `CasaEngine.Demos/Demos/SkinnedTintBlendDemo.cs` ; `CasaEngine.Demos/Content/demos-input.buttonsMapping` (seconde action, dont la touche est choisie parmi les libres en lisant ce fichier) ; `CasaEngine.Tests/Animation/SkinnedTintBlendDemoDataTests.cs` (le test d'action couvre la seconde action ; un test de données pour la texture).
- Étapes :
  1. Texture 1 × 1 de texel connu posée sur le plan du modèle à l'initialisation (le plan n'a pas de coordonnées de texture : tout sommet lit le texel (0, 0), à vérifier à l'exécution) ; la libérer dans `Clean`.
  2. Seconde action : bascule entre « la teinte rouge pilote `TintColor` / `TintAmount` » (comportement actuel) et « elle pilote `BaseTintColor` / `BaseTintAmount` » ; l'état courant reste dans l'étiquette et l'aide F1. Chaque propriété est réécrite à chaque état (le composant garde ce que l'état précédent a laissé).
  3. Valeurs attendues au centre du plan, **calculées** à partir du texel `t`, de la couleur de sommet `m` = 0,5 et de la teinte, puis mesurées par capture (`CASAENGINE_START_DEMO`, `CASAENGINE_CAPTURE_SCREENSHOT_PATH`, une variable d'environnement pour la bascule à côté de `CASAENGINE_SKINNED_TINT_STATE`). Exemple de calcul avec `t` = (0,5 ; 1 ; 0,5), teinte rouge (1, 0, 0), montant 0,5, sous ambiant blanc : sans effet (0,25 ; 0,5 ; 0,25) soit (64, 128, 64) ; teinte finale (0,625 ; 0,25 ; 0,125) soit (159, 64, 32) ; teinte de base `t × lerp(m, cible, 0,5)` = (0,375 ; 0,25 ; 0,125) soit (96, 64, 32). Les valeurs des cinq états sont recalculées dans les deux modes et remplacent celles de `demos-check-notes.md`.
- Validation : la démo se lance ; captures jointes à la note de validation ; 🧪 jusqu'à ce que l'auteur la voie.
- Commit : `feat(samples): compare the base tint and the final tint on a textured skinned mesh`

### ⏳ T2.2 — Documentation du moteur

- Objectif : les docs décrivent ce que le code contient.
- Fichiers : `docs/engine/pbr-rendering.md` (paragraphe d'ADR-0291 de la section `Transparency`, et section `Skinned meshes`), `docs/engine/skinned-mesh-animation.md` (section `Tint and blend mode per component`), `docs/engine/demos-check-notes.md` (section « Skinned tint and blend demo »), `docs/engine/demos-main-menu.md` (variables d'environnement de la démo) ; en-têtes `Verified against` mis à jour ; ADR-0292 relue.
- Étapes :
  1. Décrire l'API, la forme `texel × lerp(m, cible, montant)`, la définition de `m` pour le shader diffus et le shader PBR, **ce que le jeu passe** pour un résultat voulu en `Legacy` (le défaut) et en `LinearHdr` (D3), l'ordre avec la teinte finale, la différence d'espace de mélange, la portée (toutes les primitives, mélangées comprises) et les limites (« Hors périmètre »).
  2. Mettre à jour les valeurs et les variables de la démo.
  3. `bash Tools/check-docs.sh --strict`.
- Validation : 0 violation de `check-docs.sh` (plusieurs dizaines de minutes sous Git Bash selon le plan précédent) ; liens et chemins valides ; aucun nom de jeu ni de projet.
- Commit : `docs(rendering): document the base colour tint of skinned meshes`

### ⏳ T2.3 — Recette de l'auteur

- Objectif : l'auteur voit la démo et décide du sort de l'ADR et de la branche.
- Fichiers : `docs/decisions/0292-…md` et son ligne d'index (statut) ; ce plan (état de la tâche) ; `docs/tasks/README.md` (colonne État).
- Étapes :
  1. Demander à l'auteur de lancer la démo (`CASAENGINE_START_DEMO="Skinned tint and blend"`) et de comparer les deux teintes ; noter ses remarques.
  2. À sa réponse : passer l'ADR-0292 en `Accepted` (ou la corriger / la remplacer s'il refuse), mettre à jour la ligne de ce plan dans `docs/tasks/README.md`, et lui demander s'il fusionne dans `main` (la fusion reste sa décision, jamais celle de l'agent).
  3. Le plan n'est réduit en résumé et archivé (`AGENTS.md` §11) qu'une fois la fusion faite et rien de restant.
- Validation : l'auteur a répondu ; `bash Tools/check-docs.sh --strict` sans violation sur les fichiers touchés.
- Commit : `docs(adr): accept the per-component base colour tint for skinned meshes` (seulement si l'auteur accepte)

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| P1 | Composante non finie de `BaseTintColor` / `BaseTintAmount` (voir « Points à trancher par l'auteur »). Recommandation (a) : ramenée à 0. | T0.1, T1.1 |
| P2 | Forme de la démo et source du texel (voir « Points à trancher par l'auteur »). Recommandation (a) : étendre la démo, texel 1 × 1 posé à l'exécution. | T2.1 |
| O1 | Budget de constantes et d'instructions du profil `OPENGL` (`ps_3_0`) : les trois constantes et le terme de correction de D5 ne sont pas mesurés ; ADR-0291 a levé la même question pour ses deux constantes (`0291-…md`, Consequences). Si la compilation échoue sur ce profil, s'arrêter (⚠️) et remonter l'erreur. | T1.2 |
| O2 | L'identité au bit près (D5) est prouvée par construction (terme nul à montant 0) et gardée par des octets figés ; un octet ne voit pas une différence d'un ULP flottant. Si l'auteur veut une preuve sur la valeur flottante elle-même, il faut une cible de rendu flottante : à demander, hors de ce plan. | T1.2 |
| O3 | Exécution sous DirectX (profil Windows) : le shader compile, mais ADR-0291 n'a vérifié son exécution que sur DesktopGL ; même limite ici. | T1.2 |

## Hors périmètre

- Les modèles statiques (`StaticMeshRendererComponent`, `MaterialPropertyBlock`) : même besoin possible, chantier à part.
- La sérialisation des deux propriétés et leur édition dans l'éditeur : propriétés d'exécution seulement (D1).
- La teinte des techniques d'ombre, de profondeur de scène, de normales et de débogage (`skinEffect.fx:617-618`, `:675-676`, `:696`, `:731`), et une teinte par primitive ou par os.
- Un changement de l'ADR-0291 : sa teinte de couleur finale, son mode de mélange et son opacité restent tels quels, y compris son mélange en espace du pipeline.
- Une teinte qui modifierait l'alpha, la couverture, le mélange, la profondeur ou les ombres (D7).
- La couleur `DiffuseColor` de `LitDiffuseMaterial` : elle multiplie l'éclairage, pas la modulation, et la teinte de base ne la remplace pas.
- Le détail de l'effet du tonemapping, de l'exposition et de l'éclairage sur la couleur finale en `LinearHdr` : la teinte de base agit sur l'albédo d'affichage, rien de plus.
- Le dessin immédiat de `RiggedModel` : aucune teinte de base par composant (D8).
