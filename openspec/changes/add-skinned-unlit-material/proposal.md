# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Un fichier glTF peut marquer un matériau « non éclairé » avec l'extension officielle `KHR_materials_unlit`. Le moteur lit cette marque sur un modèle à squelette, puis la perd : le modèle est dessiné avec les lumières du monde. Un écran, une enseigne, un hologramme ou un personnage aux couleurs déjà peintes change alors de couleur avec les lumières et les ombres. Aucun réglage du composant ni de l'éditeur ne permet de l'éviter.

Unity, Unreal et Godot ont tous un matériau non éclairé, utilisable sur un modèle animé (citations dans `design.md`).

### Faits vérifiés (sur `origin/main` `4c36d975b`)

**Modèles à squelette**

- `CasaEngine/Framework/Assets/Animations/GltfRiggedMaterialReader.cs:121` : la marque (`source.Unlit`) ne sert qu'à mettre `MetallicFactor` à 0, et seulement sans canal métal et rugosité. `RiggedModelMaterial` n'a aucun champ pour la garder.
- `GltfRiggedMaterialReader.IsSupportedExtension` (`:236`) ne connaît pas l'extension. Optionnelle, elle donne un avertissement ; **obligatoire** (`extensionsRequired`), elle fait refuser le fichier.
- `SkinnedMeshRendererComponent.DrawRiggedMesh` dessine sans matériau de composant avec un matériau éclairé par défaut, et `EffectiveShaderResolver` ne connaît que deux familles pour un modèle à squelette : PBR, et Blinn-Phong pour tout le reste.
- `SkinnedMeshComponent.Material` est un `LitDiffuseMaterial`, `PbrMaterial` un `LitPbrMaterial`. Aucun des deux n'est enregistré dans le monde.
- `docs/engine/skinned-mesh-animation.md:16` : « There is no unlit mode. » L'ADR-0157 l'avait écarté de son chantier ; l'ADR-0298 a laissé l'extension à un travail ultérieur.
- Le facteur `baseColorFactor` : seul son alpha agit sur un modèle à squelette (`SkinnedMaterialCoverage.cs:180`). Sa couleur est ignorée.

**Voisins**

| Sujet | Aujourd'hui | Avec un matériau non éclairé |
|---|---|---|
| Modèle statique | le matériau `unlit-texture` existe, sans couleurs de sommet ; l'import glTF ne le produit jamais, la marque y est perdue aussi (`EditorAssetImportService`, `RiggedModelToStaticModelConverter`). L'import passe par **le même lecteur** : il donne donc le même avertissement et le même refus | toujours éclairé, mais l'import avertit en nommant le matériau ; le reste est hors périmètre, voir O1 |
| Aperçu glTF de l'éditeur | dessine tout `.glb` par le chemin à squelette du jeu (ADR-0290), sous les lumières de l'aperçu | suit le jeu sans code propre ; un fichier marqué y est non éclairé, puis éclairé une fois importé en modèle statique : l'avertissement le dit |
| Ombres | la passe d'ombre a ses propres techniques, sans lien avec l'éclairage | le modèle projette toujours, n'en reçoit plus |
| Teintes (ADR-0295, ADR-0296), dissolution (ADR-0386), brouillard (ADR-0321) | dans le pixel shader éclairé, après l'éclairage, sauf la teinte de base, appliquée avant | conservés, même ordre |
| Passes plein écran (SSAO, bloom, exposition, tone mapping) | appliquées à toute la scène en `LinearHdr`, `unlit-texture` statique compris (`docs/engine/color-pipeline.md`) | s'appliquent aussi : le SSAO peut assombrir la partie |
| Mélange (ADR-0292), découpe, double face | décidés par la couverture, hors éclairage | inchangés |
| Vues de débogage (ADR-0509) | une vue `Unlit` existe ; elle ignore teintes et brouillard et ne peut pas servir de rendu de jeu | inchangées |

**Aucun changement ouvert ne couvre ce besoin.** `add-debug-render-views` porte sur la vue de débogage.

## What Changes

- Le lecteur glTF à squelette accepte `KHR_materials_unlit`, optionnelle ou obligatoire, et garde la marque sur le matériau importé (`RiggedModelMaterial.Unlit`).
- Une partie de modèle dont le matériau est marqué est dessinée sans lumière, sans ambiant, sans reflet et sans ombre reçue : couleur = texture × couleur de sommet × `baseColorFactor`. Le choix se fait par matériau : un même modèle peut avoir des parties éclairées et d'autres non.
- Deux techniques s'ajoutent à `skinEffect.fx`, une par mode de skinning.
- Un matériau posé sur le composant (`Material`, `PbrMaterial`) reste prioritaire, comme aujourd'hui.
- L'import d'un modèle **statique** écrit un avertissement par matériau marqué : la marque n'y est pas appliquée. Un fichier qui exige l'extension, refusé aujourd'hui, est importé avec cet avertissement.
- **Changement d'image voulu** : un `.glb` à squelette déjà marqué cesse d'être éclairé. Un modèle sans la marque est identique au bit près.

### Hors périmètre

- Le dessin non éclairé des modèles statiques importés, et les couleurs de sommet de `unlit-texture` (O1).
- La couleur de `baseColorFactor` sur un modèle éclairé : aujourd'hui ignorée, elle le reste.
- Un réglage « non éclairé » sur le composant (O2).
- Choisir quelles lumières éclairent quel modèle : changement `add-lighting-layers`.

## Capabilities

### New Capabilities

- `skinned-unlit-material` : lecture de la marque et dessin d'un matériau non éclairé sur un modèle à squelette.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `GltfRiggedMaterialReader.cs`, `RiggedModelMaterial.cs`, `SkinnedMeshRendererComponent.cs`, `SkinningModeShaderResolver.cs`, `ShaderVariantLibrary.cs`, `EffectiveShaderResolver.cs`, `DebugViewDraw.cs`, `RiggedModel.cs` (dessin direct), `Content/Shaders/skinEffect.fx`.
- **Éditeur** : `RiggedModelToStaticModelConverter.cs` (avertissement). L'aperçu suit le jeu.
- **Format** : aucun format du moteur ne change. L'extension est un standard Khronos, qui vit dans le `.glb`.
- **API publique** : une propriété en lecture, `RiggedModelMaterial.Unlit`.
- **Fichiers existants** : aucun des 17 `.glb` et `.gltf` suivis par le dépôt n'a la marque.

## Documentation Impact

- **Engine** : `docs/engine/skinned-mesh-animation.md` (la phrase « There is no unlit mode »), `docs/engine/models.md` (extensions glTF lues, avertissement de l'import statique), `docs/engine/pbr-rendering.md`, `docs/engine/effect-file-inventory.md` (techniques de `skinEffect.fx`).
- **Editor** : aucun changement.
- **Architecture** : `docs/architecture/materials-and-shaders.md` (identifiants de shader des modèles à squelette).
- **Tutorials** : aucun changement.
- **ADR** : ADR-0607, `Proposed`, écrite avec ce plan ; elle complète l'ADR-0157 et l'ADR-0298.
- **Screenshots** : une capture de la démo.
- **Examples** : une démo neuve (tâche 2.1), décrite dans `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `docs/documentation-coverage.md` et `python -I Tools/check_docs.py --strict`.
