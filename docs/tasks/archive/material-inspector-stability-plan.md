# Material Inspector Stability Fix — Plan d'action IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/material-inspector-stability-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-05.md).

- **Sujet** : stabiliser l'inspecteur de matériaux de l'éditeur (plus de reconstruction des rows à chaque édition, plus de rechargement après un save initié par l'inspecteur).
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun

## Résultat

Les cinq tâches sont ✅. `MaterialAssetInspectorPanel` construit ses contrôles une fois par asset et les met à jour par des bindings stables (`MGCheckBox`, `MGSlider`, `NumericField`, `ColorEditor`, `Vector3Editor`, `AssetSelector`, `MGComboBox`, `MGTextBox`), rafraîchit seulement la ligne modifiée et la preview (`MaterialPreviewViewport`), et un save de l'inspecteur ne recharge plus le panel ; `MaterialDependencyIndex` remplace le scan global des dépendances. Build éditeur Debug OK.

## Décisions

- E1 à E4 : rows construites une fois, bindings stables, rafraîchissement ciblé, pas de rechargement après save avec `MaterialDependencyIndex` ; sans ADR (architecture/format/API/backend).
- E5 : un commit par tâche et validation minimale ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- `CasaEngine.Tests` reste bloqué par des erreurs préexistantes dans `CasaEngine.Tests/Editor/MaterialEditorWorkspaceTests.cs` ; le plan ne dit pas si le smoke d'ouverture d'un material a été exécuté.
- Aucun point ouvert nommé.
