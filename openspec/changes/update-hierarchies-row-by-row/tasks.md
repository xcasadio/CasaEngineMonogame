# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

- **Avant de commencer** : accord de l'auteur sur ce plan et réponse à Q1. Branche `feat/hierarchy-rows` depuis `main`. Ordre adapté le 2026-12-31 : 1.1, 1.2, 2.1, 2.2, 3.1 ; la tâche 2.3, qui touche `GameEditor.cs`, attend la fin de `fix/protect-editor-documents`.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Builds** : `CasaEngine.Editor.MonoGame.sln` à chaque tâche ; aussi `CasaEngine.MonoGame.sln` et `MGUI/MGUI.sln` quand MGUI change. Builds en `-m:2`.
- **Tests ciblés** seulement, par classe ; suites complètes en 4.1, sous le chien de garde.
- **Documentation** : dans le commit de la tâche, avec les `README.md` et `docs/documentation-coverage.md` (S29).

## 1. MGUI

Chaque tâche fait un commit dans le sous-module (branche `feat/tree-rows`, depuis `develop`), puis un commit ici qui change la référence et ce fichier. Relire l'ADR libre sur toutes les branches de MGUI.

- [x] ✅ 1.1 Insérer une ligne à sa place et garder juste la liste des lignes visibles (D4). Fichiers : `MGTreeView.cs`, `MGTreeViewItem.cs`. Test rouge : `MGUI.Tests/Controls/MGTreeViewRowEditTests`, insertion au début, au milieu et à la fin, à la racine et sous un nœud, index hors limites, circularité refusée ; ligne retirée sous un nœud puis flèches du clavier ; 160 ajouts, une seule relecture de la liste ; triangle quand le premier enfant entre et le dernier sort. Docs MGUI : `docs/controls-architecture.md`. Commit MGUI : `feat(tree-view): insert a row at an index`. Commit ici : `chore(mgui): insert tree rows at an index`
- [x] ✅ 1.2 Décaler une ligne déjà placée au lieu de la recalculer (D4). Fichiers : `MGStackPanel.cs`, `MGElement.cs`. Commencer par relire les abonnés de `OnLayoutUpdated` et écrire ici le résultat. Test rouge : `MGUI.Tests/Architecture/StackPanelShiftTests`, première ligne retirée de 1 000 : aucune mise en page des suivantes ; mêmes rectangles qu'un calcul de zéro pour chaque élément (texte, image, grille, arbre ouvert, élément qui remplit la largeur) ; clic et survol à la nouvelle place ; ligne changée de taille ou invalide : calcul complet ; transition de mise en page : inchangée ; pile horizontale. Docs MGUI : ADR, `docs/layout-architecture.md`. Commit MGUI : `perf(layout): shift a laid out stack child instead of arranging it again`. Commit ici : `chore(mgui): shift laid out rows`
  - **Abonnés de `OnLayoutUpdated` relus (2026-12-31).** `MGTextBlock` (lignes selon la largeur seule), `MGGridSplitter` (selon la grille) : rien à changer. `MGGroupBox` (place l'en-tête selon `LayoutBounds`), `MGResizeGrip` (suit son hôte), `CutsceneOutlinerPanel`, `SystemOverviewCanvas`, `EffectDocumentSelection` (éditeur), l'exemple `Debug1` et tout abonné d'un jeu : aucune liste à tenir, **tout élément qui a un abonné autre que lui-même garde le calcul complet**, donc ils sont servis comme avant.
  - **Écarts au plan, choisis pour ne décaler que ce qui est prouvé** (ADR-0063 de MGUI ; 0061 est pris par `develop`, 0062 par une autre branche) : le décalage est limité aux types exacts `MGStackPanel`, `MGDockPanel`, `MGGrid`, `MGBorder`, `MGTextBlock`, `MGImage`, `MGRectangle`, `MGSpacer`, `MGSeparator`, `MGContentPresenter`, `MGTreeViewItem` et son triangle ; tout autre type, dont tout sous-type, est recalculé en entier. Un rectangle vide translaté reste vide (aussi pour un déplacement de fenêtre). `OnLayoutUpdated` n'est pas levé. Un commit MGUI de plus (`ca4daeb2`) rend au bouton du triangle sa visibilité privée, qu'un test de `ControlTemplateInfrastructureTests` exige (la tâche 1.1 l'avait changée).

## 2. Hiérarchie du monde

- [x] ✅ 2.1 Ne changer que les lignes des entités entrées et sorties (D1, D2). Fichiers : `EntitiesPanel.cs`. Test rouge : `EntitiesPanelTreeRebuildTests` renommé `EntitiesPanelRowUpdateTests`, un compteur interne de lignes construites remplaçant l'attente « une reconstruction » : un ajout à 1 000 entités, une ligne ; un retrait, zéro ; mêmes objets pour les autres ; groupe avec enfants ; entrée et sortie dans la même frame ; sortie puis entrée ; suppression annulée ; changement de parent ; sélection, nœud ouvert, défilement, choix d'une entité qui vient d'entrer ; résumé ; monde vidé ; autre monde ; panneau jamais affiché. Et `EntitiesPanelRandomEditTests` : 500 gestes tirés d'une graine fixe, comparés à une reconstruction. Docs : ADR-0595 et index, `docs/architecture/world-editing.md`, `docs/editor/world-editing.md`. Commit : `perf(editor): change only the hierarchy rows of the entities that enter or leave`
- [x] ✅ 2.2 Garder ces règles avec un filtre, et ne plus reconstruire pour une entité sans ligne (D2). Fichiers : `EntitiesPanel.cs`. Test rouge : `EntitiesPanelFilterTests`, entité du milieu qui se met à correspondre ; parent qui apparaît et disparaît avec son enfant ; entité entrée qui ne correspond pas : aucune ligne ; choix d'une entité cachée par le filtre : aucune reconstruction. Docs : `docs/architecture/world-editing.md`. Commit : `perf(editor): keep the hierarchy filter without building the tree again`
- [x] ✅ 2.3 Changer le nom et le gris d'une ligne sans la refaire (D2). Fichiers : `EntitiesPanel.cs`, `GameEditor.cs` (abonnement à `EntityVisibilityChanged`). Test rouge : `EntitiesPanelRowUpdateTests`, renommage simple et double, crochets dans un nom, entité cachée avec ses enfants puis montrée, visibilité changée par le code vue au changement suivant : zéro ligne construite. Docs : `docs/architecture/world-editing.md`. Commit : `perf(editor): rename and dim a hierarchy row in place`

## 3. Hiérarchie d'un asset d'entité

- [x] ✅ 3.1 Même règle, et rien après une commande qui ne touche pas l'arbre (D3). Fichiers : `EntityAssetHierarchyPanel.cs`. Test rouge : `EntityAssetHierarchyRowTests`, ajout, retrait et renommage à 400 enfants ; petit-enfant ; `SetEditorPanel` avec le même document : zéro ligne ; document rechargé : reconstruit ; sélection, nœuds ouverts, défilement ; ancien document plus écouté. Docs : `docs/editor/world-and-entities-editor.md` si elle change, `docs/architecture/world-editing.md`. Commit : `perf(editor): change only the rows of an entity asset hierarchy`

## 4. Fin

- [x] ✅ 4.1 Mesurer (tableau « Cible et preuve » de `design.md`, deux passages, icônes comprises), écrire les chiffres ici ; relecture par un agent indépendant ; suites MGUI et moteur par groupes sous le chien de garde ; `openspec validate --all` ; `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the hierarchy rows`
  - **Q2 répondue (auteur, 2026-12-31)** : les temps mesurés sont acceptés, retrait de la première ligne 11 à 14 ms et ajout environ 1,1 ms à 1 000 entités ; cibles ajustées dans `design.md`.
  - **Suites faites le 2026-12-31** sur `b30b2012f` (MGUI `44a913d5`), par groupes sous le chien de garde, tests graphiques compris et en série : moteur 42 groupes, 23421 réussis, 0 échec, 1 ignoré ; `MGUI.Tests` 23 groupes, 5739 réussis, 0 échec ; aucun arrêt du chien de garde, aucune relance. `openspec validate --all` et `check_docs.py --strict` sans erreur.
  - **Relecture indépendante faite (2026-12-31)**, 2 majeurs et 4 mineurs, corrigés : mesure gardée sous une hauteur illimitée, `ScrollIntoView` (haut du contenu, attente de la mise en page), `MGGrid` arrangée en entier (ses largeurs de colonnes suivent les mesures : écart de 2 px de la graine 181) et grille sans place inchangée. Les suites par groupes ont été faites ensuite (ci-dessus).
  - **Mesures** (banc hors dépôt, Debug, 1 000 entités, icônes comprises, médianes en ms avec mise en page, deux passages ; charge de 22 à 25 % au départ, jusqu'à 80 % ensuite). « Avant » : le même banc sur le code d'avant les corrections de la relecture.

    | Geste | Cible | Avant les corrections | Après |
    |---|---:|---:|---:|
    | Une entité ajoutée | < 1 | 1,01 / 0,93 | 1,10 / 1,07 |
    | Retirée, la première | < 10 | 52,1 / 53,8 | **11,8 / 10,8** |
    | Retirée, au milieu | < 10 | 25,5 / 25,2 | 4,9 / 5,1 |
    | Retirée, la dernière | < 10 | 0,52 / 0,53 | 0,67 / 1,04 |
    | Retirée, au hasard | < 10 | 19,8 / 20,0 | 3,9 / 5,0 |
    | Un nom changé | < 1 | 0,47 / 0,53 | 0,50 / 0,57 |
    | 160 retirées et 160 ajoutées | < 80 | 81,3 / 82,3 | 54,0 / 51,9 |

    Travail du panneau seul, après : ajout 0,25 à 0,28, retrait 0,07 à 0,13, nom 0,07 à 0,08, 160 et 160 environ 32 : cibles tenues.
- [ ] ⏳ 4.2 🧪 Essai de l'auteur (cinq minutes, sur une copie de projet). Commit : `docs(openspec): record the author trial of the hierarchy rows`
  - **E1** Grand monde : ajouter, dupliquer, supprimer la première entité, annuler. Pas de pause ; la liste ne saute pas ; les nœuds ouverts le restent.
  - **E2** Taper un filtre, renommer une entité pour qu'elle corresponde, puis plus : la ligne vient et part à sa place.
  - **E3** Play dans un jeu qui crée des ennemis ou des effets, hiérarchie visible : fluide ; Stop rend la liste d'avant.
  - **E4** Ouvrir quelques écrans d'un jeu et des panneaux de l'éditeur, redimensionner et replier : rien de décalé ni de superposé (changement de MGUI).
  Au 2026-12-31, les gestes 10 (E2), 6 (E3), 7 et 11 (E4) sont OK ; E1 (ajouter, dupliquer, supprimer la première entité d'un grand monde, annuler) n'a pas été essayé, la tâche reste ouverte.

## Points ouverts

- **Q2 (tâche 4.1), répondue le 2026-12-31** : l'auteur accepte les temps mesurés, sans optimisation de plus.
- Q1 de `proposal.md` répondue le 2026-12-31 : MGUI peut changer (insertion d'une ligne et décalage, cible de 10 ms à 1 000 entités). Plan approuvé le même jour.

## Workflow follow-up

- Fusionner `feat/tree-rows` dans `develop` de MGUI avant la fusion ici, sur demande de l'auteur. Archiver ensuite avec `openspec-archive-change`.
