# ADR-0498: Remove the unused DrawDirectly of the sprite renderer

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-content-runtime-audit-majors` (S15-D4, design.md)

## Context

`SpriteRendererComponent.DrawDirectly` drew one texture over the screen. It left the depth-stencil, rasterizer and blend states changed, allocated two arrays per call, and had no caller outside its own test. A read-only search of all branches of the five game projects of the author found no call.

## Decision

The method is removed with its test. There is no `[Obsolete]` stage.

## Consequences

- A project that called it no longer compiles. A full-screen texture is drawn through the sprite queue or a `SpriteBatch`.
- The neutral alpha window of ADR-0051 stays tested on the other drawing paths. ADR-0051 and ADR-0068 keep their mentions of the method: they record what was decided then.
