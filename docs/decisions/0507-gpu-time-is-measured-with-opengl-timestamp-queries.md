# ADR-0507: The GPU time of a render pass is measured with OpenGL timestamp queries

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-measurements/design.md`, D6, and the trial of task 5.1

## Context

MonoGame gives no measure of the time of the graphics card. D6 asked for a trial outside the repository, kept only if the functions load through `SDL_GL_GetProcAddress`, the results arrive two to three frames later without waiting, no OpenGL error is raised, the passes stay under the time of the frame and a pass made heavier costs more.

The trial, on 2026-12-25, was a program of its own with `MonoGame.Framework.DesktopGL` 3.8.5.1, on an AMD Radeon RX 9060 XT (OpenGL 4.6.0 compatibility profile 2026.11.23), 1280x720, vertical synchronisation off. Each frame wrote a timestamp before and after two passes of full screen quads, and read the results of a ring of eight frames only once all were available. After 60 frames of warm-up, 240 frames were measured with a second pass of 100 quads, then 240 with 400.

- `glGenQueries`, `glQueryCounter`, `glGetQueryObjectuiv` and `glGetQueryObjectui64v` loaded.
- The 476 results read all arrived 3 frames later; no frame lacked a free slot; no OpenGL error.
- Light: passes of 0.198 and 1.260 ms in a frame of 1.573 ms. Heavy: 0.197 and 7.110 ms in a frame of 7.537 ms.

## Decision

The trial succeeds: the GPU time of the render passes is measured with `glQueryCounter` timestamps, the functions loaded through `SDL_GL_GetProcAddress`, and a result is read only when `GL_QUERY_RESULT_AVAILABLE` says it is ready. It is implemented by task 5.2 of the plan, after the tools on screen.

## Consequences

- The value shown is about three frames old.
- A card or driver without these functions has to make the tool unavailable with its reason.
- Verified on one card and one driver: by the trial, then by `GpuFrameTimerGpuTests` and a run of the editor once task 5.2 was done.
