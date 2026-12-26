# Audio system: design notes

> **Status:** Design only
> **Verified against:** `4696b8f74`
> **Verification:** code
> **Summary:** Audio features described as planned and not built: persistence of the player's bus volumes, and a PSX sequencer (SEQ/VAB) with XA audio. The built system is in audio-system.md.
> **Code:** none yet (no player-volume store exists)

The built audio system is described in [audio-system.md](audio-system.md). This page keeps what that document
announced and the code does not contain.

- **Persistence of the player's volumes** (the player's settings, distinct from the project's mixer asset). Today the
  bus settings are not saved.
