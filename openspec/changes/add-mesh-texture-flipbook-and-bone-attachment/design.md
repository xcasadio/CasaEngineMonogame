# Design

## Context

Voir `proposal.md` (Why, avec les faits vérifiés) et les deltas `specs/mesh-texture-flipbook/spec.md` et `specs/bone-attachment/spec.md`.

État du code utile à l'approche (`main` = `77bbb39fd`) :

- **Dessin d'un modèle à squelette.** Une texture par maillage (`RiggedModelMesh.Texture`, nom `TextureName`, `CasaEngine/Framework/Rendering/Models/RiggedModel.cs:1099-1107`), résolue et posée à chaque dessin de maillage (`ResolveMeshTexture` `:88-92`, `SetEffect`/`SetEffectTexture` `:250-266`, boucles de dessin `:497-603`). Le shader `CasaEngine/Content/Shaders/skinEffect.fx` déclare `Texture` et `OpacityTexture` (`:17-18`) ; il ne lit aucune transformation d'UV.
- **Transformation d'UV existante** : seulement pour les modèles statiques (`UvTransform.fxh`, `SceneDepth.fx:32-76`, `LitPbr.fx:247-248` ; `MaterialBase.GetUvTransform`, ADR-0324 ; sous-rectangle de bouclage avec demi-texel, ADR-0325).
- **Mise à jour.** `SkinnedMeshComponent.Update(float elapsedTime)` avance l'animation (`SkinnedMeshComponent.cs:391-401`) ; la pose courante est `CurrentModelPose` (`:181`), en espace du modèle (`SkeletonPoseModel.GetTransform`, `CasaEngine/Framework/Animations/SkeletonPoseModel.cs:24`) ; un os se cherche par nom (`TryGetJointIndex`, utilisé par `CutsceneActionCoroutineFactory.cs:1284`).
- **Matrices du monde.** `SceneComponent.WorldMatrixWithScale`, `WorldMatrixNoParentScale`, `WorldMatrixNoScale` : locale × parent × racine de l'entité parente, calculées à la lecture (`SceneComponent.cs:33-91`). `Parent` et `Children` publics (`:30-31`) ; `AddChildComponent` (`:532`). Entité parente : `Entity.Parent` (`Entity.cs:55`), `AddChild` (`:820`).
- **Sérialisation éditeur** : `EditorEntityJsonSerializer.SaveSkinnedMeshComponent` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:293-294`, `:891`) ; lecture runtime `SkinnedMeshComponent.Load(JObject)` (`SkinnedMeshComponent.cs:483`).

## Comment font les moteurs modernes

Affirmations sûres seulement ; le reste est marqué « (à vérifier) ».

- **Flipbook** : Unreal, fonction de matériau `Flipbook` (sous-UV d'un atlas en grille selon un temps) ; Unity Shader Graph, nœud `Flipbook` (tuile d'un atlas par index) ; Godot 3, `AnimatedTexture` avec une durée par image (`frame_N/delay_sec`), conservé mais déprécié en Godot 4 (à vérifier). Une attente aléatoire entre deux passages n'est pas un réglage intégré de ces nœuds : elle se fait par le temps donné au nœud ou par un script (à vérifier) ; elle est ici un réglage du composant, ce qui reste générique.
- **Attache à un os** : Godot `BoneAttachment3D` (nœud enfant d'un `Skeleton3D` qui suit un os ; ses enfants suivent) ; Unreal `AttachToComponent(Parent, AttachmentRules, SocketName)` et `AttachToActor` avec socket, règles par canal position, rotation, échelle (`EAttachmentRule` : `KeepRelative`, `KeepWorld`, `SnapToTarget`) ; Unity : parenter un `Transform` au `Transform` de l'os.

## Goals / Non-Goals

**Goals**

- Aucune écriture de texture, aucune allocation par image (avance du flipbook, paramètres posés au dessin, matrice de l'attache).
- Tout est optionnel et additif ; un monde existant se dessine à l'identique.

**Non-Goals**

- Flipbook des modèles statiques, des sprites (qui ont `AnimatedSpriteComponent`) et des particules (qui ont leur module).
- Flipbook du matériau entier (Q1 (b)) et images dans une seconde texture (Q1 (c)).
- Règles `KeepWorld` d'Unreal ; attache entre entités sans lien de parenté.
- Édition visuelle dédiée dans l'éditeur (l'Inspector générique et la sérialisation suffisent).

## Decisions

1. **Flipbook de région par redirection d'UV (Q1 (a)).** Au dessin d'un maillage qui a un flipbook actif, le moteur pose deux constantes : rectangle source et décalage vers l'image courante. Dans `skinEffect.fx`, une coordonnée dans le rectangle source reçoit le décalage, bornée d'un demi-texel dans le rectangle de l'image pour ne pas lire les texels voisins (même précaution qu'ADR-0325). Un maillage sans flipbook reçoit un rectangle vide : test au pixel, aucun effet. *Alternative :* flipbook du matériau entier. *Rejetée pour ce besoin :* demande de découper le modèle, et une face à cheval sur le bord de la région ne se découpe pas proprement.
2. **État par composant (Q3 (a)).** `SkinnedMeshComponent` porte la liste des flipbooks (données lues au chargement, état préparé une fois : index courant, temps dans l'image, attente tirée, générateur à graine). L'avance a lieu dans `Update(elapsedTime)`, après l'animation. Le calcul de l'image courante se fait sur les bornes cumulées, sans cumul d'erreur, d'où l'indépendance de la cadence.
3. **Format additif.** Clé optionnelle du composant, par exemple `"texture_flipbooks": [{ "texture", "source": [x, y, w, h], "frames": [{ "rect": [x, y], "seconds" }], "mode", "hold_min_seconds", "hold_max_seconds", "seed" }]`, coordonnées en texels de la texture (lisibles et exactes) converties en UV au chargement de la texture. Noms définitifs fixés par l'ADR ; écriture par l'éditeur seulement si la liste n'est pas vide.
4. **Composant d'attache dédié (Q4 (a)).** Un `SceneComponent` qui nomme un os ; son parent SHALL être un `SkinnedMeshComponent`. Ses matrices du monde : locale × (os, selon les canaux suivis) × monde du modèle. L'index de l'os est résolu une fois (à l'initialisation, puis au changement de squelette). *Alternative :* propriété « os parent » sur tout `SceneComponent`. *Rejetée :* elle ajoute une branche au calcul des matrices de tous les composants.
5. **Entité enfant attachée (Q5 (a)).** Champ optionnel de l'entité (par exemple `parent_attachment`) qui nomme un composant d'attache de l'entité parente ; les trois propriétés de matrice de `SceneComponent` utilisent ce composant au lieu de la racine du parent quand il est résolu (une branche, référence mise en cache à l'initialisation).
6. **Ordre de mise à jour.** Les matrices étant calculées à la lecture, un dessin lit toujours la pose de l'image. Un composant qui lit la matrice de l'attache dans son propre `Update` avant celui du modèle lit la pose de l'image précédente : documenté, sans changement d'ordre.
7. **Un ADR par décision** (flipbook de région et son format, composant d'attache, entité attachée), skill `adr`, statut `Proposed` jusqu'à la recette de l'auteur.

## Risks / Trade-offs

- [Filtrage bilinéaire au bord de la région] → borne d'un demi-texel dans le rectangle de l'image ; un modèle en filtrage au plus proche n'est pas concerné. Test d'image dans la démo.
- [Passes de profondeur et d'ombre des modèles à squelette qui échantillonnent la texture (découpe alpha)] → à recenser en tâche 1.1 ; la redirection y est appliquée si elles lisent la texture, sinon rien.
- [Coût du shader] → deux constantes et un test par pixel ; mesuré dans la démo.
- [Entité attachée lue avant la mise à jour du modèle] → décision 6, documentée.

## Migration Plan

Aucune migration : clés optionnelles, comportement par défaut identique. Retour arrière : annuler les commits du changement.

## Open Questions

1. Les passes de profondeur et d'ombre des modèles à squelette lisent-elles la texture ? À recenser en tâche 1.1 (change seulement la liste des fichiers touchés).
2. Mécanisme d'enregistrement d'un nouveau type de composant (chargement runtime et Inspector) : à localiser en tâche 1.1.
