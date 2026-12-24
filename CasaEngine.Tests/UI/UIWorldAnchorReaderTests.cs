using CasaEngine.Core.Time;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.UI;

/// <summary>
/// Reads the target of an element attached to the world (ADR-0435) in a real world: the pose it is drawn with, what is only
/// not ready yet, and what is lost. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIWorldAnchorReaderTests : IDisposable
{
    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0]));
    private long _frame;

    private World World => _rig.World;

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void AFixedPoint_IsAlwaysReady()
    {
        var reader = Bind(UIWorldAnchor.AtPoint(new Vector3(1, 2, 3)));

        AssertReady(reader, new Vector3(1, 2, 3));
    }

    [Fact]
    public void AnEntity_IsReadAtItsRoot_PlusTheOffsetInTheAxesOfTheWorld()
    {
        var entity = AddEntity(new Vector3(10, 0, 0));
        entity.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        var reader = Bind(UIWorldAnchor.Follow(entity, new Vector3(0, 2, 0)));

        AssertReady(reader, new Vector3(10, 2, 0));

        entity.RootComponent.LocalPosition = new Vector3(20, 0, 0);
        AssertReady(reader, new Vector3(20, 2, 0));
    }

    [Fact]
    public void InARenderScope_TheEntityAndTheBoneAreReadAtTheirDrawnPose_AndOutsideAtTheirLogicOne()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = NewMesh() };
        var entity = AddEntity(Vector3.Zero, mesh);
        var clock = World.RuntimeSystems.CreateRenderInterpolationClock(0.1);
        clock.AdvancesWithWorld = false;
        mesh.AttachRenderInterpolation(clock);
        clock.Commit();
        UpdateWorld();
        clock.Advance(0.1);
        mesh.LocalPosition = new Vector3(10, 0, 0);
        clock.Commit();
        UpdateWorld();
        clock.Advance(0.025);

        var root = Bind(UIWorldAnchor.Follow(entity));
        var bone = Bind(UIWorldAnchor.FollowBone(entity, "Head"));

        AssertReady(root, new Vector3(10, 0, 0));
        AssertReady(bone, new Vector3(10, 5, 0));

        clock.OpenRenderScope();
        try
        {
            AssertReady(root, new Vector3(2.5f, 0, 0));
            AssertReady(bone, new Vector3(2.5f, 5, 0));
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void ABoneWhoseDrawnPoseIsNotThereYet_IsNotReady_AndTheAnchorHolds()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = NewMesh() };
        var entity = AddEntity(Vector3.Zero, mesh);
        var clock = new RenderInterpolationClock(0.1, captureSkinnedPosesSynchronously: true);
        var reader = Bind(UIWorldAnchor.FollowBone(entity, "Head"));
        mesh.AttachRenderInterpolation(clock);
        mesh.ReleaseSynchronousRenderPose();

        clock.OpenRenderScope();
        Assert.Equal(UIWorldAnchorState.NotReady, reader.Read(out _));
        clock.CloseRenderScope();

        AssertReady(reader, new Vector3(0, 5, 0));
    }

    [Fact]
    public void AChildEntity_IsFollowed()
    {
        var parent = AddEntity(new Vector3(10, 0, 0));
        var child = NewEntity(new Vector3(0, 3, 0));
        parent.AddChild(child);

        AssertReady(Bind(UIWorldAnchor.Follow(child)), new Vector3(10, 3, 0));
    }

    [Fact]
    public void AnEntityWaitingToEnter_IsNotReady_ThenFollowed()
    {
        var entity = NewEntity(new Vector3(4, 0, 0));
        World.AddEntity(entity);
        var reader = Bind(UIWorldAnchor.Follow(entity));

        Assert.Equal(UIWorldAnchorState.NotReady, reader.Read(out _));

        UpdateWorld();
        AssertReady(reader, new Vector3(4, 0, 0));
    }

    [Fact]
    public void ADestroyedEntity_IsLost_BeforeAndAfterItLeaves()
    {
        var entity = AddEntity(Vector3.Zero);
        var reader = Bind(UIWorldAnchor.Follow(entity));

        World.RemoveEntity(entity);
        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));

        UpdateWorld();
        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));
    }

    [Fact]
    public void AnEntityThatLeftAndCameBack_BetweenTwoReads_IsLost()
    {
        var first = AddEntity(Vector3.Zero);
        var second = AddEntity(Vector3.Zero);
        var child = NewEntity(Vector3.Zero);
        first.AddChild(child);
        var reader = Bind(UIWorldAnchor.Follow(child));

        first.RemoveChild(child);
        second.AddChild(child);

        Assert.Equal(EntityWorldPhase.Entered, child.WorldPhase);
        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));
        AssertReady(Bind(UIWorldAnchor.Follow(child)), Vector3.Zero);
    }

    [Fact]
    public void TheChildOfAnEntityThatLeaves_IsLost()
    {
        var parent = AddEntity(Vector3.Zero);
        var child = NewEntity(Vector3.Zero);
        parent.AddChild(child);
        var reader = Bind(UIWorldAnchor.Follow(child));

        World.RemoveEntity(parent);
        UpdateWorld();

        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));
    }

    [Fact]
    public void AnEntityRebuiltInPlace_IsStillFollowed()
    {
        var entity = AddEntity(new Vector3(7, 0, 0));
        var reader = Bind(UIWorldAnchor.Follow(entity));
        long token = entity.EntryToken;

        entity.InitializeWithWorld(World);

        Assert.NotEqual(token, entity.EntryToken);
        AssertReady(reader, new Vector3(7, 0, 0));
    }

    [Fact]
    public void AMissingBone_OfALoadedSkeleton_IsRefused_NamingTheBoneAndTheEntity_AndKeepsTheFormerAnchor()
    {
        var entity = AddEntity(new Vector3(1, 0, 0), new SkinnedMeshComponent { SkinnedMesh = NewMesh() });
        var reader = Bind(UIWorldAnchor.Follow(entity));

        var error = Assert.Throws<InvalidOperationException>(() => reader.Bind(UIWorldAnchor.FollowBone(entity, "Tail")));

        Assert.Contains("'Tail'", error.Message);
        Assert.Contains($"'{entity.Name}'", error.Message);
        AssertReady(reader, new Vector3(1, 0, 0));
    }

    [Fact]
    public void ABoneOfAnEnteredEntityWithoutASkinnedMesh_IsRefused()
    {
        var entity = AddEntity(Vector3.Zero);

        Assert.Throws<InvalidOperationException>(() => new UIWorldAnchorReader().Bind(UIWorldAnchor.FollowBone(entity, "Head")));
    }

    [Theory]
    [InlineData("Head", true)]
    [InlineData("Tail", false)]
    public void ASkeletonLoadedAfterTheBinding_GivesTheBone_OrSaysItIsMissing(string bone, bool isFound)
    {
        var mesh = new SkinnedMeshComponent();
        var reader = Bind(UIWorldAnchor.FollowBone(AddEntity(Vector3.Zero, mesh), bone));
        Assert.Equal(UIWorldAnchorState.NotReady, reader.Read(out _));

        mesh.SkinnedMesh = NewMesh();

        if (isFound)
        {
            AssertReady(reader, new Vector3(0, 5, 0));
        }
        else
        {
            Assert.Equal(UIWorldAnchorState.BoneMissing, reader.Read(out _));
        }
    }

    [Fact]
    public void AMeshOnAnotherSkeleton_IsLost()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = NewMesh() };
        var reader = Bind(UIWorldAnchor.FollowBone(AddEntity(Vector3.Zero, mesh), "Head"));
        AssertReady(reader, new Vector3(0, 5, 0));

        mesh.SkinnedMesh = NewMesh();

        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));
    }

    [Fact]
    public void AMeshPassedToAnotherEntity_IsLost()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = NewMesh() };
        var former = AddEntity(Vector3.Zero, mesh);
        var reader = Bind(UIWorldAnchor.FollowBone(former, "Head"));
        AssertReady(reader, new Vector3(0, 5, 0));

        former.RootComponent = new SkinnedMeshComponent();
        AddEntity(Vector3.Zero, mesh);

        Assert.Equal(UIWorldAnchorState.Lost, reader.Read(out _));
    }

    [Fact]
    public void ReadingAndBinding_AllocateNothing()
    {
        var entity = AddEntity(Vector3.Zero, new SkinnedMeshComponent { SkinnedMesh = NewMesh() });
        var reader = new UIWorldAnchorReader();
        BindAndRead(reader, entity, 2);

        long before = AllocationWindow.Start();
        BindAndRead(reader, entity, 100);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void BindAndRead(UIWorldAnchorReader reader, Entity entity, int count)
    {
        for (int i = 0; i < count; i++)
        {
            reader.Bind(UIWorldAnchor.Follow(entity));
            reader.Read(out _);
            reader.Bind(UIWorldAnchor.FollowBone(entity, "Head"));
            reader.Read(out _);
            reader.Release();
        }
    }

    private static UIWorldAnchorReader Bind(UIWorldAnchor anchor)
    {
        var reader = new UIWorldAnchorReader();
        reader.Bind(anchor);
        return reader;
    }

    private static void AssertReady(UIWorldAnchorReader reader, Vector3 expected)
    {
        Assert.Equal(UIWorldAnchorState.Ready, reader.Read(out var point));
        Assert.True(Vector3.Distance(expected, point) < 0.001f, $"Expected {expected}, read {point}.");
    }

    private void UpdateWorld() => World.Update(FrameTime.FromElapsedTime(1f / 60f, ++_frame));

    private static Entity NewEntity(Vector3 position, SceneComponent root = null)
    {
        root ??= new PointComponent();
        root.LocalPosition = position;
        return new Entity { Name = "Target", RootComponent = root };
    }

    private Entity AddEntity(Vector3 position, SceneComponent root = null)
    {
        var entity = NewEntity(position, root);
        World.AddEntity(entity);
        UpdateWorld();
        Assert.Equal(EntityWorldPhase.Entered, entity.WorldPhase);
        return entity;
    }

    /// <summary>Two joints, "Root" and "Head" five units above it, on a skeleton of its own. No clip: the pose is the bind pose.</summary>
    internal static SkinnedMesh NewMesh()
    {
        var head = Matrix.CreateTranslation(0, 5, 0);
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
                new SkeletonJointDefinition("Head", 0, new BoneTransform(new Vector3(0, 5, 0), Quaternion.Identity, Vector3.One), Matrix.Invert(head), 1),
            });

        var riggedModel = new RiggedModel();
        var root = AddNode(riggedModel, "Root", null, Matrix.Identity, Matrix.Identity);
        AddNode(riggedModel, "Head", root, head, Matrix.Invert(head));
        riggedModel.RootNodeOfTree = root;
        riggedModel.FirstRealBoneInTree = root;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, Array.Empty<AnimationClip>());

        var mesh = new SkinnedMesh();
        mesh.SetRiggedModel(riggedModel);
        return mesh;
    }

    private static RiggedModel.RiggedModelNode AddNode(RiggedModel model, string name, RiggedModel.RiggedModelNode parent, Matrix local, Matrix inverseBind)
    {
        var node = new RiggedModel.RiggedModelNode
        {
            Name = name,
            IsTheRootNode = parent == null,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = model.FlatListToAllNodes.Count,
            BindLocalTransformMg = local,
            LocalTransformMg = local,
            CombinedTransformMg = local,
            OffsetMatrixMg = inverseBind,
            Parent = parent,
        };
        parent?.Children.Add(node);
        model.FlatListToAllNodes.Add(node);
        model.FlatListToBoneNodes.Add(node);
        return node;
    }

    private sealed class PointComponent : SceneComponent
    {
        public override EntityComponent Clone() => new PointComponent();
    }
}
