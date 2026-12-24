# ADR-0419: Cutscenes hold named sounds, and resident sounds loop a region

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/add-held-cutscene-sounds/design.md` (decisions 1 to 8)

## Context

- `loop_start_sample` only works for a streamed sound ([ADR-0074](0074-a-streamed-music-track-loops-back-to-its-loop-start-sample.md)). A resident sound ignores it, although the software mixer can loop a region ([ADR-0056](0056-optional-audio-backend-capabilities-and-real-time-stereo-voices.md)).
- `PlaySound` drops its voice. [ADR-0161](0161-a-cutscene-sound-or-music-can-outlive-its-world.md) left out a `StopSound` action and a named voice, so a looped sound started by a cutscene plays until its world is cleared, even when the play is stopped.
- A time scale of 0 freezes the world and not the sound. A sleeping world keeps its voices ([ADR-0293](0293-a-world-can-sleep-while-another-plays-and-resume.md)).

Unity, Unreal and Godot give a sound its loop points, and let the caller keep a reference to a playing sound in order to stop it.

## Decision

- **D1. Loop region.** A looped resident sound plays once from its beginning, then loops from `loop_start_sample` to the end of the data. The end is `PcmAudioClip.FrameCount`; a clip of another type loops whole. A start past the data warns and loops the whole file, as for music. There is no loop end key.
- **D2. Held sound.** `PlaySound` takes an optional `name`. A named sound belongs to its play, and the name is only known within that play. `name` with `"lifetime": "Game"` is refused.
- **D3. `StopSound`.** The action stops every held sound of a name, with an optional fade in seconds. It does not block. It does nothing when no such sound is left. The fade is finite and not negative. A name that no `PlaySound` of the asset gives is a validation error. A named sound in a `Repeat` without a `StopSound` of that name is a warning, because a looped one adds a voice per turn.
- **D4. Life.** A held sound stops when its play ends for any reason, when the entity it is played at leaves the world, and when the world is cleared. A `StopSound` fade in progress finishes when the play completes, and is cut short when the play is stopped, fails or is replaced. Every stop of a held sound goes through a fade of 10 ms, which avoids a click. That is shorter than a frame, so the software mixer ends a voice that fades to a stop itself, once its ramp is rendered, instead of when `AudioService` counts the fade as over; this holds for every fade that stops a voice (`IAudioBusBackend.ReleaseAfterRamp`). Two stops are immediate: the clear of the world and the stop of a paused voice. The director drops the voices that ended at each update or step.
- **D5. Pause.** On the world's clock, held sounds pause while the time scale is 0. On a clock the game advances, they follow the pause the game asks of `AudioService`. They pause while their world sleeps. The voice carries a mark, held by its owner, apart from the pause of the service and from a call to `Pause`: it plays only when nothing holds it. The director computes the mark again at each update of the world, when a sound starts and when the world falls asleep, and does not react to changes.
- **D6. Streams.** `PlaySound` still refuses a streamed sound; `PlayMusic` and `StopMusic` handle those.

This record amends:

- [ADR-0074](0074-a-streamed-music-track-loops-back-to-its-loop-start-sample.md): a looped sound that is not streamed no longer ignores the key.
- [ADR-0161](0161-a-cutscene-sound-or-music-can-outlive-its-world.md): the `StopSound` action and the named voice, listed as not done, exist.
- [ADR-0293](0293-a-world-can-sleep-while-another-plays-and-resume.md): the held sounds of a sleeping world pause; its other voices keep playing.
- [ADR-0317](0317-a-cutscene-sound-may-be-placed-on-a-bone-and-follow-it.md) P4: a held sound does not keep playing at its last position when its entity leaves the world; it stops.

Rejected as the way to name the voice: a voice handle (a file cannot hold it), a role (it names an entity, which may hold two sounds), an exclusion group (it spans the whole service), the asset id (two entities may play the same sound). Also rejected: a duration on `PlaySound`, since the stop may follow a `WaitSignal`.

## Consequences

- An attack followed by a loop is one short resident file, with no code in the game.
- Files without the new keys load, play and save as before. The one exception is a looped resident `.sound` that already had a `loop_start_sample`: it was ignored, and now applies.
- A named one-shot is cut when its play completes. A sound that must finish on its own stays unnamed.
- The other immediate stops of the engine can still click, exclusion groups among them. A fade in the mixer for every voice is a separate piece of work.
- A fade runs on the real time of the audio service, so it may finish during a pause.
- The MonoGame fallback backend ignores the region and loops the whole file.
- Not covered: a loop end, a release tail, loop points read from the wav file, pausing every sound with the time scale, and stopping by name a sound started outside a cutscene.
