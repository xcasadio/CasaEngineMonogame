# Proposal

## Why

Un composant d'attache d'os (ADR-0399) et l'entité enfant qui le nomme (ADR-0400) doivent être dessinés là où l'os est **dessiné**, comme un objet tenu par un socket. Avec une horloge d'interpolation du rendu (ADR-0350), ce n'est pas le cas : dans la portée de rendu, le modèle est dessiné avec ses articulations interpolées entre ses deux derniers pas, mais l'attache lit la pose logique, celle du dernier pas. L'objet tenu est alors dessiné avec la racine interpolée du modèle et l'os du dernier pas : il se décale de la main dessinée d'un pas au plus, et ce décalage varie d'une image à l'autre tant que le pas n'est pas fini. Le code de jeu n'a aucun moyen propre de le corriger.

Faits vérifiés à `main` = `2bbc62e3d` :

- L'attache lit l'os dans `SkinnedMeshComponent.CurrentModelPose` (`CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs:210`, transformation de l'os `:240`), dans `GetBoneMatrix` (`:202-256`), qui sert aux trois matrices du monde (`:102-150`, chaînes `:169-174`) et donc à `Position` (`:153`).
- `CurrentModelPose` rend toujours la pose logique (`SkinnedMeshComponent.cs:318` ; `docs/engine/render-interpolation.md`, « Read a drawn joint (ADR-0369) »).
- `SkinnedMeshComponent.TryGetDrawnJoint(int, out Matrix)` (`SkinnedMeshComponent.cs:387-416`) rend, par valeur, la transformation d'une articulation dans l'espace du modèle : dans la portée de rendu de l'horloge de la racine de l'entité du modèle, celle de la hiérarchie dessinée qui sert à la palette (`SkinnedMeshRenderPose.GetDrawnJoint`, `CasaEngine/Framework/Animations/SkinnedMeshRenderPose.cs:125-129`, cache par version de portée et `Alpha`, `:508-528`) ; hors de la portée, ou sans horloge, la pose logique ; `false` sans pose lisible, sans articulation, ou, en capture synchrone, sans pose de rendu (`:408-411`).
- Dans la portée, la racine du modèle est déjà dessinée interpolée : les accesseurs de `LocalTransform` rendent l'état dessiné (`CasaEngine/Core/Math/LocalTransform.cs:15-45`), et les matrices du monde d'un composant composent celles de ses parents puis de l'espace de l'entité parente (`SceneComponent.ComposeWorldMatrixWithScale`, `ComposeWorldMatrixNoScale`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:49-89`). Seul l'os de l'attache n'est pas dessiné.
- `SkinnedMeshComponent.Draw` dessine ses composants enfants avant de soumettre le modèle (`SkinnedMeshComponent.cs:725-728`) ; en capture synchrone sans pose de rendu, il ne soumet pas le modèle (`:744-748`), mais ses enfants sont déjà dessinés.
- Le moteur lit déjà l'articulation dessinée dans deux cas voisins : le suivi d'une articulation par une caméra de cinématique au rendu (`CutsceneActionCoroutineFactory.cs:2120-2142`, ADR-0369) et le placement d'un modèle enfant par `BindDrawnJointXZ` (`SkinnedMeshComponent.GetSubmissionWorldMatrix`, `:778-793`, ADR-0370).
- Le changement `add-world-space-bone-attachment-rule` note dans son suivi que l'attache lit la pose logique alors que le modèle est dessiné interpolé, et qu'aucun test ne mesure l'écart.

Ajout de l'auteur le 2026-12-23, défaut d'entrée dans le monde, vérifié à `main` = `2bbc62e3d` :

- `SkinnedMeshComponent.InitializeWithWorld` appelle d'abord `base.InitializeWithWorld` (`SkinnedMeshComponent.cs:600-602`), puis seulement acquiert son modèle par `SkinnedMeshAssetId` et crée son runtime d'animation (`:606-615`). `SceneComponent.InitializeWithWorld` initialise les enfants puis lit `WorldMatrixWithScale` (`SceneComponent.cs:809-818`) : l'attache, enfant du modèle, lit son os à son entrée alors que `CurrentModelPose` est encore `null`, et écrit une fois l'avertissement « has no animated pose » (`BoneAttachmentComponent.cs:213-221`), même pour un modèle qui joue un clip dès la mise à jour suivante. Un modèle affecté par le code avant l'entrée (propriété `SkinnedMesh`, `:84-98`) a déjà son runtime et n'est pas touché.
- Le runtime crée sa pose dès sa construction (`SkinnedMeshAnimationRuntime.cs:51`, `ModelPose`, `:67`).

Comment font les moteurs modernes (documentation officielle lue le 2026-12-23) :

- **Unreal** : « Sockets are dedicated attach points within the hierarchy of your Skeleton » ; « Once set up, you can attach your objects, weapons, and other actors to the Socket » ([Skeletal Mesh Sockets](https://dev.epicgames.com/documentation/en-us/unreal-engine/skeletal-mesh-sockets-in-unreal-engine)). La page ne dit pas à quel moment de la frame l'objet attaché lit l'os. La page d'API `USceneComponent::GetSocketTransform` n'a pas pu être lue (contenu vide) : elle n'est pas citée.
- **Unity** : un os est un `Transform`, et « Every Transform can have a parent, which allows you to apply position, rotation and scale hierarchically » ([Transform](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/transform)) : un objet enfant d'un os suit le `Transform` de l'os tel qu'il est dessiné. L'interpolation d'un `Rigidbody` « delays the Rigidbody's pose by one physics update » et « the physics system takes control of the Rigidbody's transform » ([Rigidbody interpolation](https://docs.unity.com/en-us/engine/current/manual/physics-section/physics-overview/rigidbody/rigidbody-interpolation)) ; la page ne dit rien des enfants. La page de l'ordre d'exécution ne décrit pas en texte le moment où l'animation écrit les transformations (diagramme seulement) : elle n'est pas citée.
- **Godot** : `BoneAttachment3D` « selects a bone in a Skeleton3D and attaches to it » ([BoneAttachment3D](https://docs.godotengine.org/en/stable/classes/class_boneattachment3d.html)). Avec l'interpolation physique, « the child's inherited transform will still be interpolated if the parent is moving » et « Only the child's local transform is uninterpolated » ; `get_global_transform_interpolated()` est réservée à des cas comme les caméras, la transformation globale ordinaire rendant celle du pas courant ([Advanced physics interpolation](https://docs.godotengine.org/en/stable/tutorials/physics/interpolation/advanced_physics_interpolation.html)).

Dans les trois moteurs, ce qui est attaché est dessiné dans le repère de ce qui est dessiné ; la logique garde l'état du pas. Le moteur suit déjà cette règle pour les transformations (ADR-0350) ; l'attache d'os est le seul maillon qui lit la logique pendant le dessin.

## What Changes

- **L'os de l'attache, dans la portée de rendu, est l'os dessiné.** `BoneAttachmentComponent.GetBoneMatrix` lit l'articulation par `TryGetDrawnJoint` quand la portée de rendu de l'horloge du modèle est ouverte, et garde la lecture actuelle (`CurrentModelPose`) sinon. Les trois matrices du monde, `Position`, `Orientation`, la règle « monde » (ADR-0402), les composants enfants et l'entité enfant attachée suivent sans autre changement, puisqu'ils passent tous par `GetBoneMatrix`.
- **La logique ne change pas.** Hors de la portée de rendu (mises à jour, pas de physique, audio, cinématiques, effets émis, traces), l'attache rend exactement ce qu'elle rend aujourd'hui. Sans horloge, rien ne change du tout.
- **Pose présente à l'entrée.** `SkinnedMeshComponent.InitializeWithWorld` acquiert son modèle et crée son runtime d'animation avant d'initialiser ses composants enfants : une attache chargée avec le monde trouve la pose du modèle à son entrée et n'écrit plus d'avertissement « pas de pose », comme un socket résolu une fois le modèle prêt.
- **Repli explicite** quand l'articulation dessinée n'est pas lisible dans la portée (Q2), **aucune allocation** à la lecture, tests, démo, documentation et ADR-0413.
- Aucune clé sérialisée, aucun changement de format, aucune API publique ajoutée (sous réserve de Q1 et Q3).

Numéro d'ADR réservé : **ADR-0413** (index `docs/decisions/README.md` : dernier numéro ADR-0412).

### Points à valider par l'auteur

Les questions et les recommandations sont dans `design.md`, « Open Questions » ; les specs suivent les recommandations.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `bone-attachment` : l'os suivi est, dans la portée de rendu, celui de la pose dessinée ; hors de la portée, celui de la pose logique. La capacité est créée par `add-mesh-texture-flipbook-and-bone-attachment` et étendue par `add-world-space-bone-attachment-rule`, fusionnés dans `main` mais pas encore archivés : ses specs ne sont pas encore dans `openspec/specs/`. Les exigences de ce changement sont donc écrites en ajouts, et il s'archive après eux.

## Impact

- **Runtime** : `CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs` (`GetBoneMatrix` seulement) ; `SkinnedMeshComponent.InitializeWithWorld` (ordre de l'entrée). Aucun changement attendu dans `SkinnedMeshComponent` ni dans `SkinnedMeshRenderPose` (vérifié en tâche 1.1).
- **Éditeur** : aucun code ; vérification du gizmo et de l'éditeur hébergé, qui tournent dans la portée (ADR-0350), en tâche 1.1.
- **Consommateurs** (détail dans `design.md`, décision 3) : composants sous l'attache, entité enfant attachée, règle « monde », éléments d'effets dessinés sur l'horloge de leur ancre (ADR-0378), suivi d'entité par une caméra au rendu ; inchangés : audio, physique, cinématiques et effets en logique, projection de rendu, boîtes englobantes.
- **Tests** : `CasaEngine.Tests/Animation/BoneAttachmentComponentTests.cs`, `CasaEngine.Tests/Animation/EntityParentAttachmentTests.cs` (ou fichier voisin `BoneAttachmentRenderInterpolationTests.cs`), avec `BoneAttachmentTestRig`.
- **Démo** : `CasaEngine.Demos/Demos/TextureFlipbookBoneAttachmentDemo.cs` ou `RenderInterpolationDemo.cs` (Q4).
- Aucune nouvelle dépendance.

## Documentation Impact

- **Engine** : `docs/engine/skinned-mesh-animation.md` (« Bone attachments » : pose lue dans et hors de la portée, repli, ordre de mise à jour) et `docs/engine/render-interpolation.md` (« Read a drawn joint » : l'attache comme lecteur ; « Limits ») ; lignes de `docs/engine/README.md`.
- **Editor** : aucun, sauf si la tâche 1.1 montre un effet sur le gizmo (alors une limite dans le guide de l'éditeur concerné).
- **Architecture** : aucun.
- **Tutorials** : aucun.
- **ADR** : ADR-0413 dans `docs/decisions/`, ligne de l'index ; mention « amended by ADR-0413 » sur les lignes d'ADR-0399 et d'ADR-0400 de l'index.
- **Screenshots** : aucune dans le dépôt ; la recette visuelle de la démo se fait sur captures hors dépôt.
- **Examples** : aucun extrait de code nouveau ; les extraits JSON des documents restent valides (aucune clé ajoutée).
- **Documentation validation** : `bash Tools/check-docs.sh --strict --only <fichiers touchés>` ; ligne du système dans `docs/documentation-coverage.md` mise à jour si elle existe.
