# Plan agent IA — Édition des propriétés d'une cutscene dans l'éditeur — résumé

> Plan terminé, réduit à ce résumé (ADR-0165). Version complète : `git show 8db18fc9:docs/tasks/archive/cutscene-property-editing-tasks.md`. Décisions relevées : [rapport de couverture](../../audits/docs-restructure-decision-coverage-03.md).

- **Sujet** : première tranche de l'éditeur de cutscenes : le document `.cutscene` devient éditable pour les propriétés des actions existantes (annuler, rétablir, état modifié, sauvegarde), l'arbre `RootAction` restant la seule source de vérité.
- **Période** : plan écrit et exécuté le 2026-11-17 ; recette refusée le 2026-11-18 sur l'ergonomie ; clôture le 2026-11-19 (« recette OK »).
- **Branche** : `chantier/cutscene-property-editing` (créée depuis `main` `c365b514`).
- **Fusion** : non précisé dans le plan ; « fusionné dans `main` et poussé » d'après le rapport de tri (`docs-restructure-plan-triage.md`).
- **ADR produites** : [ADR-0134](../../decisions/0134-cutscene-assets-are-edited-in-the-editor-on-their-action-tree.md) (D1 à D3, P1 à P11).
- **Documents** : [cutscene-editor.md](../../editor/cutscene-editor.md).

## Résultat

Services (`CasaEngine.EditorServices/Cutscenes/`) : `CutsceneActionPropertyEditor` (propriétés éditables de chaque type d'action, lecture et écriture depuis un texte), `CutsceneEditSession`, `SetCutsceneActionPropertyCommand`, `CutsceneLoadFidelity`, `CutsceneSaveGuard` (refus de sauvegarde pour action inconnue, erreur de format ou perte de chargement), cas `CutsceneAsset` dans `EditorAssetJsonSerializer`, `EditorAssetSaveSource.CutsceneEditorPanel`, `EditorHistoryContextKind.Cutscene`. Éditeur : `CutsceneAssetInspectorPanel` avec champs éditables, historique, `IsDirty`, `TrySaveLoadedAsset`, et câblage de `GameEditor` (titre, sauvegarde, fermeture). Dernier total de tests noté : 5891/5891 (T2.2). Aucun fichier de `CasaEngine/` runtime modifié.

## Décisions

- D1 à D3 : arbre seule source de vérité, réécriture canonique à la sauvegarde, sauvegarde refusée plutôt que destructive ; ADR-0134.
- D4, D5 : découpage en tranches, exécution autonome sans push ni fusion ; sans ADR (conduite de chantier).
- D6, D7 : aperçu en monde isolé et timeline en projection, reportés ; ADR-0135, ADR-0137.
- P1 à P11 : commande typée par modification, API additives, champs en texte, règle de fidélité au chargement, garde par relecture, pas de question à la fermeture ; ADR-0134 (P5 remplacé par ADR-0136, P8 par ADR-0143).
- E1 à E3, E5, E6 : noms exacts des API, couleur à trois composantes, mutateurs internes, écarts du panneau, câblage de `GameEditor` ; sans ADR (architecture/format/API/backend).
- E4 : les 14 fichiers `.cutscene` sans perte, nom du catalogue écrit ; ADR-0134. E7 : recette refusée puis acceptée ; sans ADR (conduite de chantier). E8 : remplacements de P5 et P8 ; ADR-0136, ADR-0143.

## Restes à faire et points ouverts

- O2 : la première sauvegarde de `loop.cutscene` change son `name` (« Sprite Loop » devient « SpriteLoop », D2).
- O3 : une chaîne de plus de 256 caractères ou avec saut de ligne s'affiche dans un champ vide puis remplace la valeur au retrait du focus (reporté, à corriger en tranche 2).
- O4 : perte de chargement remise en fin de liste par une annulation (ordre d'affichage seulement). O5 : un nombre hors limites (`1e40`) déjà dans un fichier pourrait se réécrire en `"Infinity"` (la garde relit le JSON en mémoire). O6 : le test `AClosedPanel_NoLongerFollowsTheHistory` passerait sans le désabonnement. O7 : Entrée possiblement ignorée par le test `args.IsHandled` du champ d'Animation2D, non vérifié dans l'éditeur.
- T3.2 : les étapes 1 à 5 de la recette n'ont pas été rejouées une à une devant l'agent.
- Hors périmètre : structure de l'arbre (tranche 2), sélecteurs d'entité, de sprite, de son, d'écran (tranche 3), aperçu et lecture (D6), timeline (D7), modification du runtime, du format ou du builder en lecture seule, correction d'une action de type inconnu depuis l'éditeur.
- O1 levé (P1 à P11 acceptés en bloc le 2026-11-19).
