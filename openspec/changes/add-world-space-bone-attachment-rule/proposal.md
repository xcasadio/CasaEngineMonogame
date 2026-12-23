# Proposal

## Why

Un projet qui se sert du moteur doit tenir un objet à un os d'un personnage animé (un sprite dans une main) qui suit la **position** de l'os mais garde une rotation et une échelle définies dans le repère du monde : un sprite qui reste face à l'écran pendant que le personnage tourne, avec un décalage exprimé dans les axes du monde. L'attache d'os du moteur (ADR-0399, ADR-0400) ne le permet pas : même sans suivre la rotation ni l'échelle de l'os, elle garde toujours celles du modèle et de ses parents. Le seul recours est que le code de jeu annule à chaque image la rotation du personnage, ce qu'un moteur moderne ne demande pas.

Faits vérifiés à `main` = `e4fa920bb` :

- `BoneAttachmentComponent.GetBoneMatrix` réduit la transformation de l'os aux canaux suivis : avec `FollowRotation` faux la rotation de l'os est remplacée par l'identité, avec `FollowScale` faux l'échelle de l'os est retirée (`CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs:111-165`, réduction `:150-164`).
- Ses trois matrices du monde multiplient ensuite par la matrice du monde du modèle parent puis par l'espace de l'entité parente (`BoneAttachmentComponent.cs:82-89`, par `SceneComponent.ToWorldWithScale` et `ToWorldNoParentScale`, `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:46-75`). Le canal non suivi « garde celui du modèle » (spec `bone-attachment` du changement `add-mesh-texture-flipbook-and-bone-attachment`, exigence « Canaux suivis ») : la rotation et l'échelle du modèle et de toute sa chaîne de parents restent dans le repère de l'attache.
- Une entité enfant attachée a pour espace parent l'attache résolue (`Entity.ParentSpaceComponent`, `CasaEngine/Framework/Scene/Entities/Entity.cs:88`) ; sa racine est donc placée dans ce repère.
- Un `StaticSpriteComponent` est dessiné par `WorldMatrixWithScale` (`StaticSpriteComponent.Submit`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:385-398`, matrice lue `:387`) : sa rotation et son décalage locaux tournent avec le modèle.
- Le moteur n'a pas de mode « face à la caméra » pour un sprite : `billboard` n'apparaît que dans les particules (`CasaEngine/Framework/Particles/ParticleEnums.cs:49`, `ParticleRendererComponent.BuildBillboardBuffers`, `CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs:134-136`, qui lit les axes de la caméra dans `frame.View`). La seule façon documentée de tenir un sprite face à la caméra est d'en faire un enfant de la caméra (`docs/engine/oriented-sprites.md`, « Attaching a picture to a camera »).

Comment font les moteurs modernes (documentation officielle) :

- Unreal : `USceneComponent::bAbsoluteRotation` — « If RelativeRotation should be considered relative to the world, rather than the parent » ; de même `bAbsoluteScale` et `bAbsoluteLocation`. `EAttachmentRule::KeepWorld` ne règle que l'instant de l'attache (« Automatically calculates the relative transform such that the attached component maintains the same world transform ») : ce n'est pas un comportement continu, c'est `bAbsoluteRotation` qui correspond au besoin.
- Unity : `PositionConstraint` — « A Position Constraint component moves a GameObject to follow its source GameObjects » ; la rotation est l'affaire d'un composant distinct (`RotationConstraint`).
- Godot : `SpriteBase3D.billboard` (`BaseMaterial3D.BillboardMode`) — « The billboard mode to use for the sprite ».

## What Changes

- **Règle « monde » par canal sur l'attache d'os** : deux réglages additifs du composant d'attache, rotation et échelle « dans le repère du monde ». Quand l'un est vrai, la rotation (ou l'échelle) de l'attache est sa rotation (ou échelle) locale prise comme valeur du monde ; ni l'os, ni le modèle, ni ses parents n'y contribuent. La position reste celle de l'os (décalage local compris, selon les canaux suivis). Ce qui est sous l'attache, composant enfant ou entité enfant attachée, s'y place comme avant.
- **Mode « face à la caméra » d'un sprite** (option demandée) : un réglage additif de `StaticSpriteComponent` ; quand il est actif, le sprite est dessiné, pour chaque vue, avec la rotation de la caméra de cette vue à la place de sa rotation du monde ; sa position et son échelle du monde sont gardées.
- **Sérialisation additive** (valeurs par défaut qui gardent les fichiers existants), lecture et écriture éditeur, démo, documentation et ADR.

Aucun changement incompatible : un monde existant se charge, se place et se dessine comme avant.

### Points à valider par l'auteur

Les questions et les recommandations sont dans `design.md`, « Open Questions » ; les specs suivent les recommandations.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `bone-attachment` : ajout de la règle « monde » de la rotation et de l'échelle de l'attache. La capacité est créée par le changement `add-mesh-texture-flipbook-and-bone-attachment`, fusionné dans `main` mais pas encore archivé : ses specs ne sont pas encore dans `openspec/specs/`. Les exigences de ce changement sont donc écrites en ajouts, et ce changement s'archive après lui.
- `sprite-rendering` : ajout du mode « face à la caméra » de `StaticSpriteComponent`.

## Impact

- **Runtime** : `BoneAttachmentComponent` (deux propriétés sérialisées, trois matrices du monde) ; `StaticSpriteComponent` (propriété, lecture JSON, boîte englobante) ; `SpriteRendererComponent` (rotation remplacée au dessin, par vue, sur chaque chemin qui pose la matrice `World`).
- **Éditeur** : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` pour la clé du sprite ; les propriétés de l'attache passent par le mécanisme générique `[SerializedProperty]` (ADR-0118), comme ses propriétés actuelles.
- **Tests** : `CasaEngine.Tests/Animation/BoneAttachmentComponentTests.cs`, `CasaEngine.Tests/Animation/EntityParentAttachmentTests.cs`, `CasaEngine.Tests/Scene/StaticSpriteWorldTransformTests.cs` (ou fichiers voisins).
- **Démo** : extension de `TextureFlipbookBoneAttachmentDemo` (`CasaEngine.Demos/Demos/`).
- **Docs** : `docs/engine/skinned-mesh-animation.md` (« Bone attachments »), `docs/engine/oriented-sprites.md`, `docs/engine/static-sprite-component.md` ; ADR-0402 et ADR-0403 dans `docs/decisions/`.
- Aucune nouvelle dépendance.
- Lié : le défaut de l'accesseur `SceneComponent.Orientation` est traité à part par le changement `fix-scene-component-world-orientation` ; ce changement-ci n'en dépend pas.
