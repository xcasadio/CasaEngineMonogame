# ADR-0520: The unused dynamic script compiler is removed

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the author's approval of the report on the three projects of the `Compiler` solution folder (2026-12-25); defect D6 of `docs/audits/retrodoc-review-scripting-and-coroutines.md`

## Context

`CasaEngine.DotNetCompiler` compiled a C# fragment with Roslyn in memory, loaded it and ran it by reflection. It was listed in `CasaEngine.Editor.MonoGame.sln`, no `.csproj` referenced it and nothing called it, neither in this repository nor in the game repositories searched by text on 2026-12-25. The script part of `CasaEngine.Compiler` (`IDynamicScriptController`, `IDynamicScriptParameter`, `CallArguments`, `ParameterArgument`, `Errors/`, `Results/`) was used by that project only.

The other part of `CasaEngine.Compiler`, `Dialogue/`, is used: the tests of this repository and the Alundra converter call `YarnDialogueCompiler`.

## Decision

- Delete the project `CasaEngine.DotNetCompiler` and its solution entry.
- Delete the script part of `CasaEngine.Compiler`. Keep `Dialogue/`, the project name and its namespace.
- No `[Obsolete]` step.

## Consequences

- Gameplay scripts are compiled one way only: `dotnet build` of the gameplay project (`EditorScriptBuildService`, and `EditorPluginBuildService` for editor plugins).
- Public types of the namespaces `CasaEngine.Compiler`, `CasaEngine.Compiler.Errors`, `CasaEngine.Compiler.Results` and of the deleted project disappear. `CasaEngine.Compiler.Dialogue` is unchanged.
- The package `Microsoft.CodeAnalysis.CSharp` stays: `CasaEngine.Tests` references it.
- The code is in the history: `git show a06f65a39:CasaEngine.DotNetCompiler/DotNetDynamicScriptController.cs`.
