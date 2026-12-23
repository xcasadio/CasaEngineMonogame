# Tasks

Changement proposé le 2026-12-23, en attente de l'approbation de l'auteur (questions Q1 à Q3 de `design.md`). Aucun code avant approbation et lancement. Branche dédiée créée depuis `main` (`e4fa920bb` à la proposition). Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` (l'éditeur lit et écrit `Orientation`). Tests : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.

## 1. Reproduction et ADR

- [ ] ⏳ 1.1 Confirmer, appelant par appelant, que chaque appelant classé « inchangé » dans `proposal.md` vise une entité sans parent dans ses usages du dépôt (démos, tests, actions), et recenser à nouveau les références de `SceneComponent.Orientation`, `Forward` et `Up` (serveur de langage puis `rg`). Validation : constats écrits sous la tâche avec fichier:ligne ; tout appelant qui vise une entité enfant est listé comme « corrigé ».
- [ ] ⏳ 1.2 Tests de reproduction des scénarios de `scene-component-transform` (nouveau fichier `CasaEngine.Tests/Scene/SceneComponentWorldOrientationTests.cs`) : racine sans parent bit à bit ; parent tourné de 90 degrés ; rotations qui ne commutent pas comparées à `WorldMatrixNoScale` ; racine d'une entité enfant ; écrire puis relire ; matrice après écriture ; `Forward` sous un parent ; orientation d'une attache d'os égale à la rotation de sa matrice sans échelle ; aucune allocation. Commit `test(scene): reproduce the world orientation of a component under a parent`. Validation : les tests sans parent passent, ceux sous un parent échouent sur le code actuel ; sorties notées sous la tâche ; build vert.
- [ ] ⏳ 1.3 Écrire ADR-0404 (skill `adr`, modèle `docs/decisions/template.md`, section « How modern engines do it » : `USceneComponent::GetComponentRotation` d'Unreal, `Transform.rotation` d'Unity, `Node3D.global_basis` de Godot, citées depuis leur documentation officielle) et l'inscrire dans `docs/decisions/README.md`. Validation : `bash Tools/check-docs.sh --strict` (ou vérification par script, raison écrite).

## 2. Correction

- [ ] ⏳ 2.1 `SceneComponent.Orientation` selon les décisions 1 à 3 du design. Validation : tests de 1.2 verts ; suite complète verte (en particulier `RestoreTransformCutsceneActionTests`, `FaceEntityCutsceneActionTests`, `FollowPath*Tests`, `CharacterController*Tests`, `StaticSpriteWorldTransformTests`, `BoneAttachmentComponentTests`, `EntityParentAttachmentTests`) ; builds des deux solutions.
- [ ] ⏳ 2.2 Vérification dans l'éditeur : rotation par gizmo et édition de `Orientation` dans l'Inspector d'un composant imbriqué sous un parent tourné, puis annulation. Validation : observations notées ; reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.3 Documentation : retirer ou réécrire la limite O6 de `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` (garder ce qui reste vrai pour `Position`), mettre à jour la remarque d'`AudioScenePose.cs` (seuls `Position` et l'espace appliqué deux fois restent faux) et la limite (4) de l'attache dans `docs/engine/skinned-mesh-animation.md`. Validation : `bash Tools/check-docs.sh --strict` (ou vérification par script, raison écrite).

## 3. Intégration

- [ ] ⏳ 3.1 Builds complets des deux solutions, suite de tests complète, `openspec validate --all`, revue par l'agent `verifier` (action `independent-review`). Validation : sorties et verdict notés sous la tâche.

## Workflow follow-up

- Proposer à part la correction de l'espace de l'entité parente appliqué deux fois (Q2), puis celle de `Position` et `Scale` (Q1), si l'auteur le retient.
