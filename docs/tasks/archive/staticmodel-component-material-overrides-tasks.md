# [ARCHIVE] StaticModelComponent Material Overrides — Plan d'implémentation — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/staticmodel-component-material-overrides-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : matériaux par défaut dans l'asset, overrides de matériau par slot sur l'instance de `StaticModelComponent`, sans muter l'asset partagé.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [materials-workflow.md](../../engine/materials-workflow.md) (cité par le plan comme workflow runtime actuel des overrides par slot).

## Résultat

Le plan se déclare absorbé par la migration materials moderne : le besoin est couvert par [material-system-modernization-tasks.md](material-system-modernization-tasks.md) (T07.01 à T07.04) et le plan ne reste qu'une décomposition historique. Il décrivait `MaterialSlotOverride` (`SlotName`, `SlotIndex`, `MaterialAssetId`) sur `StaticModelComponent`, des clés de slot stables sur `StaticModelMesh`/`SubMesh`, un résolveur par instance, le passage de `materialOverride` jusqu'à `RenderItem`, la persistance par `EditorEntityJsonSerializer`, l'édition `Material Overrides` dans l'éditeur, le rematching au reimport et une factorisation (`IMaterialOverrideOwner`). Les tâches T1 à T9 sont restées ⏳ dans ce plan.

## Décisions

- E1 à E5 : séparation asset / instance / `PropertyOverrides`, ordre de résolution, clé `SlotName` puis `SlotIndex`, sous-composants en lecture seule, jamais de mutation de l'asset partagé, sans ADR.
- E6, E12, E15 : critères d'acceptation, section d'éditeur, tests et validation manuelle (`kid_idle.FBX`, `Car.x`), sans ADR.
- E7 à E11, E13, E14 : modèle de données, clés de slot stables, résolveur, chemin renderer, sérialisation rétro-compatible, rematching au reimport, abstraction partagée, sans ADR.

## Restes à faire et points ouverts

- T1 à T9 encore ⏳ dans le plan ; la couverture exacte par `material-system-modernization-tasks.md` n'est pas détaillée dans le plan.
- Toute nouvelle tâche sur les overrides de matériau doit partir d'un plan cible actif.
