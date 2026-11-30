# Content Browser — Plan de tâches pour agent IA — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/content-browser.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-01.md).

- **Sujet** : navigateur de contenu façon Unity ou Unreal, implémenté dans le moteur avec les contrôles MGUI existants.
- **Période** : non précisé dans le plan
- **Branche** : non précisé dans le plan
- **Fusion** : non précisé dans le plan
- **ADR produites** : aucune
- **Documents** : aucun

## Résultat

Les 16 tâches sont ✅. Dossier `ContentBrowser/` (modèle `ContentItem` et `ContentItemType`, `FileSystemScanner`, `ContentBrowserPanel` en `MGDockPanel` avec `MGTreeView`, `GridView` et `DetailView` derrière `IContentView`, barre d'outils avec breadcrumb et recherche, menus contextuels, tooltips, renommage en place, drag-and-drop, raccourcis clavier, `FileOperationService`, `ThumbnailCache` LRU, `ContentBrowserConfig` et événements publics, style, tests).

## Décisions

- E1 : implémenté dans le moteur, pas dans MGUI ; sans ADR.
- E2, E4, E5 : correspondance des contrôles MGUI, éléments composés à la main, structure et `IContentView` ; sans ADR.
- E3 : prérequis `update-mgui.md` ; sans ADR.
- E6 à E9 : drag-and-drop, opérations fichiers avec `FileSystemWatcher`, cache de thumbnails, API publique ; sans ADR.
- E10 : un commit par tâche ; sans ADR.

## Restes à faire et points ouverts

- Aucun. Incohérence interne notée : la tâche 10 crée `ContentDragHandler.cs`, le schéma final nomme `DragDropManager.cs`.
