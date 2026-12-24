# ADR-0405: A screen transition is data drawn over the kept image, and the game owns its clock

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: request of the author of 2026-12-24 in the parent repository (`ai-agent/tasks/modern-screen-transitions-tasks.md`): the map transitions of the game need a full-screen transition that the engine does not have, added in a generic form.

## Context

- The engine can keep the last picture (`FrozenFrameService`, ADR-0086) and cover the view with one colour, plain or through a mask (`ScreenEffectService`, ADR-0343).
- It cannot move pieces of the picture, shake its lines, or open the view through a rectangle.
- `ScreenFeedbackService` runs one shader supplied by the game after the interface. A transition made with it would put the drawing code and a compiled shader in each game.

## Decision

- `ScreenTransition` is a record of data. Three kinds: `BlockTransition` (with a `GatherMotion` or a `FallMotion`), `LineShakeTransition` and `WindowTransition`. Lengths are parts of the view and times are seconds, so nothing depends on a resolution or on a frame rate.
- `ScreenTransitionService.Show(transition, elapsedSeconds, seed)` shows one moment. The game pushes the time from its own logic; the engine never advances it. The picture depends only on these three values.
- `ScreenTransitionComponent` draws after the interface and above the frozen frame. A transition made of the kept image is below the veil, which colours it. A window is above the veil: the veil belongs to the view seen through it. The component draws with the `SpriteBatch` of the game, without a new shader, and restores the states of the device.
- The picture comes from `FrozenFrameService`. The game asks for it and releases it, as before.
- A transition does not include a fade: the veil already does it, and the two combine.

## Alternatives

- **One shader per transition**: smaller cost on the GPU, but a block that moves freely is a loop over all blocks in the pixel shader, and each kind needs its own compiled file.
- **More options in `ScreenEffectService`**: its state is one colour and one coverage; pieces of a picture do not fit in it.
- **The engine advances the time**: the transition would run on during a loading or a pause of the logic.

## Consequences

- A new kind of transition is a new record and one drawing method.
- Demo "Screen transition demo", page [screen-transitions.md](../engine/screen-transitions.md), tests on geometry and on pixels of a real device.
