# ADR-0364: Visual effect editor workspace

- **Status**: Proposed
- **Date**: 2026-12-16
- **Source**: this chantier: author discussion and [execution plan](../tasks/vfx-editor-tasks.md) approved on 2026-12-16, with only slice S1 launched.

## Context

The `.vfx` editor has an Inspector and an isolated preview, but no Hierarchy tree. Its `Problems` section can say an effect can play after structural validation even when preview playback fails to resolve an anchor. At the plan baseline, the runtime aborts the whole effect on the first startup failure (`VisualEffectRuntime.cs:165-169,245-279`) and exposes a single `LastEffectFailure` string (`CutsceneDirector.cs:968-994`, `VisualEffectPreviewPlayback.cs:130-134`). The `.particle` editor has a preview and an Inspector, but its Hierarchy is a text placeholder. Neither document uses the shared `TimelineControl`. Cutscene previews can default to the project's first world when no world is linked or remembered.

[Epic's Niagara Editor UI Reference](https://dev.epicgames.com/documentation/en-us/unreal-engine/editor-ui-reference-for-niagara-effects-in-unreal-engine) distinguishes the System Overview graph and compact stacks, the Selection panel for focused editing, the live Preview, and the Timeline for emitters and burst keys. This is a relevant authoring model, not a proposal to adopt Niagara's execution model.

## Decision

- Give `.vfx` and `.particle` documents separate System Overview and Preview views. The graph projects the existing effect or particle system, with one node per element or emitter and a stack of its existing property or module groups. A single document selection drives the graph, Hierarchy, Inspector and Timeline. The graph is not an executable program.
- Use the editor's existing Timeline control for typed tracks and keys. Route edits through the active document's undo history; playback navigation is not an asset edit.
- Open effects in a framed preview even when bindings are missing. Use a neutral location or a stand-in in preview only; report unresolved roles or anchors in both the viewport and Problems. A substituted or blocked preview must never be reported as ready for normal playback. Do not relax runtime binding checks.
- Preflight inside the editor: validate the whole asset and check resources; if full startup fails, use the existing playback API to probe individual element copies in a disposable preview world with the same initial context. Copy assets in memory through `VisualEffectAssetJsonSerializer.Save` and `Load`, and debounce probes during rapid Inspector edits. Associate diagnostics with the source elements known to the editor, without parsing the error string or implementing a second binding resolver. A spatial fallback is tested with only its anchor source replaced; it must not mask resource or parameter failures. The assembled preview still has to start successfully. No change to the runtime failure contract.
- O5, approved by the author on 2026-12-16: discard negative particle texture cache entries when an editor preview starts or is explicitly restarted. This also permits recovery from a repaired file under the same catalogue ID. Successful entries and the per-frame render path are unchanged; a texture that remains missing is not retried on every frame.
- For a cutscene with no linked or remembered world, use a transient, empty neutral world rather than `FirstWorldLoaded`. Preserve linked demo and startup worlds and manual world choices. This changes only the fallback in [ADR-0313](0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md), not demo binding or game startup.
- Keep the `.vfx`, `.particle`, `.cutscene`, `.world` and `.entity` schemas unchanged. Preserve the existing runtime semantics, including strict child-path resolution and the hierarchy of real stand-ins from [ADR-0361](0361-visual-effects-target-child-entities.md) and [ADR-0363](0363-entity-assets-persist-child-entities.md).

## Consequences

The editor can show the composition and timing of an effect without a project-specific preview setup. A neutral substitution is visibly degraded, not evidence that a production binding is valid. An operation that needs a particular target's meshes can still be blocked; a diagnostic marker is not a replacement for their geometry. No graph layout, selection, placeholder or preview result is written into an asset.

The approved plan calls for a bounded preroll to the first representative paused frame and a reported neutral fallback only for spatial placement. Later slices specify reproducible step-based seek with its fixed rate shown, normalized lifetime keys in the Inspector, bursts in seconds in the Timeline, and automatic layout without persistence. Those slices have not been launched. A demonstrated need for new serialized data, a public API, a new dependency or a runtime behavior change is a stop, not implicit authorization.
