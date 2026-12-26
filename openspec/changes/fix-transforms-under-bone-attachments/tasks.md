# Tasks

Changement proposé le 2026-12-26, approuvé et lancé par l'auteur le même jour avec les recommandations de Q1 à Q5 (`design.md`, « Réponses de l'auteur »). Branche `chantier/bone-attachment-scale`, créée depuis `origin/main` = `c0790fec7`. Une tâche = un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt).

Chaque tâche de code commence par ses tests ; leur échec sur le code d'avant est noté sous la tâche, puis tests et correction entrent dans le même commit. Validation commune des tâches de code : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur, puis les tests ciblés de la tâche. Pas de suite complète avant 5.1.

## 1. Base et décision

- [x] ✅ 1.1 Noter les réponses à Q1 à Q5 dans `design.md`, ajuster les specs et retirer les tâches refusées. Si Q5 est acceptée, vérifier que `chantier/attachment-drawn-pose` est dans `main` et fusionner `main` ici ; sinon, s'arrêter et demander. Relire les lignes citées. Commit `docs(openspec): record the author answers for the bone attachment transforms`. Validation : `openspec validate fix-transforms-under-bone-attachments --strict`.
  - Fait : base = commit de fusion `551a0447a` (branche `chantier/drawn-pose-and-surface-sounds` : `c0790fec7`, la pose dessinée et les sons par surface), pris avant que `main` y soit avancé, sur consigne du coordinateur. Fusion sans conflit. Le code cité par `design.md` est inchangé, à quelques lignes de décalage. Aucune tâche retirée.
- [x] ✅ 1.2 Écrire l'ADR (décisions 1 à 4 et réponses de l'auteur) avec le skill `adr`. Le numéro est pris à ce moment, le premier libre sur `main` et les branches ouvertes ; 0420 est réservé. Index, et mention dans ADR-0432 et ADR-0402. Commit `docs(decisions): record the scale and position under a bone attachment`. Validation : `python -I Tools/check_docs.py --strict`.
  - Fait : ADR-0544, premier numéro libre sur toutes les branches locales et distantes ; index, et mention dans ADR-0432 et ADR-0402. Contrôle des documents : aucune violation.

## 2. Position et échelle

- [x] ✅ 2.1 (F) Écriture de `Position` d'une attache par le repère du parent, os compris. Tests d'abord dans `BoneAttachmentComponentTests.cs` : os déplacé et tourné, règle du monde, os d'échelle nulle, aucune allocation. `BoneAttachmentTestRig` reçoit l'échelle de main facultative. Commit `fix(scene): write the position of a bone attachment through its bone`. Validation : tests de l'attache, `EntityParentAttachmentTests`, `SceneComponentWorldPoseTests`.
  - Fait : `ParentFrameWithScale`, lu par l'écriture de `Position`. Sur le code d'avant, six cas échouent : les cinq de `WritingThePosition_CountsTheBone_AndReadsBack` et l'os d'échelle nulle ; le test d'allocation est une garde. 69 tests ciblés verts, deux solutions à 0 erreur.
- [ ] ⏳ 2.2 (A) `Scale` sous une attache, selon la décision 2. Tests d'abord dans `SceneComponentWorldScaleTests.cs` : os suivi ou non ; attache `AbsoluteScale` sous un modèle 0,01, lue et écrite ; son enfant et la racine d'une entité enfant ; miroir au-dessus ; `AbsoluteRotation` seule (longueur, et signe selon Q1) ; os négatif (selon Q2) ; os aplati ; modèle nul ; aucune allocation ; chaîne sans attache au bit près. Un test de dessin d'un sprite animé vérifie sa taille. Mettre à jour le commentaire de `AnimatedSpriteCollisionTimelineTests.cs:983-984`. Noter le coût d'une lecture. Commit `fix(scene): read and write the scale under a bone attachment as it is drawn`. Validation : ces tests, `AnimatedSprite`, `VideoSprite`, `MirroredParentCollisionComponentTests`, `StaticSpriteWorldTransformTests`, `Gizmo`.
- [ ] ⏳ 2.3 Test que `Scale`, dans la portée de rendu, suit l'échelle de l'os dessiné, et l'os logique hors d'elle. C'est une garde, sans code attendu : elle doit passer dès l'écriture. Commit `test(scene): cover the scale under a bone attachment in the render scope`. Validation : ce test et `BoneAttachmentRenderInterpolationTests`.

## 3. Parcours de la hiérarchie

- [ ] ⏳ 3.1 (B) `ScreenTexelGrid` sous une attache, selon la décision 3. Tests d'abord dans `ScreenTexelGridTests.cs`, par `TryCompute` : os déplacé et tourné, règle du monde, chaîne sans attache inchangée. Commit `fix(rendering): compute the texel grid of a sprite through its bone attachment`. Validation : `ScreenTexelGridTests`, puis `ScreenTexelSnapGpuTests` en série.
- [ ] ⏳ 3.2 (C) `IsDrawnJointSpatialParent` par le parent spatial. Test d'abord dans `RenderInterpolationDrawPathTests.cs` : refus, et liaison antérieure dessinée par la matrice ordinaire. Commit `fix(rendering): refuse a drawn joint binding through a bone attachment`. Validation : cette classe, puis `SkinnedMeshBlendOverrideGpuTests` en série.
- [ ] ⏳ 3.3 (D) `FindRenderClock` par le parent spatial. Test d'abord dans `VisualEffectRenderClockTests.cs` : horloge portée par l'attache. Commit `fix(effects): find the render clock of an anchor through its bone attachment`. Validation : `VisualEffectRenderClockTests`.
- [ ] ⏳ 3.4 (E) `SharesRenderClock` par le parent spatial. Test d'abord dans `CameraTrackComponentFollowTests.cs`, entité enfant listée à la main. Commit `fix(cutscenes): compare render clocks through the bone attachment of a followed entity`. Validation : `CameraTrackComponentFollowTests`.
- [ ] ⏳ 3.5 (Q4) `TransformGizmoComponent.FollowsASelectedAncestor` par le parent spatial. Test d'abord dans `CasaEngine.Tests/Editor/` : attache et entité tenue sélectionnées, un déplacement appliqué une fois. Commit `fix(editor): move an entity held by a selected bone attachment once`. Validation : tests `Gizmo`.
- [ ] ⏳ 3.6 Garde de non-régression : projection de rendu sous une entité placée par une attache tournée, dans `SimulationSpacePolicyTests.cs`. Le test doit passer dès l'écriture. Commit `test(scene): cover a render projection under a bone attachment`. Validation : cette classe.

## 4. Documentation

- [ ] ⏳ 4.1 Corriger `docs/engine/skinned-mesh-animation.md` (`:200`, `:222`, `:234`), `docs/engine/world-and-entities.md` (`:38`, `:276`), `docs/architecture/world-and-entities.md` (`:188`) et le commentaire périmé de `TextureFlipbookBoneAttachmentDemo.cs:174-176`. Écrire les limites retenues. Mettre à jour `Verified against`, les index et `docs/documentation-coverage.md` si une ligne change. Chercher les tutoriels et les images touchés. Commit `docs(engine): describe the scale and position under a bone attachment`. Validation : `python -I Tools/check_docs.py --strict`, build de `CasaEngine.MonoGame.sln`.

## 5. Validation finale

- [ ] ⏳ 5.1 Builds des deux solutions, suite complète par groupes sous le chien de garde (`Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), `openspec validate --all`, contrôle des documents, `TextureFlipbookBoneAttachmentDemo` lancée une fois, revue indépendante. Reste 🧪 si la recette visuelle de l'auteur manque. Commit `docs(openspec): record the validation of the bone attachment transforms`. Validation : résultats notés sous la tâche.
