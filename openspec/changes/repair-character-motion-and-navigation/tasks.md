Branche `fix/repair-character-motion-and-navigation`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord ; `CasaEngine.MonoGame.sln` compile ; tests `CharacterMotion.`, `Physics.CharacterController` et `AI.` verts ; documents, index, couverture et ce fichier dans le commit.

## 1. Personnage

- [x] ✅ 1.1 Root motion sur walk mesh (S06-D1, D1).
  Fichiers : `CharacterControllerComponent.cs`, `CharacterControllerComponent.WalkMesh.cs`. Test rouge : `Physics/CharacterControllerRootMotionBridgeTests` (mur, triangle verrouillé, grand pas). Docs : `docs/engine/walk-mesh.md`, `character-motion.md`, ADR-0582 et index. Commit : `fix(character-motion): keep root motion on the walk mesh`.
- [x] ✅ 1.2 Refuser le dash sur walk mesh (S06-D9, D4).
  Fichiers : `CharacterControllerComponent.cs`. Test rouge : `Physics/CharacterControllerWalkMeshTests`. Docs : `docs/engine/character-controller-features.md`. Commit : `fix(character-motion): refuse a dash on a walk mesh`.
- [x] ✅ 1.3 Axes du monde pour le dash et les pilotes (S06-D2, D2).
  Fichiers : `CharacterControllerComponent.cs`, `CharacterControllerMoveToDriverComponent.cs`, `CharacterControllerNavigationDriverComponent.cs`, pont de steering. Test rouge : `Physics/CharacterControllerMoveToDriverTests`, `AI/Navigation/CharacterControllerNavigationBridgeTests`, monde Z ; monde Y inchangé. Docs : `docs/engine/character-motion.md`. Commit : `fix(character-motion): drive a character along the horizontal axes of its world`.
- [x] ✅ 1.4 Axes du monde pour la vitesse d'animation (S06-D2, D2).
  Fichiers : `CharacterControllerLocomotionAnimationData.cs` et son pont. Test rouge : `Physics/CharacterControllerAnimationBridgeTests`. Docs : même page. Commit : `fix(character-motion): measure the animation speed along the horizontal axes`.
- [x] ✅ 1.5 Rendre le mode du joueur après des ordres qui se remplacent (S06-D3, S25-D17, D3).
  Fichiers : `CharacterMotionSystem.cs`, `CharacterControllerNavigationDriverComponent.cs`. Test rouge : nouveau `CharacterMotion/ControlModeRestoreTests.cs`, `CharacterControllerNavigationBridgeTests`. Docs : même page. Commit : `fix(character-motion): give the control mode back after replaced orders`.

## 2. Navigation

- [x] ✅ 2.1 Suivre un obstacle déplacé (S25-D16, D5). Mesure : 1 000 obstacles immobiles, 0,15 ms par mise à jour (comparaison et requête, build Debug).
  Fichiers : `UniformGridSteeringSpatialIndex.cs`. Test rouge : nouveau `AI/Navigation/SteeringMovedObstacleTests.cs`, et zéro allocation quand rien ne bouge. Docs : `docs/engine/ai-navigation.md`. Commit : `fix(ai): avoid a moved obstacle at its new place`.
- [x] ✅ 2.2 Terminer une navigation arrêtée ou sans chemin (S25-D19, D6). Démo lancée : le cube atteint la destination.
  Fichiers : `NavigationAgentComponent.cs`. Test rouge : nouveau `AI/Navigation/NavigationAgentEndTests.cs`, et une cinématique sans délai. Docs : `docs/engine/ai-navigation.md`, `cutscenes.md`. Sample : lancer la démo `CutsceneNavigateToDemo`. Commit : `fix(ai): end a navigation that was cancelled or found no path`.

## Retours de relecture

- [x] ✅ R.1 Une navigation finit quand l'entité quitte le monde ou que le pilote ou l'agent est retiré, et attend quand l'entité est désactivée ; un ordre sans chemin arrête la marche en cours. ADR-0593. Commit : `fix(ai): end a navigation that lost its entity or its driver`.

- [x] ✅ R.2 Navigation et `MoveTo` croisés : le contrôleur compte les ordres, le dernier rend le mode d'avant le premier. ADR-0593. Commit : `fix(character-motion): give the mode back when the last order ends`.

- [x] ✅ R.3 Mineurs de la relecture : commentaire de doc replacé, renvoi mort retiré, limite « Crossed » écrite, tests du glissement, de l'absence d'allocation de `Move` et de la direction du dash. Commit : `test(character-motion): prove the slide of root motion and the direction of a dash`.

- [x] ✅ R.4 Surcharge publique `From(snapshot, maxHorizontalSpeed)` supprimée (accord de l'auteur du 2026-12-31). Rupture d'API, ADR-0594. Aucun jeu ne l'appelle. Commit : `refactor(character-motion)!: build the locomotion animation data from the controller`.

- [x] ✅ R.5 Seconde lecture : un mode posé par le jeu pendant un ordre est celui rendu à la fin ; tests des combinaisons citées ; BOM retiré. ADR-0593. Commit : `fix(character-motion): keep the mode the game sets during an order`.

## 3. Fin

- [x] ✅ 3.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the character motion`.
  Fait le 2026-12-31 : suite complète sur `14d3ea601`, 42 groupes sous le chien de garde, tests graphiques compris et en série : 23291 réussis, 1 échec, 1 ignoré (total 23293), sans arrêt du chien de garde ni relance. L'échec (`AllocationWindowGuardTests`, fenêtre d'allocation de `CharacterControllerRootMotionBridgeTests`) est corrigé dans `dbc646820`, qui ne change que ce test ; relancés ensuite, seuls les groupes `AllocationWindowGuardTests` (2 réussis) et `Physics` (978 réussis). Pas de nouvelle suite complète (décision du coordinateur). `openspec validate --all` et `check_docs.py --strict` sans erreur. Relecture indépendante : menée sous le coordinateur, non refaite par l'agent qui a lancé ces contrôles.
- [x] ✅ 3.2 Essai de l'auteur, dix minutes : `WalkMeshSample`, marcher le long des bords ; démo `CutsceneNavigateToDemo` jusqu'à la fin. Aucun sample ne joue de root motion sur un walk mesh : ce point est couvert par les tests seulement.
  Essai fait. L'auteur a joué les 16 gestes du dossier d'essai le 2026-12-31 (moteur `c5570e411`) : « tout OK ». Couvert par les gestes 13 (`CutsceneNavigateToDemo`) et 16 (bords de `WalkMeshSample`).

## Points ouverts

- Aucun.
