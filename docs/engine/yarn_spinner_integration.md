# Intégration de Yarn Spinner dans CasaEngine

> **Status:** Partial
> **Verified against:** `caf1c6e8`
> **Summary:** Yarn Spinner dialogue in CasaEngine: a compiler library, a `.dialogue` asset holding the compiled program, a runner with injectable variables, commands, functions and markup, and a presenter-based UI. Options, saving, localisation and editor import are not built.
> **Code:** `CasaEngine/Framework/Dialogue/` (`YarnDialogueRunner`, `DialogueAsset`, `DialogueService`, `DialogueScreen`), `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs`

Roadmap steps and proposals that are not in the code (Yarn options, modal input, save of variables, command dispatcher interface, `StartDialogue` cutscene action, localisation, editor tools) are in [yarn_spinner_integration-design-notes.md](yarn_spinner_integration-design-notes.md). The generic dialogue state (lines, choice lists) and the bitmap font path are described in [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md). Decisions: [ADR-0022](../decisions/0022-yarn-spinner-dialogue-integration.md), [ADR-0042](../decisions/0042-yarn-runner-extension-points.md), [ADR-0043](../decisions/0043-yarn-function-declarations-at-compile-time.md).

## Objectif

Yarn Spinner est le moteur narratif ; CasaEngine fournit la couche d'adaptation autour de lui (assets, présentation, UI) et ne réimplémente pas le langage. Le runtime de dialogue ne dépend pas de l'UI : le runner parle à un `IDialoguePresenter`, que `DialogueService` implémente et que `DialogueScreen` affiche.

```text
.yarn source -> YarnDialogueCompiler -> DialogueAsset (.dialogue) -> YarnDialogueRunner -> IDialoguePresenter (DialogueService) -> DialogueScreen
```

Packages : `YarnSpinner` (runtime, référencé par `CasaEngine.csproj`) et `YarnSpinner.Compiler` (référencé par `CasaEngine.Compiler.csproj`), tous deux en version 3.2.1 (`Directory.Packages.props`).

## Compilation

`CasaEngine.Compiler.Dialogue.YarnDialogueCompiler` :

- `CompileFile(fileName)` et `CompileString(source, fileName)`, chacun avec une surcharge prenant une `Yarn.Library` de **déclarations de fonctions** (voir plus bas).
- Résultat `YarnDialogueCompilationResult` : `ProgramBytes` (le `Yarn.Program` sérialisé en protobuf), `LineTexts` (table id de ligne vers texte brut), `Diagnostics` (`YarnDialogueCompilationDiagnostic` : fichier, ligne, caractère, sévérité, code, message), `ContainsErrors`, `Success`.
- Une exception du compilateur est rendue comme un diagnostic d'erreur unique et un programme vide, sans propagation.

Aucun code de l'éditeur (`CasaEngine.Editor`, `CasaEngine.EditorServices`) n'appelle ce compilateur : il n'y a pas d'import `.yarn` dans l'éditeur. Les appelants actuels sont les tests (`CasaEngine.Tests/Dialogue/YarnDialogueCompilerTests.cs`, fixture `Fixtures/greeting.yarn`). Le runtime ne compile jamais.

## Asset `.dialogue`

`DialogueAsset` (`ObjectBase`, version courante 1) : `StartNode` (défaut `"Start"`), `ProgramBytes`, `LineTexts`, `HasCompiledProgram` (programme non vide), `TryGetLineText(lineId, out text)`, `FromCompiledProgram(name, startNode, programBytes, lineTexts)`. Extension `.dialogue` (`Constants.FileNameExtensions.Dialogue`), chargé par `DialogueAssetLoader` (enregistré dans `AssetLoaderRegistry`).

JSON (`DialogueAssetJsonSerializer`) : `id`, `name`, `type` (`DialogueAsset`), `version`, `schema_version`, `start_node`, `program_base64` (chaîne vide si pas de programme) et `line_texts` (objet id de ligne vers texte). Une `version` supérieure à la version courante lève `InvalidOperationException` au chargement. Exemple d'usage : `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`, chargé par `UIOverlayDemo`.

## YarnDialogueRunner

`new YarnDialogueRunner(IDialoguePresenter)` (présentateur non nul).

| Membre | Rôle |
|---|---|
| `Start(DialogueAsset)` / `Start(asset, startNode)` | rend `false` sans rien changer si l'asset n'a pas de programme compilé ou si le nœud n'existe pas (un nom vide ou blanc devient `"Start"`) ; sinon arrête le dialogue en cours (présentateur fermé), crée un `Yarn.Dialogue`, se place sur le nœud et avance jusqu'à la première ligne |
| `Continue()` | avance d'une étape ; `false` si aucun dialogue actif |
| `Stop()` | arrête le dialogue et ferme le présentateur ; rend vrai s'il y avait quelque chose à arrêter |
| `IsRunning` | un `Yarn.Dialogue` est actif |
| `VariableStorage`, `LocaleCode`, `AddCommandHandler`, `RemoveCommandHandler`, `UnhandledCommand`, `RegisterFunction` | points d'extension, ci-dessous |

Chaque ligne Yarn est résolue dans `DialogueAsset.LineTexts` (à défaut, l'id de la ligne sert de texte), les substitutions `{0}` sont développées, puis le texte est analysé par `YarnLineTextParser` et envoyé à `IDialoguePresenter.ShowLine`. À la fin du dialogue, le présentateur est fermé.

L'état de `DialogueService` et le choix d'une réponse (`ShowChoices`, `SelectChoice`) existent côté présentateur, mais le runner Yarn ne les utilise pas : voir "Limites".

## Présentation

- `IDialoguePresenter` : `State`, `CurrentLine`, `IsOpen`, `Choices`, `HasChoices`, événements `PresentationChanged` et `ChoiceSelected`, méthodes `ShowLine`, `ShowChoices`, `SelectChoice`, `Close`.
- `DialogueService` (`CasaEngine/Framework/Dialogue/Runtime/`) implémente `IDialoguePresenter` : états `Closed`, `Open`, `AwaitingChoice` (`DialogueRuntimeState`), `TryOpen(text | line)`, événement `StateChanged`. C'est une classe simple, créée par l'appelant ; elle n'est attachée ni au `World` ni à un service global (`UIOverlayDemo` l'instancie).
- `DialogueLine` : `Text`, `Speaker`, `Attributes` (`DialogueMarkupAttribute` : nom, position, longueur, propriétés), `IsEmpty`.
- `DialogueScreen` (`XamlUIScreenBase`, XAML embarqué `DialogueScreen.xaml`) affiche la ligne et les choix ; un projet peut le remplacer par un `.uiscreen` nommé par `ProjectSettings.DialogueScreenAsset`. Détail dans [dialogue-choices-and-bitmap-fonts.md](dialogue-choices-and-bitmap-fonts.md).

## Points d'extension du runner Yarn

Ils suivent le modèle de l'intégration Unity de Yarn Spinner (`DialogueRunner.AddCommandHandler`, stockage de variables remplaçable), sans code propre à un jeu dans le moteur (ADR-0042, ADR-0043).

### Stockage de variables injectable

`YarnDialogueRunner.VariableStorage` (`Yarn.IVariableStorage`, `null` par défaut) est lié à chaque `Yarn.Dialogue` créé par `Start`. À `null`, un `Yarn.MemoryVariableStore` neuf est créé par `Start`. Un jeu qui l'affecte une fois garde ses variables Yarn d'un dialogue à l'autre, adossées à son propre état.

```csharp
var storage = new Yarn.MemoryVariableStore();
var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };
runner.Start(introAsset);
// ... plus tard, un autre dialogue lit les mêmes variables :
runner.Start(shopAsset);
```

Un `Start` refusé (nœud inconnu) ne touche ni le dialogue en cours ni le stockage partagé.

### Commandes (`<<command>>`)

`AddCommandHandler(string name, Action<IReadOnlyList<string>> handler)` et `RemoveCommandHandler(string name)` (rend vrai si un gestionnaire a été retiré). Le texte de la commande est découpé en jetons séparés par des espaces, les segments entre guillemets doubles formant un seul argument (guillemets retirés) ; le premier jeton est le nom, les autres les arguments. Un nom déjà enregistré lève `ArgumentException`. L'évènement `UnhandledCommand` (`UnhandledYarnCommandEventArgs`) se déclenche pour un nom sans gestionnaire ou un texte vide : un message `Debug.WriteLine` est émis une fois par nom, puis le dialogue reprend quand même. Le dialogue reprend automatiquement après un gestionnaire, sauf s'il a appelé `Stop()` ou démarré un autre dialogue. Une exception d'un gestionnaire arrête le runner (présentateur fermé) puis remonte.

```csharp
runner.AddCommandHandler("give_item", args => inventory.Give(args[0]));
```

### Fonctions (`{fonction(args)}`, `<<if fonction(args)>>`)

Deux temps : le jeu déclare la fonction au **compilateur** (nom et types, portés par la signature du délégué) pour que l'appel compile, puis enregistre l'**implémentation** sur le runner (`RegisterFunction(name, Delegate)`, appliquée à chaque `Yarn.Dialogue` créé ensuite ; un nom déjà enregistré lève `ArgumentException`).

```csharp
var declarations = new Yarn.Library();
declarations.RegisterFunction("hasItem", (Func<string, bool>)(_ => false)); // types seulement

var result = new YarnDialogueCompiler().CompileFile("quest.yarn", declarations);

runner.RegisterFunction("hasItem", (Func<string, bool>)(id => inventory.Has(id)));
```

Sans déclaration, un appel dans le texte d'une ligne (`{...}`) échoue à la compilation avec un diagnostic de Yarn Spinner (test `CompileString_UndeclaredFunctionInLineText_StillFailsToCompile`) ; l'ADR-0043 note que le même appel dans une condition (`<<if ...>>`) compile sans déclaration. Le moteur ne déclare aucune fonction lui-même.

### Markup et attributs

Chaque ligne est analysée par un `Yarn.Markup.LineParser` partagé (marqueurs `select`, `plural`, `ordinal` enregistrés avec `BuiltInMarkupReplacer`). L'attribut `character` (préfixe `Nom:`) devient `DialogueLine.Speaker` et disparaît du texte ; le reste du markup (`[b]...[/b]`, `[br/]`, ...) devient `DialogueLine.Attributes` (`DialogueMarkupAttribute` : nom, position, longueur, propriétés de type chaîne, entier, flottant ou booléen). Un markup invalide ne lève jamais : la ligne est livrée avec son texte brut, sans locuteur ni attributs. `YarnDialogueRunner.LocaleCode` (par défaut `"en"`) pilote les marqueurs `plural` et `ordinal`.

### Lire une ligne hors d'un dialogue

`DialogueAsset.TryGetLineText(string lineId, out string text)` puis `YarnLineTextParser` (même pipeline que le runner : `ExpandSubstitutions`, `Parse`) pour un texte de menu ou d'inventaire, sans dialogue en cours.

```csharp
if (asset.TryGetLineText("menu.title", out string raw))
{
    DialogueLine line = YarnLineTextParser.Parse(raw);
    // line.Text, line.Speaker, line.Attributes
}
```

## Limites

- **Options Yarn (`->`).** Le gestionnaire d'options du runner est vide : aucune option n'est présentée ni sélectionnée par le runner, même si `IDialoguePresenter.ShowChoices` / `SelectChoice` existent.
- Les commandes asynchrones, l'import `.yarn` dans l'éditeur, la localisation multi-langue, la sauvegarde des variables Yarn et une action de cutscene `StartDialogue` n'existent pas (`CutsceneActionTypes` n'a pas d'action de dialogue).
- Un dialogue ne bloque pas l'input gameplay et ne met pas le monde en pause : le moteur n'a pas de `PauseGameplay` ni d'état modal de dialogue ; c'est à l'appelant d'en tenir compte.
- > **Unverified:** le défaut connu du pluriel français intégré à Yarn Spinner 3.2.1, cité par le document d'origine : il concerne le paquet tiers, le dépôt ne permet pas de le vérifier.

## Démo et tests

- Démo : `UIOverlayDemo` (`CasaEngine.Demos/Demos/UIOverlayDemo.cs`) crée un `DialogueService`, un `YarnDialogueRunner` et un `DialogueScreen`, charge `Dialogues/greeting.dialogue` et ouvre ou continue le dialogue avec l'action `UIOverlay.Dialogue`.
- Tests : `CasaEngine.Tests/Dialogue/` (`YarnDialogueRunnerTests`, `YarnDialogueCompilerTests`, `YarnLineTextParserTests`, `DialogueAssetTests`, `DialogueAssetJsonSerializerTests`, `DialogueServiceTests`, `DialogueServiceChoiceTests`, `DialogueScreenLayoutTests`, `DialogueScreenReplacementTests`).
