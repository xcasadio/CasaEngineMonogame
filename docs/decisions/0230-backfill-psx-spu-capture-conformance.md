# ADR-0230: PSX SPU capture conformance, decisions of the plan (backfill)

- **Status**: Superseded by ADR-0540 (was: Proposed)
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-01 to 2026-11-07)
- **Source**: `docs/tasks/archive/psx-spu-capture-conformance-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/psx-spu-capture-conformance-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan replaced several `AMBIGUOUS (psx-spx)` readings of `PsxSpu` by behaviors measured on published SPU captures (MIT): ADPCM predictor, shifts 13 to 15, start at `KeyOn`, Gaussian rounding, ADSR decay, decay threshold, first envelope step. All seven tasks are done and the work was merged into `main` on 2026-11-07 (`main` at `d8f120aa`); the summary does not state whether it was pushed. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: Table of the `AMBIGUOUS` marks: lifted (`PsxSpu.cs:551`, `:530` code already conforming, `:357`, `:436`), lifted for -8 and 7 but kept for the extension (`:522`), contradicted with a fact comment (`:291`), lifted for the ADSR and kept for the sweeps (`:636`); kept outside the captures: `PsxSpu.cs:298`, `:412`, `:458`, `:501`, `:652` and `PsxSpuInterpolation.cs:65`; `PsxSpu.cs:438-439` to be rewritten (behavior removed by T2.2).

## Consequences

- Each `AMBIGUOUS` mark listed in E3 has a fixed disposition (lifted, kept, contradicted or to be rewritten), by location in `PsxSpu.cs` and `PsxSpuInterpolation.cs`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/psx-spu-capture-conformance-tasks.md`.
