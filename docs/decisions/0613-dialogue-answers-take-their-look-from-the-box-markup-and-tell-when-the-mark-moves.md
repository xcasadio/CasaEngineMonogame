# ADR-0613: Dialogue answers take their look from the box markup, and the box tells when the mark moves

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/style-and-mark-dialogue-choices/`, branch `feat/dialogue-choices`. The author accepted the four recommendations of `design.md` on 2027-01-01.

## Context

- `DialogueScreen` creates one button per answer in code, with the look of the theme. A style of the box markup does not reach them: MGUI resolves styles when it reads a document. A project can only change the theme of the whole box.
- The mark always starts on the first answer. `IDialoguePresenter.ShowChoices` takes the labels only.
- The box keeps the marked answer to itself. A game that wants a cursor sound has nothing to listen to: `ChoiceSelected` is raised by the confirm, and the focus event of the desktop does not tell which button is which answer.

Unity builds the rows of a list from a template of the markup ([`ListView`, `item-template`](https://docs.unity3d.com/Manual/UIE-uxml-element-ListView.html)), has a first selected object ([Event System](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-EventSystem.html)), and tells a selection (`OnSelect`) from a confirm (`OnSubmit`) ([Supported Events](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/SupportedEvents.html)). Unreal creates each entry of a list from `entry_widget_class` ([ListViewBase](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/ListViewBase?application_version=5.2)) and has `bp_on_item_selection_changed` ([ListView](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/ListView?application_version=5.2)). Godot gives the first focus with `grab_focus()` ([GUI navigation](https://docs.godotengine.org/en/stable/tutorials/ui/gui_navigation.html)) and emits `focus_entered` ([Control](https://docs.godotengine.org/en/stable/classes/class_control.html)).

## Decision

- **The look is a button of the box markup.** A `Button` named `btnChoice` inside `pnlChoices` is the template of the answers: it is taken out of the parsed document, and each answer is a copy of it. The screen writes the label in an empty button or in the text block that is its direct content; any other content binds to `Text` and `Index`, as in an item template. Without it, the answers keep the look they have.
- **A template never leaves the player stuck.** A box that shows answers blocks the player until one is chosen. A template that is in the wrong place, is not a button, holds a named element, cannot be built, or gives an answer that is disabled, hidden or unable to take the focus is refused: one warning, and the whole list keeps the look it has without a template. The check reads the own state of the buttons once built, so a style counts too, and a panel that is still collapsed does not. A binding or a resource of the template on `IsEnabled`, `Visibility` or `IsHitTestVisible` is refused as well, since it could hide an answer later; no attribute of the markup sets whether a button can take the focus.
- **The first marked answer comes with the list**: `ShowChoices(labels, initialIndex)`, 0 by default. An index outside the list is refused before anything changes.
- **`DialogueScreen.MarkedChoiceChanged` follows the mark the player sees.** It is raised when the mark goes from one answer to another. The opening of a list, a hover, a click and a focus that comes back to the same answer do not raise it. At the first and the last answer an arrow moves nothing, so it raises nothing. `MarkedChoice` gives the index of the last answer seen marked: it stays while another element of the box, such as the close button, has the focus.

**Rejected**: options of `DialogueBoxOptions` for the colors and the margins (they would repeat the attributes of a button in code, out of sight of the screen editor); a named style applied to the buttons made in code (it cannot change what an answer is made of).

## Consequences

- The look of the answers is seen and edited in the screen editor, with the rest of the box. No file format changes.
- All the boxes of a project share one look, since a project has one replacement markup.
- MGUI gains a public way to take a named element out of a parsed document, and to read what the check needs of it, with its own record.
- An element inside the template cannot have a name: a window refuses two elements of the same name (MGUI ADR-0013).
- A template that gives no `FocusedBackground` may hide the mark: the documentation says so.
- The presenters written by a game still compile. They refuse another first answer than 0 until they implement it.
- The event comes with the update of the box: two moves read before the same update make one event, and a confirm read before it can make it missed.
- An answer cannot be disabled: it is a label. That would be another feature.
- The sound stays in the game, in the handler of the event.
