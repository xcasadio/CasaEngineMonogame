# ADR-0486: A simulation clock apart from TimeScale pauses, steps and slows a game

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-tools-foundation/design.md` (D2, D3, D4, D6), approved by the author on 2026-12-25

## Context

The pause of the editor play mode sets `TimeScale` to 0 and pauses the voices: `World.Update` is still called, so scripts and coroutines keep running. A game writes `TimeScale` for its own menus. The physics keeps an accumulator, and several components submit their image from `Update`.

## Decision

- Each game has a `SimulationClock`. It never writes `TimeScale`, which still applies afterwards. Its speed goes from 0.05 to 1.
- While it never paused nor slowed, the loop receives the very `GameTime` of MonoGame.
- Paused, the world, the scripts, the physics, the interface of the game and the game instance are not updated; the other components are updated with no elapsed time; a world already asked for is loaded.
- A step is one update of `PhysicsEngineSettings.FixedTimeStep` (1/60 s when not positive), rounded up to the tick (166 667 ticks at 60 Hz, one frame of MonoGame, so that no accumulator of 1/60 s falls short), with, at a time scale of 1, exactly one step of the physics.
- A paused game receives no new input: the tools decide what they take, and the input of the last simulated frame is replayed.
- The sound of a paused game is suspended, apart from the pauses the game made itself; a step leaves it suspended, and a slowed game keeps the sound at its normal speed.
- The suspension is not visible to the game: `IsPlaying`, the exclusion groups and `PauseAllExceptBus` treat a voice that only the suspension silences as playing. The tail of a bus effect already sounding decays.
- In a build without the debug tools the clock never pauses nor slows.

## Consequences

- Code placed in an override of `CasaEngineGame.Update` still runs while paused, unless it reads `IsNextFrameHalted` or `IsFrameHalted`.
- A component of a game receives a zero elapsed time while paused.
- Faster than normal is not offered: with one physics step per frame by default, the physics would fall behind the world.
- Rejected: `TimeScale = 0`, which lets scripts run and is confused with the pause menu of the game. Rejected: stopping the whole loop, which would freeze the tools and drop the layers submitted each frame.
