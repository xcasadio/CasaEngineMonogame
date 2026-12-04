# ADR-0279: The screen preview holds the bitmap fonts a screen declares

- **Status**: Accepted
- **Date**: 2026-12-03
- **Source**: this chantier: `ai-agent/tasks/screen-preview-fonts-tasks.md` (decision D1 of the author, 2026-12-03; proposals P1 to P4, approved with the plan), branch `chantier/screen-preview-fonts`. Follows ADR-0079 (a data-driven screen holds the bitmap fonts of its `fonts` field) and ADR-0277 (the screen preview at the chosen window size).
- Renumbered from ADR-0176 on 2026-12-04 when origin/main was merged (its ADR-0176 is another decision)

## Context

- At runtime, `DataDrivenScreen` holds each font of its envelope's `fonts` field through `UIFontRegistry.Acquire`, after resolving its name or id in the catalogue as a `fnt` asset (`GameManager.FindFontAsset`); the registry gives every held font to the text engines attached to it, and a text element names its family in `FontFamily`.
- The editor never read `fonts`. Its desktop text engine holds one family, `JetBrainsMono`, the default font of the editor, and the screen preview is built on that desktop. A screen written for a bitmap font was therefore previewed in another font: its texts, placed in design pixels for the narrower bitmap font, ran into each other.
- The editor has a game runtime (`HostedEditorGameAdapter`, a `CasaEngineGame`) with its own `UIFonts` registry, initialized when the editor starts, before any screen is opened.

## Decision

- **The preview holds the fonts of the shown screen.** `UIScreenPreviewFonts` (`CasaEngine.EditorServices`) resolves each name of `fonts` as the game does and holds it on a registry. Showing another screen holds its fonts first, then gives the former ones back, so a font both screens use stays registered. Closing the preview panel gives them all back.
- **The registry is the editor runtime's.** The editor attaches its desktop text engine to `HostedEditorGameAdapter.UIFonts` once, when the first screen preview is created, so the held families resolve in the preview.
- **A font that cannot be held does not stop the preview.** Each failure is logged and written on the preview's status line; the texts of that family keep the editor's font.

## Consequences

- A screen is previewed with the font widths it is laid out for.
- The held families are registered on the editor's global text engine: a project font whose family were named like an editor family (`JetBrainsMono`) would replace it while held.
- Elements that the code of a game shows or hides at runtime are still all shown: the editor does not run that code, and a screen's XAML has to give its starting state.
- The width of a text in a bitmap font has no GPU-free test (a bitmap font needs a texture); it was checked in the editor.
