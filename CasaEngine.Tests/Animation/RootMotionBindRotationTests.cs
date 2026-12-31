using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The root motion delta of a root joint that turns, with and without a bind rotation (ADR-0495). The clips come from a glTF file read by
/// <see cref="GltfRiggedModelReader"/>: a rotation channel of glTF replaces the rotation of the node, so a turn about the vertical
/// axis of the model is written <c>yaw * bind</c>. The character moved by the deltas must show the pose of the clip read without
/// extraction.
/// </summary>
public sealed class RootMotionBindRotationTests
{
    private const float StepSeconds = 1f / 30f;
    private static readonly Quaternion LyingBind = Quaternion.CreateFromAxisAngle(Vector3.Right, -MathHelper.PiOver2);

    public enum Playback
    {
        Once,
        Loop,
        CrossFade,
        Inertialize,
        Layer,
        Reverse,
        Pause,
        ZeroSpeed,
        Graph,
    }

    public static TheoryData<Playback, Motion, bool, bool, float> MotionCases()
    {
        var cases = new TheoryData<Playback, Motion, bool, bool, float>();
        foreach (Playback playback in Enum.GetValues<Playback>())
        {
            // A fade does not follow the path of the pose: AFade_MovesTheCharacterByTheMixOfBothClips covers it.
            if (playback is Playback.CrossFade or Playback.Inertialize)
            {
                continue;
            }

            foreach (bool lyingBind in new[] { false, true })
            {
                cases.Add(playback, Motion.Arc, lyingBind, false, 0f);
                cases.Add(playback, Motion.Arc, lyingBind, false, 90f);
                cases.Add(playback, Motion.Arc, lyingBind, true, 90f);
                cases.Add(playback, Motion.Turn, lyingBind, false, 90f);
                cases.Add(playback, Motion.Straight, lyingBind, false, 90f);
            }
        }

        return cases;
    }

    public enum Motion
    {
        Straight,
        Turn,
        Arc,
    }

    [Theory]
    [MemberData(nameof(MotionCases))]
    public void TheCharacter_KeepsThePostureAndThePathOfTheClip(Playback playback, Motion motion, bool lyingBind, bool offsetBind, float facingDegrees)
    {
        const float scale = 0.1f;
        RiggedModel model = LoadModel(lyingBind ? LyingBind : Quaternion.Identity, motion, offsetBind ? new Vector3(0.5f, 0.9f, 0.3f) : Vector3.Zero);
        AnimationController observed = CreateController(model, playback, RootMotionMode.Observe);
        AnimationController applied = CreateController(model, playback, RootMotionMode.Apply);
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(facingDegrees));

        // The clip preview and AnimationBlendDemo: the same formula, on a scaled component.
        Quaternion previewOrientation = start;
        Vector3 previewPosition = Vector3.Zero;
        Entity bridged = CreateBridgedEntity(applyRotation: true, out CharacterControllerRootMotionBridgeComponent bridge);
        bridged.RootComponent!.Orientation = start;

        for (int step = 0; step < 45; step++)
        {
            ChangePlayback(model, playback, observed, step);
            ChangePlayback(model, playback, applied, step);
            observed.Update(StepSeconds);
            applied.Update(StepSeconds);
            RootMotionDelta delta = applied.ConsumeRootMotionDelta();
            previewPosition += AnimationClipPreviewPanel.GetRootMotionTranslation(delta.Translation, new Vector3(scale), previewOrientation);
            previewOrientation = Quaternion.Normalize(previewOrientation * delta.Rotation);
            bridge.ApplyRootMotionDelta(delta);

            BoneTransform clip = observed.OutputPose.GetTransform(0);
            BoneTransform kept = applied.OutputPose.GetTransform(0);
            // Each whole turn of a looping clip carries the next one from where the clip ended (ADR-0579).
            Quaternion expectedRotation = clip.Rotation;
            Vector3 expectedPlace = clip.Translation;
            CarryByWholeTurns(model, observed, playback, ref expectedPlace, ref expectedRotation);
            expectedRotation = start * expectedRotation;
            expectedPlace = Vector3.Transform(expectedPlace, start);
            AssertSameRotation(expectedRotation, previewOrientation * kept.Rotation);
            AssertSamePlace(expectedPlace * scale, previewPosition + Vector3.Transform(kept.Translation * scale, previewOrientation));
            AssertSameRotation(expectedRotation, bridged.RootComponent.Orientation * kept.Rotation);
            AssertSamePlace(expectedPlace, bridged.RootComponent.Position + Vector3.Transform(kept.Translation, bridged.RootComponent.Orientation));
        }
    }

    [Theory]
    [MemberData(nameof(MotionCases))]
    public void WithoutRotation_TheEntityWalksThePathOfTheClipAndDoesNotTurn(Playback playback, Motion motion, bool lyingBind, bool offsetBind, float facingDegrees)
    {
        RiggedModel model = LoadModel(lyingBind ? LyingBind : Quaternion.Identity, motion, offsetBind ? new Vector3(0.5f, 0.9f, 0.3f) : Vector3.Zero);
        AnimationController observed = CreateController(model, playback, RootMotionMode.Observe);
        AnimationController applied = CreateController(model, playback, RootMotionMode.Apply);
        Vector3 origin = observed.OutputPose.GetTransform(0).Translation;
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(facingDegrees));
        Entity entity = CreateBridgedEntity(applyRotation: false, out CharacterControllerRootMotionBridgeComponent bridge);
        entity.RootComponent!.Orientation = start;

        for (int step = 0; step < 45; step++)
        {
            ChangePlayback(model, playback, observed, step);
            ChangePlayback(model, playback, applied, step);
            observed.Update(StepSeconds);
            applied.Update(StepSeconds);
            bridge.ApplyRootMotionDelta(applied.ConsumeRootMotionDelta());

            Vector3 walked = observed.OutputPose.GetTransform(0).Translation - origin + Stride(model) * Turns(observed, playback);
            AssertSamePlace(Vector3.Transform(walked, start), entity.RootComponent.Position);
            AssertSameRotation(start, entity.RootComponent.Orientation);
        }
    }

    public static TheoryData<Playback, Motion> FadeCases()
    {
        var cases = new TheoryData<Playback, Motion>();
        foreach (Motion motion in Enum.GetValues<Motion>())
        {
            cases.Add(Playback.CrossFade, motion);
            cases.Add(Playback.Inertialize, motion);
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(FadeCases))]
    public void AFade_MovesTheCharacterByTheMixOfBothClips(Playback playback, Motion motion)
    {
        RiggedModel model = LoadModel(LyingBind, motion, new Vector3(0.5f, 0.9f, 0.3f));
        AnimationController faded = CreateController(model, playback, RootMotionMode.Apply);
        AnimationController alone = CreateController(model, Playback.Once, RootMotionMode.Apply);

        for (int step = 0; step < 45; step++)
        {
            ChangePlayback(model, playback, faded, step);
            faded.Update(StepSeconds);
            alone.Update(StepSeconds);
            RootMotionDelta delta = faded.ConsumeRootMotionDelta();
            RootMotionDelta walk = alone.ConsumeRootMotionDelta();

            // The clip faded in does not move: the mix is what is left of the move of the first clip.
            float weight = step < 10 ? 0f : faded.CrossFadeBlendWeight;
            AssertSamePlace(Vector3.Lerp(walk.Translation, Vector3.Zero, weight), delta.Translation);
            AssertSamePlace(Vector3.Lerp(walk.ModelTranslation, Vector3.Zero, weight), delta.ModelTranslation);
            AssertSameRotation(Quaternion.Slerp(walk.Rotation, Quaternion.Identity, weight), delta.Rotation);
        }
    }

    public static TheoryData<string, float, float, float, float, float, float> SwayCases() => new()
    {
        // name, height of the root, mean yaw, yaw, pitch, roll (degrees), part of the speed that varies with the yaw
        { "yaw", 0f, 0f, 3f, 0f, 0f, 0f },
        { "pitch", 0f, 0f, 0f, 3f, 0f, 0f },
        { "high root, pitch", 0.9f, 0f, 0f, 3f, 0f, 0f },
        { "high root, roll", 0.9f, 0f, 0f, 0f, 3f, 0f },
        { "high root, all", 0.9f, 0f, 3f, 3f, 3f, 0f },
        { "lopsided yaw", 0f, 1f, 3f, 0f, 0f, 0f },
        { "yaw and speed together", 0f, 0f, 3f, 0f, 0f, 0.3f },
        { "held aside", 0f, 30f, 0f, 0f, 0f, 0f },
        { "no sway", 0.9f, 0f, 0f, 0f, 0f, 0f },
    };

    [Theory]
    [MemberData(nameof(SwayCases))]
    public void WithoutRotation_AStraightClipWhoseRootSwaysGoesStraight(string name, float height, float mean, float yaw, float pitch, float roll, float speedPart)
    {
        // 60 seconds at 1.5 per second, one sway per second. The two phases: the first image in the middle of the sway, and at its end.
        foreach (Quaternion bind in new[] { Quaternion.Identity, LyingBind })
        {
            foreach (float phase in new[] { 0f, MathHelper.PiOver2 })
            {
                AnimationController controller = CreateSwayingController(bind, new Vector3(0f, height, 0f), 60, phase, mean, yaw, pitch, roll, speedPart);
                Entity entity = CreateBridgedEntity(applyRotation: false, out CharacterControllerRootMotionBridgeComponent bridge);
                for (int step = 0; step < 1800; step++)
                {
                    controller.Update(StepSeconds);
                    bridge.ApplyRootMotionDelta(controller.ConsumeRootMotionDelta());
                }

                Vector3 expected = SwayingPlace(controller.CurrentState.TimeSeconds, phase, speedPart) - SwayingPlace(0f, phase, speedPart);
                Vector3 place = entity.RootComponent!.Position;
                Assert.True(MathF.Abs(place.X) < 1e-4f && MathF.Abs(place.Y) < 1e-4f, $"{name}: aside {place.X}, up {place.Y}");
                Assert.Equal(expected.Z, place.Z, 0.002f);
            }
        }
    }

    [Fact]
    public void WithoutRotation_AnEntityTurnedByTheGameGoesTheWayItFacesNow()
    {
        AnimationController controller = CreateController(LoadModel(LyingBind, Motion.Arc), Playback.Once, RootMotionMode.Apply);
        Entity entity = CreateBridgedEntity(applyRotation: false, out CharacterControllerRootMotionBridgeComponent bridge);
        Vector3 expected = Vector3.Zero;
        BoneTransform previous = Observe(0f);

        for (int step = 1; step <= 30; step++)
        {
            Quaternion facing = Quaternion.CreateFromAxisAngle(Vector3.Up, step <= 10 ? 0f : step <= 20 ? MathHelper.PiOver2 : -2f);
            entity.RootComponent!.Orientation = facing;
            controller.Update(StepSeconds);
            bridge.ApplyRootMotionDelta(controller.ConsumeRootMotionDelta());

            BoneTransform current = Observe(controller.CurrentState.TimeSeconds);
            expected += Vector3.Transform(current.Translation - previous.Translation, facing);
            previous = current;
            AssertSamePlace(expected, entity.RootComponent.Position);
        }

        BoneTransform Observe(float time)
        {
            var pose = controller.Skeleton.CreateLocalBindPose();
            new AnimationClipSampler().Sample(controller.CurrentState.Clip, time, pose, false);
            return pose.GetTransform(0);
        }
    }

    [Theory]
    [InlineData(Playback.Once)]
    [InlineData(Playback.Inertialize)]
    public void ChangingTheMode_ChangesNoDelta(Playback playback)
    {
        RiggedModel model = LoadModel(LyingBind, Motion.Arc, new Vector3(0.5f, 0.9f, 0.3f));
        AnimationController kept = CreateController(model, playback, RootMotionMode.Apply);
        AnimationController changed = CreateController(model, playback, RootMotionMode.Apply);

        for (int step = 0; step < 45; step++)
        {
            ChangePlayback(model, playback, kept, step);
            ChangePlayback(model, playback, changed, step);
            if (step % 7 == 6)
            {
                changed.RootMotionMode = changed.RootMotionMode == RootMotionMode.Apply ? RootMotionMode.Observe : RootMotionMode.Apply;
            }

            kept.Update(StepSeconds);
            changed.Update(StepSeconds);

            Assert.Equal(kept.ConsumeRootMotionDelta(), changed.ConsumeRootMotionDelta());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClipThatDoesNotTurn_GivesTheSameDeltaAsBefore(bool lyingBind)
    {
        AnimationController controller = CreateController(LoadModel(lyingBind ? LyingBind : Quaternion.Identity, Motion.Straight, new Vector3(0.5f, 0.9f, 0.3f)), Playback.Loop, RootMotionMode.Observe);
        BoneTransform previous = controller.OutputPose.GetTransform(0);

        for (int step = 0; step < 45; step++)
        {
            float turnsBefore = Turns(controller, Playback.Loop);
            controller.Update(StepSeconds);
            BoneTransform current = controller.OutputPose.GetTransform(0);

            RootMotionDelta delta = controller.ConsumeRootMotionDelta();

            Vector3 stride = new Vector3(0f, 0f, -3f) * (Turns(controller, Playback.Loop) - turnsBefore);
            AssertSamePlace(current.Translation - previous.Translation + stride, delta.Translation);
            AssertSameRotation(Quaternion.Identity, delta.Rotation);
            previous = current;
        }
    }

    [Fact]
    public void AClipHeldAsideOfItsBind_KeepsItsPath()
    {
        // The root is turned by 30 degrees from its bind during the whole clip: a sidestep, not a turn.
        SkeletonDefinition skeleton = LoadModel(LyingBind, Motion.Straight).SkeletonDefinition;
        Quaternion held = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(30f)) * LyingBind;
        var clip = new AnimationClip("Side", skeleton,
        [
            new JointAnimationTrack(0,
                new Vector3AnimationTrack([new AnimationKeyframe<Vector3>(0f, Vector3.Zero), new AnimationKeyframe<Vector3>(1f, new Vector3(0f, 0f, -3f))]),
                new QuaternionAnimationTrack([new AnimationKeyframe<Quaternion>(0f, held)]),
                null),
        ], 1f);
        var controller = new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
        controller.Play(clip);

        controller.Update(0.25f);
        controller.Update(0.25f);

        Assert.Equal(new Vector3(0f, 0f, -0.75f), controller.ConsumeRootMotionDelta().Translation);
    }

    [Fact]
    public void ATurningRootWithoutBindRotation_GivesTheSameTurnAsBefore()
    {
        AnimationController controller = CreateController(LoadModel(Quaternion.Identity, Motion.Arc), Playback.Once, RootMotionMode.Observe);
        Quaternion previous = controller.OutputPose.GetTransform(0).Rotation;

        for (int step = 0; step < 25; step++)
        {
            controller.Update(StepSeconds);
            Quaternion current = controller.OutputPose.GetTransform(0).Rotation;

            Assert.Equal(Quaternion.Normalize(Quaternion.Inverse(previous) * current), controller.ConsumeRootMotionDelta().Rotation);
            previous = current;
        }
    }

    [Fact]
    public void ASeek_LeavesTheMoveAheadOfTheCharacter()
    {
        AnimationController controller = CreateController(LoadModel(LyingBind, Motion.Arc), Playback.Once, RootMotionMode.Apply);

        controller.Seek(0.5f);
        controller.Update(StepSeconds);

        // The character did not turn during the seek, so the arc goes on from the way it faces, not from the way of the clip.
        Vector3 translation = controller.ConsumeRootMotionDelta().Translation;
        Assert.InRange(MathF.Abs(translation.X), 0f, 0.01f);
        Assert.Equal(-MathF.PI * StepSeconds, translation.Z, 0.001f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATurningRootWithABindRotation_AllocatesNothing(bool applyRotation)
    {
        CreateBridgedEntity(applyRotation, out CharacterControllerRootMotionBridgeComponent bridge);
        AnimationController controller = CreateController(LoadModel(LyingBind, Motion.Arc, new Vector3(0.5f, 0.9f, 0.3f)), Playback.Loop, RootMotionMode.Apply);
        for (int step = 0; step < 100; step++)
        {
            controller.Update(StepSeconds);
            bridge.ApplyRootMotionDelta(controller.ConsumeRootMotionDelta());
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            controller.Update(StepSeconds);
            bridge.ApplyRootMotionDelta(controller.ConsumeRootMotionDelta());
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static AnimationController CreateController(RiggedModel model, Playback playback, RootMotionMode mode)
    {
        AnimationClip clip = Assert.Single(model.AnimationClips);
        var controller = new AnimationController(model.SkeletonDefinition) { RootMotionMode = mode };
        if (playback == Playback.Layer)
        {
            controller.Play(new AnimationClip("Still", model.SkeletonDefinition, [], 1f));
            controller.SetLayerAnimation(0, clip, weight: 0.5f, loop: false);
        }
        else if (playback == Playback.Graph)
        {
            controller.PlayGraph(new AnimationClipNode(clip, false));
        }
        else
        {
            float speed = playback switch
            {
                Playback.Reverse => -1f,
                Playback.ZeroSpeed => 0f,
                _ => 1f,
            };
            controller.Play(clip, loop: playback is Playback.Loop or Playback.Reverse, speed);
        }

        return controller;
    }

    private static AnimationController CreateSwayingController(Quaternion bind, Vector3 place, int seconds, float phase, float mean, float yaw, float pitch, float roll, float speedPart)
    {
        const int keysPerSecond = 60;
        var skeleton = new SkeletonDefinition([new SkeletonJointDefinition("Root", -1, new BoneTransform(place, bind, Vector3.One), Matrix.Identity, 0)]);
        var translations = new AnimationKeyframe<Vector3>[seconds * keysPerSecond + 1];
        var rotations = new AnimationKeyframe<Quaternion>[translations.Length];
        for (int index = 0; index < translations.Length; index++)
        {
            float time = index / (float)keysPerSecond;
            float sway = MathF.Sin(index % keysPerSecond / (float)keysPerSecond * MathHelper.TwoPi + phase);
            Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(mean + yaw * sway))
                * Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.ToRadians(pitch * sway))
                * Quaternion.CreateFromAxisAngle(Vector3.Backward, MathHelper.ToRadians(roll * sway));
            translations[index] = new AnimationKeyframe<Vector3>(time, place + SwayingPlace(time, phase, speedPart));
            rotations[index] = new AnimationKeyframe<Quaternion>(time, turn * bind);
        }

        var clip = new AnimationClip("Sway", skeleton, [new JointAnimationTrack(0, new Vector3AnimationTrack(translations), new QuaternionAnimationTrack(rotations), null)], seconds);
        var controller = new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
        controller.Play(clip, loop: false);
        return controller;
    }

    private static Vector3 SwayingPlace(float time, float phase, float speedPart)
    {
        return new Vector3(0f, 0f, -1.5f * (time - speedPart * MathF.Cos(time % 1f * MathHelper.TwoPi + phase) / MathHelper.TwoPi));
    }

    private static float Turns(AnimationController controller, Playback playback)
    {
        return playback is Playback.Loop or Playback.Reverse
            ? MathF.Floor(controller.CurrentState!.TimeSeconds / controller.CurrentState.Clip.LoopPeriodSeconds)
            : 0f;
    }

    private static (BoneTransform Start, BoneTransform End) Ends(RiggedModel model)
    {
        AnimationClip clip = Assert.Single(model.AnimationClips);
        var pose = model.SkeletonDefinition.CreateLocalBindPose();
        new AnimationClipSampler().Sample(clip, 0f, pose, false);
        BoneTransform start = pose.GetTransform(0);
        new AnimationClipSampler().Sample(clip, clip.DurationSeconds, pose, false);
        return (start, pose.GetTransform(0));
    }

    private static Vector3 Stride(RiggedModel model)
    {
        (BoneTransform start, BoneTransform end) = Ends(model);
        return end.Translation - start.Translation;
    }

    /// <summary>Moves a root pose of the clip by the rigid motion that takes its start to its end, once per whole turn played.</summary>
    private static void CarryByWholeTurns(RiggedModel model, AnimationController controller, Playback playback, ref Vector3 place, ref Quaternion rotation)
    {
        int turns = (int)Turns(controller, playback);
        if (turns == 0)
        {
            return;
        }

        (BoneTransform start, BoneTransform end) = Ends(model);
        Quaternion turn = Quaternion.Normalize(end.Rotation * Quaternion.Inverse(start.Rotation));
        Vector3 shift = end.Translation - Vector3.Transform(start.Translation, turn);
        for (int index = 0; index < Math.Abs(turns); index++)
        {
            if (turns > 0)
            {
                place = Vector3.Transform(place, turn) + shift;
                rotation = turn * rotation;
            }
            else
            {
                place = Vector3.Transform(place - shift, Quaternion.Inverse(turn));
                rotation = Quaternion.Inverse(turn) * rotation;
            }
        }
    }

    private static void ChangePlayback(RiggedModel model, Playback playback, AnimationController controller, int step)
    {
        if (playback == Playback.Pause && step == 10)
        {
            controller.Pause();
        }
        else if (playback == Playback.Pause && step == 20)
        {
            controller.Resume();
        }
        else if (step == 10 && playback is Playback.CrossFade or Playback.Inertialize)
        {
            var settings = new AnimationCrossFadeSettings
            {
                TransitionMode = playback == Playback.Inertialize ? AnimationTransitionMode.Inertialize : AnimationTransitionMode.CrossFade,
            };
            controller.CrossFade(new AnimationClip("Still", model.SkeletonDefinition, [], 1f), 0.4f, settings);
        }
    }

    private static Entity CreateBridgedEntity(bool applyRotation, out CharacterControllerRootMotionBridgeComponent bridge)
    {
        var entity = new Entity { RootComponent = new RootSceneComponent() };
        entity.AddComponent(new CharacterControllerComponent { Settings = new CharacterControllerSettings { Gravity = 0f } });
        bridge = new CharacterControllerRootMotionBridgeComponent { ApplyRotation = applyRotation };
        entity.AddComponent(bridge);
        return entity;
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        // Two axes: one alone would not see a turn about itself.
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.Up, expected), Vector3.Transform(Vector3.Up, actual)), 0f, 1e-3f);
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.Right, expected), Vector3.Transform(Vector3.Right, actual)), 0f, 1e-3f);
    }

    private static void AssertSamePlace(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0f, 1e-3f);
    }

    /// <summary>
    /// One second: 3 along -Z, a turn of 90 degrees about the vertical axis of the model, or a quarter of a circle of radius 2 walked
    /// facing ahead (-Z at the start).
    /// </summary>
    private static RiggedModel LoadModel(Quaternion bind, Motion motion, Vector3 bindTranslation = default)
    {
        const int keyCount = 65;
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        for (int index = 0; index < keyCount; index++)
        {
            writer.Write(index / 64f);
        }

        for (int index = 0; index < keyCount; index++)
        {
            float angle = motion == Motion.Straight ? 0f : index / 64f * MathHelper.PiOver2;
            Quaternion rotation = motion == Motion.Straight ? bind : Quaternion.CreateFromAxisAngle(Vector3.Up, angle) * bind;
            writer.Write(rotation.X);
            writer.Write(rotation.Y);
            writer.Write(rotation.Z);
            writer.Write(rotation.W);
        }

        for (int index = 0; index < keyCount; index++)
        {
            float time = index / 64f;
            Vector3 position = bindTranslation + motion switch
            {
                Motion.Straight => new Vector3(0f, 0f, -3f * time),
                Motion.Arc => new Vector3(MathF.Cos(time * MathHelper.PiOver2) - 1f, 0f, -MathF.Sin(time * MathHelper.PiOver2)) * 2f,
                _ => Vector3.Zero,
            };
            writer.Write(position.X);
            writer.Write(position.Y);
            writer.Write(position.Z);
        }

        byte[] buffer = bytes.ToArray();
        JObject gltf = JObject.FromObject(new
        {
            asset = new { version = "2.0" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new[] { new { name = "Armature", rotation = new[] { bind.X, bind.Y, bind.Z, bind.W }, translation = new[] { bindTranslation.X, bindTranslation.Y, bindTranslation.Z } } },
            buffers = new[] { new { byteLength = buffer.Length, uri = "data:application/octet-stream;base64," + Convert.ToBase64String(buffer) } },
            bufferViews = new[]
            {
                new { buffer = 0, byteOffset = 0, byteLength = keyCount * 4 },
                new { buffer = 0, byteOffset = keyCount * 4, byteLength = keyCount * 16 },
                new { buffer = 0, byteOffset = keyCount * 20, byteLength = keyCount * 12 },
            },
            accessors = new object[]
            {
                new { bufferView = 0, componentType = 5126, count = keyCount, type = "SCALAR", min = new[] { 0f }, max = new[] { 1f } },
                new { bufferView = 1, componentType = 5126, count = keyCount, type = "VEC4" },
                new { bufferView = 2, componentType = 5126, count = keyCount, type = "VEC3" },
            },
            animations = new[]
            {
                new
                {
                    name = "Turn",
                    samplers = new[] { new { input = 0, output = 1 }, new { input = 0, output = 2 } },
                    channels = new[]
                    {
                        new { sampler = 0, target = new { node = 0, path = "rotation" } },
                        new { sampler = 1, target = new { node = 0, path = "translation" } },
                    },
                },
            },
        });

        string path = Path.Combine(AppContext.BaseDirectory, $"root-motion-{Guid.NewGuid():N}.gltf");
        File.WriteAllText(path, gltf.ToString());
        try
        {
            RiggedModel model = new GltfRiggedModelReader().LoadAsset(path);
            Assert.NotNull(model);
            return model;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class RootSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new RootSceneComponent();
    }
}
