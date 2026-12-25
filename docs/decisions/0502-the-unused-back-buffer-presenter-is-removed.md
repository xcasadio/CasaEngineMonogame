# ADR-0502: The unused back buffer presenter is removed

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-runtime-core-audit-majors` (task 4.4, finding D3 of `docs/audits/retrodoc-review-cameras-and-views.md`)

## Context

`BackBufferPresenter` never filled the bars of `PresentMode.Fit`, did not crop in `Fill`, and did not put the GPU state
back. In the engine only a test built it. `PresentMode` had no other user. A read-only search of the game projects, on
all their branches, found no use of either type. ADR-0048 had deferred wiring the presenter.

## Decision

Both public types are removed, without an `[Obsolete]` step. `VirtualResolutionPresenter` is the presenter that puts a
view in the window.

## Consequences

- Code outside the known projects that used one of the two types no longer compiles; it can write its own
  `IViewPresenter`.
- The wiring that ADR-0048 deferred is abandoned; a non-integer fit is served by the buffered mode of the virtual
  resolution (ADR-0087).
