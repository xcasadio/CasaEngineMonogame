# Interruption d'un geste du gizmo et corps des descendants dans l'éditeur

## Why

Deux défauts constatés par la relecture de `6d5d9f277` (branche `fix/gizmo-undo-parent-child`), approuvés par l'auteur le 2026-12-24 : « oui aux trois, pousse puis corrige toute la liste ».

- Un geste du gizmo interrompu (Échap, Play, Ctrl+Z, commande à distance, fenêtre modale, changement d'onglet) laisse l'objet déplacé sans entrée d'historique : `CancelManipulation` oublie la session sans restaurer (`CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`). Play peut enregistrer cette pose.
- Dans l'éditeur, quand un parent bouge, le corps physique et la boîte des descendants restent à l'ancienne place : un composant physique ne réagit qu'à sa propre pose locale (`CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`).

## What Changes

- Un geste du gizmo est une édition en cours de l'historique (`IEditorInteractiveEdit`, comme les poignées d'ADR-0398) : toute interruption restaure la pose initiale, sans entrée.
- Une commande à distance qui modifie annule le geste avant de lire quoi que ce soit.
- La sauvegarde annule le geste avant d'écrire les documents.
- En aperçu d'édition, un changement de transform invalide les boîtes et replace les corps des descendants.

## Périmètre

Éditeur, et une notification interne du runtime limitée à la politique d'aperçu d'édition. Hors périmètre : reparentage, échelle propre d'un corps, comportement en Play, D9 à D25 de la revue.

## Capabilities

### New Capabilities

- `editor-gizmo-gestures`: interruption d'un geste du gizmo et suivi des descendants.

## Documentation Impact

- Engine: None, le comportement en Play ne change pas.
- Editor: `docs/editor/world-editing.md`.
- Architecture: `docs/architecture/world-editing.md`.
- Tutorials: None.
- ADR: ADR-0434, ADR-0435.
- Screenshots: None.
- Examples: None.
- Documentation validation: `check_docs_fast.py --strict`.
