# Plan agent IA — Éditeur de cutscenes : pause, pas à pas et déplacement de la tête de lecture (tranche D) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-transport-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-03.md).

- **Sujet** : rendre la tête de lecture utilisable : pause, pas d'une image, clic et glisser dans la timeline pour aller à un instant (par relecture), `Stop` qui remet l'aperçu au départ, fin de lecture qui laisse la tête à la fin.
- **Période** : plan approuvé d'avance le 2026-11-18 ; phase 4 de corrections le 2026-11-18 ; clôture le 2026-11-19 (recette de l'auteur acceptée).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non fusionnée à la date de l'état vérifié du plan (2026-11-18) ; « fusionné dans `main` et poussé » d'après le rapport de tri (`docs-restructure-plan-triage.md`).
- **ADR produites** : [ADR-0138](../../decisions/0138-the-cutscene-preview-pauses-steps-and-seeks-by-replay.md) (P1 à P15), [ADR-0139](../../decisions/0139-the-cutscene-preview-shows-the-first-instant-and-keeps-the-world-live-after-the-end.md) (P16 à P18).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (section Transport, tête de lecture, temps 0, options d'automatisation) ; [timeline-generic.md](../../editor/timeline-generic.md) (option `rulerDragScrub`, déjà décrite par T2.4).

## Résultat

Services : `CutscenePreviewTransport` (modes `Running`, `Paused`, `Seeking`, pas fixes de 1/60 s, budget de 8 ms par frame, `GetStatus`), `ICutscenePreviewStepper`, `CutscenePlayTimings.Continue`. Éditeur : `CutscenePreviewSession` (`Pause`, `Resume`, `StepFrames`, `Seek`, `Rewind`), barre de transport du document (`Play` / `Pause`, `Stop`, `Restart`, images précédente et suivante), clic et glisser dans la règle (option `rulerDragScrub`), caméra gardée, options `--cutscene-preview-seek`, `--cutscene-preview-step`, `--cutscene-preview-stop`. Phase 4 : premier instant au temps 0, transport de retour en `Running` sans lecture, ligne d'état suivant le transport, options `--cutscene-edit-after-transport` et `--cutscene-preview-resume`. Runtime `CasaEngine/` non touché. Dernier total de tests noté : 6206/6206.

## Décisions

- D1 à D3 : arbre = modèle, pause et déplacement par relecture, temps en secondes et images ; ADR-0135, ADR-0137, ADR-0138.
- D4, D5 : mode autonome sans push ni fusion, validation à distance sur captures ; sans ADR (conduite de chantier).
- P1 à P15 : pause côté éditeur, relecture à pas fixes avec budget, logique dans `CasaEngine.EditorServices`, boutons, `Stop`, fin de lecture, clic et glisser dans la règle, caméra et mesures gardées, options d'automatisation, limites acceptées (pas de raccourci clavier, pas fixes) ; ADR-0138.
- P16 à P18 : ligne d'état suivant le transport, premier instant au temps 0, retour en `Running` sans lecture ; ADR-0139.
- P19 : options `--cutscene-edit-after-transport`, `--cutscene-preview-resume`, pas négatif ; sans ADR (architecture/format/API/backend).
- E1 à E4 : noms exacts des API introduites, constantes du transport, détails de session, analyse des options ; sans ADR (architecture/format/API/backend).
- E5 à E7 : texte du temps sous la rangée de boutons, ouverture de la phase 4 et tests réécrits, clôture du 2026-11-19 ; sans ADR (conduite de chantier).

## Restes à faire et points ouverts

- O1 : barre de transport à six éléments dans la largeur du document, jugée entière sur les captures mais écrite telle quelle.
- O2 : coût d'un retour en arrière sur un grand monde (reconstruction à chaque déplacement) à mesurer à la recette.
- O3 : caméra gardée (P11) non prouvable par capture, validée par relecture et recette.
- O7 : actions du temps 0 dans un `Parallel` non montrées (limite acceptée) ; O10 : recherche vers 0 juste après un `Play` ne montre pas le premier instant (automatisation seulement) ; O11 : une action dont l'effet démarre dans son attente (`FadeScreen`) n'a pas démarré au premier instant (à documenter).
- O8 : clics réels de l'auteur validés par sa recette ; O9 : nombre d'images réécrit au dixième de seconde, relâchement hors de la règle possiblement ignoré (reportés).
- Constats : aucun test ne construit `CutscenePreviewSession` ; remise à zéro d'`EndedByWorldChange` par `Rewind` validée par relecture seulement ; le viewport d'aperçu ne dessine pas le voile du `FadeScreen`.
- Hors périmètre : édition et placement libre sur la timeline (tranches E et F) ; raccourcis clavier, vitesse de lecture, boucle d'une plage ; son, fondus dessinés, entrées simulées (tranche G) ; retour en arrière par instantanés ; changement du format, du runtime ou de MGUI.
- O4, O5, O6 : levés ou corrigés (P1 à P19 acceptés en bloc le 2026-11-19 ; P18 ; P16).
