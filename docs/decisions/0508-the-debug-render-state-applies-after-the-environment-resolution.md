# ADR-0508: The debug render state of a view applies after the environment resolution

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: `openspec/changes/add-debug-render-views/design.md` (D1, D2)

## Context

The debug tools must cut effects of the picture (shadows, bloom, ambient occlusion, fog, anti-aliasing, tonemapping) and offset
the exposure, without writing the world, its environment, a material or a file, and must draw the first picture again once taken
back. The environment of a view is resolved once and cached (`ResolvedEnvironmentSettings`, a structure), and a game or the
editor may already use `RenderView.EnvironmentOverride`.

## Decision

- A view holds an internal `RenderDebugState`, null while nothing is changed; a game without the debug tools has a constant
  null. One state per game is shared by its views.
- The cuts apply to a copy of the resolved environment, after the cache. Two decisions taken before the resolution are tested
  apart: the shadow pass (drawn with disabled shadow settings) and the colour pipeline (legacy when tonemapping is cut).
- The exposure is an offset in stops added to the exposure of the world.

## Consequences

- The world keeps animating its environment under the tools, and saving it writes its own settings.
- Cutting the tonemapping also cuts the effects that only exist in the linear HDR pipeline (bloom, ambient occlusion, FXAA).
- An effect the tools can cut is one a view already uses; the tools never add one.
- A copy of the world environment given through `EnvironmentOverride` was set aside: it would have to be copied again at every
  change of a setting, and the field may already be used.
