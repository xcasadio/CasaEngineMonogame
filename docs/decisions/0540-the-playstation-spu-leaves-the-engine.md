# ADR-0540: The PlayStation SPU leaves the engine

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-remove-psx-audio/design.md` (D1 to D7), approved by the author on 2026-12-26. Supersedes ADR-0058, ADR-0084, ADR-0230 and ADR-0263, and ADR-0062 for its tables (its project switch of the Master limiter stays). Amends ADR-0059 and ADR-0061.

## Context

- The engine held a software model of the PlayStation sound chip (ADR-0058), hosted by the software audio backend.
- No game used it while running: its only users were converters, offline, to write WAV files ([audit](../audits/psx-audio-audit.md), section 3).

## Decision

- **The engine plays sounds that are already rendered.** It offers no function that simulates the sound chip of a console. A score that was played by the chip is turned into a sound file at conversion time.
- **The chip is removed without an `[Obsolete]` version:** `CasaEngine/Framework/Audio/Psx/`, `AudioService.TryCreatePsxSpu`, `IAudioBusBackend.TrySetPsxSpuBus`, `IPsxSpuHost`, the SPU commands of the software mixer, the SPU part of the audio demo and the SPU line of the Audio panel of the editor.
- **The computation lives in the public repository `https://github.com/xcasadio/PsxSdkMonogame`,** project `PsxSpuCore/`, with its tests and its accuracy notes. A project that needs it references that project.
- **Reverb of a ported game:** a music keeps its reverb in its file; a sound effect is dry, and takes the reverb of the engine only where the original game had one.

## Consequences

- **Breaking change** of the public API of the runtime. A project that used it pins its version of the engine until it moves to `PsxSpuCore`; the converters have moved, with identical WAV files.
- A software mixer that only plays files and streams: no register ring, no staging buffer and no extra source in the mix. Voices, loop points, buses, effects, reverb and the Master limiter are unchanged.
- `ADR-0059`: the bus graph carries voices only. `ADR-0061`: its decisions about the PSX module (default tables, sequencer, XA) no longer apply to the engine.
- To undo: revert the two commits of this change in the engine; the converters do not depend on them.
