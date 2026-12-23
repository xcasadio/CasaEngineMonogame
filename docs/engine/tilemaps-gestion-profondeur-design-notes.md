# TileMap depth handling: design notes

> **Status:** Design only
> **Verified against:** `3488c77ec`
> **Verification:** code
> **Summary:** Proposals for TileMap depth handling that the code does not contain: elevation resolver, sortable objects from object layers, sorting groups, a per-view 2D render queue, and the matching samples.
> **Code:** none yet; the built part is described in [tilemaps-gestion-profondeur.md](tilemaps-gestion-profondeur.md)

These passages describe elements absent from the code (no `TileMapDepthResolver`, `SortingGroup2D`, `RenderItem2D` or `RenderQueue2D` exists; `TileMapDepthSettings.SpawnAsEntity` and `EmitsSortableObjects` are read by no rendering code). The content is taken over as is from the main document.

---

## Elevation resolution

For characters, the elevation can come from several sources:

```text
- explicit value on the entity;
- volume or zone of the map;
- TileMap object layer;
- custom property of a tile or layer;
- gameplay script during a stair / bridge transition.
```

Possible name: `TileMapDepthResolver`.

Responsibilities:

```text
- convert a world SortAnchor to a TileMap cell if needed;
- read the relevant depth zones;
- return an elevation and possibly a recommended pass/layer;
- not handle collision in place of the physics system.
```

This resolution must be optional. An entity outside a TileMap or in a non-tilemap scene must stay renderable.

---

## Sortable objects coming from the TileMap

Tall objects must not stay a collection of independent tiles if a character has to pass in front of or behind them.

They must become sortable objects or entities.

Examples:

```text
TreeProp
LampPostProp
ColumnProp
ChestEntity
BridgeEntity
DoorEntity
```

Possible sources:

```text
- Tiled object layer;
- CasaEngine object layer;
- tile with custom properties indicating a prefab;
- layer marked ObjectSource;
- editor conversion from a tile selection to a prop.
```

Examples of properties on an object:

```text
entity.prefab = Props/Tree01
depth.renderPass = YSortedWorld
depth.sortingLayer = Props
depth.sortAnchor = 16,48
depth.elevation = 0
depth.localSortOffset = 0
collision.profile = TreeTrunk
```

The runtime can then create a sortable entity or renderable from this object.


---

## Composite objects and SortingGroup

A composite object must not be mixed with the player tile by tile.

Example of a composite tree:

```text
Tree01
    left trunk
    right trunk
    left foliage
    right foliage
```

The complete group must have a single `SortAnchor`, usually the base of the trunk.

Possible name: `SortingGroup2D`.

Responsibilities:

```text
- provide a single external sort key;
- keep a stable internal order;
- contain several sprites or sub-renderables;
- allow separate foreground parts if needed.
```

Two models are useful.

### Mode A: whole sortable object

```text
Tree01
    RenderPass = YSortedWorld
    SortAnchor = base of the trunk
    internal parts = trunk + foliage
```

Simple and sufficient for many props.

### Mode B: split object

```text
Tree01Trunk
    RenderPass = YSortedWorld
    SortAnchor = base of the trunk

Tree01Canopy
    RenderPass = Foreground
    always in front
```

Cleaner for large trees, arches, roofs and cave entrances.

---

---

## Rendering: recommended integration

The target system must collect the 2D items visible in the current view, compute their `RenderSortKey2D`, then draw them in order.

Important: capturing delegates and per-frame allocations must be avoided in the `Draw` paths.

A `RenderItem2D` should therefore not be a simple `Action Draw`. It should rather contain a render command or a reference to an existing renderer with prepared data.

Conceptual form:

```text
RenderItem2D
    SortKey
    Kind
    RendererId or RenderQueue
    Texture / Buffer / SpriteId / Material depending on the type
    WorldMatrix
    SourceRectangle
    Color
```

The system must stay compatible with the existing renderers:

```text
SpriteRendererComponent
Renderer2DComponent
ParticleRendererComponent
Line3dRendererComponent
```

Recommended approach:

```text
1. The components produce 2D render commands.
2. The commands carry a sort key.
3. A per-view 2D queue sorts the commands.
4. The commands are dispatched to the existing renderers.
5. The renderers flush in the context of the current RenderFrame.
```

This approach lets characters and TileMaps take part in the same visual order without `TileMapComponent` knowing the gameplay classes.

---

## Practical cases

### Character and tree

```text
Player
    RenderPass = YSortedWorld
    SortingLayer = Characters
    SortAnchor = feet

TreeTrunk
    RenderPass = YSortedWorld
    SortingLayer = Props
    SortAnchor = base of the trunk
```

If the player's `SortCoordinate` is smaller than the tree's, the player is drawn before the tree and appears behind it.

If the player's `SortCoordinate` is larger, the player is drawn after the tree and appears in front of it.

### Foliage always in front

```text
TreeCanopy
    RenderPass = Foreground
    SortingLayer = ForegroundCanopy
```

The canopy does not take part in the Y-sort with the player. It stays in front.

### Bridge

```text
BridgeDeck
    RenderPass = YSortedWorld
    Elevation = 1

PlayerUnderBridge
    RenderPass = YSortedWorld
    Elevation = 0

PlayerOnBridge
    RenderPass = YSortedWorld
    Elevation = 1
```

A player on the ground does not pass in front of the bridge only because they are lower on the screen. A player on the bridge is sorted in the same elevation as the bridge.

### Shadow and character

```text
CharacterShadow
    same SortAnchor as the character
    LocalSortOffset = -10

CharacterBody
    same SortAnchor as the character
    LocalSortOffset = 0
```

The shadow stays just behind the body without changing the position of the entity.

---

## Object properties not read by the runtime

The keys `entity.prefab` and `collision.profile` and the layer key `depth.spawnAsEntities` cited in the examples are read by no code (only `depth.spawnAsEntity` is, and its result is not consumed at rendering).

Example of a Tiled object:

```text
name = tree_01
type = Prop
entity.prefab = Props/Tree01
depth.renderPass = YSortedWorld
depth.sortingLayer = Props
depth.sortAnchorX = 16
depth.sortAnchorY = 48
depth.elevation = 0
collision.profile = TreeTrunk
```

---

## Separation from collision, navigation and gameplay

Visual depth must not directly drive collision.

A single object can have:

```text
VisualBounds
    whole visible size

SortAnchor
    visual contact point with the ground

CollisionShape
    real physical zone

NavigationCost
    information for pathfinding

InteractionBounds
    gameplay interaction zone
```

Tree example:

```text
VisualBounds = trunk + foliage
SortAnchor = base of the trunk
CollisionShape = small rectangle around the trunk
InteractionBounds = zone close to the trunk
```

Bridge example:

```text
VisualElevation = 1
WalkableElevation = 1 on the deck
GroundPassageElevation = 0 under the bridge
Collision = depends on the player state and on the zone
```

---

---
## Remaining migration steps

### Step 6: convert object layers to sortable entities or props (not done)

Use `TileMapObjectLayerData` and the `entity.*` / `depth.*` properties to create sortable entities or renderables.

Expected result: trees, chests, posts and bridges can be placed in the TileMap editor and rendered with the characters.

**Not built.** `TileMapDepthSettings.SpawnAsEntity` and `EmitsSortableObjects` are read at load time (`TileMapObjectLayerData`, `TileMapLayerData`) but no rendering code converts an object layer into a sortable entity or renderable.

### Step 7: handle elevation and special zones

Add an optional elevation resolution for bridges, stairs and platforms.

Expected result: a character can pass under or over a bridge without cheating with a global `z_offset`.

### Step 8: add samples and validations

Create a test scene containing at least:

```text
- player in front of / behind a tree;
- foreground canopy;
- sortable chest;
- bridge with two elevations;
- two entities at the same Y to test StableId;
- chunked ground TileMap kept.
```

---

## Summary

Modern depth handling for CasaEngine must be a common 2D rendering system, not logic hidden in the TileMap.

The target model is:

```text
TileMap
    provides fixed layers, chunks, object layers, zones and metadata

Entities
    provide SortAnchor, layer, elevation and local offsets

DepthResolver
    resolves the map information useful to the entities

RenderSortKey2D
    provides a stable and explicit order

Per-view RenderQueue2D
    sorts TileMap, props, characters and effects in the same visual space
```

With this model, characters integrate naturally into a TileMap world without becoming tiles, without breaking chunking, and without multiplying special cases in `TileMapComponent`.
