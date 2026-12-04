# Modernisation Materials + Rendu Mesh — Plan d'action IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/material-system-modernization-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : faire évoluer CasaEngine vers des matériaux modernes (variants de shader dans le chemin normal, features runtime uniques, `RenderStats` réelles, séparation `MaterialAsset` / `CompiledMaterial` / overrides, base pour l'éditeur de matériaux et le hot reload) sans casser le pipeline pendant la migration.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune (l'[ADR-0012](../../decisions/0012-materials-shaders-sources-of-truth.md) gèle les rôles des types résultants sans citer ce plan)
- **Documents** : non nommés dans le plan (T03.04 et T08.03 demandent de documenter la démo de stats et le workflow materials) ; document voisin : [materials-workflow.md](../../engine/materials-workflow.md)

## Résultat

Les 38 tâches des huit phases sont ✅ : `EffectiveShaderResolver` et alias de techniques, `RenderFeatureResolver` unique et `ShaderFeature` complété, `RenderStats` par vue affichées dans `DebugOverlay`, types authoring et runtime (`MaterialDefinition`, `MaterialPropertyDefinition`, `MaterialValue`, `MaterialAsset`, `CompiledMaterial`, `MaterialCompiler`, `MaterialCache`), format `.material` avec adaptateur legacy et import de static model en `MaterialAsset`, inspecteur MGUI généré, overrides et reset, hot reload et preview, `MaterialInstanceData` mappé vers `MaterialPropertyBlock`, centralisation de la transparence, `MaterialDemo` étendue, validation finale. Le plan ne consigne ni note de validation ni hash par tâche.

## Décisions

- E4, E7 : types de la séparation authoring et runtime, overrides par objet ; ADR-0012 pour les rôles gelés.
- E1 à E3, E5, E6, E8, E9 : variants de shader, features uniques, `RenderStats` par vue, compatibilité legacy, éditeur et hot reload, transparence centralisée, distinction variant de material, variant de shader et override ; sans ADR (architecture/format/API/backend).
- E10 : migration compatible à chaque tâche, un commit par tâche ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucun point ouvert nommé. Risques écrits : casser le rendu en branchant trop tôt les variants, mélanger features, valeurs artistiques et render states, perdre la compatibilité des `.material`, fuites d'objets runtime ou GPU dans les assets.
- Les fichiers de documentation des tâches T03.04 et T08.03 ne sont pas nommés dans le plan.
