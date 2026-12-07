# [ARCHIVE] Système de Materials — Architecture & Liste de tâches — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/material-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-06.md).

- **Sujet** : plan en onze phases (0 à 10) pour connecter `Material` au pipeline de rendu des meshes statiques : `MaterialBase`, shaders enveloppés, submeshes, materials comme assets, tri, lumières, overrides par instance, variantes de shader, instancing, passes.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : [materials-workflow.md](../../engine/materials-workflow.md) (état final cité par le plan), [material-system-modernization-tasks.md](material-system-modernization-tasks.md), [material-shader-deep-audit-tasks.md](material-shader-deep-audit-tasks.md)

## Résultat

Le plan est marqué `[ARCHIVE]` : il décrit un état pré-migration du moteur et son propre texte dit de ne pas le réutiliser comme plan de travail. Aucune tâche n'y porte de statut ; seule la première case de la tâche 0.1 est cochée. Il propose les types `MaterialBase`, `UnlitTextureMaterial`, `LitDiffuseMaterial`, `ShaderWrapper`, `ShaderManager`, `RenderContext`, `RenderStats`, `SubMesh`, `RenderItem`, `SortKeyGenerator`, `RenderStateCache`, `ShaderBindCache`, `LightingContext`, `MaterialPropertyBlock`, `ShaderFeature`, `ShaderVariantKey`, `ShaderVariantLibrary`, `InstanceBatcher`, `RenderPass` et `ForwardRenderPipeline`. La migration réelle a été menée par les plans cités ci-dessus.

## Décisions

- E1 : rétrocompatibilité, un mesh sans material garde le rendu legacy ; sans ADR.
- E2 : hiérarchie `MaterialBase` avec `UnlitTextureMaterial` et `LitDiffuseMaterial`, `RenderQueue` ; sans ADR.
- E3 : `ShaderWrapper` avec cache de paramètres, noms dans `ShaderParameterNames` ; sans ADR.
- E4 : `RenderContext` et `RenderStats`, nouveaux dossiers `Rendering/Shaders/` et `Rendering/Draw/` ; sans ADR.
- E5 : `StaticModelMesh.Material` (runtime) et `MaterialAssetId` (sérialisé), repli `TextureAssetId` ; sans ADR.
- E6 : `SubMesh`, liste vide = mesh entier ; sans ADR.
- E7 : `RenderItem` par (mesh, submesh, material, world) ; sans ADR.
- E8 : material asset `.material`, `MaterialLoader`, JSON à champ `type`, `ShaderManager` ; sans ADR.
- E9 : clé de tri 64 bits, opaque shader puis material puis mesh, transparent back-to-front ; sans ADR (l'ADR-0125 ne porte que l'ordre déterministe).
- E10 : `RenderStateCache` et `ShaderBindCache` ; sans ADR.
- E11 : `DirectionalLight`, `LightingContext` (3 lumières), `LitDiffuseMaterial` sur `basicEffect.fx` ; sans ADR.
- E12 : `MaterialPropertyBlock` pour les overrides par instance ; sans ADR.
- E13 : variantes de shader à deux niveaux (`ShaderFeature` et techniques nommées) ; sans ADR.
- E14 : instancing optionnel (`InstanceData`, `InstanceBatcher`) ; sans ADR.
- E15 : `RenderPass`, `OpaquePass`, `TransparentPass`, `IRenderPipeline3D`, `ForwardRenderPipeline`, drapeaux `CastShadows` et `ReceiveShadows` ; sans ADR.
- E16 : ordre des phases, ~34 h estimées, scène de test et overlay de debug à chaque phase ; sans ADR.

## Restes à faire et points ouverts

- Tâche 0.1 : deux cases non cochées (dossiers `Rendering/Shaders/` et `Rendering/Draw/`).
- Phases 0 à 10 : tâches 0.2 à 0.4, 1.1 à 1.7, 2.1 à 2.5, 3.1 à 3.7, 4.1 à 4.5, 5.1 à 5.6, 6.1 à 6.3, 7.1 à 7.5, 8.1 à 8.4, 9.1 à 9.4, 10.1 à 10.5 non cochées dans ce plan ; le plan renvoie aux plans archivés de modernisation et d'audit pour ce qui a été réalisé (statut réel de chaque tâche : non précisé dans le plan).
- Manque fonctionnel que le plan dit restant côté shaders : [shader-source-hot-reload-tasks.md](../shader-source-hot-reload-tasks.md).
- Choix laissés ouverts : tâche 3.1 (hériter de `MaterialBase` ou créer `PBRMaterial` et marquer l'ancien `Material` `[Obsolete]`), 7.3 (un variant par `.fx` ou par technique), 8.3 (alias, renommage ou mapping configurable des techniques de `basicEffect.fx`) ; la tâche 7.4 cite un `MaterialManager` non défini dans le plan.
- Phase 9 (instancing) marquée « optionnel ».
