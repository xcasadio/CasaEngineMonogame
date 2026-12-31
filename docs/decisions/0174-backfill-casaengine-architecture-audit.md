# ADR-0174: CasaEngine architecture audit for hosting a UI framework, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated undated)
- **Source**: `docs/tasks/archive/CasaEngine_architecture_audit_tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/CasaEngine_architecture_audit_tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan is an audit instruction (without refactor) on the ability of CasaEngine to host a UI framework of the MGUI / XAML kind (Screen, View, Surface, composition pipeline, input, editor, split-screen). It is made of nine phases without a status per task; its deliverables are the audit report and the refactor plan `CasaEngine_architecture_refactor_tasks.md`, whose eight CASA-ARCH tasks are finished. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: Target architecture to verify: the engine hosts an external or semi-external UI runtime and distinguishes Screen (navigation), View (runtime UI instance) and Surface (render target), with an explicit composition pipeline, input routing with focus and modal mode, several views, split-screen, world-space UI and editor panels; targeted model: `UIScreen`, `UIViewHost`, `UIView`, `UISurface`, `UIInputRouter`, `UICompositionService` (task 6.3).

## Consequences

- The Screen / View / Surface split and the named types of the targeted model frame the audit and the refactor tasks derived from it.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/CasaEngine_architecture_audit_tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **Names of the types.** No type is named `UIViewHost` or `UIInputRouter`. The roles of the targeted model are held by `RenderView.Host` (`IViewHost`, `IViewScreenBoundsHost`) and by `InputRouter` (`CasaEngine/Framework/Input/InputRouter.cs`).
