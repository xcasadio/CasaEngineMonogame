# Plan agent IA — Éditeur de cutscenes : timeline en lecture seule (tranche C) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-timeline-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-03.md).

- **Sujet** : une timeline en lecture seule qui montre une cutscene dans le temps (calculée depuis l'arbre), avec tête de lecture suivant l'aperçu et sélection partagée avec l'arbre.
- **Période** : plan approuvé d'avance le 2026-11-18 ; clôture le 2026-11-19 (recette de l'auteur acceptée).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non fusionnée à la date de l'état vérifié du plan (2026-11-18) ; « fusionné dans `main` et poussé » d'après le rapport de tri (`docs-restructure-plan-triage.md`).
- **ADR produites** : [ADR-0137](../../decisions/0137-the-cutscene-timeline-is-a-read-only-projection-with-a-play-clock.md) (P1 à P14).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (section Timeline, diagnostics), [timeline-generic.md](../../editor/timeline-generic.md) (note sur les deux options du contrôle).

## Résultat

Runtime (ajouts seulement) : `CutsceneDirector.PlayElapsedSeconds`, `PlayElapsedFrames`, `ActionStarted`, `ActionEnded` (`CutsceneActionNotification`). Services : `CutsceneTimelineProjection` et `CutsceneTimelineLayout` (rangées, éléments datés, `MapPlayTime`), `CutscenePlayTimings` et `CutsceneActionTree.MapByShape` (durées mesurées). Éditeur : options de défilement vertical et de clic précis de `TimelineControl`, suivi de la lecture dans `CutscenePreviewSession`, panneau contextuel `CutsceneTimelinePanel` avec `CutsceneTimelineItemRenderer`, diagnostics d'automatisation, corrections de zoom et de hauteur de piste. Dernier total de tests noté : 6126/6126 (avant les corrections du 2026-11-18, sans total noté).

## Décisions

- D1 à D3 : arbre = modèle, timeline = projection en lecture seule, temps en secondes et images ; ADR-0137.
- D4, D5 : mode autonome sans push ni fusion, validation à distance sur captures ; sans ADR (conduite de chantier).
- P1 à P14 : panneau contextuel, horloge et notifications du directeur, règles de rangées, durées, `Repeat`, images à 60 par seconde, durées mesurées, règle non éditable, options du contrôle générique ; ADR-0137.
- E1 : API ajoutées au directeur ; ADR-0137.
- E2 à E9 : noms exacts des autres API, détails de projection, de relevé des durées, de clic précis, de session d'aperçu, de panneau et corrections après captures ; sans ADR.
- E10, E11 : groupe du bas hors périmètre, clôture du 2026-11-19 ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- O1 : la timeline de `loop.cutscene` tient-elle dans le groupe du bas (environ 250 px) ? Réduit par les corrections du 2026-11-18 (7 rangées visibles), mais écrit tel quel.
- O2 : `FadeMusic` n'attend pas en aperçu (pas de service de son) : barre à la durée déclarée, lecture plus rapide.
- O3 : boucle sans fin avec action de durée inconnue : rebouclage exact seulement après un premier tour.
- Limites : onglet du bas non visible sur la capture `83-reactivate` ; zoom maximal sur `exit.cutscene` ; aucun test unitaire de la session d'aperçu (T2.2) ; durée d'effet d'un `MoveSprite` fausse s'il est interrompu (P11).
- Hors périmètre : tête de lecture déplaçable, pause, pas à pas (tranche D) ; édition et placement libre sur la timeline (tranches E et F) ; courbes et images clés ; surbrillance de l'action en cours ; zoom vertical, repli et renommage des rangées ; changement du format ou de MGUI.
- O4 levé (P1 à P14 acceptés en bloc le 2026-11-19).
