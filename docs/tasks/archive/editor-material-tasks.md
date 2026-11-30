# [ARCHIVE] Édition des propriétés de Material dans l'éditeur — Liste de tâches — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-material-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : inspecteur material WPF (ViewModels, UserControls, sauvegarde, rechargement, changement et création de materials) ; le plan se déclare lui-même archivé, trace historique du besoin initial, remplacé par l'inspecteur material MGUI généré.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [materials-workflow.md](../../engine/materials-workflow.md) (architecture finale, source de vérité désignée par le plan) ; voir aussi [material-system-modernization-tasks.md](material-system-modernization-tasks.md) et [material-inspector-stability-plan.md](material-inspector-stability-plan.md).

## Résultat

Le plan ne dit pas qu'une tâche ait été exécutée : ses dix-sept tâches n'ont aucun statut. Il prévoyait `MaterialViewModel` et trois sous-classes (`UnlitTextureMaterialViewModel`, `LitDiffuseMaterialViewModel`, `PbrMaterialViewModel`), `MaterialViewModelFactory`, quatre UserControls et un `MaterialControlTemplateSelector`, la sauvegarde par `AssetSaver`, le rechargement des textures, le changement de matériau d'un sub-mesh et « Create Material » dans le content browser. Le plan constate que le dépôt utilise désormais un inspecteur material MGUI généré et un preview runtime.

## Décisions

- E1 : fichier conservé comme trace historique, sources de vérité désignées (conduite de chantier, sans ADR).
- E2 à E8 : conventions, hiérarchie de ViewModels, ViewModel du sub-mesh, contrôles XAML, sauvegarde et rechargement, changement de matériau, création de matériau (propositions du plan non appliquées, sans ADR).
- E9 : un commit par tâche, validation de bout en bout (conduite de chantier, sans ADR).

## Restes à faire et points ouverts

- Les dix-sept tâches n'ont aucun statut ; le plan interdit d'y ajouter de nouvelles tâches (remplacé par l'inspecteur MGUI).
- Validation éditeur encore ouverte, renvoyée par le plan à `material-inspector-stability-plan.md`.
