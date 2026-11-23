# ADR-0166: Components register in OnEnable and OnDisable

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposals K6 and K10, approved by the
  author on 2026-11-23; decision D3, task B5) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L9, L10, L29,
  L30, L38, L48, L47).

## Context

Decision D3: the rule for registering with a system is the component's own callbacks, made reliable (Unity's
`OnEnable`/`OnDisable`, Unreal's registration), not a walk of the world nor the world's events. Today the engine's
components register in different places:

- `AudioListenerComponent`, `PhysicsBaseComponent`, `StaticSpriteComponent` and `AnimatedSpriteComponent` react in
  `OnEnabledValueChange`, which only scene components receive and which fires before entry in some paths (L9, L22).
- `CharacterMotionSystem` and the steering spatial index register the controllers, agents, obstacles and walls themselves,
  through the world's `EntityAdded` and `ComponentAdded` events, regardless of enablement (L29, L38).
- A tile map's collision objects, sound voices, particle effects and videos do not follow the activity of their entity
  (L10, L30).
- A view keeps a camera that was removed or disabled (L48; ADR-0169).

## Decision

- **Registration pair (K10).** Every engine component that registers with a system does it in `OnEnable` and withdraws in
  `OnDisable`. This includes the components driven by `CharacterMotionSystem` (character controller, bridges, drivers: the
  `IWorldSystemDrivenComponent` ones) and the providers of the steering spatial index (agent, obstacle, wall), which stop
  being registered by the world's events (`EntityAdded`, `ComponentAdded`).
- **Resources tied to existence stay where they are.** Graphic buffers and asset handles are taken in `InitializeWithWorld`
  and given back in `Detach` (ADR-0159); the graphic buffers of a tile map's chunks stay there, only its collision objects
  move to the pair.
- **Inventory (B5).** G1 audio: `AudioListenerComponent` (registration with the audio service), `SoundEmitterComponent`
  (voice stopped in `OnDisable`, restarted from the start in `OnEnable` when `PlayOnStart`). G2 physics and collisions:
  `PhysicsBaseComponent`, `CollisionComponent`, `StaticSpriteComponent`, `AnimatedSpriteComponent`, `TileMapComponent`
  (bodies and collision objects). G3 rendering and media: `ParticleSystemComponent` (effect stopped and cleared in
  `OnDisable`, restarted when `PlayOnStart`), `VideoSpriteComponent` (playback stopped, restarted if it was playing), the
  cameras (rebinding of the view, ADR-0169). G4 motion and steering: the controller family and the three steering
  components.
- **The lights exception (K10).** Lights stay collected by the per-view walk of `WorldLightCollector` (one pass per view per
  frame, already existing), which reads the inherited state (ADR-0165); components submitted by `Draw` (static and skinned
  models, sprites, lines) register nothing: an inactive component is not drawn. New renderings (task T3, the lens flare)
  register in the pair.
- **`OnEnabledValueChange` (K6).** The public method stays and keeps its behaviour until the migration of B5. Its five
  engine overrides (`SceneComponent`, `AudioListenerComponent`, `PhysicsBaseComponent`, `StaticSpriteComponent`,
  `AnimatedSpriteComponent`) move to `OnEnable`/`OnDisable`; the cascade of `SceneComponent` becomes the engine's own
  (ADR-0164). After the last group it is marked `[Obsolete]` (a warning for game overrides, none in the repositories read)
  and is not removed.

## Consequences

- B1 only declares the callbacks; nothing is migrated and nothing is called. The migration is B5, one commit per group.
- Behaviour changes once migrated: a voice, a particle effect or a video stops when its entity or a parent is disabled (they
  kept going); collisions, a tile map's included, follow the inherited state (L10); a disabled controller, agent or obstacle
  no longer counts (L29, L38); a view whose camera is disabled in game moves to another active camera (L48, ADR-0169).
  Games touched: RPGDemo (listener, sword with an animated sprite, tile map, controllers; no tile map nor controller is
  ever disabled; the stored sword loses its bodies as it does today), the demos (the automatic cycle is replayed),
  RacingGame (no disable; read), Alundra (tile map in a root: flagged in tranche 3).
- A component that registers must do it in the pair and nowhere else; the page `docs/engine/entity-component-lifecycle.md`
  gives the template.
- Relation to earlier records: extends ADR-0159 (resources tied to existence), ADR-0164 (callbacks and definition of
  active), ADR-0158; the registration side of ADR-0165. Supersedes none.

## Implementation notes

### G1, audio (task B5, first group)

- **`AudioListenerComponent`** registers with the audio service in `OnEnable` (`SetListener` with the pose) and is removed in
  `OnDisable`; `Detach` still removes it, for a component detached without having been active. `Update` keeps pushing the pose,
  only while the component is active (`IsActiveInWorld`); the private ancestor walk `IsActive()` and the
  `OnEnabledValueChange` override are gone. `InitializeWithWorld` resolves the service and, when it changes, removes the
  listener from the old one (ADR-0159, audit L33) without registering; the one exception is a component that is already active
  when a game calls `InitializeWithWorld` again on it (no `OnEnable` comes), which takes its place in the service it has just
  resolved, so a listener is registered exactly while it is active.
- **`SoundEmitterComponent`**: `OnDisable` stops the voice or the track; `OnEnable` starts it again from the beginning when
  `PlayOnStart` (a new voice, never a resume), and does nothing otherwise (a sound started by hand is not restarted).
  `InitializeWithWorld` loads the asset and plays nothing, so an entity that enters disabled plays nothing until it is enabled.
  `Detach` still stops and gives back the asset handle.
- **Exits tolerate an `OnDisable` that throws (rule).** On every path that takes a component out of the world (removal by
  `World.Update`, `ClearEntities` and so `Clear` and the closing, `RemoveEntityImmediate`, removal of a child entity,
  `Destroy`, `RemoveComponent`, replaced root, `RemoveChildComponent`), an exception from `OnDisable` is logged
  (`Logs.WriteException`) and the exit goes to its end: every other component gets its `OnDisable`, then every component is
  detached, the lists are consistent, nothing is thrown at the caller, nothing is rethrown afterwards (like the rollback of
  a failed entry, ADR-0160, which keeps the first exception of its own). `Entity.BeginLeaving` has no `tolerateFailures`
  parameter any more: it always tolerates. `Destroy` disables through the same tolerant path (a throwing legacy
  `OnEnabledValueChange` is logged there too).
- **A toggle is not an exit.** `IsEnabled`, `ReActivate`, `AddChild` and `RemoveChild` under a disabled parent keep
  propagating the exception of a callback to the caller (`OnEnable` as well as `OnDisable`). The deactivation cascade now goes
  to its end all the same (children, list components, root tree, each in the reverse order of the activation): the first
  exception is kept and rethrown once every component has received its `OnDisable`, the others are logged. Before, the first
  exception stopped the cascade with the remaining components still marked active, and a later exit would never have given
  them `OnDisable`.
- Behaviour changes of G1: a voice stops when its entity or a parent is disabled (it kept playing) and restarts from the
  beginning, when `PlayOnStart`, once everything is enabled; a listener follows the inherited enabled state (it already did
  through the old ancestor walk) and is also unregistered when its entity leaves a world, and will be when its world sleeps (B7).
  No game of the repositories read uses either component (RPGDemo, the demos, RacingGame and Alundra: none; `AudioDemo` talks to
  the service directly).

### G2, physics and collisions (task B5, second group)

- **`PhysicsBaseComponent` (and so `CollisionComponent`)**: the bodies are built in `OnEnable` and destroyed in `OnDisable`.
  `InitializeWithWorld` still takes the physics world and the editor-policy transform handlers (it first gives back what the
  previous entry holds and subscribes once, ADR-0159) but builds no body; `Detach` still releases everything and calls the
  base. `CreatePhysicsObject` builds only while the component is active (`IsActiveInWorld`), so the guarantees of ADR-0159 stay
  (one set of bodies, no duplicate handler, an entity that enters disabled, or under a disabled parent, builds nothing). The
  `OnEnabledValueChange` override is gone: the bodies follow the inherited enabled state, so a child's bodies leave when a
  parent is disabled (audit L10; before, the notification reached the child's components with its own flag still true and
  rebuilt them).
- **A game that calls `InitializeWithWorld` again on a live component** (no `OnEnable` comes) gets its bodies back there,
  because the component is already active: the same exception as the audio listener in G1.
- **The velocity given before the bodies exist.** The bodies now come after everything the entity initializes with the world,
  scripts included (the proxy of an entity is initialized after its components, before the entry ends). RPGDemo's thrown rock
  (`ScriptEnemyWeapon.InitializeWithWorld`) gives its dynamic component a velocity at that point, which used to reach the
  body built a moment earlier. `PhysicsBaseComponent.Velocity` therefore keeps the value given to a dynamic component that has
  no body, returns it meanwhile, and gives it to the body when it is built (once: a body rebuilt after a disable starts at rest,
  as before). No public signature changes.
- **`StaticSpriteComponent`**: the collision bodies are added in `OnEnable` and removed in `OnDisable`. The asset loading and
  reloading keep the rules of ADR-0159, with the activity test `IsActiveInWorld` in place of `Owner?.IsEnabled` in
  `AddCollisions` (a sprite loaded or reloaded while inactive holds no body, and `OnEnable` adds them). The
  `OnEnabledValueChange` override is gone.
- **`AnimatedSpriteComponent`**: the timeline bodies exist only while the component is active. `OnDisable` destroys the pooled
  bodies, `OnEnable` samples the timeline again (`UpdateCollisionTimeline`, whose gate is now `IsActiveInWorld` instead of
  `Owner.IsEnabled`, so a seek or an animation change on an inactive component builds nothing). The `OnEnabledValueChange`
  override is gone.
- **`TileMapComponent`**: the collision objects are built in `OnEnable` (every collision chunk of every layer, from the map data as
  it is then) and removed in `OnDisable` (also `Detach`). The graphic chunks and the asset handles stay built at
  `InitializeWithWorld` and given back at `Detach`. A collision chunk rebuild (a tile edit) builds nothing while the component is
  inactive and marks the chunk clean; `OnEnable` rebuilds them all, so an edit made before the activation is final when the
  objects appear. Order for the games that edit a map: the objects exist once the entry of the entity has finished (`OnEnable` is
  raised by the end of the entry, before the world proxy initializes, `World.LoadContent`: entities are entered, then the proxy
  runs), and every later edit (Alundra's world proxy, RPGDemo's breakable grass) rebuilds the affected chunk as before.
- **`SceneComponent.OnEnabledValueChange`** is kept: after G2 it is the only engine override left, it only forwards to its scene
  children, and the cascade of the engine replaces it; it is removed from the cascade, and marked `[Obsolete]`, in the last group.
- Behaviour changes of G2: collisions (bodies, sprite collisions, tile collisions) follow the inherited enabled state (a disabled
  parent removes a child's collisions, L10); a disabled tile map, or a map under a disabled parent, has no collision object
  (it kept them before). Games: RPGDemo (the characters' collision components and the tile map are never disabled; the sword
  is stored disabled and loses its timeline bodies as it did; the thrown rock keeps its velocity, see above), the demos (no
  entity is disabled; physics and tile map demos set velocities after the entry), RacingGame (uses none of these components),
  Alundra (kinetic collision components exported as root children, a tile map in a root edited by its proxy after the entry; no
  entity is disabled).

### G3, rendering and media (task B5, third group)

- **`ParticleSystemComponent`**: `OnDisable` stops the runtime effect and clears its particles (no particle is left, the
  submitted packets and the last counters are reset, the bounds are marked dirty); `OnEnable` restarts it from the beginning
  (`Restart`, particles cleared) when `PlayOnStart`, and leaves it stopped otherwise (what a game started by hand does not come
  back after a disable). `InitializeWithWorld` still acquires the asset through the counted handle (ADR-0037) and builds the
  runtime, but the runtime plays only when the component is already active: `RebuildRuntime` plays when `PlayOnStart` and
  `IsActiveInWorld`. So an entity that enters disabled plays nothing, an asset given to an inactive or not yet entered
  component (the demos give it before `AddEntity`) is played by `OnEnable`, and an asset changed on a live component (the
  editor refresh, a game that initializes it again by hand) plays at once as before. `CanUpdateRuntime` reads
  `IsActiveInWorld` instead of the entity's own flag (the flag of a child stayed true under a disabled parent). Draw and
  update are not called while inactive (ADR-0165), so nothing is submitted.
- **`VideoSpriteComponent`**: `OnDisable` stops the playback; "it was playing" means `IsPlaying` at the moment of the
  `OnDisable` (the component has no play-at-start field: an entity that enters never plays by itself). `OnEnable` then starts
  the film again from its first picture, with the hide-at-the-end rule it had (`Play(hideWhenEnded)`), without changing
  `PlayGeneration`: it is the same play, so a `PlayVideoSprite` action that still waits for it keeps its claim when the
  entity is disabled and enabled again before the coroutines run. An explicit `Stop()` (the cleanup of an interrupted
  `PlayVideoSprite`, which sees the film stopped by the disable and hides the entity at its next update) cancels the
  restart; leaving the world and the release of the player clear it too, so entering again never resumes. The player and
  the asset hold stay tied to existence: taken in `InitializeWithWorld`, given back in `Detach` (a disabled entity keeps its
  player, which costs one texture and no decoding). `Owner.IsVisible = false` at entry stays.
- **Cameras** (`CameraComponent` and derived): `OnDisable` tells the world (`World.NotifyCameraDeactivated`), and `GameManager`
  moves the views, ADR-0169. A camera registers nothing at `OnEnable`: a view only needs to hear about a loss.
- **The reflection test of B1**: the list of components that override `OnDisable` now holds the particle system, the video
  sprite and the camera base (so the 2D and perspective cameras); the list for `OnEnable` holds the first two.
- Behaviour changes of G3: particles and videos stop when their entity or a parent is disabled (they kept running, and the
  particles kept their bounds) and restart by the rules above; a view whose camera entity is disabled or destroyed in play
  moves to another active camera of the world (ADR-0169). Games: RPGDemo (no particle, no video; `ScriptWorld` reads the
  camera of its world; the only disabled entity is the sword, no camera), the demos (`ParticleSystemDemo` gives the asset
  before `AddEntity`, so `OnEnable` plays it as the runtime build did; no demo disables an entity; the cycle clears the
  outgoing world, which never rebinds), the Projects samples (video and cutscene samples: no `is_enabled` false, nothing
  disables a film or a camera), RacingGame (cameras created by the race world and by `CarSelectionCarousel`, whose camera
  entity is initialized with the world but never entered, so it never gets `OnEnable` nor `OnDisable`; no particle, no video;
  no entity is disabled) and Alundra (`CameraDirector` reads the camera of its world; no particle, no video, no disabled
  entity): none changes unless a game disables an entity.
