# Test resource safety

> **Status:** Implemented
> **Verified against:** `c0790fec7`
> **Verification:** code, build, tests
> **Summary:** How the test projects keep their native resources bounded: the GPU test host and its window, when the graphics device is created, the categories of the graphics tests, and the watchdog tools that run test groups safely.
> **Code:** `CasaEngine.Tests/UI/Backend/GpuDeviceHost.cs`, `CasaEngine.Tests/UI/Backend/MissingDevice.cs`, `CasaEngine.Tests/UI/Backend/GpuDeviceHostResourceTests.cs`, `CasaEngine.Tests/UI/Backend/GpuDeviceHostWindowTests.cs`, `CasaEngine.Tests/Video/WorldVideoHarness.cs`, `CasaEngine.Tests/Diagnostics/ResourceLogTestFramework.cs`, `CasaEngine.Tests/Diagnostics/TestTempRoot.cs`, `Tools/test-resources/watchdog.ps1`, `Tools/test-resources/run-test-groups.sh`, `Tools/test-resources/check_test_binaries.py`, `Tools/test-resources/summarize-samples.py`

This page is for contributors and AI agents who run or write tests. The decision is [ADR-0390](../decisions/0390-gpu-test-host-owns-no-leaking-window.md); the incident that led to it and its measurements are in the [root cause analysis](../audits/testhost-user-object-exhaustion.md).

## Why it matters

A Windows process may own 10 000 USER objects. A test process that reaches the quota does not only fail: on 2026-12-23 it took the Windows shell down. Before the fix every test process leaked about 1 300 USER objects per second from test discovery on.

## The GPU test host

`GpuDeviceHost` is a singleton of the test assembly. It owns one background thread, and every use of MonoGame by a test goes through `GpuDeviceHost.Instance.Invoke(...)`, which runs the work on that thread.

- **Device creation.** The first `Invoke`, or the first graphics test case that runs, creates a hidden `HeadlessGame`, its SDL window and its device, once per process. Test discovery creates nothing: a process that runs no graphics test never builds the host.
- **No device.** When the device cannot be created, a graphics test is reported skipped, with the cause in its displayed name and the full reason in its skip message (see [A skipped graphics test](#a-skipped-graphics-test)). `GpuFact` and `GpuTheory` are bound to `GpuFactDiscoverer` and `GpuTheoryDiscoverer`; their test cases (`GpuTestCase`, `GpuTheoryTestCase`) probe the device in `RunAsync`. A plain `[Fact]` that calls `Invoke` without a device fails with the same reason.
- **Raw-input joystick driver off.** The host sets `SDL_JOYSTICK_RAWINPUT=0` before SDL starts. With the driver on, Windows queues one input handle per report of each HID game device for the thread that owns the window.
- **Event pump.** After each work item, and every 20 ms while idle, the thread runs MonoGame's queued actions (`Threading.Run`) and `Sdl.PumpEvents`. Both are internal members of MonoGame 3.8.5.1, resolved once by reflection, with an explicit error when one is missing.
- **Exit.** On `ProcessExit` the work queue is closed, the thread disposes the game, and the exit waits for it for two seconds at most.

`GpuDeviceCollection` disables parallelisation: graphics tests share one device and run one at a time.

## A skipped graphics test

By default `dotnet test` prints the name of a skipped test and not its reason, so the test case adds the cause to the displayed name when it runs:

```text
  Skipped CasaEngine.Tests.Application.LoadTimeDiscardGameLoopTests.WithTheDiscard_NoFrameCatchesUp - GPU TEST NOT RUN: no graphics device (no GPU or no display?) [1 ms]
```

| Cause in the name | Meaning |
|---|---|
| `GPU TEST NOT RUN: no graphics device (no GPU or no display?)` | The device could not be created. |
| `GPU TEST NOT RUN: Windows is out of window objects` | The device could not be created while the process owned 90 % of its 10 000 USER objects, or the session 90 % of about 52 428. The session figure was measured on Windows 11; Windows does not document it. |

The skip message, visible with `--logger "console;verbosity=detailed"` or in a `.trx` file, gives the USER objects in use when the creation failed, then the exception. The name is composed by `GpuTestSkip` from `MissingDevice`, both after the failure: discovery reads nothing and lists the plain name. The full name of the test does not change, so filters are not affected.

## Writing a graphics test

Mark the test `[GpuFact]` or `[GpuTheory]`, put its class in `[Collection(GpuDeviceCollection.Name)]`, and touch MonoGame only inside `GpuDeviceHost.Instance.Invoke`. Do not read `GpuDeviceHost.Instance.IsAvailable` or `MissingDevice` from an attribute constructor, a static initialiser or anything else that runs during discovery. Keep one work item short when you can: the window is only pumped between work items.

## Selecting tests

Graphics tests carry two traits, `Category=Graphics` and `Category=NativeWindow`, set by their test case. Both name the same tests today.

```bash
dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.Rendering.&Category!=Graphics"
dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --list-tests --filter "Category=Graphics"
```

The other groups are selected by namespace, the folder of the test under `CasaEngine.Tests/`:

```bash
dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.Physics."
```

| Wanted | Filter |
|---|---|
| Graphics, native window | `Category=Graphics` |
| No window at all | `Category!=Graphics` |
| Editor | `FullyQualifiedName~CasaEngine.Tests.Editor.`, `.EditorServices.`, `.ScreenEditor.`, `.ContentBrowser.` |
| Audio | `FullyQualifiedName~CasaEngine.Tests.Audio.` |
| One system | `FullyQualifiedName~CasaEngine.Tests.<Folder>.` |

## Running groups under the watchdog

`Tools/test-resources/run-test-groups.sh` runs namespace groups one at a time, without parallelisation, while `watchdog.ps1` samples the USER objects, GDI objects and private memory of the `testhost` processes of this working tree every 200 ms and stops one above 2 000 USER objects. The runner stops at the first group whose process was stopped, and retries nothing.

```bash
bash Tools/test-resources/run-test-groups.sh CasaEngine.Tests/CasaEngine.Tests.csproj CasaEngine.Tests "$TEMP/casa-tests" Core Physics
python -I Tools/test-resources/summarize-samples.py "$TEMP/casa-tests/samples.csv"
```

The test project must be built first: the runner passes `--no-build` and compiles nothing. Before it starts anything, `check_test_binaries.py` compares each assembly of the test output folder (the test project and the projects it references) with the sources of its own project: the files MSBuild compiles, linked ones included, the project file and the `Directory.Build.props`, `Directory.Build.targets` and `Directory.Packages.props` files MSBuild imports for it: for each name the nearest one above the project, plus those imported explicitly (`MGUI/Directory.Build.props` imports the root one; `MGUI/Directory.Packages.props` does not, so a change to the root one leaves the MGUI assemblies valid). When an assembly is missing or older than one of them, nothing runs: the runner names the assembly and the newer file, gives the `dotnet build` command and exits with 4. The check takes a few seconds. Two limits: a deleted source file is not seen, nor is a change to a file that is not compiled (shader, content, test data). The tests of the check run with `python -I -B -m unittest discover -s Tools/test-resources -p "test_*.py"` and need only the .NET SDK.

`TEST_CONFIGURATION` selects `Debug` (the default) or `Release`, printed at the start and written to `groups.log`. `TEST_NO_BUILD=0` lets `dotnet test` build and skips the check. `TEST_EXTRA_FILTER` adds a filter term to every group, `TEST_USER_LIMIT` and `TEST_SAMPLE_MS` change the threshold and the sampling period.

Exit code 0 means every group passed, 1 that a group failed or matched no test, 2 that the watchdog stopped a process, 3 that the watchdog itself was not running, in which case no further group is started, 4 that the binaries are missing or stale. A group that matches no test fails on purpose, so that a misspelled name is not read as a success; `Diagnostics` holds the tests of the temporary folder of a run. The output folder holds `samples.csv`, `groups.log` and one `test-<group>.log` per group.

The watchdog only looks at `testhost` processes whose command line contains the `bin` folder of the test project given to the runner, trailing separator included, so a sibling working tree whose path starts with the same text is not matched. It never touches another process.

## Per-test resource log

For a diagnosis, set `CASAENGINE_TEST_RESOURCE_LOG` to a file path: `ResourceLogTestFramework` then writes one CSV line per executed test of `CasaEngine.Tests` with the USER and GDI objects of the process before and after the test. Without the variable nothing is sampled and no file is written.

```bash
CASAENGINE_TEST_RESOURCE_LOG="$(cygpath -w "$TEMP/casa-tests-core.csv")" dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Core." -- xUnit.ParallelizeTestCollections=false xUnit.MaxParallelThreads=1
```

The counters are those of the whole process: a per-test difference only means something when the tests do not run in parallel.

## Temporary files of a run

Each test process of `CasaEngine.Tests` has its own temporary folder, `%TEMP%\casa-test-run\<pid>-<id>` (`TestTempRoot`). A module initializer points `TMP` and `TEMP` at it when the test assembly is loaded, so `Path.GetTempPath()` and every process a test starts write there, and no test has to know about it. The test framework deletes the folder when the assembly has run; the end of the process does it for a run that executed no test. A link inside it is removed, never followed. Before deleting, the framework runs the finalizers, which close the files a test left open. An assembly a test loaded from the folder stays locked until the process ends, so a run of the assembly-loading tests leaves those few DLLs for a later run to remove.

A process that is killed leaves its folder. A later run removes the folders of `casa-test-run` that are more than two days old, are named `<pid>-<6 hex digits>` and whose `<pid>` no process holds (an identifier given again to another process keeps the folder for a later run), and nothing else in `%TEMP%`. Nothing is purged when `casa-test-run` is a link. A purge that cannot run does not fail the tests and is shown by the runner as a warning (`xunit.runner.json` turns the diagnostic messages on for that); a folder that cannot be created does.

The same initializer turns off MSBuild node reuse, the MSBuild server and the shared compiler for the processes the tests start: a build server would outlive the run and keep using a folder that is deleted.

The folder goes whatever the result of the tests, so the files of a failed test are gone with it: to examine them, have the test write them outside the temporary folder.

A test keeps deleting what it creates when it needs to, for instance to start from an empty folder; it does not have to for the machine to stay clean.

## Regression tests

`GpuDeviceHostResourceTests` reads the USER objects of the process around one second with the GPU thread idle, then around one second with a work item keeping it busy, and fails above a growth of 200. The second test fails when the raw-input driver is on, even with the pump. Two limits: on a machine without any HID game device nothing leaks, so these two tests pass whatever the host does; and with the driver off they do not show whether the pump still runs.

`GpuDeviceHostWindowTests` covers the pump and needs no game device. It leaves the host idle, posts 100 messages of its own to the SDL window, then sends one: Windows delivers a sent message only when the receiving thread reads its queue. It fails when the idle host does not answer in ten seconds, or when posted messages stay in the queue.

## Limits

- The fix depends on two internal members of MonoGame 3.8.5.1.
- MonoGame records the first thread that touches its `Threading` helper as its UI thread. Discovery no longer creates the game, so a test that touched `Threading` on another thread before the first graphics test of the process would make device creation fail, and the graphics tests of that process would be skipped. No test does it today: no group reports a skipped test. A skipped graphics test on a machine with a GPU is a defect to report.
- `MGUI.Tests` has its own copy of the host, in the MGUI submodule. Both hosts behave the same; a change to one is made in the other by hand.
- A working tree that does not have this fix still leaks; run its tests under the watchdog only.
- Windows only: the regression tests and the resource log do nothing on another system, and the watchdog is a PowerShell script.
