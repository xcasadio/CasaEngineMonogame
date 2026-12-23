# ADR-0390: The GPU test host leaks no USER object and creates no window at discovery

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/archive/2026-12-23-fix-testhost-user-object-leak/design.md` (decisions D1, D1 bis, D2, D3, D4, D7), measurements in `docs/audits/testhost-user-object-exhaustion.md`

## Context

- On 2026-12-23 a full run of `CasaEngine.Tests` brought its `testhost.exe` to the 10 000 USER objects a Windows process may own, and the Windows shell went down.
- The attributes `GpuFact` and `GpuTheory` probed the graphics device in their constructor. xunit builds them during discovery, so every test process created the hidden SDL window of the test game, whatever the filter.
- The thread that owns that window never processed its messages. SDL's raw-input joystick driver registers the window for the reports of HID game devices; Windows queues one input handle, a USER object, per report. Measured: about 1 300 USER objects per second, from discovery on.
- Processing the SDL events on that thread bounds the count while the thread is idle, but a work item that keeps the thread busy for a second delays the pump and the count still rises. With `SDL_JOYSTICK_RAWINPUT=0` the count stays at 14 without any pump.
- xunit 2.9.3 reports as failed an exception whose message starts with `$XunitDynamicSkip$`: it has no built-in way to skip a test while it runs.

## Decision

- The GPU test host of `CasaEngine.Tests` and of `MGUI.Tests` sets `SDL_JOYSTICK_RAWINPUT=0` in the environment of the test process before it creates the game. No test reads a physical game device.
- Its thread calls MonoGame's `Sdl.PumpEvents` after each work item and while idle, as a second barrier for the other messages of the window.
- The graphics device is created by the first graphics test that runs, never during discovery. `GpuFact` and `GpuTheory` go through xunit test case discoverers whose test case probes the device when it runs and reports itself skipped, with the reason, when there is none.
- The game is disposed on its thread when the process exits, with a wait bounded to two seconds.
- Every graphics test carries the traits `Category=Graphics` and `Category=NativeWindow`, set by its test case. The other groups of tests are selected by namespace, not by trait (author's decision of 2026-12-23).
- A full run of a test project is made of namespace groups run one at a time under the external watchdog of `Tools/test-resources/`, never as one process and never in two worktrees at once.

## Consequences

- A test process that runs no graphics test owns no window: 1 USER object at most, measured.
- A test that needs a physical game device through SDL's raw-input driver cannot be written in these projects; XInput, DirectInput and HIDAPI are untouched.
- The fix reads two internal members of `MonoGame.Framework` 3.8.5.1 by reflection (`Threading.Run`, already used, and the `Sdl.PumpEvents` field). A MonoGame upgrade that renames them fails with an explicit message.
- The game and the editor are not changed: they run MonoGame's loop, which processes the events of the window.
- The worktrees that do not have this fix still leak; until they have it, their tests run only under the watchdog.
