# Debug tools

> **Status:** Partial
> **Verified against:** `19e4b7d05`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The debug tool registry of a game: what a tool is, how a game adds its own, and how a build leaves the tools out. Built-in tools for the physics volumes, time and the free camera; no menu, panel or remote command yet.
> **Code:** `CasaEngine/Framework/DebugTools/` (`DebugToolRegistry`, `DebugTool` and its six kinds), `CasaEngine/Framework/Application/CasaEngineGame.DebugTools.cs`, `CasaEngine/Framework/DebugTools/Internal/FreeCamera.cs`, `Directory.Build.props`

## Objective

Give a game one place to declare what it lets a developer change or read while it runs. A tool is written once; the interfaces that show the tools read the registry. How it works inside: [../architecture/debug-tools.md](../architecture/debug-tools.md).

## Concepts

- **Registry** (`DebugToolRegistry`, `CasaEngineGame.DebugTools`): the tools of one game. Two games in one process have two registries.
- **Tool** (`DebugTool`): an identifier, a title, a category, a help text and a kind. An identifier is lower case words (letters, digits, underscores) separated by dots, and unique in its registry.
- **Kinds**: `DebugToggle` (a switch), `DebugNumber` (between a minimum and a maximum, with a unit), `DebugChoice` (one of a list, by index), `DebugVector` (three numbers), `DebugReadout` (a text, only read) and `DebugAction` (run from 1 to its maximum count).
- **Value** (`DebugToolValue`): a kind and its field.
- **Session**: what a game adds while a host session runs (the editor play mode) leaves the registry when the session ends.

## Features

- `Register`, `Unregister`, `TryFind`, `Tools` (in registration order) and `Version`, which changes when a tool enters or leaves.
- `TrySet` and `TryRun` are the only path that writes. They check the kind, the bounds, that numbers are finite, the choice index and availability. A refused value changes nothing, and the error says what is allowed and the current value of a number, a choice or a vector.
- An exception of a tool is caught by the registry, logged once for that tool, and returned as an error. `Read` then gives a value of kind `Readout` with the error text.
- `Unavailable`: a function that returns why the tool cannot be used now, or null.
- At the end of a session the tools added during it are removed, and the other tools get back the values they had when the session began.
- Time tools, which drive `CasaEngineGame.SimulationClock` ([application-and-game-loop.md](application-and-game-loop.md)). Under the editor they are unavailable while nothing is played.

  | Tool | Kind | What it does |
  |---|---|---|
  | `time.pause` | toggle | Pauses or resumes. |
  | `time.step` | action, 1 to 600 | Pauses, then runs that many frames of one physics step each. Pending until they are run. |
  | `time.speed` | number, 0.05 to 1 | Slows the game; multiplies its `TimeScale`, without writing it. |
  | `time.frame` | readout | The number of the last simulated frame. |

  While paused the game gets no new input, its interface is still ([input.md](input.md)) and its sound is silent, after a step too ([audio.md](audio.md)); the previews of the editor still play. A slowed game keeps the sound at its normal speed.
- `physics.debug_draw`: the physics debug view (`PhysicsDebugViewRendererComponent.DisplayPhysics`), off by default in a game; the editor turns it on. Unavailable before the game is initialized.

## Free camera

Draws the game from a camera of its own, to look at a scene from anywhere while it runs, is paused or is slowed. Only the picture moves: the camera the game reads, its screen to world conversions and the camera occluders stay those of the game ([ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md)). Under the editor the tools are unavailable while nothing is played.

| Tool | Kind | What it does |
|---|---|---|
| `camera.free` | toggle | Turns the free camera on or off. |
| `camera.position` | vector | World units. |
| `camera.yaw` | number, -180 to 180 degrees | Heading, growing to the right. |
| `camera.pitch` | number, -90 to 90 degrees | Growing upwards. |
| `camera.speed` | number, 0.1 to 1000 units per second, 10 by default | Speed of flight; panning and the wheel grow with it. |

- The first time it is turned on in a session, it starts from the viewpoint of the game (without the shakes and without any roll). Turned off and on again, it is where it was left. It stays there across worlds, and applies to the active view among the views of the game. The end of a session turns it off and forgets the place.
- `camera.position`, `camera.yaw` and `camera.pitch` can only be set while it is on; off, they read where it would be.
- Controls, those of the editor viewport ([../editor/viewport-camera-controls.md](../editor/viewport-camera-controls.md)): right button to look, with the movement keys to fly (keys by their place on a QWERTY keyboard, arrows too; E and Q, or Page Up and Page Down, along the vertical of the world, +Y or +Z), wheel during the right button for the speed, wheel alone to advance, middle button to pan. It moves in real time, so pause and slow motion do not slow it.
- While it is on, the keyboard and the mouse are its own: the game and its interfaces see them at rest (a held key is seen released once). The gamepad stays with the game. Under the editor, it only takes what is given to a view of the game.
- The projection stays the one of the game: a 2D scene pans but does not zoom. In a scene whose unit is a pixel, raise `camera.speed`.
- A view drawn on demand is drawn again when the camera moves.

There is no key to turn it on: it is reached through the registry only, as long as the menu and the panel are not built.

```csharp
game.DebugTools.TryFind("camera.free", out var free);
game.DebugTools.TrySet(free, DebugToolValue.Toggle(true));
```

## Prerequisites

Not applicable: the registry exists on every `CasaEngineGame`.

## Configuration

- `DebugTools.IsEnabled`: false by default. Nothing reads it yet: no menu opens.
- `DebugTools.MenuKey`: `F10` by default. Nothing reads it yet.
- MSBuild property `CasaEngineDebugTools`, `true` by default. With `-p:CasaEngineDebugTools=false`, `IsAvailable` is false, `Register` and `IsEnabled = true` do nothing, and the first such request writes one warning. The public types stay, so a game assembly built with the tools still loads. The property must be global (on the command line): it has to reach `CasaEngine.csproj`, which other projects build by reference.

## Required components

Not applicable: no component.

## Visible lifecycle

Not applicable: nothing is shown yet.

## C# usage

From `CasaEngine.Tests/DebugTools/DebugToolRegistryTests.cs`:

```csharp
using CasaEngine.Framework.DebugTools;

game.DebugTools.Register(new DebugNumber(
    "test.speed", "Speed", "Test", "A speed.", 0.05f, 1f, "x",
    () => model.Speed, value => model.Speed = value));

if (game.DebugTools.TryFind("test.speed", out var tool))
{
    DebugToolResult result = game.DebugTools.TrySet(tool, DebugToolValue.Number(0.25f));
}
```

`Register` throws `ArgumentException` for an identifier already taken or an invalid description.

## Verified examples

`DebugToolRegistryTests` (ran): every kind, every refusal, the session scope, two independent registries, and that the end of a session keeps no reference to the game.

`FreeCameraTests` (ran): the start from the game viewpoint, the game camera left unchanged, pause and slow motion, the next world, the vertical of a Z-up world, the input the game sees. The gestures were not tried on screen.

## Editor integration

The editor play mode opens and closes the session scope, through `CasaEngineGame.BeginGameSession` and the end of the session. The editor shows no tool yet.

## Constraints

- A delegate of a tool runs on the thread that calls the registry; nothing marshals it to the game thread.
- A tool of the game that must not outlive a session has to be registered after the session began, which is the case for scripts and the game instance.

## Limitations

- No in-game menu, editor panel or remote command yet (change `add-debug-tools-foundation`).
- A play session of the editor does not turn `physics.debug_draw` off when it starts: the volumes stay visible in play mode until a tool or the game turns them off.

## Performance

The registry does nothing per frame; a frame of the free camera allocates nothing (`FreeCameraTests`). `Read` calls the delegate of the tool; a `DebugReadout` may allocate and is meant to be read on demand only.

## Common errors

- A second tool with the same identifier: `ArgumentException` naming the identifier.
- An identifier with a capital or a space: `ArgumentException`.

## Links

- [../architecture/debug-tools.md](../architecture/debug-tools.md)
- [ADR-0485](../decisions/0485-debug-tool-registry-per-game.md)
