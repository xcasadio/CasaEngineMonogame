# ADR-0485: One debug tool registry per game, general commands, removal at compile time

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-debug-tools-foundation/design.md` (D1, D8, D11), approved by the author on 2026-12-25

## Context

A game and an agent need one way to reach debug features. The editor keeps one hosted `CasaEngineGame` for the edited world and for play mode, and a play session loads game code that must be able to unload. The editor MCP server makes one tool per editor command. A published game must not carry the tools.

## Decision

- Each game holds its own `DebugToolRegistry`. A tool is one object of one of six kinds (toggle, number, choice, vector, readout, action). The registry is the only path that writes a tool, and validates every value.
- What is added during a session leaves at its end, and the other tools get back their values from before it.
- Remote access uses four general commands (`debug.list`, `debug.get`, `debug.set`, `debug.run`), not one command per tool.
- The MSBuild property `CasaEngineDebugTools`, true by default, removes `Framework/DebugTools/Internal` from the build when false. The public types stay.

## Consequences

- A new tool needs no change to the menu, the editor panel or the MCP server.
- A static registry is excluded: it would keep tools of an unloaded game assembly and mix editor and play.
- A seventh kind means a change of the engine.
- A build without tools keeps the registry type, so a game assembly built with the tools loads; its registrations do nothing.
- The property has to be passed globally when publishing.
