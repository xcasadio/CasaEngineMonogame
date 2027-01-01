# ADR-0625: An unknown value of a list and a non-public serialized property are refused

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/report-invalid-files/design.md` (D2, D3), approved by the author on 2027-01-01.

## Context

A number that names nothing (`"99"`) was read into an enumeration without a message. A property marked `[SerializedProperty]` but not public was neither saved nor reported.

## Decision

- A value of a list is read only when it is one of its values, by name or by number. For a `[Flags]` type, every combination of its values is accepted, the empty one included.
- The error names the field and the value.
- A marked property that is not public is refused at the first use of its type, like a public property without a public setter.

## Consequences

- A file that holds such a number is now reported: the entity policies, sampler states, input mappings, tiles and particle settings fail to load it, and a `[SerializedProperty]` value or a character setting is reported as the other unreadable values are.
- A number that names a value of the list is still read.
- A script that marks a non-public property now fails when its type is first used. None was found in the projects of the author on 2027-01-01, nor any file with an unknown number.
- No file format changes.
