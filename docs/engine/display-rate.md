# Display rate (ADR-0349)

> **Status:** Implemented
> **Verified against:** `17034bc61`
> **Verification:** manual check missing
> **Summary:** `DisplayRateSettings` sets how often the game updates and draws: a fixed step at a rate, or a variable step with an optional frame rate cap, applied at run time by `CasaEngineGame.ApplyDisplaySettings` and persisted with the display settings and the project.
> **Code:** `CasaEngine/Framework/Application/DisplayRateSettings.cs`, `DisplayRateController.cs`, `DisplaySettings.cs`, `DisplaySettingsPersistence.cs`, `FrameRateLimiter.cs`, `CasaEngineGame.cs` (`GetDisplaySettings`, `ApplyDisplaySettings`, `EndDraw`), `CasaEngine/Framework/Configuration/Project/ProjectSettings.cs`

## Settings

| Field | Meaning | Default |
|---|---|---|
| `IsFixedTimeStep` | One update per fixed step; false: one update per frame. | the project's `IsFixedTimeStep` |
| `FixedStepsPerSecond` | Updates per second with a fixed step (`TargetElapsedTime`, rounded to the tick). | 60 |
| `MaxFramesPerSecond` | Highest frame rate with a variable step; 0 for none. | 0 |

A fixed step, or a frame of the cap, longer than the game's `MaxElapsedTime` (500 ms by default) is refused by `ApplyDisplaySettings`, before anything changes: below 2 per second. In a project file it is reported and replaced by the default rate; in a display settings file, by the current rate.

## Changing the rate

```csharp
var current = game.GetDisplaySettings();
var rate = new DisplayRateSettings(isFixedTimeStep: false, fixedStepsPerSecond: 60, maxFramesPerSecond: 75);
game.ApplyDisplaySettings(current.WithVSync(false).WithRate(rate));
```

- `GetDisplaySettings().Rate` always holds the current rate, as it was applied (the cap included while a fixed step does not use it); applying it again reports no change. Settings built with the four-value constructor have no rate: applying them changes the size, full screen and vertical sync only.
- The change is immediate and does not reset the graphics device. With `persistToProjectSettings` (the default) the rate is also stored in the project settings.
- With a variable step and a cap, the game waits after each presented frame for the next deadline: sleeps of 1 ms while 2 ms or more remain, then yields, as MonoGame's fixed step does. The average rate is the cap; a single frame may end late when the system timer sleeps longer.
- Logic that runs at its own steps and is drawn interpolated (ADR-0350, [render-interpolation.md](render-interpolation.md)) stays smooth in every mode.

## Files

- Project file: `FixedStepsPerSecond` and `MaxFramesPerSecond`, written only when not the default; absent, the default (never the previous project's value).
- Display settings file (`SaveDisplaySettings`, `LoadDisplaySettings`): `IsFixedTimeStep`, `FixedStepsPerSecond`, `MaxFramesPerSecond` when the settings have a rate; a missing field comes from the fallback settings. An invalid value makes the whole file fall back, with the exception logged.

## Limits

- In the editor (external view management) the rate is stored, not applied.
- The cap relies on `Thread.Sleep`; its accuracy is the system timer's.
