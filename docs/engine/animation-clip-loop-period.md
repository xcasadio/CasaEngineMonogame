# Animation Clip Loop Period

> **Status:** Implemented
> **Verified against:** `de39d5746`
> **Verification:** code, build, tests
> **Summary:** `AnimationClip.LoopPeriodSeconds`, the length of one looped cycle when it differs from the clip duration, and what honours it.
> **Code:** `CasaEngine/Framework/Animations/AnimationClip.cs`, `AnimationClipSampler`, `AnimationClipNode`, `AnimationController`, `AnimationClipAsset`

> **PSX imitation:** the loop period is there for PSX clips whose last keyframe is a distinct frame (18 PSX frames keyed 0..17/30 s, as this page says below): it adapts the engine to that data and does not reproduce hardware. See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S14.

`AnimationClip.DurationSeconds` is the time of the last keyframe (or the explicit duration passed
to the constructor): the clip's playable range is `[0, DurationSeconds]`.

`AnimationClip.LoopPeriodSeconds` is the length of one cycle when the clip is played looped. It
defaults to `DurationSeconds`, which is right when the clip's first pose is duplicated at the end
(the usual loop-closure convention): the last key coincides with the start of the next cycle.

A uniformly sampled clip whose last keyframe is a **distinct** frame - e.g. 18 PSX frames keyed at
0..17/30 s - has a cycle of `DurationSeconds + 1/30`. Looping such a clip on its duration plays
frame 17 and frame 0 at the same instant: a one-frame jump at every seam. Give it the right period
instead:

```csharp
var looped = clip.WithLoopPeriod(clip.DurationSeconds + 1f / 30f); // new clip, same tracks
riggedModel.OverrideRuntimeAnimationAssets(skeleton, clips);
```

The snippet is not compiled as written. `WithLoopPeriod` and the sampling of a clip with a longer period are exercised by `CasaEngine.Tests/Animation/AnimationClipSamplerTests.cs`, and the period of the loop signals by `AnimationControllerTests.AnimationLooped_UsesTheLoopPeriodOfTheClip`.

What honours the period (looping states only):

- `AnimationClipSampler`: the time wraps on the period and, between the last key and the end of
  the cycle, the tracks interpolate from the last keyframe back to the first.
- `AnimationClipNode.Advance`, `AnimationController` event dispatch, and
  `SkinnedMeshAnimationRuntime.AnimationTimeSeconds` (time within the cycle) wrap on the period.
- `AnimationClipCompressor`, `RetargetProcessor`, and `AnimationClipAsset` (`loop_period_seconds`,
  optional, absent = duration) carry it through.

Non-looping playback is unchanged: the clip still stops at `DurationSeconds`.

Validation: the constructor rejects a period shorter than the duration
(`ArgumentException`) or negative (`ArgumentOutOfRangeException`).

Limits (from [the review of the system](../audits/retrodoc-review-skeletal-animation.md)):
- Morph weights loop on the duration of the morph clip, not on this period (D10): when the period is longer, skeleton and morphs drift apart at each turn.
- The clip preview of the editor shows the time wrapped on the duration (D19): for a clip whose period exceeds its duration, the displayed time restarts near 0 before the clip really returns to its first pose.
- The system guide is [skeletal-animation.md](skeletal-animation.md).
