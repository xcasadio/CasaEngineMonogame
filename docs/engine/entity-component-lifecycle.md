# Entity component life cycle

**Status: the contract is written, the activity state and `OnEnable` / `OnDisable` are applied (task B2), an inactive
entity is neither updated nor drawn (task B3), and the inherited visibility is read for drawing and notified (task B4); the audio
components register in the pair and every exit tolerates an `OnDisable` that throws (task B5, group G1), the physics bodies, the sprite collisions and the tile map collision objects are built in `OnEnable` and removed in `OnDisable` (group G2), and the particle effects and the video playbacks follow the activity while a view whose camera goes inactive moves to another active camera (group G3), and the character motion system and the steering index drive and list active components only, registered in the pair (group G4, which ends task B5), and the proxies get `OnBeginPlay` and `OnEndPlay` paired (task B6), and the edit world of the editor sleeps during play while closing the editor clears its worlds (task B7).** The engine keeps the phase of every entity,
`Entity.IsEnabledInHierarchy`, `Entity.IsVisibleInHierarchy` and `IsActiveInWorld` (entity and component), and raises
`OnEnable` and `OnDisable` on every component on every path in and out of a world. `Entity.Update`, `Entity.Draw`,
`World.Update`, the coroutine manager and `WorldLightCollector` read `IsActiveInWorld`; `Entity.Draw`, `WorldLightCollector` and
the editor overlays read `IsVisibleInHierarchy` and `OnVisibilityChanged` is sent to the active components. Still to come, in
`ai-agent/tasks/component-lifecycle-tasks.md`: B8 rewrites this page to describe the final behaviour.

Decisions: ADR-0164 (the contract), ADR-0165 (inactive and invisible), ADR-0166 (registration in `OnEnable` and
`OnDisable`), ADR-0167 (begin and end of play), ADR-0168 (the edit world sleeps), ADR-0169 (a view keeps an active
camera). Audit: `ai-agent/audits/analysis-component-lifecycle.md`.

## Summary

A component that registers with a system (renderer, audio, physics, motion) does it in `OnEnable` and withdraws in
`OnDisable`. The engine calls the pair once per transition, in strict alternation, on every path in and out of a world, the
editor included, and for every component, scene component or not. A component is *active* only while its entity is: entered
in a world, not leaving it, in a world that is not asleep, and enabled together with all its parents.

## The life cycle as it will be

Callbacks of a component, in order:

1. `Attach(Entity)`: the component gets its `Owner`.
2. `Initialize()`: once (guarded).
3. `InitializeWithWorld(World)`: takes the resources tied to the component's existence (graphic buffers, asset handles).
4. `OnEnable()`: when the component becomes active; the place to register with a system.
5. ... updates and draws, while active ...
6. `OnDisable()`: when it stops being active (entity or a parent disabled, world asleep, entity leaving, component removed);
   the place to unregister.
7. `Detach()`: when it leaves; gives back the resources of step 3.

Steps 4 and 6 repeat as often as the component becomes active and inactive. They never come in two of a kind.

Phases of an entity: *outside a world*, *entering* (from the moment `World` is set to the end of the entry path), *entered*,
*leaving*. `OnEnable` is raised at the end of the entry, by one pass from the parent to the children. A component attached
later to an active entity gets `OnEnable` right after its `InitializeWithWorld`. A component attached to an entity that is
leaving or outside a world gets neither.

Orders: entry and re-activation go parent first, then children; leaving, disabling and putting a world to sleep go children
first, then the parent. `OnDisable` always precedes `Detach`.

Proxies: the proxy of an entity gets `OnBeginPlay` when the entity becomes active in a world whose game has begun (after
the `OnEnable` of its components) and `OnEndPlay` once, only after a begin; `Destroy` starts the end of play. The world's
proxy gets its `OnEndPlay` at the first `Clear` even if the game never began (ADR-0167).

### Active, enabled and visible

- *Enabled* and *visible* are inherited. `Entity.IsEnabledInHierarchy` is true when the entity and all its parents are
  enabled; `Entity.IsVisibleInHierarchy` likewise for `IsVisible`. They are cached in the entity and recalculated for the
  subtree on every change, so reading them per frame costs a boolean read.
- `IsActiveInWorld` (entity and component) says whether the engine considers the object active; the engine owns it, a
  component never sets it.
- An inactive component is neither updated nor drawn, and its coroutines are suspended until it is active again (applied by
  B3: an entity that never entered a world, even one initialized with a world, does nothing when `Update` or `Draw` is called
  on it). The message bus keeps delivering to an inactive entity.
- Invisible only affects rendering. `OnVisibilityChanged(bool isVisibleInHierarchy)` reaches the active components once per
  change of the inherited state (applied by B4), the parent entity before its children; it never reaches an inactive component
  and is not raised when a component becomes active: read `IsVisibleInHierarchy` in `OnEnable` for the initial value. A handler
  that throws propagates, as `OnEnable` does.
- A callback that throws: on a path out of a world (removal, clearing, closing, `Destroy`, removal of a child entity or of a
  component, replaced root) an `OnDisable` that throws is logged and the exit goes to its end, so the other components are
  disabled and detached and nothing reaches the caller (ADR-0166). A toggle (`IsEnabled`) disables every component too, then
  gives the first exception to its caller.

## What a component that registers with a system must do

```csharp
public sealed class MyRenderedComponent : EntityComponent
{
    private IMySystem _system;
    private SomeBuffer _buffer;

    public override void InitializeWithWorld(World world)
    {
        base.InitializeWithWorld(world);
        _system = FindMySystem(world);                   // find the system through the world
        _buffer = _system.CreateBuffer();                // resource tied to existence
    }

    protected override void OnEnable()
    {
        _system.Register(this);                          // registration tied to activity
        // read Owner.IsVisibleInHierarchy here if the rendering depends on it
    }

    protected override void OnDisable()
    {
        _system.Unregister(this);
    }

    protected override void OnVisibilityChanged(bool isVisibleInHierarchy)
    {
        _system.SetVisible(this, isVisibleInHierarchy);
    }

    public override void Detach()
    {
        _buffer?.Dispose();                              // give back what InitializeWithWorld took
        _buffer = null;
        base.Detach();
    }

    public override EntityComponent Clone() => new MyRenderedComponent();
}
```

Rules: register in `OnEnable` and nowhere else, withdraw in `OnDisable` only, never set `IsActiveInWorld`, keep resources
tied to existence in `InitializeWithWorld` and `Detach` (and make a repeated `InitializeWithWorld` safe, ADR-0159).
`IMySystem`, `SomeBuffer` and `FindMySystem` stand for your own system and the way it is reached from the world (for
example `AudioListenerComponent` reads `world.Game.AudioSystemComponent.Service`).

## Effects, films and cameras

- A particle system stops and loses its particles in `OnDisable`; in `OnEnable` it starts again from the beginning when
  `PlayOnStart`, else it stays stopped. Giving it an asset while it is not active builds the runtime without playing.
- A video sprite stops in `OnDisable`; in `OnEnable` it starts again from its first picture if it was playing when it was
  disabled (an explicit `Stop()` in between cancels that). It never plays by itself when its entity enters.
- A world can sleep (editor only, ADR-0168): `World.IsAsleep` is part of the definition of active, so putting the world to sleep
  gives `OnDisable` (children first) to its active components with no `Detach`, no flag change and no end of play, and waking
  gives `OnEnable` again to the entities that are enabled. The editor sleeps the edit world while the play copy runs, so
  only the play world has a listener, bodies and registrations. When the editor closes it clears the play world, then the edit
  world, with one log line each (`CloseWorlds: cleared the <role> world '<name>'.`).
- A view whose camera stops being active while its world is the current world, awake and not being cleared moves, at the end
  of the update, to the first active camera of the world (roots in list order, each entity's own cameras then its child
  entities, depth first); without one it keeps its camera and a warning is logged once per loss of that camera (ADR-0169). Clearing, closing, an
  editor that manages the views and a sleeping world never move a view.

## Exceptions

- Lights stay collected by the per-view walk of `WorldLightCollector` (one pass per view per frame), which reads the
  inherited state; they do not register in the pair.
- Components submitted by `Draw` (models, sprites, lines) register nothing: an inactive component is not drawn.
- `OnEnabledValueChange` stays and keeps its behaviour for the games that override it, but is marked `[Obsolete]` (B5, group G4):
  no engine component overrides it any more and the entity still calls it. Override `OnEnable` and `OnDisable` instead.

## Limits

- A world dropped without `Clear` stays registered: `SetWorldToLoad(World)` and `RestoreWorld` keep the rule "the caller
  owns the world" (D6, ADR-0162).
- An entity initialized with a world but never entered through an entry path of the engine never becomes active.
- A sleeping world is an editor feature (`EditorWorldSleepService`, ADR-0168): the engine keeps the state internal and no game
  puts a world to sleep. A cleared world stays asleep if it was; the editor wakes the edit world at the end of a play and
  clears its worlds only when it closes.
- The steering index registers the engine's obstacle and wall components only: a game component that implements
  `ISteeringObstacleProvider` or `ISteeringWallProvider` is no longer listed (no such component exists in the repositories read).
