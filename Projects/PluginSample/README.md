# PluginSample

A project whose code is one plugin, `Spinner`, with a part for the game and a part for the editor (ADR-0393, ADR-0394). `PluginSample.json` names no gameplay DLL: it lists the plugin.

## Content

- `SpinnerWorld.world`: a camera and two red boxes, `Slow` (45 degrees per second) and `Fast` (-180 degrees per second). A `SpinnerComponent` turns each one.
- `Plugins/Spinner/Spinner.casaplugin`: the manifest, with the two modules.
- `Plugins/Spinner/Source/Spinner.Runtime`: the component and the entry point of the game module.
- `Plugins/Spinner/Source/Spinner.Editor`: the details of the component (the speed in two units), the `Spinners` panel and the command `Tools > Spinner > Reverse All Spinners`.
- `Models/` and `Images/`: copies of the red box of `Projects/GameInstanceSample`.

## Build

`Plugins/Spinner/Binaries/` is generated and not committed. `CasaEngine.MonoGame.sln` builds the game module and `CasaEngine.Editor.MonoGame.sln` builds both. In the editor, `File > Build Scripts` builds and reloads them.

## Run

In the editor, open `PluginSample.json`. In the game:

```bash
CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe Projects/PluginSample/PluginSample.json
```

The game never reads the editor part: it starts the same way without `Plugins/Spinner/Binaries/Editor`, which a shipped game leaves out with `Source`.
