# ADR-0576: The open documents survive the layout

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-protect-editor-documents/design.md` (D2), approved by the author

## Context

Resetting the dock layout replaced the docked tree only: open documents lost their tab but stayed open and modified in the editor. Loading a saved layout showed "Panel unavailable" instead of the tab of several kinds of documents. A saved layout stores the id and the title of each panel, not the file of its asset.

## Decision

- Resetting or loading the layout never closes an open document and never loses its content or its changes.
- Resetting docks every open document, docked, floating or auto-hidden, as a tab of the document area.
- Loading a layout opens, from their files, the documents it names that are not open. A panel whose document file is gone, or cannot be opened, is removed with a warning. An open document that the layout does not name is docked in the document area.
- The layout format does not change: the file is found from the panel id (catalog asset id, or the key of the project file path).

## Consequences

- Opening a project reopens the document tabs of its saved layout.
- A document that is not in the asset catalog, and whose panel id is made from an asset id, cannot be found again: its panel is removed with a warning.
- A tool panel floating at the time of a reset stays where it is.
