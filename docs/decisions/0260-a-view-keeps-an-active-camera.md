# ADR-0260: A view keeps an active camera

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K9, approved by the author on
  2026-11-23; task B5, group G3) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L48).
- Renumbered from ADR-0169 on 2026-11-30 when origin/main was merged (its ADR-0169 is another decision)

## Context

`RenderView.Camera` keeps a camera that was removed: nothing rebinds the view when the camera's entity leaves
(`Rendering/RenderView.cs:33`, `Rendering/RenderPipeline.cs:475`, `:542`, `Application/GameManager.cs:140-153`). With the
contract of ADR-0255, a camera also stops being active when its entity is disabled. A camera is a component that is
registered with a view, so it follows the registration rule of ADR-0257, but the view needs a rule for what to do when its
camera goes away.

## Decision

- When the camera of a view becomes inactive while its world stays the current world, awake and not being cleared (`Clear`,
  closing and sleep excluded), `GameManager` rebinds the view to the first active camera of that world: the roots are walked
  in the order of the world's list, children included.
- If there is none, the view keeps its camera (today's behaviour) and a warning is written once.
- No default camera is created outside the start of the views.
- Never when the editor manages the views (`UseExternalViewManagement`).

## Consequences

- Wired in B5 (group G3, with the cameras' registration); B1 records the rule.
- Behaviour change once wired: a view whose camera is disabled in game moves to another active camera of the world instead of
  keeping the disabled one. `World.Clear()` of the current world, a change of world by name and the close create no default
  camera and no warning. Games touched: none known to disable a camera (the plan has the executor read RPGDemo, the demos,
  one consuming project; another consuming project flagged).
- Relation to earlier records: uses ADR-0255 (active) and ADR-0257 (registration in the pair). Supersedes none.

## Implementation notes (task B5, group G3, 2026-11-23)

- **Where.** `CameraComponent.OnDisable` calls `World.NotifyCameraDeactivated(camera)`, an internal event of the world. `GameManager` listens to it for its current world only: `SetCurrentWorld` is the single place that
  assigns the current world (the load by name, `SetWorldToLoad(World)`, `RestoreWorld`), subscribes the new world,
  unsubscribes the old one and drops what was pending. No scan per frame: a camera that goes inactive marks the views that
  look through it (`GameManager._viewsToRebind`, a list that keeps its capacity, filled only on a change), and
  `GameManager.UpdateWorld` ends with `RebindViewsOfInactiveCameras()`, which reads a count when nothing is pending.
- **When.** At the end of the update that disabled the camera, before the draw of the same frame: a cascade (a parent entity,
  a script that switches several cameras) is over, so the views only see the final state, and no view hops through a camera
  that is disabled a moment later. A camera disabled and enabled again in the same update keeps its view. A view whose camera
  is still inactive then moves to `ActiveCameraSearch.FindFirstActiveCamera`: the roots in the order of `World.Entities`,
  for each entity its own cameras (root component and scene components under it, then the entity's list) and then its child
  entities in the order of their list, depth first; an entity that is not active is skipped with its subtree. The first
  active camera of the world is taken even when another view already looks through it.
- **The new camera is sized like the view** (`VirtualResolutionRuntime.FitCameraToView`): the buffered mode frames its virtual
  size at zoom 1, the single back-buffer view of a virtual resolution takes the integer-fit image, any other view gives its
  camera the size of its surface (a camera that joined the world was sized to the whole window). The view is invalidated.
- **Exclusions.** The world is not the current world of the manager (the view's `World` must also be the current world); the
  world is being cleared (`World.Clear` and `World.ClearEntities`, through an internal nesting counter `IsBeingCleared`, so the
  clearing of the current world, the clearing that a change of world by name starts, and the one of `UnloadContent` at the
  close, move no view); `GameplayExecutionPolicy.UseExternalViewManagement` (the editor, tested when the camera goes inactive and again
  when the views are rebound); and, for task B7, the sleep of the world: `World.SuspendsViewRebinding` is the single hook, today
  equal to `IsBeingCleared`, and B7 adds `|| IsAsleep` to it. Both reads happen at the event and at the rebinding.
- **No camera.** The view keeps its camera and one `Logs.WriteWarning` is written. "Once, until a camera is active again" holds
  by construction, without a flag: a view is marked once per loss of its camera (the list of pending views has no duplicate, it
  is emptied after each rebinding), and a camera that is inactive cannot be lost again, so the warning comes again only after the
  camera was active again and was lost. No default camera is created: `World.CreateDefaultCamera` is still only called by the
  bootstrap of the views, and a camera entity that was never entered (the default camera, the carousel camera of a consuming project)
  never gets `OnDisable`, so it never starts a rebinding.
- A move writes an Info line (`View '...': moved to the active camera '...' of world '...'`).

## Note (task B9, 2026-11-23)

The hook described above as "today equal to `IsBeingCleared`, and B7 adds `|| IsAsleep`" includes the sleep since B7 (ADR-0259). A camera disabled outside the world update (for example by a UI handler after it) is rebound after the next world update, so one frame can still be drawn through it.
