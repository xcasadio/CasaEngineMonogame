# ADR-0542: Screen transitions: blocks can shrink in place, and lines can stretch

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: a game that uses the engine needs two departures that ADR-0456 cannot describe; the four additions were agreed with its coordinator on 2026-12-26.

## Context

- `GatherMotion` sends every block to one common point. A block cannot shrink where it is.
- `BlockOrder` has two orders, both by the distance to the centre. A wave that crosses the view column by column cannot be described.
- A picture that stays whole for a while before it breaks up needed a second clock in the game.
- `LineShakeTransition` moves lines sideways; nothing stretches the picture.

## Decision

- `ShrinkMotion` (`Seconds`): a block shrinks to its own centre. Its edges are cut and its picture keeps its scale, as in `GatherMotion`.
- `BlockOrder.AlternatingColumns`: from both sides to the centre, one column upwards and the next one downwards. `BlockTransition.ColumnSpreadSeconds` is the delay of the centre; `StartSpreadSeconds` is the time along one column.
- `BlockTransition.StartDelaySeconds`: how long the whole picture stays before the first departure. It applies to every order and motion.
- `LineStretchTransition` (`Lines`, `StretchSeconds`): a front climbs from the bottom to the top; the row of pixels at the front fills everything under it. It is one draw of a stretched row, so it costs the same at any resolution.
- Values that depend on each other are checked by `ScreenTransitionService.Show`, once per new transition: a record cannot check them while its properties are still being set.

## Consequences

- The new values are zero by default, so the existing transitions draw the same pixels.
- A `GatherMotion` that runs over the length of its transition is still cut at the end, as ADR-0456 says. It is refused only when a `StartDelaySeconds` leaves no room for the departures.
- The stretch goes downwards only. Another direction would be a new property.
