Branche `fix/repair-world-and-entity-state`, depuis `main` **après la fusion de `feat/visibility-index`**, worktree séparé. Plan approuvé par l'auteur le 2026-12-31 (« d'accord partout, lance le plan de correction des bugs »).

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire le point sur le `main` du jour ; test rouge d'abord ; les deux solutions compilent ; tests du système verts ; documents, index, couverture et ce fichier dans le commit.

## 1. Enregistrer et relire

- [x] ✅ 1.1 Garder la masse d'un corps statique (S05-D4, D1).
  Fichiers : `PhysicsWorld.cs`, `PhysicsComponentEditor.cs`. Test rouge : `Physics/PhysicsDefinitionSerializationTests`. Docs : `docs/engine/physics-and-collision.md`. Commit : `fix(physics): keep the authored mass of a static body`.
- [x] ✅ 1.2 Enregistrer l'état désactivé (S02-D18, D2).
  Fichiers : `EditorEntityJsonSerializer.cs`, `Entity.cs`, `EntityReference.cs`. Test rouge : nouveau `Scene/EntityEnabledPersistenceTests.cs` (monde, enfant, instance d'un asset, ancien fichier, Play). Docs : `docs/engine/component-persistence.md`, ADR-0583 et index. Commit : `feat(world): save the disabled state of an entity`.
- [x] ✅ 1.3 Case « Enabled » dans Entity Details (D3).
  Fichiers : `EntityDetailsPanel.cs`. Test rouge : `Editor/Inspector/EntityDetailsInspectorTests`, annulation comprise. Docs : `docs/editor/world-and-entities-editor.md`. Commit : `feat(editor): enable or disable an entity in its details`.
- [x] ✅ 1.4 Garder la taille de vue de la caméra (S15-D32, D4).
  Fichiers : `CameraComponent.cs`, `EditorEntityJsonSerializer.cs`. Test rouge : `Editor/EditedWorldSaveStabilityTests`. Docs : `docs/engine/cameras-and-views.md`, `docs/tutorials/sprites.md`. Commit : `fix(cameras): save the authored viewport size`.

## 2. Monde et mode de jeu

- [x] ✅ 2.1 Remettre le mode de jeu et le joueur de départ absents à leur défaut (S02-D12, D8 ; pas de déplacement exclu, ADR-0268).
  Fichiers : `World.cs`. Test rouge : nouveau `Scene/WorldReloadTests.cs`. Docs : `docs/engine/world-and-entities.md`. Commit : `fix(world): reset the settings a reloaded file does not write`.
- [x] ✅ 2.2 Retirer les contrôleurs d'un monde vidé (S02-D13, D8).
  Fichiers : `World.cs`. Test rouge : `Gameplay/WorldPlayerControllerTests`. Docs : même page. Commit : `fix(world): remove the player controllers of a cleared world`.
- [x] ✅ 2.3 Relancer et annuler un mode de jeu (S02-D15, D9).
  Fichiers : `ObjectiveGameplayMode.cs`, `GameplayObjective.cs`, `CollectItemsObjective.cs`, `SurviveTimerObjective.cs`, `GameplayModeRunner.cs` (ajouté à l'exécution : une annulation n'atteint le mode que par lui). Test rouge : `Gameplay/GameplayModeRunnerTests`. Docs : `docs/engine/gameplay-mode.md`. Commit : `fix(gameplay): reset the objectives of a restarted mode`.
- [x] ✅ 2.4 Recalculer les politiques pour un composant enfant (S02-D23, D10).
  Fichiers : `SceneComponent.cs`. Test rouge : `Scene/EntityPolicyResolverTests`. Docs : `docs/architecture/world-and-entities.md`, `docs/engine/world-and-entities.md`. Commit : `fix(world): follow child components in the entity policies`.

## 3. Particules

- [x] ✅ 3.1 L'effet décide de sa boucle (S19-D7, D5).
  Fichiers : `ParticleSystemComponent.cs`, `EditorEntityJsonSerializer.cs`, `ParticlePreviewViewport.cs`, `ParticleSceneThumbnailRenderer.cs`, `ParticleSystemDemo.cs`, `DebugToolsDemo.cs`. Test rouge : `Particles/ParticleSystemComponentTests` (trois valeurs, deux anciens fichiers, écriture). Docs : `docs/engine/particles.md`, `docs/tutorials/particles.md`, ADR-0584 et index. Commit : `feat(particles)!: let the effect decide its loop unless the component sets it`.
- [x] ✅ 3.2 Ne pas émettre depuis un émetteur désactivé (S19-D8, D6).
  Fichiers : `ParticleRuntimeInstance.cs`, `ParticleEmitterRuntime.cs`. Test rouge : `Particles/ParticleEmissionTests`, `ParticleSubEmitterTests`. Docs : `docs/engine/particles.md`, `docs/editor/particles-editor.md`. Commit : `fix(particles): keep a disabled emitter silent`.
- [x] ✅ 3.3 Donner son effet à Always Visible (S19-D8, D7).
  Fichiers : `World.cs`, `Entity.cs`, `ParticleSystemComponent.cs`. Test rouge : nouveau `Particles/ParticleAlwaysVisibleTests.cs`. Docs : même page. Commit : `fix(particles): draw an always visible effect in every view`.

## 4. Corps et coroutines

- [x] ✅ 4.1 Créer ou retirer le corps quand la physique est cochée (S05-D11, D11).
  Fichiers : `PhysicsBaseComponent.cs`. Test rouge : `Physics/CollisionComponentLifecycleTests`, `CharacterControllerRagdollBridgeTests`. Docs : `docs/engine/physics-and-collision.md`, ADR-0585 et index. Commit : `fix(physics): follow Simulate Physics during play`.
- [x] ✅ 4.2 Emmener les collisions d'une carte déplacée (S17-D9, D12).
  Fichiers : `TileMapComponent.cs`. Test rouge : nouveau `TileMap/TileMapMovedCollisionTests.cs` (position, rotation, échelle, parent, zéro travail au repos), mesure sur mille corps. Docs : `docs/engine/tilemaps.md`, `docs/architecture/tilemaps.md`. Commit : `feat(tilemaps): move the collisions with the map`.
- [x] ✅ 4.3 Exécuter les `finally` à l'arrêt (S07-D1, D13).
  Fichiers : `CoroutineManager.cs`, `CoroutineInstance.cs`. Test rouge : `Scripting/Coroutines/CoroutineManagerCoreTests`, `CoroutineWorldOwnershipTests`. Docs : `docs/engine/scripting-and-coroutines.md`, ADR-0586 et index. Commit : `fix(coroutines): run the finally blocks when a coroutine is stopped`.
- [x] ✅ 4.4 Attendre de nouveau avec un `WaitForSeconds` réutilisé (S07-D5, D14).
  Fichiers : `WaitForSeconds.cs`. Test rouge : `CoroutineManagerInstructionTests`. Docs : même page. Commit : `fix(coroutines): wait again when a WaitForSeconds is reused`.

- [x] ✅ 4.5 Attendre de nouveau avec un `WaitForSecondsRealtime` ou un `WaitForFrames` réutilisé (S07-D5, D14 ; accord de l'auteur après la relecture).
  Fichiers : `WaitForSecondsRealtime.cs`, `WaitForFrames.cs`. Test rouge : `CoroutineManagerInstructionTests`. Docs : `docs/engine/scripting-and-coroutines.md`, `coroutines_specifications.md`, ADR-0586. Commit : `fix(coroutines): wait again when a timed or frame wait is reused`.

## 5. Fin

- [x] ✅ 5.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the world and entity state`.
  Fait le 2026-12-31 : suite complète sur `14d3ea601`, 42 groupes sous le chien de garde, tests graphiques compris et en série : 23291 réussis, 1 échec, 1 ignoré (total 23293), sans arrêt du chien de garde ni relance. L'échec (`AllocationWindowGuardTests`, fenêtre d'allocation de `CharacterControllerRootMotionBridgeTests`) est corrigé dans `dbc646820`, qui ne change que ce test ; relancés ensuite, seuls les groupes `AllocationWindowGuardTests` (2 réussis) et `Physics` (978 réussis). Pas de nouvelle suite complète (décision du coordinateur). `openspec validate --all` et `check_docs.py --strict` sans erreur. Relecture indépendante : menée sous le coordinateur, non refaite par l'agent qui a lancé ces contrôles.
- [ ] ⏳ 5.2 🧪 Essai de l'auteur, quinze minutes au plus, sur une copie d'un projet : enregistrer un monde sans rien changer et regarder le diff git ; passer un corps en statique, enregistrer, revenir en dynamique ; placer une explosion sans boucle ; désactiver un émetteur ; en Play, déplacer une carte de tuiles et marcher contre un mur.
  Au 2026-12-31, aucun des 16 gestes ne couvre cet essai (diff après enregistrement, corps statique, explosion sans boucle, émetteur désactivé, carte de tuiles déplacée en Play) : la tâche reste ouverte.

## Fichiers hors de la liste des tâches

Relevés à la relecture du 2026-12-31.

- 2.3 : `GameplayModeRunner.cs`, seul chemin d'une annulation vers le mode.
- 3.1 : `BackgroundLayerDemo.cs`, `ParticleModulesDemo.cs`, `EntityShiftDemo.cs`, `ScreenEffectCoverageDemo.cs` et `EditorParticleSystemComponentService.cs` ne compilaient plus sans `ParticleSystemComponent.Looping`.
- 3.1 : `VisualEffectRuntime.cs`, dont le contournement ne servait plus.
- 3.1 : `LoopOverrideValueEditor.cs` et `EditorInspectorOptions.cs`, pour les libellés du réglage (D5 : From effect, Loop, Once).
- 4.2 : `World.cs`, qui appelle `FollowMovedTileMaps` à la fin de sa mise à jour.
- 4.3 : `CutsceneDirector.cs` termine ses fondus et annule sa navigation avant d'arrêter ses coroutines, dont les `finally` les oublient.

## Points ouverts

- 4.5 (réglée le 2026-12-31) : l'auteur accepte d'aligner `WaitForSecondsRealtime` et `WaitForFrames` sur `WaitForSeconds`. Aucune autre attente publique n'est à usage unique : `WaitUntil` et `WaitWhile` n'ont pas d'état. Les attentes privées des cutscenes (fondu de bus, fondu d'écran, navigation) gardent le leur et sont créées à chaque usage.

- 3.3 (réglée le 2026-12-31, choix A du coordinateur) : l'entité reste dans l'index spatial et est dessinée aussi dans chaque vue ; D7, la spec et l'ADR-0584 sont corrigés.

- 2.1 (réglée le 2026-12-31, choix B du coordinateur) : l'ADR-0268 reste telle quelle, le pas de déplacement n'est pas remis à zéro.
- Réponses de l'auteur du 2026-12-31 : la case « Enabled » est ajoutée à Entity Details ; un `WaitForSeconds` réutilisé attend de nouveau (S07-D5).
