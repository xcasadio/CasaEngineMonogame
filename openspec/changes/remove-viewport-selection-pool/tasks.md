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
- [ ] ⏳ 1.3 Supprimer la liste et lire le monde au clic (D1, D3). Fichiers : `Gizmo.cs`, `TransformGizmoComponent.cs`, `EditorViewportGizmoController.cs`, `WorldViewportPanel.cs` et `GameEditor.cs` (retrait de `RefreshPickingPool` et de `OnEntityVisibilityChanged`). Test rouge : `Editor/ViewportPickReadsWorldTests`, entité cachée par le code, racine remplacée, aucun parcours pour 1 000 entrées, un par clic, aucun adaptateur gardé hors de la sélection ; mêmes choix qu'avant pour un clic simple, Ctrl et Alt (test de caractérisation, vert avant et après). Docs : ADR-0591 et index, `docs/architecture/world-editing.md`. Commit : `refactor(gizmo)!: remove the selection pool`

## 2. Fin

- [ ] ⏳ 2.1 Refaire la mesure « cost » de l'audit et l'écrire ici ; relecture par un agent indépendant ; suite complète par groupes sous le chien de garde ; `openspec validate --all` ; `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the viewport selection`
- [ ] ⏳ 2.2 🧪 Essai de l'auteur (trois minutes, sur une copie de projet). Commit : `docs(openspec): record the author trial of the viewport selection`
  - **E1** Choisir deux objets avec Ctrl, les déplacer, annuler, refaire : les deux restent choisis.
  - **E2** Choisir un sous-composant dans l'Inspector, ajouter une entité par la commande distante ou en déposant un asset, revenir : pas d'objet perdu ni de gizmo au mauvais endroit.
  - **E3** Play puis Stop, supprimer plusieurs objets, annuler : la vue suit.

## Points ouverts

- Aucun. Q1 de `proposal.md` répondue le 2026-12-31 : toute la sélection est gardée après une commande sur plusieurs objets. Plan approuvé le même jour.

## Workflow follow-up

- Archiver après la fusion et l'essai, avant `pick-viewport-entities-precisely`.
