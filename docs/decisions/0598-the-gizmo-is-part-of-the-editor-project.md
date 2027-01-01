# ADR-0598: The gizmo is part of the editor project

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/recreate-editor-gizmo/design.md`, decision D1, approved by the author on 2026-12-31; option C of `docs/audits/gizmo-audit.md`

## Context

- The gizmo was a separate library, `GizmoTool`, adapted from an XNA component: it read the mouse itself, kept its own selection and raised events that a game component of the editor turned into changes of the objects.
- It had one host, the editor. It needed a second interface, `ITransformable`, and an adapter for each object.

## Decision

The gizmo lives in `CasaEngine.Editor/Runtime/TransformGizmo/`, namespace `CasaEngine.Editor.Runtime.TransformGizmos`. The `GizmoTool` project, `TransformGizmoComponent` and `GizmoTransformableAdapter` are removed. It moves `ITransformableObject` directly; `TransformGizmo` holds its state in one place, and the viewport controller keeps the history, the component handles and the choice of the objects.

Alternative: keep the library and repair it, or move it first and repair it afterwards (options A and B of the audit). Not taken: the calculation, the picking and the drawing were all replaced.

## Consequences

- The editor solution has one project less. The assembly `GizmoTools` and its public types no longer exist.
- `GizmoMode`, `TransformSpace` and `PivotType` are public types of the editor assembly.
- The calculation and the layout are tested without a graphics device.
