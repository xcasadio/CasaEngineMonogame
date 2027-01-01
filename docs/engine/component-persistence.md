# Component persistence

> **Status:** Implemented
> **Verified against:** `c954f81bd`; the disabled state of an entity against `cc11d9b38` + this change (tests); the refused values and properties against `8b505069a` + this change (tests)
> **Verification:** code, tests
> **Summary:** How a component's data is loaded from a `.world` or `.entity` file, how `[SerializedProperty]` marks the properties of a game component, and how unresolved component types are kept.
> **Code:** `ElementFactory.Load` / `LoadComponent`, `SerializedProperties`, `UnresolvedComponent`, `EditorEntityJsonSerializer`

How a component's data reaches a `.world` or `.entity` file and comes back.

## Loading

`ElementFactory.Load<T>(JObject)` creates the component from its `type` key, then calls the component's `Load(JObject)`, then reads its properties marked `[SerializedProperty]` (`SerializedProperties.Load`).

Every component node of an entity goes through `ElementFactory.LoadComponent<T>`: the root component, the `components`, the `children_component` of a scene component, in entity assets, inline entities of a world and Play snapshots.

## Unknown types

When no loaded assembly declares a node's `type` (a missing, outdated or renamed gameplay DLL), `LoadComponent` logs an error with the type, the component's name and id, and keeps the node in an `UnresolvedComponent`: an empty scene component that keeps the node's transform and leaves its children in the node. The editor writes the node back, with the component's current id and transform, so saving loses nothing. Decision: [ADR-0119](../decisions/0119-unresolved-components-are-kept.md).

## Saving (editor)

`EditorEntityJsonSerializer` writes each component with the writer of its engine type (the `switch` of `SaveComponentCore`), then writes its marked properties (`EditorSerializedPropertyWriter`). The runtime never writes assets (AGENTS.md §9.9).

An entity that is hidden or disabled writes `is_visible: false` or `is_enabled: false`; both keys are absent otherwise. A disabled entity placed from an asset writes `is_enabled: false` in its reference in the world, next to its `name`, and a reference without the key gives an enabled instance ([ADR-0583](../decisions/0583-a-disabled-entity-is-saved-as-disabled.md)).

Some engine components write nested blocks of their own: `SteeringAgentComponent` (`settings`) and `NavigationAgentComponent` (`query`), read back by their `Load` ([ADR-0491](../decisions/0491-navigation-and-steering-components-save-their-settings.md)).

## Marking the properties of a game component

```csharp
public class RaceTrackRoadComponent : EntityComponent
{
    [SerializedProperty("track_asset_id")]
    public Guid TrackAssetId { get; set; }

    [SerializedProperty("width_scale")]
    public float WidthScale { get; set; } = 1f;

    public RaceTrackRoadComponent() { }

    private RaceTrackRoadComponent(RaceTrackRoadComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override EntityComponent Clone() => new RaceTrackRoadComponent(this);
}
```

- Supported types: `bool`, `int`, `float`, `double`, `string`, `Guid`, enums (written by name), `Vector2`, `Vector3`, `Vector4`, `Quaternion` (`{x,y,z,w}`), `Color` (`{r,g,b,a}` bytes).
- The property must be public with a public getter and setter, and its JSON key unique in the type. A marked property that is not public is refused at the first use of the type ([ADR-0625](../decisions/0625-an-unknown-value-of-a-list-and-a-non-public-serialized-property-are-refused.md)).
- A missing key keeps the property's default: adding a property needs no migration of existing files.
- An enum is read by name or by number, only when the value is one of its list; a `[Flags]` enum accepts any combination of its values, and the empty one.
- An unreadable value (wrong type, unknown enum name or number) is logged with the type, the key and the component, and the property keeps its value.
- `Clone()` must copy the marked properties (`SerializedProperties.Copy`), otherwise entity templates and editor duplicates lose them.
- The component needs a public parameterless constructor and a type name unique among the loaded assemblies, since `ElementFactory` resolves types by simple name, compared case-insensitively (`ElementFactory.FindTypeByName`).

Sample: `Projects/CasaEngine.RPGDemo/Components/SampleAnnotatedComponent.cs`, on the `AnnotatedComponentSample` entity of `Projects/RPGDemo/DefaultWorld.world`.

## Limits

- No lists, no nested objects. A component that needs them overrides `Load` and needs its own editor writer.
- Decision: [ADR-0118](../decisions/0118-serialized-properties-of-game-components.md).
