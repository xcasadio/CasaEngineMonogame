# Taches IA - lumiere forward, shadows et binding shader — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/forward-lighting-shadows-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : ajouter `CastShadows` aux lumières et `CastShadows` / `ReceiveShadows` aux composants rendus, sortir le binding des lumières de `LightingContext` vers `ForwardLightBinder`, produire une shadow map directionnelle et la consommer dans les shaders lit.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : [light-component.md](../../engine/light-component.md)

## Résultat

Les 10 tâches sont ✅, un commit par tâche. `LightComponent.CastShadows` (défaut `false`, sérialisé en `cast_shadows`, édité, cloné), flags `CastShadows` / `ReceiveShadows` (défaut `true`) sur les composants rendus propagés aux `RenderItem` avec la règle composant && material, `ForwardLightBinder` possédé par `ShaderBindCache`, modèle `CasaEngine.Framework.Rendering.Shadows` (`ShadowSettings`, `ShadowLight`, `ForwardShadowResources`), `ShadowPass` avant `SkyPass` (`ShadowDepth.fx`), shadows reçues dans `LitForward.fx` et `skinEffect.fx` (support skinned), démo validée sur `SkinnedMeshDemo`, documentation dans `docs/engine/light-component.md`.

## Décisions

- E1 à E9 : défauts des flags, règle effective, V1 directionnelle d'abord, `LightingContext` sans binding, clés JSON et API, modèle runtime des shadows, `ShadowPass` et shaders, propagation aux `RenderItem` ; sans ADR (architecture/format/API/backend).
- E10, E11 : démo sur `SkinnedMeshDemo`, un commit atomique par tâche ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucun point ouvert. Limites V1 : ombres directionnelles forward seulement, pas d'ombre sur l'ambient ni l'environnement, point et spot shadows différées, files transparentes exclues du `ShadowPass`.
