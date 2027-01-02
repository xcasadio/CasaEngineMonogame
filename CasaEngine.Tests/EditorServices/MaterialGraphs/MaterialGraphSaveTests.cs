using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Shaders;
using CasaEngine.Tests.Rendering;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>Saving a graph with its generated files, with the real compiler.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialGraphSaveTests : IDisposable
{
    private const string GraphFile = "Shield.materialgraph";

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-graph-save").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public MaterialGraphSaveTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, true);
    }

    private string Read(string file) => File.ReadAllText(Path.Combine(_folder, file));

    private void Write(string file, string text) => File.WriteAllText(Path.Combine(_folder, file), text);

    private MaterialGraphBuild Build(MaterialGraph graph) => MaterialGraphBuild.Create(graph, GraphFile, Path.Combine(_folder, ".cache"));

    private MaterialGraphSaveResult Save(MaterialGraph graph, bool replace = false) => MaterialGraphFiles.Save(Build(graph), replace);

    private static void SetPower(MaterialGraph graph, float value)
        => graph.Nodes.Single(node => node.Id == "power").Default = MaterialValue.FromFloat(value);

    [Fact]
    public void AValidGraph_WritesThreeFiles_AndAddsTheTwoGeneratedOnesToTheCatalog()
    {
        var graph = MaterialGraphSamples.Shield();

        var result = Save(graph);

        Assert.Equal([GraphFile, "Shield.matdef", "Shield.fx"], result.Written);
        Assert.Empty(result.EditedByHand);
        Assert.Equal("Shield.fx", AssetCatalog.Get(graph.ShaderAssetId).FileName);
        Assert.Equal("Shield.matdef", AssetCatalog.Get(graph.DefinitionAssetId).FileName);
        Assert.Contains(graph.DefinitionAssetId.ToString(), Read("AssetInfos.json"));
        Assert.Equal(graph.ShaderAssetId, MaterialGraphJsonSerializer.Load(Read(GraphFile), GraphFile).ShaderAssetId);
        Assert.True(MaterialDefinitionRegistry.TryGetById(graph.DefinitionAssetId.ToString(), out var definition));
        Assert.Equal(3, definition.Properties.Count);
        Assert.StartsWith("// Generated from a material graph", Read("Shield.fx"));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_folder, ".cache")));
        Assert.False(MaterialGraphFiles.IsFromOlderTemplate(graph));
    }

    [Fact]
    public void SavingAgain_OrMovingABox_RewritesNoGeneratedFile_AndCheckoutLineEndsCountForNothing()
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        Write("Shield.fx", Read("Shield.fx").Replace("\n", "\r\n"));
        Write("Shield.matdef", Read("Shield.matdef").Replace("\n", "\r\n"));

        Assert.Empty(Save(graph).Written);

        graph.Nodes[3].Position = new Microsoft.Xna.Framework.Vector2(400f, 12f);
        var moved = Save(graph);

        Assert.Equal([GraphFile], moved.Written);
        Assert.Empty(moved.EditedByHand);

        SetPower(graph, 5f);
        Assert.Equal([GraphFile, "Shield.matdef", "Shield.fx"], Save(graph).Written);
    }

    [Fact]
    public void AGraphWithAnError_IsKept_AndTheLastValidFilesStay()
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        var effect = Read("Shield.fx");
        var definition = Read("Shield.matdef");
        graph.Links.Add(new MaterialGraphLink("color", "color", "slow", "uv"));

        var build = Build(graph);
        var result = MaterialGraphFiles.Save(build);

        Assert.Contains(build.Errors, error => error.NodeId == "slow");
        Assert.Equal([GraphFile], result.Written);
        Assert.Equal(effect, Read("Shield.fx"));
        Assert.Equal(definition, Read("Shield.matdef"));
    }

    [Fact]
    public void ACompilationThatFails_NamesTheNode_AndWritesOnlyTheGraph()
    {
        var graph = MaterialGraphSamples.Shield();
        var real = Path.Combine(_folder, ".cache");

        var build = MaterialGraphBuild.Create(graph, GraphFile, real,
            source => Compile(source.Replace("float n6 = SurfaceNoise(", "float n6 = SurfaceNoisy(")));
        var result = MaterialGraphFiles.Save(build);

        var error = Assert.Single(build.Errors);
        Assert.Equal("noise_slow", error.NodeId);
        Assert.Contains("SurfaceNoisy", error.Message);
        Assert.Equal([GraphFile], result.Written);
        Assert.False(File.Exists(Path.Combine(_folder, "Shield.fx")));
        Assert.Equal(Guid.Empty, graph.ShaderAssetId);
    }

    [Fact]
    public void AnErrorOutsideTheNodes_IsADefectOfTheTemplate()
    {
        var build = MaterialGraphBuild.Create(MaterialGraphSamples.Shield(), "Shield", Path.Combine(_folder, ".cache"),
            source => Compile(source.Replace("float SurfaceHash(float2 cell)", "float SurfaceHash(float2 cell) oops")));

        Assert.NotEmpty(build.Errors);
        Assert.All(build.Errors, error => Assert.Null(error.NodeId));
        Assert.Contains("Defect of the material template", build.Errors[0].Message);
    }

    [Theory]
    [InlineData("Shield.fx")]
    [InlineData("Shield.matdef")]
    public void AFileChangedByHand_IsKeptUntilTheAuthorAgrees(string file)
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        var mine = Read(file).Replace("0.15", "0.25").Replace("0.45f", "0.4f");
        Write(file, mine);
        var other = file == "Shield.fx" ? "Shield.matdef" : "Shield.fx";
        var untouched = Read(other);
        SetPower(graph, 5f);

        var refused = Save(graph);

        Assert.Equal([file], refused.EditedByHand);
        Assert.Equal([GraphFile], refused.Written);
        Assert.Equal(mine, Read(file));
        Assert.Equal(untouched, Read(other));

        var replaced = Save(graph, replace: true);

        Assert.Empty(replaced.EditedByHand);
        Assert.NotEqual(mine, Read(file));
    }

    [Fact]
    public void AFileOfTheSameName_ThatNoGraphWrote_IsNotReplaced()
    {
        Write("Shield.fx", "// written by hand\n");

        var result = Save(MaterialGraphSamples.Shield());

        Assert.Equal(["Shield.fx"], result.EditedByHand);
        Assert.Equal("// written by hand\n", Read("Shield.fx"));
        Assert.False(File.Exists(Path.Combine(_folder, "Shield.matdef")));
    }

    [Fact]
    public void AGeneratedFileThatWasMoved_IsFollowed()
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        Directory.CreateDirectory(Path.Combine(_folder, "Effects"));
        File.Move(Path.Combine(_folder, "Shield.fx"), Path.Combine(_folder, "Effects", "Moved.fx"));
        AssetCatalog.RemoveInternal(graph.ShaderAssetId, out _);
        AssetCatalog.AddInternal(graph.ShaderAssetId, "Moved", Path.Combine("Effects", "Moved.fx"));
        SetPower(graph, 5f);

        var result = Save(graph);

        Assert.Contains(Path.Combine("Effects", "Moved.fx"), result.Written);
        Assert.False(File.Exists(Path.Combine(_folder, "Shield.fx")));
    }

    [Fact]
    public void AnEffectOfAnOlderTemplate_IsReported_AndNotRewrittenByReading()
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        var old = Read("Shield.fx").Replace("// template: 1", "// template: 0");
        Write("Shield.fx", old);

        Assert.True(MaterialGraphFiles.IsFromOlderTemplate(MaterialGraphJsonSerializer.Load(Read(GraphFile), GraphFile)));
        Assert.Equal(old, Read("Shield.fx"));
    }

    // A copy made outside the editor keeps the ids of the original.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoGraphsThatNameTheSameFiles_AreBothRefused_AndNothingIsWritten(bool saveTheCopy)
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        var effect = Read("Shield.fx");
        var definition = Read("Shield.matdef");
        Directory.CreateDirectory(Path.Combine(_folder, "Copies"));
        var copyFile = Path.Combine("Copies", "Other.materialgraph");
        File.Copy(Path.Combine(_folder, GraphFile), Path.Combine(_folder, copyFile));
        var saved = saveTheCopy ? copyFile : GraphFile;
        var text = Read(saved);
        var changed = MaterialGraphJsonSerializer.Load(text, saved);
        SetPower(changed, 5f);

        var result = MaterialGraphFiles.Save(MaterialGraphBuild.Create(changed, saved, Path.Combine(_folder, ".cache")), true);

        Assert.Empty(result.Written);
        Assert.Contains($"'{GraphFile}'", result.Refusal);
        Assert.Contains($"'{copyFile}'", result.Refusal);
        Assert.Equal(effect, Read("Shield.fx"));
        Assert.Equal(definition, Read("Shield.matdef"));
        Assert.Equal(text, Read(saved));
    }

    [Fact]
    public void AGraphWithoutIds_TakesTheOnesOfTheCataloguedFilesBesideIt()
    {
        Write("Shield.fx", "// written by hand\n");
        Write("Shield.matdef", "{}\n");
        var effectId = Guid.NewGuid();
        var definitionId = Guid.NewGuid();
        AssetCatalog.AddInternal(effectId, "Shield", "Shield.fx");
        AssetCatalog.AddInternal(definitionId, "Shield-type", "Shield.matdef");
        var graph = MaterialGraphSamples.Shield();

        Save(graph, replace: true);

        Assert.Equal(effectId, graph.ShaderAssetId);
        Assert.Equal(definitionId, graph.DefinitionAssetId);
        Assert.Equal(2, AssetCatalog.AssetInfos.Count());
        Assert.Contains(effectId.ToString(), Read("Shield.matdef"));
    }

    [Fact]
    public void AnEffectThatCannotBeWritten_LeavesTheTypeAsItWas()
    {
        var graph = MaterialGraphSamples.Shield();
        Save(graph);
        var definition = Read("Shield.matdef");
        SetPower(graph, 5f);
        var effect = Path.Combine(_folder, "Shield.fx");
        File.SetAttributes(effect, FileAttributes.ReadOnly);
        try
        {
            Assert.ThrowsAny<Exception>(() => Save(graph));
        }
        finally
        {
            File.SetAttributes(effect, FileAttributes.Normal);
        }

        Assert.Equal(definition, Read("Shield.matdef"));
    }

    [Fact]
    public void AGraphChangedAfterItsBuild_IsSavedAsItWasCompiled()
    {
        var graph = MaterialGraphSamples.Shield();
        var build = Build(graph);
        SetPower(graph, 5f);

        MaterialGraphFiles.Save(build);

        var written = MaterialGraphJsonSerializer.Load(Read(GraphFile), GraphFile);
        Assert.True(written.Nodes.Single(node => node.Id == "power").Default.TryGetFloat(out float power));
        Assert.Equal(3f, power);
        Assert.Equal(build.ShaderAssetId, graph.ShaderAssetId);
    }

    [Fact]
    public void AReadOnlyGraph_WritesNothing()
    {
        Save(MaterialGraphSamples.Shield());
        var newer = Read(GraphFile).Replace("\"version\": 1", "\"version\": 2");
        Write(GraphFile, newer);

        var build = Build(MaterialGraphJsonSerializer.Load(newer, GraphFile));
        var result = MaterialGraphFiles.Save(build);

        Assert.False(build.Succeeded);
        Assert.Empty(result.Written);
        Assert.Equal(newer, Read(GraphFile));
    }

    [Fact]
    public void TheCost_IsWhatTheGraphAddsToTheEmptyTemplate()
    {
        var build = Build(MaterialGraphSamples.Shield());
        var empty = MaterialSurfaceTemplate.Build(new MaterialSurfaceCode(MaterialSurfaceMode.Transparent, "", ""));

        int expected = CompiledEffectInstructions.CountPixelProgram(Compile(build.Effect), "Transparent")
            - CompiledEffectInstructions.CountPixelProgram(Compile(empty), "Transparent");

        Assert.Equal(expected, build.AddedInstructions);
        Assert.True(build.AddedInstructions > 0);
    }

    private byte[] Compile(string source)
    {
        var folder = Directory.CreateTempSubdirectory("casa-graph-compile").FullName;
        try
        {
            var file = Path.Combine(folder, "Test.fx");
            File.WriteAllText(file, source);
            return ShaderCompiler.Compile(file, string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
