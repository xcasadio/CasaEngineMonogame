using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Assets.Sprites;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// A host that loads no plugin registers the assets of a game module by the module's own function (ADR-0393), before or after the
/// engine registers its loaders, and gets the refusals a plugin gets.
/// </summary>
public class HostAssetRegistryTests
{
    private const string Schema = "test.host-rules";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRegistrationFunction_WorksBeforeAndAfterTheEngineLoaders(bool engineFirst)
    {
        var manager = new AssetContentManager();
        if (engineFirst)
        {
            AssetLoaderRegistry.RegisterLoaders(manager);
        }

        RegisterModule(new HostAssetRegistry(manager));

        if (!engineFirst)
        {
            AssetLoaderRegistry.RegisterLoaders(manager);
        }

        Assert.Equal(typeof(Rules), manager.TypedDataSchemas.Resolve(Schema, 1).DataType);
        Assert.Contains(typeof(ModuleAsset), manager.LoaderTypes);
        Assert.Contains(typeof(SpriteData), manager.LoaderTypes);
    }

    [Fact]
    public void AKeyAlreadyTaken_IsRefusedByName_AndTheFirstRegistrationStays()
    {
        var manager = new AssetContentManager();
        var registry = new HostAssetRegistry(manager);
        RegisterModule(registry);

        var schemaError = Assert.Throws<InvalidOperationException>(() => registry.RegisterTypedDataSchema<OtherRules>(Schema, 1));
        var loaderError = Assert.Throws<InvalidOperationException>(() => registry.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader()));

        Assert.Contains(Schema, schemaError.Message);
        Assert.Contains(typeof(ModuleAsset).FullName!, loaderError.Message);
        Assert.Equal(typeof(Rules), manager.TypedDataSchemas.Resolve(Schema, 1).DataType);
    }

    [Theory]
    [InlineData(typeof(SpriteData))]
    [InlineData(typeof(TypedDataAsset))]
    public void AnEngineType_IsRefused_EvenBeforeTheEngineLoaders(Type engineType)
    {
        var manager = new AssetContentManager();

        var error = Assert.Throws<InvalidOperationException>(
            () => new HostAssetRegistry(manager).RegisterAssetLoader(engineType, new ModuleAssetLoader()));

        Assert.Contains(engineType.FullName!, error.Message);
        Assert.Empty(manager.LoaderTypes);
    }

    [Fact]
    public void DisposingARegistration_WithdrawsIt_Once()
    {
        var manager = new AssetContentManager();
        var registry = new HostAssetRegistry(manager);
        var schema = registry.RegisterTypedDataSchema<Rules>(Schema, 1);
        var loader = registry.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader());

        schema.Dispose();
        loader.Dispose();
        Assert.Throws<InvalidDataException>(() => manager.TypedDataSchemas.Resolve(Schema, 1));
        Assert.Empty(manager.LoaderTypes);

        RegisterModule(registry);
        schema.Dispose();
        loader.Dispose();
        Assert.Equal(typeof(Rules), manager.TypedDataSchemas.Resolve(Schema, 1).DataType);
        Assert.Contains(typeof(ModuleAsset), manager.LoaderTypes);
    }

    private static void RegisterModule(IPluginAssetRegistry assets)
    {
        assets.RegisterTypedDataSchema<Rules>(Schema, 1);
        assets.RegisterAssetLoader(typeof(ModuleAsset), new ModuleAssetLoader());
    }

    private sealed class Rules
    {
    }

    private sealed class OtherRules
    {
    }

    private sealed class ModuleAsset
    {
    }

    private sealed class ModuleAssetLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new ModuleAsset();

        public bool IsFileSupported(string fileName) => false;
    }
}
