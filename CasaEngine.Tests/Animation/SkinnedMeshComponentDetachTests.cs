using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0250 (audit L31): <see cref="SkinnedMeshComponent.Detach"/> gives back the animation runtime (its morph vertex
/// buffers and the subscriptions to its events) and a re-entry builds it again, once.
/// The morph vertex buffers themselves cannot be observed here: they are created at the first upload to a
/// <c>GraphicsDevice</c>, which these headless tests do not have. What is observed is the runtime: released by the
/// component (<see cref="SkinnedMeshComponent.CurrentModelPose"/>, its events) and disposed through the same path.
/// </summary>
public class SkinnedMeshComponentDetachTests
{
    [Fact]
    public void Detach_ReleasesTheAnimationRuntimeAndItsSubscriptions()
    {
        var component = CreateEnteredComponent(out _, out _);
        var runtime = TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime");

        Assert.NotNull(runtime);
        Assert.NotNull(component.CurrentModelPose);
        Assert.Equal(1, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.PosePostProcessing)));
        Assert.Equal(1, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.AnimationEventTriggered)));

        component.Detach();

        Assert.Null(TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime"));
        Assert.Null(component.CurrentModelPose);
        Assert.Equal(0, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.PosePostProcessing)));
        Assert.Equal(0, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.AnimationEventTriggered)));
        Assert.Null(component.Owner);
    }

    [Fact]
    public void ReEntryAfterDetach_BuildsANewRuntime_SubscribedOnce()
    {
        var component = CreateEnteredComponent(out var entity, out var world);
        var firstRuntime = TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime");

        component.Detach();
        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world);

        var secondRuntime = TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime");
        Assert.NotNull(secondRuntime);
        Assert.NotSame(firstRuntime, secondRuntime);
        Assert.NotNull(component.CurrentModelPose);
        Assert.Equal(1, CountSubscribers(secondRuntime, nameof(SkinnedMeshAnimationRuntime.PosePostProcessing)));
        Assert.Equal(1, CountSubscribers(secondRuntime, nameof(SkinnedMeshAnimationRuntime.AnimationEventTriggered)));
        Assert.Equal(0, CountSubscribers(firstRuntime, nameof(SkinnedMeshAnimationRuntime.PosePostProcessing)));
    }

    [Fact]
    public void ARepeatedInitializeWithWorld_KeepsASingleRuntimeSubscribedOnce()
    {
        var component = CreateEnteredComponent(out _, out var world);

        component.InitializeWithWorld(world);

        var runtime = TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime");
        Assert.NotNull(runtime);
        Assert.Equal(1, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.PosePostProcessing)));
        Assert.Equal(1, CountSubscribers(runtime, nameof(SkinnedMeshAnimationRuntime.AnimationEventTriggered)));
    }

    [Fact]
    public void ASecondDetach_DoesNotThrow()
    {
        var component = CreateEnteredComponent(out _, out _);

        component.Detach();

        var exception = Record.Exception(component.Detach);
        Assert.Null(exception);
        Assert.Null(TestReflection.GetField<SkinnedMeshAnimationRuntime>(typeof(SkinnedMeshComponent), component, "_animationRuntime"));
    }

    private static SkinnedMeshComponent CreateEnteredComponent(out Entity entity, out World world)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField.SetValue(game, new GameComponentCollection());

        world = new World();
        var worldGameField = typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(worldGameField);
        worldGameField.SetValue(world, game);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(CreateRiggedModel());

        // No asset id: the mesh is set by code, as a game does, so no asset manager is needed.
        var component = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        entity = new Entity();
        entity.RootComponent = component;
        entity.InitializeWithWorld(world);
        return component;
    }

    private static int CountSubscribers(SkinnedMeshAnimationRuntime runtime, string eventName)
    {
        var field = typeof(SkinnedMeshAnimationRuntime).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var handler = (Delegate)field.GetValue(runtime);
        return handler?.GetInvocationList().Length ?? 0;
    }

    /// <summary>A two-joint rig, one node per joint (same names and order), as <see cref="RiggedModel.OverrideRuntimeAnimationAssets"/> requires.</summary>
    private static RiggedModel CreateRiggedModel()
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition("Child", 0, new BoneTransform(new Vector3(0f, 1f, 0f), Quaternion.Identity, Vector3.One), Matrix.Identity),
            });

        var riggedModel = new RiggedModel();
        var names = new[] { "Root", "Child" };
        RiggedModel.RiggedModelNode parent = null;
        for (var nodeIndex = 0; nodeIndex < names.Length; nodeIndex++)
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = names[nodeIndex],
                IsTheRootNode = nodeIndex == 0,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = nodeIndex,
                BindLocalTransformMg = Matrix.Identity,
                LocalTransformMg = Matrix.Identity,
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
            };
            parent?.Children.Add(node);

            riggedModel.FlatListToAllNodes.Add(node);
            riggedModel.FlatListToBoneNodes.Add(node);
            if (nodeIndex == 0)
            {
                riggedModel.RootNodeOfTree = node;
                riggedModel.FirstRealBoneInTree = node;
            }

            parent = node;
        }

        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = names.Length;
        riggedModel.NumberOfNodesInUse = names.Length;
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, Array.Empty<AnimationClip>());
        return riggedModel;
    }
}
