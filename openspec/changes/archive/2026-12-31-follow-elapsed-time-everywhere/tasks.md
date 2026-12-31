Branche `fix/follow-elapsed-time-everywhere`, depuis `main`, worktree séparé. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : test rouge d'abord, qui compare 30, 60 et 144 mises à jour par seconde ; `CasaEngine.MonoGame.sln` compile ; tests du système verts ; documents, index, couverture et ce fichier dans le commit.

## 1. Entrées

- [x] ✅ 1.1 Supprimer `Axis` et `AxisManager` (S04-H1, D1).
  Fichiers : `CasaEngine/Engine/Input/Axis.cs`, `AxisManager.cs`, `InputComponent.cs`, `KeyPositionBindingTests.cs`. Test : suppression sans comportement nouveau ; `Input.` reste vert, et une recherche ne trouve plus les deux types. Docs : `docs/engine/input.md`, `docs/architecture/input.md`. Commit : `refactor(input)!: remove the unused axis classes`.
- [x] ✅ 1.2 Presser un axe de souris selon sa vitesse (S04-H2, D2).
  Fichiers : `InputMapping.cs`, `InputMappingManager.cs`, `InputComponent.cs`. Test rouge : nouveau `Input/MouseAxisRateTests.cs`. Docs : `docs/engine/input.md`, ADR-0589 et index. Commit : `fix(input): press a mouse axis by its speed`.

## 2. Physique

- [x] ✅ 2.1 Rattraper jusqu'à quatre pas et réunir leurs contacts (S05-H2, D3).
  Fichiers : `PhysicsEngineSettings.cs`, `BepuPhysicsEngine.cs`. Test rouge : `Physics/BepuDynamicsTests` (chute à trois cadences, image de deux secondes), `BepuContactRecordLifetimeTests` (contact du premier pas). Mesure du temps d'une image à quatre pas notée ici. Docs : `docs/engine/physics-and-collision.md`, ADR-0587 et index. Commit : `fix(physics): catch up to four steps in a slow frame`.
  Mesure (Release, 300 boîtes éveillées sur un sol, moyenne sur 120 images) : 1,4 ms par image à un pas, 4,4 ms à quatre pas.
- [x] ✅ 2.2 Rendre le point de départ d'un balayage déjà en contact (S05-D14, D8).
  Fichiers : `BepuPhysicsEngine.cs`. Test rouge : `Physics/PhysicsShapeSweepTests`. Docs : même page. Commit : `fix(physics): return the start point of a sweep that begins in contact`.

## 3. Personnages et agents

- [x] ✅ 3.1 Donner une durée au saut (S06-H1, D4).
  Fichiers : `JumpMove.cs`, `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs`. Test rouge : `CharacterMotion/ExternalMoveTests` (positions d'avant à pas fixe, durée à trois cadences). Docs : `docs/engine/walk-mesh.md`, avec la conversion « durée = pas × durée du pas », ADR-0588 et index. Commit : `feat(character-motion)!: give a jump a duration in seconds`.
- [x] ✅ 3.2 Appliquer la force du steering selon le temps écoulé (S25-H1, D5).
  Fichiers : `SteeringAgentComponent.cs`. Test rouge : nouveau `AI/Navigation/SteeringRateTests.cs`. Docs : `docs/engine/ai-navigation.md`. Commit : `fix(ai): apply the steering force over the elapsed time`.
- [x] ✅ 3.3 Faire varier l'errance selon le temps écoulé (S25-H2, D6).
  Fichiers : `WanderSteeringBehaviorRuntime.cs`. Test rouge : `SteeringRateTests`, nombre de tirages par seconde. Docs : même page. Commit : `fix(ai): change the wander direction at a constant rate`.

## 4. Démo

- [x] ✅ 4.1 Faire défiler la démo des calques selon le temps écoulé (S18-H3, D7).
  Fichiers : `Layers2dDemo.cs`. Test rouge : nouveau test du compteur de ticks à trois cadences. Docs : `docs/engine/scrolling-layers.md`. Sample : lancer la démo. Commit : `fix(demos): scroll the 2D layers over the elapsed time`.

## 4 bis. Corrections de la relecture du 2026-12-31

- [x] ✅ R.1 Calculer l'agent de steering par pas de 1/60 s et exprimer `IdleBrakingFactor` par rapport à 60 (M1, M2, mineurs 1 et 5).
  Fichiers : `SteeringAgentComponent.cs`, `SteeringPhysicsBridgeComponent.cs`. Test rouge : nouveau `AI/Navigation/SteeringFrameRateTests.cs` ; `CharacterControllerNavigationBridgeTests` revenu à 0,1 s. Docs : `docs/engine/ai-navigation.md`, `docs/architecture/ai-navigation.md`, ADR-0589, spec, design. Commit : `fix(ai): compute the steering agent in steps of a sixtieth of a second`.
- [x] ✅ R.2 Donner un maximum de ticks à la démo des calques (mineur 6).
  Fichiers : `Layers2dTickClock.cs`. Test rouge : `Layers2dTickClockTests`. Docs : `docs/engine/scrolling-layers.md`. Commit : `fix(demos): limit the ticks of one update to four`.
- [x] ✅ R.3 Tester la physique et le saut à 15 images par seconde et corriger les documents (mineurs 2, 3, 4, 7).
  Fichiers : `BepuDynamicsTests.cs`, `ExternalMoveTests.cs`, `world-execution-policy.md`, `walk-mesh.md`, ADR-0271, ADR-0588. Commit : `test(physics): cover fifteen frames per second`.
- [x] ✅ R.4 Garder une vitesse donnée au corps par le jeu entre deux pas de steering (seconde relecture).
  Fichiers : `SteeringAgentComponent.cs`, `SteeringPhysicsBridgeComponent.cs`. Test rouge : `SteeringFrameRateTests.AVelocityGivenByTheGame_IsNotErased`. Docs : mêmes pages, ADR-0589, spec, design. Commit : `fix(ai): keep a velocity the game gave the body between two steering steps`.

## 5. Fin

- [x] ✅ 5.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the elapsed time rule`.
  Fait le 2026-12-31 : suite complète sur `23fa11383`, 42 groupes sous le chien de garde, tests graphiques compris et en série : 23391 réussis, 1 échec, 1 ignoré (total 23393), sans arrêt du chien de garde ni relance. L'échec (`AllocationWindowGuardTests`, fenêtre d'allocation de `SteeringFrameRateTests`) est corrigé dans `566caea81`, qui ne change que ce test ; relancés ensuite, seuls les groupes `AllocationWindowGuardTests` (2 réussis) et `AI` (123 réussis). Pas de nouvelle suite complète (décision du coordinateur). `openspec validate --all` et `check_docs.py --strict` sans erreur. Relecture indépendante : menée sous le coordinateur, non refaite par l'agent qui a lancé ces contrôles.
- [x] ✅ 5.2 Essai de l'auteur, dix minutes : démo de physique à 60 puis limitée à 30 images par seconde, même vitesse ; `WalkMeshSample`, sauter ; démo des calques aux deux cadences.
  Essai fait. L'auteur a joué les 16 gestes du dossier d'essai le 2026-12-31 (moteur `c5570e411`) : « tout OK ». Couvert par les gestes 14 (physique), 15 (calques) et 16 (`WalkMeshSample`, saut).

## Points ouverts

- Aucun. Acceptés par l'auteur le 2026-12-31 : une physique plus rapide qu'aujourd'hui sous 60 images par seconde ; un `JumpMove` que les projets doivent adapter ; la référence de 60 par seconde pour le steering.
