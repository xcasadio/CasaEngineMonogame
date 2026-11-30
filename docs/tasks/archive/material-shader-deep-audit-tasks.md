# Audit approfondi materials + shaders + effects - Liste de taches IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/material-shader-deep-audit-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : audit puis remise à niveau de l'architecture materials, shaders et effects (sources de vérité, contrat de capacités, extensibilité, draw path compilé, suppression du legacy et de `BasicEffect`, lumières forward scalables, tooling `mgfxc`).
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune (l'[ADR-0012](../../decisions/0012-materials-shaders-sources-of-truth.md) gèle la matrice des sources de vérité sans citer ce plan)
- **Documents** : [materials-workflow.md](../../engine/materials-workflow.md) (mise à jour demandée en T06.03)

## Résultat

Les 23 tâches de six phases sont ✅ : cartographie et classification des classes, effects et hot reload (Phase 1), correction du cache de variantes shader, contrat de capacités, services extensibles et registre ouvert (Phase 2), description compilée dans le draw path statique et reflection dans `CompiledMaterial` (Phase 3), renderer skinned aligné et suppression des chemins legacy (Phase 4), techniques vérifiées, `basicEffect.fx` renommé `LitForward.fx`, politique de variantes, lumières forward scalables, fin de `BasicEffect`, shaders utilitaires et convention de nommage (Phase 5), parsing des diagnostics `mgfxc`, tests et documentation (Phase 6). Le plan ne consigne ni note de validation ni issue par tâche.

## Décisions

- E1 : matrice des sources de vérité ; ADR-0012.
- E2 à E14 : hot reload comme contrat, aucun chemin legacy actif, plus de `BasicEffect`, lumières scalables, cache de variantes déterministe, contrat de capacités, extensibilité, description compilée, reflection compilée, APIs redondantes, skinned, renommage et convention de nommage, parsing `mgfxc` ; sans ADR (architecture/format/API/backend).
- E15 : conduite des tâches et validations ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- Issues « à décider » non écrites dans le plan : sort de `TryGetByRuntimeType`, forme de la reflection compilée, rôle de `GetFeatures(...)`, skinned aligné ou voie séparée, plafond de lumières, sort de `axisComponent.fx`.
- L'ADR-0012 laisse ouverts quatre écarts que les tâches T02 à T03 traitent ; aucune ADR n'enregistre leur résolution.
- Aucun point ouvert nommé.
