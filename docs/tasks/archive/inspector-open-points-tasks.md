# Plan agent IA — Points ouverts O2 à O9 de l'adoption de l'Inspector — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show ada911242:docs/tasks/inspector-open-points-tasks.md`.

- **Sujet** : traiter les points ouverts O2 à O9 du plan [inspector-adoption-tasks.md](inspector-adoption-tasks.md) : geste d'historique du curseur, nombre illisible et nombres facultatifs de cutscene, réglages de l'Inspector, refus pendant le Play journalisés, « No limit » du son, marque « modifié » d'Animation2d, liaison de cutscene en propriétés.
- **Période** : 2026-12-13 au 2026-12-14.
- **Branches** : `chantier/inspector-open-points` (depuis `main` `a88f16457`), MGUI `feature/inspector-input-error` (depuis `b0101ebd`).
- **Fusion** : `main` et MGUI `develop`, poussés le 2026-12-14.
- **ADR produites** : [ADR-0318](../../decisions/0318-inspector-open-points-of-the-adoption.md) (numérotée ADR-0316 jusqu'à la fusion), MGUI ADR-0046 (`MGUI/Docs/decisions/0046-a-row-shows-why-a-typed-number-was-not-applied.md`), toutes deux `Accepted`.
- **Documents** : [editor-inspector.md](../../editor/editor-inspector.md).

## Résultat

Toutes les tâches (T0.1, T1.1 à T1.8, T2.1, T2.2) sont ✅. Revue `verifier` CONFIRMED sans constat P0 à P2 ; suite complète 12044/12044, MGUI 5379/5379, check-docs 0 violation ; chaque commit intermédiaire compile. Recette de l'auteur OK le 2026-12-14 sur SkinnedAnimationSample, CutsceneAudioLifetimeSample et SpriteCutsceneSample.

## Décisions

- D1 : un glissement de curseur est un geste (`EditorHistoryService.BeginGesture` / `EndGesture`), une entrée d'annulation par contexte.
- D2 : un nombre illisible montre « '<texte>' is not a number. » sous la ligne (MGUI ADR-0046).
- D3 : un nombre facultatif de cutscene non défini s'affiche vide (`EditorOptionalNumberValueEditor`) ; l'édition en cours est validée avant le changement de cutscene.
- D4 : les réglages de l'Inspector sont écrits par `GameEditor` (`Update` et `OnExiting`).
- D5 : une écriture de l'Inspector refusée pendant le Play est journalisée (`EditorHistoryService.RefuseWhileSuspended`).
- D6 : case « No limit » pour Max distance d'un son ; la liste des bus se recharge sans reconstruire l'arbre.
- D7 : les instantanés d'Animation2d ne portent plus la marque « modifié ».
- D8 : la cutscene et les rôles du composant de liaison sont des propriétés de l'Inspector, avec « (none) » et la valeur absente marquée « (missing) » et gardée.
- O5 et la première partie d'O6 du plan précédent : clos sans code, comportement voulu.

## Restes à faire et points ouverts

- O1 : les points ouverts du plan [inspector-control-tasks.md](../inspector-control-tasks.md) (fonctionnalités P2 du contrôle, O8, O10 à O13) restent ouverts.
- O3 (avis P4 du verifier, A2) : un geste ouvert (`EditorHistoryService.BeginGesture`) couvre tous les contextes ; ouvrir une autre transaction sur une pile déjà prise par le geste lèverait « A history transaction is already open. ». Aucun appelant ne le fait pendant un glissement.
- Avis P4 A1 : le refus de `CutsceneAssetInspectorPanel` pendant le Play garde son message de ligne sans journal (hors Inspector, voulu).
- Hors périmètre : boutons +/- des nombres ; affichage vide des autres sortes facultatives de cutscene (booléen, énumération, couleur, vecteur).
