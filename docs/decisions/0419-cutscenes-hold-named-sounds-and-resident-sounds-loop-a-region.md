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

- **D1. Loop region.** A looped resident sound plays once from its beginning, then loops from `loop_start_sample` to the end of the data. A start past the data warns and loops the whole file, as for music. There is no loop end key.
- **D2. Held sound.** `PlaySound` takes an optional `name`. A named sound belongs to its play, and the name is only known within that play. `name` with `"lifetime": "Game"` is refused.
- **D3. `StopSound`.** The action stops every held sound of a name, with an optional fade in seconds. It does not block. It does nothing when no such sound is left. A name that no `PlaySound` of the asset gives is a validation error.
- **D4. Life.** A held sound stops when its play ends for any reason, when the entity it is played at leaves the world, and when the world is cleared. A `StopSound` fade in progress finishes when the play completes, and is cut when the play is stopped, fails or is replaced.
- **D5. Pause.** On the world's clock, held sounds pause while the time scale is 0. On a clock the game advances, they follow the pause the game asks of `AudioService`. They pause while their world sleeps, which amends ADR-0293 for these voices only. The pause of the director and the pause of the service add up.
- **D6. Streams.** `PlaySound` still refuses a streamed sound; `PlayMusic` and `StopMusic` handle those.

Rejected as the way to name the voice: a voice handle (a file cannot hold it), a role (it names an entity, which may hold two sounds), an exclusion group (it spans the whole service), the asset id (two entities may play the same sound). Also rejected: a duration on `PlaySound`, since the stop may follow a `WaitSignal`.

## Consequences

- An attack followed by a loop is one short resident file, with no code in the game.
- Files without the new keys load, play and save as before. The one exception is a looped resident `.sound` that already had a `loop_start_sample`: it was ignored, and now applies.
- A named one-shot is cut when its play completes. A sound that must finish on its own stays unnamed.
- An immediate stop can click, as with exclusion groups; `StopSound` has a fade for that.
- A fade runs on the real time of the audio service, so it may finish during a pause.
- The MonoGame fallback backend ignores the region and loops the whole file.
- Not covered: a loop end, a release tail, loop points read from the wav file, pausing every sound with the time scale, and stopping by name a sound started outside a cutscene.
