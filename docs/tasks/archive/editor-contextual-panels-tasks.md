# Plan d'implementation — Panels contextuels et selection globale — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 8db18fc9:docs/tasks/archive/editor-contextual-panels-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-04.md).

- **Sujet** : remplacer le layout spécial par type d'éditeur par un shell docking unique et des panels contextuels `Hierarchy`, `Inspector`, `Toolbox` alimentés par un contexte global.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune.
- **Documents** : [editor-workspace-layouts.md](../../editor/editor-workspace-layouts.md) (la tâche 5.2 met à jour la doc de layout ; le fichier exact n'est pas nommé dans le plan).

## Résultat

Toutes les tâches 1.1 à 5.3 sont ✅. Nouveaux types `EditorDocumentKind`, `EditorSelectionKind`, `EditorDocumentContext`, `EditorSelectionState`, `EditorContextService`, `ContextualDockPanelHost`, `EditorShellLayoutBuilder` ; `EditorWorkspaceManager` et les layouts par workspace supprimés. Vues world, screen et material branchées sur les trois panels ; ids `Hierarchy` et `Inspector` ; compteur de sélection simple. Build `CasaEngine.Editor.csproj` Debug réussi.

## Décisions

- E1 : shell unique et persistant, disposition fixe (sans ADR).
- E2, E3 : contexte global `EditorContextService`, panels contextuels et host (sans ADR).
- E4 : `EditorShellLayoutBuilder`, suppression du système de workspaces (sans ADR).
- E5 à E7 : vues par type de document, sélection globale à compteur, ids sémantiques (sans ADR).
- E8 : ajouter un éditeur = déclarer, publier, enregistrer ses vues (sans ADR).
- E9, E10 : règles d'exécution et validation par build cible (conduite de chantier, sans ADR).

## Restes à faire et points ouverts

- Aucun. Avertissements historiques `CS8632` du projet laissés, hors périmètre.
