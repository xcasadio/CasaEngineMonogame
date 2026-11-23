# ADR-0169: A view keeps an active camera

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (tranche 2, proposal K9, approved by the author on
  2026-11-23; task B5, group G3) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L48).

## Context

`RenderView.Camera` keeps a camera that was removed: nothing rebinds the view when the camera's entity leaves
(`Rendering/RenderView.cs:33`, `Rendering/RenderPipeline.cs:475`, `:542`, `Application/GameManager.cs:140-153`). With the
contract of ADR-0164, a camera also stops being active when its entity is disabled. A camera is a component that is
registered with a view, so it follows the registration rule of ADR-0166, but the view needs a rule for what to do when its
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
  RacingGame; Alundra flagged).
- Relation to earlier records: uses ADR-0164 (active) and ADR-0166 (registration in the pair). Supersedes none.
