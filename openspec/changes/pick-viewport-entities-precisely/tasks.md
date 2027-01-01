# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- **Avant de commencer** : accord de l'auteur et réponse à Q1. Branche `feat/precise-viewport-pick` depuis `main`, après la fusion et l'archive de `remove-viewport-selection-pool`.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Builds** : `CasaEngine.Editor.MonoGame.sln`, en `-m:2`, à chaque tâche.
- **Tests ciblés** : la classe citée, puis dans `CasaEngine.Tests.Editor` les classes `Gizmo*`, `Viewport*`, `HiddenEntit*` et `StaticModelPartPickerTests`. Suite complète en 3.1 seulement.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et `docs/documentation-coverage.md` (S29).

## 1. Trouver

- [x] ✅ 1.1 Ajouter `ViewportEntityPicker` : la liste triée des entités sous un rayon (D1). Fichiers : `ViewportEntityPicker.cs`, `StaticModelPartPicker.cs` (test d'un seul composant), `EditorDrawnBounds.cs` (« dessine quelque chose »). Test rouge : `Editor/ViewportEntityPickerTests`, barre tournée, trou, face cachée, échelle négative, maillage loin de la racine, sous un corps physique, volume et pièce autour de la caméra, maillage animé posé, sprite, carte de tuiles, asset absent, entité enfant, entité cachée, vue orthographique, égalité de distance ; et un cas par sorte de composant de scène, par réflexion. Validation : temps d'un clic à 10 000 entités et sur le plus gros modèle du dépôt, écrit ici ; au-delà de 16 ms, ⚠️. Docs : aucune, rien n'est encore visible. Commit : `feat(editor): find the entities drawn under the pointer`
  - **Temps d'un clic mesuré (2026-12-31, Debug, hors dépôt, médiane de 101, deux passes)** : 10 000 entités vides 3,3 ms ; 10 000 modèles statiques d'un quad 8,5 à 9,9 ms (maximum 15,4 ms ; premier appel, compilation à la volée comprise, 13 à 18 ms sur trois passes) ; `waving-grid.staticModel`, le plus gros modèle statique du dépôt, 1 152 triangles, 0,08 ms ; `kid_walk.glb`, le plus gros maillage animé, 10 039 sommets, 0,03 ms. Sous la limite de 16 ms en médiane.

## 2. Choisir

- [x] ✅ 2.1 Faire passer le clic simple et Ctrl par cette liste, et retirer le choix de `Gizmo` (D2, D3, D5). Alt garde sa règle actuelle jusqu'à 2.2, écrite sur la nouvelle liste. Fichiers : `EditorViewportGizmoController.cs`, `Gizmo.cs`, `TransformGizmoComponent.cs`. Test rouge : `Editor/ViewportClickSelectionTests`, clic précis par le vrai contrôleur, clic dans le vide, icône devant une entité, axe du gizmo, poignée de composant, une seule annonce par clic ; Ctrl et Maj : test de caractérisation des cas de l'audit (V9), vert avant et après. Docs : ADR-0592 (refus du point 4 compris) et index, `docs/editor/world-editing.md`, `docs/editor/viewport-camera-controls.md`, `docs/architecture/world-editing.md`. Commit : `feat(editor)!: select what is drawn under the pointer`
- [x] ✅ 2.2 Retirer un seul objet avec Alt+clic, sans rien ajouter (D3). Fichiers : `EditorViewportGizmoController.cs`. Test rouge : `ViewportClickSelectionTests`, `a,b` choisis et `c` derrière ; objet principal retiré, les autres restent ; rien de choisi dessous ; icône ; Ctrl et Alt ensemble ; vue 3D sans effet. Docs : `docs/editor/editor-2d-viewport.md`, `docs/editor/viewport-camera-controls.md`, `docs/editor/world-editing.md`, `docs/architecture/world-editing.md` (limite D11 retirée). Commit : `fix(editor): remove only the nearest selected object with Alt and click`
- [x] ✅ 2.3 Passer à l'objet derrière quand on reclique au même endroit (D4). Fichiers : `ViewportClickCycle.cs`, `EditorViewportGizmoController.cs`. Test rouge : `Editor/ViewportClickCycleTests`, trois objets et retour au premier, seuil juste dessous et juste dessus, dérive de plusieurs petits pas, caméra bougée, zoom 2D, chaque remise à zéro de D4, objet supprimé entre deux clics, un seul objet avec un sous-composant tenu, poignée du gizmo sous le pointeur, vue 2D à l'appui. Docs : `docs/editor/world-editing.md`, `docs/editor/viewport-camera-controls.md`, `docs/editor/editor-2d-viewport.md`. Commit : `feat(editor): select the object behind when the same place is clicked again`

## 2 bis. Corrections de relecture (revue-selection-2026-12-31)

- [x] ✅ R2 (S2) Le composant gardé par l'Inspector est effacé quand la vue annonce une entité, sauf s'il reste le premier objet de la vue. Test : `Editor/ViewportInspectorPartTests`, par les vrais gestionnaires de `GameEditor` et `EditorSelection`.
- [x] ✅ R1 (S1) À distance égale, l'ordre du rendu ; sprite testé sur son plan. Test : `Editor/ViewportEntityPickerTests`.
- [x] ✅ R4 (S4) La couche `Background` vient après tout, dans les deux choix.
- [x] ✅ Rm (m1 à m5) Modèle aplati, ensemble au lieu d'une liste, plan lointain, sprite face à la caméra, commentaires.
- [x] ✅ R3 (S3) Une entité désactivée ne se choisit pas dans la vue, icône comprise ; ses poignées marchent quand elle est choisie dans la Hierarchy. Tests : `Editor/ViewportEntityPickerTests`, `Editor/ViewportClickSelectionTests`.
- [x] ✅ Rt Tests d'Échap et du clic par `Update` (`Editor/ViewportUpdateClickTests`), limite du feuillage, question S3.

- **Temps d'un clic remesuré après ces corrections (2026-12-31, Debug, hors dépôt, médiane de 101, deux passes, calcul de la liste seul)** : 10 000 entités vides 3,2 à 3,3 ms ; 10 000 modèles d'un quad 9,1 à 9,5 ms (maximum 18,2 ms ; premier appel 15,5 à 17,0 ms) ; `waving-grid.staticModel` 0,07 ms ; `kid_walk.glb` 0,02 ms. Cas ajouté, 10 000 modèles **tous sous le pointeur** : 17,3 à 17,4 ms (maximum 38,7 ms, 2,1 Mo par clic), au-dessus de la limite de 16 ms dans ce cas rare.

## 2 ter. Vérification des corrections (revue-corrections-2026-12-31)

- [x] ✅ V (N1 à N4) Sprites translucides de Z différents par la règle de tri partagée avec le rendu (`SpriteDrawSort`), entité à plusieurs sprites comptée par celui du dessus, sprite animé testé dans le plan XY, modèle sous un parent aplati. Tests : `Editor/ViewportEntityPickerTests`. Coût d'un clic remesuré (Debug, deux passes) : 10 000 modèles 6,7 à 8,1 ms médian ; 10 000 entités 3,1 à 3,7 ms ; 10 000 modèles tous sous le curseur 17,1 à 18,9 ms et 3,3 Mo (2,2 Mo avant).

## 3. Fin

- [x] ✅ 3.1 Relecture par un agent indépendant ; suite complète par groupes sous le chien de garde ; `openspec validate --all` ; `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the precise pick`
  - Relecture indépendante : `revue-selection-2026-12-31.md` (les deux changements, `c5570e411..865ea6e12`) puis `revue-corrections-2026-12-31.md` (`865ea6e12..9a32dbf57`), hors dépôt dans `E:\temp-ai\CasaEngineMonogame\`.
  - Suite moteur complète à `e0f6d9ba3` (branche `integration/viewport-selection`), 42 groupes sous le chien de garde : 23 654 réussis, 0 échec, 1 ignoré ; les deux solutions compilent sans erreur. MGUI non relancé : son pointeur (`04ab87fa`) est celui d'`origin/main`. `openspec validate --all` sans échec, `check_docs.py --strict` sans violation.
- [x] ✅ 3.2 Essai de l'auteur (cinq minutes, sur une copie de projet). Commit : `docs(openspec): record the author trial of the precise pick`
  - **E1** Vue 3D, dans une pièce : cliquer un meuble, puis à côté d'un objet tourné.
  - **E2** Trois objets empilés : quatre clics au même endroit, hors du gizmo ; puis bouger la caméra et recliquer.
  - **E3** Cliquer une lumière, une caméra, un volume, une entité vide, un personnage animé, un sprite.
  - **E4** Vue 2D : choisir deux objets avec Ctrl, Alt+clic sur l'un ; l'autre reste, rien ne s'ajoute.
  - **E5** Ctrl+clic sur un objet déjà choisi : comme avant, il reste choisi.
  - Essai joué par l'agent à la place de l'auteur ; captures jugées et acceptées par l'auteur le 2027-01-01. E1, E2, E4, E5 et E3 (lumière, caméra, entité vide, personnage animé, sprites) joués avec des clics rejoués dans l'éditeur (`essai-selection-clic-*`). Le clic sur un volume n'a pas été joué : voir 3.3.
- [ ] ⏳ 3.3 Cliquer un volume dans la vue (reste de E3, non joué : la scène d'essai n'en avait pas).

## Points ouverts

- Q1 de `proposal.md` répondue le 2026-12-31 : une poignée du gizmo garde la priorité. Plan approuvé le même jour.
- S3 de la relecture répondue par l'auteur le 2026-12-31 : une entité désactivée ne se choisit pas par un clic dans la vue, elle se choisit dans la Hierarchy ; une entité cachée reste cliquable quand l'éditeur la montre. Corrigé (R3).

## Workflow follow-up

- Archiver après la fusion et l'essai.
