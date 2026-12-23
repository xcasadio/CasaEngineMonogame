# ADR-0348: The display rate changes at run time

- **Status**: Accepted
- **Date**: 2026-12-14
- **Source**: [render-interpolation-tasks.md](../tasks/render-interpolation-tasks.md), task T6.1, decisions D10 and open point P6 settled as (a); the author approved the plan on 2026-12-13. Extends [ADR-0349](0349-logic-steps-are-drawn-interpolated.md).

## Context

With render interpolation (ADR-0349) a game draws smoothly whatever its screen rate, so players expect to choose that rate, as games offer it in their options: a fixed update rate, or as fast as the screen allows, with or without vertical sync, sometimes capped. `CasaEngineGame` let a game change its size, full screen and vertical sync at run time (`DisplaySettings`, `ApplyDisplaySettings`, `DisplaySettingsPersistence`), but the step was read once from the project (`ProjectSettings.IsFixedTimeStep`), its rate was MonoGame's default (`TargetElapsedTime`, 1/60 s), and a variable step had no cap.

Read in MonoGame 3.8.5.1 (`Game.Tick`, `Game.TargetElapsedTime`): a fixed step waits for its next step by `Thread.Sleep(1)` while 2 ms or more remain, then spins; `TargetElapsedTime` must be above zero and not above `MaxElapsedTime` (500 ms by default), else it throws. A variable step never waits.

## Decision

- **A rate in the display settings.** `DisplayRateSettings` (readonly struct): `IsFixedTimeStep`, `FixedStepsPerSecond` (default 60, the step a game has today), `MaxFramesPerSecond` (0 for none, used with a variable step only). The values are validated: finite, above zero (the cap may be 0), with a step or frame of at least one tick. `FixedStep` is the rate rounded to the tick (166 667 ticks at 60 per second, MonoGame's default).
- **Optional in `DisplaySettings`.** `DisplaySettings.Rate` is a `DisplayRateSettings?`. The existing four-value constructor leaves it null, and applying such settings leaves the rate of the game as it is: callers that only resize keep their behaviour. `GetDisplaySettings` always fills it with the rate last applied, as it was given (not rebuilt from `TargetElapsedTime`, which would read 60 back as 59.99988, and with the cap kept while a fixed step does not use it); before any, with the project's. `WithRate` and `WithVSync` give modified copies.
- **Applied at once.** `ApplyDisplaySettings` with a rate sets `IsFixedTimeStep`, `TargetElapsedTime` and the cap, without a restart and without resetting the graphics device (an internal `DisplayRateController` does it on the game loop, so that it is tested on a fake loop). A fixed step, or a frame of the cap, longer than `MaxElapsedTime` is refused (`ArgumentOutOfRangeException`) before anything changes: MonoGame refuses such a step, and clamps a longer frame, so the game time would run slow. It returns true when the device settings or the rate changed. A project rate, or a rate in a display settings file, that the loop cannot run is reported and replaced: by the default rate for the project, by the current rate for the file. With external view management (the editor) the rate is stored, not applied.
- **The cap (P6 (a)).** `FrameRateLimiter` waits after each presented frame (`CasaEngineGame.EndDraw`, after the presentation and its measure) until the deadline of the next one, as the fixed step of the game does: a sleep of 1 ms while 2 ms or more remain, then `Thread.Yield`. Deadlines follow one another by one frame, so a wait that ends late is made up by the next frame and the average rate is the cap; a frame late by more than a whole frame starts the count again from now. It allocates nothing.
- **Persisted like the vertical sync.** `ProjectSettings.FixedStepsPerSecond` and `MaxFramesPerSecond` join `IsFixedTimeStep`; written to the project file only when they differ from the default, read back as the default when absent (never the previous project's value). `DisplaySettingsPersistence` writes the three rate fields when the settings have a rate; a file without them loads with the rate of the fallback, and each missing field comes from it.

## Consequences

- A game's options screen can offer a fixed rate, a variable rate with or without vertical sync, and a cap, changed while it runs; `RenderInterpolationDemo` cycles through them with M.
- Projects and display files written before keep their bytes and their behaviour.
- The cap sleeps with the timer of the system: when a sleep lasts longer than the frame, the wait ends late and the next frame makes it up; the average holds, a single frame may not.
- With a fixed step and vertical sync both on, the game draws at the screen rate and catches up its steps, as before.
