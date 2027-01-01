# ADR-0630: Free the idle render targets and the old generated skies

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/release-graphics-memory-and-allocations/design.md` (D2, D3), from the retrodocumentation audit (S03-D6, S11-D4); the author's answer of 2027-01-01 to its question Q1.

## Context

`RenderTargetSurface` gives its old target back to `RenderTargetPool` at each change of size, and nothing freed the free targets before the game closed: a surface taken through a hundred sizes kept a hundred targets (measured: about 61 MB of colour and depth at 300×200 to 399×200).

## Decision

- A free target of `RenderTargetPool` that nobody took for five seconds of elapsed time is disposed. The engine sweeps at the start of each update, between two frames. A target taken again every frame is never that old.

## Consequences

- The memory of a resized window or panel goes back down five seconds after the last resize.
- A game must not keep the texture of a surface across a resize of that surface: the old one is disposed after the delay. Read `Texture` again each time, as the engine and the editor do.
- A size used again after the delay creates its target anew.
