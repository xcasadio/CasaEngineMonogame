# Navigation: design notes

> **Status:** Design only
> **Verified against:** `eddd3b224`
> **Verification:** code
> **Summary:** Panorama of how engines navigate characters in 3D, 2D TileMap, top-down and platformer worlds, with the V1, V2 and V3 proposals for CasaEngine; only the V1 grid core is built (see navigation-engine-features.md).
> **Code:** none for V2 and V3; the built V1 core is in `CasaEngine/Framework/AI/Navigation/` and described in [navigation-engine-features.md](navigation-engine-features.md)

> Reading note: at `eddd3b224` a search of the code confirmed that the designed types (`NavigationSystem`, `NavMesh`, `OffMeshLink`) do not exist, which is what the status `Design only` rests on; the body below was not re-read line by line against the code. The V1 sections below (8, 12, and the V1 part of 15) are the original proposal. What was built differs on two points: no `NavigationSystem` type exists (`CharacterMotionSystem` updates `NavigationAgentComponent` and the navigation drivers), and the 2D grid lies on the X/Z plane. Sections 3, 6, 7, 13 and 14 describe things the code does not contain (3D NavMesh, navigation polygons, platformer graphs, V2 and V3 features). Sections 9 to 11 (animation, cutscene and editor debug integration) are only partly built: the cutscene `NavigateTo` action and the 2D/3D debug draw adapters exist; the rest does not.

# 1. General principle

In a modern engine, the following must be clearly separated:

```text
Navigation
    -> Find which way to go

Movement / CharacterController
    -> Apply the real movement with collision, slope, gravity, step, etc.

Animation
    -> Play the animations that fit the movement
```

Navigation should not move the character directly.

It should produce an intention:

```csharp
Vector3 DesiredVelocity;
Vector3 NextWaypoint;
bool HasPath;
bool ReachedDestination;
bool IsUsingSpecialLink;
```

Then the `CharacterController` actually applies the movement:

```csharp
MoveWithCollision(desiredVelocity);
ApplyGravity();
HandleSlope();
HandleStep();
UpdateGroundedState();
```

Finally, the animation system reacts:

```csharp
SetFloat("Speed", currentSpeed);
SetFloat("Direction", movementDirection);
SetBool("IsMoving", isMoving);
SetBool("IsJumping", isJumping);
```

---

# 2. General architecture of a navigation system

A clean architecture can be represented like this:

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

## Responsibilities

| System | Responsibility |
|---|---|
| AI / Gameplay | Decides where to go |
| NavigationAgentComponent | Stores the destination, the current path and the navigation state |
| NavigationSystem | Computes and updates the paths |
| NavigationMap | Represents the navigable areas |
| Pathfinding | Finds a path between two points |
| Steering | Converts a path into a desired direction/speed |
| Local avoidance | Corrects the trajectory to avoid agents and dynamic obstacles |
| CharacterController | Applies the real movement |
| AnimationController | Synchronizes the animation with the movement |

---

# 3. Navigation in a 3D world

## 3.1 Main representation: the NavMesh

In 3D, modern engines mostly use a **Navigation Mesh**, or **NavMesh**.

A NavMesh is a simplified version of the world geometry that contains only the surfaces where characters can walk.

```text
Full 3D geometry
    ↓ bake
Simplified NavMesh
    ↓ pathfinding
Path usable by the agents
```

Example:

```text
Real 3D world:

    wall
+-----------+
|           |
|           |
+-----------+

floor, slope, stairs, obstacles, props

NavMesh:

+----------------------+
| navigable area       |
|     obstacle removed |
| non-navigable area   |
+----------------------+
```

The NavMesh ignores the details that are useless for movement and keeps only the areas useful for navigation.

---

## 3.2 Agent parameters

A NavMesh depends on the type of character.

A small monster, a human and a boss do not have the same constraints.

Example:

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

## Examples

| Agent | Radius | Height | MaxSlope | StepHeight |
|---|---:|---:|---:|---:|
| Rat | 0.15 | 0.20 | 50° | 0.05 |
| Human | 0.35 | 1.80 | 45° | 0.30 |
| Boss | 1.20 | 3.00 | 35° | 0.40 |

A corridor can therefore be navigable for a rat but not for a boss.

---

## 3.3 Navigation costs

A navigable area can have a cost.

The chosen path is not necessarily the shortest, but often the least costly.

```text
Normal ground       cost 1
Dense grass         cost 2
Mud                 cost 4
Shallow water       cost 6
Lava                forbidden or very high cost
```

Example:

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

This makes it possible to create different behaviors depending on the agents.

Example:

```text
Human:
- avoids water
- prefers the road

Aquatic monster:
- prefers water
- can ignore some dangerous areas

Heavy robot:
- avoids fragile bridges
```

---

## 3.4 Off-mesh links

A NavMesh mostly represents continuous walking.

But some movements are special:

- jumping over a hole;
- climbing a ladder;
- going through a door;
- taking an elevator;
- jumping from a ledge;
- teleporting;
- climbing;
- using a zip line.

For this, **off-mesh links** are used.

```text
NavMesh A ----[JumpLink]---- NavMesh B
```

A navigation link states:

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

Example:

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

The pathfinding knows that the link exists.

But executing the link belongs to gameplay:

```text
Navigation:
    "The JumpLink must be used"

Gameplay:
    "I play the jump animation"

CharacterController:
    "I actually move the character"

Animation:
    "I synchronize the jump"
```

---

## 3.5 3D pathfinding

3D pathfinding on a NavMesh is generally done in several steps:

```text
1. Find the start polygon
2. Find the destination polygon
3. Run A* on the polygons
4. Get a sequence of polygons
5. Simplify the path
6. Produce usable waypoints
```

Raw path:

```text
Poly 12 -> Poly 18 -> Poly 19 -> Poly 25 -> Poly 31
```

Final path:

```text
(10, 0, 4)
(16, 0, 8)
(24, 0, 12)
```

---

## 3.6 Path smoothing

The raw path is not always natural.

It often has to be smoothed.

Without smoothing:

```text
x -> x -> x -> x
```

With smoothing:

```text
x ---------> x -----> x
```

The engine can use:

- funnel algorithm;
- string pulling;
- waypoint simplification;
- progressive steering toward the next point;
- turn anticipation.

---

## 3.7 Local avoidance

Global pathfinding is not enough.

Examples:

- two NPCs want to go through the same corridor;
- the player temporarily blocks a path;
- a dynamic obstacle appears;
- several enemies surround a target;
- a crowd moves.

A local avoidance layer is therefore added.

```text
Global path
    ↓
Desired direction
    ↓
Correction according to the other agents
    ↓
Correction according to the dynamic obstacles
    ↓
Final DesiredVelocity
```

Important:

```text
Local avoidance ≠ physical collision
```

Local avoidance proposes a corrected velocity.

The CharacterController then checks whether the movement is really possible.

---

## 3.8 Dynamic navigation

A modern world can change:

- a door that opens;
- a door that closes;
- a bridge that collapses;
- a moved obstacle;
- a destroyed building;
- an elevator that changes floor;
- a character that blocks a passage.

The following must therefore be planned:

```text
Dynamic obstacle
    -> temporarily modifies the navigation

Partial rebuild
    -> recomputes a portion of the NavMesh

Repath
    -> recomputes the path of some agents
```

---

# 4. Navigation in a 2D world

2D navigation depends heavily on the type of game.

There are three main cases:

```text
2D TileMap
Free 2D top-down
2D platformer
```

---

# 5. 2D TileMap navigation

## 5.1 Navigation grid

In a 2D game based on a TileMap, the most natural solution is often an A* grid.

Each tile becomes a node.

```text
[ ][ ][X][ ][ ]
[ ][ ][X][ ][ ]
[ ][ ][ ][ ][ ]
[ ][X][X][X][ ]
[ ][ ][ ][ ][ ]
```

`X` represents a blocked tile.

Each tile can contain:

```csharp
public sealed class NavigationTile
{
    public bool Walkable;
    public float Cost;
    public NavigationLayerMask Layers;
}
```

---

## 5.2 Properties per tile

Example of data:

```text
Normal ground   walkable    cost 1
Grass           walkable    cost 2
Mud             walkable    cost 4
Water           variable    cost 6
Wall            blocked
Closed door     blocked
Open door       walkable
```

Example:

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

## 5.3 Allowed movements

Depending on the game, the following are allowed:

```text
4 directions:
up, down, left, right

8 directions:
up, down, left, right, diagonals

free movement:
grid only used to compute an approximate path
```

With 4 directions:

```text
  N
W + E
  S
```

With 8 directions:

```text
NW N NE
 W + E
SW S SE
```

Beware of diagonals.

If two orthogonal tiles are blocked, the diagonal often has to be forbidden so that the agent does not cut through a corner.

```text
[X][ ]
[ ][A]

A should not necessarily be able to go diagonally toward the top-left.
```

---

## 5.4 A* pathfinding

A* is the classic choice for a grid.

It uses:

```text
G = cost from the start
H = estimate toward the goal
F = G + H
```

For a TileMap:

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

## 5.5 TileMap and layers

In an engine with TileMaps, not all layers necessarily have to take part in navigation.

Example:

```text
GroundLayer
    -> visual ground

CollisionLayer
    -> walls, obstacles

DecorationLayer
    -> trees, bushes, details

NavigationLayer
    -> explicit navigation data
```

Recommended approach:

```text
Do not deduce all the navigation only from the visual rendering.

Create a clear navigation or collision layer.
```

This avoids depending on the name of the tiles or on their appearance.

---

## 5.6 Different agents

The same world can be crossed differently depending on the agent.

Example:

```text
Human:
- walks on the ground
- does not cross water

Fish:
- crosses water
- does not cross land

Ghost:
- crosses some walls

Flying:
- ignores ground obstacles
```

A mask must therefore be planned:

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

# 6. Free 2D top-down navigation

## 6.1 Navigation polygons

For a 2D top-down game with fluid movement, a grid can be too rigid.

Navigation polygons can be used.

```text
+------------------------+
| navigable area         |
|                        |
|    +------------+      |
|    | obstacle   |      |
|    +------------+      |
|                        |
+------------------------+
```

The world is represented by navigable 2D surfaces.

The agent can move freely inside them.

---

## 6.2 Advantages

Navigation polygons are useful for:

- top-down games without a visible grid;
- action RPGs;
- games with fluid trajectories;
- organic environments;
- areas not aligned on tiles.

---

## 6.3 Drawbacks

They are more complex to generate and edit.

For an in-house engine, it is often preferable to start with:

```text
V1: A* grid
V2: manual navigation polygons
V3: automatic generation
```

---

# 7. 2D platformer navigation

## 7.1 Specific problem

A platformer is not only a 2D world.

Gravity changes everything.

The path is not only:

```text
go from A to B
```

But rather:

```text
which sequence of actions makes it possible to reach B?
```

Examples of actions:

- walking;
- jumping;
- falling;
- dropping down from a platform;
- climbing;
- using a ladder;
- wall jump;
- dash;
- using a spring;
- taking a moving platform.

---

## 7.2 Platform graph

The level is often represented as a graph.

```text
Platform A ----walk---- Platform A end
     |                       |
   jump                    fall
     ↓                       ↓
Platform B ------------walk------------
```

Each link represents an action.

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

A link contains:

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

## 7.3 Platformer pathfinding

The pathfinding must know whether the action is possible.

Example:

```text
Is platform B reachable from A with:
- the character's jump height?
- its horizontal speed?
- its gravity?
- its dash?
- its wall jump?
```

The platformer navigation system therefore depends heavily on the CharacterController.

---

# 8. Interaction with the CharacterController

Navigation must not replace the CharacterController.

The right split is:

```text
NavigationAgent
    -> computes destination, query and path

CharacterControllerNavigationDriverComponent
    -> follows the waypoints and converts them into a Vector2 intent

CharacterController
    -> applies the real movement via SetMoveIntent + Update

AnimationController
    -> plays the matching animation
```

## Example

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
        // follows the waypoints then calls CharacterControllerComponent.SetMoveIntent(Vector2)
    }

    public void MoveTo(Vector3 destination, float stoppingDistance = 0.1f)
    {
        // high-level shortcut for a direct destination
    }
}
```

In CasaEngine, the navigation system therefore gives a path to the driver. It does not call `CharacterControllerComponent.Move(...)` directly.

---

# 9. Interaction with animation

The navigation system provides information.

The animation system decides what to play.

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

Examples of animations:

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

# 10. Interaction with cutscenes

A cutscene may want to control a character.

Control modes must therefore be planned:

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

Example:

```text
AI mode:
    the AI or the navigation chooses a destination and drives a driver

Script mode:
    a gameplay script temporarily drives the character

Cutscene mode:
    a script imposes position, speed or animation

Player mode:
    the player input controls the movement
```

The navigation system must be able to be suspended:

```csharp
navigationDriver.Cancel();
```

Or controlled by a cutscene:

```csharp
navigationDriver.MoveTo(targetPosition);
```

---

# 11. Debugging and editor visualization

A navigation system must be visible in the editor.

To display:

```text
NavMesh / navigable grid
blocked areas
navigation costs
agent destination
current path
waypoints
desired velocity
local avoidance radius
off-mesh links
dynamic obstacles
```

Example of debug draw:

```csharp
navigationDebug.DrawNavigationMap();
navigationDebug.DrawAgentPath(agent);
navigationDebug.DrawAgentDesiredVelocity(agent);
navigationDebug.DrawNavigationLinks();
```

For CasaEngine, this debug draw must use the existing backends:

```text
Renderer2DComponent
    -> TileMap grid, visible cells, costs, 2D path

Line3dRendererComponent
    -> 3D paths, links, simple NavMesh outlines
```

The navigation debug must limit the number of primitives per frame and cull by view. The existing renderers are suited to a light debug overlay, but not to the permanent display of a full grid or a dense NavMesh without a budget.

---

# 12. V1 - Simple and testable core

## Goal

V1 must be small, robust and quickly usable.

It must make it possible to:

- move a character toward a destination;
- compute a path in a 2D TileMap;
- separate navigation and CharacterController;
- visualize the path in debug;
- test the system easily.

---

## V1 scope

### Included

```text
NavigationAgentComponent
NavigationSystem
NavigationGrid2D
GridPathfinder2D
NavigationPath
NavigationQuery
Navigation debug draw via Renderer2DComponent / Line3dRendererComponent
CharacterController integration via CharacterControllerNavigationDriverComponent
```

### Not included

```text
3D NavMesh
Complex avoidance
Crowd simulation
Advanced dynamic rebuild
Advanced platformer navigation
Streaming
Multithreading
```

---

## Proposed V1 classes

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
        // GridPathfinder2D dedicated to the TileMap, not PathPlanner<T>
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

## V1 update

```text
1. If the agent has a destination and no path:
       compute a path

2. If a path is found:
    store the path in the agent

3. Send the waypoints to the CharacterControllerNavigationDriverComponent

4. The driver follows the waypoints and produces SetMoveIntent(Vector2)

5. The CharacterController applies the movement in its Update
```

Pseudo-code:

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

## V1 for CasaEngine

For CasaEngine, the recommended V1 would be:

```text
TileMapData + explicit navigation layer -> NavigationGrid2D
NavigationGrid2D -> GridPathfinder2D -> NavigationPath
World -> NavigationSystem
NavigationSystem -> CharacterControllerNavigationDriverComponent.SetPath(...)
CharacterControllerNavigationDriverComponent -> CharacterControllerComponent.SetMoveIntent(Vector2)
Renderer2DComponent / Line3dRendererComponent -> displays path, grid and links
```

### Why start with 2D?

Because:

- it is simpler to test;
- it fits well with TileMaps;
- A* is stable and easy to validate;
- it already imposes the right architecture;
- the Navigation / CharacterController separation will be reusable in 3D.

---

# 13. V2 - Modern engine system

## Goal

V2 turns the V1 core into a real system usable in a more complex game.

It adds:

- multiple agents;
- navigation costs;
- navigation layers;
- simple dynamic obstacles;
- path recomputation;
- path smoothing;
- simple off-mesh links;
- fuller editor debug;
- first 3D foundations.

---

## V2 scope

### Included

```text
Navigation layers
Area costs
Multiple agent types
Path smoothing
Simple dynamic obstacles
Automatic repath
Off-mesh links
Optional 2D navigation polygons
Start of a manual or imported 3D NavMesh
Advanced debug
```

### Not included

```text
Advanced crowd simulation
NavMesh streaming
Async jobs
Full Recast generation
Hierarchical navigation
```

---

## Navigation layers

Each agent can have a navigation mask.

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

Example:

```text
Human:
    Ground, Door

Fish:
    Water

Ghost:
    Ground, Door, Dangerous

Flying:
    Flying
```

---

## Area costs

Each area can have a cost.

```csharp
public sealed class NavigationArea
{
    public NavigationLayerMask Layer;
    public float Cost;
}
```

The pathfinding must integrate this cost into A*.

```text
cost = movementCost * areaCost
```

---

## Simple dynamic obstacles

A dynamic obstacle can temporarily block cells.

Examples:

- a pushed crate;
- a closed door;
- a character blocking a passage;
- a destructible element;
- a bridge activated/deactivated.

```csharp
public sealed class DynamicNavigationObstacleComponent : Component
{
    public BoundingBox Bounds;
    public bool BlocksNavigation;
    public float AdditionalCost;
}
```

In V2, it can stay simple:

```text
TileMap/Grid:
    mark cells as blocked or costly

NavMesh:
    mark an area as temporarily forbidden
```

---

## Automatic repath

An agent must be able to recompute its path if:

```text
its destination changes
its path is blocked
it is pushed off the path
a dynamic obstacle appears
it has not advanced for a certain time
```

Example:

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

In V2, agents must be prevented from mechanically following every cell.

For a grid:

```text
A* produces:
[0,0] [1,0] [2,0] [3,1] [4,2]

Smoothing produces:
[0,0] [2,0] [4,2]
```

With line-of-sight:

```csharp
if (HasLineOfSight(pointA, pointC))
{
    remove pointB;
}
```

---

## V2 off-mesh links

In V2, simple links can be added:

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

Examples:

```text
DoorLink
JumpLink
LadderLink
TeleportLink
```

The path can contain special segments:

```csharp
public enum NavigationPathSegmentType
{
    Move,
    Link
}
```

---

## 2D navigation polygons

For V2, you can add a manual 2D polygon system.

```text
The editor makes it possible to draw a navigable region.
The pathfinding uses a polygon graph.
```

This makes it possible to support 2D top-down games that are not based on a grid.

---

## Start of the 3D NavMesh

For V2, two options:

### Option A: manual NavMesh

The editor makes it possible to place navigation polygons.

Advantages:

- simple;
- controllable;
- no need for automatic generation;
- enough for prototypes.

Drawbacks:

- not suited to large worlds;
- tedious to maintain.

### Option B: import a NavMesh

Import a NavMesh from an external tool.

Advantages:

- avoids writing a generator right away;
- makes it possible to test the 3D architecture.

Drawbacks:

- depends on an external pipeline;
- less integrated into the editor.

---

## V2 debug

To display:

```text
Grid / NavMesh
navigation costs
layers
computed paths
waypoints after smoothing
destination
desired speed
dynamic obstacles
links
state of each agent
```

---

# 14. V3 - Advanced system close to a professional engine

## Goal

V3 aims at a system close to advanced modern engines.

It adds:

- automatically generated 3D NavMesh;
- NavMesh tiling;
- streaming;
- partial rebuild;
- crowd simulation;
- asynchronous pathfinding;
- hierarchical navigation;
- smart objects;
- advanced cutscene/gameplay/animation integration.

---

## V3 scope

### Included

```text
Recast/Detour or equivalent
Tiled NavMesh
Partial rebuild
Navigation streaming
Crowd simulation
Advanced local avoidance
Async pathfinding
Hierarchical pathfinding
Smart navigation links
Smart objects
Advanced navigation editor
```

---

## Automatic NavMesh generation

The engine analyzes:

```text
static geometry
colliders
slopes
step heights
obstacles
exclusion volumes
cost volumes
agent types
```

Then it generates a NavMesh automatically.

Pipeline:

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

## Tiled NavMesh

For large worlds, a single big NavMesh is not suitable.

The navigation must be split into tiles.

```text
+----+----+----+
| T1 | T2 | T3 |
+----+----+----+
| T4 | T5 | T6 |
+----+----+----+
| T7 | T8 | T9 |
+----+----+----+
```

Advantages:

- partial rebuild;
- streaming;
- better memory use;
- parallel generation;
- loading/unloading per area.

---

## Partial rebuild

If a part of the world changes, only the affected tiles must be recomputed.

Example:

```text
A bridge collapses
    -> only the tiles near the bridge are rebaked
```

Not the whole world.

---

## Asynchronous pathfinding

In a modern game, the pathfinding of many agents must not block the frame.

A request system is needed:

```csharp
public sealed class NavigationPathRequest
{
    public Vector3 Start;
    public Vector3 End;
    public NavigationQuery Query;
    public Action<NavigationPathResult> Callback;
}
```

Pipeline:

```text
Game thread
    -> enqueue request

Navigation worker
    -> calculate path

Game thread
    -> apply result
```

---

## Hierarchical navigation

For large worlds, direct A* can be too costly.

Hierarchical navigation can be used:

```text
Local level:
    tiles / polys

Regional level:
    rooms / sectors

Global level:
    zones / chunks
```

The engine first looks for a global path, then details it locally.

---

## Crowd simulation

V3 can integrate a real crowd simulation.

Goals:

- avoid collisions between agents;
- maintain a natural flow;
- avoid blockages;
- handle groups;
- handle priorities.

Examples:

```text
A fast agent goes around a slow agent
A priority guard pushes through the crowd
A group keeps a formation
NPCs avoid the player
```

---

## Smart Objects

Modern engines do not limit themselves to a NavMesh.

They use interactive navigation objects.

Examples:

```text
door
ladder
cover
chair
button
vehicle
elevator
jump point
```

A Smart Object describes:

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

Example:

```text
The AI wants to go into a room.
The path contains a door.
The door is a Smart Object.
The AI reserves the door, plays the animation, opens it, goes through, then releases the door.
```

---

## Advanced animation integration

In V3, animations can control the movement.

This is the case with root motion.

In this case:

```text
Navigation
    -> proposes a trajectory

Animation
    -> produces the real movement

CharacterController
    -> validates collision and position

Navigation
    -> corrects progressively
```

This is useful for:

- attacks;
- jumps;
- dodges;
- interactions;
- cinematics;
- realistic movements.

---

## Advanced cutscene integration

In V3, a cutscene can request:

```text
MoveTo
FaceTarget
UseSmartObject
PlayAnimationAndWait
FollowSpline
WaitUntilReached
```

Example:

```csharp
cutscene.Sequence(
    MoveTo(npc, door.EntryPoint),
    UseSmartObject(npc, door),
    MoveTo(npc, chair.Position),
    PlayAnimation(npc, "Sit")
);
```

---

# 15. Recommended roadmap for CasaEngine

## Recommended V1

Start with:

```text
Explicit TileMap navigation layer
NavigationGrid2D
GridPathfinder2D
NavigationPath / NavigationQuery
NavigationSystem
CharacterControllerNavigationDriverComponent
Renderer2DComponent / Line3dRendererComponent debug draw
```

Priority:

```text
1. Explicit TileMap navigation storage
2. Unit tests for grid, costs, diagonals and impossible path
3. Dedicated grid pathfinding, without PathPlanner<T>
4. CharacterController integration via driver
5. Visual debug with a primitive budget
```

---

## Recommended V2

Then add:

```text
Navigation layers
Area costs
Dynamic obstacles
Repath
Path smoothing
Off-mesh links
2D navigation polygons
Manual or imported 3D NavMesh
```

Priority:

```text
1. Different agents
2. Costs and layers
3. Simple dynamic obstacles
4. Robust repath
5. Special links
```

---

## Recommended V3

Add later:

```text
Recast/Detour or equivalent
Automatic 3D NavMesh
Tiled NavMesh
Async pathfinding
Crowd simulation
Smart objects
Streaming
Advanced navigation editor
```

Priority:

```text
1. Automatic NavMesh generation
2. Tiling
3. Partial rebuild
4. Async jobs
5. Crowd
6. Smart objects
```

---

# 16. Final summary

## 3D world

```text
NavMesh
+ A*
+ path smoothing
+ off-mesh links
+ local avoidance
+ CharacterController
```

## 2D TileMap world

```text
NavigationGrid2D
+ A*
+ costs per tile
+ layers
+ dynamic obstacles
```

## Free 2D top-down world

```text
Navigation polygons
+ polygonal pathfinding
+ smoothing
+ avoidance
```

## 2D platformer world

```text
Platform graph
+ navigation actions
+ validation according to the character's abilities
```

## Main rule

```text
Navigation computes an intention.
The CharacterController applies the real movement.
Animation reflects or drives this movement.
```

This separation is what makes it possible to have a system that is robust, extensible and compatible with gameplay, physics, animation and cutscenes.

Decisions: see [ADR-0023](../decisions/0023-navigation-v1-on-tilemap-grids.md).
