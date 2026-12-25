# ADR-0480: An automation run exits with 1 as soon as a requested step is not done

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-audit-leftovers` (question Q4, findings S32-D1 and S28-D5); extends ADR-0232 (P5)

## Context

The exit code of an automated run of the editor was read from four message prefixes in a buffer of 256 lines: most failed
steps, and a failure pushed out of the buffer, exited with 0. A play smoke also returned before the other steps of the run, so
their options were ignored without a word, and a step that was still waiting when the run timed out was not named.

## Decision

- Every requested step that is not done gives exit code 1, unknown panel included. The editor remembers it outside the
  diagnostics buffer.
- Exit code 2 is kept for a timeout with no known missing step: at a timeout, once the world is loaded, each requested step that
  is not done is named and gives 1.
- A play smoke applies the selection, the panel and the logs filter before Play. Every other step option is named as
  incompatible with it and gives 1.
- Exit code 0 means that every requested step was done.

## Consequences

- A script that was green while a step was silently skipped now fails.
- Before the world is loaded no step has been tried: a timeout there stays 2.
- A new step option has to be added to `GameEditor.EnumerateAutomationSteps`, or a timeout and a play smoke will not see it.
- With `--keep-open` the exit code is still not set from the outcome.
