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
    }

    public static TheoryData<Playback, Motion, bool, bool, float> MotionCases()
    {
        var cases = new TheoryData<Playback, Motion, bool, bool, float>();
        foreach (Playback playback in Enum.GetValues<Playback>())
        {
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
            if (step == 10)
            {
                StartTransition(model, playback, observed);
                StartTransition(model, playback, applied);
            }

            observed.Update(StepSeconds);
            applied.Update(StepSeconds);
            RootMotionDelta delta = applied.ConsumeRootMotionDelta();
            previewPosition += AnimationClipPreviewPanel.GetRootMotionTranslation(delta.Translation, new Vector3(scale), previewOrientation);
            previewOrientation = Quaternion.Normalize(previewOrientation * delta.Rotation);
            bridge.ApplyRootMotionDelta(delta);

            BoneTransform clip = observed.OutputPose.GetTransform(0);
            BoneTransform kept = applied.OutputPose.GetTransform(0);
            Quaternion expectedRotation = start * clip.Rotation;
            Vector3 expectedPlace = Vector3.Transform(clip.Translation, start);
            AssertSameRotation(expectedRotation, previewOrientation * kept.Rotation);
            AssertSamePlace(expectedPlace * scale, previewPosition + Vector3.Transform(kept.Translation * scale, previewOrientation));
            AssertSameRotation(expectedRotation, bridged.RootComponent.Orientation * kept.Rotation);
            AssertSamePlace(expectedPlace, bridged.RootComponent.Position + Vector3.Transform(kept.Translation, bridged.RootComponent.Orientation));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBridgeWithoutRotation_MovesTheWayTheEntityFaces(bool lyingBind)
    {
        AnimationController controller = CreateController(LoadModel(lyingBind ? LyingBind : Quaternion.Identity, Motion.Arc), Playback.Once, RootMotionMode.Apply);
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        Entity entity = CreateBridgedEntity(applyRotation: false, out CharacterControllerRootMotionBridgeComponent bridge);
        entity.RootComponent!.Orientation = start;

        for (int step = 0; step < 30; step++)
        {
            controller.Update(StepSeconds);
            bridge.ApplyRootMotionDelta(controller.ConsumeRootMotionDelta());
        }

        // The arc, 3.14 long, is walked straight ahead: the entity faces -X and does not turn. Each step of an arc leaves the
        // facing by half the angle of the step, 1.5 degrees.
        AssertSameRotation(start, entity.RootComponent.Orientation);
        Assert.Equal(-MathF.PI, entity.RootComponent.Position.X, 0.01f);
        Assert.InRange(MathF.Abs(entity.RootComponent.Position.Z), 0f, 0.1f);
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
            controller.Update(StepSeconds);
            BoneTransform current = controller.OutputPose.GetTransform(0);

            RootMotionDelta delta = controller.ConsumeRootMotionDelta();

            Assert.Equal(current.Translation - previous.Translation, delta.Translation);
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

    [Fact]
    public void ATurningRootWithABindRotation_AllocatesNothing()
    {
        AnimationController controller = CreateController(LoadModel(LyingBind, Motion.Arc, new Vector3(0.5f, 0.9f, 0.3f)), Playback.Loop, RootMotionMode.Apply);
        for (int step = 0; step < 100; step++)
        {
            controller.Update(StepSeconds);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            controller.Update(StepSeconds);
            controller.ConsumeRootMotionDelta();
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
        else
        {
            controller.Play(clip, loop: playback == Playback.Loop);
        }

        return controller;
    }

    private static void StartTransition(RiggedModel model, Playback playback, AnimationController controller)
    {
        if (playback is Playback.CrossFade or Playback.Inertialize)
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
