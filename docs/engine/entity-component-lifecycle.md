# Entity component life cycle

> **Status:** Implemented
> **Verified against:** `81ab6c5be`
> **Verification:** code, tests, manual check missing
> **Summary:** The life cycle contract of an entity's components: entry into a world, activation and visibility, begin and end of play, exit, destruction, what the editor does around play, and how a game leaves a world and comes back to it.
> **Code:** `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine.EditorServices/PlayMode/EditorWorldSleepService.cs`, `CasaEngine/Framework/Application/GameManager.cs`, `CasaEngine.Demos/Demos/WorldResumeDemo.cs`

**Status: implemented** (chantier `docs/tasks/archive/component-lifecycle-tasks.md`, tranche 2, tasks B1 to B7). Decisions:
[ADR-0255](../decisions/0255-the-component-life-cycle-contract.md) (the contract),
[ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md)
(inactive and invisible),
[ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md) (registration in `OnEnable` and `OnDisable`),
[ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md) (begin and end of play),
[ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md) (the edit world sleeps),
[ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md) (a view keeps an active camera),
[ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) (a world sleeps while another plays, then resumes). The first tranche
([ADR-0248](../decisions/0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) to
[ADR-0254](../decisions/0254-a-static-sprites-collision-contacts-are-dispatched-like-those-of-the-other-collideable-components.md))
made every exit detach and every entry once-only. Audit: `docs/audits/analysis-component-lifecycle.md`.

## 1. Summary

A component that registers with a system (renderer, audio, physics, motion) registers in `OnEnable` and withdraws in
`OnDisable`. The engine raises the pair once per transition, in strict alternation, on every path in and out of a world
(editor included), for every component, scene component or not. A component is *active* only while its entity is: entered
in a world, not leaving it, in a world that is not asleep, and enabled together with all its parents. An inactive component
is neither updated nor drawn. Invisible only affects rendering.

## 2. The callbacks, in order

([ADR-0255](../decisions/0255-the-component-life-cycle-contract.md))

| # | Callback | When | Who |
|---|---|---|---|
| 1 | `Attach(Entity)` | the component gets its `Owner` | every component |
| 2 | `Initialize()` | once, guarded | every component |
| 3 | `InitializeWithWorld(World)` | the entity enters a world (or the component is attached to an entity that is entering or entered); take the resources tied to existence (buffers, asset handles) | every component |
| 4 | `OnEnable()` | the component becomes active; the place to register with a system | every component |
| 5 | `OnVisibilityChanged(bool)` | the inherited visibility changes while the component is active | active components |
| 6 | `OnBeginPlay(world)` | proxy of the entity (`GameplayProxy`), not a component callback: the entity becomes active in a world whose game has begun, after the `OnEnable` of its components | entity proxy |
| 7 | `OnEndPlay(world)` | the proxy again: once, only after a begin, before the `OnDisable` of its components | entity proxy |
| 8 | `OnDisable()` | the component stops being active; the place to unregister | every component |
| 9 | `Detach()` | the component leaves; gives back what step 3 took | every component |

`OnEnable` and `OnDisable` repeat as often as the component becomes active and inactive and never come in two of a
kind. `OnDisable` always precedes `Detach`. `OnVisibilityChanged` is not raised when a component becomes active: read
`Owner.IsVisibleInHierarchy` in `OnEnable`. A component attached to an active entity gets `OnEnable` right after its
`InitializeWithWorld`; one attached to an entity that is leaving or outside a world gets neither.

## 3. States

([ADR-0255](../decisions/0255-the-component-life-cycle-contract.md))

- **Entity phases** (internal): *outside a world*, *entering* (from the moment `World` is set to the end of the entry
  path), *entered*, *leaving*. `OnEnable` is raised at the end of the entry.
- `Entity.IsEnabledInHierarchy` is true when the entity and all its parents are enabled; `Entity.IsVisibleInHierarchy`
  likewise for `IsVisible`. Both are cached in the entity and recalculated for the subtree on each change, so reading them
  costs a boolean read. They follow the flags whatever the phase.
- `Entity.IsActiveInWorld` and `EntityComponent.IsActiveInWorld`: the engine's verdict (entered, not leaving, world awake,
  enabled in hierarchy). Read-only for games; true inside `OnEnable`, false inside `OnDisable`.
- **World asleep** (`World.IsAsleep`, public since ADR-0293): part of the definition of active. Putting a world to sleep deactivates its
  entities through the ordinary transition (`OnDisable`, no `Detach`, no flag change, no end of play); waking re-evaluates
  each entity (one disabled meanwhile gets nothing). The editor sleeps the edit world during Play (section 8); a game
  sleeps a world while another plays (section 11).

## 4. Orders

([ADR-0255](../decisions/0255-the-component-life-cycle-contract.md),
[ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md))

- Entry and re-activation: parent first, then children. Exit, disabling and putting a world to sleep: children first (last
  child first), then the parent; the disable order is the exact reverse of the activation.
- `Entity.Destroy` starts the end of play: `OnEndPlay` is sent in `Destroy`, before the cascade of `OnDisable`, and the later
  removal does not send it again. An entity that leaves without being destroyed gets `OnEndPlay` when it leaves, before the
  `OnDisable` of its still active components. A plain disable is not an end of play; an entity re-activated after an end
  gets `OnBeginPlay` again if the game has begun.
- `World.Clear` groups the ends first, so services stay alive during `OnEndPlay`: the proxy of the world (once, even if the
  game never began), then every begun entity, then `OnDisable` and `Detach` of each entity. Per entity, end then disable
  then detach holds.

## 5. What inactive and invisible mean

([ADR-0256](../decisions/0256-an-inactive-component-is-neither-updated-nor-drawn-and-visibility-only-affects-rendering.md))

- An inactive component gets no `Update` and no `Draw` (`World.Update`, `Entity.Update` and `Entity.Draw` skip it). Its
  coroutines are suspended, neither advanced nor stopped, and resume on re-activation; only an exit stops them. Systems that
  drive components (character motion, steering) handle active ones only. `WorldLightCollector` skips inactive and
  invisible entities. The message bus keeps delivering to an inactive entity.
- **Invisible** only affects rendering: `Entity.Draw`, lights and anything registered with a renderer read
  `IsVisibleInHierarchy`. `OnVisibilityChanged(bool isVisibleInHierarchy)` reaches active components once per change of the
  inherited state, the parent entity before its children, and never an inactive component.
- Visible change in the editor: a disabled entity of the edit world is no longer drawn in the viewport (the editor overlays
  read the hierarchy flags and stay visible).

## 6. Writing a component that registers with a system

([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md))

```csharp
public sealed class MyRenderedComponent : EntityComponent
{
    private IMySystem _system;          // your own system
    private SomeBuffer _buffer;         // a resource tied to existence

    public override void InitializeWithWorld(World world)
    {
        base.InitializeWithWorld(world);
        // Reach the system through the world (AudioListenerComponent reads world.Game.AudioSystemComponent.Service).
        _system = FindMySystem(Owner.World);
        _buffer ??= _system.CreateBuffer();      // safe if a game calls InitializeWithWorld again (ADR-0250)
    }

    protected override void OnEnable()
    {
        _system.Register(this, Owner.IsVisibleInHierarchy);   // initial visibility is read here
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
        _buffer?.Dispose();                      // give back what InitializeWithWorld took
        _buffer = null;
        _system = null;
        base.Detach();
    }

    public override EntityComponent Clone() => new MyRenderedComponent();
}
```

Rules: register in `OnEnable` and nowhere else, withdraw in `OnDisable` only, never set `IsActiveInWorld`, keep resources
tied to existence in `InitializeWithWorld` and `Detach`. `IMySystem`, `SomeBuffer` and `FindMySystem` stand for your own
system. `OnEnable` and `OnDisable` are empty in `EntityComponent`, so calling `base` is optional. Components submitted by
`Draw` (models, sprites, lines) register nothing: an inactive component is simply not drawn.

## 7. Engine components

([ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md),
[ADR-0260](../decisions/0260-a-view-keeps-an-active-camera.md))

| Component | `OnEnable` | `OnDisable` |
|---|---|---|
| `AudioListenerComponent` | registers with the audio service, pushes its pose | unregisters (also in `Detach`) |
| `SoundEmitterComponent` | plays from the start if `PlayOnStart` (loading in `InitializeWithWorld` does not play) | stops; an entity that enters disabled plays nothing |
| `PhysicsBaseComponent`, `CollisionComponent` | creates the physics bodies (a velocity set before the body exists is kept and given to it) | destroys them |
| `StaticSpriteComponent`, `AnimatedSpriteComponent` | adds the collision bodies (timeline bodies for the animated one) | removes them |
| `TileMapComponent` | rebuilds the tile collision objects (graphic chunks stay tied to entry and `Detach`) | gives them back (also in `Detach`) |
| `ParticleSystemComponent` | restarts from the beginning if `PlayOnStart`, else stays stopped | stops and loses its particles |
| `VideoSpriteComponent` | restarts from frame 0 if it was playing when disabled (an explicit `Stop()`, `Detach` or re-entry cancels this); never plays by itself on entry | stops |
| `CameraComponent` and derived | nothing (view rebinding, below) | signals the world |
| character controller, its bridges and drivers, steering agent | register with `CharacterMotionSystem` (the system no longer listens to world events) | unregister |
| `SteeringObstacleComponent`, `SteeringWallComponent` | register with `UniformGridSteeringSpatialIndex` | unregister (agents are found by the existing root walk, filtered on active) |

- **Views** (K9): when the camera of a view becomes inactive while its world is the current world, awake and not being
  cleared, the view moves at the end of that world update to the first active camera (roots in list order, then each
  entity's components, then its child entities, depth first). Without one the view keeps its camera and a warning is logged
  once per loss. Clearing, closing, an editor that manages the views and a sleeping world never move a view. No default
  camera is created.
- **Exception: lights** do not register; `WorldLightCollector` collects them through its per-view walk, which reads the
  inherited active and visible state.

## 8. Editor

([ADR-0252](../decisions/0252-the-editor-enters-an-entity-before-restoring-its-flags.md),
[ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md))

- The editor enters an entity in the world and then restores its enabled and visible flags, so a restored entity gets the
  paired callbacks.
- The edit world sleeps during Play: `EditorWorldSleepService.Sleep(World)` at the start of Play and `Wake(World)` at the
  stop, before `RestoreWorld`, so only the play world has a listener, bodies and registrations. The service lives in
  `CasaEngine.EditorServices`. Sleep and wake tolerate a callback that throws. A game can do the same with the public
  `World.Sleep` and `GameManager.ResumeWorld` (section 11).
- Closing the editor: `GameEditor.Dispose` chooses the worlds (`EditorPlaySessionController.GetWorldsToClose`: during Play the
  held edit world and the play world, otherwise `GameManager.CurrentWorld` as the edit world) and calls
  `EditorWorldSleepService.CloseWorlds`, which clears the play world first, then the edit world, with one information line
  per world (`CloseWorlds: cleared the <role> world '<name>'.`). A world cleared while asleep detaches without a second
  `OnDisable`.

## 9. Failures

([ADR-0251](../decisions/0251-a-failed-entry-leaves-the-world-as-it-was.md),
[ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md),
[ADR-0258](../decisions/0258-play-begins-and-ends-once-per-entity-the-worlds-end-always-runs.md))

- **Rollback**: a failed entry leaves the world as it was; an entry that had begun the game ends it.
- **Exit tolerates**: on every path out of a world (removal, `Clear`, closing, `Destroy`, removing a child entity or a
  component, replaced root, rollback) an `OnDisable` (or legacy `OnEnabledValueChange`) that throws is logged and the exit
  goes to its end; nothing reaches the caller. An `OnEndPlay` that throws is logged too, the world proxy's during `Clear`
  included.
- **`Detach` is not tolerated**: a `Detach` that throws is tolerated only in the rollback of a failed entry. On the other exit paths it reaches the caller; in `World.Clear` it stops `ClearEntitiesCore` before the entity list, the solids, the spatial index and the message bus are emptied, and before the physics context and the player startup settings are released (D14, see [the review](../audits/retrodoc-review-world-and-entities.md), D14).
- **Toggles propagate**: `IsEnabled`, `ReActivate`, `AddChild` and `RemoveChild` under a disabled parent run the whole
  cascade, then rethrow the first exception.
- **Begin propagates**: an `OnEnable`, `OnVisibilityChanged` or `OnBeginPlay` that throws goes up to the caller of the
  entry (the begun state is raised before the call, so the end stays paired); `World.BeginPlay` tries every entity, then rethrows the
  first exception.

## 10. Limits and risks

- A world dropped without `Clear` keeps its registrations: `SetWorldToLoad(World)` and `RestoreWorld` keep the rule "the
  caller owns the world" (D6, [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)).
- An entity initialized with a world but never entered through an engine entry path never becomes active: its components
  get no `OnEnable`, it is neither updated nor drawn by the engine (the default camera, the tool cameras, a consuming project's
  carousel camera).
- Custom steering providers are no longer registered: a game class that implements `ISteeringObstacleProvider` or
  `ISteeringWallProvider` is not listed by the index (open point O5; none exists in the repositories read). A public
  registration point would be an API decision.
- `OnEnabledValueChange` is `[Obsolete]`: no engine component overrides it, the engine still calls it (before the pair) for
  games that do. Override `OnEnable` and `OnDisable` instead.
- A game that calls `InitializeWithWorld` by hand on a component already entered (a consuming project does for generated children)
  gets that second call after `OnEnable`: the component must tolerate it (ADR-0250); the engine's registered components
  rebind to the new service.
- Shipped games are unaffected (they do not use the migrated components), but projects built in the editor feel the
  behaviour changes: voices stop with a disabled parent, disabled entities are not drawn, bodies follow activity instead of
  existence.
- **Not verified.** The measurements of section 11 given as facts ("Measured in the demo": the number of screens of the active view before B, in B, right after the return and once the app has reopened its own; the state of world A after the return) were not replayed for this document. The `Verification` value `manual check missing` stands for them.
- A cleared world stays asleep if it was. The editor wakes the edit world at the end of Play and clears its worlds only when
  it closes; a game that keeps a world asleep owns it (section 11).

## 11. A game leaves a world and comes back

([ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md))

A game can leave a world (a map), play another one (a short scene), then come back to the first one as it left it.

```csharp
// Leave A: it sleeps, nothing of it is updated, drawn or registered, and all its state is kept.
worldA.Sleep();
// B is built and loaded by the game, not by name: SetWorldToLoad(string) throws while the current world sleeps.
gameManager.SetWorldToLoad(worldB);
// ... B plays ...
// Come back: deferred, like SetWorldToLoad. A is the current world at the next update.
gameManager.WorldResumed += (_, _) => worldB.Clear();   // B is no longer current: the game clears it
gameManager.ResumeWorld(worldA);
```

- `ResumeWorld(world)` only notes the world: the current world does not change during the call, so it can be made from an
  update or a screen action. The last request wins: a later `SetWorldToLoad` or `RestoreWorld` cancels it, and it cancels a
  pending load.
- At the next `UpdateWorld`, as for any world change, the unreferenced assets are freed first (the assets of a sleeping world
  are held). Then the resumed world becomes current, takes its virtual resolution back, wakes, is told the window size, and
  the views of the world it replaces are replaced by the views of the runtime view bootstrapper. No `LoadContent`, no
  `BeginPlay`, no `WorldLoaded`, no first screen; `WorldChanged` then `WorldResumed` are raised, before the resumed world is
  updated.
- The view is the bootstrapper's, as at a load: with the default one, the camera of the first entity that has a camera, or a
  new default camera for a world without one. The camera the view used before the sleep is not kept; a game that wants
  another camera sets it in its bootstrapper or by a rebinding (ADR-0260).
- Ownership: the engine clears only the current world and never the world it replaces. The game keeps A while B plays and
  clears B after `WorldResumed`; if it abandons A, or if the game closes while B plays, it calls `A.Clear()` itself. A voice
  owned by a sleeping world keeps playing until that `Clear`; a voice without an owner is not affected.
- **UI screens do not survive the switch.** A screen the game opened on the view of A is on a UI runtime that
  `ViewManager.Clear()` removes when B is installed (and again when A returns, for B's). The screens of the game are opened
  again on `WorldLoaded` for B, and on `WorldResumed` for A: the demos app does it for its reminder and help panel
  (`DemosGame.OnWorldResumed`). Measured in the demo: the active view holds 2 screens before B and in B, 0 right after the
  return, 2 once the app has opened its own again.
- Demo: the World resume demo of `CasaEngine.Demos` (Space puts world A to sleep and plays world B, R resumes A and clears B;
  `CASAENGINE_DEMO_WORLD_RESUME=<frames>` runs the sequence alone and checks it, see `docs/engine/demos-main-menu.md`).
  World A (320 x 240, a camera above and behind, three cubes that swing and count their frames) and world B (640 x 360, a
  camera above, two spinning cubes) have different virtual resolutions and cameras; A comes back with its resolution, its
  camera, its cube positions and its counter unchanged.
- Limits: no stack of worlds, no serialisation of a world's state, no additive world (two worlds updated together). A
  sleeping world's timers, coroutines and animations are frozen for the whole time B plays.
