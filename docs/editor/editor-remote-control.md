# Editor remote control and automation

> **Status:** Implemented
> **Verified against:** `6d3557a9`; the exit code and the sound restore against `93f59cb71` with the changes that fix them; the report of the start-up options against `e249e3dc2 + this change`; the fields of the navigation and steering components against `47f7e5677` + this change; `asset.reimport` and the `content_browser` history against `058373b6d` + this change (code, build, tests); the restore of a changed binary file against the change that keeps it; the refusal of a component under a generated Sub Mesh against `96cb93a06` + this change (tests, not tried in the editor); `input.replay` against the change that adds it (code, build, tests; in the editor: click, Ctrl+click, gizmo drag with a capture in the middle, Ctrl+Z; the wheel and the middle button were sent but their effect was not looked at); `play.start` and `play.stop` during a build of the scripts against `11b6e2b67` + this change (tests)
> **Verification:** manual check missing
> **Summary:** How a running editor is driven from outside by the `casa-editor` command line or the `casa-editor-mcp` MCP server (the 77 commands, their rules and refusals), and the start-up automation options of the editor with their exit code.
> **Code:** `CasaEngine.Remote/` (`RemoteAccess`, `RemoteDispatcher`, `RemoteDebugCommands`), `CasaEngine.Editor/Remote/` (`EditorRemoteControl`, `EditorRemote*Commands`), `CasaEngine.Editor/GameEditor.Remote.cs`, `CasaEngine.Editor/EditorAutomationOptions.cs`, `CasaEngine.Editor/EditorAutomationOutcome.cs`, `Tools/CasaEngine.Editor.Cli/`, `Tools/CasaEngine.Editor.Mcp/`, `Tools/CasaEngine.Editor.Remote.Protocol/`, `Tools/automation-smokes.sh`

A running editor can be driven from outside: by the `casa-editor` command line, or by an AI agent through the `casa-editor-mcp` MCP server. Both call the same typed commands, served by the editor on a local pipe. The editor can also run a scripted session from its own command line (the automation options). How it is built: [architecture](../architecture/remote-control-and-automation.md). Decisions: [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md) (world, entities, captures, play), [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md) (assets, panels, reparenting, automation flags) and [ADR-0145](../decisions/0145-editor-remote-control-edits-entity-assets.md) (entity assets) and [ADR-0331](../decisions/0331-remote-command-for-material-render-states.md) (render states of materials). Defects named D1 to D14 are those of [the review](../audits/retrodoc-review-remote-control-and-automation.md).

This one document covers both the remote control and the start-up automation: the automation options are the same tool seen from the command line of the editor, and several of them call the remote commands in process.

## Objective

Let a script or an AI agent do in the editor what a person does with the mouse: read the world, create and edit entities, components and assets, save, take screenshots, start and stop Play. It is a tool for checks, tests, documentation screenshots and agents, not a feature of a game.

## Prerequisites

- A project open in the editor (`--project <file>`, or from the launcher). Most commands need a current world; the answer is `not_found` ("No world is open.") otherwise.
- The tools built with `CasaEngine.Editor.MonoGame.sln`: `casa-editor` (`Tools/CasaEngine.Editor.Cli`), `casa-editor-mcp` (`Tools/CasaEngine.Editor.Mcp`).
- The editor not running as administrator: it refuses to serve then (a warning is written in the log).
- Windows: the server is a named pipe with a Windows security descriptor.

## Access

Remote control is off by default. Turn it on with either:

- `--remote` on the editor command line;
- `Tools > Remote Control` in the editor, a check box (tick it again to stop).

The window title then ends with `[Remote Control]`. The editor writes a discovery file `%LOCALAPPDATA%/CasaEngine/editor-remote/<pid>.json` that the tools read to find it. Without `--project`, the server starts only once a project is open ([editor shell](editor-shell.md)).

| Project | Executable | Role |
| --- | --- | --- |
| `Tools/CasaEngine.Editor.Remote.Protocol` | (library) | Messages, discovery files, pipe client. No engine dependency. |
| `Tools/CasaEngine.Editor.Cli` | `casa-editor` | Command line for scripts and checks. |
| `Tools/CasaEngine.Editor.Mcp` | `casa-editor-mcp` | MCP server (stdio) for AI agents. |

## Interface

The tool has no panel. Its interface is the menu check box, the window title, the command line and the MCP tools.

### Command line

```bash
casa-editor targets                                  # editors and games serving remote control
casa-editor commands                                 # commands and their argument schemas
casa-editor call entity.create '{"name":"Player"}'   # one command
casa-editor run steps.json                           # several commands, stops at the first error
```

Options: `--target editor|game` (`editor` by default: a command never reaches a game unless it asks for one), `--pid <id>` (required when several programs of that kind serve; a process id that serves nothing exits with 3), `--timeout <seconds>` (above 0, at most 3600, default 120; it is the wait for each answer, and for the connection at most 30). Output is JSON on stdout. Exit codes: 0 success, 1 the editor refused a command, 2 usage error, 3 no editor or lost connection, 4 the editor did not answer within `--timeout`. A command that reaches the editor's own limit (a capture, a world load, or 300 s at most) exits with 1: a longer `--timeout` does not move that limit. The editor does not run a command that had not started when that time ran out; one already started is not interrupted and may still complete, and the message says which ([ADR-0624](../decisions/0624-a-remote-command-is-not-run-after-its-client-gave-up.md)).

A script is a JSON array of at most 1000 steps:

```json
[
  { "command": "entity.create", "params": { "name": "Player" } },
  { "command": "project.save" }
]
```

Seen in the editor (copy of `Projects/SpriteDrawOrderSample`; the verb was then called `editors`): `casa-editor editors` listed the editor with its `process_id` and `project_path`; `casa-editor commands --pid <pid>` listed 54 commands (before `material.set_render_states` was added); `call editor.status` answered `world_name`, `play_active: false`, `unsaved_changes: false` and exit 0.

### MCP server

`.mcp.json` (Claude Code) and `.vscode/mcp.json` (Copilot) declare `casa-editor` on the built executable `Tools/CasaEngine.Editor.Mcp/bin/Debug/net9.0/casa-editor-mcp.exe`: build `CasaEngine.Editor.MonoGame.sln` first. They also declare `casa-game`, the same executable with `--target game`, for a game run alone that serves its debug tools ([../engine/debug-tools.md](../engine/debug-tools.md#drive-a-game-from-outside)). Each editor command except `editor.hello` and `commands.list` is one MCP tool (75 tools; `entity.create` becomes `entity_create`), with `readOnlyHint` and `destructiveHint`, so a client can allow the read tools and keep asking for the others. Captures come back as images.

Without a serving editor the server lists a single tool, `editor_connection`, that says how to start one; the tool list is refreshed every 5 seconds and the client is told when it changes. `casa-editor-mcp --pid <id>` targets one editor; otherwise, at the first command, the only one or the most recently started, which is then kept until it stops serving, because it closed or Remote Control was turned off ([ADR-0624](../decisions/0624-a-remote-command-is-not-run-after-its-client-gave-up.md)). The call that follows fails and says so; the next one chooses again. Any other argument ends with exit code 2.

The MCP server was not started for this document: what it does comes from the code and from the tests.

### Screenshot

![The editor window as captured by capture.window on a copy of SpriteDrawOrderSample](../images/editor/remote-control-and-automation-window.png)

The capture is the editor window content (1600 by 900), written by `capture.window`: the menu bar, the Hierarchy with `DrawOrderWorld` and its four entities, the World Viewport, the Inspector and the Content Browser. It is the desktop drawn into an image, so the operating system title bar is not in it: the title `[Remote Control]` is not visible on any capture. The checked `Tools > Remote Control` entry is not on this one because no command opens a menu.

## Panels

Not applicable: the tool has no panel of its own. It opens, brings to the front and closes the panels of the asset documents (`asset.open`, `panel.activate`, `panel.close`). `panel.list` returns each open dock panel with an `id`, a `title`, a `kind`, `active` and `modified`; `kind` is `material`, `particle`, `uiscreen`, `sound`, `entity` for the five asset document panels and `other` for the rest. On the sample, `panel.list` returned `panel_hierarchy`, `panel_toolbox`, `panel_world_viewport`, `panel_inspector`, `panel_content_browser` and `panel_output`, all of kind `other`.

## Actions

### Commands

The editor serves 77 commands: the handshake `editor.hello` and `commands.list` (used by the tools themselves, not listed below) and the 75 below. Arguments in brackets are optional. An asset (`asset`) is named by its catalog id or its project-relative file. Every command is refused during Play when it is in the list of the Rules below.

| Command | Arguments | Does | Undoable |
| --- | --- | --- | --- |
| `editor.status` | none | Project file, current world name, play state, unsaved world changes. | — |
| `world.entities` | `name`, `start`, `count`, all optional | Entity tree: id, name, path, parent, components (id, type, placement). `name` keeps the entities whose name contains it, case ignored; `start` and `count` give one page; `total` says how many match. | — |
| `entity.set_live` | `entity_id`, `component_id`, `property`, `value` | Changes an editable property of the running game, only during Play: nothing is saved and no history entry is made (a game run alone serves it too). | — |
| `entity.get` | `entity_id` | One entity and the editable properties of its components; a property that cannot be read carries an `error` with the type of the failure, and no value. A game run alone serves it and `world.entities` too, in the same shape ([../engine/debug-tools.md](../engine/debug-tools.md#drive-a-game-from-outside)). | — |
| `component.types` | none | Component types `component.add` accepts. | — |
| `selection.get` | none | The selected entity and component. | — |
| `debug.list` | [`search`], [`category`] | The debug tools of the game, described with their value (see Debug tools). | — |
| `debug.get` | `tool` | One debug tool. | — |
| `debug.set` | `tool`, `value` | Sets a debug tool and returns it with its new value. | No |
| `debug.run` | `tool`, [`count`] | Runs a debug action and answers once it is done, with the last simulated `frame`. Steps given up before they all ran (the game was resumed, a pause on an error or on request dropped them, or play mode ended, a game that threw included) are refused with `abandoned` in the message. | No |
| `selection.set` | [`entity_id`], [`component_id`] | Selects an entity and optionally a component; no `entity_id` clears the selection. | No |
| `logs.read` | [`from_sequence`], [`max_entries`], [`source`] | Editor log from a cursor (`next_sequence`, `lost`); `source: diagnostics` reads the automation buffer, without a cursor (D6). | — |
| `world.create` | `name` | Creates `<name>.world` at the project root, saves it in the catalog file (`AssetInfos.json`) and opens it. | No |
| `world.open` | `file` | Opens a catalogued world by its project-relative file. | No |
| `project.save` | none | Saves the project and the world; fails if the world or a document is still modified afterwards. | — |
| `entity.create` | `name`, [`parent_id`] | Creates an entity at the root or under a parent; returns its id. | Yes |
| `entity.delete` | `entity_id` | Deletes an entity and its children. | Yes |
| `entity.rename` | `entity_id`, `name` | Renames an entity. | Yes |
| `entity.duplicate` | `entity_id` | Duplicates an entity next to it (name + " Copy"). | Yes |
| `entity.reparent` | `entity_id`, [`parent_id`] | Moves an entity under another one, or to the root when `parent_id` is omitted or null; keeps the local transform; refuses a cycle. | Yes |
| `component.add` | `entity_id`, `type`, [`parent_component_id`] | Adds a component (rules below); returns its id and placement. | Yes |
| `component.remove` | `entity_id`, `component_id` | Removes a component; refused for a SceneComponent that has children. | Yes |
| `property.set` | `entity_id`, `component_id`, `property`, `value` | Sets an editable component property. | Yes |
| `history.undo`, `history.redo` | [`context`] | Steps a history: `world` (default), an open asset panel (`context` = the asset id), an open material graph (`context` = its `.materialgraph` file) or the Content Browser (`context` = `content_browser`). A refused step answers `done: false` with a `reason` (without a path of this computer) and stays in the history; a step that cannot run as the files are is forgotten in the editor only. | — |
| `capture.window` | none | PNG of the editor window. | — |
| `capture.viewport` | none | PNG of the world viewport. | — |
| `debug.report` | none | Reports one frame of the game in one answer: `frame`, `paused`, `speed`, `world`, `views` (their cameras), `tools` (the value of every debug tool that can be used), `unavailable` (the others with the reason), `errors`, the last 100 `log` lines, and the picture of the world viewport (`file`). `report.json` and `image.png` are written to a `report-<time>` folder of the capture folder, kept when the editor closes. It stays under one message: the log is cut first and `log_truncated` says so; without a picture, `picture_error` says why. A game run alone serves it too, with the picture of its window. | — |
| `capture.compare` | `first`, `second`, [`tolerance`], [`max_different_ratio`] | Compares two local PNG files of the same size: `different_pixels`, `different_ratio`, `maximum_difference`, the rectangle `area` around the different pixels, `within_limit`, and a difference picture in the capture folder (`file`). A channel differs beyond `tolerance` (8 of 255); the limit is 0.001 of the pixels. A network path (also behind a link), a missing file, a picture of more than 64 megapixels and two sizes are refused. The pictures are compared away from the game thread. A `warning` is added when the captures were taken on different graphics cards, noted in a `.card` file beside each. A game run alone serves it too. | — |
| `viewport.handles` | `entity_id`, `component_id` | Lists the viewport handles of a component (`kind`, `index`, `label`, `world_position`, `screen_position` or null, `can_move`), its actions (`enabled`, `reason`) and its selected handle. | — |
| `viewport.handle_select` | `entity_id`, `component_id`, [`kind`, `index`] | Selects a component and one of its handles, or no handle. | No |
| `viewport.handle_drag_begin` | `entity_id`, `component_id`, `kind`, `index` | Starts dragging a handle; returns `start_position`. | — |
| `viewport.handle_drag_move` | `position` or `delta` | Moves the dragged handle to a world position, or by a total world delta since the start; returns `world_position`. | — |
| `viewport.handle_drag_end` | `commit` | `true` keeps the drag as one entry, `false` puts the start back; returns `changed` and `description`. | Yes |
| `viewport.handle_action` | `entity_id`, `component_id`, `action`, [`kind`, `index`] | Runs an action of `viewport.handles`, such as `insert_after` or `delete`; returns `changed` and the selected handle. | Yes |
| `input.replay` | `steps` | Plays mouse and keyboard steps inside the editor window (see Input replay); answers `frames` and the `captures` taken on the way. | What the replayed gesture does |
| `play.status` | none | `state`: `editing`, `starting`, `playing`, `paused` or `stopping`; during a session also `mode` (`open_world` or `full_game`) and `world`, the name of the current world. | — |
| `play.start` | [`mode`], [`arguments`] | Builds the gameplay scripts if needed and starts Play: runs the project's code. `mode`: `open_world` (default) or `full_game`; `arguments`: at most 64 launch arguments for the game. The choice of the toolbar is neither read nor changed. Answers once the session runs or has failed to start: the scripts are built in the background first, for up to 200 s, so give `casa-editor` a `--timeout` above its default of 120 for a long build. A Play already waiting keeps its own choice. When the command times out, Play is still waiting for the build: see `play.status`, or withdraw it with `play.stop`. During a session, starts nothing and answers its state. | — |
| `play.stop` | none | Stops Play, or takes back a Play that waits for the scripts. | — |
| `asset.list` | [`type`] | Catalogued assets (id, name, file, type), sorted by file; 500 at most, then `truncated` and `total`. | — |
| `asset.open` | `asset` | Opens a `.material`, `.particle`, `.uiscreen`, `.sound` or `.entity` in its panel; returns the panel id. | — |
| `asset.reimport` | `asset` | Reimports a model (or the source copy of a model) from the file it was imported from on this computer, keeping ids and the work done in the editor; returns `asset_id`, `changed`, `message`, the `updated`, `added`, `kept` and `unused` files with their ids, and `notes`. It gives no path of this computer. Refused when it would make a new model (the worlds would keep the old one), when the source file is not known here (do both from the editor), over an unsaved document and during Play. | Yes, `history.undo` with `context` = `content_browser` |
| `panel.list` | none | Open dock panels. | — |
| `panel.activate` | `panel_id` | Brings a panel to the front of its tab group. | — |
| `panel.close` | `panel_id` | Closes a material, particle, UI screen, sound or entity asset panel; refused when it has unsaved changes. | — |
| `material.create` | `name`, `folder`, [`definition`] | New material (default definition `lit-diffuse`). `definition` also takes the asset id or the project file of a `.matdef`. | No |
| `material.get` | `asset` | Opens the material and returns its properties; also returns `render_states`. | — |
| `material.set_property` | `asset`, `property`, `value` | Sets a material property through the panel history. A texture is a catalogued `.texture`; the reflection cube map also takes a `.dds`. | Yes |
| `material.set_render_states` | `asset`, [`blend_state`], [`depth_stencil_state`], [`rasterizer_state`], [`sampler_state`], [`depth_bias`], [`slope_scale_depth_bias`] | Sets render states of a material (ADR-0331): `blend_state`, `depth_stencil_state`, `rasterizer_state`, `sampler_state` (names of the material asset, any case), `depth_bias` in [-1, 1] and `slope_scale_depth_bias` in [-100, 100] (ADR-0329: a negative bias brings the surface closer; one unit depends on the graphics backend). At least one; the others keep their value; nothing changes when one is refused. For a material whose `.matdef` sets `surface`, the blend and depth-stencil states are refused; when it sets `two_sided`, the rasterizer state is refused. One entry in the material history. | Yes |
| `material.save` | `asset` | Writes the material. | — |
| `component.material_override` | `entity_id`, `component_id`, `slot`, `[material]` | Sets the material of a static model slot; `material` omitted or null clears it. | Yes |
| `material_graph.create` | `name`, `folder` | New graph holding the surface node, added to the asset catalogue; returns its `graph` file. | No |
| `material_graph.get` | `graph` | Opens the graph and returns it as its file writes it, with `messages` (errors and warnings), `cost` (`added_instructions`, null before a compilation, `textures`, `settings`), `modified` and `read_only`. | — |
| `material_graph.add_node` | `graph`, `type`, [`position`] | Adds a node and returns its id; a setting gets its name and its key. Without `position`, the node is placed under the others. The surface node cannot be added. | Yes |
| `material_graph.remove_node` | `graph`, `node` | Removes a node and its wires; the surface node is refused. | Yes |
| `material_graph.connect` | `graph`, `from`, [`output`], `to`, `input` | Wires two ports by the names the file uses; `output` can be left out when the node has one. A second wire on an input replaces the first. A wire the graph cannot generate is refused. | Yes |
| `material_graph.disconnect` | `graph`, `to`, `input` | Removes the wire that feeds an input. | Yes |
| `material_graph.set_value` | `graph`, `node`, `property`, `value` | Sets `name`, `default` (a number, or `{r,g,b,a}` for a colour), `min`, `max`, `empty_texture`, `filter`, `wrap`, `surface`, `two_sided` or `input.<port>` (refused while a wire feeds the port). A null value removes a bound or a typed value. | Yes |
| `material_graph.apply` | `graph` | Compiles for the preview and waits; `applied` is false when the graph cannot be compiled, and `messages` tell why. No file of the project is written. | — |
| `material_graph.save` | `graph` | Saves, waits for the effect and returns `written`, `edited_by_hand`, `refusal` and `errors`. Nothing is asked: files changed by hand are kept. The graph is saved even with no unsaved change, and `errors` also says why nothing was generated. | — |
| `particle.create` | `name`, `folder`, [`preset`] | New particle asset from a preset. | No |
| `particle.get` | `asset` | Opens the particle and returns its seed and its emitters, each with its stack: per module the `address`, `type`, `enabled`, `fixed`, `keys`, `settings` and `bindings` (written as in the file), and the `parameters` of the effect (`address`, `name`, `type`, `default`, `min`, `max`). | — |
| `particle.set_property` | `asset`, `property`, `value` | Sets one value through the panel history. `property` is an address: `asset.name`, `asset.seed`, `emitterN.<setting>` (`name`, `enabled`, `duration`, `start_delay`, `looping`, `max_particles`, `simulation_space`) or `emitterN.modules[M].<key>` (a key `particle.get` lists, `enabled`, or `color` on the particle module), `parameters[N].<name, type, default, min, max>` or `emitterN.modules[M].bindings.<key>` (`{"parameter":"intensity","mode":"multiply"}`, or `null` to unlink; `null` also removes a `min` or a `max`; [ADR-0657](../decisions/0657-a-particle-effect-declares-typed-parameters.md)). `value` is written as in the [file](../engine/particle-system-features.md#serialization); a curve or a gradient also takes the name of a preset (`fadeout`, `smoke`). A start gradient refuses `fire`, `smoke`, `magic` and `magicblue`, which are transparent at birth. Bounded like the inspector fields; an address that names nothing is refused and changes nothing, and an emitter setting written without its `emitterN.` is answered with the full address. Switching a module off answers `warning`, which names what no longer works without it. | Yes |
| `particle.add_parameter` | `asset`, `name`, `type` | Declares a parameter of the effect (`number`, `vector` or `color`). | Yes |
| `particle.remove_parameter` | `asset`, `name` | Removes a parameter. Refused, with the list of the settings that read it, while one does. | Yes |
| `particle.set_entity_parameter` | `entity_id`, `parameter`, `value` | Gives the particle component of the entity its own value of a parameter of the effect (a number, `{x,y,z}` or `{r,g,b,a}`), or removes it with `null`. Refused without exactly one particle component. `null` also removes a value the entity keeps for a name the effect does not declare. | Yes |
| `particle.add_module` | `asset`, `emitter`, `type` | Adds a module after the last one of its group and answers its `address`. Refused when the emitter cannot take it. | Yes |
| `particle.remove_module` | `asset`, `emitter`, `module` | Removes a module; `warning` names what no longer works without it. The three fixed modules are refused. | Yes |
| `particle.move_module` | `asset`, `emitter`, `module`, `direction` | Moves a module `up` or `down` within its group. The indices of the modules change: read the answer or `particle.get`. | Yes |
| `particle.save` | `asset` | Writes the particle asset. | — |
| `particle.drop` | `entity_id`, `asset` | Puts a particle asset on an entity (its particle system takes it, or one is added). | Yes |
| `screen.get` | `asset` | Opens the UI screen and returns its node tree. | — |
| `screen.set_property` | `asset`, `node`, `property`, `value` | Sets an inspector property of a node. | Yes |
| `sound.create` | `name`, `folder` | New sound asset. | No |
| `sound.get` | `asset` | Opens the sound and returns its settings. | — |
| `sound.set_property` | `asset`, `property`, `value` | Sets a sound setting (`max_distance: null` removes the limit); answers `undoable: false`. | **No** by `history.undo` (Edit > Undo in the sound panel undoes it, see Assets) |
| `sound.save` | `asset` | Writes the sound. | — |
| `entity_asset.create` | `name`, `folder` | New empty entity asset (an entity with no component). | No |
| `entity_asset.get` | `asset` | Opens the entity asset and returns its entity. | — |
| `entity_asset.set_property` | `asset`, `component_id`, `property`, `value` | Sets a component property of the asset. | Yes |
| `entity_asset.add_component` | `asset`, `type`, [`parent_component_id`] | Adds a component to the asset's entity. | Yes |
| `entity_asset.remove_component` | `asset`, `component_id` | Removes a component from the asset's entity. | Yes |
| `entity_asset.save` | `asset` | Writes the file when the panel has unsaved changes; says so in `written`. | — |
| `camera_track.upgrade` | [`asset`] | Rewrites version 1 camera tracks (`.cameratrack`) as version 2, in seconds ([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)): the track given by `asset`, or every catalogued track. Returns `written`, `unchanged` (already version 2, never rewritten) and `failed` (file and the loader's error; with `asset` the call fails instead). A written file reads back bit for bit equal to the upgrade the loader makes in memory, and keeps the keys the reader does not know (`CameraTrackAssetJsonWriter`). | **No** |

"Undoable" means one entry in a history: the world history for the world edits, the panel history of the asset for the asset edits. `—` is a command that changes nothing to undo or writes a file. The detail of each asset family is in the guide of its editor: [materials](materials-and-shaders-editor.md), [particles](particles-editor.md), [UI screens](ui-screens-editor.md), [sounds](audio-editor.md), [entity assets](world-and-entities-editor.md); the world edits are in [world editing](world-editing.md). There is no cutscene command; the cutscene editor is reached by automation options ([cutscene editor](cutscene-editor.md)).

### Input replay

`input.replay` clicks, drags and presses keys inside the editor window, on the same path as a person ([ADR-0604](../decisions/0604-the-remote-control-replays-input-inside-the-editor-window.md)). The mouse and keyboard of the computer are not moved.

```bash
casa-editor call input.replay '{"steps":[{"op":"move","x":600,"y":330},{"op":"keydown","key":"Control"},{"op":"click","button":"left"},{"op":"keyup","key":"Control"}]}'
```

| Step (`op`) | Arguments | Does |
| --- | --- | --- |
| `move` | `x`, `y` | Moves the pointer. Coordinates are the pixels of `capture.window`. |
| `down`, `up`, `click` | `button`: `left`, `right` or `middle` | Holds, releases, or both. |
| `wheel` | `notches` (-100 to 100) | Turns the wheel; positive is away from the user. |
| `keydown`, `keyup`, `press` | `key`: a name of the `Keys` enum of MonoGame; `Control`, `Shift` and `Alt` are the left ones | Holds, releases, or both. A modifier is held with `keydown` around the other steps. |
| `wait` | `frames` (1 to 600) | Holds the current state. |
| `capture` | `kind`: `window` or `viewport` | Takes a picture in the middle of the gesture; its file is in `captures`. |

A move and each half of a click or a key last two frames. A `move` comes before the first button or wheel step. A sequence has at most 1000 steps, 3600 frames and 16 captures.

While a sequence plays, the devices are ignored: pointer, buttons, both wheels, keys, typed text and dropped files of the computer. The Escape key of the computer stops the sequence, and the call fails saying so. At the end every button and key is released; the devices are read again at once, so the pointer is then where the real mouse is. A key or a button of the computer still held at that moment stays ignored, alone, until it is released, and for 60 frames (about one second) at most: after that it is read as held. The release also happens when the sequence times out (240 seconds), when a capture is not taken within 600 frames (about ten seconds), when the call fails for any reason and when the remote control stops; a button still held at that moment is released where the pointer is, which ends a drag there. A client that disconnects does not stop its sequence. A sequence is refused while another plays, or while a button or a key of the computer is held. The command is served during Play.

`casa-editor` waits 300 seconds for `input.replay` unless `--timeout` says otherwise. A replayed click that opens a Windows file dialog (for example the import and export buttons of the Content Browser) blocks the editor, and with it the whole remote control, until a person closes the dialog: do not click such a button.

### Debug tools

The `debug.*` commands reach the debug tools of the game the editor hosts ([debug-tools.md](../engine/debug-tools.md)): the engine tools and those a game adds during a play session, with no restart of the MCP server, since they are data of four fixed commands. They are served during Play and change nothing of the edited world, the project or the history; what they change in a session is given back at Stop.

```json
{"id":"time.speed","title":"Speed","category":"Time","kind":"number","help":"Slows the game down. Multiplies the time scale of the game.","minimum":0.05,"maximum":1,"unit":"x","value":0.25,"available":true}
```

`kind` is `toggle`, `number` (with `minimum`, `maximum`, `unit`), `choice` (with `options`), `vector`, `readout` or `action` (with `maximum_count`, and no `value`). `value` is a boolean, a number, the name of an option, `[x, y, z]` or a text. A tool that cannot be used now has `available: false` and a `reason`. A refused value answers `invalid_argument` with what is allowed; an unknown identifier answers `not_found` with the close ones.

```bash
casa-editor call debug.set '{"tool":"time.speed","value":0.25}' --pid <pid>
casa-editor call debug.run '{"tool":"time.step","count":3}' --pid <pid>
```

To compare two settings, run a period, change a setting, run the other and read the result; `debug.run` answers once the period is over. The result gives the observed difference and no verdict: see [../engine/debug-tools.md](../engine/debug-tools.md#comparing-two-settings).

```bash
casa-editor call debug.run '{"tool":"perf.measure_a"}' --pid <pid>
casa-editor call debug.run '{"tool":"perf.measure_b"}' --pid <pid>
casa-editor call debug.get '{"tool":"perf.comparison"}' --pid <pid>
casa-editor call debug.run '{"tool":"perf.export"}' --pid <pid>
casa-editor call debug.get '{"tool":"perf.last_export"}' --pid <pid>
```

### Rules

- A command that is not read-only does not see a gizmo drag in progress in the editor: the object is put back where it was before the command reads the world. An accepted command cancels the drag; a refused one leaves it going. `history.undo` and `history.redo` cancel it and undo nothing else.
- An argument a command does not declare is refused (`invalid_argument`), and nothing runs: the message names it and lists the accepted ones ([ADR-0623](../decisions/0623-a-remote-command-refuses-the-arguments-it-does-not-declare.md)).
- Every world edit is one entry in the world history, whatever panel has the focus: `history.undo`, or Ctrl+Z after a click in the world viewport, undoes it.
- **Play mode.** These commands are refused with the reason `play_mode_active` and the message `The editor is in play mode: call play.stop first.`: `world.create`, `world.open`, `project.save`, `entity.create`, `entity.delete`, `entity.rename`, `entity.reparent`, `entity.duplicate`, `component.add`, `component.remove`, `property.set`, `asset.reimport`, `history.undo`, `history.redo`, `component.material_override`, `material.create`, `material.set_property`, `material.set_render_states`, `material.save`, `material_graph.create`, `material_graph.add_node`, `material_graph.remove_node`, `material_graph.connect`, `material_graph.disconnect`, `material_graph.set_value`, `material_graph.apply`, `material_graph.save`, `particle.create`, `particle.set_property`, `particle.add_module`, `particle.remove_module`, `particle.move_module`, `particle.add_parameter`, `particle.remove_parameter`, `particle.set_entity_parameter`, `particle.save`, `particle.drop`, `sound.create`, `sound.set_property`, `sound.save`, `screen.set_property`, `camera_track.upgrade`, `viewport.handle_select`, `viewport.handle_drag_begin`, `viewport.handle_drag_move`, `viewport.handle_drag_end`, `viewport.handle_action` and the six `entity_asset.*` commands (`entity_asset.get` and `entity_asset.create` included); `asset.open` of an `.entity` is refused too. The reads, `selection.set`, `capture.*`, `play.*`, `panel.*`, `asset.open` of the other types and `material.get`, `material_graph.get`, `particle.get`, `screen.get`, `sound.get` and `viewport.handles` are not. See [Play in the editor](play-in-editor.md).
- **Handle drags.** A drag is three commands, `viewport.handle_drag_begin`, `viewport.handle_drag_move` (any number) and `viewport.handle_drag_end`, so that `capture.viewport` can be called while it is open. The same edit as with the mouse is made ([ADR-0398](../decisions/0398-viewport-component-handles.md)). The drag is cancelled, and the start is put back, after 30 seconds without a drag command, when the user presses the left button in the view, and by `history.undo` or `project.save`. A move or an end without an open drag is refused with `not_found`. An argument that is not in the table is refused.
- `world.create` and `world.open` are refused while the world has unsaved changes (`unsaved_changes`): call `project.save` first. They answer when the new world is the current one (up to 60 seconds, then `timeout`).
- `world.create` refuses a name that is not valid (letters, digits, space, `_`, `-`, 64 characters at most) and a file `<name>.world` that already exists at the root (`invalid_argument`).
- `component.add`: with `parent_component_id` the new SceneComponent becomes its child; without it a SceneComponent becomes the root, refused when the entity already has one; any other component goes in the component list. A `parent_component_id` that names a Sub Mesh built by a model, or anything under one, is refused as invalid arguments: it would not be saved; the message names the Static Model and gives its id to use instead (`entity_asset.add_component` too). `component.remove` refuses a SceneComponent that has children.
- `property.set` reaches what the inspector edits, and only its types: numbers, `true`/`false`, strings (4096 characters at most), `[x, y]` and `[x, y, z]` vectors, `[r, g, b]` or `[r, g, b, a]` colours, GUID strings, enum names.
- `property.set` of `SkinnedMeshAssetId` or `StaticModelAssetId` with an asset the component refuses (another type, or a model it cannot use) answers an error with the reason, changes nothing and adds no history entry ([ADR-0533](../decisions/0533-a-model-chosen-in-a-world-is-loaded-at-once.md)).
- `logs.read` without `from_sequence` returns the latest entries (`max_entries`, 50 by default, 200 at most); with a cursor it returns from it and counts in `lost` the entries trimmed before the read. With `source: diagnostics` the cursor is ignored (D6): the answer is the last entries of the automation buffer, with no `next_sequence` and no `lost`.
- `capture.window` and `capture.viewport` answer with the path of a PNG file under `%TEMP%/CasaEngine/editor-remote/` (`capture-<guid>.png`, a name the client does not choose), its size and its kind. The file is written at the end of the next frame; the answer waits up to 30 seconds. The MCP server returns the image itself.
- **Errors.** A refusal or a failure is a JSON-RPC error. The standard codes are `-32700` (invalid JSON), `-32600` (invalid request, or a line longer than 1 MiB), `-32601` (unknown command), `-32602` (invalid arguments, reason `invalid_argument`), `-32603` (internal error). `-32000` is a command the editor refuses and carries a `reason`: `play_mode_active`, `unsaved_changes`, `not_found`, `invalid_argument`, `timeout`, `failed`, `message_too_long`. `invalid_argument` travels under both `-32602` and `-32000`. An answer longer than 1 MiB is refused with `message_too_long`: read a large world with the `name`, `start` and `count` of `world.entities`, then `entity.get` per entity.
- Seen in the editor: an unknown command gave `-32601` and CLI exit code 1; `entity.get` with a value that is not a GUID gave `-32602` `invalid_argument` and exit 1; `entity.get` with an unknown id gave `-32000` `not_found` and exit 1; `world.create` while the world was modified gave `unsaved_changes`, and, once it was clean, `'DrawOrderWorld.world' already exists.` (`invalid_argument`); `--pid 1` gave exit 3.

### Assets

- An asset is named by its catalog id or its project-relative file. A reference whose catalog file name leaves the project, or of another type than the command expects, is refused.
- `*.create` takes a `name` (letters, digits, space, `_`, `-`, 64 characters at most) and an existing project `folder` (`''` for the root); it refuses a name already in the catalog (any type, any case) and reserves its file in create-new mode, so it does not write over an existing file. A folder written with an empty segment, or with a segment ending in a dot or a space (`.`, `..`, `Entities.`, `Entities//Cars`), is refused before the disk is read: Windows would resolve it to another folder than the one catalogued.
- Every path the remote control resolves (asset references, catalog file names, `world.open`, the automation flags and the startup `--open-asset`) is refused (`invalid_argument` for a command, a logged warning for an automation flag or `--open-asset`) when a segment of its normalized form ends with a dot or a white-space character, whether that segment exists or not: Windows reads another entry for such a name than the one a later access goes through. The message names the segment. `Entities./Box.material` normalizes to `Entities/Box.material` and stays accepted; `Entities ./Box.material` normalizes to `Entities /Box.material` and is refused.
- Material, particle, UI screen and entity asset edits go through the asset panel's own history: `history.undo` with `context` = the asset id undoes them, like Ctrl+Z in that panel. A material graph has no asset id: its `context` is its `.materialgraph` file. A context with no open panel is refused. `*.save` writes the asset; until then the panel shows it modified. That history is shared with whoever uses the editor: a remote undo can undo an edit made by hand in the panel, and closing a panel drops its history.
- **Sound changes are not reached by `history.undo`.** `sound.set_property` applies the change through the sound panel (`SoundAssetInspectorPanel.ApplyChange`), so it is one entry of that panel's own history, and Edit > Undo in the panel undoes it; `history.undo` does not reach it and the answer says `undoable: false` (D14 of the [audio review](../audits/retrodoc-review-audio.md)). Only `sound.save` writes the file.
- Values are bounded like the inspector fields: finite numbers inside the field bounds (material bounds come from its definition), enum values by name (never a number), texts of 4096 characters at most, texture and audio references to catalogued assets of the right type. `particle.get` and `sound.get` list the keys `*.set_property` accepts. `material.get` returns each value as text in the form `material.set_property` parses: invariant numbers, `r,g,b,a` bytes for a colour, comma-separated vector components, the asset id for a texture.
- `screen.set_property` sets only the properties the UI screen inspector lists as editable for the node's control type. Property names with `{`, `:` or `.` and values starting with `{` (markup, bindings) are refused. A node is named by its id or by a name no other node has.

### Entity assets

- An `.entity` asset holds one entity (its root component tree, its component list, its script) and no child entity: the commands take no entity id, and a `component_id` that is not one of its components is refused (`not_found`).
- `entity_asset.get` opens the asset in its panel and returns `asset_id`, `file`, `modified` (the panel has unsaved changes) and the entity: `id`, `name` and its components in the shape of `entity.get`.
- `entity_asset.set_property`, `entity_asset.add_component` and `entity_asset.remove_component` follow the rules of `property.set`, `component.add` and `component.remove`. An added component gets the name the inspector gives it (its type name, then `(2)`, `(3)`…) and is selected in the panel.
- `entity_asset.create` creates an empty asset: an entity with the given name and no component. Add its root with `entity_asset.add_component`.
- `entity_asset.save` writes the file only when the panel has unsaved changes and says so in `written`. An edit followed by `history.undo` leaves the panel unmodified, so nothing is written; to rewrite a file with its original values, set a value and set it back.
- Saving an entity asset does not refresh the open worlds that reference it: they keep the copy they made when they loaded.
- The whole family, `entity_asset.get` included, and `asset.open` of an `.entity` are refused in play mode (`play_mode_active`).
- A command is refused (`failed`) when the panel open under the asset's id holds another file, for example a copy of the asset's file that is not in the catalog and was opened by hand: close that panel first.

### Start-up automation

The editor runs a scripted session from its own command line. The options are read once; an automation run starts when at least one option of the table is present (`--project`, `--open-asset`, `--remote`, `--keep-open` and `--automation-timeout` alone do not start one, and neither does a malformed value: a `--entity-index` or `--capture-delay` that is not a number, a malformed `--set-*` option). An unknown option, a missing value or an unreadable one is written as a warning in the log; in an automation run it is also a failed step, so the exit code is 1. After the project is loaded the editor applies the steps, waits the capture delay, writes the diagnostics, restores what it edited and exits.

```text
CasaEngine.Editor.exe --project <project.json> --open-asset <asset> <step options> --diagnostics-out diag.txt --screenshot-out shot.png
```

Run order and timing are fixed by the editor, not by the order of the options. Options that take a value read the next argument even when it is another option, except `--cutscene-preview-input`, which leaves an argument starting with `--` to its own option.

| Option | Effect |
| --- | --- |
| `--project <file>` | Opens the project, no launcher. |
| `--remote` | Starts the remote control server (the same switch as `Tools > Remote Control`); not an automation run. |
| `--entity <name>`, `--entity-index <n>`, `--component <name>` | Selects an entity (and a component) through `selection.set`. |
| `--open-asset <path>` | Opens an asset in its panel (material, particle, UI screen and sound through `asset.open`; the other types by the editor's own route). |
| `--activate-panel <panel id>` | Brings a panel to the front, through `panel.activate`. The timelines also answer to `animation2dtimeline` (or `timeline`), `cutscenetimeline`, `effecttimeline`, `particletimeline` and `animationcliptimeline`. |
| `--logs-filter <All or a verbosity name>` | Sets the filter of the Logs panel. |
| `--content-folder <folder>`, `--content-scroll bottom` | Selects a Content Browser folder; scrolls its list to the bottom (any other value writes `[Automation] Unknown content scroll target`). |
| `--dock-resize <bottom or left>`, `--dock-input-drag <bottom or left>` | Resizes the bottom or left dock area (`--dock-input-drag` through an input drag of the window). |
| `--create-particle-asset <folder>`, `--create-particle-preset <name>` | Creates a particle asset (`particle.create`) from a preset. |
| `--drop-particle-asset <file>` | Puts a particle asset on the selected entity (`particle.drop`). |
| `--set-particle-property <key>=<value>` | `particle.set_property`, then `particle.save`. |
| `--set-material-property <key>=<value>` | `material.set_property`, then `material.save`. |
| `--set-texture-sampler <key>=<value>`, `--set-static-model-material <mesh index>=<material id>` | Edit and save the opened `.texture` or `.staticModel` ([asset documents](asset-documents.md#automation)). |
| `--set-screen-property <node>:<property>=<value>` | `screen.set_property` on the opened UI screen. |
| `--save-project` | `project.save`. |
| `--publish-game <folder>` | Publishes the opened project into the folder ([Publish Game](publish-game.md)), captures `<file>-published.png`, then exits. |
| `--particle-undo-redo-smoke`, `--document-undo-smoke` | Edit, undo, redo and report each step; the second one on the document opened by `--open-asset` (a sound, texture, static model or sprite; [inspector](editor-inspector.md)). |
| `--play-smoke` | Runs a Play scenario ([Play in the editor](play-in-editor.md)). |
| `--play-smoke-mode open-world\|full-game` | The same scenario in that mode; implies `--play-smoke`. |
| `--cutscene-*`, `--animation-clip-blend` | Cutscene preview and edit steps, animation clip blend mode ([cutscene editor](cutscene-editor.md), [skeletal animation editor](skeletal-animation-editor.md)). |
| `--screenshot-out <file>.png` | Writes `<file>-final.png`: the editor window after the last step. |
| `--capture-delay <seconds>` | Wait after the last step before the capture, default 6, at least 0.5. |
| `--diagnostics-out <file>` | Writes the diagnostics there; by default `editor-diagnostics.txt` next to the project file. |
| `--automation-timeout <seconds>` | Longest run, default 300, at least 1; past it the run writes `[Automation] Timed out ...`, names the steps not done, restores, and exits with 1 when there is one, else 2. |
| `--keep-open` | Does not exit at the end of the run. |

- `--open-asset`, `--content-folder`, `--create-particle-asset` and `--drop-particle-asset` refuse a path outside the project (an absolute path inside it still works). `--project`, `--diagnostics-out` and `--screenshot-out` are not concerned.
- `--set-screen-property` refuses a property the UI screen inspector does not list for the node.
- `--set-material-property` and `--set-particle-property` apply the value bounds above: NaN, infinity, out-of-range values, numeric enums and unknown or wrongly typed texture ids are refused. `--set-particle-property` takes the addresses of `particle.set_property` (for example `emitter0.modules[3].rate=20`) and refuses the same values.
- The commands used by the flags run in process on the game thread, never through the pipe, and check their arguments exactly as for a client.
- **Exit code.** The process exits with 0, 1 or 2 when the run ends by itself. 1: a step that was asked was not done (a refused or failed edit, save, open, selection of a component, panel, filter, scroll, resize, screenshot or smoke step, an unknown panel included), or a play smoke check failed. 2: the run timed out and no asked step is known to be missing. Else 0. The failure is remembered by the editor, so it counts however many lines the diagnostics receive afterwards. A step that waits, for example an entity that is not found (it is asked again at every frame) or a material that never appears, is named as `[Automation] Not done: <option> (timed out).` when the run times out after the world is loaded, and gives 1.
- **Play smoke.** With `--play-smoke`, the selection (`--entity`, `--entity-index`, `--component`), `--activate-panel` and `--logs-filter` are applied before Play. Any other step option is not run: the diagnostics name it as incompatible with `--play-smoke` and the run exits with 1.
- **Restore at the end of a run.** `--set-material-property`, `--set-particle-property`, `--set-texture-sampler` and `--set-static-model-material` snapshot the file before the first edit and write it back at the end (the asset is reloaded). A file (text for a material or a particle, bytes for a texture, a static model or a sound) is restored only if it still holds what the automation wrote: a change made meanwhile, by the author or by an agent with `--remote`, is kept and a `Kept '…'` line is logged. `--create-particle-asset` creates an asset that the end of the run deletes, under the same rule, unless `--keep-open` is set. `--save-project` restores nothing. `--document-undo-smoke` on a sound, the only document it saves, takes the bytes of the `.sound` file before the first edit and writes them back at the end.
- `--keep-open` leaves the editor open after the run: the diagnostics are written and the edited files restored as usual, the exit code is not set from the outcome (D12), and the created particle asset stays.
- `Tools/automation-smokes.sh <output-folder>` runs nine fixed automation scenarios (selection, material edit, particle edit with undo smoke, particle creation, particle drop, screen edit, project save, play smoke of the open world, play smoke of the full game) on copies of `Projects/SampleProject` and writes, for each, its exit code, its `[Automation]` lines and the hashes of the files of the copy. It is run by hand to compare two builds; details in the architecture document.

Seen in the editor, on a copy of `Projects/SampleProject`: `--logs-filter bogus`, `--activate-panel nope` and `--open-asset Missing.material` exited with code 1, and `--activate-panel inspector` with code 0. Seen on a copy of `Projects/SpriteDrawOrderSample`: `--entity disc-red --activate-panel panel_inspector --diagnostics-out <file>` exited by itself after about 8 seconds with code 0 and wrote `Automation outcome (exit code): 0` and `[Automation] Activated dock panel 'panel_inspector'.`; `--open-asset Missing.material` wrote `[Automation] Unable to open asset='Missing.material'` and exited with code 1. On a copy of `Projects/SampleProject`, `--entity nope --play-smoke`, `--component Nope --play-smoke`, `--activate-panel nope --play-smoke`, `--save-project --play-smoke` and `--entity nope --automation-timeout 40` exited with code 1 and named the step. A run with `--keep-open` stayed open until its process was stopped (its exit code is then the one of that stop and means nothing).

## Editable properties

Not applicable: the tool has no editable property of its own. `property.set` and the `*.set_property` commands edit the properties of the document they name, with the types and bounds of the inspector of that document (see the rules above and the guide of each editor).

## Workflow

A scripted edit of the world, as `casa-editor` runs it (every step is a command above):

1. Start the editor with `--remote --project <copy>/<project>.json` and find it: `casa-editor targets` (note the `process_id`).
2. `casa-editor call world.entities --pid <pid>`: read the entities and their ids.
3. `casa-editor call entity.rename '{"entity_id":"<id>","name":"New name"}' --pid <pid>`: the answer is `changed: true`, and `editor.status` then reports `unsaved_changes: true`.
4. `casa-editor call history.undo --pid <pid>`: the answer is `done: true` with `description: "Rename Entity"`; a second `history.undo` answers `done: false`.
5. `casa-editor call project.save --pid <pid>` to write the world, then `casa-editor call capture.window --pid <pid>` to take a screenshot.

Steps 1 to 4 were replayed on a temporary copy; step 5 and `play.start` in both modes were run on 2026-12-24 on copies of `GameInstanceSample` and `RPGDemo`.

## Shortcuts

Not applicable: no shortcut belongs to the tool. A world edit made remotely is on the world history, so Ctrl+Z in the editor undoes it.

## Saving

- `project.save` is the same save as the editor's, without its question before overwriting a screen file another program changed. It fails (`failed`) when the world or an open document of any kind (screen, cutscene, material, sound, and so on) is still modified afterwards, whatever the cause (changed or locked file, invalid document): the message names each of them, as the editor window does.
- `*.save` writes one asset from its open panel; until then the panel shows it modified. `entity_asset.save` writes only a modified panel.
- `world.create` writes the new `.world` file at once and adds it to the asset catalog in memory; the catalog file `AssetInfos.json` is written by the next `project.save` (D3). If nothing saves the project after it, the world file exists but is not in the catalog on the next start. Seen on a copy: after `world.create`, `asset.list` listed the new world and `AssetInfos.json` did not.
- `material.create`, `particle.create`, `sound.create` and `entity_asset.create` write the file and the catalog.
- The automation writes the diagnostics file and the screenshots where the options say, and restores the files it edited (see Start-up automation).

## Undo and redo

- World edits: one entry each in the world history (`entity.create`, `entity.delete`, `entity.rename`, `entity.duplicate`, `entity.reparent`, `component.add`, `component.remove`, `property.set`, `component.material_override`, `particle.drop`, `viewport.handle_drag_end` with `commit: true` when the content changed, `viewport.handle_action`). `history.undo` and `history.redo` step it; `description` is the label of the entry (seen: `Rename Entity`, `Add Entity`).
- `asset.reimport`: one entry in the Content Browser history, which `history.undo` and `history.redo` reach with `context` = `content_browser`. That history is shared with the file operations of the Content Browser (delete, rename, import), and a remote undo takes back the last of them, whatever it is. A refused undo or redo answers `done: false` with its `reason` and keeps the entry. When the step cannot run as the files are (a file changed or removed since), the reason says to use the editor, where the step can be forgotten.
- Asset panel edits (`material.set_property`, `material.set_render_states`, `particle.set_property` and the three `particle.*_module` commands, `screen.set_property`, `entity_asset.*` edits): the history of the open panel, reached with `context` = the asset id.
- Not undoable: `world.create`, `world.open`, `project.save`, `selection.set`, `viewport.handle_select`, the panel commands, `asset.open`, the `*.create` and `*.save` commands, `play.*` and `capture.*`. `sound.set_property` is not undone by `history.undo`; Edit > Undo in the sound panel undoes it (see Assets). Opening a world clears its history ([ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md)).
- The MCP server tells the model that each world change is one undoable step; `world.create` and `world.open` are not.

## Limitations

- **Security.** The pipe has a random name, is created as the first instance of that name, is open to the current user only, refuses network logons, and the editor drops any client that came through the network redirector (even `\\localhost`). Clients connect to the local machine only and check that the server belongs to the current user and repeats the token of its discovery file. The token proves the server to the client; it does not authenticate the client, which is left to the access control of the pipe. The tools ignore a discovery file whose pipe name, token or process does not match. While the server runs, any process of the same user can edit and save the project: keep it off when it is not needed.
- Component types come from the inspector's allowlist; property changes go through the inspector's filter; worlds are created by name, inside the project.
- Opening an `.entity` asset (`asset.open` or any `entity_asset.*` command) loads its components and its script in a preview world that updates continuously: project code runs, as with `play.start` or with opening the asset by hand.
- What an agent reads (names, logs, captures) is sent to its model provider. Returned values are project data, not instructions.
- **Limits.** Up to 4 clients at once (a fifth waits); their commands run one at a time on the editor's game thread, at most four new commands per frame. A client idle for 10 minutes is dropped; a client that stays connected and does not read a long answer keeps its pipe instance, and four of them make the editor unreachable (D8, a question: the Windows pipe behaviour was not checked). An answer is given up after 5 minutes (`timeout`). The MCP server connects for each call and releases the pipe right after; when the editor is busy it keeps its tool list.
- An editor that crashes leaves its discovery file; the tools ignore the stale file. Captures are deleted when the editor closes normally, so a crash leaves them too. From the code (`RemoteDiscovery.cs`): a discovery file whose process no longer exists, or whose start time differs from the recorded one, is not listed by `casa-editor targets`.
- Only materials, particles, UI screens, sounds and entity assets are editable assets; sprites, animations, TileMaps, audio mixers and models are not. An entity asset cannot be renamed or deleted, and its script and policies are not editable. No docking or panel resizing by command (the automation has `--dock-resize`). Properties hidden by the specialised inspectors stay reachable through `property.set`.
- An editor started from inside the Claude desktop app writes `%LOCALAPPDATA%` and `%TEMP%` in a virtualised location: start the editor and the tools from the same side.
- Paths under a symbolic link, junction or mount point inside the project are refused by the commands, the automation flags and the startup `--open-asset`, with a message naming the link (ADR-0093, A3); the project folder itself may be a link. Hard links, a link created after the check, and later writes that never go through these checks (`project.save`, the automation restore) are not covered; the save of an asset follows a link that replaced its file after the check.
- A real folder or file whose name ends with a dot or a white-space character is not reachable through the remote control, the automation flags or `--open-asset` (ADR-0093, A3). Not covered, as for links: the project folder and its ancestors (not checked), hard links, a change between the check and the use. One spelling escapes the name rule: a short 8.3 name given as the last segment of an automation folder flag (`--content-folder`, `--create-particle-asset`). .NET expands it to the long name, and when that long name ends with a space the check, which normalizes once more, reads the entry without the space and accepts; `--create-particle-asset` then tests whether its candidate file names exist under the entry with the space, and creates the asset in the folder without the space. Nothing is read or written under the entry with the space, and a short name in any other position is refused. Reserved device names are not refused by their text: on Windows 11 a `NUL` segment is refused because its attributes cannot be read (fail closed) and the other names were not redirected to a device; Windows 10 was not tried. These two paragraphs on links and names come from the earlier verification of this document (commit `6d3557a9`) and were not replayed.
- Folder names are not normalised: a short 8.3 name or another letter case in the `*.create` folder is catalogued as written, and an asset reference or an existing catalog entry written in a non-normalised form (`Entities/../Entities/Box.entity`) is not found rather than normalised.

Defects of [the review](../audits/retrodoc-review-remote-control-and-automation.md) that touch the behaviour above:

- **D3.** `world.create` does not write the catalog file and does not reserve its file in create-new mode: the "never over an existing file" guarantee of the other `*.create` commands is a check done before the write, for `world.create`. See Saving.
- **D4.** The roll-back of a failed asset creation differs by family: particle and sound remove the entry on a disk error and can raise again, `entity_asset.create` undoes every step, `material.create` has none.
- **D5.** The flags `readOnly` and `destructive` do not follow their definition: the five save commands are not marked destructive; `material.get`, `particle.get`, `screen.get`, `sound.get` ([D11 of the audio review](../audits/retrodoc-review-audio.md)) and `entity_asset.get` are marked read-only and open a panel, the last one running the asset's script in a preview world. The MCP hints copy the flags.
- **D6.** `logs.read` with `source: diagnostics` has no cursor: `from_sequence` is ignored. Seen in the editor: `from_sequence: 5` returned the entry of sequence 0.
- A client that closes its connection before its timeout (an interrupted process, a cancelled MCP request) leaves its command queued until that timeout.
- **D12.** `--keep-open` sets no exit code from the outcome, and leaves the particle asset that `--create-particle-asset` made while the edited files are restored.
- **D13.** The diagnostics file is written before the restore and the delete, so it does not say whether they happened.
- **D14.** A failure answer can give a wrong reason: a refused `sound.set_property` can say `The sound is not open.`.
- **D9.** Captures: the editor draws the desktop a second time into an image and restores only the render targets of the device; the automation captures are taken during `Update`. See the architecture document.
- Recorded in other reviews: `history.undo` answers `done: true` without undoing when a transaction of the Inspector is open ([D13 of the editor shell review](../audits/retrodoc-review-editor-shell.md); the command calls `EditorHistoryStack.Undo`, which returns without effect then); `--save-project` restores nothing and the restore does not happen in every case ([D17](../audits/retrodoc-review-editor-shell.md)); `sound.set_property` says it is not undoable while the change enters a history that `history.undo` does not reach ([D14](../audits/retrodoc-review-audio.md)); removing a component and reparenting an entity are only possible by remote control ([D15 of the world editing review](../audits/retrodoc-review-world-editing.md)).
- **Not verified.** The MCP server was not run for this document, only read and tested; the play-mode refusal comes from the code and from [Play in the editor](play-in-editor.md), which saw them. The menu check box and the window title were not seen on a screenshot. The start-up options of the table that this document did not launch (dock, content browser, cutscene, texture, static model, animation clip, `--play-smoke`, the smokes script) are described from their parsing and from their guides.

## Screenshots

One screenshot, taken by `capture.window` and shown under Interface: [the editor window](../images/editor/remote-control-and-automation-window.png). No screenshot shows `[Remote Control]` in the title (the capture does not include the title bar) or the checked `Tools > Remote Control` entry (no command opened a menu for this capture).

## Links

- [Architecture of the remote control and the automation](../architecture/remote-control-and-automation.md).
- Editors whose assets the commands edit: [materials](materials-and-shaders-editor.md), [particles](particles-editor.md), [UI screens](ui-screens-editor.md), [sounds](audio-editor.md), [entity assets](world-and-entities-editor.md), [cutscenes](cutscene-editor.md), [asset documents](asset-documents.md).
- [Editor shell](editor-shell.md) (start-up options, menus), [world editing](world-editing.md), [Play in the editor](play-in-editor.md), [editor history](editor-history.md).
- ADR: [0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md), [0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md), [0145](../decisions/0145-editor-remote-control-edits-entity-assets.md), [0331](../decisions/0331-remote-command-for-material-render-states.md).
