# ADR-0399: Screen elements are attached to the world

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: the OpenSpec change [`add-world-attached-ui`](../../openspec/changes/add-world-attached-ui/design.md), decisions 1 to 9, approved by the author on 2026-12-23.

## Context

- A name over a character, a floating number or a marker on a door is a small interface element of constant size that follows a point of the world. The engine had `WorldUIComponent`, which draws an interface into a texture shown on a quad of the scene: it shrinks with distance and is lit and hidden like a mesh. Nothing placed an element of a screen on a projected point.
- A view draws with the camera and the poses of the presented time, between two logic steps (ADR-0350). They exist only inside the render scopes the game opens in `CasaEngineGame.Draw`, after every `Update` of the frame. A place computed in `Update` is therefore up to one logic step away from what is drawn.
- `UIRoot.Draw` lays out what is invalid, then draws (ADR-0312). `DefaultUICompositionService.ComposeScreen` has the `RenderFrame` of the view and did not give it to the interface.
- MGUI draws an element through its `RenderTransform`, which changes neither the layout nor the children's; its hit test inverts it.
- How modern engines do it: Unity's UI Toolkit gives the panel position of a world point (`RuntimePanelUtils.CameraTransformWorldToPanel`), Godot projects it (`Camera3D.unproject_position`), Unreal has a screen-space mode of `UWidgetComponent`; the element keeps its size on the screen.

## Decision

- **The attachment belongs to the screen.** `XamlUIScreenBase.AttachToWorld(elementName, UIWorldAnchor)` attaches an element and returns a `UIWorldAttachment`, a value whose `Detach()` does nothing once the attachment was replaced or has ended. `UIWorldAnchor` is a fixed point, an entity or a bone of an entity, with an offset along the axes of the world. The source comes from the code, because the targets of a floating text are chosen while the game runs.
- **The display rules are data.** The optional field `world_attachments` of the `.uiscreen` lists the elements that can be attached: `element`, `pivot`, `offset`, `bounds`, `when_target_lost`, and `preview_point`, which only the editor reads. Every `XamlUIScreenBase` built from an envelope checks it when it loads. Its errors are apart from those of the other fields, so a screen written in C# refuses nothing it accepted before.
- **Placed when the view is drawn.** `IUIViewRuntime` gains `Draw(in RenderFrame frame)`, a default interface method that calls `Draw()`; the composition calls it. `UIRoot` lays out, places the attached elements of every screen of its stack, frozen ones included, then draws. The point goes through `frame.ViewProjection` to a normalized position of the view, then to the bounds of its desktop, so the size the scene is rendered at does not count (ADR-0333).
- **Written to `RenderTransform.Translation`.** No layout is done again. The top-left corner of the element is rounded to a pixel of the screen, not to a design pixel. While the element is attached, this value and its `Visibility` belong to the attachment. The XAML declares the element `Hidden`; an enter or exit effect, a transition, a visual state or a screen animation that moves it is refused at load, and so is an attached element inside another one. They go on a child.
- **Bounds hold the point, not the rectangle.** `none`, `clamp` or `hide`, in the window of the screen less its margins. A point behind the camera or outside its near and far planes is always hidden.
- **A lost target is told apart from one that is not ready.** An entity marked for removal, out of its world since the attachment (an internal exit count of `Entity`), or on another skeleton is lost: `hide` ends the attachment, `keep` leaves the element on the last point read. Both let go of the entity. An entity that has not entered its world yet, or a bone whose drawn pose is not there yet, only hides the element for the frame.
- **The stack ends the attachments** of a screen it takes away, after `Hide`, which a screen can override without calling its base. `Dispose` does it too.
- **No camera, no element.** `Draw()` hides the attached elements and writes one warning per screen: this is the case of `WorldUIComponent` and of the window interface.

## Consequences

- An attached element is part of the interface of its view: it is drawn at the rank of its screen and of its place in the document, and the order of ADR-0391 is unchanged. It is not hidden by the scene.
- In split screen, each view has its own screens, so each one is attached in its own view.
- Attaching and placing allocate nothing; a test measures 32 attached elements over 60 frames.
- The offset and the pivot are fixed for an element. Several texts at once are several declared elements the game takes in turn; a rise or a stagger is an animation of a child.
- An element shows only inside the bounds of its parents, and a scale or a rotation of its own render transform moves its pivot: put the element directly in a panel that fills the window, and what turns or grows in a child.
- An animation a screen written in C# starts itself on `RenderTransform.Translation` cannot be seen at load. The attachment writes over it.
- An entity that never enters its world is held until `Detach()` or until the screen leaves its stack. An entity that changes parent leaves its world and comes back: its attachment is lost, and the game attaches again.
- A host that composes its interface itself must call `Draw(in RenderFrame)`.

Set aside: a component on the entity, which would have to choose a view and a screen; a registry in `UIRoot`, which would repeat the stack; placing in `Update`; `CanvasLeft` and `CanvasTop`, which lay out again on each frame; attributes in the XAML, since MGUI does not know the world; a search of `World.Entities`, which does not list a child entity.

See also: ADR-0278, ADR-0312, ADR-0333, ADR-0345, ADR-0350, ADR-0391.
