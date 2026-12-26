using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Configuration;
using CasaEngine.EditorServices.Physics;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A save that is stopped, or that cannot take the place of the file, keeps the old content (ADR-0528).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InterruptedSaveTests : IDisposable
{
    private const string Old = "the old content";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-interrupted-save-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public InterruptedSaveTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    [Fact]
    public void AnAssetDocument_ThatCannotBeExchanged_KeepsTheOldContent()
        => AssertKept("asset.material", _ => EditorAssetWriterService.SaveDocument("asset.material", new JObject { ["id"] = Guid.NewGuid().ToString() }));

    [Fact]
    public void TheCatalog_ThatCannotBeExchanged_KeepsTheOldContent()
        => AssertKept("AssetInfos.json", _ => EditorAssetCatalogService.Save());

    [Fact]
    public void TheProjectFile_ThatCannotBeExchanged_KeepsTheOldContent()
        => AssertKept("project.json", path => ProjectSettingsJsonWriter.Save(path));

    [Fact]
    public void AScreenXaml_ThatCannotBeExchanged_KeepsTheOldContent()
        => AssertKept("screen.xaml", path =>
        {
            var serializer = new UIScreenXamlSerializer();
            var document = new UIScreenXamlParser().Parse("<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\" />");
            UIScreenDocumentFileWriter.Write(document, path, serializer);
        });

    [Fact]
    public void ACollisionMesh_WhoseWriteFailsHalfWay_KeepsTheOldContent()
    {
        string path = Path.Combine(_root.FullName, "level.collisionmesh");
        File.WriteAllText(path, Old);
        // A surface tag too long for the format is refused after the header has been written.
        var mesh = new CollisionTriangleMesh(
            [Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            [new CollisionMeshTriangle(0, 1, 2, -1, -1, -1, surfaceTag: new string('a', ushort.MaxValue + 1))],
            Vector3.UnitZ);

        Assert.Throws<InvalidOperationException>(() => CollisionTriangleMeshWriter.Save(mesh, path));

        AssertUntouched(path);
    }

    // Another program holds the file without letting it be replaced: the last step of the save fails.
    private void AssertKept(string name, Action<string> save)
    {
        string path = Path.Combine(_root.FullName, name);
        File.WriteAllText(path, Old);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.Throws<IOException>(() => save(path));
        }

        AssertUntouched(path);
    }

    private void AssertUntouched(string path)
    {
        Assert.Equal(Old, File.ReadAllText(path));
        Assert.Equal([path], Directory.GetFiles(_root.FullName));
    }
}
