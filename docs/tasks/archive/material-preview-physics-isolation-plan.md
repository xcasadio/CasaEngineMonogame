# Material Preview Physics Isolation — Plan d'action IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/material-preview-physics-isolation-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : isoler la physique (et son debug draw) de chaque world de l'éditeur pour que le world principal et le preview de matériau ne partagent plus le même `DynamicsWorld`.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun

## Résultat

Les quatre tâches sont ✅. `IPhysicsWorldContext` et `PhysicsWorldContext` portent un `PhysicsEngine` par world (allocation dans `World.LoadContent()`, libération dans `World.Clear()`), `PhysicsEngineComponent` devient un registre de contextes avec compatibilité legacy, les consommateurs runtime lisent `world.PhysicsWorldContext`. Le debug physique passe par le hook `RenderPipeline.BeforeViewRender` et `PhysicsDebugViewRendererComponent.RenderForView(view)`. Smoke automatisé : `Physics isolated from main world: True` pour `MaterialPreviewWorld` (`ai-agent/material-preview-smoke.txt`).

## Décisions

- E1, E2 : contexte physique par world avec compatibilité legacy, debug physique par vue ; sans ADR (architecture/format/API/backend).
- E3, E4 : validation par diagnostics et smoke, un commit par tâche ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Aucun.
