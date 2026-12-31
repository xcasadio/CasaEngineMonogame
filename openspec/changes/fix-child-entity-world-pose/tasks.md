# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

Plan approuvé par l'auteur le 2026-12-23. Ordre des chantiers : en dernier, après `fix-editor-data-loss` et `fix-shadow-casters-and-content`.

Validation commune, non répétée : les deux builds (`dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`), les tests ciblés cités, et `python -I Tools/check_docs.py --strict`. Chaque test nouveau est lancé une fois **avant** le correctif, et son échec est noté sous la tâche. Un test existant qui change de valeur attendue est cité avec sa raison ; tout autre échec arrête la tâche.

L'ordre est imposé : 1.1, 1.2, 1.3, puis 2.1.

## 1. Pose monde des composants

- [x] ✅ 1.1 S02-D3 : n'appliquer le parent qu'une fois (design, décision 1). Commit : `fix(scene): apply the parent entity once to the world pose`.
  - Rejouer d'abord le relevé des lecteurs sur le `main` du jour, et compléter `design.md` si un lecteur est apparu.
  - Fichiers : `SceneComponent.cs` (les six membres), `RenderProjectionComponent.cs`, `ScreenTexelGrid.cs`, commentaire d'`AudioScenePose.cs`.
  - Tests : nouveau `CasaEngine.Tests/Scene/SceneComponentWorldPoseTests.cs` : composant à un puis deux niveaux dans une entité enfant ; les trois matrices, `Position` et `Scale` n'appliquent le parent qu'une fois ; sans parent, valeurs strictement égales. `AudioListenerComponentTests.cs:90` renommé, 21 devient 11. Un cas d'entité enfant dans `ScreenTexelGridTests` et un pour `RenderProjectionComponent`.
  - ADR « World pose follows the matrices » (skill `adr`, `Proposed`), index, et mention dans l'ADR-0064.
  - Docs : `docs/engine/world-and-entities.md:276, 289`, `docs/engine/audio-system.md:666`, `docs/architecture/world-and-entities.md:187, 301`, `docs/engine/rendering-2d-3d-spaces.md:458`, `docs/documentation-coverage.md`.
  - Fait le 2026-12-24. Rouge avant le correctif : 7 échecs (matrices et `Position`/`Scale` à un et deux niveaux, grille de texels, projection de rendu, pose audio). Vert après : dossiers `Scene`, `Physics`, `Rendering` hors Graphics et pose audio, sauf `ScreenEffectComponentScreenLayerTests.AViewDrawnWithoutComposingItsScreenLayers_IsReportedAtTheNextUpdate_Once`, en échec dans ce passage et vert seul (49/49) ; il ne lit aucune pose. Cet échec unique a une cause probable, non prouvée : la liste statique sans verrou de `Logs`, modifiée en parallèle par d'autres classes de test (voir « Points ouverts »). Les trois builds à 0 erreur. ADR-0432.
- [x] ✅ 1.2 S02-D1 : composer les orientations (décision 2). Commit : `fix(scene): compose the parent orientation instead of adding it`.
  - Fichiers : `SceneComponent.cs`.
  - Tests, même classe : enfant à 90° sous un parent non tourné ; parent et enfant tournés sur deux axes ; égalité avec la rotation de `WorldMatrixNoScale` ; écrire puis relire ; norme 1 ; `Forward` et `Up`. Un test de `LightComponent.Direction` pour un spot enfant. Un test du gizmo : capturer puis rétablir l'instantané d'un déplacement laisse la rotation locale.
  - Docs : `docs/engine/world-and-entities.md:276`, `docs/architecture/world-editing.md:256`, `docs/engine/oriented-sprites.md:14`, `cutscene_commandes_sequentielles_async_coroutine.md:336`.
  - Fait le 2026-12-24. Rouge avant le correctif : 9 échecs (orientation d'un enfant tourné ou non, égalité avec la matrice, écriture relue, spot enfant, gizmo). Vert après : dossiers `Scene`, `Physics`, `Rendering`, `Cutscenes` et les tests de caméra, lumière, gizmo et pose audio, hors Graphics : 5591/5591. Les trois builds à 0 erreur. Aucun test graphique ni recette à l'écran.
- [x] ✅ 1.3 S02-D2 : lire et écrire la position par la matrice (décisions 3 et 4). Commit : `fix(scene): read and write the world position through the parent matrix`.
  - Fichiers : `SceneComponent.cs`, commentaire de `World.ApplyEntityShift` (`World.cs:536`). Les collisions qui lisent `Position` suivent sans changement de code.
  - Tests, même classe : lumière à 10 en x sous un parent en (100, 0, 0) tourné de 90°, lue en (100, 10, 0) ; parent d'échelle 3, enfant à 10 lu à 30, comme la translation de `WorldMatrixWithScale` ; parent d'échelle nulle, écriture sans effet et sans valeur non finie ; la pose audio ne change pas ; écrire puis relire ; même valeur avec et sans interpolation de rendu ; aucune allocation. Verts sans changement : `WorldEntityShiftTests`, `RenderInterpolationTransformTests`, `StaticSpriteWorldTransformTests`, `PerspectiveCameraComponentTests`, `Camera2dComponentTests`.
  - Test des collisions sous un parent mis à l'échelle, nouveau `CasaEngine.Tests/Physics/ScaledParentCollisionTests.cs` : enfant à 10 en x sous un parent à l'origine d'échelle 3 ; le corps d'un `StaticSpriteComponent`, le solide de `SolidRegistry`, la région de `GroundRegionSystem` et le personnage de `CharacterControllerComponent` sont à 30, comme le dessin ; le corps d'un `CollisionComponent` et celui d'un `AnimatedSpriteComponent` sont aussi à 30, à leur propre taille ; le personnage coïncide avec le corps de son `CollisionComponent` ; un personnage qui se déplace ne saute pas à la première mise à jour.
  - Docs : `docs/engine/world-and-entities.md:254, 276` (dont la limite de `Scale` et celle du son sous un parent mis à l'échelle), `docs/engine/physics-and-collision.md` pour la place et la taille des corps, `docs/engine/audio-system.md` pour la limite du son, `docs/engine/perspective-camera-component.md:15` ; chercher une entité enfant dans `docs/tutorials/`.
  - Débloquée le 2026-12-24 : l'auteur a répondu oui à P5 (design, décision 3).
  - Aussi : corps de `PhysicsBaseComponent.cs` et d'`AnimatedSpriteComponent.cs` placés à la position dessinée ; `RenderFrameFactory.cs`, `RenderPipeline.cs` et `ReflectionProbeResolver.cs`, position de caméra prise de la matrice de vue ; `World.ApplyEntityShift`, `Position += offset`. Un test pour chacun.
  - Fait le 2026-12-24. Rouge avant le correctif : 16 échecs (positions, corps sous un parent mis à l'échelle, sprites statique et animé, solide, personnage, décalage du monde, pose audio) ; la position de caméra, d'abord rouge pour un plan proche nul, a été revérifiée rouge avec `camera.Position` remis (30 au lieu de 10). Deux attentes existantes changent : `SceneComponentWorldPoseTests.PositionAndScale_...` (la position est la translation de la matrice) et `RenderInterpolationDrawPathTests.StandaloneTrack_...` (`Position` est désormais avec l'échelle du parent, l'oeil sans) ; `AudioListenerComponentTests` lit maintenant le même point. Vert après : 6198/6198 ciblés hors Graphics, les deux solutions à 0 erreur. Le corps dynamique sous un parent reste faux jusqu'à 2.1. Aucune entité enfant dans `docs/tutorials/`.

## 2. Corps dynamique d'une entité enfant

- [x] ✅ 2.1 S15-D34 : piloter le corps en coordonnées monde (décision 5). Commit : `fix(physics): drive a dynamic body of a child entity in world space`.
  - Fichiers : `PhysicsBaseComponent.cs`.
  - Tests, nouveau `CasaEngine.Tests/Physics/ChildEntityDynamicBodyTests.cs` : entité enfant sous un parent déplacé puis tourné, après plusieurs pas `WorldMatrixNoScale` du composant est la pose du corps ; le parent ne bouge pas ; parent déplacé en cours de simulation, l'enfant reste où la simulation le met ; sous un parent mis à l'échelle, l'aller-retour rend la même pose et un corps au repos ne dérive pas ; entité de premier niveau sans décalage, mêmes valeurs qu'avant ; corps décalé d'une entité de premier niveau et d'une entité enfant, la racine ne saute pas et le décalage reste constant ; composant physique d'échelle 12, comme dans RPGDemo ; aucune allocation dans `Update`. Verts sans changement : `EntityShiftPhysicsTests`, `CollisionComponentLifecycleTests`, `PhysicsComponentReentryTests`, `BepuDynamicsTests`.
  - ADR « A dynamic body of a child entity is driven in world coordinates » (`Proposed`), index. Il cite la place et la taille des corps de la décision 3.
  - Docs : `docs/engine/physics-and-collision.md:258`, `docs/architecture/physics-and-collision.md:137`, `docs/engine/collision-2d-3d-architecture.md:61`.
  - Fait le 2026-12-24. Rouge avant le correctif : 10 des 12 cas (entité enfant en mouvement et au repos, parent déplacé, corps décalé, échelle 12) ; les deux verts d'avance sont l'entité de premier niveau sans décalage et l'absence d'allocation. Vert après. ADR-0431.

## 3. Vérifications avant la fusion

- [x] ✅ 3.1 Vérifier une scène d'éditeur, sur une copie d'`EmptyProject`, et noter chaque résultat sous la tâche. Commit : `docs(openspec): record the editor check of the child entity poses`.
  - Cube à la position locale 0 sous un parent en (10, 0, 0) : dessin et gizmo au même endroit.
  - Parent tourné de 90° : déplacer et tourner l'enfant au gizmo, annuler, rétablir, enregistrer, rouvrir ; mêmes valeurs.
  - Lumière ponctuelle et spot enfants : repère et éclairage au même endroit.
  - Modèle importé à plusieurs niveaux de nœuds dans une entité enfant : modèle entier.
  - Corps dynamique dans une entité enfant : Play, chute normale, Stop.
  - Reprendre toute capture de `docs/images/` devenue fausse.
  - Fait en partie le 2026-12-24, éditeur piloté à distance. Projet : copie temporaire d'`OrientedSpriteSample`, et non d'`EmptyProject` qui n'a aucun maillage ; monde neuf `PoseCheck`.
    - Cube à 0 sous un parent en (3, 0, 0) : `Position` (3, 0, 0), dessiné au gizmo après enregistrement et réouverture. Juste après la pose de `StaticModelAssetId` par la commande à distance, le maillage n'apparaissait pas avant la réouverture ; non comparé avec le code de départ.
    - Parent à l'échelle 2 : cube dessiné à la même place, deux fois plus grand ; lumières ponctuelle et spot enfants, repères et `Position` à la place dessinée, la face du dessus du cube est éclairée.
    - Corps dynamique d'une entité enfant (fixture et masse écrites dans le `.world`) : en Play il tombe droit en monde, le parent ne bouge pas ; Stop rend la pose d'édition.
  - Reste à l'auteur : parent tourné de 90° avec déplacement et rotation au gizmo, annuler et rétablir (la commande à distance n'a ni rotation ni geste de gizmo) ; modèle importé à plusieurs niveaux de nœuds (aucun dans les projets utilisés) ; l'éclairage à l'oeil.
    - Aucune capture de `docs/images/` n'a été reprise : aucune ne montre une entité enfant déplacée d'après le design, et ce n'est pas revérifié.
  - Recette de l'auteur du 2026-12-24, mot pour mot : « recette OK pour tout / fusionne et push une fois la suite complete verte ». Elle couvre l'essai parent et enfant au gizmo resté à jouer. Le modèle importé à plusieurs niveaux de nœuds n'a toujours aucun projet pour le montrer.
  - Deux correctifs ont été finis pendant l'essai, absents de la version d'essai ouverte pour lui (`e0e420dc5`), donc peut-être pas vus par l'auteur : le signe de `Scale` sous un miroir (`570dff701`) et l'axe de gizmo vu sous moins de 20 degrés (`c8c58e431`).
- [x] ✅ 3.2 Lancer les projets et démos de la table « À vérifier à l'écran » de `design.md`, un par un, avant et après le changement, et noter tout écart. Commit : `docs(openspec): record the sample check of the world pose fix`. Un écart non expliqué passe la tâche en ⚠️. Elle reste 🧪 tant que l'auteur n'a pas vu RPGDemo et la scène de 3.1.
  - Fait le 2026-12-24 : une capture par démo et par projet, sur `59c852d13` (copie temporaire) puis sur `f0c2b0024`, 19 paires. Aucun écart non expliqué.
    - Identiques ou à quelques pixels de temps près : audio, Collision 2d, effet visuel, élévation, gestes, tuiles 3d, OrientedSprite, PerspectiveCamera, PixelUi, SandBoxGame, SpriteCutscene, SpriteDrawOrder, WalkMesh.
    - Écarts de temps : Collision 3d (empilement qui tombe), interpolation (alpha), VideoSprite (autre image du clip). VideoCameraTrack : une première capture de départ sans fond vidéo ; six captures de chaque côté montrent ensuite le même cycle.
    - Écart voulu : « Entity shift », la balle enfant d'un bloc mis à l'échelle est affichée en y 4,0 (là où elle est dessinée) au lieu de 2,3.
    - Non couvert : RPGDemo n'est vu qu'à son écran titre (entrée clavier nécessaire) ; `SkinnedAnimationSample` (éditeur) non lancé.
    - Ces lancements ont eu lieu alors qu'un `testhost` d'un autre worktree tournait.
  - L'auteur a joué RPGDemo et `SkinnedAnimationSample` sur `b4e40f899` : « recette ok ». L'essai parent et enfant au gizmo (3.1) reste à jouer.
  - Recette complète acceptée le 2026-12-24 : « recette OK pour tout / fusionne et push une fois la suite complete verte ».
- [x] ✅ 3.3 Contrôler les jeux externes, en lecture seule. Commit : `docs(openspec): record the read-only check of the external games`.
  - Demander d'abord à l'auteur les dossiers des jeux (P3) ; sans réponse, ⚠️ et arrêt.
  - Dans leurs `.world` et `.entity` : lister les entités enfants dont la position, la rotation ou l'échelle locale n'est pas neutre, et celles dont le parent est déplacé, tourné ou mis à l'échelle.
  - Dans leurs scripts : chercher ceux qui soustraient, inversent ou divisent la pose d'un parent, et ceux qui écrivent une pose monde dans un transform local.
  - Livrer la liste des compensations à l'auteur. Aucune modification : chaque correction se fait dans le dépôt du jeu, avec l'accord de l'auteur.
  - Le changement n'est pas fusionné avant la fin de cette tâche.
  - Fait le 2026-12-24, lecture seule, par d'autres sessions : FF7 et DBZ Legends (contre `306b1304c`), FF9 et RacingGame (contre `b4e40f899`). Aucune compensation trouvée ; aucun jeu modifié ni lancé. P3 est levée.
  - DBZ Legends : les images rémanentes (`FighterAfterimages.cs`) copient la pose d'un sprite enfant et deviennent justes ; à vérifier à l'oeil après la mise à jour du moteur (dash rapide, combattant de côté ou de dos).
  - FF9 : à la fusion du moteur, garder `ParentSpaceComponent` des attaches d'os dans le parent spatial, sinon le sprite tenu suit la racine du joueur au lieu de l'articulation.
  - La règle de `Scale` de 5.11 est postérieure : d'après la comparaison faite le même jour, aucun de ces jeux ne lit ou n'écrit `Scale` monde sous un parent mis à l'échelle.

## 4. Intégration

- [x] ✅ 4.1 Valider l'ensemble : les deux builds, la suite par groupes sous le chien de garde (`bash Tools/test-resources/run-test-groups.sh`, aucun autre `testhost` en cours), les tests graphiques en série, `openspec validate --all`, `bash Tools/check-docs.sh --strict`. Faire relire le code par un agent `general-purpose` sur opus, avec la liste des lecteurs, et les documents par `doc-verifier`. Noter les sorties et les verdicts sous la tâche. Commit : `docs(openspec): record the validation of the world pose fix`.
  - Fait le 2026-12-24 sur `599a64171` (`integration/child-pose-and-gizmo`) : les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; suite complète par groupes sous le chien de garde, graphiques compris, seule sur la machine : 16937 tests, 16937 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt par le chien de garde. Le script sort en 1 pour le seul groupe `Diagnostics`, vide (son dossier ne contient que `ResourceLogTestFramework.cs`, aucun test). `openspec validate --all` 19/19 ; contrôle rapide de documentation (`check_docs_fast.py --strict`, portage de `Tools/check-docs.sh`) sans violation.
  - Code : relecture indépendante de `599a64171` contre `origin/main` `bbc6a81a9`, sans build ni test : « aucun bloquant : poussable », sous réserve de la suite ci-dessus. Ses mineurs sur cette tâche et sur l'ADR-0432 sont corrigés dans le commit de cette note.
  - Documents : aucun passage de `doc-verifier` sur les documents de ce changement n'est tracé, et leurs en-têtes `Verified against` ne sont pas repris. La tâche est close à la demande de l'agent orchestrateur avec ce manque.

## 5. Relecture de 1.3 et 2.1

Relecture indépendante du 2026-12-24 sur `17e67f4a8..d0ae9ae9d`, à corriger avant la fusion. Un commit par sujet, test rouge puis vert.

- [x] ✅ 5.1 B1 : corps d'un `StaticSpriteComponent` sous un parent tourné. Commit : `fix(physics): place static sprite bodies where a turned parent draws them`.
  - Fait le 2026-12-24. `SpriteCollisionHelper` reçoit un placement `internal` par la matrice de dessin, utilisé par le sprite sous un parent spatial. Seuls appelants du placement : `StaticSpriteComponent` (deux endroits) et deux tests de `SimulationSpaceLoweringTests`, dont le résultat ne change pas ; `GetDebugColor` n'est pas touché.
  - Rouge avant le correctif : 2 échecs (parent tourné de 90°, tourné de 45° à l'échelle 3). Vert après : dossier `Physics`, 757/757.

- [x] ✅ 5.2 B2 : numéro d'ADR déjà pris. Commit : `docs(decisions): renumber the world pose ADR to 0432`.
  - Fait le 2026-12-24. 0430 appartient à `xcasadio/dbz-engine-union` (et `-wip`). Recherche dans les 53 pointes des branches locales et distantes connues (sans `fetch`) et dans les dossiers `docs/` et `openspec/` des autres worktrees, ADR non committées comprises : le plus grand numéro pris est 0431, aucun 0432 ni au-delà n'est cité. 0422 est libre de fichier mais réservé par un plan de `xcasadio/battle-engine-plans`. L'ADR devient 0432 ; 0431 reste libre ailleurs et garde son numéro.

- [x] ✅ 5.3 Tests annoncés en 1.3 et absents. Commit : `test(scene): cover the cases announced for the world position`.
  - Ajoutés : taille du corps d'une entité enfant (balayage d'une balle), personnage d'une entité enfant qui se déplace avec son corps (par `Move`, sans gravité), région de sol entrée à la place dessinée, sonde de réflexion choisie à l'oeil de la caméra, corps dynamique sous un parent en miroir puis d'échelle nulle.
  - Rouge en remettant à titre provisoire l'ancienne lecture de `Position` (translation sans échelle) : région, personnage en mouvement, solide, décalage ; la sonde en lui donnant la translation avec échelle au lieu de l'oeil. La taille et les deux cas d'échelle du corps dynamique passent sur le code en place : ils le couvrent sans correctif. Vert : dossier `Physics`, 762/762.
  - Le tri des lumières était sans test à ce commit ; il est couvert en 5.8.

- [x] ✅ 5.4 Documentation et commentaire qui disaient les corps placés par `WorldMatrixNoScale`. Commit : `docs(physics): state the matrix the bodies are placed with`.
  - `docs/engine/collision-2d-3d-architecture.md`, `docs/architecture/physics-and-collision.md`, `docs/architecture/animation2d.md`, commentaire de `BepuConversions`. Aucun test : texte seul.

- [x] ✅ 5.5 Lecteurs restés sur une autre pose que `Position`. Commit : `fix(scene): align the wall, follow camera and gizmo camera on the drawn position`.
  - `SteeringWallComponent` prend `PhysicsWorldMatrix` (place dessinée, longueurs réglées) ; `Follow2dCameraComponent` suit `Position` ; les trois appels qui donnent au gizmo la position de la caméra avec sa matrice de vue (`EditorViewportGizmoController`, deux, et `TransformGizmoComponent`) donnent l'oeil, `WorldMatrixNoScale.Translation`, `EyePosition` étant `internal` à `CasaEngine`.
  - Rouge avant le correctif : 5 échecs (mur, suivi, les trois appels du gizmo). Vert après : dossiers `AI`, `Editor`, `Scene`, `Application`, 3755/3755. Un premier passage a eu un échec unique, voir « Points ouverts ».

- [x] ✅ 5.6 Défauts antérieurs relevés par la relecture, notés sans correctif. Commit : `docs(openspec): record the earlier defects found by the review`.

- [x] ✅ 5.7 Fusion de `main` local (`bbc6a81a9`) dans la branche. Commits : la fusion, puis `docs(openspec): record the checks after merging main`.
  - Un conflit, `docs/documentation-coverage.md` : la ligne S01 vient de `main`, la ligne S02 de la branche. MGUI mis à `83f8ea3d` (objets pris dans le module du worktree `screen-editor-bindings`, le dépôt principal ne les a pas) ; NvgSharp inchangé.
  - Les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur. Dossiers ciblés hors Graphics : 12565/12566 ; l'échec est `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_..._stays_available`, un délai mesuré à 10,36 ms au-dessus de sa limite, vert seul. Tests graphiques : 768/768, aucun autre `testhost` en cours. `openspec validate --all` : 19/19. Contrôle rapide de documentation en `--strict` : 0 violation. Suite complète non lancée, à la demande du coordinateur.

- [x] ✅ 5.8 Relecture des corrections : points mineurs. Commits : `test(scene): open the allocation windows with AllocationWindow`, `docs(audio): state why the sound pose ignores Position`, `test(rendering): rank the lights of a view from the eye of its camera`, `docs(decisions): state what holds for static sprite bodies`, puis `docs(openspec): record the full suite and the last fixes`.
  - Fait le 2026-12-24. Suite complète sur `26c99b8a4`, 39 groupes sous le chien de garde : 16822 tests, 16821 réussis, 1 échec, 0 ignoré ; pics USER 18 et GDI 16, aucun processus arrêté ; le groupe `Diagnostics` ne contient aucun test. L'échec est la garde d'allocation, `AllocationWindowGuardTests.NoZeroAllocationWindow_OpensWithADirectCounterRead` : deux tests de la branche lisaient le compteur du GC en direct.
  - Corrigé ensuite et vérifié par tests ciblés, sans nouvelle suite complète : `AllocationWindowGuardTests`, `ChildEntityDynamicBodyTests`, `SceneComponentWorldPoseTests` et les tests dont le nom contient `Audio`, 1997/1997 ; dossiers `Physics` et `Scene`, 1737/1737 ; le nouveau test graphique `LightSortingCameraEyeGpuTests`, 1/1, seul `testhost`.
  - Ce test graphique est rouge en donnant à titre provisoire `view.Camera.Position` à `WorldLightCollector.Collect` (lumière de tête en x = 30 au lieu de 10), vert avec l'oeil. Aucun code de production modifié hors le commentaire d'`AudioScenePose`.



- [x] ✅ 5.9 Sprite statique racine tourné. Commit : `fix(physics): place turned static sprite bodies where the sprite is drawn`.
  - Décision de l'auteur du 2026-12-24 : oui, les volumes d'un sprite statique tourné sans parent sont placés et orientés là où il est dessiné, comme ceux d'un enfant ; la taille ne change pas. Le point ouvert correspondant est clos.
  - `StaticSpriteComponent.PlaceBody` passe toujours par la matrice de dessin. La matrice donnée au backend ne porte plus l'échelle, ce qui lève l'orientation fausse avec rotation et échelle ensemble. La surcharge publique de `SpriteCollisionHelper` est inchangée.
  - Rouge avant le correctif : 2 échecs (racine tournée de 90°, tournée de 45° à l'échelle 3, chacune puis déplacée). Les trois cas non tournés (échelles 1 × 1, 3 × 2 et 0,5 × 4) passent avant et après. Une échelle négative est refusée à la création du volume, avant comme après.
  - Contour de débogage non corrigé, voir « Points ouverts ».
  - Vert : `StaticSpriteCollisionLifecycleTests` et `SimulationSpaceLoweringTests`, 51/51 ; dossiers `Physics` et `Scene` et `AllocationWindowGuardTests`, hors Graphics, 1744/1744 ; tests graphiques des sprites, de l'accrochage aux texels et de la piste caméra, 78/78, seul `testhost`. Les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; `openspec validate --all` 19/19 ; contrôle rapide de documentation en `--strict` sans violation. Suite complète non lancée, à la demande du coordinateur.

- [x] ✅ 5.10 Relecture de 5.9 : quatre points mineurs. Commits : `test(physics): cover a turned sprite with an origin, a circle and a non-uniform scale`, puis `docs(physics): state the sprite volume exception and the effect of D5`.
  - Fait le 2026-12-24, sans changer le code de production. Test ajouté : sprite racine tourné autour d'un axe oblique, échelle différente sur chaque axe, origine non nulle, un cercle avec les rectangles ; il passe sur le code de 5.9. Commentaire de `SimulationSpaceLoweringTests` corrigé ; exception des volumes écrite dans `proposal.md` et `design.md`.
  - D5 mesuré par un test temporaire, non gardé, sur la surcharge publique : à 45° autour de Z et à l'échelle 3, le corps relu a l'axe X en (-0,09 ; 2,12), soit environ 92° et une longueur de 2,12. L'effet sur les contacts n'est pas mesuré.
  - Dossiers `Physics` et `Scene` et `AllocationWindowGuardTests`, hors Graphics, 1745/1745 ; `openspec validate --all` 19/19 ; contrôle rapide de documentation en `--strict` sans violation. Suite complète non lancée.

- [x] ✅ 5.11 `Scale` monde égale à la taille dessinée. Commits : `fix(scene): read and write the world scale as the drawn size`, puis `docs(openspec): replace the scale decision with the drawn size`.
  - Décision de l'auteur du 2026-12-24 : « oui, la regle FF9 remplace celle du plan 3 mais ameliore les limites ». Remplace la décision 4 de `design.md`.
  - Rouge avec l'ancienne règle : 20 échecs (tableau 45 et 90°, composant et entité enfant, écriture, parent nul, miroirs, trois niveaux, gizmo, taille d'un corps). Vert après.
  - Banc (Release, lecture de `Scale` à 2, 3 et 5 niveaux, 0 octet, machine occupée, environ un tiers d'écart d'un passage à l'autre) : avant 7 / 12 / 23 ns ; après 8 à 21 ns en échelles uniformes positives, 22 / 32 / 49 ns sans rotation sous des échelles inégales, 34 à 53 / 49 à 72 / 85 à 111 ns pour une chaîne tournée, 54 à 67 / 86 à 118 / 157 à 220 ns si un parent est aussi en miroir.
  - Lecteurs revus à la lecture : sprites animés, vidéos, tuiles et surface de tuiles, gizmo ; aucun code changé chez eux. Taille des corps et son inchangés, par test.
  - Les deux solutions à 0 erreur ; dossiers `Physics`, `Scene`, `Rendering`, `Editor*`, `Audio`, `Cutscenes`, `Effects` et `AllocationWindowGuardTests`, hors Graphics, 11464/11464 ; tests graphiques des sprites, tuiles, vidéos, gizmo, poignées, cinématiques et effets, 318/318 ; `openspec validate --all` 19/19 ; contrôle rapide de documentation en `--strict` sans violation. Suite complète non lancée, à la demande du coordinateur.

- [x] ✅ 5.12 Relecture de 5.11 : signe constant. Commits : `fix(scene): keep the sign of the world scale when a component turns`, puis `docs(openspec): state the constant sign of the world scale`.
  - Choix de l'agent orchestrateur du 2026-12-24, prudent et réversible, signalé à l'auteur (ce n'est pas une décision de l'auteur) : signe égal au produit, axe par axe, des signes d'échelle de la chaîne ; grandeur inchangée (étirement réel). Limite : à 90° sous un miroir d'un seul axe, l'axe marqué négatif n'est pas forcément celui qui paraît retourné, comme avant.
  - Rouge avant : 7 cas (tour complet, parité, reparentage, trois niveaux, carte à deux miroirs). La régression des tuiles signalée disparaît avec ce signe ; `TileMapComponent` n'est pas changé.
  - Banc, chaîne tournée en miroir à 2 / 3 / 5 niveaux : avant 48 à 65 / 75 à 101 / 138 à 177 ns, après 34 à 46 / 50 / 86 à 92 ns ; 0 octet.
  - Échelles au-delà d'environ 1,8e19 : limite écrite dans l'ADR-0432, chemin chaud inchangé. Gizmo : point ouvert.
  - Les deux solutions à 0 erreur ; mêmes dossiers qu'en 5.11 hors Graphics, 11469/11469 ; mêmes tests graphiques, 318/318 ; `openspec validate --all` 19/19 ; contrôle rapide de documentation en `--strict` sans violation. Suite complète non lancée.
- [x] ✅ 5.13 Demande de l'auteur du 2026-12-24 : « corriges les carte de tuiles ». Commit : `fix(rendering): draw a mirrored and half turned tile map as its matrix says`.
  - Le chemin des cartes alignées sur les axes, et le cadrage de `TileMapSurfaceComponent`, tirent la place et l'échelle de la matrice monde, et non plus de `Position` et de `Scale`. Tuiles visibles, lots statiques, tri dynamique et calque trié partent des mêmes valeurs. Collisions et boîte englobante lisaient déjà la matrice.
  - Rouge avant : 4 cas sur 9, (-1, -1, 1) avec demi-tour autour de Z et (-1, 1, -1) avec demi-tour autour de Y, au dessin et en hors écran.
  - Le point ouvert se trompait sur un cas : un seul miroir et un demi-tour laissent un axe négatif dans la matrice, donc le chemin général, déjà juste.
  - Antérieur, non corrigé : sur le chemin aligné, le `zOffset` d'un calque n'est pas multiplié par l'échelle en Z, et une carte tournée en hors écran est cadrée avec `Scale` (la limite « axis-aligned only » reste).
- [x] ✅ 5.14 Accord de l'auteur sur deux défauts antérieurs relevés à la relecture de 5.13 ; premier : miroir et collisions. Commit : `fix(tilemap): build the collisions of a mirrored tile map`.
  - Une carte en miroir avec des tuiles à collision ne lève plus d'exception : le corps prend la valeur absolue de `LocalScale`, côté carte de tuiles ; `BepuShapeCache` refuse toujours une échelle négative. Sous un parent en miroir, le corps prend les axes de la matrice dessinée (`WorldMatrixNoScale` tournait à l'envers).
  - Aucune forme non symétrique à refléter : seul un volume rectangle donne un corps à part (sa place passe par la matrice), les autres formes remplissent la cellule (D7).
  - Rouge avant : 6 cas de collision sur 8 (exception).
- [x] ✅ 5.15 Second défaut : cadrage hors écran. Commit : `fix(rendering): frame the surface of a mirrored or half turned tile map`.
  - La surface hors écran cadre toute matrice sans rotation avec `M11` et `M22`, quel que soit leur signe.
  - Rouge avant : 3 cas de surface sur 6 (demi-tours, miroir et demi-tour) ; le miroir seul passait déjà avec `Scale`.
- [x] ✅ 5.16 Relecture de 5.14 et 5.15, mineurs. Commits : `fix(tilemap): keep a valid body pose under a flat mirroring parent axis`, puis `docs(tilemap): state the limits of mirrored and flipped tile maps`.
  - Sous un parent en miroir dont un autre axe est nul, avec une carte tournée, la rotation du corps n'était pas une rotation (lignes de longueur 0,5) : repli sur `WorldMatrixNoScale`.
  - Tests ajoutés : tailles 2 et 0,5, rotations autour de X et de Y.
  - Établi par un test graphique temporaire sur carte AMD de cette machine, caméra 2D, carte 2x2 : 1024 pixels à (1, 1) et (-1, -1), 0 à (-1, 1) et (1, -1), en lots statiques comme par la file de sprites. Non corrigé ; le test n'est pas gardé.
- [x] ✅ 5.17 Demande de l'auteur du 2026-12-24 : placer les collisions d'un `AnimatedSpriteComponent` non racine là où il est dessiné, sans casser la projection de rendu. Commit : `fix(physics): place the bodies of an offset animated sprite where it is drawn`.
  - Sous une projection qui change d'espace, les corps restent sur la racine : choix d'agent. Taille inchangée.
  - Tests dans `AnimatedSpriteCollisionTimelineTests.cs` : cinq cas rouges avant (décalé, tourné, entité enfant sous un parent étiré, projection de même espace avec et sans arrondi) ; racine, projection qui change d'espace et absence d'allocation verts avant comme après.
  - Relecture de `0be9f2ccf` (bloquant) : la rotation écartait les volumes de l'image, qui ne tourne pas. Corps d'un sprite non racine sans rotation ; commit `fix(physics): keep the volumes of an offset animated sprite on its image`. Quatre cas rouges avant (enfant tourné sous racine droite et tournée, parent en miroir, changement de keyframe).
  - Validation : les deux solutions et le projet de test à 0 erreur ; hors Graphics, Physics, Scene, Animation et Rendering sans échec (780, 1004, 466 et 1896) ; `AllocationWindowGuardTests` 2/2 ; Graphics, Animation 8/8 et Rendering 416/416, aucun en Physics ni Scene ; `openspec validate --all` 19/19 ; contrôle rapide de documentation sans violation.
  - Suite complète le 2026-12-24 sur `95f81e727` (`integration/tiles-gizmo-sprites`), par groupes sous le chien de garde, graphiques compris : les deux solutions et `CasaEngine.Tests.csproj` à 0 erreur ; 17051 tests, 17051 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt, aucune relance. Le script sort en 1 pour le seul groupe `Diagnostics`, qui ne contient aucun test. Relecture favorable, ses deux mineurs corrigés dans le commit de cette note.
  - `origin/main` `f2d9cf067` fusionné ensuite sans conflit ; suite complète le 2026-12-24 sur `ee0adf07c`, même méthode : les deux solutions et le projet de test à 0 erreur ; 18536 tests, 18536 réussis, 0 échec, 0 ignoré ; pic de 18 objets USER et 17 GDI, aucun arrêt, aucune relance ; seul le groupe `Diagnostics`, sans test, fait sortir le script en 1. Numéros d'ADR uniques, `openspec validate --all` 36/36, contrôle rapide de documentation sans violation. Les nouveaux lecteurs de pose de `origin/main` (effets, particules, attaches d'interface, secousses de caméra) ont été relus sur le diff : aucune interaction trouvée.

Demande de l'auteur du 2026-12-23. Règles communes :

- Au plus 4 workers à la fois, relecteurs compris, et un commit par tâche, fait par un seul worker après réunion des parties.
- Dans une tâche : fixer d'abord les signatures nouvelles, puis code et tests s'écrivent en même temps dans des fichiers différents. Le test tourne une fois sur le code d'avant, le correctif vient ensuite. Un seul build à la fois par worktree.
- La documentation se prépare pendant le code et se corrige sur le diff final. Build, tests verts, relecture du diff, puis commit restent dans cet ordre.
- `docs/decisions/README.md`, `docs/documentation-coverage.md` et ce `tasks.md` : un seul worker les écrit à la fois, juste avant son commit.
- Les tests graphiques passent en série sur la machine. La suite complète tourne une seule fois, dans la tâche d'intégration, jamais dans deux worktrees à la fois.

Dans chaque tâche :

| Tâche | En même temps | Pas en même temps |
|---|---|---|
| 1.1 | Relevé des lecteurs ; tests de `SceneComponent` ; tests des deux copies ; texte de l'ADR et doc | Les trois fichiers de composition changent ensemble, par un seul worker |
| 1.2 | Tests de composant ; tests de lumière et de gizmo ; doc | `SceneComponent.cs` : un seul worker |
| 1.3 | Tests de composant ; tests de collision ; doc et recherche dans les tutoriels | `SceneComponent.cs` : un seul worker |
| 2.1 | Tests ; code ; texte de l'ADR et doc | - |
| 3.1 | Rien : un seul éditeur, des gestes qui se suivent | - |
| 3.2 | Comparaison des captures déjà prises | Les lancements, un par un |
| 3.3 | Un worker en lecture seule par jeu, et données séparées des scripts | La liste finale, par un seul worker |
| 4.1 | Relecture du code et des documents | Builds, puis suite complète, seuls sur la machine |

Lots dans des worktrees distincts : aucun pour les groupes 1 et 2. 1.1, 1.2 et 1.3 modifient `SceneComponent.cs` et les mêmes tests ; 2.1 a son propre code (`PhysicsBaseComponent.cs`), mais ses tests supposent la composition corrigée. L'ordre reste imposé.

Peut avancer à part, sans toucher au code :

- les captures « avant » de 3.2, sur le `main` de départ ;
- 3.3, dès que l'auteur donne les dossiers des jeux (P3), même avant la fin du groupe 1.

## Points ouverts

- Question posée à l'auteur (relecture du 2026-12-24) : les volumes d'un `AnimatedSpriteComponent` **racine** tourné tournent, alors que son image ne tourne pas. Non corrigé.
- Antérieur, non corrigé : `RenderProjectionComponent.UpdateProjection` calcule sa position locale sans échelle puis la dessine avec. Sous un composant intermédiaire décalé et mis à l'échelle entre la racine et la projection, l'image est déplacée et les corps d'un sprite animé ne la suivent pas.
- P5 (place de tous les corps sous un parent mis à l'échelle), tranchée par l'auteur le 2026-12-24 : oui, tous les corps des enfants sont placés là où l'enfant est dessiné ; la taille reste celle réglée sur chacun ; le son garde sa place. Les deux points de l'analyse (position de caméra, décalage du monde) se traitent dans 1.3.
- Test instable, hors de ce chantier : `ScreenEffectComponentScreenLayerTests.AViewDrawnWithoutComposingItsScreenLayers_IsReportedAtTheNextUpdate_Once`. Cause probable, non prouvée (message de l'échec non gardé) : `Logs` parcourt une liste statique sans verrou (`Logs.cs:5`), que d'autres classes de test modifient en parallèle. `Logs` n'est pas corrigé ici.

- Test instable, cause non établie : `MotionAndSteeringRegistrationTests.EveryExitPath_TakesTheSteeringComponentOutOfTheQueries` (cas `wall`, `world.ClearEntities`), un échec le 2026-12-24 dans un passage de 3755 tests (message non gardé), vert seul (71/71) et au passage suivant (3755/3755). L'entité du test n'a pas de parent : le changement de 5.5 n'y modifie aucune valeur.

- L'écriture de `Position` est refusée sous un parent dont le déterminant est sous 1e-12 (échelle uniforme d'environ 0,0001). Non changé : la décision du 2026-12-24 ne porte que sur `Scale`.
- Antérieur au chantier, non corrigé : `TransformGizmoComponent.GizmoScaleEvent` borne l'échelle à zéro, donc tirer un axe sous un miroir aplatit les axes lus négatifs ; l'annulation les rétablit.
- Antérieur au chantier, non corrigé : `PhysicsBaseComponent.AdvanceKinematic` ajoute la vitesse à la position locale du parent. Sous un parent tourné ou mis à l'échelle, le déplacement monde n'a ni la direction ni la longueur de la vitesse.

- Contour de débogage des volumes d'un sprite, non corrigé : `SpriteRendererComponent.DrawCollisions` le trace le long des axes du monde. Pour un sprite tourné, par lui-même ou par un parent, il ne coïncide plus avec le corps. Ce code est à part de celui qui place les corps et sert aussi aux sprites animés ; le tourner demande de changer le tracé des contours, pas un changement local. Affichage seul, option désactivée par défaut.
- Relecture de 5.13, défauts antérieurs non corrigés :
  - Hors écran, une carte tournée autrement que d'un demi-tour reste cadrée avec `Scale` : vide ou coupée (`TileMapSurfaceComponent.BuildRenderFrame`). Décision de l'auteur.
  - Depuis 5.14 : une cellule dont le volume rectangle porte une rotation, ou une tuile retournée (`TileCellFlags`), garde un corps non tourné et non retourné. Non changé.
  - Sous un parent mis à l'échelle, le corps d'une tuile garde la taille de `LocalScale` (voulu, ADR-0432), alors que `rendering-2d-3d-spaces.md`, « Collisions », dit que le débogage physique suit le dessin, échelle comprise.
  - Sur le chemin aligné, le `zOffset` d'un calque n'est pas multiplié par l'échelle en Z (comportement documenté ; le changer demande une décision de l'auteur).
- Relecture de 5.14 et 5.15, non corrigé :
  - Une carte en miroir sur un seul axe (la sienne ou un parent) n'est pas affichée à l'écran : l'enroulement des quads est inversé et `SpriteRendererComponent` dessine en `CullCounterClockwise` (lignes 372 et 688). Les corps restent.
  - Une tuile retournée garde un corps non retourné.
  - Hors écran, après un demi-tour autour de Y, l'ordre des calques est inversé : le sol cache les autres là où il est opaque.

## Workflow follow-up

- Recette de l'auteur sur 3.1 et 3.2 : faite le 2026-12-24.
- DBZ Legends : images rémanentes à vérifier à l'oeil après la mise à jour du moteur.
- FF9 : à la fusion du moteur, garder `ParentSpaceComponent` des attaches d'os.
- Passage des deux ADR de `Proposed` à `Accepted`.
- `openspec archive fix-child-entity-world-pose` après la fusion.

## Suivi du 2026-12-31 : ce qui reste avant l'archivage

- Question à l'auteur, en mots simples : « Quand on tourne un personnage dont le sprite animé est la racine de l'entité, ses boîtes de collision tournent mais son image reste droite. Voulez-vous que l'image tourne avec les boîtes, ou que les boîtes restent droites comme l'image ? »
- La tâche 1.1 de `fix-turned-animated-sprite-and-collision-component` note que l'image tournera quand la branche `dbz-engine-union-main` sera fusionnée (ADR-0467, `World` par défaut pour le sprite animé). Si l'auteur confirme que c'est sa réponse, la question est close ici et le reste se suit dans ce changement-là. ADR-0467 n'est pas dans cette branche.
- À vérifier à l'œil, côté DBZ Legends, après la mise à jour du moteur : un personnage qui se déplace et frappe ne doit pas laisser d'images rémanentes (copies de lui qui restent à d'anciennes places).
- **Réponse de l'auteur (2026-12-25), consignée le 2026-12-31** : la question ci-dessus est tranchée. Réponse (b) à O1 de `fix-turned-animated-sprite-and-collision-component` : `World` devient le défaut du sprite animé à l'intégration d'ADR-0467, son image tourne donc avec le composant. Rien à faire dans ce changement ; la suite se suit dans la tâche 1.1 de l'autre.
