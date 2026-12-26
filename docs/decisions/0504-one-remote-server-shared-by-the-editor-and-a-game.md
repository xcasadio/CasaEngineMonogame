# ADR-0504: One remote server shared by the editor and a running game

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-standalone-debug-remote/design.md`, D1 to D3

## Context

The remote server, its command registry and the `debug.*` commands lived in `CasaEngine.Editor`. A game run without the editor could not be reached, and the protocol project, which the command line references, does not know the engine.

## Decision

- The server, the dispatcher, the call, the registry, the discovery handling and the `debug.*` commands live in a project of their own, `CasaEngine.Remote`, which references `CasaEngine` and the protocol project. The editor and a game use it; `CasaEngine` shows it its internals.
- A command names its target explicitly: the editor by default, or a game.
- While a game keeps its debug tools off, its access refuses every command at its entry, reads included, and ends those still waiting. Three are named as served: `game.status`, which says that the tools are off, and the two of the protocol, `editor.hello` and `commands.list`. A command added later is refused without more work. The commands of the editor do not change. *Rejected*: serving the reads and `debug.set` while off, to turn things on again from outside.
- A game opens the access only when the environment variable `CASAENGINE_DEBUG_REMOTE` is `1`, and references the project only in a build with the debug tools, so the published game carries neither the assembly nor a pipe.

## Consequences

- A host gives the shared commands a small interface (`IDebugRemoteHost`), and may give a guard around commands (`IRemoteCommandGuard`), which the editor uses for gizmo drags.
- The command line, the MCP server and the protocol project keep their names, which still say "editor".
