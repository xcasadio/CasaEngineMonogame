# ADR-0212: Allocation-free MGTextBlock text pipeline, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-14 (questions settled, plan reviewed READY) to 2026-11-15 (closing and acceptance by the author))
- **Source**: `docs/tasks/archive/mgui-text-nonalloc-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-text-nonalloc-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-07.md`

## Context

The plan covers an `MGTextBlock` whose text changes no longer allocating anything (setter, measure, layout, draw, tags, progressive reveal, bounds lists). Tasks T0.1 to T4.1 are done; two independent checks were REFUTED then CONFIRMED after fixes. The plan was merged on 2026-11-15 into `main` (engine) and `develop` (MGUI) at the author's request, not pushed (triage report). The plan produced no ADR in `docs/decisions` (MGUI ADR 0026 and 0030 in the MGUI submodule). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D3**: (Q2) Reusable internal representation; `Runs` and `Lines` keep their type and content, built only when read.
- **E5**: T1.2: two new overloads `SetText(ReadOnlySpan<char>)` (mode `RelayoutParent`, like the `Text` setter) and `SetText(ReadOnlySpan<char>, MGTextInvalidationMode)` (resolution rules of `SetText(string, MGTextInvalidationMode)`) which copy the text into a kept buffer; the `string` of `Text` is built only when read; an unchanged text does nothing; `Lines` stays `null` as long as the lines are not computed.
- **E6**: T1.3: new `PlainTextLayout.cs` (reused lists of lines and pieces, redoes `MGTextLine.ParseLines` for a text without tags); the old path stays callable through `internal bool ForceLegacyTextPath` for the differential tests (41 fixed texts and 260 pseudo-random ones, more than 20 000 layouts); local modes `ContentOnly` and `ReflowLocal` at zero on an `MGTextBlock` with `HasStableTextFootprint = true` and a known layout width.
- **E9**: T2.1: the historical tokenizer and parser are not modified; a one-pass reader (`FormattedTextScanner.cs`, no Regex or substring) writes into reused runs (`FormattedTextRuns.cs`); tag values interpreted by the historical functions made shared in `MGTextRun.cs`, kept in a per-block cache (128 entries per kind, cleared when full); `Runs` built on read; texts left to the historical code: markup that throws, non-ASCII character where the grammar compares letters or digits, image without size when the block has no desktop, tag type with an uppercase `I` under Turkish or Azeri culture; `IsTrackingMouseClicks` keeps its delegate.
- **E10**: T2.2: `FormattedTextLayout.cs` carries `MGTextLine.ParseLines` step by step (runs of different settings, images, words that continue from one run to the next); `MGTextLine.cs` is not modified; the default underline goes through `DrawUnderline`, which the old loop also uses; the brush classes are not modified.
- **E11**: T3.1: `Text/TextBoundsTracker.cs` replaces the two bounds dictionaries (`ActionBounds`, `ToolTipBounds`) and keeps their enumeration order; `TryInvokeActionAt` is extracted from `Mouse_ReleasedInside` (same order, same early exit) so that a test clicks an action; the driving by `TextCharactersPerSecond` (`TextRevealRun` recreated at each resynchronization) is listed as a follow-up.
- **E12**: Acceptance of 2026-11-15 (MGUI `e25b540e`): the regular expressions of `FTTokenizer` are `CultureInvariant`; under Turkish or Azeri culture, `[I]`, `[ITALIC]` and `[IMG=...]` are tags as elsewhere (intended behavior change); the `FoldsUpperI` guard of the reader is removed.
- **E13**: Correction requested by the author ("Yes, fix it", 2026-11-15, MGUI `67b74d2d`), in the historical code and in the reader: `[shadow=Red 1,2]` gives the offset (1,2); a closing tag without an opening one (`[/u]`, `[/shadow]`, `[/o]`, `[/color]`, `[/bg]`) keeps the current setting; the default underline has the text color of its run (opacity applied once); no independent verification.

## Consequences

- The historical tokenizer, parser and `MGTextLine.cs` are not modified; the old path stays callable through `ForceLegacyTextPath` for differential tests, and some texts are left to the historical code (E9).
- Under Turkish or Azeri culture, `[I]`, `[ITALIC]` and `[IMG=...]` become tags as elsewhere, an intended behavior change (E12).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-text-nonalloc-tasks.md`.
