#nullable enable
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The holds of the material preview on the textures of its material. No GPU: the image is a texture object that was
/// never created on a device, and no preview world is built. The asset catalogue is global state, so this class runs
/// in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialPreviewViewportTests : IDisposable
{
    private static readonly Guid TextureId = Guid.Parse("c4000000-0000-4000-8000-000000000001");
    private static readonly Guid ImageId = Guid.Parse("c4000000-0000-4000-8000-000000000002");

    public MaterialPreviewViewportTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(TextureId) { Name = "unit-texture", FileName = "unit-texture.texture" });
        AssetCatalog.AddInternal(new AssetInfo(ImageId) { Name = "unit-image", FileName = "unit-image.png" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    [Fact]
    public void ThreeEditsThenClose_GiveBackEveryHoldOnTheTexture()
    {
        var manager = new AssetContentManager();
        manager.RegisterAssetLoader(typeof(Texture), new TextureLoader());
        manager.RegisterAssetLoader(typeof(Texture2D), new ImageLoader());
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, manager);
        var material = new MaterialAsset("unlit-texture");
        material.SetPropertyValue("base_color_texture", MaterialValue.FromTextureId(TextureId));
        var preview = new MaterialPreviewViewport(null!, runtime);
        typeof(MaterialPreviewViewport).GetField("_materialAsset", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(preview, material);

        preview.RefreshMaterialAsset();
        preview.RefreshMaterialAsset();
        preview.RefreshMaterialAsset();

        Assert.Equal(1, HoldCount(manager, TextureId));

        preview.Dispose();

        Assert.Equal(0, HoldCount(manager, TextureId));
    }

    private static int HoldCount(AssetContentManager manager, Guid id)
    {
        var leases = (IDictionary)typeof(AssetContentManager)
            .GetField("_leases", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(manager)!;
        var lease = leases[id]!;
        return (int)lease.GetType().GetField("HandleCount")!.GetValue(lease)!;
    }

    private sealed class TextureLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new Texture(ImageId, null);

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class ImageLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));

        public bool IsFileSupported(string fileName) => true;
    }
}
