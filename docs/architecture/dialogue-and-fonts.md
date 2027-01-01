# Dialogue and bitmap fonts architecture

> **Status:** Partial
> **Verified against:** `724ba94b7`; the choices, markup and commands the runner cannot handle against `1ab4146fb + this change`; the projects that reference the compiler against `a06f65a39 + this change`; the names of the moved writers against `b265840c3` (code); two fonts of one family against `91dfda85c` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How the dialogue pipeline (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`, `YarnDialogueRunner`, the `.dialogue` asset, the Yarn compiler) and the bitmap font path (`BitmapFontLoader`, `BitmapFont`, `UIFontRegistry`) are built, who owns what, and where the code leaves a gap.
> **Code:** `CasaEngine/Framework/Dialogue/`, `CasaEngine/Framework/Assets/Loaders/DialogueAssetLoader.cs`, `CasaEngine/Framework/Assets/Loaders/BitmapFontLoader.cs`, `CasaEngine/Framework/Assets/Fonts/`, `CasaEngine/Framework/UI/UIFontRegistry.cs`, `CasaEngine.Compiler/Dialogue/`

Usage is in the engine guide [../engine/dialogue-and-fonts.md](../engine/dialogue-and-fonts.md). The mechanism reference [../engine/dialogue-choices-and-bitmap-fonts.md](../engine/dialogue-choices-and-bitmap-fonts.md) covers the choice state, the font registration on the MGUI text engine and the box replacement in more detail; this page does not repeat them. The defects below are from [the review](../audits/retrodoc-review-dialogue-and-fonts.md).

## Solutions and projects

| Project | Solution | Holds |
|---|---|---|
| `CasaEngine` | `CasaEngine.MonoGame.sln` | `Framework/Dialogue/` (15 source files and the embedded `DialogueScreen.xaml`), `Framework/Assets/Fonts/`, the loaders `DialogueAssetLoader` and `BitmapFontLoader`, `Framework/UI/UIFontRegistry.cs`. References the `YarnSpinner` package (3.2.1) and the MGUI projects `MGUI.FontStashSharp`, `MGUI.Core`, `MGUI.Shared`. |
| `CasaEngine.Compiler` | `CasaEngine.Editor.MonoGame.sln` | `Dialogue/YarnDialogueCompiler.cs` and its two result types. References the `YarnSpinner.Compiler` package (3.2.1). |
| `CasaEngine.Tests` | | References `CasaEngine.Compiler`. |

`DialogueScreen.xaml` is an embedded resource of `CasaEngine` (`CasaEngine.csproj`), read through `GeneralUtils.ReadEmbeddedResourceAsString`.

## Runtime and editor boundary

- **Runtime:** everything in `CasaEngine/Framework/Dialogue/`, the font loader and `BitmapFont`, and `UIFontRegistry`. The runtime never compiles Yarn.
- **Tooling:** `CasaEngine.Compiler/Dialogue/`. No code of `CasaEngine.Editor` or `CasaEngine.EditorServices` calls it. The Alundra converter, another repository, calls `YarnDialogueCompiler` (`Writers/YarnDialogueWriter.cs`).
- **Editor:** only a preview. `AssetPreviewClassifier` lists `.dialogue` as an engine asset extension and maps `.fnt` to `AssetPreviewKind.BitmapFont`; `AssetPreviewPanel.BuildBitmapFontPreview` builds that preview.
- **Writer.** `DialogueAssetJsonWriter.Save` is in `CasaEngine.EditorServices/Dialogue/` ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)). In this repository its only callers are tests (review D4).

## Dependencies

```mermaid
flowchart LR
    Compiler["YarnDialogueCompiler<br/>(CasaEngine.Compiler)"] -->|program bytes + line table| Asset[".dialogue / DialogueAsset"]
    Asset --> Runner["YarnDialogueRunner"]
    Runner -->|IDialoguePresenter| Service["DialogueService"]
    Service -->|PresentationChanged| Screen["DialogueScreen"]
    Screen -->|SelectChoice| Service
    Screen -->|requestClose| Game["Game code<br/>(UIOverlayDemo.CloseDialogue)"]
    Game -->|Stop| Runner
    Game -->|Close| Service
    Fnt[".fnt + page PNGs"] --> Loader["BitmapFontLoader"]
    Loader --> Font["BitmapFont"]
    Font --> Registry["UIFontRegistry"]
    Registry -->|AddStaticFont| Engine["FontStashSharpTextEngine (MGUI)"]
```

The compiler-to-asset arrow is only exercised by tests; the repository has no production caller. The dependency of the screen on a font is by family name only: `DialogueScreen` sets `FontFamily` on its text blocks and does not hold the font.

Depends on this system: `UIOverlayDemo` (`CasaEngine.Demos/Demos/UIOverlayDemo.cs`) is the only production caller of `DialogueService`, `YarnDialogueRunner` and `DialogueScreen`. The bitmap font path is used by `DataDrivenScreen` (`fonts` field, through `ScreenGameServices.AcquireFont` set up in `GameManager`) and by `UIRoot` (attaches its text engine to `UIFonts`). CodeGraph was not used; callers were found with `rg` over `*.cs`, so a caller in a file type or project outside that search is not excluded.

## Responsibilities

| Type | Duty |
|---|---|
| `DialogueService` (`Runtime/`) | Holds the box state (`State`, `CurrentLine`, `Choices`) and raises the events. Implements `IDialoguePresenter`. |
| `IDialoguePresenter` (`Presentation/`) | The seam between a source of lines (the Yarn runner, or a game) and a presenter. |
| `DialogueLine`, `DialogueMarkupAttribute` | Immutable line data. |
| `DialogueScreen` (`UI/`) | Draws the presenter's current line and choices; reports choices and close requests. Loads project replacement markup, and takes `btnChoice` out of it before the window is built: a `ContentTemplate` copied for each answer (ADR-0613). |
| `DialogueValues` (`Runtime/`) | The named numbers the lines show ([ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md)). |
| `DialogueValueLine` (`Presentation/`, internal) | The text of a line with live values: one fixed-width MGUI block per value, its room, and what changed since the last read. |
| `DialogueBoxes`, `DialogueBoxOptions` (`UI/`) | The named boxes of a world (`World.DialogueBoxes`): opens each on the active view of the game with its own service, forgets it when its view takes it off (`DialogueScreen.Hidden`), takes them all off in `WorldRuntimeSystems.Clear`. |
| `DialogueAsset` | Data of a compiled dialogue: program bytes, start node, line texts. |
| `DialogueAssetJsonSerializer` | `Load` of the JSON form; `CanMigrate` for the version check. The writer is `DialogueAssetJsonWriter` of `CasaEngine.EditorServices`. |
| `DialogueAssetLoader` | Reads a `.dialogue` file into a `DialogueAsset`. |
| `YarnDialogueRunner` (`Yarn/`) | Runs a Yarn program; owns the `Yarn.Dialogue`, the command handlers, the function table, the variable storage and the locale. |
| `YarnLineTextParser`, `YarnCommandLine` | Parse a line's markup, and split a command's text into tokens. |
| `YarnDialogueCompiler` | Compiles Yarn source to program bytes, a line table and diagnostics. |
| `BitmapFontLoader`, `BitmapFontDescriptor` | Read a `.fnt`: the descriptor takes the face and page files; FontStashSharp builds the glyphs. |
| `BitmapFont` | The built font and the holds on its page textures. |
| `UIFontRegistry` | Gives held fonts to every attached UI text engine; removes a font from them when the asset manager frees it. |

## Entry points

- Dialogue: `new DialogueService()`, `new YarnDialogueRunner(presenter)`, `new DialogueScreen(...)`, then `YarnDialogueRunner.Start(asset)`. No registration with the engine: the game creates all three (`UIOverlayDemo.InitializeCamera`).
- Boxes of a scene: `World.DialogueBoxes.Show(name, text, options)`, which creates the service and the screen.
- Asset loading: `AssetLoaderRegistry` registers `DialogueAssetLoader` for `typeof(DialogueAsset)` and `BitmapFontLoader` for `typeof(BitmapFont)`.
- Fonts: `CasaEngineGame.UIFonts` is created in `CasaEngineGame` (`new UIFontRegistry(AssetContentManager)`); `GameManager.ReadScreenGameServices` passes `fontId => _game.UIFonts.Acquire(fontId)` to data-driven screens.
- Compiler: `YarnDialogueCompiler.CompileFile` and `CompileString`.

## Lifecycles

**Dialogue.**

1. `Start(asset, node)` returns `false` for an asset with no program or a node absent from it. Otherwise it parses the program, creates a `Yarn.Dialogue` (`CreateDialogue`: the variable storage, the four handlers, the registered functions), calls `Stop()` on the previous run, sets the node and calls `Continue()`.
2. Yarn calls `OnLine`, which resolves the text (`ResolveLineText`: the `line_texts` entry, else the line id, then substitutions), parses it and calls `ShowLine`.
3. `Continue()` asks Yarn for the next step. At the end, `OnDialogueComplete` clears the runner and calls `Close()` on the presenter.
4. `Stop()` stops Yarn, clears the runner and closes the presenter.

**Command reentrancy.** `OnCommand` runs inside Yarn's `Continue()`. After a handler returns, if the dialogue is the same and still active, it calls `SignalContentComplete()` to resume; the code comment says `Continue()` is reentrancy-guarded there. If the handler stopped the runner or started another dialogue, nothing resumes. A throwing handler stops the runner and rethrows.

**Box.** States move `Closed` to `Open` (`TryOpen`, `ShowLine`), any state to `AwaitingChoice` (`ShowChoices`, which does not check the state it starts from), `AwaitingChoice` to `Open` (`SelectChoice`, `ShowLine`), and any open state to `Closed` (`Close`).

**Screen.** `Show` subscribes to `PresentationChanged` once and redraws; `Hide` unsubscribes. `OnWindowLoaded` finds the four named elements tolerantly and sizes the window. `Dispose` gives back the replacement markup handle, then the base class.

**Font.** `BitmapFontLoader.LoadAsset` reads the text, parses the descriptor, resolves each page next to the `.fnt` in the catalog, acquires each page texture, builds the font with `StaticSpriteFont.FromBMFont`, and returns a `BitmapFont` holding the page handles. On any failure the handles acquired so far are disposed. `BitmapFont.Dispose` gives the holds back and raises `Disposed` once. `UIFontRegistry` keeps one entry per font id with a holder count: the first `Acquire` takes an asset handle and registers the family on each attached engine; the last release disposes the handle, leaving the font pending in the asset manager and registered; when the manager frees it, `OnFontDisposed` removes the family from the engines and drops the entry. The removal is by family and style, not by instance, and two fonts of the same family replace each other: after it, `RegisterHeldFontOfFamily` registers again a font of that family that is still held, if there is one.

## Update and render order

`DialogueScreen.Update` is the only frame-based step: the animations, the live values of the line (`DialogueValueLine.Refresh`), the typed reveal, then the place on the anchor. The rest redraws on an event. The runner and the service move only on calls from the game. The screen is drawn by the UI view that holds it, on `UILayer.Modal`, in the order that view fixes (outside this system).

## Data flows

1. Source to asset: `.yarn` text to `YarnDialogueCompiler.CompileString` (`CompilationJob.CreateFromString`, `Compiler.Compile`), then `program.ToByteArray()` and the `StringTable` text, then `DialogueAsset.FromCompiledProgram`, then `DialogueAssetJsonWriter.Save` (`CasaEngine.EditorServices`) to a `.dialogue` file. Every step is called by tests; no production code chains them.
2. Asset to screen: file, `DialogueAssetLoader`, `DialogueAssetJsonSerializer.Load`, `YarnDialogueRunner.Start`, `OnLine`, `YarnLineTextParser.Parse`, `DialogueService.ShowLine`, `PresentationChanged`, `DialogueScreen.RefreshLine` (`MGTextBlock.SetText`).
3. Choice: `DialogueScreen` button click, `IDialoguePresenter.SelectChoice(index)`, state `Open`, `ChoiceSelected`. No production code subscribes to `ChoiceSelected`, and the Yarn runner never shows choices: it logs an error and stops on an option set (review D1).
4. Font: `.fnt` file, `BitmapFontDescriptor.Parse`, `ResolveAssetInfoNextTo` per page, `Acquire<Texture2D>`, `StaticSpriteFont.FromBMFont`, `BitmapFont`, `UIFontRegistry.Register`, `FontStashSharpTextEngine.AddStaticFont`, then `ResolveFont` returns it for the family at any size ([the mechanism reference](../engine/dialogue-choices-and-bitmap-fonts.md)).

## Memory and ownership

- The game owns the `DialogueService`, the runner and the screen it creates. `DialogueBoxes` owns those of its boxes: it disposes the screen and closes the service when the box leaves its view. `DialogueService` holds its current `DialogueLine` and a defensive copy of the choice list (`ShowChoices`).
- `DialogueAsset` holds the program bytes and the line table; `FromCompiledProgram` copies the bytes. The runner keeps the asset while a dialogue runs and drops it on stop or completion.
- The runner decodes the program on each `Start` (`Program.Parser.ParseFrom`).
- `DialogueScreen` holds the replacement `AssetHandle<UIScreenAsset>` from construction to `Dispose`. The embedded markup is read per screen.
- `BitmapFont` owns the holds on its page textures. `UIFontRegistry` owns one asset handle per font while someone holds it.
- A shared static `LineParser` is held by `YarnLineTextParser` (review D12: ADR-0042 says one per runner).

## Threading

No threading found in `Dialogue/`, `Fonts/`, `BitmapFontLoader` or `UIFontRegistry` (no `Thread`, `Task`, `lock` or `async`). The asset manager is single-threaded ([asset-handles-and-bitmap-fonts.md](../engine/asset-handles-and-bitmap-fonts.md)). Whether `Yarn.Markup.LineParser.ParseString` is safe to call concurrently was not checked.

## Events

| Event | Declared on | Raised by | Subscribers in the repository |
|---|---|---|---|
| `StateChanged` | `DialogueService` | `ChangeState`, `ShowChoices`, `SelectChoice` | Tests only. It is not raised by `ShowLine` on an open box, and `ShowChoices` raises it without comparing states (D8). |
| `PresentationChanged` | `IDialoguePresenter` | every change | `DialogueScreen.Show` (unsubscribed in `Hide`). |
| `ChoiceSelected` | `IDialoguePresenter` | `SelectChoice`, after the state change | The placed dialogue demo, tests. |
| `MarkedChoiceChanged` | `DialogueScreen` | `Update`, when the focus shown moved to another answer | The placed dialogue demo, tests. |
| `UnhandledCommand` | `YarnDialogueRunner` | `OnCommand` for a name with no handler | Tests only. |
| `Disposed` | `BitmapFont` | `Dispose`, once | `UIFontRegistry.OnFontDisposed`. |
| `WindowClosed` | MGUI window | the user closes it | `DialogueScreen.OnWindowLoaded` calls `requestClose`. |

`DialogueStateChangedEventArgs` and `DialoguePresentationChangedEventArgs` have the same constructor, check and three properties (review X1).

## Serialization

JSON, written by `DialogueAssetJsonWriter` and read by `DialogueAssetJsonSerializer`: `id`, `name`, `type`, `version`, `schema_version`, `start_node`, `program_base64`, `line_texts`. `version` is checked by `CanMigrate` (1 to the current version) and stored as the current version on load; `schema_version` is written and never read. A missing `version`, `start_node`, `program_base64` or `line_texts` takes a default without a message, and `Load` does not guard a `null` text (D5). The program is the Yarn Spinner protobuf `Program`, base64 encoded. Sample: `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`. Field meanings: [the engine guide](../engine/dialogue-and-fonts.md#the-dialogue-file). No spec covers this format.

The `.fnt` file is read as BMFont text, not through JSON.

## Asset pipeline

- `.dialogue`: `DialogueAssetLoader.IsFileSupported` tests the extension (`Constants.FileNameExtensions.Dialogue`); `LoadAsset` parses the JSON and returns `null` after logging with the file name on failure. The same loader shape is repeated by six other loaders (X4 of [the assets review](../audits/retrodoc-review-assets.md)).
- `.fnt`: `BitmapFontLoader.IsFileSupported` tests `.fnt`. Pages are catalogued assets found by `AssetContentManager.ResolveAssetInfoNextTo`, which turns the page path into a catalog file name with backslashes relative to the project root. The catalog index by file name keeps one asset per name (D20 of the assets review). `GameManager.FindFontAsset` checks the catalog type (`fnt`) before a screen acquires a font.
- `.yarn`: not a catalog asset. The compiler reads it by path.
- The editor imports no `.yarn` and offers no `.dialogue` document.

## Errors

- `DialogueService`: `ArgumentNullException` for a null line or list, `ArgumentException` for an empty list, `ArgumentOutOfRangeException` for a bad index.
- Runner: `Start` returns `false` without a message for a program-less asset or an unknown node (D6); a corrupted program throws the protobuf exception; a throwing command handler stops the runner and rethrows; an unhandled command writes a warning once per name and raises `UnhandledCommand`; a line with no text shows its id (D7); an option set writes an error naming the dialogue and stops the runner (D1).
- Markup: `YarnLineTextParser.Parse` does not throw; it reads the diagnostics of the Yarn parser (`ParseStringAndIncludeMarkupDiagnostics`) and writes a warning with the text of the line.
- Compiler: `CompileString` catches every exception and returns one diagnostic at line 0 with the message only (D11).
- Loader: `DialogueAssetLoader` logs through `Logs.WriteException` with the file name and returns `null`. `BitmapFontDescriptor.Parse` throws `InvalidDataException` with the file name for a missing face, no page or a bad page line; `BitmapFontLoader` throws `InvalidOperationException` for an uncatalogued page and disposes the holds already taken. Other `.fnt` errors come from FontStashSharp without the file name (D10).
- Screen: markup replacement problems are one `Logs.WriteWarning` per window build; a load failure falls back to the embedded markup with a warning.

## Extension points

- `IDialoguePresenter`: a game can implement its own presenter and give it to `YarnDialogueRunner` or call it directly. Implementations in the repository: `DialogueService` (and a test double in `YarnDialogueRunnerTests`).
- `YarnDialogueRunner.AddCommandHandler`, `RegisterFunction`, `VariableStorage` (`Yarn.IVariableStorage`), `LocaleCode`.
- `ProjectSettings.DialogueScreenAsset`: replacement markup for the box.
- `IAssetLoader` registrations in `AssetLoaderRegistry`.
- `FontStashSharpTextEngine.AddStaticFont` and `RemoveStaticFont` (MGUI submodule) take any `SpriteFontBase`; `UIFontRegistry` is the engine's only user of them for bitmap fonts.

## Performance constraints

Hot path: `DialogueScreen.Update`, which allocates nothing while the text shown stays the same. `DialogueScreen.RefreshLine` and `RefreshChoices` allocate (an interpolated string, buttons, capturing lambdas) at each presentation change, as do `YarnLineTextParser.BuildAttributes` and `OnCommand`, per line or command. `Start` decodes the program each call. `ResizeToFitContent` runs a layout update at each presentation change (`UpdateLayoutImmediately: true`). No measure was made.

## Patterns in use

- Presenter interface between a source and a view: `IDialoguePresenter`.
- Observer: events on `DialogueService`.
- Adapter around a third-party library: `YarnDialogueRunner` over `Yarn.Dialogue` (handlers as callbacks).
- Reference counting with deferred release for fonts: `BitmapFont` page holds and `UIFontRegistry` holders (see the handles document).
- Duplicates stated by the review: `DialogueStateChangedEventArgs` and `DialoguePresentationChangedEventArgs` are identical (X1); `TryOpen` and `ShowLine` both open a closed box and differ when it is open (C1, an open question for the author); `DialogueAssetLoader` repeats the JSON loader body (X4 of the assets review).
- Question left to the author (D14): which of the runner or the service owns the open state of a running dialogue; no ADR read fixes it.

## Related ADRs

- [ADR-0022](../decisions/0022-yarn-spinner-dialogue-integration.md): the Yarn integration and where the service lives (the code differs: D2).
- [ADR-0036](../decisions/0036-reference-counted-asset-handles-and-bitmap-fonts.md): bitmap fonts as counted assets.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted handles.
- [ADR-0038](../decisions/0038-game-screens-are-assets-bound-to-view-models.md): game screens as assets, used by the box replacement.
- [ADR-0042](../decisions/0042-yarn-runner-extension-points.md): runner extension points (options out of scope; one parser per runner, not followed: D12).
- [ADR-0043](../decisions/0043-yarn-function-declarations-at-compile-time.md): function declarations at compile time.
- [ADR-0079](../decisions/0079-data-driven-screens-follow-the-design-resolution-and-hold-their-fonts.md): a screen holds its fonts.
