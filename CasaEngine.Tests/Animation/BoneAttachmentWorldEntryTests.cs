using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// A skinned mesh that loads its model when it enters a world creates its animation runtime before its child components enter:
/// a <see cref="BoneAttachmentComponent"/> under it reads the pose of the mesh at its own entry, and never finds it missing.
/// </summary>
public class BoneAttachmentWorldEntryTests
{
    private static readonly Guid SkinnedMeshId = Guid.Parse("b0a7c4e1-5d2f-4c3a-9e8b-7f6a5d4c3b2a");
    private static readonly Guid OtherSkinnedMeshId = Guid.Parse("c1b8d5f2-6e30-4d4b-8f9c-806b5e4d3c2b");

    private sealed class RigLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => CreateSkinnedMesh();

        public bool IsFileSupported(string fileName) => true;
    }

    [Fact]
    public void AnAttachmentUnderAMeshLoadedAtEntry_FindsThePoseOfTheMeshWhenItEnters()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMeshAssetId = SkinnedMeshId, LocalPosition = new Vector3(1f, 2f, -4f) };
        var attachment = new BoneAttachmentComponent { Name = $"Entry-{Guid.NewGuid():N}", BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        var entity = new Entity { Name = "Actor", RootComponent = mesh };

        var logger = new BoneAttachmentLogicPoseTests.AttachmentLogger(attachment.Name);
        Logs.AddLogger(logger);
        try
        {
            entity.InitializeWithWorld(CreateWorld());
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        // Status only tells the last read: an early read without a pose would leave a warning.
        Assert.Empty(logger.Entries);

        // The entry of the attachment read its world matrix (SceneComponent.InitializeWithWorld): the pose was there.
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        Assert.NotNull(mesh.CurrentModelPose);
        _ = attachment.WorldMatrixWithScale;
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
    }

    [Fact]
    public void AnotherAssetChosenInTheWorld_DoesNotMakeTheChildrenEnterAgain()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMeshAssetId = SkinnedMeshId };
        var attachment = new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone };
        var held = new EntryCountingComponent();
        attachment.AddChildComponent(held);
        mesh.AddChildComponent(attachment);
        var entity = new Entity { Name = "Actor", RootComponent = mesh };
        entity.InitializeWithWorld(CreateWorld());
        entity.CompleteEntry();
        var firstModel = mesh.SkinnedMesh;

        mesh.SkinnedMeshAssetId = OtherSkinnedMeshId;

        Assert.NotSame(firstModel, mesh.SkinnedMesh);
        Assert.Equal(1, held.EntryCount);
        _ = attachment.WorldMatrixWithScale;
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
    }

    private sealed class EntryCountingComponent : SceneComponent
    {
        public int EntryCount { get; private set; }

        public override EntityComponent Clone() => new EntryCountingComponent();

        public override void InitializeWithWorld(World world)
        {
            EntryCount++;
            base.InitializeWithWorld(world);
        }
    }

    private static World CreateWorld()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SkinnedMeshId] = new AssetInfo(SkinnedMeshId) { Name = "rig", FileName = "rig.model" },
            [OtherSkinnedMeshId] = new AssetInfo(OtherSkinnedMeshId) { Name = "other rig", FileName = "other-rig.model" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(SkinnedMesh), new RigLoader());

        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(game, new GameComponentCollection());
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);

        var world = new World();
        SetBackingField(world, nameof(World.Game), game);
        return world;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
