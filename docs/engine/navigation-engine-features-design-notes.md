# Navigation: design notes

> **Status:** Design only
> **Verified against:** `eddd3b224`
> **Verification:** code
> **Summary:** Panorama of how engines navigate characters in 3D, 2D TileMap, top-down and platformer worlds, with the V1, V2 and V3 proposals for CasaEngine; only the V1 grid core is built (see navigation-engine-features.md).
> **Code:** none for V2 and V3; the built V1 core is in `CasaEngine/Framework/AI/Navigation/` and described in [navigation-engine-features.md](navigation-engine-features.md)

> Reading note: at `eddd3b224` a search of the code confirmed that the designed types (`NavigationSystem`, `NavMesh`, `OffMeshLink`) do not exist, which is what the status `Design only` rests on; the body below was not re-read line by line against the code. The V1 sections below (8, 12, and the V1 part of 15) are the original proposal. What was built differs on two points: no `NavigationSystem` type exists (`CharacterMotionSystem` updates `NavigationAgentComponent` and the navigation drivers), and the 2D grid lies on the X/Z plane. Sections 3, 6, 7, 13 and 14 describe things the code does not contain (3D NavMesh, navigation polygons, platformer graphs, V2 and V3 features). Sections 9 to 11 (animation, cutscene and editor debug integration) are only partly built: the cutscene `NavigateTo` action and the 2D/3D debug draw adapters exist; the rest does not.

# 1. Principe général

Dans un moteur moderne, il faut séparer clairement :

```text
Navigation
    -> Trouver par où passer

Déplacement / CharacterController
    -> Appliquer le mouvement réel avec collision, pente, gravité, step, etc.

Animation
    -> Jouer les animations adaptées au mouvement
```

La navigation ne devrait pas déplacer directement le personnage.

Elle devrait produire une intention :

```csharp
Vector3 DesiredVelocity;
Vector3 NextWaypoint;
bool HasPath;
bool ReachedDestination;
bool IsUsingSpecialLink;
```

Puis le `CharacterController` applique réellement le déplacement :

```csharp
MoveWithCollision(desiredVelocity);
ApplyGravity();
HandleSlope();
HandleStep();
UpdateGroundedState();
```

Enfin, le système d’animation réagit :

```csharp
SetFloat("Speed", currentSpeed);
SetFloat("Direction", movementDirection);
SetBool("IsMoving", isMoving);
SetBool("IsJumping", isJumping);
```

---

# 2. Architecture générale d’un système de navigation

Une architecture propre peut être représentée comme ceci :

```text
AI / Gameplay
    ↓
NavigationAgentComponent
    ↓
NavigationSystem
    ↓
NavigationMap / NavMesh / NavigationGrid
    ↓
Pathfinding
    ↓
Path smoothing / Corridor
    ↓
Local avoidance / Steering
    ↓
DesiredVelocity
    ↓
CharacterController
    ↓
AnimationController
```

## Responsabilités

| Système | Responsabilité |
|---|---|
| AI / Gameplay | Décide où aller |
| NavigationAgentComponent | Stocke la destination, le chemin courant et l’état de navigation |
| NavigationSystem | Calcule et met à jour les chemins |
| NavigationMap | Représente les zones navigables |
| Pathfinding | Trouve un chemin entre deux points |
| Steering | Convertit un chemin en direction/vitesse souhaitée |
| Local avoidance | Corrige la trajectoire pour éviter agents et obstacles dynamiques |
| CharacterController | Applique le déplacement réel |
| AnimationController | Synchronise l’animation avec le mouvement |

---

# 3. Navigation en monde 3D

## 3.1 Représentation principale : la NavMesh

En 3D, les moteurs modernes utilisent majoritairement une **Navigation Mesh**, ou **NavMesh**.

Une NavMesh est une version simplifiée de la géométrie du monde qui ne contient que les surfaces où les personnages peuvent marcher.

```text
Géométrie 3D complète
    ↓ bake
NavMesh simplifiée
    ↓ pathfinding
Chemin utilisable par les agents
```

Exemple :

```text
Monde 3D réel :

    mur
+-----------+
|           |
|           |
+-----------+

sol, pente, escalier, obstacles, props

NavMesh :

+----------------------+
| zone navigable       |
|     obstacle retiré  |
| zone non navigable   |
+----------------------+
```

La NavMesh ignore les détails inutiles au déplacement et conserve uniquement les zones utiles à la navigation.

---

## 3.2 Paramètres d’agent

Une NavMesh dépend du type de personnage.

Un petit monstre, un humain et un boss n’ont pas les mêmes contraintes.

Exemple :

```csharp
public sealed class NavigationAgentSettings
{
    public float Radius;
    public float Height;
    public float MaxSlopeAngle;
    public float StepHeight;
    public float MaxSpeed;
    public float Acceleration;
    public NavigationLayerMask LayerMask;
}
```

## Exemples

| Agent | Radius | Height | MaxSlope | StepHeight |
|---|---:|---:|---:|---:|
| Rat | 0.15 | 0.20 | 50° | 0.05 |
| Humain | 0.35 | 1.80 | 45° | 0.30 |
| Boss | 1.20 | 3.00 | 35° | 0.40 |

Un couloir peut donc être navigable pour un rat mais non navigable pour un boss.

---

## 3.3 Coûts de navigation

Une zone navigable peut avoir un coût.

Le chemin choisi n’est pas forcément le plus court, mais souvent le moins coûteux.

```text
Sol normal          coût 1
Herbe dense         coût 2
Boue                coût 4
Eau peu profonde    coût 6
Lave                interdit ou coût très élevé
```

Exemple :

```csharp
public enum NavigationAreaType
{
    Walkable,
    Mud,
    Water,
    Dangerous,
    Forbidden
}

public sealed class NavigationAreaCost
{
    public NavigationAreaType AreaType;
    public float Cost;
}
```

Cela permet de créer des comportements différents selon les agents.

Exemple :

```text
Humain :
- évite l’eau
- préfère la route

Monstre aquatique :
- préfère l’eau
- peut ignorer certaines zones dangereuses

Robot lourd :
- évite les ponts fragiles
```

---

## 3.4 Off-mesh links

Une NavMesh représente surtout la marche continue.

Mais certains déplacements sont spéciaux :

- sauter par-dessus un trou ;
- monter une échelle ;
- franchir une porte ;
- prendre un ascenseur ;
- sauter depuis une corniche ;
- se téléporter ;
- grimper ;
- utiliser une tyrolienne.

Pour cela, on utilise des **off-mesh links**.

```text
NavMesh A ----[JumpLink]---- NavMesh B
```

Un lien de navigation indique :

```csharp
public sealed class NavigationLink
{
    public Vector3 Start;
    public Vector3 End;
    public NavigationLinkType Type;
    public float Cost;
    public bool Bidirectional;
}
```

Exemple :

```csharp
public enum NavigationLinkType
{
    Jump,
    DropDown,
    Ladder,
    Door,
    Elevator,
    Teleport,
    Custom
}
```

Le pathfinding sait que le lien existe.

Mais l’exécution du lien appartient au gameplay :

```text
Navigation:
    "Il faut utiliser le JumpLink"

Gameplay:
    "Je joue l’animation de saut"

CharacterController:
    "Je déplace réellement le personnage"

Animation:
    "Je synchronise le saut"
```

---

## 3.5 Pathfinding 3D

Le pathfinding 3D sur NavMesh se fait généralement en plusieurs étapes :

```text
1. Trouver le polygone de départ
2. Trouver le polygone d’arrivée
3. Lancer A* sur les polygones
4. Obtenir une séquence de polygones
5. Simplifier le chemin
6. Produire des waypoints utilisables
```

Chemin brut :

```text
Poly 12 -> Poly 18 -> Poly 19 -> Poly 25 -> Poly 31
```

Chemin final :

```text
(10, 0, 4)
(16, 0, 8)
(24, 0, 12)
```

---

## 3.6 Path smoothing

Le chemin brut n’est pas toujours naturel.

Il faut souvent le lisser.

Sans smoothing :

```text
x -> x -> x -> x
```

Avec smoothing :

```text
x ---------> x -----> x
```

Le moteur peut utiliser :

- funnel algorithm ;
- string pulling ;
- simplification de waypoints ;
- steering progressif vers le prochain point ;
- anticipation des virages.

---

## 3.7 Évitement local

Le pathfinding global ne suffit pas.

Exemples :

- deux PNJ veulent passer dans le même couloir ;
- le joueur bloque temporairement un chemin ;
- un obstacle dynamique apparaît ;
- plusieurs ennemis encerclent une cible ;
- une foule se déplace.

On ajoute donc une couche d’évitement local.

```text
Path global
    ↓
Direction souhaitée
    ↓
Correction selon les autres agents
    ↓
Correction selon les obstacles dynamiques
    ↓
DesiredVelocity finale
```

Important :

```text
Local avoidance ≠ collision physique
```

L’évitement local propose une vitesse corrigée.

Le CharacterController vérifie ensuite si le mouvement est réellement possible.

---

## 3.8 Navigation dynamique

Un monde moderne peut changer :

- porte qui s’ouvre ;
- porte qui se ferme ;
- pont qui s’effondre ;
- obstacle déplacé ;
- bâtiment détruit ;
- ascenseur qui change d’étage ;
- personnage qui bloque un passage.

Il faut donc prévoir :

```text
Obstacle dynamique
    -> modifie temporairement la navigation

Rebuild partiel
    -> recalcule une portion de NavMesh

Repath
    -> recalcule le chemin de certains agents
```

---

# 4. Navigation en monde 2D

La navigation 2D dépend fortement du type de jeu.

Il y a trois cas principaux :

```text
2D TileMap
2D top-down libre
2D platformer
```

---

# 5. Navigation 2D TileMap

## 5.1 Grille de navigation

Dans un jeu 2D basé sur une TileMap, la solution la plus naturelle est souvent une grille A*.

Chaque tile devient un nœud.

```text
[ ][ ][X][ ][ ]
[ ][ ][X][ ][ ]
[ ][ ][ ][ ][ ]
[ ][X][X][X][ ]
[ ][ ][ ][ ][ ]
```

`X` représente une tile bloquée.

Chaque tile peut contenir :

```csharp
public sealed class NavigationTile
{
    public bool Walkable;
    public float Cost;
    public NavigationLayerMask Layers;
}
```

---

## 5.2 Propriétés par tile

Exemple de données :

```text
Sol normal      walkable    coût 1
Herbe           walkable    coût 2
Boue            walkable    coût 4
Eau             variable    coût 6
Mur             bloqué
Porte fermée    bloqué
Porte ouverte   walkable
```

Exemple :

```csharp
public enum TileNavigationType
{
    Walkable,
    Blocked,
    Slow,
    Water,
    Door,
    Ladder,
    Damage
}
```

---

## 5.3 Mouvements autorisés

Selon le jeu, on autorise :

```text
4 directions :
haut, bas, gauche, droite

8 directions :
haut, bas, gauche, droite, diagonales

mouvement libre :
grille seulement utilisée pour calculer un chemin approximatif
```

En 4 directions :

```text
  N
W + E
  S
```

En 8 directions :

```text
NW N NE
 W + E
SW S SE
```

Attention aux diagonales.

Si deux tiles orthogonales sont bloquées, il faut souvent interdire la diagonale pour éviter que l’agent traverse un coin.

```text
[X][ ]
[ ][A]

A ne devrait pas forcément pouvoir aller en diagonale vers le haut-gauche.
```

---

## 5.4 Pathfinding A*

A* est le choix classique pour une grille.

Il utilise :

```text
G = coût depuis le départ
H = estimation vers l’arrivée
F = G + H
```

Pour une TileMap :

```csharp
public sealed class GridPathfinder
{
    public bool TryFindPath(
        Point start,
        Point goal,
        NavigationQuery query,
        out NavigationPath path)
    {
        // A*
    }
}
```

---

## 5.5 TileMap et couches

Dans un moteur avec TileMaps, toutes les couches ne doivent pas forcément participer à la navigation.

Exemple :

```text
GroundLayer
    -> sol visuel

CollisionLayer
    -> murs, obstacles

DecorationLayer
    -> arbres, buissons, détails

NavigationLayer
    -> données de navigation explicites
```

Approche recommandée :

```text
Ne pas déduire toute la navigation uniquement du rendu visuel.

Créer une couche de navigation ou collision claire.
```

Cela évite de dépendre du nom des tiles ou de leur apparence.

---

## 5.6 Agents différents

Un même monde peut être traversé différemment selon l’agent.

Exemple :

```text
Humain :
- marche sur sol
- ne traverse pas l’eau

Poisson :
- traverse l’eau
- ne traverse pas la terre

Fantôme :
- traverse certains murs

Volant :
- ignore les obstacles au sol
```

Il faut donc prévoir un masque :

```csharp
[Flags]
public enum NavigationLayer
{
    Ground = 1 << 0,
    Water = 1 << 1,
    Flying = 1 << 2,
    Door = 1 << 3,
    Dangerous = 1 << 4
}
```

---

# 6. Navigation 2D top-down libre

## 6.1 Navigation polygons

Pour un jeu 2D top-down avec mouvement fluide, une grille peut être trop rigide.

On peut utiliser des polygones de navigation.

```text
+------------------------+
| zone navigable         |
|                        |
|    +------------+      |
|    | obstacle   |      |
|    +------------+      |
|                        |
+------------------------+
```

Le monde est représenté par des surfaces 2D navigables.

L’agent peut se déplacer librement à l’intérieur.

---

## 6.2 Avantages

Les navigation polygons sont utiles pour :

- les jeux top-down sans grille visible ;
- les RPG d’action ;
- les jeux avec trajectoires fluides ;
- les environnements organiques ;
- les zones non alignées sur des tiles.

---

## 6.3 Inconvénients

Ils sont plus complexes à générer et éditer.

Pour un moteur maison, il est souvent préférable de commencer par :

```text
V1 : grille A*
V2 : navigation polygons manuels
V3 : génération automatique
```

---

# 7. Navigation 2D platformer

## 7.1 Problème spécifique

Un platformer n’est pas seulement un monde 2D.

La gravité change tout.

Le chemin n’est pas seulement :

```text
aller de A à B
```

Mais plutôt :

```text
quelle séquence d’actions permet d’atteindre B ?
```

Exemples d’actions :

- marcher ;
- sauter ;
- tomber ;
- descendre d’une plateforme ;
- grimper ;
- utiliser une échelle ;
- wall jump ;
- dash ;
- utiliser un ressort ;
- prendre une plateforme mobile.

---

## 7.2 Graphe de plateformes

On représente souvent le niveau comme un graphe.

```text
Platform A ----walk---- Platform A end
     |                       |
   jump                    fall
     ↓                       ↓
Platform B ------------walk------------
```

Chaque lien représente une action.

```csharp
public enum PlatformerNavAction
{
    Walk,
    Jump,
    Fall,
    Climb,
    DropThrough,
    Dash,
    WallJump,
    UseMovingPlatform
}
```

Un lien contient :

```csharp
public sealed class PlatformerNavigationLink
{
    public Vector2 Start;
    public Vector2 End;
    public PlatformerNavAction Action;
    public float Cost;
    public float RequiredJumpHeight;
    public float RequiredHorizontalSpeed;
}
```

---

## 7.3 Pathfinding platformer

Le pathfinding doit savoir si l’action est possible.

Exemple :

```text
La plateforme B est-elle atteignable depuis A avec :
- la hauteur de saut du personnage ?
- sa vitesse horizontale ?
- sa gravité ?
- son dash ?
- son wall jump ?
```

Donc le système de navigation platformer dépend fortement du CharacterController.

---

# 8. Interaction avec le CharacterController

La navigation ne doit pas remplacer le CharacterController.

Le bon découpage est :

```text
NavigationAgent
    -> calcule destination, requête et chemin

CharacterControllerNavigationDriverComponent
    -> suit les waypoints et convertit en intention Vector2

CharacterController
    -> applique le mouvement réel via SetMoveIntent + Update

AnimationController
    -> joue l’animation adaptée
```

## Exemple

```csharp
public sealed class NavigationAgentComponent : Component
{
    public Vector3 Destination;
    public NavigationPath CurrentPath;
    public NavigationQuery Query;
    public float StoppingDistance;
    public bool HasDestination;
    public bool HasPath;
    public bool ReachedDestination;
}
```

```csharp
public sealed class CharacterControllerNavigationDriverComponent : Component
{
    public void SetPath(IReadOnlyList<Vector3> waypoints, float stoppingDistance = 0.1f)
    {
        // suit les waypoints puis appelle CharacterControllerComponent.SetMoveIntent(Vector2)
    }

    public void MoveTo(Vector3 destination, float stoppingDistance = 0.1f)
    {
        // raccourci haut niveau pour une destination directe
    }
}
```

Dans CasaEngine, le système de navigation donne donc un chemin au driver. Il n'appelle pas directement `CharacterControllerComponent.Move(...)`.

---

# 9. Interaction avec l’animation

Le système de navigation fournit des informations.

Le système d’animation décide quoi jouer.

```csharp
public sealed class NavigationAnimationData
{
    public float Speed;
    public Vector3 Direction;
    public bool IsMoving;
    public bool IsStopping;
    public bool IsUsingNavigationLink;
}
```

Exemples d’animations :

```text
Idle
Walk
Run
Turn
Stop
Jump
Climb
OpenDoor
DropDown
```

---

# 10. Interaction avec les cutscenes

Une cutscene peut vouloir contrôler un personnage.

Il faut donc prévoir des modes de contrôle :

```csharp
public enum CharacterControlMode
{
    Player,
    AI,
    Script,
    Cutscene,
    Disabled
}
```

Exemple :

```text
Mode AI :
    l’IA ou la navigation choisit une destination et pilote un driver

Mode Script :
    un script gameplay pilote temporairement le personnage

Mode Cutscene :
    un script impose position, vitesse ou animation

Mode Player :
    l’input joueur contrôle le mouvement
```

Le système de navigation doit pouvoir être suspendu :

```csharp
navigationDriver.Cancel();
```

Ou contrôlé par une cutscene :

```csharp
navigationDriver.MoveTo(targetPosition);
```

---

# 11. Débogage et visualisation éditeur

Un système de navigation doit être visible dans l’éditeur.

À afficher :

```text
NavMesh / grille navigable
zones bloquées
coûts de navigation
destination de l’agent
chemin courant
waypoints
desired velocity
local avoidance radius
off-mesh links
obstacles dynamiques
```

Exemple de debug draw :

```csharp
navigationDebug.DrawNavigationMap();
navigationDebug.DrawAgentPath(agent);
navigationDebug.DrawAgentDesiredVelocity(agent);
navigationDebug.DrawNavigationLinks();
```

Pour CasaEngine, ce debug draw doit utiliser les backends existants :

```text
Renderer2DComponent
    -> grille TileMap, cellules visibles, coûts, chemin 2D

Line3dRendererComponent
    -> chemins 3D, liens, contours simples de NavMesh
```

Le debug navigation doit limiter le nombre de primitives par frame et culler par vue. Les renderers existants sont adaptés à un overlay de debug léger, mais pas à l'affichage permanent d'une grille complète ou d'une NavMesh dense sans budget.

---

# 12. V1 - Noyau simple et testable

## Objectif

La V1 doit être petite, robuste et utilisable rapidement.

Elle doit permettre :

- de faire se déplacer un personnage vers une destination ;
- de calculer un chemin en 2D TileMap ;
- de séparer navigation et CharacterController ;
- de visualiser le chemin en debug ;
- de tester facilement le système.

---

## Périmètre V1

### Inclus

```text
NavigationAgentComponent
NavigationSystem
NavigationGrid2D
GridPathfinder2D
NavigationPath
NavigationQuery
Navigation debug draw via Renderer2DComponent / Line3dRendererComponent
Intégration CharacterController via CharacterControllerNavigationDriverComponent
```

### Non inclus

```text
NavMesh 3D
Avoidance complexe
Crowd simulation
Rebuild dynamique avancé
Platformer navigation avancée
Streaming
Multithreading
```

---

## Classes V1 proposées

```csharp
public interface INavigationMap
{
    bool TryFindPath(
        Vector3 start,
        Vector3 end,
        NavigationQuery query,
        out NavigationPath path);

    bool IsWalkable(Vector3 position, NavigationAgentSettings agent);

    Vector3 ProjectToNavigation(Vector3 position);
}
```

```csharp
public sealed class NavigationGrid2D : INavigationMap
{
    public int Width;
    public int Height;
    public float CellSize;

    public bool IsCellWalkable(int x, int y, NavigationQuery query)
    {
        // check tile
    }

    public bool TryFindPath(
        Vector3 start,
        Vector3 end,
        NavigationQuery query,
        out NavigationPath path)
    {
        // GridPathfinder2D dédié à la TileMap, pas PathPlanner<T>
    }

    public Vector3 ProjectToNavigation(Vector3 position)
    {
        // snap or clamp to grid
    }
}
```

```csharp
public sealed class NavigationAgentComponent : Component
{
    public Vector3 Destination;
    public NavigationPath CurrentPath;
    public NavigationQuery Query;

    public float StoppingDistance = 0.1f;

    public bool HasDestination;
    public bool HasPath;
    public bool ReachedDestination;
}
```

```csharp
public sealed class NavigationPath
{
    public readonly List<Vector3> Points = new();
    public int CurrentPointIndex;

    public bool IsFinished => CurrentPointIndex >= Points.Count;
}
```

```csharp
public sealed class NavigationQuery
{
    public NavigationAgentSettings AgentSettings;
    public NavigationLayerMask LayerMask;
}
```

---

## Update V1

```text
1. Si l’agent a une destination et pas de chemin :
       calculer un chemin

2. Si un chemin est trouvé :
    stocker le chemin dans l’agent

3. Envoyer les waypoints au CharacterControllerNavigationDriverComponent

4. Le driver suit les waypoints et produit SetMoveIntent(Vector2)

5. Le CharacterController applique le mouvement dans son Update
```

Pseudo-code :

```csharp
public void UpdateAgent(NavigationAgentComponent agent)
{
    if (agent.HasDestination && !agent.HasPath)
    {
        if (_navigationMap.TryFindPath(
            agent.Owner.Transform.Position,
            agent.Destination,
            agent.Query,
            out var path))
        {
            agent.CurrentPath = path;
            agent.HasPath = true;

            var driver = agent.Owner.GetComponent<CharacterControllerNavigationDriverComponent>();
            if (driver != null)
            {
                driver.SetPath(path.Points, agent.StoppingDistance);
            }
        }
        else
        {
            agent.HasPath = false;
            agent.ReachedDestination = false;
        }
    }
}
```

---

## V1 pour CasaEngine

Pour CasaEngine, la V1 recommandée serait :

```text
TileMapData + couche navigation explicite -> NavigationGrid2D
NavigationGrid2D -> GridPathfinder2D -> NavigationPath
World -> NavigationSystem
NavigationSystem -> CharacterControllerNavigationDriverComponent.SetPath(...)
CharacterControllerNavigationDriverComponent -> CharacterControllerComponent.SetMoveIntent(Vector2)
Renderer2DComponent / Line3dRendererComponent -> affiche chemin, grille et liens
```

### Pourquoi commencer par la 2D ?

Parce que :

- c’est plus simple à tester ;
- ça s’intègre bien avec les TileMaps ;
- A* est stable et facile à valider ;
- cela impose déjà la bonne architecture ;
- la séparation Navigation / CharacterController sera réutilisable en 3D.

---

# 13. V2 - Système moteur moderne

## Objectif

La V2 transforme le noyau V1 en vrai système utilisable dans un jeu plus complexe.

Elle ajoute :

- agents multiples ;
- coûts de navigation ;
- couches de navigation ;
- obstacles dynamiques simples ;
- recalcul de chemin ;
- path smoothing ;
- off-mesh links simples ;
- debug éditeur plus complet ;
- premières bases 3D.

---

## Périmètre V2

### Inclus

```text
Navigation layers
Area costs
Multiple agent types
Path smoothing
Dynamic obstacles simples
Repath automatique
Off-mesh links
Navigation polygons 2D optionnels
Début NavMesh 3D manuel ou importé
Debug avancé
```

### Non inclus

```text
Crowd simulation avancée
Streaming NavMesh
Async jobs
Génération Recast complète
Navigation hiérarchique
```

---

## Navigation layers

Chaque agent peut avoir un masque de navigation.

```csharp
[Flags]
public enum NavigationLayerMask
{
    None = 0,
    Ground = 1 << 0,
    Water = 1 << 1,
    Flying = 1 << 2,
    Door = 1 << 3,
    Dangerous = 1 << 4,
    All = ~0
}
```

Exemple :

```text
Humain :
    Ground, Door

Poisson :
    Water

Fantôme :
    Ground, Door, Dangerous

Volant :
    Flying
```

---

## Area costs

Chaque zone peut avoir un coût.

```csharp
public sealed class NavigationArea
{
    public NavigationLayerMask Layer;
    public float Cost;
}
```

Le pathfinding doit intégrer ce coût dans A*.

```text
cost = movementCost * areaCost
```

---

## Obstacles dynamiques simples

Un obstacle dynamique peut temporairement bloquer des cellules.

Exemples :

- caisse poussée ;
- porte fermée ;
- personnage bloquant un passage ;
- élément destructible ;
- pont activé/désactivé.

```csharp
public sealed class DynamicNavigationObstacleComponent : Component
{
    public BoundingBox Bounds;
    public bool BlocksNavigation;
    public float AdditionalCost;
}
```

En V2, on peut rester simple :

```text
TileMap/Grid :
    marquer des cellules comme bloquées ou coûteuses

NavMesh :
    marquer une zone comme temporairement interdite
```

---

## Repath automatique

Un agent doit pouvoir recalculer son chemin si :

```text
sa destination change
son chemin est bloqué
il est poussé hors du chemin
un obstacle dynamique apparaît
il n’avance plus depuis un certain temps
```

Exemple :

```csharp
public sealed class NavigationAgentComponent : Component
{
    public float RepathInterval = 0.25f;
    public float RepathTimer;
    public bool NeedsRepath;
}
```

---

## Path smoothing

En V2, il faut éviter que les agents suivent mécaniquement chaque cellule.

Pour une grille :

```text
A* produit :
[0,0] [1,0] [2,0] [3,1] [4,2]

Smoothing produit :
[0,0] [2,0] [4,2]
```

Avec line-of-sight :

```csharp
if (HasLineOfSight(pointA, pointC))
{
    remove pointB;
}
```

---

## Off-mesh links V2

En V2, on peut ajouter des liens simples :

```csharp
public sealed class NavigationLinkComponent : Component
{
    public Vector3 Start;
    public Vector3 End;
    public NavigationLinkType Type;
    public bool Bidirectional;
    public float Cost;
}
```

Exemples :

```text
DoorLink
JumpLink
LadderLink
TeleportLink
```

Le chemin peut contenir des segments spéciaux :

```csharp
public enum NavigationPathSegmentType
{
    Move,
    Link
}
```

---

## Navigation polygons 2D

Pour la V2, tu peux ajouter un système de polygones 2D manuel.

```text
L’éditeur permet de dessiner une région navigable.
Le pathfinding utilise un graphe de polygones.
```

Cela permet de supporter les jeux 2D top-down non basés sur une grille.

---

## Début de NavMesh 3D

Pour la V2, deux options :

### Option A : NavMesh manuelle

L’éditeur permet de placer des polygones de navigation.

Avantages :

- simple ;
- contrôlable ;
- pas besoin de génération automatique ;
- suffisant pour prototypes.

Inconvénients :

- pas adapté aux grands mondes ;
- fastidieux à maintenir.

### Option B : importer une NavMesh

Importer une NavMesh depuis un outil externe.

Avantages :

- évite d’écrire tout de suite un générateur ;
- permet de tester l’architecture 3D.

Inconvénients :

- dépend d’un pipeline externe ;
- moins intégré à l’éditeur.

---

## Debug V2

À afficher :

```text
Grid / NavMesh
coûts de navigation
layers
chemins calculés
waypoints après smoothing
destination
vitesse souhaitée
obstacles dynamiques
links
état de chaque agent
```

---

# 14. V3 - Système avancé proche moteur professionnel

## Objectif

La V3 vise un système proche des moteurs modernes avancés.

Elle ajoute :

- NavMesh 3D générée automatiquement ;
- tuilage de NavMesh ;
- streaming ;
- rebuild partiel ;
- crowd simulation ;
- pathfinding asynchrone ;
- navigation hiérarchique ;
- smart objects ;
- intégration avancée cutscene/gameplay/animation.

---

## Périmètre V3

### Inclus

```text
Recast/Detour ou équivalent
NavMesh tiled
Rebuild partiel
Streaming de navigation
Crowd simulation
Local avoidance avancée
Async pathfinding
Hierarchical pathfinding
Smart navigation links
Smart objects
Navigation editor avancé
```

---

## Génération automatique de NavMesh

Le moteur analyse :

```text
géométrie statique
colliders
pentes
hauteurs de marche
obstacles
volumes d’exclusion
volumes de coût
types d’agents
```

Puis il génère automatiquement une NavMesh.

Pipeline :

```text
Scene geometry
    ↓
Rasterization
    ↓
Walkable filtering
    ↓
Region building
    ↓
Contour extraction
    ↓
Polygon mesh
    ↓
Detail mesh
    ↓
Runtime navigation data
```

---

## NavMesh tiled

Pour les grands mondes, il ne faut pas une seule grosse NavMesh.

Il faut découper la navigation en tuiles.

```text
+----+----+----+
| T1 | T2 | T3 |
+----+----+----+
| T4 | T5 | T6 |
+----+----+----+
| T7 | T8 | T9 |
+----+----+----+
```

Avantages :

- rebuild partiel ;
- streaming ;
- meilleure mémoire ;
- génération parallèle ;
- chargement/déchargement par zone.

---

## Rebuild partiel

Si une partie du monde change, il faut recalculer seulement les tuiles affectées.

Exemple :

```text
Un pont s’effondre
    -> seules les tuiles proches du pont sont rebakées
```

Pas tout le monde.

---

## Pathfinding asynchrone

Dans un jeu moderne, le pathfinding de nombreux agents ne doit pas bloquer la frame.

Il faut un système de requêtes :

```csharp
public sealed class NavigationPathRequest
{
    public Vector3 Start;
    public Vector3 End;
    public NavigationQuery Query;
    public Action<NavigationPathResult> Callback;
}
```

Pipeline :

```text
Game thread
    -> enqueue request

Navigation worker
    -> calculate path

Game thread
    -> apply result
```

---

## Navigation hiérarchique

Pour les grands mondes, A* direct peut être trop coûteux.

On peut utiliser une navigation hiérarchique :

```text
Niveau local :
    tiles / polys

Niveau régional :
    rooms / sectors

Niveau global :
    zones / chunks
```

Le moteur cherche d’abord un chemin global, puis détaille localement.

---

## Crowd simulation

La V3 peut intégrer une vraie simulation de foule.

Objectifs :

- éviter les collisions entre agents ;
- maintenir un flux naturel ;
- éviter les blocages ;
- gérer des groupes ;
- gérer des priorités.

Exemples :

```text
Agent rapide contourne agent lent
Garde prioritaire pousse foule
Groupe conserve une formation
PNJ évitent le joueur
```

---

## Smart Objects

Les moteurs modernes ne se limitent pas à une NavMesh.

Ils utilisent des objets interactifs de navigation.

Exemples :

```text
porte
échelle
couverture
chaise
bouton
véhicule
ascenseur
point de saut
```

Un Smart Object décrit :

```csharp
public sealed class SmartObjectNavigationEntry
{
    public Vector3 EntryPoint;
    public Vector3 ExitPoint;
    public string InteractionName;
    public float Cost;
    public bool IsAvailable;
}
```

Exemple :

```text
L’IA veut aller dans une pièce.
Le chemin contient une porte.
La porte est un Smart Object.
L’IA réserve la porte, joue l’animation, l’ouvre, passe, puis libère la porte.
```

---

## Intégration avancée animation

En V3, les animations peuvent contrôler le mouvement.

C’est le cas avec le root motion.

Dans ce cas :

```text
Navigation
    -> propose une trajectoire

Animation
    -> produit le déplacement réel

CharacterController
    -> valide collision et position

Navigation
    -> corrige progressivement
```

C’est utile pour :

- attaques ;
- sauts ;
- esquives ;
- interactions ;
- cinématiques ;
- déplacements réalistes.

---

## Intégration avancée cutscene

En V3, une cutscene peut demander :

```text
MoveTo
FaceTarget
UseSmartObject
PlayAnimationAndWait
FollowSpline
WaitUntilReached
```

Exemple :

```csharp
cutscene.Sequence(
    MoveTo(npc, door.EntryPoint),
    UseSmartObject(npc, door),
    MoveTo(npc, chair.Position),
    PlayAnimation(npc, "Sit")
);
```

---

# 15. Roadmap recommandée pour CasaEngine

## V1 recommandée

Commencer par :

```text
Couche TileMap navigation explicite
NavigationGrid2D
GridPathfinder2D
NavigationPath / NavigationQuery
NavigationSystem
CharacterControllerNavigationDriverComponent
Debug draw Renderer2DComponent / Line3dRendererComponent
```

Priorité :

```text
1. Stockage TileMap navigation explicite
2. Tests unitaires grille, coûts, diagonales et chemin impossible
3. Pathfinding grille dédié, sans PathPlanner<T>
4. Intégration CharacterController via driver
5. Debug visuel avec budget de primitives
```

---

## V2 recommandée

Ajouter ensuite :

```text
Navigation layers
Area costs
Obstacles dynamiques
Repath
Path smoothing
Off-mesh links
Navigation polygons 2D
NavMesh 3D manuelle ou importée
```

Priorité :

```text
1. Agents différents
2. Coûts et layers
3. Obstacles dynamiques simples
4. Repath robuste
5. Liens spéciaux
```

---

## V3 recommandée

Ajouter plus tard :

```text
Recast/Detour ou équivalent
NavMesh 3D automatique
Tiled NavMesh
Async pathfinding
Crowd simulation
Smart objects
Streaming
Navigation editor avancé
```

Priorité :

```text
1. Génération automatique NavMesh
2. Tuilage
3. Rebuild partiel
4. Jobs async
5. Crowd
6. Smart objects
```

---

# 16. Résumé final

## Monde 3D

```text
NavMesh
+ A*
+ path smoothing
+ off-mesh links
+ local avoidance
+ CharacterController
```

## Monde 2D TileMap

```text
NavigationGrid2D
+ A*
+ coûts par tile
+ layers
+ obstacles dynamiques
```

## Monde 2D top-down libre

```text
Navigation polygons
+ pathfinding polygonal
+ smoothing
+ avoidance
```

## Monde 2D platformer

```text
Graphe de plateformes
+ actions de navigation
+ validation selon les capacités du personnage
```

## Règle principale

```text
La navigation calcule une intention.
Le CharacterController applique le mouvement réel.
L’animation reflète ou pilote ce mouvement.
```

C’est cette séparation qui permet d’avoir un système robuste, extensible et compatible avec le gameplay, la physique, l’animation et les cutscenes.

Decisions: see [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md).
