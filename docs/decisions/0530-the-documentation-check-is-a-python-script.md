# ADR-0530: The documentation check is a Python script

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: the author agreed on 2026-12-26 to replace `Tools/check-docs.sh` with its faster version

## Context

`Tools/check-docs.sh` checks the layout of `docs/` (ADR-0173, ADR-0389). It starts several processes per document and per link. On the author's Windows machine a full run on 2026-12-26 took 26 minutes, and longer when the machine is busy, so agents skipped it, interrupted it or replaced it by hand-made copies, as several notes under `docs/tasks/` record. A single-process Python port of the same checks does the same run in 25 seconds, with identical output apart from the order of the information lines.

## Decision

- `Tools/check_docs.py` replaces `Tools/check-docs.sh`, which is removed without a forwarding file. Run it with `python -I Tools/check_docs.py --strict`.
- It keeps the same options, violation kinds, output lines and exit codes. One intended difference: the `INFO-LINK` and `INFO-OUTSIDE` lines come out in sorted file order, where the shell script printed them in an order that changed from run to run.
- The check now depends on **Python 3.12 or later** (`os.DirEntry.is_junction`), standard library only. `git` is still used to read the ignore rules; `rg`, `fd`, `awk` and `bash` are no longer needed by this check.
- Where ADR-0173, ADR-0389 or an older record names `Tools/check-docs.sh`, read `Tools/check_docs.py`. Those records are not rewritten; audits, archived plans and validation notes keep the old name.

## Consequences

- The full check can be run after every documentation change.
- A machine without Python 3.12 cannot run it; the script says so and exits with a non-zero code.
- `.ignore`, `.rgignore` and `.fdignore` files are not applied; the script warns when it sees one.
- File names are looked up case-insensitively, as Git Bash does on Windows. On a case-sensitive system a link with the wrong case would not be reported.
