# Sound and mixer

> **Status:** Implemented
> **Verified against:** `60a9022ff`
> **Verification:** code, build, demo, manual check missing
> **Summary:** Run the Audio demo from a temporary copy of the demo output, play sound effects, a loop and streamed music with fades, move the Master, Sfx and Music buses, switch the bus effects on and off, and start the spatial loop. Each step says what the on-screen text shows; what you hear is written as not verified.
> **Code:** `CasaEngine.Demos/Demos/AudioDemo.cs`, `AudioDemo.Hud.cs`, `AudioDemo.Stress.cs`, `AudioHudText.cs`; `CasaEngine.Demos/Content/demos-input.buttonsMapping`; `CasaEngine/Framework/Audio/AudioService.cs`, `Mixing/AudioMixer.cs`, `Mixing/AudioBus.cs`

Not verified for lack of listening: no agent can hear, so every sentence below that says what you should hear is an expectation taken from the demo's own comments, not an observation. The on-screen text was read on each replay.

## Final objective

You have run the Audio demo, played a one-shot, a loop and music, changed the volume and the mute of the Master and Sfx buses, turned the reverb, the low-pass and the ducking on, started the orbiting spatial loop, and you can read each result in the demo's text panel.

## Difficulty

Beginner. About 15 minutes; the replay of the steps took about 40 seconds of play time in two runs.

## Prerequisites

- The demo executable already built: `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` (build the solution `CasaEngine.MonoGame.sln` with `dotnet build` if it is missing).
- A working audio output device. The first line of the demo says "Audio device: available" or "Audio device: NOT available (everything is silent)".
- Headphones help for the spatial steps.
- Reading: [audio.md](../engine/audio.md) for the vocabulary (bus, voice, music track).

## Starting project or scene

The tutorial uses the demo `Audio demo` of `CasaEngine.Demos`, no project of `Projects/`. **A demo is started from a copy of its output folder, with that folder as the current directory**: `DemosGame` reads `Content/DemosGame.json` from the current directory (`DemosGame` constructor).

```text
mkdir <temp>/audio-demo
copy the content of CasaEngine.Demos/bin/Debug/net9.0-windows to <temp>/audio-demo
cd <temp>/audio-demo
```

The demo starts on its own with the environment variable `CASAENGINE_START_DEMO` set to its title (`DemosGame.ResolveStartupDemoIndex`):

In PowerShell, with the copy as the current directory (the form replayed, through a script that also sent the keys and set `CASAENGINE_CAPTURE_SCREENSHOT_PATH`):

```powershell
$env:CASAENGINE_START_DEMO = "Audio demo"; .\CasaEngine.Demos.exe
```

The equivalent bash form is `CASAENGINE_START_DEMO="Audio demo" ./CasaEngine.Demos.exe` (not replayed).

Without the variable the game starts on its main screen, where `Audio demo` is in the Audio theme (not replayed).

## Ordered steps

The keys below are those of `CasaEngine.Demos/Content/demos-input.buttonsMapping`: a binding is a key **position** (ADR-0096), and the text panel shows the label of that position on your layout. On the AZERTY keyboard of the replay the panel read **A** for the loop point (the Q position) and **Comma** for the Master mute (the M position). The steps name the keys of the mapping file (QWERTY names); read the panel for yours. Numbers in the panel use the culture of the machine: the replay shows `1,00`.

1. **Start the demo** as above. The panel (top left) shows "Audio device: available", "Backend: SoftwareAudioBackend   active voices: 0", "Lead ... ms   output ... Hz   underruns ...", the lines `Master`, `Sfx`, `Music` with `volume 1,00  muted False  gain 1,00`, "Voices: 0 active, 0 refused, 0 stolen   Music tracks: 0", "Music stopped", "Loop point (A) stopped", the line `Reverb (R) off   Filter (T) off   Ducking (D) off`, a "Spatial loop" line, "Orbit (O) off", a Doppler line, "Last action: ready", then the list of keys (the list is the one of `AudioDemo.Hud.cs`, read in the capture `audio-demo-start.png`). Replayed.
2. **Play a one-shot**: press `Space`. The Last action line reads "one-shot played" and `active voices` rises for the length of the sound. You should hear a click on the Sfx bus (not verified). Replayed in two runs; the voice counter was read at the end of the run, after the click had ended.
3. **Start a loop**: press `L`. The Last action reads "loop started", `active voices` stays above 0. Press `L` again to stop it. Replayed (start only: in the two runs the loop was left running). `U` fades the loop out over one second ("loop fading out over 1s"), `S` stops every sound ("everything stopped"). Not replayed: `U`, `S`, the second `L`.
4. **Start the music**: press `P`. The music is streamed with a one second fade in; the panel shows "Music tracks: 1" and a line `Music position 00:11  queued buffers 24` that counts up. Replayed. Press `P` again to fade it out over two seconds (not replayed).
5. **Crossfade**: with the music playing, press `C`: the demo crossfades to the other music track over two seconds and the Last action reads "crossfading to <name of the other music asset> over 2s" (`AudioDemo.CrossfadeMusic`; the text was overwritten by later keys in the replay). Replayed (the key was sent, the Music tracks line stayed at 1 after the fade); the Last action text itself was not read.
6. **Switch to Ogg**: press `F`. The panel line reads `Files: Ogg Vorbis`; a playing music crossfades to the same music read from its Ogg file, and `P` and the loop point use the Ogg files. Press `F` again to go back to WAV. Not replayed with the key; the switch itself was run through a temporary source change (software backend, no underrun). What you hear is not verified.
7. **Move the buses**: `Up` and `Down` change the Master volume by 0.1, `Left` and `Right` the Sfx volume, `PageUp` and `PageDown` the Music volume; `N` mutes or unmutes Sfx and the Master mute key (`M` position) mutes Master. The panel shows each change: after three `Left` and two `Down`, `Sfx volume 0,70` and `Master volume 0,80`; after `N` and the Master mute key, `muted True` on both lines and `gain 0,00` on Master, Sfx **and Music** (Master is their parent). Replayed (`Left`, `Down`, `N`, the Master mute key). Not replayed: `Up`, `Right`, `PageUp`, `PageDown`. Unmute by pressing the same keys again.
8. **Switch the effects on** (software backend only): `R` adds a reverb send from Sfx, `T` inserts a 600 Hz low-pass on the Music bus, `D` makes the Music duck under Sfx. The panel line reads `Reverb (R) ON   Filter (T) ON   Ducking (D) ON`. Replayed. To hear the ducking, start the music (`P`), then play `Space` or `L`: the music should get quieter while the effect plays (not verified, from the demo's own highlights).
9. **Start the spatial loop**: press `O`. The Last action reads "orbit started" and the panel shows `Orbit (O) ON   distance 11,2   x -10,2  z 4,6` (values change every frame). Replayed. The loop circles the listener, a quarter turn per second, and its radius swings between 2 and 12 units every 8 seconds; the sound should move from ear to ear and fade with the distance (not verified). `K` turns Doppler on and off; `I` steps the game parameter `demo_intensity` through 0, 0.5 and 1. Not replayed: `K`, `I`, and `O` a second time.
10. **Quit**: close the window. (Escape is bound to `App.Back` in the mapping file. Read in the code, not replayed: during a demo, `DemosGame.ReadMenuInput` sets `_returnToMenuRequested` on that action, which returns to the main screen.)

Other keys of the demo (stereo beep `B`, varied click `V`, voice-stealing tests `J` and `H`, loop point `Q` position, GC stress `G`) are not part of this tutorial and were not replayed.

Replayed by other means: the keys were sent to the demo window by a script outside the repository (Win32 `keybd_event`, key held 400 ms; arrow and Page keys with the extended-key flag), and the screenshot was taken by the demo itself.

## Editor actions

The demo does not use the editor. The same buses are edited in the editor mixer document, and a sound's bus and volume in the sound document: see [audio-editor.md](../editor/audio-editor.md) and [audio-mixer-panel.md](../editor/audio-mixer-panel.md).

## Required C#

Nothing to write: you read `AudioDemo.cs`. These excerpts are from it (`ChangeVolume`, `ToggleMute`, `ToggleDemoFilter`; the file compiles in the solution):

```csharp
private void ChangeVolume(AudioMixer mixer, string busName, float delta)
{
    var bus = mixer.GetBus(busName);
    bus.Volume += delta;
    _lastAction = $"{busName} volume {bus.Volume:0.00}";
}

private void ToggleMute(AudioMixer mixer, string busName)
{
    var bus = mixer.GetBus(busName);
    bus.IsMuted = !bus.IsMuted;
    _lastAction = $"{busName} {(bus.IsMuted ? "muted" : "unmuted")}";
}

private void ToggleDemoFilter(AudioService service)
{
    var music = service.Mixer.GetBus(AudioBusNames.Music);

    if (_demoFilter != null)
    {
        music.RemoveEffect(_demoFilter);
        _demoFilter = null;
    }
    else
    {
        _demoFilter = new BiquadFilterEffect(BiquadFilterType.LowPass, DemoFilterFrequencyHz);
        music.AddEffect(_demoFilter);
    }

    _lastAction = $"music low-pass {(_demoFilter != null ? "on" : "off")}" + EffectsNote(service);
}
```

`DemoFilterFrequencyHz` is 600. The one-shot is `service.PlaySound(_clickSound, _game.GameManager.CurrentWorld)` and the loop is the same call with `new SoundPlaybackOverrides(isLooped: true)`.

## Expected result

At the end of a run like the second one, the panel reads (replayed values): `Master  volume 0,80  muted True  gain 0,00`, `Sfx     volume 0,70  muted True  gain 0,00`, `Music   volume 1,00  muted False  gain 0,00`, "Music tracks: 1", "Last action: Master muted". After a run like the first one, it reads `Reverb (R) ON   Filter (T) ON   Ducking (D) ON`, "Orbit (O) ON" and "Voices: 3 active" (the loop, the music, the orbit). What you hear is not verified.

## Verification method

Read the panel after each key: the `Last action` line names the key's effect, and the bus lines give volume, mute and `gain` (the product of the bus and its parents). Gain 0,00 on Music with Music volume 1,00 proves the Master mute reaches the child bus. To check the sound itself, listen: the click, the loop, the music fading, the music dipping under the click, the loop moving; none of these were verified by the author of this page.

## Screenshots

Taken by the demo itself (`CASAENGINE_CAPTURE_SCREENSHOT_PATH`); the keys of the second and third came from the script, so replaying a row needs the same key script. Rows in [../images/README.md](../images/README.md).

- `audio-demo-start.png`: the panel at start (no key pressed), 1024x768: all buses at 1,00, "Music stopped", "Orbit (O) off", the key list with A and Comma for the loop point and the Master mute (AZERTY layout).
- `audio-demo-effects-orbit.png`: after Space, L, P, R, T, D, O: Reverb, Filter and Ducking ON, Orbit ON, 3 voices, Music position 00:15.
- `audio-demo-buses.png`: Master 0,80 and Sfx 0,70, both muted, gain 0,00 on Master, Sfx and Music, "Last action: Master muted".

## Links

- Engine guide: [audio.md](../engine/audio.md); reference [audio-system.md](../engine/audio-system.md); architecture [audio.md](../architecture/audio.md).
- Editor guide: [audio-editor.md](../editor/audio-editor.md).
- Demo menu: [demos-main-menu.md](../engine/demos-main-menu.md).
- Key positions: [ADR-0096](../decisions/0096-keyboard-bindings-are-key-positions.md).
