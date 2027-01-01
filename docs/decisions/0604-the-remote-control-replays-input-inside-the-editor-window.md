# ADR-0604: The remote control replays mouse and keyboard input inside the editor window

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: task given to the agent after the precise viewport pick trial, where clicks had to be replayed with a throwaway tool (`essai/clics-simules`)

## Context

The remote control (ADR-0092) reads and changes the world but cannot click, drag or press a shortcut, so picking, gizmo drags and drag and drop could not be checked from outside. `--dock-input-drag` already fed mouse states to the window input source of the editor. The command line and the MCP server open one connection for each call.

## Decision

- One command, `input.replay`, takes a sequence of steps (pointer moves, left, right and middle buttons, wheel, keys, waits, captures) and answers once it has played. No new protocol message.
- The steps are played by `EditorInputReplay`, the window input source that wraps the devices. `--dock-input-drag` uses it too.
- While it plays, the devices of the computer are ignored (pointer, buttons, wheel, keys, typed text, dropped files). They are never written: no `SendInput`, no cursor move.
- Every button and key is released at the end of the sequence. No held state outlives a call: the remote dispatcher tells a deferred command
  whenever its call ends without it (time out, refusal, exception, answer given by the pipe thread), and the replay bounds itself: a capture
  not taken within 600 frames ends it.
- The Escape key of the computer stops a replay, and the call answers that it did.
- A replay is refused while a button or a key of the computer is held, and after it the devices are read again at once, except the keys and buttons they still hold: each stays ignored until it is released, for 60 frames at most.
  Both wheels of the devices, vertical and horizontal, are ignored while it plays, not delayed.

## Consequences

- A gesture that needs a picture in the middle takes a `capture` step inside the same sequence: state cannot be carried from one call to the next.
- A client that disconnects does not stop its sequence: it plays to its end (at most 3600 frames) and releases.
- Text cannot be typed into a field: characters come from the window text events, which a replay does not produce. A file cannot be dropped from outside the window.
- The wheel value the editor reads keeps the notches a replay added, so it never jumps back.
- Code of the editor that reads `Keyboard.GetState` or `Mouse.GetState` itself does not see a replay; the two such reads of the Content Browser now read the keyboard of the editor window.
