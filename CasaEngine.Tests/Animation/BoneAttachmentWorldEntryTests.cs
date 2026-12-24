using System.Reflection;
using System.Runtime.CompilerServices;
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

    private sealed class RigLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => CreateSkinnedMesh();

        public bool IsFileSupported(string fileName) => true;
    }

    [Fact]
    public void AnAttachmentUnderAMeshLoadedAtEntry_FindsThePoseOfTheMeshWhenItEnters()
    {
        var mesh = new SkinnedMeshComponent { SkinnedMeshAssetId = SkinnedMeshId, LocalPosition = new Vector3(1f, 2f, -4f) };
        var attachment = new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone };
        mesh.AddChildComponent(attachment);
        var entity = new Entity { Name = "Actor", RootComponent = mesh };

        entity.InitializeWithWorld(CreateWorld());

        // The entry of the attachment read its world matrix (SceneComponent.InitializeWithWorld): the pose was there.
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
        Assert.NotNull(mesh.CurrentModelPose);
        _ = attachment.WorldMatrixWithScale;
        Assert.Equal(BoneAttachmentStatus.FollowingBone, attachment.Status);
    }

    private static World CreateWorld()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SkinnedMeshId] = new AssetInfo(SkinnedMeshId) { Name = "rig", FileName = "rig.model" },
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
