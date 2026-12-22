# Plan agent IA — Dissolution à bord lumineux d'un modèle à squelette

Plan d'un chantier moteur qui ajoute aux modèles à squelette un effet de **dissolution** (« dissolve ») : le corps disparaît par morceaux, selon un bruit comparé à un seuil qui avance dans le temps, avec un **bord lumineux** paramétrable à la limite. L'effet est joué par un élément `bound_meshes` d'un `.vfx` ([ADR-0324](../decisions/0324-visual-effect-assets.md)) sur une entité cible, pendant un temps donné, et s'édite dans l'éditeur d'effets.

Demande du coordinateur du 2026-12-22, d'après la réponse de l'auteur du même jour, citée mot pour mot : « Un plan moteur générique pour un effet « dissolve » sur un modèle à squelette, avec un bord lumineux paramétrable, éditable dans un .vfx. » Un projet hôte veut s'en servir comme option de disparition d'un personnage, à côté d'une lueur additive qu'il obtient déjà avec les pistes existantes. Une maquette du rendu visé, faite hors moteur par un post-traitement d'images, a été lue : le corps se ronge par plaques irrégulières, un liseré rouge orangé lumineux borde les parties restantes, et la part rongée croît régulièrement jusqu'à la disparition complète. ADR réservée : **ADR-0359**.

**État : proposé, à approuver.** Aucune ligne de code n'est écrite avant l'approbation et l'ordre de lancement de l'auteur.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer :

- dans `skinEffect.fx`, une **dissolution par pixel** des techniques éclairées (Blinn-Phong et PBR, skinning linéaire et quaternions duaux) : un bruit 3D fixé au corps est comparé à une quantité de dissolution ; sous le seuil le pixel est rejeté (`clip`), dans une bande au-dessus du seuil il prend la couleur du bord ; les passes de profondeur (ombre, pré-passe de profondeur de scène, passe de la couche la plus proche d'ADR-0316) rejettent les mêmes pixels ;
- sur `SkinnedMeshComponent`, des **valeurs d'exécution** (quantité, couleur et largeur du bord, taille du bruit, graine), non sérialisées, comme les teintes d'ADR-0295 et d'ADR-0296, transportées au renderer et capturées avec la pose pour le dessin au temps de rendu (ADR-0351) ;
- dans le `.vfx`, trois **pistes** de `bound_meshes` (`dissolve_amount`, `dissolve_edge_color`, `dissolve_edge_width`) et une clé d'élément (`dissolve_noise_cells`), remises à leur valeur à la fin de l'élément sauf `keep_at_end` ;
- l'**éditeur** : pistes et clé dans l'inspecteur et la timeline, aperçu en direct, annulation ;
- les **tests** (composant, format, validation, runtime, allocation nulle, GPU), un **échantillon** catalogué et une **démo**, la **documentation**, l'**ADR-0359** et la **recette de l'auteur sur captures**.

Ce qui n'est pas livré est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` local `a065f1ec1`)

Lu dans le worktree `chantier/model-dissolve`, créé depuis `a065f1ec1`. Aucune modification préexistante dans l'arbre de travail.

### Rejet par pixel (discard, alpha-test) : il existe, sans seuil animé ni bruit

- `skinEffect.fx` coupe déjà des pixels avec `clip` : le test alpha hérité `ApplySkinnedAlphaTest` sur `AlphaCutoff` (`CasaEngine/Content/Shaders/skinEffect.fx:215-222`) et la couverture `MASK` de `ComputeSkinnedCoverage` (`skinEffect.fx:224-250`, `clip(sourceAlpha - SkinnedSourceCoverage.z)` et `clip(overrideAlpha - SkinnedOverrideCoverage.z)`).
- Les techniques de profondeur passent par la même fonction : l'ombre (`PixelShaderRiggedModelShadowDepth`, `skinEffect.fx:619-624`) et la pré-passe de profondeur de scène d'ADR-0116 (`PixelShaderRiggedModelSceneDepth`, `skinEffect.fx:681-683`). La passe de profondeur de la couche la plus proche (ADR-0316) reprend la technique de la passe de couleur (`SkinnedMeshRendererComponent.cs`, `DrawRiggedMesh`, branche `depthOnly`).
- Aucune technique n'a de bruit, de seuil animé par composant ni de bande de bord. Les seules constantes par composant sont la teinte finale (`SkinnedTintColor`, `SkinnedTintAmount`, `skinEffect.fx:172-173`, ADR-0295), la teinte de base (`SkinnedBaseTintColor`, `SkinnedBaseTintAmount`, `:177-178`, ADR-0296), et la couverture qui porte l'opacité et le mélange (`SkinnedSourceCoverage`, `SkinnedOverrideCoverage`, `:166-167`).
- Interpolateurs de `VsOutputSkinnedQuad` : `Color0`, `TEXCOORD0` à `TEXCOORD2` (`skinEffect.fx:311-318`) ; `VsShadowDepthOutput` et `VsSceneDepthOutput` en ont trois (`:320-326`, `:641-647`). Textures déclarées aux registres 0, 1, 3, 4, 5 et 6 (`skinEffect.fx:17-22`).
- La position d'entrée du vertex shader est la position de liaison du sommet, avant les os (`ApplyBoneTransforms`) : l'unique fournisseur de pose ne remplace pas le tampon de sommets (`RiggedModelPoseProvider.GetVertexBufferOverride` rend `null`, `CasaEngine/Framework/Rendering/Models/RiggedModelPoseProvider.cs:21-27`). Un bruit lu à cette position suit donc le corps quand il s'anime.
- Aucun `Texture3D` n'est utilisé dans le moteur (`rg Texture3D CasaEngine` : aucun résultat).

### Valeurs par composant : le chemin existe et sert de modèle

- `SkinnedMeshComponent` porte des valeurs d'exécution non sérialisées et cachées de la grille : `TintColor` (`SkinnedMeshComponent.cs:131`), `BaseTintColor` et `BaseTintAmount` (bornage et NaN à 0, `:145-175`), `Opacity`, `BlendOverride`, `BlendLayering` (`:213`).
- Elles voyagent dans `SkinnedMaterialValues` (`CasaEngine/Framework/Rendering/Models/SkinnedMaterialValues.cs:10-18`), lues par `LogicMaterialValues` (`SkinnedMeshComponent.cs:190-191`) ou, sur une horloge de rendu, capturées avec la pose (`SkinnedMeshComponent.cs:622-625`, `SkinnedMeshRenderPose.TryGetDrawnMaterialValues`, ADR-0351). La coupe d'un placement (ADR-0352, ADR-0355) coupe ces mêmes valeurs.
- Le transport passe par une chaîne de surcharges de `SkinnedMeshRendererComponent.AddMesh` qui grandit à chaque ADR : 7, 8, 12, 14 et 15 arguments publics, puis 16 et plus en interne (`SkinnedMeshRendererComponent.cs:72-160`). Les constantes sont remises au neutre par `ResetTint` (`:582-588`), appelée à la fin du `Flush` et au vidage de la file transparente.
- Un test GPU de la teinte de base existe et servira de modèle : `CasaEngine.Tests/Rendering/SkinnedMeshBaseTintGpuTests.cs`.

### Effet de projet `.fx` comme matériau d'un modèle à squelette : un chemin partiel existe, non prouvé

- Un matériau peut nommer un shader asset : `MaterialBase.ShaderAssetId` (`CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:53`), écrit `shader_asset_id` dans un matériau (`MaterialAssetJsonSerializer.cs:23`, `:62`). Il l'emporte même pour un dessin à squelette (`EffectiveShaderResolver.Resolve`, `CasaEngine/Framework/Rendering/Shaders/EffectiveShaderResolver.cs:79-82`), et `ShaderManager` acquiert l'`Effect` par son asset (`ShaderManager.cs:58-61`), qui peut être un `.fx` de projet (ADR-0297).
- Mais : le matériau d'un `SkinnedMeshComponent` est un `LitDiffuseMaterial` d'exécution, non sérialisé (`SkinnedMeshComponent.cs:111-116`) ; la technique est choisie par `material.SelectTechnique`, qui nomme les techniques de son propre shader (`LitDiffuseMaterial.cs:121-126`) ; un shader de projet devrait redéclarer le skinning (`Bones[128]`, `BonesDualQuaternion[256]`), la couverture, l'éclairage et tous les noms de paramètres que le renderer pose ; aucun mécanisme de paramètres par instance n'existe pour les modèles à squelette (ADR-0295, contexte : `MaterialPropertyBlock` ne sert qu'aux modèles statiques). Les tests trouvés de `ShaderAssetId` (`EffectiveShaderResolverTests`, `MaterialCompilerTests`, `MaterialAssetJsonSerializerTests`) ne dessinent pas de modèle à squelette.

### Pistes `.vfx` : six propriétés pour `bound_meshes`, l'éditeur suit la table

- `VisualEffectProperty` : `Scale`, `Color`, `Opacity`, `TintColor`, `TintAmount`, `Blend`, `Layering`, `Visible` (`CasaEngine/Framework/Effects/VisualEffectElements.cs:23-48`). `IsAllowed` refuse `Scale` et `Color` à `bound_meshes` (`:133-144`). Les genres de piste sont `Number`, `Vector3`, `Color`, `Boolean`, `Enum` (`EffectTrack.cs`).
- `ApplyBound` écrit les valeurs à chaque pas (`VisualEffectRuntime.cs:1337-1393`) ; `ActivateBound` les enregistre (`:1115-1128`) et `RestoreBound` les remet (`:1478-1512`), sauf `keep_at_end`.
- L'éditeur propose les pistes en parcourant l'énumération filtrée par `IsAllowed` (`CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs:190-215`), avec une valeur initiale par propriété (`:505-512`) ; il édite les clés par genre (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:1919-1970`) et les clés d'élément par `ElementProperty` (`:1504-1509`).
- Le format est versionné : le sérialiseur écrit la plus petite version qui couvre les clés employées (`VisualEffectAssetJsonSerializer.cs:28-46`) ; la v5 est celle de `trail`. Le plan `effect-mesh-motion-tasks.md` (branche `chantier/effect-mesh-motion`, non fusionnée) prévoit les v6 et v7.
- Échantillon existant : `Projects/SkinnedAnimationSample/Effects/SoldierFade.vfx` ; démo : `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, qui choisit ses échantillons par variables d'environnement (`:78-89`).

## Équivalent moderne

Les moteurs courants font cet effet dans le **matériau** de l'objet, pas en post-traitement : un bruit lu sur la surface, un seuil qui rejette les pixels, un bord émissif.

- **Unity (Shader Graph).** Le bloc *Alpha Clip Threshold* du master stack rejette le pixel dont l'alpha est sous le seuil, avec Alpha Clipping activé ([HDRP, Lit Master Stack reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/lit-master-stack-reference.html) ; [URP, Canvas Shader Graph](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@16.0/manual/canvas-shader.html)), avec une variante de seuil pour les ombres. Le nœud *Simple Noise* donne un bruit de valeur dans [0, 1] ([Simple Noise node](https://docs.unity3d.com/Packages/com.unity.shadergraph@14.0/manual/Simple-Noise-Node.html)) et le nœud *Step* compare une valeur à un seuil ([Step node](https://docs.unity3d.com/Packages/com.unity.shadergraph@14.0/manual/Step-Node.html)), ce qui sert à isoler la bande du bord envoyée dans *Emission*. L'assemblage « bruit → alpha, quantité → seuil, Step → émission » est la composition usuelle de ces blocs documentés ; aucune page officielle consultée ne le décrit en un seul exemple.
- **Unreal.** Un matériau en mode *Masked* a une entrée *Opacity Mask* sans transparence partielle, coupée à *Opacity Mask Clip Value* ([Material Inputs](https://dev.epicgames.com/documentation/en-us/unreal-engine/material-inputs-in-unreal-engine)). *Dither Opacity Mask* et la fonction *DitherTemporalAA* adoucissent le bord avec l'anticrénelage temporel ([Material Properties](https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-material-properties) ; [Stylized Rendering Materials, 4.27](https://dev.epicgames.com/documentation/en-us/unreal-engine/stylized-rendering-materials?application_version=4.27)). L'usage d'un nœud de bruit dans le masque n'a pas été vérifié dans une page officielle.
- **Godot.** Une fonction `fragment` peut faire `discard` ; la documentation prévient que `discard` coûte et rend la pré-passe de profondeur moins efficace ([Shading language](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/shading_language.html)). `ALPHA_SCISSOR_THRESHOLD` rejette sous un seuil d'alpha et `EMISSION` accepte des valeurs au-delà de 1 pour le HDR ([Spatial shaders](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html)).

**Choix pour CasaEngine.** Le même modèle : un seuil animé sur un bruit fixé au corps, un rejet par pixel dans toutes les passes qui dessinent la surface, un bord émissif ; les valeurs sont des pistes d'un asset `.vfx` éditable, pas des constantes du jeu. Écart assumé, et pourquoi : le shader des modèles à squelette est intégré au moteur et le reste (option A ci-dessous) ; un graphe de shader ou un matériau de projet complet pour un modèle à squelette n'existe pas encore et ferait un autre chantier (option B). Le bord est dur (pas de tramage temporel) : CasaEngine n'a pas de TAA.

## Options

### A. Dissolution intégrée au shader des modèles à squelette (recommandée)

Des constantes dans `skinEffect.fx`, posées par composant comme les teintes d'ADR-0295 et d'ADR-0296 ; des pistes `bound_meshes` qui animent les valeurs du composant.

- Pour : petit, suit trois précédents acceptés (même transport, même remise au neutre, même capture au temps de rendu) ; marche dans tous les modes de mélange et dans le chemin opaque, qui garde ses ombres et sa profondeur ; aucun format de matériau ne change ; l'éditeur d'effets en hérite presque sans code.
- Contre : un effet de plus dans le shader intégré (coût par pixel quand il est actif, voir P3) ; d'autres effets de surface demanderaient chacun leur constante.

### B. Effet de projet `.fx` comme matériau d'un modèle à squelette, branché par le `.vfx`

Un matériau dont `shader_asset_id` nomme un `.fx` de projet, et une piste `.vfx` générique « paramètre de shader ».

- Pour : ouvert à tout effet de surface écrit par le projet.
- Contre : le chemin existe à moitié et n'est pas prouvé sur un modèle à squelette (voir l'état vérifié) ; il faudrait un matériau sérialisé pour `SkinnedMeshComponent`, des paramètres par instance, une sélection de technique pour un shader de projet, et chaque `.fx` recopierait le skinning, la couverture et l'éclairage ; une piste de paramètre nommé par une chaîne est moins éditable qu'une piste typée. C'est un chantier d'architecture du rendu, bien plus grand que le besoin.

### C. Masque en espace écran, en post-traitement

Comme la maquette : une passe plein écran qui ronge l'image de l'entité.

- Contre : demande une cible par entité ; le bruit glisse quand la caméra bouge ; ni ombre ni profondeur ne suivent. Rejetée.

**Recommandation : A.** B reste possible plus tard sans casser A.

## Format proposé (option A)

### Loi du shader

Pour chaque pixel des techniques éclairées et des techniques de profondeur, quand la quantité `a` est > 0 :

- `p = position de liaison × S + décalage(graine)`, où `S` vaut `dissolve_noise_cells` divisé par la plus grande dimension de la boîte de liaison du modèle (P2) ;
- `n = bruit(p)` dans [0, 1), bruit de valeur 3D calculé dans le shader (P1) ;
- `a ≥ 1` : le pixel est rejeté ; sinon `n < a` : rejeté ; `a ≤ n < a + w` : le pixel prend la couleur du bord ; sinon il est inchangé.

Le bord (P4) **remplace** la couleur finale par `DecodeColor(couleur du bord)` après la teinte finale d'ADR-0295 et avant la prémultiplication ; il n'est ni éclairé ni teinté ; sa couverture est celle de la surface (l'opacité s'y applique). Les passes de profondeur ne font que le rejet. À `a = 0` la sortie est celle d'avant, à l'octet : la branche n'est pas prise.

Constantes ajoutées à `skinEffect.fx`, sans registre imposé, hors de la garde `HasParameter` du chemin de couverture : `SkinnedDissolveAmount` (`float`), `SkinnedDissolveEdgeColor` (`float3`), `SkinnedDissolveEdgeWidth` (`float`), `SkinnedDissolveNoise` (`float4` : échelle, décalage xyz). Un interpolateur `float3` de position de liaison est ajouté aux trois structures de sortie (P3).

### API d'exécution

`SkinnedMeshComponent` reçoit, non sérialisées, cachées de la grille, copiées par le constructeur de copie :

| Propriété | Défaut | Bornes |
|---|---|---|
| `float DissolveAmount` | 0 | [0, 1], NaN → 0 |
| `Vector3 DissolveEdgeColor` | (1, 1, 1) | composantes ≥ 0, sans borne haute, non fini → 0 (règle d'ADR-0296) |
| `float DissolveEdgeWidth` | 0 | [0, 1], NaN → 0 |
| `float DissolveNoiseCells` | 8 (P2) | > 0 ; une valeur ≤ 0 ou non finie est refusée par une exception à l'affectation (usage développeur invalide) |
| `uint DissolveSeed` | 0 | — |

Transport (P5) : un `readonly struct SkinnedDissolve` public regroupe ces cinq valeurs ; une seule nouvelle surcharge publique de `AddMesh` le prend en dernier argument ; les surcharges existantes passent `SkinnedDissolve.None`. `SkinnedMaterialValues` le porte, donc la capture au temps de rendu et la coupe de placement le suivent. `ResetTint` (ou une méthode voisine appelée aux mêmes endroits) remet la quantité à 0. Le dessin immédiat `RiggedModel.Draw` remet `SkinnedDissolveAmount` à 0.

### `.vfx`

```json
{
    "type": "bound_meshes",
    "target": "$actor",
    "dissolve_noise_cells": 8,
    "tracks": {
        "dissolve_amount": { "interpolation": "linear", "keys": [ { "t": 0, "v": 0 }, { "t": 0.9333, "v": 1 } ] },
        "dissolve_edge_color": { "keys": [ { "t": 0, "v": [1, 0.43, 0.2] } ] },
        "dissolve_edge_width": { "keys": [ { "t": 0, "v": 0.09 } ] }
    }
}
```

- `dissolve_amount` (`Number`, [0, 1]), `dissolve_edge_color` (`Color`, composantes ≥ 0, au-delà de 1 admis), `dissolve_edge_width` (`Number`, [0, 1]) : permises sur `bound_meshes` seulement. `scale_by`, `min`, `max` s'appliquent comme aux autres pistes.
- `dissolve_noise_cells` : clé d'élément de `bound_meshes`, nombre > 0, écrite seulement si elle diffère de 8.
- Graine : celle de l'instance de l'effet plus l'indice de l'élément, comme les particules (ADR-0324 P9, P11) ; une même graine donne la même dissolution.
- Enregistrées au début de l'élément et remises à la fin, sauf `keep_at_end`, comme les autres valeurs de `bound_meshes`. Les pistes de dissolution ne posent pas de mélange implicite (ADR-0338 inchangée).
- Version : une nouvelle version du format, la prochaine libre au moment de T1.3 (P6), écrite seulement par un fichier qui emploie une de ces clés ; les fichiers existants sont relus et réécrits à l'octet près.

Aucun format de matériau ni de modèle ne change.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Besoin de l'auteur du 2026-12-22, cité dans l'introduction : un effet générique de dissolution sur un modèle à squelette, avec un bord lumineux paramétrable, éditable dans un `.vfx`. |
| D2 | ADR réservée : **ADR-0359**. Branche `chantier/model-dissolve` depuis `main` local `a065f1ec1`. |
| D3 | Le moteur reste générique : aucun fichier, commit ni message de ce chantier ne nomme le projet hôte ni ses données. |
| D4 | La recette de l'auteur se fait sur captures. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/model-dissolve`**, créée depuis `main` (`a065f1ec1`). Ne jamais committer sur `main`. Si `main` a avancé au lancement, demander la base à l'auteur.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché (`dotnet build CasaEngine.MonoGame.sln` et, dès que l'éditeur est touché, `dotnet build CasaEngine.Editor.MonoGame.sln`) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` dès qu'une tâche touche du code testé. Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans `ApplyBound`, `Draw` et le transport ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- Avant chaque commit, relire `git show <sha>` : aucun nom du projet hôte ni de ses données (D3).

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, nouveaux compris ; les tests d'allocation nulle passent en suite complète.
- `skinEffect.fx` compile sans erreur pour `OPENGL` (`ps_3_0`) et pour `DirectX_11` (budget d'instructions, de constantes et d'interpolateurs).
- `bash Tools/check-docs.sh --strict` : sans erreur.
- Démo `EffectAssetDemo` avec la variable de l'échantillon de dissolution : le soldat se ronge par plaques avec un bord orangé en mode opaque, alpha et additif, puis disparaît ; l'aperçu de l'éditeur montre la même chose.

---

## Phase 0 — Décision

### ⏳ T0.1 — ADR-0359

- Objectif : enregistrer la décision (option A, loi du shader, API, format, points ouverts tranchés) avant le code.
- Fichiers : `docs/decisions/0359-skinned-meshes-dissolve-with-a-glowing-edge.md`, `docs/decisions/README.md`.
- Étapes :
  1. Écrire l'ADR avec le skill `adr` et le modèle `docs/decisions/template.md`, statut `Proposed`, sources officielles de la ligne « Équivalent moderne », options rejetées (B, C) et leurs raisons.
  2. Lier ADR-0295, ADR-0296, ADR-0316, ADR-0324, ADR-0338 et ADR-0351 en « See also » sans les réécrire.
- Validation : `bash Tools/check-docs.sh --strict`.
- Commit : `docs(decisions): record skinned mesh dissolve with a glowing edge`

## Phase 1 — Moteur, format, éditeur

### ⏳ T1.1 — Shader : bruit, rejet et bord

- Objectif : la loi du shader dans `skinEffect.fx`, neutre à l'octet quand la quantité est nulle.
- Fichiers : `CasaEngine/Content/Shaders/skinEffect.fx` ; `ShaderParameterNames` (constantes de nom) ; tests GPU sous `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Ajouter l'interpolateur de position de liaison (`TEXCOORD3`) à `VsOutputSkinnedQuad`, `VsShadowDepthOutput` et `VsSceneDepthOutput`, rempli par les six vertex shaders de couleur et de profondeur (`skinEffect.fx:444`, `:502`, `:587`, `:603`, `:649`, `:665`) ; le vertex shader de débogage (`:715`), qui partage `VsOutputSkinnedQuad`, le remplit aussi.
  2. Écrire le bruit de valeur 3D (P1) : hachage des huit coins du réseau sans `sin`, interpolation trilinéaire lissée, une octave par défaut (P3).
  3. Écrire `ApplySkinnedDissolve` (rejet, bande du bord) et l'appeler dans les deux pixel shaders éclairés (après la teinte finale, avant la prémultiplication) et dans les deux pixel shaders de profondeur (rejet seul). Les techniques de normales et de débogage ne changent pas.
  4. Vérifier la boîte de liaison (P2) : `SkinnedMeshBounds.Build` lit déjà les sommets du modèle (`RiggedModel.cs:1051`) ; si aucune boîte de liaison du modèle entier n'est calculable au chargement sans allocation par image, passer en ⚠️.
  5. Compiler pour `OPENGL` et `DirectX_11`.
- Validation : tests GPU sur le modèle de `SkinnedMeshBaseTintGpuTests` : à `a = 0`, pixels identiques à une référence d'avant le changement ; à `a = 1`, aucun pixel du modèle ; à `a = 0,5`, part de pixels rejetés dans une tolérance écrite dans le test ; bande du bord de la couleur exacte en `Legacy` ; l'ombre et la pré-passe de profondeur rejettent les mêmes pixels.
- Commit : `feat(rendering): dissolve skinned meshes against a body-fixed noise with an edge band`

### ⏳ T1.2 — Composant, transport et valeurs dessinées

- Objectif : l'API d'exécution et son transport jusqu'au shader, au temps de rendu compris.
- Fichiers : `SkinnedMeshComponent.cs`, `SkinnedMaterialValues.cs`, `SkinnedMeshRendererComponent.cs`, `SkinnedMeshRenderPose.cs`, `RiggedModel.cs` (dessin immédiat), nouveau `SkinnedDissolve.cs` ; tests sous `CasaEngine.Tests/Animation/` et `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Ajouter `SkinnedDissolve` et les cinq propriétés (bornes du tableau ci-dessus), copiées par le constructeur de copie.
  2. Ajouter la surcharge publique de `AddMesh` ; les surcharges existantes passent `SkinnedDissolve.None`.
  3. Porter la valeur dans `SkinnedMaterialValues` ; poser les constantes pour chaque maillage dessiné, neutres comprises ; remise au neutre aux mêmes endroits que `ResetTint`.
- Validation : tests du composant (bornes, NaN, copie) ; test de la capture au temps de rendu sur le modèle de `SkinnedMaterialRenderClockTests` ; test d'allocation nulle du dessin (`AllocationWindow`).
- Commit : `feat(rendering): carry per-component dissolve values to the skinned renderer`

### ⏳ T1.3 — Format `.vfx` et validation

- Objectif : les trois pistes et la clé d'élément, lues, validées et écrites de façon additive.
- Fichiers : `VisualEffectElements.cs` (`VisualEffectProperty`, noms, genres, `IsAllowed`, élément `bound_meshes`), `VisualEffectAsset.cs` (version), `VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs` ; tests sous `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Ajouter `DissolveAmount`, `DissolveEdgeColor`, `DissolveEdgeWidth` **à la fin** de l'énumération (les valeurs existantes ne bougent pas) et `DissolveNoiseCells` à `VisualEffectBoundMeshesElement`.
  2. Version : la prochaine libre (P6), exigée par les nouvelles clés, avec le message du chemin de la clé comme pour `trail`.
  3. Bornes refusées par le validateur avec le chemin de la clé.
- Validation : aller-retour d'un fichier avec dissolution ; les `.vfx` existants des tests et des échantillons sont relus et réécrits à l'octet ; refus sur `mesh`, `particles` et `trail` ; refus des valeurs hors bornes.
- Commit : `feat(effects): add dissolve tracks to bound mesh elements`

### ⏳ T1.4 — Runtime des effets

- Objectif : `ApplyBound` pose les valeurs à chaque pas, `ActivateBound` les enregistre, `RestoreBound` les remet.
- Fichiers : `VisualEffectRuntime.cs` ; tests sous `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Pistes et multiplicateurs dans `ElementState`, tableaux d'enregistrement créés au jeu de l'effet (ADR-0324 P12).
  2. Graine de l'élément et `dissolve_noise_cells` posées à l'activation.
  3. Valeur au pas exacte sur une horloge du jeu (`EvaluateAtStep`), et au temps de rendu par la capture de T1.2.
- Validation : valeurs au pas k égales aux clés ; remise à la fin et à l'arrêt ; `keep_at_end` ; deux jeux de même graine donnent les mêmes valeurs ; test d'allocation nulle de `ApplyBound` en suite complète.
- Commit : `feat(effects): play dissolve tracks on bound skinned meshes`

### ⏳ T1.5 — Éditeur

- Objectif : éditer et prévisualiser la dissolution dans l'éditeur d'effets.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs` (valeurs initiales), `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (clé `Bound dissolve noise cells`), timeline si elle filtre les propriétés ; tests sous `CasaEngine.Tests/Editor/` et `CasaEngine.Tests/EditorServices/Effects/`.
- Étapes :
  1. Valeurs initiales : quantité 0, couleur du bord (1 ; 0,43 ; 0,2), largeur 0,09.
  2. Vérifier que l'éditeur de couleur des clés admet une composante au-delà de 1 ; sinon, P7.
  3. Ajout, modification, annulation et rétablissement d'une piste ; enregistrement et réouverture.
- Validation : tests de l'inspecteur et de l'édition ; capture de l'aperçu sur l'entité d'aperçu, quantité à 0,5.
- Commit : `feat(editor): edit and preview dissolve tracks of visual effects`

### ⏳ T1.6 — Échantillon, démo et documentation

- Objectif : un exemple catalogué et la documentation.
- Fichiers : `Projects/SkinnedAnimationSample/Effects/SoldierDissolve.vfx` et son catalogue, `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (variable `CASAENGINE_VFX_DISSOLVE_SAMPLE`), `docs/engine/visual-effects.md`, `docs/engine/skinned-mesh-animation.md` (si elle décrit les teintes), `docs/engine/demos-check-notes.md`.
- Étapes :
  1. L'échantillon joue trois variantes sur le soldat : opaque, `alpha` à opacité 0,6, `additive` en `nearest_layer`, chacune avec bord orangé, quantité de 0 à 1 en 14 pas à 15 pas par seconde.
  2. Documenter la loi, les pistes, la clé, les limites (P2, P3, P4) et l'usage.
- Validation : démo lancée une fois ; `bash Tools/check-docs.sh --strict`.
- Commit : `docs(effects): document and sample skinned mesh dissolve`

### ⏳ T1.7 — Recette sur captures

- Objectif : faire valider l'aspect par l'auteur.
- Étapes :
  1. Planche de captures de la démo : quantités 0 ; 0,25 ; 0,5 ; 0,75 ; 1, pour les trois variantes, plus une capture de l'aperçu de l'éditeur et un GIF.
  2. Mesures écrites sous la planche : part des pixels du modèle restants à chaque quantité, couleur relevée dans la bande.
  3. Remettre la planche à l'auteur ; la tâche reste 🧪 jusqu'à sa réponse, citée mot pour mot dans ce plan.
- Validation : réponse de l'auteur.
- Commit : `docs(tasks): record the model dissolve recipe`

### ⏳ T1.8 — Vérification indépendante

- Objectif : une relecture du diff complet par un vérificateur qui n'a pas écrit le code (rôle `verifier`, modèle opus), avant la fusion.
- Validation : verdict écrit dans ce plan ; réserves appliquées ou portées en points ouverts.
- Commit : `docs(tasks): record the model dissolve verification`

---

## Points ouverts

Chacun a une recommandation, prise par défaut si l'auteur approuve le plan sans la changer.

| Réf | Sujet | Recommandation | Tâche |
|---|---|---|---|
| P1 | Source du bruit : (a) bruit de valeur 3D calculé dans le shader sur la position de liaison ; (b) texture 3D de bruit générée par le moteur ; (c) texture de bruit du projet lue aux UV. | **(a)** : aucune ressource ni registre de texture, fixé au corps, indépendant des UV. (b) n'a aucun précédent (`Texture3D` absent du moteur). (c) dépend du dépliage : des UV d'atlas ou superposés font des coutures et des motifs répétés ; elle reste une option additive plus tard (clé `dissolve_noise_texture`). | T1.1 |
| P2 | Taille du bruit : en cellules sur la plus grande dimension de la boîte de liaison du modèle, ou en unités du modèle. | **Cellules sur la plus grande dimension**, défaut 8 : la même valeur donne le même grain quelle que soit l'échelle du modèle. Limite : un modèle fait de maillages dans des espaces de sommets différents aura un bruit discontinu entre eux. | T1.1, T1.3 |
| P3 | Une ou deux octaves de bruit ; coût de `ps_3_0`. | **Une octave**, ajout d'une seconde seulement si la recette la demande et si le budget `ps_3_0` tient. La branche n'est prise que si la quantité est > 0 : coût nul sur les modèles non dissous. | T1.1 |
| P4 | Bord : remplace la couleur, ou s'ajoute (émission). | **Remplace**, non éclairé, après la teinte finale : le bord garde sa couleur quels que soient l'éclairage et la teinte du corps, comme la maquette ; en mode `additive` il s'ajoute de toute façon au décor. L'ajout pourra devenir une option (`dissolve_edge_mode`). | T1.1 |
| P5 | Transport : un struct `SkinnedDissolve` dans une surcharge, ou cinq arguments de plus. | **Struct** : la chaîne de `AddMesh` a déjà cinq surcharges publiques ; un struct arrête sa croissance pour cet effet sans casser les signatures existantes. | T1.2 |
| P6 | Numéro de version du `.vfx` : d'autres chantiers non fusionnés prévoient les v6 et v7. | **La prochaine version libre sur `main` au moment de T1.3**, demandée au coordinateur avant d'écrire la constante ; renumérotée à la fusion si un autre chantier passe avant. | T1.3 |
| P7 | Couleur du bord au-delà de 1 (HDR) si l'éditeur de couleur borne à 1. | **Admettre au-delà de 1 dans le format et le runtime** ; si l'éditeur de couleur borne, ajouter la saisie numérique des trois composantes pour cette piste seulement, sans changer l'éditeur de couleur commun. | T1.5 |
| P8 | Ombre et pré-passe de profondeur : rejeter les mêmes pixels ou non. | **Les mêmes pixels** : une ombre ou une profondeur qui resterait entière contredirait l'image. Unity a un seuil d'ombre distinct ; il n'est pas proposé tant qu'aucun besoin ne le demande. | T1.1 |
| P9 | Cibles de morphose : la position de liaison lue est celle du tampon de sommets, avant ou après morphose selon le chemin des morph targets. | **La lire telle que le vertex shader la reçoit** et noter la limite ; un modèle à morphose est hors du besoin. À vérifier en T1.1 ; si la morphose change la position d'entrée par image, le noter dans l'ADR. | T1.1 |
| P10 | Part rongée en fonction de la quantité : un bruit de valeur ne se répartit pas uniformément, la part rongée n'est pas linéaire en `a`. | **Garder la loi simple** et mesurer la courbe en T1.7 ; l'auteur règle la forme par les clés et l'interpolation de la piste. Une égalisation dans le shader n'est ajoutée que si la recette l'exige. | T1.7 |

## Hors périmètre

- Dissolution des modèles statiques (éléments `mesh`) et des rubans (`trail`) : additive plus tard sur la même loi.
- Option B (effet de projet comme matériau d'un modèle à squelette) et piste générique de paramètre de shader.
- Texture de bruit du projet, bruit lu aux UV, bord doux ou tramé, bord additif, seuil d'ombre distinct.
- Sérialisation des valeurs de dissolution dans un monde ou une entité, et leur édition dans la grille d'une entité.
- Action de cutscene dédiée : la dissolution passe par `PlayEffect` et le `.vfx`.
- Tout réglage propre au projet hôte : ses `.vfx` et ses valeurs restent de son côté.
