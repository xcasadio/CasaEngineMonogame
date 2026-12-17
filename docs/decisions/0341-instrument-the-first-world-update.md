# ADR-0341: Instrument the first world update

- **Status**: Proposed
- **Date**: 2026-12-17
- **Source**: this chantier: [first-update-delay-tasks.md](../tasks/first-update-delay-tasks.md), the author's request for an engine plan on 2026-12-17 and proposed answers O2–O4.

## Context

A deterministic game's replay harness needs to distinguish wall-clock startup latency from a large elapsed time delivered to the first world update. `GameManager.UpdateWorld` raises `WorldLoaded` before opening the first screen and calls `LoadTimeDiscard.WorldReady` after the screen is opened, before constructing the `FrameTime` for the update. ADR-0082 discards startup time without changing MonoGame's total clock. `World.Update` advances its systems and entities before invoking its gameplay proxy; these paths consume the same scaled delta. ADR-0323 interpolates the drawn state, not the state read during logic updates.

## Decision

- In an explicitly built test variant, expose a process-local, opt-in probe for the first new world started by the runtime. Compile the probe out of regular builds; do not add a public API, serialized setting, editor control or normal per-frame check.
- At the ready boundary, after the optional first screen and immediately before the existing clock reset, allow a measured wall-clock wait. At the `World.Update` boundary, after the reset, independently allow replacing the first update's elapsed time. The wait never implies an override, and observation alone does neither.
- Substitute the world-local scaled and unscaled deltas together, preserving time scale, total clocks, frame index, the MonoGame accumulator and the update order. Observe the natural and delivered delta at U0, U1 and U2 on the same world, with the override consumed only at U0. Do not rearm on a transition or resume.
- Report the monotonic ready timestamp, requested and measured delays, and the update samples through dedicated records in the test process log, separate from gameplay replay traces.

## Consequences

- A harness can test whether the runtime discards an actual startup stall, then challenge the world with a known U0 delta even when the discard works. A long simulated update is not the same experiment as a slow load.
- Every recipient of the world delta, including world-clock interpolation, sees the same stimulus through the existing pipeline. The test deliberately overrides a single delta, not the total clock, draw timing, fixed-step policy or editor loop.
- The probe provides evidence of the stimulus, not a determinism guarantee. A replay harness must keep inputs and its logical horizon fixed and compare its complete traces separately.
