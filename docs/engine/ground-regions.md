# Ground regions and the interaction target by facing

> **Status:** Implemented
> **Verified against:** `941f146a` (code of ADR-0285 to ADR-0287 replayed on the single triangle field of ADR-0282 and ADR-0283)
> **Summary:** `World.GroundRegions`: polygons of the ground added at run time, the "first region that contains this point" query, enter, inside and exit events for characters, the debug draw, and the `SolidRegistry.TryFindInteractionTarget` overload that takes its facing and up axis from the caller.
> **Code:** `CasaEngine/Framework/Scene/Regions/`, `CasaEngine/Framework/Scene/Solids/SolidRegistry.cs`, `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.Regions.cs`, `CharacterControllerSettings.cs`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`

A world can hold polygonal regions of its ground and tell when a character enters, stays in or leaves them, whatever its collision field (a field of triangles or none). A second function finds the interactive solid in front of an entity from an orientation the caller gives, which a world without a field of triangles, or a controller that does not write its heading, needs. Neither function reads any input: the game turns a button into a query. Decisions: [ADR-0285](../decisions/0285-ground-regions-are-polygons-a-game-adds-to-the-world-at-run-time.md) (the regions), [ADR-0286](../decisions/0286-ground-regions-raise-enter-inside-and-exit-events-for-characters.md) (the events), [ADR-0287](../decisions/0287-the-interaction-target-search-can-take-its-facing-and-up-axis-from-the-caller.md) (the target search).

## Regions

`World.GroundRegions` (`GroundRegionSystem`) is filled by the game at run time and is not serialized; `World.Clear` empties it, `World.ClearEntities` leaves it.

```csharp
var corners = new[] { new Vector3(0, 0, 0), new Vector3(4, 0, 0), new Vector3(4, 0, 3), new Vector3(0, 0, 3) };
world.GroundRegions.Add(id: 1, corners, up: Vector3.Up);
world.GroundRegions.SetActive(1, false);
world.GroundRegions.Remove(1);
```

- A region has a unique integer id, three vertices or more in world coordinates (copied), an up axis (any finite non-zero vector, normalized) and an active flag. `Add` refuses a duplicate id, fewer than three vertices, a non-finite coordinate and a zero or non-finite axis.
- A point is inside when its projection on the plane perpendicular to the up axis is inside the projection of the polygon: the height along the axis is ignored. The polygon is simple, convex or not; one that crosses itself is read with the even-odd rule. **The border counts as inside**, within 1e-5 in the plane. `GroundRegionSystem.Contains(region, point)` does that test and ignores the active flag.
- `TryFindFirstContaining(position, out region)` returns the first **active** region, in the order of addition, that contains the position: this is how a game answers an action button.

```csharp
if (actionPressed && world.GroundRegions.TryFindFirstContaining(player.RootComponent.Position, out var region))
{
    Activate(region.Id);
}
```

## Events

A controller with `CharacterControllerSettings.RaisesRegionEvents` (JSON `raises_region_events`, false by default) is evaluated once per step of the character motion system, right after the trigger segments, on the position of its root. `GroundRegionSystem.EventRaised` gives `GroundRegionEvent` structures (`Kind`, `Region`, `Controller`, `Entity`), with no allocation.

| Kind | When |
|---|---|
| `Exited` | in the region at the previous evaluation, not now (moved out, region made inactive, or removed) |
| `Entered` | in the region now, not at the previous evaluation |
| `Inside` | in the region now, including the step of `Entered` |

- For each character, in the order of the motion system: all the exits, then all the entries, then all the presences, each in the order the regions were added. A removed region keeps the place it had and the event carries the region that was removed.
- The events of a step are all computed before the first is raised: a handler may add, remove or activate regions, and the change applies from the next step.
- The memberships of a controller are emptied without any event when it is cloned (the clone starts empty), when `RestoreStateSnapshot` is called, when the setting is found false at a step, and when the controller leaves the motion system (including `CharacterMotionSystem.Clear`). The next step then raises an `Entered` for a region the position is in.
- A controller that ran no step (disabled, for example) is still evaluated on its root; a controller whose entity has no root is left alone.
- The events follow the step of the motion system, once per rendered frame unless the world has a fixed step ([ADR-0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md)). A game that runs its logic at another rate asks `TryFindFirstContaining` on its own cadence.

## Debug draw

`PhysicsDebugViewRendererComponent` draws the outline of every region after the trigger segments, whatever the field: yellow when active, grey when inactive. No allocation.

## Interaction target by facing

`World.Solids.TryFindInteractionTarget(entity, facing, up, range, coneHalfAngle, maxVerticalGap, out target)` has the rules of the controller overload (see [walk-mesh.md](walk-mesh.md#solids-and-who-to-talk-to)): the candidates are the solids with `is_interactive`, the one closest in angle to the facing wins inside the cone, the horizontal distance must be under `range` plus the radius of the entity, the vertical gap along `up` at most `maxVerticalGap`, a tie goes to the first in registry order. What differs:

- the orientation is a direction in world coordinates, projected on the horizontal plane (perpendicular to `up`) and normalized; with nothing left (zero, or parallel to `up`) nothing is found. `up` is normalized; a non-finite `facing` or `up`, or a zero `up`, throws `ArgumentOutOfRangeException`;
- no collision field and no character controller are needed, only a root; the radius of the entity is that of its `SolidCylinderComponent`, else of its controller, else 0.

```csharp
var facing = Vector3.Transform(Vector3.UnitZ, player.RootComponent.Orientation);
if (world.Solids.TryFindInteractionTarget(player, facing, Vector3.Up, range: 1.5f, coneHalfAngle: MathF.PI / 4f, maxVerticalGap: 1f, out var target))
{
    StartDialog(target);
}
```

Outside the heading mode of the controller (`HeadingDeflect`, ADR-0283), the controller does not write its heading: the game writes the orientation (the demo turns the root toward the last move intent).

## Demo

`TriangleCollisionFieldDemo` (Physics theme of `CasaEngine.Demos`) has two ground regions drawn in yellow, two interactive blocks, a pawn whose root faces its last move, an on-screen text (region under the pawn, last events, last target) and the action `TriangleField.Interact` (E / Y). Each event and each answer is written to the log as `[GroundRegion] Entered|Inside|Exited <id>` (`Inside` once per entry) and `[Interaction] <name>|none`. `CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1` makes the pawn cross the first region, look toward each block and ask for its target, then walk up the ramp.

## Limits

- Segment events and the blocking by solids apply only in the heading mode of the controller (`HeadingDeflect`, ADR-0283); the regions apply in every mode.
- No asset format and no editor for regions: they are added by code.
- The position is sampled once per step: a character that crosses a thin region between two steps raises nothing.
- A character costs one pass over all the regions per step: meant for the few dozens of regions of a field.
