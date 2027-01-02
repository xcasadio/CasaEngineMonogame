using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Shaders;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// <c>Projects/MaterialGraphSample</c>: material types and their materials, without a line of C#. Set
/// <c>CASAENGINE_UPDATE_SAMPLE=1</c> to write the graphs and their generated files again.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialGraphSampleTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _root = Path.Combine(TestRepository.FindRoot(), "Projects", "MaterialGraphSample");

    public MaterialGraphSampleTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _root;
        foreach (JToken entry in JObject.Parse(File.ReadAllText(Path.Combine(_root, "AssetInfos.json")))["asset_infos"]!)
        {
            AssetCatalog.AddInternal(Guid.Parse((string)entry["id"]!), (string)entry["name"]!, (string)entry["file_name"]!);
        }
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
    }

    [Theory]
    [InlineData("BlueBands", 3f)]
    [InlineData("OrangeBands", 6f)]
    [InlineData("GreenBands", 1.5f)]
    public void EachMaterial_ReadsEveryValueItStores(string name, float bandCount)
    {
        var document = JsonHelper.ParseObject(File.ReadAllText(Path.Combine(_root, "Materials", name + ".material")));
        var material = new MaterialAsset();

        material.Load(document);

        Assert.Equal("Bands", material.GetRequiredDefinition().DisplayName);
        Assert.Equal(((JObject)document["properties"]!).Count, material.PropertyValues.Count);
        Assert.True(material.GetPropertyValueOrDefault("count").TryGetFloat(out float count));
        Assert.Equal(bandCount, count);
        Assert.False(material.CastShadows);
    }

    [Theory]
    [InlineData("Shield", "3a7e0021-9d24-4c61-b0a5-6e2f1c8a4b10", "3a7e0022-9d24-4c61-b0a5-6e2f1c8a4b10")]
    [InlineData("Dissolve", "3a7e0031-9d24-4c61-b0a5-6e2f1c8a4b10", "3a7e0032-9d24-4c61-b0a5-6e2f1c8a4b10")]
    public void TheGeneratedFiles_AreTheOnesOfTheirGraph(string name, string effectId, string definitionId)
    {
        string path = Path.Combine(_root, "Materials", name);
        bool update = System.Environment.GetEnvironmentVariable("CASAENGINE_UPDATE_SAMPLE") == "1";
        if (update)
        {
            var source = name == "Shield" ? MaterialGraphSamples.Shield() : MaterialGraphSamples.Dissolve();
            source.ShaderAssetId = Guid.Parse(effectId);
            source.DefinitionAssetId = Guid.Parse(definitionId);
            // The shield places its own nodes.
            if (name != "Shield")
            {
                LayOut(source);
            }
            File.WriteAllText(path + ".materialgraph", MaterialGraphJsonSerializer.Save(source));
        }

        string text = File.ReadAllText(path + ".materialgraph").Replace("\r\n", "\n");
        var graph = MaterialGraphJsonSerializer.Load(text, name);
        var work = Directory.CreateTempSubdirectory("casa-graph-sample").FullName;
        try
        {
            var build = MaterialGraphBuild.Create(graph, Path.Combine("Materials", name + ".materialgraph"), work);
            Assert.True(build.Succeeded, string.Join(" ", build.Errors.Select(error => error.Message)));
            if (update)
            {
                File.WriteAllText(path + ".fx", build.Effect);
                File.WriteAllText(path + ".matdef", build.Definition);
            }

            Assert.Equal(text, MaterialGraphJsonSerializer.Save(graph));
            Assert.Equal(build.Effect, File.ReadAllText(path + ".fx").Replace("\r\n", "\n"));
            Assert.Equal(build.Definition, File.ReadAllText(path + ".matdef").Replace("\r\n", "\n"));
            Assert.Equal(Guid.Parse(effectId), graph.ShaderAssetId);
        }
        finally
        {
            Directory.Delete(work, true);
        }
    }

    [Fact]
    public void TheThreeShields_ShareOneEffect_AndDifferInTheirValues()
    {
        var shields = new[] { "ShieldBlue", "ShieldRed", "ShieldGold" }.Select(name =>
        {
            var material = new MaterialAsset();
            material.Load(JsonHelper.ParseObject(File.ReadAllText(Path.Combine(_root, "Materials", name + ".material"))));
            return material;
        }).ToArray();

        Assert.Single(shields.Select(shield => shield.DefinitionId).Distinct());
        Assert.All(shields, shield => Assert.Equal(Guid.Empty, shield.ShaderAssetId));
        Assert.Equal(3, shields.Select(shield => shield.GetPropertyValueOrDefault("color").ToString()).Distinct().Count());
        Assert.All(shields, shield => Assert.False(shield.CastShadows));
    }

    // Boxes in columns, each one to the right of what feeds it, so that the editor can show the graph.
    private static void LayOut(MaterialGraph graph)
    {
        var depths = new Dictionary<string, int>();
        int Depth(string id) => depths.TryGetValue(id, out int depth)
            ? depth
            : depths[id] = graph.Links.Where(link => link.To == id).Select(link => Depth(link.From) + 1).DefaultIfEmpty(0).Max();

        var rows = new Dictionary<int, int>();
        foreach (var node in graph.Nodes.OrderBy(node => node.Id, StringComparer.Ordinal))
        {
            int column = Depth(node.Id);
            int row = rows.GetValueOrDefault(column);
            rows[column] = row + 1;
            node.Position = new Microsoft.Xna.Framework.Vector2(column * 260f, row * 160f);
        }
    }

    [GpuFact]
    public void TheHandWrittenEffect_HasTheParametersOfTheType()
    {
        var code = ShaderCompiler.Compile(Path.Combine(_root, "Effects", "Bands.fx"), string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        var definition = AssetCatalog.AssetInfos.Single(info => info.FileName.EndsWith("Bands.matdef", StringComparison.Ordinal));
        var type = MaterialDefinitionRegistry.GetRequiredById(definition.Id.ToString());

        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var effect = new Effect(GpuDeviceHost.Instance.GraphicsDevice, code);

            Assert.All(type.Project.Parameters, parameter => Assert.NotNull(effect.Parameters[parameter.ShaderParameter]));
            Assert.NotNull(effect.Parameters["WorldViewProj"]);
            Assert.NotNull(effect.Parameters["MaterialTime"]);
            Assert.NotNull(effect.Techniques["Transparent"]);
        });
    }
}
