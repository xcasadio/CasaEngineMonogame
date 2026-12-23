# Yarn Spinner integration in CasaEngine

> **Status:** Partial
> **Verified against:** `724ba94b7`
> **Verification:** code, build, tests, manual check missing
> **Summary:** Yarn Spinner dialogue in CasaEngine: a compiler library, a `.dialogue` asset holding the compiled program, a runner with injectable variables, commands, functions and markup, and a presenter-based UI. Options, saving, localisation and editor import are not built.
> **Code:** `CasaEngine/Framework/Dialogue/` (`YarnDialogueRunner`, `DialogueAsset`, `DialogueService`, `DialogueScreen`), `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs`

Roadmap steps and proposals that are not in the code (Yarn options, consuming the Action input while the box is open, save of variables, command dispatcher interface, `StartDialogue` cutscene action, localisation, editor tools) are in [yarn_spinner_integration-design-notes.md](yarn_spinner_integration-design-notes.md). The generic dialogue state (lines, choice lists) and the bitmap font path are described in [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md). The entry point of the whole system, with its limitations from the review, is [dialogue-and-fonts.md](dialogue-and-fonts.md). Decisions: [ADR-0022](../decisions/0022-yarn-spinner-dialogue-integration.md), [ADR-0042](../decisions/0042-yarn-runner-extension-points.md), [ADR-0043](../decisions/0043-yarn-function-declarations-at-compile-time.md).

## Objective

Yarn Spinner is the narrative engine; CasaEngine provides the adaptation layer around it (assets, presentation, UI) and does not reimplement the language. The dialogue runtime does not depend on the UI: the runner talks to an `IDialoguePresenter`, which `DialogueService` implements and `DialogueScreen` displays.

```text
.yarn source -> YarnDialogueCompiler -> DialogueAsset (.dialogue) -> YarnDialogueRunner -> IDialoguePresenter (DialogueService) -> DialogueScreen
```

Packages: `YarnSpinner` (runtime, referenced by `CasaEngine.csproj`) and `YarnSpinner.Compiler` (referenced by `CasaEngine.Compiler.csproj`), both at version 3.2.1 (`Directory.Packages.props`).

## Compilation

`CasaEngine.Compiler.Dialogue.YarnDialogueCompiler`:

- `CompileFile(fileName)` and `CompileString(source, fileName)`, each with an overload taking a `Yarn.Library` of **function declarations** (see below).
- Result `YarnDialogueCompilationResult`: `ProgramBytes` (the `Yarn.Program` serialised as protobuf), `LineTexts` (table of line id to raw text), `Diagnostics` (`YarnDialogueCompilationDiagnostic`: file, line, character, severity, code, message), `ContainsErrors`, `Success`.
- An exception of the compiler is returned as a single error diagnostic (line 0, message only) and an empty program, without propagating. The type and the stack are lost ([D11](../audits/retrodoc-review-dialogue-and-fonts.md)).

No code of the editor (`CasaEngine.Editor`, `CasaEngine.EditorServices`) calls this compiler: there is no `.yarn` import in the editor. The current callers are the tests (`CasaEngine.Tests/Dialogue/YarnDialogueCompilerTests.cs`, fixture `Fixtures/greeting.yarn`). The runtime never compiles. Nothing in the repository, outside the tests, turns a `.yarn` file into a `.dialogue` file ([D4](../audits/retrodoc-review-dialogue-and-fonts.md)); the only `.dialogue` file, `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`, was added without a tool the repository names.

## `.dialogue` asset

`DialogueAsset` (`ObjectBase`, current version 1): `StartNode` (default `"Start"`), `ProgramBytes`, `LineTexts`, `HasCompiledProgram` (non-empty program), `TryGetLineText(lineId, out text)`, `FromCompiledProgram(name, startNode, programBytes, lineTexts)`. Extension `.dialogue` (`Constants.FileNameExtensions.Dialogue`), loaded by `DialogueAssetLoader` (registered in `AssetLoaderRegistry`).

JSON (`DialogueAssetJsonSerializer`): `id`, `name`, `type` (`DialogueAsset`), `version`, `schema_version`, `start_node`, `program_base64` (empty string when there is no program) and `line_texts` (object of line id to text). A `version` of 0 or less, or above the current version, throws `InvalidOperationException` at load, with the message "newer than supported" in both cases; a missing `version`, `start_node`, `program_base64` or `line_texts` is accepted without a warning, and `schema_version` is never read ([D5](../audits/retrodoc-review-dialogue-and-fonts.md)). Usage example: `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`, loaded by `UIOverlayDemo`.

## YarnDialogueRunner

`new YarnDialogueRunner(IDialoguePresenter)` (non-null presenter).

| Member | Role |
|---|---|
| `Start(DialogueAsset)` / `Start(asset, startNode)` | returns `false` without changing anything if the asset has no compiled program or the node does not exist (an empty or blank name becomes `"Start"`); otherwise stops the current dialogue (presenter closed), creates a `Yarn.Dialogue`, goes to the node and advances to the first line. The refusal is silent: no log, and no asset or node name ([D6](../audits/retrodoc-review-dialogue-and-fonts.md)) |
| `Continue()` | advances one step; `false` if no dialogue is active |
| `Stop()` | stops the dialogue and closes the presenter; returns true if there was something to stop |
| `IsRunning` | a `Yarn.Dialogue` is active |
| `VariableStorage`, `LocaleCode`, `AddCommandHandler`, `RemoveCommandHandler`, `UnhandledCommand`, `RegisterFunction` | extension points, below |

Each Yarn line is resolved in `DialogueAsset.LineTexts` (failing that, the id of the line is the text, with no warning: [D7](../audits/retrodoc-review-dialogue-and-fonts.md)), the `{0}` substitutions are expanded, then the text is parsed by `YarnLineTextParser` and sent to `IDialoguePresenter.ShowLine`. At the end of the dialogue, the presenter is closed.

The state of `DialogueService` and the choice of an answer (`ShowChoices`, `SelectChoice`) exist on the presenter side, but the Yarn runner does not use them: see "Limits".

## Presentation

- `IDialoguePresenter`: `State`, `CurrentLine`, `IsOpen`, `Choices`, `HasChoices`, events `PresentationChanged` and `ChoiceSelected`, methods `ShowLine`, `ShowChoices`, `SelectChoice`, `Close`.
- `DialogueService` (`CasaEngine/Framework/Dialogue/Runtime/`) implements `IDialoguePresenter`: states `Closed`, `Open`, `AwaitingChoice` (`DialogueRuntimeState`), `TryOpen(text | line)`, event `StateChanged`. It is a plain class, created by the caller; it is attached neither to the `World` nor to a global service, and nothing closes a dialogue when the world changes ([D2](../audits/retrodoc-review-dialogue-and-fonts.md); `UIOverlayDemo` instantiates it).
- `DialogueLine`: `Text`, `Speaker`, `Attributes` (`DialogueMarkupAttribute`: name, position, length, properties), `IsEmpty`.
- `DialogueScreen` (`XamlUIScreenBase`, embedded XAML `DialogueScreen.xaml`) displays the line and the choices; a project can replace it by a `.uiscreen` named by `ProjectSettings.DialogueScreenAsset`. Details in [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md).

## Runner extension points

They follow the model of the Yarn Spinner Unity integration (`DialogueRunner.AddCommandHandler`, replaceable variable storage), with no game-specific code in the engine (ADR-0042, ADR-0043).

### Injectable variable storage

`YarnDialogueRunner.VariableStorage` (`Yarn.IVariableStorage`, `null` by default) is bound to every `Yarn.Dialogue` created by `Start`. When `null`, a fresh `Yarn.MemoryVariableStore` is created by `Start`. A game that sets it once keeps its Yarn variables from one dialogue to the next, backed by its own state.

```csharp
var storage = new Yarn.MemoryVariableStore();
var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };
runner.Start(introAsset);
// ... later, another dialogue reads the same variables:
runner.Start(shopAsset);
```

A refused `Start` (unknown node) touches neither the current dialogue nor the shared storage.

### Commands (`<<command>>`)

`AddCommandHandler(string name, Action<IReadOnlyList<string>> handler)` and `RemoveCommandHandler(string name)` (returns true if a handler was removed). The text of the command is split into tokens separated by spaces, the segments between double quotes forming a single argument (quotes removed); the first token is the name, the others are the arguments. A name that is already registered throws `ArgumentException`. The `UnhandledCommand` event (`UnhandledYarnCommandEventArgs`) is raised for a name with no handler or an empty text: a `Debug.WriteLine` message is written once per name (so nothing in a Release build, [D3](../audits/retrodoc-review-dialogue-and-fonts.md)), then the dialogue goes on anyway. The dialogue resumes automatically after a handler, unless it called `Stop()` or started another dialogue. An exception from a handler stops the runner (presenter closed) and then propagates.

```csharp
runner.AddCommandHandler("give_item", args => inventory.Give(args[0]));
```

This snippet was not compiled; the call shape is the one of `YarnDialogueRunnerTests` (`runner.AddCommandHandler("greet", args => receivedArguments = args);`).

### Functions (`{function(args)}`, `<<if function(args)>>`)

Two steps: the game declares the function to the **compiler** (name and types, carried by the delegate signature) so that the call compiles, then registers the **implementation** on the runner (`RegisterFunction(name, Delegate)`, applied to every `Yarn.Dialogue` created afterwards; a name that is already registered throws `ArgumentException`).

```csharp
var declarations = new Yarn.Library();
declarations.RegisterFunction("hasItem", (Func<string, bool>)(_ => false)); // types only

var result = new YarnDialogueCompiler().CompileFile("quest.yarn", declarations);

runner.RegisterFunction("hasItem", (Func<string, bool>)(id => inventory.Has(id)));
```

Without a declaration, a call in the text of a line (`{...}`) fails to compile with a Yarn Spinner diagnostic (test `CompileString_UndeclaredFunctionInLineText_StillFailsToCompile`); ADR-0043 notes that the same call in a condition (`<<if ...>>`) compiles without a declaration. The engine declares no function itself.

### Markup and attributes

Each line is parsed by a shared `Yarn.Markup.LineParser` (markers `select`, `plural`, `ordinal` registered with `BuiltInMarkupReplacer`). ADR-0042 says one parser per runner; the code has one static parser for all runners ([D12](../audits/retrodoc-review-dialogue-and-fonts.md)). The `character` attribute (prefix `Name:`) becomes `DialogueLine.Speaker` and disappears from the text; the rest of the markup (`[b]...[/b]`, `[br/]`, ...) becomes `DialogueLine.Attributes` (`DialogueMarkupAttribute`: name, position, length, properties of type string, integer, float or boolean). Invalid markup never throws: the line is delivered with its raw text, with no speaker and no attributes, and the failure is written with `Debug.WriteLine` only. `YarnDialogueRunner.LocaleCode` (default `"en"`) drives the `plural` and `ordinal` markers.

### Reading a line outside a dialogue

`DialogueAsset.TryGetLineText(string lineId, out string text)` then `YarnLineTextParser` (same pipeline as the runner: `ExpandSubstitutions`, `Parse`) for a menu or inventory text, with no dialogue running.

```csharp
if (asset.TryGetLineText("menu.title", out string raw))
{
    DialogueLine line = YarnLineTextParser.Parse(raw);
    // line.Text, line.Speaker, line.Attributes
}
```

## Limits

- **Yarn options (`->`).** The options handler of the runner is empty: no option is shown or selected by the runner, even though `IDialoguePresenter.ShowChoices` / `SelectChoice` exist. A script with options shows nothing for them, logs nothing, and `IsRunning` stays true ([D1](../audits/retrodoc-review-dialogue-and-fonts.md)). What a later `Continue()` does inside Yarn Spinner was not checked.
- Asynchronous commands, `.yarn` import in the editor, multi-language localisation, saving Yarn variables and a `StartDialogue` cutscene action do not exist (`CutsceneActionTypes` has no dialogue action).
- No code of the dialogue folder pauses the world or blocks gameplay input, although ADR-0022 says the first version blocks it. `DialogueScreen` is a modal screen (`IsModal` is true, layer `Modal`): the screen stack freezes the screens below it, and its view reports modal input (`ScreenStack.HasModalInput`, read by `InputRouter`). `InputRouter` routes input to a view that reports modal input, and `ScriptArcBallCamera` switches off its mouse and keyboard input under a modal UI. Whether the rest of the gameplay input stops was not checked ([D2](../audits/retrodoc-review-dialogue-and-fonts.md)).
- `YarnDialogueRunner.Stop` closes the presenter even when another caller opened it, and `Start` calls `Stop` first ([D14](../audits/retrodoc-review-dialogue-and-fonts.md), open question).
- > **Unverified:** the known French plural defect built into Yarn Spinner 3.2.1, quoted by the original document. It concerns the third-party package, and the repository does not let it be checked. Question left open: is it still true for version 3.2.1, and does `LocaleCode = "fr"` need a workaround in a game?

## Demo and tests

- Demo: `UIOverlayDemo` (`CasaEngine.Demos/Demos/UIOverlayDemo.cs`) creates a `DialogueService`, a `YarnDialogueRunner` and a `DialogueScreen`, loads `Dialogues/greeting.dialogue` and opens or continues the dialogue with the action `UIOverlay.Dialogue`.
- Tests: `CasaEngine.Tests/Dialogue/` (`YarnDialogueRunnerTests`, `YarnDialogueCompilerTests`, `YarnLineTextParserTests`, `DialogueAssetTests`, `DialogueAssetJsonSerializerTests`, `DialogueServiceTests`, `DialogueServiceChoiceTests`, `DialogueScreenLayoutTests`, `DialogueScreenReplacementTests`).
