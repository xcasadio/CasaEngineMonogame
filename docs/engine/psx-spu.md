# PlayStation SPU (software)

> **Status:** Implemented
> **Verified against:** `4696b8f74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** A software PlayStation sound processing unit (24 voices, ADPCM, ADSR, reverb) driven by register writes from the game thread and mixed by the software audio backend. The document covers what it emulates, its tables, usage, threading bounds and known accuracy limits.
> **Code:** `CasaEngine/Framework/Audio/Psx/` (`PsxSpu`, `PsxSpuPort`, `PsxSpuHardwareTables`, `IPsxSpuHost`), `AudioService.TryCreatePsxSpu`

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the sound processing unit: ADPCM voices, ADSR, pitch counter and modulation, noise generator, reverb unit, Gaussian interpolation, register-write hosting). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S20.

A software PlayStation sound processing unit in the engine (`CasaEngine.Framework.Audio.Psx`, ADR-0058). A game
drives it with register writes from the game thread, as a PlayStation sound driver would, and hears it mixed with the
rest of the engine audio by the software backend (ADR-0055). It is written from the psx-spx description of the SPU
(<https://psx-spx.consoledev.net/soundprocessingunitspu/>) and checked against the published captures of the nugget
project (ADR-0084); no third-party code and no hardware table ship with it.

## What it emulates

- 512 KB of SPU RAM (addresses masked), 24 voices, output at 44,100 Hz, 16-bit stereo.
- ADPCM decoding per 16-byte block: shift and filter from the block header, decoder history kept across blocks and
  loop jumps; loop start, loop end and repeat flags; ENDX.
- Pitch counter (1000h = 44,100 Hz, values above 3FFFh act as 4000h, 0 holds), pitch modulation (PMON) by the
  previous voice, noise generator and noise mode (NON).
- ADSR envelope (attack, decay, sustain, release; linear and exponential; ENVX), fixed and sweeping voice volumes
  (negative values invert the phase).
- Reverb unit driven by its registers (work area from ESA to 7FFFEh, comb, all-pass and reflection stages, input and
  output resampling), per-voice send (EON), master enable, output volume.
- Interpolation through `IPsxSpuInterpolator`: the engine's cubic by default, the Gaussian formula of psx-spx when a
  table is supplied.

Not emulated: CD audio and XA input, SPU interrupts, capture buffers, sound RAM reads by DMA, the volume sweep of the
reverb output. No libsnd sequencer is planned: the consuming project's music stays pre-rendered WAV (ADR-0061).

## Hardware tables

`PsxSpuHardwareTables` holds the three constant tables of the chip: the 5 ADPCM filter coefficient pairs (required),
the 39 reverb FIR coefficients and the 512-entry Gaussian table (both optional). Tables are validated and copied at
construction. Without FIR coefficients the reverb is bypassed (no output, no work-area write); without a Gaussian
table the cubic interpolation is used.

`PsxSpuHardwareTables.CreateDefault()` gives the tables the engine ships (ADR-0061):

- the 5 ADPCM filter pairs as psx-spx gives them (CD-ROM XA "Pos/neg Tables", which the SPU shares): positive
  0, 60, 115, 98, 122; negative 0, 0, -52, -55, -60;
- a 39-tap reverb FIR computed by formula, not measured on the console: windowed-sinc low-pass with a Blackman
  window (S. W. Smith, "The Scientist and Engineer's Guide to Digital Signal Processing", ch. 16), cut-off
  11025 Hz, unity DC gain. The reverb therefore works, but its exact tone is an approximation;
- no Gaussian table: interpolation stays cubic unless the caller supplies one.

## Usage

```csharp
var tables = PsxSpuHardwareTables.CreateDefault(); // or new PsxSpuHardwareTables(...) with your own tables
if (audioService.TryCreatePsxSpu(tables, AudioBusNames.Music, out var spu))
{
    spu.TryUpload(0x1000, soundBank);          // bytes into SPU RAM
    spu.TrySetStartAddress(0, 0x1000 / 8);     // voice registers use 8-byte units
    spu.TrySetPitch(0, 0x1000);
    spu.TrySetAdsr(0, adsrWord);               // ADSR1 in the low half, ADSR2 in the high half
    spu.TrySetVolume(0, right: false, 0x3FFF);
    spu.TrySetVolume(0, right: true, 0x3FFF);
    spu.TryKeyOn(1u << 0);
    // ...
    var envelope = spu.GetEnvx(0);             // as of the last audio block
    spu.Dispose();                             // detaches the SPU from the mixer
}
```

- `AudioService.TryCreatePsxSpu` works only on a backend that implements `IPsxSpuHost` (the software backend).
  Elsewhere (MonoGame backend, test fakes) it returns false and logs "SPU unavailable" (at most once per 5 s).
- One SPU is alive per backend, like the console; a second creation fails until the first is disposed.
- `PsxSpuPort` mirrors every setter of `PsxSpu` as a `Try*` method. Call it from the game thread only.
- `SetGain` sets the gain of the whole SPU, which is mixed into the bus given at creation like a voice (bus graph,
  ADR-0059).
- `PsxSpu` itself can also be used directly, without the mixer (offline rendering, tests): it renders with
  `Render(Span<short>, frames)` and is not thread safe.

## Threading, bounds and order

- Register writes go into a preallocated ring of 16,384 entries; at least 4,096 writes per 10 ms block are accepted
  without loss. A full ring makes the call return false without waiting and increments `RefusedWriteCount`.
- `TryUpload` copies the data at once into a 1 MB staging buffer, in pieces of at most 64 KB. The audio thread
  applies at most 256 KB per block, so a 512 KB bank reaches SPU RAM over two blocks. An upload that does not fit is
  refused whole (false, counted).
- Order is kept: a register write made after an upload is never applied before that upload is complete in SPU RAM
  (each upload places a numbered marker in the register ring, and the audio thread stops at it until the upload is
  done).
- Writes take effect at the start of the next audio block (10 ms by default): register timing is quantised to a
  block. `ReadEndx` and `GetEnvx` return a snapshot the audio thread publishes once per block.
- Nothing allocates after creation, on either thread; the audio thread never waits or locks.
- The SPU output is resampled from 44,100 Hz to the output rate with the mixer's cubic interpolation and added before
  the final clip. `AudioService.StopAll` does not affect the SPU.

## Accuracy

The ADPCM decoder, the start of a voice, the Gaussian rounding and the ADSR follow the captures and ENVX tables of
`nugget/tests/spu` (MIT; ADR-0084). The engine ships no capture, and its tests use synthetic blocks.

> **Unverified:** "with a Gaussian table supplied, all 27 comparable captures and all 39 tables match, compared outside
> this repository". The comparison runs outside the repository (ADR-0084), so the figures cannot be checked here. Open
> question for the author: is a copy of the capture results or of the comparison script to be kept in the repository?

The captures fix these limits:

- The decoder history stays at zero at key on, which the start of `adpcm_edge_predictor_1` to `_4` contradicts.
- Shifts 13 to 15 are measured on the nibbles -8 and 7 only.
- For `flag_end_mute`, the engine and the capture are 8 frames apart.

  > **Unverified:** the direction of the 8-frame gap. ADR-0084 says only that a voice muted by an end flag stops 8
  > frames after `flag_end_mute`, and one capture shows it. The code sets ENDX when the block is decoded (`DecodeBlock`) and
  > the release phase with the envelope at zero after the 28 samples of the block (`EndBlock`); the capture itself is outside
  > the repository, so the sign of the gap cannot be settled from the code. Open question for the author: which of the engine
  > and the capture goes silent first?

- Key on decodes a block, so ENDX and the repeat address move earlier. No capture fixes that moment.

The hardware origin of the captures rests on their comments. The default cubic interpolation is not what they show,
and the voice volume sweeps and the reverb have no capture.

**Noise clock.** A period is `20000h >> shift` frames, and the level moves `4 + step` times in it, spread evenly, once
per frame at most. The position in the period runs freely: `SetNoiseClock` acts at the next frame, whatever clock ran
before.

- Source of the rate: psx-spx, "SPU Noise Generator". At a fixed clock the level is the one of its timer, frame for
  frame; a test checks the 64 clocks.
- The immediate change departs from psx-spx on purpose. Its pseudo-code, followed to the letter, keeps the timer loaded
  with the period of the old clock, as the engine did before: the level could stay still for 8000h frames (0.74 s) after
  the slowest clock.
- The emulator `pcsx-redux` (`src/spu/noise.cc`, commit `3ab302228`; read, nothing copied) also applies the new clock at
  the next sample. This is how its code behaves, not a measure it announces: what it announces as measured on SCPH-1000
  and SCPH-1001 is the place of the moves in the period.
- Its position is reduced to the period of the current clock at each sample; the engine's is not, and counts the frames
  modulo the longest period. The two differ after a change from a fast clock to a slow one.
- Limits: this project has measured no console, and the tests of that emulator cover fixed clocks, not a change while the
  generator runs. The place in the period just after a change is a choice (frames since the start, modulo the
  period). That emulator also places the moves on eighths of the period when `step` is not 0; the engine keeps the even
  spread of psx-spx, with the same number of moves per period.

The other points psx-spx leaves open (noise generator start, reverb resampling layout, and others) stay marked
`AMBIGUOUS (psx-spx)` in the code and listed in open question O19 of `docs/tasks/audio-modern-tasks.md`. For them, the
tests recompute the psx-spx formulas with synthetic tables, so a misreading would be reproduced by them. Known
consequence: with the default tables the tone of the reverb is approximate (formula FIR). Its output resampling has a
gain of two, the factor zero stuffing needs; a test independent of the model checks it.

Known differences and documentation gaps, from [the review](../audits/retrodoc-review-audio.md):

- The reverb does not negate the stored value when the `vIIR` register is `-8000h`, which the hardware does (`PsxSpuReverb`, marked `AMBIGUOUS (psx-spx)`: "not reproduced").
- The class comment of `PsxSpu` still says that hosting by the software mixer is not implemented (task T4.4). It is implemented (`PsxSpuSource`, `PsxSpuPort`, `IPsxSpuHost`), and the comment is wrong (D1).
- The register write timing is the audio block, not the game frame, as stated under "Threading, bounds and order".

Decisions: see ADR-0263.

## Demo and tests

- The audio demo (`CasaEngine.Demos`, "Audio demo") starts an SPU with the default tables and a square wave on four
  voices when its stress mode runs (key G or `CASAENGINE_AUDIO_STRESS_SECONDS`), and shows its state and refused
  writes.
- Tests: `CasaEngine.Tests/Audio/Psx/` (decoding, pitch, loops, volumes, sweep, ADSR, noise, PMON, reverb, zero
  allocation) and `CasaEngine.Tests/Audio/Software/SoftwareAudioBackendPsxSpuTests.cs` (hosting, bounds, order,
  gains, detach).

Verification, this session: the code of `PsxSpu` (ADPCM decode and loop end, pitch step, reverb stage), `PsxSpuHardwareTables`, `PsxSpuDefaultReverbFir`, `PsxSpuSource` constants and `AudioService.TryCreatePsxSpu` was read against the statements above. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build --filter "FullyQualifiedName~CasaEngine.Tests.Audio.Psx|FullyQualifiedName~SoftwareAudioBackendPsxSpuTests"`: 110 passed, 0 failed. The audio demo run with `CASAENGINE_AUDIO_STRESS_SECONDS=60` on a temporary copy logged `Audio demo: SPU started, 4 voices, all writes accepted=True` and `SPU stopped, refused writes=0`. Not heard: the sound of the SPU is a manual check.
