# Revue du système S05 — physique et collision

- Date : 2026-12-23
- Commit lu : `1e22b3597`
- Objet : audit de revue du système S05, physique et collision, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.9). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S05 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Engine/Physics/` : `ColliderFixture.cs` (71 lignes), `CollisionMeshPoint.cs` (25), `CollisionMeshSegment.cs` (40), `CollisionMeshTriangle.cs` (89), `CollisionProfiles.cs` (325), `CollisionTriangleMesh.cs` (597), `CollisionTriangleMeshFormat.cs` (441), `CollisionTriangleMeshGrid.cs` (104), `CollisionTriangleMeshNeighbours.cs` (180), `HeightGridCollisionField.cs` (194), `ICollisionField.cs` (114), `IPhysicsDebugDrawer.cs` (15), `ITriangleFieldMover.cs` (30), `PhysicsBody.cs` (90), `PhysicsDebugDrawModes.cs` (11), `PhysicsDebugDrawerExtensions.cs` (38), `PhysicsDefinition.cs` (93), `PhysicsEngineFlags.cs` (15), `PhysicsEngineSettings.cs` (62), `PhysicsQueryShape.cs` (27), `PhysicsType.cs` (7), `SimulationSpacePolicy.cs` (208), `TriangleFieldMove.cs` (86), `TriangleMeshCollisionField.cs` (255), `TriangleMeshCollisionField.Mover.cs` (340), `TriangleMeshCollisionField.Debug.cs` (148), `TriangleMeshCollisionFieldState.cs` (45), `TriangleMeshLocator.cs` (176).
- `CasaEngine/Framework/Physics/` : `Collision.cs` (46), `ContactPoint.cs` (38), `EventCollisionArgs.cs` (14), `HitResult.cs` (21), `IMovementObstacleProbe.cs` (39).
- `CasaEngine/Framework/Physics/Bepu/` : `BepuBodyBackend.cs` (406), `BepuCollidableData.cs` (24), `BepuContactBuffer.cs` (51), `BepuConversions.cs` (26), `BepuNarrowPhaseCallbacks.cs` (153), `BepuPhysicsDebugRenderer.cs` (474), `BepuPhysicsEngine.cs` (1007), `BepuPoseIntegratorCallbacks.cs` (90), `BepuQueryShapeBackend.cs` (72), `BepuShapeCache.cs` (155).
- `CasaEngine/Framework/Application/Components/Physics/` : `IPhysicsWorld.cs` (71), `PhysicsDebugDrawComponent.cs` (51), `PhysicsDebugViewRendererComponent.cs` (102), `PhysicsSystemComponent.cs` (126), `PhysicsWorld.cs` (165).
- `CasaEngine/Framework/Scene/Entities/Components/` : `PhysicsBaseComponent.cs` (445), `CollisionComponent.cs` (86), `CollisionMeshComponent.cs` (316), `SolidCylinderComponent.cs` (143), `SpriteCollisionHelper.cs` (98).
- `.claude/rules/physics.md` (36), la fiche S05 de `docs/audits/retrodoc-audit-systems.md` (lignes 178-208).

**Lu en partie :**
- `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs:20-99` (transforms monde, `Parent`).
- `CasaEngine/Framework/Scene/World/World.cs:55-84, 355-375, 560-589` (politique d'exécution, cycle de vie du contexte physique).
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:674-681, 893-924` (`SavePhysicsBaseComponent`, `SavePhysicsDefinition`).
- `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerRagdollBridgeComponent.cs:60-80`, `ICollideableComponent.cs` (en entier, 11 lignes), `CasaEngine/Framework/AI/Navigation/MovingObject.cs:85-103`, `SteeringsBehaviors/WallAvoidance.cs:20-40`, `CasaEngine/Framework/Application/CasaEngineGame.cs:470-492`, `CasaEngine/Core/Math/Geometry/BoundingBoxHelper.cs:8-40` et `CasaEngine/Core/Math/Extensions/MatrixExtensions.cs:48-68`, `CasaEngine/Framework/Rendering/RenderView.cs:20-40`, `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayer.cs:80-95`.
- ADR-0005, ADR-0009, ADR-0146 (en-tête, contexte, décision) ; ADR-0003, 0006, 0165, 0166, 0167, 0267, 0269, 0282 : recherche par mots-clés seulement.
- `docs/audits/analysis-bepuphysics2-migration.md:196-201` ; `docs/audits/retrodoc-review-sprites.md` (en-tête, parties 2 à 7, D27, D34).
- Documentation XML de bepuphysics `2.5.0-beta.29` (`~/.nuget/packages/bepuphysics/2.5.0-beta.29/lib/net8.0/BepuPhysics.xml:2838-2857`, `Shapes.RemoveAndDispose` et voisins).

## 1. Défauts de code

Défauts déjà consignés, non réécrits :

- **D27 de `retrodoc-review-sprites.md`** (`CollisionProfiles.GetProfileId` lève sur un nom inconnu). Ma lecture ajoute deux appelants hors sprites, qui lèvent la même exception sans contexte d'entité :
  - `CollisionProfileTable.ResolveProfileId` (`CollisionProfiles.cs:279-282`), appelé par `PhysicsBaseComponent.BuildFixtureGroups` (`PhysicsBaseComponent.cs:287`) pour `PhysicsDefinition.ProfileName` ;
  - `PhysicsBaseComponent.BuildFixtureGroups` lui-même pour `ColliderFixture.ProfileName` (`PhysicsBaseComponent.cs:297-299` : `collisionProfiles.GetProfileId(fixture.ProfileName)`).
  - Les deux passent par `CreatePhysicsObject` (ligne 229), appelé depuis `OnEnable` (132) et `InitializeWithWorld` (125). Différence avec le cas sprite : ici tous les profils sont résolus avant la création du premier corps (229 puis 241-245). Aucun corps partiel ne reste donc, mais `_fixtureGroups` garde les groupes déjà construits jusqu'au prochain `BuildFixtureGroups` (284) ou `DestroyPhysicsObject` (346).
  - `CollisionProfileTable.GetResolved(string)` (`CollisionProfiles.cs:266-269`) lève aussi. Aucun appelant trouvé par `rg "GetResolved\("` hors `BepuPhysicsEngine` (qui passe un id).
  - Hypothèse : la doc de `CollisionMeshComponent` (`CollisionMeshComponent.cs:23-24`) dit qu'une exception de `OnEnable` fait échouer l'entrée de l'entité, puis l'annule. Le mécanisme d'annulation n'a pas été relu.
- **D34 de `retrodoc-review-sprites.md`** (`PhysicsBaseComponent.Update` écrit la pose monde du corps dans le transform local du parent). Ma lecture ajoute :
  - Avec `Parent == null`, c'est-à-dire un composant physique racine, le corps dynamique ne pilote rien : la condition `dynamicBody != null && Parent != null` (ligne 199) écarte ce cas. L'entité ne bouge pas, et rien ne le signale.
  - La pose locale du composant physique est ignorée. Le corps est créé à `WorldMatrixNoScale` du composant (239), qui vaut `LocalTransform.LocalMatrixNoScale * Parent.WorldMatrixNoScale` (`SceneComponent.cs:73-90`). Puis la pose du corps est écrite dans le parent (205-206). Le composant se retrouve alors à « pose du corps × sa pose locale » : il est décalé du corps de sa propre pose locale. Le sample `SpriteCutsceneSample` l'évite en plaçant le composant dynamique « at a null local pose » (`Projects/SpriteCutsceneSample/README.md:15`).
  - `AdvanceKinematic` (364) suit le même schéma : `Parent.LocalTransform.Position += _velocity * elapsedTime;`, une vitesse ajoutée dans le repère local du parent. Appelant établi : `SteeringPhysicsBridgeComponent.cs:72`.
  - `scale` est décomposé (201) puis jeté.

### D1 — `HeightGridCollisionField` accepte un axe haut négatif mais en ignore le signe
- Gravité : bloquant (résultat faux pour une entrée acceptée par le constructeur ; aucun appelant de production)
- Fichier : `CasaEngine/Engine/Physics/HeightGridCollisionField.cs:153-156, 175-192`, comparé à `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs:97, 124, 292`
- Symbole : `HeightGridCollisionField.TrySampleGround`, `HeightGridCollisionField.AxisIndexOf`
- Preuve :
  - `HeightGridCollisionField.cs:177` : `if (up == Vector3.UnitX || up == -Vector3.UnitX)`, et de même pour Y et Z : ±axe est accepté.
  - Lignes 153-154 : `var groundHeight = Component(Origin, _upAxis) + _heights[cellIndex]; var delta = Component(worldPosition, _upAxis) - groundHeight;`, sans signe.
  - `CollisionTriangleMesh.cs:292` : `HeightOf(...) => Component(worldPosition, _upAxis) * _upSign;`.
- Faits :
  - Avec `up = -Vector3.UnitY`, une position au-dessus du sol au sens de `Up` a une coordonnée Y plus petite, donc un `delta` négatif. Elle est refusée à la ligne 156 (`delta < 0f`), alors qu'une position sous le sol est acceptée.
  - Le doc de `GroundSample.GroundHeight` (`ICollisionField.cs:41-42`) parle d'une coordonnée « along the field's declared up axis ». Pour un axe négatif, la valeur rendue est la coordonnée brute sur l'axe, pas celle le long de `Up`.
  - `CollisionTriangleMesh` traite le signe (`_upSign`). Les deux champs divergent (X1).
  - Appelants (`rg "new HeightGridCollisionField\("`) : seulement `CasaEngine.Tests`, toujours avec `Vector3.UnitZ` ou l'axe par défaut.
- Hypothèses : aucune.

### D2 — Un composant `Dynamic` sans masse crée un corps statique, sans le signaler
- Gravité : majeur (AGENTS.md §9.10, « échouer tôt sur un usage développeur invalide », « valider avant d'exécuter »)
- Fichier : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:206-210`, `CasaEngine/Engine/Physics/PhysicsDefinition.cs:25`, `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:40, 272-275`
- Symbole : `BepuPhysicsEngine.CreateRigidBody`, `PhysicsBaseComponent.DynamicBody`
- Preuve :
  - `PhysicsDefinition.cs:25` : `public float Mass { get; set; } = 0f;`.
  - `BepuPhysicsEngine.cs:206` : `bool isDynamic = physicsDefinition.Mass != 0f;`, puis ligne 210 : `isDynamic ? BepuMobility.Dynamic : BepuMobility.Static`.
  - `PhysicsBaseComponent.cs:40` : `DynamicBody => PhysicsType == PhysicsType.Dynamic && _bodies.Count > 0 ? _bodies[0] : null;`.
- Faits :
  - La mobilité du corps vient de la masse, pas de `PhysicsType`. Un composant `Dynamic` sans clé `mass` (défaut 0, `PhysicsDefinition.Load` ligne 67) reçoit un corps statique.
  - Le composant le croit dynamique. `Velocity` le lit et l'écrit sur ce corps (46-49, 61-65), mais `BepuBodyBackend.LinearVelocity` ne fait rien hors `Dynamic` (`BepuBodyBackend.cs:210-213, 221-224`), et `ApplyImpulse` non plus (234-237). L'écriture et l'impulsion sont perdues sans message.
  - Une masse négative donne un corps dynamique (`!= 0f`), sans validation.
- Hypothèses : le cas se produit-il dans un projet ? Les fichiers `.world` n'ont pas été parcourus.

### D3 — Des erreurs de données de `PhysicsBaseComponent` lèvent sans nommer l'entité ni le composant
- Gravité : majeur (AGENTS.md §9.10, « signaler les erreurs d'assets avec du contexte »)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:231-237, 292-295, 382`
- Symbole : `PhysicsBaseComponent.CreatePhysicsObject`, `BuildFixtureGroups`, `Load`
- Preuve :
  - Lignes 235-236 : `throw new InvalidOperationException($"A dynamic collision component must use a single collision profile, this one uses {profileCount} of them.");`.
  - Ligne 294 : `throw new InvalidOperationException($"Collider fixture {i} of this collision component has no shape.");`.
  - Ligne 382 : `PhysicsDefinition.Load((JObject)element["physics_definition"]);`.
- Faits :
  - Les deux messages ne nomment ni l'entité ni le composant. À comparer à `CollisionMeshComponent.CreateInvalidData` et `CreateFailure` (`CollisionMeshComponent.cs:288-298`) et à `SolidCylinderComponent.cs:78-79`, qui les nomment.
  - Ces exceptions partent de `OnEnable` ou de `InitializeWithWorld`.
  - Sans clé `physics_definition`, `PhysicsDefinition.Load(null)` déréférence `element["physics_type"]` (`PhysicsDefinition.cs:58`) : `NullReferenceException` sans contexte.
- Hypothèses : aucune.

### D4 — Le runtime réécrit des valeurs d'auteur de `PhysicsDefinition`, que l'éditeur sauvegarde
- Gravité : question (la mutation est établie ; qu'un monde ouvert dans l'éditeur la reçoive avant une sauvegarde n'est pas relu)
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsWorld.cs:54-64`, `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:119, 264-265`, `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:133-146`, `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:900-911`
- Symbole : `PhysicsWorld.AddStaticObject`, `Planar2dSimulationSpacePolicy.ApplyDefaultConstraints`, `PhysicsBaseComponent.InitializeWithWorld`
- Preuve :
  - `PhysicsWorld.cs:56` et `:62` : `physicsDefinition.Mass = 0f;`, sur la définition passée par le composant (`PhysicsBaseComponent.cs:264-265` passe `PhysicsDefinition`, son propre objet).
  - `PhysicsBaseComponent.cs:119` : `PhysicsWorld?.SpacePolicy?.ApplyDefaultConstraints(PhysicsDefinition);`, et `SimulationSpacePolicy.cs:139, 144` écrit `LinearFactor` et `AngularFactor`.
  - `EditorEntityJsonSerializer.cs:908-911` sauvegarde `linear_factor` et `mass` depuis `component.PhysicsDefinition`.
- Faits :
  - Un composant `Static` perd sa masse d'auteur dès la création de son corps. Si l'auteur passe ensuite le type à `Dynamic` dans l'Inspector (`PhysicsComponentEditor.cs` expose `Physics/Mass` et `Physics/PhysicsType`, `ComponentEditorSectionsTests.cs:131`), le corps sera statique (D2).
  - Dans un monde `Planar2d`, les facteurs (1,1,1) d'auteur deviennent (1,1,0) et (0,0,1) dans l'objet du composant. Le commentaire de la politique (130-131) reconnaît déjà qu'un corps non contraint n'y est pas exprimable.
- Hypothèses : si le monde édité initialise ses composants avec un contexte physique (`World.LoadContent`, `World.cs:562-573`), la sauvegarde suivante écrit ces valeurs dérivées dans le `.world`. Ce chemin n'a pas été relu dans l'éditeur.

### D5 — `SpriteCollisionHelper` passe au backend une matrice avec échelle, contre le contrat de `BepuConversions`
- Gravité : question (le contrat est violé ; l'effet dépend de `Quaternion.CreateFromRotationMatrix` de MonoGame, dont les sources n'ont pas été lues)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SpriteCollisionHelper.cs:38`, `CasaEngine/Framework/Physics/Bepu/BepuConversions.cs:7-16`, `BepuBodyBackend.cs:188`
- Symbole : `SpriteCollisionHelper.UpdateBodyTransformation`, `BepuConversions.ToRigidPose`
- Preuve :
  - `SpriteCollisionHelper.cs:38` : `collisionObject.WorldTransform = MatrixExtensions.Transformation(scale, rotation, translation);`.
  - `BepuConversions.cs:7-9` : « The engine only ever passes scale-free matrices here (`WorldMatrixNoScale`), so this never needs Matrix.Decompose ».
  - Ligne 15 : `Quaternion.CreateFromRotationMatrix(matrix)`.
- Faits :
  - `MatrixExtensions.Transformation` équivaut à `CreateScale(scale) * CreateFromQuaternion(rotation) * CreateTranslation(...)` (`MatrixExtensions.cs:58-61`).
  - L'échelle est déjà cuite dans la forme à la création (`CreateCollisionBody`, ligne 25, `localScale`), et la translation est calculée à part (34-37). Seule l'extraction de l'orientation reçoit l'échelle.
  - `PhysicsBaseComponent` passe bien `WorldMatrixNoScale` (239, 425).
  - Les deux tests qui appellent `UpdateBodyTransformation` passent `Quaternion.Identity` (`SimulationSpaceLoweringTests.cs:202, 250`).
- Hypothèses : pour une échelle différente de 1 et une rotation non nulle du sprite, l'orientation extraite n'est pas un quaternion unitaire, et la pose Bepu du volume est fausse.

### D6 — Une requête de balayage ignore tous les corps cinématiques, quel que soit leur profil
- Gravité : question (le comportement suit un commentaire explicite, mais il n'est documenté ni sur `IPhysicsWorld` ni sur `ShapeSweep`)
- Fichier : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:189, 461-464`, `BepuBodyBackend.cs:68`
- Symbole : `BepuPhysicsEngine.CreateGhostObjectInternal`, `AllowSweepTest`
- Preuve :
  - Ligne 189 : `isSensor: true, // A ghost never pushes anything back, whatever its profile blocks.`.
  - Lignes 461-464 : `if (!hitTriggers && !backend.HasContactResponse) { return false; }`.
  - `BepuBodyBackend.cs:68` : `HasContactResponse => !_isSensor;`.
- Faits :
  - Tout composant `Kinetic` est créé en ghost (`PhysicsBaseComponent.cs:267-270`). Son profil par défaut est `Pawn` (`CollisionProfiles.cs:287`), qui bloque tout (`PhysicsEngineSettings.cs:42-43`).
  - Une requête avec `hitTriggers = false`, la valeur par défaut, ne le voit jamais.
- Hypothèses : le déplacement du personnage (S06) traverse-t-il ainsi des corps `Kinetic` qui bloquent ? Non relu.

### D7 — La vue de debug physique est active par défaut dans tout `CasaEngineGame`
- Gravité : question (la règle `physics.md` demande un debug draw « activable » ; rien ne dit s'il doit être éteint par défaut au runtime)
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugViewRendererComponent.cs:14, 27`, `CasaEngine/Framework/Application/CasaEngineGame.cs:458, 484-486`
- Symbole : `PhysicsDebugViewRendererComponent.DisplayPhysics`
- Preuve :
  - Ligne 14 : `public bool DisplayPhysics { get; set; } = true;`.
  - Ligne 27 : `DebugMode = PhysicsDebugDrawModes.MaxDebugDrawMode`.
  - `CasaEngineGame.cs:486` : `PhysicsDebugViewRendererComponent.RenderForView(view);`, appelé pour chaque vue.
- Faits :
  - Seule `DemosGame.cs:159` règle la valeur, à `true`. `SandBoxGame.cs:41` a une ligne `= false` commentée.
  - Chaque frame et chaque vue parcourt tous les corps, statiques et contacts (`BepuPhysicsDebugRenderer.Draw`), ainsi que le champ de collision.
- Hypothèses : un autre mécanisme peut masquer ces lignes (par exemple `Line3dRendererComponent`) ; il n'a pas été lu.

### D8 — Gravité par défaut `(0, -9.87, 0)`
- Gravité : question
- Fichier : `CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:15`
- Symbole : `PhysicsEngineSettings.Gravity`
- Preuve : `public Vector3 Gravity { get; set; } = new(0, -9.87f, 0f);`.
- Faits :
  - `docs/engine/collision-2d-3d-architecture-design-notes.md:17` écrit `(0, -9.81, 0)`.
  - `CharacterControllerSettings.cs:83` et `ParticleEmitterDefinition.cs:203` utilisent 9.81.
  - `docs/engine/collision-2d-3d-architecture.md:400` documente 9.87.
- Hypothèses : faute de frappe ou valeur voulue, à trancher par l'auteur.

### D9 — `PhysicsBaseComponent` déréférence `World.ExecutionPolicy`, qui peut être null
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:112, 180, 182`, `CasaEngine/Framework/Scene/World/World.cs:73-77`
- Symbole : `PhysicsBaseComponent.InitializeWithWorld`, `PhysicsBaseComponent.Update`
- Preuve :
  - `World.cs:75` : « It is null when the world has neither an override nor a game ».
  - `PhysicsBaseComponent.cs:112` : `if (world.ExecutionPolicy.UseExternalViewManagement)`.
- Faits :
  - Les autres lecteurs du périmètre tolèrent null : `PhysicsSystemComponent.cs:29, 95` et `BepuPhysicsEngine.cs:883`.
  - ADR-0146 (Décision, P1-P2) : « each reader keeps the tolerance it has today in that case ». Ce lecteur n'en avait pas.
- Hypothèses : un monde sans jeu n'a pas de `PhysicsWorld` (`World.cs:572` n'est atteint que par `LoadContent(CasaEngineGame)`). Le cas n'arrive donc que si un appelant initialise un composant dans un tel monde.

### D10 — `PhysicsSystemComponent` recrée un contexte physique orphelin pour un monde vidé qu'une vue montre encore
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Application/Components/Physics/PhysicsSystemComponent.cs:76-86, 100`, `CasaEngine/Framework/Scene/World/World.cs:373, 572, 582-583`
- Symbole : `PhysicsSystemComponent.Update`, `GetOrCreateContext`
- Preuve :
  - `World.cs:373` : `DisposePhysicsWorldContext();` dans le nettoyage du monde, puis lignes 582-583 : `ReleaseContext(this); PhysicsWorld = null!;`.
  - `PhysicsSystemComponent.cs:100` : `GetOrCreateContext(world).Update(elapsedTime);` pour tout monde de vue.
- Faits :
  - Le seul endroit qui assigne `World.PhysicsWorld` est `World.cs:572` (`rg "PhysicsWorld\s*="`). Le contexte recréé par `Update` n'est donc jamais vu par le monde. Il est simulé à vide jusqu'au prochain `InitializePhysicsWorldContext`, qui le libère (571).
  - `PhysicsDebugViewRendererComponent.cs:37-39` reconnaît qu'une vue peut référencer « one that was cleared ».
  - `RenderView.World` est un `set` public (`RenderView.cs:31`). Une vue de monde null ferait lever `world.ExecutionPolicy` (`PhysicsSystemComponent.cs:95`). Je n'ai pas trouvé d'assignation à null (`rg "World = null"`).
- Hypothèses : aucune.

### D11 — `SimulatePhysics` n'agit qu'à la création des corps et n'est pas sauvegardé ; `DisablePhysics` est temporaire
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:35, 210-213, 218`
- Symbole : `PhysicsBaseComponent.SimulatePhysics`, `DisablePhysics`
- Preuve :
  - Ligne 35 : `public bool SimulatePhysics { get; set; } = true;` (propriété automatique).
  - Ligne 218 : `if (PhysicsWorld == null || !SimulatePhysics || ...) return;`, seul lecteur.
- Faits :
  - Changer la valeur ne crée ni ne détruit de corps. L'Inspector l'expose (`PhysicsComponentEditor.cs:46-47`), mais aucun sérialiseur ne l'écrit ni ne la lit (`rg -i simulate_physics`).
  - Le constructeur de copie ne la recopie pas (92-99).
  - `CharacterControllerRagdollBridgeComponent.cs:71` met `body.SimulatePhysics = true;` pour activer le ragdoll, puis appelle `SyncTransformFromScene` (73), qui sort sans corps (370-373).
  - `DisablePhysics` (210-213) détruit les corps sans toucher le drapeau : ils reviennent au prochain `OnEnable` (appelant : `ScriptPlayer.cs:88`).
- Hypothèses : un ragdoll dont les corps ont été créés avec `SimulatePhysics = false` ne s'active pas. Le cas relève de S06 et n'est pas vérifié.

### D12 — `PhysicsDefinition.Restitution` est chargé, sauvegardé et modifiable, mais le backend ne le lit pas
- Gravité : mineur (limite reconnue par l'analyse de migration)
- Fichier : `CasaEngine/Engine/Physics/PhysicsDefinition.cs:27, 68`, `CasaEngine/Framework/Physics/Bepu/BepuNarrowPhaseCallbacks.cs:134-139`
- Symbole : `PhysicsDefinition.Restitution`, `BepuNarrowPhaseCallbacks.ComputeMaterial`
- Preuve :
  - `BepuNarrowPhaseCallbacks.cs:136-138` : `FrictionCoefficient = dataA.Friction * dataB.Friction, MaximumRecoveryVelocity = 2f, SpringSettings = new SpringSettings(30, 1)`.
  - `rg Restitution` : aucun lecteur dans `Framework/Physics`.
- Faits :
  - Le champ est exposé dans l'Inspector (`PhysicsComponentEditor.cs:64-65`) et écrit par `EditorEntityJsonSerializer.cs:912`.
  - `analysis-bepuphysics2-migration.md:198-200` : « Bepu n'a pas de coefficient de restitution […] rendent ce point indolore aujourd'hui ».
- Hypothèses : aucune.

### D13 — Membres publics qui lèvent `NotImplementedException`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:415-423`, `CasaEngine/Framework/Application/Components/Physics/PhysicsDebugDrawComponent.cs:18-21, 48-51`
- Symbole : `BepuPhysicsEngine.NearBodyWorldRayCast`, `WorldRayCast` (relayés par `IPhysicsWorld`), `PhysicsDebugDrawComponent.Draw3dText`, `ReportErrorWarning`
- Preuve : `throw new NotImplementedException();` aux lignes 417, 422, 20 et 50.
- Faits :
  - Les appelants des rayons sont `MovingObject.CanMoveBetween` (`MovingObject.cs:95-98`) et `MovingObject.NearBodyWorldRayCast` (100-103).
  - Leurs propres appelants sont `PathPlanner` (lignes 56, 138, 174, 240), `PathSmoothAlgorithms` (22, 49) et `WallAvoidance` (`WallAvoidance.cs:32`). `rg` n'a trouvé aucune instanciation de `PathPlanner` ni de `WallAvoidance`.
  - `Draw3dText` et `ReportErrorWarning` n'ont aucun appelant hors des faux des tests (`rg`). `BepuPhysicsDebugRenderer` ne les appelle pas.
- Hypothèses : aucune.

### D14 — Les deux gestionnaires de balayage rendent un point différent pour un contact à t = 0
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:515-529, 569-581`
- Symbole : `ClosestSweepHitHandler.OnHitAtZeroT`, `AllHitsSweepHitHandler.OnHitAtZeroT`
- Preuve :
  - Ligne 523 : `Point = _from,`.
  - Ligne 575 : `Point = Vector3.Zero,`.
- Faits : pour un balayage qui démarre en contact, `ShapeSweep` rend l'origine du balayage, et `ShapeSweepPenetrating` l'origine du monde.
- Hypothèses : aucune.

### D15 — `ContactPoint.GetHashCode` n'est pas cohérent avec `Equals`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Physics/ContactPoint.cs:21-38`
- Symbole : `ContactPoint.Equals`, `ContactPoint.GetHashCode`
- Preuve :
  - Lignes 23-24 : `(ColliderA == other.ColliderA && ColliderB == other.ColliderB) || (ColliderA == other.ColliderB && ColliderB == other.ColliderA)`.
  - Ligne 37 : `HashCode.Combine(ColliderA, ColliderB, ...)`, dépendant de l'ordre.
- Faits :
  - Deux points égaux à colliders inversés ont des hachages différents.
  - Le type est stocké dans des `HashSet<ContactPoint>` (`BepuPhysicsEngine.cs:57-58, 980`).
  - `Equals` compare aussi `PositionOnA` et `PositionOnB` sans les inverser.
- Hypothèses : `LatestContactPointsFor` rend `componentA` et `componentB` dans l'ordre des enregistrements. Une inversion dans un même ensemble n'est pas établie.

### D16 — La boîte de `CollisionComponent` contient toujours l'origine locale
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CollisionComponent.cs:44-66`, `PhysicsBaseComponent.cs:160-164`
- Symbole : `CollisionComponent.ComputeBoundingBox`, `PhysicsBaseComponent.Attach`
- Preuve :
  - Ligne 46 : `var boundingBox = new BoundingBox();`.
  - `BoundingBoxHelper.cs:8-12` fournit `Create()`, qui appelle `Initialize()` ; `CollisionMeshComponent.cs:210` l'utilise.
- Faits :
  - Comme `ExpandBy` part de (0,0,0)-(0,0,0), un volume décalé de l'origine donne une boîte étirée jusqu'à l'origine.
  - Sans volume, la boîte est un point à l'origine.
  - `Attach` (163) appelle `ComputeBoundingBox()` et jette le résultat.
- Hypothèses : le cadrage et le picking de l'éditeur, qui lisent `GetBoundingBox`, sont faussés pour ces composants. Non relu.

### D17 — Code mort
- Gravité : mineur
- Fichier et symbole :
  - `CasaEngine/Framework/Physics/EventCollisionArgs.cs` : aucun usage (`rg EventCollisionArgs`).
  - `PhysicsBaseComponent.cs:21-23` : `_maxSpeed`, `_maxForce`, `_maxTurnRate`, seulement recopiés (95-97).
  - `PhysicsBaseComponent.ReCreatePhysicsObject` et `_lock` (385-398) : aucun appelant (`rg`). De plus, `_lock` n'est pas remis à false si une exception sort.
  - `PhysicsEngineFlags.CollisionsOnly` et `MultiThreaded` (`PhysicsEngineFlags.cs:9, 12`) : aucun lecteur. Leur doc le dit (« Not implemented », « Reserved »).
  - `PhysicsDebugDrawModes.MaxDebugDrawMode = DrawWireframe | DrawContactPoints` (`PhysicsDebugDrawModes.cs:10`) n'inclut pas `DrawAabb`, malgré son nom.
- Preuve : les lignes citées et les recherches `rg`.
- Faits : rien de ce code n'a d'effet.
- Hypothèses : aucune.

## 2. Imitations du matériel PSX

### 2.1 Établies

### P1 — Arrondi de la position de rendu du moteur d'origine en virgule fixe 16.16
- Fichiers : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:168-181`
- Symboles : `TopDownElevationSimulationSpacePolicy.SnapRenderPosition`
- Preuve : lignes 169-172 : « The original engine keeps its positions in 16.16 and truncates only at render time, in its own Y-down space: X >> 16 (floor) and (Y - Z) >> 16 (floor). […] matching the original means flooring X but taking the ceiling of Y ».
- Ce que la feature reproduit : la troncature à la grille de pixels de positions en virgule fixe, faite au rendu seulement, avec l'arrondi supérieur sur Y à cause du repère inversé.
- Systèmes qui en dépendent : `RenderProjectionComponent` (`SnapToPixel`, cité par `docs/engine/collision-2d-3d-architecture.md:175` ; non relu) ; les mondes `TopDownElevation`.
- Piste : le commentaire nomme « the original engine » sans nommer la PSX. Le lien avec la PSX vient du relevé du coordinateur (`retrodoc-audit.md:210`) ; l'auteur peut confirmer le jeu d'origine.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — La projection `TopDownElevation` (X, -(Y - Z), 0) est celle du jeu d'origine
- Fichiers : `CasaEngine/Engine/Physics/SimulationSpacePolicy.cs:149-166`
- Symboles : `TopDownElevationSimulationSpacePolicy.DeriveRenderPosition`, `Up`
- Preuve : ligne 165 : `return new Vector3(logicalPosition.X, -(logicalPosition.Y - logicalPosition.Z), 0f);`. ADR-0003:27 décrit la politique sans nommer de jeu.
- Ce que la feature reproduit : une vue de dessus où l'élévation remonte à l'écran, de sorte que deux entités à des hauteurs différentes se recouvrent.
- Pourquoi c'est un soupçon : `SnapRenderPosition`, dans la même classe, dit reproduire « the original engine » (P1), en parlant de « that same Y-down row ». Mais le doc de la classe et ADR-0003 ne nomment ni la PSX ni un jeu.
- Systèmes qui en dépendent : S06 (déplacement sur un champ en Z haut), les démos `TopDownElevationDemo`.
- Piste : demander à l'auteur si cette projection vient du portage.

### H2 — La physique n'avance au plus que d'un pas fixe par appel, et non avec le temps écoulé
- Fichiers : `CasaEngine/Engine/Physics/PhysicsEngineSettings.cs:9-13`, `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:746-762`
- Symboles : `PhysicsEngineSettings.MaxSubSteps`, `BepuPhysicsEngine.Update`
- Preuve :
  - `MaxSubSteps = 1` (ligne 10).
  - `BepuPhysicsEngine.cs:754-755` : `_accumulator -= numSubSteps * FixedTimeStep; int clampedSteps = Math.Min(numSubSteps, MaxSubSteps);`.
  - ADR-0146 (Contexte) : « a call that carries two steps or more performs one and loses the rest ».
- Ce que la feature fait : sous 60 images par seconde, la simulation fait un pas de 1/60 s par frame et jette le reste. La vitesse de la physique dépend alors du nombre de frames. La règle du dépôt (`openspec/config.yaml`, citée par `retrodoc-audit.md:223`) veut que tout avance avec le temps écoulé.
- Pourquoi c'est un soupçon : ni le code ni ADR-0146 ne nomment la PSX. Le commentaire de `PhysicsEngineSettings` parle de compenser un ralentissement, ce qui n'est pas fait avec la valeur 1.
- Systèmes qui en dépendent : tous les mondes simulés ; l'aperçu de cutscène (ADR-0146, limite c).
- Piste : demander à l'auteur si la valeur 1 imite un jeu d'origine qui ralentit avec ses frames, ou si c'est un réglage par défaut à revoir.

Aucune autre feature du périmètre n'avance par frame. `AdvanceKinematic` (`PhysicsBaseComponent.cs:364`) et le pas des corps reçoivent le temps écoulé. Les champs de triangles n'ont pas d'état temporel.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Choix des axes et lecture d'une composante écrits trois fois, avec une divergence de signe
- Fichiers et symboles :
  - A = `CollisionTriangleMesh.AxisIndexOf` et `Component` (`CollisionTriangleMesh.cs:330-365`) ;
  - B = `HeightGridCollisionField.AxisIndexOf` et `Component` (`HeightGridCollisionField.cs:168-193`) ;
  - C = `CollisionTriangleMeshNeighbours.Compute` (`CollisionTriangleMeshNeighbours.cs:30-33`).
- Preuve :
  - A et B ont le même corps, au texte de l'exception près.
  - C refait la table des axes horizontaux (`upAxis == 0 ? 1 : 0`, `upAxis == 2 ? 1 : 2`), alors que A la fait à `CollisionTriangleMesh.cs:98-103`. C appelle pourtant `CollisionTriangleMesh.AxisIndexOf` et `Component`.
- Ce qu'ils font en commun : valider un axe ±X/Y/Z et en déduire les deux axes horizontaux. B oublie le signe (D1).
- Qui appelle A : `CollisionTriangleMesh`, `CollisionTriangleMeshFormat.CodeFromUp`, `TriangleMeshCollisionField`, `TriangleMeshLocator`. Qui appelle B : `HeightGridCollisionField` seul (tests).
- Systèmes qui en dépendent : S05, S06 (champs lus par le contrôleur).
- Piste : B réutilise les aides internes de A, ce qui corrige D1 au passage.

### X2 — Dessin des 12 arêtes d'une boîte alignée écrit deux fois
- Fichiers et symboles : A = `BepuPhysicsDebugRenderer.DrawAabb` (`BepuPhysicsDebugRenderer.cs:367-392`), B = `PhysicsDebugDrawerExtensions.DrawAabb` (`PhysicsDebugDrawerExtensions.cs:12-37`).
- Preuve : mêmes huit coins et mêmes douze `DrawLine`.
- Ce qu'ils font en commun : tracer une AABB sur un `IPhysicsDebugDrawer`.
- Qui appelle A : `DrawBodies`, `DrawStatics`. Qui appelle B : les sondes d'obstacles des jeux (`IMovementObstacleProbe.cs:34`).
- Systèmes qui en dépendent : debug draw S05, S06.
- Piste : A appelle B.

### X3 — Seuil de contact `ContactTolerance = 0.02f` défini deux fois
- Fichiers et symboles : `BepuPhysicsEngine.ContactTolerance` (`BepuPhysicsEngine.cs:22`, utilisé à 779), `BepuPhysicsDebugRenderer.ContactTolerance` (`BepuPhysicsDebugRenderer.cs:24`, utilisé à 464).
- Preuve : `private const float ContactTolerance = 0.02f;` dans les deux fichiers.
- Ce qu'ils font en commun : écarter les contacts spéculatifs trop lointains, pour les événements et pour le dessin.
- Qui appelle : `UpdateContacts` et `DrawContacts`.
- Systèmes qui en dépendent : S05.
- Piste : une seule constante interne. Sinon, le dessin et les événements peuvent diverger.

### X4 — Deux gestionnaires de balayage qui construisent le même `HitResult`
- Fichiers et symboles : `ClosestSweepHitHandler` et `AllHitsSweepHitHandler` (`BepuPhysicsEngine.cs:474-582`).
- Preuve :
  - Mêmes champs, même `Reset`, mêmes `AllowTest`.
  - Le bloc `new HitResult { Succeeded = true, ..., Collider = backend?.UserObject as PhysicsBaseComponent, Tag = backend?.ResolveFixtureTag(-1) }` revient quatre fois (504-512, 520-528, 558-566, 572-580).
  - Divergence : D14.
- Ce qu'ils font en commun : traduire un contact de balayage Bepu en `HitResult`.
- Qui appelle : `ShapeSweep` (373-375) et `ShapeSweepPenetrating` (405-406).
- Systèmes qui en dépendent : S05, S06 (balayages du contrôleur).
- Piste : une fabrique de `HitResult` commune.

### X5 — Paires d'API identiques pour insérer ou retirer un corps
- Fichiers et symboles : `BepuPhysicsEngine.AddCollisionObject` / `AddRigidBody(PhysicsBody)` et `RemoveCollisionObject` / `RemoveRigidBody` (`BepuPhysicsEngine.cs:145-163`), relayés par `IPhysicsWorld` (35-41).
- Preuve : les quatre corps appellent `GetBackend(physicsBody).InsertIntoSimulation()` ou `.RemoveFromSimulation()`.
- Ce qu'ils font en commun : tout. `PhysicsBaseComponent.DestroyPhysicsObject` choisit pourtant entre les deux selon `IsRigidBody` (333-340).
- Qui appelle : `PhysicsBaseComponent`, `StaticSpriteComponent` et `TileMapComponent` (non relus), et les tests.
- Systèmes qui en dépendent : S05, S15, S17.
- Piste : un reste du modèle Bullet (ghost contre rigid). Le garder pour la stabilité de l'API publique (§9.8), ou le marquer `[Obsolete]`.

### 3.2 Candidats

### C1 — Deux marches de triangle en triangle sur le même maillage
- Fichiers et symboles : A = `TriangleMeshCollisionField.Locate` / `Move` / `Slide` (`TriangleMeshCollisionField.Mover.cs:10-230`), B = `TriangleMeshLocator.TryWalk` (`TriangleMeshLocator.cs:81-152`).
- Preuve : les deux avancent d'un triangle à son voisin par l'arête de sortie.
  - A lit l'activation, les groupes et les masques (`CanEnter`, ligne 81) et glisse le long des murs.
  - B lit les verrous d'entrée et s'arrête au mur.
  - ADR-0282 vient de la fusion de deux lignes (« origin line » et « local line ») et garde les deux.
- Ce qu'ils font en commun : suivre un point sur un maillage de marche.
- Qui appelle A : `CharacterControllerComponent`, en mode glisse (S06, non relu). Qui appelle B : le même, en mode cap (doc de `TriangleMeshLocator.cs:37-42`).
- Systèmes qui en dépendent : S05, S06.
- Piste : les règles d'arrêt diffèrent par décision (ADR-0282). Doublon de besoin, à trancher par l'auteur.

### C2 — `PhysicsWorld` relaie `BepuPhysicsEngine` membre à membre
- Fichiers et symboles : `PhysicsWorld` (`PhysicsWorld.cs:27-164`), `BepuPhysicsEngine`.
- Preuve : chaque membre de `PhysicsWorld` appelle le membre de même nom de `_physicsEngine`. Seuls `AddStaticObject` (54-64, qui écrit `Mass = 0f`) et `Update` (27-32, qui enchaîne trois appels) ajoutent du code.
- Ce qu'ils font en commun : la surface de l'API physique.
- Qui appelle : `PhysicsWorld` passe par `IPhysicsWorld`, utilisé dans tout le moteur. `BepuPhysicsEngine` n'est appelé que par `PhysicsWorld` et les tests.
- Systèmes qui en dépendent : tous les utilisateurs de la physique.
- Piste : c'est la frontière de backend voulue par AGENTS.md §9.2 et `physics.md`. Écarté comme défaut, signalé pour la doc d'architecture.

## 4. Réponses aux points de la fiche S05

1. Périmètre (« trois couches lues partiellement ») : tout est lu en entier, voir « Périmètre lu ». `Framework/Physics/` compte bien 15 fichiers `.cs` (5 plus 10 sous `Bepu/`). Confirmé.
2. Autres types nommés : `CollisionProfileTable` (`CollisionProfiles.cs:165`), `CollisionResponse` (enum, ligne 8), `PhysicsQueryShape` (sealed, ligne 7) et les structs `Collision`, `HitResult`, `ContactPoint` : confirmés et lus.
3. Types d'entrée : tous lus. `BepuPhysicsEngine` (sealed, ligne 20), `BepuBodyBackend` (ligne 26), `IPhysicsWorld` (ligne 10), `PhysicsWorld` (sealed, ligne 11), `PhysicsBody` (sealed, ligne 5), `IPhysicsBodyBackend` (ligne 70), `TriangleMeshCollisionField` (partial, ligne 21), `CollisionTriangleMesh` (ligne 28) et `HeightGridCollisionField` (ligne 21) : lignes confirmées.
4. `PhysicsDebugDrawComponent` « dessine via `Line3dRendererComponent` » : confirmé (lignes 9, 30, 35). Ce n'est pas un composant de jeu, malgré son nom.
5. Composants d'entité : `PhysicsBaseComponent` (abstrait, `SceneComponent`, ligne 10), `CollisionComponent` (ligne 13), `CollisionMeshComponent` (`EntityComponent`, ligne 31) et `SolidCylinderComponent` (`EntityComponent`, ligne 21) : confirmés.
6. `BepuPhysicsEngine.cs:417` (`NearBodyWorldRayCast`) : confirmé. Appelants dans D13.
7. `BepuPhysicsEngine.cs:422` (`WorldRayCast`) : confirmé. Appelants dans D13.
8. `PhysicsDebugDrawComponent.cs:20` (`Draw3dText`) : confirmé. Aucun appelant (D13).
9. `PhysicsDebugDrawComponent.cs:50` (`ReportErrorWarning`) : confirmé. Aucun appelant (D13).
10. `PhysicsBaseComponent.cs:204` (`TODO bug`) : confirmé. C'est D34 de l'audit sprites, complété en partie 1.
11. E1, « méthodes d'interface non implémentées » : confirmé. Ce sont des membres de `IPhysicsWorld` et de `IPhysicsDebugDrawer`.
12. Mention PSX `SimulationSpacePolicy.cs:169` : confirmée, P1. Le reste du fichier est lu ; la projection de la même classe est en H1.
13. Faux positifs `decomp` : confirmés. `BepuConversions.cs:9` (`Matrix.Decompose`) et `PhysicsBaseComponent.cs:201` (`WorldTransform.Decompose`) n'ont aucun lien avec une décompilation.
14. Soupçons PSX (« rien relevé ») : complété par H1 et H2.
15. Doublon candidat `PhysicsBody` / `PhysicsBaseComponent` : écarté.
    - `PhysicsBody` est la poignée publique d'un corps du backend, avec un profil résolu, la pose, la vitesse et l'impulsion (`PhysicsBody.cs:5-68`).
    - `PhysicsBaseComponent` est le composant de scène qui en possède une liste, un corps par profil (`PhysicsBaseComponent.cs:25-26`). Les deux types ne font pas le même travail.
16. Limite « sens de `TriangleMeshCollisionField` face au backend Bepu » : tranchée. Un champ ne crée jamais de corps et n'entre jamais dans le monde physique (`ICollisionField.cs:75`). Il est installé sur `World.CollisionField` par `CollisionMeshComponent` (`CollisionMeshComponent.cs:170`) et lu par le contrôleur de personnage. Ce sont deux familles de collision séparées (ADR-0006).
17. Limite « appelants des `NotImplementedException` non recherchés » : recherchés, voir D13.
18. Outil d'éditeur `PhysicsComponentEditor.cs` (S29) : non audité. Seules ses lignes 46-47 et 64-67 sont citées comme preuve d'usage (D4, D11, D12).
19. Démos et tests : non relus, sauf `SimulationSpaceLoweringTests.cs:202, 250` (D5) et `ComponentEditorSectionsTests.cs:131` (D4), lus comme preuve d'usage.

## 5. Rattachements (P21)

- `IMovementObstacleProbe` (`CasaEngine/Framework/Physics/IMovementObstacleProbe.cs`) : c'est le point d'extension de l'étape champ de `CharacterControllerComponent` (lignes 7-12, ADR-0047). Le contrôleur est son seul consommateur nommé, et seule son implémentation de debug passe par la vue physique. Il irait mieux en S06.
- `SolidCylinderComponent` : son doc dit que le registre n'est consulté que par `CharacterControllerComponent` en mode maillage de marche (`SolidCylinderComponent.cs:14-16`). La donnée est une collision, mais son seul effet est le déplacement du personnage. À rattacher à S06, ou à garder en S05 avec un renvoi : à trancher par l'auteur.
- `SpriteCollisionHelper` : il vit dans `Scene/Entities/Components/`, et ses appelants sont `StaticSpriteComponent` (S15, lignes 336 et 611). Il a été lu par la revue S15, et il traduit des volumes `Collision2d` vers S05. Son rattachement à S05 se tient, puisqu'il appelle `IPhysicsWorld`, `SimulationSpacePolicy` et `CollisionProfiles`.
- `PhysicsDebugViewRendererComponent.DrawCollisionField` dessine `World.Solids`, `World.SegmentTriggers` et `World.GroundRegions` (lignes 78-82). Les types de ces registres (`Scene/WalkMeshes/` et voisins) ne sont pas dans la fiche S05 et n'ont pas été lus. Il faut leur trouver un système, S05 ou S06.
- `HitResult.Collider` est typé `PhysicsBaseComponent` (`HitResult.cs:16`), et `Collision` dépend de `ICollideableComponent` (`Collision.cs:1`). `Framework/Physics` dépend donc de `Scene/Entities/Components`. Ce n'est pas un problème de rattachement ; je le signale pour la doc d'architecture.

## 6. Limites de lecture

- Non lus : `CharacterControllerComponent` et `CharacterMotion/` (S06, hors périmètre) ; `StaticSpriteComponent` et `TileMapComponent`, appelants de l'API physique ; `PhysicsComponentEditor.cs` (S29) au-delà des lignes citées ; `RenderProjectionComponent` ; les registres `Solids`, `SegmentTriggers`, `GroundRegions` ; `CollisionTriangleMeshWriter` (EditorServices) ; l'importeur OBJ.
- Tests (`CasaEngine.Tests/Physics/`, 54 fichiers) : lus seulement comme preuve d'usage ponctuelle, par `rg`.
- Démos et samples : non relus. Seul `Projects/SpriteCutsceneSample/README.md:15` est cité, depuis une sortie de `rg`.
- Les sources de MonoGame (`Quaternion.CreateFromRotationMatrix`) n'ont pas été lues : D5 reste une question.
- Bepu : seule sa documentation XML a été lue, pour `RemoveAndDispose`. `BepuPhysicsEngine.ReleaseBodyShape` est correct sur ce point : la forme composée est libérée, et ses enfants sont rendus au cache un par un.
- Déterminisme de l'ordre des événements `OnHit` : les `HashSet<Collision>` utilisent le hachage par défaut des composants (`ObjectBase` ne surcharge pas `GetHashCode`, `rg`). L'ordre d'énumération d'un `HashSet` .NET suit son tableau interne d'entrées, et non le hachage. Je n'ai donc pas relevé de défaut, faute d'avoir vérifié cette implémentation.
- Les appelants des méthodes ont été cherchés avec `rg` ; ni CodeGraph ni Serena n'ont été utilisés. L'absence d'un appelant dans `rg` n'est pas une preuve absolue (D13, D17).
- Aucun build, aucun test et aucune démo n'ont été lancés, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 17 (1 bloquant, 2 majeurs, 9 mineurs, 5 questions), plus deux défauts cités sans réécriture et complétés (D27 et D34 de `retrodoc-review-sprites.md`)
- Imitations PSX établies (P) : 1
- Hypothèses PSX (H) : 2
- Doublons constatés (X) : 5
- Doublons candidats (C) : 2
- Défauts ajoutés le 2026-12-23, partie 8 (D18 à D19) : 2 (2 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.10), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `cd06e20b1`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D18 — La réponse `Overlap` n'est pas appliquée par paire : un profil non capteur pousse les canaux auxquels il répond `Overlap`
- Gravité : mineur (aucun profil mixte n'existe dans le dépôt ; ADR-0005:23-27 écrit pourtant que Bepu traite nativement le cas mixte)
- Fichier : `CasaEngine/Framework/Physics/Bepu/BepuNarrowPhaseCallbacks.cs:35-40, 129-147`, `CasaEngine/Engine/Physics/CollisionProfiles.cs:155, 158`, `CasaEngine/Framework/Physics/Bepu/BepuCollidableData.cs:14-24`
- Symbole : `BepuNarrowPhaseCallbacks.AllowContactGeneration`, `BepuNarrowPhaseCallbacks.ComputeMaterial`, `ResolvedCollisionProfile.OverlapMask`, `ResolvedCollisionProfile.IsSensor`
- Preuve :
  - Ligne 39 : `return (dataA.BroadphaseMask & dataB.GroupBit) != 0 && (dataB.BroadphaseMask & dataA.GroupBit) != 0;`.
  - Lignes 141-146 : `if (dataA.IsSensor || dataB.IsSensor) return false; return a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;`.
  - `CollisionProfiles.cs:158` : `IsSensor => BlockMask == 0u`.
  - `rg OverlapMask` : aucun lecteur hors de `CollisionProfiles.cs` et des tests.
- Faits :
  - `BepuCollidableData` ne porte que `GroupBit`, `BroadphaseMask` et `IsSensor`.
  - Prenons un profil qui bloque au moins un canal et répond `Overlap` à un canal C. Face à un corps du canal C, la paire passe le filtre ; une contrainte est créée dès qu'un des deux corps est dynamique. Les deux corps se poussent.
  - `BlockMask` n'est lu que par `IsSensor` et par `CharacterControllerSettings.cs:195`.
- Hypothèses : aucune. `AddProfile` n'est appelé que dans `PhysicsEngineSettings.cs`, donc aucun profil mixte n'est défini aujourd'hui.

### D19 — `PhysicsDefinition.DebugColor` n'a aucun effet sur un composant `Kinetic`
- Gravité : mineur (l'Inspector propose « Debug Color » pour tout composant physique, sans effet pour ce type)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs:267-270`, `CasaEngine/Framework/Physics/Bepu/BepuPhysicsEngine.cs:175-195`, `CasaEngine/Framework/Physics/Bepu/BepuPhysicsDebugRenderer.cs:147-161`
- Symbole : `PhysicsBaseComponent.CreateBody`, `BepuPhysicsEngine.CreateGhostObjectInternal`, `BepuPhysicsDebugRenderer.ResolveColor`
- Preuve :
  - `AddGhostObject(singleFixture.Shape, LocalScale, ref worldMatrix, this, group.ProfileId, singleFixture.Tag)` : aucune couleur n'est passée.
  - `CreateGhostObjectInternal` : `debugColor: color` reçoit donc null.
  - Les cas `Static` et `Dynamic` passent `physicsDefinition.DebugColor` (ligne 225).
- Faits : le ghost d'un composant `Kinetic` est dessiné avec la couleur de son profil, ou en bleu, quelle que soit sa `DebugColor`.
- Hypothèses : aucune.
