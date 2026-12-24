# ADR-0466: A looped resident sound goes back to its loop-start sample

- **Status**: Superseded by [ADR-0419](0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md), which made the same choice on `main`: its code is the one kept
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-resident-sound-loop-start/` (proposal and design; plan and its four recommendations approved by the author on 2026-12-23). Supersedes in part ADR-0074: a resident sound no longer ignores the key, and the sound Inspector shows it.

## Context

- `SoundAsset.LoopStartSample` (key `loop_start_sample`, ADR-0074) was used by streamed music only. A looped resident sound ignored it and played its attack again at every pass.
- The software backend already loops a region of a resident voice (`AudioVoiceParameters.WithLoopRegion`, ADR-0056), but nothing linked the asset to it.
- The MonoGame backend cannot loop a part of a sound: `SoundEffectInstance` only has `IsLooped`, and the OpenAL version of MonoGame 3.8.5.1 does not use the `loopStart` and `loopLength` arguments of the `SoundEffect` constructor.
- Godot (`AudioStreamWAV.loop_begin`, `loop_end`, in samples) and Unreal (`Loop Start`, `Loop Duration` of the MetaSound Wave Player) document a loop start and a loop end. No such setting was found in the Unity documentation, where `AudioSource.loop` replays the clip.

## Decision

- **Same key, same meaning.** A resident sound that loops plays its file once, then repeats from `loop_start_sample` to the end of the file. The value is a position in the file, in sample frames of the file; it is neither a duration nor a number of images.
- **`AudioService.PlaySound` sets the region**, once the clip is drawn and the overrides of the call are applied. The mixer, `IAudioBackend`, `IAudioClip` and the file format do not change. With variation files, the value applies to the drawn file.
- **The end of the loop is the end of the file.** No loop end key.
- **A value at or past the end of the file** warns with the name of the sound, and the whole file loops, as for music.
- **The MonoGame backend loops the whole file** and says so once in the log. No emulation.
- **The editor shows the value in samples**, in the sound Inspector and in the `sound.get` and `sound.set_property` commands.
- **No migration.** A looped resident `.sound` that already carried an ignored value now applies it.

## Consequences

- One `.sound` holds an attack and its loop; no second file and no gameplay code to chain them.
- The seam depends on the samples played only, so the result does not depend on the frame rate.
- The engine adds no fade at the seam: a badly placed loop start clicks.
- Variation files of one sound share its loop start.
- With the MonoGame backend the attack is heard again at every pass.
- A loop end key could be added later without a change in the mixer, which already takes one.
