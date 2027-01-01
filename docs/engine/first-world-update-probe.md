# First world update probe (ADR-0368)

> **Status:** Implemented
> **Verified against:** `4452e8c8a`
> **Verification:** manual check missing
> **Summary:** An opt-in test build observes the first runtime world's readiness and first three updates, with independent wall-clock and first-update delta stimuli.
> **Code:** `CasaEngine/Framework/Application/FirstWorldUpdateProbe.cs`, `GameManager.cs`, `CasaEngineGame.cs`, `LoadTimeDiscard.cs`, `Directory.Build.props`

## Build and configuration

The probe is compiled out of the usual build. From the repository root in PowerShell, build a normal Launcher and an isolated instrumented Launcher:

```powershell
dotnet build CasaEngine.MonoGame.sln
dotnet build CasaEngine.Launcher\CasaEngine.Launcher.csproj -p:FirstWorldUpdateProbe=true --artifacts-path artifacts\first-world-update
```

Only the instrumented build reads these process environment variables, once before the first runtime world starts:

| Variable | Meaning |
|---|---|
| `CASAENGINE_FIRST_WORLD_UPDATE` | Set to `1` to enable the probe. With all three variables absent, it does nothing. |
| `CASAENGINE_FIRST_WORLD_WALL_MS` | Optional integer from 0 to 2000 milliseconds: monotone-measured wait immediately before the ready reset. |
| `CASAENGINE_FIRST_WORLD_U0_MS` | Optional integer from 0 to 500 milliseconds: unscaled delta delivered to the first world update. |

An absent value is distinct from explicit `0`. Negative, malformed or out-of-range values, a delay without activation, or activation outside the runtime-owned loop fail before the experiment. Observation alone has neither wait nor substitution. A wall wait does not imply a synthetic delta.

## Reproduce the Launcher smoke

The Launcher writes its log in the user's folder and replaces it on each launch; `CASAENGINE_LOG_FILE` gives each run its own file. The following Windows PowerShell example creates two sample copies outside the repository. Run it from the repository root; choose a fresh path for `$out`.

```powershell
$repo = (Get-Location).Path
$out = Join-Path $env:TEMP 'first-world-update-smoke'
New-Item -ItemType Directory -Path $out -ErrorAction Stop | Out-Null
Copy-Item Projects\PixelUiSample (Join-Path $out 'sample-variable') -Recurse
Copy-Item Projects\PixelUiSample (Join-Path $out 'sample-fixed') -Recurse
$fixed = Join-Path $out 'sample-fixed\PixelUiSample.json'
$settings = Get-Content $fixed -Raw | ConvertFrom-Json
$settings.IsFixedTimeStep = $true
$settings | ConvertTo-Json -Depth 10 | Set-Content $fixed -Encoding utf8
```

For each mode (`variable`, `fixed`), execute the following block in the same PowerShell session for each case (`normal`, `observe`, `wall0`, `wall500`, `delta0`, `delta250`, `delta500`), selecting `$mode` and `$case` each time. Each launch is a fresh process. Do not reuse a case directory. Close each Launcher window before starting the next.

```powershell
$mode = 'variable'
$case = 'wall500'
$run = Join-Path $out "$mode-$case"
New-Item -ItemType Directory -Path $run -ErrorAction Stop | Out-Null
Remove-Item Env:CASAENGINE_FIRST_WORLD_UPDATE,Env:CASAENGINE_FIRST_WORLD_WALL_MS,Env:CASAENGINE_FIRST_WORLD_U0_MS -ErrorAction SilentlyContinue
$exe = Join-Path $repo 'CasaEngine.Launcher\bin\Debug\net9.0-windows\CasaEngine.Launcher.exe'
if ($case -ne 'normal') {
    $exe = Join-Path $repo 'artifacts\first-world-update\bin\CasaEngine.Launcher\debug\CasaEngine.Launcher.exe'
    $env:CASAENGINE_FIRST_WORLD_UPDATE = '1'
    switch ($case) {
        'wall0'    { $env:CASAENGINE_FIRST_WORLD_WALL_MS = '0' }
        'wall500'  { $env:CASAENGINE_FIRST_WORLD_WALL_MS = '500' }
        'delta0'   { $env:CASAENGINE_FIRST_WORLD_U0_MS = '0' }
        'delta250' { $env:CASAENGINE_FIRST_WORLD_U0_MS = '250' }
        'delta500' { $env:CASAENGINE_FIRST_WORLD_U0_MS = '500' }
    }
}
$project = Join-Path $out "sample-$mode\PixelUiSample.json"
$env:CASAENGINE_LOG_FILE = Join-Path $run 'log.txt'
Start-Process -FilePath $exe -ArgumentList "`"$project`"" -WorkingDirectory $run -Wait
Select-String -Path (Join-Path $run 'log.txt') -Pattern 'first-world-update'
```

Retain the separate logs and requested/observed values outside the repository. In the normal build check the entrance fade. For a transition check, run a synthetic case, wait for the title and select `START`; verify the subsequent world loads and the probe does not rearm. The sample's records stop after two presentations, so their absence on the next world alone does not measure that world's delta; the replacement test in `CasaEngine.Tests/Application/FirstWorldUpdateProbeTests.cs` checks its delivered delta.

## Records and comparisons

Records are logged at info level with prefix `first-world-update`, invariant-culture numbers, a `world_id` and a JSON-quoted `world` name. The same world is selected once, on its first successful new runtime load; the probe does not rearm on a transition or resume.

| Event | Fields |
|---|---|
| `ready` | Monotonic `timestamp`, `frequency` in ticks per second; requested `wall_ms`, measured `waited_ms`, requested `u0_ms`. An absent request is `none`. |
| `WorldReady` | Reset `timestamp`, current `GameTime.ElapsedGameTime` immediately `before_ms` and `after_ms`. |
| `U0`, `U1`, `U2` | `frame`, completed `presentations`, requests and measured wait, scaled and unscaled `natural_s` and `delivered_s`, and `scale`. Deltas are seconds. |
| `UpdateStarting` | Reset `timestamp`, monotonic `after_ready_ms`, current elapsed time `before_ms` and `after_ms`. |
| `presented` | `timestamp`, cumulative `presentations`, `loop_updates` since the previous presentation. U0 is excluded from that count. |

With the normal discard enabled the expected order is `ready`, `WorldReady`, U0, `UpdateStarting`, U1, presentation 1, U2, presentation 2. U0 has zero presentations and a natural zero delta: it is an order witness, **not** proof that a delay was discarded. In both clock modes U1 is also zero before the first presentation, and each of the first two presentations has one loop update. U2 follows one presentation: one 1/60 s target step in fixed mode, or less than 250 ms on a stable host in variable mode. Compare the 0 and 500 ms wall passes, require at least 500 ms measured wait for the latter and no substitution in either. Repeat a nonconclusive measurement on a loaded host; do not relax the threshold.

For the three synthetic passes, with scale 1, U0 must receive exactly 0, 0.25 or 0.5 seconds respectively; U1 and U2 retain their natural deltas. Check both scaled and unscaled fields and the presentation counts. A later transition must not receive another injection. The sample has no gameplay DLL: it tests the wiring, not a game's determinism.

## Scope and limits

Only the `FrameTime` passed to `World.Update` is changed; its total clocks, frame index and time scale are retained, and the scaled delta is the requested delta multiplied by that scale. `PreviewUpdate`, view and window UI, `UpdateWorldUI`, MonoGame `GameComponent` updates and drawing retain their natural `GameTime`. The MonoGame accumulator is not modified by the synthetic delta.

World systems still enforce their own limits: 500 ms at a 1/60 s character motion step exceeds the default `CharacterMotionSystem.MaxStepsPerFrame` of four, and the remaining accumulated time is dropped. A game replay must separately compare complete, nonempty logic and event traces byte for byte to the same end marker and horizon, including all intermediate control steps and identical later inputs; record steps, poses and camera separately. A delivered stimulus, matching step count or sample fade does not prove deterministic gameplay.
