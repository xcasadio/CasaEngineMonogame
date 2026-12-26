using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A rig import never rewrites a file of another content that a neighbour of the same base name holds.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class RigImportNeighbourTests
{
    [Fact]
    public void ImportFile_AConvertedRigNextToAGlbOfTheSameName_NumbersTheGlbAndTheModel()
    {
        WithProject(directory =>
        {
            string glbPath = Path.Combine(directory, "Soldier.glb");
            File.Copy(SoldierGlb(), glbPath);
            Assert.True(EditorAssetImportService.ImportFile(glbPath, glbPath));
            string modelPath = Path.Combine(directory, "Soldier" + Constants.FileNameExtensions.Model);
            // What the author adds to the model by hand must not be lost (ADR-0445).
            JObject model = JObject.Parse(File.ReadAllText(modelPath));
            model["animation_events"] = new JObject { ["Idle"] = new JArray() };
            File.WriteAllText(modelPath, model.ToString());
            byte[] glbBytes = File.ReadAllBytes(glbPath);
            byte[] modelBytes = File.ReadAllBytes(modelPath);

            string colladaPath = ExportCollada(directory);
            Assert.True(EditorAssetImportService.ImportFile(colladaPath, colladaPath));

            Assert.Equal(glbBytes, File.ReadAllBytes(glbPath));
            Assert.Equal(modelBytes, File.ReadAllBytes(modelPath));
            var second = JObject.Parse(File.ReadAllText(Path.Combine(directory, "Soldier_2" + Constants.FileNameExtensions.Model)));
            Assert.Equal(AssetCatalog.GetByFileName("Soldier_2.glb")!.Id, Guid.Parse((string)second["geometry_asset_id"]!));
        });
    }

    [Fact]
    public void ImportFile_TheSameConvertedRigAgain_AddsNoFile()
    {
        WithProject(directory =>
        {
            string colladaPath = ExportCollada(directory);
            Assert.True(EditorAssetImportService.ImportFile(colladaPath, colladaPath));
            string[] files = Directory.GetFiles(directory).Order().ToArray();
            byte[] modelBytes = File.ReadAllBytes(Path.Combine(directory, "Soldier" + Constants.FileNameExtensions.Model));

            Assert.True(EditorAssetImportService.ImportFile(colladaPath, colladaPath));

            Assert.Equal(string.Join("|", files.Select(Path.GetFileName)), string.Join("|", Directory.GetFiles(directory).Order().Select(Path.GetFileName)));
            Assert.Equal(modelBytes, File.ReadAllBytes(Path.Combine(directory, "Soldier" + Constants.FileNameExtensions.Model)));
        });
    }

    // A rigged, animated non-glTF source: the Soldier glb re-exported as COLLADA by Assimp.
    private static string ExportCollada(string directory)
    {
        string colladaPath = Path.Combine(directory, "Soldier.dae");
        using var context = new Assimp.AssimpContext();
        Assert.True(context.ExportFile(context.ImportFile(SoldierGlb()), colladaPath, "collada"), "Assimp could not write the COLLADA source.");
        return colladaPath;
    }

    private static string SoldierGlb()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
    }

    private static void WithProject(Action<string> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            test(directory);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }
}
