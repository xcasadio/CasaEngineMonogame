# ADR-0615: The engine has its own icon, built from one SVG

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: the author gave the drawing (a black gear with a yellow C on yellow) and asked for it wherever the MonoGame logo or a default icon was used.

## Context

The executables of the launcher, the editor, the demos, the sample game and the MGUI programs carried the `.ico` of the MonoGame project templates. MonoGame DesktopGL gives a window the embedded resource `Icon.bmp` of the executable's assembly, and its own logo without one (ADR-0601).

## Decision

- The source of the icon is `Branding/CasaEngine-Gear-v2.svg`, kept as the author gave it. `Tools/make-engine-icon.py` builds `Branding/CasaEngine.ico` (16, 20, 24, 32, 40, 48, 64, 128 and 256 px) and its copy `MGUI/CasaEngine.ico`, since MGUI is a repository of its own. It needs the Python standard library and Microsoft Edge; the engine gains no dependency.
- Every program names that file as `ApplicationIcon` and embeds the same file as `Icon.bmp`: SDL cannot read an `.ico` there, MonoGame then sets no window icon, and Windows shows the icon of the executable.
- At 16, 20 and 24 px the edges between black and yellow are tightened, so that the C stays readable. The drawing does not change.
- A published game keeps the icon its `publish.json` names; without one it gets the icon of the engine.

## Consequences

- The window icon of every program rests on a load that fails silently, as ADR-0601 says for a publication: check it after an upgrade of MonoGame or SDL.
- The `.ico` files are generated and committed. Another version of Edge may draw slightly different edges.
- The gameplay project `CasaEngine.RPGDemo` is a library: its unused `.ico` is removed and not replaced.
- The command line tools keep the default icon of a console program.
