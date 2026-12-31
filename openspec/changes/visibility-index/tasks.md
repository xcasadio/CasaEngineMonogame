# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

**Plan approuvé par l'auteur le 2026-12-31**, avec une décision : le réglage « Spatial Policy » est retiré de l'éditeur (design D1). Branche dédiée, créée depuis `main` à jour. Un lot peut être livré seul ; l'ordre des lots ne change pas.

Validation commune, non répétée :

- build de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln` ;
- tests ciblés avec `--filter`, jamais la suite complète ; tests `[GpuFact]` en série ;
- chaque test d'un défaut est lancé **avant** le correctif et son échec est noté sous la tâche. Un test qui arrête le processus se lance seul, et entre dans le commit du correctif ;
- `python -I Tools/check_docs.py --strict` si un document change ;
- numéro d'ADR vérifié libre sur toutes les branches avant création.

## 1. Corrections

- [x] ✅ 1.1 Reproduire dans l'éditeur le modèle statique déplacé. Commit : `docs(openspec): record the moved static model in the editor`.
  - Copie d'un projet d'exemple sous `E:\temp-ai\CasaEngineMonogame\`, éditeur lancé avec `--remote`. Déplacer un modèle statique loin de sa place, cadrer la nouvelle, capturer. Refaire après rechargement du monde.
  - Noter ici ce que l'on voit. Si le modèle ne disparaît pas, chercher pourquoi avant 1.3 et corriger le plan.
  - Aucun code. Documentation impact: None, c'est un constat.
  - **Constat (2026-12-31, commit `974d1324a`)**, copie de `Projects/PerspectiveCameraSample`, modèle statique `box`, pilotage `--remote` seul (`property.set`, `capture.viewport`), vue par défaut de l'éditeur, qui ne se recadre pas à distance :
    - modèle enregistré en (-5000, 0, 0), éditeur relancé, puis modèle ramené devant la caméra en (-2, 1.7, 2.1) : **il n'est pas dessiné**, seuls le cadre de sélection et le gizmo apparaissent ;
    - après `project.save` puis `world.open` du monde déjà ouvert : toujours pas dessiné ;
    - après `project.save` et redémarrage de l'éditeur : dessiné.
    Le défaut O4 de l'audit est donc confirmé dans l'éditeur.
- [x] ✅ 1.2 Mesurer le coût du test par entité et choisir le chemin (design D1). Commit : `docs(openspec): record the cost of checking the bounds of every entity`.
  - Programme jetable hors du dépôt, supprimé ensuite ; ses chiffres et son cœur sont gardés dans `design.md`. Machine calme, sinon le dire.
  - Seuil : 0,1 ms pour 10 000 entités immobiles. Aucun code du dépôt.
  - Documentation impact: None.
  - **Résultat** : surcoût médian de 0,15 ms à cache chaud et de 1,7 ms à cache vidé, PC partagé et bruité ; au-dessus du seuil dans tous les cas, donc **la liste** (design D1).
- [x] ✅ 1.3 Réindexer tout objet déplacé, par le chemin choisi, avec ADR-0572. Commit : `fix(world): follow every entity that moves in the spatial index`.
  - Fichiers : `World.cs`, `EntityPolicies.cs` (doc XML), `EntityDetailsPanel.cs`, et `SceneComponent.cs` si la liste est choisie.
  - Décision du 2026-12-31 : la ligne « Spatial Policy » quitte l'Inspector et le texte de « Effective runtime policy » ; aucune aide n'est ajoutée, pas d'`[Obsolete]`. La clé `spatial_policy` et l'API du runtime ne changent pas.
  - Tests, nouveau `Scene/WorldMovedEntityIndexTests.cs` : modèle statique déplacé en jeu et en aperçu d'éditeur ; politique `StaticIndex` explicite ; enfant composant déplacé ; sprite animé dont la boîte change ; bornes tenues laissées ; entité immobile jamais réindexée ; aucune allocation.
  - Tests : les cinq clés de politique relues et réécrites à l'identique, dans `EntityPolicyResolverTests`.
  - Démo : `SceneManagementDemo` n'a plus besoin de `MakeMovable` pour l'index ; la retirer et corriger ses commentaires.
  - Docs : `docs/engine/world-and-entities.md` (tableau, conséquence, exemple), `docs/editor/world-and-entities-editor.md`, `docs/editor/world-editing.md`, `docs/architecture/world-and-entities.md`, suivi de couverture.
  - Refaire le parcours de 1.1 : le modèle reste visible.
  - **Résultat** : avant le correctif, 6 des 11 tests de `WorldMovedEntityIndexTests` échouaient (modèle statique en jeu et en aperçu, politique `StaticIndex` explicite, enfant composant déplacé puis ajouté, sprite animé) ; après, 11/11. Les deux solutions buildent. Parcours de 1.1 refait : le modèle reste dessiné. `SceneManagementDemo` lancée et capturée, sans erreur au journal.
  - Deux tests de l'Inspector nommaient la ligne retirée (`EntityDetailsInspectorTests`, `EntityDetailsScriptRowTests`) : alignés.
  - Groupes de tests sous le chien de garde, verts : Physics, Effects, Application, DebugTools, AI, Animation, Rendering, Particles, CharacterMotion, Cutscenes ; Editor 3 507/3 508, le seul échec étant le second test ci-dessus, relancé seul après alignement (14/14 dans sa classe).
- [x] ✅ 1.4 Lire la boîte d'un composant physique n'efface plus son drapeau (design D2). Commit : `fix(physics): keep the changed bounds of a body marked until the world reads them`.
  - Fichier : `PhysicsBaseComponent.cs`.
  - Tests : objet déplacé puis boîte lue par un script, index à jour ; parent déplacé, boîte de l'enfant à jour ; en aperçu d'éditeur, corps replacé une seule fois par déplacement.
  - Docs : la ligne du défaut, si un document le décrit.
  - **Résultat** : avant le correctif, 2 des 3 tests de `PhysicsBoundsReadTests` échouaient (boîte lue par un script sur une entité jamais mise à jour, boîte d'un enfant sous un parent déplacé) ; le troisième (corps replacé une seule fois en aperçu) garde le second piège. Après : 3/3, groupes Physics, Scene, CharacterMotion, Application et Editor verts. La boîte est recalculée quand la matrice ou le compte de marques change. Documentation impact: None, aucun guide ne décrit le défaut ni la façon dont la boîte est gardée.
- [x] ✅ 1.5 Garder visible un objet sans place utilisable (design D3), avec ADR-0573. Commit : `fix(world): keep drawing an entity whose bounds are not finite`.
  - Fichiers : `World.cs`, `Entity.cs`.
  - Tests : NaN et infini, à l'entrée et après un déplacement ; un seul avertissement après cent mises à jour ; retour à une place finie ; retrait et `Clear` ; boîte vide sans avertissement ; `QueryEntities` ne la rend pas ; ombres. L'entrée avec l'infini arrête le programme aujourd'hui : la lancer seule.
  - Docs : `docs/engine/world-and-entities.md`, `docs/architecture/world-and-entities.md`.
  - **Résultat** : avant le correctif, les cas NaN (entrée, déplacement, composant à côté d'une racine finie), l'infini (entrée et déplacement, lancés seuls), l'ombre et le `Clear` échouaient : l'objet n'était pas dessiné. Écart au plan : à travers `World`, l'entrée avec l'infini n'arrêtait pas le programme, elle cachait l'objet. Après : 12 tests de `UnboundedEntityTests` verts, groupes Scene, Effects, DebugTools, AI, Physics, Application, CharacterMotion et Rendering verts.

## 2. Nouvel index

- [x] ✅ 2.1 Écrire `FlatWorldSpatialIndex`, sans le brancher (design D4). Commit : `feat(world): add a flat spatial index tested with SIMD`.
  - Tests, nouveau `Scene/FlatWorldSpatialIndexTests.cs` : suites d'opérations au hasard comparées à un parcours simple, graine fixe ; 1 000 boîtes nulles au même point ; positions à 1e9 et 1e30 ; plan lointain infini ; boîte posée sur un plan ; nombre d'objets non multiple de huit ; ordre stable après déplacements et retraits ; filtre ; `Clear` puis réemploi ; entité déjà dans un autre index ; borne non finie refusée ; aucune allocation.
  - Reprendre les cas utiles d'`OctreeSplitPlaneTests`.
  - Documentation impact: None, l'index n'est pas encore utilisé.
  - **Résultat** : les tests de `FlatWorldSpatialIndexTests` sont verts. L'entité garde son index et son rang dans deux propriétés internes ; l'ajouter une seconde fois au même index est aussi refusé. Des cas d'`OctreeSplitPlaneTests`, seules les boîtes plates ont un sens sans découpage : elles sont reprises.
- [x] ✅ 2.2 Brancher le nouvel index, avec ADR-0574. Commit : `feat(world): use the flat spatial index`.
  - Fichiers : `WorldSpatialServices.cs`, `IWorldSpatialIndex3D.cs` (`Count`), texte de `draw.spatial_index`, textes de `SceneManagementDemo`.
  - Tests rouges avant, à travers `World` : la chute à plus de 400 millions d'unités avec 200 objets fixes ; 65 objets d'échelle nulle en (10, 10, 10), lancé seul.
  - Tests à garder verts : dossiers `Scene`, `Effects`, `DebugTools`, `AI`, puis les tests graphiques de culling, d'ombres et de sprites.
  - Démos : captures avant et après de `SceneManagementDemo`, d'une démo 2D et d'une démo avec ombres. Toute différence est expliquée ici.
  - Docs : `docs/engine/world-and-entities.md`, `docs/engine/debug-tools.md`, `docs/engine/demos-and-samples.md`, `docs/architecture/world-and-entities.md`, suivi de couverture.
  - **Résultat** : avant le branchement, la chute lointaine cachait les 200 objets fixes et les 65 boîtes nulles faisaient un `Stack overflow` (chacun lancé seul) ; après, verts. Groupes Scene, Effects, DebugTools, AI, Rendering (tests graphiques compris) et Editor verts. Une boîte « vide » (inversée) est rangée comme un point, puisque l'index ne prend que des boîtes finies. L'octree reçoit `Count` jusqu'à sa suppression.
  - **Démos** : `SceneManagementDemo` dessine une boîte par objet au lieu des cellules de l'octree (dont une boîte au centre, autour d'une entité qui ne dessine rien) ; les cubes sont les mêmes. Démo des couches 2D : même image au décalage du défilement près (capture prise à un instant un peu différent). Démo des occulteurs de caméra, avec ombres : même image.
  - Docs : aussi `docs/engine/static-sprite-component.md` (ordre à profondeur égale) et `docs/architecture/render-pipeline.md`. Suivi de couverture inchangé : même système, mêmes vérifications.
- [x] ✅ 2.3 Supprimer l'octree. Commit : `refactor(world)!: remove the octree`.
  - Dossier `Scene/Spatial/Octree`, `OctreeWorldSpatialIndex.cs`, `OctreeVisualizer.cs`, `OctreeSplitPlaneTests.cs`, `ApplyPendingMoves` et ses appels, y compris dans `VisualEffectCullingTests`.
  - Refaire avant la recherche dans les dépôts de jeux, en lecture seule. Un usage trouvé : ⚠️ et arrêt.
  - Docs : `docs/architecture/world-and-entities.md`. Les audits et les plans terminés ne changent pas ; le plan `octree-split-plane-boxes-tasks.md`, encore « actif », est résumé et archivé s'il ne lui reste aucun travail.
  - **Résultat** : recherche en lecture seule du 2026-12-31 dans quinze dépôts de jeux et d'outils voisins (hors leurs copies du moteur) : aucun usage des types supprimés. `ApplyPendingMoves` retiré de l'interface ; le dossier `Scene/Spatial/Octree` (avec `RayCastHit` et `RayCastFilter`, sans autre usage) supprimé. Le plan `octree-split-plane-boxes-tasks.md`, terminé, est résumé et archivé. Solutions compilées, groupes Scene, Effects, DebugTools, AI, Rendering et Editor verts.

## 3. Outils de mesure

- [x] ✅ 3.1 Mesurer le temps des recherches et ajouter `perf.visibility` (design D5). Commit : `feat(debug-tools): show what the visibility search keeps`.
  - Fichiers : `FrameProfiler.cs`, `FrameRecorder.cs`, `MeasurementTools.cs`, `World.cs`.
  - Tests : comptes exacts pour une vue, deux vues, ombres allumées et coupées ; zéro réindexé quand rien ne bouge ; mesure éteinte ; aucune allocation. Preuve de `Tools/publish-launcher.sh` : rien de cela dans un jeu publié sans les outils.
  - Docs : `docs/engine/debug-tools.md`, `docs/architecture/debug-tools.md`, suivi de couverture.
  - **Résultat** : `VisibilityCountsTests` et le test de `perf.visibility` sont verts ; `Tools/publish-launcher.sh` réussit et le `CasaEngine.dll` publié ne contient ni `perf.visibility` ni `shadow_visibility`. Le test GPU qui liste les étapes d'une image attend désormais `visibility`. Les « objets indexés » et « sans place utilisable » sont, avec plusieurs mondes dessinés, ceux du plus grand. Suivi de couverture inchangé : même système, mêmes vérifications.
- [x] ✅ 3.2 Montrer les boîtes de l'index. Commit : `test(debug-tools): check the boxes of the spatial index`.
  - Tests : `draw.spatial_index` dessine 12 lignes par objet, à la place gardée par l'index, bornes tenues comprises ; `draw.lost_lines` compte le reste.
  - Dans `DebugToolsDemo`, capture avec l'outil allumé et `perf.visibility` lu ; corriger le dessin si les boîtes se lisent mal.
  - Docs : capture seulement si le guide en montre déjà une.
  - **Résultat** : `SpatialIndexDebugDrawTests` (12 arêtes par objet, boîte de l'index, objet retiré, lignes perdues au-delà de 50 000) et le test des bornes tenues sont verts. Capture dans `DebugToolsDemo` avec l'outil allumé, par une sonde temporaire non committée (la démo n'a pas de pilotage à distance) : les boîtes se lisent et suivent les objets ; `perf.visibility` écrit `37 indexed, 37 kept for 1 view, 0 more for shadows, 26 re-indexed, 0 without usable bounds`, `draw.lost_lines` 0. Aucun changement du dessin. Documentation impact: None, le guide ne montre pas de capture de cet outil.

## 4. Entités enfants

- [x] ✅ 4.1 Mettre à jour la racine quand un enfant change (design D6). Commit : `refactor(world): follow the child entities of an indexed entity`.
  - Fichiers : `World.cs`, `Entity.cs`. Le drapeau descend dans les enfants et `AddChild`, `RemoveChild`, `UndoAddChild` marquent la racine. La boîte ne change pas encore.
  - Tests : un enfant déplacé, ajouté ou retiré fait réindexer la racine une fois ; rien ne bouge, rien n'est réindexé. Refaire la mesure de 1.2 avec des enfants, même seuil.
  - Documentation impact: None, aucun effet visible.
  - **Résultat** : un enfant ou un petit-enfant déplacé, ajouté ou retiré fait réindexer la racine une fois, l'enfant jamais, rien quand rien ne bouge. Mesure refaite (10 000 entités immobiles, trois composants et un enfant chacune, coût du test complet en Release, 31 passes, trois séries) : médiane 8,6 ms à cache chaud et de 2,8 à 3,1 ms à cache vidé, minima de 1,5 à 7,5 ms. **Cette mesure ne prouve rien** : la machine est partagée, le cache chaud sort plus lent que le cache vidé, et les chiffres sont le coût du test complet et non le surcoût. Le choix de **la liste** vient du code (elle ne visite que ce qui est marqué, une boucle descendrait dans les composants et les enfants de chaque entité immobile) et de la mesure de 1.2, qui dépassait déjà le seuil. Programme jetable supprimé.
- [x] ✅ 4.2 Compter les enfants pour la visibilité, avec ADR-0575. Commit : `fix(world): draw a child entity when only the child is in view`.
  - Tests rouges avant, nouveau `Scene/ChildEntityVisibilityTests.cs` : enfant à 300 unités, petit-enfant, enfant déplacé seul, enfant physique, enfant vide sans effet, enfant accroché à un os, enfant seul dans `ShiftEntities`, enfant sans place utilisable, ombre d'un enfant hors champ.
  - Tests : `Entity.GetBoundingBox`, `EntityPicker` et la sélection de l'éditeur inchangés.
  - Docs : `docs/engine/world-and-entities.md:272`, `docs/engine/entity-shift.md`, `docs/architecture/world-and-entities.md` ; ADR-0152 renvoie vers ADR-0575.
  - 2026-12-31 : 9 tests rouges sans le correctif, 2 gardes déjà vertes (enfant vide, `Entity.GetBoundingBox`). Le test de l'os passait d'abord sans le correctif (la boîte du maillage couvrait le point cherché) : l'enfant est désormais tenu au-dessus de la main.

## 5. Fin

- [x] ✅ 5.1 Revue indépendante du code (`general-purpose`, opus) et des documents (`doc-verifier`), puis corrections. Commit : `docs(world): settle the review of the visibility index`.
  - Rechercher « octree » dans `docs/engine`, `docs/editor`, `docs/architecture` et `docs/tutorials`.
  - 2026-12-31 : revue indépendante de `f2d00d581`, en lecture seule : 0 bloquant, 2 majeurs, 8 mineurs. Tous traités par `893e2d392` à `0bbb5fc0a` (seule une entité listée par le monde est mise en file, une entité n'est listée qu'une fois et par un seul monde, demi-taille élargie, documents, tests et compteur), avec des tests rouges avant correction.
  - Les documents ont été relus par cette même revue ; aucune passe séparée de `doc-verifier` n'a été lancée, et les corrections n'ont pas été relues une seconde fois.
  - « octree » : il ne reste que des mentions de provenance et d'historique.
- [x] ✅ 5.2 Validation finale. Commit : `docs(openspec): record the validation of the visibility index`.
  - Les deux solutions. Suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`), une seule fois, sans autre `testhost` sur la machine.
  - `openspec validate --all`, `python -I Tools/check_docs.py --strict`.
  - Mesure finale : `perf.steps` et `perf.visibility` sur `SceneManagementDemo`, chiffres notés ici.
  - 2026-12-31, sur `fd9319005` : les deux solutions compilent sans erreur ; suite complète, 42 groupes sous le chien de garde, 22701 tests réussis sur 22701, aucun échec, aucun ignoré, aucun arrêt du chien de garde ; `openspec validate --all` 84/84 ; `check_docs.py --strict` 0 violation.
  - Mesure finale non faite : les démos du dépôt n'activent pas les outils de débogage dans `SceneManagementDemo` ; la lire demandait un binaire modifié et une navigation dans le menu. Elle reste à faire avec 5.3.
- [ ] ⏳ 5.3 **Essai de l'auteur, en une fois**, environ dix minutes. Commit : `docs(openspec): record the author check of the visibility index`.
  1. Éditeur : déplacer un modèle statique très loin, cadrer sa nouvelle place. Il est visible.
  2. Éditeur : éloigner une entité enfant de son parent et ne cadrer que l'enfant. Il est visible, et un clic le sélectionne.
  3. `SceneManagementDemo`, `F10` : allumer `draw.spatial_index` et `perf.measure`. Les boîtes suivent les cubes et `perf.visibility` change quand la caméra tourne. Dans les démos du dépôt, `F10` ne s'ouvre pas dans cette démo : les démos du dossier d'essai activent les outils au démarrage par une ligne non committée. Noter ici les chiffres de `perf.steps` et `perf.visibility` (mesure finale de 5.2). Le dossier d'essai a été publié avant les corrections de la revue de 5.1.
  4. Un jeu 2D et un jeu 3D existants : image et fluidité comme avant.
  - La tâche reste 🧪 jusqu'à la réponse de l'auteur.

## Points ouverts

- Aucun. Tranché le 2026-12-31 (étape 5.3.3) : `SceneManagementDemo` reste telle quelle dans le dépôt (seule `DebugToolsDemo` active les outils) ; le dossier d'essai `E:\temp-ai\CasaEngineMonogame\essai-visibilite-20261231\` publie les démos avec une ligne non committée qui les active.
