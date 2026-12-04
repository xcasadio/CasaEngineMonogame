# Plan agent IA — Champ de collision et de navigation triangulaire

Plan d'exécution du chantier esquissé en phase 3 de [video-audio-and-voice-lifetime-tasks.md](video-audio-and-voice-lifetime-tasks.md) (« champ de collision triangulaire derrière `ICollisionField`, précédé d'une étude de format »). L'étude de format a été faite hors de ce dépôt ; ses besoins sont reformulés ici de façon générique.
Les décisions D1 → D7 ci-dessous ont été arbitrées avec l'auteur le 2026-11-26 : **ce plan les applique, il ne les rediscute pas**. Les décisions D8 → D14 ont été prises par l'agent pendant l'exécution, en l'absence de l'auteur et sur sa consigne (« choisir l'option la plus simple et la plus générique et la consigner ») ; chacune est reprise dans un ADR.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Ajouter au moteur un champ de collision/navigation défini par un maillage de triangles posé sur un plan horizontal : échantillonnage du sol, voisinage entre triangles, glissement le long des arêtes, poussée d'un acteur circulaire hors des arêtes, activation dynamique de triangles et de groupes, filtrage par classe d'acteur, hauteur interpolée sur les triangles inclinés. Le tout reste générique et analytique (ADR-0006 : un champ n'est jamais cuit en corps physique).

## État vérifié du dépôt (2026-11-26, `main` = `f5a4ea5f`)

| Sujet | Constat |
|---|---|
| `ICollisionField` | `TrySampleGround(pos, maxDrop, out GroundSample)` + surcharge à masque dont le défaut ignore le masque (`CasaEngine/Engine/Physics/ICollisionField.cs`). O(1), sans allocation, le champ ne crée pas de corps. |
| `GroundSample` | `HasGround`, `GroundHeight`, `Normal`, `IsWalkable`, `SurfaceTag`. |
| `HeightGridCollisionField` | Grille régulière ; axe haut au choix parmi ±X, ±Y, ±Z ; pas de normale de pente ; pas de surcharge à masque. |
| `World` | `CollisionField` et `MovementObstacleProbe` non sérialisés (« a field comes from code or from converted data, never from the world file ») ; `Clear()` les retire, `ClearEntities()` non (`World.cs:81-98`, `:191-192`). |
| `CharacterControllerComponent` | Étage « champ » : 4 coins d'empreinte testés à pied + `StepHeight` ; bloqué si pas de sol, sol non marchable ou trop haut ; avance au contact (ADR-0045), axe par axe ; sonde d'obstacles d'abord (ADR-0047). `WalkabilityMask` (défaut 0). Sol depuis le champ : maximum des 4 coins (`TryUpdateGroundFromField`). |
| Assets binaires | Modèle `MdecVideoAsset` + `MdecVideoAssetLoader` (`IAssetLoader`, extension dans `Constants.FileNameExtensions`, enregistrement dans `AssetLoaderRegistry`). Importeurs d'éditeur dans `CasaEngine.EditorServices` (ex. `Tiled/TiledMapImporter.cs`). |
| Débogage | `IPhysicsDebugDrawer` est dans `CasaEngine.Engine.Physics` ; `PhysicsDebugViewRendererComponent` dessine le monde physique puis la sonde d'obstacles, pas le champ. |
| Absent | Maillage triangulaire, voisinage/arêtes, activation dynamique, normale de pente, masque par classe dans un champ, poussée par rayon, debug du champ (recherche `TriangleMesh`, `Navmesh`, `MeshCollider` : aucune occurrence dans `CasaEngine/`). |
| ADR | Dernier numéro sur `main` : 0161. Les numéros 0160 à 0164 existent déjà sur d'autres branches du dépôt (`git log --all -- docs/decisions/016*`) : ce chantier numérote à partir de **0165** pour éviter toute collision. |

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | (Q1) Requête de mouvement **à état** (indice de triangle courant) en plus de `ICollisionField`, utilisée par un nouveau mode du contrôleur. |
| D2 | (Q2) Arithmétique flottante (`float`), tolérance explicite et documentée. |
| D3 | (Q3) Format d'asset binaire générique, versionné, avec lecteur runtime validant, écrivain et importeur côté éditeur. |
| D4 | (Q4) Une seule surface par point horizontal en v1 : la construction rejette deux triangles dont les intérieurs se recouvrent ; sur une arête ou un sommet partagé, le triangle d'indice le plus petit est retenu (politique déterministe). |
| D5 | (Q5) Masque 8 bits par triangle ; filtre mutable du champ ; masque bloquant fourni par requête, propre à la classe d'acteur (par exemple « joueur » / « autres »). |
| D6 | (Q6) `TriangleMeshCollisionField` + `ITriangleFieldMover`, dans `CasaEngine/Engine/Physics` (espace de noms `CasaEngine.Engine.Physics`). |
| D7 | (Q7) Activation dynamique par triangle et par groupe ; état dans le champ, non sérialisé ; le monde (ou le jeu) le restaure par un instantané. |
| D8 | (agent) Axe haut au choix parmi ±X, ±Y, ±Z comme `HeightGridCollisionField` (défaut `Vector3.Up`) ; hauteur = produit scalaire avec l'axe haut, comme le contrôleur. |
| D9 | (agent) L'échantillonnage rapporte le sol quel que soit l'état d'activation ; `IsWalkable` = pente marchable ET triangle actif ET groupe actif ET (surcharge à masque) non bloqué par le masque. |
| D10 | (agent) Règle de blocage : `(masque du triangle & filtre du champ & masque de l'acteur) != 0`. Filtre initial `0xFF`. Le contrôleur passe l'octet bas de `WalkabilityMask`. |
| D11 | (agent) Asset `CollisionTriangleMesh`, immuable et partageable, extension `.collisionMesh` ; le champ est une instance par monde qui porte l'état mutable. |
| D12 | (agent) Le monde ne sérialise pas de référence au champ (règle existante de `World.CollisionField` conservée) : le jeu charge l'asset par l'`AssetContentManager` et installe le champ. |
| D13 | (agent) Contrôleur : réglage `FieldMoveMode` (`Footprint` par défaut, `TriangleMover`), clé sérialisée additive `field_move_mode`. |
| D14 | (agent) Importeur d'éditeur : Wavefront OBJ (triangles seulement, groupes `g`/`o`), voisinage déduit de la géométrie. |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/triangle-collision-field`**, créée depuis `main` (`f5a4ea5f`), dans un worktree séparé. Ne jamais committer sur `main`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée.
- **Build obligatoire** avant ✅ dès que du code est touché ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`.
- Chemins chauds : aucune allocation, aucun LINQ, aucune closure (§9.3). Débogage dessiné pour toute nouvelle collision (§9.6). Séparation runtime/éditeur (§9.9). Formats d'asset stables et validés (§9.7).
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : tous les tests passent, dont ceux du champ (construction, format, voisinage, index, échantillonnage, localisation, glissement, poussée, activation, masques, contrôleur).
- Smoke manuel : démo « Triangle collision field » de `CasaEngine.Demos` ; un pion marche, glisse le long des bords, change de triangle, monte une rampe ; un groupe s'active et se désactive ; le debug physique montre le maillage.
- Résultat (2026-11-26, après T6.3) : les deux solutions ont été construites avec 0 erreur ; `dotnet test` a réussi 8944 tests sur 8944. Le smoke n'est que partiel : le pion a monté la rampe en marche automatique et la vue de debug était visible sur une capture. Les entrées clavier et manette et la bascule de la rampe ne sont pas testées.

---

## Phase 0 — Cadrage

### ✅ T0.1 — Relire le code et figer l'API

- Objectif : confirmer les fichiers et signatures de l'état vérifié ; produire la liste exacte des points d'extension.
- Sources : `ICollisionField.cs`, `HeightGridCollisionField.cs`, `CharacterControllerComponent.cs`, `CharacterControllerSettings.cs`, `World.cs`, `PhysicsDebugViewRendererComponent.cs`, `AssetLoaderRegistry.cs`.
- Validation : note de revue dans ce plan ; décisions D1–D14 consignées.
- Commit : `docs(plan): lock triangle field decisions`
- Note de revue (2026-11-26) — points d'extension confirmés :
  - `ICollisionField` : implémenter `TrySampleGround(in Vector3, float, out GroundSample)` et redéfinir la surcharge à masque `TrySampleGround(in Vector3, float, uint, out GroundSample)` ; convention du sol accepté `0 <= hauteur(pos) - sol <= maxDrop` conservée. Un `DrawDebug(IPhysicsDebugDrawer)` peut être ajouté comme membre par défaut (même espace de noms).
  - `CharacterControllerComponent` : `MoveWithCollisions` → `ResolveHorizontalDisplacementAgainstField` (sonde puis champ, axe par axe) ; `UpdateGround` → `TryUpdateGroundFromField` → `TryProbeFieldMaxGroundHeight` (4 coins) ; `Teleport` et `RestoreStateSnapshot` sont les points de remise à zéro de l'indice de triangle mis en cache. Le chemin champ exige `World.PhysicsWorld` et un `CollisionComponent` capsule ou boîte.
  - `CharacterControllerSettings` : tout nouveau réglage entre dans le constructeur de copie, `Load(JObject)` (clé snake_case) et `Validate()`.
  - `World` : `CollisionField` reste non sérialisé ; `Clear()` le remet à `null`, `ClearEntities()` non.
  - `PhysicsDebugViewRendererComponent.RenderForView` : `DrawDebugWorld` puis `DrawMovementObstacleProbe` ; le dessin du champ s'ajoute à la suite.
  - Assets : `IAssetLoader` (`LoadAsset`, `IsFileSupported`), extension dans `Constants.FileNameExtensions`, enregistrement dans `AssetLoaderRegistry`.
  - Build de référence `CasaEngine.MonoGame.sln` sur la branche : 0 erreur.

### ✅ T0.2 — ADR de l'architecture (D1, D2, D4, D6, D8, D9)

- Objectif : un ADR du moteur couvrant le champ analytique à voisinage, l'arithmétique, la politique de couche unique, l'axe haut et la sémantique d'échantillonnage.
- Fichiers : `docs/decisions/0165-…md`, `docs/decisions/README.md`.
- Validation : ADR indexé.
- Commit : `docs(adr): record the triangle collision field architecture`
- Validation : ADR-0165 écrit et indexé dans `docs/decisions/README.md`.

## Phase 1 — Modèle de données et asset

### ✅ T1.1 — Structure de maillage

- Objectif : sommets, triangles (sommets, voisins `-1` = aucun, groupe, masque, tag de surface), groupes ; construction immuable validée ; plan par triangle ; emprise horizontale.
- Fichiers : `CasaEngine/Engine/Physics/CollisionTriangleMesh.cs`, tests.
- Validation : tests de construction ; rejet des triangles dégénérés, des voisins asymétriques ou sans arête commune, des indices hors bornes, des recouvrements (D4).
- Commit : `feat(physics): add the collision triangle mesh`
- Validation : `CollisionTriangleMeshTests` 11/11. Choix de l'agent : l'axe haut est porté par le maillage (la validation projette sur le plan horizontal) ; voisin k = triangle de l'autre côté de l'arête (sommet k → sommet (k+1)%3) ; deux voisins partagent l'arête si leurs extrémités coïncident horizontalement à la tolérance près (les hauteurs peuvent différer, ce qui permet une marche) ; les deux sens d'enroulement sont acceptés ; groupes = plus grand indice + 1.

### ✅ T1.2 — Format d'asset, lecteur et écrivain (D3, D11)

- Objectif : format binaire versionné ; lecture validante au runtime (`IAssetLoader`) ; écriture côté éditeur (`CasaEngine.EditorServices`).
- Validation : aller-retour d'un maillage ; fichier tronqué, magie ou version invalide rejetés par une `InvalidDataException` nommant le fichier et le champ.
- Commit : `feat(physics): add the collision mesh asset format`
- Validation : `CollisionTriangleMeshFormatTests` 7/7 (avec `CollisionTriangleMeshTests` : 18/18). ADR-0166. Le chargeur `CollisionTriangleMeshLoader` existe ; son enregistrement dans `AssetLoaderRegistry` est fait en T5.2.

### ✅ T1.3 — Calcul de voisinage et importeur OBJ (D14)

- Objectif : outil générique qui déduit les voisins depuis la géométrie (arêtes partagées) ; importeur OBJ qui l'utilise.
- Validation : tests sur un maillage à arêtes partagées par 1 ou 2 triangles ; arête partagée par plus de 2 triangles signalée comme erreur ; import d'un OBJ de test.
- Commit : `feat(editor): import collision meshes from OBJ files`
- Validation : `ObjCollisionMeshImporterTests` 7/7. Choix de l'agent : `CollisionTriangleMeshNeighbours` est au runtime (`CasaEngine/Engine/Physics`) pour servir aussi aux maillages construits en code ; deux arêtes sont liées si leurs extrémités coïncident horizontalement et si l'écart de hauteur aux extrémités est ≤ `maxHeightDifference` (par défaut la tolérance : une marche n'est liée que sur demande) ; l'importeur prend `usemtl` comme tag de surface, masques à 0 ; il n'est pas branché dans l'UI d'import (O4).

## Phase 2 — Champ et index spatial

### ✅ T2.1 — Index spatial horizontal

- Objectif : grille uniforme de listes de triangles par cellule, construite une fois, sans allocation à la requête.
- Validation : la recherche par index égale la recherche par balayage complet (test de propriété sur maillage aléatoire déterministe).
- Commit : `feat(physics): add a spatial index for collision triangle meshes`
- Validation : `CollisionTriangleMeshGridTests` 3/3 (4000 points aléatoires, tous les sommets partagés, points hors maillage). Choix de l'agent : la tolérance est portée par le maillage (et son fichier) et utilisée par le champ ; ADR-0165 amendé en ce sens. Grille d'environ un triangle par cellule, au plus 1024 cellules par axe ; `FindTriangle` rend l'indice le plus petit.

### ✅ T2.2 — `TriangleMeshCollisionField : ICollisionField`

- Objectif : `TrySampleGround` avec hauteur interpolée sur le plan, normale, marchabilité par pente, tag de surface, surcharge à masque.
- Validation : tests (centre, sommet, arête, hors maillage, pente) ; sans allocation.
- Commit : `feat(physics): sample the ground of a triangle mesh field`
- Validation : `TriangleMeshCollisionFieldSamplingTests` 8/8, dont un test d'absence d'allocation (`GC.GetAllocatedBytesForCurrentThread`). Choix de l'agent : pente marchable maximale `MaxWalkableSlope` du champ, 45° par défaut comme le contrôleur ; le sol est accepté à `-Tolerance` près sous la position ; pour un axe haut négatif, `GroundHeight` est mesuré comme produit scalaire avec l'axe haut (D8), alors que `HeightGridCollisionField` rend la coordonnée brute.

## Phase 3 — Requête de mouvement à état

### ✅ T3.1 — Localisation et traversée de voisins

- Objectif : à partir d'un indice de triangle courant, localiser le triangle contenant un point par marche bornée dans les voisins, puis repli sur l'index.
- Commit : `feat(physics): locate points on a triangle mesh field`
- Validation : `TriangleMeshCollisionFieldMoverTests` 3/3 (2 000 points aléatoires depuis des indices aléatoires sur une grille bruitée ; égalité avec l'index sans indice ; hors champ et NaN → −1 ; indice conservé sur une arête partagée). Choix de l'agent : `ITriangleFieldMover.Locate(position, hint)` ; marche purement géométrique (l'état d'activation n'influe pas), au plus `MaxLocateSteps` = 16 pas, par l'arête dont le point est le plus à l'extérieur ; l'indice fourni est gardé s'il contient le point à la tolérance près (stabilité), sinon repli sur `FindTriangle` (D4).

### ✅ T3.2 — Glissement le long des arêtes

- Objectif : déplacement d'un segment ; franchissement d'arête vers un voisin franchissable, sinon projection sur l'arête ; nombre d'itérations borné.
- Commit : `feat(physics): slide movers along triangle field edges`
- Validation : `TriangleMeshCollisionFieldMoverTests` 9/9 (traversée, glissement sur arête masquée, arrêt net, bord du maillage longé à travers plusieurs triangles, 500 mouvements aléatoires sans allocation qui finissent dans leur triangle et n'atteignent la cible que si elle est sur le maillage). Choix de l'agent : `ITriangleFieldMover.Move(in TriangleFieldMoveRequest)` → `TriangleFieldMoveResult` (statut `NotOnField`/`Still`/`Moved`/`Slid`/`Blocked`, position, triangle, hauteur et normale du sol, tag) ; mouvement horizontal seulement, la hauteur de la cible est conservée et le sol est rapporté à part ; le triangle de départ n'est jamais bloquant (un acteur n'est jamais piégé) ; au plus `MaxEdgeCrossings` = 32 franchissements et `MaxSlides` = 4 glissements ; une direction quasi parallèle à une arête (|n·d| < 1e-6·|d|) ne la franchit pas.

### ✅ T3.3 — Poussée par rayon

- Objectif : repousser un acteur circulaire hors des arêtes bloquantes (distance au segment < rayon), itérations bornées.
- Commit : `feat(physics): push circular movers out of blocking edges`
- Validation : `TriangleMeshCollisionFieldMoverTests` 12/12 (bord, coin, acteur immobile repoussé, voisin masqué tenu à distance du rayon, 500 mouvements aléatoires avec rayon jusqu'à 1,5 sans allocation et toujours sur le champ). Choix de l'agent : statut ajouté `Pushed` ; la poussée a lieu après le glissement, sur les arêtes bloquantes (sans voisin ou voisin non franchissable) des triangles atteignables par des arêtes franchissables dont l'emprise touche la boîte du cercle (au plus `MaxPushTriangles` = 32, tampon sur la pile) ; poussées accumulées arête par arête (Gauss-Seidel), au plus `MaxPushIterations` = 4 passes ; chaque poussée est appliquée par un glissement, donc le centre ne quitte jamais les triangles franchissables. Limite consignée : pendant le glissement, le centre est un point ; un passage plus étroit que le diamètre peut être traversé, la poussée recentrant ensuite l'acteur.

## Phase 4 — Activation dynamique et masques

### ✅ T4.1 — Activation par triangle et par groupe

- Objectif : bascule d'état ; effet sur le franchissement et sur `IsWalkable` (D9) ; aucun effet de bord entre champs partageant un maillage.
- Commit : `feat(physics): toggle triangle field triangles and groups`
- Validation : `TriangleMeshCollisionFieldStateTests` 4/4, suite du champ 24/24. Choix de l'agent : `SetTriangleActive`/`IsTriangleActive`, `SetGroupActive`/`IsGroupActive`, `IsTriangleEnabled` (triangle ET groupe actifs) ; état en tableaux du champ alloués à la construction ; indice inconnu → `ArgumentOutOfRangeException` ; un triangle inactif garde son sol (non marchable) et ne peut pas être franchi.

### ✅ T4.2 — Masques par classe d'acteur (D5, D10)

- Objectif : masque mutable par triangle, filtre mutable du champ, masque bloquant par requête ; instantané d'état (D7) ; ADR.
- Commit : `feat(physics): filter triangle field crossings by actor mask`
- Validation : `TriangleMeshCollisionFieldStateTests` 6/6, suite du champ 26/26 ; ADR-0167. Choix de l'agent : `GetTriangleMask`/`SetTriangleMask`, `MaskFilter` (0xFF), `ResetState`, `CaptureState` → `TriangleMeshCollisionFieldState` immuable, `RestoreState` limité à la même instance de maillage (sinon `ArgumentException`) ; la signification des bits reste au jeu.

## Phase 5 — Intégration

### ✅ T5.1 — Contrôleur de personnage (D1, D13)

- Objectif : mode `TriangleMover` du contrôleur, qui utilise la requête à état ; l'étage actuel reste le défaut.
- Validation : tests existants du contrôleur inchangés ; nouveaux tests du mode.
- Commit : `feat(physics): drive character controllers on triangle fields`
- Validation : filtre `CharacterController` 170/170 (tests existants inchangés), dont `CharacterControllerTriangleFieldTests` 5/5, réglage et sérialisation éditeur ; ADR-0168. Choix de l'agent : `CharacterFieldMoveMode` (`Footprint` par défaut, `TriangleMover`), clé `field_move_mode` écrite en texte ; le mode ne s'applique que si le champ implémente `ITriangleFieldMover` avec le même axe haut, sinon repli silencieux sur `Footprint` ; sonde d'obstacles d'abord, puis un seul `Move` du centre des pieds (rayon `Radius`, masque = octet bas de `WalkabilityMask`) ; hors champ, mouvement horizontal annulé ; la hauteur de marche ne limite pas un franchissement ; sol échantillonné au centre ; triangle mémorisé (`FieldTriangle`) oublié sur `Teleport`, `RestoreStateSnapshot` et changement de champ. Point ouvert O3 : le jeu choisit la position de départ.

### ✅ T5.2 — Monde, chargement et état (D7, D12)

- Objectif : enregistrement du chargeur d'asset ; installation sur le monde ; remise à zéro cohérente avec `Clear()` / `ClearEntities()` ; instantané restaurable.
- Commit : `feat(physics): load collision meshes as assets`
- Validation : filtre champ/format/`CollisionFieldTests` 80/80. Choix de l'agent : `CollisionTriangleMeshLoader` enregistré dans `AssetLoaderRegistry` (type `CollisionTriangleMesh`) ; le champ s'installe par `World.CollisionField` existant, non sérialisé ; `ClearEntities` le garde avec son état, `Clear` le retire ; le jeu restaure l'état par `CaptureState`/`RestoreState` sur un champ du même maillage. Pas d'ADR : aucune nouvelle décision au-delà d'ADR-0166/0167.

## Phase 6 — Débogage, sample, documentation

### 🧪 T6.1 — Dessin de debug du champ (§9.6)

- Objectif : triangles, arêtes franchissables/bloquantes, triangles inactifs, derniers acteurs déplacés (triangle et rayon), dans le rendu de debug physique.
- Commit : `feat(physics): draw triangle collision fields in the physics debug view`
- Validation : `TriangleMeshCollisionFieldDebugTests` 4/4 (lignes et couleurs enregistrées par un dessinateur de test) ; filtre champ + contrôleur 38/38. Rendu à l'écran non vérifié visuellement. Choix de l'agent : `DrawDebug(IPhysicsDebugDrawer)` sur le champ ; chaque arête une fois, verte si les deux côtés sont franchissables sans masque d'acteur, rouge sinon ; triangle inactif barré en gris ; en jaune, triangle et cercle (16 segments) des 8 derniers `Move` (`RecentMoveCapacity`, `ClearRecentMoves`) ; appelé par `PhysicsDebugViewRendererComponent` pour un `TriangleMeshCollisionField` installé sur le monde. Pas d'ADR : outil de débogage sans effet sur le comportement.

### 🧪 T6.2 — Sample

- Objectif : démo avec un maillage à plusieurs niveaux, un pion contrôlable, activation d'un groupe à l'exécution.
- Validation : build + lancement de la démo.
- Commit : `feat(demos): add a triangle collision field demo`
- Validation : build de `CasaEngine.Demos` 0 erreur ; tests `Demo|KeyPositionBinding` 117/117 ; lancement réel par `CASAENGINE_START_DEMO="Triangle collision field demo"` avec `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1` et capture après 5 s (hors dépôt) : le pion a monté la rampe et s'est arrêté sur la plateforme, à un rayon du bord ; arêtes vertes et rouges, triangle et cercle jaunes visibles ; sortie code 0. Reste manuel : clavier/manette et bascule de la rampe (action `TriangleField.ToggleRamp`, R / X) non pressés par l'agent. Choix de l'agent : `TriangleCollisionFieldDemo` (thème Physics, après `TopDownElevationDemo`) ; sol, rampe (groupe 1) et plateforme à 1,5 ; pion `Kinetic`/`Pawn` à boîte, contrôleur en mode `TriangleMover`.

### ✅ T6.3 — Documentation

- Objectif : page `docs/engine/` et index à jour ; liens vers les ADR.
- Commit : `docs(physics): document the triangle collision field`
- Validation : page `docs/engine/triangle-collision-field.md` (anglais, règle `AGENTS.md` §5) ajoutée à l'index `docs/README.md` (« Physique et collision ») ; liens vers ADR-0165 à ADR-0168 et `character-controller-features.md` vérifiés présents ; chaque nom d'API cité vérifié par `git grep` dans le code.

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Les triangles très inclinés sont non marchables (pente > réglage du champ) ; leur traitement fin (plan transverse) n'est pas fait en v1. | T2.2 |
| O2 | Animation de sols (déplacement de groupes de triangles) : hors v1. | — |
| O3 | Position de départ et cas hors maillage : décidés par le jeu, pas par le moteur. | T5.1 |
| O4 | Branchement de l'importeur OBJ dans l'UI d'import de l'éditeur : non fait (API d'outillage seulement). | T1.3 |

## Hors périmètre

- Conversion d'assets d'un format tiers propriétaire (dans le dépôt du jeu).
- Navigation globale (recherche de chemin sur maillage).
- Physique corps rigides : inchangée.
- Couches superposées (v1).
