# Recette de l'auteur — Éditeur de cutscenes visuel (tranches A à G) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-recette.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-02.md).

- **Sujet** : liste de gestes à essayer dans l'éditeur lancé (clics, glisser, clavier, son réels), tranche par tranche, pour les tranches A à G de l'éditeur de cutscenes.
- **Période** : recette acceptée le 2026-11-19 ; date d'écriture de la liste non précisée dans le plan.
- **Branche** : `chantier/cutscene-property-editing` (tête `80c70fcc` ou plus récente).
- **Fusion** : non précisé dans le plan (le triage `docs/audits/docs-restructure-plan-triage.md` indique : recette faite par l'auteur, archivée).
- **ADR produites** : aucune (renvoie à [ADR-0136](../../decisions/0136-the-cutscene-editor-shows-an-outliner-and-typed-details-and-edits-the-structure.md), [ADR-0137](../../decisions/0137-the-cutscene-timeline-is-a-read-only-projection-with-a-play-clock.md), [ADR-0138](../../decisions/0138-the-cutscene-preview-pauses-steps-and-seeks-by-replay.md), [ADR-0140](../../decisions/0140-the-cutscene-editor-edits-the-action-tree-structure-by-mouse.md), [ADR-0141](../../decisions/0141-the-cutscene-format-gains-an-at-action-and-the-timeline-places-actions-in-time.md), [ADR-0142](../../decisions/0142-the-cutscene-preview-draws-fades-simulates-an-input-and-plays-sound-on-demand.md) et [ADR-0143](../../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md)).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (documentation d'usage).

## Résultat

- Sections A à G : aperçu, arbre et détails typés, timeline, pause et tête de lecture, édition de la structure, placement dans le temps, aperçu plus fidèle (voile, entrée simulée, son, vidéo sur sprite), sur `Projects/SpriteCutsceneSample` (`loop.cutscene`, `exit.cutscene`, `stagger.cutscene`).
- Résultat du 2026-11-19 : recette acceptée (« recette OK ») ; arbitrages P des plans acceptés en bloc (« Acceptés en bloc »).
- Écart signalé : un document modifié se fermait sans question, traité par `editor-unsaved-documents-tasks.md` (ADR-0143).

## Décisions

- E1, E2 : liste de gestes et consignes de préparation, dont ne pas enregistrer les fichiers du sample (sans ADR).
- E3 à E8 : six arbitrages à confirmer, un par plan B à G (ADR-0136, 0137, 0138, 0140, 0141, 0142).
- E9 : recette acceptée, arbitrages acceptés en bloc, fusion et push laissés à l'auteur (sans ADR) ; E10 : écart de fermeture d'un document modifié (ADR-0143) ; E11 : limites connues à ne pas signaler (sans ADR).

## Restes à faire et points ouverts

- Aucune case cochée dans le fichier ; seul le résultat global est écrit.
- Recette de `editor-unsaved-documents-tasks.md` (ADR-0143) à faire.
- Non expliqué : un onglet fermé au clic du milieu de la souris, à réessayer sur la version courante.
- Mesure demandée : lenteur d'un glisser vers l'arrière de la tête de lecture sur un grand monde.
- Son non écouté sur un sample du dépôt (demande une cutscene d'un projet de l'auteur).
