# ADR-0511: One rule for the properties that can be inspected

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-game-inspection/design.md` (D4, D5)

## Context

The editor and its remote commands decide which component properties a user may read and change (ADR-0092). The entity inspector of a running game and the remote access of a game run alone need the same answer, and the editor assembly is not part of a game.

## Decision

- The rule lives in the engine (`DebugTools/Internal/InspectableProperties`), with the reflected descriptors of unloadable types. The editor reads it through `CasaEngine.EditorServices`; its rule is unchanged.
- A value changed in a running game is never saved: it is not written to the edited world, a file or the history of the editor.

## Consequences

- One rule for the editor, the running game and the remote access.
- The rule is left out of a published game with the other debug tools.
