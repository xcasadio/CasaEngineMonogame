# ADR-0246: XAML runtime bridge for MGUI screens, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated 2026-09-20)
- **Source**: `docs/tasks/archive/xaml-runtime-bridge-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/xaml-runtime-bridge-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan loaded an MGUI screen at runtime from a pair "JSON envelope + `.xaml`" (author's rule: UI and controls are defined in XAML), then migrated the ten screens of the repository. Thirteen tasks are done or awaiting a manual test, the closing verifier returned CONFIRMED (no P0 to P2 finding); `UIScreenLoader` and `XamlUIScreenBase` were added, the ten screens declare their tree in XAML, an editor route `.uiscreen` was added and four legacy `.screen` files were deleted. The summary does not state a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D9**: Resolution of `SourceXamlFile`, in this order (as `screen-authoring-conventions.md` section 1): relative to the envelope, then relative to `EngineEnvironment.ProjectPath`; explicit failure if neither exists (deduced).
- **D12**: The four legacy `.screen` files are deleted with their catalog entries (T0.5), not converted (dead data, already replaced by the C# screens); the constant `FileNameExtensions.Screen` and its route are not removed (public API, see O6) (author).
- **E2**: T0.1: the loader takes over the path resolution of `UIScreenPreviewPanel` (throws a `FileNotFoundException` early) rather than that of `UIScreenEditorSession` (silent on a wrong path); empty or not found `SourceXamlFile`: exception naming the asset and the paths tried; an unknown `ThemeName` does not make the load fail.
- **E8**: T0.4: extension constant for `.uiscreen` added next to `Screen = ".screen"` and route to `TryOpenUIScreenAsset` added in `GetAssetDocumentRoutes` (`GameEditor.cs`), purely additive; the `.screen` route is kept (removing a route is a break; `TryLoadUIScreenAsset` requires `source_xaml_file`, so a legacy `.screen` remains refused); no test added (private method of an editor type not instantiable without a window or a graphics device, making it reachable would be a refactor out of scope), manual verification.
- **E16**: T4.1 and O2: the XAML of `DialogueScreen` (engine screen) is an embedded resource (`EmbeddedResource`) of the `CasaEngine` assembly, by precedent (MGUI embeds `BuiltInThemes.xaml` and `BuiltInControlTemplates.xaml` and reads them with `GeneralUtils.ReadEmbeddedResourceAsString`); no per-project override mechanism built; `BuildWindow(MGDesktop)` kept (the five `DialogueScreenLayoutTests` pass without rewriting); `Width`/`Height` on a XAML `Window` pin the preferred size, so `MinHeight="150"` is declared instead (trick, recorded in G3 of the gaps report); trap `--` in an XML comment caught by `Strict` (`ReadForValidation`).

## Consequences

- The `.screen` route and the constant `FileNameExtensions.Screen` are kept as public API, and a legacy `.screen` remains refused by `TryLoadUIScreenAsset` because it requires `source_xaml_file`.
- The XAML of `DialogueScreen` is an embedded resource of `CasaEngine`, and no per-project override mechanism is built.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/xaml-runtime-bridge-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E16, the dialogue window.** `DialogueScreen.xaml` declares `Height="150"` and no `MinHeight`: the workaround was removed once MGUI closed the gap (commit `de5233517`).
- **Project override.** The absence of an override mechanism was changed by [ADR-0038](0038-game-screens-are-assets-bound-to-view-models.md).
