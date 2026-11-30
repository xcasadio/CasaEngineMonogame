# Plan agent IA — Éditeur de cutscenes : édition de la structure à la souris (tranche E) — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-editor-structure-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-03.md).

- **Sujet** : construire et réorganiser une cutscene à la souris dans l'éditeur (déplacer par glisser-déposer, regrouper, dégrouper, couper, copier, coller, menu contextuel commun arbre et timeline), sans changer le format `.cutscene`.
- **Période** : plan écrit et approuvé d'avance le 2026-11-18 (mode AUTO) ; clôture le 2026-11-19 (recette de l'auteur acceptée).
- **Branche** : `chantier/cutscene-property-editing`.
- **Fusion** : non fusionnée à la date de l'état vérifié du plan (2026-11-18) ; « fusionné dans `main` et poussé » d'après le rapport de tri (`docs-restructure-plan-triage.md`).
- **ADR produites** : [ADR-0140](../../decisions/0140-the-cutscene-editor-edits-the-action-tree-structure-by-mouse.md) (P1 à P16).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md) (section « Structure editing », option `--cutscene-edit-ops`).

## Résultat

Services d'édition (`CasaEngine.EditorServices/Cutscenes/`) : `MoveCutsceneActionCommand`, `WrapCutsceneActionCommand`, `UngroupCutsceneActionCommand`, `CutsceneClipboard`, `CutsceneDropTargetResolver`. Éditeur : opérations du document dans `CutsceneAssetInspectorPanel`, `CutsceneActionMenu`, glisser-déposer dans `CutsceneOutlinerPanel.Drag.cs`, Suppr dans l'arbre, raccourcis globaux Ctrl+C/X/V/D routés vers la cutscene active, menu dans `CutsceneTimelinePanel`, option `--cutscene-edit-ops` (`CutsceneEditOperation`). T4.1 corrige le défilement vers la sélection (`EnsureItemVisible`) et épaissit le trait de dépôt. Dernier total de tests noté : 6393/6393. Captures de validation faites par automatisation ; recette réelle de l'auteur acceptée le 2026-11-19.

## Décisions

- D1 : l'arbre reste le modèle, la timeline en est une projection, format inchangé ; ADR-0135, ADR-0140.
- D2 : structure à la souris dans cette tranche, placement libre pour la tranche F ; ADR-0140.
- D3 : temps en secondes et en images ; ADR-0135, ADR-0137.
- D4, D5 : mode autonome sans push ni fusion, validation à distance sur captures ; sans ADR (conduite de chantier).
- P1 à P16 : déplacer, regrouper, presse-papiers, une action à la fois, glisser-déposer sans modifier MGUI, menu commun, clavier, sélection qui suit, automatisation, diagnostics ; ADR-0140.
- E1 : noms exacts des types et méthodes introduits (commandes, `CutsceneClipboard`, résolveur, `CutsceneEditOperation`) ; sans ADR.
- E2 : lignes, zone visible et pointeur calculés à l'écran, fichiers partiels `.Drag.cs` et `.Automation.cs` ; sans ADR.
- E4, E5 : précisions de P5 (bornes, profondeur du repère) et règles de refus de copier et couper ; sans ADR.
- E3, E6 à E9 : écart sur le fournisseur de menu d'Animation2D, sous-menus à deux niveaux sans repli, finition T4.1, clôture, `shortcut:` hors clavier brut ; voir le rapport.

## Restes à faire et points ouverts

- O1, O8 : glisser réel, clic droit réel et touches réelles (Ctrl+C, X, V, D, Suppr, Échap) jamais essayés dans l'éditeur lancé ; le repère « dans » n'a été vu qu'avec un arbre non défilé.
- O2 : collage d'une action nommant une entité absente du monde d'aperçu d'une autre cutscene : collée telle quelle, à confirmer.
- O3 : `CutsceneLoadLoss.Path` pas mis à jour quand l'action change de place (limite connue, documentée).
- O5 : un refus d'une entrée du menu ouvert depuis la timeline n'est affiché nulle part (reporté).
- O6 : clic droit relâché hors de l'arbre pouvant rouvrir le menu de l'action précédente (reporté, non reproduit).
- O7 : cosmétique reportée (messages « A ExitOnInput action… », carré du trait de dépôt débordant de 2 px, chemin long coupé dans l'Inspector).
- Hors périmètre : sélection multiple, glisser/étirer dans la timeline (tranche F), défilement et dépliage automatiques pendant un glisser, déplacement au clavier, palette de types, glisser entre documents, presse-papiers du système, changement du format ou du runtime.
- O4 levé (P1 à P16 acceptés en bloc le 2026-11-19).
