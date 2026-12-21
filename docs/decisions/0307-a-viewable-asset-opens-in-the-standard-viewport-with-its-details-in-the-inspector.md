# ADR-0307: A viewable asset opens in the standard viewport, with its details in the Inspector

- **Status**: Accepted
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/archive/asset-preview-standardization-tasks.md` (summary; the full plan is in the history; decisions D1 to D9, taken with the author on 2026-12-11)

## Context

Verified on `main` at `62897f838`:

- The world (`GameEditor.cs:1598`), entity (`EntityAssetEditorPanel.cs:82`), material (`GameEditor.cs:4112-4122`), cutscene (`CutsceneAssetInspectorPanel.cs:1127`) and 2D animation (`Animation2dAssetInspectorPanel.cs:261`) documents show their content in a `WorldViewportPanel`: the editor camera of ADR-0089 (orbit, zoom, pan, fly, F to frame), the adaptive grid of ADR-0275. Their details and parameters are in the contextual Inspector (`ContextualDockPanelHost`, `GameEditor.cs:1792-1885`).
- Other documents draw their content in a view of their own, into a render target shown as a picture: the glTF preview and the `.staticModel` document (`ModelPreviewViewport`, a fixed three-quarter camera), the `.skeletonAnim` preview (`AnimationClipPreviewPanel`, a fixed camera), the particle preview (`ParticlePreviewViewport`, wheel zoom and a reset button), the sprite preview (`SpritePreviewViewport`, wheel zoom), the `.texture` document and the image previews (a picture). Most of them write their details in the view itself (the counts of a `.glb`, the metrics of a clip) and have no Inspector.
- The material document already shows that a view of its own can be reduced to a preview world: `MaterialPreviewViewport` builds the world, and a `WorldViewportPanel` shows it (`SetWorldOverride`, `SetEnvironmentOverride(PreviewEnvironmentFactory.CreateNeutralPreview(...))`).

## Decision

- **Rule.** A document of a viewable asset shows the asset in a `WorldViewportPanel` over a preview world, with the standard editor camera: perspective for 3D content, front 2D for 2D content (sprite, texture, image). The view frames the asset when it opens.
- **Details in the Inspector.** The details of the asset (header, counts, metrics) and its editable parameters are in the contextual Inspector of its `EditorDocumentKind`; read-only values are shown as fields that cannot be edited. The view shows only the content.
- **Commands above the view.** Playback commands (play, pause, restart, mode, loop) stay in a toolbar above the view: they are commands, not details.
- **Preview builders.** A `*PreviewViewport` class only builds and updates the preview world (`GetOrCreatePreviewWorld`); it no longer owns a render target or a picture once nothing shows them.
- **Images.** A `.texture`, an image (`png`, `jpg`, `jpeg`, `bmp`, `gif`, `tga`), a bitmap font page and a `dds` cube map are drawn on quads in the front 2D view; a cube map shows its six faces flat.
- **Exceptions.**
  - The UI screen designer (`.screen`) keeps its 2D layout view: it places elements, it does not look at an asset.
  - The tile map editor keeps its own 2D view with pan and zoom, used to paint tiles.
  - Audio has nothing to draw: the `.sound` document moves its parameters to the Inspector and keeps the waveform and Play/Stop; `wav` and `ogg` previews do the same (header in the Inspector, waveform and Play/Stop in the tab); the `.audioMixer` document stays as it is. A single preview plays at a time in the whole editor: starting one stops the one playing in another tab.
  - Text and binary previews stay read-only text views.
- **Future assets.** A new viewable asset type gets a document that follows the rule; an engine asset format without a document is out of the rule until it gets one.

## Consequences

- Every viewable asset is looked at with the same camera and the same controls as the world, and its details are found in the same place.
- ADR-0120 still holds for which files open and in which kind of document; its glTF and static model previews no longer use a fixed camera. ADR-0290 still holds for what the glTF preview draws.
- Each migrated document needs its own `EditorDocumentKind` value and Inspector definition; the enumeration only grows at its end.
- Values that change while the asset plays (clip metrics, particle counts) are refreshed in the Inspector without per-frame allocation.
- The automation options and snapshots of the migrated documents keep their effect and their diagnostics.
