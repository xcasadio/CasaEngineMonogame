# ADR-0624: A remote command is not run after its client gave up, and the MCP server keeps its editor

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/make-remote-answers-truthful/design.md` (D3, D4), approved by the author on 2027-01-01.

## Context

A client that stopped waiting for a command left it queued, and the editor ran it later. `casa-editor` then returned the exit code of a missing editor. The MCP server, without `--pid`, chose the most recently started editor again at every call, so a second editor silently took over a session.

## Decision

- A request carries an optional `timeout_seconds`: how long the client waits. The editor waits the shorter of it and its own answer timeout. A command not started by then is never run.
- A command already started is not interrupted for a client that waits less than the editor does. The error says it may still complete. At the editor's own answer timeout (300 s), a command that spans several frames is abandoned, as before.
- The client waits a little longer than it told the editor (5 s), so that the editor's answer, which knows whether the command started, arrives first.
- `casa-editor` exits with 4 when the editor did not answer in time, and keeps 3 for an editor that cannot be reached.
- The MCP server keeps the editor of its first call, by process id, as it already does for a game. When that editor closes, the next call fails and says so, and the one after chooses again.

## Consequences

- A request without the field behaves as before, and an older editor ignores the field. The protocol version does not change.
- A client that closes its connection without reaching its timeout (an interrupted process, a cancelled MCP request) still leaves its command queued until that timeout.
