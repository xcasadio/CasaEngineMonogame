# Editor documentation (`docs/editor/`)

One line per document, grouped by theme. Each document starts with a header block (`Status`, `Verified against`, `Summary`, `Code`) and describes what the code contains; design that is not implemented lives in a sibling `<name>-design-notes.md` (ADR-0173). Decisions are in [../decisions/README.md](../decisions/README.md).

## Shell, history, input, viewport, preferences, remote control, panels, Play

<!-- docs-restructure: T4.9 -->

- [editor-workspace-layouts.md](editor-workspace-layouts.md) — Implemented. The fixed MGUI editor shell (menu bar, dock host, one persisted layout per project) whose Hierarchy, Inspector and Toolbox panels change their content with the active document, and how a document opens in it.
- [editor-history.md](editor-history.md) — Implemented. The global undo/redo system of the editor shell: one history stack per authoring context, grouping rules, dirty tracking, reversible content browser operations and how to plug a new panel in.
- [editor-inspector.md](editor-inspector.md) — Implemented. The component inspector of the entity panels and the material inspector show their properties in the MGUI inspector control: categories, search, one label column, reset, undo and saved folding; the other asset inspectors still use their own rows.
- [editor-message-boxes.md](editor-message-boxes.md) — Implemented. Every question and message of the editor is an MGUI message box shown one at a time over the editor desktop, and every modified document asks to save before its changes are lost. Also how the dialogs close.
- [editor-input-routing-architecture.md](editor-input-routing-architecture.md) — Implemented. The single input model shared by in-game views, editor viewports and MGUI: one raw snapshot per frame, routed per view by `InputRouter`, with the responsibility split between host, view manager, router, UI runtime and …
- [editor-2d-viewport.md](editor-2d-viewport.md) — Implemented. The world viewport can switch between a 3D perspective view and an orthographic 2D view with its own camera controller, tile grid, XY-constrained gizmo and persisted view state.
- [viewport-camera-controls.md](viewport-camera-controls.md) — Implemented. Mouse and keyboard controls of the editor 3D world viewport and of the demos' arc-ball camera, which share `ViewportCameraNavigation` and follow Unreal's perspective viewport.
- [world-viewport-hidden-entities-and-up-axis.md](world-viewport-hidden-entities-and-up-axis.md) — Implemented. The world viewport draws, marks and selects hidden entities without changing them, with a "Hidden entities" button and a "Visible in game" box that can be undone; its camera and grid follow the up axis of the world's space policy.
- [world-viewport-joints-and-attach-points.md](world-viewport-joints-and-attach-points.md) — Implemented. Attach points are empty named glTF nodes under a bone, or joints of the skin declared as such; the "Joints" button draws the bones and points of skinned models, the cited joints are highlighted, and the `bone` fields of cutscene actions and visual effects list the joints of the bound model.
- [world-viewport-cameras.md](world-viewport-cameras.md) — Implemented. The world viewport marks the cameras of the world with an icon that selects them, draws the frustum of the selected camera, previews what it sees in a corner and pilots it with undo and redo.
- [editor-preferences.md](editor-preferences.md) — Implemented. The per-user mouse and camera preferences of the editor viewports: the `Windows > Editor Preferences` panel and the `%APPDATA%/CasaEngine/editor.preferences.json` file with its keys, defaults and bounds.
- [editor-remote-control.md](editor-remote-control.md) — Implemented. How a running editor is driven from outside by the `casa-editor` command line or the `casa-editor-mcp` MCP server, and how start-up automation options run it unattended: commands, rules, options, exit code, security and limits.
- [audio-profiler-panel.md](audio-profiler-panel.md) — Implemented. A read-only "Audio" tool panel showing the audio backend statistics and one level meter per mixing bus, while editing and in play-in-editor.
- [texture-flipbooks-editor.md](texture-flipbooks-editor.md) — Implemented. The document of a `.textureFlipbooks` asset: flipbooks, named images, thumbnails from a model.
- [audio-mixer-panel.md](audio-mixer-panel.md) — Implemented. The document panel of a `.audioMixer` asset: bus faders, mute, solo, meters, output level history, effects, sends and ducking, with undo/redo and save, applied to the live mixer.
- [asset-documents.md](asset-documents.md) — Implemented. The read-only preview tab for media and unknown files, the `.texture` and `.staticModel` documents, the offline world writer, and the automation options that edit them.
- [play-in-editor.md](play-in-editor.md) — Implemented. Guide of the play session in the world viewport: start, pause and stop on a copy of the world, what the editor refuses while it runs, what is restored at the end, the remote commands and the `--play-smoke` automation.
- [play-in-editor-design-notes.md](play-in-editor-design-notes.md) — Design only. Possible follow-ups of Play-in-Editor that are not built: frame-step, eject camera, HUD in the viewport, source watcher with automatic build, "play from here".
- [gameplay-csproj-scaffolding.md](gameplay-csproj-scaffolding.md) — Partial. `CreateProject` generates a gameplay Visual Studio project (csproj, sln, starter code) that references the editor installation DLLs, wires the project settings and builds once. The NuGet migration (phase 2) is design …
- [gameplay-csproj-scaffolding-design-notes.md](gameplay-csproj-scaffolding-design-notes.md) — Design only. Phase 2 (NuGet reference instead of the machine-local props), positioning against other engines, and open risks of the gameplay project scaffolding. None of it is built; phase 1 is in the main document.
- [publish-game.md](publish-game.md) — Implemented. `File > Publish Game…`: the publication from the editor.
- [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md): choosing a script in the Inspector, File > Build Scripts, the reload chain and the Play rebuild.
- [editor-plugins.md](editor-plugins.md) — Implemented. The editor module of a project plugin: component details, panels, commands, asset types and viewport handles, how plugins are built and reloaded, and the limits (ADR-0407).
- [audio-editor.md](audio-editor.md) — Implemented. The three audio tools of the editor: the `.sound` document (Sound Inspector, preview, waveform), the `.audioMixer` document and the Audio panel; access, saving, undo and the `sound.*` remote commands.
- [editor-shell.md](editor-shell.md) — Implemented. The main window of the editor: project launcher, default layout, File, Edit, Windows, Tools and Help menus, global shortcuts, undo and redo, saving, saved layouts, the Logs and Editor Preferences panels and the start-up options.
- [world-editing.md](world-editing.md) — Implemented. Editing the open world: World Viewport toolbar and gizmo, Hierarchy, Inspector of the world, entity and components, undo, drops, save, and the remote commands.
- [viewport-component-handles.md](viewport-component-handles.md) — Implemented. Handles of a component in the World Viewport, and spline editing: points, tangents, markers, Inspector sections, shared asset saved with the project.
- [content-browser.md](content-browser.md) — Implemented. The Content Browser panel: folder tree, Grid and Details views, search, file and folder menus, undoable file operations, thumbnails, drag and drop, and what opening a file does.

## Timeline, 2D animation, graphs, cutscenes

<!-- docs-restructure: T4.10 -->

- [cutscene-editor.md](cutscene-editor.md) — Implemented. The editor for `.cutscene` assets: an action outliner, typed Inspector fields, structure editing, a timeline projection with placement in time, roles, the `Event` and `WaitSignal` actions and the entity gestures, and a transport-driven preview in an isolated world.
- [cutscene-editor-design-notes.md](cutscene-editor-design-notes.md) — Design only. Planned work for the cutscene editor that the code does not contain yet; the implemented editor is described in `cutscene-editor.md`.
- [timeline-playback.md](timeline-playback.md) — Implemented. The playback bar above a timeline (start, one image back or forward, play, end, loop, time, speed) and its keys.
- [timeline_control_architecture.md](timeline_control_architecture.md) — Partial. How `TimelineControl` is built: its sub-controls and grid layout, view state and time/screen transform, ruler ticks, item drawing, hit testing, selection, scroll and zoom; ideas not built are in the design notes.
- [timeline_control_architecture-design-notes.md](timeline_control_architecture-design-notes.md) — Design only. Ideas for the timeline control that the code does not contain: header action buttons, per-track mute, lock and visibility, a vertical hover guide and drag guides, a `ViewChanged` event, vertical zoom, multiple …
- [timeline-generic.md](timeline-generic.md) — Partial. The generic timeline control (tracks, items with a duration and a kind, edit policy, adapter, renderer, playback hook) used by the Animation2D editor and the Cutscene Timeline panel; the unbuilt parts are in the design …
- [timeline-generic-design-notes.md](timeline-generic-design-notes.md) — Design only. Parts of the generic timeline design that the code does not contain: richer track and edit types, per-domain adapters, playback controllers, extra snap modes, a public menu provider and the extraction to MGUI.
- [animation2d_editor_casaengine.md](animation2d_editor_casaengine.md) — Partial. The editor guide of the `.anim2d` document: the preview of the composed animation, the Inspector for the animation type and for the selected part, keyframe or event, the timeline panel with Play, Pause and Stop, and keyframe and event editing with undo, redo and save; corner tracks and collision keyframes are not shown or editable.
- [animation2d_editor_casaengine-design-notes.md](animation2d_editor_casaengine-design-notes.md) — Design only. Conceptual Animation2D model and editor ideas that the code does not contain: sprite library, clips, interpolation modes, parameterised events, source metadata, a versioned open JSON format, a runtime player, a …
- [graph_node_architecture_recommendation.md](graph_node_architecture_recommendation.md) — Partial. The generic node-graph control and document model exist in MGUI; The material graph is the one domain graph of CasaEngine; there is no generic layer. This document states the existing MGUI contract and the layering rules; the plan is in …
- [graph_node_architecture_recommendation-design-notes.md](graph_node_architecture_recommendation-design-notes.md) — Design only. Recommended, not yet built, integration of node graphs in CasaEngine: editor document, domain node library, runtime representation, dialogue graph as first slice, versions plan.

## Asset editors

- [material-graph-editor.md](material-graph-editor.md) — Partial. The document of a `.materialgraph` asset: nodes and wires, history, and what a save generates.
- [sprites-editor.md](sprites-editor.md) — Implemented. The document of a `.sprite` asset: a preview with the hotspot and collision shapes drawn over it, and an Inspector to edit the texture rectangle, origin, sockets and collisions, with undo, redo and save.
- [world-and-entities-editor.md](world-and-entities-editor.md) — Implemented. The document tab of a `.entity` asset: preview viewport, one-entity Hierarchy, Inspector with Add Component, save, undo, and the `entity_asset.*` remote commands.
- [assets-editor.md](assets-editor.md) — Implemented. How content gets into a project (importing files, what each kind of source produces, how the catalog is saved) and the `.texture` document: opening it, viewing the image, editing the sampler, saving, reloading and undoing.
- [skeletal-animation-editor.md](skeletal-animation-editor.md) — Implemented. The `.skeletonAnim` clip preview: the clip plays on a skinned character in the standard viewport, with Pause/Play, Mode (clip or blend) and Reset, and the Playback settings with undo; nothing is saved.
- [models-editor.md](models-editor.md) — Implemented. The Static model document of a `.staticModel` asset: 3D preview in a tab, Meshes inspector with the material of each mesh and sub-mesh, Save, Reload, undo, and what `.model`, `.glb` and `.gltf` files get in the editor.
- [materials-and-shaders-editor.md](materials-and-shaders-editor.md) — Implemented. The `.material` document: lit preview on a sphere, Inspector sections per material definition (Lit Diffuse, Unlit Texture, Lit PBR), undo, redo, save and reload, the static model slot override, and the `material.*` remote commands.
- [tilemaps-editor.md](tilemaps-editor.md) — Partial. The read-only document of a `.tileMap` (layer visibility, collision overlay, pan and zoom, Inspector rows) and the import of a Tiled map from the Content Browser.
- [particles-editor.md](particles-editor.md) — Implemented. The `.particle` document: preview, Particle Inspector, emitters, bursts, curves, gradients, undo, save and `particle.*` commands.

## UI Screen Editor

<!-- docs-restructure: T4.11 -->

- [ui-screen-editor/README.md](ui-screen-editor/README.md) — index of the UI Screen Editor documents.
- [ui-screens-editor.md](ui-screens-editor.md) — Partial. Guide of the UI screen editor: opening a screen, the four panels, saving, undo, remote commands and known defects.
