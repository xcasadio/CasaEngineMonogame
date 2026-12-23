# Cutscene sequential commands — design notes

> **Status:** Design only
> **Verified against:** `0d8e0c04b`
> **Verification:** code
> **Summary:** Cutscene ideas from the original specification that are not built: a command-object model, gameplay commands (dialogue, camera, input, animation, quests), async/await runner, skip and state restoration, entity bindings, a C# script builder.
> **Code:** none (see [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) for what exists)

Text moved unchanged in substance from `cutscene_commandes_sequentielles_async_coroutine.md`. None of the types named here exists in the code (`rg` for `ICutsceneCommand`, `CutsceneContext`, `CutsceneRunner`, `CutsceneApi`, `CutsceneStateSnapshot`, `CutsceneBindingResolver`, `CutsceneScriptBuilder`, `CompleteImmediately` finds no match outside the coroutine tests). The built system is data-driven: typed `CutsceneActionData` actions run by `CutsceneDirector` on the world coroutine manager. Examples below use the vocabulary of the original draft (`ICutsceneCommand`, `Animator`, `InputManager`, ...) and must be read as sketches. "V1" in the moved text means the original first slice (Wait, Sequence, Parallel, Stop); the code now has more actions (see the main document).

## Entity bindings (future)

For a more robust future version, serializing direct references to runtime instances must be avoided. The data will have to use logical identifiers, for example:

```text
Player
VillageChief
MainCamera
Door_A
```

At run time, a future resolver could translate these identifiers into the real objects of the loaded world. This part stays out of V1 scope as long as no CasaEngine target system is chosen for movement, animation, dialogue, camera or input.

## Navigation: FollowEntity and what stays out of the first navigation slice

The first navigation action must be `NavigateTo`, not `FollowEntity`. This choice deliberately limits the scope: a fixed destination allows reusing `NavigationAgentComponent.MoveTo(destination)` without immediately introducing a moving target, periodic repath or a dynamic obstacle policy.

`FollowEntity` stays a separate future action. It will have to define explicitly when to recompute the path, what to do if the target disappears, and how to tell a voluntary stop, a reached target and a target that became unreachable.

### What can stay out of the first V2

```text
complex dynamic obstacles
advanced path smoothing
off-mesh links
3D navmesh
camera, dialogue, audio and quests
```

---

## CutsceneContext

This section is a lead for future versions.

In V1, a `CutsceneContext` containing fictitious services must not be created. V1 only contains `Wait`, `Sequence` and `Parallel`, so it does not need access to input, dialogue, camera, audio, quests, movement or animation.

Every future dependency must be classified before implementation:

```text
Already exists
To identify in the repo
To create later
Out of V1 scope
```

The following names must not be introduced by the V1 plan unless they are first linked to real CasaEngine types:

```text
InputManager
DialogueSystem
CameraManager
QuestSystem
AudioSystem
CharacterController
Animator
```

---

## Authority during a cutscene

This section concerns a future version with gameplay commands. It is out of V1 scope.

During normal gameplay:

```text
PlayerController owns the authority over the character.
```

During a cutscene:

```text
CutsceneDirector temporarily owns the authority.
```

But it must not manage everything directly.

It will have to use the existing systems, once they are identified in CasaEngine:

```text
Movement → CharacterController or Navigation
Animation → Animator
Dialogue → DialogueSystem
Camera → CameraManager
Input → InputManager
Audio → AudioSystem
Quests → QuestSystem
```

The `CutsceneDirector` orchestrates.  
It does not replace the gameplay systems.

---

## Moving a character

This section is out of V1 scope. It must not become a task as long as the target movement system is not decided.

Questions to settle before any future implementation:

```text
direct Transform movement?
via Pawn?
via Controller?
via Navigation?
with collision?
without collision?
```

---

### Approach 1: direct movement by the command

The command directly modifies the actor's position.

```csharp
public sealed class MoveActorToCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly Vector2 _target;
    private readonly float _speed;

    public bool IsFinished { get; private set; }

    public MoveActorToCommand(Entity actor, Vector2 target, float speed = 80f)
    {
        _actor = actor;
        _target = target;
        _speed = speed;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;
        _actor.Get<Animator>().Play("Walk");
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        var transform = _actor.Get<TransformComponent>();

        Vector2 direction = _target - transform.Position;

        if (direction.LengthSquared() < 1f)
        {
            transform.Position = _target;
            _actor.Get<Animator>().Play("Idle");
            IsFinished = true;
            return;
        }

        direction.Normalize();
        transform.Position += direction * _speed * deltaTime;
    }

    public void Cancel(CutsceneContext context)
    {
        _actor.Get<Animator>().Play("Idle");
        IsFinished = true;
    }
}
```

Advantages:

- very simple;
- enough for a simple future gameplay version;
- easy to debug;
- deterministic behavior.

Drawbacks:

- does not necessarily respect navigation;
- can bypass physics;
- can cross obstacles if no collision is checked.

---

### Approach 2: gameplay `MoveTo` command

The command asks the `CharacterController` or the navigation system to move the actor.

```csharp
public sealed class MoveActorToCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly Vector2 _target;
    private readonly float _speed;

    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        var controller = _actor.Get<CharacterController>();
        controller.MoveTo(_target, _speed);
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        var controller = _actor.Get<CharacterController>();

        if (controller.HasReachedDestination)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        var controller = _actor.Get<CharacterController>();
        controller.Stop();

        IsFinished = true;
    }
}
```

Advantages:

- respects the gameplay logic better;
- can use pathfinding, collisions, tile map, ground;
- more consistent with the rest of the engine.

Drawbacks:

- requires a sufficiently robust `CharacterController`;
- the result can depend on the world;
- a dynamic obstacle can block the cutscene.

For a future version, the decision will have to be revisited after inspecting the real CasaEngine systems:

```text
simple option: direct movement is possible
integrated option: go through the real gameplay system once it is identified
```

---

## Animation during a cutscene

This section is out of V1 scope. It must not be implemented as long as the target CasaEngine animation system is not identified.

During normal gameplay:

```text
Input → CharacterController → AnimationStateMachine
```

During a cutscene:

```text
CutsceneCommand → Animator
```

An animation command can be very simple:

```csharp
public sealed class PlayAnimationCommand : ICutsceneCommand
{
    private readonly Entity _actor;
    private readonly string _animationName;
    private readonly bool _waitUntilFinished;

    public bool IsFinished { get; private set; }

    public PlayAnimationCommand(Entity actor, string animationName, bool waitUntilFinished = false)
    {
        _actor = actor;
        _animationName = animationName;
        _waitUntilFinished = waitUntilFinished;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        var animator = _actor.Get<Animator>();
        animator.Play(_animationName);

        if (!_waitUntilFinished)
        {
            IsFinished = true;
        }
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        if (!_waitUntilFinished)
            return;

        var animator = _actor.Get<Animator>();

        if (animator.IsCurrentAnimationFinished)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```

Use case:

```csharp
sequence.Add(new PlayAnimationCommand(player, "IdleRight"));
sequence.Add(new PlayAnimationCommand(npc, "Talk", waitUntilFinished: false));
sequence.Add(new PlayAnimationCommand(door, "Open", waitUntilFinished: true));
```

To plan for:

- immediate animation;
- blocking animation;
- non-blocking animation;
- looping or not;
- possible restoration of the previous animation;
- blocking of the gameplay animation during the cutscene.

---

## Dialogue

This section is out of V1 scope. It must not be implemented as long as the target CasaEngine dialogue system is not identified.

A dialogue is a command that opens the dialogue system and waits for it to close.

```csharp
public sealed class ShowDialogueCommand : ICutsceneCommand
{
    private readonly string _dialogueId;

    public bool IsFinished { get; private set; }

    public ShowDialogueCommand(string dialogueId)
    {
        _dialogueId = dialogueId;
    }

    public void Start(CutsceneContext context)
    {
        IsFinished = false;

        context.DialogueSystem.Open(_dialogueId, onClosed: () =>
        {
            IsFinished = true;
        });
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        // The DialogueSystem handles its own inputs.
    }

    public void Cancel(CutsceneContext context)
    {
        context.DialogueSystem.Close();
        IsFinished = true;
    }
}
```

Two behaviors can exist.

---

### Blocking dialogue

The cutscene waits for the dialogue to close.

```text
MoveTo NPC
    ↓
OpenDialogue
    ↓
Logical pause of the sequence
    ↓
Player confirms the text
    ↓
Dialogue closed
    ↓
Rest of the cutscene
```

This is the recommended behavior for:

- RPG;
- Zelda-like;
- NPC dialogues;
- map events;
- scenes without voice audio.

---

### Non-blocking dialogue

The cutscene goes on while the text is displayed.

```text
Show subtitle
Move camera
Play animation
Continue the scene
```

This behavior is useful for:

- subtitles;
- voice-over;
- non-interactive cinematic.

For a minimal future version, handling only the blocking dialogue would be acceptable.

---

## Player inputs

This section is out of V1 scope. It must not be implemented as long as the target CasaEngine input system is not identified.

During a cutscene, all inputs should generally not be disabled.

The input context should be changed instead.

```text
GameplayInputContext
    Move
    Jump
    Attack
    Interact

CutsceneInputContext
    ConfirmDialogue
    SkipCutscene
    Pause
```

At the start of the cutscene:

```csharp
public sealed class DisablePlayerControlCommand : ICutsceneCommand
{
    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        context.InputManager.PushContext("Cutscene");
        context.World.PlayerController.Enabled = false;

        IsFinished = true;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
    }

    public void Cancel(CutsceneContext context)
    {
    }
}
```

At the end:

```csharp
public sealed class EnablePlayerControlCommand : ICutsceneCommand
{
    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        context.World.PlayerController.Enabled = true;
        context.InputManager.PopContext("Cutscene");

        IsFinished = true;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
    }

    public void Cancel(CutsceneContext context)
    {
    }
}
```

During the cutscene, the player can still:

```text
confirm the dialogue
skip a line of text
skip the cutscene
possibly open the pause
```

But can no longer:

```text
move
attack
jump
interact freely
change the gameplay state of the character
```

---

## Camera

This section is out of V1 scope. It must not be implemented as long as the target CasaEngine camera system is not identified.

A cutscene should not directly and permanently modify the gameplay camera.

In a generic system, it would be preferable to use a camera manager. The name `CameraManager` below is a conceptual example, not a CasaEngine V1 decision.

```text
GameplayCamera
    ↓ blend
CinematicCamera
    ↓ cutscene
GameplayCamera
```

API example:

```csharp
CameraManager.PushCamera(cinematicCamera, blendTime: 0.5f);
CameraManager.PopCamera(blendTime: 0.5f);
```

Possible commands:

```text
CameraFocusCommand
CameraMoveToCommand
CameraShakeCommand
CameraZoomCommand
RestoreCameraCommand
```

Simple example:

```csharp
public sealed class CameraFocusCommand : ICutsceneCommand
{
    private readonly Entity _target;
    private readonly float _duration;
    private float _elapsed;

    public bool IsFinished { get; private set; }

    public void Start(CutsceneContext context)
    {
        _elapsed = 0f;
        IsFinished = false;

        context.CameraManager.FocusOn(_target, _duration);
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        _elapsed += deltaTime;

        if (_elapsed >= _duration)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```


---

## Wait

A `WaitSecondsCommand` command allows waiting without blocking the engine.

```csharp
public sealed class WaitSecondsCommand : ICutsceneCommand
{
    private readonly float _duration;
    private float _elapsed;

    public bool IsFinished { get; private set; }

    public WaitSecondsCommand(float duration)
    {
        _duration = duration;
    }

    public void Start(CutsceneContext context)
    {
        _elapsed = 0f;
        IsFinished = false;
    }

    public void Update(CutsceneContext context, float deltaTime)
    {
        _elapsed += deltaTime;

        if (_elapsed >= _duration)
        {
            IsFinished = true;
        }
    }

    public void Cancel(CutsceneContext context)
    {
        IsFinished = true;
    }
}
```

Avoid:

```csharp
await Task.Delay(1000);
```

for gameplay sequences, because `Task.Delay` is not controlled by the engine time.

Prefer using:

```csharp
await cutscene.WaitSeconds(1.0f);
```

or:

```csharp
sequence.Add(new WaitSecondsCommand(1.0f));
```

so that the wait respects:

- pause;
- time scale;
- debug frame step;
- game speed-up or slow-down;
- cutscene interruption.

---

## Async / await

This approach is not retained for CasaEngine V1.

It stays documented as a future lead, but the V1 plan must use the existing coroutines of the `World.CoroutineManager`.

The command-based version is simple, but it quickly becomes verbose.

An `async/await` API can be added on top.

Goal:

```csharp
public async Task VillageChiefIntro(CutsceneApi cutscene)
{
    var player = cutscene.FindEntity("Player");
    var chief = cutscene.FindEntity("VillageChief");

    await cutscene.Begin();

    await cutscene.DisablePlayerControl();

    await cutscene.MoveTo(player, chief.Position + new Vector2(-32, 0));
    await cutscene.PlayAnimation(player, "IdleRight");

    await cutscene.PlayAnimation(chief, "Talk");
    await cutscene.ShowDialogue("village_chief_intro");

    await cutscene.SetQuestFlag("TalkedToVillageChief", true);

    await cutscene.RestoreCamera();
    await cutscene.EnablePlayerControl();

    await cutscene.End();
}
```

The code looks linear, but each `await` waits for a command that is updated frame by frame.

---

## CutsceneApi

The `CutsceneApi` exposes simple methods.

```csharp
public sealed class CutsceneApi
{
    private readonly CutsceneRunner _runner;

    public Task DisablePlayerControl()
    {
        return _runner.RunCommand(new DisablePlayerControlCommand());
    }

    public Task EnablePlayerControl()
    {
        return _runner.RunCommand(new EnablePlayerControlCommand());
    }

    public Task MoveTo(Entity actor, Vector2 target, float speed = 80f)
    {
        return _runner.RunCommand(new MoveActorToCommand(actor, target, speed));
    }

    public Task PlayAnimation(Entity actor, string animationName, bool waitUntilFinished = false)
    {
        return _runner.RunCommand(new PlayAnimationCommand(actor, animationName, waitUntilFinished));
    }

    public Task ShowDialogue(string dialogueId)
    {
        return _runner.RunCommand(new ShowDialogueCommand(dialogueId));
    }

    public Task WaitSeconds(float seconds)
    {
        return _runner.RunCommand(new WaitSecondsCommand(seconds));
    }
}
```

---

## CutsceneRunner with Task

This section describes a generic alternative. It must not be implemented in CasaEngine V1.

CasaEngine already has a `CoroutineManager` attached to the `World`. Creating a `CutsceneRunner` with its own command list and its own update logic would duplicate the existing scheduler.

The `CutsceneRunner` turns a command into a `Task`.

```csharp
public sealed class CutsceneRunner
{
    private readonly List<RunningCommand> _commands = new();
    private readonly CutsceneContext _context;

    public Task RunCommand(ICutsceneCommand command)
    {
        var completion = new TaskCompletionSource();

        _commands.Add(new RunningCommand(command, completion));

        command.Start(_context);

        return completion.Task;
    }

    public void Update(float deltaTime)
    {
        for (int i = _commands.Count - 1; i >= 0; i--)
        {
            var running = _commands[i];

            running.Command.Update(_context, deltaTime);

            if (running.Command.IsFinished)
            {
                running.Completion.SetResult();
                _commands.RemoveAt(i);
            }
        }
    }

    public void CancelAll()
    {
        foreach (var running in _commands)
        {
            running.Command.Cancel(_context);
            running.Completion.TrySetCanceled();
        }

        _commands.Clear();
    }

    private sealed class RunningCommand
    {
        public ICutsceneCommand Command { get; }
        public TaskCompletionSource Completion { get; }

        public RunningCommand(ICutsceneCommand command, TaskCompletionSource completion)
        {
            Command = command;
            Completion = completion;
        }
    }
}
```

So:

```csharp
await cutscene.MoveTo(player, target);
```

means:

```text
creates a MoveTo command
updates it every frame
when it is finished, continues the script
```

---

## Parallel execution

Some actions must happen at the same time.

Example:

```text
the player walks
the camera moves
the music starts
```

With `async/await`:

```csharp
await Task.WhenAll(
    cutscene.MoveTo(player, target),
    cutscene.CameraFocus(npc, duration: 1.0f),
    cutscene.FadeMusic("village_theme", duration: 2.0f)
);
```

Then:

```csharp
await cutscene.ShowDialogue("intro");
```

Which gives:

```text
MoveTo + CameraFocus + FadeMusic in parallel
then Dialogue
```

Care must be taken about authority, however.

Two commands must not control the same thing at the same time.

Examples to avoid:

```text
MoveTo(player)
MoveTo(player) in parallel

PlayAnimation(player, "Walk")
PlayAnimation(player, "Attack") in parallel

CameraFocus(npc)
CameraMoveTo(position) in parallel
```

To avoid conflicts, each command can declare the resources it locks:

```text
Actor:Player.Transform
Actor:Player.Animation
Camera:Main
Input:Gameplay
Dialogue:System
```

This is not mandatory in V1, but it is useful to plan for.

---

## Coroutine

A coroutine is another way of writing a sequence without using `async/await`.

Unity-like style:

```csharp
IEnumerator IntroCutscene()
{
    yield return DisablePlayerControl();

    yield return MoveTo(player, npc.Position);
    yield return PlayAnimation(player, "IdleRight");
    yield return ShowDialogue("npc_intro_001");

    yield return EnablePlayerControl();
}
```

The `yield return` means:

```text
start this action
temporarily stop this function
resume here when the action is finished
```

The engine calls the coroutine every frame.

Advantages:

- very natural in a game engine;
- easy to integrate in an `Update` loop;
- very controllable by the engine;
- easy to pause or cancel.

Drawbacks:

- less idiomatic modern C#;
- less comfortable for exceptions;
- requires a home-made coroutine runner.

---

## Async/await vs coroutine

Both approaches are valid.

### Coroutine

```csharp
IEnumerator Cutscene()
{
    yield return MoveTo(player, npc.Position);
    yield return WaitSeconds(1.0f);
    yield return ShowDialogue("intro");
}
```

Advantages:

- close to the Unity model;
- very well suited to games;
- easy to control with the engine time.

Drawbacks:

- less typed;
- more manual;
- parallel composition less natural.

### Async/await

```csharp
async Task Cutscene()
{
    await cutscene.MoveTo(player, npc.Position);
    await cutscene.WaitSeconds(1.0f);
    await cutscene.ShowDialogue("intro");
}
```

Advantages:

- very readable;
- idiomatic C#;
- good exception handling;
- easy composition with `Task.WhenAll`.

Drawbacks:

- care must be taken not to use `Task.Delay`;
- care must be taken about the main thread;
- the `Task` objects must be integrated correctly in the engine loop.

For CasaEngine, the recommended choice is:

```text
V1 base: existing World.CoroutineManager
API V1 : CutsceneDirector.Play(CutsceneAsset)
V1 actions: Wait, Sequence, Parallel
V1 stop: simple stop via CoroutineHandle
Future option: async/await only if a real need appears
```

---

---

## Skip and cancellation

A real cutscene system will have to handle skip.

In V1, the decision is stricter: implement only a simple `Stop`. `CompleteImmediately` is out of scope, because `Wait`, `Sequence` and `Parallel` have no final gameplay state to apply.

When the player presses a skip key:

```text
cancel the active commands
apply the final state or not
close the dialogues
restore the inputs
restore the camera
signal the end
```

Two behaviors must be distinguished.

---

### Cancel

`Cancel` stops the command without necessarily applying the final state.

Example:

```text
the character stops where it is
the camera stops its movement
the dialogue closes
```

---

### CompleteImmediately

This section is out of V1 scope.

`CompleteImmediately` directly applies the final state.

Example:

```text
the character is teleported to the target position
the door is open
the quest flag is set
the camera is restored
```

For a future version with gameplay commands, the interface could be extended:

```csharp
public interface ICutsceneCommand
{
    void Start(CutsceneContext context);
    void Update(CutsceneContext context, float deltaTime);
    bool IsFinished { get; }
    void Cancel(CutsceneContext context);
    void CompleteImmediately(CutsceneContext context);
}
```

Example for `MoveActorToCommand`:

```csharp
public void CompleteImmediately(CutsceneContext context)
{
    var transform = _actor.Get<TransformComponent>();
    transform.Position = _target;

    _actor.Get<Animator>().Play("Idle");

    IsFinished = true;
}
```

For important cinematics, it is often better to apply the final state:

```text
quest updated
characters at their right position
door open
camera restored
inputs restored
dialogue closed
```

---

## State restoration

This section is out of V1 scope. It will become necessary with the gameplay commands that modify inputs, camera, animations, dialogue, audio or flags.

The `CutsceneDirector` must cleanly restore the game at the end.

States to restore:

```text
inputs
player control
active camera
forced animations
open dialogues
game speed
blocked UI
temporary music
pause state
```

A good approach is to have a `CutsceneStateSnapshot` object.

```csharp
public sealed class CutsceneStateSnapshot
{
    public bool WasPlayerControllerEnabled { get; set; }
    public string? PreviousInputContext { get; set; }
    public Camera? PreviousCamera { get; set; }
}
```

At the start:

```csharp
_snapshot = CaptureCurrentState();
```

At the end:

```csharp
RestoreState(_snapshot);
```

The restoration must be called in all cases:

```text
normal end
skip
cancel
exception
scene change
```

---

---

## Entity bindings (future)

The implemented V1 has no entity binding. The logical identifiers and resolvers described in the gameplay examples are future leads, not V1 tasks.

Before any future implementation, the real CasaEngine types to target for entities, camera, animation, dialogue and input will have to be chosen. No command must introduce a fictitious service to work around this step.

---

## Serialization from a C# script (future lead)

This section describes a future idea. It is not implemented in V1 and does not match the current `CutsceneAsset.RootAction` model.

If the cutscene is written in C#, it can be useful to also produce a displayable description.

Example:

```csharp
public sealed class CutsceneScriptBuilder
{
    private readonly List<CutsceneActionData> _actions = new();

    public CutsceneScriptBuilder DisablePlayerControl()
    {
        _actions.Add(new CutsceneActionData
        {
            Type = "DisablePlayerControl"
        });

        return this;
    }

    public CutsceneScriptBuilder MoveActorTo(string actor, string target, float speed)
    {
        _actions.Add(new CutsceneActionData
        {
            Type = "MoveActorTo",
            Parameters =
            {
                ["actor"] = actor,
                ["target"] = target,
                ["speed"] = speed.ToString()
            }
        });

        return this;
    }

    public CutsceneAsset Build(string name)
    {
        return new CutsceneAsset
        {
            Name = name,
            Actions = _actions
        };
    }
}
```

This builder makes it possible to:

- build the sequence;
- serialize it;
- display it in the editor;
- keep a simple structure.

---

## Full cutscene example

Sequence:

```text
the player loses control
the camera focuses on the village chief
the player walks toward him
the player turns toward him
the chief speaks
a dialogue opens
a quest flag is set
the camera is restored
the player regains control
```

Async version:

```csharp
public async Task VillageChiefIntro(CutsceneApi cutscene)
{
    var player = cutscene.FindEntity("Player");
    var chief = cutscene.FindEntity("VillageChief");

    await cutscene.Begin();

    await cutscene.DisablePlayerControl();

    await Task.WhenAll(
        cutscene.MoveTo(player, chief.Position + new Vector2(-32, 0)),
        cutscene.CameraFocus(chief, duration: 0.5f)
    );

    await cutscene.PlayAnimation(player, "IdleRight");
    await cutscene.PlayAnimation(chief, "Talk");

    await cutscene.ShowDialogue("village_chief_intro");

    await cutscene.SetQuestFlag("TalkedToVillageChief", true);

    await cutscene.RestoreCamera();
    await cutscene.EnablePlayerControl();

    await cutscene.End();
}
```

Sequential version:

```csharp
var sequence = new CutsceneSequence();

sequence.Add(new DisablePlayerControlCommand());
sequence.Add(new ParallelCommand(
    new MoveActorToCommand(player, chief.Position + new Vector2(-32, 0)),
    new CameraFocusCommand(chief, duration: 0.5f)
));
sequence.Add(new PlayAnimationCommand(player, "IdleRight"));
sequence.Add(new PlayAnimationCommand(chief, "Talk"));
sequence.Add(new ShowDialogueCommand("village_chief_intro"));
sequence.Add(new SetQuestFlagCommand("TalkedToVillageChief", true));
sequence.Add(new RestoreCameraCommand());
sequence.Add(new EnablePlayerControlCommand());

director.Play(sequence);
```

Serialized version:

```json
{
  "name": "VillageChiefIntro",
  "actions": [
    {
      "type": "DisablePlayerControl"
    },
    {
      "type": "Parallel",
      "actions": [
        {
          "type": "MoveActorTo",
          "parameters": {
            "actor": "Player",
            "target": "VillageChief.LeftSide",
            "speed": "80"
          }
        },
        {
          "type": "CameraFocus",
          "parameters": {
            "target": "VillageChief",
            "duration": "0.5"
          }
        }
      ]
    },
    {
      "type": "PlayAnimation",
      "parameters": {
        "actor": "Player",
        "animation": "IdleRight"
      }
    },
    {
      "type": "PlayAnimation",
      "parameters": {
        "actor": "VillageChief",
        "animation": "Talk"
      }
    },
    {
      "type": "ShowDialogue",
      "parameters": {
        "dialogueId": "village_chief_intro"
      }
    },
    {
      "type": "SetQuestFlag",
      "parameters": {
        "flag": "TalkedToVillageChief",
        "value": "true"
      }
    },
    {
      "type": "RestoreCamera"
    },
    {
      "type": "EnablePlayerControl"
    }
  ]
}
```

---

## Recommended commands for a V1

### Control

```text
BeginCutscene
EndCutscene
DisablePlayerControl
EnablePlayerControl
WaitSeconds
WaitUntil
Parallel
Sequence
```

### Characters

```text
MoveActorTo
MoveActorBy
FaceActor
FaceDirection
PlayAnimation
StopAnimation
SetActorVisible
SetActorEnabled
```

### Dialogue

```text
ShowDialogue
ShowDialogueAndWait
CloseDialogue
ShowSubtitle
HideSubtitle
```

### Camera

```text
PushCamera
RestoreCamera
CameraFocus
CameraMoveTo
CameraZoom
CameraShake
```

### Audio

```text
PlaySound
PlayMusic
StopMusic
FadeMusic
```

### Screen

```text
FadeIn
FadeOut
FlashScreen
```

### Gameplay

```text
SetQuestFlag
SetGameFlag
SpawnEntity
DestroyEntity
EnableEntity
DisableEntity
OpenDoor
CloseDoor
LoadScene
```

---
