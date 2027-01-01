# ADR-0634: Sounds a whole world did not use are freed at the next world change

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: `openspec/changes/free-unused-images-and-sounds/design.md` (D2), approved by the author on 2027-01-01.

## Context

`AssetContentManagerAudioClipProvider` held a handle on every sound it had loaded until the game ended (ADR-0037), so the
memory of a sound was never given back.

## Decision

- At the start of a world change, just before `CollectUnreferenced`, the provider gives back each resident sound that was
  not asked for since the previous change and that no voice plays or holds paused. The asset manager then frees it.
- A voice keeps a reference to the clip it was started from until it ends.
- Before a clip is freed, the MonoGame backend disposes the idle instances it kept for it.

## Consequences

- A sound is kept through the world that last used it and the next one; a sound two consecutive worlds use is read once.
- A sound not used for a whole world is read and decoded again at its next use, on the game thread.
  `AudioService.PreloadSound` counts as a use.
- Streamed sounds (music) are not held by the provider and are not concerned.
- A game that keeps an `IAudioClip` obtained from `AudioService.ClipProvider` across two world changes without asking
  for it again and without a voice on it gets a disposed clip. It asks the provider each time, or holds its own handle
  with `AssetContentManager.Acquire<IAudioClip>`.
- A provider written by a game (`IAudioClipProvider`) is not concerned: the engine releases only its own.
