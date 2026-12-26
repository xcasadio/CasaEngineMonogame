# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Builds** : les deux solutions, sans erreur, et `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part.
- **Test rouge d'abord** : le test cité est écrit et échoue avant le code.
- **Tests ciblés** : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Tests graphiques en série. Suite complète en 6.2 seulement.
- **Documentation** : dans le commit de la tâche, avec `README.md` et `docs/documentation-coverage.md`.

## Voies et dépendances

| Voie | Tâches | Attend |
|---|---|---|
| Lignes et dessins | 2.1, 1.1, puis 2.2 | rien pour 2.1 ; les deux branches fusionnées pour 1.1 ; 2.1 pour 2.2 |
| Entités | 3.1, 3.2, puis 3.3 et 3.4 | fusion d'`integration/audit-majors` ; lot 2 pour 3.3  |
| État et scripts | 4.1, 4.2 | 2.2 et 3.1 pour 4.1 ; `fix/dynamic-body-drawn-pose` pour 4.2 |
| Interface | 5.1 | rien |
| Fin | 6.1, 6.2 | tout |

2.1 et 5.1 peuvent partir tout de suite. Les voies « Lignes », « Entités » et « Interface » avancent ensuite en même temps.

## 1. Dessins du moteur

- [ ] 🧪 1.1 Ajouter `physics.debug_mode` et les outils `draw.*` des dessins existants (M ; D1). Test rouge : `EngineDrawToolsTests.cs` : valeur du jeu lue et rendue, nouveau monde, fin de session, agent avec et sans chemin, modèle invisible ignoré, zéro octet éteint. Docs : guide `debug-tools.md` du moteur, renvois des trois guides. Commit : `feat(debug): gather the debug drawings of the engine`
  - Fait : les six outils, guide et renvois, tests écrits et compilés. Tests `DebugTools.` verts ; squelettes, chemin et volumes physiques vus dans la démo (les os sont dessinés par-dessus le maillage, qui les cachait). **Manque** : `physics.debug_mode`, `draw.spatial_index` et `draw.camera_occluders` regardés un par un à l'écran.

## 2. Dessin par script

- [x] ✅ 2.1 Dessiner plus de 5 000 lignes, compter le surplus, et ajouter les lignes sans profondeur (S ; D2). Test rouge : `Line3dRendererTests.cs` et un `[GpuFact]` : 6 000 lignes toutes dessinées, surplus compté au-delà de 50 000, ligne derrière un mur visible sur demande, état rendu, zéro octet. Docs : guide. Commit : `fix(debug): draw every debug line and count the lost ones`
  - Fait : lots de 5 000 jusqu'à 50 000, surplus compté, `AddOverlayLine`. Tests verts, dont 3 `[GpuFact]` ; les tests de dessin tombent quand on ne dessine qu'un lot ou que la liste sans profondeur est testée en profondeur ; le comptage tombe quand la limite est retirée.
- [ ] 🧪 2.2 Ajouter `DebugDraw` (M ; D3). Test rouge : `DebugDrawTests.cs` : durée égale à deux cadences, pause, image unique, deux vues, catégories, nom de catégorie refusé, surplus compté, outils éteints sans effet ni octet. Ajouter `DebugDrawStore` à `Tools/publish-launcher.sh`, et lancer le jeu publié avec un script qui dessine. Docs : ADR-0510, guide, capture. Commit : `feat(debug): let a script draw shapes and text`
  - Fait : `DebugDraw`, son magasin, ADR-0510, guide, tests écrits et compilés, `DebugDrawStore` dans `publish-launcher.sh`. Tests `DebugTools.` verts, capture du guide prise avec 6.1. **Manque** : le jeu publié avec un script qui dessine, et le dessin à travers un mur regardé à l'écran.

## 3. Entités

- [x] ✅ 3.1 Déplacer la règle des propriétés dans le moteur et ajouter l'inspecteur d'entités au menu et au panneau (M ; D4). Test rouge : `EntityInspectorPanelTests.cs` sur un bureau sans fenêtre : arbre, recherche, entité détruite, monde changé et relâché (référence faible), propriété qui lève, panneau fermé sans parcours ; tests de l'éditeur inchangés pour la règle. Docs : ADR-0511, guide, capture. Commit : `feat(debug): inspect the entities of a running game`
  - Fait : règle déplacée dans le moteur, onglet `Entities` (menu et panneau), ADR-0511, guide, tests écrits et compilés. Tests `DebugTools.` verts ; onglet essayé dans la démo et capturé.
- [ ] 🧪 3.2 Choisir une entité par clic (S ; D4). Test rouge : `EntityPickingTests.cs` : la plus proche, deux vues, caméra libre, clic non reçu par le jeu, clic dans le vide. Docs : guide. Commit : `feat(debug): pick an entity in the picture`
  - Fait : `EntityPicker`, clic pris au jeu quand l'onglet `Entities` est affiché, guide, `EntityPickingTests` verts. **Manque** : l'essai du clic à l'écran.
- [x] ✅ 3.3 Servir `world.entities` et `entity.get` dans un jeu seul (S ; D4). Test rouge : `GameRemoteEntityCommandsTests.cs` : même forme que l'éditeur, monde absent, entité inconnue. Validation : essai réel par le MCP. Docs : `editor-remote-control.md`, `remote-control-and-automation.md`. Commit : `feat(remote): read the entities of a running game`
  - Fait : `RemoteWorldModel` et `RemoteEntityCommands` dans `CasaEngine.Remote`, servis par l'éditeur et le jeu ; `GameRemoteEntityCommandsTests` et les tests distants de l'éditeur verts ; essai réel par le serveur MCP `--target game` sur une copie de `VideoSample`.
- [ ] 🧪 3.4 Changer une valeur en jeu, sans enregistrement (M ; D5). Test rouge : `LiveEntityEditTests.cs` : valeur appliquée, monde édité, fichiers et historique identiques après Stop, propriété interdite refusée, refus hors du Play dans l'éditeur, commande marquée comme une modification. Docs : guide, `play-in-editor.md`. Commit : `feat(debug): change a value of a running game`
  - Fait : rangées modifiables de l'onglet `Entities` en jeu et pendant le Play (lecture seule sinon), commande `entity.set_live`, conversion des valeurs partagée dans `CasaEngine.Remote`, guides ; `LiveEntityEditTests` et tests distants verts. **Manque** : le contrôle pendant un Play de l'éditeur (valeur modifiée, Stop, monde et historique intacts), à l'écran.

## 4. État, scripts et cutscenes

- [x] ✅ 4.1 Ajouter `inspect.overlay` (S ; D6). Test rouge : `EntityOverlayTests.cs` : saut puis sol, entité sans contrôleur, entité détruite, zéro octet éteint. Docs : guide. Commit : `feat(debug): show the state of an entity above it`
  - Fait : `EntityOverlay`, choix partagé entre le menu et le panneau, guide, `EntityOverlayTests` verts. Texte lu à l'écran dans la démo.
- [x] ✅ 4.2 Ajouter `inspect.coroutines` et `inspect.cutscene` (S ; D6). Test rouge : `ScriptReadoutTests.cs` : attente décrite, liste vide, cutscene en cours et finie, aucun calcul sans lecture. Docs : guide. Commit : `feat(debug): list the running coroutines and cutscene`
  - Fait : `ScriptReadouts`, guide ; `ScriptReadoutTests` verts.

## 5. Interface

- [x] ✅ 5.1 Ajouter `ui.inspect`, `ui.element` et `ui.focus` (M ; D6). Test rouge : `UIInspectionToolsTests.cs` : élément le plus haut sous la souris, vue et fenêtre, écran modal, élément retiré, focus, menu des outils ignoré, clavier et souris du jeu intacts. Ajouter le type à `Tools/publish-launcher.sh`. Docs : guide, capture. Commit : `feat(debug): inspect the interface of a running game`
  - Fait : les trois outils, `UIInspector` ajouté à `Tools/publish-launcher.sh`, guide ; `UIInspectionToolsTests` (9) verts, et les tests du menu et de la modale tombent quand ces deux branches sont retirées. Capture du guide et cadre vérifiés dans la démo, souris imposée par un code temporaire ; `publish-launcher.sh --check` vert.
  - Choix à confirmer : dans l'éditeur, `ui.inspect` est indisponible (le cadre n'a pas de fenêtre où se dessiner) ; `ui.element` et `ui.focus` répondent, non essayés à l'écran.

## 6. Démo et validation

- [x] ✅ 6.1 Compléter `DebugToolsDemo` : un agent qui suit un chemin, un script qui dessine, un personnage contrôlé (S). Test rouge : `DebugToolsDemoTests.cs`, catégories parties avec la démo. Validation : démo lancée, captures regardées. Docs : `demos-and-samples.md`. Commit : `feat(demos): show the inspection tools in the debug tools demo`
  - Fait : marcheur avec chemin, personnage qui saute, script qui dessine dans la catégorie `demo` retirée avec la démo ; trois tests de la démo verts ; captures regardées.
- [ ] ⏳ 6.2 Validation finale : builds ; suite complète par groupes sous le chien de garde, graphiques en série, aucun autre `testhost` ; `Tools/publish-launcher.sh` ; `openspec validate --all` ; `python -I Tools/check_docs.py --strict` ; relecture par un agent indépendant, documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the game inspection`
  - Validation technique le 2026-12-26 à `46ade18d5` (MGUI `68e40592`) : build des deux solutions et de `CasaEngine.Tests` sans erreur ; `CasaEngine.csproj` avec `-p:CasaEngineDebugTools=false` dans un dossier à part, 0 erreur ; suite complète du moteur par groupes sous le chien de garde, sans autre `testhost`, 21113 tests sur 21113, `Diagnostics` vide ; tests MGUI non relancés, MGUI inchangé ; `Tools/publish-launcher.sh` réussi sur `VideoSample` ; `openspec validate --all` 65 sur 65 ; `bash Tools/check-docs.sh --strict` 0 violation. La relecture indépendante du code et des documents n'est pas attestée ici et les essais à l'écran de l'auteur restent à faire : la case n'est pas cochée.

## Essais à l'écran de l'auteur, en une fois, dans la démo

- **E1** Allumer chaque dessin ; formes et textes du script lisibles, à travers un mur aussi.
- **E2** Cliquer sur le personnage, lire ses valeurs et l'état au-dessus de lui.
- **E3** Changer une valeur en Play dans l'éditeur, puis Stop : rien n'est resté .
- **E4** Pointer un bouton de l'interface : cadre et explication clairs.

## Workflow follow-up

- Archiver après la fusion et les essais, avec `openspec-archive-change`.
