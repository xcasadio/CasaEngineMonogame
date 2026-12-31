# ADR-0454: A game played in the editor leaves the real saves and the audio mute alone

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: the review of the editor play modes (ADR-0400), and the author's request of 2026-12-24 to correct
  the two defects it found (save games, sound); `openspec/changes/archive/2026-12-31-separate-editor-play-state/`.

## Context

- A game played in the editor wrote its save games where the real game writes them,
  `LocalApplicationData/<ProjectName>/SaveGames` (ADR-0044 D4), and the storage of `GameSettings.SaveGames` kept the folder it
  had resolved: after opening another project in the same editor, the game of the second project wrote in the folder of the first.
- A game that muted the sound through `AudioSystemComponent.IsMuted` wrote `ProjectSettings.IsAudioMuted` (ADR-0040). Stop did
  not restore it, so the next save of the project wrote the mute of the game in the project file.

## Decision

- **Save folder of the editor.** From its start, the editor keeps `GameSettings.SaveGames` in a folder of the project that is
  open, asked at every call: during Play, outside it, and for code of a game still alive after Stop. The mechanism is internal
  to the engine (`SaveGameService.UseHostFolder`); the public API is unchanged, and the launcher and exported games keep their
  folder and format.
- **Folder of the editor.** `LocalApplicationData/<ProjectName>.editor-play-<key>/SaveGames`, where the key is 12 hexadecimal
  digits of the SHA-256 of the project directory path. Outside the project, so nothing is added to a versioned folder; next to
  the folder of the game; never the folder of a game, since a project name holds no `.`.
- **No migration.** No existing save is moved, copied, read as a fallback or deleted.
- **Sound.** The end of a session gives back, besides the volumes it already restored (ADR-0400), the mute of every bus but the
  Editor one, the mute of the MonoGame music player, and `IsAudioMuted` in the project settings in memory.
- **Mixer documents.** The mutes and solos of the open mixer documents are the author's. The editor takes them off while a
  session notes the mixer and while it restores it, then sets the ones each document wants at that moment, so a mute or solo
  changed during Play is kept and what the game changed is undone.

## Consequences

- Saves recorded from the editor before this decision stay in the folder of the game, and Play in the editor no longer sees them.
- Two copies of one project in two places have two sets of editor saves; moving or renaming the project directory starts an
  empty one. The editor never deletes these folders.
- A game that builds its own `SaveGameService` on a folder it chooses, or writes files itself, is not redirected.
- Code of a game that saves after another project was opened writes in the editor folder of that project, never in a folder
  of a real game.
- A bus volume changed in the mixer panel during Play is replaced, in the live mixer, by the one found at the start, until the
  next edit of the document.
- Other settings a game writes directly in `GameSettings.ProjectSettings`, the Master limiter, and audio buses or effects added
  by the game are not restored.
- A sound the game starts in `OnShutdown` on a bus the author muted may play without the mute until the next audio update,
  with a backend without buses: the mute is folded into the volume of the voice when it starts and on each update.
