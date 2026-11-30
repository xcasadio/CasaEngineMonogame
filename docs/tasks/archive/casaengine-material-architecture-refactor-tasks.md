# Refactor d'architecture materials CasaEngine — Liste de tâches IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/casaengine-material-architecture-refactor-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : plan exploratoire de refactor d'architecture des materials (contrat de capacités, registre de définitions extensible, descripteur runtime stable), déclaré archivé car largement livré par d'autres plans.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : [materials-workflow.md](../../engine/materials-workflow.md) (état final documenté)

## Résultat

Les 18 tâches du plan (T01.01 à T04.05, quatre phases) sont restées ⏳ dans ce plan. Selon son en-tête, une partie importante est livrée par [material-shader-deep-audit-tasks.md](material-shader-deep-audit-tasks.md) (contrat de capacités, registre extensible, compilation extensible, draw path compilé) et [material-system-modernization-tasks.md](material-system-modernization-tasks.md) (migration authoring/runtime, intégration éditeur/runtime) ; le plan ne précise pas tâche par tâche ce qui est livré.

## Décisions

- E1 : plan conservé comme note d'orientation, l'état final documenté fait foi ; sans ADR.
- E2, E4, E6 : objectif d'architecture, compatibilité et neutralité des abstractions, ordre en quatre phases ; sans ADR.
- E3, E5 : démo et tests pour toute modification moteur, conduite une tâche un commit ; sans ADR.

## Restes à faire et points ouverts

- Les 18 tâches ⏳ T01.01 à T01.04, T02.01 à T02.04, T03.01 à T03.05, T04.01 à T04.05, dont le plan dit qu'une partie importante est livrée ailleurs sans les nommer une à une.
