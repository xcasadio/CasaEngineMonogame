using CasaEngine.EditorServices.Publishing;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed class PublishExclusionTests
{
    // An excluded extension a loader reads would lose a file of the game. The effect source is compiled instead.
    [Fact]
    public void NoLoaderOfTheRuntimeReadsAnExcludedExtension()
    {
        var loaders = typeof(AssetContentManager).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
                           && typeof(IAssetLoader).IsAssignableFrom(type)
                           && type.GetConstructor(Type.EmptyTypes) != null)
            .Select(type => (IAssetLoader)Activator.CreateInstance(type)!)
            .ToList();
        Assert.True(loaders.Count > 10, $"Only {loaders.Count} loaders were found.");

        var read = PublishExclusions.ExcludedExtensions
            .SelectMany(extension => loaders
                .Where(loader => loader.IsFileSupported("asset" + extension))
                .Select(loader => $"{extension}: {loader.GetType().Name}"))
            .ToList();

        Assert.Equal(new[] { ".fx: EffectLoader" }, read);
    }

    [Fact]
    public void AFileOfTextureFlipbooks_IsPublishedWithoutTheCatalogue()
    {
        var exclusions = new PublishExclusions([], [], null);
        var file = "models/face" + Constants.FileNameExtensions.TextureFlipbooks;

        Assert.True(exclusions.IsTakenUncatalogued(file));
        Assert.False(exclusions.IsExcludedFile(file));
    }
}
