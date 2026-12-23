# Yarn Spinner integration: design notes

> **Status:** Design only
> **Verified against:** `724ba94b7`
> **Verification:** code
> **Summary:** Yarn Spinner roadmap items that are not built: consuming the Action input while the box is open (step 6, not checked; the dialogue screen itself is modal) and a Continue/Close flow in the engine (the demo has one: `UIOverlayDemo.cs` opens, continues and closes the dialogue with one action), Yarn options, variable save, a command dispatcher interface, a StartDialogue cutscene action, localisation, editor tools.
> **Code:** none (see [yarn_spinner_integration.md](yarn_spinner_integration.md) for what exists)

Text moved unchanged in substance from `yarn_spinner_integration.md`. The names used below (`YarnVariableStore`, `YarnCommandDispatcher`, `DialogueStartRequest`, `StartDialogueCutsceneActionData`, `YarnDialoguePresenter`, ...) do not exist in the code. What exists instead: `YarnDialogueRunner.VariableStorage` (injectable `Yarn.IVariableStorage`), `AddCommandHandler`, `RegisterFunction`, and `DialogueService` as presenter; see the main document. The Yarn options step is not built: the runner's options handler is empty.


## Step 6: Input: Continue, Close and modal state

### Goal

Replace the direct closing of the box with a real dialogue progression.

### Behavior

```text
Action during a line:
 ├─ if the text is being animated:
 │   └─ show the whole line immediately
 │
 ├─ else if Yarn waits for a continuation:
 │   └─ call YarnDialogueRunner.Continue()
 │
 └─ else if the dialogue is finished:
     └─ close the DialogueScreen
```

For V1, without typewriter:

```text
Action
 ├─ Continue if the dialogue goes on
 └─ Close if the dialogue is finished
```

### Important point

The Action button must not be handled twice:

```text
❌ NPC interaction + dialogue closing in the same frame
✅ consume the input when DialogueScreen is open
```

### Validation criterion

The same Action button can:

```text
- open the dialogue;
- move to the next line;
- close the box at the end.
```

---


## Step 9: Simple choices

### Goal

Let the player choose an answer.

### Yarn example

```yarn
title: Start
---
Guide: Veux-tu continuer ?

-> Oui
    Guide: Très bien.
-> Non
    Guide: D'accord.
===
```

### Minimal UI

```text
Veux-tu continuer ?

> Oui
  Non
```

### Required input

```text
Up / Down: change the selected choice
Action: confirm the choice
Cancel: optional
```

### Code side

Add:

```csharp
public void ShowChoices(IReadOnlyList<DialogueChoicePresentation> choices);
public void SelectChoice(int selectedIndex);
```

### Validation criterion

The player can select a choice and Yarn continues in the right branch.

---


## Step 10: Yarn variables

### Goal

Connect Yarn variables to a CasaEngine storage.

### Yarn example

```yarn
title: Start
---
<<set $hasMetGuide = true>>
Guide: Je me souviendrai de toi.
===
```

### Proposed store

```csharp
public sealed class YarnVariableStore
{
    private readonly Dictionary<string, object> _values = new();

    public bool TryGetValue(string name, out object? value)
    {
        return _values.TryGetValue(name, out value);
    }

    public void SetValue(string name, object value)
    {
        _values[name] = value;
    }
}
```

### Longer term

This store will have to be connected to the CasaEngine save system.

### Validation criterion

A variable set in one dialogue can influence a later dialogue.

---


## Step 12: Yarn commands to CasaEngine

### Goal

Let Yarn trigger game actions.

### Command examples

```yarn
<<play_sound "dialogue_open">>
<<give_item "key">>
<<start_cutscene "intro_camera_pan">>
<<set_flag "met_guide" true>>
```

### Architecture

```text
Yarn command
   ↓
YarnCommandDispatcher
   ↓
IYarnCommandHandler
   ↓
CasaEngine service
```

### Proposed interfaces

```csharp
public interface IYarnCommandHandler
{
    bool CanHandle(string commandName);
    void Handle(YarnCommandContext context);
}
```

```csharp
public sealed class YarnCommandDispatcher
{
    private readonly List<IYarnCommandHandler> _handlers = new();

    public void Register(IYarnCommandHandler handler)
    {
        _handlers.Add(handler);
    }

    public void Dispatch(YarnCommandContext context)
    {
        foreach (var handler in _handlers)
        {
            if (handler.CanHandle(context.CommandName))
            {
                handler.Handle(context);
                return;
            }
        }

        // Log warning: unknown command.
    }
}
```

### Recommended V1/V2 handlers

```text
SetFlagYarnCommandHandler
PlaySoundYarnCommandHandler
StartCutsceneYarnCommandHandler
GiveItemYarnCommandHandler
MoveEntityYarnCommandHandler
SetCameraTargetYarnCommandHandler
```

### Validation criterion

A Yarn command triggers a visible or verifiable CasaEngine action.

---

## Step 13: Integration with cutscenes

### Goal

Let CasaEngine cutscenes start a dialogue and wait for its end.

CasaEngine already has a cutscene system with actions such as `Wait`, `MoveTo`, `Sequence`, `Parallel`, etc. The dialogue must not replace cutscenes. It must be callable by them.

### Proposed new action

```text
StartDialogueCutsceneActionData
```

### Conceptual example

```text
Sequence
 ├─ MoveTo NPC
 ├─ StartDialogue "intro_dialogue" node "Start"
 └─ MoveTo Player
```

### Data

```csharp
public sealed class StartDialogueCutsceneActionData : CutsceneActionData
{
    public string DialogueAssetName { get; set; } = string.Empty;
    public string StartNode { get; set; } = "Start";
    public bool WaitForCompletion { get; set; } = true;
}
```

### Validation criterion

A cutscene can start a dialogue and resume only when it is finished.

---

## Step 14: Localization

### Goal

Prepare the system for several languages.

Yarn Spinner is designed to extract visible texts into localizable string files. Even if V1 can stay with plain text, the architecture must not prevent localization later.

### Recommended decision

For V1:

```text
- use the text directly from Yarn;
- do not block the integration on localization.
```

For V2:

```text
- extract the line IDs;
- store the localization tables in CasaEngine;
- let YarnLineProvider fetch the text in the active language;
- plan for the localizable assets attached to lines: voice, alternate portrait, timing.
```

### Validation criterion

Changing the active language displays a different text for the same dialogue lines.

---

## Step 15: Save

### Goal

Keep the narrative state between two sessions.

### What to save

```text
- Yarn variables;
- narrative flags;
- already visited nodes if needed;
- current dialogue if the game allows saving during a dialogue;
- quest state if quests use Yarn.
```

### Recommendation

Do not save complex Yarn objects directly. Save a stable CasaEngine format:

```json
{
  "dialogueVariables": {
    "$hasMetGuide": true,
    "$questAccepted": false,
    "$reputation": 10
  }
}
```

### Validation criterion

A variable set by Yarn is still active after saving and then reloading.

---

## Step 16: Editor tools

### Goal

Manage dialogues from the CasaEngine editor.

### Editor V1

```text
- import a .yarn file;
- show the list of nodes;
- show compilation errors;
- show warnings;
- bouton "Recompile";
- bouton "Run preview";
```

### Editor V2

```text
- dialogue preview in the editor;
- list of speakers;
- search in lines;
- list of variables used;
- list of commands used;
- validation of unknown commands;
- validation of missing nodes;
- links to audio/portrait assets;
```

### Editor V3

```text
- dialogue graph;
- visual editing;
- integration with FlowGraph if relevant;
- branch history;
- condition testing;
- variable simulation;
- localization export;
- narrative coverage report.
```

### Validation criterion

An invalid `.yarn` dialogue produces a clear error in the editor before the game starts.

---

# Decisions left without implementation

## Decision 2: Does the dialogue pause the gameplay?

Options:

```text
A. The world keeps updating
B. The gameplay is suspended
C. Only some systems keep running
```

V1 recommendation:

```text
Block the gameplay input, but do not freeze the whole World yet.
```

Then add an option:

```csharp
public bool PauseGameplay { get; init; }
```


## Decision 5: Cutscene or Dialogue first?

Recommendation:

```text
Independent DialogueRunner first.
CutsceneAction StartDialogue next.
```

The dialogue must not be simply a cutscene action, because it has its own choices, variables, conditions and commands.

---

# What CasaEngine must add

## Short term

```text
DialogueService
DialogueScreen
DialoguePresenter
YarnDialogueAsset
YarnDialogueRunner
YarnDialogueAssetLoader
YarnDialogueCompiler
```

## Medium term

```text
YarnVariableStore
YarnCommandDispatcher
StartDialogueCutsceneActionData
Dialogue validation editor
Dialogue preview editor
```

## Long term

```text
Dialogue graph editor
Localization pipeline
Voice-over support
Quest integration
Narrative debug tools
```

---

