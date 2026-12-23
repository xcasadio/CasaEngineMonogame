# ADR-0395: Component handles in the world viewport

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-viewport-component-handles/design.md` (decisions 1, 2, 5, 6, 8 and 11), approved by the author on 2026-12-23

## Context

- The world viewport can only move whole components. A curve is edited point by point, and its points are data of an asset, not entities.
- The gizmo of an entity writes one history entry on release, but an abandoned drag leaves the entity where it was dragged.
- A plugin must be able to give handles to its own components. `CasaEngine.Editor` is an executable, `CasaEngine.EditorServices` is a library.
- The edited curve is a shared asset: several components, in several worlds, may use it. ADR-0077 already defines how a shared game mode edited from a world is saved.
- A consumer may rebuild generated entities after an edit, which is expensive and must happen once per gesture.

## Decision

- The contract and its registry (`IViewportHandleProvider`, `IViewportHandleTarget`, `IViewportHandleState`, `ViewportHandleProviderRegistry`) live in `CasaEngine.EditorServices/ViewportHandles/`. A component type has at most one provider; a component uses the provider of its nearest type. The runtime knows nothing of handles.
- The selected handle is a state of its own, beside the entity and component selection. Selecting a handle keeps its entity selected and selects its component.
- Mouse drags, actions, inspector fields and remote commands use one edit session. It captures the complete content before and after, moves by a total offset counted from the start, and gives **one history entry per gesture**, in the history of the world. A gesture that ends on the starting content gives none. Undo and redo put the captured content back, bit for bit.
- The end of the edit is notified before the entry is recorded, in the same synchronous call. A consumer therefore rebuilds in its next tick, never in the change notification, and outside the editor history.
- **Only the release of the button commits.** Escape, the loss of the input, undo, redo, another command, a save, the start of Play, a world change and the removal of the entity or of the provider cancel the gesture and put the starting content back.
- A shared asset edited through handles is changed in place and **written with the project save**, before the world, on the model of ADR-0077. The world is marked as modified. A failed write keeps the asset to save. Opening another world without saving puts the original content back.

## Consequences

- A plugin writes a provider without knowing the viewport, the gizmo or the history.
- One gesture is one complete change for its consumers, whatever the number of frames, and so is its undo.
- There is no separate save for a shared asset edited in the world, and the world file is rewritten even when only the asset changed.
- A curve changed from one world changes in every world that uses it; the inspector shows how many components of the open world use it.
- The history keeps two complete copies of the content per gesture, for at most 100 entries.
- A state that comes from a plugin keeps its assembly loaded: a reload is refused while such an asset is modified (`add-project-plugins`, task 4.4).
- Handles only move. Rotating or scaling a handle, selecting several handles, and handles in the entity editor and in the asset previews are deferred.
