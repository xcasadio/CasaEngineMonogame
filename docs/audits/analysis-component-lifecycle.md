# Entity component life cycle — audit (2026-11-23)

Read-only audit of how CasaEngine enters, enables, hides, leaves and tears down entity components, against what Unity, Unreal and Godot guarantee. It answers two questions from the author: is the life cycle well designed and free of bugs, and what is missing for a component to register with a system (renderer, audio, physics) in its own callbacks and be unregistered reliably.

- **Base**: engine `origin/main` `abcb2942b` (branch `chantier/component-lifecycle`). Line numbers are those of that commit. Paths are relative to `CasaEngine/Framework/` unless they start with a project folder.
- **Method**: a first discovery on 2026-11-22 (four engine readers, a sourced web search, a completeness critic, at an older commit), then a second one on 2026-11-23 at `abcb2942b` (seven readers on disjoint surfaces: world, entity, physics and sprites, every other component, editor, holders outside the tree, games and tests; then a critic that re-read the twelve claims that drive a fix plan). The main session re-read the decisive lines itself (`Entity.cs`, `World.cs`, `EntityComponent.cs`, `StaticSpriteComponent.cs`, `BepuPhysicsEngine.cs`). Nothing was built or run. Every defect below is **confirmed by reading the code** unless it says *hypothesis*; for several, the mechanism is confirmed and only the visible effect is a hypothesis, and the row says so.
- **Not covered**: rendering and simulation effects that need a run; the Alundra port lives in another repository (`alundra-casaengine-project-converter`), see §7.

## 1. Short answer

The life cycle has callbacks but no contract. `Attach`, `Initialize`, `InitializeWithWorld`, `OnEnabledValueChange` and `Detach` exist, but nothing guarantees that a component which entered a world leaves it exactly once, nor that every component is told when an ancestor is disabled, hidden or destroyed (only scene components get a notification, and no component can read an inherited state). Each leave path does something different: two of them detach (the removal of a destroyed root during `World.Update`, and `World.ClearEntities`), three never do (`World.RemoveEntityImmediate`, `Entity.RemoveChild`, a world dropped without `Clear`), and one never even removes the entity (`Destroy` on a child entity). Entry can be replayed without a leave in between, and several components are not idempotent when that happens. The consequences are concrete: duplicate physics bodies, collision objects that outlive their component and then make contact dispatch throw, event handlers released only by a finalizer, sound voices that keep playing after their entity is gone, and gameplay `OnEndPlay` calls with no `OnBeginPlay`.

This is not a lens flare problem. Physics, sprites, audio, character motion and game scripts suffer from it today; the editor (delete, undo, reparent) reaches most of it.

What the engine needs, in the terms of the modern engines (§6): one paired entry and exit per component on every path, the editor included; enabled and visible state inherited from parent entities, with descendants notified; destruction of a parent that reaches its descendants; paired begin and end of play.

## 2. The life cycle as it is

### 2.1 Callbacks and state

| Member | Declared | What it does today |
|---|---|---|
| `EntityComponent.Attach(Entity)` | `Scene/Entities/Components/EntityComponent.cs` | Sets `Owner`. `SceneComponent.Attach` cascades to scene children. Called by the `RootComponent` setter (`Entity.cs:84-87`), `Entity.AddComponent` (`:317`), `SceneComponent.AddChildComponent` (`SceneComponent.cs:442-447`). No world path calls it. |
| `ObjectBase.Initialize()` → `InitializePrivate()` | `Common/ObjectBase.cs:44-56` | Guarded by `_isInitialized`, the only guard in the life cycle. `Entity.InitializePrivate` (`Entity.cs:215-249`) initialises the root, the component list, the child entities and creates the gameplay proxy. `SceneComponent.InitializePrivate` calls `Children[i].InitializePrivate()` directly, so scene children never set their own guard (`SceneComponent.cs:375-383`). |
| `InitializeWithWorld(World)` | `EntityComponent.cs:41-46` (empty), `Entity.cs:252-269` | `Entity.InitializeWithWorld` sets `World` and recurses into the root, the component list, the child entities and the proxy. **No guard** at any level. |
| `OnEnabledValueChange()` | `EntityComponent.cs:48-51` (empty) | Raised by the `Entity.IsEnabled` setter on **every** assignment, changed or not (`Entity.cs:119-127`). `Entity.OnEnabledValueChange` (`:271-287`) forwards it to the root, to entity-level components **only if they are `SceneComponent`s**, and to child entities, whose own `_isEnabled` is not changed. |
| `Detach()` | `EntityComponent.cs:72-76` | Stops the component's coroutines and sets `Owner = null`. `SceneComponent.Detach` cascades to scene children. Called by the `RootComponent` setter (`Entity.cs:77`), `RemoveComponent` (`:337`), `RemoveChildComponent` (`SceneComponent.cs:449-454`) and `World.DetachComponentsOfDiscardedEntity` (`World.cs:280-304`). |
| `Update` / `Draw` | `Entity.cs:521-577` | `Entity.Update` checks neither `ToBeRemoved`, `IsEnabled` nor `IsVisible`; child entities are updated when their tick policy allows (`:536-546`). `Entity.Draw` returns when the entity itself is hidden (`:556`), so a hidden parent hides its subtree; it draws the root and entity-level `PrimitiveComponent`s only. |
| `GameplayProxy.OnBeginPlay` / `OnEndPlay` | `Scripting/GameplayProxy.cs` | Begin: only from `World.BeginPlay`, for the world proxy and the root entities listed at that moment, and only when `ExecutionPolicy.RunBeginPlay` (`World.cs:556-573`). End: only from `World.Clear`, for every listed root, unconditionally (`World.cs:164-167`). |

Entity state: `Owner` (per component), `IsInitialized`, `World` (set at `Entity.cs:189` and `:254`, never cleared), `ListingWorld` (the world whose list holds the entity), `IsEnabled`, `IsVisible` (a plain auto-property, `Entity.cs:130`, no notification), `ToBeRemoved`. No component has an enabled state of its own.

### 2.2 Entry paths

- **`World.AddEntity` / `SpawnEntity`** queue the entity; `InternalAddEntities` (`World.cs:908-951`) runs `Initialize` then `InitializeWithWorld`, registers it on the message bus, inserts it in the spatial index, lists it, subscribes its tree and raises `EntityAdded`. Drained by `LoadContent` and by the next `World.Update`.
- **`World.AddEntityReferenceImmediate`** (`World.cs:1172-1184`, internal, editor only) does the same immediately, without a `try`.
- **A child added to a listed entity**: the world's `ChildAdded` handler runs `Initialize`, `InitializeWithWorld`, subscribes and notifies (`World.cs:1245-1251`); it never registers the child on the bus nor in the spatial index. `Entity.AddChild` now refuses an entity that is in a world list (`Entity.cs:289-297`) but does not check that the entity already has a parent.
- **A component added to an initialised entity**: `Entity.AddComponent` runs `Attach`, `Initialize`, and `InitializeWithWorld` when `World != null` (`Entity.cs:311-331`). The `RootComponent` setter and `AddChildComponent` only `Attach`.

### 2.3 Leave paths

| Path | Callers | Detach? |
|---|---|---|
| `Entity.Destroy` then `World.Update` removal (`World.cs:678-689`) | game code, `World.RemoveEntity` (`World.cs:241-244`) | Yes, the whole tree (`DetachComponentsOfDiscardedEntity`, ADR-0037), once per component |
| `World.ClearEntities` / `World.Clear` (`World.cs:161-195`, `306-337`) | `GameManager` string world load (`GameManager.cs:110-115`), play-in-editor stop, demos, previews | Yes, the whole tree |
| `World.RemoveEntityImmediate` (`World.cs:1186-1211`) | editor delete, undo of add, reparent of a root | **No**: `Destroy` only |
| `Entity.RemoveChild` (`Entity.cs:304-309`) and the world's `ChildRemoved` handler (`World.cs:1253-1257`) | editor delete of a child, reparent of a child | **No**, and the child keeps its bus endpoint |
| `Destroy` on a child entity | any code | **Never removed**: the world's removal loop scans roots only (`World.cs:650-689`); the child keeps being updated |
| World dropped without `Clear`: `GameManager.SetWorldToLoad(World)` (`GameManager.cs:434-438`), `RestoreWorld` (`:446-454`), game exit (`CasaEngineGame.Dispose` `:844-852`) | demos (clear by hand, `DemosGame.cs:342-351`), play-in-editor, SandBox, every game at exit | **No** |
| `World.Load` over a populated world (`World.cs:1074-1076`) | none in the repository | Detaches, but skips everything else `Clear` does |
| Entry failure (`World.cs:917-949`) | a script type that does not resolve, an exception in `InitializeWithWorld` | **No** |

`Destroy` itself raises `ToBeRemoved`, stops the subtree's coroutines and sets `IsEnabled = false` and `IsVisible = false` (`Entity.cs:442-449`). On the paths that do not detach but call `Destroy`, that coroutine stop and the `IsEnabled` assignment are all that reaches components: scene components get `OnEnabledValueChange`, non-scene components get nothing. `RemoveChild` alone and a dropped world reach no component at all.

## 3. Matrix: what each kind of component receives

Kinds: **RC** root component of the entity acted on; **SC** scene component under the root; **EC** an entity-level component in the component list (s = scene, n = non-scene); **CH** any component of a child entity. Calls: A `Attach`, I `Initialize` (I\* = through the cascade, guard not set), W `InitializeWithWorld`, E `OnEnabledValueChange`, D `Detach`; PB / PE the entity's proxy `OnBeginPlay` / `OnEndPlay`. "—" nothing.

### 3.1 World-level paths

| Path | RC | SC | EC | CH | Proxy |
|---|---|---|---|---|---|
| Queued add, drained (`World.cs:924-925`) | I, W | I\*, W | I, W | I, W (I\* for the child's scene sub-components) | PB only if listed when `BeginPlay` runs and `RunBeginPlay` |
| `AddEntityReferenceImmediate` (editor) | E, E, I, W (editor calls `ReActivate` twice first; I only on a first add, a no-op on undo or reparent) | same | s: E, E, I, W; n: I, W | same as SC | no PB |
| Child added to a listed parent (`World.cs:1245-1251`) | — | — | — | I, W | no PB; no bus, no index |
| Destroyed root removed by `World.Update` | E, D | E, D | s: E, D; n: D | E, D | no PE |
| `RemoveEntityImmediate` | E | E | s: E; n: — | E | no PE |
| `RemoveChild` (in or out of a world) | — | — | — | — | no PE |
| `Destroy` on a child entity | — | — | — | E (its scene components); never D | no PE |
| `ClearEntities` | E, D | E, D | s: E, D; n: D | E, D | no PE |
| `Clear` | PE first, then as `ClearEntities` | | | | PE for listed roots even without PB; child proxies none |
| World dropped without `Clear` | — | — | — | — | — |
| `InitializeWithWorld` throws (`World.cs:940-949`) | I, W partial | same | same | same | no D, not listed |

### 3.2 Entity-level paths

| Path | RC | SC | EC | CH |
|---|---|---|---|---|
| `AddComponent`, entity initialised and in a world | — | — | A, I, W | — |
| `RootComponent = r`, entity initialised | A only | A only | — | — |
| `RootComponent = same r` | D then A | D then A | — | — |
| `AddChildComponent`, root initialised | — | A only | — | — |
| `RemoveChildComponent` / `RemoveComponent` / `RootComponent = null` | D | D | D | — |
| `IsEnabled = v` (changed or not) | E | E | s: E; n: — | E, but the child's own flag is unchanged |
| `IsVisible = v` | — | — | — | — |
| `ReActivate` (`Entity.cs:434-440`) | E | E | s: E | E |
| `Clone` (`Entity.cs:187-208`) | A on the clone | A | A | A (child clones) |

## 4. Defects

Severity: **High** — reachable in normal game or editor use and leaves wrong engine state (leak, duplicate registration, exception, wrong callback order); **Medium** — reachable, limited effect, or high effect behind an uncommon path; **Low** — latent, cosmetic, or unreachable today. IDs L1–L34 keep the numbering of the first discovery; L35 onwards are new on 2026-11-23. Invariant numbers refer to §6.

### 4.1 Leave paths

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L1 | `RemoveEntityImmediate` never detaches the tree | High | Editor: delete a root entity whose root is a `TileMapComponent`; its chunk buffers and collision objects are not released until the entity is re-added (undo), and never if it is not (`TileMapComponent.Detach` never runs). A sound emitter keeps playing (L30). | `World.cs:1186-1211`; contrast `:313`, `:688` | 1, 8 |
| L2 | `RemoveChild` never detaches, never unregisters the child from the message bus, never stops its coroutines | High | `RemoveChild` alone (unparenting): no component is told anything and the child keeps its bus endpoint. Editor delete of a child adds a `Destroy` (`EditorWorldEditingService.cs:71-72`), so disable-reactive components release, but nothing is detached and `MessageBus.SendMessage` still reaches the child. | `Entity.cs:304-309`; `World.cs:1253-1257`; bus unregistration only at `World.cs:310`, `681`, `1204` | 1, 12 |
| L3 | `Destroy` on a child entity is never followed by removal or `Detach`; the child keeps updating | Medium (no game does it today, §7) | `parent.Children[0].Destroy()` → the child stays in its parent's list, is updated each frame, its components are never detached. | `Entity.cs:442-449`, `536-546`; `World.cs:650-689` (roots only) | 6, 13 |
| L17 | A world dropped without `Clear` detaches nothing | Medium | `SetWorldToLoad(World)`, `RestoreWorld`, game exit. Callers compensate by hand (demos) or keep the world on purpose (play-in-editor keeps the edit world, L45). | `GameManager.cs:434-454`; `CasaEngineGame.cs:844-852` | 8 |
| L18 | `World.Load` over a populated world runs `ClearEntities` only (no `OnEndPlay`, runtime systems, voices or physics release) | Low (no caller) | — | `World.cs:1074-1076` vs `161-195` | 8 |
| L19 | A script type that does not resolve aborts the batch: the failing entity and the rest of the queue keep `ListingWorld`, sit in no list, are never detached | Medium | One entity with a misspelled proxy class in a world file. | `World.cs:917-939` | 1 |
| L20 | An entity whose `InitializeWithWorld` throws is not detached; its components keep what they acquired before the throw | Medium | Documented behaviour (`docs/engine/video.md`), but no component is told. | `World.cs:940-949` | 1, 9 |
| L43 | No rollback on an entry failure: a throw after the bus registration (`World.cs:926`: spatial index, subscription or an `EntityAdded` handler, `:927-931`) leaves the bus endpoint; a throw in `Initialize` leaves the entity reference (`:1175`); in the editor (`AddEntityReferenceImmediate`, no `try`) the entity stays listed but unregistered and the failed command never reaches the undo history | Medium | Drop an entity asset whose component throws in `InitializeWithWorld`: the entity stays listed and unregistered. | `World.cs:924-949`, `1172-1184`; `CasaEngine.EditorServices/History/EditorHistoryStack.cs:64-77` | 1 |
| L27 | Teardown order is parent first; `OnEndPlay` runs before any `Detach` | Low | — | `World.cs:164-167`, `190`, `280-313`; `Entity.cs:271-287` | 7 |
| L34 | `Clear`, `ClearEntities` or `RemoveEntityImmediate` called from inside `World.Update` would modify `_entities` while it is enumerated | Low (*hypothesis*: no caller found) | — | `World.cs:650-676` | 13 |

### 4.2 Entry and re-entry

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L4 | `InitializeWithWorld` has no guard and is replayed without a `Detach` in between | High | Editor: add a component in list placement → `Entity.AddComponent` runs it, then `EditorWorldOperations.Attach` runs it again (`CasaEngine.Editor/Runtime/EditorWorldOperations.cs:477-481`; same in `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs:46-52`). Undo and redo of add, delete, duplicate, reparent replay it on live components. Game code also calls it on purpose to rebuild a model (RacingGame, §7). | `Entity.cs:252-269`, `319-326` | 1, 3 |
| L12 | A root set, or a scene child added, on an initialised entity gets `Attach` only; its later `Detach` releases what was never acquired | Medium | `entity.RootComponent = new StaticSpriteComponent()` at runtime → never drawn, never registered. `ArrowComponent` added as a child never builds its mesh (built in `InitializePrivate`). | `Entity.cs:70-90`; `SceneComponent.cs:442-447`; `ArrowComponent.cs:19-71` | 1, 2 |
| L13 | Assigning the same root again runs `Detach` then `Attach`, without `InitializeWithWorld` | Low | `e.RootComponent = e.RootComponent`. | `Entity.cs:75-86` | 1, 3 |
| L14 | Scene components under the root never set their `Initialize` guard; a later `Initialize` replays `InitializePrivate` | Low (effect *hypothesis*) | Editor: remove a child scene component, undo → `Initialize` runs again on it. | `SceneComponent.cs:375-383`; `ObjectBase.cs:44-51`; `EditorWorldOperations.cs:477` | 3 |
| L15 | A child added outside a world to an entity that is already initialised is never `Initialize`d, but later receives `InitializeWithWorld`; its proxy is never created | Low | Take an entity removed by `RemoveEntityImmediate` (still initialised), add a child, add it back. The in-world path is now correct (`World.cs:1247`). | `Entity.cs:226-229`, `263-266`; `ObjectBase.cs:46` | 2, 7 |
| L16 | A child added at runtime is not registered on the message bus nor in the spatial index; moving a root under a parent unregisters it and nothing registers it again | Medium | RPGDemo's sword (`MeleeWeapon.cs:17`) has no bus endpoint. | `World.cs:1245-1251`, `926`, `1180` | 1 |
| L24 | `Entity.World` is never cleared, so `AddComponent` on a removed entity still runs `InitializeWithWorld` | Low | Stale holder keeps adding components to a deleted entity. | `Entity.cs:35`, `189`, `254`, `319-326` | 1 |
| L25 | `RemoveComponent` and `RemoveChildComponent` detach a component that is not theirs; adding the same instance twice lists it twice and runs `InitializeWithWorld` twice | Low | `e1.RemoveComponent(c)` where `c` belongs to `e2` → `c` loses its owner while `e2` still lists it. | `Entity.cs:311-340`; `SceneComponent.cs:449-454` | 2, 3 |
| L35 | `AddChild` does not check that the entity already has a parent; an entity can sit under two parents, and `RemoveChild` clears `Parent` without checking membership | Low | `p1.AddChild(c); p2.AddChild(c)` → both update and draw `c`. | `Entity.cs:289-309` | 12 |
| L36 | `Clone` copies `Parent` without listing the clone under it; the clone added as a root still composes its transform with the old parent's | Low | `child.Clone()` added to a world appears offset by the parent's transform. | `Entity.cs:193`; `World.cs:222-231`; `SceneComponent.cs:43-46` | 12 |

### 4.3 Enabled and visible state

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L9 | Non-scene components never receive `OnEnabledValueChange` | Medium | A character controller on a disabled entity is never told. | `Entity.cs:275-281`; `EntityComponent.cs:48-51` | 5 |
| L10 | A parent disable is not inherited: the child keeps `IsEnabled == true`, and components that react test their own entity, so a child's physics or sprite collisions are **re-created** when the parent is disabled | High | Disable a parent whose child carries a `CollisionComponent` → the child's bodies are duplicated instead of removed (L5). Only `AudioListenerComponent` walks the ancestors (`AudioListenerComponent.cs:128-144`). | `Entity.cs:283-286`; `PhysicsBaseComponent.cs:182-185`; `StaticSpriteComponent.cs:334-346` | 4, 5 |
| L11 | `IsVisible` has no notification and no hierarchy query; only `Entity.Draw`, `WorldLightCollector` and the editor overlay collectors inherit it, by recursion | Medium | A component that registers with a renderer cannot know its entity became hidden through a parent (the lens flare case). | `Entity.cs:130`, `556`; `Rendering/WorldLightCollector.cs:34-37`, `60-64` | 4, 5 |
| L37 | The `IsEnabled` setter raises the notification even when the value does not change | High | Editor reparent re-assigns the same value (`EditorWorldOperations.cs:191`) → `PhysicsBase` builds a second set of bodies (L5). | `Entity.cs:119-127` | 3 |
| L38 | `Entity.Update` ignores `IsEnabled`: a disabled entity's components keep updating; `CharacterMotionSystem` and the steering index ignore enablement too | Medium | A disabled NPC keeps moving; a disabled sound emitter keeps moving its voice. | `Entity.cs:521-546`; `CharacterMotion/CharacterMotionSystem.cs:345-347`; `AI/Navigation/UniformGridSteeringSpatialIndex.cs:241-257` | 4 |
| L23 | The editor's `ReActivate` forces `IsVisible = true`: a hidden entity becomes visible after add, undo of delete, duplicate | Medium | Drop an entity asset saved with `is_visible: false` → shown. | `Entity.cs:434-440`; `CasaEngine.EditorServices/EditorWorldEditingService.cs:20`, `53` | 11 |
| L22 | The editor enables before entry: components receive `OnEnabledValueChange` (twice for a root, once for a child) before `Initialize` and `InitializeWithWorld` | High (see L42) | Every editor add and undo of delete. | `CasaEngine.EditorServices/EditorWorldEditingService.cs:20`, `28`, `53`, `57` | 2, 7, 11 |

### 4.4 Components

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L5 | `PhysicsBaseComponent` appends bodies without destroying the existing ones | High | Runtime policy: a second `InitializeWithWorld`, or any `IsEnabled` assignment while enabled → two bodies per fixture group in the simulation (contacts are keyed by component pair, so gameplay sees one hit; the simulation effect is a *hypothesis*). Editor reparent: 2N bodies. | `PhysicsBaseComponent.cs:96-101`, `182-185`, `197-227` | 3, 4 |
| L6 | `PhysicsBaseComponent` subscribes two transform handlers on every `InitializeWithWorld` under the editor policies, never removes them in `Detach`, and unsubscribes them only in its finalizer | Medium | Editor undo/redo of an add: each position change applies the physics transform once per accumulated pair (redundant, idempotent). The handlers are on the component's own transform, so they do not keep it alive. | `PhysicsBaseComponent.cs:96-100`, `374-381`; `GameplayExecutionPolicy.cs:54`, `78`, `93` | 1, 3, 14 |
| L7 | `PhysicsBaseComponent.Detach` (and `CollisionComponent`) skips `base.Detach()`: `Owner` stays, scene children are not detached, coroutines are not stopped, and the world's "detach once" guard is defeated | High | Every detach of a collision component. | `PhysicsBaseComponent.cs:134-137`; `World.cs:298-304` | 1, 6 |
| L8 | `StaticSpriteComponent` keeps its collision bodies on `Detach`; `RemoveCollisions` never clears the list nor disposes the bodies; every enable, reload or undo appends | High | Editor delete then undo of a sprite with collision shapes: physics holds 2N objects, the list 3N. The shape cache reference count is never released. | `StaticSpriteComponent.cs:129-133`, `334-346`, `507-529`; `Physics/Bepu/BepuShapeCache.cs:98` | 1, 3, 10 |
| L39 | A `StaticSpriteComponent` removed without a prior disable leaves its bodies in the simulation with `Owner == null`; the next contact makes `SendEvents` throw a `NullReferenceException` | High | `entity.RemoveComponent(sprite)` (or editor remove-component) on an enabled entity, then any body overlaps the ghost body; `NotifyHit(null, …)` dereferences `entity.World`. | `StaticSpriteComponent.cs:129-133`; `Physics/Bepu/BepuPhysicsEngine.cs:880-884`, `926-927` | 1, 9 |
| L42 | `StaticSpriteComponent.OnEnabledValueChange` before `InitializeWithWorld` dereferences `_spriteData` (null) and throws | High | Editor: drop an entity asset whose root is a `StaticSpriteComponent` — `ReActivate` runs before entry (L22). | `StaticSpriteComponent.cs:338-340`, `509`, `122` | 2, 7 |
| L26 | After `RemoveChild` alone, an `AudioListenerComponent` stays registered at its last pose | Medium | Unparent the entity that carries the listener. | `AudioListenerComponent.cs:128-144`; `Entity.cs:304-309` | 1 |
| L30 | `SoundEmitterComponent` has no disable handling and stops its voice only in `Detach`, so the voice survives `RemoveEntityImmediate`, `RemoveChild` and disable | High | Editor delete of an entity with a looping emitter → the loop keeps playing. | `SoundEmitterComponent.cs:229-234` | 1, 5 |
| L31 | `SkinnedMeshComponent` keeps its animation runtime (morph vertex buffers, event subscriptions) after `Detach` | Medium | Detach a morph-animated mesh. | `SkinnedMeshComponent.cs:195-205`, `619-653` | 1 |
| L32 | `CharacterControllerRagdollBridgeComponent` has no `Detach`: the ragdoll state and the controller's disabled control mode persist; a later `ExitRagdoll` throws | Medium | Remove an entity while in ragdoll. | `CharacterControllerRagdollBridgeComponent.cs:56-118` | 1 |
| L33 | `AudioListenerComponent` re-entry with another audio service leaves the listener in the old one | Low (*hypothesis* on reachability) | — | `AudioListenerComponent.cs:47-52`, `115-117` | 1, 3 |
| L40 | `ParticleSystemComponent` re-entry rebuilds its runtime instance: a playing effect restarts, or stops when `PlayOnStart` is false (the asset handle is given back first, so nothing leaks) | Low | The editor double `InitializeWithWorld` of L4 on a particle component restarts its effect. | `ParticleSystemComponent.cs:137-146`, `316-326`, `237-259` | 3 |
| L41 | `StaticModelComponent` after `Detach` keeps `StaticModel` set, so a re-entry does not acquire the handle again | Medium (effect on unload: *hypothesis*) | Remove a static model component, undo. | `StaticModelComponent.cs:66-70`, `208` | 1, 3 |
| L44 | `SteeringAgentComponent` and `SteeringPhysicsBridgeComponent` cache their owner's root and body with `??=` and clear them only when resolved with a null owner, which nothing does after `Detach`; moved to another entity, the bridge writes velocity into the old owner's body | Low | Remove the component and add it to another entity. | `AI/Navigation/SteeringAgentComponent.cs:707-719`; `SteeringPhysicsBridgeComponent.cs:141-155` | 1 |
| L46 | Move-to and navigation drivers have no `Detach`: leaving mid-move leaves the controller in the move-to mode with `IsMoving` true | Low | Delete an NPC while it walks to a target. | `CharacterControllerMoveToDriverComponent.cs:33-43`; `AI/Navigation/CharacterControllerNavigationDriverComponent.cs:206-223` | 1 |
| L47 | Smaller leaks and leftovers: `EditorSpritePreviewComponent` never disposes its previous `Sprite` (editor); `VideoSpriteComponent` hides its entity on entry and never restores it; `Follow2dCameraComponent` keeps its target after `Detach`; `AnimatedSpriteComponent` subscribes to its composition samplers and never unsubscribes (benign while nothing else holds the samplers) | Low | — | `CasaEngine.Editor/Runtime/EditorSpritePreviewComponent.cs:87-101`; `VideoSpriteComponent.cs:98`; `Follow2dCameraComponent.cs:38`; `AnimatedSpriteComponent.cs:514` | 1 |

### 4.5 Gameplay proxy

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L21 | `OnBeginPlay` and `OnEndPlay` are not paired: an entity added after `BeginPlay` gets `OnEndPlay` without `OnBeginPlay`; in `EditorPreview` and `EditorLivePreview` (`RunBeginPlay = false`) every listed entity does; a removed entity gets no `OnEndPlay`; child entities' proxies get neither | Medium (no shipped script is visibly harmed today: their end overrides are empty or null-guarded) | A proxy that subscribes in `OnBeginPlay` and unsubscribes in `OnEndPlay`: spawned during play, it is never subscribed but unsubscribed at `Clear`; destroyed during play, it is never unsubscribed. Alundra's world proxy releases in `OnEndPlay` what it took outside `OnBeginPlay` (§7.1), so strict pairing must not drop the end of a world that never began. | `World.cs:164-167`, `556-573`; `GameplayExecutionPolicy.cs:57`, `81` | 1, 2, 8, 11 |

### 4.6 Holders outside the entity tree

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L48 | `RenderView.Camera` keeps a removed camera: nothing rebinds the view when the camera entity leaves | Medium (frame effect: *hypothesis*) | Destroy the entity that carries the view's camera. | `Rendering/RenderView.cs:33`; `Rendering/RenderPipeline.cs:475`, `542`; `Application/GameManager.cs:140-153` | 10 |
| L49 | `Controller.Pawn` keeps a removed pawn; `World._playerControllers` is never pruned; `GetPlayerController(removedPawn)` still answers | Low | Destroy the possessed pawn, then `UnPossess` writes into its detached controller component. | `Gameplay/Controller.cs:20`, `70-89`; `World.cs:38`, `526`, `1126-1137` | 6 |
| L50 | The steering spatial index keeps its per-entity subscriptions after `Clear`: `ClearEntities` empties `_entities` before raising `EntitiesClear`, and the index unsubscribes by iterating `_entities` | Medium | After `World.Clear`, adding an obstacle component to an old entity still registers it in the index. | `World.cs:322`, `335`; `AI/Navigation/UniformGridSteeringSpatialIndex.cs:298-305` | 8 |
| L51 | Entities initialised in a world but never listed are never detached: the world's default camera (`World.cs:536-547`), RacingGame's car-selection camera | Low | — | `World.cs:536-547`; `RacingGameCasaEngine/UI/CarSelectionCarousel.cs:110-114` (game repository) | 8 |
| L52 | `World.LoadContent` is not guarded: called twice it recreates the physics context and appends player controllers | Low | SandBox loads its world by hand and `GameManager` loads it again (`SandBoxGame.cs:111`; `GameManager.cs:146`). | `World.cs:339-381` | 3 |
| L53 | A pending string world load followed by `SetWorldToLoad(World)` clears the new world instead of the old one | Low (*hypothesis* on reachability) | A cutscene requests a world while play-in-editor starts. | `GameManager.cs:110-115`, `434-438` | 8 |

### 4.7 Editor

| ID | Defect | Sev. | Scenario | Evidence | Inv. |
|---|---|---|---|---|---|
| L45 | Play-in-editor keeps the edit world fully alive during play: its physics bodies, bus endpoints and `AudioListener` stay registered (two listeners registered during play: effect *hypothesis*); stop drops a world a script switched to without `Clear` | Medium | Start play in a world with an audio listener. | `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs:36-87`; `GameManager.cs:434-454` | 8, 11 |
| L54 | `Destroy` stops every coroutine of the subtree; editor reparent and undo of delete re-enter the entity but nothing restarts them | Low (*hypothesis*: depends on each component) | — | `Entity.cs:442-449`, `471-495`; `EditorWorldOperations.cs:187-192` | 11 |
| L55 | The entities panel keeps a stale selection across a world swap | Low | — | `CasaEngine.Editor/Controls/EntitiesPanel.cs:328-353` | — |

Numbering notes: L28 of the first discovery (child entities left out of the parent's bounds) is partly fixed by ADR-0152 — an entity's bounds now include its scene components, but child entities are still neither indexed nor counted in their parent's bounds (`Entity.cs:401-419`; `World.cs:966-973`), so a child far from its parent is culled with the parent; that is a culling question, kept out of this life-cycle list. L29 (character motion and steering ignore enablement) is folded into L38. That leaves 53 defects: 12 High, 20 Medium, 21 Low.

Related findings that are not life-cycle defects, noted for completeness: an entity-level scene component that is not a `PrimitiveComponent` and not under the root is never drawn (`Entity.cs:561-569`; possibly intended), and `World.Draw` draws only entities that have a root component (`World.cs:966-973`).

## 5. What already works

- `DetachComponentsOfDiscardedEntity` (ADR-0037) detaches the whole tree once per component on the two paths that use it (except under components that skip `base.Detach`, L7), with a test (`CasaEngine.Tests/Application/WorldEntityTeardownTests.cs`).
- A child added to a listed entity is initialised by the world (`World.cs:1245-1251`), and `AddChild` refuses an entity listed in a world (`Entity.cs:289-297`), with tests (`WorldChildEntityInWorldListTests.cs`).
- Several components are idempotent on re-entry: `TileMapComponent` (releases buffers and collision objects first, `TileMapComponent.cs:214-219`), `VideoSpriteComponent` (`:101`), `AnimatedSpriteComponent` (`:180-191`, tested), `StaticModelComponent`'s generated children (`:226-236`).
- The physics backend tolerates a double removal and a removal after its own disposal (`Physics/Bepu/BepuBodyBackend.cs:351-376`); adding the same body twice is a no-op (`:289-294`). Adding after disposal is not guarded.
- `CharacterMotionSystem` keeps a duplicate-free set, subscribes to the world's add and remove events, and its `Clear` iterates its own set — the only symmetric registration model in the engine.
- `AudioListenerComponent` is the only component that tests the whole ancestor chain (`AudioListenerComponent.cs:128-144`), with the only test of an ancestor disable (`AudioListenerComponentTests.cs:219-238`).

## 6. What modern engines guarantee

Sources fetched on 2026-11-22 (the full notes and quotes are in the discovery notes; Unity and Godot pages were fetched, Unreal pages mostly returned only search snippets, so Unreal statements not quoted below are inferred from the engine source and marked so).

- **Unity.** `OnEnable` is called when a component of an active GameObject is enabled, and "When activating the GameObject (or one of its inactive parent GameObjects) at runtime, if the script component is already enabled" ([OnEnable](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/monobehaviour/onenable)). `OnDisable` is called when a component is disabled, "When an enabled component's parent GameObject is deactivated", on `Destroy`, on scene unload and on domain reload ([OnDisable](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/monobehaviour/ondisable)). `OnDestroy` "is only called on GameObjects that have previously been active" ([OnDestroy](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/monobehaviour/ondestroy)). A GameObject is active in the hierarchy only if it and all its parents are active ([activeInHierarchy](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/gameobject/activeinhierarchy)). `[ExecuteAlways]` runs the same event functions in Edit mode ([ExecuteAlways](https://docs.unity.com/en-us/engine/current/script-reference/unityengine/executealways)).
- **Unreal.** "In order for Actor Components to update each frame and affect the scene, the Engine must register them"; `OnRegister`, `CreateRenderState` and the unregister counterparts ([UActor Components, 4.27](https://dev.epicgames.com/documentation/en-us/unreal-engine/uactor-components?application_version=4.27)). `EndPlay` "is called in several places to guarantee the life of the Actor is coming to an end" — explicit destroy, end of play in editor, level transition, streaming unload, quit ([Actor lifecycle](https://dev.epicgames.com/documentation/en-us/unreal-engine/actor-lifecycle-in-unreal-engine)). Search snippets only: `OnRegister` runs "after Scene is set, but before CreateRenderState_Concurrent or OnCreatePhysicsState"; `OnUnregister` "after DestroyRenderState_Concurrent and OnDestroyPhysicsState". Inferred from source: registration is guarded by a flag (idempotent); `EndPlay` runs only after `BeginPlay`; components are registered in the editor without `BeginPlay`.
- **Godot.** `_enter_tree` "may be called multiple times throughout a node's lifetime"; `_ready` once; `_exit_tree` runs "after all its children received the _exit_tree() callback" ([overridable functions](https://docs.godotengine.org/en/stable/tutorials/scripting/overridable_functions.html)); exit order is the exact reverse of entry ([scene tree](https://docs.godotengine.org/en/stable/tutorials/scripting/scene_tree.html)). A 3D node "is only rendered when all of its ancestors are visible, as well" ([Node3D](https://docs.godotengine.org/en/stable/classes/class_node3d.html)). `queue_free` deletes at the end of the frame, and "all of its children are deleted as well"; `remove_child` takes the subtree out of the tree without deleting it ([Node](https://docs.godotengine.org/en/stable/classes/class_node.html)).

The common invariants, and where CasaEngine stands:

| # | Invariant | CasaEngine today |
|---|---|---|
| 1 | Every acquire callback has exactly one matching release; external registration happens only in that pair | No: L1, L2, L3, L4, L17, L19–L21 |
| 2 | No release without a prior acquire | No: L12, L21, L22 |
| 3 | Re-entry is idempotent (state, not counting) | No: L4–L6, L8, L37, L41 (L40 restarts) |
| 4 | Enabled and visible state are inherited | Drawing and lights only, by recursion: L10, L11, L38 |
| 5 | An ancestor change notifies descendants | No: L9–L11 |
| 6 | Destroying a parent reaches every descendant | Only through the detach paths that recurse; not on `Destroy` of a child (L3) |
| 7 | Defined order: enter parent first, exit child first | Exit is parent first (L27) |
| 8 | Every teardown (destroy, unload, quit, end of play in editor) routes through the same release | No: L17, L18, L45 |
| 9 | Release runs while the object is still valid | Mostly; not on entry failure (L20) |
| 10 | Renderer-side state mirrors a registration | Only lights, by a per-frame scan; L48 |
| 11 | Edit mode pairs like play mode | No: L4, L21–L23 |
| 12 | Reparenting is distinct from leaving the tree | Reparent is delete then add in the editor; `AddChild` does not check an existing parent (L35) |
| 13 | Deferred destruction is observable and completes | Roots only (L3) |
| 14 | No external cleanup in a finalizer | `PhysicsBaseComponent` unsubscribes in its finalizer (L6) |

## 7. Games that depend on the current behaviour

- **RPGDemo** (`Projects/CasaEngine.RPGDemo`): every `Destroy` targets a root entity (thrown rock, dying enemy, smoke effect); the sword is a child of the player (`MeleeWeapon.cs:17`) that is never destroyed or removed by game code; its enabled and visible flags are toggled directly. World switches use string loads (cleared). Affected by: L21 (`ScriptSign` re-adds five input mappings to the game-wide input component on every `InitializeWithWorld`, with an empty `OnEndPlay`, `ScriptSign.cs:15-53`, so they accumulate at each return to the default world), L16 (sword not on the bus; no game code messages it). `EnemyDyingState.cs:15-17` initialises a spawned entity by hand before the world does it again (benign today).
- **RacingGame** (`RacingGameCasaEngine`, `RacingGame.Gameplay`): no `Destroy`, `RemoveChild` or enabled toggle; visibility toggled on roots only. **Two paths call `InitializeWithWorld` on a live component on purpose to rebuild a model**: `RacingGame.Gameplay/Components/LegacyCarVisualComponent.cs:68-72` and `RacingGame.Gameplay/GameFramework/RaceStartLight.cs:102-105`. A guard that turns a second `InitializeWithWorld` into a no-op would break them; the fix of L4 must keep re-entry as a supported reset or give these two paths another way to rebuild. `RacingGame.Gameplay/Components/RaceTrackGeneratorComponent.cs:201-202` adds a child scene component and initialises it by hand, working around L12: fixing L12 would initialise that child twice. `RacingGameCasaEngine/Bootstrap/RuntimeRaceWorldBinder.cs:18-20`, `:49` reads the private `World._playerControllers` by reflection (L49 changes would touch it).
- **CasaEngine.Demos**: world switches by `SetWorldToLoad(World)` with a manual `Clear` first (`DemosGame.cs:342-351`); an engine-side clear of the replaced world would clear twice, so `Clear` would have to be idempotent first.
- **SandBoxGame**: loads its world twice (L52).
- **Alundra port**: see §7.1.

### 7.1 Alundra port

The port is a separate repository (`D:/development/repo/alundra-casaengine-project-converter`, project `Alundra`) that builds against **its own engine submodule** (`Alundra/Alundra.csproj:15` references `..\CasaEngineMonogame\CasaEngine\CasaEngine.csproj`; the submodule's checked-out branch is `chantier/theme3`). An engine change made here reaches Alundra only when that submodule is moved. Read by one reader on 2026-11-23 (line numbers below are the port's):

- **Leave paths**: the only engine removal is `World.RemoveEntity` (`WorldProxy.cs:245` when an entity creation is aborted, `:3388` when destroyed entities are recycled), i.e. `Destroy` then the `Update` removal, which already detaches. No `RemoveEntityImmediate`, `RemoveChild`, `Destroy`, `Clear` or `SpawnEntity` in production code. Parent and child entities are plain references kept by the port (`EntityScriptProxy.cs:86-87`), not engine children, so inherited state changes nothing there. World changes use the string overload of `SetWorldToLoad` (`WarpDirector.cs:956-962`), which clears.
- **Tile map as root**: the converter writes a `TileMapComponent` as the root of the `tileMap` entity (`alundra-casaengine-project-converter/WorldWriter.cs:359-362`); the world proxy then mutates the map during its own `InitializeWithWorld` (`WorldProxy.cs:998-1010`, `1299`, `1312`). A re-entry of the tile map's `InitializeWithWorld` would undo those mutations (*hypothesis*); the port never triggers one.
- **World proxy**: `WorldProxy.InitializeWithWorld` (`WorldProxy.cs:924`) is not re-entry safe (it spawns the map's entities again). `WorldProxy.OnEndPlay` (`:3923-3961`) disposes screens, the dialogue presenter and asset handles that were created during `InitializeWithWorld` and `Update`, **not** in `OnBeginPlay` (empty, `:3917-3921`). Pairing `OnEndPlay` with `OnBeginPlay` (L21) would therefore stop releasing them in any world that never began play (editor preview); the release has to stay tied to the world's teardown. Entity proxies have empty begin and end overrides (`EntityScriptProxy.cs:2888-2894`).
- **`Owner` after `Detach`**: two unguarded dereferences reachable in production (`EntityScriptProxy.cs:1646-1648`, `:2119`); a component detached earlier than today (the fixes of L1, L2) could reach them.
- **Tests**: the port's harness drives a real engine world by reflection (`Alundra.Tests/Support/ArcRun.cs:211-224` calls the private `InternalAddEntities`; `SaveGameDirectorTestSupport.cs:241-243` reads `GameManager._worldToLoad`), so renaming those private members breaks its tests.

## 8. Tests today

Covered: tree detach on `ClearEntities`, `Clear` and the `Update` removal (`WorldEntityTeardownTests.cs`); children in world lists (`WorldChildEntityInWorldListTests.cs`); editor add, delete, duplicate, reparent and component undo, final state only (`EditorWorldOperationsTests.cs`); listener ancestor disable (`AudioListenerComponentTests.cs`); coroutine stop on `Clear`, `Destroy` and `RemoveComponent` (`CoroutineWorldOwnershipTests.cs`); second `InitializeWithWorld` on `AnimatedSpriteComponent` (`AnimatedSpriteWorldInitializationTests.cs`); world proxy begin play under `EditorPreview` (`WorldExecutionPolicyOverrideTests.cs`).

Not covered: what a component receives on `RemoveEntityImmediate` and `RemoveChild` (both are exercised by editor tests, none asserts a detach); a second `InitializeWithWorld` on `PhysicsBaseComponent` or `StaticSpriteComponent`; the root setter and `AddChildComponent` after initialisation; any `OnEndPlay`; a view whose camera entity is removed.

Headless harnesses usable without a GPU: a bare `new World()` with `EditorWorldEditingService.AddEntityReference` (`WorldEntityTeardownTests.cs:35-50`); an uninitialised `CasaEngineGame` and `GameManager` built by reflection (`WorldChildEntityInWorldListTests.cs:188-210`); `WorldVideoHarness` with a null device (`Video/WorldVideoHarness.cs:23-63`); the audio `SpatialRig` on the fallback backend.

## 9. Open hypotheses

What a run would settle: the frame produced by a view whose camera was removed (L48); the audible effect of two listeners during play (L45); the simulation effect of duplicate bodies (L5, L8); whether re-running `InitializePrivate` on a scene child changes anything visible (L14); whether any script clears the world from inside an update (L34); whether coroutines stopped by an editor reparent are restarted (L54).
