# Revue du système S04 — entrées

- Date : 2026-12-23
- Commit lu : `59d98ffc9`
- Objet : audit de revue du système S04, entrées, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.7). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S04 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `1fe3538d0` (`git rev-parse --short HEAD`).

**Lu en entier :**
- `CasaEngine/Engine/Input/` : `AnalogAxis.cs` (12 lignes), `Axis.cs` (171), `AxisManager.cs` (63), `ButtonBehaviors.cs` (6), `ButtonState.cs` (7), `CommandButton.cs` (14), `GamePad.cs` (114), `GamePadManager.cs` (70), `InputDevices.cs` (9), `KeyButton.cs` (69), `KeyboardManager.cs` (158), `MouseButtons.cs` (9), `MouseManager.cs` (84).
- `CasaEngine/Engine/Input/Providers/` : `GamePadStateProvider.cs` (11), `IGamePadStateProvider.cs` (8), `IKeyboardStateProvider.cs` (7), `IMouseStateProvider.cs` (7), `KeyboardStateProvider.cs` (10), `MouseStateProvider.cs` (10).
- `CasaEngine/Engine/Input/Sequences/ButtonMapper.cs` (9).
- `CasaEngine/Framework/Input/` : `ButtonConfiguration.cs` (44), `ButtonsMapping.cs` (55), `FrameCachedWindowInputSource.cs` (74), `IWindowFileDropSource.cs` (7), `IWindowInputSource.cs` (18), `IWindowTextInputSource.cs` (7), `InputComponent.cs` (127), `InputConfigurations.cs` (109), `InputMapping.cs` (78), `InputMappingManager.cs` (100), `InputRouter.cs` (553), `InputRoutingState.cs` (37), `KeyboardLayout.cs` (125), `MonoGameWindowInputSource.cs` (412), `PlayerInput.cs` (184), `ProjectedMouseInputSource.cs` (52), `ViewInputContext.cs` (31), `Win32WindowInputSource.cs` (199).
- `docs/engine/player-input.md` (79), lu comme source.
- ADR-0096 (`docs/decisions/0096-keyboard-bindings-are-key-positions.md`) et ADR-0027 (`docs/decisions/0027-possession-and-per-player-input.md`, lignes 1-24).
- `CasaEngine/Framework/Cutscenes/CutsceneInputWatch.cs` (76), comme consommateur.

**Lu en partie :**
- `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs:140-192` (`SaveButtonsMapping`, `SaveInputMapping`, `SaveKeyButton`).
- `CasaEngine/Core/Serialization/JsonHelper.cs:1-52, 182-190` (`GetString`, `GetEnum`, `GetSingle`, `GetBoolean`, `GetElements`).
- `CasaEngine/Framework/Application/CasaEngineGame.cs:500-520` (câblage du routeur et de la source de repli).
- `CasaEngine.Demos/DemoInput.cs:1-110`, `CasaEngine.Demos/Demos/PlayerInputDemo.cs:175-195`, `Projects/CasaEngine.RPGDemo/Scripts/ScriptSign.cs:15-80`.
- `CasaEngine.Editor/Controls/WorldViewportPanel.cs:2105-2148` (enregistrement de l'entrée de la vue, capture).
- `GizmoTool/Gizmo.cs:770-800`.
- `docs/editor/editor-input-routing-architecture.md:95-120`.
- `CasaEngine/Framework/UI/UINavigationInput.cs` : recherche par mots-clés (`Repeat`, `KeyOnLayout`) seulement.
- `CasaEngine.Tests/Input/` : liste des 10 fichiers ; `PlayerInputTests.cs` et `InputRouterTests.cs` par mots-clés seulement.

## 1. Défauts de code

### D1 — Le delta de molette d'une vue compte le défilement fait pendant qu'elle ne recevait pas l'entrée
- Gravité : bloquant (résultat faux)
- Fichier : `CasaEngine/Framework/Input/InputRouter.cs:214-245`
- Symbole : `InputRouter.CreateInputContext`
- Preuve :
  - `: _previousMouseStatesByView.TryGetValue(viewId, out var previousState) ? previousState : mouseState;` (lignes 216-218) ;
  - `mouseState.ScrollWheelValue - previousMouseState.ScrollWheelValue,` (ligne 234) ;
  - `_previousMouseStatesByView[viewId] = mouseState;` (ligne 244), écrit seulement quand la vue est la cible du frame (`TryDispatchContext`, lignes 192-200).
- Faits :
  - L'état précédent d'une vue n'est mis à jour que les frames où elle est la cible. Il n'est retiré que par `UnregisterViewInput` (ligne 107).
  - `ScrollWheelValue` est une valeur cumulée de la fenêtre. L'éditeur enregistre la même source pour sa vue (`WorldViewportPanel.cs:2109`, `RegisterViewInput(_renderView.Id, _windowInputSource)`).
  - Quand la vue redevient cible, `VerticalWheelDelta` (et `HorizontalWheelDelta`, ligne 235) vaut tout le défilement fait depuis le dernier frame où elle l'était, y compris ailleurs.
  - Consommateurs du delta : `EditorViewportCameraController.cs` et `EditorViewport2dCameraController.cs` (`rg VerticalWheelDelta`).
- Hypothèses : en défilant une liste de l'éditeur puis en revenant sur le viewport, la caméra fait un saut de zoom au premier frame. Non vérifié en exécution.

### D2 — `PlayerInput.GetButtonState` n'est pas propre au joueur
- Gravité : majeur (contraire à ADR-0027:15, « a per-player input entry point »)
- Fichier : `CasaEngine/Framework/Input/PlayerInput.cs:175-183`, `CasaEngine/Framework/Input/InputMappingManager.cs:53-61`, `CasaEngine/Framework/Input/InputMapping.cs:13, 33-34`
- Symbole : `PlayerInput.GetButtonState`, `InputMappingManager.GetButtonState`
- Preuve :
  - `return _inputMappingManager.GetButtonState(name);` (`PlayerInput.cs:182`), sans `PlayerIndex` ;
  - le gamepad lu par un mapping est le sien : `gamePadManager.GetGamePad(GamePadNumber)` (`InputMapping.cs:33`), `public PlayerIndex GamePadNumber { get; set; }` (ligne 13).
- Faits :
  - Le `InputMappingManager` est celui de l'`InputComponent`, partagé par tous les joueurs (`PlayerInput.cs:34`).
  - Deux façades de deux joueurs renvoient le même état pour un même nom. Le gamepad lu est celui du mapping, pas celui du joueur.
  - Le garde « gamepad connecté » (`IsGamePadConnected`, ligne 177) teste pourtant le gamepad du joueur (`_gamePadManager.IsGamePadConnected(PlayerIndex)`, ligne 167).
  - ADR-0027:22 laisse ouvert l'« appairage des devices ». `docs/engine/player-input.md` ne cite pas cette limite.
- Hypothèses : aucune.

### D3 — `GetButtonState` lit le clavier alors que l'UI l'a capturé, dès qu'un gamepad est connecté
- Gravité : majeur (contraire à ADR-0027:15 : « returning "nothing" when the UI captures the keyboard »)
- Fichier : `CasaEngine/Framework/Input/PlayerInput.cs:177`
- Symbole : `PlayerInput.GetButtonState`
- Preuve : `if (!IsInputEnabled || !IsKeyboardAvailable && !IsGamePadConnected)` ; le commentaire de classe (lignes 14-17) le décrit comme « V1 limitation ».
- Faits :
  - Avec un gamepad connecté, l'état rendu inclut le côté clavier du mapping (`InputMapping.cs:33-34`, `KeyButton || AlternativeKeyButton`), même pendant la capture.
  - La limite est documentée (`docs/engine/player-input.md:72`), mais elle contredit l'ADR.
- Hypothèses : aucune.

### D4 — `GetButtonState` alloue un objet à chaque appel et parcourt trois fois la liste
- Gravité : majeur (AGENTS.md §9.3)
- Fichier : `CasaEngine/Framework/Input/InputMappingManager.cs:53-100`, `CasaEngine/Engine/Input/ButtonState.cs:3`, `CasaEngine/Framework/Input/PlayerInput.cs:179`
- Symbole : `InputMappingManager.GetButtonState`, `PlayerInput.GetButtonState`, `Engine.Input.ButtonState`
- Preuve :
  - `public class ButtonState` (`ButtonState.cs:3`) ;
  - `return new Engine.Input.ButtonState { IsKeyPressed = IsPressed(name), IsKeyJustPressed = IsJustPressed(name), Value = GetValue(name) };` (`InputMappingManager.cs:55-60`) ;
  - `return new Engine.Input.ButtonState();` (`PlayerInput.cs:179`).
- Faits :
  - Chaque lecture d'une action par la façade alloue sur le tas, et `IsPressed`, `IsJustPressed` et `GetValue` refont chacun la même recherche linéaire par nom.
  - La démo le relève elle-même : « returns a new object at each call … avoided here » (`PlayerInputDemo.cs:184-185`).
  - Appelant relevé : `ScriptSign.OnHit` (`ScriptSign.cs:51-52`).
- Hypothèses : un appel par frame dans un script de gameplay alloue à chaque frame.

### D5 — Le chargement d'un `.buttonsMapping` ne valide pas les champs
- Gravité : majeur (AGENTS.md §9.7, « signaler les champs manquants ou invalides avec du contexte »)
- Fichier : `CasaEngine/Framework/Input/InputMapping.cs:62-77`, `CasaEngine/Engine/Input/KeyButton.cs:62-68`
- Symbole : `InputMapping.Load`, `KeyButton.Load`
- Preuve :
  - `GamePadNumber = element["game_pad_number"].GetEnum<PlayerIndex>();` (`InputMapping.cs:66`) ;
  - `KeyButton.Load((JObject)element["key_button"]);` (ligne 73) ;
  - `Key = element["key"].GetEnum<Keys>();` (`KeyButton.cs:64`) ;
  - `GetEnum` fait `Enum.Parse<T>(element.GetString(), true)` (`JsonHelper.cs:187-190`), et `GetString` fait `element.Value<string>()` sans contrôle (`JsonHelper.cs:12-15`).
- Faits :
  - Une clé absente donne un `null` passé à `GetString` ou à `KeyButton.Load`. Une valeur inconnue donne l'exception de `Enum.Parse`. Aucun des deux messages ne nomme le fichier, le mapping ou la clé.
  - À l'inverse, `ButtonsMapping.ReadOptionalMilliseconds` valide son champ et nomme la clé (`ButtonsMapping.cs:47-50`).
  - Même famille que le D6 de `retrodoc-review-sprites.md` (clé absente d'un `.sprite`), mais sur un autre format.
- Hypothèses : l'exception exacte levée par Newtonsoft sur un jeton `null` n'est pas vérifiée dans ses sources.

### D6 — `Axis` et `AxisManager` sont inatteignables, mais mis à jour à chaque frame
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Input/InputComponent.cs:16, 103`, `CasaEngine/Engine/Input/AxisManager.cs`, `CasaEngine/Engine/Input/Axis.cs`
- Symbole : `InputComponent._axisManager`, `AxisManager`, `Axis`
- Preuve : `private readonly AxisManager _axisManager = new();` (ligne 16), `_axisManager.Update(KeyboardManager, MouseManager, GamePadManager, elapsedTime);` (ligne 103).
- Faits :
  - Le champ est privé, sans accesseur. `rg "AxisManager|_axisManager|AddAxis"` ne trouve que ces deux fichiers. Aucun `Axis` ne peut donc être ajouté.
  - `rg "new Axis\b"` ne trouve aucune instanciation. Les appels `Axis(...)` de `WalkMeshSampleScript.cs` et `ViewportCameraNavigation.cs` sont d'autres méthodes.
  - ADR-0096:11 cite pourtant « `KeyButton` of a button or an axis ».
- Hypothèses : aucune.

### D7 — Configuration de boutons héritée : sans appelant, avec un `Update` et un `Load` vides
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Input/ButtonConfiguration.cs:36-44`, `CasaEngine/Framework/Input/InputConfigurations.cs:13-76, 106-109`
- Symbole : `ButtonConfiguration.Update`, `InputConfigurations.Load`, constructeur de `InputConfigurations`
- Preuve :
  - corps de `ButtonConfiguration.Update` : un `foreach` qui ne contient que des lignes commentées (`//_keysState[i].Time = elapsedTime;`, lignes 38-43) ;
  - `public void Load(JObject element) { }` (`InputConfigurations.cs:106-109`).
- Faits :
  - `rg InputConfigurations` et `rg "ButtonConfiguration\b"` ne trouvent que ces deux fichiers. `ButtonMapper` et `CommandButton` ne servent qu'à eux.
  - La table par défaut donne la même touche et les mêmes boutons à `Forward` et `Right`, puis à `Backward` et `Left` (lignes 18-45).
  - C'est une fonctionnalité partielle (la fiche n'en relevait aucune).
- Hypothèses : aucune.

### D8 — `KeyboardManager.KeyToString` rend des caractères faux, sur un chemin sans appelant
- Gravité : mineur
- Fichier : `CasaEngine/Engine/Input/KeyboardManager.cs:130-132`
- Symbole : `KeyboardManager.KeyToString`
- Preuve : `Keys.OemQuotes => shift ? "\"" : "\\",`, `Keys.OemComma => shift ? "<" : ".",`, `Keys.OemPeriod => shift ? ">" : ",",`.
- Faits :
  - Sans Shift, l'apostrophe donne une barre oblique inverse, et la virgule et le point sont échangés.
  - `rg "KeyToString|IsSpecialKey"` ne trouve aucun appelant hors de ce fichier. `IsSpecialKey` est mort lui aussi.
  - `key.ToString().ToLower()` (ligne 108) alloue, mais seulement sur ce chemin mort.
- Hypothèses : aucune.

### D9 — `Win32WindowInputSource` alloue à chaque lecture, ne retire jamais son hook et n'a pas d'instance
- Gravité : mineur (le §9.3 serait en jeu si la classe était utilisée)
- Fichier : `CasaEngine/Framework/Input/Win32WindowInputSource.cs:129-147, 149-175, 100-127`
- Symbole : `Win32WindowInputSource.GetKeyboardState`, `EnsureMessageHookInstalled`, `GetWindowMouseState`
- Preuve :
  - `var pressedKeys = new List<Keys>();` puis `return new KeyboardState(pressedKeys.ToArray());` (lignes 137, 146) ;
  - `SetWindowsHookEx(WH_GETMESSAGE, ...)` (ligne 170), et `UnhookWindowsHookEx` n'est appelé que pour changer de fenêtre (ligne 159). La classe n'est pas `IDisposable`.
  - `var fallbackState = Mouse.GetState();` est lu à chaque appel (ligne 102), même quand il n'est pas rendu.
- Faits :
  - `rg Win32WindowInputSource` sur tout le dépôt ne trouve que ce fichier et des documents (`editor-input-routing-architecture.md:115`, `demos-camera-help-keyboard-tasks.md:25, 122`).
  - Le clavier n'est lu que si la fenêtre est au premier plan (ligne 132), mais les boutons de la souris sont lus sans ce contrôle (lignes 111-115).
- Hypothèses : `GetAsyncKeyState` lit les boutons physiques, sans tenir compte de l'inversion des boutons (souris de gaucher). Ce n'est pas vérifié dans la documentation de Windows pendant cette session.

### D10 — Les deltas de la souris et les « just pressed » sautent quand le routage change de source
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Input/InputComponent.cs:79-84`, `CasaEngine/Engine/Input/MouseManager.cs:71-83`, `CasaEngine/Engine/Input/KeyboardManager.cs:153-157`
- Symbole : `InputComponent.Update`, `MouseManager.Update`
- Preuve :
  - `keyboardState = new KeyboardState(); mouseState = new MouseState();` quand rien n'est routé mais qu'une source est enregistrée (lignes 82-83) ;
  - `_deltaX = _currentState.X - _positionX;` (`MouseManager.cs:76`).
- Faits :
  - Les managers comparent l'état du frame à celui du frame d'avant, quelle que soit la vue d'où il vient. La position est locale à la vue cible (`InputRouter.CreateLocalMouseState`, lignes 262-278).
  - Un frame sans cible (état vide, position 0,0), puis un frame routé, donnent un `DeltaX` et un `DeltaY` égaux à toute la position, et un « just pressed » pour chaque touche déjà tenue. Un passage d'une vue à une autre change aussi de repère.
  - Au premier `Update`, `_positionX` vaut 0 : le premier delta est la position entière.
  - `DeltaX`, `DeltaY` et `WheelDelta` alimentent les mappings analogiques souris (`InputMapping.cs:40-42`).
- Hypothèses : aucune.

### D11 — Une vue modale ou capturée sans source enregistrée coupe toute l'entrée, même avec une source de repli
- Gravité : question
- Fichier : `CasaEngine/Framework/Input/InputRouter.cs:384-401, 484-506, 179-185`, `CasaEngine/Framework/Input/InputComponent.cs:79-84`
- Symbole : `InputRouter.ResolveModalView`, `ResolveRoutingState`, `TryDispatchContext`
- Preuve :
  - `ResolveModalView` ne teste pas `_viewInputs` (lignes 386-398), et la capture est prise par `GetCapturedViewId()` sans ce test non plus (lignes 476, 496-506) ;
  - `ResolvePointerView` teste pourtant `_viewInputs.ContainsKey(_viewManager.InputCaptureView.Id)` (lignes 410-411) ;
  - `if (!_viewInputs.TryGetValue(targetView.Id, out var registration)) { ... return false; }` (lignes 179-185), sans passer à la source de repli.
- Faits :
  - Le jeu n'enregistre qu'une source de repli (`CasaEngineGame.cs:505-517`). Quand l'UI d'une vue est modale (`HasModalInput`), la cible est cette vue, qui n'a pas de source. `TryDispatchContext` rend alors `false`, et `InputComponent` passe des états vides au gameplay (lignes 79-84).
  - `ViewManager.CaptureInput` n'est appelé que par l'éditeur (`WorldViewportPanel.cs:2146`), qui enregistre la vue. Le cas de la capture est donc latent.
- Hypothèses : couper le gameplay pendant une UI modale est peut-être voulu. Le code ne le dit pas. À trancher par l'auteur. À la fermeture, D10 s'applique : les touches tenues deviennent des « just pressed ».

### D12 — Un `KeyButton` nul dans un mapping lève à chaque frame
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Input/InputMapping.cs:16-17, 33-34`, `CasaEngine/Engine/Input/Axis.cs:64-67`
- Symbole : `InputMapping.Update`, `Axis.Update`
- Preuve : `Pressed = KeyButton.IsPressed(...) || AlternativeKeyButton.IsPressed(...)` (`InputMapping.cs:33-34`), avec `public KeyButton AlternativeKeyButton { get; set; }` (ligne 17), sans valeur par défaut.
- Faits :
  - Un mapping numérique construit par code sans ses deux `KeyButton` lève une `NullReferenceException` à chaque `InputComponent.Update`, sans contexte.
  - `AddInputMapping` ne valide rien (`InputMappingManager.cs:9-12`). AGENTS.md §9.10 demande d'échouer tôt et de ne pas lever à chaque frame.
- Hypothèses : aucune.

### D13 — `MouseManager.ButtonPressed` et `ButtonJustPressed` traitent différemment une valeur hors de l'enum
- Gravité : mineur
- Fichier : `CasaEngine/Engine/Input/MouseManager.cs:46-69`
- Symbole : `MouseManager.ButtonPressed`, `MouseManager.ButtonJustPressed`
- Preuve : `_ => throw new ArgumentOutOfRangeException(nameof(mouseButton))` (ligne 55), contre `_ => XButton2Pressed` (ligne 67).
- Faits : une valeur inconnue lève dans l'un et lit le bouton X2 dans l'autre.
- Hypothèses : aucune.

### D14 — Un `KeyButton` « AnyKey » n'est pressé qu'un frame, même tenu
- Gravité : question
- Fichier : `CasaEngine/Engine/Input/KeyButton.cs:57`
- Symbole : `KeyButton.IsPressed`
- Preuve : `InputDevices.AnyKey => keyboardManager.IsAnyKeyJustPressed(),`.
- Faits :
  - Pour les autres devices, `IsPressed` lit l'état tenu. Pour `AnyKey`, il lit l'appui du frame.
  - Le `Pressed` d'un mapping AnyKey ne vaut donc `true` qu'un frame, et `IsKeyPressed` d'un `GetButtonState` ne reste pas vrai pendant l'appui.
  - Des tests existent (`CasaEngine.Tests/Input/AnyKeyInputTests.cs`), non relus.
- Hypothèses : c'est peut-être voulu (« appuyez sur une touche »). À trancher par l'auteur.

### D15 — Le cache de tableaux de touches de `MonoGameWindowInputSource` ne se vide jamais
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Input/MonoGameWindowInputSource.cs:20, 169-174`
- Symbole : `MonoGameWindowInputSource.MergeWithEventState`
- Preuve : `_cachedKeyArrays.Add(cacheKey, pressedKeys);` (ligne 173), sans aucun `Remove` ni `Clear` dans le fichier.
- Faits : chaque combinaison de touches fusionnée, jamais vue avant, ajoute une entrée et un tableau, pour toute la vie de la source.
- Hypothèses : en pratique, le nombre de combinaisons reste petit. Ce n'est pas mesuré.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Recherché : `rg -i "psx|playstation|ps1|alundra|decompil"` sur `CasaEngine/Engine/Input` et `CasaEngine/Framework/Input` (aucun résultat), ainsi que dans `docs/engine/player-input.md` et ADR-0080 (aucun résultat).

### 2.2 Hypothèses, à confirmer par l'auteur

### H1 — Lissage temporel de `Axis` sur les deux frames précédents
- Fichiers : `CasaEngine/Engine/Input/Axis.cs:13-14, 163-170`
- Symboles : `Axis.TemporalSmoothing`, `Axis._previousValues`
- Preuve : `Value = (_previousValues[0] + _previousValues[1] + Value) / (_previousValues.Length + 1);` (ligne 167).
- Ce que la feature fait : une moyenne sur trois frames, quelle que soit leur durée.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX. Elle est relevée parce qu'elle avance par frame et non avec le temps écoulé (règle du dépôt). La gravité et la sensibilité numériques du même type avancent, elles, avec `elapsedTime` (lignes 99-115).
- Systèmes qui en dépendent : aucun, la classe est inatteignable (D6).
- Piste : à supprimer avec `Axis` ou à passer en constante de temps ; à confirmer par l'auteur.

### H2 — Axes souris de `Axis` et de `InputMapping` en pixels par frame
- Fichiers : `CasaEngine/Engine/Input/Axis.cs:122-124, 141-144`, `CasaEngine/Framework/Input/InputMapping.cs:40-42, 57-58`
- Symboles : `Axis.Update` (branche analogique), `InputMapping.Update` (branche analogique)
- Preuve : `Value = ValueRaw * Sensitivity;` avec `ValueRaw = mouseManager.DeltaX` (`Axis.cs:122, 143`) ; `Pressed = valueRaw >= DeadZone;` avec `valueRaw = mouseManager.DeltaX` (`InputMapping.cs:40, 58`).
- Ce que la feature fait : un seuil d'appui et une valeur d'axe tirés du déplacement entre deux frames, sans division par le temps.
- Pourquoi c'est une hypothèse : aucune source ne nomme la PSX. Un delta souris par frame est courant dans les moteurs, mais le seuil `DeadZone` d'un mapping souris dépend alors de la cadence.
- Systèmes qui en dépendent : les mappings analogiques souris des `.buttonsMapping`.
- Piste : à confirmer par l'auteur. Ce n'est probablement pas une imitation PSX.

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Lecture d'un axe analogique écrite deux fois
- Fichiers et symboles : A = `Axis.Update` (branche `AnalogInput`) ; B = `InputMapping.Update` (branche `AnalogInput`).
- Preuve : `Axis.cs:120-132` et `InputMapping.cs:38-50` ont le même `switch` sur `AnalogAxis` (souris X/Y/molette, quatre axes de sticks, `-LeftTrigger + RightTrigger`), puis la même inversion (`Axis.cs:135-138`, `InputMapping.cs:52-55`).
- Ce qu'ils font en commun : traduire un `AnalogAxis` en valeur brute.
- Qui appelle A : `AxisManager.Update`, lui-même appelé par `InputComponent.Update` sur une liste toujours vide (D6). Qui appelle B : `InputMappingManager.Update` (jeu, `CutsceneInputWatch`).
- Systèmes qui en dépendent : S04 seul.
- Piste : une fonction de lecture d'axe partagée, ou la suppression d'`Axis`.

### X2 — Deux sources d'entrée de fenêtre
- Fichiers et symboles : A = `MonoGameWindowInputSource` ; B = `Win32WindowInputSource`.
- Preuve : les deux implémentent `IWindowInputSource, IRawInputSource, IKeyboardStateProvider, IMouseStateProvider` (`MonoGameWindowInputSource.cs:12`, `Win32WindowInputSource.cs:8`) et rendent un `WindowInputSnapshot(keyboardState, mouseState)` (`MonoGameWindowInputSource.cs:47`, `Win32WindowInputSource.cs:82`).
- Ce qu'ils font en commun : lire le clavier et la souris de la fenêtre pour un frame. A passe par MonoGame et ses événements, avec le texte et les fichiers déposés ; B passe par `user32` et un hook de molette.
- Qui appelle A : `CasaEngineGame.cs:507`, `GameEditor.cs:426`, `ViewRenderHost.cs:31`, `WorldSpaceUIDemo.cs`. Qui appelle B : personne (`rg` sur tout le dépôt).
- Systèmes qui en dépendent : le jeu, l'éditeur, l'UI hébergée.
- Piste : B semble être un reste (D9). Il est encore cité comme exemple dans `editor-input-routing-architecture.md:115`.

### X3 — Deux systèmes de mapping de boutons
- Fichiers et symboles :
  - A = `InputConfigurations`, `ButtonConfiguration`, `ButtonMapper`, `CommandButton` ;
  - B = `ButtonsMapping`, `InputMapping`, `InputMappingManager`, `KeyButton`.
- Preuve : `ButtonMapper` porte `Name`, `Buttons`, `Key`, `AltKey` (`ButtonMapper.cs:7-9`) ; `InputMapping` porte `Name` (par `ObjectBase`), `KeyButton` et `AlternativeKeyButton` (`InputMapping.cs:16-17`).
- Ce qu'ils font en commun : associer un nom d'action à une touche, à une touche ou un bouton de secours.
- Qui appelle A : personne hors de ces fichiers (D7). Qui appelle B : `DemoInput.Load`, `ScriptSign`, `CutsceneInputWatch`, `UINavigationInput`, `CasaEngineGame.LoadUIInputMapping` (ligne 591), et la sauvegarde de l'éditeur (`EditorAssetJsonSerializer.cs:142-192`).
- Systèmes qui en dépendent : B, le jeu, l'UI (ADR-0080) et les cutscenes.
- Piste : A est un reste sans effet ; à supprimer sur décision de l'auteur.

### X4 — Une propriété par bouton à côté de la méthode générique
- Fichiers et symboles : A = `GamePad.APressed`, `AJustPressed`, … (24 propriétés) et `MouseManager.LeftButtonPressed`, … ; B = `GamePad.ButtonPressed(Buttons)`, `ButtonJustPressed(Buttons)`, `MouseManager.ButtonPressed(MouseButtons)`, `ButtonJustPressed(MouseButtons)`.
- Preuve : `GamePad.cs:23-89` contre `GamePad.cs:101-103` ; `MouseManager.cs:19-33` contre `MouseManager.cs:46-69`.
- Ce qu'ils font en commun : lire l'état tenu ou l'appui du frame d'un même bouton.
- Qui appelle A : `PlayerInput` (`LeftButtonPressed`, etc., `PlayerInput.cs:159-165`). Qui appelle B : `KeyButton.IsPressed`, `DemoInput.IsButtonDown`, `PlayerInput.IsButtonJustPressed`.
- Systèmes qui en dépendent : S04, les démos.
- Piste : API publique ; aucun changement sans demande (AGENTS.md §9.8).

### X5 — Recherche d'un mapping par nom écrite quatre fois
- Fichiers et symboles : `InputMappingManager.TryGet`, `IsPressed`, `IsJustPressed`, `GetValue`.
- Preuve : `InputMappingManager.cs:32-39, 65-71, 78-84, 91-97`, la même boucle `if (inputMapping.Name == buttonName)`.
- Ce qu'ils font en commun : trouver le mapping d'un nom.
- Qui appelle : `Contains` et `DemoInput` appellent `TryGet` ; `GetButtonState` appelle les trois autres (D4).
- Systèmes qui en dépendent : S04.
- Piste : `GetButtonState` sur un seul `TryGet`.

### 3.2 Candidats

### C1 — Lecture des boutons de la souris refaite par `GizmoTool`
- Fichiers et symboles : A = `Gizmo.GetButtonState(MouseButtons, MouseState)` et `WasButtonHeld` (`GizmoTool/Gizmo.cs:779-800`), avec son propre enum `MouseButtons` (`MouseButtons.Left`, `Middle`, `Right`) ; B = `MouseManager.ButtonPressed` et l'enum `CasaEngine.Engine.Input.MouseButtons`.
- Preuve : `if (button == MouseButtons.Left) { return state.LeftButton; }` (`Gizmo.cs:787-790`) contre `MouseManager.cs:59-68`.
- Ce qu'ils font en commun : traduire un bouton en `ButtonState` et suivre l'état précédent.
- Qui appelle A : `Gizmo` (lignes 415, 629). Qui appelle B : voir X4.
- Systèmes qui en dépendent : GizmoTool (éditeur), S04.
- Piste : GizmoTool est un projet à part ; le doublon est peut-être voulu pour son indépendance. À trancher par l'auteur.

### C2 — Managers de clavier et de souris du moteur contre les trackers de MGUI
- Fichiers et symboles : A = `KeyboardManager`, `MouseManager` ; B = `MGUI.Shared.Input.Mouse.MouseTracker` (et le `KeyboardTracker` cité par `UINavigationInput.cs:150`).
- Preuve : `MouseTracker` (`MGUI/MGUI.Shared/Input/Mouse/MouseTracker.cs:75`) expose aussi des lectures d'appui (`IsPressedInside`, ligne 191). Le contenu n'est pas relu : MGUI est un sous-module, lu seulement comme preuve d'usage.
- Ce qu'ils font en commun : suivre l'état courant et précédent des devices.
- Qui appelle A : `InputComponent`, `PlayerInput`, `CutsceneInputWatch`. Qui appelle B : l'UI MGUI et `UINavigationInput`.
- Systèmes qui en dépendent : S04, l'UI.
- Piste : la séparation runtime/UI peut justifier les deux ; à confirmer.

### C3 — « Appuyé ce frame » d'un mapping recalculé par les démos
- Fichiers et symboles : A = `DemoInput.WasPressed` (`DemoInput.cs:79-88`) ; B = `InputMappingManager.IsJustPressed` (privé, `InputMappingManager.cs:76-87`) et `CutsceneInputWatch.Run` (`CutsceneInputWatch.cs:65`).
- Preuve : les trois écrivent `Pressed && !PressedPreviousFrame`.
- Ce qu'ils font en commun : l'appui du frame d'un `InputMapping`.
- Qui appelle A : les démos. Qui appelle B : `GetButtonState`.
- Systèmes qui en dépendent : les démos, les cutscenes.
- Piste : une propriété `InputMapping.JustPressed` éviterait les trois copies. Doublon de quelques caractères : à trancher par l'auteur.

## 4. Réponses aux points de la fiche S04

1. Périmètre « 18 fichiers `.cs` » dans `Framework/Input/` : confirmé (18 fichiers). `Engine/Input/` en compte 20 avec `Providers/` et `Sequences/`. Tous lus en entier.
2. `InputRouter` (lu lignes 21-41 par la fiche) : lu en entier (553 lignes). Confirmé : routage vers une `RenderView`, priorité modal, capture, capture de pointeur UI, pointeur, focus clavier, repli (`InputRoutingState.cs:7-8`). Défauts : D1, D11.
3. `InputMappingManager` : lu en entier. Confirmé. Défauts : D4, X5.
4. `InputMapping` (« nom seul ») : lu. Mapping numérique ou analogique, chargé d'un `.buttonsMapping`. Défauts : D5, D12 ; H2.
5. `ButtonsMapping` (« nom seul ») : lu. Liste de `InputMapping` plus les délais de répétition d'ADR-0080, validés au chargement (`ButtonsMapping.cs:40-53`).
6. `PlayerInput` (« nom seul ») : lu. Façade à trois gardes. Défauts : D2, D3, D4.
7. `KeyboardManager`, `MouseManager`, `GamePadManager` : lus. Défauts : D8, D10, D13 ; X4.
8. Providers `I*StateProvider` : lus. Simples relais vers MonoGame. Rien à signaler.
9. `ButtonMapper` (lu lignes 5-10) : confirmé. Il ne sert qu'au système hérité sans appelant (D7, X3).
10. `MonoGameWindowInputSource` (« nom seul ») : lu. Source utilisée par le jeu, l'éditeur et l'UI hébergée. Défaut : D15.
11. `Win32WindowInputSource` (« nom seul ») : lu. Aucune instance (D9, X2).
12. `InputComponent`, « base non vérifiée » : vérifié, `public class InputComponent : GameComponent` (`InputComponent.cs:10`). C'est un composant MonoGame, pas un composant d'entité du moteur.
13. Outil d'éditeur : rien de propre au système, confirmé. L'éditeur enregistre l'entrée de ses vues (`WorldViewportPanel.cs:2109`) et sauvegarde les `.buttonsMapping` (`EditorAssetJsonSerializer.cs:142-192`), sans éditeur dédié.
14. Démos, samples, tests : `PlayerInputDemo` relu en partie ; `CasaEngine.Tests/Input/` compte bien 10 fichiers (liste au périmètre). Les samples `PixelUiSample` et `Video*Sample` ne sont pas relus.
15. « Fonctionnalité partielle : rien relevé » : contredit. Voir D7 (`ButtonConfiguration.Update` et `InputConfigurations.Load` vides) et D6 (`Axis` inatteignable).
16. Mentions PSX établies : aucune, confirmé par `rg` (partie 2.1).
17. Soupçons PSX : aucun soupçon PSX. Deux features avancent par frame (H1, H2), relevées pour la règle du temps écoulé.
18. Doublon candidat « trois types de mapping » : confirmé en partie. `ButtonMapper` et `InputMapping` font la même chose (X3). `ButtonsMapping` n'est pas un doublon : c'est le conteneur d'actifs des `InputMapping`.
19. Doublon candidat « deux sources d'entrée fenêtre » : confirmé, X2. L'une des deux n'a pas d'instance.
20. Limites de lecture de la fiche : levées. Tous les fichiers du périmètre sont lus en entier.

## 5. Rattachements (P21)

- `ButtonsMapping.RepeatInitialDelayMs` et `RepeatIntervalMs` : ils ne sont consommés que par `UINavigationInput` (`UINavigationInput.cs:82-83`), dans `CasaEngine/Framework/UI/`. Le type reste en S04, mais ces deux champs appartiennent à la navigation UI (ADR-0080).
- `KeyboardLayout` : consommé par `KeyButton.KeyOnLayout`, `UINavigationInput` (lignes 210, 220, 263, 408), `ViewportCameraNavigation` (lignes 383, 388, 403) et les démos. Il reste en S04 ; la navigation de caméra (S03 ou S29) en dépend.
- `ProjectedMouseInputSource` : son seul utilisateur est `WorldSpaceUIDemo` (`WorldSpaceUIDemo.cs:93`). Il irait avec l'UI dans le monde, si un tel système existe ; sinon il reste en S04.
- `PlayerInput` : il dépend de `PlayerController` (`CasaEngine/Framework/Gameplay`) et documente la possession (ADR-0027). Il peut se documenter avec la possession, mais son code est bien de l'entrée.
- `InputRouter`, `ViewInputContext`, `InputRoutingState` : ils dépendent de `ViewManager`, `RenderView` et `VirtualResolutionPresenter` (S03). Le rattachement à S04 se tient ; la frontière avec S03 est à citer dans les documents.

## 6. Limites de lecture

- `ViewManager` (`ScreenToView`, `SynchronizeHostStates`, `CaptureInput`) n'est lu que par `rg`. Le comportement exact de `ScreenToView` n'est pas vérifié.
- `UINavigationInput.cs` : seulement par mots-clés. `CasaEngineGame.cs` : seulement les lignes 500-520 et les lignes trouvées par `rg` (591, 622-624, 837-852).
- Tests de `CasaEngine.Tests/Input/` : seulement par mots-clés. `AnyKeyInputTests.cs`, `MouseManagerTests.cs` et `BufferedPointerTests.cs` ne sont pas relus.
- Les appelants ont été cherchés avec `rg` sur `*.cs`, hors `bin/` et `obj/`. Je n'ai utilisé ni CodeGraph ni Serena. L'absence d'un appelant dans `rg` n'est pas une preuve absolue, en particulier pour la réflexion ou les scripts chargés dynamiquement.
- Le comportement de Newtonsoft sur un jeton `null` (D5) et celui de `GetAsyncKeyState` avec des boutons inversés (D9) ne sont pas vérifiés dans leurs sources ni dans leur documentation.
- D1 et D10 sont déduits du code. Ils ne sont pas reproduits en exécution : aucun build, test ni lancement, conformément à la consigne.
- MGUI (`MouseTracker`, `KeyboardTracker`) n'est pas audité : C2 reste un candidat.

## 7. Décompte

- Défauts (D) : 15 (1 bloquant, 4 majeurs, 8 mineurs, 2 questions)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 2
- Doublons constatés (X) : 5
- Doublons candidats (C) : 3
- Défaut ajouté le 2026-12-23, partie 8 (D16) : 1 (1 mineur)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.8), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `fef8d7e74`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D16 — Le commentaire d'`InputRoutingState` omet la capture de pointeur par l'UI dans l'ordre de priorité
- Gravité : mineur (commentaire faux, sans effet sur l'exécution)
- Fichier : `CasaEngine/Framework/Input/InputRoutingState.cs:5-9`
- Symbole : `InputRoutingState`
- Preuve : `Priority order is always: modal UI, captured view, pointer-hovered view, keyboard-focused view, then fallback input.` ; or `InputRouter.ResolveRoutingState` teste `uiPointerCaptureView` entre la capture et le pointeur (`InputRouter.cs:508-518`, `InputRoutingReason.UIPointerCapture`, `InputRoutingState.cs:34`).
- Faits : le commentaire cite cinq niveaux, le code en applique six. Le niveau oublié est la capture du pointeur par l'UI d'une vue enregistrée.
- Hypothèses : aucune.
