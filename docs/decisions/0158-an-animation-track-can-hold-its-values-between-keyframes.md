# ADR-0158: An animation track can hold its values between keyframes, and the mode is kept from glTF to `.skeletonAnim`

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md` (arbitrations P5, P6 and P7, tasks T0.2, T2.1, T2.2 and T2.3)

## Context

A character animation can be authored as poses that jump from one to the next. glTF describes this with the `STEP` interpolation mode of a channel. Verified on the code before the work:

- The glTF reader read the keys of the three channels with `GetLinearKeys` without looking at the mode. SharpGLTF 1.0.6 documents `GetLinearKeys` for `STEP` and `LINEAR`; for `CUBICSPLINE` it throws an `ArgumentException` (pinned by a test, task T0.2), which went out of the load.
- `AnimationClipSampler` always interpolated (`Lerp`, `Slerp`), the loop seam included. The tracks had no mode.
- Two paths lead to a clip: the direct read of the glTF (`RiggedModel`) and the `.skeletonAnim` assets (`AnimationAssetDataConverter`). The format has no version key; `loop_period_seconds` is the precedent of an optional key.
- The editor import compresses each clip with a linear criterion and rebuilds the tracks; a step track would lose keys.

## Decision

- **A mode per channel track.** The new enum `AnimationInterpolationMode` (`Linear`, `Step`) is carried by `Vector3AnimationTrack` and `QuaternionAnimationTrack` (translation, rotation, scale), through a second constructor `(keyframes, interpolationMode)` and the property `InterpolationMode`; an undefined value is rejected. The existing constructor stays and means `Linear`.
- **Step semantics, as in glTF.** A step covers the half-open interval [t(k), t(k+1)): at the exact instant of a key the value is the one of that key. In a loop, the last key is held until the end of the period (`LoopPeriodSeconds`), then the first key comes back. `AnimationClipSampler` reads the mode of each track without allocation; the loop seam goes through the same functions.
- **glTF to clip.** The reader reads `InterpolationMode` per channel: `STEP` gives `Step`, `LINEAR` gives `Linear`. `RiggedModel.RiggedAnimationNodes` has three additive mode fields that `BuildAnimationClip` passes to the tracks. `RetargetProcessor`, which rebuilds tracks, keeps the mode of the source track.
- **`CUBICSPLINE` is not supported.** The reader reads the values of the cubic keys (`GetCubicKeys`) without their tangents, plays them as `Linear`, and logs one warning per model load. It never warns and then fails.
- **`.skeletonAnim`.** `AnimationJointTrackAsset` gets `TranslationInterpolation`, `RotationInterpolation` and `ScaleInterpolation`. Three optional keys per joint track, `translation_interpolation`, `rotation_interpolation` and `scale_interpolation`, are written with the value `"step"` only for a step channel; a linear channel writes no key, so a linear clip is written as before. The reader accepts `"step"` and `"linear"` (case-insensitive) and treats a missing key as linear; any other value logs a warning naming the clip, the joint and the channel and is read as linear. `AnimationAssetDataConverter` copies the mode in both directions.
- **Compression keeps the mode.** `AnimationClipCompressor` rebuilds each track with its mode. For a step track it removes a key only if its value equals the previously kept value within the tolerance; the last key is no longer forced. Linear tracks keep their criterion.

## Consequences

- A step animation (played with `SkinnedMeshComponent`) jumps from pose to pose, and survives the import chain (compressor then converter) with the same sampled poses.
- The format change is additive. An older engine ignores the three keys and reads such a clip as linear: the poses are reached but interpolated. Files without the keys read as before.
- Known limit: in `Step`, two keys at the same instant give the value of the first one; glTF would take the last. Not handled.
- Not done: `CUBICSPLINE` playback, the display and the editing of the mode in the editor, animation layers, animation graphs and morphs, the legacy `RiggedModel` animation path without a controller, and `EditorAssetWriterService.SaveSkeletonAnimationFromRiggedModel`.
- Tests: sampler (hold, exact key instant, loop seam, mixed clips), compressor (nine cases, compared with the sampled pose), reader (`STEP`, `LINEAR`, `CUBICSPLINE` with its single warning) and asset round trip (modes, absent keys, unknown value with warning).
