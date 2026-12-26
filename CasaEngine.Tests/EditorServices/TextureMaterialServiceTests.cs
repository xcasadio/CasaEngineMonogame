using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The material made for a dropped texture (improve-asset-picking, task 4.1).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TextureMaterialServiceTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-texture-material-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly AssetInfo _texture;

    public TextureMaterialServiceTests()
    {
        EngineEnvironment.ProjectPath = _root.FullName;
        EditorAssetCatalogService.Clear();
        var id = Guid.NewGuid();
        EditorAssetCatalogService.Add(id, "wood", "wood.texture");
        _texture = AssetCatalog.Get(id)!;
    }

    public void Dispose()
    {
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        foreach (var file in _root.GetFiles())
        {
            file.IsReadOnly = false;
        }

        _root.Delete(recursive: true);
    }

    private string PathOf(string name) => Path.Combine(_root.FullName, name);

    [Fact]
    public void TheFirstDrop_CreatesAMaterialThatShowsTheTexture()
    {
        Guid id = TextureMaterialService.GetOrCreate(_texture);

        var document = JsonHelper.ParseObject(File.ReadAllText(PathOf("wood.material")));
        Assert.Equal("lit-diffuse", (string?)document["definition_id"]);
        Assert.Contains(_texture.Id.ToString(), document.ToString());
        Assert.Equal("wood.material", AssetCatalog.Get(id)!.FileName);
        // "wood" is the texture's name in the catalog.
        Assert.Equal("wood material", AssetCatalog.Get(id)!.Name);
        Assert.Contains("wood.material", File.ReadAllText(PathOf("AssetInfos.json")));
    }

    [Fact]
    public void TheSecondDrop_ReusesIt()
    {
        Guid first = TextureMaterialService.GetOrCreate(_texture);
        byte[] written = File.ReadAllBytes(PathOf("wood.material"));

        Assert.Equal(first, TextureMaterialService.GetOrCreate(_texture));
        Assert.Equal(written, File.ReadAllBytes(PathOf("wood.material")));
        Assert.Single(_root.GetFiles("*.material"));
    }

    [Fact]
    public void ANameTakenByAnotherMaterial_IsLeftAlone_AndTheNextOneReused()
    {
        File.WriteAllText(PathOf("wood.material"), "not a material");

        Guid created = TextureMaterialService.GetOrCreate(_texture);

        Assert.Equal("not a material", File.ReadAllText(PathOf("wood.material")));
        Assert.Equal("wood-2.material", AssetCatalog.Get(created)!.FileName);
        Assert.Equal(created, TextureMaterialService.GetOrCreate(_texture));
    }

    [Fact]
    public void AMaterialOfThatNameShowingAnotherTexture_IsNotReused()
    {
        Guid first = TextureMaterialService.GetOrCreate(_texture);
        string path = PathOf("wood.material");
        File.WriteAllText(path, File.ReadAllText(path).Replace(_texture.Id.ToString(), Guid.NewGuid().ToString()));

        Guid second = TextureMaterialService.GetOrCreate(_texture);

        Assert.NotEqual(first, second);
        Assert.Equal("wood-2.material", AssetCatalog.Get(second)!.FileName);
    }

    [Fact]
    public void AMaterialOpenWithUnsavedChanges_IsNotReused()
    {
        Guid first = TextureMaterialService.GetOrCreate(_texture);

        Guid second = TextureMaterialService.GetOrCreate(_texture, id => id == first);

        Assert.NotEqual(first, second);
        Assert.Equal(first, TextureMaterialService.GetOrCreate(_texture, _ => false));
    }

    [Fact]
    public void ACatalogThatCannotBeWritten_LeavesNothing()
    {
        File.WriteAllText(PathOf("AssetInfos.json"), "old");
        File.SetAttributes(PathOf("AssetInfos.json"), FileAttributes.ReadOnly);

        Assert.Throws<UnauthorizedAccessException>(() => TextureMaterialService.GetOrCreate(_texture));

        Assert.False(File.Exists(PathOf("wood.material")));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => info.FileName == "wood.material");
        Assert.Equal("old", File.ReadAllText(PathOf("AssetInfos.json")));
    }
}
