# ADR-0247: YarnDialogueRunner generic extension points, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-27)
- **Source**: `docs/tasks/archive/yarn-extension-points-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/yarn-extension-points-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan gave `YarnDialogueRunner` generic extension points (injectable variable storage, commands by name, functions, markup, reading a line outside a dialogue) requested by a consuming project, without game-specific code in the engine. All tasks (T0.1, T1.1 to T1.5, T2.1, T2.2) are done; the summary does not state a merge (the triage report indicates a merge into `main` on 2026-09-28, `793d1ee8`). These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E10**: T1.2: `Yarn.Dialogue.Continue()` is protected against reentrance (`isContinuing`) and does nothing when called from the command handler that triggered it; the synchronous resume after a handled command therefore uses `Dialogue.SignalContentComplete()` (public API documented for this case).
- **E12**: T1.4: a single `LineParser` per runner (markers `select`/`plural`/`ordinal` through `RegisterMarkerProcessor` and `BuiltInMarkupReplacer`, public in 3.2.1); the Yarn attribute `character` gives `Speaker` and is removed from the text by `MarkupParseResult.DeleteRange`; any exception during parsing is caught broadly (an invalid Unicode throws `ArgumentException`, not `MarkupParseException`); `ResolveLineText` goes through `LineParser.ExpandSubstitutions`; `NoAttributes` declared before `Empty` (static initialization order).

## Consequences

- The synchronous resume after a handled command goes through `Dialogue.SignalContentComplete()`, because `Yarn.Dialogue.Continue()` does nothing when called from the command handler that triggered it.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/yarn-extension-points-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E12, one parser per thread.** The runner holds no `LineParser`: the static `YarnLineTextParser` keeps one per thread, made on first use, shared by every runner (commit `cf8cca874`). A parser shared by threads that parse at once mixed their lines.
