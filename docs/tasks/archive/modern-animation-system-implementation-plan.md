# Systeme d'animation moderne complet - Plan d'implementation — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/modern-animation-system-implementation-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-08.md).

- **Sujet** : faire passer le skinned mesh de CasaEngine d'un playback mono-clip sur `RiggedModel` à une pile d'animation 3D moderne (poses, clips, controller, blend, root motion, skinning LBS et DQ, morphs, retargeting, IK).
- **Période** : cadrage le 2026-04-17 ; résultats datés des 2026-04-17, 2026-04-18 et 2026-04-21.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan (seuls des messages de commit « conseillés » sont écrits).
- **ADR produites** : aucune propre au plan ; l'[ADR-0026](../../decisions/0026-animation-deformer-support-policy-and-motion-matching-rd.md) (écrite après coup) porte la politique des deformers et le motion matching en R&D.
- **Documents** : [animation-deformer-support-policy.md](../../engine/animation-deformer-support-policy.md), [animation-motion-matching.md](../../engine/animation-motion-matching.md), [animation-ik-demo.md](../../engine/animation-ik-demo.md) ; arbitrage fondé sur [animation-example-analysis-report.md](../../audits/animation-example-analysis-report.md).

## Résultat

Toutes les tâches T01.01 à T10.03 sont ✅. Types `SkeletonDefinition`, `SkeletonPoseLocal`, `SkeletonPoseModel`, `AnimationClip`, `AnimationClipSampler`, `AnimationController` (crossfade, couches et masques `BoneMask`, additive, `PlayGraph`), nœuds de graph (`LinearBlendAnimationNode`, `BlendSpace1DNode`, `BlendSpace2DNode`), root motion (`RootMotionDelta`, `RootMotionMode`), events (`AnimationEventTrack`), `SkinnedMeshAnimationRuntime` par instance, assets d'authoring `.skeleton`, `.skeletonAnim`, `.model`, `.retargetProfile`, skinning `LinearBlend` et `DualQuaternion` avec `SkinningModeSelection`, morph targets, `RetargetProcessor`, `IkSolverTwoBone`, `IkSolverLookAt`, `SkeletonDebugVisualizer`, `AnimationClipPreviewPanel`, démos `AnimationBlendDemo`, `AnimationIkDemo`, `SkinnedMeshDemo`.

## Décisions

- E1, E2, E9 à E28, E30, E32 : pas de rétrocompatibilité recherchée, séparation authoring / runtime CPU / runtime GPU, poses et clips explicites, assets et loaders, controller et couches, graph et blend spaces, root motion et events, pose provider et buffers persistants, LBS par défaut et DQ avec repli, sélection du mode, morphs par instance, retargeting, IK : sans ADR (architecture/format/API).
- E23, E25, E31 : ordre `morph -> skinning GPU`, politique des deformers, motion matching en R&D : ADR-0026.
- E3 à E8, E29, E33 : stratégie de référence externe, licences, règles d'exécution, validation et packs, ordre de livraison V1 V2 V3, démos et captures automatisées : sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucune tâche non ✅ ; aucun point ouvert ni hors périmètre dans le plan ; critères d'acceptation finaux non cochés (état non précisé).
- T02.02 : morph channels hors export d'authoring (pas de type d'asset dédié) ; T02.04 : géométrie skinnée brute encore chargée par `RiggedModel` (conteneur plus propre non créé d'après le plan) ; compatibilité legacy restante (runtime transitoire sur appels directs de `RiggedModel`, `RiggedModelPoseProvider`).
- T04.01 : nœuds `layer`, `additive` et graph asset (`AnimationGraphAsset`) restés « à faire » dans la note ; liste « Architecture cible » non cochée (plusieurs noms sans tâche terminée).
- T07.02 : pas de sample morph ; T07.03 : limites UV et couleur, graphs et couches de morph, bounds ; T08.02 : pas de démo à deux rigs proches ; T08.04 : pas de démo look-at ; T09.02 : éditeur de graph « à terme », validation manuelle sans résultat ; T10.01 et T10.02 : ✅ sans résultat écrit.
- V3 (retargeting avancé inter-squelettes, inertialization, motion matching, animation warping, GPU skinning avancé) non planifiée en tâches ; animation textures et foule : chantier séparé ; licences des assets externes à revalider.
