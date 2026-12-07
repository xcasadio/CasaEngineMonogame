# UI Screen Editor

## Objectif

Créer un éditeur de screens MGUI intégré à CasaEngine avec un modèle de document dédié, une prévisualisation runtime reconstruite depuis ce document, et une sérialisation XAML comme format principal.

## Périmètre

- édition d'un screen UI MGUI comme asset CasaEngine
- preview temps réel dans l'éditeur
- hiérarchie des contrôles
- inspector de propriétés
- sauvegarde et rechargement via XAML
- fondations pour sélection visuelle, drag and drop, resize et guides

## Non-objectifs v1

- édition directe des instances runtime MGUI comme source de vérité
- support complet de tous les scénarios XAML avancés dès la première version
- design surface avancée complète dès les premières tâches
- couplage à un screen concret ou à un seul workflow d'éditeur

## Documents de suivi

- backlog d'implémentation V1 (terminé) : `docs/tasks/archive/SCREEN_EDITOR_IMPLEMENTATION_TASKS.md`
- backlog de refactor post-V1 : `docs/tasks/SCREEN_EDITOR_REFACTOR_TASKS.md`
- évaluation de performance de la preview : `docs/audits/ui-screen-editor-perf-assessment.md`
- les documents d'architecture et de cadrage vivent dans ce dossier (`architecture.md`, `architecture-entry-points.md`, `screen-authoring-conventions.md`, `xaml-support-matrix.md`)

## Documents

- [architecture.md](architecture.md) — Partial. Layered architecture of the UI screen editor: screen asset, document model, XAML parser/serializer, preview builder, editor services and MGUI panels, with the allowed and forbidden dependencies. The deferred V1 …
- [architecture-design-notes.md](architecture-design-notes.md) — Design only. V1 decisions of the UI screen editor architecture that were deferred and are not built, moved out of architecture.md.
- [architecture-entry-points.md](architecture-entry-points.md) — Implemented. Map of the existing code the UI screen editor sits on: asset catalog and project session, serialization patterns, panels and view hosts, the MGUI XAML parser, and the CasaEngine runtime UI.
- [screen-authoring-conventions.md](screen-authoring-conventions.md) — Implemented. How to author a CasaEngine UI screen: the `.uiscreen` envelope and its XAML, naming, structure, image sources, bindings, design-time data, and the editor workflow.
- [xaml-support-matrix.md](xaml-support-matrix.md) — Partial. What the UI screen editor's XAML parser and serializer support, preserve and do not model, including the lossless open/save guarantees. Post-V1 candidates are in the design notes.
- [xaml-support-matrix-design-notes.md](xaml-support-matrix-design-notes.md) — Design only. Post-V1 candidates for the UI screen editor's XAML support (structured property elements, styles, editable bindings, templates), not built.
