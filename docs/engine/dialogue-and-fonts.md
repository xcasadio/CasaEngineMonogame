# Dialogue and bitmap fonts

> **Status:** Partial
> **Verified against:** `724ba94b7`; the choices, markup and commands the runner cannot handle against `1ab4146fb + this change`; the callers of the compiler against `a06f65a39 + this change`; two fonts of one family against `91dfda85c` + this change; the font errors against `762349751` + this change; the warnings of the runner against `e10b685a6` + this change
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Entry point of the dialogue and bitmap font system: the `.dialogue` asset, `DialogueService` and the dialogue box (`DialogueScreen`), the Yarn Spinner runner and what it does and does not support, and the BMFont `.fnt` bitmap fonts a game registers for UI text. It says what a game can use today and what no code connects.
> **Code:** `CasaEngine/Framework/Dialogue/` (`Runtime/DialogueService.cs`, `Presentation/IDialoguePresenter.cs`, `Assets/DialogueAsset.cs`, `Serialization/DialogueAssetJsonSerializer.cs`, `UI/DialogueScreen.cs`, `UI/DialogueScreen.xaml`, `Yarn/YarnDialogueRunner.cs`, `Yarn/YarnLineTextParser.cs`), `CasaEngine/Framework/Assets/Loaders/DialogueAssetLoader.cs`, `CasaEngine/Framework/Assets/Loaders/BitmapFontLoader.cs`, `CasaEngine/Framework/Assets/Fonts/` (`BitmapFont.cs`, `BitmapFontDescriptor.cs`), `CasaEngine/Framework/UI/UIFontRegistry.cs`, `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs`

## Objective

The system shows lines of dialogue and lists of choices in a box over the game, and lets UI text use a fixed-size bitmap font. It has two halves that share this page:

- **Dialogue.** A `DialogueService` holds the state of the box (closed, open on a line, waiting for a choice). A `DialogueScreen` draws it. A `YarnDialogueRunner` can feed the service from a compiled Yarn Spinner script stored in a `.dialogue` asset. The service and the screen work without Yarn: a game can push lines and choices itself.
- **Bitmap fonts.** A BMFont text file (`.fnt`) and its page PNGs are catalogued assets that load as a `BitmapFont`. UI text names the font by its `face`.

The system wraps Yarn Spinner; it does not reimplement the language. The decisions are in [ADR-0022](../decisions/0022-yarn-spinner-dialogue-integration.md), [ADR-0042](../decisions/0042-yarn-runner-extension-points.md) and [ADR-0043](../decisions/0043-yarn-function-declarations-at-compile-time.md) for dialogue and [ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md) for fonts; this page does not copy them.

## Concepts

- **`DialogueService`** (`CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs`): a plain class implementing `IDialoguePresenter`. Its `State` is a `DialogueRuntimeState`: `Closed`, `Open` (a line is shown) or `AwaitingChoice` (a choice list is shown). `IsOpen` is true in both open states.
- **`IDialoguePresenter`** (`Presentation/IDialoguePresenter.cs`): what the Yarn runner and the screen talk to: `ShowLine`, `ShowChoices`, `SelectChoice`, `Close`, `CurrentLine`, `Choices`, and the events `PresentationChanged` and `ChoiceSelected`.
- **`DialogueLine`** (`Runtime/DialogueLine.cs`): `Text`, `Speaker` and `Attributes` (a list of `DialogueMarkupAttribute`: name, position, length, properties).
- **`DialogueScreen`** (`UI/DialogueScreen.cs`): the dialogue box, an `XamlUIScreenBase` on the `Modal` layer. It subscribes to `PresentationChanged` while it is shown.
- **`.dialogue` asset** (`Assets/DialogueAsset.cs`): the compiled Yarn program (`ProgramBytes`), the start node (`StartNode`, default `"Start"`) and the text of each line (`LineTexts`, line id to text).
- **`YarnDialogueRunner`** (`Yarn/YarnDialogueRunner.cs`): runs the program of a `DialogueAsset` and reports to an `IDialoguePresenter`.
- **`YarnDialogueCompiler`** (`CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs`): turns `.yarn` source into program bytes and a line table. It lives in the tooling project, not in the runtime.
- **`BitmapFont`** (`CasaEngine/Framework/Assets/Fonts/BitmapFont.cs`): a fixed-size font built from a `.fnt` file. `Family` is the `face` of the file; `Font` is the built font. It holds its page textures and gives them back on `Dispose`.
- **`UIFontRegistry`** (`CasaEngine/Framework/UI/UIFontRegistry.cs`): the game-level holder of bitmap fonts. The game reaches it as `CasaEngineGame.UIFonts`.

The generic choice state and the font registration path are also described in the mechanism reference [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md); the internals are in [../architecture/dialogue-and-fonts.md](../architecture/dialogue-and-fonts.md).

## Features

- A dialogue state machine with `TryOpen`, `ShowLine`, `ShowChoices`, `SelectChoice` and `Close`, and the events `StateChanged`, `PresentationChanged` and `ChoiceSelected`.
- A dialogue box that shows the current line (speaker in bold, then the text), a vertical list of choice buttons, and a Close button. It grows with its content (150 px minimum) and sits at the bottom of the screen, 720 px wide at most.
- Named boxes owned by the world, several at once, placed in a rectangle and showing live values ([the boxes of a world](dialogue-choices-and-bitmap-fonts.md#14-the-boxes-of-a-world)).
- A replacement of the box by a project `.uiscreen`, named by the `DialogueScreenAsset` setting of the project file.
- Yarn Spinner support: lines, `<<command>>` handlers, functions, shared variable storage, markup attributes, the `character` attribute as the speaker, and a locale code for the `plural` and `ordinal` markers.
- Reading one Yarn line outside a dialogue (`DialogueAsset.TryGetLineText` and `YarnLineTextParser`), for a menu or an inventory.
- Loading `.fnt` bitmap fonts as assets, with their page textures held as dependencies, and giving them to every UI text engine through `UIFontRegistry`.

### What works with Yarn, and what does not

| Yarn feature | State in the code |
|---|---|
| Lines, `Name: text` speaker, substitutions `{0}` | Works. The line reaches `IDialoguePresenter.ShowLine`. |
| `<<command>>` | Works through `AddCommandHandler`; an unknown command raises `UnhandledCommand` and the dialogue goes on. |
| Functions in lines and conditions | Works when declared at compile time and registered on the runner. |
| Variables | Works; `VariableStorage` keeps them from one dialogue to the next when set. |
| Markup (`[b]...[/b]`, `select`, `plural`, `ordinal`) | Parsed into `DialogueLine.Attributes`; the default box does not use the attributes. |
| Options (`->`) | **Not supported.** When the dialogue reaches a choice, the runner writes an error that names the dialogue, then stops it and closes the box. See [Limitations](#limitations). |
| Saving variables, several locales, asynchronous commands | Not built |
| A line in a cutscene | The actions [`ShowDialogue` and `CloseDialogue`](cutscene_commandes_sequentielles_async_coroutine.md#showdialogue-and-closedialogue-adr-0569) show one line of a `.dialogue`. They do not run its Yarn script: no command, choice or variable |

## Prerequisites

- **For a Yarn dialogue:** a `.dialogue` file. Nothing in the repository turns a `.yarn` file into one: see [Limitations](#limitations). The tests do it in memory with `YarnDialogueCompiler.CompileFile` then `DialogueAsset.FromCompiledProgram` (`CasaEngine.Tests/Dialogue/YarnDialogueRunnerTests.cs`, `CreateGreetingAsset`).
- **For the box:** a UI view to push the `DialogueScreen` on. `UIOverlayDemo` takes it from `GameManager.ViewManager.GetActiveUIView()`.
- **For a bitmap font:** a `.fnt` file and its page PNG files, all in the asset catalog. The catalog entry of the font has the type `fnt` (`GameManager.FontAssetType`, and `asset_type` in `Projects/PixelUiSample/AssetInfos.json`). Each page file is catalogued too, and is named in the `.fnt` relative to the folder of the `.fnt`.
- The Yarn packages are `YarnSpinner` (runtime, `CasaEngine.csproj`) and `YarnSpinner.Compiler` (`CasaEngine.Compiler.csproj`), both 3.2.1.

## Configuration

### The `.dialogue` file

`DialogueAssetJsonSerializer` reads this JSON and `DialogueAssetJsonWriter.Save`, in `CasaEngine.EditorServices/Dialogue/`, writes it. The sample is `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`:

```json
{
  "id": "61b4acdc-8d78-44a6-a07e-6a2f2344f8e9",
  "name": "Greeting",
  "type": "DialogueAsset",
  "version": 1,
  "schema_version": 1,
  "start_node": "Start",
  "program_base64": "EjgKBVN0YXJ0Ei8K...",
  "line_texts": {
    "line:f9fb0874": "Bonjour depuis CasaEngine."
  }
}
```

| Key | Meaning | When absent |
|---|---|---|
| `version` | Format version; the current one is 1. | Read as the current version. Above 1 throws "newer than supported"; 0 or less throws "versions start at 1". |
| `start_node` | The node the runner starts on. | `"Start"`. |
| `program_base64` | The compiled Yarn program, as protobuf bytes in base64. | An empty program: the runner's `Start` returns `false`. |
| `line_texts` | Line id to raw text. | No lines: each line shows its own id. |
| `schema_version` | Written by `Save`; never read. | Ignored. |

The file extension is `.dialogue` (`Constants.FileNameExtensions.Dialogue`), loaded by `DialogueAssetLoader`, which `AssetLoaderRegistry` registers for `DialogueAsset`.

### The dialogue box markup

`DialogueScreenAsset` in the project file names a `.uiscreen` asset (by id or by name) that replaces the embedded `DialogueScreen.xaml`. It is read only by the `DialogueScreen` constructor that takes an `AssetContentManager`. The names the screen drives, and what happens when one is missing, are in [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md#replacing-the-box-markup-with-a-project-asset).

### A bitmap font

A `.fnt` file is the BMFont text format. `BitmapFontDescriptor` reads two things from it: the `face` of the `info` line, and the `id` and `file` of every `page` line (pages are used in `id` order). The glyph lines are read by FontStashSharp. A file with no `face` or no page is rejected with its file name. Example of a sample font: `Projects/PixelUiSample/Fonts/pixel-block.fnt`, catalogued in `Projects/PixelUiSample/AssetInfos.json`.

## Required components

Not applicable: the system has no entity component. `DialogueService`, `YarnDialogueRunner` and `DialogueScreen` are plain objects the game creates and holds. For the boxes of a scene, [`World.DialogueBoxes`](dialogue-choices-and-bitmap-fonts.md#14-the-boxes-of-a-world) creates them.

## Visible lifecycle

1. The game creates a `DialogueService`, a `YarnDialogueRunner` on it, and a `DialogueScreen` on it. Nothing creates them for the game: `DialogueService` is not attached to the world or the game context.
2. The game pushes the `DialogueScreen` on a UI view. While the screen is shown, it follows `PresentationChanged`; when it is hidden, it stops.
3. `YarnDialogueRunner.Start` runs the script up to its first line. The line reaches the service, the service raises `PresentationChanged`, the box redraws.
4. The player acts; the game calls `Continue()` for the next line. At the end of the script, the runner closes the service (`DialogueService.Close`).
5. Closing the dialogue does not remove the screen: the game removes it.

The dialogue moves only on `Continue`, `SelectChoice` and `Close`: no timer continues a line. Only the box advances by frame, for its typed reveal, its animations, its anchor and its live values.

The boxes of `World.DialogueBoxes` close with their world. For a service the game created, changing the world does not close a dialogue: the service does not know the world. The game must stop the runner and close the service itself ([D2 of the review](../audits/retrodoc-review-dialogue-and-fonts.md)).

## C# usage

Namespaces: `CasaEngine.Framework.Dialogue.Runtime` (`DialogueService`, `DialogueLine`), `CasaEngine.Framework.Dialogue.Yarn` (`YarnDialogueRunner`, `YarnLineTextParser`), `CasaEngine.Framework.Dialogue.UI` (`DialogueScreen`), `CasaEngine.Framework.Dialogue.Assets` (`DialogueAsset`), `CasaEngine.Compiler.Dialogue` (`YarnDialogueCompiler`).

### Create and show the dialogue

From `CasaEngine.Demos/Demos/UIOverlayDemo.cs` (`InitializeCamera`, `OpenDialogue`, `CloseDialogue`, `LoadDialogueAsset`):

```csharp
_dialogueService = new DialogueService();
_dialogueRunner  = new YarnDialogueRunner(_dialogueService);
_dialogueAsset   = _game.AssetContentManager.LoadFromFile<DialogueAsset>(Path.Combine("Dialogues", "greeting.dialogue"));
_dialogueScreen  = new DialogueScreen(_dialogueService, CloseDialogue);

// open
if (!_dialogueService.IsOpen && !_dialogueRunner.Start(_dialogueAsset)) { return; }
uiView.RemoveScreen(_dialogueScreen);
uiView.PushScreen(_dialogueScreen);

// advance
if (_dialogueRunner.Continue() != true) { CloseDialogue(); }

// close
_dialogueRunner?.Stop();
_dialogueService?.Close();
uiView.RemoveScreen(_dialogueScreen);
```

The `DialogueScreen` calls its `requestClose` action when its Close button is pressed or its window closes. The demo's action stops the runner, closes the service and removes the screen.

### Push lines and choices without Yarn

From `CasaEngine.Tests/Dialogue/DialogueServiceChoiceTests.cs` (`ShowChoices_ExposesLabelsAndEntersAwaitingChoiceState`, `SelectChoice_CompletesWithTheSelectedIndex`):

```csharp
service.ShowChoices(new[] { "Yes", "No" });      // or ShowChoices(labels, 1): the second answer is marked at first
service.ChoiceSelected += (_, e) => { /* e.SelectedIndex, e.Labels */ };
service.SelectChoice(1);
```

The game decides what a choice means: the service carries labels and an index. `ShowLine(new DialogueLine("text", "speaker"))` shows a line; `TryOpen(text)` opens a closed box and refuses (returns `false`) when it is already open, while `ShowLine` replaces the line of an open box.

### Yarn commands, variables, functions

From `CasaEngine.Tests/Dialogue/YarnDialogueRunnerTests.cs`:

```csharp
runner.AddCommandHandler("greet", args => receivedArguments = args);          // line 234
var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };  // line 61
runner.RegisterFunction("upper", (Func<string, string>)(text => text.ToUpperInvariant())); // line 385
```

A function must also be declared to the compiler, with the same name and delegate shape (`YarnDialogueCompilerTests.cs`, line 14). A command handler runs, then the dialogue resumes by itself unless the handler called `Stop()` or started another dialogue. A handler that throws stops the runner and the exception goes on. `UnhandledCommand` fires for a name with no handler.

### Compile a script in code

From `CasaEngine.Tests/Dialogue/YarnDialogueRunnerTests.cs` (`CreateGreetingAsset`):

```csharp
var compiler = new YarnDialogueCompiler();
YarnDialogueCompilationResult result = compiler.CompileFile(sourceFileName);
DialogueAsset asset = DialogueAsset.FromCompiledProgram("Greeting", "Start", result.ProgramBytes, result.LineTexts);
```

`result.Success` is false when `Diagnostics` holds errors. Saving the asset to a `.dialogue` file is `DialogueAssetJsonWriter.Save`, in `CasaEngine.EditorServices/Dialogue/`: a tool calls it, a game does not; in this repository only the tests do.

### Read a line outside a dialogue

```csharp
if (asset.TryGetLineText("line:f9fb0874", out string raw))
{
    DialogueLine line = YarnLineTextParser.Parse(raw);
}
```

`TryGetLineText` and `YarnLineTextParser.Parse` are used by the tests (`YarnLineTextParserTests.cs`, line 12 for `Parse`); this exact snippet was not compiled.

### Hold a bitmap font for the UI

`CasaEngineGame.UIFonts.Acquire(Guid)` holds a `.fnt` catalog entry and makes its family resolvable on every UI text engine; disposing the result gives the hold back (`UIFontRegistry.Acquire`). Two `.fnt` files with the same `face` are one family: the one registered last is used, and when one is freed, another still held takes the family. The calls are exercised by `CasaEngine.Tests/UI/UIFontRegistryTests.cs`. A data-driven screen does it for you with its `fonts` field, as `Projects/PixelUiSample/Screens/title.uiscreen` does (`"fonts": [ "pixel-block" ]`), and the XAML names the family (`FontFamily="pixel-block"` in `title.xaml`). The lifetime rules are in [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md); the catalog is in [assets.md](assets.md).

To show the dialogue box in a bitmap font, pass its family to the third constructor argument: `new DialogueScreen(service, requestClose, "pixel-block")`. Without it the box uses the theme font. The font must be held while the box is shown.

## Verified examples

- **Demo.** `UIOverlayDemo` was started from a temporary copy of the `CasaEngine.Demos` output folder (current directory set to that folder) with `CASAENGINE_START_DEMO="MGUI UI Overlay Demo (HUD + Modal Screens)"` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH`. It started and the captured frame shows the HUD with an "Open Dialogue" button. The dialogue box itself was not opened in this run (it needs a button press or the `UIOverlay.Dialogue` action): its appearance is a manual check.
- **Tests.** `CasaEngine.Tests/Dialogue/` (service, choices, asset, serializer, runner, compiler, parser, screen layout, screen replacement), `CasaEngine.Tests/Assets/BitmapFontLoaderTests.cs`, `CasaEngine.Tests/UI/UIFontRegistryTests.cs`, `CasaEngine.Tests/UI/FontStashSharpBitmapFontRegistrationTests.cs` and `CasaEngine.Tests/Configuration/ProjectSettingsDialogueScreenTests.cs`: 100 passed, 0 failed (command in the verification trace of the task).
- **Sample.** `Projects/PixelUiSample` declares a bitmap font in a screen. It was read, not run.
- The snippets above come from the cited demo and tests. The tests compile with the solution; the demo ran, but not through the paths of the `Continue` snippet.

## Editor integration

There is no dialogue editor and no `.yarn` import in the editor (`rg` over `CasaEngine.Editor` and `CasaEngine.EditorServices` finds no caller of `YarnDialogueCompiler`). The editor knows `.dialogue` as an engine asset extension (`AssetPreviewClassifier`), with no preview kind. A `.fnt` file has a preview kind (`AssetPreviewKind.BitmapFont`, built by `AssetPreviewPanel.BuildBitmapFontPreview`). The documents without a dedicated editor are in [../editor/asset-documents.md](../editor/asset-documents.md). The editor was not opened for this page.

## Constraints

- `DialogueService` is not thread-aware; the code has no thread or lock. Call it from the game thread.
- `ShowChoices` needs a non-empty list. `SelectChoice` does nothing outside `AwaitingChoice`, and throws for an index outside the list.
- `YarnDialogueRunner.Start` stops the running dialogue first, and so closes the service, even a box opened by `TryOpen`.
- A command handler name and a function name can be registered once per runner.
- `DialogueScreen.IsModal` is true unless `Modal` is false ([several boxes at once](dialogue-choices-and-bitmap-fonts.md#11-several-boxes-at-once)). A screen stack with a modal screen updates only that screen and the ones above it, and a view with such a screen reports modal input (`ScreenStack.HasModalInput`); `InputRouter` and `ScriptArcBallCamera` read it. Whether other gameplay input stops is outside this system and not checked here.
- The `.dialogue` format version is 1. A bitmap font page must be catalogued.
- A `DialogueScreen` calls `Logs.WriteWarning` for replacement markup problems; the runner logs an error for a choice and a warning for a command with no handler, `YarnLineTextParser` a warning for invalid markup, and the asset loader uses `Logs.WriteException`.

## Limitations

These come from the [review of the system](../audits/retrodoc-review-dialogue-and-fonts.md). The first four change what you can do.

1. **Yarn options are not supported (D1).** A script that reaches `->` options writes an error to the log, then the runner stops: the box closes, `IsRunning` is false, `Continue` returns false and another dialogue can start. The presenter has `ShowChoices` and `SelectChoice`, but the runner never calls them.
2. **Nothing attaches the service to a world (D2).** `DialogueService` references neither `World` nor `GameManager`, and nothing closes a dialogue when the world changes. The game owns the service: it creates it and calls `Close` (or `YarnDialogueRunner.Stop`) when the world changes; attaching it to the world is left for later (dated note in ADR-0022). [ADR-0022](../decisions/0022-yarn-spinner-dialogue-integration.md) says it is attached to the world or the game context and that the first version blocks gameplay input during a dialogue: no code of the dialogue folder does either. The only trace is `DialogueScreen.IsModal`. The named boxes of `World.DialogueBoxes` ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)) are attached to the world: they close with it.
3. **Invalid markup is only a warning (D3).** `YarnLineTextParser.Parse` does not throw: it writes a warning with the text of the line. An unhandled `<<command>>` writes a warning, once per name, and raises `UnhandledCommand`.
4. **No chain from `.yarn` to `.dialogue` (D4).** In this repository `YarnDialogueCompiler` has no caller outside the tests (the Alundra converter, another repository, calls it), and `DialogueAssetJsonWriter.Save` is called only by tests. The only `.dialogue` in the repository is `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`. To get a `.dialogue` you must call the compiler and the serializer yourself.
5. **Loading is lenient (D5).** A missing `version`, `start_node`, `program_base64` or `line_texts` is accepted without a warning. A version of 0 or less is refused with the message "versions start at 1". `Load` does not guard a `null` line text, which `FromCompiledProgram` does. `DialogueAssetLoader` logs the failure with the file name and returns `null`.
   An unknown node makes `Start` return `false` with one warning that names the dialogue and the node, and a line with no text shows its id with one warning. An asset with no program still returns `false` without a log, and a corrupted program throws the protobuf exception with no asset name.
6. **`StateChanged` is not a clean transition event (D8).** `ShowLine` on an open box never raises it, even from `AwaitingChoice` to `Open`; a second `ShowChoices` raises it from `AwaitingChoice` to `AwaitingChoice`. Use `PresentationChanged` to follow the box. It is raised on every change.
7. **Choice labels are not checked one by one (D9).** An empty list throws; a `null` entry gets through to the button.
8. **Fonts (D10).** The loader checks the `face`, the `page` lines and the catalog; it does not check duplicate page ids, negative ids, or the `common` and `char` lines. A failure of FontStashSharp reaches the caller as an `InvalidDataException` that names the `.fnt` file. Related, recorded in [the assets review](../audits/retrodoc-review-assets.md): `Acquire<T>` throws an `InvalidOperationException` with the id and both types on a wrong type, a replaced instance is never freed (D14), and the catalog's file-name index keeps one asset per name, which hits the page lookup of a font (D20).
9. **Compiler errors are flattened (D11).** `CompileString` turns any exception into one diagnostic at line 0.
12. **One markup parser for all runners (D12).** `YarnLineTextParser` shares a static `LineParser`; concurrent use was not checked.
13. **The line text goes through MGUI formatting (D13).** `DialogueScreen` escapes the speaker name, which is shown as written. The text of the line is given to the text block as markup, so a `[` in it may be read as formatting; write `\[` for a literal one.
14. **Two owners can close the box (D14, open question).** `YarnDialogueRunner.Stop` closes the presenter even if another caller opened it, and `Start` calls `Stop`.
15. **Duplicates (X1, C1).** `DialogueStateChangedEventArgs` and `DialoguePresentationChangedEventArgs` are the same type under two names. `TryOpen` and `ShowLine` both open a closed box.
16. **No multi-locale, no saved variables, no Yarn script in a cutscene.** The cutscene actions show single lines ([reference](cutscene_commandes_sequentielles_async_coroutine.md#showdialogue-and-closedialogue-adr-0569)); `LocaleCode` is one string for the markers only.
17. **`DialogueScreen(presenter)` shows a Close button that does nothing (D16).** The one-argument constructor passes an empty action as `requestClose`, `ShowCloseButton` is true by default, and the button and `WindowClosed` call only `requestClose`. The click closes neither the presenter nor the dialogue. The repository has no call to that constructor; the demo uses the two-argument one. What MGUI does with the window on `WindowClosed` was not read ([D16](../audits/retrodoc-review-dialogue-and-fonts.md)).
18. **Not verified.** The look and behaviour of the dialogue box in the running demo, and the sample `Projects/PixelUiSample` and `Projects/TimedScreenSample`. The default box does not render `DialogueLine.Attributes`.

## Performance

- `DialogueScreen.Update` runs per frame for the typed reveal, the animations, the anchor and the [live values](dialogue-choices-and-bitmap-fonts.md#13-live-values-in-a-line); it allocates nothing while the shown text stays the same. The rest of the dialogue code moves on calls and events.
- `DialogueScreen` allocates on each presentation change (an interpolated string, new buttons and capturing lambdas for the choices) and rebuilds the choice list each time. That happens per line or choice, not per frame.
- `YarnDialogueRunner.Start` decodes the whole program on each call. `YarnLineTextParser` allocates a list per line.
- Loading a font reads the file, acquires every page texture and builds the glyph table once; the asset manager shares the font afterwards ([asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md)).
- No figure was measured.

## Common errors

| Symptom | Cause in the code |
|---|---|
| `ArgumentException` from `ShowChoices` | The label list is empty. |
| `ArgumentOutOfRangeException` from `SelectChoice` | The index is outside the current list. |
| `ArgumentException` from `AddCommandHandler` or `RegisterFunction` | The name is already registered on this runner. |
| `InvalidOperationException` "newer than supported" at load | The `version` of the `.dialogue` is above 1 (a version of 0 or less says "is not valid: versions start at 1" instead). The asset loader logs it and returns `null`; a demo that gets `null` does nothing. |
| `Start` returns `false` | No compiled program, or the node name is not in the program. No message. |
| The dialogue closes on a choice, with an error in the log | Yarn options are not supported (D1). |
| A line shows `line:xxxxxxxx` | The id is missing from `line_texts`. |
| Dialogue box in the wrong font | `fontFamily` was not given, or the font was not held when the box was built; MGUI ignores an unknown `FontFamily` without a message ([asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md)). |
| `InvalidDataException` "Bitmap font '...': no 'info face=' entry" or "no 'page' entry" or "malformed page line" | The `.fnt` file lacks a `face`, a page, or has a bad `page` line. |
| `InvalidOperationException` "page '...' is not in the asset catalog" | The page PNG named in the `.fnt` is not catalogued under the folder of the `.fnt`. |
| Warning "the project's dialogue screen '...' is not used" or "is used, but ..." | The replacement markup failed to load, or lacks `pnlContent`, `lblLine`, `pnlChoices` or `btnClose`. |
| Warning "'btnChoice' of the project's dialogue screen '...' is not used" | The button that gives the answers their look cannot be used; the warning says why ([the look of the answers](dialogue-choices-and-bitmap-fonts.md#the-look-of-the-answers)). |

## Links

- Architecture: [../architecture/dialogue-and-fonts.md](../architecture/dialogue-and-fonts.md).
- Pages of the system: [yarn_spinner_integration.md](yarn_spinner_integration.md) (Yarn integration), [yarn_spinner_integration-design-notes.md](yarn_spinner_integration-design-notes.md) (roadmap, not built), [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md) (choice state, font registration, box replacement), [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md), [assets.md](assets.md), [data-driven-screens.md](data-driven-screens.md).
- Editor: [../editor/asset-documents.md](../editor/asset-documents.md).
- Review: [retrodoc-review-dialogue-and-fonts.md](../audits/retrodoc-review-dialogue-and-fonts.md).
- ADR: [0022](../decisions/0022-yarn-spinner-dialogue-integration.md), [0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md), [0038](../decisions/0038-game-screens-are-assets-bound-to-view-models.md), [0042](../decisions/0042-yarn-runner-extension-points.md), [0043](../decisions/0043-yarn-function-declarations-at-compile-time.md), [0079](../decisions/0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md).
