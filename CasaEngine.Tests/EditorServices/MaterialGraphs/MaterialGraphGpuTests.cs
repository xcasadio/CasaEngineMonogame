using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Materials;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Shaders;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>The effect and the type of a graph of each node type, drawn: the pixel is the computed value.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class MaterialGraphGpuTests : IDisposable
{
    private static readonly Guid DefinitionId = new("5d0c1b2a-9f4e-4f3a-8b7c-6d5e4f3a2b11");
    private static readonly Guid ShaderId = new("5d0c1b2a-9f4e-4f3a-8b7c-6d5e4f3a2b10");

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-graph-draw").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public MaterialGraphGpuTests()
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

    public static TheoryData<string> Types()
    {
        var data = new TheoryData<string>();
        foreach (var type in MaterialGraphNodeTypes.All)
        {
            data.Add(type);
        }

        return data;
    }

    [GpuTheory]
    [MemberData(nameof(Types))]
    public void ANode_DrawsTheValueItComputes(string type)
    {
        var (graph, expected) = MaterialGraphSamples.Node(type);
        var translation = MaterialGraphTranslator.Translate(graph, type, ShaderId);
        var definition = new JObject();
        ProjectMaterialDefinitionJsonWriter.Save(translation.Definition, definition);
        File.WriteAllText(Path.Combine(_folder, "node.matdef"), definition.ToString());
        AssetCatalog.AddInternal(DefinitionId, "node.matdef", "node.matdef");
        var effectFile = Path.Combine(_folder, "Node.fx");
        File.WriteAllText(effectFile, translation.Effect);
        byte[] code = ShaderCompiler.Compile(effectFile, string.Empty, TargetPlatform.DesktopGL).ByteCode!;

        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var harness = new ProjectMaterialDrawHarness(code);
            var material = new MaterialCompiler().CompileRuntimeMaterial(new MaterialAsset(DefinitionId.ToString()), new AssetContentManager());

            Color pixel = harness.Draw(material, time: 0.25f);

            Assert.InRange(pixel.R, (expected.X * 255f) - 3f, (expected.X * 255f) + 3f);
            Assert.InRange(pixel.G, (expected.Y * 255f) - 3f, (expected.Y * 255f) + 3f);
            Assert.InRange(pixel.B, (expected.Z * 255f) - 3f, (expected.Z * 255f) + 3f);
        });
    }

    [GpuFact]
    public void TheExampleGraphs_Compile()
    {
        foreach (var graph in new[] { MaterialGraphSamples.Shield(), MaterialGraphSamples.Dissolve() })
        {
            var effectFile = Path.Combine(_folder, "Example.fx");
            File.WriteAllText(effectFile, MaterialGraphTranslator.Translate(graph, "example", ShaderId).Effect);
            Assert.NotEmpty(ShaderCompiler.Compile(effectFile, string.Empty, TargetPlatform.DesktopGL).ByteCode!);
        }
    }
}
