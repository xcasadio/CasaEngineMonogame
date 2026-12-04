# VideoAudioSample

A project with no gameplay DLL that plays a synthetic MDEC clip **with a sound track** from data alone (ADR-0162). It is `VideoSample` with a track: `VideoAudioWorld.world` starts a cutscene through its `startup_cutscene_asset_id` key, and the project's `FirstScreenName` is empty.

## Objective

Show that the picture and the sound of a video stay together, with no code of the game:

1. `Cutscenes/play.cutscene` runs a `PlayVideo` action on `BeepsScreen`, then a `ChangeWorld` action on `VideoAudioWorld.world` itself, so the sample loops.
2. `Screens/beeps.xaml` holds one `<Video SourceName="beeps" IsSkippable="True" />`.
3. `Videos/beeps.mdecvideo` is the clip: 160x112 pixels, 60 frames at 15 frames per second (4 seconds), and a mono 22050 Hz 16 bit wav audio section of 4 seconds. It is generated, no game data is involved. The generator is `CasaEngine.Tests/Video/VideoAudioSampleClip.cs`, and `VideoAudioSampleDataTests` checks that the committed file equals its output byte for byte.

## What to see and hear

Each second starts with a **100 ms beep** and, on the same frames, a **bright flash** of the whole picture (2 frames, about 133 ms). Between flashes the picture is dark with a bar that sweeps from left to right once per second; the tint of the picture changes every second. The beep of second `s` starts at the sample `s * 22050`, the start of frame `s * 15`, so the flash and the beep must be seen and heard together: at the start, in the middle and at the end of the clip, and again after the loop.

The picture follows the played position of the sound, so if the sound is late the picture waits for it; the two never drift apart.

## Controls

The project declares the `ui-input` mapping (`UIInputMapping`).

| Action | Keyboard | Game pad |
|---|---|---|
| Submit: skip the clip, then the sample loops | Z | A |
| Cancel: skip the clip | X | B |

Skipping stops the sound with the clip. Close the window to leave.

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/VideoAudioSample/VideoAudioSample.json
```

## Status of the check

The data and the generator are covered by tests. **The alignment of the beep and the flash was not checked by ear and eye** when this sample was written (no audio device and no display were available to the agent that wrote it): it still needs a manual run.
