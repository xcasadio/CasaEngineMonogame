# Documentation restructure: verification against the code, t4-4

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| tilemaps-gestion-profondeur.md | Partial | RenderSortKey2D, RenderPass2D, depth.* keys, chunk/dynamic Z rules, overlay, blend modes | 9 | yes (new sibling) | 1 |
| particle-system-features.md | Partial | asset, modules, runtime, renderer, component, editor basics | rewritten from code | yes (new sibling) | 0 |
| particle-system-v1-v2-migration.md | Partial | V1 support and limits | 4 | yes (new sibling) | 0 |
| video.md | Implemented | container, player, element, actions, world component | 0 | none | 1 |

## tilemaps-gestion-profondeur.md

- Corrected: `RenderPass2D` listed without values -> table 0/100/200/300/400/500/750/1000 (`RenderPass2D.cs`).
- Corrected: `RenderSortKey2D` shown as a proposed struct without equality -> actual `IComparable`/`IEquatable` struct with `Default` (`RenderSortKey2D.cs`).
- Corrected: "depth stencil has no per-sprite variant" -> `IgnoresDepth` flag per sprite, applied per run (`SpriteRendererComponent.Draw`, ADR-0034).
- Corrected: "no keyed DrawSprite overload accepts a world transform" -> true only for the keyed `Texture2D` overload used by `TileMapComponent`; a `Sprite` overload with matrix and key exists (`SpriteRendererComponent.cs`).
- Corrected: blend mode `GetBlendState` "two branches" -> four modes, cached states (`GetBlendState`); users: `ScreenEffectComponent`, `ScrollingLayerComponent`, PSX semi-transparency.
- Corrected: example key `depth.spawnAsEntities` and keys `entity.prefab`, `collision.profile` -> not read by any code (moved to notes); the real key is `depth.spawnAsEntity` (`TileMapDepthSettings`).
- Corrected: "TileMapComponent.Draw" -> `DrawTileMap`; the overlay "removes the tile from the layer" -> it does not, `RemoveTile` exists for that (`AddSortedOverlayTile`).
- Corrected: step 2 and 3 (RenderSortKey2D, DepthSortable2DComponent) presented as to-do -> built (`DepthSortable2DComponent.cs`); documented with defaults, JSON keys, sort formulas.
- Corrected: sorting-layer naming/`SortAnchor` profile list -> real `DepthSortMode2D` modes and formulas; `depth.sortAnchor`, `depth.sortAnchorX/Y` precedence documented.
- Moved: elevation resolver, sortable objects from object layers, `SortingGroup2D`, recommended 2D render queue, practical cases, unread properties, collision separation, steps 6 to 8, synthesis -> `tilemaps-gestion-profondeur-design-notes.md`.
- Unverified: 483 Alundra maps carrying a single `depth.role = CollisionOnly`; the maps are not in the repository.
- History removed: migration step status ("fait", "depuis les etapes 4 et 5"), narratives of the chantier.

## particle-system-features.md

- Corrected: spec classes (`ParticleModifier`, `Particle.Alive`, `AssetReference<Texture2D>`, `Gravity` etc.) -> real types and defaults from `Authoring/`, `Runtime/`, serializer keys (snake_case, not camelCase).
- Corrected: example JSON (`guid`, `maxParticles`, `texture` path) -> real keys `id`, `max_particles`, `texture_asset_id`; `ParticleBurst.Time` documented in seconds (its XML comment says normalized, the code compares to `Duration`).
- Corrected: V1 spec items absent from code (stop action, prewarm, authoring seed, custom data, rotation over lifetime, `ParticleMaterial`, SpriteBatch 2D path, `ParticleRenderMode.Sprite` behaviour) -> listed in the notes; `ParticleEmitterDefinition.Enabled` and `AlwaysVisible` are stored but unused at runtime.
- Corrected: editor claims (property list, window) -> inspector covers a subset of fields; preview controls, presets, undo, hot reload, gizmos, thumbnails, drag and drop, remote commands confirmed.
- Moved: modules stack, GPU, editor extras, overrides, roadmap 7.2-7.6, advanced features, performance budgets, UX, APIs, backlog phases 8-10, MonoGame notes, references -> `particle-system-features-design-notes.md`.
- Unverified: none. `Local` simulation space: the extractor copies particle positions unchanged and only bounds use the world matrix; whether this renders as intended was not tested, and the document states only what the code does.
- History removed: backlog phases 1-7 (all marked not done though built), V1 acceptance criteria, recommended tests list (replaced by the real test folder).

## particle-system-v1-v2-migration.md

- Corrected: "no automatic resize during Update/Draw" -> true for particle pools only; renderer buffers grow (`ParticleRendererComponent.EnsureCapacity`).
- Corrected: V2 presented as direction only -> an internal seam exists (`IParticleEmitterInitializeModule`, `IParticleEmitterUpdateModule`, `FixedParticleEmitterRuntimeModules`); no public module types, no `modules` JSON field.
- Corrected: sort mode `Distance` only -> `Layer` exists without own behaviour; effect presets Default/Fire Loop/Smoke Puff/Spark Burst; version is 2.
- Corrected: dated remark about `BasicEffect` (2026-09-06) -> current fact only.
- Moved: V2 modular direction, V1-to-V2 mapping, migration rules, transition plan -> `particle-system-v1-v2-migration-design-notes.md`.
- History removed: the dated remark.

## video.md

- Confirmed: container fields and validation (`MdecVideoAsset`), header/DC/AC/dequantisation/IDCT/colour constants (`MdecBitstreamDecoder`, `MdecFrameDecoder`), player clock and behaviours (`MdecVideoPlayer`), `MGVideo`, `CasaUIAssetProvider.TryCreateVideo`, skip chain (`UINavigationInput`, `UIRoot`, `DataDrivenScreen.SkipVideos`), action names, `VideoSpriteComponent` (sampled: load keys, hidden at load, `Play(bool)`, draw with `ignoresDepth`).
- Unverified: section 8 benchmark figures; they come from a throwaway program outside the repository.
- History removed: "written before any code", dates "2026-11-08", references to plan choices (C9, D3, O1, O3).

## Decisions without ADR

- Not removed, kept in `video.md` as current behaviour: quantisation matrix (entry 0 = 2, MPEG-1 default intra matrix for 1..63, one matrix for all blocks) and column-by-column macroblock order. ADR-0128 does not record these two choices; an ADR would be appropriate.
- No passage with a decision was removed from the other documents.

## Index lines

- [tilemaps-gestion-profondeur.md](../engine/tilemaps-gestion-profondeur.md) — How 2D depth is ordered between TileMap layers and entities: sort key, passes, depth.* properties, sorted overlay, blend modes.
- [tilemaps-gestion-profondeur-design-notes.md](../engine/tilemaps-gestion-profondeur-design-notes.md) — Unbuilt TileMap depth proposals: elevation resolver, sortable objects, sorting groups, 2D render queue.
- [particle-system-features.md](../engine/particle-system-features.md) — The CPU billboard particle system: .particle assets, runtime pools, rendering, component and editor tools.
- [particle-system-features-design-notes.md](../engine/particle-system-features-design-notes.md) — Unbuilt particle system specification: modules, GPU, overrides, advanced editor and roadmap.
- [particle-system-v1-v2-migration.md](../engine/particle-system-v1-v2-migration.md) — V1 particle support and limits, and the state of the V2 module seam.
- [particle-system-v1-v2-migration-design-notes.md](../engine/particle-system-v1-v2-migration-design-notes.md) — Proposed V2 modular particle pipeline, mapping, migration rules and plan.
- [video.md](../engine/video.md) — MDEC video playback: decoder specification, container, player, Video element, cut-scene actions and world video component.
