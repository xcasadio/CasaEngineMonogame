# Character Controller - CasaEngine

> **Status:** Partial
> **Verified against:** `4b947e4c`
> **Summary:** `CharacterControllerComponent` is the kinematic character mover (intent commands, sweep and slide, ground, slope, step, dash, coyote time, jump buffer, optional collision field and obstacle probe) with its companion components; crouch, ladders, network prediction and a dedicated debug draw are not built.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/CharacterController*.cs`, `CasaEngine/Framework/Physics/IMovementObstacleProbe.cs`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`

Decisions d'origine : [ADR-0025](../decisions/0025-kinematic-character-controller-v1.md), [ADR-0045](../decisions/0045-a-blocked-field-step-advances-to-contact.md), [ADR-0047](../decisions/0047-dynamic-movement-obstacles-in-the-character-controller-field-stage.md). Ce qui n'est pas construit : [character-controller-features-design-notes.md](character-controller-features-design-notes.md).

## Principe

Le controller est un controleur cinematique gameplay : il n'est pas pilote par des forces physiques. Il calcule un deplacement souhaite, interroge la physique par des sweeps de forme, resout les collisions et ecrit la position finale sur le `RootComponent` de l'entite. Il ne lit ni clavier, ni souris, ni gamepad, ni IA, ni cutscene : ces systemes produisent des intentions (commandes publiques ci-dessous), le controller les resout.

`CharacterControllerComponent` derive de `EntityComponent` (pas de transform propre) et implemente `IEntityPolicyDefaultsProvider` et `IWorldSystemDrivenComponent`. Ce dernier point veut dire que `Entity.Update` ne l'appelle pas lui-meme quand l'entite a un monde : `CharacterMotionSystem` (world system) l'update, dans `UpdateControllers`, apres les agents de navigation, de steering, les drivers MoveTo, navigation, steering bridge, root motion bridge et `ApplyCommands`, et avant les bridges d'animation. `CharacterMotionSystem.FixedTimeStep` (0 par defaut = pas variable) active en option un mode a pas fixe (`MaxStepsPerFrame`, 4 par defaut, le reliquat est abandonne quand le plafond est atteint).

Dependances verifiees par `ValidateDependencies()` : un `Owner`, son `RootComponent`, un `CollisionComponent` portant une fixture `Box` ou `Capsule` (la capsule est prioritaire si les deux existent, `TryFindCharacterFixture`), un `Owner.World` et `World.PhysicsWorld` (`IPhysicsWorld`). Sans ces dependances de collision, `MoveWithCollisions` applique le deplacement tel quel.

## Types

| Type | Role |
|---|---|
| `CharacterControllerSettings` | Reglages serialisables (cle JSON `settings` du composant), `Validate()` leve `InvalidOperationException`. |
| `CharacterControlMode` | `Player`, `AI`, `Script`, `Cutscene`, `Disabled` (cle JSON `control_mode`). |
| `CharacterMovementState` | `Disabled`, `Grounded`, `Falling`, `Jumping`, `Sliding`. |
| `CharacterControllerGroundInfo` | Etat du sol resolu : `IsGrounded`, normale, collider, angle de pente. |
| `CharacterControllerDebugSnapshot` | Donnees de debug consultables (`DebugSnapshot`). |
| `CharacterControllerContactReport` | Rapport de contact (`LastContact`) : deplacement demande/applique le long de up, h1, h2, `H1Curtailed`, `H2Curtailed`, `SweepHit`, `H1Obstacle`, `H2Obstacle`, et la moitie sol (etat, normale, tag de surface, collider). |
| `CharacterControllerInputSnapshot`, `CharacterControllerStateSnapshot` | Capture/restauration de l'intention et de l'etat (`CaptureInputSnapshot`, `ApplyInputSnapshot`, `CaptureStateSnapshot`, `RestoreStateSnapshot`). |

### Reglages (`CharacterControllerSettings`)

| Reglage (cle JSON) | Defaut | Role |
| --- | --- | --- |
| `Radius` (`radius`) | 0.35 | Rayon de capsule. |
| `Height` (`height`) | 1.8 | Hauteur totale de capsule. |
| `SkinWidth` (`skin_width`) | 0.03 | Marge de securite pour limiter les tremblements. |
| `MaxHorizontalSpeed` (`max_horizontal_speed`) | 5 | Vitesse horizontale maximale. |
| `Acceleration` (`acceleration`) | 30 | Vitesse de convergence vers l'intention de mouvement. |
| `Deceleration` (`deceleration`) | 35 | Ralentissement sans input. |
| `Gravity` (`gravity`) | 9.81 | Gravite appliquee par le controller. |
| `JumpSpeed` (`jump_speed`) | 5 | Vitesse verticale initiale du saut. |
| `CoyoteTimeSeconds` (`coyote_time_seconds`) | 0 | Fenetre de saut conservee apres avoir quitte le sol. Zero desactive l'assistance. |
| `JumpBufferSeconds` (`jump_buffer_seconds`) | 0 | Duree de memorisation d'une demande de saut avant le retour au sol. Zero desactive le buffer. |
| `DashSpeed` (`dash_speed`) | 0 | Vitesse horizontale imposee pendant un dash. Zero desactive le dash. |
| `DashDurationSeconds` (`dash_duration_seconds`) | 0 | Duree d'un dash. |
| `DashCooldownSeconds` (`dash_cooldown_seconds`) | 0 | Delai avant de pouvoir relancer un dash. |
| `MaxSlopeAngle` (`max_slope_angle`) | 45 | Angle maximum considere marchable ; doit etre dans [0, 90). |
| `GroundSnapDistance` (`ground_snap_distance`) | 0.15 | Distance maximale de raccrochage au sol. |
| `StepHeight` (`step_height`) | 0 | Hauteur maximale de marche franchissable au sol. Zero desactive le step offset. |
| `ProfileName` (`collision_profile`) | `CollisionProfileNames.Pawn` | Profil de collision du personnage. Ses canaux bloques donnent le masque des sweeps via `GetSweepChannelMask()` (resolu une fois par nom de profil). |
| `HitTriggers` (`hit_triggers`) | false | Indique si les triggers sont inclus dans les requetes. |
| `WalkabilityMask` (`walkability_mask`) | 0 | Masque de marchabilite opaque passe a la sonde de sol par champ (`ICollisionField`) ; 0 ne bloque rien, un bit de classe present dans le masque rend la cellule non marchable. |
| `MaxFallSpeed` (`max_fall_speed`) | 0 | Vitesse de chute terminale ; 0 laisse la chute non bornee. |
| `MinMoveDistance` (`min_move_distance`) | 0.001 | Un deplacement demande d'une longueur egale ou inferieure (meme unite que la position) est jete au lieu d'etre applique. `0` applique tout deplacement non nul (pour un proprietaire qui avance par pas d'une unite fixe) ; un deplacement nul reste jete. Ne peut pas etre negatif. |
| `FieldMoveMode` (`field_move_mode`, texte) | `Footprint` | Mode de deplacement contre `World.CollisionField`. `Footprint` : les quatre coins de l'empreinte. `TriangleMover` : un cercle de rayon `Radius` deplace par la requete a etat d'un champ triangulaire (`ITriangleFieldMover`), sol echantillonne au centre ; repli sur `Footprint` si le champ n'offre pas cette requete ou n'a pas le meme axe haut ([ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md)). `HeadingDeflect` : le mode cap et deviation (le cap est un angle, un pas est devie par trois sondes, le pied repose sur le plan du triangle sous le centre, un pas fixe) ; il lit les onze reglages `Heading mode only` (`GroundOffset`, `SlopeMode`, `ProbeAngle`, `DeflectStep`, `MaxPasses`, `ObstacleContactStops`, `FrontWallDeflects`, `OrientToHeading`, `InputHeadingOffset`, `RaisesPushOnContact`, `RaisesSegmentEvents`), l'evenement de segment, les solides et `BeginExternalMove` ; repli sur `Footprint` sans `TriangleMeshCollisionField` dans le monde ([ADR-0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md), [walk-mesh.md](walk-mesh.md)). `Validate()` refuse une valeur hors de l'enum. |

`Validate()` exige aussi `Height >= 2 * Radius`, `0 <= SkinWidth < Radius`, des vitesses, accelerations, gravite, saut, timings de saut et de dash, `GroundSnapDistance`, `StepHeight`, `MaxFallSpeed` non negatifs et un nom de profil non vide.

Il n'y a pas de `LayerMask` : le filtrage passe par les canaux du profil de collision.

## Commandes publiques

| Commande | Role |
|---|---|
| `SetMoveIntent(Vector2 direction)` | Intention horizontale, normalisee si sa longueur depasse 1 ; remise a zero si le mode est `Disabled`. |
| `RequestJump()` | Demande un saut pour la prochaine resolution possible (memorisee `JumpBufferSeconds`). |
| `RequestDash(Vector2 direction)` | Demande un dash horizontal et renvoie `true` si elle est acceptee ; retombe sur l'intention courante puis sur la vitesse si la direction est nulle. Refuse si le dash est desactive (`DashSpeed` ou `DashDurationSeconds` nul), en cours, en cooldown, en mode `Disabled` ou sans direction. |
| `Stop()` | Annule intention, saut, dash, timers, vitesse, derniers deplacements et rapport de contact. |
| `Move(Vector3 requestedDisplacement)` | Deplace le personnage a travers le solveur de collision et retourne le deplacement reellement applique ; utilise par le bridge root motion. |
| `Teleport(Vector3 position)` | Place la racine sans sweep, puis appelle `Stop()`. |
| `SetControlMode(CharacterControlMode mode)` | Change la source autorisee a commander le personnage ; `Disabled` appelle `Stop()` et passe l'etat en `Disabled`. |
| `SetVerticalVelocity(float)` | Remplace la composante verticale (le long de up) de la vitesse sans toucher aux composantes horizontales ; sans effet en mode `Disabled`. |
| `SetExternalVerticalDisplacement(float)` + `IsVerticalOwnedExternally` | Quand `IsVerticalOwnedExternally` est vrai, la composante verticale du deplacement n'est plus integree par `Update` ; le deplacement vertical declare est latche jusqu'au prochain appel (`Stop`, le constructeur de copie et `RestoreStateSnapshot` le remettent a 0). |

Evenements : `JumpStarted`, `Landed`, `GroundChanged`.

Donnees inspectables : `MovementState`, `Velocity`, `IsGrounded`, `GroundNormal`, `GroundCollider`, `GroundVelocity`, `GroundSlopeAngle`, `LastCollisionHit`, `LastRequestedDisplacement`, `LastActualDisplacement`, `LastContact`, `MoveIntent`, `DebugSnapshot`, `ControlMode`, et les timers restants `JumpBufferRemainingSeconds`, `CoyoteTimeRemainingSeconds`, `DashRemainingSeconds`, `DashCooldownRemainingSeconds` (`IsDashing`).

## Pipeline de `Update`

1. Sans effet si `elapsedTime <= 0`, en mode `Disabled` (l'etat devient `Disabled`) ou sans `RootComponent`.
2. Resout l'axe up (`World.PhysicsWorld.SpacePolicy.Up`, `Vector3.Up` sans monde ; `Vector3.UnitZ` sous la politique `TopDownElevation`) et les deux axes horizontaux h1, h2 (ordre X, Y, Z sans l'axe up). Tous les calculs de mouvement utilisent cette base.
3. Met a jour les timers (coyote, buffer, dash, cooldown), demarre un dash demande.
4. Calcule la vitesse horizontale (acceleration/deceleration vers l'intention, ou vitesse de dash) puis la vitesse verticale (gravite, saut).
5. Deplacement herite de la vitesse lineaire du sol (`GroundVelocity`, sauf saut demande), puis deplacement de `velocity * elapsedTime` (sa composante up est exclue si `IsVerticalOwnedExternally`), chacun par `MoveWithCollisions`.
6. `MoveWithCollisions` : etage champ/sonde (voir plus bas), puis jusqu'a 3 iterations de sweep de forme (`MaxSweepIterations`) : pas de hit, on avance ; hit, tentative de step offset (`TryStepMove`, si `StepHeight > 0` et au sol), sinon avance jusqu'au hit moins `SkinWidth` et projection du reste sur le plan de collision (slide).
7. La vitesse devient le deplacement applique divise par `elapsedTime`, puis `UpdateGround` resout le sol (sweep court vers le bas de `GroundSnapDistance`, limite `MaxSlopeAngle`, snap au sol ; ou echantillon du champ), publie `GroundInfo`, `MovementState` et les evenements.

La forme de sweep d'une capsule est la capsule retrecie de `SkinWidth` (rayon `Radius - SkinWidth`, longueur de cylindre `Height - 2 * Radius`, planchers a `0.001`) ; celle d'une boite est la boite de la fixture retrecie de `SkinWidth` par face. Les sweeps passent par `IPhysicsWorld.ShapeSweep` avec le masque de canaux du profil, `HitTriggers` et le collision component du personnage en exclusion. `IPhysicsWorld` expose aussi `ShapeSweepPenetrating` (multi-hit), `WorldRayCast` et `NearBodyWorldRayCast` ; le controller n'utilise que `ShapeSweep`.

## Champ de collision (`World.CollisionField`)

Quand `World.CollisionField` (`ICollisionField`, non serialise) est installe, il remplace le sweep de snap dans `UpdateGround` et filtre le deplacement horizontal : la base `(up, h1, h2)` vient de la politique d'espace de simulation, et le pied et la demi-etendue horizontale sont resolus depuis la fixture (`ResolveFootprint`, Box ou Capsule). Contrat consommateur : [collision-2d-3d-architecture.md](collision-2d-3d-architecture.md).

Un axe est bloque quand un coin de l'empreinte, a la position candidate, n'a pas de sol, un sol non marchable ou un sol plus haut que pied + `StepHeight`. Les axes sont resolus l'un apres l'autre (h1 puis h2).

**Contact sur le champ (ADR-0045).** Un pas bloque sur un axe avance jusqu'au contact (bisection sur la position de la racine, `ContactBisectionIterations` = 24, sans marge sur la grille) au lieu d'etre rejete en entier, pour `Move` comme pour les deux deplacements de `Update`. Le contact est exact a un ULP pres (ou a 1e-3 px pres, seuil du balayage rigide). `H1Curtailed`/`H2Curtailed` disent « pas raccourci sur cet axe » meme quand le deplacement restant n'est pas nul, et la vitesse de `Update` garde la valeur partielle a l'image du contact. Pas de glissement le long des murs quand un seul coin touche. Ces indicateurs ne sont fiables que sur le chemin champ/sonde : ils valent `false` quand ni champ ni sonde ne sont installes (le chemin sweep seul signale `SweepHit`).

**Obstacles dynamiques (ADR-0047).** Un jeu peut installer sur `World.MovementObstacleProbe` une sonde `IMovementObstacleProbe` (`CasaEngine.Framework.Physics`) : `TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)` rend vrai quand un obstacle bloque la racine candidate (`obstacle` est non null exactement dans ce cas). La regle de ce qui est un obstacle appartient au jeu, le moteur n'a pas de registre. Contrat : O(nombre d'obstacles), sans allocation, appelable plusieurs fois par entite et par image, ne modifie rien, ne leve pas d'exception a chaque image ; elle n'est consultee que dans l'etage champ, pour un axe non nul, et ne rend jamais le mobile lui-meme. Dans cet etage, chaque essai (pas entier, pre-sonde d'un ULP, bisection, controle final) interroge d'abord la sonde avec la racine candidate, puis le champ s'il est installe : sans champ, seule la sonde bloque ; sans sonde, le comportement est identique au bit pres. Le contact est exact, par la meme bisection, et l'avance reste par axe (h1 puis h2), sans glissement le long d'un obstacle. `CharacterControllerContactReport.H1Obstacle`/`H2Obstacle` donnent, par axe, l'obstacle du dernier essai bloque (le plus proche du contact) ; ils valent null quand l'axe n'est pas raccourci ou quand le champ a bloque en dernier, et sont effaces avec la moitie deplacement du rapport. Dans `Update`, qui resout deux deplacements (herite du sol, puis vitesse), l'obstacle d'un axe est celui de l'appel de vitesse s'il a raccourci cet axe, sinon celui de l'appel du sol. Cout par axe non nul : 1 appel de sonde quand l'axe est libre, 2 quand le mobile pousse un contact deja etabli, 26 a 30 (27 mesures) au seul tick ou le contact s'etablit. Trace : sous `DisplayPhysics`, la vue de debogage physique appelle `DrawDebug` de la sonde (coordonnees de l'espace de simulation du monde), et `PhysicsDebugDrawerExtensions.DrawAabb` dessine une boite.

Limites de la sonde : elle ne filtre que l'etage champ (le balayage rigide et la marche d'escalier qui suivent ne la consultent pas) ; seul le point d'arrivee de chaque essai est teste, donc un obstacle plus fin que le pas peut etre traverse ; un mobile qui chevauche un obstacle ne sort que par un pas qui quitte tout le chevauchement ; chaque mobile voit les obstacles dans leur etat au moment de son propre appel, donc le resultat suit l'ordre deterministe dans lequel les mobiles bougent (et, sous un pas fixe, chaque sous-pas voit l'etat de son moment).

## Composants compagnons

Tous sous `CasaEngine/Framework/Scene/Entities/Components/` sauf indication. Les bridges animation et root motion et le driver MoveTo sont `IWorldSystemDrivenComponent` (updates par `CharacterMotionSystem`), pas le bridge ragdoll :

- `CharacterControllerAnimationBridgeComponent` : traduit l'etat du controller en `CharacterControllerLocomotionAnimationData` pour l'animation. Le moteur n'a pas d'`AnimatorComponent` ni d'API `SetFloat` / `SetBool` : un bridge ou le jeu traduit ces donnees vers `SkinnedMeshComponent` / `AnimationController`.
- `CharacterControllerRootMotionBridgeComponent` : un delta root motion (`SkinnedMeshComponent.ConsumeRootMotionDelta()`, `RootMotionMode`) ne s'applique pas directement au transform : il passe par `Move`, donc par le meme solveur de collision que le mouvement gameplay.
- `CharacterControllerRagdollBridgeComponent` : transition ragdoll (`RegisterRagdollBody`, `IsRagdollActive` ; sauve l'etat du controller a l'entree, `SyncRootFromReferenceBodyOnExit` et `RestoreVelocityFromReferenceBodyOnExit` regissent la sortie).
- `CharacterControllerMoveToDriverComponent` : driver de deplacement vers un point.
- `CharacterControllerNavigationDriverComponent` et `CharacterControllerSteeringBridgeComponent` (`CasaEngine/Framework/AI/Navigation/`) : pilotent le controller depuis `NavigationAgentComponent` et le steering.

## Possession et cutscenes

`Controller.Possess(entity)` capture le `ControlMode` du composant et applique `Player` (`PlayerController`) ou `AI` (`AIController`), puis restaure le mode capture a `UnPossess` : voir [gameplay-possession.md](gameplay-possession.md). Une cutscene prend l'autorite (`Cutscene`), envoie des intentions ou teleporte le personnage par l'API publique, puis rend l'autorite. `CutsceneActionCoroutineFactory` fournit les actions MoveTo (resolu par le service de motion et le `CharacterControllerComponent`) et NavigateTo (resolu par `NavigationAgentComponent` et `CharacterControllerNavigationDriverComponent`).

## Limites

- Pas de depenetration initiale dediee au controller : un mobile qui demarre deja en collision n'est pas recupere (`ShapeSweepPenetrating` existe sur `IPhysicsWorld` mais le controller ne l'utilise pas).
- Plateformes mobiles : seule la vitesse lineaire du sol est heritee ; rotation et attache ne sont pas suivies.
- Pas de rendu debug specifique au controller : les donnees sont exposees (`DebugSnapshot`, `LastContact`) pour l'inspecteur, les tests ou un futur overlay. `PhysicsDebugViewRendererComponent` dessine la physique du backend Bepu et la sonde d'obstacles, pas le controller.
- Les tests du solveur utilisent un `IPhysicsWorld` controle pour verifier les cas sol, mur et pente (`CasaEngine.Tests/Physics/CharacterController*Tests.cs`) ; les tests physiques natifs couvrent separement les sweeps convexes publics.
- Contrainte moteur : pas de LINQ, pas de closures et pas d'allocations evitables dans `Update` ou dans la resolution de mouvement.
