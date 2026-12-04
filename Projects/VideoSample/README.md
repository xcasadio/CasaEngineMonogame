# VideoSample

A project with no gameplay DLL that plays a synthetic MDEC clip from data alone (ADR-0128). `VideoWorld.world` starts a cutscene through its `startup_cutscene_asset_id` key. The project's `FirstScreenName` is empty: the only screen comes from the cutscene.

## Objective

Show the whole chain of the video feature with no code of the game:

1. `Cutscenes/play.cutscene` runs a `PlayVideo` action on `ClipScreen`, then a `ChangeWorld` action on `VideoWorld.world` itself, so the sample loops.
2. `Screens/clip.xaml` holds one `<Video SourceName="clip" IsSkippable="True" />`. `PlayVideo` opens the screen, waits until the video has ended or has been skipped, then removes the screen.
3. `Videos/clip.mdecvideo` is the clip: 160x112 pixels, 60 frames at 15 frames per second (4 seconds), with a sound track. It is generated, no game data is involved: moving diagonal luma bars, drifting chroma and a few AC coefficients, and a mono 22 050 Hz sound track of the same 4 seconds: a soft low tone all along, and at the start of each second a louder, decaying burst whose pitch rises (second 1 lowest, second 4 highest), generated like the images. The sound is played on the `Music` bus and the picture follows the samples played (ADR-0264). The generator is `CasaEngine.Tests/Video/VideoSampleClip.cs`, and `VideoSampleDataTests` checks that the committed file equals its output byte for byte.

## Controls

The project declares the `ui-input` mapping (`UIInputMapping`).

| Action | Keyboard | Game pad |
|---|---|---|
| Submit: skip the clip, then the sample loops | Z | A |
| Cancel: skip the clip | X | B |

The mouse is bound to nothing: `ui-input.buttonsMapping` gives each action a keyboard key and a game pad button only, so a click does not skip the clip. Close the window to leave.

## Run

```bash
dotnet run --project CasaEngine.Launcher -- Projects/VideoSample/VideoSample.json
```

## What to listen to

- A soft low tone for the whole clip, and four bursts, one at each second of the clip (the images 0, 15, 30 and 45), each higher than the last. The burst of a second must be heard as the picture of that second appears: the plan aims at one image (67 ms) of tolerance.
- When the clip is skipped, the sound stops with it. When the sample loops, the sound restarts from the first burst with the first picture.
- The sound needs the default software audio backend. With another backend the clip still plays its sound, but the picture follows the clock of the game, not the sound.

## What to look at

- `Cutscenes/play.cutscene`: the `PlayVideo` and `ChangeWorld` actions.
- `Screens/clip.xaml`: the `Video` tag and its `IsSkippable` attribute.
- `AssetInfos.json`: the clip is catalogued with the `mdecvideo` asset type; `SourceName` is its catalogue name.
