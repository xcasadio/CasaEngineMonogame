<!-- Template. Copy it, replace every <placeholder>, delete every HTML comment.
     Keep one section per heading, in this order, none added and none removed.
     A section that does not apply to the system stays, with the single line "Not applicable: <reason>".
     Audience: developers, game designers, level designers and artists. Use the real labels of the interface. Invent no menu, button, shortcut or behaviour. Do not describe internal classes: a type or a method may be named as proof, never a private field nor a copied code expression.
-->

# <Tool name> editor

> **Status:** <Implemented | Partial | Design only>
> **Verified against:** `<short sha of HEAD at verification time>`
> **Verification:** <code, build, tests, demo, editor, manual check missing: only what was really done>
> **Summary:** <one or two sentences: what the document covers>
> **Code:** <paths and symbols>

<!-- PSX imitation (only when established, never when only suspected). One line under the summary of the section concerned:
     > **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (<which one>). See [the review](../audits/retrodoc-review-<slug>.md). -->

<!-- Limitation that comes from a review audit: write it as a plain statement, then the link, for example:
     "<Behaviour> does not <expected>: <fact seen in the code>. See [the review](../audits/retrodoc-review-<slug>.md)." -->

## Objective

<!-- What the tool is for, for someone who makes content. Proof: the tool as it exists in the editor. -->

## Prerequisites

<!-- What must be open or present first (project, world, asset type). Proof: the editor code or the remote-control behaviour that requires it. -->

## Access

<!-- How to open the tool: menu path, content browser action, double-click; and what opening an already open document does to its unsaved changes. Proof: the real label, found in the code. -->

## Interface

<!-- The layout of the tool, named by the labels on screen. Proof: label strings found in the code; a real screenshot when one exists. -->

## Panels

<!-- Each panel the tool fills or opens, what it shows. Proof: panel titles found in the code, and a panel list from the editor when it was driven. -->

## Actions

<!-- What a user can do, one action per line, named as in the interface. Proof: each label and its handler found in the code. -->

## Editable properties

<!-- Properties the tool lets the user change, by the label shown on screen, with ranges as the inspector enforces them; say what a default is (the value of a new entry, or the target of a reset button). Proof: the inspector or editor code. -->

## Workflow

<!-- A short ordered path from opening to a result. Proof: every step is an action listed above; replayed when possible. -->

## Shortcuts

<!-- Only shortcuts found in the code, with the file. Proof: the binding in the code; if none, write "Not applicable: no shortcut found in the code". -->

## Saving

<!-- What is written, where, and when; the save questions asked on close and on quit; what a save refreshes elsewhere in the editor. Proof: the save path in the code; the editor was not saved unless the task asked. -->

## Undo and redo

<!-- What is undoable and what is not (for example a change made during Play), which history applies, and how the label of an entry is formed. Proof: the command or history code; a remote undo check when it was run. -->

## Limitations

<!-- What the tool does not do, unverified points, defects found by the review that touch the documented behaviour. Proof: code markers, review audit link, or the question left open. -->

## Screenshots

<!-- Real screenshots of the tool, taken by automation, one line each in docs/images/README.md; say what each one really shows, a cut label included. Proof: file under docs/images/editor/, named <slug>-<name>.png. A screenshot out of reach is not drawn and not described here: report it to the coordinator, who records it in docs/documentation-coverage.md. With no screenshot at all, write "Not applicable: <reason>". -->

## Links

<!-- The engine guide of the system, related editor tools, spec, ADR. Proof: relative links that resolve. -->
