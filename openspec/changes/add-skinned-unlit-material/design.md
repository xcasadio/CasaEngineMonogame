# Design

## Context

Les faits sont dans `proposal.md`. En bref : la marque `KHR_materials_unlit` d'un modèle à squelette est lue puis perdue, et `skinEffect.fx` n'a que des techniques éclairées pour le jeu.

## Comment font les moteurs modernes

Pages officielles lues le 2027-01-01 :

- **glTF**, [KHR_materials_unlit](https://github.com/KhronosGroup/glTF/blob/main/extensions/2.0/Khronos/KHR_materials_unlit/README.md) : la couleur est le terme de couleur de base, produit de `baseColorFactor`, de `baseColorTexture` et de la couleur de sommet. « Alpha coverage and doubleSided still apply to unlit materials ». Un moteur capable de PBR « should not automatically "upgrade" to fully-shaded PBR ».
- **Godot**, [BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html), `SHADING_MODE_UNSHADED` : « The object will not receive shadows. This is the fastest to render, but it disables all interactions with lights. » Et [Standard Material 3D](https://docs.godotengine.org/en/stable/tutorials/3d/standard_material_3d.html) : « the Albedo color is output directly ». Le brouillard s'y coupe à part (`disable_fog`) : il s'applique donc par défaut.
- **Unreal**, [Shading Models](https://dev.epicgames.com/documentation/unreal-engine/shading-models-in-unreal-engine) : « The Unlit Shading Model only outputs Emissive for color ».
- **Unity**, [Unlit Shader (URP)](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/built-in/shaders-in-universalrp/reference/unlit-shader) : un shader à part, avec sa carte de base, sa surface opaque ou transparente et son mode de mélange.

Commun aux trois : « non éclairé » est une propriété du **matériau**, jamais du modèle ni de la lumière. Le mélange et la découpe restent disponibles.

## Goals / Non-Goals

**Goals**

- Un `.glb` marqué s'affiche comme son auteur l'a peint, quelles que soient les lumières du monde.
- Toutes les fonctions de composant (teintes, dissolution, flipbook, mélange, caméra occultée) marchent comme sur un modèle éclairé.
- Un modèle sans la marque est identique au bit près.

**Non-Goals**

- Un nouveau type d'asset de matériau pour les modèles à squelette.
- Un « presque non éclairé » simulé par un ambiant à 1.

## Decisions

### 1. La marque est lue et gardée

`RiggedModelMaterial` reçoit `bool Unlit`. `IsSupportedExtension` accepte `KHR_materials_unlit` : plus d'avertissement, et plus de refus quand le fichier l'exige. Les canaux d'éclairage du fichier (métal, rugosité, normale, émission) sont lus comme aujourd'hui et ne servent pas au dessin.

**L'import statique ne devient pas silencieux.** Il lit le fichier par le même lecteur, puis le convertit (`RiggedModelToStaticModelConverter.BuildMaterials`). L'avertissement retiré du lecteur y est remplacé par un avertissement plus précis, un par matériau marqué et utilisé par un maillage : il nomme le fichier et le matériau, et dit que le modèle statique reste éclairé. Il arrive dans la même tâche que la lecture de la marque. Un fichier qui **exige** l'extension est importé avec cet avertissement, et non plus refusé (O1).

### 2. Deux techniques neuves dans `skinEffect.fx`

`RiggedModelDrawUnlit` et `RiggedModelDrawUnlitDualQuaternion`, sur les vertex shaders existants, avec un pixel shader commun. Chacune a son identifiant de shader et sa table d'alias, comme les techniques PBR (ADR-0111).

Le pixel shader reprend dans l'ordre les étapes de `PixelShaderRiggedModelDraw`, moins l'éclairage :

1. tramage de caméra occultée ;
2. flipbook, puis lecture de la texture ;
3. couleur de modulation : facteur du matériau × couleur de sommet, **puis** teinte de base ;
4. produit de la texture par cette modulation, puis décodage ;
5. couverture et découpe ;
6. teinte finale, dissolution, brouillard, prémultiplication.

Soit, en couleurs d'affichage : `texture × lerp(facteur × sommet, teinte, quantité)`. C'est la règle déjà suivie par la technique PBR à squelette (« the modulation colour m is BaseColor * vertex colour », ADR-0296) et par `ShadeOpaqueEffect` dans `UnlitTexture.fx`. Une teinte de base à la quantité 1 remplace donc aussi la couleur du facteur.

Pourquoi une technique et non un drapeau dans le shader éclairé : le chemin éclairé reste identique au bit près, et le dessin non éclairé ne paie pas le calcul des lumières.

### 3. Le facteur de couleur

`baseColorFactor` est linéaire dans glTF, alors que `skinEffect.fx` multiplie des couleurs d'affichage. Sa couleur est donc encodée par `ColorSpace.Encode` avant l'envoi, comme `COLOR_0` l'est déjà à la lecture. Son alpha passe par la couverture, comme aujourd'hui, et n'est compté qu'une fois.

L'extension l'exige, et aucun rendu existant n'en dépend. Le chemin éclairé garde son défaut connu (ADR-0157).

### 4. Qui décide

| Matériau posé sur le composant | Matériau du fichier | Dessin |
|---|---|---|
| aucun | sans marque | éclairé, inchangé |
| aucun | marqué | non éclairé |
| `Material` ou `PbrMaterial` | n'importe lequel | celui du composant, inchangé |

Le choix se fait par partie du modèle (`RiggedModelMesh.ImportedMaterial`), dans `DrawRiggedMesh`. La passe de profondeur de `NearestLayer` (ADR-0316) prend la même technique que la couleur.

### 5. Ombres

Un modèle non éclairé **projette** toujours son ombre selon `cast_shadows`, et n'en **reçoit** pas : une ombre reçue est de l'éclairage. C'est la règle écrite par Godot. Pour ne pas projeter, `cast_shadows` existe déjà. Les parties mélangées ne projettent pas, comme aujourd'hui.

### 6. Pipeline linéaire et vues de débogage

- Le pixel est décodé comme celui de `UnlitTexture.fx`, et passe par la même suite de rendu (exposition, tone mapping). Un modèle à squelette et un modèle statique non éclairés de même texture donnent donc la même couleur.
- **Limite** : « sans éclairage » porte sur le dessin du modèle. Les passes plein écran s'appliquent ensuite à toute la scène. En `LinearHdr` avec le SSAO, l'occlusion multiplie l'image entière et assombrit donc aussi une partie non éclairée, comme elle le fait déjà d'un `unlit-texture` statique.
- Vue « Lighting only » : la partie est blanche, comme l'est déjà un `unlit-texture` statique. Les autres vues ne changent pas.

## Options étudiées

| Option | Pour | Contre |
|---|---|---|
| **A. Marque glTF et technique propre (retenue)** | standard ouvert, rien à régler dans le moteur, par matériau | deux techniques de plus |
| B. Drapeau `unlit` sur `SkinnedMeshComponent` | réglable dans l'inspecteur | tout le modèle d'un coup ; les trois moteurs le mettent sur le matériau ; le fichier reste mal affiché ailleurs |
| C. Matériau éclairé, ambiant 1, lumières coupées par une couche | aucun shader | paie tout l'éclairage ; dépend de l'ambiant du monde et des sondes ; détourne une autre feature |
| D. Réutiliser `RiggedModelDebugUnlit` | déjà écrit | ignore teintes et brouillard |

## Coût

- Dessin : moins cher que l'éclairé, puisque les boucles de lumières, l'ombre et l'ambiant disparaissent. Aucune passe ni aucun appel de dessin de plus.
- Un changement de technique entre parties éclairées et non éclairées d'un même effet.
- Chargement : un booléen par matériau. Aucune allocation par image.
- Taille : deux techniques de plus dans `skinEffect`.

Rien de cela n'est mesuré : la tâche 1.3 compare les deux chemins sur la même scène.

## Tests prévus

**Écrits d'abord, rouges sans le code :**

- **Lecteur** : marque optionnelle et obligatoire ; matériau marqué avec et sans canal métal ; modèle à deux matériaux dont un marqué ; l'avertissement du lecteur a disparu.
- **Import statique** : un avertissement par matériau marqué, avec son nom ; un fichier qui exige l'extension est importé. Les tests d'import qui citent déjà l'extension sont relus.
- **Pixels**, sur un vrai périphérique : la couleur vaut texture × sommet × facteur sans lumière, avec une lumière, avec une ombre portée dessus et avec un ambiant de 0 ; en LBS et en DQS ; en pipelines `Legacy` et `LinearHdr`.
- **Teintes, dissolution, brouillard** sous une lumière qui change : la valeur attendue est calculée sans éclairage. La teinte de base est testée avec un facteur **non blanc**, aux quantités 0, 0,5 et 1.
- **Aperçu** : le modèle créé par `GltfModelPreview` suit la marque.

**Garde-fous, verts avec ou sans le code :**

- **Priorité** : un `Material` et un `PbrMaterial` de composant gagnent sur la marque.
- **Ombre** : la partie marquée est dans la carte d'ombre.
- **Lecteur** : fichier sans marque ; l'avertissement des autres extensions reste.
- **Fonctions conservées** : flipbook, découpe, mélange alpha, additif et soustractif, double face, tramage, `NearestLayer`.
- **Non-régression** : un modèle sans marque, identique au bit près. Les mêmes démos et scènes de test, à pose et horloge fixes, sont capturées sur le commit de départ et sur le nouveau, sur la même machine, puis comparées par empreinte des pixels.

## Risks / Trade-offs

- Un jeu existant avec un `.glb` marqué change d'image. C'est la correction ; la note de version le dit. Avec un ambiant de 1, aucune lumière et le pipeline `Legacy`, un facteur blanc donne la même couleur qu'avant.
- Un shader de projet posé sur un modèle à squelette n'est pas concerné : il passe par le matériau du composant.
- Les modèles statiques importés restent éclairés tant que le changement séparé d'O1 n'est pas fait ; l'import le dit.

## Décisions de l'auteur (2027-01-01)

Les deux recommandations sont acceptées.

- **O1. Modèles statiques.** Leur import perd la même marque. Écrire `unlit-texture` à l'import demande d'abord les couleurs de sommet dans ce matériau. Recommandation : un changement séparé, après celui-ci, et dès maintenant l'avertissement. Un fichier qui exige l'extension est importé avec l'avertissement ; l'autre choix est de garder le refus, pour le statique seulement.
- **O2. Réglage dans l'éditeur.** Recommandation : aucun ; la marque vient du fichier, comme le mélange et la découpe. À reprendre si les matériaux des modèles à squelette deviennent un jour des assets.
