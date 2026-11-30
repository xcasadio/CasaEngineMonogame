# Documentation restructure: verification against the code, t4-1

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| animation-blend-demo.md | Implemented | controls, launch, env vars, root-motion apply | 5 | 0 | 0 |
| animation-ik-demo.md | Implemented | controls, solver wiring, content | 1 | 0 | 0 |
| skinned-mesh-animation.md | Implemented | vertex colour, step, playback API, events | 0 (3 history sentences removed) | 0 | 1 |
| animation-clip-loop-period.md | Implemented | all claims | 0 | 0 | 0 |
| animation-foot-lock.md | Implemented | types, usage, settings, API, limits, demo | 0 (defaults added) | 0 | 0 |
| animation-motion-matching.md | Design only | nothing (no code exists) | 1 | 0 (whole document is design) | 0 |
| animation-deformer-support-policy.md | Partial | skinning modes, morph application order, limits | 3 | 1 (import side) | 1 |
| animation2d-composed-format-v1.md | Implemented | format, load rules, sampler, tick clock, editor write | 3 | 0 | 2 |

## animation-blend-demo.md

- Corrected: "loads the three raw FBX files" -> `SkinnedMesh\kid_idle.glb`, `kid_walk.glb`, `kid_run.glb` (`AnimationBlendDemo.CreateRiggedModel`).
- Corrected: five pages -> seven (`DemoMode`: linear blend tree, 1D, 2D, cross-fade, advanced cross-fade, upper-body, additive + root motion); starts on 1D (`ResolveInitialDemoMode`).
- Corrected: "2D page uses a technical three-sample triangle" -> four samples with two procedural strafe clips (`CreateBlendGraphs`, `CreateDirectionalStrafeClip`).
- Corrected: `Esc` / gamepad Select -> `App.Back` (Esc, gamepad Back); added the `Blend.*` actions and default keys (`CasaEngine.Demos/Content/demos-input.buttonsMapping`), arrow keys, `E`/`R` on the advanced cross-fade page, gamepad shoulders for pages.
- Corrected: added env vars `CASAENGINE_ANIMATION_BLEND_MODE`, `CASAENGINE_ANIMATION_BLEND_SPACE_2D_X/Y` (`AnimationBlendDemo.Hud.cs`).
- History removed: "Root-motion apply mode now removes..." reworded as current behaviour (`AnimationController.RemoveRootMotionFromOutputPose`).

## animation-ik-demo.md

- Corrected: post-processing location -> `SkinnedMeshComponent.OnAnimationRuntimePosePostProcessing`, handler of `SkinnedMeshAnimationRuntime.PosePostProcessing`, before the skinning palette update (`RefreshEvaluatedPose`); the document said "`RiggedModel` pose post-processing".
- Confirmed: `SetTwoBoneIkConstraint`, `kid_idle.model`, chain selection (`ResolveBestChain`), all controls. Added the action names and default keys (`Ik.*`, `Move.*`).
- History removed: "new two-bone IK solver" wording.

## skinned-mesh-animation.md

- Confirmed: `ColorSpace.Encode`, white fallback texture, the four `skinEffect.fx` techniques, `AnimationInterpolationMode`, glTF STEP and CUBICSPLINE warning, `.skeletonAnim` keys and unknown-value warning, playback overloads, `AnimationFinished` / `AnimationLooped` rules, `CurrentAnimationIndex`, copy of playback speed.
- Unverified: "an older engine ignores the keys and plays the clip linearly" (about past engine versions; kept with a marker).
- Not exhaustively traced, kept as is: "there is no unlit mode" (no unlit technique found in `skinEffect.fx`); "the default renderer uses only alpha coverage and the double-sided flag of the imported material" (consistent with `SkinnedMeshRendererComponent` and `SkinnedMaterialCoverage`).
- History removed: "Such a mesh was skipped before"; "a model outside the repository whose COLOR_0 was ignored until now changes colour"; "the existing signatures loop as before" replaced by the current defaults.

## animation-clip-loop-period.md

- All claims confirmed (`AnimationClip` constructor checks and `WithLoopPeriod`, `AnimationClipSampler`, `AnimationClipNode.Advance`, `AnimationController`, `SkinnedMeshAnimationRuntime.AnimationTimeSeconds`, `AnimationClipCompressor`, `RetargetProcessor`, `AnimationClipAsset` key `loop_period_seconds`).
- History removed: none.

## animation-foot-lock.md

- All claims confirmed (`FootLockController`, `FootLockFoot.FromAnkleName`, `FootLockSettings`, `FootLockContactsProvider`, `AttachFootLock` / `DetachFootLock` / `ApplyFootLock`, `FootLockApplyConstraints`, `Release` / `Reset` / `TranslateLockedPositions`, `SkeletalAnimationBlendingDemo` foot lock and treadmill).
- Added defaults: `BlendInSeconds` 0.08, `BlendOutSeconds` 0.12, `MaxLockDistance` 60.
- Added `PoleOffset` (default 50) to the settings list.
- History removed: none.

## animation-motion-matching.md

- Status Design only: no `MotionMatching*`, `AnimationTrajectory*` or `AnimationDistanceMetric` type exists in `CasaEngine`, the tests, the editor or the demos.
- Corrected: `RiggedModelLoader` (no such class; only a stale cref in `GltfRiggedModelReader`) -> `GltfRiggedModelReader`. The other referenced files, tests and demo exist; `AnimationClipCompressor` is used by `EditorAssetImportService`.

## animation-deformer-support-policy.md

- Corrected: "Assimp mesh bones, attachments and channels are converted to runtime objects" -> not in the code. Non-glTF files are converted to glTF by `AssimpToGltfConverter`; `GltfRiggedModelReader` creates no `MorphTarget` or `MorphClip`; `RiggedModel.OverrideRuntimeMorphAssets` has no non-test caller (only `CasaEngine.Tests/Animation/MorphVertexApplicatorTests.cs` builds a `MorphTarget`).
- Corrected: skinning modes now cited with `SkinningModeShaderResolver`; morph application point is `SkinnedMeshAnimationRuntime.GetVertexBufferOverride` / `MorphVertexApplicator.Apply`.
- Corrected: added that a `MorphClip` is matched by the animation clip name (`_morphClipsByName`); channel resolution by mesh index then mesh name confirmed (`TryResolveMorphRuntimeMesh`); graph playback leaves morph weights at defaults (`UpdateMorphWeights`).
- Moved: "Supported through import", "Import conversions", "Unsupported deformers" (with the "files still import" sentence) and "Future extension points" -> `animation-deformer-support-policy-design-notes.md` (Status Design only).
- Unverified: "mesh bounds are not expanded dynamically from morph weights" (no bounds code found in the runtime; culling and editor bounds not read).
- History removed: none.

## animation2d-composed-format-v1.md

- Confirmed: all fields, defaults and enums; load order and sorting; `restart` inference; duration; sampler behaviour (Update, Seek, event range, collision index, draw order, interpolation enforcement); corner track drawing, bounds and editor timeline note; logical tick clock rules; editor serializer (no `lane_id`, no `restart`, corners only when not empty); the example file keys.
- Corrected: editor writes "six keyframe arrays" -> the keyframe arrays with `corner_keyframes` only when not empty; collision keyframe sort "stable-ish" -> `List.Sort`, not stable; registry/line citations were stale (for instance `AssetLoaderRegistry` line 41 is now 44).
- Removed: every `File.cs:line` citation and the line-number source map, replaced by a symbol-level "Source files" table.
- Unverified (kept with a marker): whether dropping `lane_id` on editor write is intentional; whether an older mono-sprite `.anim2d` schema ever existed.
- Not individually re-verified, kept: "`IsPlaybackPaused` and the execution policy do not block the logical advance" (the advance code reads neither) and "the copy constructor does not copy the rate" (constructor not read).
- History removed: the "`Corners` was appended at the end" note.
- Not checked: the regex removal of citations may have left slightly awkward line breaks in a few sentences; content was re-read around the edits.

## Decisions without ADR

None. No removed passage stated an architecture, format, API or backend decision absent from `docs/decisions`.

## Index lines

- [animation-blend-demo.md](../engine/animation-blend-demo.md) — Animation blend demo: seven pages showing blend trees, blend spaces, cross-fades, layers, additive and root motion.
- [animation-deformer-support-policy-design-notes.md](../engine/animation-deformer-support-policy-design-notes.md) — Design only: import-side deformer policy and future morph extensions, not present in the code.
