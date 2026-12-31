# ADR-0400: Play runs the open world or the full game, in the viewport

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-add-game-lifecycle-and-full-play/design.md` (decisions 5 to 7, 9 and 11). It completes ADR-0018, ADR-0259 and ADR-0260 and replaces none of them.

## Context

- Play starts from a copy of the edited world. It never opens the first screen of the project, the screens of the cutscenes or the interface mapping, so a game cannot be tried from its menu.
- The edited world stays the current world until the copy loads. A load by name clears the current world, which would then be the edited one.
- A game in Play that changes its display settings writes them in the project settings of the editor.
- What a game leaves in the services of the engine (time scale, volumes, screen effects, screens) stays after Stop.

## Decision

- **Two modes.** `Open world` keeps today's behaviour: the policy `EditorSimulation`, a copy of the edited world, no interface of the game. `Full game` uses the policy `EditorFullGame`: the game chooses its first world, or takes the one of the project, and its first screen, its cutscene screens and videos and its interface mapping run. It refuses demo worlds (ADR-0313) like the launcher. Both create the game instance (ADR-0399), which reads the mode in its context.
- **The edited world is set aside before the game starts.** The session puts it to sleep (ADR-0259) and detaches it without clearing it. A load by name of that world gives a new world made from the copy taken at the start, so unsaved changes are played and never altered. The other worlds come from the disk.
- **Order of a start.** Abandon the gesture in progress, reload the scripts or plugins that changed, take the copy, start the session.
- **An end in independent steps.** Silence the sound, clear the current world, shut the game instance down, clear the worlds the game left, remove the views of the game, reset the services of the engine, bring the policy and the edited world back, then the view of the editor. A step that fails is logged and the next one runs.
- **Simulated display.** Under a host, `ApplyDisplaySettings` keeps the requested values and changes neither the window, the device nor the project. `GetDisplaySettings` and `SaveDisplaySettings` use those values.
- **Options.** The mode and the launch arguments are chosen in the bar of the viewport and kept in `.casaeditor/play.editor.json`, for each project. The remote command and the automation ignore that file: they give their own mode and arguments, and the open world by default.

Rejected: a separate launcher process for `Full game`. It would read the disk and not the unsaved changes, would need its own pause, captures and remote control, and would keep the game assembly open during the next build.

## Consequences

- A project without a game instance plays as before in `Open world`, with three wanted corrections: the view follows an active camera, a world loaded by name is cleared at Stop, and a game no longer writes the project's display settings.
- The game shares the process of the editor: a native crash or an endless loop takes the editor with it.
- Full screen and the real resolution are checked with the launcher, which stays the reference.
- Assets are shared between the edited world and the played one: a game modifies a copy.
- The end does not restore the mute of a bus, nor the static fields of the game. The mute, and the save folder of the game in
  the editor, are settled by ADR-0454.
