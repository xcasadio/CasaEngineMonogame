# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- **Avant de commencer** : accord de l'auteur et réponse à Q1. Branche `refactor/viewport-selection-pool` depuis `main`, après la fusion de `update-hierarchies-row-by-row`.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Builds** : `CasaEngine.Editor.MonoGame.sln`, en `-m:2`, à chaque tâche.
- **Tests ciblés** : la classe citée, puis `CasaEngine.Tests.Editor`, classes `Gizmo*`, `ViewportHandle*`, `HiddenEntit*` et `ViewportDrop*`. Suite complète en 2.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et `docs/documentation-coverage.md` (S29).

## 1. Sélection

- [x] ✅ 1.1 Garder la sélection quand le monde change (D2). Fichiers : `EditorViewportGizmoController.cs`, `WorldViewportPanel.cs`. Test rouge : nouveau `Editor/ViewportSelectionWorldEventsTests`, une ligne du tableau D2 par test, avec le vrai panneau et le vrai contrôleur : sélection multiple, sous-composant, déplacement en cours, enfant choisi dont le parent sort, monde vidé, poignée choisie. Docs : `docs/editor/world-editing.md`, `docs/architecture/world-editing.md`. Commit : `fix(editor): keep the viewport selection when another entity enters or leaves`
- [x] ✅ 1.2 Garder la sélection après une commande (D2, Q1 ; si l'auteur refuse, la tâche est retirée avec son exigence). Fichiers : `EditorViewportGizmoController.cs`. Test rouge : `ViewportSelectionWorldEventsTests`, deux objets déplacés puis relâchés, annulation, autre objet choisi dans la hiérarchie (il remplace tout), dépôt annulé (`ViewportDropUndoSelectionGpuTests` reste vert). Docs : `docs/architecture/world-editing.md`. Commit : `fix(editor): keep the whole viewport selection after a command`
- [x] ✅ 1.3 Supprimer la liste et lire le monde au clic (D1, D3). Fichiers : `Gizmo.cs`, `TransformGizmoComponent.cs`, `EditorViewportGizmoController.cs`, `WorldViewportPanel.cs` et `GameEditor.cs` (retrait de `RefreshPickingPool` et de `OnEntityVisibilityChanged`). Test rouge : `Editor/ViewportPickReadsWorldTests`, entité cachée par le code, racine remplacée, aucun parcours pour 1 000 entrées, un par clic, aucun adaptateur gardé hors de la sélection ; mêmes choix qu'avant pour un clic simple, Ctrl et Alt (test de caractérisation, vert avant et après). Docs : ADR-0591 et index, `docs/architecture/world-editing.md`. Commit : `refactor(gizmo)!: remove the selection pool`

## 2. Fin

- [x] ✅ 2.1 Refaire la mesure « cost » de l'audit et l'écrire ici ; relecture par un agent indépendant ; suite complète par groupes sous le chien de garde ; `openspec validate --all` ; `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the viewport selection`
  - **Mesure « cost » faite (2026-12-31, à `1c0dd9d7c`)**, banc de l'audit repointé (hors dépôt, `E:\temp-ai\CasaEngineMonogame\viewport-pick-20261231\bench`, Debug, deux passes, charge processeur lue à 17 % après). Une entité qui entre : 0,001 à 0,002 ms et 0 Ko avec 0, 1 ou 3 vues, de 100 à 10 000 entités. 160 retraits puis 160 ajouts : 1 000 entités, 0,3 à 0,6 ms et 0,1 à 0,2 Mo (avant : 41 à 96 ms et 19 à 57 Mo) ; 10 000 entités, 0,3 à 1,0 ms et 0,1 à 0,2 Mo (avant : 305 à 1 171 ms et 247 à 739 Mo). Ce sont les valeurs « 0 vue » de la section 3 de l'audit.
  - **Mesure « cost » refaite à `e0f6d9ba3`** (le contrôleur de la vue a changé depuis), même banc, Debug, deux passes, charge processeur lue à 20 % après. Une entité qui entre : 0,001 à 0,002 ms et 0 Ko. 160 retraits puis 160 ajouts : 1 000 entités, 0,2 à 0,5 ms et 0,1 à 0,2 Mo ; 10 000 entités, 0,3 à 0,9 ms et 0,1 à 0,2 Mo. Sorties : `E:\temp-ai\CasaEngineMonogame\viewport-selection-final-20261231\cost-1.txt` et `cost-2.txt`.
  - Relecture indépendante : `revue-selection-2026-12-31.md` (les deux changements, `c5570e411..865ea6e12`) puis `revue-corrections-2026-12-31.md` (`865ea6e12..9a32dbf57`), hors dépôt dans `E:\temp-ai\CasaEngineMonogame\`.
  - Suite moteur complète à `e0f6d9ba3` (branche `integration/viewport-selection`), 42 groupes sous le chien de garde : 23 654 réussis, 0 échec, 1 ignoré ; les deux solutions compilent sans erreur. MGUI non relancé : son pointeur (`04ab87fa`) est celui d'`origin/main`. `openspec validate --all` sans échec, `check_docs.py --strict` sans violation.
- [x] ✅ 2.2 Essai de l'auteur (trois minutes, sur une copie de projet). Commit : `docs(openspec): record the author trial of the viewport selection`
  - **E1** Choisir deux objets avec Ctrl, les déplacer, annuler, refaire : les deux restent choisis.
  - **E2** Choisir un sous-composant dans l'Inspector, ajouter une entité par la commande distante ou en déposant un asset, revenir : pas d'objet perdu ni de gizmo au mauvais endroit.
  - **E3** Play puis Stop, supprimer plusieurs objets, annuler : la vue suit.
  - Essai joué par l'agent à la place de l'auteur ; captures jugées et acceptées par l'auteur le 2027-01-01. E1, E2 (ajout par glisser-déposer) et E3 joués avec des clics et des touches rejoués dans l'éditeur (`essai-selection-clic-E7`, `-E8-*`, `-E9`).

## Points ouverts

- Aucun. Q1 de `proposal.md` répondue le 2026-12-31 : toute la sélection est gardée après une commande sur plusieurs objets. Plan approuvé le même jour.

## Workflow follow-up

- Archiver après la fusion et l'essai, avant `pick-viewport-entities-precisely`.
