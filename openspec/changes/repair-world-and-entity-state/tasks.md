Branche `fix/repair-world-and-entity-state`, depuis `main` **après la fusion de `feat/visibility-index`**, worktree séparé. Plan non approuvé : aucun code avant l'accord de l'auteur.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire le point sur le `main` du jour ; test rouge d'abord ; les deux solutions compilent ; tests du système verts ; documents, index, couverture et ce fichier dans le commit.

## 1. Enregistrer et relire

- [ ] ⏳ 1.1 Garder la masse d'un corps statique (S05-D4, D1).
  Fichiers : `PhysicsWorld.cs`, `PhysicsComponentEditor.cs`. Test rouge : `Physics/PhysicsDefinitionSerializationTests`. Docs : `docs/engine/physics-and-collision.md`. Commit : `fix(physics): keep the authored mass of a static body`.
- [ ] ⏳ 1.2 Enregistrer l'état désactivé (S02-D18, D2).
  Fichiers : `EditorEntityJsonSerializer.cs`, `Entity.cs`, `EntityReference.cs`. Test rouge : nouveau `Scene/EntityEnabledPersistenceTests.cs` (monde, enfant, instance d'un asset, ancien fichier, Play). Docs : `docs/engine/component-persistence.md`, ADR-0583 et index. Commit : `feat(world): save the disabled state of an entity`.
- [ ] ⚠️ 1.3 Case « Enabled » dans Entity Details (D3). Attend la réponse de l'auteur.
  Fichiers : `EntityDetailsPanel.cs`. Test rouge : `Editor/Inspector/EntityDetailsInspectorTests`, annulation comprise. Docs : `docs/editor/world-and-entities-editor.md`. Commit : `feat(editor): enable or disable an entity in its details`.
- [ ] ⏳ 1.4 Garder la taille de vue de la caméra (S15-D32, D4).
  Fichiers : `CameraComponent.cs`, `EditorEntityJsonSerializer.cs`. Test rouge : `Editor/EditedWorldSaveStabilityTests`. Docs : `docs/engine/cameras-and-views.md`, `docs/tutorials/sprites.md`. Commit : `fix(cameras): save the authored viewport size`.

## 2. Monde et mode de jeu

- [ ] ⏳ 2.1 Remettre les réglages absents à leur défaut (S02-D12, D8).
  Fichiers : `World.cs`. Test rouge : nouveau `Scene/WorldReloadTests.cs`. Docs : `docs/engine/world-and-entities.md`. Commit : `fix(world): reset the settings a reloaded file does not write`.
- [ ] ⏳ 2.2 Retirer les contrôleurs d'un monde vidé (S02-D13, D8).
  Fichiers : `World.cs`. Test rouge : `Gameplay/WorldPlayerControllerTests`. Docs : même page. Commit : `fix(world): remove the player controllers of a cleared world`.
- [ ] ⏳ 2.3 Relancer et annuler un mode de jeu (S02-D15, D9).
  Fichiers : `ObjectiveGameplayMode.cs`, `GameplayObjective.cs`, `CollectItemsObjective.cs`, `SurviveTimerObjective.cs`. Test rouge : `Gameplay/GameplayModeRunnerTests`. Docs : `docs/engine/gameplay-mode.md`. Commit : `fix(gameplay): reset the objectives of a restarted mode`.
- [ ] ⏳ 2.4 Recalculer les politiques pour un composant enfant (S02-D23, D10).
  Fichiers : `SceneComponent.cs`. Test rouge : `Scene/EntityPolicyResolverTests`. Docs : `docs/architecture/world-and-entities.md`. Commit : `fix(world): follow child components in the entity policies`.

## 3. Particules

- [ ] ⏳ 3.1 L'effet décide de sa boucle (S19-D7, D5).
  Fichiers : `ParticleSystemComponent.cs`, `EditorEntityJsonSerializer.cs`, `ParticlePreviewViewport.cs`, `ParticleSceneThumbnailRenderer.cs`, `ParticleSystemDemo.cs`, `DebugToolsDemo.cs`. Test rouge : `Particles/ParticleSystemComponentTests` (trois valeurs, deux anciens fichiers, écriture). Docs : `docs/engine/particles.md`, `docs/tutorials/particles.md`, ADR-0584 et index. Commit : `feat(particles)!: let the effect decide its loop unless the component sets it`.
- [ ] ⏳ 3.2 Ne pas émettre depuis un émetteur désactivé (S19-D8, D6).
  Fichiers : `ParticleRuntimeInstance.cs`, `ParticleEmitterRuntime.cs`. Test rouge : `Particles/ParticleEmissionTests`, `ParticleSubEmitterTests`. Docs : `docs/engine/particles.md`, `docs/editor/particles-editor.md`. Commit : `fix(particles): keep a disabled emitter silent`.
- [ ] ⏳ 3.3 Donner son effet à Always Visible (S19-D8, D7).
  Fichiers : `World.cs`, `Entity.cs`, `ParticleSystemComponent.cs`. Test rouge : nouveau `Particles/ParticleAlwaysVisibleTests.cs`. Docs : même page. Commit : `fix(particles): draw an always visible effect in every view`.

## 4. Corps et coroutines

- [ ] ⏳ 4.1 Créer ou retirer le corps quand la physique est cochée (S05-D11, D11).
  Fichiers : `PhysicsBaseComponent.cs`. Test rouge : `Physics/CollisionComponentLifecycleTests`, `CharacterControllerRagdollBridgeTests`. Docs : `docs/engine/physics-and-collision.md`, ADR-0585 et index. Commit : `fix(physics): follow Simulate Physics during play`.
- [ ] ⏳ 4.2 Emmener les collisions d'une carte déplacée (S17-D9, D12).
  Fichiers : `TileMapComponent.cs`. Test rouge : nouveau `TileMap/TileMapMovedCollisionTests.cs` (position, rotation, échelle, parent, zéro travail au repos), mesure sur mille corps. Docs : `docs/engine/tilemaps.md`, `docs/architecture/tilemaps.md`. Commit : `feat(tilemaps): move the collisions with the map`.
- [ ] ⏳ 4.3 Exécuter les `finally` à l'arrêt (S07-D1, D13).
  Fichiers : `CoroutineManager.cs`, `CoroutineInstance.cs`. Test rouge : `Scripting/Coroutines/CoroutineManagerCoreTests`, `CoroutineWorldOwnershipTests`. Docs : `docs/engine/scripting-and-coroutines.md`, ADR-0586 et index. Commit : `fix(coroutines): run the finally blocks when a coroutine is stopped`.
- [ ] ⚠️ 4.4 Attendre de nouveau avec un `WaitForSeconds` réutilisé (S07-D5, D14). Attend la réponse de l'auteur.
  Fichiers : `WaitForSeconds.cs`. Test rouge : `CoroutineManagerInstructionTests`. Docs : même page. Commit : `fix(coroutines): wait again when a WaitForSeconds is reused`.

## 5. Fin

- [ ] ⏳ 5.1 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the world and entity state`.
- [ ] ⏳ 5.2 🧪 Essai de l'auteur, quinze minutes au plus, sur une copie d'un projet : enregistrer un monde sans rien changer et regarder le diff git ; passer un corps en statique, enregistrer, revenir en dynamique ; placer une explosion sans boucle ; désactiver un émetteur ; en Play, déplacer une carte de tuiles et marcher contre un mur.

## Points ouverts

- ⚠️ Case « Enabled », question à l'auteur : l'ajouter à Entity Details ? Conseil : oui ; sans elle, l'état enregistré ne peut venir que du code.
- ⚠️ S07-D5, question à l'auteur : un `WaitForSeconds` réutilisé doit-il attendre de nouveau ? Conseil : oui. Sans réponse, la tâche 4.4 et son exigence sont retirées.
