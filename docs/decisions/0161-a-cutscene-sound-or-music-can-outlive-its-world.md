# ADR-0161: A cutscene sound or music action can outlive its world

- **Status**: Proposed. Amended by ADR-0419 (`StopSound` and named sounds exist)
- **Date**: 2026-11-26
- **Source**: this chantier: `docs/tasks/video-audio-and-voice-lifetime-tasks.md` (phase 2, task T2.1; decided points O7, O8 and O9)

## Context

Facts verified on the code before the work:

- `World.Clear` calls `AudioService.StopVoicesOwnedBy(this)`, which stops every voice whose owner is that world (`World.cs`, `AudioService.cs`). `ChangeWorld` clears the world it leaves.
- The `PlaySound` and `PlayMusic` cutscene actions always pass the current world as the owner of the voice (`CutsceneActionCoroutineFactory.cs`), so a sound or a track started by a cutscene never survives a world change.
- `AudioService.PlaySound` and `MusicPlayer.Play` accept a null owner, documented as "the voice outlives worlds" (`AudioService.cs`, `PlayClip` remarks).
- `MusicPlayer.StopAll` stops every track whatever its owner. There is no `StopSound` action; the exclusion group of a `SoundAsset` stops the voices of its group whatever their owner (ADR-0083).
- The cutscene JSON is read with optional keys that default when absent; enum keys are read by `ReadEnum`, which records a format error by key when the value is not a name of the enum, and the validator reports these errors prefixed by the action name.

## Decision

- **A new enum `CutsceneAudioLifetime`** with two values: `World` (0, the default) and `Game`. It is carried by a new property `Lifetime` on `PlaySoundCutsceneActionData` and `PlayMusicCutsceneActionData`.
- **JSON key `lifetime`**, value the enum name (`"World"` or `"Game"`, case-sensitive like the other enum keys of the cutscene format). The key is written **only when it differs from the default**, so a cutscene that does not use the option is saved byte for byte as before. An absent key is read as `World`: existing assets load and behave as before.
- **Unknown or malformed value**: the loader keeps the default in `Lifetime` and records the error in a new `FormatErrors` dictionary on both action classes (as the other actions with format errors do); `CutsceneValidator` reports it as `PlaySound.lifetime must be one of World, Game, but is ...` (same for `PlayMusic`), which names the action and the field. `CutsceneActionPropertyEditor.GetFormatErrors` returns the dictionary of both classes.
- **Owner of a `Game` voice (O8): null.** `World` keeps the current world as the owner. A null owner is already accepted by both calls and is not stopped by `World.Clear`. No dedicated owner object is introduced: nothing in this plan needs to stop these voices in bulk by owner.
- **Stopping a `Game` voice afterwards (O9): no new action.** `StopMusic` (it stops every track, whatever its lifetime, and so does a `Crossfade` of a later `PlayMusic`, as before) and the exclusion groups of ADR-0083 are enough. An action `StopSound` or a named voice id is not part of this plan.
- **Editor.** The property is exposed as a choice in `CutsceneActionPropertyEditor` and shown by `CutsceneActionSummary` only when it is not the default. The runtime does not depend on the editor.
- The runtime meaning (the owner actually passed) is task T2.2 of the same plan.

## Consequences

- The three decided points O7, O8 and O9 are confirmed as written in the plan; no correction.
- The format change is additive. An older engine ignores the key and reads the action as bound to the world: the sound then stops at the world change.
- A `Game` voice survives `World.Clear` and `ChangeWorld`. It is still stopped by `StopMusic`, by the exclusion group of its asset, by the end of an editor play session (`StopAllExceptBus`) and by the disposal of the audio service.
- Not done: sounds of `SoundEmitterComponent` and of the UI screens, an action `StopSound`, a named voice id.
