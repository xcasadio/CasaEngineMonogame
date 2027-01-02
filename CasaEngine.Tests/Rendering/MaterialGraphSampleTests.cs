using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Shaders;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary><c>Projects/MaterialGraphSample</c>: a material type and its materials, without a line of C#.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaterialGraphSampleTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _root = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "MaterialGraphSample");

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

    [GpuFact]
    public void TheHandWrittenEffect_HasTheParametersOfTheType()
    {
        var code = ShaderCompiler.Compile(Path.Combine(_root, "Effects", "Bands.fx"), string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        var definition = AssetCatalog.AssetInfos.Single(info => info.FileName.EndsWith(".matdef", StringComparison.Ordinal));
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
