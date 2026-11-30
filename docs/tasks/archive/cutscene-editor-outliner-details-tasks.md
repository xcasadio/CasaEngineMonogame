# Plan agent IA — Éditeur de cutscenes : arbre des actions et détails typés (tranche B) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-outliner-details-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-02.md).

- **Sujet** : remplacer la colonne de champs texte du document `.cutscene` par un arbre des actions (panneau Hierarchy) et des détails à champs typés (panneau Inspector), avec ajout, suppression et duplication d'actions annulables.
- **Période** : plan du 2026-11-18 ; clôturé le 2026-11-19 (recette de l'auteur acceptée, « recette OK »).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non précisé dans le plan (le triage `docs/audits/docs-restructure-plan-triage.md` indique : fusionné dans `main` et poussé).
- **ADR produites** : [ADR-0136](../../decisions/0136-the-cutscene-editor-shows-an-outliner-and-typed-details-and-edits-the-structure.md).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (réécrit d'après le code livré).

## Résultat

- `CasaEngine.EditorServices/Cutscenes/` : métadonnées de sens et de bornes sur `CutsceneActionProperty`, `CutsceneReferenceOptions`, `CutsceneActionCatalog`, `CutsceneActionSummary`, `CutsceneActionTree`, `InsertCutsceneActionCommand`, `RemoveCutsceneActionCommand`.
- `CasaEngine.Editor` : `CutsceneOutlinerPanel` (Hierarchy), `CutsceneDetailsPanel`, `CutsceneNumberField`, `CutsceneTextCommitBinding` (Inspector) ; le document ne garde que transport, état et aperçu ; `CutsceneAssetInspectorPanelTests` réécrit.
- Options d'automatisation `--cutscene-select-action`, `--cutscene-add-action`, `--cutscene-reactivate`.
- Validation finale : `CasaEngine.Tests` 6068/6068 ; captures `40` à `44` regardées ; runtime, `Projects/` et MGUI non modifiés.

## Décisions

- D1, D2 : format inchangé, ajout, suppression et duplication dès cette tranche (ADR-0136) ; D3, D4 : mode autonome, validation sur captures (sans ADR).
- P1 à P10, P12 : disposition Hierarchy et Inspector, règle d'insertion, racine intouchable, valeurs par défaut, formes de référence, champs numériques et couleur, zones de texte conservées, lignes « Editor play mode », clic d'entité reporté (ADR-0136).
- P11 : tests du panneau réécrits sur la nouvelle structure (sans ADR).
- E1, E2 : sens et bornes des propriétés, catalogue des actions (ADR-0136) ; E3 à E10 : clonage par sérialisation, commandes de structure, opérations du document, panneaux, options d'automatisation, contournement du défaut de défilement de `MGTreeView` (sans ADR).

## Restes à faire et points ouverts

- O1 (liste des types plate, faute de groupes dans `MGComboBox<T>`), O2 (`ExitOnInput.inputs` en texte), O3 (largeur des panneaux, résumés longs coupés à droite) : non résolus dans le plan.
- Non couverts par un test : redémarrage de la lecture sur `DocumentChanged`, message sans monde d'aperçu, activation par clic d'onglet, liste d'entités d'un vrai monde d'aperçu, fermeture d'onglet.
- Hors périmètre : timeline et pause (tranches C et D), réordonner, glisser-déposer, copier-coller, sélection multiple (tranche E), clic d'entité dans l'aperçu, gizmo de destination, existence d'une entité dans tous les mondes, question « modifications non enregistrées », changement du runtime, du format `.cutscene` ou de MGUI.
