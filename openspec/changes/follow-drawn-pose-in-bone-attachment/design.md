# Design

## Context

Voir `proposal.md`, « Why », pour le besoin, les faits vérifiés et les moteurs de référence. Points du code qui fixent l'approche (`main` = `2bbc62e3d`) :

- **Attache.** `GetBoneMatrix(bool withScale)` (`CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs:202-256`) est le seul endroit où l'attache lit la pose : `mesh.CurrentModelPose` (`:210`), résolution de l'os sur `pose.Skeleton` (`:223-231`), transformation `pose.GetTransform(_jointIndex)` (`:240`), puis réduction aux canaux suivis (`:241-255`). `ChainWithScale`, `ChainNoScale` (`:169-174`), les trois matrices du monde (`:102-150`), `Position` (`:153`) et la règle « monde » (`WorldRotation`, `:180-189`) passent tous par elle. Le statut `Status` est écrit à chaque lecture (`:206-239`).
- **Articulation dessinée.** `SkinnedMeshComponent.TryGetDrawnJoint` (`SkinnedMeshComponent.cs:387-416`) : pose lisible seulement si le runtime d'animation est celui du modèle courant (`GetReadableJointPose`, `:372-377`) ; horloge = celle de la racine de l'entité du modèle (`:396`) ; hors de sa portée, pose logique (`:397-401`) ; en capture différée, `SyncRenderPose()` (`:403-406`, qui crée la pose de rendu une fois s'il n'y en a pas, `:641-659`) ; sans pose de rendu de cette horloge, `false` (`:408-411`) ; sinon `SkinnedMeshRenderPose.GetDrawnJoint` (`SkinnedMeshRenderPose.cs:125-129`), qui recalcule la hiérarchie dessinée une fois par version de portée et par `Alpha` (`:508-528`) puis lit par valeur. `CanReadDrawnJoint` (`SkinnedMeshComponent.cs:365-370`) dit à l'avance si la lecture réussira.
- **Racine dessinée.** Dans la portée, `LocalTransform` rend l'état dessiné de toute racine attachée à une horloge (`CasaEngine/Core/Math/LocalTransform.cs:15-45`) ; `ComposeWorldMatrixWithScale` / `ComposeWorldMatrixNoScale` (`SceneComponent.cs:49-89`) composent les parents puis `Owner.ParentSpaceComponent`, qui est l'attache nommée par une entité enfant (`Entity.ParentSpaceComponent`, `CasaEngine/Framework/Scene/Entities/Entity.cs:89`). Le modèle sous l'attache est donc déjà placé à l'état dessiné ; seul l'os ne l'est pas.
- **Matrice locale présentée.** `SceneComponent.TryGetPresentedLocalMatrix` (`SceneComponent.cs:69-73`) n'est surchargée que par `PerspectiveCameraComponent` (`:231`) ; elle ne touche pas l'attache.
- **Capture synchrone.** `RegisterSynchronousRenderPose` (`SkinnedMeshComponent.cs:661-671`) remet l'interpolation de la racine à zéro quand un runtime prêt n'a pas encore de pose de rendu sur une horloge synchrone : la première pose est un placement, sans histoire inventée. Jusqu'à cette remise, `TryGetDrawnJoint` rend `false` dans la portée et le modèle n'est pas soumis (`:744-748`), alors que ses enfants sont déjà dessinés (`:728`).
- **Tests existants.** `CasaEngine.Tests/Animation/SkinnedMeshRenderPoseTests.cs` (lecture de l'articulation dessinée dans et hors de la portée, indices invalides, absence d'allocation par `AllocationWindow.Start()`), `CasaEngine.Tests/Scene/RenderInterpolation*Tests.cs`, `CasaEngine.Tests/Animation/BoneAttachmentComponentTests.cs` et `EntityParentAttachmentTests.cs` avec `BoneAttachmentTestRig` (os « Hand » qui va de l'origine à (4, 0, 0) en une seconde).

## Goals / Non-Goals

**Goals:**

- Dans la portée de rendu, ce qui est sous une attache (composant enfant, entité enfant attachée) est dessiné sur l'os tel qu'il est dessiné : même racine, même pose, même `Alpha`.
- Hors de la portée, l'attache rend exactement ce qu'elle rend aujourd'hui : la logique, la physique, l'audio et les traces lisent le pas logique.
- Aucune allocation à la lecture, aucun changement de format.

**Non-Goals:**

- Interpoler une attache sans horloge, ou extrapoler : rien n'est prédit (ADR-0350).
- Changer `CurrentModelPose`, la capture des poses, `TryGetDrawnJoint`, ou l'ordre de mise à jour.
- Changer les lecteurs d'os qui ne passent pas par l'attache (sons d'événements d'animation, sons et caméras de cinématique, effets) : ils ont leur propre règle (ADR-0369, ADR-0444).
- Changer l'espace parent d'un composant imbriqué sous la racine d'une entité enfant. La limite connue à la rédaction (espace appliqué deux fois) a été supprimée depuis dans `main` (ADR-0432).

## Decisions

### 1. Une seule lecture changée, dans `GetBoneMatrix`

Après la résolution de l'os sur la pose logique (inchangée), la transformation de l'os est :

- si la portée de rendu de l'horloge de la racine de l'entité du modèle est ouverte et que `mesh.TryGetDrawnJoint(_jointIndex, out drawn)` réussit : `drawn` ;
- sinon : `pose.GetTransform(_jointIndex)`, comme aujourd'hui (repli, Q2).

La réduction aux canaux suivis s'applique ensuite telle quelle. La condition « portée ouverte » est testée par l'attache avant l'appel : hors de la portée, le chemin d'aujourd'hui est gardé à l'identique, y compris quand `GetReadableJointPose` refuserait la pose (runtime pas encore celui du modèle courant), cas où `TryGetDrawnJoint` rendrait `false` alors que l'attache suit aujourd'hui l'os.

- Alternative (a) : un réglage sérialisé `follow_drawn_pose`. Écartée par la recommandation de Q1 : le comportement demandé est celui d'un socket, sans option ; un monde sans horloge ne voit rien.
- Alternative (b) : interpoler, dans l'attache, la matrice du monde de l'os entre deux pas. Écartée : ce n'est pas la hiérarchie dessinée (un os interpolé en monde ne suit pas la palette quand les rotations des parents changent ; ADR-0369 l'écarte pour les caméras), et cela demanderait des instantanés par attache.
- Alternative (c) : faire de l'attache une racine attachée à l'horloge. Écartée : l'attache n'a pas d'état de pas propre, elle dérive du modèle.

ADR-0413.

### 2. Logique et dessin : même accesseur, deux moments

L'attache garde la convention d'ADR-0350 : les mêmes accesseurs rendent l'état dessiné dans la portée et l'état exact hors d'elle. Un lecteur de logique (mise à jour, pas de physique, `BeforeStep` / `AfterStep`, audio, cinématique en logique) lit donc toujours la position du pas logique. Comme dans Godot, où la transformation globale ordinaire rend le pas courant et seule une lecture dédiée rend l'interpolé, la position logique reste celle de l'API ordinaire hors du dessin. Le code qui tourne dans `Draw` et veut l'état exact le lit hors de `Draw`, règle déjà écrite dans `docs/engine/render-interpolation.md` (« Render scope ») ; l'ajout d'un accesseur logique explicite est la question Q3.

### 3. Consommateurs

Dans la portée de rendu (changent, vers l'os dessiné) :

- **Composants sous l'attache** : sprites (`StaticSpriteComponent.Submit` lit `WorldMatrixWithScale`, `StaticSpriteComponent.cs:426-428`), modèles statiques ou à squelette sous l'attache, et tout composant dessiné à partir de sa matrice du monde.
- **Entité enfant attachée** (ADR-0427) : sa racine se place par `ParentSpaceComponent.WorldMatrixWithScale`, donc par l'os dessiné.
- **Règle « monde »** (ADR-0402) : la position (translation de la chaîne) vient de l'os dessiné ; une rotation ou une échelle prise dans le repère du monde ne dépend pas de l'os et ne change pas ; un canal qui n'est pas du monde vient de la chaîne dessinée.
- **Effets dessinés sur une horloge** (ADR-0378) : un élément `mesh` ou `particles` dont l'ancre est une entité attachée à une attache ne lit pas l'os dessiné : sa racine prend la place de l'ancre en logique, puis est dessinée entre ses places des deux derniers pas. Si l'os tourne pendant le pas, l'élément suit la corde et l'objet tenu suit l'arc. Les particules restent émises à la position logique.
- **Caméra de cinématique qui suit une entité au rendu** (`TryGetDrawnWorldPosition`, `CutsceneActionCoroutineFactory.cs:2120-2142`, sans modèle : `root.WorldMatrixWithScale`) : pour une entité attachée à une attache, la cible devient l'os dessiné, cohérent avec l'image. Le cas avec modèle lit déjà `TryGetDrawnJoint`.
- **Code de jeu dans `Draw`** (`GameplayProxy.Draw`, composants de jeu dessinés, `AfterRenderPipeline`, UI de fenêtre, éditeur hébergé) : voit l'os dessiné, comme il voit déjà la racine dessinée.

Hors de la portée (inchangés, vérifiés en tâche 1.1) :

- **Audio** : `SoundEmitterComponent.Update` (`:219-240`) et `AudioListenerComponent.Update` (`:89-93`, `Synchronize`, `:147`) lisent par `AudioScenePose` en mise à jour ; les sons d'événements d'animation (`AnimationEventSoundPlayer.cs:266-306`) et de cinématique (`TryGetSoundSourcePosition`, `CutsceneActionCoroutineFactory.cs:2157-2180`) lisent `CurrentModelPose` directement.
- **Physique** : les pas du moteur physique et de `CharacterMotionSystem` tournent en mise à jour.
- **Cinématiques et effets en logique** : actions, trajectoires, ancres d'effets (`VisualEffectRuntime.cs:1943-1995`) lisent la pose logique ou la racine en mise à jour.
- **Projection de rendu** (`RenderProjectionComponent`) : se place en mise à jour depuis la racine exacte.
- **Boîtes englobantes et élimination** : restent celles de la logique (ADR-0350, « Limits ») ; la tâche 1.1 vérifie qu'aucune boîte d'un composant sous une attache n'est recalculée dans la portée.

### 4. Repli dans la portée

Quand `TryGetDrawnJoint` rend `false` dans la portée (capture synchrone avant la première pose de rendu, runtime pas encore celui du modèle courant), l'attache prend la pose logique, comme aujourd'hui (recommandation de Q2). `Status` reste `FollowingBone` : il dit ce que l'attache suit, pas de quelle pose. Les cas `NoPose`, `UnknownBone` et `NotUnderSkinnedMesh` ne changent pas.

### 5. Allocation et coût

- `TryGetDrawnJoint` rend par valeur ; la hiérarchie dessinée est recalculée une fois par version de portée et par `Alpha`, partagée avec la palette du modèle : plusieurs attaches sur le même modèle ne la recalculent pas. Coût ajouté par lecture : un test de portée, une lecture de matrice.
- En capture différée, `SyncRenderPose` peut créer la pose de rendu à la première lecture dans la portée si `Update` ne l'a pas encore fait ; c'est l'allocation, une fois, que fait déjà `SkinnedMeshComponent.Draw`. En régime établi, aucune allocation : mesurée par `AllocationWindow.Start()`.
- La lecture dans la portée peut déclencher la capture différée d'un pas (`Flush`, `SkinnedMeshRenderPose.cs:510`), comme la lecture de la palette ; l'ordre « enfants dessinés avant le modèle » (`SkinnedMeshComponent.cs:728`) ne change donc pas la pose capturée (« The same read works before or after the mesh submits its draw », `docs/engine/render-interpolation.md`).

### 6. Le runtime d'animation existe avant l'entrée des enfants (ajout du 2026-12-23)

Dans `SkinnedMeshComponent.InitializeWithWorld`, l'acquisition du modèle par `SkinnedMeshAssetId`, son `Initialize` et `EnsureAnimationRuntime` passent avant `base.InitializeWithWorld(world)` ; le préchargement des sons d'événements, `RegisterSynchronousRenderPose` et `BindTextureFlipbooks` restent après, dans le même ordre. L'attache, initialisée par la base, lit donc une pose qui existe (la pose du runtime, avant toute mise à jour) et garde `Status` = `FollowingBone`.

Ce que l'ordre change, lu dans le code :

- `base.InitializeWithWorld` (`SceneComponent.cs:809-821`, `EntityComponent.InitializeWithWorld` vide) n'a besoin ni du modèle ni du runtime : il initialise les enfants, retient la matrice du monde du composant (qui ne dépend pas de la pose) et salit la boîte.
- `EnsureAnimationRuntime` appelle `RegisterSynchronousRenderPose` quand il crée un runtime (`SkinnedMeshComponent.cs:1599-1602`) : la remise à zéro de la racine sur une horloge synchrone se fait alors avant l'entrée des enfants ; un modèle enfant (sous une attache) l'appelle à son tour à son entrée, et l'appel de `:617` reste après la base : l'état final est le même qu'avant. `ResetRenderPose` sur un enfant sans runtime ne fait rien (`:1188-1196`).
- Une entrée qui échoue dans un enfant (attache mal placée) après l'acquisition du modèle : le retour arrière du monde détache tous les composants (`World.RollBackFailedEntry`, `World.cs:1444-1469`), donc `Detach` rend la prise sur le modèle (`SkinnedMeshComponent.Detach`).
- Moteurs de référence : Godot résout le `BoneAttachment3D` sur son `Skeleton3D` ; Unreal attache à un socket du squelette du modèle. Les pages citées dans `proposal.md` ne décrivent pas l'ordre d'entrée ; la règle retenue (la pose existe avant que ce qui la lit entre) est celle de l'auteur.

## Risks / Trade-offs

- [Un projet qui a une horloge voit ses objets tenus changer de place au dessin] → c'est la correction demandée ; hors de la portée, rien ne change ; sans horloge, rien ne change. Le changement est écrit dans l'ADR et la doc.
- [Repli sur la pose logique dans la portée : un enfant peut être dessiné une image avec l'os logique] → seulement avant la première pose de rendu en capture synchrone, image où le modèle lui-même n'est pas soumis (Q2).
- [L'éditeur hébergé tourne dans la portée (ADR-0350)] → un gizmo posé sur une attache montrerait l'os dessiné ; en édition sans jeu lancé, aucune horloge n'est attendue. Vérifié en 1.1.
- [Code de jeu qui lit l'attache dans `Draw` pour une décision de logique] → déjà une erreur de développeur pour toute racine attachée (ADR-0350) ; Q3.
- [Deux horloges : modèle sur une horloge, entité enfant attachée sur une autre] → l'os suit l'horloge du modèle, la racine de l'enfant la sienne ; la portée de chaque horloge s'ouvre pour tout le dessin du monde (`WorldRuntimeSystems.OpenRenderScopes`), donc les deux sont dessinées. Cas non testé aujourd'hui ; un test en 2.2.

## Migration Plan

Aucune migration : ni clé ni format. Retrait : revenir à la lecture de `CurrentModelPose` dans `GetBoneMatrix`.

## Open Questions

| Réf | Question | Recommandation |
|---|---|---|
| Q1 | Activation : (a) toujours, dès que la portée de l'horloge du modèle est ouverte ; (b) un réglage sérialisé par attache (`follow_drawn_pose`, faux ou vrai par défaut). | **(a)** : c'est le comportement d'un socket décidé le 2026-12-23 ; aucun monde sans horloge ne change ; un réglage n'aurait pas d'usage connu (garder un décalage visible avec la main dessinée). |
| Q2 | Repli dans la portée quand l'articulation dessinée n'est pas lisible : (a) pose logique, comme aujourd'hui ; (b) le modèle seul (identité), comme un os inconnu ; (c) ne pas dessiner ce qui est sous l'attache. | **(a)** : jamais de saut à l'origine du modèle, aucun nouveau cas de visibilité ; le cas ne dure qu'une image en capture synchrone, image où le modèle n'est pas soumis. |
| Q3 | Faut-il un accesseur explicite de l'état logique de l'attache pour du code qui tourne dans la portée (par exemple `TryGetLogicWorldMatrix`), comme `global_transform` face à `get_global_transform_interpolated()` dans Godot ? | **Non** : garder la règle d'ADR-0350 (même accesseur, état exact hors de `Draw`), qui vaut déjà pour toute racine ; aucun lecteur du moteur n'en a besoin (décision 3). À proposer à part si un besoin apparaît. |
| Q4 | Démo : (a) étendre `TextureFlipbookBoneAttachmentDemo` avec une horloge d'interpolation à pas lent et un bouton qui ouvre ou non la lecture dessinée pour comparer ; (b) ajouter une attache à `RenderInterpolationDemo`. | **(b)** sans bouton : la démo d'interpolation a déjà l'horloge et le pas lent ; l'objet tenu doit rester collé à la main à tout `Alpha`. Une comparaison avant/après se fait sur captures. |
| Q5 | ADR-0413 amende-t-elle ADR-0426 et ADR-0427 (mention « amended by ADR-0413 » dans leur statut et dans l'index), ou reste-t-elle seule ? | **Amender ADR-0426** (lecture de l'os) et **ADR-0427** (placement de l'entité enfant) : un lecteur de ces ADR doit savoir que la pose lue dépend de la portée. |

## Réponses de l'auteur

Le 2026-12-23, l'auteur a approuvé et lancé le changement avec les recommandations (« recommandations OK, plan pose dessinée approuvé et lancé ») :

- Q1 : (a), toujours actif dès que la portée de l'horloge du modèle est ouverte, sans réglage sérialisé.
- Q2 : (a), repli sur la pose logique, sans erreur ni avertissement, `Status` = `FollowingBone`.
- Q3 : non, pas d'accesseur logique explicite ; la règle d'ADR-0350 s'applique.
- Q4 : (b), la démo est une attache ajoutée à `RenderInterpolationDemo`.
- Q5 : ADR-0413 amende ADR-0426 et ADR-0427.
- Ajout du 2026-12-23 : la pose du modèle existe avant l'entrée de ses composants enfants (décision 6), tâche 2.3.
