# ADR-0186: Data-driven UI screen flow, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-10-31)
- **Source**: `docs/tasks/archive/data-driven-screen-flow-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/data-driven-screen-flow-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-03.md`

## Context

The plan (E1) made a project without a DLL open a XAML screen, bind a button to an action and change world by its data alone (commands in the `.uiscreen` envelope, `FirstScreenName` consumed). It was approved and finished on 2026-10-31; the branch was merged into `main` on 2026-10-31 at the author's request, without push. Its other decisions are recorded in ADR-0078. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: APIs introduced (exact names): `DataDrivenScreen` (sealed), `UIScreenCommandData` (enum with `Unknown`), fields of `UIScreenAsset`, `CommandFormatErrors` (a malformed value goes there, `UIScreenAsset.Load` does not throw because `AssetLoader` would swallow the exception), `UIScreenActionContext` (delegate-based context, no interface), `GameManager.OpenFirstScreen` (internal method, execution policy passed as a parameter), additive protected accessors `Asset` and `AssetFilePath` of `XamlUIScreenBase`, descriptor `CommandName` in `UIPropertyRegistry`. (ADR-0078 names `DataDrivenScreen`, the fields and `Unknown`, not the others.)
- **E4**: Execution details (T1.1 to T1.3): a malformed entry is not rewritten by a save of the envelope; a target on `close_screen` or `quit` and a non-focusable `default_focus` are refused at load; `Hide` during the list that closes the screen postpones `Dispose` to the end of the list; `open_screen` and `change_world` check the catalogue type (`uiscreen`, `world`); `FirstScreenName` under `UseExternalViewManagement`: nothing, tested before the view search; without an active view: exception (Runtime only).
- **E5**: Defects found by the smoke test of T2.2: the hidden modal stayed on top (MGUI raised the frozen window) so the top modal is put back in front in `Update`, before drawing; `CanCloseWindow="False"` leaves the close button: fixed in the XAML of the sample (`IsCloseButtonVisible="False"`); sample `Projects/SampleProject` without a DLL (menu, secondary screen, empty world, sound copied from `CasaEngine.Demos/Content/Audio`, `README.md`, test `EverySampleMenuScreen_PassesTheChecksOfADataDrivenScreen`).

## Consequences

- The names of the data-driven screen, command data, action context and first-screen APIs listed in E3 are fixed.
- Load-time refusals and execution rules of E4 constrain the command list of a `.uiscreen`, and the modal handling of E5 applies in `Update`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/data-driven-screen-flow-tasks.md`.
