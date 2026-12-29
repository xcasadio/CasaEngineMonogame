# ADR-0512: A recompiled project effect is drawn without a restart

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: open question D6 of the materials and shaders review, answered by the author on 2026-12-25
- **See also**: ADR-0297 (project effect cache, D6 and D6b), ADR-0037 (shared asset replacement), ADR-0036 (counted holds)

## Context

ADR-0297 D6 replaces the shared instance of a project effect with `AssetContentManager.Replace<Effect>` after a good
compilation, so the next `Acquire` gets the new effect, and a handle already held keeps the old one (ADR-0037). The
`ShaderManager` of the mesh renderers acquires an effect once and keeps its `ShaderWrapper`, and no production code
invalidates it: a `.fx` edited while the editor was open was compiled and reported as replaced, but the materials that
name it were drawn with the old code until the editor restarted.

## Decision

- `AssetContentManager` counts its `Replace` calls (internal). `ShaderManager` compares the count before it serves a
  wrapper, and `ShaderVariantLibrary.Get` asks it to do so, since a resolved wrapper does not go through the manager again.
- When the count moved, the manager acquires the new instance of each effect it holds whose instance changed, puts it in
  the same `ShaderWrapper`, and gives the previous hold back. Nothing is disposed there.
- The rule of ADR-0037 is unchanged for every other holder: a handle keeps the instance it was given.

## Consequences

- A material that names a project effect draws the new code from the next frame, in editing and in Play.
- While nothing is replaced the cost of a draw is one integer comparison, without allocation. After a replacement of any
  asset, the manager looks up each effect it holds once.
- Code that holds a project effect by itself keeps the old one until it acquires it again: a full-screen pass started
  with `ScreenFeedback.Start`, and a game that calls `Acquire<Effect>` itself.
- Each recompilation leaves the previous `Effect` out of the cache without disposing it, as before.
- Built-in shaders do not go through this path: their reload is `TryReloadBuiltInShader`.
