# Animation IK Demo

> **Status:** Implemented
> **Verified against:** `de39d5746`
> **Verification:** code, build, demo
> **Summary:** `AnimationIkDemo`, the showcase of the two-bone IK solver on the `kid_idle` skinned character, with a debug view of the chain, target and pole.
> **Code:** `CasaEngine.Demos/Demos/AnimationIkDemo.cs`, `SkinnedMeshComponent.SetTwoBoneIkConstraint`, `IkSolverTwoBone`

`AnimationIkDemo` (title `Animation IK demo`, theme `Animation`) is the runtime showcase for the two-bone IK solver.

What it demonstrates:
- a real skinned character driven by the animation runtime
- automatic selection of a two-bone chain from the loaded skeleton (`ResolveBestChain`)
- runtime IK target driving with live weight changes
- debug visualization of the chain, target and pole vector

Controls (input actions of `CasaEngine.Demos/Content/demos-input.buttonsMapping`, default keys):
- `Space` (`Ik.Orbit`): toggle the automatic target orbit
- `I` (`Ik.Toggle`): enable or disable the IK
- `V` (`Ik.Skeleton`): toggle the skeleton/pose debug overlay. The axes are drawn by `SkeletonDebugVisualizer`, which draws the local Z axis towards -Z (D13 of [the review](../audits/retrodoc-review-skeletal-animation.md))
- `Left/Right/Up/Down` (`Move.*`): move the target when the orbit is disabled
- `PageUp/PageDown` (`Ik.TargetUp`, `Ik.TargetDown`): move the target vertically when the orbit is disabled
- `O` / `P` (`Ik.WeightDown`, `Ik.WeightUp`): decrease or increase the IK weight
- `Backspace` (`Ik.TargetToPose`): put the target back on the current pose
- `R` (`Ik.Reset`): reset the actor transform and the target

Implementation notes:
- The demo calls `SkinnedMeshComponent.SetTwoBoneIkConstraint(...)`.
- The constraints are solved in `SkinnedMeshComponent.OnAnimationRuntimePosePostProcessing`, the handler of the `SkinnedMeshAnimationRuntime.PosePostProcessing` event: after the animation is evaluated into the local and model poses, and before the skinning palette is updated.
- The sample loads `SkinnedMesh\kid_idle.model`, so the solver is shown on real content.
- The demo was launched and captured after six seconds with no key pressed (screenshot in [skeletal-animation.md](skeletal-animation.md#verified-examples)): the HUD showed the chain `R_Clav -> R_Bicep -> R_Wrist1`, IK on, weight 1, orbit on. The controls were checked against the code and the input file, not by pressing them.
- System guide: [skeletal-animation.md](skeletal-animation.md).
