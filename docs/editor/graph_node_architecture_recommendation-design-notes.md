# Architecture recommendation for node graphs: design notes

> **Status:** Design only
> **Verified against:** `76fcbb6ca`
> **Verification:** code
> **Summary:** Recommended, not yet built, integration of node graphs in CasaEngine: editor document, domain node library, runtime representation, dialogue graph as first slice, versions plan.
> **Code:** none yet in CasaEngine (`CasaEngine.Editor`); the MGUI baseline is in `MGUI/MGUI.Core/UI/Graph/`

Actual state and MGUI contract: [graph_node_architecture_recommendation.md](graph_node_architecture_recommendation.md). Verification: no domain graph type, editor graph document or dialogue runtime exists in `CasaEngine`, `CasaEngine.Editor` or `CasaEngine.EditorServices` (only `MGGraphView` and the MGUI `GraphDocument` model exist).

## Role of CasaEngine.Editor (target)

CasaEngine.Editor must give the graph a domain meaning in the tools:

- opening an asset in a graph editor;
- the node library of the chosen domain;
- the domain validation;
- the interactions with the Asset Browser, the properties and the editor documents;
- saving the domain data format.

The CasaEngine runtime must not run the MGUI UI. It must consume either compiled data produced from the editing graph, or a domain-specific runtime representation.

## Domain validation to add

The domain validation remains to be done for each domain:

- presence of a mandatory input node;
- presence of a valid domain output;
- resolvable asset references;
- semantic constraints specific to the domain;
- ban of some editor-only nodes in the runtime data.

## Recommended serialization

- use `GraphSerializer` for the persistence of the working document in the editor;
- then define, on the CasaEngine side, either an asset that encapsulates this document, or a transformation step to a dedicated domain format;
- do not make the runtime depend on MGUI UI controls.

Any CasaEngine extension must keep the central rendering of edges and must not reintroduce one element per edge.

## What must not be relaunched as a V1 work item

Creation of `MGGraphView`, of the base document model, of the base undo / redo, of the base JSON serialization, of the reference Dialogue Graph sample and of the base tests of the MGUI graph: these building blocks exist in MGUI.

## What remains to implement in CasaEngine

### Editor needs

- a CasaEngine document type to open a graph in the editor;
- a way to bind an asset or a document to `MGGraphView`;
- a domain node library for a first domain;
- a domain validation usable in the editor UI;
- a minimal integration with the properties and the saving.

### Runtime needs

- a runtime representation specific to the chosen domain;
- a transformation from the edited document to this representation;
- a runtime execution or evaluation if the domain requires it.

## Recommended domain for the first integration

The recommended first slice is a simple dialogue graph. Why:

- the repository contains a `GraphViewDialogue` sample in MGUI;
- dialogue requires fewer low-level dependencies than a material or shader graph;
- the domain allows validating the full cycle editing -> validation -> saving -> runtime transformation;
- it allows proving the editor integration without touching the rendering pipeline.

This choice must stay bounded. The first goal is not: a complete material graph, a shader graph, a general-purpose visual scripting, a complete behavior tree, a complete animation integration.

## Special case of animation

Animation is not a blank domain: CasaEngine has a runtime representation of an animation graph in `CasaEngine/Framework/Animations/` (`IAnimationGraphNode`, `AnimationController.PlayGraph`). An animation graph editor added later will have to:

- either produce objects or data compatible with `IAnimationGraphNode` and the existing runtime;
- or introduce a new representation explaining explicitly how it replaces or migrates the existing one.

An animation editor disconnected from this runtime base must not be designed.

## Recommended plan by versions

### Version 1

Take the current MGUI foundation as the official baseline: reimplement nothing in MGUI on the scope already delivered; rely on `MGUI/docs/graph-view-v1-guide.md` and `MGUI/docs/Tasks/graph-tasks.md`; check that the future CasaEngine integration consumes the real exposed types.

### Version 2

First CasaEngine.Editor integration on a simple dialogue graph: open a dialogue document or asset, display and manipulate it through `MGGraphView`, provide a minimal palette of domain nodes, display the domain validation errors. Deliverable: a first usable domain graph editor; no generic multi-domain compiler; no global node plugin system.

### Version 3

Runtime transformation of the same domain: convert the edited document into dialogue runtime data, load and run it in the domain runtime, prove the minimal editor / runtime round trip. Deliverable: a complete vertical chain on a single domain.

### Version 4

Extend the pattern to a second domain only after the first one is validated. Recommended order:

1. dialogue;
2. animation if the integration cleanly reuses the existing runtime;
3. behavior tree or another logic domain;
4. material / shader graph only if the compilation and preview pipeline is clearly bounded.

## Recommended architecture

- MGUI side: keep the existing foundation without adding CasaEngine semantics to it.
- CasaEngine.Editor side: an adaptation layer between the editor assets or documents, the MGUI `GraphDocument`, the domain node library, the domain validation and the editor presentation state.
- CasaEngine runtime side: run a dedicated domain representation, possibly compiled from the editing document.
- In the medium term: if a real need appears to reuse the graph model outside MGUI without the UI layer, an extraction of the model to a neutral assembly could be studied. It is not a prerequisite.

## Final recommendation

```text
1. accept the MGUI V1 foundation already present as the official base;
2. integrate a first domain in CasaEngine.Editor;
3. produce a runtime representation of the same domain;
4. extend to other graphs only after a first complete vertical slice is validated.
```
