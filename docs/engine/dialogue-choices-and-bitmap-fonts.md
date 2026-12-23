# Dialogue choices and bitmap fonts (engine)

> **Status:** Implemented
> **Verified against:** `724ba94b7`
> **Verification:** code, build, tests, manual check missing
> **Summary:** Generic choice state of the dialogue pipeline (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`), registration of fixed-size bitmap fonts in the MGUI text engine, and replacement of the dialogue box markup by a project asset.
> **Code:** `CasaEngine/Framework/Dialogue/` (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`), `MGUI/MGUI.FontStashSharp/FontStashSharpTextEngine.cs`, `ProjectSettings.DialogueScreenAsset`

Generic mechanism of the dialogue pipeline (`DialogueService` / `IDialoguePresenter` /
`DialogueScreen`; see [yarn_spinner_integration.md](yarn_spinner_integration.md) for the
architectural context, and [dialogue-and-fonts.md](dialogue-and-fonts.md) for the entry point of the whole system). Design decision: **the engine carries no
Alundra semantics** (no closing mask, no `Result`, no `\` control codes: all of that stays on the DLL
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
Alundra assumption): it only wires the object into the `(family, style)` table already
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
| `btnClose` | `Button` | required only if `ShowCloseButton` is true; a direct child of `pnlContent` in the embedded markup, but its place is not imposed |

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

---

## 3. What stays outside the engine

All Alundra semantics (closing masks (`g_etcAnimationMode`), the `Result` of the choice,
resolution of the YES/NO labels through `etc-index.json`, splitting into pages, `\` control codes,
typewriter effect) is carried by the DLL (`AlundraDialogueDirector`, slices E12.a-DLL and
E12.c). The engine provides only a generic choice state and a generic bitmap font registration path.

The DLL is not part of this repository: no file outside `docs/` and `openspec/` names `AlundraDialogueDirector`, `etc-index.json` or `g_etcAnimationMode`, so this paragraph describes the intended split and was not checked against that code. [ADR-0042](../decisions/0042-yarn-runner-extension-points.md) names the Alundra port as the consumer of the Yarn extension points. In the code of this system, the mentions are in two test files: `CasaEngine.Tests/Assets/BitmapFontLoaderTests.cs`, where a comment says the sample lines are the first lines of the Alundra export's `UI\font3.fnt`, and `CasaEngine.Tests/UI/FontStashSharpBitmapFontRegistrationTests.cs`, whose comment says that no Alundra-specific knowledge is exercised there; `CasaEngine/Framework/Dialogue`, `CasaEngine/Framework/UI` and `CasaEngine.Tests/Dialogue` have none. None of these names PlayStation hardware, so this page states no PSX imitation.

---

## 4. Limitations

These come from [the review](../audits/retrodoc-review-dialogue-and-fonts.md) and touch the behaviour described above.

- **`StateChanged` (D8).** `ShowLine` on an open box does not raise it, so leaving `AwaitingChoice` through `ShowLine` produces no `StateChanged`; `ShowChoices` raises it without comparing the states, so a second call goes from `AwaitingChoice` to `AwaitingChoice`. `PresentationChanged` is raised on every change.
- **Labels (D9).** `ShowChoices` rejects a `null` or empty list, not a `null` entry; the entry reaches `MGButton.SetContent`, which was not read.
- **Speaker and text (D13, open question).** `DialogueScreen` builds `[b]speaker[/b]` and the text into one string for MGUI, which was not read: a bracket that Yarn let through as plain text may be read as MGUI formatting.
- **Two event argument types (X1).** `DialogueStateChangedEventArgs` and `DialoguePresentationChangedEventArgs` are identical.
- **Fonts (D10).** The `.fnt` loader checks the `face`, the `page` lines and the catalogue; the other lines are left to FontStashSharp, whose errors do not name the file.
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
- `CasaEngine.Tests/Configuration/ProjectSettingsDialogueScreenTests.cs`: `DialogueScreenAsset` is written only
  if it is set and reads back unchanged; a file without the field leaves it empty.
