# ADR-0491: Navigation and steering components save their settings

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-editor-file-safety/` (defect S25-D15), approved by the author on 2026-12-25

## Context

The seven navigation and steering components were saved with `id`, `name` and `type` only, so their settings were lost on a save and reload.

## Decision

- Simple values use `[SerializedProperty]` ([ADR-0118](0118-serialized-properties-of-game-components.md)), with these keys:
  - `SteeringObstacleComponent`: `radius`.
  - `SteeringWallComponent`: `local_start`, `local_end`, `thickness`.
  - `NavigationAgentComponent`: `stopping_distance`, `auto_request_path_on_update`.
  - `CharacterControllerNavigationDriverComponent`: `auto_set_control_mode`, `control_mode`, `restore_control_mode_on_complete`.
  - `CharacterControllerSteeringBridgeComponent`: `auto_set_control_mode`, `control_mode`, `steering_uses_xy_plane`, `stop_when_idle`, `minimum_command_speed`.
  - `SteeringPhysicsBridgeComponent`: `auto_orient`, `minimum_facing_speed`, `idle_braking_factor`, `minimum_linear_speed`.
- The two objects do not fit the attribute. Each is a block that the component reads in `Load` and the editor writes in `EditorEntityJsonSerializer`:
  - `SteeringAgentComponent`: `settings` with `mass`, `max_speed`, `max_force`, `max_turn_rate`, `output_mode`, `use_prioritized_accumulation`, `neighborhood_participation_mask`.
  - `NavigationAgentComponent`: `query` with `layer_mask`, `allow_diagonal_movement`, `prevent_diagonal_corner_cutting` and `agent_settings` (`radius`, `height`, `max_speed`, `layer_mask`).
- Every key is optional: a missing key keeps the default. A value that cannot be read is logged and keeps the default.

## Consequences

- A file written before this change loads as before. The first save of a world that holds these components adds the keys, so its text changes.
- The navigation grid, the steering behaviours and the destination of an agent are still set by code.
