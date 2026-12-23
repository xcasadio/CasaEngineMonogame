# Revue du système S06 — déplacement du personnage

- Date : 2026-12-23
- Commit lu : `11e365b9c`
- Objet : audit de revue du système S06, déplacement du personnage, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.11). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S06 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Frontière retenue avec S02 et S05 :
- **S06** : `CasaEngine/Framework/Scene/CharacterMotion/` et les composants `CharacterController*` de `Scene/Entities/Components/`, partiels `CharacterControllerComponent.WalkMesh.cs` et `.Regions.cs` compris. Le mode « heading » sur maillage de marche est écrit dans le contrôleur (`CharacterControllerComponent.WalkMesh.cs`). Il appartient donc à S06.
- **S02** : `Scene/Solids/`, `Scene/Regions/`, `Scene/WalkMeshes/`. La fiche S02 les nomme (`retrodoc-audit-systems.md:94`). Je les ai lus parce que le contrôleur les appelle à chaque pas : `SolidRegistry` en entier (il est sur le chemin du test en échec), `GroundRegionSystem` en entier, `SegmentTriggerSystem` en partie. Voir aussi la section 5.
- **S05** : le champ de triangles et son localisateur (`CasaEngine/Engine/Physics/TriangleMeshCollisionField*.cs`, `TriangleMeshLocator.cs`, `CollisionTriangleMesh.cs`), ainsi que `SolidCylinderComponent`, que la fiche S05 nomme (`retrodoc-audit-systems.md:192`). Je ne les audite pas. Je n'en ai lu que ce que le test en échec exerce.

**Lu en entier :**
- `CasaEngine/Framework/Scene/CharacterMotion/` : `CharacterMotionSystem.cs` (676 lignes), `JumpMove.cs` (71), `LadderMove.cs` (118), `CharacterExternalMove.cs` (61), `CharacterMotionCommand.cs` (40), `CharacterMotionAuthority.cs` (9), `ICharacterMotionService.cs` (14), `ICharacterMotionHandle.cs` (13), `CharacterMoveToOptions.cs` (52).
- `CasaEngine/Framework/Scene/Entities/Components/` : `CharacterControllerComponent.cs` (1958), `CharacterControllerComponent.WalkMesh.cs` (651), `CharacterControllerComponent.Regions.cs` (17, lignes 13-16 relues), `CharacterControllerSettings.cs` (368), `CharacterControllerContactReport.cs` (219), `CharacterControllerGroundInfo.cs` (23), `CharacterControllerLocomotionAnimationData.cs` (131), `CharacterControllerStateSnapshot.cs` (128), `CharacterControllerAnimationBridgeComponent.cs` (62), `CharacterControllerRootMotionBridgeComponent.cs` (112), `CharacterControllerRagdollBridgeComponent.cs` (170), `CharacterControllerMoveToDriverComponent.cs` (190), `SolidCylinderComponent.cs` (143, S05).
- `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs` (383, S02), `CasaEngine/Framework/Scene/Regions/GroundRegionSystem.cs` (326, S02).
- Preuves d'usage (non auditées) : `CasaEngine.Tests/Physics/CharacterControllerSolidTests.cs` lignes 1-80 et 429-589, `CasaEngine.Tests/AllocationWindow.cs` (27).

**Lu en partie :**
- `CasaEngine/Engine/Physics/TriangleMeshLocator.cs:40-176` (`TryWalk`, `EdgeSide`, `CheckTriangle`, S05).
- `CasaEngine/Framework/Scene/Entities/Entity.cs:945-986` (`GetComponent<T>`) ; `SceneComponent.cs:31` ; `EntityComponent.cs:293-296` (`Update` vide).
- `CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs` : recherche par mots-clés des lignes 61, 70 et 235-357 (structure d'`Evaluate`) ; le corps n'a pas été relu ligne à ligne.
- `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:733-783` (`SaveCharacterControllerComponent`).
- Noms seuls : `CharacterControlMode.cs`, `MoveIntentSource.cs`, `CharacterFieldMoveMode.cs` (énumérations relues), `CharacterControllerDebugSnapshot.cs` et `CharacterControllerInputSnapshot.cs` (déclarations seulement : `readonly struct` et `readonly record struct`).
- ADR-0045, 0047, 0168, 0256, 0257, 0268, 0269, 0283 : en-têtes et recherche par mots-clés (`alundra`, `original`, `binary`, `per frame`). ADR-0268 lignes 1-14 lues.
- `git show --stat 075886f54` (message du commit qui introduit `AllocationWindow`).

**Non lu :** `CharacterControllerNavigationDriverComponent` et `CharacterControllerSteeringBridgeComponent` (dans S25 d'après la fiche) ; `GroundRegion.cs`, `GroundRegionEvent.cs`, `SegmentEvent.cs` (S02) ; le reste de `Engine/Physics/` (S05).

## 1. Défauts de code

### D1 — `Move` ignore le mode « heading » et laisse le triangle courant périmé
- Gravité : question
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:482-515`, comparé à `CharacterControllerComponent.WalkMesh.cs:303-408`
- Symbole : `CharacterControllerComponent.Move`, et son appelant `CharacterControllerRootMotionBridgeComponent.ApplyRootMotionDelta`
- Preuve :
  - `Update` se branche sur le mode heading : `var headingField = ResolveHeadingField(); if (headingField != null) { UpdateOnWalkMesh(...); return; }` (lignes 245-250) ;
  - `Move` ne fait pas ce test : il appelle directement `MoveWithCollisions(rootComponent, requestedDisplacement, ...)` (ligne 507) ;
  - `_currentTriangleId` n'est écrit que par les chemins du maillage de marche (`WalkMesh.cs:155, 165, 257, 265-278, 315, 366`).
- Faits :
  - Sans `CollisionComponent` ni monde physique, `MoveWithCollisions` ajoute le déplacement tel quel (`rootComponent.Position += requestedDisplacement;`, ligne 1115).
  - Après un `Move` en mode heading, la racine a donc bougé sans que le triangle courant change.
  - Le pas suivant marche avec `locator.TryWalk(_currentTriangleId, start, ...)` (`WalkMesh.cs:518, 603`), depuis un point qui n'est peut-être plus dans ce triangle.
  - Le pont de root motion appelle `_controller.Move(rootMotionDelta.Translation)` (`CharacterControllerRootMotionBridgeComponent.cs:88`).
- Hypothèses :
  - `TryWalk` suppose que `fromPoint` est dans `fromTriangle` (doc, `TriangleMeshLocator.cs:74-78`). Partir d'un point hors du triangle donnerait des murs ou un triangle d'arrivée faux.
  - L'auteur doit dire si `Move` est censé être pris en charge en mode heading. Aucun ADR lu ne le dit.

### D2 — Plan horizontal figé à X/Z (Y vers le haut) dans trois endroits
- Gravité : mineur (même défaut que celui qu'ADR-0268 a corrigé pour `MoveTo`)
- Fichiers :
  - `CharacterControllerMoveToDriverComponent.cs:141` ;
  - `CharacterControllerComponent.cs:445` ;
  - `CharacterControllerLocomotionAnimationData.cs:89, 128`.
- Symboles : `CharacterControllerMoveToDriverComponent.TryBuildMotionCommand`, `CharacterControllerComponent.RequestDash`, `CharacterControllerLocomotionAnimationData.From` et `ResolveMoveDirection`
- Preuve :
  - `var planarDelta = new Vector2(toDestination.X, -toDestination.Z);` (pilote) ;
  - `direction = new Vector2(Velocity.X, -Velocity.Z);` (dash) ;
  - `var horizontalVelocity = new Vector3(snapshot.Velocity.X, 0f, snapshot.Velocity.Z);` et `new Vector3(moveIntent.X, 0f, -moveIntent.Y)` (animation) ;
  - à comparer avec `CharacterMoveToRequest.TryBuildCommand`, qui prend les axes du contrôleur : `_controller.GetMotionAxes(out _, out Vector3 horizontal1, out Vector3 horizontal2);` (`CharacterMotionSystem.cs:618`) ;
  - ADR-0268:13 : « `MoveTo` froze the horizontal plane to X and Z (Y up) ».
- Faits :
  - Le contrôleur résout son axe haut par `ResolveUp()` (ligne 768), et par le champ en mode heading (`WalkMesh.cs:224`).
  - Dans un monde Z vers le haut, les trois calculs mêlent l'axe vertical et ignorent l'axe Y horizontal.
  - `rg` hors tests : `CharacterControllerMoveToDriverComponent` n'a aucun utilisateur hors de `CharacterMotionSystem`. `CharacterControllerAnimationBridgeComponent` et `LocomotionAnimationData` n'en ont aucun hors du moteur. `RequestDash` n'a qu'un appelant, `ApplyInputSnapshot` (ligne 590).
- Hypothèses : un jeu hors du dépôt qui utilise ces types dans un monde Z vers le haut obtient une vitesse d'animation et une direction fausses.

### D3 — Deux déplacements qui se chevauchent rendent un mauvais mode de contrôle
- Gravité : mineur
- Fichiers : `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs:557-567, 656-675` ; `CharacterControllerMoveToDriverComponent.cs:92-95, 168-185`
- Symboles : `CharacterMoveToRequest.Begin` et `Complete` ; `CharacterControllerMoveToDriverComponent.MoveTo` et `Complete`
- Preuve :
  - `_previousControlMode = _controller.ControlMode; ... _controller.SetControlMode(_options.ControlMode);` (`Begin`) ;
  - `_controller.SetControlMode(_previousControlMode);` (`Complete`) ;
  - dans le pilote, `MoveTo` réécrit `_previousControlMode = _controller.ControlMode;` sans tester `IsMoving`.
- Faits :
  - Deux requêtes A puis B sur le même contrôleur : A mémorise `Player`, B mémorise `Cutscene`. A finit et rend `Player`. B réimpose `Cutscene` à chaque pas (`CharacterMotionCommand.Apply`, ligne 36), puis rend `Cutscene` à sa fin. Le mode final est `Cutscene` et non `Player`.
  - Même chose quand on appelle deux fois `CharacterControllerMoveToDriverComponent.MoveTo` pendant un déplacement.
- Hypothèses : dans le moteur, seul `Disabled` change le comportement du contrôleur (`rg` sur `ControlMode == CharacterControlMode.` ne trouve que `Disabled`). L'effet visible dépend donc des jeux qui lisent `ControlMode`.

### D4 — La contre-vérification d'`AdvanceBlockedAxisToContact` peut rendre une avance non validée
- Gravité : mineur
- Fichier : `CharacterControllerComponent.cs:1421-1437`
- Symbole : `CharacterControllerComponent.AdvanceBlockedAxisToContact`
- Preuve : la boucle `for (var i = 0; i < ContactRecheckStepBacks; i++) { ... if (!IsCandidateBlocked(...)) return advance; ... advance = ... BitDecrement(advance) ... }` se termine par `return advance;`.
- Faits :
  - Si les quatre reculs d'un ULP restent bloqués, la valeur rendue est la dernière décrémentée, qui n'a jamais été testée.
  - La doc (lignes 1360-1362) affirme : « The returned amount is exactly the tested one ».
- Hypothèses : le cas exige un montage dont la fixture ne suit pas exactement la racine (commentaire, lignes 1421-1422). Le personnage pourrait alors finir dans un appui bloqué.

### D5 — `FixedTimeStep` et `MaxStepsPerFrame` ne sont pas validés
- Gravité : mineur (AGENTS.md §9.10, « échouer tôt sur un usage développeur invalide »)
- Fichier : `CharacterMotionSystem.cs:49, 59, 179-204`
- Symboles : `CharacterMotionSystem.FixedTimeStep`, `MaxStepsPerFrame`, `Update`
- Preuve : propriétés auto `{ get; set; }`, puis `while (_fixedStepAccumulator >= FixedTimeStep && stepsThisFrame < MaxStepsPerFrame)` et `if (stepsThisFrame >= MaxStepsPerFrame) { _fixedStepAccumulator = 0f; }`.
- Faits :
  - Avec `MaxStepsPerFrame <= 0` et `FixedTimeStep > 0`, aucun pas ne tourne et l'accumulateur est remis à zéro à chaque frame. Les personnages ne bougent plus, sans erreur.
  - Avec `FixedTimeStep = NaN`, `FixedTimeStep <= 0f` est faux et la comparaison du `while` aussi. Aucun pas ne tourne, sans erreur.
- Hypothèses : aucune.

### D6 — Des enums lues sous forme de nombre ne sont pas validées
- Gravité : mineur (AGENTS.md §9.7, « valider les données au chargement »)
- Fichiers : `CharacterControllerSettings.cs:233-235` ; `CharacterControllerStateSnapshot.cs:89-93`
- Symboles : `CharacterControllerSettings.Load` (`slope_mode`), `CharacterControllerStateSnapshot.ReadEnum`
- Preuve :
  - `Enum.Parse<WalkMeshSlopeMode>(slopeMode, ignoreCase: true)` ;
  - `Enum.Parse<T>(token.Value<string>()!, ignoreCase: true)` ;
  - à comparer avec `field_move_mode`, qui refuse un nombre et une valeur non définie : `!Enum.IsDefined(mode) || int.TryParse(value, out _)` (ligne 347).
- Faits :
  - `Enum.Parse` accepte une chaîne numérique et rend une valeur non définie.
  - Pour `SlopeMode`, une telle valeur tombe dans le `default` de `TryWalkStep` (`WalkMesh.cs:484-487`) : sans pente, sans message.
  - `Validate` ne contrôle pas `SlopeMode` (lignes 251-336).
- Hypothèses : aucune.

### D7 — En mode heading, la vitesse baisse sans délai : `Deceleration` n'est pas utilisée
- Gravité : question
- Fichier : `CharacterControllerComponent.WalkMesh.cs:358-360, 642-650`
- Symbole : `MoveTowardsScalar`
- Preuve : `if (target - current <= maxDelta) { return target; }` ; appel `MoveTowardsScalar(horizontalSpeed, _moveIntent.Length() * _settings.MaxHorizontalSpeed, _settings.Acceleration * elapsedTime)`.
- Faits :
  - Une cible plus basse que la vitesse actuelle est atteinte tout de suite.
  - `Deceleration` n'est lue que par le chemin footprint (`CharacterControllerComponent.cs:821`).
  - La doc du partiel ne parle que de l'accélération : « reached at Acceleration » (`WalkMesh.cs:30`).
- Hypothèses : le choix peut être voulu (voir H2). C'est à l'auteur de trancher.

### D8 — `ICharacterMotionService` n'expose pas la surcharge `MoveTo(Entity, Entity, ...)`
- Gravité : mineur
- Fichier : `ICharacterMotionService.cs:7`, comparé à `CharacterMotionSystem.cs:108`
- Symbole : `ICharacterMotionService.MoveTo`
- Preuve : l'interface déclare seulement `MoveTo(Entity entity, Vector3 destination, ...)`. Le système ajoute `public ICharacterMotionHandle MoveTo(Entity entity, Entity target, ...)`.
- Faits : on ne peut pas demander un suivi de cible par l'interface.
- Hypothèses : aucune.

### Test en échec de la référence

Référence : `docs/audits/retrodoc-audit.md:48` : « `Expected: 0`, `Actual: 240`, à `CasaEngine.Tests\Physics\CharacterControllerSolidTests.cs:line 533` ».

**Ce que le test mesure.** `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` (`CharacterControllerSolidTests.cs:507-535`) :
- il monte un contrôleur en `HeadingDeflect` sur un rectangle Z vers le haut, avec un rayon de 1 et un pas de 0,5 s (lignes 34-55) ;
- il règle `RaisesPushOnContact = true` et `ObstacleContactStops = true` ;
- il installe une sonde de jeu `FixedProbe` dont l'obstacle est un `new Entity()` sans composant (lignes 511-515), et deux solides A et B (lignes 517-518) ;
- il abonne deux lambdas à `Pushed` (`a.Pushed += (_, _) => pushes++;`, lignes 519-520), avant la fenêtre de mesure ;
- il chauffe le chemin sur 10 `Update`, puis lit `var before = GC.GetAllocatedBytesForCurrentThread();` (ligne 527), fait 1000 `Update(Step)` et attend `0L` (ligne 533) et `pushes >= 2000`.

**Le chemin exercé, et ce que la lecture prouve.**
1. `CharacterControllerComponent.Update` (`CharacterControllerComponent.cs:212-250`) :
   - `base.Update` est vide (`EntityComponent.cs:293-296`) ;
   - `_lastContact.WithDisplacementReset()` construit une `readonly struct` (`CharacterControllerContactReport.cs:34, 166-171`) : pas d'allocation ;
   - `ResolveHeadingField()` fait un test de type (`WalkMesh.cs:108-109`) : pas d'allocation.
2. `UpdateOnWalkMesh` (`WalkMesh.cs:303-408`) :
   - `_settings.Validate()` ne fait que des comparaisons, et lève seulement en cas d'erreur (`CharacterControllerSettings.cs:251-336`) ; seul `Enum.IsDefined(FieldMoveMode)` (ligne 332) relève de la BCL (voir les hypothèses) ;
   - `_walkMeshObstacles.Clear()` vide une liste conservée (`new(8)`, `WalkMesh.cs:54`) ;
   - `ResolveHorizontalAxes` utilise `stackalloc int[2]` et rend un tuple de valeurs (`CharacterControllerComponent.cs:776-790`).
3. `TryWalkStep` (`WalkMesh.cs:448-574`) :
   - le premier passage touche un obstacle ; avec `ObstacleContactStops`, on sort par `break` (ligne 531) et le pas est refusé ;
   - `Owner.GetComponent<SolidCylinderComponent>()` (ligne 493) parcourt `List<SceneComponent>` et `List<EntityComponent>` par index, avec une fonction locale `static` sans capture (`Entity.cs:945-985`, `SceneComponent.cs:31`) : pas d'allocation.
4. `ProbeAt`, trois fois (`WalkMesh.cs:583-627`) :
   - `locator.TryWalk` ne fait que des boucles, des `ref readonly` et une `WalkResult` construite par valeur (`TriangleMeshLocator.cs:81-152`) ;
   - `gameProbe.TryFindObstacle(Owner, obstaclePosition, out ...)` passe le vecteur `in` à une interface, sans boxing (test, lignes 569-582) ;
   - `AddTouchedEntity` (`WalkMesh.cs:629-640`) et `SolidRegistry.Touches` (`SolidRegistry.cs:78-127`) ajoutent au plus 3 entités distinctes (l'obstacle de la sonde, A, B) dans une liste de capacité 8 : pas de réallocation.
5. `PlaceOnPlane` n'écrit la position que si elle change (`WalkMesh.cs:297-300`).
6. `_lastContact.WithDisplacement(..., _walkMeshObstacles)` (`WalkMesh.cs:391-396`) passe une `List<Entity>` comme `IReadOnlyList<Entity>`. C'est une conversion de référence, et le résultat est une struct.
7. `SetGroundInfo(new CharacterControllerGroundInfo(...), ...SurfaceTag)` (`WalkMesh.cs:402`, `CharacterControllerComponent.cs:744-760`) :
   - `CharacterControllerGroundInfo` est une `readonly struct` (`CharacterControllerGroundInfo.cs:5`) ;
   - `GroundChanged` et `Landed` n'ont pas d'abonné dans le test ;
   - `SurfaceTag` est lu par `ref readonly` (`CollisionTriangleMesh.cs:278`).
8. `RaisePushedOnTouchedSolids` (`WalkMesh.cs:436-442`) :
   - il appelle `GetComponent<SolidCylinderComponent>()` sur chaque entité touchée ;
   - l'entité de la sonde n'a ni racine ni composant (`FindSceneComponentRecursive(null)` rend `null`, `Entity.cs:949-952`) ;
   - `RaisePushed` fait `Pushed?.Invoke(this, pusher)` (`SolidCylinderComponent.cs:126-129`). Invoquer un délégué existant n'alloue pas, et les closures du test sont créées avant la fenêtre.

**Conclusion de la lecture.** Je n'ai trouvé, dans le code de ce chemin, aucune allocation qui se prouve. Je ne relève donc aucun défaut `D` au titre de §9.3 pour ce test.

**Fait sur la mesure.**
- La fenêtre du test lit le compteur brut (`GC.GetAllocatedBytesForCurrentThread()`, ligne 527), et non `AllocationWindow.Start()`.
- `AllocationWindow.cs:7-13` documente le phénomène : un GC d'arrière-plan peut annuler le contexte d'allocation du thread et ajouter jusqu'à environ 8 Ko qui n'ont jamais été alloués, « under the full suite's parallel load ».
- Le commit `075886f54` a fait passer neuf fenêtres sur `AllocationWindow.Start()`. Celle-ci n'en fait pas partie : `CharacterControllerSolidTests.cs:527` lit le compteur brut, alors que `CharacterControllerMovementObstacleTests.cs:376` utilise `AllocationWindow.Start()` (`rg`).
- Les plans du dépôt décrivent ce test comme instable : il échoue dans la suite complète et passe seul (par exemple `docs/tasks/origin-main-integration-4-tasks.md:262`, `docs/tasks/sequence-roles-events-tasks.md:218`).

**Hypothèses (la lecture ne tranche pas) :**
- Les 240 octets viendraient du phénomène que documente `AllocationWindow` (un GC d'arrière-plan pendant la fenêtre), et non du code du moteur. C'est cohérent avec l'instabilité observée, mais je ne l'ai pas prouvé : je n'ai lancé aucun test.
- Le générique `Enum.IsDefined<TEnum>` (`CharacterControllerSettings.cs:332`) est appelé à chaque pas. Son implémentation est dans la BCL de .NET 9, hors du dépôt. Je ne peux pas prouver qu'il n'alloue jamais après le premier appel.
- Des allocations du runtime pendant la boucle (recompilation par niveaux, OSR) ne se voient pas à la lecture.

## 2. Imitations du matériel PSX

Lien entre Alundra et la PSX : `docs/tasks/audio-modern-tasks.md:240` (« Bruitages et musiques d'Alundra joués par le module PSX »).

### 2.1 Établies

### P1 — Bord lointain de l'empreinte exclusif d'une unité, d'après la boîte de collision 16.16 du jeu d'origine
- Fichiers : `CharacterControllerComponent.cs:1009-1051`
- Symbole : `CharacterFootprint.GetCorners`
- Preuve :
  - lignes 1011-1013 : « (decompiled `EntityManager.SetEntityDimensions`, where `Width = (size << 16) - 1` in 16.16 fixed point) » ;
  - ligne 1015 : « at Alundra's real map coordinates ».
- Ce que la feature reproduit : la boîte `[Pos + Mod, Pos + Mod + size - 1/65536)` du moteur d'origine, traduite en float par `MathF.BitDecrement` sur le coin lointain (lignes 1034-1035).
- Systèmes qui en dépendent : S06, par le chemin footprint (`IsHorizontalMoveBlocked`, `TryProbeFieldMaxGroundHeight`), et S05 par les `ICollisionField`.
- Piste : la règle s'applique à tout contrôleur en mode footprint, pas seulement au portage.

### P2 — Recherche du contact par dichotomie, et entité testée avant la case du terrain
- Fichiers : `CharacterControllerComponent.cs:1352-1466`
- Symboles : `AdvanceBlockedAxisToContact`, `IsCandidateBlocked`
- Preuve :
  - ligne 1442 : « as the original game tests an entity before the terrain cell » ;
  - ADR-0045:21 : « The original Alundra (`ComputeXYPosition`, `0x80037730` of the binary) halves the whole force » ;
  - ADR-0047:19 : « The original Alundra tests an entity obstacle before the terrain cell ».
- Ce que la feature reproduit : l'ordre « entité puis case », et l'avance jusqu'au contact d'un pas bloqué (simplification de la dichotomie d'origine, ADR-0045:17).
- Systèmes qui en dépendent : S06, et les jeux qui installent `World.MovementObstacleProbe`.
- Piste : voir D4 pour la contre-vérification finale.

### P3 — Mouvement vertical piloté de l'extérieur, au tick (ForceZ, opcode « Fly »)
- Fichiers : `CharacterControllerComponent.cs:104-116, 517-568, 1561-1572`
- Symboles : `IsVerticalOwnedExternally`, `SetVerticalVelocity`, `SetExternalVerticalDisplacement`
- Preuve :
  - lignes 112-114 : « an Alundra NPC driven by its own tick-quantized `ForceZ` » ;
  - ligne 524 : « Alundra opcode 0x1B "Fly" » ;
  - ligne 560 : « port target for Alundra's tick-quantized `ForceZ` ».
- Ce que la feature reproduit : un déplacement vertical déclaré par tick de logique et gardé entre les frames (« LATCHED », ligne 550), sans la gravité du moteur.
- Systèmes qui en dépendent : S06 ; scripts de PNJ du portage (hors dépôt).
- Piste : la valeur verrouillée est consommée par chaque `Update` de rendu jusqu'au prochain appel (ligne 551). C'est un modèle au tick, et non au temps écoulé.

### P4 — Pas fixe du système de mouvement calqué sur l'horloge de logique du portage
- Fichiers : `CharacterMotionSystem.cs:39-69, 171-205`
- Symboles : `FixedTimeStep`, `MaxStepsPerFrame`, `Update`
- Preuve :
  - ligne 57 : « the same spiral-of-death guard as `AlundraLogicClock.TicksThisFrame` in the parent repository » ;
  - ligne 188 : « the same accumulate/carry shape as AlundraLogicClock.TicksThisFrame ».
- Ce que la feature reproduit : l'accumulation et le report des ticks de logique, avec un plafond par frame.
- Systèmes qui en dépendent : S06 (contrôleurs, ponts, pilotes), S02 (segments et régions évalués à chaque pas, lignes 255-256), S25 (navigation).
- Piste : le temps écoulé est respecté (accumulateur). L'imitation porte sur la forme de l'horloge, pas sur un avancement par frame. Voir D5.

### P5 — Polarité du masque de marchabilité
- Fichiers : `CharacterControllerSettings.cs:108-113`
- Symbole : `WalkabilityMask`
- Preuve : « Default 0 blocks nothing, matching the Alundra field's polarity where a class bit set in the mask is what makes a cell non-walkable ».
- Ce que la feature reproduit : la convention des bits de classe du champ d'Alundra.
- Systèmes qui en dépendent : S05 (`ICollisionField.TrySampleGround`), S06.
- Piste : aucune.

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — `JumpMove` avance d'un pas par appel, et non avec le temps écoulé
- Fichiers : `CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs:56-70`
- Symbole : `JumpMove.Step`
- Preuve : `StepsDone++;` puis `var t = StepsDone / (float)StepCount;`. Le paramètre `elapsedTime` n'est pas utilisé.
- Ce que la feature reproduit : un saut d'un nombre fixe de pas (doc, lignes 8-12 : « in exactly StepCount steps of the controller »).
- Pourquoi c'est un soupçon : aucune source lue ne nomme la PSX ni le portage pour ce type. En mode variable (`FixedTimeStep` 0, la valeur par défaut, `CharacterMotionSystem.cs:179-183`), un pas est une frame, ce qui va contre la règle du dépôt : tout avance avec le temps écoulé.
- Systèmes qui en dépendent : S06.
- Piste : demander si `JumpMove` vient d'un saut au tick du jeu d'origine.

### H2 — Mode « heading » : sondes à ±45°, déviation de 11,25°, 16 passes, sans décélération
- Fichiers : `CharacterControllerSettings.cs:138-147`, `CharacterControllerComponent.WalkMesh.cs:448-574, 642-650`
- Symboles : `ProbeAngle`, `DeflectStep`, `MaxPasses`, `TryWalkStep`, `MoveTowardsScalar`
- Preuve : `ProbeAngle = MathF.PI / 4f`, `DeflectStep = MathF.PI / 16f`, `MaxPasses = 16`.
- Ce que la feature reproduit : un algorithme de marche sur triangles par cap dévié par pas fixes d'angle.
- Pourquoi c'est un soupçon : ADR-0268 et ADR-0283 ne nomment ni la PSX ni le portage (recherche par mots-clés). Le style (constantes angulaires en puissances de deux, passes bornées, refus au premier contact) ressemble à un portage, mais ce n'est pas établi.
- Systèmes qui en dépendent : S06, S02 (segments), `WalkMeshSample`.
- Piste : demander l'origine de l'algorithme et de D7.

### H3 — `MinMoveDistance` réglable à 0 pour un corps qui avance d'une unité de virgule fixe
- Fichiers : `CharacterControllerSettings.cs:118-124`
- Symbole : `MinMoveDistance`
- Preuve : « a script-driven body stepping by one fixed-point unit ».
- Ce que la feature reproduit : l'application d'un pas de déplacement d'une seule unité de virgule fixe.
- Pourquoi c'est un soupçon : le commentaire ne nomme ni la PSX ni le jeu. Le lien avec P1 (16.16) et P3 (scripts de PNJ) le rend probable.
- Systèmes qui en dépendent : S06.
- Piste : à confirmer par l'auteur.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux implémentations du « déplacement vers un point »
- Fichiers et symboles : A = `CharacterMotionSystem.CharacterMoveToRequest` ; B = `CharacterControllerMoveToDriverComponent`.
- Preuve : `CharacterMotionSystem.cs:557-675` contre `CharacterControllerMoveToDriverComponent.cs:58-185`. Les deux :
  - mémorisent et rendent `_previousControlMode` / `_hasPreviousControlMode` ;
  - cumulent `_elapsedSeconds` contre `TimeoutSeconds` ;
  - comparent la distance au carré à `Math.Max(StoppingDistance, CompletionEpsilon)`, avec la même constante `CompletionEpsilon = 0.0001f` ;
  - normalisent l'intention au-delà de 1 ;
  - émettent `CharacterMotionAuthority.Cutscene` ;
  - appellent `Stop()` puis `SetControlMode` à la fin.
- Divergence : A prend les axes du contrôleur (`GetMotionAxes`, ligne 618), B les fige à X/Z (D2). A sait suivre une entité, utiliser `ArrivalRadius` et sauter sur le maillage ; B ne le sait pas.
- Qui appelle A : `CharacterMotionSystem.MoveTo` (lignes 85-131), par l'interface `ICharacterMotionService` (les cutscenes passent `CharacterControlMode.Cutscene`, `CutsceneActionCoroutineFactory.cs:1278`). Qui appelle B : `CharacterMotionSystem.UpdateLegacyMoveToDrivers` (lignes 337-346) seulement. Aucun autre utilisateur hors tests (`rg`).
- Systèmes qui en dépendent : S06, S22 (cutscenes).
- Piste : B est nommé « legacy » par le système (`_legacyMoveToDrivers`, ligne 22) et caché à l'éditeur (`[Browsable(false)]`, ligne 8). C'est un reste candidat au retrait, à confirmer par l'auteur.

### 3.2 Candidats

### C1 — Évaluation par contrôleur des régions et des segments, de même forme
- Fichiers et symboles : A = `GroundRegionSystem.Evaluate` / `EvaluateController` ; B = `SegmentTriggerSystem.Evaluate` / `EvaluateController`.
- Preuve :
  - `GroundRegionSystem.cs:22, 188-279` : `_pendingEvents` de capacité 16, double liste `GroundRegionMemberships` / `GroundRegionMembershipsNext`, fusion par ordre, puis `EventRaised?.Invoke` après le calcul ;
  - `SegmentTriggerSystem.cs:61, 70, 235-258, 275-276` : `_pendingEvents` de capacité 16, `SegmentTouches` / `SegmentTouchesNext`, même diffusion différée.
- Ce qu'ils font en commun : un état d'appartenance par contrôleur en double tampon, et des événements calculés puis diffusés.
- Qui appelle A et B : `CharacterMotionSystem.RunStep` (lignes 255-256), dans cet ordre.
- Systèmes qui en dépendent : S02, S06.
- Piste : le corps de B n'a pas été relu ligne à ligne. Les règles diffèrent (types d'événements). C'est un doublon de forme, pas forcément de code.

## 4. Réponses aux points de la fiche S06

1. Type `CharacterMotionSystem` (« nom seul ») : lu en entier. Il implémente `IWorldSystem, ICharacterMotionService` (ligne 11). Il orchestre les pilotes, arbitre les commandes par autorité (`Submit`, lignes 290-299), met à jour les contrôleurs, puis évalue les segments et les régions. Voir P4, D3, D5.
2. `ICharacterMotionService` : lu, quatre membres. Voir D8.
3. `JumpMove` : lu. Voir H1.
4. `LadderMove` : lu. Il avance avec `Speed * elapsedTime` (ligne 97), donc avec le temps écoulé. Aucun défaut relevé.
5. `CharacterMotionCommand` (struct) : lu. `Apply` impose le mode de contrôle puis l'intention avec la source `Other` (lignes 32-40).
6. `CharacterControllerComponent` (ligne 13) : lu en entier, avec ses partiels. Voir D1, D2, D4, D7, P1-P3.
7. `CharacterControllerAnimationBridgeComponent` : lu. Voir D2 (par `LocomotionAnimationData`).
8. `CharacterControllerMoveToDriverComponent` : lu. Voir D2, D3, X1.
9. `CharacterControllerRagdollBridgeComponent` : lu. Il n'est pas piloté par le système (pas de `IWorldSystemDrivenComponent`, ligne 7) : ce sont des appels explicites. Aucun défaut relevé.
10. `CharacterControllerRootMotionBridgeComponent` : lu. Voir D1 (il appelle `Move`).
11. Composants de navigation et de pilotage : laissés à S25, non lus.
12. Outil d'éditeur : aucun outil dédié. Seule la sauvegarde `EditorEntityJsonSerializer.SaveCharacterControllerComponent` (lignes 740-783) écrit les mêmes clés que `CharacterControllerSettings.Load`. Recherche `rg` dans `CasaEngine.Editor` et `CasaEngine.EditorServices`.
13. « Fonctionnalité partielle : rien » : nuancé par D1 (`Move` non pris en charge en mode heading).
14. Mention `CharacterControllerComponent.cs:1011` : confirmée, P1. « EntityManager » désigne le code décompilé d'Alundra : la ligne 1015 nomme Alundra dans le même commentaire, et ADR-0045:21 cite le binaire d'Alundra. Le fichier source de la décompilation reste hors du dépôt.
15. Mention `CharacterControllerSettings.cs:121` : rangée en hypothèse (H3), car le commentaire ne nomme ni la PSX ni le jeu. Le compte de E10, « 2 lignes `decomp` » dans ce fichier, ne se retrouve pas : `rg -i decomp` sur ce fichier ne rend rien, et la seule mention du portage est « Alundra », ligne 110 (P5).
16. Soupçons d'imitation : la fiche n'en relevait aucun. Trois sont ajoutés (H1-H3), et quatre mentions établies de plus (P2-P5).
17. Doublon candidat `CharacterControllerComponent` / `CharacterMotionSystem` : écarté. Le système ne calcule aucun déplacement. Il appelle `_controllers[index].Update(elapsedTime)` (lignes 386-392) après avoir appliqué les commandes. Le contrôleur résout le déplacement. Les rôles sont complémentaires. Le vrai doublon est X1.
18. Limite « se recouvrent-ils réellement ? » : levée par la réponse 17.
19. Tests `CasaEngine.Tests/CharacterMotion/` (6 fichiers) : relevés par `fd`, non audités. Les fenêtres d'allocation de `ExternalMoveTests.cs:408`, `CharacterMotionWalkMeshTests.cs:137`, `GroundRegionEventTests.cs:399` et `SegmentTriggerTests.cs:458` lisent aussi le compteur brut (`rg`).
20. Marqueurs : aucun `TODO`, `FIXME`, `HACK` ni `NotImplemented` dans le périmètre (`rg`).

## 5. Rattachements (P21)

- `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs` (fiche S02) irait mieux dans S06 : « It is consulted only by a character controller in walk mesh mode (ADR-0269) » (`SolidRegistry.cs:21-22`). Son seul consommateur dans le pas est `CharacterControllerComponent.ProbeAt` (`WalkMesh.cs:622`). `TryFindInteractionTarget` lit `CharacterControllerComponent.CurrentHeading` (ligne 163).
- `SolidCylinderComponent` (fiche S05) : même raison. Sa doc dit « consulted only by a `CharacterControllerComponent` in walk mesh mode » (`SolidCylinderComponent.cs:14-16`). Il ne touche aucun corps physique.
- `Scene/Regions/` et `Scene/WalkMeshes/` (fiche S02) : ils sont évalués par `CharacterMotionSystem.RunStep` (lignes 255-256) et gardent leur état sur le contrôleur (`CharacterControllerComponent.Regions.cs:13-16`, `WalkMesh.cs:187-190`). Ils seraient aussi à leur place dans S06. Je laisse la décision au coordinateur, puisque la fiche S02 les nomme.
- Le champ de triangles et son localisateur (`Engine/Physics/`) restent dans S05.

## 6. Limites de lecture

- Je n'ai lancé aucun test. Le test en échec est décrit à la lecture seulement, et l'origine des 240 octets reste une hypothèse.
- L'implémentation de `Enum.IsDefined<TEnum>` (.NET 9) est hors du dépôt.
- `SegmentTriggerSystem` n'est lu qu'en partie (recherche par mots-clés). `GroundRegion` et `GroundRegionEvent` ne sont pas lus.
- `TriangleMeshCollisionField` (`GetHeadingDirection`, `TrySampleGround`, `Locator`) et `CollisionTriangleMesh.GetHeight` ne sont pas relus en entier. Je me suis fié à leurs signatures (S05).
- Les ADR ne sont lus que par en-tête et par mots-clés. ADR-0025 n'est pas lu.
- Les appelants hors dépôt (dépôt parent, portage) ne sont pas visibles. Les remarques « aucun utilisateur » reposent sur `rg` dans le dépôt, sans Serena.

## 7. Décompte

- D : 8 (bloquants 0, majeurs 0, mineurs 6, questions 2)
- P : 5
- H : 3
- X : 1
- C : 1
- Défaut ajouté le 2026-12-23, partie 8 (D9) : 1 (1 mineur)
- Défaut ajouté le 2026-12-23, partie 8 (D10) : 1 (1 question)
- Défaut ajouté le 2026-12-23, partie 8 (D11) : 1 (1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.12), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `bb78b7d43`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D9 — `RequestJump` et `RequestDash` acceptés sans effet en mode heading
- Gravité : mineur (l'appel rend `true` pour un dash qui ne partira pas, et la demande reste armée)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs:416-461`
- Symbole : `CharacterControllerComponent.RequestJump`, `RequestDash`, `UpdateOnWalkMesh`
- Preuve :
  - `RequestDash` ne teste que `Disabled`, `DashSpeed`, `DashDurationSeconds`, `IsDashing` et le délai de recharge, puis exécute `_dashRequested = true; … return true;` (lignes 458-460) ;
  - `Update` passe au mode heading (lignes 245-250) avant `UpdateTimedState` et `TryStartDash` (lignes 256-257) ;
  - `UpdateOnWalkMesh` (`CharacterControllerComponent.WalkMesh.cs:303-408`) ne lit ni `_jumpRequested` ni `_dashRequested`.
- Faits :
  - en mode heading, un dash configuré est accepté (`true`) mais ne part jamais ;
  - `_jumpRequested`, `_jumpBufferRemainingSeconds` et `_dashRequested` restent armés : seuls `Stop`, `ConsumeJumpRequest`, `MarkJumpStarted` et `TryStartDash` les remettent à zéro, et aucun n'est appelé sur ce chemin.
- Hypothèses : si le contrôleur repasse ensuite par le chemin footprint (champ retiré, réglage changé), la demande armée serait consommée au premier pas, ce qui donnerait un saut ou un dash tardif. Non testé.

### D10 — Un contrôleur en mode heading qui ne trouve aucun triangle sous son pied reste figé, sans message
- Gravité : question (échec silencieux, contraire à AGENTS.md §9.10, mais l'état « pas encore de triangle » est prévu par la doc de `CurrentTriangleId`)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs:324-331`
- Symbole : `CharacterControllerComponent.UpdateOnWalkMesh`, `AcquireWalkMeshTriangle`
- Preuve : sonde `position + up * (AcquireProbeMargin - _settings.GroundOffset)` puis `TrySampleGround(probe, float.MaxValue, …)` (lignes 275-276). `FindGround` ne garde qu'un plan « nearest at or below the position » (`CollisionTriangleMesh.cs:219-222, 240`). Sans triangle : `Velocity = Vector3.Zero; … MovementState = CharacterMovementState.Falling; return;` (lignes 326-331), sans aucun journal.
- Faits : une racine posée plus bas que « plan + GroundOffset − 1e-3 » n'acquiert jamais de triangle. La recherche est refaite à chaque pas, et le personnage ne bouge plus : pas de gravité en mode heading, pas de message. Observé au rejeu : `ground_offset` passé seul à 1.4, image inchangée, aucune ligne « player is on triangle » (T-S06, étape 5). Le commentaire de `AcquireProbeMargin` (ligne 45) dit « Added above the root », alors que la marge est ajoutée au-dessus du pied, c'est-à-dire de la racine moins `GroundOffset`.
- Hypothèses : signaler cet état, ou chercher aussi au-dessus de la sonde, relève d'un choix de l'auteur.

### D11 — Le test `WalkMeshStep_WithSolidsAndPush_DoesNotAllocate` est intermittent
- Origine : relevé par la comparaison finale des builds et des tests (tâche 7.1), consigné sur décision de l'auteur du 2026-12-23.
- Gravité : mineur (test instable ; aucun effet établi à l'exécution)
- Fichier : `CasaEngine.Tests/Physics/CharacterControllerSolidTests.cs:508-534`
- Symbole : `CharacterControllerSolidTests.WalkMeshStep_WithSolidsAndPush_DoesNotAllocate`
- Preuve :
  - Le test lit `GC.GetAllocatedBytesForCurrentThread()` avant et après 1 000 appels de `rig.Controller.Update(Step)` (lignes 527 à 533) et exige une différence de 0.
  - À la référence (`a9ee85c17`, `retrodoc-audit.md`) : échec, 240 octets alloués ; 12 079 tests réussis et cet échec.
  - À la mesure finale (`d4d20212a`, agent `build-ci`) : réussi, 12 080 sur 12 080. Relancé par le coordinateur avec `--no-build --filter` : seul, réussi trois fois sur trois ; avec sa classe, 27 sur 27 deux fois.
- Faits : entre les deux mesures, aucun fichier de code n'a changé sur cette branche (hors `docs/`, `openspec/` et les règles des agents, seul `Tools/check-docs.sh` a changé). Le même code donne donc les deux résultats.
- Hypothèses : l'origine des 240 octets n'a pas été cherchée. Une allocation du runtime ou d'un autre test sur le même thread pendant la fenêtre de mesure est possible, comme une allocation réelle du pas dans un cas rare ; rien ne tranche.
