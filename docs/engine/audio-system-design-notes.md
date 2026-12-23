# Audio system: design notes

> **Status:** Design only
> **Verified against:** `4696b8f74`
> **Verification:** code
> **Summary:** Audio features described as planned and not built: Ogg Vorbis streaming, persistence of the player's bus volumes, and a PSX sequencer (SEQ/VAB) with XA audio. The built system is in audio-system.md.
> **Code:** none yet (Ogg streaming is refused in `CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs`; no player-volume store exists)

The built audio system is described in [audio-system.md](audio-system.md). This page keeps what that document
announced and the code does not contain.

- **Ogg Vorbis decoder plugged into `WavStreamReader` / `MusicPlayer`**: NVorbis is already a dependency of the
  engine. Today Ogg files are decoded whole at load time and played as resident clips; a streaming track that is an Ogg
  file is refused (open question O11, decision D28 of `docs/tasks/audio-modern-tasks.md`).
- **Persistence of the player's volumes** (the player's settings, distinct from the project's mixer asset). Today the
  bus settings are not saved. The [player settings](user-settings.md) keep the output mode, stereo or mono, but
  have no numeric type yet, which a volume needs.
- **PSX sequencer (SEQ/VAB) and XA**: planned after the software SPU (see [psx-spu.md](psx-spu.md)). ADR-0061 states
  that music stays pre-rendered WAV for now, that no decompilation of Sony's libsnd is reused, and that a sequencer, if
  written later, has a tick rate configurable per game and runs on the audio thread.
