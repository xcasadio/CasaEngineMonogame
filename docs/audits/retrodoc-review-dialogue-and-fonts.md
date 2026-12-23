# Revue du système S23 — Dialogue et polices bitmap

- Date : 2026-12-23
- Commit lu : `315a73eea`
- Objet : audit de revue du système S23, Dialogue et polices bitmap, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.43). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S23 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

**Lu en entier :**
- `CasaEngine/Framework/Dialogue/Runtime/` : `DialogueService.cs` (125 lignes), `DialogueLine.cs` (39), `DialogueMarkupAttribute.cs` (38), `DialogueRuntimeState.cs` (12), `DialogueStateChangedEventArgs.cs` (16), `DialogueChoiceSelectedEventArgs.cs` (19).
- `CasaEngine/Framework/Dialogue/Presentation/` : `IDialoguePresenter.cs` (47), `DialoguePresentationChangedEventArgs.cs` (18).
- `CasaEngine/Framework/Dialogue/Assets/DialogueAsset.cs` (63), `Serialization/DialogueAssetJsonSerializer.cs` (69), `UI/DialogueScreen.cs` (414).
- `CasaEngine/Framework/Dialogue/Yarn/` : `YarnDialogueRunner.cs` (230), `YarnLineTextParser.cs` (96), `YarnCommandLine.cs` (64), `UnhandledYarnCommandEventArgs.cs` (21).
- `CasaEngine/Framework/Assets/Fonts/BitmapFont.cs` (54), `BitmapFontDescriptor.cs` (106), `CasaEngine/Framework/Assets/Loaders/BitmapFontLoader.cs` (52), `DialogueAssetLoader.cs` (26).
- `CasaEngine.Compiler/Dialogue/` : `YarnDialogueCompiler.cs` (101), `YarnDialogueCompilationResult.cs` (17), `YarnDialogueCompilationDiagnostic.cs` (20).
- `CasaEngine.Demos/Content/Dialogues/greeting.dialogue`, `CasaEngine.Tests/Dialogue/Fixtures/greeting.yarn`.
- La fiche S23 de `docs/audits/retrodoc-audit-systems.md` (lignes 802-825).

**Lu en partie :**
- `CasaEngine.Demos/Demos/UIOverlayDemo.cs:100-262` (création et pilotage du dialogue).
- `CasaEngine/Framework/Assets/AssetContentManager.cs:318-328` (`ResolveAssetInfoNextTo`), `CasaEngine/Framework/Application/GameManager.cs:498-520` (`FindFontAsset`), `CasaEngine/Framework/UI/XamlUIScreenBase.cs:230-241` (`Dispose`), `CasaEngine/Core/Serialization/JsonHelper.cs:12-15, 34-37`.
- `CasaEngine.Editor/Controls/AssetPreviewPanel.cs:745-788` (aperçu de police bitmap), `CasaEngine.EditorServices/AssetPreview/AssetPreviewClassifier.cs:30-45`.
- `CasaEngine.Tests/Dialogue/DialogueServiceTests.cs:70-110`, recherches ciblées (`rg`) dans `YarnDialogueRunnerTests.cs`, `DialogueServiceChoiceTests.cs`, `DialogueAssetJsonSerializerTests.cs`, `YarnDialogueCompilerTests.cs`.
- ADR-0022 (en entier, 26 lignes), ADR-0042 (lignes 1-95). `yarn_spinner_integration.md` dans `docs/engine/` : recherche par mots-clés (lignes 3-8, 50-57, 118, 126).
- `docs/audits/retrodoc-review-assets.md` : D13, D14, D20, X4, et recherche « font », « police », « Dialogue ».

**Non lu :** `DialogueScreen.xaml` (seule la ligne 10 vue par `rg`) ; `UIFontRegistry.cs` (S24) ; le code des bibliothèques externes YarnSpinner 3.2.1 et FontStashSharp (`StaticSpriteFont.FromBMFont`).

## 1. Défauts de code

### D1 — Les options Yarn (`->`) bloquent le dialogue sans aucun signal
- Gravité : majeur (AGENTS.md §9.10, échouer tôt et ne rien laisser en silence)
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:169-171`
- Symbole : `YarnDialogueRunner.OnOptions`
- Preuve : `private void OnOptions(global::Yarn.OptionSet options) { }` ; `IDialoguePresenter.ShowChoices` existe (`IDialoguePresenter.cs:36`) mais n'est jamais appelé par le runner (`rg "ShowChoices\("` hors tests et hors `Dialogue/` : aucun résultat).
- Faits :
  - Un script qui contient des options ne présente rien, ne journalise rien, et laisse `IsRunning` à vrai.
  - La limite est documentée (`yarn_spinner_integration.md` dans `docs/engine/`, ligne 118 : « Le gestionnaire d'options du runner est vide ») et ADR-0042 la met hors périmètre (« Out of scope for this decision: Yarn options (`->`) »).
  - Le test double de présentateur lève sur `ShowChoices` (« Not used by YarnDialogueRunnerTests », `YarnDialogueRunnerTests.cs:627`).
- Hypothèses : un `Continue()` appelé ensuite (par exemple par `UIOverlayDemo.ContinueDialogue`) pendant que Yarn attend une option pourrait lever une exception de Yarn Spinner ; non vérifié (bibliothèque non lue).

### D2 — `DialogueService` n'est attaché ni au `World` ni au contexte de jeu, contrairement à ADR-0022
- Gravité : majeur (contraire à ADR-0022)
- Fichier : `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:5`, `CasaEngine.Demos/Demos/UIOverlayDemo.cs:120-123`
- Symbole : `DialogueService`
- Preuve : ADR-0022 : « `DialogueService` is attached to the `World` or the active game context, not a global game service » ; le code : `_dialogueService = new DialogueService();` dans la démo, seul appelant de production (`rg "DialogueService"` hors tests et `Dialogue/`).
- Faits :
  - La classe ne référence ni `World` ni `GameManager`. Aucun code ne ferme un dialogue quand le monde change.
  - Le document du moteur le dit (« elle n'est attachée ni au `World` ni à un service global », `yarn_spinner_integration.md`, ligne 55). ADR-0022 n'est pas mis à jour.
  - ADR-0022 annonce aussi que « V1 blocks gameplay input during dialogue » : aucun code du périmètre ne bloque l'input ; seul `DialogueScreen.IsModal => true` (ligne 131) existe.
- Hypothèses : l'effet de `IsModal` sur l'input de gameplay relève de S24, non vérifié.

### D3 — Erreurs de markup avalées : journal par `Debug.WriteLine`, absent en Release
- Gravité : majeur (AGENTS.md §9.10, « ne jamais avaler une exception en silence » ; ADR-0042 : « delivered raw, with a logged warning »)
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs:56-60`, `YarnDialogueRunner.cs:194-200`
- Symbole : `YarnLineTextParser.Parse`, `YarnDialogueRunner.OnCommand`
- Preuve : `catch (Exception exception) { System.Diagnostics.Debug.WriteLine($"YarnLineTextParser: failed to parse markup: {exception.Message}"); return new DialogueLine(rawText); }`.
- Faits :
  - `catch (Exception)` attrape tout, y compris une erreur de programmation, et ne garde que le message.
  - `Debug.WriteLine` n'existe pas dans une build Release ; le moteur a pourtant `Logs.WriteWarning` (utilisé par `DialogueScreen.cs:289`).
  - Même canal pour la commande sans handler (lignes 196-199), mais là l'événement `UnhandledCommand` est levé, donc l'appelant peut être prévenu.
  - Le message ne nomme ni la ligne Yarn (`line.ID`) ni l'asset.
- Hypothèses : aucune.

### D4 — Sauvegarde d'un asset de dialogue dans le runtime, sans appelant de production
- Gravité : majeur (AGENTS.md §9.9, « Sauvegarde et export des assets appartiennent à l'éditeur et à l'outillage »)
- Fichier : `CasaEngine/Framework/Dialogue/Serialization/DialogueAssetJsonSerializer.cs:9-29`
- Symbole : `DialogueAssetJsonSerializer.Save`
- Preuve : `public static void Save(DialogueAsset asset, JObject node)` dans le projet `CasaEngine` ; appelants : `DialogueAssetJsonSerializerTests.cs:23, 45, 81, 136` seulement (`rg "DialogueAssetJsonSerializer"`).
- Faits :
  - Les autres sérialiseurs d'écriture sont dans `CasaEngine.EditorServices` (`retrodoc-review-assets.md`, ligne 32, cite `CutsceneAssetJsonSerializer`, `MaterialAssetJsonSerializer`).
  - Il n'existe aucune chaîne `.yarn` vers `.dialogue` hors tests : `YarnDialogueCompiler` n'a d'appelant que les tests (`YarnDialogueCompilerTests.cs:58`, `YarnDialogueRunnerTests.cs:566`, `DialogueAssetJsonSerializerTests.cs:131`). Le seul `.dialogue` du dépôt (`greeting.dialogue`) a été ajouté par le commit `5ca6fc6ef` sans outil identifié.
- Hypothèses : aucune.

### D5 — Chargement d'un `.dialogue` : valeurs manquantes remplacées en silence, message de version faux, texte `null` qui casse plus tard
- Gravité : mineur (AGENTS.md §9.7, signaler les champs manquants ou invalides)
- Fichier : `CasaEngine/Framework/Dialogue/Serialization/DialogueAssetJsonSerializer.cs:36-55, 58-59`
- Symbole : `DialogueAssetJsonSerializer.Load`, `CanMigrate`
- Preuve :
  - `int version = node["version"]?.GetInt32() ?? DialogueAsset.CurrentVersion;` ; `if (!CanMigrate(version)) throw new InvalidOperationException($"Dialogue asset version {version} is newer than supported ...")` avec `CanMigrate => version > 0 && version <= CurrentVersion` ;
  - `asset.StartNode = node["start_node"]?.GetString() ?? "Start";` ; `if (node["line_texts"] is not JObject lineTextsNode) return;` ;
  - `asset.LineTexts[property.Name] = property.Value.GetString();` (`GetString` = `element.Value<string>()`, `JsonHelper.cs:14`).
- Faits :
  - Une version 0 ou négative est refusée avec le message « newer than supported ».
  - `version`, `start_node`, `program_base64` et `line_texts` absents sont acceptés sans avertissement ; un programme vide donne un `Start` qui rend `false` (D6). `schema_version`, écrit par `Save` (ligne 18), n'est jamais lu.
  - `FromCompiledProgram` protège un texte nul (`pair.Value ?? string.Empty`, `DialogueAsset.cs:53`) ; `Load` ne le fait pas.
  - Le contexte du fichier est bien donné par `DialogueAssetLoader` (« Cannot load dialogue asset '{fileName}' », `DialogueAssetLoader.cs:23`), qui rend ensuite `null` (motif déjà relevé : X4 de `retrodoc-review-assets.md`).
- Hypothèses : un `"line:x": null` donne un texte `null` ; `ResolveLineText` le passe à `ExpandSubstitutions`, qui lève `ArgumentNullException` (`YarnLineTextParser.cs:23`) pendant `Continue`, sans nommer la ligne. Le comportement de `Value<string>()` sur un `null` JSON n'a pas été vérifié dans Newtonsoft.

### D6 — `YarnDialogueRunner.Start` refuse sans dire pourquoi, et un programme corrompu lève sans contexte
- Gravité : mineur (AGENTS.md §9.10)
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:94-106`
- Symbole : `YarnDialogueRunner.Start(DialogueAsset, string)`
- Preuve : `if (!asset.HasCompiledProgram) return false;` ; `global::Yarn.Program program = global::Yarn.Program.Parser.ParseFrom(asset.ProgramBytes);` ; `if (program.Nodes == null || !program.Nodes.ContainsKey(nodeName)) return false;`.
- Faits :
  - Un asset sans programme et un nœud absent donnent le même `false`, sans journal ni nom d'asset ou de nœud. La démo ne fait rien dans ce cas (`UIOverlayDemo.cs:214-217`).
  - `ParseFrom` sur des octets invalides propage l'exception de protobuf, sans le nom de l'asset.
  - Le programme est décodé à chaque `Start` (pas sur un chemin chaud).
- Hypothèses : le type exact de l'exception protobuf n'a pas été vérifié.

### D7 — Une ligne sans texte affiche son identifiant, sans avertissement
- Gravité : mineur (AGENTS.md §9.7)
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:222-229`
- Symbole : `YarnDialogueRunner.ResolveLineText`
- Preuve : `if (_asset == null || !_asset.LineTexts.TryGetValue(line.ID, out string text)) { text = line.ID; }`.
- Faits : un `line_texts` incomplet montre `line:f9fb0874` au joueur, sans journal.
- Hypothèses : aucune.

### D8 — `StateChanged` manque la sortie de `AwaitingChoice` par `ShowLine`, et se lève sans transition par `ShowChoices`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:48-53, 65-71`
- Symbole : `DialogueService.ShowLine`, `ShowChoices`
- Preuve :
  - `ShowLine` dialogue ouvert : `State = DialogueRuntimeState.Open; ... RaisePresentationChanged(previousState);` sans `StateChanged` ;
  - `ShowChoices` : `StateChanged?.Invoke(...)` sans comparer `previousState` et `State`.
- Faits :
  - Passer de `AwaitingChoice` à `Open` par `ShowLine` change l'état sans `StateChanged`.
  - Un deuxième `ShowChoices` lève `StateChanged` de `AwaitingChoice` à `AwaitingChoice`.
  - Le test `StateChanged_RaisesOnlyForStateTransitions` (`DialogueServiceTests.cs:74`) ne couvre que `TryOpen` et `Close`. Aucun abonné de production à `StateChanged` (`rg "StateChanged +="`).
- Hypothèses : aucune.

### D9 — Libellés de choix non validés un par un
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Dialogue/Runtime/DialogueService.cs:56-69`, `DialogueScreen.cs:398`
- Symbole : `DialogueService.ShowChoices`, `DialogueScreen.RefreshChoices`
- Preuve : seuls `ThrowIfNull(labels)` et `labels.Count == 0` sont contrôlés ; `button.SetContent(labels[i])`.
- Faits : une liste vide lève `ArgumentException`, une liste `null` `ArgumentNullException` ; une entrée `null` passe et arrive à `SetContent`.
- Hypothèses : le comportement de `MGButton.SetContent(null)` (sous-module MGUI) n'a pas été lu.

### D10 — Le chargeur de police ne valide que le `face` et les lignes `page` ; le reste échoue dans FontStashSharp sans le nom du fichier
- Gravité : mineur (AGENTS.md §9.7, §9.10)
- Fichier : `CasaEngine/Framework/Assets/Fonts/BitmapFontDescriptor.cs:84-111`, `CasaEngine/Framework/Assets/Loaders/BitmapFontLoader.cs:194`
- Symbole : `BitmapFontDescriptor.Parse`, `BitmapFontLoader.LoadAsset`
- Preuve : `pages[pageId] = file;` ; `var font = StaticSpriteFont.FromBMFont(text, pageFile => new TextureWithOffset(pageTextures[pageFile]));`.
- Faits :
  - Validé, avec le nom du fichier : `face` absent, aucune page, ligne `page` mal formée (`Bitmap font '{fileName}': ...`, lignes 97, 106, 111) ; page absente du catalogue (`BitmapFontLoader.cs:186-187`). Les prises sont rendues en cas d'échec (lignes 197-204).
  - Non validé : un `id` de page en double (écrasé en silence), un `id` négatif ou des trous dans la numérotation, les lignes `common` et `char` (glyphes manquants, coordonnées hors de la page, valeurs hors bornes). Ces cas sont laissés à `FromBMFont`, dont l'exception sort sans le nom du `.fnt`.
  - Si FontStashSharp demande un nom de page que `ReadValue` a lu autrement, l'indexeur `pageTextures[pageFile]` lève une `KeyNotFoundException` sans contexte. L'aperçu de l'éditeur attend justement ce type (`AssetPreviewPanel.cs:759`).
- Hypothèses : ce que `FromBMFont` contrôle n'a pas été lu (bibliothèque externe).
- Déjà consignés ailleurs, non réécrits : `Acquire<T>` sans contexte sur un type faux (D13), instance remplacée jamais libérée (D14) et index par nom de fichier qui écrase les doublons, utilisé pour les pages d'une police (D20), tous dans `retrodoc-review-assets.md`. Aucun défaut sur l'enregistrement des polices (`UIFontRegistry`) n'y figure : `rg "UIFontRegistry|AddStaticFont"` dans `docs/audits/retrodoc-review-*.md` sans résultat ; le registre relève de S24.

### D11 — `YarnDialogueCompiler.CompileString` convertit toute exception en diagnostic
- Gravité : mineur (AGENTS.md §9.10)
- Fichier : `CasaEngine.Compiler/Dialogue/YarnDialogueCompiler.cs:59-69`
- Symbole : `YarnDialogueCompiler.CompileString`
- Preuve : `catch (Exception exception) { return new YarnDialogueCompilationResult(..., new(fileName, 0, 0, "Error", string.Empty, exception.Message) ...`.
- Faits : le type et la pile sont perdus ; une erreur interne du compilateur ou de programmation ressemble à une erreur de script en ligne 0. Point E6 de la fiche confirmé.
- Hypothèses : aucune.

### D12 — Analyseur de markup statique partagé au lieu d'un par runner
- Gravité : mineur (écart à la lettre d'ADR-0042, sans effet observé)
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnLineTextParser.cs:15`
- Symbole : `YarnLineTextParser.LineParser`
- Preuve : `private static readonly global::Yarn.Markup.LineParser LineParser = CreateMarkupParser();` ; ADR-0042 : « one `Yarn.Markup.LineParser` per runner, created once ».
- Faits : tous les runners et l'usage hors dialogue partagent une instance.
- Hypothèses : la sûreté de `LineParser.ParseString` en accès concurrent n'est pas vérifiée.

### D13 — Le nom du locuteur et le texte sont réinjectés dans le markup de MGUI
- Gravité : question
- Fichier : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:366`
- Symbole : `DialogueScreen.RefreshLine`
- Preuve : `string text = line.Speaker.Length == 0 ? line.Text : $"[b]{line.Speaker}[/b]\n{line.Text}";`.
- Faits : le markup Yarn est retiré avant (ADR-0042), mais un crochet échappé côté Yarn (`\[`) arrive littéral dans `Text` puis passe par le formatage de MGUI. ADR-0042 cite ce risque (« MGUI's own inline formatting could reinterpret it »).
- Hypothèses : l'interprétation exacte par `MGTextBlock.SetText` n'a pas été lue.

### D14 — Deux propriétaires peuvent fermer la boîte : `YarnDialogueRunner.Stop` ferme le présentateur même ouvert par un autre
- Gravité : question
- Fichier : `CasaEngine/Framework/Dialogue/Yarn/YarnDialogueRunner.cs:130-138`, `CasaEngine.Demos/Demos/UIOverlayDemo.cs:239-247`
- Symbole : `YarnDialogueRunner.Stop`
- Preuve : `bool wasRunning = _dialogue != null || _presenter.IsOpen; ... _presenter.Close();` ; la démo appelle `_dialogueRunner?.Stop(); _dialogueService?.Close();`.
- Faits : l'état de la boîte est dans `DialogueService`, l'état Yarn dans le runner ; `Start` appelle aussi `Stop()` (ligne 111), donc ferme une ligne posée par `TryOpen`. `UIOverlayDemo.Clean` met le runner à `null` sans `Stop` (lignes 165-171).
- Hypothèses : qui doit posséder l'état d'un dialogue en cours n'est fixé par aucune ADR lue ; à trancher par l'auteur.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherche `rg -i "psx|playstation|alundra|decompil"` dans le périmètre : aucun résultat. ADR-0042 nomme le portage d'Alundra comme consommateur (« Consumer: the Alundra port (E15...) »), mais les points d'extension qu'il ajoute (stockage de variables, commandes, fonctions, markup) sont génériques et n'imitent pas le matériel.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Rien dans le périmètre n'avance par frame ni par `Update` : il n'y a ni affichage progressif du texte, ni attente, ni fondu (`rg -i "typewriter|reveal|CharactersPerSecond"` sans résultat ; `DialogueScreen` ne surcharge aucun `Update`). Le dialogue avance seulement sur appel de `Continue` ou `SelectChoice`.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Deux classes d'arguments d'événement identiques
- Fichiers et symboles : A = `DialogueStateChangedEventArgs` (`Runtime/`), B = `DialoguePresentationChangedEventArgs` (`Presentation/`).
- Preuve : `DialogueStateChangedEventArgs.cs:5-16` et `DialoguePresentationChangedEventArgs.cs:7-18` : même constructeur `(previousState, currentState, currentLine)`, même `ThrowIfNull(currentLine)`, mêmes trois propriétés.
- Ce qu'ils font en commun : tout.
- Qui appelle A : `DialogueService.ShowChoices`, `SelectChoice`, `ChangeState` ; abonnés : tests seulement. Qui appelle B : `DialogueService.RaisePresentationChanged` ; abonné : `DialogueScreen.Show` (ligne 304).
- Systèmes qui en dépendent : S23, S24 (écran).
- Piste : un seul type d'arguments, ou un `StateChanged` réservé aux vraies transitions (voir D8).

### 3.2 Candidats

### C1 — `TryOpen` et `ShowLine` ouvrent tous deux la boîte
- Fichiers et symboles : A = `DialogueService.TryOpen(DialogueLine)`, B = `DialogueService.ShowLine`.
- Preuve : `DialogueService.cs:25-36` et `38-46` : boîte fermée, les deux font `ChangeState(DialogueRuntimeState.Open, line)`. A refuse si ouverte, B remplace la ligne.
- Ce qu'ils font en commun : ouvrir avec une ligne.
- Qui appelle A : tests seulement (`rg "TryOpen\("` hors tests : aucun appel de `DialogueService.TryOpen`). Qui appelle B : `YarnDialogueRunner.OnLine`.
- Systèmes qui en dépendent : S23.
- Piste : à trancher par l'auteur ; la sémantique diffère quand la boîte est ouverte.

## 4. Réponses aux points de la fiche S23

1. Périmètre (15 fichiers de `Dialogue/`, 2 de `Fonts/`, `BitmapFontLoader.cs`, `YarnDialogueCompiler.cs`) : confirmé et lu en entier. Le compilateur a deux fichiers voisins (`YarnDialogueCompilationResult.cs`, `YarnDialogueCompilationDiagnostic.cs`), lus aussi.
2. `DialogueService` « tient l'état de la boîte (fermée, ouverte, en attente de choix) » : confirmé (`DialogueRuntimeState`). `ShowChoices` lève `ArgumentException` sur une liste vide : confirmé (ligne 62) ; entrées `null` non validées (D9). Ligne `null` : `ArgumentNullException` (lignes 27, 40).
3. `YarnDialogueRunner` : handlers, `UnhandledCommand`, `VariableStorage`, `LocaleCode = "en"` confirmés. Nœud absent : `false` sans message (D6). Options : non branchées (D1).
4. `IDialoguePresenter`, `DialogueAsset`, `DialogueAssetJsonSerializer`, `YarnLineTextParser`, `DialogueMarkupAttribute` : lus ; défauts D3, D4, D5, D12.
5. `YarnDialogueCompiler` : `CompileFile` et `CompileString` confirmés ; `EncodeProgram` = `program.ToByteArray()` (protobuf, ligne 84) ; table de lignes = `StringTable` (lignes 72-81). Appelant de production : aucun (`rg`), tests seulement (D4).
6. `BitmapFont`, `BitmapFontDescriptor` : lus ; validation décrite en D10.
7. « Outil d'éditeur associé : rien » : à nuancer. L'éditeur a un aperçu de police bitmap (`AssetPreviewPanel.BuildBitmapFontPreview`, `TryCreateSampleText`, lignes 691, 747-776), qui appelle `new BitmapFontLoader().LoadAsset` hors du cache et libère la police et sa famille (lignes 780-788). `.dialogue` est reconnu comme format du moteur par `AssetPreviewClassifier` (ligne 41). Aucun outil d'import `.yarn` ni d'édition de dialogue.
8. Démos et tests : `UIOverlayDemo` confirmé, seul appelant de production de `DialogueService`, `YarnDialogueRunner` et `DialogueScreen` (`rg`). `CasaEngine.Tests/Dialogue/` : 9 fichiers de tests et un dossier `Fixtures`. `PixelUiSample` et `TimedScreenSample` : non relus.
9. Fonctionnalité partielle : aucun marqueur (`rg` confirmé). Point E6 sur `CompileString` : confirmé, D11. Ajout : options Yarn absentes (D1), aucune chaîne d'import (D4).
10. Mentions PSX : aucune dans le code ; ADR-0042 nomme Alundra comme consommateur, sans imitation (partie 2).
11. Soupçons PSX et usages de frames : cherchés, aucun (partie 2.2).
12. Doublons candidats « aucun » : à nuancer, X1 et C1.
13. Intégration Yarn : dépendance externe, paquets NuGet `YarnSpinner` 3.2.1 (runtime, `CasaEngine.csproj:29`) et `YarnSpinner.Compiler` 3.2.1 (`CasaEngine.Compiler.csproj:9`, `Directory.Packages.props:28-29`). Branché et appelé : runner, analyseur de lignes, commandes (démo et tests). Non branché : options, compilation hors tests. Le statut `Partial` de `yarn_spinner_integration.md` est cohérent.
14. Temps : rien n'avance par frame (partie 2.2).
15. Chemins chauds : aucune allocation par frame. `DialogueScreen` alloue (chaîne interpolée, boutons et lambdas capturantes, lignes 366, 393-401) seulement à chaque changement de présentation, par événement. `YarnLineTextParser.BuildAttributes` et `OnCommand` allouent par ligne ou par commande, pas par frame.
16. Monde qui change pendant un dialogue : rien ne réagit (D2) ; la fermeture dépend de l'appelant.
17. Frontière runtime et éditeur : runtime = `CasaEngine/Framework/Dialogue/`, `Assets/Fonts/`, `BitmapFontLoader`, `DialogueAssetLoader` ; outillage = `CasaEngine.Compiler/Dialogue/` (projet de `CasaEngine.Editor.MonoGame.sln`, référencé par `CasaEngine.DotNetCompiler` et `CasaEngine.Tests`) ; éditeur = l'aperçu de police. Écart : `DialogueAssetJsonSerializer.Save` est dans le runtime (D4).

## 5. Rattachements (P21)

- `CasaEngine/Framework/Assets/Loaders/DialogueAssetLoader.cs` n'est pas nommé par la fiche S23 mais charge `DialogueAsset` (ligne 17) : il irait mieux dans S23, ou reste dans S01 où X4 de `retrodoc-review-assets.md` le cite déjà.
- `UIFontRegistry` (S24) acquiert les `BitmapFont` (`UIFontRegistry.cs:53`) : le lien police bitmap / UI est partagé entre S23 et S24 ; rien à déplacer.

## 6. Limites de lecture

- Bibliothèques externes non lues : YarnSpinner 3.2.1 (comportement de `Continue` en attente d'option, de `ParseFrom` sur des octets invalides, sûreté de `LineParser`) et FontStashSharp (`StaticSpriteFont.FromBMFont`, contrôles des glyphes).
- `DialogueScreen.xaml`, `UIFontRegistry.cs`, `PixelUiSample` et `TimedScreenSample` non lus ; le sous-module MGUI (`SetContent`, `SetText`) non lu.
- Les appelants ont été cherchés par `rg` sur `*.cs` (hors `CasaEngine.Tests/`), pas par Serena ni CodeGraph.
- Aucun build ni test lancé.

## 7. Décompte

- D : 14 (bloquants 0, majeurs 4, mineurs 8, questions 2)
- P : 0
- H : 0
- X : 1
- C : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D15 à D16) : 2 (2 mineurs)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.44), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `724ba94b7`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.
- Correction de citation, relevée pendant la vérification des documents et contrôlée par le coordinateur : dans D10, les numéros de ligne cités dépassent la longueur des fichiers à `724ba94b7` (`BitmapFontLoader.cs` a 52 lignes, `BitmapFontDescriptor.cs` en a 106). Il faut lire `BitmapFontLoader.cs:34` au lieu de `:194` (appel de `FromBMFont` et indexeur `pageTextures[pageFile]`), `BitmapFontLoader.cs:25-27` au lieu de `:186-187` (page absente du catalogue), `BitmapFontLoader.cs:37-45` au lieu des lignes 197-204 (prises rendues en cas d'échec), et `BitmapFontDescriptor.cs:23-61` au lieu de `:84-111`, avec les messages aux lignes 43, 52 et 57 au lieu de 97, 106 et 111. Le fait décrit par D10 ne change pas.
- Correction de l'audit, D4 : le fait « Les autres sérialiseurs d'écriture sont dans `CasaEngine.EditorServices` » est faux pour les deux exemples cités. `CutsceneAssetJsonSerializer.Save` est dans le runtime (`CasaEngine/Framework/Cutscenes/Serialization/CutsceneAssetJsonSerializer.cs:11`), `MaterialAssetJsonSerializer.Save` aussi (`CasaEngine/Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs:8`). Ces méthodes remplissent un `JObject` ; l'écriture du fichier se fait dans `CasaEngine.EditorServices`. `DialogueAssetJsonSerializer.Save` suit donc le même placement que ces deux sérialiseurs ; le reste de D4 (aucun appelant de production) est inchangé. Relevé par le `doc-verifier` de la tâche 4.63, relu par le coordinateur à `ccaa3ad81`.

### D15 — Libérer une police retire du moteur de texte la famille d'une autre police encore tenue
- Gravité : mineur (cas de deux `.fnt` de même `face` ; AGENTS.md §9.10, rien de signalé)
- Fichier : `CasaEngine/Framework/UI/UIFontRegistry.cs:129-137`
- Symbole : `UIFontRegistry.OnFontDisposed`
- Preuve : `_textEngines[i].RemoveStaticFont(font.Family, CustomFontStyles.Normal);` ; la suppression se fait par clé, sans comparer l'instance : `_staticFonts.Remove((family, style))` (`MGUI/MGUI.FontStashSharp/FontStashSharpTextEngine.cs:296`) ; `AddStaticFont` écrase la clé (ligne 277).
- Faits : la classe documente que deux polices de même famille se remplacent (`UIFontRegistry.cs:21`). Si A et B ont le même `face` et que B est tenue, la libération de A par le gestionnaire retire la famille, donc B, de chaque moteur de texte, sans message. Les textes retombent sur la police par défaut.
- Hypothèses : le cas exige deux `.fnt` de même `face` dans un projet ; non observé.

### D16 — `DialogueScreen(IDialoguePresenter)` affiche un bouton Close qui ne fait rien
- Gravité : mineur (aucun appelant dans le dépôt ; action visible sans effet)
- Fichier : `CasaEngine/Framework/Dialogue/UI/DialogueScreen.cs:70-73`, `:68`, `:153`, `:175`
- Symbole : `DialogueScreen..ctor(IDialoguePresenter)`
- Preuve : `: this(presenter, static () => { })` ; `ShowCloseButton { get; init; } = true;` ; le bouton et `WindowClosed` n'appellent que `_requestClose()`.
- Faits : la boîte construite ainsi montre « Close » (`DialogueScreen.xaml:30-32`). Le clic n'appelle ni `presenter.Close()` ni rien d'autre, et le dialogue reste ouvert. `rg "new DialogueScreen\("` : aucun appel du constructeur à un argument.
- Hypothèses : ce que fait MGUI de la fenêtre sur `WindowClosed` n'a pas été lu.
