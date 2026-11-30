# Plan agent IA — Timeline generique CasaEngine — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/timeline-generic-agent-plan.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-10.md).

- **Sujet** : faire évoluer `TimelineControl` (événements ponctuels) vers une base générique `Track`/`Item` réutilisable, validée par l'éditeur Animation2D seul.
- **Période** : non précisé dans le plan.
- **Branche** : non précisé dans le plan.
- **Fusion** : non précisé dans le plan.
- **ADR produites** : aucune par ce plan ; [ADR-0014](../../decisions/0014-generic-timeline-base-for-the-editor.md) porte ses décisions verrouillées (source citée : `docs/editor/timeline-generic.md`), sa décision 2 étant remplacée par [ADR-0135](../../decisions/0135-the-cutscene-editor-previews-in-an-isolated-world-and-projects-the-tree-on-a-timeline.md).
- **Documents** : [timeline-generic.md](../../editor/timeline-generic.md) (conception source du plan).

## Résultat

Toutes les tâches (1.1 à 1.3, 2.1 à 2.5, 3.1 à 3.3, 4.1, 4.2, 5.1, 5.2) sont ✅. Modèle `TimelineModel`/`TimelineTrack`/`TimelineItem` public, avec `Duration` et `TimelineItemKind` ; rendu par type, hit testing par zones, move et resize des items à durée ; abstractions `ITimelineEditPolicy`, `ITimelineAdapter`, `ITimelineItemRenderer`, `ITimelineContextMenuProvider`, `ITimelinePlaybackController`, `TimelineTimeUnit` ; Animation2D les branche sans changement de comportement (items `Instant`, snap désactivé). Validation : builds éditeur verts, 36 tests `~Timeline`/`~Animation2d` réussis.

## Décisions

- E1 à E5 : base générique validée par Animation2D seul, modèle `public sealed`, renommage jusqu'à l'API Animation2D, approche phasée, pas de modèle cutscene plat, ADR-0014 (E5 : décision 2 remplacée par ADR-0135).
- E6 : `TimelineEditOperation` abandonné, sans ADR.
- E7, E8 : règles d'agent, pas de régression de performance du viewport, sans ADR.
- E9 à E11 : renommages du modèle, du contrôle et de la couche Animation2D, avec ce qui n'est volontairement pas renommé (snapshots d'historique sérialisés), sans ADR.
- E12 à E15 : `Duration`/`Kind`, rendu par type, hit testing par zones, move et resize, sans ADR.
- E16 à E21 : policy d'édition, adapter qui remplace le câblage par événements, renderer, provider de menus, contrôleur de lecture, unité de temps, sans ADR.
- E22 : éléments hors périmètre, sans ADR.

## Restes à faire et points ouverts

- Smoke manuel `GameEditor` non exécuté (tâches 1.3, 2.5, 3.2).
- Rendu par blocs, zones de hit-test et move/resize exercés seulement par des items `Duration`, absents d'Animation2D ; snapping activable plus tard.
- `OnSelectionChanged` non appelé pour Animation2D ; sélection et presse-papier restés sur événements ; `Update` du contrôleur de lecture no-op.
- Objectif futur : supprimer la sous-classe `Animation2dTimelineControl` au profit d'un `TimelineControl` nu.
- Hors périmètre : projection de preview cutscene en lecture seule (prérequis : timing absolu dérivé de l'arbre, `CutsceneDirector` capable de `Seek`), audio timeline, renderers spécialisés, sélection multiple, undo/redo propre à la timeline, zoom vertical.
