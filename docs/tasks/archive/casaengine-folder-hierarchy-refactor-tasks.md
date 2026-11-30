# CasaEngine Folder Hierarchy Refactor Tasks — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/casaengine-folder-hierarchy-refactor-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : backlog de refactor (HIER-001 à HIER-011) dérivé de l'audit de hiérarchie : violations de couches, noms de dossiers et de namespaces, dossiers trop plats ou trop fins.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune (les décisions sont portées par [ADR-0028](../../decisions/0028-layering-rule-and-deferred-assembly-split.md) et [ADR-0029](../../decisions/0029-folder-hierarchy-and-namespace-layout.md))
- **Documents** : [rapport d'audit](../../audits/CasaEngine_folder_hierarchy_audit_report.md), [compatibilité des namespaces](../../audits/CasaEngine_folder_hierarchy_namespace_compatibility.md), [évaluation du split par projets](../../audits/CasaEngine_layering_project_split_evaluation.md)

## Résultat

HIER-001 à HIER-011 sont ✅ Done. Plus de dépendance `Engine -> Framework` (`Primitive2D` et `PrimitiveEffectParameterNames`), tests `Packing` déplacés vers `CasaEngine.Tests/Packing`, `Framework/Game`, `GameFramework`, `GUI`, `Debugger` renommés `Application`, `Gameplay`, `UI`, `Debug`, `Core` modernisé (`Math`, `Parsing`, `Logging`, `Threading`, `Helpers` supprimé), `Materials` segmenté, `Graphics` et `Graphics2D` absorbés dans `Rendering`, `World`, `Transform`, `Entities` et `SpacePartitioning` regroupés sous `Framework/Scene`, IA rangée avec `AI/Algorithms`. Le split par assemblies est évalué mais non exécuté.

## Décisions

- E1 et E2 : règles de travail et ordre conseillé ; sans ADR.
- E3 : HIER-001, plus de dépendance montante `Engine -> Framework` ; ADR-0028.
- E4 : HIER-002, tests sortis de `Core/Packing` ; sans ADR.
- E5 à E10, E12 : HIER-003 à HIER-008 et HIER-010, alignement dossiers et namespaces, renommages, segmentation de `Materials`, `Rendering`, fichiers racine, `Scene` ; ADR-0029.
- E11 : HIER-009, `AI/Algorithms` ; sans ADR.
- E13 : HIER-011, split par assemblies évalué et différé ; ADR-0028.

## Restes à faire et points ouverts

- Aucun. Le split de `CasaEngine` en `Core`, `Engine`, `Runtime` reste différé (ADR-0028).
