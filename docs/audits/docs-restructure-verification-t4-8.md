# Documentation restructure: verification against the code, t4-8

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| data-driven-screens.md | Implemented | Envelope fields, action types and validation errors, FirstScreenName flow, startup cutscene key, AnyKey, repeat defaults, tests and samples | 2 wording fixes | 0 | The "measured" / "not run" statements of the Limits section (one block note) |
| asset-handles-and-bitmap-fonts.md | Partial | AssetContentManager API, collection at world change, Detach cascade, UIFontRegistry | 0 | Next steps (3 items) | 0 |
| save-games.md | Implemented | Formats, limits, slot-name regex, statuses, storage, demo | 0 | 0 | 0 |
| component-persistence.md | Implemented | Load order, UnresolvedComponent, supported types, sample | 1 added detail (case-insensitive type lookup) | 0 | 0 |
| demos-main-menu.md | Implemented | Env variables, input mapping, themes, controls | Theme table (3 missing demos, exact titles) | 0 | 0 |
| demos-check-notes.md | Implemented | Keys, env variables, defaults, file paths | R key behaviour (also restarts) | 0 | 0 |
| casaengine-mgui-backend.md | Implemented | Types, tests, runtime/editor bootstrap, MGUI doc sections | 0 | 0 | Manual visual validation pending |
| casaengine-mgui-backend-extensibility.md | Partial | Layers, Apos factory, clip executors, descriptor, overlay stage | View registration claim, NvgSharp "package reference" | Vector overlay sample and acceptance item | 0 |

## data-driven-screens.md

- Corrected: "now opens that screen" and "gains nine optional fields" reworded to current-state sentences (`GameManager.OpenFirstScreen`, `UIScreenAsset.LoadCommandFields`).
- Unverified: all Launcher / headless-desktop measurements (frame counts, pixel values, timings) and "has not been run" remarks: a run cannot be repeated from the code. One note at the top of Limits states it.
- Unverified (not re-checked): the details of the Video element and of the cutscene Ended-state semantics were checked only for existence of the code (`DataDrivenScreen.SkipVideos`, `CutsceneDirector.Ended`), not line by line.
- History removed: "This predates the actions above and is unchanged."

## asset-handles-and-bitmap-fonts.md

- Moved: "Next steps" to `asset-handles-and-bitmap-fonts-design-notes.md`.
- Corrected: "any more" wording; game-lifetime limit now points to the design notes.
- History removed: none beyond the above.

## save-games.md

- Confirmed against `CasaEngine/Framework/SaveGames`; header added only.

## component-persistence.md

- Corrected: type lookup is case-insensitive (`ElementFactory.FindTypeByName`).

## demos-main-menu.md

- Corrected: theme table lacked `Rigid-part character`, `Colour pipeline demo`, `PBR material demo`; titles now exact (`DemosGame.LoadContentPrivate`).
- History removed: "no longer use them".

## demos-check-notes.md

- Corrected: R (`Cutscene.Reset`) puts the actor back and restarts the cutscene (`CutsceneMoveToDemo.PlayFromStart`).
- History removed: "These notes replace the .md files that used to sit beside the demos."

## casaengine-mgui-backend.md

- Unverified: manual visual validation of `UIOverlayDemo`, `WorldSpaceUIDemo`, editor launch.
- History removed: "before" byte counts, "now", "removed" narrative reduced; "Validation executed" renamed "Build and test commands".
- Unverified (numbers): the allocation byte counts (1112, 112, 304) were not re-measured.

## casaengine-mgui-backend-extensibility.md

- Corrected: runtime does not own view registration (`RegisterView` only checks its argument, ADR-0097); NvgSharp is a project reference, not a package reference (`CasaEngine.Editor.csproj`).
- Moved: vector overlay sample and the matching acceptance checkpoint to `casaengine-mgui-backend-extensibility-design-notes.md` (no focus overlay type exists; the canvas contract was removed).

## Decisions without ADR

None found in the removed passages.

## Index lines

- [asset-handles-and-bitmap-fonts-design-notes.md](../engine/asset-handles-and-bitmap-fonts-design-notes.md) — Planned follow-ups of the counted asset handles: per-map freeing of audio and environment assets, persistent UI root, async loading.
- [casaengine-mgui-backend-extensibility-design-notes.md](../engine/casaengine-mgui-backend-extensibility-design-notes.md) — Unbuilt validation and acceptance items of the extensible UI backend (editor vector overlay sample).
