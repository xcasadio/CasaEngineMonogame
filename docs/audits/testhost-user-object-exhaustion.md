# Test host USER object exhaustion — root cause analysis

Date: 2026-12-23. Code analysed: `origin/main` `eb07889f0`, MGUI submodule `15a00ef0`.
OpenSpec change: `openspec/changes/fix-testhost-user-object-leak/`.

## 1. Incident

On 2026-12-23 a full `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`, run in another worktree, brought its
`testhost.exe` to 10 000 USER objects, the per-process quota of Windows (15 GDI objects, 1 149 MB of memory).
The Windows shell then failed (`Win32Exception 1158`, `ERROR_NO_MORE_USER_HANDLES`; Explorer, the start menu and the
text input host crashed) and the computer had to be restarted. The same run reported 171 MonoGame graphics
initialisation failures (`NoSuitableGraphicsDeviceException`, `NullReferenceException` in `GL.LoadExtensions`).

## 2. Established facts

1. **Every test process creates a native window at discovery.** The constructors of `GpuFactAttribute` and
   `GpuTheoryAttribute` read `GpuDeviceHost.Instance.IsAvailable`
   (`CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs:210-219`, `MGUI/MGUI.Tests/Integration/GpuDeviceHost.cs:157-185`).
   xunit builds these attributes while it discovers the tests, so the probe runs in every test process, whatever the
   filter. The probe creates a `HeadlessGame` and calls `RunOneFrame()`, which creates the SDL window and the device.
2. **The thread that owns the window never processes its messages.** In `CasaEngine.Tests` the loop of the GPU test
   thread waits for work and then runs only MonoGame's `Threading.Run()` (`GpuDeviceHost.cs:171-196`). In
   `MGUI.Tests` the loop blocks on `GetConsumingEnumerable()` (`GpuDeviceHost.cs:146-152`).
3. **USER objects grow linearly from the creation of the window**, about 1 300 per second, while GDI objects stay
   at 13 to 15. The quota is reached in about eight seconds.
4. **The process owns five windows only**, all on the GPU test thread: `SDL_app`, `IME`,
   `SDLHelperWindowInputCatcher`, `SDL_HIDAPI_DEVICE_DETECTION` and `Message` (enumerated between 623 and 973 USER
   objects). The growth is therefore not a growth of the number of windows.
5. **Pumping the SDL events of that thread stops the growth** (section 4).
6. **The game is never disposed**: nothing calls `Dispose` on the `HeadlessGame`.

Ruled out by reading the code: `Win32WindowInputSource` (`SetWindowsHookEx`, no caller), `CursorLoader` (registration
commented out), the WinForms clipboard and dialogs of `CasaEngine.Editor` (not reached by the tests), the STA thread
of `MGUI.Core/UI/Text/StringClipboard.cs` (not reached at discovery).

## 3. Measurements before the fix

One namespace group at a time, no parallelisation, external watchdog at 2 000 USER objects sampling every 200 ms.

| Project | Filter | Tests | USER objects (max) | End |
|---|---|---|---|---|
| CasaEngine.Tests | matches no test | 0 | 878 in 1.5 s | normal |
| CasaEngine.Tests | `Core` | 23 | 956 | normal |
| CasaEngine.Tests | `Input` | 180 | 1 082 | normal |
| CasaEngine.Tests | `Physics` | 216 started | 2 213 | killed by the watchdog |
| MGUI.Tests | matches no test | 0 | 177 in 0.4 s | normal |
| MGUI.Tests | `Integration` | 36 | 2 052 in 2 s | killed by the watchdog |

Rerun with the tools of `Tools/test-resources/` on the same code: 824 (CasaEngine.Tests, no test), 972
(`Core`), 195 (MGUI.Tests, no test).

## 4. Proof experiment

Local change, not committed: the GPU test thread of `CasaEngine.Tests` calls MonoGame's `Sdl.PumpEvents` on every
turn of its loop. Same protocol as section 3.

| Filter | Tests | USER objects (max) | End |
|---|---|---|---|
| matches no test | 0 | 39 | normal |
| `Core` | 23 | 113 | normal |
| `Physics` | 733 passed | 36 | normal |
| `Rendering` | 2 163 passed, 17 s | 303, no growth | normal |
| `Video` | 372 passed | 169 | normal |

The pump alone is not enough. With the pump committed, the `UI` group was stopped by the watchdog at 2 245 USER
objects after 198 tests: the curve is flat while the thread pumps and rises at the usual rate during each work item
that keeps the GPU test thread busy for more than a second.

## 4b. Source of the messages

Same code, pump disabled, environment variable `SDL_JOYSTICK_RAWINPUT=0`: 14 USER objects, flat, for `Core` (23 tests)
and `Physics` (733 tests). With `SDL_JOYSTICK_HIDAPI=0` instead: no change, 2 128 and killed. The source is
therefore SDL's raw-input joystick driver: it registers the window for the raw input of HID game devices, and Windows
queues one input handle, a USER object, per device report for the thread that owns the window. The rate depends on
the devices plugged into the machine.

## 5. Affected tests

No test in particular: the leak starts at discovery and depends only on how long the process lives. Any run of
`CasaEngine.Tests` or `MGUI.Tests` that lasts more than about eight seconds is affected, including a filtered run
without any graphics test. Tests fail or crash only as a consequence, once the quota is reached.

## 6. Not established

- Which device of this machine sends the reports, and whether a machine without any HID game device leaks at all.
- Any link with the 171 graphics initialisation failures.
- Whether `PumpEvents` alone lets SDL's internal event queue grow; the final validation of the change records the
  memory of the process.

## 7. Measurements after the fix

Fix of `CasaEngine.Tests`: the GPU test host sets `SDL_JOYSTICK_RAWINPUT=0` before it creates the game, and its
thread pumps the SDL events after each work item and while idle.

| Filter | Tests | USER objects (max) before | after |
|---|---|---|---|
| matches no test | 0 | 878 | 14 |
| `Core` | 23 | 956 | 14 |
| `Physics` | 733 | 2 213, killed | 14 |
| `Rendering` | 2 163, 20 s | not measured | 14 |
| `Video` | 372 | not measured | 18 |
| `UI` | 809, 43 s | not measured | 18 |

Since the device is created by the first graphics test instead of test discovery, a process that runs no graphics
test owns no window: 1 USER object and 0 GDI object at most for the filter that matches no test and for `Core`.

Regression tests: `CasaEngine.Tests/UI/Backend/GpuDeviceHostResourceTests.cs`. Negative controls: with both barriers
off the watchdog stops the process; with the driver on and the pump active, the busy-thread test fails (27 to 1 263
USER objects in one second).
