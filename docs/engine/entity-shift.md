# Entity shift

> **Status:** Implemented
> **Verified against:** `7f3f6593`; the index after a child entity is shifted alone against `fa1fa337a` + this change (tests)
> **Verification:** manual check missing
> **Summary:** `World.ShiftEntities`, the operation that moves a group of entities by a vector in one frame as a change of origin: when it applies, what it translates (transforms, spatial index, character controller and moves in progress, physics bodies, audio listener and voices, live particles of world-space emitters, foot-lock pins, sprite motions), what it leaves alone, the limits, and the Entity shift demo.
> **Code:** `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs`, `CharacterControllerComponent.WalkMesh.cs`, `PhysicsBaseComponent.cs`, `AudioListenerComponent.cs`, `SoundEmitterComponent.cs`, `ParticleSystemComponent.cs`, `SkinnedMeshComponent.cs`, `StaticSpriteComponent.cs`, `CasaEngine/Framework/Scene/CharacterMotion/`, `CasaEngine/Framework/AI/Navigation/`, `CasaEngine/Framework/Physics/Bepu/BepuBodyBackend.cs`, `CasaEngine/Framework/Audio/AudioService.cs`, `CasaEngine/Framework/Particles/Runtime/ParticleEmitterRuntime.cs`, `CasaEngine.Demos/Demos/EntityShiftDemo.cs`

A game can move a group of entities by a vector in one frame and have the world behave as if the origin had changed: nothing jumps, nothing is lost. The usual use is a world that wraps around, built by the game from copies of the scenery: when the player crosses the seam, the group of the player is shifted by one period. The engine has no periodic world (the game duplicates the scenery); it provides this one operation. Decision: ADR-0323.

```csharp
// The entities of the player, listed by the game.
world.ShiftEntities(playerGroup, new Vector3(-period, 0.0f, 0.0f));
```

## When it applies

| Where the call is made | What happens |
|---|---|
| Outside `World.Update` | The shift is applied at once. |
| During `World.Update` (a component, a system, a mode, a script: the normal case) | The request is queued and applied at the end of `World.Update`, after the loop over the entities, so before the next physics step and before the render. Requests are applied in the order they were made. Code that reads the position of a shifted entity later in the same update still reads the old one. |
| During a step of the physics engine (a physics callback) | `InvalidOperationException`. Queue your own request for the next update. |

The list is copied. A null list or entity, a vector that is not finite and an entity of another world throw before anything is applied. An empty list or a zero vector does nothing. An entity listed twice is moved once, and an entity listed with one of its ancestors is not moved twice: it follows the ancestor.

## What a shift translates

The transforms of the whole group are translated first, then each entity of the group (and its child entities) tells its components, each one once, through an internal `EntityComponent.OnEntityShifted(offset)`. A component that holds a world position in its own state overrides it. The entities outside the group do not move.

| Part | What is translated, what is kept |
|---|---|
| Transforms and spatial index | The root component of each entity is translated, so its child components and child entities follow. The index is updated explicitly, for static entities too; a child entity shifted alone updates the box of its root entity. |
| Character controller | The data of the last step and the walk-mesh segment state are translated; the triangle under the character is found again at the new position, with no `GroundChanged` or `Landed` event. Velocity and movement state are kept. With no triangle at the new position the ground is kept and the character falls on its next update, with the events of a fall. Ground regions: the memberships are replaced silently, the next evaluation only reports presences. |
| Moves in progress | The fixed destination of a `MoveTo` request of the group is translated (a request that follows an entity reads its position every step). A jump or a ladder move in progress is translated and its triangles are looked up again; with no triangle there, it is cancelled. A navigation agent drops its current path and asks for it again (the navigation mesh is not shifted). The `TargetPosition` of a `SteeringAgentComponent` and the waypoints of its follow-path behaviours are translated, the current waypoint is kept: a game must not translate them itself. The behaviours that follow an entity by name read its position at each update. A `TargetPosition` the game copied from an entity **outside** the group is translated too although that entity did not move: copy it again after the shift. A steering behaviour written by a game that keeps positions is not told about the shift: translate them yourself. The `MoveTo` and navigation drivers of the controller are translated while moving. |
| Physics bodies | `Dynamic`, `Kinetic` and `Static` bodies are translated with their velocities kept, the locked translation position follows, the broad-phase bounds are refreshed and a body of the simulation is woken. |
| Audio | The pose of the listener and the position its speed is measured from move together, and so do a voice and the position its speed is measured from: the jump of the origin is not a speed, so there is no Doppler spike, for the shifted elements and for the sources that are not shifted. |
| Particles | The live particles of the world-space emitters of a `ParticleSystemComponent` of the group are translated, with age, velocity and every other state kept, and so are the bounds of the effect. A local-space emitter follows the transform and is not touched. |
| Sprite motion | A motion in progress started by `StaticSpriteComponent.StartMove` keeps going from the shifted position toward the shifted target. |
| Locked feet | The pins of the foot lock attached to a `SkinnedMeshComponent` (`FootLockController.TranslateLockedPositions`) move with the entity, so the feet stay locked instead of being released by `FootLockSettings.MaxLockDistance`. |

## Limits

- A voice started directly with `AudioService.PlaySoundAt`, outside a `SoundEmitterComponent`, is not tied to an entity: call `AudioService.ShiftVoice(voice, offset)` when you shift it. `AudioService.ShiftListener(source, offset)` does the same for a listener that is not an `AudioListenerComponent`.
- The events of the segment triggers (`SegmentTriggerSystem`) are not silenced: if the character touches another segment in the copy, the next evaluation reports the end and the start of a contact.
- A controller that has never been evaluated by the region system loses its first entry event if a shift comes before that evaluation.
- The collision bodies of `AnimatedSpriteComponent` (timeline fixtures) and `TileMapComponent` are not `PhysicsBaseComponent`s and are not translated by the shift; their poses are recomputed from the scene on their next update.
- The groups follow the hierarchy of entities, not of components: a scene component that is not under the root component of an entity is not translated by the transform step.

## The demo

The "Entity shift" demo (Scene and views) holds a group of entities and shifts it with one key (by 18 units along X, then back): an orange column with a yellow ball as a child component, a blue static block, a cyan vehicle (a dynamic body that carries the audio listener and slides at a constant velocity), a purple block whose X translation is locked, a looped fire whose particles are simulated in world space, and a soldier that walks along Z with its feet pinned by a foot lock, and a pink pawn driven by a `MoveTo` request on a character controller that walks on a triangle field (two strips of ground, the second a copy of the first 18 units along X; a new request sends the pawn to the other end of its strip when it arrives); the column carries a looped spatial sound with a Doppler effect. Outside the group: a green block with a sound of its own and a red static column. The text in the corner reads the positions the world reports, the mean X of the live fire particles, the lock state and slide distance of the feet of the soldier, and for the pawn its position, the destination the demo asked for, whether it is grounded, its triangle and the number of arrivals. A shift made while the pawn walks translates the destination of its request: the pawn goes on in the copy of the strip (its triangle changes from the strip to the copy, it stays grounded) and arrives at the translated destination. `CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED=1` starts the demo already shifted; `CASAENGINE_ENTITY_SHIFT_DEMO_SHIFT_AT_MS=<milliseconds>` shifts the group once after that time, to catch the request in progress.
