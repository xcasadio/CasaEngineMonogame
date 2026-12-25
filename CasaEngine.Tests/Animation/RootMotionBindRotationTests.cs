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
/// The rotation of a root motion delta when the root joint has a bind rotation (ADR-0495). The clips come from a glTF file read by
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
        Layer,
    }

    [Theory]
    [InlineData(Playback.Once, 0f)]
    [InlineData(Playback.Once, 90f)]
    [InlineData(Playback.Loop, 90f)]
    [InlineData(Playback.CrossFade, 90f)]
    [InlineData(Playback.Layer, 90f)]
    public void ATurningRootWithABindRotation_KeepsThePostureOfTheClip(Playback playback, float facingDegrees)
    {
        RiggedModel model = LoadTurningModel(LyingBind);
        AnimationController observed = CreateController(model, playback, RootMotionMode.Observe);
        AnimationController applied = CreateController(model, playback, RootMotionMode.Apply);
        Quaternion start = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(facingDegrees));
        Quaternion previewed = start;
        Entity bridged = CreateBridgedEntity(out CharacterControllerRootMotionBridgeComponent bridge);
        bridged.RootComponent!.Orientation = start;

        for (int step = 0; step < 45; step++)
        {
            if (playback == Playback.CrossFade && step == 10)
            {
                var still = new AnimationClip("Still", model.SkeletonDefinition, [], 1f);
                observed.CrossFade(still, 0.4f);
                applied.CrossFade(still, 0.4f);
            }

            observed.Update(StepSeconds);
            applied.Update(StepSeconds);
            RootMotionDelta delta = applied.ConsumeRootMotionDelta();
            previewed = Quaternion.Normalize(previewed * delta.Rotation);
            bridge.ApplyRootMotionDelta(delta);

            Quaternion expected = start * observed.OutputPose.GetTransform(0).Rotation;
            Quaternion kept = applied.OutputPose.GetTransform(0).Rotation;
            AssertSameRotation(expected, previewed * kept);
            AssertSameRotation(expected, bridged.RootComponent.Orientation * kept);
        }
    }

    [Fact]
    public void ARootWithoutBindRotation_GivesTheSameDeltaAsBefore()
    {
        RiggedModel model = LoadTurningModel(Quaternion.Identity);
        AnimationController controller = CreateController(model, Playback.Once, RootMotionMode.Observe);
        BoneTransform previous = controller.OutputPose.GetTransform(0);

        for (int step = 0; step < 25; step++)
        {
            controller.Update(StepSeconds);
            BoneTransform current = controller.OutputPose.GetTransform(0);

            RootMotionDelta delta = controller.ConsumeRootMotionDelta();

            Assert.Equal(Quaternion.Normalize(Quaternion.Inverse(previous.Rotation) * current.Rotation), delta.Rotation);
            Assert.Equal(current.Translation - previous.Translation, delta.Translation);
            previous = current;
        }
    }

    [Fact]
    public void ARootWithABindRotation_KeepsTheTranslationOfTheModel()
    {
        AnimationController controller = CreateController(LoadTurningModel(LyingBind), Playback.Once, RootMotionMode.Apply);

        controller.Update(0.25f);

        Vector3 translation = controller.ConsumeRootMotionDelta().Translation;
        Assert.Equal(0f, translation.X, 5);
        Assert.Equal(0f, translation.Y, 5);
        Assert.Equal(-0.75f, translation.Z, 5);
    }

    [Fact]
    public void ATurningRootWithABindRotation_AllocatesNothing()
    {
        AnimationController controller = CreateController(LoadTurningModel(LyingBind), Playback.Loop, RootMotionMode.Apply);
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

    private static Entity CreateBridgedEntity(out CharacterControllerRootMotionBridgeComponent bridge)
    {
        var entity = new Entity { RootComponent = new RootSceneComponent() };
        entity.AddComponent(new CharacterControllerComponent { Settings = new CharacterControllerSettings { Gravity = 0f } });
        bridge = new CharacterControllerRootMotionBridgeComponent { ApplyRotation = true };
        entity.AddComponent(bridge);
        return entity;
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        // Two axes: one alone would not see a turn about itself.
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.Up, expected), Vector3.Transform(Vector3.Up, actual)), 0f, 1e-3f);
        Assert.InRange(Vector3.Distance(Vector3.Transform(Vector3.Right, expected), Vector3.Transform(Vector3.Right, actual)), 0f, 1e-3f);
    }

    /// <summary>One second: the root turns by 90 degrees about the vertical axis of the model and moves by 3 along -Z.</summary>
    private static RiggedModel LoadTurningModel(Quaternion bind)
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
            Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.Up, index / 64f * MathHelper.PiOver2) * bind;
            writer.Write(rotation.X);
            writer.Write(rotation.Y);
            writer.Write(rotation.Z);
            writer.Write(rotation.W);
        }

        for (int index = 0; index < keyCount; index++)
        {
            writer.Write(0f);
            writer.Write(0f);
            writer.Write(index / 64f * -3f);
        }

        byte[] buffer = bytes.ToArray();
        JObject gltf = JObject.FromObject(new
        {
            asset = new { version = "2.0" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new[] { new { name = "Armature", rotation = new[] { bind.X, bind.Y, bind.Z, bind.W } } },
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
