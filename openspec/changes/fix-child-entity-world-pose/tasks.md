# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Validation commune, non répétée : les deux builds (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`), les tests ciblés cités, et `bash Tools/check-docs.sh --strict`. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche. Un test existant qui change de valeur attendue est cité avec sa raison ; tout autre échec arrête la tâche.

L'ordre est imposé : 1.1, 1.2, 1.3, puis 2.1.

## 1. Pose monde des composants

- [ ] ⏳ 1.1 S02-D3 : n'appliquer le parent qu'une fois (design, décision 1). Commit : `fix(scene): apply the parent entity once to the world pose`.
  - Rejouer d'abord le relevé des lecteurs sur le `main` du jour, et compléter `design.md` si un lecteur est apparu.
  - Fichiers : `SceneComponent.cs` (les six membres), `RenderProjectionComponent.cs`, `ScreenTexelGrid.cs`, commentaire d'`AudioScenePose.cs`.
  - Tests : nouveau `CasaEngine.Tests/Scene/SceneComponentWorldPoseTests.cs` : composant à un puis deux niveaux dans une entité enfant ; les trois matrices, `Position` et `Scale` n'appliquent le parent qu'une fois ; sans parent, valeurs strictement égales. `AudioListenerComponentTests.cs:90` renommé, 21 devient 11. Un cas d'entité enfant dans `ScreenTexelGridTests` et un pour `RenderProjectionComponent`.
  - ADR « World pose follows the matrices » (skill `adr`, `Proposed`), index, et mention dans l'ADR-0064.
  - Docs : `docs/engine/world-and-entities.md:276, 289`, `docs/engine/audio-system.md:666`, `docs/architecture/world-and-entities.md:187, 301`, `docs/engine/rendering-2d-3d-spaces.md:458`, `docs/documentation-coverage.md`.
- [ ] ⏳ 1.2 S02-D1 : composer les orientations (décision 2). Commit : `fix(scene): compose the parent orientation instead of adding it`.
  - Fichiers : `SceneComponent.cs`.
  - Tests, même classe : enfant à 90° sous un parent non tourné ; parent et enfant tournés sur deux axes ; égalité avec la rotation de `WorldMatrixNoScale` ; écrire puis relire ; norme 1 ; `Forward` et `Up`. Un test de `LightComponent.Direction` pour un spot enfant. Un test du gizmo : capturer puis rétablir l'instantané d'un déplacement laisse la rotation locale.
  - Docs : `docs/engine/world-and-entities.md:276`, `docs/architecture/world-editing.md:256`, `docs/engine/oriented-sprites.md:14`, `cutscene_commandes_sequentielles_async_coroutine.md:336`.
- [ ] ⏳ 1.3 S02-D2 : lire et écrire la position par la matrice (décisions 3 et 4). **Attend la réponse à P1.** Commit : `fix(scene): read and write the world position through the parent matrix`.
  - Fichiers : `SceneComponent.cs`, commentaire de `World.ApplyEntityShift` (`World.cs:536`).
  - Tests, même classe : lumière à 10 en x sous un parent en (100, 0, 0) tourné de 90°, lue en (100, 10, 0) ; parent mis à l'échelle ; écrire puis relire ; même valeur avec et sans interpolation de rendu ; aucune allocation. Verts sans changement : `WorldEntityShiftTests`, `RenderInterpolationTransformTests`, `StaticSpriteWorldTransformTests`, `PerspectiveCameraComponentTests`, `Camera2dComponentTests`.
  - Docs : `docs/engine/world-and-entities.md:254, 276` (dont la limite de `Scale`), `docs/engine/perspective-camera-component.md:15` ; chercher une entité enfant dans `docs/tutorials/`.

## 2. Corps dynamique d'une entité enfant

- [ ] ⏳ 2.1 S15-D34 : piloter le corps en coordonnées monde (décision 5). **Attend la réponse à P2.** Commit : `fix(physics): drive a dynamic body of a child entity in world space`.
  - Fichiers : `PhysicsBaseComponent.cs`.
  - Tests, nouveau `CasaEngine.Tests/Physics/ChildEntityDynamicBodyTests.cs` : entité enfant sous un parent déplacé puis tourné, après plusieurs pas la pose monde du composant est celle du corps ; le parent ne bouge pas ; parent déplacé en cours de simulation, l'enfant reste où la simulation le met ; entité de premier niveau, mêmes valeurs qu'avant ; décalage local selon P2 ; aucune allocation dans `Update`. Verts sans changement : `EntityShiftPhysicsTests`, `CollisionComponentLifecycleTests`, `PhysicsComponentReentryTests`, `BepuDynamicsTests`.
  - ADR « A dynamic body of a child entity is driven in world coordinates » (`Proposed`), index.
  - Docs : `docs/engine/physics-and-collision.md:258`, `docs/architecture/physics-and-collision.md:137`, `docs/engine/collision-2d-3d-architecture.md:61`.

## 3. Vérifications avant la fusion

- [ ] ⏳ 3.1 Vérifier une scène d'éditeur, sur une copie d'`EmptyProject`, et noter chaque résultat sous la tâche. Commit : `docs(openspec): record the editor check of the child entity poses`.
  - Cube à la position locale 0 sous un parent en (10, 0, 0) : dessin et gizmo au même endroit.
  - Parent tourné de 90° : déplacer et tourner l'enfant au gizmo, annuler, rétablir, enregistrer, rouvrir ; mêmes valeurs.
  - Lumière ponctuelle et spot enfants : repère et éclairage au même endroit.
  - Modèle importé à plusieurs niveaux de nœuds dans une entité enfant : modèle entier.
  - Corps dynamique dans une entité enfant : Play, chute normale, Stop.
  - Reprendre toute capture de `docs/images/` devenue fausse.
- [ ] ⏳ 3.2 Lancer les projets et démos de la table « À vérifier à l'écran » de `design.md`, un par un, avant et après le changement, et noter tout écart. Commit : `docs(openspec): record the sample check of the world pose fix`. Un écart non expliqué passe la tâche en ⚠️. Elle reste 🧪 tant que l'auteur n'a pas vu RPGDemo et la scène de 3.1.
- [ ] ⏳ 3.3 Contrôler les jeux externes, en lecture seule. Commit : `docs(openspec): record the read-only check of the external games`.
  - Demander d'abord à l'auteur les dossiers des jeux (P3) ; sans réponse, ⚠️ et arrêt.
  - Dans leurs `.world` et `.entity` : lister les entités enfants dont la position, la rotation ou l'échelle locale n'est pas neutre, et celles dont le parent est déplacé, tourné ou mis à l'échelle.
  - Dans leurs scripts : chercher ceux qui soustraient, inversent ou divisent la pose d'un parent, et ceux qui écrivent une pose monde dans un transform local.
  - Livrer la liste des compensations à l'auteur. Aucune modification : chaque correction se fait dans le dépôt du jeu, avec l'accord de l'auteur.
  - Le changement n'est pas fusionné avant la fin de cette tâche.

## 4. Intégration

- [ ] ⏳ 4.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), les tests graphiques en série, `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus, avec la liste des lecteurs, et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the world pose fix`.

## Points ouverts

- P1 (matrice avec ou sans échelle) bloque 1.3. P2 (corps décalé de son parent) bloque 2.1. P3 (dossiers des jeux externes) bloque 3.3, donc la fusion. Texte et propositions : `design.md`, Open Questions.

## Workflow follow-up

- Recette de l'auteur sur 3.1 et 3.2.
- Corrections dans les jeux, si 3.3 en trouve, avec l'accord de l'auteur.
- Passage des deux ADR de `Proposed` à `Accepted`.
- `openspec archive fix-child-entity-world-pose` après la fusion.
