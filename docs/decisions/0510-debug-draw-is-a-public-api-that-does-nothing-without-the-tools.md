# ADR-0510: Debug draw is a public API that does nothing without the tools

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-game-inspection/design.md` (D3)

## Context

A game script needs to draw lines, shapes and texts in the world to show what it does. Scripts are compiled outside the repository, without the `CASAENGINE_DEBUG_TOOLS` symbol, and the same compiled script runs in a published game.

## Decision

- `CasaEngineGame.DebugDraw` is a public type present in every build. Its calls do nothing, and allocate nothing, while the debug tools are off or left out of the build; `IsActive` lets a script avoid building a text.
- The store of the drawings is internal to the debug tools and removed from a publication.
- A drawing lives for its frame of the game, or for a number of seconds of game time, in every view of the game. Its category has a switch, `draw.script.<category>`, scoped to the session.
- A change of the current world forgets the drawings, whatever their time left; their categories and switches stay.
- 64 categories at most, `other` not counted: the ones beyond, and the names that cannot be one, go to `other`, with a warning. Turning the tools off and the end of a session remove the switches.

*Rejected*: `[Conditional]` calls, as for the measured steps: the calls of a script compiled outside the repository would always disappear.

## Consequences

- A script compiled once works with and without the tools.
- The arguments of a call are still evaluated in a published game: a script that formats a text must test `IsActive`.
- The store holds 4096 drawings; the ones beyond are counted in `draw.lost_shapes`.
