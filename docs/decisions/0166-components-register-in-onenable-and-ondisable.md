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
