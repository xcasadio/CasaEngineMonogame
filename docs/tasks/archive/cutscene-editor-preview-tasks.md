# Plan agent IA — Éditeur de cutscenes : aperçu du monde (tranche A) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-preview-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-02.md).

- **Sujet** : ouvrir un `.cutscene` montre un aperçu d'une copie isolée d'un monde du projet, avec une barre de transport (lecture, arrêt, redémarrage, choix du monde), et y joue le vrai `CutsceneDirector`.
- **Période** : plan écrit le 2026-11-18 ; clôturé le 2026-11-19 (recette de l'auteur acceptée, « recette OK »).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non précisé dans le plan (le triage `docs/audits/docs-restructure-plan-triage.md` indique : fusionné dans `main` et poussé).
- **ADR produites** : [ADR-0135](../../decisions/0135-the-cutscene-editor-previews-in-an-isolated-world-and-projects-the-tree-on-a-timeline.md) ; mention de remplacement ajoutée à [ADR-0014](../../decisions/0014-generic-timeline-base-for-the-editor.md) (décision 2).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md).

## Résultat

- Runtime : `MoveTo` échoue proprement (`Failed`) au lieu de lever une exception ; `ICutsceneEffectHost` et `CutsceneDirector.EffectHost` laissent un hôte fournir le son et les fondus et refuser les demandes adressées au jeu.
- `CasaEngine.EditorServices/Cutscenes/` : `CutscenePreviewWorldResolver`, `CutscenePreviewSettings`, `CutscenePreviewEffectHost`.
- `CasaEngine.Editor` : `CutscenePreviewSession`, `PreviewWorldDriver.Rebuild(Func<World>)`, `CutsceneAssetInspectorPanel` avec aperçu et barre de transport, option `--cutscene-preview-play`.
- Validation : `CasaEngine.Tests` 5925 verts, captures automatisées de `loop.cutscene` et `exit.cutscene`.

## Décisions

- D1 à D5 : arbre conservé, animations figées, effets globaux signalés, monde choisi automatiquement, temps en secondes et images (ADR-0135).
- D6, D7 : branche et validation à distance sur captures (sans ADR).
- P1 à P4, P7, P9 : `ICutsceneEffectHost`, `AllowGameRequest`, fin sur `ChangeWorld`, `MoveTo` qui échoue, reconstruction du monde, mention sur ADR-0014 (ADR-0135).
- P5 (ordre du choix du monde), P6 (`<projet>/.casaeditor/cutscene-preview.editor.json`) : sans ADR.
- P8 : tranche A partielle pour le son et les fondus (sans ADR ; suite dans ADR-0142).
- E1 à E7 : surcharges additives, panneau à constructeur conservé, option d'automatisation, composants `EditorServices` (sans ADR).

## Restes à faire et points ouverts

- O1 (résolution virtuelle du monde non appliquée), O2 (caméra de l'aperçu cadrée sur les entités), O3 (`FadeMusic` sans attente), O4 (coût d'un monde d'aperçu non mesuré) : non résolus dans le plan.
- Écarts sous T2.5 : « Would change the world » non affiché ; fondu non dessiné.
- Hors périmètre : tranches B à G, pause et déplacement, animations dans l'aperçu (D2), question « modifications non enregistrées » à la fermeture d'un onglet, changement du format `.cutscene`.
