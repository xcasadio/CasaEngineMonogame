# ADR-0549: Streamed Ogg music is decoded by VorbisPizza

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: `openspec/changes/add-ogg-music-streaming/design.md` D1, D3 and D10; measures in `docs/audits/ogg-music-measures.md`; plan approved by the author in commit 0dbfcb624

## Context

.NET has no Vorbis decoder. The engine decodes the Ogg sounds loaded at once with NVorbis 0.10.4, which allocates for every
packet and, in the measures, seeks wrongly in the last page of a file. A streamed music loops by seeking back to a sample frame,
on a thread that must not allocate.

## Decision

- `OggStreamReader` uses VorbisPizza 1.4.2 (managed, MIT). It is the only class that does.
- VorbisPizza is a copy of NVorbis with the same type names: the package reference has the alias `VorbisPizza`, and
  `PrivateAssets="compile"` so that game projects do not see the names.
- `OggDecoder` stays on NVorbis for the sounds loaded at once.
- The reader uses managed code only and reads the stream it is given; it opens no file.

## Consequences

- A test seeks thousands of times in a long music and compares with a sequential read; it guards the exact loop if the decoder
  changes.
- VorbisPizza 1.4.2 never returns from `ReadSamples` after a seek into the last frames of a file it has already read to the
  end (seen on three files). The reader goes back to the start before every seek, which the seek test covers.
- The decoder says nothing of a damaged passage and, on the files tried, takes it for the end of the file, which loses what
  follows. The reader reads the frame count of the last Ogg page itself and warns once when frames are missing.
- VorbisPizza was only tried on Windows, and was last published in January 2025. The fallback is NVorbis 0.10.4 with a written
  exception to the allocation rule.
