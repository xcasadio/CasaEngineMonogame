# ADR-0302: Cutscenes take roles, run concurrently and raise events

- **Status**: Proposed
- **Date**: 2026-12-11
- **Source**: this chantier: `docs/tasks/sequence-roles-events-tasks.md` (decisions D1 to D4, choices P1 to P6 approved by the author on 2026-12-11)

## Context

A game wants reusable action sequences, like the abilities of modern engines (Unreal Gameplay Ability, Anim Montage and Anim Notify; Unity Timeline track bindings and Signals; Godot AnimationPlayer method tracks). The same asset is played by different actors, several times at once in one world, and tells the game when something happens (for example an impact).

Facts of the code at `main` (`4fc3be373`):

- A world has one `CutsceneDirector` (`WorldRuntimeSystems.cs:12`), and a director holds the state of one play: `Play` replaces the play in progress (`CutsceneDirector.cs:86-118`). Its coroutines and motion requests are owned by the director itself (`:117`, `:209-210`). Only the world's director gets its play clock advanced (`WorldRuntimeSystems.cs:23-25`) and is stopped by `Clear` (`:32`).
- Every action that targets an entity resolves it by exact name with `FindEntityByName` (`CutsceneActionCoroutineFactory.cs:931-943`). The `finally` blocks of `PlayVideoSprite` and `PlayCameraTrack` check by name that the entity is still in the world (`:290-292`, `:341-343`).
- The action factory is `internal static` and its `switch` is closed: a game cannot add action types. `ActionStarted` and `ActionEnded` are for observation only (ADR-0137).
- The asset file holds `id`, `name`, `type`, `version`, `schema_version` and `root_action` (`CutsceneAssetJsonSerializer.cs:11-25`); the loader ignores other top-level keys.

## Decision

- **D1. Roles in the asset.** `CutsceneAsset.Roles`, an ordered list of names, saved as `"roles"` only when it is not empty. A role name is non-empty, unique, and made of ASCII letters, digits, `-` and `_`.
- **D2. Role references (P6).** An action targets a role with `$name` in its existing `entity` field. A name without `$` stays an entity name. The validator refuses a `$name` that is not a declared role.
- **D3. Binding at play (P2, P5).** `CutsceneDirector.Play(CutsceneAsset asset, IReadOnlyDictionary<string, Entity> roles)` binds each role to an `Entity` reference; `Play(asset)` stays the call without bindings. A declared role without a binding starts nothing: the state is `Invalid`, with a validation message naming the role. An action resolves `$name` to the bound reference when it starts. "Still in the world" is checked by reference, never by name, including in the `finally` blocks of `PlayVideoSprite` and `PlayCameraTrack`. Bindings do not outlive their play.
- **D4. Extra directors (P1).** `WorldRuntimeSystems.CreateCutsceneDirector()` returns a new director registered with the world: its play clock is advanced at each update and `Clear` stops it. `ReleaseCutsceneDirector(director)` stops it and unregisters it. Each director keeps the guarantees of one play of today. Calls made from a handler during `Update` or `Clear` follow fixed rules: each director keeps its own pre-update play token; a pass walks the list by index up to the count read at its start, so a director created during the pass is neither advanced nor stopped by it; a director released during a pass is stopped at once and removed at the end of the pass.
- **D5. Event action.** `Event` has a required `name` and an optional `payload` string and takes no time. When it runs, the director raises `EventRaised` with a `CutsceneEventNotification` (name, payload, action, play clock in seconds and updates). A failed, replaced or stopped play raises nothing; a handler exception is logged like one of `ActionStarted`.
- **D6. Out of this decision (P3, P4).** No `WaitSignal` action and no runtime duration of an asset: the first known use does not need them, and the game knows a play is over through `Ended`. Preview bindings belong to a later editor change, in a demonstration world.

## Consequences

- Existing files load, play and save as before, and the existing API is unchanged: the changes are additive. One exception follows from D2: an `entity` value that starts with `$` now always names a role. A file without roles whose action targets an entity literally named `$…` was played before and is now refused by the validator, which names the undeclared role.
- A file with `roles` or an `Event` action is refused by an older engine (an unknown action type is invalid). Its `roles` key would be dropped by an older editor on save.
- A play stopped from a handler (an `EventRaised` handler calling `Stop`, or a replacing `Play`) runs nothing more in that update: a stopped play counts as aborted for the code of its actions that is still on the stack.
- Two plays may drive the same entity; the engine does not arbitrate between them. The game decides which plays run.
- The editor preview cannot bind roles until the demonstration-world change: it reports an unbound role instead of playing.
- Entity gestures (skeletal clips, facing, relative moves, sound on an entity) are a separate change.
