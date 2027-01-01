# ADR-0228: Particle system implementation plan, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-05-20, tracking notes; other dates not stated in the plan)
- **Source**: `docs/tasks/archive/particle-system-implementation-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/particle-system-implementation-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan turns the specification `particle-system-features.md` into a V1 / V1.5 execution plan for a CPU particle system (authoring, runtime, component, renderer, demo, MGUI editor). All 29 tasks T00.01 to T08.02 are done; the summary does not state whether the work was merged. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: V1 target: CPU particles, unlit 3D billboards, alpha/additive, continuous emission and bursts, simple shapes, linear curves and gradients, `.particle` serialization, scene component, dedicated renderer, minimal demo, basic editor preview. The scope is delivered in small vertical slices (asset, serializer and runtime tested, then component, renderer, editor).
- **E4**: Asset format: logical extension `.particle` containing JSON (and not `.particle.json`), aligned with `.material`, `.environment`, `.staticModel`.
- **E5**: Assets reference textures by asset `Guid` resolved through `AssetContentManager` / `AssetCatalog` (no `AssetReference<Texture2D>`); no MonoGame object is persisted, only IDs, state names and authoring values; a visible fallback texture is used if the asset is missing.
- **E6**: The particle renderer follows the `IViewFlushableRenderer` model (multi-view, editor viewport, split-screen, `RenderStats`) and not a direct `Draw` of the component; dedicated renderer with a dynamic buffer for 3D billboards (not `SpriteBatch`) so as not to block sorting, shaders, flipbook, instancing; the simulation advances once per logic frame, even with several cameras.
- **E8**: Bounds and culling: the component exposes consistent bounds (interaction with `IBoundingBoxable`, `PrimitiveComponent`, spatial index), an `AlwaysVisible` option, authoring bounds as a fallback for an effect without a live particle.
- **E9**: Audit notes of T00.01: loading through `AssetLoaderRegistry.RegisterLoaders`; saving through `EditorAssetJsonSerializer.TrySerialize` then `EditorAssetWriterService.SaveDocument` (publishes `AssetSaved`); components loaded by `ElementFactory.Load<T>` and the JSON field `type`, `EditorEntityJsonSerializer.SaveComponent` gains a `ParticleSystemComponent` case; renderer added to the `IViewFlushableRenderer[]` array of `CasaEngineGame.Initialize` after meshes/skinned and before lines/UI.
- **E10**: Versioning: versioned schema with a V1 migration that has no effect (no-op) for `.particle` (T01.05).
- **E11**: Invalid values (`min > max`, NaN, infinity): explicit normalization or validation; `Validate()` reports no emitter, `MaxParticles <= 0`, missing texture if mandatory, invalid durations.
- **E12**: V1 rendering: alpha blend and additive, configurable depth test with depth write disabled by default, sorting none / distance back to front / layer (render queue), renderer placed after opaque geometry and before overlays/UI.
- **E13**: V1 hot reload decision (T06.06): replace the cached authoring asset, rebuild the affected `ParticleSystemComponent` instances and restart according to `PlayOnStart`; no runtime state is preserved in V1.
- **E14**: `.particle` thumbnail (T07.03): a real offscreen rendering of the runtime preview scene; only a temporary placeholder is allowed during loading, never a dedicated synthetic icon replacing the final image.
- **E15**: T08.02: minimal internal interfaces only if they reduce duplication, no public API for custom modules exposed.
- **E19**: A burst is triggered only once per loop cycle; rate emission with a fractional accumulator (T02.03).

## Consequences

- Particle assets are stored as `.particle` JSON files and reference textures by asset `Guid` only; no MonoGame object is persisted.
- Particle rendering goes through a dedicated `IViewFlushableRenderer`, and the simulation advances once per logic frame.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/particle-system-implementation-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E6, no dynamic vertex buffer.** The dedicated particle renderer keeps vertex and index arrays in memory, reuses them, and draws them with `DrawUserIndexedPrimitives` (`ParticleRendererComponent`).
