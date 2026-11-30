# LightComponent - Plan d'implementation IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/light-component-implementation-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : introduire un `LightComponent` (Directional, Point, Spot) éditable et sérialisable, consommé par le rendu via un collecteur et un `LightingContext`, et supprimer les lumières hardcodées.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun lien écrit dans le plan (documentation courte demandée en LIGHT-010, emplacement non précisé dans le plan)

## Résultat

LIGHT-001 à LIGHT-010 sont ✅. Contrats runtime des lumières de rendu et `LightingContext` étendu (`CasaEngine/Framework/Rendering/LightingContext.cs`), `LightComponent` (`CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs`) sérialisé par `EditorEntityJsonSerializer`, éditable dans l'inspecteur, collecteur découplé du pipeline, `RenderPipeline` alimenté par la collecte, shaders forward étendus aux trois types, lumières hardcodées de `EnvironmentLightingResolver`, des renderers et de `MaterialDemo` retirées, scène de validation explicite. Smoke automatisé exécuté sur « Material system demo », capture `ai-agent/material-demo-lightcomponent-smoke.png`.

## Décisions

- E1 à E7 : `LightComponent` sur `SceneComponent`, `RenderPipeline` jamais couplé à `LightComponent`, portée V1, caps de shader et slots neutralisés, sérialisation par le chemin existant, éditeur générique d'abord, fin des lumières hardcodées ; sans ADR (architecture/format/API/backend).
- E8, E9 : un commit par tâche, clôture et smoke ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucun. Risques écrits dans le plan : previews et démos noires sans lumière explicite, collecte sans allocation par frame, slots inactifs remis à zéro.
