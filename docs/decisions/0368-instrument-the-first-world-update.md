# ADR-0368: Instrument the first world update

- **Status**: Accepted
- **Date**: 2026-12-17
- **Source**: this chantier: [first-update-delay-tasks.md](../tasks/first-update-delay-tasks.md), the author's request for an engine plan on 2026-12-17 and proposed answers O2–O4.

## Context

A deterministic game's replay harness needs to distinguish wall-clock startup latency from a large elapsed time delivered to the first world update. `GameManager.UpdateWorld` raises `WorldLoaded` before opening the first screen and calls `LoadTimeDiscard.WorldReady` after the screen is opened, before constructing the `FrameTime` for the update. Under ADR-0082 the first world reaches U0 in MonoGame's pre-loop update, so zero elapsed time there does not prove that the load time was discarded. `UpdateStarting` resets elapsed time at the first loop iteration, before U1 and before the first presentation. `World.Update` advances its systems and entities before invoking its gameplay proxy; these paths consume the same scaled delta. ADR-0350 interpolates the drawn state, not the state read during logic updates.

## Decision

- In an explicitly built test variant, expose a process-local, opt-in probe for the first new world started by the runtime. Compile the probe out of regular builds; do not add a public API, serialized setting, editor control or normal per-frame check.
- At the ready boundary, after the optional first screen and immediately before the existing clock reset, allow a measured wall-clock wait. At the `World.Update` boundary, after the reset, independently allow replacing the first update's elapsed time. The wait never implies an override, and observation alone does neither.
- Substitute the world-local scaled and unscaled deltas together, preserving time scale, total clocks, frame index, the MonoGame accumulator and the update order. Observe the natural and delivered delta at U0, U1 and U2 on the same world, with the override consumed only at U0. Do not rearm on a transition or resume.
- Report the monotonic ready timestamp, requested and measured delays, reset order, and the number of completed presentations at each update sample through dedicated records in the test process log, separate from gameplay replay traces. Use U1 and U2 to distinguish discarded startup time from catch-up. Test the real `Game.Run` startup with both resets active and with only the `WorldReady` reset omitted, only the `UpdateStarting` reset omitted, and both omitted. Expect the 500 ms pre-ready wait to affect U1 only when neither reset discards it. With only `UpdateStarting` omitted, compare the measured time after `WorldReady` against the 0 ms pass without a fixed threshold.

## Consequences

- A harness can test whether the runtime discards an actual startup stall, then challenge the world with a known U0 delta even when the discard works. A long simulated update is not the same experiment as a slow load.
- The override applies only to `World.Update`, including world-clock interpolation, systems, entity components and the gameplay proxy. `PreviewUpdate`, view and window UI, `UpdateWorldUI`, MonoGame `GameComponent` updates and drawing retain their natural `GameTime` under the normal discard policy. A time-driven UI therefore does not receive the forced delta. Total clocks and the editor loop do not change.
- World systems still apply their own fixed-step rules. For example, 500 ms at a 1/60 s character motion step exceeds the default `CharacterMotionSystem.MaxStepsPerFrame` of four, so `CharacterMotionSystem` runs at most four steps and drops the remainder. The probe does not raise the cap or replay skipped steps.
- The probe provides evidence of the stimulus, not a determinism guarantee. A replay harness must keep inputs and its logical horizon fixed and compare its complete traces separately.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **The `Game.Run` trials were made outside the repository.** The repository holds the probe (compiled with `FirstWorldUpdateProbe=true`) and `LoadTimeDiscardGameLoopTests`, which calls `Game.Tick` by hand with both resets or with neither. The startup trials through `Game.Run`, with one reset omitted at a time, were run with a separate harness, recorded in `docs/tasks/first-update-delay-tasks.md`; no test of the repository replays them.
- **The forced delta also reaches the game instance.** The substituted frame time is kept in `GameManager.LastFrameTime`, which `CasaEngineGame` passes to `GameInstance.OnUpdate`.
