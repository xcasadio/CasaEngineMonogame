# Dialogue choices and bitmap fonts (engine)

> **Status:** Implemented
> **Verified against:** `724ba94b7`; the typed reveal, the anchored box and its animations against `088fd33f0`; the font errors against `762349751` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** Generic choice state of the dialogue pipeline (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`), registration of fixed-size bitmap fonts in the MGUI text engine, replacement of the dialogue box markup by a project asset, the typed reveal of a line (`CharactersPerSecond`, `[speed]`, `[pause]`, `[space]`), a box anchored on a world point with a tail (`Anchor`, `TailSide`), and its opening and closing animations (`OpenAnimation`, `CloseAnimation`).
> **Code:** `CasaEngine/Framework/Dialogue/` (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`, `DialogueRevealSchedule`, `DialogueAnchor`, `DialogueWindowAnimation`), `CasaEngine/Framework/UI/UIWorldProjection.cs`, `MGUI/MGUI.FontStashSharp/FontStashSharpTextEngine.cs`, `ProjectSettings.DialogueScreenAsset`

Generic mechanism of the dialogue pipeline (`DialogueService` / `IDialoguePresenter` /
`DialogueScreen`; see [yarn_spinner_integration.md](yarn_spinner_integration.md) for the
architectural context, and [dialogue-and-fonts.md](dialogue-and-fonts.md) for the entry point of the whole system). Design decision: **the engine carries no
game-specific semantics** (no closing mask, no `Result`, no `\` control codes: all of that stays on the DLL
side). The engine exposes only the **mechanism**: a generic choice state and a path to register a
bitmap font.

---

## 1. Choice state on `DialogueService` / `IDialoguePresenter`

`DialogueRuntimeState` has three members:

```text
Closed            no dialogue open
Open              dialogue open, one line shown
AwaitingChoice    dialogue open, a choice list shown, waiting for a selection
```

`IsOpen` is `true` for `Open` **and** `AwaitingChoice`: the dialogue box stays open while a choice is
shown.

`IDialoguePresenter` exposes:

```csharp
IReadOnlyList<string> Choices { get; }   // empty outside AwaitingChoice
bool HasChoices { get; }                 // Choices.Count > 0

event EventHandler<DialogueChoiceSelectedEventArgs> ChoiceSelected;

bool ShowChoices(IReadOnlyList<string> labels);  // labels not empty, otherwise ArgumentException
bool ShowChoices(IReadOnlyList<string> labels, int initialIndex);  // the answer marked at first, 0 otherwise
int InitialChoiceIndex { get; }                  // of the current list, 0 outside AwaitingChoice
bool SelectChoice(int index);                    // the UI reports the selected index
```

`DialogueChoiceSelectedEventArgs` carries `SelectedIndex` and the `Labels` shown at the time of the
selection.

### Life cycle

```text
ShowLine(...)              → Open
ShowChoices(["Yes","No"])  → AwaitingChoice, Choices = ["Yes","No"]
SelectChoice(1)            → Open, Choices empty, then ChoiceSelected(SelectedIndex=1, Labels=["Yes","No"])
Close()                    → Closed, Choices empty
```

- `ShowChoices` always replaces the previous list (defensive copy): a second call, with or
  without a selection in between, never leaves labels of the previous call in `Choices`.
- `SelectChoice` outside `AwaitingChoice` returns `false` with no effect. An index out of range throws
  `ArgumentOutOfRangeException`.
- `Close()` clears `Choices` whatever the current state.
- `ShowChoices(labels, initialIndex)` throws `ArgumentOutOfRangeException` for an index outside the list, before anything changes.
  A presenter of a game that only has the older method marks its first answer, and refuses another index with `NotSupportedException`.
- Choose the first mark with that index, not with `Focus()` on a button: the box takes the focus back from the first answer, which the interface
  gives it by itself when it opens.

All the logic of "what the choice stands for" (YES/NO, system text, etc.) is decided by the caller
(the DLL): the engine only carries `string` values and an index.

### UI: `DialogueScreen`

`DialogueScreen` shows the choice list under the text line, as `MGButton` controls stacked in a
dedicated `MGStackPanel` (hidden, `Visibility.Collapsed`, when `presenter.HasChoices` is false).
Navigation uses the **existing** MGUI focus mechanism (`UIFocusNavigationService`: Up/Down/gamepad
move between the focusable buttons by position, as on any other MGUI screen). Submitting (`Submit`,
keyboard Enter/Space or gamepad button A) triggers the click of the focused button, which calls
`presenter.SelectChoice(index)` with the index captured when the button was built. No `MGListBox` is
used: both selection and validation of an `MGListBox` are tied to navigation (moving the focus
already selects the item), which would have made the moment when "selection = validation" ambiguous
on the `SelectChoice` side; independent buttons keep Submit as the only explicit trigger.

**The chosen answer shows it.** The button that has the focus draws a frame inside its border, from the theme (MGUI ADR-0062).
The answer marked at first, the first one unless `ShowChoices` says otherwise, has it as soon as the list opens, in a modal box or not and whatever the player used before, so one press validates it. The mouse moving does not hide it. The mouse over an answer lightens it,
which is another mark: hovering chooses nothing until the click. A click on an answer gives no frame, since it validates.
The answers have a vertical padding of 3 pixels, so the frame does not touch their text: each one is up to 4 pixels higher than a button with the
default padding (19 pixels instead of 16 with the font of the demo). A `Placement` with room to spare keeps its size; one that just held its answers
grows downwards by as much, with the warning of §12: give it a higher rectangle.
When the list closes, the element that had the focus before gets it back, with its frame only if it showed it or if the keyboard or the gamepad closed the list.
The engine makes these buttons with the look of the theme, unless the markup of the box declares another one: see
[the look of the answers](#the-look-of-the-answers).

**When the mark moves** ([ADR-0613](../decisions/0613-dialogue-answers-take-their-look-from-the-box-markup-and-tell-when-the-mark-moves.md)).
`DialogueScreen.MarkedChoice` is the index of the marked answer, or -1 without a list. `DialogueScreen.MarkedChoiceChanged` tells that the
player moved the mark to another answer, with `PreviousIndex`, `Index` and `Label`: the place for the sound of a cursor. It tells nothing
when a list opens, is replaced or closes, for a hover or a click, or while another box has the keys. A handler may choose the answer, show another
list or close the box.

```csharp
var screen = new DialogueScreen(dialogueService, closeRequestAction);
// ... later, on the DLL / caller side:
dialogueService.ShowChoices(new[] { "Yes", "No" });
// the player navigates and validates in the UI → DialogueScreen calls dialogueService.SelectChoice(index)
```

---

## 2. Registering a bitmap font (BMFont)

`FontStashSharpTextEngine` (MGUI.FontStashSharp) consumes TTF fonts through
`FontSystem` (rasterised at the requested size) and, through `AddStaticFont`, a fixed-size font:

```csharp
public void AddStaticFont(string family, CustomFontStyles style, SpriteFontBase font);
```

`font` is any `FontStashSharp.SpriteFontBase` that is already built, typically a
`StaticSpriteFont` obtained with `StaticSpriteFont.FromBMFont(...)` from a `.fnt` and its
texture. The method knows nothing about the content of the font (no `font3` name, no
game-specific assumption): it only wires the object into the `(family, style)` table already
used by `AddFontSystem`.

`ResolveFont` consults this table **before** the TTF `FontSystem` objects: a static font
registered for `(family, style)`, or failing that `(family, Normal)` (same fallback rule as for the
`FontSystem` objects), is returned as it is, **without re-rasterising** at the size requested by the
`FontSpec`: that is the whole point of a "static" font.

```csharp
StaticSpriteFont font3 = StaticSpriteFont.FromBMFont(fntFileContents, pageName => LoadTexture(pageName));
engine.AddStaticFont("font3", CustomFontStyles.Normal, font3);
```

> **ADR-0036**: a game no longer registers its bitmap font on a text engine, which is rebuilt for
> every world. It holds it through `CasaEngineGame.UIFonts.Acquire(fntId)`, and the registry gives it
> to each text engine. See [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md).
> The loader that builds the font from a catalogued `.fnt` (`BitmapFontLoader`) is described in
> [dialogue-and-fonts.md](dialogue-and-fonts.md).

### `DialogueScreen` on a registered font

`DialogueScreen` has a constructor `(presenter, requestClose, fontFamily)`: when `fontFamily` is
set, the text line and the choice labels get `FontFamily = fontFamily`; otherwise (the constructors
with 1 or 2 arguments, unchanged) the screen keeps the default TTF of the theme. No font is wired in
code: the caller chooses to use `"font3"` (or any other name registered through `AddStaticFont`) or
to keep the default behaviour.

The constructor with one argument, `DialogueScreen(presenter)`, passes an action that does nothing as `requestClose`, and `ShowCloseButton` is true by default: a box built that way shows a Close button that does not close the dialogue ([D16](../audits/retrodoc-review-dialogue-and-fonts.md)). The repository has no call to that constructor.

### Replacing the box markup with a project asset

The default markup (`DialogueScreen.xaml`, an embedded resource of the engine) can be replaced by a
project screen (bound-screens programme, D12, ADR-0038). The optional `DialogueScreenAsset` setting of the project
file names the `.uiscreen` asset, by id or by name; empty or absent, nothing changes.

```json
{ "DialogueScreenAsset": "<id of the .uiscreen asset>" }
```

The screen reads this setting through the asset manager it is given: only the constructor
`(presenter, requestClose, fontFamily, assetContentManager)` consults it, the others keep the embedded markup.
The envelope is held from construction to `Dispose`.

The replacement markup declares the elements that the screen drives:

| Name | XAML type | Role |
|---|---|---|
| `pnlContent` | `StackPanel` | container of the box; its preferred width follows the window width |
| `lblLine` | `TextBlock` | the line (speaker in bold, then the text); receives `fontFamily` |
| `pnlChoices` | `StackPanel` | receives one `Button` per choice; hidden when there is no choice |
| `btnChoice` | `Button` | optional, without a warning: the look of the answers; a direct child of `pnlChoices` ([below](#the-look-of-the-answers)) |
| `btnClose` | `Button` | required only if `ShowCloseButton` is true; a direct child of `pnlContent` in the embedded markup, but its place is not imposed |
| `imgTailLeft`, `imgTailRight` | any element | optional, without a warning: the tail shown according to `TailSide` (§7) |

The rest of the markup is free (background, margins, decorative elements). The position and size of the window are
computed by the screen: the declared `Left`, `Top`, width and height are only starting values. The
window then takes the height of its content, 150 px at least, whatever height is declared.

Once the replacement is loaded, it is **always used** (D14): a missing or mistyped element is not
a reason for rejection, only a part that is not shown (the line, the choices, the close button, or the
preferred width of the content, depending on the missing element). `btnClose` only counts when `ShowCloseButton` is true;
otherwise, without a warning, a `btnClose` that is a direct child of `pnlContent` is removed from it, and a `btnClose` declared
elsewhere (or of another type) is hidden (`Visibility="Collapsed"`). At each window build, the screen writes
**one** warning that names the setting and lists every problem found. Only a load failure (unknown id or name, missing file,
unreadable envelope, invalid XAML) makes the screen fall back
to the embedded markup, with a warning that names the setting and the reason.

### The look of the answers

Decision: [ADR-0613](../decisions/0613-dialogue-answers-take-their-look-from-the-box-markup-and-tell-when-the-mark-moves.md). The replacement markup may declare
a button named `btnChoice` in `pnlChoices`. Each answer is a copy of it. The screen editor shows the button; the game never does.

```xml
<StackPanel Name="pnlChoices" Orientation="Vertical" Spacing="2">
  <Button Name="btnChoice" HorizontalAlignment="Stretch" Padding="8,4" Background="Transparent">
    <Button.FocusedBackground>
      <BorderedFillBrush BorderThickness="1" BorderBrush="White" FillBrush="rgba(255,255,255,40)" />
    </Button.FocusedBackground>
    <TextBlock Text="Sample answer" />
  </Button>
</StackPanel>
```

- **The mark** is `FocusedBackground`, as on any button
  ([authoring conventions](../editor/ui-screen-editor/screen-authoring-conventions.md#the-look-of-the-element-that-has-the-focus)). With a
  `Background` and no `FocusedBackground`, the marked answer does not show.
- **The text.** In a button with no content, or whose content is a `TextBlock`, the engine writes the answer, in the font of the box: the text
  of the markup is a sample. With another content, bindings read the answer: `Text="{dataBinding:MGBinding Path=Text, Mode=OneTime}"`, and
  `Path=Index` from 0. The font is then the one the markup gives. Such a content with no binding at all gives one warning: every answer would
  look the same.
- **The alignment and the padding** are those of the button: the engine no longer adds its 3 pixels above and below.
- **The styles** of the markup reach the button, so the answers too.
- **A button that cannot be used** gives one warning with the reason, and the answers keep the look of the theme, so the player can always
  answer. It is the case when it is outside `pnlChoices`, is not a `Button`, holds an element with a `Name`, cannot be built (a brush whose
  texture is not in the resources of the interface, for example), is disabled, hidden or not hit-testable, or has a binding or a resource on
  `IsEnabled`, `Visibility` or `IsHitTestVisible`.
- One look for the whole project: a project has one markup for its boxes.

The "Placed dialogue boxes demo" declares one in `CasaEngine.Demos/Content/Screens/placed-dialogue-box.xaml`, with a small square at the left of
the marked answer.

![A question box with two answers on a blue background; the second one is lighter, with a yellow square at its left](../images/engine/dialogue-styled-answers.png)

---

## 3. What stays outside the engine

All game-specific semantics (closing masks (`g_etcAnimationMode`), the `Result` of the choice,
resolution of the YES/NO labels through `etc-index.json`, splitting into pages, `\` control codes)
is carried by the DLL (the consuming project's dialogue director, slices E12.a-DLL and
E12.c). The engine provides only a generic choice state, a generic bitmap font registration path, and a generic typed reveal (§6) that a DLL may use or not.

The DLL is not part of this repository: no file outside `docs/` and `openspec/` names that dialogue director, `etc-index.json` or `g_etcAnimationMode`, so this paragraph describes the intended split and was not checked against that code. [ADR-0042](../decisions/0042-yarn-runner-extension-points.md) names a consuming project as the consumer of the Yarn extension points. In the code of this system, the mentions are in two test files: `CasaEngine.Tests/Assets/BitmapFontLoaderTests.cs`, where a comment says the sample lines are the first lines of a consuming project's exported `UI\font3.fnt`, and `CasaEngine.Tests/UI/FontStashSharpBitmapFontRegistrationTests.cs`, whose comment says that no game-specific knowledge is exercised there; `CasaEngine/Framework/Dialogue`, `CasaEngine/Framework/UI` and `CasaEngine.Tests/Dialogue` have none. None of these names PlayStation hardware, so this page states no PSX imitation.

---

## 4. Limitations

These come from [the review](../audits/retrodoc-review-dialogue-and-fonts.md) and touch the behaviour described above.

- **`StateChanged` (D8).** `ShowLine` on an open box does not raise it, so leaving `AwaitingChoice` through `ShowLine` produces no `StateChanged`; `ShowChoices` raises it without comparing the states, so a second call goes from `AwaitingChoice` to `AwaitingChoice`. `PresentationChanged` is raised on every change.
- **Labels (D9).** `ShowChoices` rejects a `null` or empty list, not a `null` entry; the entry reaches `MGButton.SetContent`, which was not read.
- **Speaker and text (D13, open question).** `DialogueScreen` builds `[b]speaker[/b]` and the text into one string for MGUI, which was not read: a bracket that Yarn let through as plain text may be read as MGUI formatting.
- **Two event argument types (X1).** `DialogueStateChangedEventArgs` and `DialoguePresentationChangedEventArgs` are identical.
- **Fonts (D10).** The `.fnt` loader checks the `face`, the `page` lines and the catalogue; the other lines are left to FontStashSharp, whose errors reach the caller with the file name.
- **Not checked from this repository.** The claims of section 5 about decompiling FontStashSharp.MonoGame 1.5.6 come from the header comment of `FontStashSharpBitmapFontRegistrationTests.cs`; the library was not read here. The DLL of section 3 is not in the repository.

---

## 5. Tests

- `CasaEngine.Tests/Dialogue/DialogueServiceChoiceTests.cs`: mirror of
  `DialogueServiceTests`. `ShowChoices` exposes the labels, `SelectChoice` completes with the
  exact index, `Close` clears the choice state, a second `ShowChoices` (after completion or
  while waiting) starts afresh, and a contract test drives `DialogueService` only through
  `IDialoguePresenter` to check the order of the notifications
  (`ShowLine` → `ShowChoices` → `SelectChoice` → `Close`).
- `CasaEngine.Tests/UI/FontStashSharpBitmapFontRegistrationTests.cs`: `AddStaticFont` then
  `ResolveFont` returns the registered font whatever size the `FontSpec` asks for
  (no re-rasterisation); fallback to `Normal` if the requested style is not
  registered; without registration, `ResolveFont` falls back to the existing placeholder. These tests
  do not use `StaticSpriteFont.FromBMFont` directly: decompiling FontStashSharp.MonoGame
  1.5.6 confirmed that even its "injectable texture loading" variant
  (`FromBMFont(string, Func<string, TextureWithOffset>)`) requires a non-null `Texture2D`, hence a live
  `GraphicsDevice`, and that `SpriteFontBase` cannot be subclassed outside its
  assembly (`PreDraw`/`GetKerning` are `internal abstract`). The tests therefore use a really built
  `SpriteFontBase` obtained fully headless through `FontSystem.GetFont(...)` (TTF,
  StbTrueType CPU rasterisation, already used without a device by
  `MGUI.Tests.Text.FSSMeasureDrawConsistencyTests`) to check the only point that matters
  here: `AddStaticFont` + `ResolveFont` wire a *fixed* font by name correctly,
  without ever re-rasterising it.
- `CasaEngine.Tests/Dialogue/DialogueScreenReplacementTests.cs`: without the setting, the embedded markup, with no
  warning; a valid replacement is used, drives the line and gives its envelope back at `Dispose`; a
  replacement `btnClose` is kept when the box shows one; an unknown asset or an invalid XAML fall back
  to the embedded markup with a warning that says why. A replacement that lacks `pnlChoices` is
  used, the line is shown, and `ShowChoices` creates no button; one that lacks `lblLine` is used and
  `ShowChoices` still fills `pnlChoices`; an `lblLine` declared as a `Button` is used, the warning
  naming the type found and the one expected; a `btnClose` outside `pnlContent` (or the absence of `pnlContent`
  itself) with `ShowCloseButton` false is used with no warning for `btnClose`, the button being
  simply hidden; a replacement without `btnClose` while the box shows one is used, with a
  warning that names it. In all these cases the replacement stays in use: only a load failure
  falls back to the embedded markup. The removal of the bindings of a window at the end of its life (Dispose) is covered
  generically by `CasaEngine.Tests/UI/XamlUIScreenBaseBindingReleaseTests.cs`.
- `CasaEngine.Tests/Dialogue/DialogueScreenMarkedChoiceTests.cs`: the answer marked at first, and what `MarkedChoiceChanged` tells with the
  keyboard, the gamepad, the mouse, the close button and another box above.
- `CasaEngine.Tests/Dialogue/DialogueScreenChoiceTemplateTests.cs`: what the answers take from `btnChoice`, and each reason not to use it, the
  question being answered afterwards. `DialogueScreenChoiceTemplateGpuTests.cs` reads the picture of the marked answer.
- `CasaEngine.Tests/Configuration/ProjectSettingsDialogueScreenTests.cs`: `DialogueScreenAsset` is written only
  if it is set and reads back unchanged; a file without the field leaves it empty.

---

## 6. Typed reveal

Decision: [ADR-0421](../decisions/0421-the-dialogue-box-reveals-its-line-in-characters-per-second.md).
`DialogueScreen` types the line at `CharactersPerSecond` characters per second of elapsed time. The default value, 0,
shows the whole line at once, as before. The speaker name is visible from the start.

```csharp
var screen = new DialogueScreen(dialogueService, closeRequestAction) { CharactersPerSecond = 40f };
screen.RevealCompleted += (_, _) => ShowNextPrompt();
// a key of the game during the reveal:
if (screen.IsRevealing) screen.CompleteReveal(); else runner.Continue();
```

- **Layout of the full text.** The whole text is set and laid out; `MGTextBlock.MaxVisibleCharacters`
  (MGUI ADR-0052) draws only its first characters. A word therefore never jumps to the next line during the
  reveal, and the box has the size of the full line from the start.
- **Counted characters.** Those that the MGUI formatted text counts for `DialogueLine.Text` and for the speaker
  (`DialogueRevealSchedule.CountCharacters`): a line break counts nothing and costs no time, a
  tab counts the four spaces that MGUI draws (`TabCharacters`), a backslash that escapes a `[` counts
  nothing, a live value counts one ([§13](#13-live-values-in-a-line)). An MGUI tag written in the text of the line stays counted (see Limits). Character k (from 0) appears at the end of its interval: at 60 characters per
  second, 15 characters are visible at 0.25 s.
- **Markup of the line** (Yarn syntax, already parsed into `DialogueLine.Attributes`):
  - `[speed=c]…[/speed]` types the covered characters at c characters per second (c > 0); the innermost attribute
    wins;
  - `[pause=s/]` suspends the reveal for s seconds (s >= 0) before the character at its position; at the end of the line, it delays the
    end of the reveal (`IsRevealing` stays true, `RevealCompleted` comes s seconds after the last character);
  - an invalid value (not a number, `speed` <= 0, `pause` < 0, `space` outside the integers 1 to 9999) refuses the line, whatever the speed of the box:
    `DialogueService.ShowLine` and `TryOpen` throw a `FormatException` that names the attribute and its value
    (`DialogueRevealSchedule.Validate`) before changing the state or the current line, or raising an event; the error
    therefore reaches the caller, never a subscriber. `YarnDialogueRunner` then stops the dialogue, as for a command
    handler that throws. A box served by another presenter that does not check warns once and shows the whole
    line;
  - `[space=n/]` (n an integer from 1 to 9999) becomes, at its position, the `[space=n]` tag of the MGUI formatted text (MGUI
    ADR-0052): a horizontal space of n layout pixels, which counts no character and therefore does not change the
    reveal (`DialogueTextBlockMarkup.WithSpaceTags`). A tag that would follow a backslash is set before
    the run of backslashes, which would escape it otherwise. Another value refuses the line like an invalid speed;
  - any other attribute is ignored by the reveal.
- **End and skip.** `IsRevealing` tells whether characters remain hidden; `CompleteReveal()` shows them all at once;
  `RevealCompleted` is raised once per line, whether the end is reached, skipped, or the line is shown at once (not for an empty
  line). A new line starts again at the first character; a change of the choices on the same line does not restart it.
  A box shown again (`Show()`, for example pushed again on the stack) starts its line again, even if the
  presenter keeps the same line object, at the `CharactersPerSecond` speed of the moment.
- **Time.** `Update` adds the elapsed time of the frame (in ticks, exact sum); the visible count is computed from the
  bounds of the constant-speed segments (`DialogueRevealSchedule`), with no accumulation: it depends only on the elapsed time, not
  on the frame rate. Neither `Update` nor the read of the schedule allocates.
- **Limits.** The box has no input of its own: the game decides when to skip the reveal. The choices appear with the
  line, without waiting for the end of the reveal. The text of the line goes through the MGUI formatted text: a `[` of the line
  that forms an MGUI tag is interpreted, as before, but the reveal counts its characters: it then ends later
  than the last drawn character.

Tests: `CasaEngine.Tests/Dialogue/DialogueRevealScheduleTests.cs` (speed, `speed`, `pause`, invalid values, line
breaks, no allocation) and `CasaEngine.Tests/Dialogue/DialogueScreenRevealTests.cs` (default, speaker, frame rates 1/60
and 1/144, size of the box, skip, single end, new line, refused line, no allocation).

---

## 7. Box anchored on a world point

Decisions: [ADR-0422](../decisions/0422-a-world-point-is-projected-onto-the-desktop-of-its-view.md) (projection) and
[ADR-0423](../decisions/0423-the-dialogue-box-can-follow-a-world-point-with-a-tail.md) (anchoring, width, tail).
Without an anchor, nothing changes: the box stays centred at the bottom of the screen.

```csharp
screen.Anchor = DialogueAnchor.OnEntity(speaker, new Vector3(0f, 2f, 0f)); // 2 units above the origin of the entity
screen.TailSide = DialogueTailSide.Left;
screen.Pivot = new Vector2(0.1f, 1f);   // the point of the box set on the projected point
// back to the usual place:
screen.Anchor = null;
```

- **Followed point.** `DialogueAnchor.OnEntity(entity, offset, camera)` follows the world position of the root component of
  the entity plus an offset in world units; `DialogueAnchor.AtPoint(point, camera)` stays on a fixed point. Without a
  camera, the box takes the one of the view that shows it (`UIRoot.View`). The point is projected by `UIWorldProjection`
  onto the desktop of the view (local rectangle of the view, in pixels) at each `Update`, without allocation.
- **Pivot.** `Pivot` (fraction of the width and of the height of the box, (0.5, 1) by default: middle of the bottom edge)
  is set on the projected point.
- **Inside the screen.** The box stays `ScreenMargin` pixels (8 by default) from the edges; a box larger than the room
  keeps its left or top edge inside the screen. A point behind the camera or outside the near and far planes leaves the
  pivot of the box at its last place, even when the box changes size (new line, anchor set while
  the point is behind the camera). The placement and the edges use the drawn size of the box: its layout size
  multiplied by the `Scale` of its markup (a replacement `.uiscreen` can declare one).
- **Width.** Anchored, the box takes the width of its whole line (and of its choices), between `MinWidth` (320) and
  `MaxWidth` (720, never more than the screen minus two margins, divided by the `Scale` of the markup), and the height of its
  content; these bounds are in pixels of the box before that `Scale`. It is computed again at each
  new line, not during the reveal.
- **Tail.** `TailSide` (`None` by default, `Left`, `Right`) shows the `imgTailLeft` or `imgTailRight` element of the markup
  and hides the other. The embedded markup declares two triangles under the content; a replacement markup can
  omit them, without a warning: the tail is then not shown. While the box is anchored and its point
  projects, the shown tail slides along its row (its left margin, left-aligned) so that its tip falls
  under the projected point, including when the box is held at the edge of the screen; beyond the box, it stops at the
  end of its row. The tip is the lowest point of a `Polygon` or of a `Polyline`, the middle of any other
  element. Without an anchor, or for the hidden tail, the margin and the alignment of the markup are restored. `Pivot` only
  chooses the place of the box around the point.
- **Limits.** Only the horizontal position of the tail follows the point; its height is the one of the markup. The box is
  modal unless `Modal` is false (§11).
- **Design scale** ([ADR-0447](../decisions/0447-every-screen-can-follow-the-design-scale-of-its-view.md)).
  In a `ScaleUI` project, the box follows the whole factor `k` of the view (`DesignScale`): it is drawn at `k` times
  the `Scale` of its markup, and its widths (`MinWidth`, `MaxWidth`, 320 to 720 without an anchor) and placement margins
  are in pixels of the box, hence in design pixels for a markup without a `Scale`; `ScreenMargin` is in design pixels
  (`ScreenMargin * k`). The tip of the tail stays under the projected point whatever `k`. Without an anchor, the box is
  never wider than the room of the screen; it is placed again when the view changes size or factor. At `k` = 1 and
  without a markup `Scale`, it is where it was. Tests: `DialogueScreenDesignScaleTests` and
  `DialogueScreenReplacementTests.AScaledReplacement_AtTheDesignScale_IsDrawnAtBothScales`.

Tests: `CasaEngine.Tests/UI/UIWorldProjectionTests.cs` (centre, edges, behind the camera, outside the planes, view
rectangle) and `CasaEngine.Tests/Dialogue/DialogueScreenAnchorTests.cs` (unchanged without an anchor, pivot, following an entity, edge
of the screen, point behind the camera, bounded width, anchor removed, tail on each side, tip under the point,
bubble held at the edge, tail at the end of its row, tail restored to the markup, no allocation);
`DialogueScreenReplacementTests` checks that a replacement without tails is used without a warning.

---

## 8. Animated opening and closing

Decisions: [ADR-0424](../decisions/0424-the-dialogue-box-opens-and-closes-with-an-animation-in-seconds.md) (animations) and
[ADR-0449](../decisions/0449-any-screen-can-suspend-the-navigation-and-choose-its-directions.md) (suspended navigation).
Without a set animation (default), the box opens and closes at once, as before.

```csharp
screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.25, Scale = 0.6f, Opacity = 0f, Easing = "BackOut" };
screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.15, Scale = 0.8f, Opacity = 0f, Easing = "CubicIn" };
// close the box by playing the animation, then request the closing:
screen.Close();
```

- **Values.** `DialogueWindowAnimation`: `DurationSeconds` (seconds of elapsed time, >= 0), `Scale` (>= 0), `Opacity`
  (0 to 1), `Easing` (a name known to `UIEasing.TryGet`: `Linear`, `QuadOut`, `CubicOut`, a Bézier literal…). By default:
  0.2 s, scale 0.9, opacity 0, `CubicOut`, like the MGUI enter effect (`UIEnterExitSettings`). An unknown curve
  name is refused at assignment (`ArgumentException`); so are a duration, a scale or an opacity out of bounds
  (`ArgumentOutOfRangeException`). The screen reads the values when the animation starts.
- **Opening.** `Show()` starts `OpenAnimation`: the box goes from the scale and the opacity of the animation to full ones, around
  its pivot (`Pivot` if it is anchored, otherwise the middle of the bottom edge). The reveal starts at the end of the opening, with
  only the elapsed time beyond it; a line shown at once (speed 0) is visible during the opening.
- **Closing.** `Close()` plays `CloseAnimation` from the scale and the opacity of the moment, then calls the closing
  action given to the constructor; without a closing animation, it calls it at once. A `Close()` during the
  closing does nothing. The "Close" button of the box goes through `Close()`. `IsOpening` and `IsClosing` tell the phase.
- **Navigation.** During the opening and the closing, the screen declares the navigation suspended (`IsNavigationSuspended`,
  ADR-0449): a press does not move the focus and validates no choice, the mouse reaches nothing. Under a HUD that takes the
  directions, `Submit` and a click still choose nothing (ADR-0569); the directions follow the HUD.
  `SuspendNavigationWhileAnimating = false` lifts this suspension.
- **Time.** The animation advances in `Update`, in ticks of elapsed time, without allocation, whatever the frame rate.
- **Limits.** MGUI scales a window from its top left corner (`MGWindow.Scale`): the screen shifts `Left` and
  `Top` so that the pivot stays fixed, to within half a pixel (integer positions). The scale is bounded at 0.001 below, so
  that the inverse matrix of the window stays defined. The keys of the `.uiscreen` envelope for these animations are
  deferred (Q4 (b)).

Tests: `CasaEngine.Tests/Dialogue/DialogueScreenAnimationTests.cs` (without animation, halfway and end along the curve,
fixed pivot, reveal after the opening, deferred closing, suspended navigation and setting, press ignored during the opening
through `UIRoot.RunFrame`, unknown curve, no allocation).

---

## 9. Demo

`CasaEngine.Demos`, UI theme, "World-Anchored Dialogue Demo" (`CasaEngine.Demos/Demos/WorldDialogueDemo.cs`): a
character walks in a 320 x 224 world in `LayeredIntegerFit` (ADR-0333), with `ScaleUI`; the window opens at
960 x 672 (k = 3). The bubble is anchored above its head with a tail on the left, drawn at k (§7, ADR-0447), in the
bitmap font `dialogue-pixel` (`Content/Fonts/`, generated by `make-dialogue-block.ps1 -Scale 1 -FontName dialogue-pixel`
from the glyphs of the pixel sample, one cell per design pixel), typed at 24 characters per second with `[speed]`
and `[pause]`, opened and closed with an animation. Enter, Space or A (`Submit` of the UI input mapping of the demos,
`Content/demos-ui-input.buttonsMapping`) shows the whole line, continues or closes the bubble (§10): the demo reads no
device for it, it answers `ContinueRequested`. Bubble closed, the game action `WorldDialogue.Advance` (Space)
opens it again. Enlarging the window changes k, scene and bubble together (1280 x 896: k = 4). Tab opens a menu written
in code (`WorldDialogueMenuScreen`, which does not follow the scale); it declares a vertical navigation, suspended during
its enter fade, active now that the demos app has a UI input mapping.

---

## 10. Moving the box on with the UI "continue" action

Decision: [ADR-0446](../decisions/0446-the-dialogue-box-continues-on-the-ui-submit-action.md). The box is modal by default: while
it is open, the game gets no key (the modal view becomes the target of the input, with no input of its own). So it
reads the `Submit` action of the project's UI input mapping itself (`ProjectSettings.UIInputMapping`, ADR-0080).

```csharp
screen.ContinueRequested += (_, _) => ShowNextLineOrClose(); // next line, or screen.Close()
screen.Closed += (_, _) => uiView.RemoveScreen(screen);
// or, for a Yarn dialogue:
IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
```

- **Rule.** When the box gets `Submit` (modal, it is the last pushed of the highest layer: a HUD pushed after it does not
  hide it; non-modal, see §11), shows no choice and neither opens nor closes, a press of `Submit` (never a repeat) is consumed by it: during the
  reveal, it shows the whole line; on a whole line, it raises `ContinueRequested`, or closes the box (`Close()`, with its
  animation) when nobody subscribes to it. One press does one thing. With choices, the press goes to the focused choice,
  as before; during the opening and the closing, the suspended navigation does not send it (§8).
- **Setting.** `ContinueOnSubmit` (true by default); false, the box lets the press go on as before.
- **Closing.** `Closed` is raised each time the box asks to close, right after the action given to the constructor: at
  the end of the closing animation, during `Close()` without an animation, or when its window is closed. `Close()` does
  nothing on a box already hidden (removed from its stack).
- **Yarn.** `DialogueScreenYarnBinding.ContinueWith(screen, runner)` continues the runner at each request and closes the
  box when the dialogue is over; disposing the result removes the subscription. `DialogueScreen` does not depend on Yarn.
  The runner stops with its box (ADR-0569): at the end of `Close()`, when the box is disposed, and when its view goes away
  (another world is installed). The end is told once and no Yarn command runs afterwards. It goes on when the box is taken
  off its view to be shown again, and when the game started another dialogue while the box closed. If the game takes its own
  box off for good without `Close()`, it disposes the box or calls `Stop`.
- **The same dialogue in another box.** Call `ContinueWith` for the new box before you close the first one: only the last box
  given to the runner stops it. When that binding is disposed or its box has closed, the box before counts again.
- **Another dialogue at the end of one.** A handler of the end (`PresentationChanged` of the presenter) may call
  `runner.Start`: the new dialogue goes on, and each end is told once. If that end came from a call to `Start`, that call
  returns false with a warning: the dialogue the handler started wins. Once the box is gone, the new dialogue has no box: give
  its presenter to a new one.
- **Last line.** While `ContinueRequested` runs, the end of the dialogue (the presenter closing) does not empty the box, so the
  closing animation plays on the last line.
- **Path.** `UINavigationInput.SubmitOrCancelActionPressed` (variant of the hook that receives the action; the former
  `SubmitOrCancelPressed` stays) is set by `UIRoot`: videos of the top screen first, then the screen that gets `Submit` if
  it implements `IUIScreenSubmitHandler`. Any screen written in code can implement it.
- **Limits.** Without a UI input mapping, MGUI reads its own tables (Enter, Space, button A) for its navigation, with no
  hook for the engine: the box does not move on by itself and the game drives it as before (`CompleteReveal`,
  `Close`). The game must bind the keys that continue in the UI mapping. For a non-modal box, see §11.

Tests: `CasaEngine.Tests/Dialogue/DialogueScreenContinueTests.cs` (through `UIRoot.RunFrame`: reveal, whole line with and
without a subscriber, one press one action, held press, choices, opening, screen not on top, setting, without a mapping,
animated and immediate closing, no allocation) and `DialogueScreenYarnBindingTests.cs`;
`CasaEngine.Tests/Input/InputRouterTests.cs` shows that a modal view gives the game no key.

---

## 11. Several boxes at once

Decision: [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md).

```csharp
var caption = new DialogueScreen(captionService, CloseCaption)
{
    Modal = false,           // the other boxes go on writing
    AcceptsInput = false,    // the box under it keeps the keys
    ShowCloseButton = false,
};
```

- **`Modal`** (true by default). True, the box freezes the screens under it, as before. False, every box goes on writing
  and animating. A modal screen opened above, such as a pause menu, still freezes them.
- **`AcceptsInput`** (true by default). Among the boxes that wait for keys, the last opened takes them; they go back to
  the one before when it closes or stops waiting. One press acts on one box. A box that shows choices always waits for keys.
- **A menu above a box** need not be modal: while it has the focus, it gets `Submit` as well as the directions. A HUD
  without the focus leaves `Submit` to the box, and choices shown later under it take the focus. A HUD whose button has the
  focus keeps both: MGUI gives the focus to a lone button on the first key pressed. Set `AcceptsInput` to false on that HUD.
- **`AcceptsInput` or `ContinueOnSubmit`.** `AcceptsInput` says which box takes the keys. `ContinueOnSubmit` says what the
  box does with `Submit` once it has them. A non-modal box that takes the keys with `ContinueOnSubmit` false stops the press
  without going on: it never reaches the choices of another box, but the game reads it. To leave the keys to the box under it, set
  `AcceptsInput` to false.
- **Choices.** In a box that takes the keys, modal or not, the first choice gets the focus. The focus goes back to what had it
  when the choices leave; after a pause menu, the same choice is selected again.
- **Mouse.** A click goes to the box under the cursor, whichever takes the keys.
- **`BlocksPlayer`** (true by default, for a non-modal box). While the box is open, `PlayerInput` gives the player of the
  view nothing: keyboard, mouse and gamepad. A cutscene can still be skipped with `ExitOnInput`. False, the player walks
  meanwhile. A box that shows choices always blocks the player: the same stick would move the focus and the character.
- **The press the box used.** A press that moves a non-modal box on, or validates a choice, is hidden from the game until
  its release. So one button can continue a line and act in the game. A press that does nothing in the interface is not
  hidden: the game reads it, unless the box blocks the player.
- **A box that closes** keeps the keys until the end of its closing animation, as a modal box does. A press during that time
  neither moves on the box below nor chooses in it: a player who presses twice does not skip a line. A box that blocks the
  player still does until then.
- **Close button.** Turn `ShowCloseButton` off on a non-modal box when the player moves meanwhile: MGUI gives the focus to
  a lone button on the first key pressed, which takes the keyboard from the game.

Tests: `CasaEngine.Tests/Dialogue/DialogueScreenLiveBoxesTests.cs`.

---

## 12. A box in a rectangle

Decision: [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md).

```csharp
screen.Placement = new Rectangle(8, 8, 140, 100); // design pixels, from the top left corner of the view
```

- **Rule.** The box has exactly this place and this size, times the design scale of the view. Without `ScaleUI`, the
  rectangle is in pixels of the view. It is laid out again when the view changes size; the typed line goes on.
- **On the screen.** A rectangle that leaves the screen is brought inside; one larger than the screen takes the screen.
- **Text too high.** The box grows downwards, then is brought inside the screen. One warning is logged for each
  `Placement`. The embedded markup has a padding, and a title bar outside the boxes of a world (§14): a very low rectangle
  needs a replacement markup (§2).
- **With an anchor.** `Placement` and `Anchor` exclude each other: the second one given throws
  `InvalidOperationException`. Set the first one to null before.
- **Null** (the default) puts the box back at the bottom of the screen.

Tests: `CasaEngine.Tests/Dialogue/DialogueScreenPlacementTests.cs`.

---

## 13. Live values in a line

Decision: [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md).

```text
Hurry, [value=clock format=time/] left and [value=charges digits=2/] charges.
```

- **Source.** `DialogueValues` holds named numbers. The game calls `Set(name, value)` when it likes, and `Remove(name)`.
- **`format`.** `number` (the default) writes a rounded whole number. `time` writes whole elapsed seconds as `mm:ss`, never
  under `00:00`: 59.9 gives `00:59`, and a countdown shows `00:00` during its last second. The result is the same under
  every culture of the system.
- **Showing them.** `DialogueScreen.Values` gives the box its `DialogueValues`; several boxes may share one. The box reads
  them at each update, and allocates nothing while the text shown stays the same. Set a value before the line, or right
  after it: the first update reports a missing one.
- **`digits`.** The room kept for the value, from 1 to 18 digits; those of the minutes for a time (2 by default). A minus
  sign takes one place. Without `digits`, a number keeps the room of its first value in the line.
- **Nothing moves.** The room is that of the widest digit of the font. The value is right-aligned in it and never cut by a
  line break. So the box, its lines and the text after the value stay still while it changes, in any font.
- **Too wide.** A value wider than its room is shown whole: the room grows once and does not shrink before the next line.
  With `digits`, one warning is logged.
- **Unknown name.** A value that nobody set shows its name, with one warning per name and per box.
- **Typed reveal.** A value counts one character, whatever it shows: a change neither restarts nor shifts the reveal. A
  value at the very end of a `[speed]` span is typed at the speed that follows the span.
- **Refusals.** An unknown `format`, invalid `digits` or a name that is not a text refuse the line, as an invalid `speed`
  does.
- **Spaces.** The space after the tag is kept. Yarn drops it after its other tags closed on themselves. Write
  `trimwhitespace=true` in the tag to drop it.
- **Colon.** Yarn reads `Time left: [value=clock/]` as a line said by `Time left`. Write `Time left\: ` to keep the text.
- **Yarn variable or live value.** `{$x}` is read once, when the line is given. `[value=x/]` is read again at each update.

Tests: `CasaEngine.Tests/Dialogue/DialogueValueTagTests.cs` (reading and formats) and
`CasaEngine.Tests/Dialogue/DialogueScreenValuesTests.cs` (size, lines, reveal, overflow, unknown name, no allocation).

---

## 14. The boxes of a world

Decision: [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md).
`World.DialogueBoxes` opens, finds and closes boxes by name. A script needs neither a view nor a `DialogueService`.

```csharp
World.DialogueBoxes.DefaultOptions = new DialogueBoxOptions { FontFamily = "pixel-block", CharactersPerSecond = 40f };

World.DialogueBoxes.Values.Set("clock", secondsLeft);   // each update: the game keeps its own clock
World.DialogueBoxes.Show("left", "Hurry, [value=clock format=time/] left.",
    new DialogueBoxOptions { Placement = new Rectangle(8, 8, 140, 100), BlocksPlayer = false });
World.DialogueBoxes.Show("left", "Run!");               // the next line, in the same box
World.DialogueBoxes.Close("left");
```

- **`Show`** opens the box over the active view of the game, or shows the next line when that name is open. The text is read
  with its markup (`YarnLineTextParser.Parse`); another overload takes a `DialogueLine`.
- **The box** is never modal and has no close button (§11). It types, places and blocks as any `DialogueScreen`, which `Show`
  returns.
- **No title bar.** The embedded markup shows none here. For a title, give the project its own markup (§2): it keeps its title bar,
  with the `TitleText` it declares, the same for every box. The name of the speaker is the first line of the box.
- **`DialogueBoxOptions`.** `Placement` or `Anchor`, `AcceptsInput`, `BlocksPlayer`, `CharactersPerSecond`, `FontFamily`,
  `OpenAnimation`, `CloseAnimation`. An option left out comes from `DefaultOptions`, then from the defaults of
  `DialogueScreen`. Given to an open box, options change it, except the font and the opening animation; those left out stay.
- **Closing.** `Close(name)` plays the closing animation. The name is free at once: `Find` no longer gives the box, and `Show`
  takes it off and opens a new one. A box that `Submit` closes is forgotten too. `DialogueScreen.Closed` tells a box closed by
  the player or the game. While it closes, the box keeps the keys and still blocks the player (§11).
- **Lost view.** Installing another world removes the views, so the boxes close, even those of a world that only sleeps. `Values`
  is kept. Open the boxes again on `GameManager.WorldResumed`, as the other screens of the game. `Closed` is not raised then, but
  `box.Presenter.PresentationChanged` tells the end.
- **Cleared world.** Its boxes close at once, without animation, and its values are forgotten.
- **A handler that throws.** An exception of a handler of the end of a dialogue, when its box leaves the view, is logged: the box and
  the others still go. One of `Closed` reaches the code that closed the box, or is logged when a cutscene closed it.
- **When `Show` returns null.** No active view of the game shows this world (it sleeps, or the editor shows it outside a session),
  or the world is cleared. One warning says which.
- **Without `UIInputMapping`** in the project, no key continues a line. A box that waits for keys logs one warning per world.
- **Clock.** The boxes only show numbers. A counter that outlives a world stays in the game, which sets it in the current world. A
  value set in the update of the world shows at the next frame, since the interface updates first.
- **Yarn.** `box.Presenter` feeds a runner:

```csharp
DialogueScreen box = World.DialogueBoxes.Show("left", string.Empty);
var runner = new YarnDialogueRunner(box.Presenter);
DialogueScreenYarnBinding.ContinueWith(box, runner);     // closes the box at the end of the dialogue
runner.Start(asset);
```

  The runner stops when the box is gone, whatever took it away: `Close`, the player, another world, a cleared world (§10). It
  goes on when `Show` gives another line to the box.

Demo: "Placed dialogue boxes demo" (`CasaEngine.Demos/Demos/PlacedDialogueDemo.cs`), with what to look at in
[demos-check-notes.md](demos-check-notes.md#placed-dialogue-boxes-demo). Tests: `CasaEngine.Tests/Dialogue/DialogueBoxesTests.cs`.
