# Proposal

## Why

La pose monde d'un composant est fausse dès que son entité a un parent. Le gizmo, les lumières, la physique et le dessin ne sont alors pas d'accord sur la place du même objet.

Faits vérifiés dans le code sur `b903bb613` :

- **S02-D3, parent appliqué deux fois.** `SceneComponent` compose son `Parent`, puis la racine de l'entité parente, que `Parent` porte déjà (`SceneComponent.cs:42-101`). `StaticModelComponent` crée un composant enfant par nœud de modèle, et lui seul dessine : un cube à la position locale 0, sous une entité en (10, 0, 0), est dessiné en (20, 0, 0).
- **S02-D1, orientations additionnées.** `Orientation` additionne les quaternions (`:164-203`). Un enfant tourné de 90° sous un parent non tourné se lit à 45°. Annuler un simple déplacement réécrit cette valeur dans l'entité (`EditorViewportGizmoController.cs:672-706`), puis dans le monde enregistré.
- **S02-D2, rotation et échelle du parent ignorées.** `Position` additionne les positions (`:121-162`). Une lumière ponctuelle sous un parent tourné éclaire depuis un autre endroit que celui où l'entité est dessinée.
- **S15-D34, corps dynamique.** `PhysicsBaseComponent.Update` écrit la pose **monde** du corps dans le transform **local** du parent (`PhysicsBaseComponent.cs:176-207`, avec un `TODO bug`). Un corps dans une entité enfant s'éloigne de son parent dès la première mise à jour.

Deux copies de la même composition, absentes des rapports, ont le même défaut et doivent changer avec elle : `RenderProjectionComponent.UpdateProjection` (`:81-99`) et `ScreenTexelGrid.AppendWorld` / `AppendWorldNoScale` (`:89-122`).

Le double parent est figé par un test, `AudioListenerComponentTests.cs:90`, qui attend 21, et décrit comme « existing behaviour » par l'ADR-0064 (O33). Il est connu, pas voulu.

## What Changes

Décisions de l'auteur du 2026-12-23 :

- **La pose monde suit les matrices.** Le test qui fige le double parent change. Un nouvel ADR remplace ce que l'ADR-0064 en dit.
- **Un corps dynamique d'une entité enfant est piloté en coordonnées monde.**
- **La position d'un enfant tient compte de l'échelle du parent.** Les collisions qui lisent `Position` (`StaticSpriteComponent`, `SolidRegistry`, `GroundRegionSystem`, contrôleur de personnage) suivent donc l'objet dessiné.
- **Tous les corps physiques des enfants sont placés là où l'enfant est dessiné** (réponse de l'auteur du 2026-12-24), dont ceux d'un `CollisionComponent` et d'un `AnimatedSpriteComponent`. La taille de chaque corps reste celle réglée sur lui, et le son garde sa place actuelle.
- **Le corps dynamique décalé de sa racine est corrigé aussi pour une entité sans parent.**
- **Aucun mode ni option de compatibilité.** Si un jeu compense à la main la mauvaise position des enfants, « ce n'est pas voulu ». Une compensation trouvée dans un jeu est une erreur à corriger dans ce jeu, dans son propre dépôt, et seulement avec l'accord de l'auteur. Rien n'établit qu'aucun jeu ne compense : une tâche en lecture seule le vérifie avant la fusion.

Concrètement :

- La racine de l'entité parente ne s'applique qu'à un composant sans `Parent`, partout où la composition est écrite.
- `Orientation` compose, en lecture comme en écriture ; `Forward` et `Up` suivent.
- `Position` est la translation de la matrice monde avec échelle, là où l'objet est dessiné. `Scale` est la taille dessinée : échelle locale fois étirement réel des axes de l'enfant par ses parents, avec le signe d'un miroir (décision de l'auteur du 2026-12-24, qui remplace le produit des échelles). Sous un parent tourné à échelle non uniforme les axes sont cisaillés : `Scale` rend leurs longueurs.
- Le corps dynamique donne au composant parent la pose locale qui place le corps là où la simulation le met.

**BREAKING** : `Position`, `Orientation`, `Forward`, `Up`, `Scale` et les matrices monde rendent d'autres valeurs pour un composant d'une entité enfant, et `Position`, `Orientation` et `Scale` pour un composant sous un composant tourné ou mis à l'échelle. Aucune signature ne change.

### Ce qui ne change pas

La pose monde d'un composant sans aucun parent, donc la racine d'une entité de premier niveau. C'est le cas de presque tous les lecteurs dans les démos et les exemples. Deux exceptions voulues :

- la racine déplacée par un corps dynamique qui a un décalage local ;
- les volumes de collision d'un sprite statique racine tourné, qui changent de place et d'orientation pour suivre le dessin (décision de l'auteur du 2026-12-24).
 Les deux cas d'entité enfant du dépôt sont l'épée de RPGDemo (`MeleeWeapon.cs:17`, composant racine) et `SoldierHierarchy.entity` (transforms identité).

### Hors périmètre

- Assouplir `SkinnedMeshComponent.IsDrawnJointSpatialParent` (`:313-325`), qui refuse un cas devenu clair. Son refus reste sûr.
- Réparer un monde déjà enregistré avec une orientation non unitaire.
- Corriger un jeu externe.
- Les défauts non bloquants des rapports, et le code d'IA que rien n'utilise.

## Capabilities

### New Capabilities

- `scene-transforms`: pose monde d'un composant à travers ses composants et entités parents.
- `physics-body-pose`: sens de la synchronisation entre un corps dynamique et la scène.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `SceneComponent.cs`, `RenderProjectionComponent.cs`, `ScreenTexelGrid.cs`, `PhysicsBaseComponent.cs`, `AnimatedSpriteComponent.cs`, `RenderFrameFactory.cs`, `World.cs` ; commentaires d'`AudioScenePose.cs` et de `World.ApplyEntityShift`.
- **Lecteurs** : de nombreux emplacements lisent une valeur qui change. La liste complète est dans `design.md`, avec ce que chacun risque.
- **Formats** : aucun changement. Le même fichier peut s'afficher ailleurs s'il porte une entité enfant.
- **Ordre** (décision de l'auteur du 2026-12-23) : en dernier, après `fix-editor-data-loss` et `fix-shadow-casters-and-content`. Ce dernier ajoute un parcours des casters d'ombre dans `SceneComponent` et `Entity` : le relevé des lecteurs est rejoué en 1.1.
- **Taille** : L. 8 tâches. Peu de lignes de code, beaucoup de vérifications : c'est le plus risqué des trois changements.
- **Lignes décalées** : `fix/editor-camera-near-plane`, fusionnée avant les trois changements, touche des lecteurs de l'éditeur (gizmo, repères de lumière, de caméra et de particules).

## Documentation Impact

- **Engine** : `world-and-entities.md:254, 276, 289`, `audio-system.md:666`, `physics-and-collision.md:258`, `collision-2d-3d-architecture.md:61`, `rendering-2d-3d-spaces.md:458`, `oriented-sprites.md:14`, `perspective-camera-component.md:15`, `cutscene_commandes_sequentielles_async_coroutine.md:336`.
- **Editor** : `world-editing.md`, si elle décrit le gizmo d'une entité enfant.
- **Architecture** : `world-and-entities.md:187, 301`, `world-editing.md:256`, `physics-and-collision.md:137`.
- **Tutorials** : aucun ne crée d'entité enfant tournée ; à confirmer par une recherche dans la tâche 1.3.
- **ADR** : deux nouveaux (pose monde, corps dynamique) ; l'ADR-0064 reçoit la mention qu'elle est remplacée en partie. Les ADR-0301 et 0323 citent la composition : relues, corrigées seulement si une phrase devient fausse.
- **Screenshots** : aucune ne montre une entité enfant déplacée ; à confirmer dans la tâche 3.1.
- **Examples** : aucun à écrire.
- **Documentation validation** : `bash Tools/check-docs.sh --strict` à chaque tâche, `doc-verifier` à la fin.
