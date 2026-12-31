# ADR-0236: Skeletal animation blending demo port, decisions of the plan (backfill)

- **Status**: Accepted (E14 superseded by ADR-0321)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/skeletal-animation-blending-port-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/skeletal-animation-blending-port-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-10.md`

## Context

The plan recreated in CasaEngine, as a demo, the three.js example `webgl_animation_skinning_blending` (a skinned character with blended idle/walk/run and a "Controls" window). Tasks 0 to 10, 12 and 13 were delivered (`WeightedBlendAnimationNode`, `AdvanceAnimation(delta)`, `SkeletalAnimationBlendingDemo` registered in `DemosGame` with `BlendingControlsScreen`); task 11 (linear fog) was not implemented. The summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: 3-way blending: add `WeightedBlendAnimationNode` (N inputs, N normalized weights `result = Σ wᵢ·poseᵢ / Σ wᵢ`), sibling of `LinearBlendAnimationNode` (1D blend only).
- **E4**: Pause and single-step: existing `PauseAnimation`/`ResumeAnimation`, plus a new additive `AdvanceAnimation(delta)` (relayed `AnimationController` then `SkinnedMeshAnimationRuntime` then `SkinnedMeshComponent`) that advances by a fixed step during the pause without modifying `Update`.
- **E6**: Task 1: all the inputs of `WeightedBlendAnimationNode` target the same `SkeletonDefinition` (validated); zero sum of weights: fall back to the bind pose; reuses `AnimationPoseBlender.Blend`; working poses preallocated in the constructor (zero allocation in `Evaluate`).
- **E7**: Task 3: the 3 clips are gathered by the fallback approach (B), merged at runtime in `KidLocomotionModelFactory.Create(game)` (mesh and skeleton of `kid_idle.FBX`, clips of `kid_walk.FBX` and `kid_run.FBX` rebound after a skeleton compatibility validation, `RiggedModel.OverrideRuntimeAnimationAssets` exposes `Idle`, `Walk`, `Run`); no content pipeline change. Approach A (editor import into `.skeleton` + 3 `.skeletonAnim` + `.model`) was not retained.
- **E14**: Task 11: linear fog not implemented (cross-cutting modification with high risk: `LitForward.fx` and `skinEffect.fx` with packed registers, fog uniforms in `ForwardLightBinder`, `EnvironmentResolver`/`ResolvedEnvironmentSettings`, fields of `WorldEnvironmentSettings`, MGFXC recompilation); for a future realization: opt-in fog block (color, near, far, `FogEnabled = 0` by default) applied at the end of the pixel shader `mix(color, fogColor, fogFactor)`.
- **E15**: Task 13: the engine stays on `AssimpNet 4.1.0` (5.0.0-beta1 reads the glb but breaks the skinning of all existing FBX, `CCd.AssimpNet 6` does not compile); `Soldier.glb` is converted offline to `Soldier.fbx` by a small throwaway tool on `AssimpNet 5.0`, and the engine loads `Soldier.fbx`.
- **E16**: Task 13: `RiggedModelLoader` gains a guard against a null texture path and the extraction of embedded textures (`*N` or fallback `scene.Textures[0]`, decoding `Texture2D.FromStream`), additive, active only without a disk texture.

## Consequences

- The engine stays on `AssimpNet 4.1.0`; glb sources are converted offline to FBX rather than loaded directly.
- `AdvanceAnimation(delta)` and `WeightedBlendAnimationNode` are additive: `Update` and `LinearBlendAnimationNode` are not modified.
- Linear fog was not implemented; the fog block of E14 is described only for a future realization.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/skeletal-animation-blending-port-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E6, weights that sum to zero.** `WeightedBlendAnimationNode` gives the pose of its first input, not the bind pose, and blends with `AnimationPoseBlender.BlendWeighted`.
- **E7, the demo factory.** The factory is `SoldierLocomotionModelFactory`, which loads `Soldier.glb` ([ADR-0019](0019-gltf-import-migration.md)); `KidLocomotionModelFactory` no longer exists.
