# ADR-0503: A draw error stops a play session and is logged once elsewhere

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-runtime-core-audit-majors` (finding S01-D5)

## Context

`CasaEngineGame.Draw` caught every exception and logged it at each frame. The fail-stop of the editor around `DrawHost` could
therefore never see an error of a script that threw in its draw, and the log was flooded in a game.

## Decision

- `GameplayExecutionPolicy.PropagatesDrawExceptions`, set by `EditorSimulation` and `EditorFullGame` only: the exception leaves
  `Draw` after the render scopes are closed, and the existing catch of the editor stops Play.
- Under the other policies the game goes on, and each error, told apart by type and message, is logged once. The memory of the
  logged errors is bounded to 32 entries.

## Consequences

- A Play that survived a draw error now stops.
- An engine error in the drawing stops Play too.
- A draw that throws with a different message at each frame is logged again for each message, and the memory is emptied when
  full.
- An exception may leave a `SpriteBatch` open, so that the next frame raises another error: it is logged once too.
