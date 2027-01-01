# ADR-0630: Free the idle render targets and the old generated skies

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/release-graphics-memory-and-allocations/design.md` (D2, D3), from the retrodocumentation audit (S03-D6, S11-D4); the author's answer of 2027-01-01 to its question Q1.

## Context

Every distinct set of sky settings made a new cube held for the whole game (`GeneratedAssetHandleCache`).

`RenderTargetSurface` gives its old target back to `RenderTargetPool` at each change of size, and nothing freed the free targets before the game closed: a surface taken through a hundred sizes kept a hundred targets (measured: about 61 MB of colour and depth at 300×200 to 399×200).

## Decision

- At most four generated sky cubes (panorama, procedural, atmosphere) are kept per content manager, the most recently displayed first. A cube displayed by the last drawing is never freed, even beyond four. The limit was fixed from the measure: a cube of the default 128 texels weighs 1.5 MB, 200 settings kept 200 cubes (about 300 MB).
- A free target of `RenderTargetPool` that nobody took for five seconds of elapsed time is disposed. The engine sweeps at the start of each update, between two frames. A target taken again every frame is never that old.

## Consequences

- The memory of a resized window or panel goes back down five seconds after the last resize.
- A game must not keep the texture of a surface across a resize of that surface: the old one is disposed after the delay. Read `Texture` again each time, as the engine and the editor do.
- A size used again after the delay creates its target anew.
- A day and night cycle rebuilds its cubes as it turns, as it already did on its first turn.
- A view not drawn while its cube was freed resolves its environment again.
- The image-based lighting of a cube goes with it. A `lit-pbr` material that returns to a freed sky draws one frame with the flat ambient while the textures are generated again, as it does for a new sky.
- The pool hands out the most recently released target first, so that the targets a frame does not need grow old and are freed.
