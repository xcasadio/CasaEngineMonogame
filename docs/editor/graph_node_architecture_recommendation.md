# Architecture recommendation for node graphs in CasaEngine

> **Status:** Partial
> **Verified against:** `76fcbb6ca`
> **Verification:** code
> **Summary:** The generic node-graph control and document model exist in MGUI; CasaEngine has no graph editor, graph asset or graph compiler yet. This document states the existing MGUI contract and the layering rules; the plan is in the design notes.
> **Code:** `MGUI/MGUI.Core/UI/MGGraphControls.cs`, `MGUI/MGUI.Core/UI/Graph/`, `CasaEngine/Framework/Animations/IAnimationGraphNode.cs`

The follow-up recommendation (editor integration, dialogue domain, versions) is in [graph_node_architecture_recommendation-design-notes.md](graph_node_architecture_recommendation-design-notes.md).

## Facts verified in the repository

The repository contains a working V1 of the generic graph control in MGUI (the `MGUI/` submodule).

Verified elements:

- an `MGGraphView` control in `MGUI/MGUI.Core/UI/MGGraphControls.cs`;
- a model and services in `MGUI/MGUI.Core/UI/Graph/` (subfolders `Commands`, `Interaction`, `Model`, `Presentation`, `Rendering`, `Serialization`, `Validation`);
- a V1 guide in `MGUI/docs/graph-view-v1-guide.md`;
- a task plan in `MGUI/docs/Tasks/graph-tasks.md`;
- a `GraphViewDialogue` sample in `MGUI/MGUI.Samples/Features/GraphViewDialogue.xaml` and `GraphViewDialogue.xaml.cs`;
- dedicated tests in `MGUI/MGUI.Tests/Graph/`.

On the CasaEngine side, the repository has no equivalent layer for:

- business graph editors;
- business graph assets;
- generic graph compilers;
- a generic runtime graph pipeline for dialogue, material, shader or visual scripting.

No type of `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.EditorServices` or the demos references `MGGraphView`, `GraphDocument` or `GraphSerializer` (checked by text search).

Two other graph types exist and are not node-graph documents: `Graph<T, TK>` and `GraphBuilder` of the pathfinding code (`CasaEngine/Framework/AI/Graphs/`), and a private `Graph` class inside `AudioMixerAssetValidator`.

Exception: CasaEngine has a runtime animation graph base with `IAnimationGraphNode` and `AnimationController.PlayGraph` in `CasaEngine/Framework/Animations/`.

## Role of the layers

MGUI provides the generic graph control and its editing infrastructure: visual controls, the graph document and its models, undo / redo commands, structural validation, versioned JSON serialization, viewport navigation, selection, connections, comments.

```text
MGUI can display, edit, structurally validate and serialize a generic graph.
```

The business meaning of a graph (nodes, validation, data format) belongs to CasaEngine.Editor and the runtime, not to MGUI:

```text
CasaEngine.Editor decides which nodes exist, what they mean and how they are authorized in a given domain.
The runtime executes business data, not MGUI controls.
```

## Actual contract of the current MGUI base

### Public controls

- `MGGraphView`
- `MGGraphNode`
- `MGGraphPort`
- `MGGraphCommentBox`

### Model and services

- `GraphDocument`
- `GraphNodeModel`
- `GraphPortModel`
- `GraphEdgeModel`
- `GraphCommentModel`
- `GraphViewportTransform`
- `GraphCommandStack`
- `GraphSerializer`
- `GraphDocumentValidator`
- `GraphTypeCompatibilityService`

### Shape of the model

- `GraphNodeModel` carries a `NodeType` (no `TypeId`);
- the ports of a node are a single `Ports` collection (no `Inputs` and `Outputs` lists);
- `Properties` and `EditorMetadata` are `Dictionary<string, string>` (not `Dictionary<string, object>`);
- the serializer is called `GraphSerializer` (not `GraphDocumentSerializer`).

## Dependency constraints

```text
CasaEngine.Editor -> MGUI
CasaEngine.Editor -> CasaEngine runtime
```

To avoid: `MGUI -> CasaEngine`, `MGUI -> CasaEngine.Editor`, `MGUI -> CasaEngine runtime systems`. The business meaning of a node must not live in MGUI (CasaEngine material nodes, CasaEngine asset references, runtime execution of dialogue, shader or material compilation, gameplay logic).

The code does not break this rule today. Checked by text search in the submodule: no `.csproj`, `.props` or `.targets` file of `MGUI/` mentions CasaEngine; `MGUI.Core.csproj` references only `MGUI.MonoGame.Integration`, `MGUI.Rendering.Abstractions` and `MGUI.Shared`; no C# file of MGUI outside the tests and samples has a `using CasaEngine`. The only occurrences of the name are `InternalsVisibleTo("CasaEngine.Tests")` in `MGUI.Core` and `MGUI.Shared`, two text strings of a probe, and a doc comment in `MGUI/MGUI.Core/UI/Docking/Controls/MGDockHost.cs` ("CasaEngine's editor opens its documents that way"). Nothing enforces the rule at build time: it holds because no reference was added.

## Validation supported by MGUI

Structural validation is done by `GraphDocumentValidator` and `GraphTypeCompatibilityService`:

- direction compatibility (output to input);
- type compatibility;
- cardinality of the target port (`Single`);
- cycle prevention when `GraphDocument.DisallowCycles` is on;
- required ports left unconnected (`RequiredPortUnconnected`).

```text
MGUI validates the structure.
CasaEngine validates the business meaning.
```

## Serialization

MGUI has a versioned JSON serialization with migration (`GraphSerializer`, `GraphMigrationService`). This is the format of the generic editing document, not the format of the CasaEngine runtime assets.

## Rendering and performance

- edges are drawn centrally by the graph view: MGUI has no control class for a connection, only for the view, the node, the port and the comment box;
- edge geometry and culling exist in MGUI (`MGUI/MGUI.Core/UI/Graph/Rendering/`: `GraphEdgeGeometryCache`, `GraphBezierGeometry`, `GraphCullingService`, `GraphPortAnchorResolver`).

The cost of drawing a graph was not measured.
