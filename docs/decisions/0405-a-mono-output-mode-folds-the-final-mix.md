# ADR-0405: A mono output mode folds the final mix

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-audio-mono-output/design.md` (decisions 1 to 6), approved by the author on 2026-12-23

## Context

- A player with one speaker, one earphone or unequal hearing loses part of a stereo sound. The engine had no mono output.
- The software mixer ends with the Master gain, the Master limiter and a hard clip. The MonoGame backend plays each sound through OpenAL and has no final mix of its own.
- `IAudioBusBackend` already has implementations: a new member there would break them.

## Decision

- `AudioService.OutputMode` is an `AudioOutputMode`, `Stereo` or `Mono`, in stereo by default. An enum reads better than a boolean in a settings file and can grow. It is not an effect on the Master bus, which would mix with the effects a project declares in its `.audioMixer`.
- In mono both channels carry `(left + right) / 2`. A centred sound keeps its level and the fold never exceeds the louder channel, so it adds no clipping. Dividing by the square root of two was refused: a centred sound would gain 3 dB.
- The fold runs after the Master gain and before the count of overs, the Master limiter and the output meter, which then see what the player hears. The buses keep their stereo meters.
- A change fades over 10 ms, counted in output frames, so it does not depend on the block size. A settled stereo output is not touched.
- The backend capability is an interface of its own, `IAudioOutputModeBackend`. Without it the value is kept, the output stays in stereo and one throttled line says so, as for the Master limiter.
- `ProjectAudioSettings.Apply` and the end of a play session of the editor give the output back in stereo: the choice made in one game does not stay on the editor. No project key holds the mode, since it belongs to the player.

## Consequences

- Any game can offer the option with one property. Keeping the player's choice between two launches is the job of the user settings.
- Sounds in phase opposition cancel out in mono, as with any fold. A sound on one side only loses 3 dB of total power.
- There is no mono mode per bus and no left/right balance.
