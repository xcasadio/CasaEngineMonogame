#nullable enable
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The hold of the sprite preview on the sheet of its sprite. No GPU: the sheet image is a texture object that was
/// never created on a device. The asset catalogue is global state, so this class runs in
/// <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorSpritePreviewComponentTests : IDisposable
{
    private static readonly Guid SheetId = Guid.Parse("c2000000-0000-4000-8000-000000000001");
    private static readonly Guid ImageId = Guid.Parse("c2000000-0000-4000-8000-000000000002");

    public EditorSpritePreviewComponentTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(SheetId) { Name = "unit-sheet", FileName = "unit-sheet.texture" });
        AssetCatalog.AddInternal(new AssetInfo(ImageId) { Name = "unit-image", FileName = "unit-image.png" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    [Fact]
    public void ReplacingTheSpriteThenDetaching_GivesBackEveryHoldOnTheSheet()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new GameComponentCollection());
        var manager = new AssetContentManager();
        manager.RegisterAssetLoader(typeof(Texture), new SheetLoader());
        manager.RegisterAssetLoader(typeof(Texture2D), new ImageLoader());
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
        var world = new World();
        SetBackingField(world, nameof(World.Game), game);

        var component = new EditorSpritePreviewComponent();
        var entity = new Entity { RootComponent = component };
        entity.Initialize();
        entity.InitializeWithWorld(world);

        component.SetSpriteData(NewSpriteData());
        component.SetSpriteData(NewSpriteData());
        Assert.Equal(1, HoldCount(manager, SheetId));

        component.Detach();

        Assert.Equal(0, HoldCount(manager, SheetId));
    }

    private static SpriteData NewSpriteData()
        => new() { SpriteSheetAssetId = SheetId, PositionInTexture = new Rectangle(0, 0, 16, 16) };

    private static int HoldCount(AssetContentManager manager, Guid id)
    {
        var leases = (IDictionary)typeof(AssetContentManager)
            .GetField("_leases", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(manager)!;
        var lease = leases[id]!;
        return (int)lease.GetType().GetField("HandleCount")!.GetValue(lease)!;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(instance, value);
    }

    private sealed class SheetLoader : IAssetLoader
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
