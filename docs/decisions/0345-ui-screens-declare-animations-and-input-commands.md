# ADR-0345: Data-driven UI screens declare animation trees and input commands

- **Status**: Accepted
- **Date**: 2026-12-22
- **Source**: OpenSpec change `openspec/changes/add-ui-screen-animations` (design decision 8), and the author's answers of 2026-12-22 recorded in its `proposal.md`

## Context

- Numbered ADR-0321 until 2026-12-23: origin/main had published another decision (fog settings) under that number in the meantime, and this record took the next free number when the two lines merged.
- ADR-0334, accepted on origin/main the same day, gives screens `animate` and `wait_animations`: one flat property animation per action, a wait that holds the list and blocks the input, and no nested sequence. The author kept both on 2026-12-23. This record covers what ADR-0334 leaves out: a whole animation tree (sequences, nested groups, repeats) that plays without holding the list, a command started by its end, and commands started by a named input, which keep running while the tree plays.

- A data-driven screen (`DataDrivenScreen`, ADR-0078 to ADR-0082) could not play an animation, react to an input other than Submit and Cancel, or chain an action to the end of a duration. MGUI already has a time-driven animation engine and a JSON document for a whole animation tree (`UIAnimationSerializer`), but those animations only start from code; ADR-0011 of MGUI keeps XAML triggers and declarative storyboards out of scope.
- The need comes from the menus of a converted game (title screen: entrance slides, blinking text, exit on one precise button or on its own after a delay). It is stated generically: nothing specific to that game enters the engine or the editor.
- The author's rule of 2026-12-22: implement features as a modern engine would (Unity, Unreal, Godot), do not recreate console behaviour, and add no non-modern exception.
- `UINavigationInput` already reads the project's UI `ButtonsMapping` (ADR-0080) and only looks at entries named after a UI `InputAction`.

## Decision

- **`ui_animations`**: an optional array of `{ "name", "animation", "completed_command"? }` in the `.uiscreen` envelope. `name` is non-empty and unique in the screen. `animation` is the MGUI animation document (`version`, `root`) kept as written, as raw JSON: it is read after the XAML is loaded, because the elements it names exist only then, and the editor writes it back unchanged. The nodes name XAML elements by their name; the root targets the window when it names none. Durations are times (`TimeSpan` strings such as `00:00:00.5`), never frames.
- **`input_commands`**: an optional array of `{ "input", "command" }`. `input` is the name of an entry of the project's UI `ButtonsMapping`, `command` a declared command. The command starts on the press, never while the input stays down or repeats, under the rules of a button click. Two entries may name the same input; a press runs the first one declared (author's ruling of 2026-12-23).
- **`play_animation`**: a new action, `target` = the name of a declared animation. It starts the animation and the action list goes on at once, like `fade_screen`. It is allowed in `on_open_command` and before a `wait_fade`. There is no `wait_animation`: a sequence is declared inside the animation tree.
- **Animation completion is the only delay mechanism.** An animation may name a `completed_command`, started when it ends; an idle delay is the duration of an animation, and there is no timer. Nothing starts when the animation is cancelled (screen closed). Restarting a running animation starts it again from its beginning, and its completed command starts once, at the end of the last play.
- **Same rules as a button click**: a completed or input command goes through the pending command, so nothing starts while another command runs or when the screen is not at the top of its stack. The first command retained wins. A screen reads no input command on its first update, which a screen opened by a command gets on the frame of the press that ran it: one press does not run a command on both screens.
- **Navigation entries are refused in `input_commands`**: the load fails when the project has no UIInputMapping, when the input is not in it, or when it carries the name of a UI navigation action, because `UINavigationInput` already reads those and one press must not do two things. A load also fails on a malformed, unknown-named or wrongly-typed animation, or an animation or input that names an undeclared command.
- **Explicit cancel on close**: when the screen is hidden, it cancels each of its running animations and unsubscribes, whatever way the screen stack removes the window; no completed command starts.
- **UI animations follow the UI clock**: they advance with the MGUI animation clock, fed with the elapsed time of each frame, and ignore the world time scale and the world pause.

Alternatives considered:

- A catalogued `.uianimation` asset: rejected by the author, one more asset type for a need specific to the screen.
- Binding Submit to a Start input in the project mapping and focusing a button: possible with no engine change, rejected by the author, since Start would then mean Submit in every menu.
- An idle timer separate from animations: rejected by the author.
- XAML event triggers: out of scope in MGUI (ADR-0011 of MGUI).

## Consequences

- A `.uiscreen` stays additive: both fields are optional, absent by default and not written when empty; an existing file loads and saves unchanged. Rolling back makes `play_animation` an unknown action, refused at load.
- Only the animatable paths of `UIAnimationTargets` can be used (for example `Opacity` and `RenderTransform.*`), so a fade or a blink goes through `Opacity` or `fade_screen`.
- MGUI counts a nested group for its whole length on its parent's timeline (MGUI fix made for this change): a sequence that ends with a nested blink runs its completed command after the blink.
- The screen editor keeps both fields on save and its preview plays an animation without running any command; editing animations (timeline) is a later change.
- Menu animations do not slow down or pause with the world: the engine does not link the UI clock to the world time scale, and linking it would be another change.
- The order inside one `DataDrivenScreen.Update` is fixed: inputs are read first, then animation endings; the first command retained by the pending command wins.
