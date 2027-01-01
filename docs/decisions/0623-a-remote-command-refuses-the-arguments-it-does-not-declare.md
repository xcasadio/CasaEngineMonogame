# ADR-0623: A remote command refuses the arguments it does not declare

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/make-remote-answers-truthful/design.md` (D2), approved by the author on 2027-01-01.

## Context

The input schema of each remote command says `additionalProperties: false`, but only some commands compared the arguments with it (`refusesUnknownArguments`). `entity.create` with `parent` instead of `parent_id` created the entity at the root and answered success.

## Decision

The dispatcher refuses, before the command reads anything, every argument that the schema of the command does not declare. The choice per command is removed. The error names the refused argument and the accepted ones.

## Consequences

- A script that sent a useless or misspelt argument now fails. This is a change of behaviour.
- A command must declare every argument it reads: a test compares the sources with the schemas.
- The arguments of nested objects are not checked by this rule.
