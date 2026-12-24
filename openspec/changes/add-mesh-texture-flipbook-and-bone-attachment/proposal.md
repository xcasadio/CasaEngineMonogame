# Proposal

## Why

Un projet qui se sert du moteur doit animer une partie de la texture d'un modèle à squelette (par exemple des yeux qui clignent : une suite d'images, une durée par image, puis une attente aléatoire avant de recommencer) et accrocher un objet (un sprite, une autre entité) à un os d'un modèle animé. Aujourd'hui, le seul moyen est d'écrire dans la texture depuis le CPU (`Texture2D.SetData`) et de recopier soi-même la position de l'os à chaque image, ce qu'un moteur moderne ne demande pas.

Faits vérifiés à `main` = `77bbb39fd` :

- **Flipbook** : aucun flipbook de matériau ni de maillage ; le mot n'apparaît que dans les particules (`CasaEngine/Framework/Particles/Serialization/ParticleEffectAssetJsonSerializer.cs:255-312`). Les matériaux ont une transformation d'UV animée (échelle, décalage, défilement, sous-rectangle de bouclage ; `CasaEngine/Framework/Materials/Runtime/MaterialBase.cs:106-205`, ADR-0324, ADR-0325) et des décalages posés par le jeu par emplacement (`MaterialUvOffsetOverrides.cs:5-60`), mais seuls les modèles statiques s'en servent (`StaticMeshRendererComponent`, `StaticModelComponent.cs:52`, `:279`) ; ni `SkinnedMeshComponent` ni `skinEffect.fx` ne lisent de transformation d'UV (recherche `UvTransform|GetUvTransform|UvOffsetOverrides`). Un modèle à squelette a une texture par maillage (`RiggedModel.RiggedModelMesh.Texture`, `TextureName`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:1099-1107`), posée à chaque dessin (`RiggedModel.cs:250-266`, `:497-603`).
- **Attache à un os** : rien (recherche `BoneAttach|AttachToBone|ParentBone|SocketComponent` : aucun résultat ; `Framework/Assets/Sprites/Socket.cs` est un point 2D d'asset sprite). Seule l'action de cinématique `PlaySound` place une voix sur un os : `pose.GetTransform(joint)` en espace du modèle, multiplié par `WorldMatrixWithScale` du maillage (`CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs:1262-1322`, ADR-0317). La pose courante est publique (`SkinnedMeshComponent.CurrentModelPose`, `SkinnedMeshComponent.cs:181`) et mise à jour dans `Update` (`:391-401`). Les matrices du monde d'un `SceneComponent` sont calculées à la lecture, par son `Parent` puis la racine de l'entité parente (`SceneComponent.cs:30-91`).

## What Changes

- **Flipbook de région de texture d'un modèle à squelette** : sur un maillage désigné par le nom de sa texture, un rectangle de la texture (en coordonnées de texture) montre tour à tour des images rangées ailleurs dans la même texture ; durée par image en secondes ; mode `Loop` ou `Once` ; attente après la dernière image tirée entre un minimum et un maximum en secondes ; avance par le temps du monde du composant, état par instance. Aucune écriture dans la texture.
- **Composant d'attache à un os** : un composant de scène placé sous un `SkinnedMeshComponent` nomme un os ; sa matrice du monde suit cet os dans la pose courante ; ce qui est attaché dessous le suit. Règles par canal : position (toujours), rotation et échelle (suivies ou non).
- **Attache d'une entité enfant à cette attache** : une entité enfant peut nommer l'attache de son entité parente au lieu de sa racine.
- **Sérialisation additive** dans les mondes, éditeur (lecture et écriture des nouveaux champs), démo, documentation et ADR.

Aucun changement incompatible : un monde existant se charge et se dessine comme avant.

### Points à valider par l'auteur (les specs suivent les recommandations)

| Réf | Question | Recommandation |
|---|---|---|
| Q1 | Forme du flipbook : (a) **région** — les UV qui tombent dans un rectangle source sont redirigées vers le rectangle de l'image courante, dans la même texture, sans toucher la géométrie ; (b) **matériau entier** — décalage d'UV de tout le maillage par image (nœud Flipbook d'Unreal, de Shader Graph), ce qui demande que les faces animées aient leur propre maillage ; (c) région avec les images dans une seconde texture | **(a)** : couvre un détail animé dans une texture partagée sans découper le modèle ; une seule texture échantillonnée. (b) reste faisable plus tard sur la même base. |
| Q2 | Composants visés : (a) modèles à squelette seulement ; (b) aussi les modèles statiques | **(a)** : besoin exprimé ; les modèles statiques ont déjà la transformation d'UV et les décalages posés par le jeu (ADR-0324). |
| Q3 | Tirage de l'attente aléatoire : (a) générateur par composant avec une graine réglable (défaut : graine tirée à la création) ; (b) générateur global | **(a)** : reproductible en test, indépendant des autres instances. |
| Q4 | Forme de l'attache : (a) composant dédié sous le maillage (`BoneAttachment3D` de Godot) ; (b) propriété « os parent » sur tout `SceneComponent` (socket d'`AttachToComponent` d'Unreal) | **(a)** : ne touche pas le calcul des matrices de tous les composants. |
| Q5 | Entités attachées : (a) une entité enfant nomme l'attache de son parent (`AttachToActor` avec socket d'Unreal) ; (b) composants de la même entité seulement | **(a)** : le besoin porte sur des entités distinctes ; une seule branche de plus dans le calcul de la matrice d'une entité enfant. |
| Q6 | Maillage sans pose (pas d'animation) : (a) l'attache suit le maillage sans décalage d'os ; (b) erreur | **(a)**, avec un avertissement unique au premier constat. |

## Capabilities

### New Capabilities

- `mesh-texture-flipbook` : animation d'une région de la texture d'un maillage de modèle à squelette par une suite d'images, en secondes.
- `bone-attachment` : composants et entités qui suivent un os d'un modèle à squelette animé.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `SkinnedMeshComponent` (flipbooks par maillage, état et avance), `RiggedModel` (paramètres de région posés par maillage au dessin), `CasaEngine/Content/Shaders/skinEffect.fx` (redirection des UV, passes diffuse et PBR, et passes de profondeur ou d'ombre si elles échantillonnent la texture), nouveau composant d'attache dans `CasaEngine/Framework/Scene/Entities/Components/`, `SceneComponent` (matrice d'une entité enfant attachée).
- **Éditeur** : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (écriture des nouveaux champs, `SaveSkinnedMeshComponent` `:891`, et du nouveau composant).
- **Tests** : `CasaEngine.Tests/` (scène, rendu, sérialisation).
- **Démo** : `CasaEngine.Demos/Demos/` (une démo de modèle à squelette existante étendue, ou une nouvelle).
- **Docs** : `docs/engine/skinned-mesh-animation.md`, `docs/engine/material-uv-transform.md` (renvoi), ADR dans `docs/decisions/` (dernier : 0344).
- Aucune nouvelle dépendance.
