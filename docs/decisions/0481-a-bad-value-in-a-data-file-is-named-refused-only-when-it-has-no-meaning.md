# ADR-0481: A bad value in a data file is named, and refused only when the object has no meaning without it

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-runtime-core-audit-majors` (task 3.1, S09-D1; answers of the author in `proposal.md`)

## Context

A missing key reached `JsonHelper` as a null token, so the message was "Value cannot be null" or a null reference, with no key and no object (audit S09-D1). Some world, entity and camera keys were read without any check.

## Decision

- A value without which the object has no sense (an identifier, a type, a designated asset) is refused: the exception names the key, the value when there is one, and the object.
- Any other missing or wrong value takes its default, with one warning per load that names the key and the object.
- A number or a name that is not in an enumeration is a wrong value.
- The reads are internal to the engine (`JsonHelper.ReadRequired`, `ReadOptional` and their enum forms), next to the public readers, whose signatures do not change.

## Consequences

A file that was refused for a missing optional key now loads, with a warning. Readers that do not use the new forms keep the old messages; they are converted when their data is touched.
