# Portage de l'exemple three.js « Skeletal Animation Blending » dans CasaEngine — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/skeletal-animation-blending-port-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : recréer dans CasaEngine, en demo, l'exemple three.js `webgl_animation_skinning_blending` (personnage skinné idle/walk/run mélangés, fenêtre « Controls »).
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : aucun.

## Résultat

Tâches 0 à 10, 12 et 13 livrées (✅). `WeightedBlendAnimationNode` (mélange N voies) et `AdvanceAnimation(delta)` (`AnimationController`, `SkinnedMeshAnimationRuntime`, `SkinnedMeshComponent`) ajoutés avec tests (`WeightedBlendAnimationNodeTests`, `AnimationControllerTests`). `SkeletalAnimationBlendingDemo` enregistré dans `DemosGame`, avec `BlendingControlsScreen` (6 sections MGUI : visibilité, activation, pause/pas, crossfade, poids, vitesse). Le modèle kid provisoire est remplacé par `Soldier` (`SoldierLocomotionModelFactory`, conversion hors ligne `Soldier.glb` vers `Soldier.fbx`, textures embarquées gérées par `RiggedModelLoader`).

## Décisions

- E1 : mélange 3 voies par `WeightedBlendAnimationNode` (poids normalisés), sans ADR.
- E2, E3 : crossfade et vitesse pilotés au niveau du demo (poids animés, `Speed` des 3 clips), sans ADR.
- E4 : `AdvanceAnimation(delta)` additif pour le single-step en pause, sans ADR.
- E5, E14 : brouillard linéaire optionnel, finalement non implémenté (modification shader transverse à risque), sans ADR.
- E6 : validation du squelette commun, repli sur la pose de bind, zéro allocation dans `Evaluate`, sans ADR.
- E7 : clips réunis au runtime (approche B) plutôt que par import éditeur, sans ADR.
- E8 : ombres monde désactivées (le fond `SolidColor` rend noir sinon), sans ADR.
- E9 à E13 : poids par défaut, écran de contrôle sans logique de lecture, durées de crossfade, squelette occlus par le depth test, cadrage final, sans ADR.
- E15 : le moteur reste sur `AssimpNet 4.1.0`, conversion hors ligne du glb en fbx, sans ADR.
- E16, E17 : textures embarquées dans `RiggedModelLoader`, factory du Soldier, sans ADR.

## Restes à faire et points ouverts

- Tâche 11 (optionnelle) : brouillard linéaire, différée, non réalisée.
- Pas d'ombre de contact (ombres monde rendant le fond noir, limitation moteur préexistante).
- Le Soldier est plus sombre que dans three.js (éclairage diffus contre PBR).
- Tâche 7 : test interactif des sliders manuel.
- Échec de test préexistant `EditorAssetImportServiceTests.ImportFile_SkinnedModelAuthorsSeparatedAnimationAssets` (fixture `Projects/SampleProject/Skinned/kid_idle.FBX` manquant).
