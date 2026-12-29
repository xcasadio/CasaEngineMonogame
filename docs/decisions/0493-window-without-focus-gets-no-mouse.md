# ADR-0493: A window without the focus gets no mouse input

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: defect reported by the author ("a window in front of the editor, so it has no focus, and it still receives the mouse events, which moves the viewport camera")

## Context

The engine runs on MonoGame DesktopGL 3.8.5.1. There `Mouse.GetState(window)` calls `SDL_GetGlobalMouseState`: it reports the cursor and the buttons of the whole desktop, whatever window has the focus. `MonoGameWindowInputSource` passed that state on, so the editor and any running game reacted to clicks made in another window.

## Decision

`MonoGameWindowInputSource`, when it is given a focus test, hides the mouse while the window is inactive (`InactiveWindowMouseFilter`):

- the pointer stays where it was (outside the window until the first focus), every button is up, the wheels do not turn;
- a gesture in progress therefore ends where it was, as a release;
- the first read with the focus back only places the pointer; the buttons are reported from the next read on, so the click that gives the focus still acts, with no pointer movement on the frame of the press;
- what was turned on the wheels meanwhile is never delivered.

One exception: files dropped from another program arrive while the window has no focus, and the Content Browser takes the element under the pointer as their folder. When a drop is queued, the next read gives the real pointer position, buttons still up and wheels still, so the hovered element is computed there in the frame that reads the files. The pointer then stays at the drop position.

A drag that leaves the window keeps the focus and is not concerned. Injected snapshots (editor automation) and the remote control do not go through this read.

## Consequences

- The editor and games behave the same; a game that wants the mouse in the background would need a source of its own.
- Hovering or turning the wheel over the visible part of an unfocused editor does nothing until it is clicked.
- While files are dragged over an unfocused editor nothing is highlighted; the folder is the one under the pointer at the drop.
- A button held when the focus is lost is seen as released at the same place, so a press on a UI button completes as a click and a gizmo drag is kept.
- A source built without a focus test, `Win32WindowInputSource` (no instance in the repository) and MGUI's `MonoGameRawInputSource` (used when no source is given) are unchanged.
- The source expects one read per frame, which `FrameCachedWindowInputSource` gives.
- The author tried the behaviour by hand in the editor (`85f5dc890`) and accepted it on 2026-12-25.
