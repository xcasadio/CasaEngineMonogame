# ADR-0426: A data-driven screen names its game class

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-ui-screen-class/design.md` (decisions 1 to 6), approved by the coordinator on 2026-12-23 under the author's mandate of the same day

The number is provisional: open branches also add records.

## Context

- `open_screen` always built a sealed `DataDrivenScreen` (ADR-0078). A screen described in data could hold no rule of the game, such as two cursors or a choice checked against another.
- A gameplay mode already names its class in data (`mode_class_name`), found by its full name in the registered gameplay assemblies (ADR-0075). That lookup needs a public constructor without parameters.
- Unreal extends the `UUserWidget` class behind a widget, Unity puts a `MonoBehaviour` next to the document of the interface, and Godot attaches a script to a node, which does not run in the editor by default.

## Decision

- **The envelope names the class** in the optional `screen_class_name`. It derives from `DataDrivenScreen` and is found like `mode_class_name`. Every way the game opens a data-driven screen follows it.
- **The engine creates the class, then gives it the envelope**, the context and the parameters. A constructor with parameters was refused: it needs a second lookup, and every class would repeat it.
- **A missing or wrong class fails the opening**, with the key, the class and the file in the error. There is never a fallback to a screen without its class.
- **The engine keeps the order of the load.** The class starts in `OnLoaded`, after the checks and before the open command and the first frame. It hears each command in `OnCommand`, and can call `GetParameter`, `SetDefaultFocus`, `TryRunCommand`, `PlayAnimation` and `StopAnimation`. `Game` gives it the services and the inputs.
- **`PlayAnimation` and `StopAnimation` are no commands**, like those of `UUserWidget`: they block no input, and several animations play together.
- **The editor never creates the class.** The asset keeps the name as text and never the type, so that a script reload can unload the assembly.

## Consequences

- A screen without `screen_class_name` reads, behaves and is written as before.
- A screen that opens another one does not check the class of that one when it loads: it would have to read the envelope of every target.
- C# code that builds a `DataDrivenScreen` itself chooses the class; the field is not read.
- A class that overrides `Update`, `Hide` or `Dispose` must call the base method.
- The `completed_command` of an animation follows the rule of a click. When two of them end on the same frame, only the first command runs.
- The assembly of a closed screen unloads only with the MGUI commit `4ec6616d`, not in the submodule yet: before it, MGUI keeps the assembly. The test is skipped until then.
- If the editor opens data-driven screens in play mode one day, stopping the session will have to close them before a script reload.
