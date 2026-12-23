# Input Routing Architecture

> **Status:** Implemented
> **Verified against:** `76fcbb6ca`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The single input model shared by in-game views, editor viewports and MGUI: one raw snapshot per frame, routed per view by `InputRouter`, with the responsibility split between host, view manager, router, UI runtime and editor controllers.
> **Code:** `CasaEngine/Framework/Input/InputRouter.cs`, `ViewInputContext`, `IWindowInputSource`, `ViewManager`, `IUIViewRuntime`, `WorldViewportPanel`

## Objective

A single input model shared by in-game views, editor viewports, and MGUI.

## Canonical Flow

1. Window host acquires a single raw snapshot per frame.
   - keyboard state
   - mouse buttons
   - mouse screen position
   - wheel values (carried by the mouse state)

2. Engine translates the raw snapshot into per-view input contexts.
   - `ViewManager` owns screen-space to view-local conversion
   - `InputRouter` decides which view receives input
   - the result is a `ViewInputContext` bound to one `RenderView`

3. UI runtime exposes capture state but does not own gameplay logic.
   - `IUIViewRuntime.IsPointerOverUI`
   - `IUIViewRuntime.IsPointerCaptured`
   - `IUIViewRuntime.IsKeyboardCaptured`
   - `IUIViewRuntime.HasModalInput`

4. Runtime consumers read the routed context.
   - gameplay systems consume `InputComponent`
   - editor camera controller consumes the routed context for its view
   - editor gizmo controller consumes the routed context for its view

5. UI panels stay visual.
   - `WorldViewportPanel` creates and displays the `RenderView`
   - it may request focus or activation
   - it must not poll Win32 or own camera/gizmo rules

## Responsibility Split

### Window host

Responsible for:
- acquiring one raw snapshot
- exposing it to MGUI and engine routing

Must not:
- decide gameplay focus
- decide which editor tool reacts to input

### ViewManager

Responsible for:
- tracking active views
- input capture ownership
- screen to view-local coordinate conversion

Must not:
- implement editor camera or gizmo behavior

### InputRouter

Responsible for:
- modal / capture / pointer / keyboard-focus arbitration
- producing one coherent `ViewInputContext`
- routing the same context model in editor and in-game

Must not:
- read UI panel state directly
- rely on editor-only workarounds

### IUIViewRuntime / MGUI

Responsible for:
- pointer-over-ui state
- keyboard capture state
- modal state
- widget-level consumption inside the view

Must not:
- own gameplay camera rules
- own editor gizmo rules
- decide engine-side focus policy outside the contract it exposes

### Editor runtime controllers

Responsible for:
- editor camera navigation
- gizmo hover / selection / drag
- editor-only hotkeys

Must not:
- poll window input directly (the shell-level shortcuts of `GameEditor` are the exception: F5, Ctrl+Z, Ctrl+S and the others are read from `GetKeyboardState()` of the frame snapshot even when the window is inactive, and without asking whether MGUI handled the key; see [editor-shell.md](../architecture/editor-shell.md), defect D14 of the [review](../audits/retrodoc-review-editor-shell.md))
- duplicate routing decisions already made by `InputRouter`

### WorldViewportPanel

Responsible for:
- creating the panel content
- binding the rendered texture
- resizing the surface
- requesting activation / focus when appropriate

Must not:
- call `Keyboard.GetState()` or `Mouse.GetState()` for behavior decisions
- intercept Win32 wheel messages
- own gizmo update logic
- own camera movement logic

## Runtime Objects

### WindowInputSnapshot
A raw host-level snapshot for one frame (`CasaEngine/Framework/Input/IWindowInputSource.cs`), produced by an `IWindowInputSource` (the four implementations in the runtime are `Win32WindowInputSource`, `MonoGameWindowInputSource`, `FrameCachedWindowInputSource` and `ProjectedMouseInputSource`; the editor builds a `FrameCachedWindowInputSource` around a `MonoGameWindowInputSource` in `GameEditor.Initialize`, and no construction of `Win32WindowInputSource` exists in the repository outside its own file).

Fields:
- `long FrameId`
- `KeyboardState KeyboardState`
- `MouseState MouseState`

### ViewInputContext
A routed view-local input payload (`CasaEngine/Framework/Input/ViewInputContext.cs`).

Fields:
- `ViewId ViewId`
- `long FrameId`
- `KeyboardState KeyboardState`
- `MouseState MouseState`
- `Rectangle ScreenBounds`
- `Point ScreenPosition`
- `Point LocalPosition`
- `int VerticalWheelDelta`
- `int HorizontalWheelDelta`
- `InputRoutingState RoutingState`

`IsFallback` is true when the routing reason is `InputRoutingReason.Fallback`.

Not verified by hand: the editor was not launched for this document, so the routing of real keyboard and pointer input between the shell, the viewport and the panels comes from the code and the tests only.
