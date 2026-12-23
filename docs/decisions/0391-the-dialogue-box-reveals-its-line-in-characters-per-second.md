# ADR-0391: The dialogue box reveals its line in characters per second

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: [openspec/changes/add-world-anchored-dialogue-and-screen-input-policy](../../openspec/changes/add-world-anchored-dialogue-and-screen-input-policy/design.md), branch `chantier/world-dialogue-mesh-flipbook-bone-attachment` (Q1 to Q6 of `proposal.md` approved by the author with their recommendations on 2026-12-23), design decisions 1 to 3.

## Context

- `DialogueScreen` sets the whole line at once (`CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs`, `RefreshLine`), the speaker being prefixed as `[b]speaker[/b]\n`.
- The markup of a line is already parsed (Yarn syntax) and carried by `DialogueLine.Attributes`, positions in the cleaned text (`DialogueMarkupAttribute`).
- `MGTextBlock` lays its whole text out once and truncates only its drawing (`TextProgress`, a fraction of its character count, which counts the characters of its text runs, not the tags nor the line breaks). A fraction does not give an exact whole number of characters, and its built-in reveal (`TextCharactersPerSecond`) has one fixed speed.

How modern engines do it: Godot `RichTextLabel.visible_characters` (or `visible_ratio`) hides the characters of a text already laid out; Unity TextMeshPro `TMP_Text.maxVisibleCharacters` does the same without changing the layout; Yarn Spinner for Unity has a typewriter effect and a `[pause=…/]` marker. Common: the layout is the one of the full text, and a count of visible characters advances with time.

## Decision

- **Hidden characters through MGUI (Q1 (a)).** `MGTextBlock` gains a whole limit of drawn characters that leaves the layout alone, through a plan of the MGUI submodule and under its rules (MGUI ADR-0050); the engine sets it.
- **A pure reveal schedule.** `DialogueRevealSchedule` (`CasaEngine/Framework/Dialogue/Presentation/`) is built once per line from the line text, its attributes and the box speed. It gives the number of visible characters for a time elapsed since the reveal started, computed from the bounds of its segments, never accumulated, so the result does not depend on the update rate. It counts the characters of the line text as the formatted text of MGUI does: a line break counts none and costs no time, a tab counts the four spaces MGUI draws for it, a backslash that escapes a `[` counts none.
- **Markup.** `[speed=c]…[/speed]` reveals the characters it covers at c characters per second (c > 0); `[pause=s/]` holds the reveal s seconds (s >= 0) at its position; at the end of the line, it holds the end of the reveal (`RevealCompleted` comes s seconds after the last character). A `speed` or a `pause` with an invalid value (not a number, `speed` <= 0, `pause` < 0) refuses the line with a `FormatException` that names the attribute and its value (`AGENTS.md` §9.10), whatever the speed of the box: `DialogueService.ShowLine` and `TryOpen` check it (`DialogueRevealSchedule.Validate`) before the state, the current line or any event changes, so the error reaches the caller that showed the line, never a subscriber. `YarnDialogueRunner` then stops the dialogue, as it does for a command handler that throws. A box fed by another presenter that does not check warns once and shows such a line whole. `[space=n/]` (n a whole number from 1 to 9999) is handed to the text block as its `[space=n]` tag at its position (MGUI ADR-0050), a fixed horizontal space that counts no character, so the reveal is unchanged; a tag that would follow a backslash is put before the run of backslashes, which would escape it. Any other `space` value refuses the line as an invalid `speed` does. Any other attribute is ignored by the reveal.
- **API of the box (additive).** `CharactersPerSecond` (float, 0 by default: the whole line at once, the behaviour before this record), `IsRevealing`, `CompleteReveal()`, event `RevealCompleted` raised once per line, reached or skipped. The speaker is visible from the start. A new line starts again from its first character. The box has no input of its own: the game decides when to skip.

## Consequences

- A line is typed at a speed in seconds with local speeds and pauses, and its words never jump to the next line while it is typed.
- A project that sets nothing sees no change.
- An invalid `speed` or `pause` stops the line instead of being shown wrong.

See also: ADR-0392, ADR-0393, ADR-0394.
