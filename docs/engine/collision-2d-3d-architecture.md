# Architecture collision 2D / 2.5D / 3D

> **Status:** Partial
> **Verified against:** `fd3ea29c`
> **Summary:** One 3D physics simulation (bepuphysics2 behind `IPhysicsWorld`) serves 2D, 2.5D and 3D games; dimensionality is a world policy (`SimulationSpacePolicy`). Covers fixtures, collision profiles, animated fixtures, collision fields and their limits; unbuilt proposals are in the design notes.
> **Code:** `CasaEngine/Engine/Physics/`, `CasaEngine/Framework/Physics/`, `CasaEngine/Framework/Application/Components/Physics/IPhysicsWorld.cs`, `CollisionComponent`, `SimulationSpacePolicy`, `ColliderFixture`, `ICollisionField`

Ce document décrit l'architecture de collision de CasaEngine, qui couvre d'un seul tenant les jeux 2D
purs, les jeux 2.5D top-down ou isométriques et les jeux 3D. Il répond à la question « faut-il des
shapes 3D pour un jeu 2D ? » en la reformulant : **la dimensionnalité d'un jeu est une configuration
du monde, pas une architecture**.

Les propositions non construites (presets de monde, interface de politique d'espace, abaissement en
disque et en hull, pistes sur le terrain et le mover) sont dans
[collision-2d-3d-architecture-design-notes.md](collision-2d-3d-architecture-design-notes.md).

Décisions : voir [ADR-0003](../decisions/0003-single-3d-simulation.md) à
[ADR-0009](../decisions/0009-bepu-backend-replaces-bullet.md). Posture de compatibilité
([ADR-0008](../decisions/0008-compatibility-posture-replace-not-duplicate.md)) : on remplace, on ne
double pas ; il n'y a pas de second chemin de collision hérité.

## Règle centrale

> Une seule simulation physique, en 3D, pour tous les jeux. La « 2D » d'un jeu est une politique du
> monde — plan de simulation, abaissement des formes d'authoring, mapping simulation → rendu —
> jamais une seconde pile physique, et jamais une hypothèse cachée dans les composants ou les assets.

C'est le miroir de la règle de projection du rendu
([rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md)) : « on ne met pas une tilemap en 2D, on
assigne une caméra orthographique à la vue ». Côté physique : **on ne crée pas une "collision 2D",
on assigne une politique d'espace au monde.**

---

## 1. Ce que contient le code

### Backend

Le backend est bepuphysics2 (`BepuPhysicsEngine`, `CasaEngine/Framework/Physics/Bepu/`), derrière
l'interface
[IPhysicsWorld](../../CasaEngine/Framework/Application/Components/Physics/IPhysicsWorld.cs),
implémentée par `PhysicsWorld`. Conséquences, vérifiées dans le code :

- Bepu n'a pas d'échelle de forme : l'échelle locale est cuite dans les dimensions et, pour un
  compound, dans les offsets des enfants à la création (`BepuShapeCache.ComputeDimensions`).
- Le capteur n'est pas un flag de corps mais une décision prise dans le callback de narrow-phase :
  `BepuNarrowPhaseCallbacks.ComputeMaterial` retourne `false` (pas de contrainte) quand l'un des deux
  collidables est capteur (`IsSensor`) ; le contact est tout de même enregistré dans le
  `ContactBuffer`, donc les événements `OnHit`/`OnHitEnded` sont émis.
- Le filtrage par canaux se fait par collidable (corps ou static) dans
  `AllowContactGeneration(CollidableReference, CollidableReference, ...)` ; l'overload par enfant de
  compound répond toujours `true`.
- Les contacts portent l'index d'enfant des deux côtés d'une paire, y compris pour les compounds
  (`ConfigureContactManifold(..., childIndexA, childIndexB, ...)`, `BepuBodyBackend.ResolveFixtureTag`).
  Les sweeps ne le portent pas : `ISweepHitHandler.AllowTest(collidable, childIndex)` reçoit un index
  mais `OnHit` ne le reporte pas, donc `HitResult.Tag` reste `null` pour un compound touché par un
  sweep (test `ShapeSweep_ReportsNoTag_WhenItHitsACompoundBody`).
- `PhysicsDefinition.LinearFactor` est appliqué par annulation de vitesse dans
  `BepuPoseIntegratorCallbacks.IntegrateVelocity`.
- `PhysicsDefinition` porte un unique `SleepThreshold` (défaut `0.64`, négatif = ne dort jamais) et la
  constante `SleepDelaySeconds` (2 s). `PhysicsDefinition.Load` tolère un nœud sans `physics_type`
  (le type courant est conservé).
- Debug draw : `BepuPhysicsDebugRenderer` (Bepu n'a pas de debug draw natif), affiché par
  `PhysicsDebugViewRendererComponent` (`DisplayPhysics`, `true` par défaut).

### Vocabulaire de formes

- [Shape3d](../../CasaEngine/Engine/Geometry/Shape3d.cs) (`Box`, `Capsule`, `Cylinder`, `Sphere`,
  `Cone`, `Shape3dCompound`) est l'unique vocabulaire public des volumes ; il ne porte pas de pose.
  `IPhysicsWorld` le consomme directement.
- [Shape2d](../../CasaEngine/Engine/Geometry/Shape2d.cs) (`ShapeRectangle`, `ShapeCircle`,
  `ShapePolygone`, `ShapeLine`, `Shape2dCompound`) est l'authoring 2D, sans pose. La pose vit sur
  [Collision2d](../../CasaEngine/Framework/Assets/Sprites/Collision2d.cs) (`LocalPosition`,
  `Rotation`, `ProfileName`, `Tag`, `Shape`), l'attache d'authoring commune aux sprites
  (`SpriteData`) et aux tuiles (`TileData.CollisionShape`).
- Les sweeps prennent soit un `Shape3d` + échelle, soit un handle
  [PhysicsQueryShape](../../CasaEngine/Engine/Physics/PhysicsQueryShape.cs) créé par
  `IPhysicsWorld.CreateQueryShape` et libéré par son appelant (`Dispose`).

### Fixtures

[ColliderFixture](../../CasaEngine/Engine/Physics/ColliderFixture.cs) est la fixture : `Shape`
(`Shape3d`), `LocalPosition`, `LocalRotation`, `ProfileName` (vide = hérite du profil de la
`PhysicsDefinition` du composant) et `Tag`. Clés JSON : `shape`, `local_position`, `local_rotation`,
`collision_profile`, `tag`.

[CollisionComponent](../../CasaEngine/Framework/Scene/Entities/Components/CollisionComponent.cs) porte
une liste `Fixtures`, sérialisée dans un tableau `fixtures` sur le nœud du composant. C'est le seul
composant de collision d'entité (sous-classe de `PhysicsBaseComponent`).

Règles de création des corps (`PhysicsBaseComponent.CreatePhysicsObject`, `BuildFixtureGroups`) :

- les fixtures sont regroupées par profil résolu, dans l'ordre d'origine : un composant crée **un
  corps par profil**, parce que le filtrage est par collidable et non par enfant de compound ;
- un composant `Dynamic` n'accepte qu'un seul profil (`InvalidOperationException` sinon) ;
- selon `PhysicsType` : `Static` crée un corps statique, `Kinetic` un ghost, `Dynamic` un rigid body ;
  une fixture unique à pose identité est créée sans compound.

Le seul corps `Dynamic` réécrit la transformation du parent (`PhysicsBaseComponent.Update`) ;
`Static` et `Kinetic` sont pilotés par le gameplay (`Kinetic` relit la transformation de la scène,
`SyncTransformFromScene`).

### Canaux, réponses, profils nommés

[CollisionProfiles.cs](../../CasaEngine/Engine/Physics/CollisionProfiles.cs) :
`CollisionResponse` (`Ignore`, `Overlap`, `Block`), `CollisionProfile` (nom, canal, réponse à chacun
des 32 canaux, `DebugColor`), `CollisionProfileTable` (table de canaux et de profils, résolue une fois
en `ResolvedCollisionProfile` : `GroupBit`, `BroadphaseMask`, `BlockMask`, `OverlapMask`) et les
constantes `CollisionChannels`, `CollisionProfileIds`, `CollisionProfileNames`, `ChannelMask`.

- Profils réservés (`PhysicsEngineSettings.CreateDefaultCollisionProfiles`) : `WorldStatic` (canal 0,
  bloque tout sauf `WorldStatic`), `WorldDynamic` (1) et `Pawn` (2) (bloquent tout), `Trigger` (3),
  `AttackVolume` (4, debug rouge) et `DamageableVolume` (5, debug vert), tous trois en `Overlap` sur
  tous les canaux. Les canaux réservés sont au nombre de 6 (`ReservedCount`), le maximum est 32.
- Un profil qui ne bloque rien est un capteur (`ResolvedCollisionProfile.IsSensor`).
- Les assets et composants référencent un profil **par nom** (clé `collision_profile`) ; le nom est
  résolu en index à la création du corps, le runtime ne manipule que des index et des masques.
  Un composant sans `ProfileName` prend le profil réservé de son `PhysicsType`
  (`Static` → `WorldStatic`, `Kinetic` → `Pawn`, sinon `WorldDynamic`,
  `CollisionProfileTable.ResolveProfileId`).
- La table vit dans `PhysicsEngineSettings.CollisionProfiles`, instanciée par code dans
  `GameSettings.PhysicsEngineSettings` (statique). Aucun chargement de la table depuis un fichier de
  projet n'existe : un projet y ajoute ses canaux et profils par code.
- Les sweeps filtrent par `channelMask` (défaut `ChannelMask.All`, donc ils touchent aussi les corps
  statiques) et ne touchent les triggers que sur `hitTriggers`.
- Un volume de sprite nomme un profil (`Collision2d.ProfileName`, vide = `Trigger`) ; la couleur de
  debug vient du profil résolu (`SpriteCollisionHelper.GetDebugColor` : nom vide ou inconnu =
  `Trigger`, couleur du profil, vert à défaut).
- `CharacterControllerSettings.ProfileName` (défaut `Pawn`, clé `collision_profile`) donne le masque
  des sweeps du mover (`GetSweepChannelMask` = `BlockMask` du profil).

### Politique d'espace de simulation

[SimulationSpacePolicy](../../CasaEngine/Engine/Physics/SimulationSpacePolicy.cs) est une classe de
base à trois sous-classes, nommées par `SimulationSpacePolicyNames` :

| Politique | `Up` | Contraintes par défaut | Rendu (`DeriveRenderPosition`) |
|---|---|---|---|
| `Identity3dSimulationSpacePolicy` (défaut) | `Vector3.Up` | aucune | identité |
| `Planar2dSimulationSpacePolicy` | `Vector3.Up` | `LinearFactor = (1,1,0)`, `AngularFactor = (0,0,1)` | identité |
| `TopDownElevationSimulationSpacePolicy` | `Vector3.UnitZ` | aucune | `(X, -(Y - Z), 0)` |

Pour `TopDownElevation`, X est l'est, Y la profondeur au sol et Z l'élévation.

Membres de `SimulationSpacePolicy` : `Name`, `ExtrusionDepth` (défaut `1`), `Up`,
`Lower(Shape2d)`, `ApplyDefaultConstraints(PhysicsDefinition)`, `DeriveRenderPosition`,
`SnapRenderPosition` et `CreateByName` (un nom inconnu lève `ArgumentException`).

- `Lower` : `ShapeRectangle` → `Box(Width, Height, ExtrusionDepth)` ; `ShapeCircle` →
  `Sphere(Radius)` ; ligne, polygone et compound lèvent `NotSupportedException`.
- `SnapRenderPosition` arrondit la position de rendu à la grille pixel (floor sur tous les axes ;
  `TopDownElevation` prend le plafond de Y, pour suivre l'axe qu'elle inverse).
- `Planar2d.ApplyDefaultConstraints` : un facteur laissé à `Vector3.One` est un facteur non exprimé,
  que le monde remplit ; toute autre valeur est un override d'authoring conservé tel quel. Limites :
  un corps volontairement non contraint dans un monde planaire n'est pas exprimable ; et les
  contraintes sont écrites dans la `PhysicsDefinition` du composant, donc une entité réinitialisée
  d'un monde `Planar2d` vers un monde `Identity3d` conserve ses facteurs verrouillés.

Un monde nomme sa politique : `World.SpacePolicyName` (clé `space_policy`, vide = politique de
`GameSettings.PhysicsEngineSettings.SpacePolicy`, `Identity3d` par défaut). Elle est résolue dans
`PhysicsSystemComponent.GetOrCreateContext` et portée par `PhysicsWorld.SpacePolicy` /
`IPhysicsWorld.SpacePolicy`. `SpriteCollisionHelper` abaisse via le monde ;
`PhysicsBaseComponent` applique les contraintes du monde à sa `PhysicsDefinition` avant de créer le
corps.

### Pose logique et pose de rendu

Les corps physiques lisent la pose logique de l'entité (`WorldMatrixNoScale`), jamais une pose de
rendu projetée. Sous une politique non-identité, les visuels purs s'attachent sous un
[RenderProjectionComponent](../../CasaEngine/Framework/Scene/Entities/Components/RenderProjectionComponent.cs)
qui se place à chaque frame à `DeriveRenderPosition` de la position logique de la racine de l'entité
(translation seule, inerte sous une politique identité). Contraintes :

- il doit être un descendant de la racine de l'entité, pas la racine elle-même ;
- `SnapToPixel` (défaut `false`) arrondit la position de rendu via `SnapRenderPosition` ;
- chaque changement réel de position appelle `Owner.RootComponent.MarkBoundingBoxDirty()`
  (`SceneComponent`), car l'index spatial du monde n'inspecte que la racine et les composants de
  niveau entité ;
- il implémente `IEntityPolicyDefaultsProvider` et contribue `EntityPolicySet.DynamicDefault` : une
  entité projetée n'est donc pas résolue en `StaticMaterialAnimated` ;
- un `AnimatedSpriteComponent` peut vivre dessous (ses corps de collision sont posés sur la racine) ;
  un `StaticSpriteComponent` à volumes `Collision2d` authorés non, car il calcule la pose de ses
  volumes depuis sa propre transformation monde.

[TransformComponent](../../CasaEngine/Framework/Scene/Entities/Components/TransformComponent.cs) est
une racine inerte concrète, sans état ni visuel propre, qui peut porter une pose logique pure. Son
`GetBoundingBox` renvoie l'union des boîtes de ses descendants dessinables, récursivement, en
excluant les `PhysicsBaseComponent` (ils vivent dans le monde physique, pas dans l'espace de rendu) ;
sans descendant dessinable, il garde la boîte héritée.

Démo : `TopDownElevationDemo` (`CasaEngine.Demos/Demos/TopDownElevationDemo.cs`, politique
`TopDownElevation` sur le monde). `Collision2dBasicDemo` illustre le cas 2D avec un `CollisionComponent` dont les `LinearFactor`/`AngularFactor` sont posés à la main.

### Volumes de sprite

[SpriteCollisionHelper](../../CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs)
crée les corps des volumes `Collision2d` : forme abaissée par la politique du monde, ghost créé sur le
profil du volume. `UpdateBodyTransformation` place le volume depuis le coin haut-gauche authoré ; il
gère rectangle et cercle (le cercle est placé par son rayon), et lève `NotSupportedException` pour un
autre type. `StaticSpriteComponent` porte ses volumes `Collision2d`. Les tuiles
(`TileMapComponent`) créent des corps statiques par tuile, chacun adossé à un
`TileCollisionManager` (`ICollideableComponent`) ; le `TileCollisionType` de tuile et sa clé
`collision_type` sont un concept distinct des profils.

### Fixtures animées

Un asset d'animation 2D porte une liste optionnelle `collision_keyframes` (triée au chargement,
`Animation2dData`) de sets de `ColliderFixture` au même schéma que ci-dessus, avec `time_seconds`. Elle
entre dans `GetDurationSeconds`, est recopiée dans le snapshot de composition et est échantillonnée en
`Step` par `Animation2dCompositionSampler` (`CurrentCollisionKeyframeIndex`, `-1` avant le premier
keyframe, mis à jour en `Update`, `Seek` et au bouclage).

`AnimatedSpriteComponent` (opt-in `CreatePhysicsForEachFrame`, `true` par défaut) crée les corps d'un
set à sa première activation — un ghost par profil résolu, une fixture sans profil étant un
`Trigger` —, les garde en cache par (sampler, index de keyframe) et se contente de les retirer et
rajouter au changement de keyframe, sans allocation en régime permanent. Les corps sont posés sur
`Owner.RootComponent.WorldMatrixNoScale`. Un propriétaire désactivé n'a pas de corps actif ;
désactivation et `Detach` détruisent les corps mis en cache.

- Règle d'authoring : l'échantillonnage `Step` ne rend rien d'actif avant le premier keyframe, y
  compris juste après un bouclage ; un volume vivant dès le début de la boucle a besoin d'un keyframe
  à `t = 0`.
- Un sprite animé ne consomme pas `SpriteData.CollisionShapes` : la timeline les remplace.
- `ContactPoint.ColliderA`/`ColliderB` sont des `ICollideableComponent` (et non des
  `PhysicsBaseComponent`), pour que les contacts d'un corps porté par un composant non physique
  (le sprite animé) remontent un point de contact.
- Limite : l'éditeur n'a pas d'UI de timeline pour ces keyframes ; `EditorAssetJsonSerializer` les
  sérialise seulement.

### Événements et identité de fixture

[Collision](../../CasaEngine/Framework/Physics/Collision.cs) identifie une paire de composants.
[ContactPoint](../../CasaEngine/Framework/Physics/ContactPoint.cs) porte `FixtureTagA`/`FixtureTagB`,
obtenus par `IPhysicsWorld.GetContactPoints(Collision)`. [HitResult](../../CasaEngine/Framework/Physics/HitResult.cs)
porte `Tag`, renseigné seulement pour un corps à fixture unique (voir la limite des sweeps plus haut).

### Champs de collision

La seconde famille de colliders (ADR-0006) : des données denses d'environnement interrogées
analytiquement, jamais bakées en corps.

```csharp
public interface ICollisionField
{
    bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample);

    // Default implementation: the mask is opaque to the engine; the default ignores it and
    // forwards to the method above.
    bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, uint walkabilityMask, out GroundSample sample)
        => TrySampleGround(worldPosition, maxDropDistance, out sample);
}
```

`GroundSample` : `HasGround`, `GroundHeight` (mesurée le long de l'axe haut du champ), `Normal`,
`IsWalkable`, `SurfaceTag`.

- Contrat d'axes : haut = l'axe d'élévation déclaré par le champ, qui doit coïncider avec la
  `SimulationSpacePolicy` du monde ; les deux autres axes sont horizontaux. L'appelant choisit la
  position d'échantillonnage et possède tout décalage pied/centre.
- Intervalle d'acceptation : `delta = hauteur du point d'échantillonnage - hauteur de cellule` ; sol
  trouvé ssi `0 <= delta <= maxDropDistance`. `delta == 0` est du sol, un sol strictement au-dessus
  ne l'est pas (pas de tolérance vers le haut). Une cellule non marchable dans l'intervalle rapporte
  quand même `HasGround = true` avec `IsWalkable = false`.
- [HeightGridCollisionField](../../CasaEngine/Engine/Physics/HeightGridCollisionField.cs) : grille
  régulière sur les deux axes horizontaux, dont toutes les données (hauteurs, marchabilité, tags de
  surface) sont fournies par l'appelant. Le paramètre optionnel `Vector3? up` vaut `null` par défaut
  (`Vector3.Up`, axes horizontaux X et Z) ; avec `up = Vector3.UnitZ` (`TopDownElevation`), les axes
  horizontaux sont X et Y et la hauteur est lue et retournée sur Z. Toute valeur autre que
  `±UnitX`/`±UnitY`/`±UnitZ` lève `ArgumentException`. Chaque échantillon rapporte `Up` comme normale
  (pas de normale de pente par cellule).
- Un monde porte au plus un champ : `World.CollisionField`, nullable, non sérialisé. `World.Clear()`
  le remet à `null` ; `World.ClearEntities()` n'y touche pas, pour qu'un chargement de monde ne jette
  pas un champ posé par le code.
- Les données de tuiles ne portent aucune hauteur de sol par cellule : un champ issu des tuiles n'est
  pas dérivable, toutes les données d'un champ viennent de l'appelant. `TileCollisionManager` reste un
  `ICollideableComponent` par corps de tuile, pas une implémentation de `ICollisionField`.

Premier consommateur : `CharacterControllerComponent` (voir
[character-controller-features.md](character-controller-features.md)). Quand `World.CollisionField`
est installé, il remplace le sweep de snap pour le sol (`UpdateGround`) et filtre le déplacement
horizontal axe par axe (h1 puis h2, `MoveWithCollisions`) contre `IsWalkable`/`GroundHeight`, sous une
base `(up, h1, h2)` dérivée de `SimulationSpacePolicy.Up`.

**Un pas bloqué avance jusqu'au contact** (ADR-0045) : sur le champ, un axe bloqué n'est pas rejeté en
entier. Le mover avance jusqu'à la position la plus lointaine non bloquée, par une bisection de
`ContactBisectionIterations` (24) itérations sur la position de la racine, après un pré-test d'un ULP
(`AdvanceBlockedAxisToContact`). L'ordre h1 puis h2 est gardé, l'axe suivant partant de la position
avancée. `H1Curtailed`/`H2Curtailed` signifient « le pas demandé a été raccourci sur cet axe », qu'il
reste nul ou non. Il n'y a pas de glissement le long d'un mur quand un seul coin touche.

**Obstacles dynamiques sur le champ** (ADR-0047) : le champ ne connaît que le terrain ; les obstacles
qu'un jeu déplace lui-même (personnages, portes, caisses) passent par une sonde optionnelle
[IMovementObstacleProbe](../../CasaEngine/Framework/Physics/IMovementObstacleProbe.cs), installée sur
`World.MovementObstacleProbe` (non sérialisée, mêmes règles de vie que `CollisionField`). L'étage
champ du mover l'interroge avant le champ, avec la racine candidate, à chaque essai de la même
bisection : contact exact, avance par axe, sans glissement. Le rapport de contact publie par axe
l'obstacle du dernier essai bloqué (`H1Obstacle`/`H2Obstacle`). Seul l'étage champ est filtré (ni le
balayage rigide ni la marche d'escalier ne consultent la sonde), seul le point d'arrivée de chaque
essai est testé, et la sonde dessine ses obstacles dans la vue de débogage physique (`DrawDebug`).

---

## 2. Ce que font les moteurs modernes

| Moteur | Modèle | À retenir | À éviter |
|---|---|---|---|
| Unity | Deux piles parallèles (PhysX 3D / Box2D 2D), matrice de layers | Simplicité de la matrice layer × layer | Le fork 2D/3D intégral : API doublée, 2.5D orphelin |
| Unreal | Une seule sim 3D ; canaux + réponses (`Ignore`/`Overlap`/`Block`) + **profils nommés** ; corps = agrégat de formes posées | Le modèle sémantique le plus complet ; profils nommés = sérialisation stable et édition centrale | La matrice de réponses complète peut être surdimensionnée |
| Godot | Serveurs 2D/3D séparés ; corps + nœuds `CollisionShape` (ressource de forme + pose) ; `layer`/`mask` asymétriques | La séparation **ressource de forme / nœud d'attachement** ; layer (ce que je suis) vs mask (ce que je scanne) | Encore un fork 2D/3D |
| Stride | Descripteurs de formes (liste → compound) ; groupes + flags | L'ascendant direct du code de CasaEngine : sa couche *descripteurs* est le chaînon que la fixture occupe ici | — |
| Box2D | body / **fixture** (forme + matériau + filtre + sensor) | Le concept de fixture | — |
| Moteurs de genre (CrossCode, ARPG classiques) | Espace logique `(x, y_sol, z_élévation)` ≠ espace écran ; terrain = heightfield de tuiles interrogé analytiquement ; entités = AABB | Simulation ≠ rendu comme donnée de premier ordre ; séparation **volumes / champs** | Figer la projection en dur dans le gameplay |
| Jeux de combat (frame data) | Boîtes typées keyframées sur l'animation ; overlap pur, hors solveur ; attribution par boîte | Timelines de fixtures ; identité de la boîte dans l'événement | Faire passer les hitboxes par le solveur |

Trois leçons transversales :

1. **Tous convergent vers shape / fixture / body / world.** CasaEngine a les quatre couches : `Shape3d`,
   `ColliderFixture`, `PhysicsBody` et `IPhysicsWorld`.
2. **Le fork 2D/3D est l'erreur historique la plus chère** (Unity la paie encore). La simulation
   unique + contraintes de plan est le chemin moderne — et c'est le choix de CasaEngine, qui n'a
   qu'un backend, bepuphysics2.
3. **La sémantique de collision doit être des données de projet nommées** (canaux, profils), pas
   des enums backend ni des booléens épars.

---

## 3. Les décisions

### D1 — Une seule simulation, en 3D ; la dimensionnalité est une politique

Le moteur ne crée jamais de seconde pile « 2D ». Un jeu 2D utilise la simulation 3D avec un
verrouillage de plan ; un jeu 2.5D y ajoute un mapping d'espace ; un jeu 3D est le cas identité.
Le coût de la 3D pour un jeu 2D est marginal : même broadphase, narrowphase box-box triviale. Les
leviers sont `LinearFactor = (1,1,0)` + `AngularFactor = (0,0,1)`, que `Planar2d` fournit par défaut.

### D2 — Quatre couches : Shape, Fixture, Body, World

```text
Shape    géométrie pure, immuable, partageable, SANS pose        Shape3d
Fixture  forme + pose locale + sémantique (profil, tag)          ColliderFixture
Body     type de mouvement + pose de simulation + N fixtures     PhysicsBody (un corps par profil, voir §1)
World    broadphase, dispatch, requêtes, événements, politiques  IPhysicsWorld / PhysicsWorld / BepuPhysicsEngine
```

- `Shape3d` est l'unique vocabulaire public des volumes ; aucune forme ne porte de pose.
- `Shape2d` reste l'authoring 2D et s'abaisse vers `Shape3d` par la politique d'espace du monde
  (`SimulationSpacePolicy.Lower`, profondeur d'extrusion `ExtrusionDepth`).
- `Collision2d` est la fixture d'authoring 2D : forme pure + pose + profil + tag.
- Le backend filtre par collidable (corps ou static) via `AllowContactGeneration`, pas par enfant de
  compound ; le runtime regroupe donc les fixtures par profil, et une entité qui porte à la fois une
  hurtbox et une hitbox d'attaque possède plusieurs corps. C'est un détail d'implémentation du
  backend, pas du modèle de données.

### D3 — Canaux, réponses, profils nommés

Modèle Unreal réduit à l'essentiel ; types et valeurs réservées décrits au §1. Mapping backend : canal
→ bit de groupe ; masque broadphase = canaux dont la réponse ≠ `Ignore`
(`CollisionProfileTable.Resolve`). Un profil qui ne bloque rien est un capteur : `ComputeMaterial`
n'émet pas de contrainte, le corps garde ses contacts et ses événements. `Attack`/`Defense` sont les
canaux `AttackVolume`/`DamageableVolume` + un `Tag` de fixture ; les couleurs de debug viennent du
profil.

### D4 — L'espace de simulation est une politique du monde

Le pendant physique de la règle de rendu. Un monde déclare sa politique (`space_policy`) ; composants
et assets n'en savent rien. Sous une politique non-identité, **le corps physique lit la pose
logique, jamais une pose de rendu projetée** : l'entité possède une pose logique canonique, et les
visuels projetés sont attachés sous un `RenderProjectionComponent`. Le tri visuel appartient au
chantier [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) : la politique fournit
l'élévation, elle ne trie pas.

### D5 — Deux familles de colliders : volumes et champs

```text
Volumes   fixtures discrètes dans le broadphase          entités, props, triggers, hitboxes
Champs    données denses d'environnement, interrogées    heightfield de tuiles, walkability,
          analytiquement, JAMAIS bakées en corps          pentes, murs
```

Les jeux à tuiles résolvent le mouvement contre une grille par lookup O(1), pas contre des milliers
de boîtes statiques ; les pentes et le step-up ne sont pas de la géométrie, ce sont des règles. Voir
« Champs de collision » au §1 pour l'API livrée, le mover et ses obstacles.

### D6 — Les fixtures sont animables par la timeline

Un asset d'animation porte une **timeline de sets de fixtures** (keyframes `Step`, émis au changement :
le cas « hitbox constante » coûte un seul keyframe). `AnimatedSpriteComponent` échange le set actif au
changement de keyframe : corps préconstruits et mis en cache par set, groupés par profil, zéro
allocation en régime permanent. Les contacts portent le `Tag` de la fixture en contact
(`ContactPoint.FixtureTagA`/`FixtureTagB`) : le gameplay attribue « l'épée a touché la tête », pas
« l'entité A a touché l'entité B ». Ce chemin est le seul : il n'existe plus de collision par sprite
id.

---

## 4. Limites et points d'attention

- `PhysicsEngineSettings` (`Flags`, `Gravity`, `MaxSubSteps`, `FixedTimeStep`, `SpacePolicy`,
  `CollisionProfiles`) est global (`GameSettings.PhysicsEngineSettings`, statique) ; seule la
  politique d'espace est choisie par monde. `Gravity` vaut `(0, -9.87, 0)` par défaut.
  `PhysicsEngineFlags.CollisionsOnly` existe dans l'enum mais n'est lu par aucun code du moteur ;
  seul `ContinuousCollisionDetection` l'est (`BepuPhysicsEngine`).
- L'abaissement du cercle donne une sphère de même rayon (épaisseur `2r`) ; celui du rectangle une
  boîte de profondeur `ExtrusionDepth` (défaut `1`) : deux colliders 2D d'une même scène n'ont pas la
  même épaisseur.
- Un sweep ne renseigne pas `HitResult.Tag` pour un compound touché (voir §1).
- Un composant 2D créé à la main sous un monde `Identity3d` doit poser `LinearFactor` et
  `AngularFactor` lui-même.
- Les corps de tuiles sont des corps statiques par tuile ; un terrain dense est un champ, pas des
  volumes, mais aucun champ n'est dérivé des tuiles.

## 5. Contraintes de performance

```text
- corps préconstruits et mis en cache par set de fixtures ; le swap n'alloue rien ;
- pas de rebuild de compound par frame : échanger des corps préparés, pas reconstruire ;
- ProfileName résolu en index à la création du corps ; jamais de lookup string dans Update ;
- les pools d'événements de BepuPhysicsEngine (piles de listes de collisions et de contacts) sont réutilisés ;
- ordre d'itération des fixtures stable (listes ordonnées) : déterminisme du pas fixe préservé ;
- les champs (ICollisionField) sont des lookups O(1) sans allocation.
```

## Ce qu'il ne faut pas faire

```text
- Ne pas créer une seconde pile physique « 2D » : API doublée, 2.5D orphelin (l'écueil Unity).
- Ne pas mettre de logique d'espace ou de projection dans les composants ou les assets
  (miroir de la règle de rendu).
- Ne pas donner de pose à Shape3d : la pose appartient à la fixture.
- Ne pas exposer les types du backend (Bepu) dans les API gameplay.
- Ne pas garder de double chemin legacy.
- Ne pas encoder la sémantique gameplay en booléens ou en couleurs : canaux, profils, tags.
- Ne pas asservir la pose physique à la pose de rendu sous une politique non-identité.
- Ne pas baker un terrain dense en corps statiques : c'est un champ, pas des volumes.
- Ne pas résoudre les hitboxes dans le solveur : overlap + événements, et rien d'autre.
- Ne pas attribuer les hits sans identité de fixture stable.
```

## Voir aussi

- [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md) — la règle jumelle côté rendu : l'espace
  d'affichage est décidé par la caméra.
- [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md) — le tri visuel 2D ; consomme
  l'élévation, ne la simule pas ; sépare déjà collision et ordre visuel.
- [character-controller-features.md](character-controller-features.md) — le consommateur des
  requêtes, champs et sweeps décrits ici.
