# ADR-0177: AI agent guidance files, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-06)
- **Source**: `docs/tasks/archive/ai-guidelines-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/ai-guidelines-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan made `AGENTS.md` the single source of the rules of the AI agents, created the Claude Code mechanisms (rules, agents, skills, hooks) and introduced ADRs with a backfill. Its 27 tasks are done; the summary says it was merged into `main` at the request of the author. Most of its decisions are recorded in ADR-0030, ADR-0031 and ADR-0032. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P2**: No public API break without an explicit request; if unavoidable, `[Obsolete]` or an overload, and report it in the report.

## Consequences

- A public API break needs an explicit request, and a compatibility path (`[Obsolete]` or overload) when it is unavoidable.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/ai-guidelines-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **A working rule, not a code behaviour.** P2 cannot be checked against the code; no artefact of the repository shows it. The rule is written in `AGENTS.md` section 9.8, which is where it applies.

## Amendment of 2027-01-01: no compatibility path

- **Source**: decision of the author, 2027-01-01.

- **P2 is changed.** No `[Obsolete]` and no kept compatibility path. What is replaced is removed in the same task, and the break is reported in the report. A public API break still needs an explicit request. This replaces the compatibility path named in the Decision and Consequences sections above. The rule is written in `AGENTS.md` section 9.8.
- The `[Obsolete]` attributes already in the code are not removed by this amendment.
