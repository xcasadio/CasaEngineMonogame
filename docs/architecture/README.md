# Architecture documentation (`docs/architecture/`)

One line per document. A document of this folder describes how a system is built, for contributors and AI agents: projects, responsibilities, entry points, life cycles, update and draw order, data flow, ownership, serialization, extension points. It starts with a header block (`Status`, `Verified against`, `Verification`, `Summary`, `Code`) and describes what the code contains (ADR-0173, ADR-0321).

The architecture references written before 2026-12-22 stay in [../engine/README.md](../engine/README.md) and [../editor/README.md](../editor/README.md); the documents of this folder link to them. Decisions are in [../decisions/README.md](../decisions/README.md). Coverage by system is in [../documentation-coverage.md](../documentation-coverage.md).

## Documents

- [sprites.md](sprites.md) — Implemented. How a `.sprite` asset becomes pixels: asset types, the sprite renderer queue and its sort and draw order, the three sprite shaders, GPU states, ownership, serialization, the editor tooling and the defects found by the review.
- [application-and-game-loop.md](application-and-game-loop.md) — Implemented. How `CasaEngineGame` and `GameManager` are built: projects, ownership, start sequence, update and draw order, deferred world change, execution policy, load-time discard, gameplay assembly loading, the journal and the defects found by the review.
- [input.md](input.md) — Implemented. How input reaches gameplay and the UI: window sources and the per-frame snapshot, `InputComponent`, `InputRouter` and view contexts, UI capture, `PlayerInput` and button mappings, `.buttonsMapping` loading, frame order, and the defects found by the review.
- [cameras-and-views.md](cameras-and-views.md) — Implemented. How a world reaches a surface: cameras, `RenderView`, `ViewManager`, surfaces and hosts, presenters, render target pool, default view pipeline, UI composition, virtual resolution runtime, ownership and the defects found by the review.
- [physics-and-collision.md](physics-and-collision.md) — Implemented. How the single bepuphysics2 simulation is built: the IPhysicsWorld boundary, the per-frame order, body ownership and transform write-back, pair filtering and contacts, shape lowering, simulation space policies, execution policies and the defects found by the review.
- [world-and-entities.md](world-and-entities.md) — Implemented. How a World holds, enters, updates, draws and releases its entities: spatial index, state machine, order, ownership, serialization.
- [character-motion.md](character-motion.md) — Implemented. How character motion is built: CharacterControllerComponent, CharacterMotionSystem and its step order, commands and authority, MoveTo requests, external moves, segment and region services, serialization and the defects found by the review.
- [environment-and-sky.md](environment-and-sky.md) — Implemented. How the world environment is resolved per view, cached, turned into sky cubes and IBL textures, and drawn: owners, frame order, GPU states, boundary with the render pipeline and the shaders.
- [render-pipeline.md](render-pipeline.md) — Implemented. How the 3D render pipeline works inside: the multi-view loop, the ordered passes, render item sort, render targets, GPU states, frame order and the boundary with the view system.
- [scripting-and-coroutines.md](scripting-and-coroutines.md): script creation and lifecycle, the coroutine manager, assembly loading and the editor reload chain.
- [assets.md](assets.md) — Implemented. How the asset system is built: the static catalog, the content manager with its counted holds, the loader registry, the JSON readers of the runtime, the editor-side writers and importer, the events between them, and where the runtime and the editor meet.
