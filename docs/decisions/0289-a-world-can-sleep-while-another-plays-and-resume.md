# ADR-0289: A world can sleep while another plays, then resume

- **Status**: Proposed
- **Date**: 2026-12-07
- **Source**: this chantier: [world-resume-tasks.md](../tasks/world-resume-tasks.md) (decisions D2, D3, D4, D6 and D7; the author approved the plan and its correction O4 on 2026-12-07). It builds on [ADR-0036](0036-reference-counted-asset-handles-and-bitmap-fonts.md) (a world change frees what nobody holds), [ADR-0253](0253-the-engine-clears-the-current-world-when-the-game-closes.md) (a world passed by reference stays its caller's) and [ADR-0259](0259-the-edit-world-sleeps-during-play.md) (the sleeping state of a world); it replaces none of them.

## Context

A game can need to leave a world (a map), play another one (a short scene such as a battle), then come back to the first in the exact state it left it. Verified in the code at `main` = `52262d1f`:

- `GameManager.UpdateWorld` changes world in one of two ways. A world named by file (`SetWorldToLoad(string)`) is loaded by the manager, and the world it replaces is cleared. A world passed by reference (`SetWorldToLoad(World)`) is installed without clearing the old one (ADR-0253), then goes through `LoadContent`, its views and `BeginPlay`.
- `GameManager.RestoreWorld(World)` reinstalls an already loaded world without `LoadContent` or `BeginPlay`, but it does not restore the virtual resolution nor rebuild the views. It exists for the editor, which brings the edit world back after a play session (`EditorPlaySessionController`).
- `World.Sleep()`, `World.Wake()` and `World.IsAsleep` (ADR-0259) are `internal`: only `CasaEngine.EditorServices` and the tests see them. A sleeping world has no active entity: nothing is updated, drawn or registered, and all its state is kept.
- A world change starts with `AssetContentManager.CollectUnreferenced` (ADR-0036), which frees every asset nobody holds. That the assets of a world kept aside by its caller survive this collection is not proven.
- Nothing in `CasaEngine` stacks worlds or keeps a world outside the current one.

## Decision

- **D2. Sleeping is public.** `World.Sleep()`, `World.Wake()` and `World.IsAsleep` become public, with the semantics of ADR-0259 unchanged. Nothing is renamed or removed (additive change); `RestoreWorld` keeps its behaviour for the editor.
- **D3. `GameManager.ResumeWorld(World world)`, deferred.** Like `SetWorldToLoad`, the call only notes the world to resume; the current world does not change during the call, so it can come from the update of the current world or from a screen action. A world already pending through `SetWorldToLoad` is dropped from the pending state (its caller keeps it). The last request wins in both directions: `ResumeWorld` cancels a pending load, and `SetWorldToLoad(string)`, `SetWorldToLoad(World)` or `RestoreWorld` called afterwards cancels the pending resume (the noted world is forgotten and stays its caller's). `HasPendingWorldLoad` counts the pending resume.
  At the next `UpdateWorld` the resume counts as a world change: `CollectUnreferenced` runs first (ADR-0036). Then, in place of the block of a new world:
  1. the resumed world becomes the current world and its virtual resolution is put back (ADR-0087);
  2. it is woken if it sleeps, before the views are built, so that a bootstrapper looking for an active camera finds one;
  3. its `OnScreenResized` is called with the size of the window at that time (the window may have changed during the sleep, and only the current world is told of a resize), before the views are built, because a camera takes the window size on resize and the virtual-resolution framing must come last, as in `CasaEngineGame`;
  4. unless the editor manages the views: the views of the replaced world are removed (`ViewManager.Clear()`) and the views of the runtime view bootstrapper are built for the resumed world;
  5. the player view assignments are synchronised, the world-changed event is raised, then a new event `WorldResumed`.
  No `LoadContent`, no `BeginPlay`, no `WorldLoaded`, no first screen: the world was loaded and has begun to play. The replaced world is not cleared (ADR-0253).
- **D4. A sleeping world kept by its caller keeps its assets.** The collection at the start of the change does not free the assets a sleeping world holds, since its components keep their handles (sleeping detaches nothing). This is proven by a test; if the test had shown otherwise, `CollectUnreferenced` or an explicit hold would have been corrected.
- **D6. Ownership.** The one supported sequence is: `A.Sleep()`, `SetWorldToLoad(B)` with a world B loaded by the caller (not by name), …, `ResumeWorld(A)`, then the caller clears B (`B.Clear()`) after `WorldResumed`. The caller keeps A while B plays. Three cases:
  - *resume*: A comes back, the caller clears B;
  - *abandon*: if the caller gives up A, it calls `A.Clear()` itself;
  - *the game closes during B*: the engine clears only the current world (ADR-0253), so the caller clears A itself.
  `SetWorldToLoad(string)` while the current world sleeps throws `InvalidOperationException` at the call: otherwise `UpdateWorld` would clear the sleeping world and it could no longer be resumed. No existing caller does this: the editor sleeps the edit world and installs the play world with `SetWorldToLoad(World)`. Resuming from a world B loaded by name leaves B to the caller as well, like any world replaced by `ResumeWorld`: the caller reads it from `CurrentWorld` before the resume and clears it after. The XML documentation says so.
- **D7. The resumed view is the bootstrapper's.** The view of the resumed world is the one the game's runtime view bootstrapper builds for the woken world, as when the world loads; the engine does not keep the camera the view used before the sleep. With the default bootstrapper this is the camera of the first entity that has one; a world without a camera entity gets a new default camera, outside `world.Entities`, as at its load (its position is not kept). A game that wants another camera does it in its bootstrapper or by a rebinding (ADR-0260). The promise is "the views of the bootstrapper", not "the view as it was".
- **Testing seam.** The steps of the resume that need a running game (execution policy, virtual-resolution application, window size, bootstrapper, player view synchronisation) are the parameters of an `internal` method of `GameManager`, which `UpdateWorld` calls with the services of the game; `DefaultRuntimeViewBootstrapper` gains an `internal` overload taking the window size and the active virtual resolution, to which its public `BootstrapViews` delegates unchanged. `SyncPlayerViewAssignments` does nothing when the game or its input component is missing.

## Consequences

- A game can run a short scene in a second world and return to the first one with its entities, their state and its virtual resolution; the views come back as the bootstrapper builds them, so UI screens opened on the old view are gone and the game reopens them on `WorldResumed`.
- The runtime still has no world stack, no serialisation of a world's state and no additive world (two worlds updated together). The caller carries the ownership of the sleeping world, as for any world passed by reference.
- Audio: a voice without an owner keeps playing while a world sleeps (intended); a voice owned by the sleeping world is not stopped by `Sleep` (no `Clear`). The behaviour is recorded here and not changed.
- Editor Play and Stop are unchanged: `RestoreWorld` keeps its behaviour, except that it forgets a pending resume.
- Limit: a sleeping world is not updated, so its timers, coroutines and animations are frozen for the whole of B, which is the point.
