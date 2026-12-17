# ADR-0339: Composite the editor ground grid before mesh transparency

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: [VFX editor plan, T1.6b](../tasks/vfx-editor-tasks.md), author preview feedback of 2026-12-17.

## Context

The 3D grid uses opaque, depth-writing lines. The editor drew them after flushing the renderers, including the shared static and skinned transparent mesh queue. Transparent colour draws test depth but do not write it, so a line behind a translucent surface could overwrite its colour. A nearest-layer depth pass alone hides such a line rather than letting it show through the surface.

## Decision

Draw the editor's 3D grid into the scene after the opaque mesh draws and before the shared mesh transparency queue, using its existing line colours and depth state. Add a `DefaultViewPipeline.FlushRenderers` overload for a draw at that stage rather than splitting the shared queue or moving the grid in front of opaque rendering. The 2D tile grid remains a post-world overlay.

## Consequences

Farther ground lines contribute to the colour under a translucent surface; nearer lines still occlude it. The original `FlushRenderers` signature and renderer order remain available to existing callers. The game pipeline does not supply the additional draw.
