# Plan agent IA — Dissolution à bord lumineux d'un modèle à squelette

Plan d'un chantier moteur qui ajoute aux modèles à squelette un effet de **dissolution** (« dissolve ») : le corps disparaît par morceaux, selon un bruit comparé à un seuil qui avance dans le temps, avec un **bord lumineux** paramétrable à la limite. L'effet est joué par un élément `bound_meshes` d'un `.vfx` ([ADR-0351](../decisions/0351-visual-effect-assets.md)) sur une entité cible, pendant un temps donné, et s'édite dans l'éditeur d'effets.

Demande du coordinateur du 2026-12-22, d'après la réponse de l'auteur du même jour, citée mot pour mot : « Un plan moteur générique pour un effet « dissolve » sur un modèle à squelette, avec un bord lumineux paramétrable, éditable dans un .vfx. » Un projet hôte veut s'en servir comme option de disparition d'un personnage, à côté d'une lueur additive qu'il obtient déjà avec les pistes existantes. Une maquette du rendu visé, faite hors moteur par un post-traitement d'images, a été lue : le corps se ronge par plaques irrégulières, un liseré rouge orangé lumineux borde les parties restantes, et la part rongée croît régulièrement jusqu'à la disparition complète. ADR réservée : **ADR-0386**.

**État : approuvé le 2026-12-22** par le coordinateur, sur délégation de l'auteur, après la vérification indépendante du plan (APPROVE avec réserves R1 à R7, appliquées dans ce fichier). Les points ouverts P1 à P10 sont pris à leur recommandation ; P6 est tranché par le coordinateur (`.vfx` v8).

**Lancé le 2026-12-22** sur l'ordre de l'auteur, transmis par le coordinateur et cité mot pour mot : « Oui, lance — Les réserves sont appliquées, puis le code commence. La recette se fera sur captures. Ensuite, le jeu ajoute C comme option de mort. » `main` n'a pas avancé : il est toujours à `a065f1ec1`.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Livrer :

- dans `skinEffect.fx`, une **dissolution par pixel** des techniques éclairées (Blinn-Phong et PBR, skinning linéaire et quaternions duaux) : un bruit 3D fixé au corps est comparé à une quantité de dissolution ; sous le seuil le pixel est rejeté (`clip`), dans une bande au-dessus du seuil il prend la couleur du bord ; les passes de profondeur (ombre, pré-passe de profondeur de scène, passe de la couche la plus proche d'ADR-0316) rejettent les mêmes pixels ;
- sur `SkinnedMeshComponent`, des **valeurs d'exécution** (quantité, couleur et largeur du bord, taille du bruit, graine), non sérialisées, comme les teintes d'ADR-0295 et d'ADR-0296, transportées au renderer et capturées avec la pose pour le dessin au temps de rendu (ADR-0378) ;
- dans le `.vfx`, trois **pistes** de `bound_meshes` (`dissolve_amount`, `dissolve_edge_color`, `dissolve_edge_width`) et une clé d'élément (`dissolve_noise_cells`), remises à leur valeur à la fin de l'élément sauf `keep_at_end` ;
- l'**éditeur** : pistes et clé dans l'inspecteur et la timeline, aperçu en direct, annulation ;
- les **tests** (composant, format, validation, runtime, allocation nulle, GPU), un **échantillon** catalogué et une **démo**, la **documentation**, l'**ADR-0386** et la **recette de l'auteur sur captures**.

Ce qui n'est pas livré est dans « Hors périmètre ».

## État vérifié du dépôt (2026-12-22, `main` local `a065f1ec1`)

Lu dans le worktree `chantier/model-dissolve`, créé depuis `a065f1ec1`. Aucune modification préexistante dans l'arbre de travail.

### Rejet par pixel (discard, alpha-test) : il existe, sans seuil animé ni bruit

- `skinEffect.fx` coupe déjà des pixels avec `clip` : le test alpha hérité `ApplySkinnedAlphaTest` sur `AlphaCutoff` (`CasaEngine/Content/Shaders/skinEffect.fx:215-222`) et la couverture `MASK` de `ComputeSkinnedCoverage` (`skinEffect.fx:224-250`, `clip(sourceAlpha - SkinnedSourceCoverage.z)` et `clip(overrideAlpha - SkinnedOverrideCoverage.z)`).
- Les techniques de profondeur passent par la même fonction : l'ombre (`PixelShaderRiggedModelShadowDepth`, `skinEffect.fx:619-624`) et la pré-passe de profondeur de scène d'ADR-0116 (`PixelShaderRiggedModelSceneDepth`, `skinEffect.fx:681-683`). La passe de profondeur de la couche la plus proche (ADR-0316) reprend la technique de la passe de couleur (`DrawNearestLayerDepth`, `SkinnedMeshRendererComponent.cs:818-846`, qui appelle `DrawRiggedMesh` avec `depthOnly`).
- Côté C#, quatre chemins de dessin de `SkinnedMeshRendererComponent` posent leurs paramètres : la couleur (`DrawRiggedMesh`, `:923`), la couche la plus proche (`DrawNearestLayerDepth`, `:818`), l'ombre (`DrawShadowCasters` `:590` → `DrawRiggedModelShadowCasters` `:882` → `DrawRiggedMeshShadowCaster` `:1164`, technique posée sur le shader intégré `_shader`, `:1195`) et la pré-passe de profondeur (`DrawSceneDepth` `:654` → `DrawSceneDepthMesh` `:729`, `:743`, technique `:775`). L'ombre et la pré-passe de profondeur passent toujours par `skinEffect.fx`, quel que soit le matériau.
- En mode mélangé, le corps ne projette déjà aucune ombre : `DrawRiggedModelShadowCasters` saute les primitives dont la couverture est `IsBlend` (`:892-899`).
- Aucune technique n'a de bruit, de seuil animé par composant ni de bande de bord. Les seules constantes par composant sont la teinte finale (`SkinnedTintColor`, `SkinnedTintAmount`, `skinEffect.fx:172-173`, ADR-0295), la teinte de base (`SkinnedBaseTintColor`, `SkinnedBaseTintAmount`, `:177-178`, ADR-0296), et la couverture qui porte l'opacité et le mélange (`SkinnedSourceCoverage`, `SkinnedOverrideCoverage`, `:166-167`).
- Interpolateurs de `VsOutputSkinnedQuad` : `Color0`, `TEXCOORD0` à `TEXCOORD2` (`skinEffect.fx:311-318`) ; `VsShadowDepthOutput` et `VsSceneDepthOutput` en ont trois (`:320-326`, `:641-647`). Textures déclarées aux registres 0, 1, 3, 4, 5 et 6 (`skinEffect.fx:17-22`).
- La position d'entrée du vertex shader est la position de liaison du sommet, avant les os (`ApplyBoneTransforms`). Un bruit lu à cette position suit le corps quand il s'anime. Deux fournisseurs de tampon existent :
  - `RiggedModelPoseProvider.GetVertexBufferOverride` rend `null` (`CasaEngine/Framework/Rendering/Models/RiggedModelPoseProvider.cs:21-27`) : le tampon du modèle, position de liaison pure ;
  - `SkinnedMeshAnimationRuntime.GetVertexBufferOverride` (`CasaEngine/Framework/Animations/SkinnedMeshAnimationRuntime.cs:151-180`), auquel `SkinnedMeshRenderPose` délègue (`SkinnedMeshRenderPose.cs:195-197`), rend un tampon morphosé quand des cibles de morphose sont actives (`MorphVertexApplicator.Apply`). La position d'entrée est alors la position de liaison **après morphose** : le bruit glisse sur les parties qu'une morphose déplace (limite connue, P9).
- Aucun `Texture3D` n'est utilisé dans le moteur (`rg Texture3D CasaEngine` : aucun résultat).

### Valeurs par composant : le chemin existe et sert de modèle

- `SkinnedMeshComponent` porte des valeurs d'exécution non sérialisées et cachées de la grille : `TintColor` (`SkinnedMeshComponent.cs:131`), `BaseTintColor` et `BaseTintAmount` (bornage et NaN à 0, `:145-175`), `Opacity`, `BlendOverride`, `BlendLayering` (`:213`).
- Elles voyagent dans `SkinnedMaterialValues` (`CasaEngine/Framework/Rendering/Models/SkinnedMaterialValues.cs:10-18`), lues par `LogicMaterialValues` (`SkinnedMeshComponent.cs:190-191`) ou, sur une horloge de rendu, capturées avec la pose (`SkinnedMeshComponent.cs:622-625`, `SkinnedMeshRenderPose.TryGetDrawnMaterialValues`, ADR-0378). La coupe d'un placement (ADR-0379, ADR-0382) coupe ces mêmes valeurs.
- Le transport passe par une chaîne de surcharges de `SkinnedMeshRendererComponent.AddMesh` qui grandit à chaque ADR : 7, 8, 12, 14 et 15 arguments publics, puis 16 et plus en interne (`SkinnedMeshRendererComponent.cs:72-160`). Les constantes sont remises au neutre par `ResetTint` (`:582-588`), appelée à la fin du `Flush` et au vidage de la file transparente.
- Un test GPU de la teinte de base existe et servira de modèle : `CasaEngine.Tests/Rendering/SkinnedMeshBaseTintGpuTests.cs`.

### Effet de projet `.fx` comme matériau d'un modèle à squelette : un chemin partiel existe, non prouvé

- Un matériau peut nommer un shader asset : `MaterialBase.ShaderAssetId` (`CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:53`), écrit `shader_asset_id` dans un matériau (`MaterialAssetJsonSerializer.cs:23`, `:62`). Il l'emporte même pour un dessin à squelette (`EffectiveShaderResolver.Resolve`, `CasaEngine/Framework/Rendering/Shaders/EffectiveShaderResolver.cs:79-82`), et `ShaderManager` acquiert l'`Effect` par son asset (`ShaderManager.cs:58-61`), qui peut être un `.fx` de projet (ADR-0297).
- Mais : le matériau d'un `SkinnedMeshComponent` est un `LitDiffuseMaterial` d'exécution, non sérialisé (`SkinnedMeshComponent.cs:111-116`) ; la technique est choisie par `material.SelectTechnique`, qui nomme les techniques de son propre shader (`LitDiffuseMaterial.cs:121-126`) ; un shader de projet devrait redéclarer le skinning (`Bones[128]`, `BonesDualQuaternion[256]`), la couverture, l'éclairage et tous les noms de paramètres que le renderer pose ; aucun mécanisme de paramètres par instance n'existe pour les modèles à squelette (ADR-0295, contexte : `MaterialPropertyBlock` ne sert qu'aux modèles statiques). Les tests trouvés de `ShaderAssetId` (`EffectiveShaderResolverTests`, `MaterialCompilerTests`, `MaterialAssetJsonSerializerTests`) ne dessinent pas de modèle à squelette.

### Pistes `.vfx` : six propriétés pour `bound_meshes`, l'éditeur suit la table

- `VisualEffectProperty` : `Scale`, `Color`, `Opacity`, `TintColor`, `TintAmount`, `Blend`, `Layering`, `Visible` (`CasaEngine/Framework/Effects/VisualEffectElements.cs:23-48`). `IsAllowed` refuse `Scale` et `Color` à `bound_meshes` (`:133-144`). Les genres de piste sont `Number`, `Vector3`, `Color`, `Boolean`, `Enum` (`EffectTrack.cs`).
- `ApplyBound` écrit les valeurs à chaque pas (`VisualEffectRuntime.cs:1337-1393`) ; `ActivateBound` les enregistre (`:1115-1128`) et `RestoreBound` les remet (`:1478-1512`), sauf `keep_at_end`.
- L'éditeur propose les pistes en parcourant l'énumération filtrée par `IsAllowed` (`CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs:190-215`), avec une valeur initiale par propriété (`:505-512`) ; il édite les clés par genre (`CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs:1919-1970`) et les clés d'élément par `ElementProperty` (`:1504-1509`).
- Le format est versionné : `Save` écrit la plus petite version qui couvre les clés employées, par écrasements successifs (`VisualEffectAssetJsonSerializer.cs:28-46`) ; les numéros sont des constantes de `VisualEffectAsset.cs:14-19` (`CurrentVersion = 5`, `TrailVersion = 5`). Le plan `effect-mesh-motion-tasks.md` (branche `chantier/effect-mesh-motion`, non fusionnée) prend les v6 et v7.
- Les `switch` sur `VisualEffectProperty` qui lèvent une exception pour une valeur inconnue : `GetName` et `GetFixedKind` (`VisualEffectElements.cs`), `GetDefaultValue` (`VisualEffectAssetEditing.cs:501-514`) et la construction des pistes d'un élément (`VisualEffectRuntime.cs:392-420`).
- Échantillon existant : `Projects/SkinnedAnimationSample/Effects/SoldierFade.vfx` ; démo : `CasaEngine.Demos/Demos/EffectAssetDemo.cs`, qui choisit ses échantillons par variables d'environnement (`:78-89`).

## Équivalent moderne

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. (Règle de l'auteur du 2026-12-22, transmise par le coordinateur.)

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
- Contre : le chemin existe à moitié et n'est pas prouvé sur un modèle à squelette (voir l'état vérifié) ; il faudrait un matériau sérialisé pour `SkinnedMeshComponent`, des paramètres par instance, une sélection de technique pour un shader de projet, et chaque `.fx` recopierait le skinning, la couverture et l'éclairage ; une piste de paramètre nommé par une chaîne est moins éditable qu'une piste typée. Surtout, **l'ombre et la pré-passe de profondeur ne passent pas par le shader du matériau** : elles posent leur technique sur le `skinEffect.fx` intégré (`DrawRiggedMeshShadowCaster`, `:1195` ; `DrawSceneDepthMesh`, `:775`). Avec B, un corps rongé garderait une ombre et une profondeur entières, sauf à refaire ces deux chemins, ce qui contredit P8. C'est un chantier d'architecture du rendu, bien plus grand que le besoin.
- Variante écartée : étendre `MaterialPropertyBlock` aux modèles à squelette. Ce n'est qu'un autre transport : le code du shader reste à écrire dans `skinEffect.fx`, et ADR-0295 et ADR-0296 ont déjà choisi le transport par composant.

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

Le bord (P4) **remplace** la couleur finale par `DecodeColor(couleur du bord)` après la teinte finale d'ADR-0295 et avant la prémultiplication ; il n'est ni éclairé ni teinté ; sa couverture est celle de la surface (l'opacité s'y applique). Les passes de profondeur ne font que le rejet. Le test de la quantité porte l'attribut `[branch]` (aucun shader du moteur ne l'emploie aujourd'hui) : à `a = 0` la branche n'est pas prise et la sortie est celle d'avant, à l'octet.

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
- Graine : celle de l'instance de l'effet plus l'indice de l'élément, comme les particules (ADR-0351 P9, P11) ; une même graine donne la même dissolution.
- Enregistrées au début de l'élément et remises à la fin, sauf `keep_at_end`, comme les autres valeurs de `bound_meshes`. Les pistes de dissolution ne posent pas de mélange implicite (ADR-0365 inchangée).
- Version : **v8** (P6), écrite seulement par un fichier qui emploie une de ces clés, et posée **en dernier** dans `Save` puisque c'est la plus haute ; les fichiers existants sont relus et réécrits à l'octet près.

Aucun format de matériau ni de modèle ne change.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Besoin de l'auteur du 2026-12-22, cité dans l'introduction : un effet générique de dissolution sur un modèle à squelette, avec un bord lumineux paramétrable, éditable dans un `.vfx`. |
| D2 | ADR réservée : **ADR-0386**. Branche `chantier/model-dissolve` depuis `main` local `a065f1ec1`. |
| D3 | Le moteur reste générique : aucun fichier, commit ni message de ce chantier ne nomme le projet hôte ni ses données. |
| D4 | La recette de l'auteur se fait sur captures. |
| D5 | Plan approuvé le 2026-12-22 par le coordinateur, sur délégation de l'auteur, après APPROVE avec réserves (R1 à R7 appliquées) : P1 à P10 pris à leur recommandation, `.vfx` en v8 (P6). Lancement ordonné par l'auteur le 2026-12-22 (citation dans l'en-tête). |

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
- `python -I Tools/check_docs.py --strict` : sans erreur.
- Démo `EffectAssetDemo` avec la variable de l'échantillon de dissolution : le soldat se ronge par plaques avec un bord orangé en mode opaque, alpha et additif, puis disparaît ; l'aperçu de l'éditeur montre la même chose.

---

## Phase 0 — Décision

### ✅ T0.1 — ADR-0386

- Objectif : enregistrer la décision (option A, loi du shader, API, format, points ouverts tranchés) avant le code.
- Fichiers : `docs/decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md`, `docs/decisions/README.md`.
- Étapes :
  1. Écrire l'ADR avec le skill `adr` et le modèle `docs/decisions/template.md`, statut `Proposed`, sources officielles de la ligne « Équivalent moderne », options rejetées (B, C, variante `MaterialPropertyBlock`) et leurs raisons, dont l'argument de l'ombre et de la profondeur pour B. Limites écrites : morphose (P9), pas d'ombre en mode mélangé (P8), bruit discontinu entre maillages d'espaces différents (P2), version v8 renumérotable à la fusion (P6).
  2. Lier ADR-0295, ADR-0296, ADR-0316, ADR-0351, ADR-0365 et ADR-0378 en « See also » sans les réécrire.
- Validation : `bash Tools/check-docs.sh --strict`.
- Fait le 2026-12-22 : ADR-0386 `Proposed`, ajoutée à l'index. `bash Tools/check-docs.sh --strict`, lancé par PowerShell sous Git Bash : 0 violation (1 266 s).
- Commit : `docs(decisions): record skinned mesh dissolve with a glowing edge`

## Phase 1 — Moteur, format, éditeur

### ✅ T1.1 — Shader : bruit, rejet et bord

- Objectif : la loi du shader dans `skinEffect.fx`, neutre à l'octet quand la quantité est nulle.
- Fichiers : `CasaEngine/Content/Shaders/skinEffect.fx` ; `ShaderParameterNames` (constantes de nom) ; tests GPU sous `CasaEngine.Tests/Rendering/`.
- Étapes :
  1. Ajouter l'interpolateur de position de liaison (`TEXCOORD3`) à `VsOutputSkinnedQuad`, `VsShadowDepthOutput` et `VsSceneDepthOutput`, rempli par les six vertex shaders de couleur et de profondeur (`skinEffect.fx:444`, `:502`, `:587`, `:603`, `:649`, `:665`) ; le vertex shader de débogage (`:715`), qui partage `VsOutputSkinnedQuad`, le remplit aussi.
  2. Écrire le bruit de valeur 3D (P1) : hachage des huit coins du réseau sans `sin`, interpolation trilinéaire lissée, une octave par défaut (P3).
  3. Écrire `ApplySkinnedDissolve` (rejet, bande du bord), le test de la quantité sous `[branch]`, et l'appeler dans les deux pixel shaders éclairés (après la teinte finale, avant la prémultiplication) et dans les deux pixel shaders de profondeur (rejet seul). Les techniques de normales et de débogage ne changent pas.
  4. Boîte de liaison (P2) : `SkinnedMeshBounds.Build` (`RiggedModel.cs:1051`) ne donne que des boîtes par articulation ; calculer une fois, au premier dessin d'un modèle à squelette, la boîte du modèle entier depuis `mesh.Vertices`. Si ce n'est pas possible sans allocation par image, passer en ⚠️.
  5. Compiler pour `OPENGL` et `DirectX_11`, et lire la sortie compilée : le test de la quantité doit rester une vraie branche.
  6. Si le budget `ps_3_0` (instructions, constantes, interpolateurs) ne tient pas, en particulier pour les pixel shaders PBR, la tâche passe en ⚠️ avec les chiffres du compilateur : le bruit n'est ni réduit ni simplifié sans accord.
- Validation : tests GPU sur le modèle de `SkinnedMeshBaseTintGpuTests` : à `a = 0`, pixels identiques à une référence d'avant le changement ; à `a = 1`, aucun pixel du modèle ; à `a = 0,5`, part de pixels rejetés dans une tolérance écrite dans le test ; bande du bord de la couleur exacte en `Legacy` ; l'ombre et la pré-passe de profondeur rejettent les mêmes pixels.
- Fait le 2026-12-22 :
  - Compilation lue avec `fxc` (`/Gec` pour `ps_5_0`), 0 avertissement. Instructions des pixel shaders, avant puis après : `ps_3_0` `RiggedModelDraw` 1668 → 1771, `RiggedModelDrawPbr` 2179 → 2281, ombre 56 → 144, profondeur de scène 39 → 127 ; `ps_5_0` 1590 → 1692, 1936 → 2038, 39 → 134, 34 → 129. Normales et débogage inchangés ; un emplacement de sortie de plus par vertex shader. Le budget `ps_3_0` tient.
  - Vraie branche dans la sortie compilée : `ps_3_0` `if_lt -c121.x, r1.w` … `texkill` … `endif` (`c121` = `SkinnedDissolveAmount`) ; `ps_5_0` `lt r0.w, l(0), cb0[102].x` puis `if_nz r0.w` … `discard_nz` (`cb0[102]` = décalage 1632 = `SkinnedDissolveAmount`).
  - Boîte de liaison : `RiggedModel.GetBindLargestDimension()` la calcule une fois, au premier dessin d'un modèle à squelette (dissous ou non, `SkinnedMeshRendererComponent.cs:756`, `:1153`, `:1255`) et non au chargement, sur les sommets de tous les maillages, puis la garde tant que le tableau des maillages ne change pas ; aucune allocation.
  - Tests : `SkinnedMeshDissolveShaderGpuTests` (à `a = 0`, empreintes figées avec le shader d'avant pour les quatre techniques en LB et DQ, lumière linéaire et d'affichage ; à `a = 1`, aucun pixel ; part rejetée croissante ; à `a = 0,5`, part dans ]0,3 ; 0,7[ ; bande du bord de la couleur du bord après décodage ; bande étroite qui borde le corps gardé ; ombre et profondeur de scène qui rejettent exactement les pixels de la couleur) et `RiggedModelBindDimensionTests`. Lot filtré : 215 réussis.
  - `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. Suite complète `CasaEngine.Tests` : 13 877 réussis, 1 échec, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available`, borne de durée de 5 ms déjà relevée comme instable (`alloc-test-stability-tasks.md`, 4 suites sur 20), sans rapport avec ce changement.
- Commit : `feat(rendering): dissolve skinned meshes against a body-fixed noise with an edge band`

### ✅ T1.2 — Composant, transport et valeurs dessinées

- Objectif : l'API d'exécution et son transport jusqu'au shader, au temps de rendu compris.
- Fichiers : `SkinnedMeshComponent.cs`, `SkinnedMaterialValues.cs`, `SkinnedMeshRendererComponent.cs`, `SkinnedMeshRenderPose.cs`, `RiggedModel.cs` (dessin immédiat), nouveau `SkinnedDissolve.cs` ; tests sous `CasaEngine.Tests/Animation/` et `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Ajouter `SkinnedDissolve` et les cinq propriétés (bornes du tableau ci-dessus), copiées par le constructeur de copie.
  2. Ajouter la surcharge publique de `AddMesh` ; les surcharges existantes passent `SkinnedDissolve.None`.
  3. Porter la valeur dans `SkinnedMaterialValues` et dans les informations de file du renderer.
  4. Poser les constantes, neutres comprises, dans **les quatre chemins de dessin**, dont les signatures privées reçoivent le struct : `DrawRiggedMesh` (`:923`, couleur) ; `DrawNearestLayerDepth` (`:818`, couche la plus proche) ; `DrawRiggedModelShadowCasters` (`:882`) et `DrawRiggedMeshShadowCaster` (`:1164`), ombre ; `DrawSceneDepth` (`:654`) et `DrawSceneDepthMesh` (`:729`, `:743`), pré-passe de profondeur. La loi de P8 ne tient que si les quatre reçoivent la valeur.
  5. Remise au neutre aux mêmes endroits que `ResetTint`.
- Validation : tests du composant (bornes, NaN, copie) ; test GPU d'un corps dissous en mode opaque : ombre et pré-passe de profondeur rongées comme la couleur ; test de la capture au temps de rendu sur le modèle de `SkinnedMaterialRenderClockTests` ; test d'allocation nulle du dessin (`AllocationWindow`).
- Fait le 2026-12-22 :
  - `SkinnedDissolve` (struct public, `None`, bornes du tableau, `NoiseCells` refusé hors d'un nombre fini au-dessus de 0), cinq propriétés de `SkinnedMeshComponent` copiées par le constructeur de copie, surcharge publique de `AddMesh` à seize arguments, valeur portée par `SkinnedMaterialValues` et `SkinnedMeshInfo`, constantes posées dans les quatre chemins (couleur, couche la plus proche, ombre, pré-passe de profondeur) et remises au neutre avec `ResetTint` et par le dessin immédiat de `RiggedModel`. `SkinnedMeshRenderPose.cs` n'avait pas à changer : la capture au temps de rendu passe par `SkinnedMaterialValues`.
  - Deux tests existants appellent la surcharge interne complète de `AddMesh` (`BackgroundMeshGpuTests`, `GridCompositingGpuTests`) : ils passent `SkinnedDissolve.None`.
  - Allocation : le dessin de ce test, avec l'ombre et une cible de profondeur de scène, alloue sans dissolution 40 octets par image dans les ombres et 128 dans le vidage, et exactement les mêmes octets avec une dissolution ; la soumission n'alloue rien. Le test vérifie donc que la dissolution n'ajoute aucun octet sur chaque chemin, et une soumission à zéro. La cause de ces octets, présents à quantité nulle, n'est pas cherchée ici (hors tâche) ; les tests d'allocation existants du renderer ne mesurent ni l'ombre ni la pré-passe.
  - Tests : `SkinnedMeshDissolveGpuTests` (surcharge neutre, rien de dessiné à `a = 1` sur tous les chemins, part et couleur du bord à `a = 0,5`, graine, ombre et profondeur de scène rongées comme la couleur, neutre après vidage, pas de fuite entre composants, dessin immédiat non dissous, allocation), `SkinnedMeshComponentDissolveTests`, `SkinnedMaterialRenderClockTests` (capture au pas). Lot filtré : 152 réussis.
  - `dotnet build` des deux solutions : 0 erreur. Suite complète : 13 906 réussis, 1 échec, `AllocationWindowGuardTests` sur une fenêtre ouverte par une lecture directe dans le nouveau test, corrigée puis vérifiée (garde et tests GPU de la dissolution : 11 réussis).
- Commit : `feat(rendering): carry per-component dissolve values to the skinned renderer`

### ✅ T1.3 — Format `.vfx` et validation

- Objectif : les trois pistes et la clé d'élément, lues, validées et écrites de façon additive.
- Fichiers : `VisualEffectElements.cs` (`VisualEffectProperty`, noms, genres, `IsAllowed`, élément `bound_meshes`), `VisualEffectAsset.cs` (version), `VisualEffectAssetJsonSerializer.cs`, `VisualEffectValidator.cs` ; tests sous `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Ajouter `DissolveAmount`, `DissolveEdgeColor`, `DissolveEdgeWidth` **à la fin** de l'énumération (les valeurs existantes ne bougent pas) et `DissolveNoiseCells` à `VisualEffectBoundMeshesElement`.
  2. Étendre les `switch` sur `VisualEffectProperty` : `GetName`, `GetFixedKind`, `IsAllowed` (`VisualEffectElements.cs`).
  3. Version **v8** (P6) : une seule constante `DissolveVersion = 8` dans `VisualEffectAsset.cs`, `CurrentVersion` porté à 8, exigée par les nouvelles clés avec le message du chemin de la clé comme pour `trail`, posée en dernier dans `Save`. Le lecteur accepte les versions 6 et 7 sans clé nouvelle tant que `effect-mesh-motion` n'est pas fusionné (P6).
  4. Bornes refusées par le validateur avec le chemin de la clé.
- Validation : aller-retour d'un fichier avec dissolution, écrit en version 8 ; les `.vfx` existants des tests et des échantillons sont relus et réécrits à l'octet ; refus sur `mesh`, `particles` et `trail` ; refus des valeurs hors bornes.
- Fait le 2026-12-22 :
  - `DissolveAmount`, `DissolveEdgeColor`, `DissolveEdgeWidth` en fin d'énumération (8, 9, 10 ; `Visible` reste 7), `VisualEffectProperties.IsDissolve`, `dissolve_noise_cells` sur `bound_meshes` (écrit seulement s'il diffère de 8). `DissolveVersion = 8`, `CurrentVersion = 8`, posée en dernier dans `Save` ; sous une version plus ancienne, chaque clé nouvelle est refusée à son chemin (« requires visual effect version 8. ») ; les versions 6 et 7 sans clé nouvelle sont lues. Bornes refusées par le validateur avec le chemin de la clé : quantité et largeur hors de [0, 1], composante négative ou non finie de la couleur du bord, taille du bruit non finie ou pas au-dessus de 0, `dissolve_noise_cells` hors d'un `bound_meshes`.
  - Écart de répartition : `GetDefaultValue` de `VisualEffectAssetEditing` (étape 1 de T1.5) est étendu ici, car l'éditeur propose les pistes que `IsAllowed` admet et lèverait une exception sans valeur initiale : quantité 0, bord (1 ; 0,43 ; 0,2), largeur 0,09.
  - Tests : `VisualEffectDissolveFormatTests` (24 cas : énumération, aller-retour en v8 à l'octet, sérialiseur de l'éditeur, version minimale, refus sous v1, v5, v7, lecture des v6 et v7, refus sur `mesh`, `particles`, `trail`, bornes) ; `VisualEffectTrailFormatTests` passe de « plus récent que 5 » à « plus récent que 8 ». Les `.vfx` des projets sont relus et réécrits à l'octet (test existant). Tests des effets et de l'éditeur d'effets : 449 réussis.
  - `dotnet build` des deux solutions : 0 erreur.
- Commit : `feat(effects): add dissolve tracks to bound mesh elements`

### ✅ T1.4 — Runtime des effets

- Objectif : `ApplyBound` pose les valeurs à chaque pas, `ActivateBound` les enregistre, `RestoreBound` les remet.
- Fichiers : `VisualEffectRuntime.cs` ; tests sous `CasaEngine.Tests/Effects/`.
- Étapes :
  1. Étendre le `switch` de construction des pistes (`VisualEffectRuntime.cs:392-420`) ; pistes et multiplicateurs dans `ElementState`, tableaux d'enregistrement créés au jeu de l'effet (ADR-0351 P12).
  2. Graine de l'élément et `dissolve_noise_cells` posées à l'activation.
  3. Valeur au pas exacte sur une horloge du jeu (`EvaluateAtStep`), et au temps de rendu par la capture de T1.2.
- Validation : valeurs au pas k égales aux clés ; remise à la fin et à l'arrêt ; `keep_at_end` ; deux jeux de même graine donnent les mêmes valeurs ; test d'allocation nulle de `ApplyBound` en suite complète.
- Fait le 2026-12-22 :
  - Pistes et multiplicateurs `dissolve_*` dans `ElementState`, tableau `SavedDissolve` créé au jeu de l'effet avec les autres. À l'activation, chaque maillage enregistre sa dissolution ; si l'élément a une piste de dissolution, il reçoit `dissolve_noise_cells` de l'élément et la graine `graine de l'instance + index de l'élément`, comme les particules. `ApplyBound` pose la quantité, la couleur et la largeur au pas ; `RestoreBound` remet les cinq valeurs, sauf `keep_at_end`. Un élément sans piste de dissolution ne touche pas à la dissolution du maillage, même avec une taille de bruit.
  - Tests : `VisualEffectRuntimeDissolveTests` (partie de `VisualEffectRuntimeTests` : valeurs au pas k égales aux clés, remise à la fin et à l'arrêt, `keep_at_end`, même graine mêmes valeurs et graine décalée par l'index, élément sans piste, `scale_by` borné par le composant, allocation nulle de `ApplyBound`). Tests des effets : 324 réussis.
  - `dotnet build` des deux solutions : 0 erreur. Suite complète : 13 938 réussis, 1 échec, `VideoSpriteComponentGpuTests.InitializeWithWorld_WhenTheFirstPictureCannotBeDecoded_ThrowsDisposesThePlayer_AndReleasesTheHold`, déjà relevé comme instable (`alloc-test-stability-tasks.md`), sans rapport ; le test d'allocation de `ApplyBound` passe en suite complète.
- Commit : `feat(effects): play dissolve tracks on bound skinned meshes`

### ✅ T1.5 — Éditeur

- Objectif : éditer et prévisualiser la dissolution dans l'éditeur d'effets.
- Fichiers : `CasaEngine.EditorServices/Effects/VisualEffectAssetEditing.cs` (valeurs initiales), `CasaEngine.Editor/Controls/VisualEffectAssetInspectorPanel.cs` (clé `Bound dissolve noise cells`), timeline si elle filtre les propriétés ; tests sous `CasaEngine.Tests/Editor/` et `CasaEngine.Tests/EditorServices/Effects/`.
- Étapes :
  1. Étendre `GetDefaultValue` (`VisualEffectAssetEditing.cs:501-514`) : quantité 0, couleur du bord (1 ; 0,43 ; 0,2), largeur 0,09.
  2. Vérifier que l'éditeur de couleur des clés admet une composante au-delà de 1 ; sinon, P7.
  3. Ajout, modification, annulation et rétablissement d'une piste ; enregistrement et réouverture.
- Validation : tests de l'inspecteur et de l'édition ; capture de l'aperçu sur l'entité d'aperçu, quantité à 0,5.
- Fait le 2026-12-22, sauf la capture de l'aperçu :
  - Étape 1 faite en T1.3 (valeurs initiales de `GetDefaultValue`).
  - Étape 2 : le sélecteur de couleur de l'inspecteur borne à 1 (`ColorPickerConstraints.AllowHdr` vaut `false` par défaut, `MGUI/MGUI.Core/UI/Color/ColorPickerConstraints.cs:6,15`, et `InspectorColorEditor` ne le change pas). P7 s'applique : la clé de la piste `dissolve_edge_color`, et elle seule, a en plus une ligne `Color (r, g, b)` de trois nombres (0 à 64, pas 0,05) ; l'éditeur de couleur commun ne change pas.
  - Ligne `Dissolve noise cells` dans la liaison de `bound_meshes` (0,5 à 256, pas 0,5), par l'historique.
  - Tests : `VisualEffectDissolveInspectorTests` (taille du bruit éditée, annulée, rétablie ; trois pistes ajoutées, clé éditée, annulation et rétablissement de l'ajout et de l'édition ; bord au-delà de 1 saisi en nombres, ligne absente des autres pistes de couleur ; enregistrement en v8 et réouverture). Tests de l'inspecteur d'effets et de l'édition : 129 réussis.
  - `dotnet build` des deux solutions : 0 erreur.
  - Capture de l'aperçu faite le 2026-12-22 avec l'échantillon de T1.6 (`D:/development/r7-runs/model-dissolve-20261222/editor/caps/`) : entité d'aperçu `SoldierHierarchy`, **Restart** puis sept **Step**, pas 7, quantité 0,5, bord orangé ; ligne `Color (r, g, b)` visible sur la clé du bord.
- Commit : `feat(editor): edit and preview dissolve tracks of visual effects`

### ✅ T1.6 — Échantillon, démo et documentation

- Objectif : un exemple catalogué et la documentation.
- Fichiers : `Projects/SkinnedAnimationSample/Effects/SoldierDissolve.vfx` et son catalogue, `CasaEngine.Demos/Demos/EffectAssetDemo.cs` (variable `CASAENGINE_VFX_DISSOLVE_SAMPLE`), `docs/engine/visual-effects.md`, `docs/engine/skinned-mesh-animation.md` (si elle décrit les teintes), `docs/engine/demos-check-notes.md`.
- Étapes :
  1. L'échantillon joue trois variantes sur le soldat : opaque, `alpha` à opacité 0,6, `additive` en `nearest_layer`, chacune avec bord orangé, quantité de 0 à 1 en 14 pas à 15 pas par seconde.
  2. Documenter la loi, les pistes, la clé, l'usage et les limites : bruit discontinu entre maillages (P2), une octave (P3), bord qui remplace (P4), version v8 (P6), pas d'ombre en mode mélangé (P8), glissement sous morphose (P9).
- Validation : démo lancée une fois ; `bash Tools/check-docs.sh --strict`.
- Fait le 2026-12-22 :
  - `SoldierDissolve.vfx` (v8, 1,4 s, `bound_meshes` sur `$actor` en `Rig/Soldier`, `keep_at_end`, quantité linéaire de 0 à 1 entre 0 et 0,9333 s, bord (1 ; 0,45 ; 0,15), largeur 0,08) et son entrée au catalogue ; relu et réécrit à l'octet près (`VisualEffectTrailFormatTests`), joué pas à pas dans l'aperçu (`VisualEffectPreviewOpeningGpuTests`).
  - Démo : `CASAENGINE_VFX_DISSOLVE_SAMPLE` joue l'effet sur trois copies de `SoldierHierarchy` (opaque à gauche, `alpha` 0,6 au centre, `additive` en `nearest_layer` à droite) ; `CASAENGINE_VFX_DISSOLVE_AMOUNT` tient les trois soldats à une quantité sans jouer l'effet. La caméra regarde vers +Z : +X est à gauche de l'écran, les positions sont choisies en conséquence.
  - Documentation : `visual-effects.md` (version 8, pistes, clé `dissolve_noise_cells`, section Dissolve, validation, tests, limites P2, P3, P4, P8, P9), `skinned-mesh-animation.md` (section Dissolve per component), `demos-check-notes.md` (Catalogued dissolve), `README.md` de l'échantillon.
  - Démo lancée : 20 captures (quantités tenues 0 ; 0,25 ; 0,5 ; 0,75 ; 1 et premier jeu arrêté aux pas 0 à 14), préparées pour T1.7 dans `D:/development/r7-runs/model-dissolve-20261222/` avec planche, GIF et mesures. La quantité 0,5 tenue et le pas 7 joué donnent la même image au pixel.
  - Validation : `dotnet build` des deux solutions, 0 erreur, aucun avertissement sur les fichiers touchés ; suite complète 13 944 réussis, 0 échec ; `bash Tools/check-docs.sh --strict --only` sur les quatre documents de `docs/` touchés, 0 violation (lancement complet arrêté au bout d'une heure, machine partagée).
  - Constat hors périmètre : aucune ombre de soldat n'est visible sur le sol de la démo, même à la quantité 0 ; la cause n'a pas été cherchée. L'ombre rongée reste prouvée par le test GPU de T1.2.
- Commit : `docs(effects): document and sample skinned mesh dissolve`

### ✅ T1.7 — Recette sur captures

- Objectif : faire valider l'aspect par l'auteur.
- Étapes :
  1. Planche de captures de la démo : quantités 0 ; 0,25 ; 0,5 ; 0,75 ; 1, pour les trois variantes, plus une capture de l'aperçu de l'éditeur et un GIF.
  2. Mesures écrites sous la planche : part des pixels du modèle restants à chaque quantité, couleur relevée dans la bande. La planche dit que les variantes `alpha` et `additive` ne projettent pas d'ombre, comme avant ce chantier (P8) ; seule la variante opaque montre l'ombre rongée.
  3. Remettre la planche à l'auteur ; la tâche reste 🧪 jusqu'à sa réponse, citée mot pour mot dans ce plan.
- Validation : réponse de l'auteur.
- Fait le 2026-12-22. L'auteur a vu les captures de `D:/development/r7-runs/model-dissolve-20261222/` et répondu : « OK, corrige les réserves, fusionne ». Constats acceptés tels quels :
  - La part rongée n'est pas linéaire en la quantité (100 / 87,8 / 42,9 / 6,5 / 0 % aux quantités 0 ; 0,25 ; 0,5 ; 0,75 ; 1) : acceptée, la forme de la courbe se règle par les clés de la piste (P10).
  - Dans un trou, l'intérieur du corps paraît creux (faces arrière non dessinées) : noté, non corrigé.
  - Aucune ombre au sol visible dans la démo : le rejet dans l'ombre est couvert par le test GPU (`TheShadowAndTheSceneDepth_OfAnOpaqueBody_AreEatenLikeItsColour`).
  - Réserves du vérificateur (T1.8) appliquées après la recette, un commit chacune : réserves 1 et 2 (deux tests, mutants R03 et R04 tués), réserve 3 (texte de l'ADR-0386 et de T1.1), réserve 4 (cinq avertissements retirés sans changement de comportement ; build des deux solutions 0 erreur, suite complète 13 946 réussis, 0 échec).
- Commit : `docs(tasks): record the model dissolve recipe`

### ✅ T1.8 — Vérification indépendante

- Objectif : une relecture du diff complet par un vérificateur qui n'a pas écrit le code (rôle `verifier`, modèle opus), avant la fusion.
- Validation : verdict écrit dans ce plan ; réserves appliquées ou portées en points ouverts.
- Fait le 2026-12-22 par un vérificateur indépendant (DISSOLVE-V), sur `a065f1ec1..ccd50f32e`. Preuves : `D:/development/r7-runs/model-dissolve-20261222/verify/` (README, captures, journaux, scripts). **Verdict : CONFIRMED avec réserves** (aucune bloquante pour la recette T1.7).
  - Conformité. Le code suit le plan, l'ADR-0386 et R1 à R7 : loi du shader (rejet, bande, `DecodeColor` après la teinte finale, avant la prémultiplication), interpolateur `TEXCOORD3` dans les trois sorties et les sept vertex shaders, rejet dans l'ombre et la pré-passe de profondeur, couche la plus proche par la technique de couleur ; `SkinnedDissolve` et cinq propriétés bornées, copiées, cachées de la grille (la propriété agrégée `Dissolve` n'a pas `[Browsable(false)]`, mais son type n'est pas admis par `EditorPropertyRules.IsSupportedType` : elle n'apparaît pas) ; constantes posées dans les quatre chemins et remises au neutre ; trois pistes et `dissolve_noise_cells` en v8, refus sous v8 et hors `bound_meshes`, bornes au validateur ; runtime (enregistrement, graine instance + index, remise sauf `keep_at_end`) ; éditeur (ligne `Dissolve noise cells`, ligne `Color (r, g, b)` de la seule clé du bord) ; échantillon, démo, documentation. `[branch]` vérifié par le vérificateur avec `fxc` (`ps_3_0`) : `if_lt` … `texkill` … `endif` sur `SkinnedDissolveAmount`, 1 771 instructions pour `RiggedModelDraw` et 144 pour l'ombre, comme noté en T1.1.
  - Compatibilité. Empreintes figées de `SkinnedMeshDissolveShaderGpuTests` relancées sur le shader de `a065f1ec1` (test copié dans un worktree de la base, noms de constantes en chaînes) : réussi, les empreintes sont bien celles d'avant. Démos sans dissolution capturées sur la base et la tête (traînées au pas 8, horloge de rendu au pas 5, quatre états de la teinte) : 0 pixel différent sur 1024 x 768 dans les six cas. Allocation : la sonde du vérificateur (banc du test d'allocation, surcharge sans dissolution) mesure sur la base comme sur la tête 0 o à la soumission, 40 o par image dans l'ombre et 128 o dans le vidage (256 o en couche la plus proche) : la base de 168 o par image préexiste, la dissolution n'ajoute rien.
  - Tests. Build des deux solutions : 0 erreur. Suite complète `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`, sans `--no-build` : 13 944 réussis, 0 échec. 26 mutants sur le code de la dissolution (shader, renderer, composant, struct, runtime, sérialiseur, validateur, inspecteur) : 24 tués, 2 survivants (réserves 1 et 2). check-docs : le portage Python de `Tools/check-docs.sh --strict` (`D:/development/r7-runs/camera-orbit-20261222/verify/check-docs/check_docs_port.py`, mêmes cinq contrôles) sur tout `docs/` : 779 fichiers, 2 320 liens, 0 violation ; le script bash n'a pas été relancé.
  - Captures du vérificateur : quantités 0 ; 0,25 ; 0,5 ; 0,75 ; 1 des trois variantes, jeu arrêté aux pas 0, 7 et 14 (pas 7 = quantité 0,5 tenue, 0 pixel différent), aperçu de l'éditeur aux pas 0, 4, 7, 11 et ligne `Color (r, g, b)`. Part du corps restante, mesurée : 100 ; 87,5 ; 42 ; 6 ; 0 %, identique pour les trois variantes (P10).
  - D-23 : `git show` de chacun des neuf commits filtré par le motif de la tâche : aucune occurrence. Règle moderne : rien ne la contredit (dissolution dans le matériau du moteur, comme le seuil d'alpha et l'émission de Unity, Unreal et Godot ; pistes typées d'un asset éditable ; rien de propre à une plateforme d'origine ; aucun contournement attendu du jeu).
  - Réserve 1 (test) : `VisualEffectRuntime.cs:1425`, la largeur du bord évaluée avec le multiplicateur de la quantité (`DissolveAmountMultiplier`) au lieu du sien passe tous les tests ; scénario : `scale_by` sur `dissolve_edge_width` seul, ou deux paramètres différents, et la largeur appliquée est fausse sans qu'un test échoue. Aucun test ne pose `scale_by` sur la largeur ni sur la couleur du bord.
  - Réserve 2 (test) : `VisualEffectRuntime.cs:1551`, la remise de la dissolution faite même sans piste de dissolution (`if (true)`) passe tous les tests ; scénario : un élément de teinte seule finit pendant qu'un autre élément ou le jeu a changé la dissolution, et la remise de l'élément de teinte écrase cette dissolution. Le test `ABoundElementWithoutADissolveTrack_LeavesTheDissolveOfTheMeshAlone` ne change pas la dissolution pendant le jeu, donc ne voit pas la remise.
  - Réserve 3 (documentation) : `docs/decisions/0386-skinned-meshes-dissolve-with-a-glowing-edge.md:30` dit la boîte de liaison « computed once when the model is loaded », et la note de T1.1 « au premier dessin dissous ». Le code la calcule au premier dessin de tout modèle à squelette, dissous ou non, sur n'importe quel chemin : `GetBindLargestDimension()` est évalué sans condition comme argument de `BindDissolve` (`SkinnedMeshRendererComponent.cs:756`, `:1153`, `:1255`). Coût unique en O(sommets) par modèle, sans allocation ; seul le texte est faux.
  - Réserve 4 (mineure) : cinq avertissements nouveaux du compilateur sur des lignes ajoutées, contrairement à « aucun avertissement sur les fichiers touchés » : CS8632 à `VisualEffectAssetJsonSerializer.cs:166` (`VisualEffectElement?` hors contexte `#nullable`, comme d'autres lignes du même fichier), CS8632 à `VisualEffectDissolveInspectorTests.cs:52`, `:145`, `:149`, CS0618 à `SkinnedMeshDissolveShaderGpuTests.cs:395`.
  - Pour la recette T1.7 (constats, pas des défauts) : la part rongée n'est pas linéaire (P10) ; dans un trou, l'intérieur du corps paraît creux, les faces arrière n'étant pas dessinées.
- Commit : `docs(tasks): record the model dissolve verification`

---

## Points ouverts

Chacun a une recommandation ; toutes sont retenues par l'approbation du 2026-12-22 (D5).

| Réf | Sujet | Recommandation | Tâche |
|---|---|---|---|
| P1 | Source du bruit : (a) bruit de valeur 3D calculé dans le shader sur la position de liaison ; (b) texture 3D de bruit générée par le moteur ; (c) texture de bruit du projet lue aux UV. | **(a)** : aucune ressource ni registre de texture, fixé au corps, indépendant des UV. (b) n'a aucun précédent (`Texture3D` absent du moteur). (c) dépend du dépliage : des UV d'atlas ou superposés font des coutures et des motifs répétés ; elle reste une option additive plus tard (clé `dissolve_noise_texture`). | T1.1 |
| P2 | Taille du bruit : en cellules sur la plus grande dimension de la boîte de liaison du modèle, ou en unités du modèle. | **Cellules sur la plus grande dimension**, défaut 8 : la même valeur donne le même grain quelle que soit l'échelle du modèle. Limite : un modèle fait de maillages dans des espaces de sommets différents aura un bruit discontinu entre eux. | T1.1, T1.3 |
| P3 | Une ou deux octaves de bruit ; coût de `ps_3_0`. | **Une octave**, ajout d'une seconde seulement si la recette la demande et si le budget `ps_3_0` tient. Le test de la quantité est sous `[branch]`, vérifié dans la sortie compilée : coût nul sur les modèles non dissous. Si `ps_3_0` ne suffit pas, T1.1 passe en ⚠️. | T1.1 |
| P4 | Bord : remplace la couleur, ou s'ajoute (émission). | **Remplace**, non éclairé, après la teinte finale : le bord garde sa couleur quels que soient l'éclairage et la teinte du corps, comme la maquette ; en mode `additive` il s'ajoute de toute façon au décor. L'ajout pourra devenir une option (`dissolve_edge_mode`). | T1.1 |
| P5 | Transport : un struct `SkinnedDissolve` dans une surcharge, ou cinq arguments de plus. | **Struct** : la chaîne de `AddMesh` a déjà cinq surcharges publiques ; un struct arrête sa croissance pour cet effet sans casser les signatures existantes. | T1.2 |
| P6 | Numéro de version du `.vfx` : `effect-mesh-motion` prend les v6 et v7. | **Tranché par le coordinateur le 2026-12-22 : v8.** Une renumérotation à la fusion touche : la constante `DissolveVersion` et `CurrentVersion` (`VisualEffectAsset.cs`) ; l'ordre dans `Save` ; les tests qui vérifient la version ; le `"version"` de `SoldierDissolve.vfx` ; `docs/engine/visual-effects.md` et ADR-0386. Si ce chantier est fusionné avant `effect-mesh-motion`, le coordinateur choisit à la fusion : garder v8 avec un trou v6-v7 que le lecteur accepte sans clé nouvelle, ou passer en v6. | T1.3 |
| P7 | Couleur du bord au-delà de 1 (HDR) si l'éditeur de couleur borne à 1. | **Admettre au-delà de 1 dans le format et le runtime** ; si l'éditeur de couleur borne, ajouter la saisie numérique des trois composantes pour cette piste seulement, sans changer l'éditeur de couleur commun. | T1.5 |
| P8 | Ombre et pré-passe de profondeur : rejeter les mêmes pixels ou non. | **Les mêmes pixels** : une ombre ou une profondeur qui resterait entière contredirait l'image. Unity a un seuil d'ombre distinct ; il n'est pas proposé tant qu'aucun besoin ne le demande. En mode mélangé (`alpha`, `additive`, `subtractive`), le corps ne projette déjà aucune ombre (`:892-899`) : la règle ne vaut alors que pour la pré-passe de profondeur et la couche la plus proche, et la recette n'attend pas d'ombre. | T1.1, T1.2 |
| P9 | Cibles de morphose : `SkinnedMeshAnimationRuntime` remplace le tampon de sommets par un tampon morphosé quand des morphs sont actives (`SkinnedMeshAnimationRuntime.cs:151-180`). | **Limite connue** : le bruit est lu sur la position que reçoit le vertex shader, donc après morphose ; il glisse sur les parties qu'une morphose déplace. Un modèle à morphose est hors du besoin. Écrite dans l'ADR-0386 et la documentation ; pas de position de liaison séparée dans ce chantier. | T0.1, T1.6 |
| P10 | Part rongée en fonction de la quantité : un bruit de valeur ne se répartit pas uniformément, la part rongée n'est pas linéaire en `a`. | **Garder la loi simple** et mesurer la courbe en T1.7 ; l'auteur règle la forme par les clés et l'interpolation de la piste. Une égalisation dans le shader n'est ajoutée que si la recette l'exige. | T1.7 |

## Hors périmètre

- Dissolution des modèles statiques (éléments `mesh`) et des rubans (`trail`) : additive plus tard sur la même loi.
- Option B (effet de projet comme matériau d'un modèle à squelette) et piste générique de paramètre de shader.
- Texture de bruit du projet, bruit lu aux UV, bord doux ou tramé, bord additif, seuil d'ombre distinct.
- Sérialisation des valeurs de dissolution dans un monde ou une entité, et leur édition dans la grille d'une entité.
- Action de cutscene dédiée : la dissolution passe par `PlayEffect` et le `.vfx`.
- Tout réglage propre au projet hôte : ses `.vfx` et ses valeurs restent de son côté.
