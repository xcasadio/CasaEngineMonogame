# ADR-0218: Package alignment after the MGUI submodule update, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-13)
- **Source**: `docs/tasks/archive/mgui-package-alignment-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/mgui-package-alignment-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-07.md`

## Context

After the update of the MGUI submodule (commit `72394285`), the plan restores, compiles, tests and launches the editor: package versions aligned on MGUI, FontStashSharp pinned, brush namespaces renamed, test packages and `dotnet-mgcb` tools aligned. Tasks T1.1 to T1.6 are done and the final check is CONFIRMED. The summary does not state the merge; the triage report notes a merge into `main` on 2026-09-14, not pushed. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D1**: Align the MonoGame packages of `Directory.Packages.props` (root) on MGUI: `MonoGame.Framework.DesktopGL` and `MonoGame.Content.Builder.Task` at 3.8.5.1, `MonoGame.Extended` and `MonoGame.Extended.Content.Pipeline` at 6.1.1. Source: the author's request ("fix the versions").
- **D3**: Align the test packages on MGUI: `Microsoft.NET.Test.Sdk` at 18.10.0, `xunit.runner.visualstudio` at 4.0.0; `xunit` stays at 2.9.3.
- **D4**: Move the 5 `dotnet-mgcb*` tools of the 7 manifests at the root to 3.8.5.1; downloading from nuget.org is accepted.
- **D5**: Pin `FontStashSharp.MonoGame` at 1.5.7 in `MGUI/Directory.Packages.props`, instead of the floating `1.*`; the root stays at 1.5.7 and the CasaEngine code is not modified.
- **E1**: Revision 2 (2026-09-13): the author rejects proposal P1 of the first version of the plan (root at `FontStashSharp.MonoGame` 1.6.0) in favor of a pin at 1.5.7 in MGUI (D5 to D7); the pin goes in T1.2, before the namespace renaming (T1.3). Cause of the editor crash (`MissingMethodException` on `FontSystem.GetFont(Single)`): two versions of FontStashSharp resolved in the projects (1.5.7 at the root, 1.6.0 through the `1.*` of MGUI), `DynamicSpriteFont` signature in 1.5.7 against `SpriteFontBase` in 1.6.0.

## Consequences

- `FontStashSharp.MonoGame` is pinned at 1.5.7 in MGUI rather than floating, so that a single version is resolved with the root.
- The root `Directory.Packages.props` and the `dotnet-mgcb*` tools of the 7 root manifests follow the versions listed in D1, D3 and D4.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/mgui-package-alignment-tasks.md`.
