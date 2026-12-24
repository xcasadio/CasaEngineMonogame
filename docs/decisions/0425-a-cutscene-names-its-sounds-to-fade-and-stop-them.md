# ADR-0425: A cutscene names its sounds to fade and stop them

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-cutscene-sound-fades/design.md`

The number is provisional.

## Context

- `PlaySound` started a voice and forgot it. A looped sound of a cutscene could not be lowered nor stopped by the cutscene; it ended with its world, or never with `"lifetime": "Game"` (ADR-0161).
- `AudioService` already fades and stops a voice. Only the link between an action and the voice that another one started was missing.

## Decision

- **`PlaySound` has an optional `name`**, known in the play that started the sound and forgotten with it. A second sound under the same name takes it, without stopping the first.
- **`FadeSound`** brings the volume of a named sound to a target, on the scale of `volume` of `PlaySound`, and lasts its duration, as `FadeMusic` does. **`StopSound`** stops it, with an optional fade out, and does not wait, as `StopMusic`.
- **A sound that is not there is ignored** when the scene plays, and the timing does not change. A name that no `PlaySound` of the cutscene gives is refused at validation.
- **`"lifetime": "Cutscene"`** stops the voice with the play, whatever ends it. The default stays `World`. `PlayMusic` refuses it: the music has its own player and `StopMusic`.

Rejected:

- designating a sound by its asset: ambiguous when it is started twice;
- stopping every sound of a play when it ends: it would change the existing cutscenes.

## Consequences

- Existing cutscenes load, play and save as before.
- A scene the player skips leaves no looped sound behind when that sound is bound to the play.
- The wait follows the time scale of the world and the fade does not: under a slow motion the wait is longer than the fade.
- A sound of another play, or of the game, cannot be reached by its name.
