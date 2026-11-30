# Plan agent IA — Walk mesh : surface de marche triangulée, solides, segments et déplacements

Plan d'exécution écrit le 2026-11-30 à la demande de l'auteur, après une étude en lecture seule du moteur au commit `26254030` (`main` local), revérifiée par un relecteur neuf.
Les décisions D1 → D5 ci-dessous ont été arbitrées avec l'auteur le 2026-11-30 : **ce plan les applique, il ne les rediscute pas**. **L'auteur a approuvé le plan, P1 → P13 compris, et l'a lancé en mode autonome le 2026-11-30 (« Approuvé et Auto »).** Trois relectures neuves ont rendu REVISE ; toutes leurs remarques sont intégrées, celles de la troisième sans nouvelle relecture (origine de l'intention, ordre des tâches, position de test des obstacles, enroulement déclaré, `Crossed` limité au segment, saut final de `MoveTo`, conditions de la table de déviation).

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Un jeu doit pouvoir confier au moteur tout le déplacement de ses personnages sur une **walk mesh** : une surface de marche faite de triangles reliés par leurs bords, où un bord sans voisin est un mur. Le moteur livre, de façon générique :

1. un asset `.walkmesh` et son chargement ;
2. un champ de collision triangulé (hauteur et normale du plan) et le suivi du triangle courant de chaque personnage, de voisin en voisin, avec des verrous d'entrée par triangle ;
3. un mode du contrôleur de personnage qui marche sur la walk mesh : pied sur le plan sous le centre, pas réduit par la pente, réponse aux murs et aux obstacles par déviation du cap ;
4. des solides cylindriques entre personnages, un événement de poussée, et une requête « à qui parler » ;
5. des segments déclencheurs (toucher, entrer, sortir, traverser, faire face) ;
6. des déplacements : aller à un point, suivre une entité, sauter vers un point, monter une échelle ;
7. un décalage de cap pour l'entrée, un pas fixe réglable avec des points d'accroche avant et après chaque pas, une politique d'axe « 3D, Z vertical », un dessin de debug, un aperçu dans l'éditeur, un sample.

Tout est en flottants (D1). La tolérance de D1 est mesurée par le jeu qui utilise ces briques, contre sa propre référence ; ici, les tests fixent des valeurs attendues tirées des règles écrites en P5 à P11, à 1e-4 près.

## État vérifié du dépôt (2026-11-30)

Lecture au commit `26254030` (`git log --oneline -1 main`).

**Champ de collision.**
- ADR-0006 sépare volumes et champs ; un champ est interrogé analytiquement et jamais transformé en corps (`docs/decisions/0006-collision-volumes-vs-fields.md`).
- `ICollisionField` (`CasaEngine/Engine/Physics/ICollisionField.cs:64-95`) : `TrySampleGround(in Vector3, float, out GroundSample)` et une surcharge avec masque. `GroundSample` (`:13-50`) : `HasGround`, `GroundHeight`, `Normal`, `IsWalkable`, `SurfaceTag`. Contrat (`:52-62`) : O(1), sans allocation, sans état.
- Seule implémentation : `HeightGridCollisionField` (`CasaEngine/Engine/Physics/HeightGridCollisionField.cs:21-194`).
- `World.CollisionField` (`CasaEngine/Framework/Scene/World/World.cs:91`) et `World.MovementObstacleProbe` (`:93-99`), un seul de chaque, non sérialisés (`:86-90`).

**Contrôleur de personnage** (ADR-0025, `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.cs`).
- `Update` (`:189-313`) applique gravité, étage champ et accroche au sol à chaque pas.
- Étage champ : `MoveWithCollisions` (`:1045-1115`), `ResolveHorizontalDisplacementAgainstField` (`:1134-1204`), axe par axe, avance au contact par bissection (ADR-0045, `:17`, `:1231-1305`), sans glissement.
- Test de blocage (`:1307-1363`) : la sonde unique `World.MovementObstacleProbe` d'abord (`:1154`, `:1319-1322`), puis quatre coins.
- Suivi du sol (`:1511-1560`) : hauteur maximale des coins, normale ignorée (`:1551`).
- Axe vertical lu dans la `SimulationSpacePolicy` (`:710-751`). `Teleport` (`:609`), `CaptureStateSnapshot` et `RestoreStateSnapshot` (`:550-607`). Orientation écrite par le contrôleur (`:1780-1793`).

**Mouvement et obstacles.**
- `CharacterMotionSystem` (`CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`) : `FixedTimeStep` (`:49`, 0 par défaut), `MaxStepsPerFrame` 4 (`:59`), accumulateur (`:140-166`), ordre d'un pas `RunStep` (`:200-216`).
- `MoveTo` fige le plan XZ (`:618`).
- `IMovementObstacleProbe` (ADR-0047) : `TryFindObstacle(mover, candidate, out obstacle)`, sans changement d'état, appelé plusieurs fois par contact (`docs/decisions/0047-…md:27-29`, `:37-41`, `:78-81`). ADR-0047 D1 : pas de registre d'obstacles dans le moteur.

**Axe vertical.** `SimulationSpacePolicy` (`CasaEngine/Engine/Physics/SimulationSpacePolicy.cs`) : `Identity3d` et `Planar2d` ont Y vertical ; `TopDownElevation` a Z vertical mais replie le rendu (`:6-12`, `:84-104`, `:151-177`). Aucune politique n'a Z vertical avec un rendu 3D identité.

**Physique.** Pas de maillage triangulé (`Engine/Geometry/Shape3dType.cs`) ; `WorldRayCast` non implémenté (`Framework/Physics/Bepu/BepuPhysicsEngine.cs:415-423`).

**Modèle d'asset.** `Constants.FileNameExtensions` (`Framework/Configuration/Constants.cs:43`), `AssetLoaderRegistry.cs:64`, `CameraTrackAsset` (`Framework/Scene/Cameras/CameraTrackAsset.cs`), ADR-0163.

**Dépôt.** Prochaine ADR libre : 0164. Non suivis préexistants : `Projects/PixelUiSample/.casaeditor/`, `Projects/SpriteCutsceneSample/.casaeditor/` (ne jamais les indexer).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Comportement reproduit en flottants, avec une tolérance mesurée, pas au bit près. |
| D2 | Le moteur couvre toutes les fonctions de walk mesh que le jeu utilise : murs, triangle courant, hauteur et pente, verrous d'entrée, solides, portée de parole, segments déclencheurs (y compris « sans glissement »), aller à un point ou à une entité, saut, échelle, décalage de cap. |
| D3 | Le moteur fournit un composant de solide et son registre ; cela précise ADR-0047 D1. |
| D4 | Les déplacements avancent au pas fixe du moteur (`CharacterMotionSystem.FixedTimeStep`), réglé par le jeu ; le jeu lit les résultats. |
| D5 | Les ADR de ce chantier restent `Proposed` jusqu'à ce que l'auteur les valide après ses essais. |

## Points à valider

| Réf | Proposition |
|---|---|
| P1 | **Asset `.walkmesh`** (JSON, `asset_type` `"walkmesh"`) : `up_axis` (`x`, `y`, `z`) ; `winding` (`ccw` par défaut ou `cw`, vu depuis +`up_axis` dans un repère direct), que tous les triangles doivent respecter, sinon erreur ; le test « dedans » de P3 et le côté d'un mur s'en déduisent, toujours par rapport à l'ordre des sommets écrit dans l'asset ; `vertices` [x, y, z] ; `triangles` : trois indices de sommets, trois voisins (bords v0→v1, v1→v2, v2→v0 ; −1 = mur), `id` entier, `flags` entiers facultatifs ; `segments` facultatifs : deux extrémités, `id`, `kind` (chaîne libre), `active` (booléen, vrai par défaut), `no_slide` (booléen, faux par défaut), `properties` (dictionnaire de chaînes) ; `points` facultatifs, données sans effet de collision : position, `id`, `kind`, `properties`. Validation : voisins réciproques sur le même bord, enroulement cohérent, aucun triangle vertical, index dans la plage, ids uniques, aucun segment de longueur nulle ; erreur avec le nom de l'asset et l'index. |
| P2 | **`WalkMeshCollisionField : ICollisionField`** : hauteur et normale du plan sous le point, `IsWalkable` faux hors de la surface, tag `walkmesh:<id>`. `GroundSample` gagne de façon additive `TriangleId` (−1 hors walk mesh). Grille de recherche précalculée des boîtes de triangles : O(1) moyen, sans allocation. Comme le veut le contrat (`ICollisionField.cs:70-73`, `:86-89`), seuls comptent les triangles dont le plan est à la hauteur du point ou en dessous, dans `maxDropDistance` ; parmi eux, le plan le plus proche, puis le plus petit id. Aucun : `HasGround` faux. |
| P3 | **Suivi d'état**, hors du contrat sans état : `WalkMeshLocator.TryWalk(fromTriangle, fromPoint, toPoint, out WalkResult)` part du triangle donné et passe de voisin en voisin, le point « dans » un triangle quand ses trois produits vectoriels de bord ont le signe de l'enroulement déclaré ou sont nuls (un point sur un bord est dedans) ; il rend le triangle d'arrivée et la hauteur du plan, ou le bord-mur atteint, le triangle d'arrêt et le **côté du mur** : +1 si le produit scalaire entre le vecteur du bord-mur (dans l'ordre des sommets) et le déplacement est ≥ 0, −1 sinon ; un mur exactement perpendiculaire donne donc +1. Verrous : `SetEntryLocked(triangleId, bool)` ; entrer dans un triangle verrouillé est un mur ; ce qui part de dedans n'est pas gêné. **Acquisition du triangle** : à l'entrée dans le monde, après `Teleport` et après `RestoreStateSnapshot`, le contrôleur prend le triangle donné par l'appelant s'il y en a un (surcharge additive `Teleport(position, triangleId)`), sinon l'échantillon sans état de P2. `CurrentTriangleId` entre dans l'instantané d'état, de façon additive. |
| P4 | **`WalkMeshComponent`** sur une entité : résout l'asset, l'installe dans `World.CollisionField` à l'entrée dans le monde, le retire à la sortie et à `Clear`, seulement si le champ est encore le sien. Si un champ est déjà posé par le code, ou si un second composant arrive, erreur avec contexte et rien n'est remplacé ; les segments et points de l'asset sont chargés dans `World.SegmentTriggers` (P10), chaque segment avec son `active`. Dessin de debug : triangles, murs, verrous, segments. |
| P5 | **Mode walk mesh du contrôleur**, actif quand le champ du monde est une walk mesh. Gravité et accroche au sol par coins sont coupées ; le pied est **sur le plan sous le centre**, plus un `GroundOffset` réglable (décalage entre le contact et la racine de l'entité). **Cap d'un pas** : à chaque pas, `h` est le cap de l'intention courante (plus le décalage de P8 pour une intention du joueur) ; sans intention, pas de pas et `CurrentHeading` ne change pas ; la déviation ne vaut que pour ce pas, le pas suivant repart de l'intention. **Pente** (`SlopeMode` : `None`, `Uniform`, `PerAxis`) : avec `n` la normale du triangle courant et `a`, `b` les deux axes horizontaux, `PerAxis` multiplie la composante `a` du déplacement par `|n_up| / √(n_a² + n_up²)` et la composante `b` par `|n_up| / √(n_b² + n_up²)` ; `Uniform` multiplie la longueur par `|n_up| / |n|` ; `None` ne change rien. **Déviation** (réglages : `ProbeAngle`, `DeflectStep`, `MaxPasses`, `ObstacleContactStops`, `FrontWallDeflects`) : à chaque passe, point candidat `c = p + déplacement(h)` ; trois sondes depuis `c` à la distance du rayon, gauche `h + ProbeAngle`, droite `h − ProbeAngle`, devant `h` ; chaque sonde marche (P3) depuis le triangle courant (mur gauche `WL`, droit `WR`, devant `WF` avec son côté `s`) et teste les obstacles à la position de la sonde (P9 : obstacle gauche `OL`, droit `OR`, devant `OF`, ce dernier compté seulement si `WF` est faux). Puis, dans cet ordre : (1) rien de touché : accepté ; (2) si `ObstacleContactStops` : un obstacle `OL`, `OR` ou `OF` touché : refusé, fin ; sinon aucune correction de devant ; (3) si `FrontWallDeflects` : si `WF` et ni `WL` ni `WR` : `h −= s × DeflectStep` ; sinon si `OF` et ni `OL` ni `OR` : `h −= DeflectStep` ; (4) si `WL` et `WR` : refusé, fin (deux obstacles de côté ne refusent pas) ; (5) si `WL` ou `OL` : `h −= DeflectStep` ; sinon si `WR` ou `OR` : `h += DeflectStep` ; puis passe suivante. Après `MaxPasses` passes sans acceptation : refusé. Accepté : le centre marche de `p` à `c` ; si cette marche touche un mur, refusé. Pas accepté : position, triangle et hauteur mis à jour en un bloc ; refusé : position inchangée. Le cap dévié **reste** le cap courant (`CurrentHeading`, public). L'orientation de l'entité n'est écrite par le contrôleur que si `OrientToHeading` est vrai. `MaxPasses` est ramené à 2 pour le pas suivant un contact avec un segment « sans glissement » (P10). Valeurs par défaut : `ProbeAngle` 45°, `DeflectStep` 11,25°, `MaxPasses` 16, `ObstacleContactStops` faux, `FrontWallDeflects` vrai. Les autres champs gardent la bissection d'ADR-0045. |
| P6 | **Pas, axe et points d'accroche.** `CharacterMotionSystem.FixedTimeStep` est réglable par les données du monde. Deux événements, `BeforeStep` et `AfterStep`, appelés une fois par pas fixe, dans le pas, sans allocation : le jeu y place ses scripts avant le mouvement et ses lectures après. `MoveTo` suit l'axe vertical de la politique, comme le contrôleur. Nouvelle politique **`Identity3dZUp`** (nom sérialisé `identity_3d_z_up`) : `Up` = Z, rendu identité (`DeriveRenderPosition` et `SnapRenderPosition` rendent la position telle quelle), contraintes par défaut d'`Identity3d` adaptées à Z ; test d'aller-retour par `CreateByName`. |
| P7 | **Aller à un point ou suivre une entité.** `MoveTo` gagne, de façon additive : un rayon d'arrivée (auquel s'ajoute le rayon du solide de la cible, branché en T3.1 quand les solides existent) ; la cible « entité » relue à chaque pas ; l'arrivée par saut à la cible quand la distance restante est sous un pas, ce saut passant en mode walk mesh par la marche de P3 (triangle mis à jour, refusé s'il touche un mur) ; `Cancel` sans arrivée. Le cap vers la cible est recalculé à chaque pas, puis dévié par P5. Pas de recherche de chemin. |
| P8 | **Décalage de cap de l'entrée** : `InputHeadingOffset` (radians) du contrôleur, ajouté au cap tiré de l'intention **seulement pour une intention du joueur**. Le contrôleur ne sait pas aujourd'hui d'où vient une intention (`CharacterMotionCommand.cs:32-40`, `SetMoveIntent` `:357-371`) : une surcharge additive `SetMoveIntent(Vector2 intent, MoveIntentSource source)` (`Player` ou `Other`, `Other` par défaut) porte l'origine ; `ApplyInputSnapshot` (`:535-537`) passe `Player` ; les commandes de `CharacterMotionSystem`, dont `MoveTo`, passent `Other`. Accélération et décélération infinies possibles (la vitesse est atteinte en un pas). |
| P9 | **Solides.** `SolidCylinderComponent` : `Radius`, `HalfHeight` (fenêtre verticale), `IsSolid`. Registre `World.Solids` (liste conservée, ajout et retrait à l'entrée et à la sortie du monde, vidé à `Clear` et `ClearEntities`). Le registre n'est consulté **qu'en mode walk mesh** ; l'étage champ en grille et un monde sans champ restent inchangés. En mode walk mesh, le contrôleur interroge d'abord la sonde du jeu `World.MovementObstacleProbe` si elle existe, **puis** le registre ; le jeu garde son emplacement, rien n'est remplacé. Le compte rendu de contact gagne `WalkMeshObstacles` : les solides touchés pendant le pas, sans doublon, dans l'ordre du premier contact (tableau conservé, sans allocation). En mode walk mesh, chaque sonde de P5 est testée à **sa propre position** : la sonde du jeu reçoit cette position comme position candidate (sens précisé pour ce mode dans ADR-0166), et le registre mesure depuis elle. Test cercle contre cercle : distance horizontale² de la sonde au centre de l'autre < ((rA + rB) / 2)² (`RadiusRule` réglable : moyenne ou somme), `rA` étant le rayon du `SolidCylinderComponent` du personnage qui bouge, sinon `CharacterControllerSettings.Radius`, et écart vertical dans la fenêtre. Les obstacles rendus par la sonde du jeu entrent eux aussi dans `WalkMeshObstacles`. **`Pushed`** : levé sur chaque solide de `WalkMeshObstacles`, une fois par pas, dans cet ordre, après la tentative (jamais depuis la sonde), seulement si le contrôleur a `RaisesPushOnContact`. Requête `TryFindInteractionTarget(entity, range, coneHalfAngle, maxVerticalGap, out target)` : parmi les solides interactifs, le plus proche en angle dans le cône, à une distance < `range` + rayon de l'entité. |
| P10 | **Segments déclencheurs.** `World.SegmentTriggers` : segments de l'asset et segments ajoutés à l'exécution (`Add`, `Move`, `SetActive`, `SetNoSlide`, `Remove`). Évalué **dans `RunStep`, juste après la mise à jour des contrôleurs**, pour chaque contrôleur avec `RaisesSegmentEvents` : **le contact se mesure depuis la position avant le pas**, la traversée de cette position au dernier point candidat (même refusé). Pour un segment actif : distance de la position au segment (pied de la perpendiculaire dans l'étendue du segment, sinon ignoré) sous le rayon ; événements `TouchBegin`, `Touching`, `TouchEnd`, `Crossed` (segment touché au sens ci-dessus, et changement de côté de sa droite entre la position et le candidat ; une traversée de la droite hors de l'étendue du segment ne compte donc pas ; un point exactement sur une extrémité compte), `Facing` (touché, et angle entre le cap et le vecteur qui va de la position au pied de la perpendiculaire ≤ `FacingHalfAngle`, réglage du système, 90° par défaut ; une position sur le segment compte comme face). Ordre stable : contrôleurs dans l'ordre d'enregistrement, segments par id croissant, puis `Crossed`, `TouchBegin`, `TouchEnd`, `Touching`, `Facing`. Un segment touché « sans glissement » ramène `MaxPasses` à 2 pour le pas suivant du contrôleur. |
| P11 | **Saut et échelle.** Le contrôleur gagne un **mode de déplacement externe** : tant qu'il est actif, ni gravité, ni champ, ni déviation ; la position est écrite par le déplacement. `JumpMove` : départ, point et triangle d'arrivée, nombre de pas N ; horizontal linéaire, vertical parabolique de hauteur réglable ; au pas N, position = cible, triangle = celui d'arrivée. `LadderMove` : deux extrémités, triangle à chaque bout, axe d'intention (avant/arrière ou gauche/droite), vitesse ; la position avance ou recule avec l'intention ; à une extrémité, le triangle est posé et le mode externe s'arrête. |
| P12 | **ADR en `Proposed`** (D5) : ADR-0164 asset, champ, suivi (P1 à P4) ; ADR-0165 mode walk mesh, pas, points d'accroche, axe, `MoveTo` (P5 à P8) ; ADR-0166 solides et interaction, qui précise ADR-0047 D1 (P9) ; ADR-0167 segments (P10) ; ADR-0168 saut et échelle (P11). |
| P13 | **Branche `chantier/walk-mesh`** depuis `main` `26254030`, égal au commit épinglé par le dépôt hôte. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/walk-mesh`**, créée depuis `main`. Ne jamais committer sur `main`.
- **Une seule tâche à la fois** (⏳ → 🚧 → ✅ / 🧪 / ⚠️), note de validation sous la tâche, **un commit par tâche** incluant ce fichier, message anglais `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : sinon ⚠️ Blocked, question dans « Points ouverts », **arrêt**.
- **Build** (`dotnet build CasaEngine.MonoGame.sln`, plus `CasaEngine.Editor.MonoGame.sln` dès que l'éditeur ou ses services sont touchés) et **tests** (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`) verts avant ✅.
- 🧪 si une vérification visuelle manque ; jamais de 🚧 en fin de session ; `git add` fichier par fichier.
- **Langue** : plan en français ; code, commits, docs, ADR en anglais. **Nommage** : aucun nom de jeu ni du projet qui utilise le moteur.
- **Non-régression** : champs en grille, bissection (ADR-0045), sonde du jeu (ADR-0047), `MoveTo` sur un monde Y vertical, contrôleur hors walk mesh : les tests existants passent **sans changer leurs attentes**.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; états GPU restaurés ; runtime sans dépendance à l'éditeur ; sérialisation additive ; debug draw pour toute fonction de collision (§9.6).

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked (définitions dans `ai-agent/plan-template.md`).

## Validation globale

- Builds des deux solutions : 0 erreur, aucun nouvel avertissement par rapport à `26254030`.
- `dotnet test` : tout vert, allocation comprise ; nombre de tests noté.
- Samples existants de la zone (personnage sur champ en grille, navigation) lancés sans erreur.
- `Projects/WalkMeshSample` : capture et journal propres ; 🧪 jusqu'au regard de l'auteur.
- Vérificateur neuf : CONFIRMED.

---

## Phase 1 — Asset, champ, suivi

### ✅ T1.1 — Asset `.walkmesh`

- Objectif : P1. Fichiers : `CasaEngine/Framework/Scene/WalkMeshes/WalkMeshAsset.cs`, `Framework/Assets/Loaders/WalkMeshAssetLoader.cs`, `AssetLoaderRegistry.cs`, `Constants.cs`, `CasaEngine.Tests/Physics/WalkMeshAssetTests.cs`.
- Validation : chargement valide en `ccw` et en `cw` ; un maillage dont un triangle ne suit pas l'enroulement déclaré est refusé ; une erreur testée par règle de P1 ; build ; tests verts.
- Commit : `feat(physics): load a walk mesh asset`

> Note (2026-11-30) : `WalkMeshAsset` (`Framework/Scene/WalkMeshes/`), `WalkMeshAssetLoader`, extension `.walkmesh` (`Constants.FileNameExtensions.WalkMesh`) et enregistrement dans `AssetLoaderRegistry` ; le type d'asset `walkmesh` est déduit de l'extension, comme les autres assets. Choix de forme que P1 laisse ouverts : un triangle porte `indices`, `neighbors`, `id`, `flags` ; un voisin est un **index dans le tableau des triangles** (pas un id) ; `up_axis` est obligatoire ; les ids (triangles, segments, points) sont des entiers >= 0, uniques dans leur liste ; segment de longueur nulle = extrémités identiques ; triangle vertical = composante de la normale sur l'axe haut <= 1e-5 de sa longueur ; un voisin qui longe l'arête partagée dans le même sens (triangles qui se recouvrent) est refusé en plus des règles de P1. Validation : 31 tests `WalkMeshAssetTests` verts (ccw, cw, Y et X vertical, une erreur testée par règle, chargeur, registre) ; `dotnet build CasaEngine.MonoGame.sln` 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` 9091/9091.

### ✅ T1.2 — Champ et localisateur

- Objectif : P2 et P3 (hors contrôleur). Fichiers : `CasaEngine/Engine/Physics/WalkMeshCollisionField.cs`, `WalkMeshLocator.cs`, `ICollisionField.cs` (`TriangleId`), tests.
- Validation : maillages de test (plat, pente, deux étages superposés, murs, verrou) : hauteur et normale à 1e-4 ; triangle d'arrivée ; côté du mur, dont un mur exactement perpendiculaire (+1) ; verrou ; point juste sous l'étage du haut qui rend l'étage du bas ; sol au-delà de `maxDropDistance` qui rend `HasGround` faux ; segment de longueur nulle refusé au chargement ; aucune allocation.
- Commit : `feat(physics): sample and walk a triangle walk mesh field`

> Note (2026-11-30) : `WalkMeshCollisionField` (`Engine/Physics/`) construit depuis un `WalkMeshAsset` : grille de recherche des boîtes de triangles (tableaux compressés, sans allocation à l'échantillonnage), plan le plus proche sous le point puis plus petit id, tag `walkmesh:<id>` précalculé, `IsWalkable` vrai quand il y a du sol. `GroundSample.TriangleId` additif (−1 par défaut, stocké en complément pour que `default` rende −1 ; surcharge de constructeur avec l'id). `WalkMeshLocator` (propriété `Locator` du champ, qui porte les verrous) : `TryWalk(fromTriangleId, from, to, out WalkResult)` ; `WalkResult` = `Arrived`, `TriangleId`, `GroundHeight`, `WallEdge`, `WallSide`. Choix que P2/P3 laissent ouverts : les ids de l'API sont les ids du triangle (pas les index) ; axes horizontaux `a`, `b` = les deux axes qui suivent l'axe haut dans l'ordre cyclique X, Y, Z (repère direct (a, b, haut), donc `ccw` reste `ccw` dans le plan (a, b)) ; hors de son triangle, la marche sort par le bord que le segment départ-arrivée franchit en premier (le plus petit bord en cas d'égalité), et le bord qu'on vient de franchir n'est pas retesté dans le triangle d'entrée (pas d'aller-retour sur un point à la limite de l'arrondi) ; un id inconnu donné à `TryWalk`/`SetEntryLocked` lève une `ArgumentException` (erreur de programmation). La normale rendue est celle du plan côté haut, quel que soit l'enroulement. Validation : 24 tests `WalkMeshCollisionFieldTests` (plat, pente, deux étages, plans confondus, `cw`, Y vertical, grille 20x20, murs dont le perpendiculaire +1 et le côté −1, verrou, id inconnu, segment de longueur nulle refusé, aucune allocation sur 1000 échantillons et marches) ; `dotnet build CasaEngine.MonoGame.sln` 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` 9115/9115 (un premier passage complet avait montré 1 échec sur `ShowHideSpriteCutsceneActionsTests.AnEntityWithoutASpriteRoot_FailsThePlayNamingIt`, test non lié, vert seul et au passage complet suivant : instabilité préexistante à surveiller).

### ✅ T1.3 — `WalkMeshComponent`, debug draw, ADR-0164

- Objectif : P4, ADR-0164, doc `docs/engine/`. Fichiers : le composant et son JSON, le dessin de debug (modèle `PhysicsDebugViewRendererComponent`), ADR, index, doc, tests.
- Validation : installation, retrait, `Clear`, second composant refusé ; champ posé par le code avant l'entrée : erreur, champ du code intact après la sortie ; segments inactifs chargés inactifs ; contrôle de nommage.
- Commit : `feat(physics): install a walk mesh in a world`

> Note (2026-11-30) : `WalkMeshComponent` (`Framework/Scene/Entities/Components/`, propriété sérialisée `walk_mesh`, nom ou id de l'asset) résout l'asset à `InitializeWithWorld`, pose le champ dans `World.CollisionField` et charge les segments et points dans `World.SegmentTriggers`. Retrait à `Detach` (sortie de l'entité, `ClearEntities`) : le champ seulement s'il est encore celui du composant, chaque segment et point seulement s'il est encore l'objet chargé ; `World.Clear` vide `SegmentTriggers`. Champ déjà posé (code ou second composant) ou id de segment ou de point déjà pris : `InvalidOperationException` avec le contexte (le monde la journalise et n'ajoute pas l'entité), rien n'est remplacé, vérifié avant toute écriture. Choix que le plan laisse ouverts : `World.SegmentTriggers` n'existant pas avant T4.1, la classe `SegmentTriggerSystem` (`Framework/Scene/WalkMeshes/`, T4.1 y ajoutera l'évaluation des événements) est créée ici avec les seules données et leurs éditions (`Add`, `Move`, `SetActive`, `SetNoSlide`, `Remove`, segments triés par id, points) ; les points y sont aussi chargés (P4), sans effet de collision. Dessin de debug : `WalkMeshCollisionField.DrawDebug` (arêtes partagées une fois en vert, murs en rouge, étoile jaune sur les triangles verrouillés) et `SegmentTriggerSystem.DrawDebug` (actif cyan, sans glissement magenta, inactif gris), appelés par `PhysicsDebugViewRendererComponent.DrawWalkMesh`. ADR-0164 en `Proposed` (P1 à P4), indexée ; doc `docs/engine/walk-mesh.md`, indexée dans `docs/README.md`. Validation : 15 tests `WalkMeshComponentTests` (installation, `ClearEntities`, `Detach` puis nouvelle entrée, réinitialisation, `Clear`, second composant refusé, champ du code refusé et intact après la sortie, id de segment déjà pris, asset absent ou de mauvais type, segment déplacé retiré et segment remplacé conservé, aller-retour JSON et `Clone`, debug draw avec et sans verrou, système de segments) ; `dotnet build` des deux solutions 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` 9130/9130 ; contrôle de nommage (nom de jeu, décompilation) sur les fichiers et le diff : rien.

## Phase 2 — Contrôleur, pas, axe

### ✅ T2.1 — Mode walk mesh du contrôleur

- Objectif : P5 et l'acquisition du triangle de P3. Fichiers : `CharacterControllerComponent.cs`, `CharacterControllerSettings.cs`, la structure d'instantané, tests `CasaEngine.Tests/Physics/CharacterControllerWalkMeshTests.cs`.
- Validation (les obstacles de ces tests passent seulement par `World.MovementObstacleProbe`, le registre n'existant qu'en T3.1) : valeurs attendues tirées des règles de P5 : mur de face exactement perpendiculaire (côté +1) ; mur en biais sur deux pas de suite avec la même intention (chaque pas repart de l'intention) ; mur devant et mur de côté (pas de correction de devant, correction de côté) ; obstacle devant et obstacle de côté (idem) ; mur à gauche et obstacle à droite (−`DeflectStep`) ; deux murs de côté (refus) ; deux obstacles de côté (pas de refus) ; `ObstacleContactStops` ; un obstacle de sonde placé à une distance précalculée, touché ou non selon la sonde ; pente en `PerAxis` (composantes réduites de leurs facteurs) et en `Uniform` ; obstacle avec `ObstacleContactStops` vrai et faux, `FrontWallDeflects` faux ; téléport entre deux étages superposés avec et sans triangle donné ; instantané restauré ; aucun test existant modifié.
- Commit : `feat(physics): walk a character controller on a walk mesh`

> Note (2026-11-30) : mode walk mesh dans `CharacterControllerComponent` (classe passée `partial`, logique dans `CharacterControllerComponent.WalkMesh.cs`), actif quand `World.CollisionField` est une `WalkMeshCollisionField` ; l'axe haut et les axes horizontaux (a, b) sont ceux de la walk mesh, pas ceux de la politique d'espace (l'alignement sur la politique vient avec `Identity3dZUp`, T2.2). Réglages additifs de `CharacterControllerSettings` (copie, `Load`, sérialiseur de l'éditeur) : `GroundOffset`, `SlopeMode` (`None`/`Uniform`/`PerAxis`), `ProbeAngle` et `DeflectStep` en **radians** (π/4 et π/16), `MaxPasses` 16, `ObstacleContactStops`, `FrontWallDeflects`, `OrientToHeading`. API : `CurrentTriangleId`, `CurrentHeading`, `Teleport(position, triangleId)` (id inconnu : `ArgumentException`), `WalkMeshCollisionField.GetTriangleNormal` et `GetSurfaceTag` ; `CharacterControllerStateSnapshot` gagne, de façon additive, `CurrentTriangleId` (−1 par défaut) et `CurrentHeading` (le cap n'est pas demandé par P3 mais est de l'état ; JSON ancien relu avec −1 et 0). Acquisition du triangle : à `Teleport`, à `RestoreStateSnapshot` et au premier `Update` qui trouve la walk mesh (ou une autre walk mesh) : triangle donné s'il existe, sinon échantillon sans état à la hauteur de la racine moins `GroundOffset` plus 1e-3 ; la racine est posée sur le plan. **Choix que P5 laisse ouverts** : (1) le cap croît dans le sens **horaire** vu depuis +haut, zéro sur l'axe a, direction(h) = a cos h − b sin h, parce que c'est le sens pour lequel la correction du mur de face (`h −= s × DeflectStep`, s = côté du mur d'après l'ordre des sommets) tourne vers la direction de l'arête, donc le long du mur, sur un maillage `ccw` (avec un cap antihoraire, un mur perpendiculaire fait osciller le cap entre 0 et −DeflectStep jusqu'à `MaxPasses`) ; la sonde « gauche » de P5 (`h + ProbeAngle`) est donc physiquement à droite et le code l'appelle sonde « plus » ; (2) la vitesse d'un pas est `|intention| × MaxHorizontalSpeed`, atteinte à `Acceleration` (infinie : en un pas), sans intention pas de pas ; (3) les sondes marchent depuis la position du pas (dans le triangle courant) jusqu'au point de sonde ; la sonde du jeu reçoit ce point avec la hauteur du plan d'arrivée plus `GroundOffset` (hauteur de la racine si la marche touche un mur) ; (4) une passe qui ne change pas le cap met fin à la boucle (les passes suivantes seraient identiques) : pas refusé ; (5) en pas refusé le cap final de la boucle reste `CurrentHeading` ; (6) la gravité, le saut et le dash ne sont pas traités dans ce mode. `LastContact` : déplacement demandé (première passe) et réalisé, drapeaux « raccourci » par axe, pas d'obstacle (le compte rendu `WalkMeshObstacles` vient en T3.1). Validation : 30 tests `CharacterControllerWalkMeshTests` (mur de face perpendiculaire côté +1 en une passe et jusqu'à −π/4, mur en biais côté −1 et cap qui repart de l'intention, mur devant + mur de côté, mur devant + mur du côté opposé, deux murs de côté refusés, `FrontWallDeflects` faux, obstacle devant, devant + côté, mur + obstacle, deux obstacles de côté, `ObstacleContactStops` vrai et faux, positions données à la sonde, obstacle à distance précalculée touché ou non, pente `PerAxis`/`Uniform`/`None`, franchissement d'arête, sans intention, orientation, téléport entre deux étages avec et sans triangle, téléport avant l'installation, instantané restauré et ancien JSON, réglages, aucune allocation) ; `dotnet build` des deux solutions 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` 9160/9160 (9130 + 30), aucun test existant modifié ; contrôle de nommage sur le diff : rien. Non testé : un pas dont les sondes passent mais dont la marche du centre touche un mur (cas à maillage non convexe), le code l'implémente (P5) sans test dédié.

### ✅ T2.2 — Pas des données, points d'accroche, `Identity3dZUp`, `MoveTo`, cap d'entrée

- Objectif : P6, P7, P8. Fichiers : `CharacterMotionSystem.cs`, le format du monde (pas fixe), `SimulationSpacePolicy.cs`, `CharacterMoveToOptions.cs`, `CharacterControllerSettings.cs`, tests.
- Validation : `BeforeStep` et `AfterStep` une fois par pas, dans l'ordre ; nombre de pas pour un temps donné ; `CreateByName("identity_3d_z_up")` aller-retour ; `MoveTo` sur Z vertical (point, entité qui bouge, rayon d'arrivée sans solide, saut final qui franchit un bord de triangle avec le bon `CurrentTriangleId`, saut final refusé par un mur, `Cancel`) et non-régression Y vertical ; décalage de cap : `SetMoveIntent(…, Player)` et `ApplyInputSnapshot` sont tournés, un `MoveTo` avec un décalage non nul atteint quand même sa cible. Fichiers en plus : `CharacterMotionCommand.cs`, `CharacterControllerComponent.cs`.
- Commit : `feat(motion): step characters at a data-driven fixed step in any up axis`

> Note (2026-11-30) : **Pas et hooks** : `CharacterMotionSystem` gagne les événements `BeforeStep` et `AfterStep` (`Action<float>`, argument = durée du pas), levés une fois par pas dans `RunStep` (début, avant les commandes ; fin, après les contrôleurs, les ponts d'animation et le retrait des requêtes terminées) ; en pas variable (`FixedTimeStep` = 0) un pas est la frame entière. Le pas fixe se règle par les données du monde : `World.CharacterMotionFixedTimeStep` (transmis à `CharacterMotion.FixedTimeStep`), clé `character_motion_fixed_step` écrite seulement si > 0 et relue seulement si présente (un monde sans la clé garde la valeur posée par le code). **`Identity3dZUp`** : `Identity3dZUpSimulationSpacePolicy` (nom `identity_3d_z_up`, `SimulationSpacePolicyNames.Identity3dZUp`), `Up` = Z, rendu et `SnapRenderPosition` identité, aucune contrainte (celles d'`Identity3d` n'en posent pas, il n'y a donc pas d'axe à adapter) ; `CreateByName` l'accepte. **`MoveTo`** : les axes horizontaux viennent du contrôleur (`GetMotionAxes`, interne : axes de la walk mesh en mode walk mesh, sinon axes de la politique), l'intention est `(h1·d, −h2·d)`, ce qui redonne `(X, −Z)` en Y vertical ; options additives `ArrivalRadius` (> 0 remplace `StoppingDistance`, le rayon du solide cible s'y ajoutera en T3.1) et `JumpToTargetWithinStep` (faux par défaut, mode walk mesh seulement : quand la distance horizontale restante est sous un pas, `MaxHorizontalSpeed` × durée du pas, le contrôleur marche la walk mesh droit vers la cible par `TryJumpOnWalkMesh`, triangle d'arrivée posé, refusé s'il touche un mur, et la requête continue alors à avancer ; l'intention est alors toujours de pleine longueur) ; surcharge `MoveTo(entité, entité cible, options, owner)` qui relit la position de la cible à chaque pas et se termine sans arrivée si la cible perd sa racine (ajoutée à la classe `CharacterMotionSystem`, pas à `ICharacterMotionService`, pour ne pas casser un implémenteur externe) ; `Cancel` existant, sans arrivée. **Cap d'entrée** : `MoveIntentSource` (`Other` par défaut, `Player`), `SetMoveIntent(Vector2, MoveIntentSource)` (la surcharge à un argument passe `Other`), `ApplyInputSnapshot` passe `Player`, les commandes de `CharacterMotionCommand` passent `Other`, `Stop` remet `Other` ; `CharacterControllerSettings.InputHeadingOffset` (radians, 0 par défaut, copie, `Load` et sérialiseur de l'éditeur) est ajouté au cap tiré d'une intention `Player`, **en mode walk mesh seulement** (hors de ce mode il n'y a pas de cap) ; l'origine de l'intention entre dans `CharacterControllerStateSnapshot` (`MoveIntentSource`, additif, ancien JSON relu en `Other`). **Choix ouverts** : les axes de `MoveTo` suivent la walk mesh et non la politique quand les deux diffèrent (ils coïncident dans l'usage prévu) ; un `Destination` de requête suivie est la dernière position lue de la cible. Validation : 21 tests ajoutés (19 `CharacterMotionWalkMeshTests` : hooks dans l'ordre avec positions avant et après chaque pas, nombre de pas et reste reporté, aucune allocation des hooks sur 992 pas, pas fixe lu et écrit dans les données du monde, `MoveTo` en Z vertical sur les deux axes, rayon d'arrivée sans solide, cible qui bouge, cible sans racine, saut final qui franchit la diagonale avec `CurrentTriangleId` = 11, saut final loin de la cible, saut final refusé par un mur, `Cancel`, non-régression Y vertical, option négative refusée, décalage de cap pour `Player`, `Other` et `ApplyInputSnapshot`, `MoveTo` avec décalage non nul qui atteint sa cible, instantané et JSON, réglage ; 2 dans `SimulationSpacePolicyTests` : aller-retour `CreateByName('identity_3d_z_up')` et valeurs de la politique) ; `dotnet build` des deux solutions 0 erreur, aucun avertissement sur les fichiers touchés ; `dotnet test` 9181/9181 (9160 + 21), aucune attente d'un test existant modifiée ; contrôle de nommage sur le diff : rien.

### ✅ T2.3 — ADR-0165 et doc

- Commit : `docs(adr): record the walk mesh controller mode and the motion step`

> Note (2026-11-30) : ADR-0165 en `Proposed` (`docs/decisions/0165-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md`, indexée) : P5 (mode walk mesh, acquisition du triangle, sens du cap, pas, pente, déviation), P6 (pas fixe des données, `BeforeStep` et `AfterStep`, `identity_3d_z_up`), P7 (`MoveTo` à un point ou une entité, `ArrivalRadius`, `JumpToTargetWithinStep`), P8 (`InputHeadingOffset`, `MoveIntentSource`), écrite d'après le code de T2.1 et T2.2 (angles en radians, cap horaire, passe sans changement de cap qui termine la boucle) ; les solides et le compte rendu de contact sont renvoyés à ADR-0166. `docs/engine/walk-mesh.md` gagne les sections mode du contrôleur, pas fixe et hooks, `MoveTo` ; `docs/README.md` et `ai-agent/README.md` mis à jour. Aucun code touché : pas de build ni de test relancés ; contrôle de nommage (nom de jeu, décompilation) sur le diff : rien.

## Phase 3 — Solides et interaction

### ⏳ T3.1 — Solides, registre, `Pushed`

- Objectif : P9 (solides). Fichiers : `CasaEngine/Framework/Scene/Entities/Components/SolidCylinderComponent.cs`, `World.cs` (`Solids`), `CharacterControllerComponent.cs`, tests.
- Validation : contact, fenêtre verticale, `IsSolid` faux, règle des rayons, `Pushed` une fois par pas et seulement avec `RaisesPushOnContact` ; deux solides touchés dans un pas : `Pushed` sur les deux, dans l'ordre du premier contact ; distance mesurée depuis chaque sonde avec `rA` du personnage ; rayon d'arrivée de `MoveTo` augmenté du rayon du solide cible (P7) ; monde à champ en grille avec des solides : résultat inchangé (registre ignoré) ; sonde du jeu et solides ensemble, la sonde du jeu consultée d'abord ; un test existant de sonde du jeu inchangé ; ordre stable ; aucune allocation.
- Commit : `feat(physics): block characters with solid cylinders`

### ⏳ T3.2 — Interaction et ADR-0166

- Fichiers : la requête (dans le registre de solides), tests, ADR-0166, doc.
- Validation : le plus proche dans le cône ; hors portée ; hors cône ; rayon ajouté à la portée ; écart vertical.
- Commit : `feat(physics): find the interaction target in front of a character`

## Phase 4 — Segments

### ⏳ T4.1 — Segments déclencheurs et ADR-0167

- Objectif : P10. Fichiers : `CasaEngine/Framework/Scene/WalkMeshes/SegmentTriggerSystem.cs`, `World.cs`, `CharacterMotionSystem.cs` (appel dans `RunStep`), `CharacterControllerComponent.cs` (position avant le pas, candidat, `MaxPasses` réduit), tests, ADR-0167.
- Validation : séquence exacte d'événements pour deux personnages et deux segments dans un pas ; pas refusé (candidat différent de la position finale) qui traverse quand même ; traversée de la droite hors des extrémités : pas de `Crossed` ; traversée exactement sur une extrémité : `Crossed` ; `Facing` de chaque côté d'un segment ; segment inactif ; segment déplacé ; « sans glissement » au pas N qui limite la déviation à deux passes au pas N+1 ; aucune allocation.
- Commit : `feat(physics): raise segment trigger events from walking characters`

## Phase 5 — Saut et échelle

### ⏳ T5.1 — Mode externe, `JumpMove`, `LadderMove`, ADR-0168

- Objectif : P11. Fichiers : `CharacterControllerComponent.cs` (mode externe), `CasaEngine/Framework/Scene/CharacterMotion/JumpMove.cs`, `LadderMove.cs`, tests, ADR-0168.
- Validation : l'arc atteint la cible en exactement N pas avec le triangle d'arrivée ; ni gravité ni accroche au milieu ; l'échelle avance et recule avec l'intention et pose le triangle à chaque bout.
- Commit : `feat(motion): jump to a point and climb a ladder`

## Phase 6 — Éditeur, sample, validation

### ⏳ T6.1 — Aperçu dans l'éditeur

- Objectif : un document en lecture seule pour un `.walkmesh` (triangles, murs, segments), sur le modèle des aperçus d'assets existants (ADR-0120). Fichiers : `CasaEngine.EditorServices/` et `CasaEngine.Editor/` selon ce modèle, tests de services.
- Validation : build de `CasaEngine.Editor.MonoGame.sln` ; test de services qui ouvre le document d'un asset de test ; l'éditeur n'est pas lancé par l'agent : 🧪 pour le regard.
- Commit : `feat(editor): preview a walk mesh asset`

### ⏳ T6.2 — `Projects/WalkMeshSample`

- Objectif : walk mesh générée (deux niveaux reliés par une pente, murs, un verrou), personnage piloté au clavier, deux personnages scriptés, solides, un segment, un saut, une échelle ; générateur déterministe et test d'octets.
- Validation : test de données ; lancement par `tools/run-launcher.ps1` du dépôt hôte, journal propre, capture ; 🧪 jusqu'au regard de l'auteur.
- Commit : `feat(samples): walk characters on a walk mesh`

### ⏳ T6.3 — Validation globale

- Commit : `docs(tasks): close the walk mesh plan`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Contrôle de nommage commit par commit avec le motif large du dépôt hôte. | toutes |
| O2 | Sens du cap du mode walk mesh (horaire, retenu en T2.1, voir la note) : à confirmer par l'auteur ou par la mesure contre le jeu, car il fixe l'effet de la correction du mur de face sur un maillage `ccw` ou `cw`. Non bloquant. | T2.1, T2.2, T6.2 |

## Hors périmètre

- Recherche de chemin sur la walk mesh.
- Forme triangulée dans le moteur physique (ADR-0006).
- Édition d'une walk mesh dans l'éditeur.
- Les règles propres à un jeu : ce que déclenche un segment, qui parle, quand un combat part.
