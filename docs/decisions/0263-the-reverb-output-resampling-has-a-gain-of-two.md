# ADR-0263: The reverb output resampling has a gain of two

- **Status**: Superseded by ADR-0540 (was: Accepted)
- **Date**: 2026-11-30
- **Source**: this chantier: `docs/tasks/archive/spu-reverb-output-gain-tasks.md` (decision D1, arbitrations P1 to P5, task T1.1). Amends ADR-0058.
- Renumbered from ADR-0160 on 2026-12-04 when origin/main was merged (its ADR-0160 is another decision)

## Context

- **How the output is built.** The reverb of the software SPU (`PsxSpuReverb`, ADR-0058) runs its formula at 22050 Hz:
  - `Process` computes it once every two 44100 Hz frames;
  - it writes the result into an output history at 44100 Hz, with a zero on the other frame;
  - it filters that history with the 39-tap FIR.
- **The fault.** Before this record, the output filter divided by 8000h, like the input filter.
  - The default coefficients (`PsxSpuDefaultReverbFir`) sum to 32768: unity gain.
  - A signal where one sample in two is zero therefore came out at half its level.
  - The two output phases give 16382 / 32768 and 16386 / 32768: a flat −6.02 dB on the whole wet signal, with no image added.
  - ADR-0058 had flagged it as a possibility: "may be about half as loud as on the console (FIR gain not compensated)".
- **What psx-spx says.** The page, section "SPU Reverb Buffer Resampling" (https://psx-spx.consoledev.net/soundprocessingunitspu/), gives the taps but no gain for either direction.
- **What two emulators do (read, nothing copied).**
  - The emulator fork used for the captures (`pcsx-redux`, branch `xcasadio/spu-wav-capture`, `src/spu/reverb.cc:77-85` and `:105-115`) divides the input by 8000h and the output by 4000h. Its comment works the split out of the taps.
  - DuckStation (`src/core/spu.cpp`, `ProcessReverb`) shifts its output filter by 14, according to the review that found the fault. That source was not read again for this record.

## Decision

- **The output filter divides by 4000h.** That is a gain of two, the factor an upsampling by two needs once zeros are stuffed between the samples.
- **The input filter keeps 8000h**, unity gain.
- **Nothing else changes:**
  - the zero-stuffed layout and the coefficients;
  - the formula and the saturations;
  - the absence of allocation in `Process`.
  - With the default table, the two output phases now give 0.99988 and 1.00012.
- **Deviation from D26.** D26 of `docs/tasks/audio-modern-tasks.md` judges ambiguous readings by listening against a console recording. This factor is not a reading: it follows from the zero stuffing. The change is made without a recording, and listening stays with the author (P5).

## Consequences

- **Effect.** Every reverb the SPU renders doubles its wet part, which is +6.02 dB against the dry signal, whatever the FIR table. Sounds and music rendered before this change and stored as files keep the old level until they are rendered again.
- **Tests.**
  - `PsxSpuReverbTests.OutputResamplingKeepsTheLevelOfTheFormulaOutput` holds the formula output constant and checks that the output keeps that level. It does not depend on the test model.
  - The test model filters its output with the same gain of two.
  - The negative-volume symmetry check tolerates 4 instead of 2, since the unit each floor leaves is doubled by the output gain.
- **Still open.**
  - The tone of the reverb stays approximate with the formula FIR (ADR-0062).
  - The left/right alternation of the hardware is still not reproduced (`AMBIGUOUS (psx-spx)` in the code).
  - No console recording of the reverb has been compared.
