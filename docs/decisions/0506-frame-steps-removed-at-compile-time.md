# ADR-0506: The steps of a frame are marked by calls removed at compile time, recorded per game

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-measurements/design.md`, D1, approved by the author

## Context

`RenderPipeline` and `World` are compiled with and without the debug tools, so a call that measures them has to disappear from a build without the tools. Passing a recorder down the rendering chain would change public signatures, and an object disposed by `using` cannot be removed by the compiler.

## Decision

- A step of a frame is marked by `FrameProfiler.Begin(name)` and `FrameProfiler.End()`, static internal methods marked `[Conditional("CASAENGINE_DEBUG_TOOLS")]`: the calls and their arguments are not compiled without the tools.
- The recorder, `FrameRecorder`, belongs to a game. `BeginFrame` puts it in a `[ThreadStatic]` field and `EndFrame` withdraws it, so another thread, or another game of the same process, does not mix with it.
- All its memory is taken when it is made: 128 steps, 16 levels and 600 frames. A step beyond these limits is counted and its time stays in the step around it.
- A frame that ends with an open step is discarded and counted; the rendering gains no `try`/`finally`.

## Consequences

- Without a recorder a step costs one null test; recording allocates nothing.
- A step that leaves by an exception loses its frame.
- The steps are those the engine marks: a game cannot add its own.
