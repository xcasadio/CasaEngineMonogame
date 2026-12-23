# ADR-0331: The editor remote control sets the render states of a material

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: `docs/tasks/animated-uv-nearest-floor-depth-offset-launch-args-tasks.md` (decision D29, answer O16 of the author on 2026-12-22), branch `chantier/animated-uv-nearest-floor-depth-offset-launch-args`. Extends ADR-0093 and completes ADR-0329.

## Context

- ADR-0329 (D15) planned to write the depth bias of a material "by the remote command", but `material.set_property` edits only the properties of the material definition, through `MaterialAssetInspectorPanel.TryApplyPropertyValue`. The render states of a `MaterialAsset` are not definition properties: `blend_state`, `depth_stencil_state`, `rasterizer_state` and `sampler_state` (one of the names of `MaterialBase.*StateNames`), and since ADR-0329 `depth_bias` and `slope_scale_depth_bias`. No remote command and no inspector control sets them (answer O12: no inspector editor for render states).
- The author answered O16: add a remote command dedicated to the render states of materials, at least the two bias terms, with a test and documentation.
- ADR-0093 sets the rules of asset edits: they go through the asset's panel and its undo history; numbers are finite and bounded; enum values are among the defined names; edits are refused in play mode.
- The `.material` also serializes `queue`, `is_transparent`, `cast_shadows` and `receive_shadows` next to the states.

## Decision

- **Command `material.set_render_states`.** Arguments: `asset` (material asset id or project-relative `.material`, as the other material commands) and any of `blend_state`, `depth_stencil_state`, `rasterizer_state`, `sampler_state` (strings), `depth_bias` and `slope_scale_depth_bias` (numbers). At least one state is required. Omitted states keep their value.
- **Validation before any change.** A state name must be one of the allowed names of `MaterialAsset`, compared without case and stored with its canonical spelling. `depth_bias` must be finite and within [-1, 1]: one unit moves a surface by 0.5 to 2 of the [0, 1] window depth on the backends measured (ADR-0329), so 1 already exceeds the whole range. `slope_scale_depth_bias` must be finite and within [-100, 100]. A file edited by hand may hold wider finite values; the bounds are the ones of ADR-0093 for remote values. If one argument is refused, nothing changes.
- **One undo entry.** The material panel is opened as by the other material commands, and the new states are applied through its history as one entry ("Set render states"): `history.undo` with the material id as context restores every state of the call. The panel is marked modified; `material.save` writes the file.
- **Reading.** `material.get` returns, next to its properties, a `render_states` object with the six values (names as strings, bias terms as numbers). This is an addition to its result.
- **Not covered**: `queue`, `is_transparent`, `cast_shadows` and `receive_shadows` (render settings, not render states, and not asked for), and the material inspector, which still does not show the render states.

Rejected options:

- **Render states as pseudo-properties of `material.set_property`**: they are not in the material definition, and its text parser and validator are built on the definition's types and bounds.
- **One command per state**: six commands and six undo entries for what is usually one edit (a culling mode and its bias).
- **No bounds on the bias terms**: ADR-0093 bounds every remote number.

## Consequences

- An agent can make a coplanar surface win the depth test from the remote control, and undo it, without editing the file.
- The editor host interface (`IEditorRemoteHost`) gains a read and a write of the render states of an open material; the test host implements them.
- A future inspector editor for render states can reuse the panel's history entry.
